using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;

partial class Ses {
 // Windows-only endpoints can attenuate but cannot boost. The mixer has its
 // own range because the default endpoint may have the lowest ceiling.
 static bool OutputBoost(Endpoint ep){
  return ep.Id==ActiveKey?ActiveBoost:managed&&ep.Attached&&!ep.Disabled;
 }
 static int OutputCap(Endpoint ep){
  return OutputBoost(ep)?DeviceCap(For(ep.Id)):100;
 }
 static int MixerMaximum(){
  return MixOutputs().Select(OutputCap).DefaultIfEmpty(MaxLevel).Max();
 }
 static readonly Dictionary<string,int> simulatedLevels=new Dictionary<string,int>();
 static int WindowsLevel(Endpoint ep){
  if(!cfg.Integrated)return 100;
  if(ep.Id==ActiveKey)return master;
  if(!testing)return Master.Inspect(ep.PathId);
  int n;
  return simulatedLevels.TryGetValue(ep.Id,out n)?n:100;
 }
 static int OutputLevelAt(Endpoint ep,int windows){
  if(ep.Id==ActiveKey)return Math.Max(0,Math.Min(MaxLevel,Level));
  return windows<100?Math.Max(0,windows):Math.Min(OutputCap(ep),Percent(For(ep.Id).Gain));
 }
 static int MixLimit(string id){
  if(String.IsNullOrEmpty(id))return 0;
  if(id==ActiveKey)return Math.Max(0,Math.Min(MaxLevel,Level));
  int sampled;
  if(renderLimits!=null&&renderLimits.TryGetValue(id,out sampled))return sampled;
  var ep=outputs.Find(x=>x.Online&&x.Id==id);
  if(ep==null)return 0;
  try{return OutputLevelAt(ep,WindowsLevel(ep));}catch{return 0;}
 }
 sealed class OutputChange {
  internal Endpoint Device;
  internal OutputProfile Profile;
  internal double OldGain,NewGain;
  internal int Windows,Before,Target;
  internal void SetWindows(int n){
   if(Device.Id==ActiveKey)SetSystem(n);
   else if(testing)simulatedLevels[Device.Id]=n;
   else if(Master.Access(n,Device.PathId,null,Device.PathId)!=n)
    throw new InvalidOperationException(T("Windows ses düzeyi değişmedi.","Windows did not accept the volume level."));
  }
 }
 static void WriteGroupGains(List<OutputChange> plan,bool lowering){
  bool changed=false;
  foreach(var c in plan){
   double gain=lowering?Math.Min(c.NewGain,c.OldGain):c.NewGain;
   if(c.Profile.Gain==gain)continue;
   c.Profile.Gain=gain;changed=true;
  }
  if(changed)StoreFilters();
 }
 // Only undo mutes that this control applied, including after a restart.
 static bool MixerSilent(){
  var devices=MixOutputs();
  return devices.Count>1?devices.All(e=>OutputSilent(e.Id)):Master.Muted;
 }
 static void ToggleMixerMute(){
  if(busy||dragging||cfg.Paused||AskingToUnmute)return;
  Refresh(false);PollMixer();
  var devices=MixOutputs();
  if(devices.Count<=1){ToggleMute();return;}
  bool restore=MixerSilent();
  var affected=devices.Where(e=>restore?cfg.MixerMuted.Contains(e.Id):!OutputSilent(e.Id)).ToList();
  if(affected.Count==0){ToggleMute();return;}
  busy=true;
  try{
   if(restore&&cfg.Warn&&affected.Max(e=>MixLimit(e.Id))>200){
    if(testing)throw new Exception("Unexpected unmute warning");
    if(MessageBox.Show(w,T("Yüksek sesli çıkışlar yeniden açılsın mı?","Unmute loud outputs?"),
     "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   }
   foreach(var ep in affected){
    if(!testing)Master.Access(-1,ep.PathId,!restore,ep.PathId);
    if(ep.Id==ActiveKey)Master.Muted=!restore;
    else if(restore)silentOutputs.Remove(ep.Id);else silentOutputs.Add(ep.Id);
    cfg.MixerMuted.Remove(ep.Id);
    if(!restore)cfg.MixerMuted.Add(ep.Id);
   }
  }catch(Exception ex){
   if(testing)throw;
   MessageBox.Show(w,ex.Message,"SoundBuff");
  }finally{
   busy=false;Persist();Refresh(true);PollMixer();
   foreach(var row in appRows.Values)row.Paint();
  }
 }
 static void ApplyMixerLevel(int n){
  if(!CanAdjust||busy)return;
  var devices=MixOutputs();
  if(devices.Count<=1){ApplyLevel(n,false);return;}
  if(!devices.Any(e=>e.Id==ActiveKey))return;
  n=Math.Max(Min,Math.Min(n,MixerMaximum()));
  busy=true;
  try{
   if(!ConfirmLevel(n,devices.Any(ep=>Math.Min(n,OutputCap(ep))>MixLimit(ep.Id))))return;
   if(HasApo&&ReadProfile()!=original)throw new Exception(T("Profil değişti.","Profile changed."));
   if(!testing&&(SystemLevel()!=master||deviceId!=Master.Id))
    throw new Exception(T("Windows ses ayarı değişti. Tekrar deneyin.","Windows volume changed. Try again."));
   if(!managed&&(n>100||current>0))EnableProfiles();
   var plan=new List<OutputChange>();
   foreach(var ep in devices){
    int windows=WindowsLevel(ep),target=Math.Min(n,OutputCap(ep));
    var p=For(ep.Id);
    plan.Add(new OutputChange{Device=ep,Profile=p,Windows=windows,Before=OutputLevelAt(ep,windows),
     Target=target,OldGain=p.Gain,NewGain=managed?Gain(target):p.Gain});
   }
   var rising=plan.Where(c=>c.Target>c.Before).ToDictionary(c=>c.Device.Id,c=>c.Target);
   var written=new List<OutputChange>();
   try{
    if(rising.Count>0)PollMixer(targets:rising);
    // Reduce APO gain before raising Windows volume. Commit the remaining
    // boosts together only after all endpoints accepted their Windows levels.
    WriteGroupGains(plan,true);
    if(cfg.Integrated)foreach(var c in plan){
     int sys=Math.Min(100,c.Target);
     if(c.Windows==sys)continue;
     written.Add(c);c.SetWindows(sys);
    }
    WriteGroupGains(plan,false);
   }catch{
    foreach(var c in written)try{c.SetWindows(c.Windows);}catch{}
    foreach(var c in plan)c.Profile.Gain=c.OldGain;
    if(managed)StoreFilters();
    throw;
   }
   foreach(var c in plan){
    issues.Remove("device:"+c.Device.Id);
    if(!cfg.HoldLevel||c.Profile.LastLevel<0)c.Profile.LastLevel=c.Target;
    if(!cfg.ShareApps)RaiseMaxApps(c.Before,c.Target,c.Device.Id);
   }
   if(cfg.ShareApps)RaiseMaxApps(plan.Max(c=>c.Before),n,"*");
   if(cfg.HoldLevel)cfg.CommonLevel=n;
   lastMixLevel=plan.First(c=>c.Device.Id==ActiveKey).Target;
   if(n<=100)confirmed=200;
   Persist();
  }catch(Exception e){
   if(testing)throw;
   foreach(var device in devices)OutputError(device.Id,e.Message);
   Open();MessageBox.Show(w,e.Message,"SoundBuff");
  }finally{busy=false;Refresh(true);PollMixer();}
 }
}
