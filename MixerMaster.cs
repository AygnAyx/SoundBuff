using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;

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
 static int? ReadOutputLevel(Endpoint ep){
  if(ep==null||!ep.Online)return null;
  if(ep.Id==ActiveKey&&!Available)return null;
  int sample;
  if(renderLimits!=null&&renderLimits.TryGetValue(ep.Id,out sample))return sample;
  try{return OutputLevelAt(ep,WindowsLevel(ep));}catch{return null;}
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
 sealed class DeviceVolumeControl {
  internal readonly Grid root=new Grid{Height=30,Margin=new Thickness(12,1,8,2)};
  internal readonly Slider bar=new Slider{Height=24,Minimum=0,Maximum=200,Cursor=Cursors.Hand,IsMoveToPointEnabled=true,SmallChange=1,LargeChange=5};
  readonly TextBlock amount=new TextBlock{FontSize=12,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  readonly string id;
  bool updating,editing;
  Endpoint Device{get{return outputs.Find(e=>e.Id==id&&e.Online);}}
  internal DeviceVolumeControl(string output){
   id=output;bar.Template=(ControlTemplate)w.FindResource("appSlider");
   root.ColumnDefinitions.Add(new ColumnDefinition());root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(55)});
   root.Children.Add(bar);Grid.SetColumn(amount,1);root.Children.Add(amount);
   bar.SizeChanged+=delegate{Paint(AppPercent(bar.Value));};
   bar.PreviewMouseLeftButtonDown+=delegate{editing=true;};
   bar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{Finish();}),true);
   bar.LostMouseCapture+=delegate{Finish();};
   bar.ValueChanged+=delegate{if(updating)return;Paint(AppPercent(bar.Value));if(!editing)Commit(AppPercent(bar.Value));};
   bar.PreviewMouseWheel+=(sender,e)=>{e.Handled=true;Wheel(e.Delta);};
  }
  void Finish(){if(!editing)return;editing=false;Commit(AppPercent(bar.Value));}
  void Paint(int n){amount.Text=P(n);amount.Foreground=new SolidColorBrush(ReadingColor(n));PaintLevelPalette(bar,n);}
  void Commit(int n){if(!updating&&bar.IsEnabled){ApplyOutputLevel(id,n);Update();}}
  internal void Wheel(int delta){
   var level=ReadOutputLevel(Device);
   if(level.HasValue&&bar.IsEnabled)Commit(level.Value+Math.Sign(delta)*cfg.Step);
  }
  internal void Update(){
   if(editing||bar.IsMouseCaptureWithin)return;
   var ep=Device;if(ep==null){bar.IsEnabled=false;amount.Text="—";return;}
   var level=ReadOutputLevel(ep);int cap=OutputCap(ep);
   updating=true;try{
    bar.Minimum=AppPosition(Math.Min(Min,cap));bar.Maximum=Math.Max(bar.Minimum+1,AppPosition(cap));
    bar.IsEnabled=CanAdjust&&level.HasValue&&cap>Min;
    bar.Value=AppPosition(Math.Max(Math.Min(Min,cap),Math.Min(cap,level??Min)));
    Paint(level??Min);if(!level.HasValue)amount.Text="—";
    if(OutputSilent(id)){amount.Text=T("Sessiz","Muted");amount.Foreground=BrushOf("sub");}
    AutomationProperties.SetName(bar,CompactDeviceName(ep)+" · "+T("Ses seviyesi","Volume"));
    bar.ToolTip=T("Aygıt sesini ayarla · Sınır ","Adjust device volume · Limit ")+P(cap);
   }finally{updating=false;}
  }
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
 static void ApplyMixerLevel(int n){ApplyOutputLevels(n,null);}
 static void ApplyOutputLevel(string id,int n){ApplyOutputLevels(n,id);}
 static void ApplyOutputLevels(int n,string only){
  if(!CanAdjust||busy)return;
  var devices=MixOutputs().Where(e=>only==null||e.Id==only).ToList();
  if(devices.Count==0)return;
  if(devices.Count==1&&devices[0].Id==ActiveKey){ApplyLevel(n,false);return;}
  if(only==null&&!devices.Any(e=>e.Id==ActiveKey))return;
  n=Math.Max(Min,Math.Min(n,devices.Select(OutputCap).Max()));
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
    if(only!=null||!cfg.HoldLevel||c.Profile.LastLevel<0)c.Profile.LastLevel=c.Target;
    if(!cfg.ShareApps)RaiseMaxApps(c.Before,c.Target,c.Device.Id);
   }
   if(cfg.ShareApps)RaiseMaxApps(plan.Max(c=>c.Before),n,"*");
   if(cfg.HoldLevel&&only==null)cfg.CommonLevel=n;
   var selected=plan.FirstOrDefault(c=>c.Device.Id==ActiveKey);
   if(selected!=null)lastMixLevel=selected.Target;
   if(n<=100)confirmed=200;
   Persist();
  }catch(Exception e){
   if(testing)throw;
   foreach(var device in devices)OutputError(device.Id,e.Message);
   Open();MessageBox.Show(w,e.Message,"SoundBuff");
  }finally{busy=false;Refresh(true);PollMixer();}
 }
}
