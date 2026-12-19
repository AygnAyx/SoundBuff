using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Threading;

internal sealed class MicState {
 internal string Path;
 internal int Level;
 internal bool Muted;
}

partial class Ses {
 const string CapturePrefix="{0.0.1.00000000}.";
 static bool micTab,paintingMic;
 static MicState micState;
 static LevelMeter micMeter;
 static MicStream previewMic;
 static List<Endpoint> inputs=new List<Endpoint>();
 static List<SoundSession> listeners=new List<SoundSession>();
 static readonly Dictionary<string,string> cables=new Dictionary<string,string>();
 static readonly Dictionary<string,MicStream> feeds=new Dictionary<string,MicStream>();
 static string micError;
 static bool inputUnavailable;
 static DateTime missingUntil;
 static readonly DispatcherTimer micTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(350)};
 static DateTime nextMicScan;
 static string InputName(Endpoint e){return e.Name+(String.IsNullOrWhiteSpace(e.Driver)?"":" · "+e.Driver);}
 static Endpoint SelectedInput(){
  return micState==null?null:inputs.Find(e=>CapturePrefix+e.Id==micState.Path);
 }
 static string Cable(Endpoint e,bool capture){
  if(e==null||String.IsNullOrEmpty(e.Driver)||e.Driver.IndexOf("VB-Audio",StringComparison.OrdinalIgnoreCase)<0)return null;
  string suffix=capture?"Output":"Input";
  var match=Regex.Match(e.Name,@"^CABLE(?:[- ]([A-D]))? "+suffix+"$",RegexOptions.IgnoreCase);
  return match.Success?"CABLE"+match.Groups[1].Value.ToUpperInvariant():null;
 }
 static void ScanInputs(){
  inputs=Endpoint.Scan(true);
  cables.Clear();
  if(!cfg.VirtualMic)return;
  foreach(var group in inputs.GroupBy(e=>Cable(e,true))){
   if(group.Key==null||group.Count()!=1)continue;
   var targets=outputs.Where(e=>e.Online&&Cable(e,false)==group.Key).ToList();
   if(targets.Count==1)cables.Add(group.First().Id,targets[0].Id);
  }
 }
 // A capture-session scalar can change the physical endpoint. Only inspect
 // ownership here. All per-app attenuation is applied to our own PCM stream.
 static void ReadListeners(){
  listeners.Clear();
  foreach(var input in inputs){
   Devices devices=null;Device dev=null;object manager=null;SessionList sessions=null;
   var active=new List<SoundSession>();
   try{
    devices=(Devices)new Enumerator();devices.GetDevice(CapturePrefix+input.Id,out dev);
    Guid iid=typeof(SessionManager).GUID;dev.Activate(ref iid,23,IntPtr.Zero,out manager);
    ((SessionManager)manager).GetSessionEnumerator(out sessions);
    int count;sessions.GetCount(out count);
    for(int i=0;i<count;i++){
     object raw=null;
     try{
      sessions.GetSession(i,out raw);
      var control=(SessionControl)raw;
      int state;control.GetState(out state);if(state!=1)continue;
      var s=new SoundSession{Output=input.Id,Playing=true};
      mixer.Identify(s,control);
      active.Add(s);
     }finally{ProcessAudio.Release(raw);}
    }
    listeners.AddRange(active);
   }catch(COMException){}catch(InvalidCastException){}
   finally{ProcessAudio.Release(sessions);ProcessAudio.Release(manager);ProcessAudio.Release(dev);ProcessAudio.Release(devices);}
  }
 }
 static bool SourceAllowed(){
  var source=SelectedInput();
  return source!=null&&Cable(source,true)==null&&!Regex.IsMatch(source.Name,"Stereo Mix|Stereo Karışımı|What U Hear",RegexOptions.IgnoreCase);
 }
 static bool Eligible(SoundSession app){
  return cfg.VirtualMic&&!cfg.Paused&&SourceAllowed()&&app!=null&&!String.IsNullOrEmpty(app.Key)&&app.Key!="system"&&!IsAppPassive(app.Key)&&
   cables.ContainsKey(app.Output)&&cables[app.Output]!=ActiveKey&&
   !listeners.Any(s=>s.Output==app.Output&&s.Key!=app.Key||s.Key==app.Key&&s.Output!=app.Output);
 }
 static string MicScope(SoundSession s){return micState.Path+"|"+s.Output;}
 static AppLevel MicRule(SoundSession s){
  if(!Eligible(s))return null;
  return cfg.MicLevels.Find(x=>x.Key==s.Key&&x.Output==MicScope(s));
 }
 static void StopPreview(){
  if(previewMic!=null)previewMic.Dispose();
  previewMic=null;
  if(w!=null)Btn("stopLiveTest").Visibility=Visibility.Collapsed;
 }
 static void StopFeeds(){
  foreach(var stream in feeds.Values)stream.Dispose();
  feeds.Clear();
 }
 static void LeaveMic(){
  StopPreview();micError=null;
  if(micMeter!=null)micMeter.Stop();
 }
 static void StopMic(){
  LeaveMic();StopFeeds();
  if(exiting)micTimer.Stop();
 }
 static void SyncFeeds(){
  if(testing)return;
  var keep=new HashSet<string>();
  if(micState!=null&&!micState.Muted&&micState.Level>0&&cfg.VirtualMic&&!cfg.Paused){
   foreach(var s in listeners){
    var rule=MicRule(s);
    if(rule==null||rule.Muted==true||rule.Level<=0)continue;
    string target=cables[s.Output],slot=target+"|"+rule.Key;
    if(!keep.Add(slot))continue;
    float gain=rule.Level/100f;
    MicStream stream;
    if(feeds.TryGetValue(slot,out stream)){
     if(stream.Input!=micState.Path){stream.Dispose();feeds.Remove(slot);}
     else if(stream.Failed){micError=T("Sanal bağlantı kurulamadı. Giriş ve çıkışı kontrol et.","Virtual connection failed. Check both devices.");continue;}
     else if(!stream.Finished){stream.Effects=Effects();stream.Renew(gain);continue;}
    }
    feeds[slot]=new MicStream(micState.Path,target,gain,false,Effects());
   }
  }
  foreach(var slot in feeds.Keys.Except(keep).ToArray()){feeds[slot].Dispose();feeds.Remove(slot);}
 }
 static bool micBlocked;
 static bool MicAccessBlocked(){
  if(testing)return false;
  const string path=@"\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
  foreach(string key in new[]{"HKEY_LOCAL_MACHINE"+path,"HKEY_CURRENT_USER"+path,"HKEY_CURRENT_USER"+path+@"\NonPackaged"}){
   try{
    if(String.Equals(Microsoft.Win32.Registry.GetValue(key,"Value",null) as string,"Deny",StringComparison.OrdinalIgnoreCase))return true;
   }catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}catch(System.IO.IOException){}
  }
  return false;
 }
 static void OpenMicPrivacy(){
  if(testing)return;
  try{
   System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:privacy-microphone"){UseShellExecute=true});
  }catch(Exception){
   MessageBox.Show(w,T("Windows Ayarları → Gizlilik → Mikrofon bölümünü aç.","Open Windows Settings → Privacy → Microphone."),"SoundBuff");
  }
 }
 static void PollMic(bool refresh=false){
  if(exiting)return;
  if(!testing){
   if(LockMute){EnforceLock();return;}
   PollHoldAndButton();
   if(!refresh&&!micTab&&!RecordingMic&&appEditor==null&&(!cfg.VirtualMic||cfg.Paused||cfg.MicLevels.Count==0)){
    if(feeds.Count>0)StopFeeds();
    return;
   }
   try{
    if(refresh||DateTime.UtcNow>=nextMicScan){
     micBlocked=MicAccessBlocked();
     ScanInputs();nextMicScan=DateTime.UtcNow.AddSeconds(2);
    }
    if(refresh||!inputUnavailable||DateTime.UtcNow>=missingUntil){
     try{micState=Master.Input(cfg.MicId);inputUnavailable=false;}
     catch(COMException){micState=null;inputUnavailable=true;missingUntil=DateTime.UtcNow.AddSeconds(1);}
    }
    if(micState!=null&&micState.Level<100&&cfg.BoostInput==micState.Path&&cfg.MicExtra>100){
     cfg.MicExtra=100;cfg.BoostInput="";Persist();
    }
    ReadListeners();
   }catch{micState=null;listeners.Clear();}
   if(RecordingMic){
    take.Input=micState!=null&&micState.Path==take.Device?micState:RecordingInput(take.Device);
    take.Silent=PanelInputSilent;
    if(take.Input!=null)take.Options=InputEffects(take.Input);
   }
   if(previewMic!=null){
    if(previewMic.Failed)micError=T("Test başarısız. Mikrofon izinlerini ve çıkışı kontrol et.","Test failed. Check microphone access and output.");
    if(micBlocked||!w.IsVisible||w.WindowState==WindowState.Minimized||master<=0||previewMic.Finished||micState==null||micState.Level==0||previewMic.Input!=micState.Path||micState.Muted||cfg.Paused||!micTab||Master.Muted||previewOutput!=deviceId)StopPreview();
    else previewMic.Renew(MonitorGain());
   }
   SyncFeeds();
  }
  if(micTab)DrawMic();
 }
 static void ChangeMic(int value,bool toggle=false){
  var state=PanelInput;
  if(state==null||cfg.Paused||paintingMic||LockMute||toggle&&(TalkArmed||holding!=null))return;
  micError=null;
  try{
   int system=Math.Min(100,value);
   if(!testing&&system==100&&state.Level==100)system=-1;
   if(testing){if(toggle)state.Muted=!state.Muted;else state.Level=system;}
   else{
    state=Master.Input(state.Path,system,toggle);
    if(RecordingMic)take.Input=state;
    if(!RecordingMic||micState!=null&&micState.Path==state.Path)micState=state;
   }
   if(!toggle){
    int extra=cfg.MicBoost&&state.Level==100?Math.Max(100,Math.Min(value,1000)):100;
    if(extra!=cfg.MicExtra||extra>100&&cfg.BoostInput!=state.Path){
     cfg.MicExtra=extra;cfg.BoostInput=extra>100?state.Path:"";
     mixDirty=true;mixSave.Stop();mixSave.Start();UpdateVoice();
    }
   }
   if(toggle)MicFeedback(state.Muted);
   if(state.Muted||state.Level==0)StopPreview();
   SyncFeeds();
  }catch{micError=T("Mikrofon ayarlanamadı.","Cannot adjust this input.");}
  DrawMic();
 }
 static string previewOutput;
 static float MonitorGain(){return .35f/Math.Max(1,Level/100f);}
 static void TestMic(){
  if(previewMic!=null){StopPreview();DrawMic();return;}
  if(testing||cfg.Paused||micState==null||micState.Muted||micState.Level==0||Master.Muted||String.IsNullOrEmpty(ActiveKey))return;
  PollMic(true);
  if(micBlocked||master<=0||micState==null||micState.Muted||micState.Level==0)return;
  micError=null;previewOutput=deviceId;
  // Compensate for SoundBuff's output boost without writing Windows volume.
  previewMic=new MicStream(micState.Path,ActiveKey,MonitorGain(),true,Effects());
  DrawMic();
 }
 static void ToggleAppMic(string key){
  if(!testing)PollMic(true);
  var s=listeners.Find(x=>x.Key==key);
  var rule=MicRule(s);
  if(rule==null){
   NotifyKey(T("Mikrofon sekmesinden uygulamaya ayrı bir sanal giriş bağla.","Connect a dedicated virtual input in Microphone."));return;
  }
  rule.Muted=rule.Muted!=true;
  SyncFeeds();Persist();MicFeedback(rule.Muted==true);
  if(micTab)DrawMic();
  if(appsTab)RenderMix(lastSessions,false);
  NotifyKey(s.Name+(rule.Muted==true?T(" · Mikrofon kapalı"," · Mic muted"):T(" · Sanal giriş açık"," · Virtual input on")));
 }

 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 static string ForegroundApp(){
  var app=ForegroundSession();return app==null?null:app.Key;
 }
 static SoundSession ForegroundSession(){
  uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
  if(pid==0)return null;
  using(var own=System.Diagnostics.Process.GetCurrentProcess())if(pid==own.Id)return null;
  var app=new SoundSession();SessionAudio.IdentifyProcess(app,pid);
  if(String.IsNullOrEmpty(app.Key))return null;
  app.Name=System.IO.Path.GetFileNameWithoutExtension(app.Path);
  return app;
 }
 static void AppShortcut(string action,string key){
  if(IsAppPassive(key))return;
  if(String.IsNullOrEmpty(key)||cfg.Paused){NotifyKey(T("Öndeki uygulamaya erişilemedi.","Active application unavailable."));return;}
  if(action=="appMic"){ToggleAppMic(key);return;}
  PollMixer(allApps:true);
  var sessions=lastSessions.Where(x=>x.Key==key&&!x.Copied&&!x.Failed).ToList();
  if(sessions.Any(s=>s.Playing))sessions.RemoveAll(s=>!s.Playing);
  var targets=sessions.GroupBy(s=>ScopeFor(s.Output)).Select(g=>g.OrderByDescending(s=>s.Level).First()).ToArray();
  if(targets.Length==0){NotifyKey(T("Öndeki uygulamanın ses oturumu yok.","No audio session for the active app."));return;}
  bool mute=sessions.Any(x=>!x.Muted);
  var changes=new List<AppLevel>();
  foreach(var s in targets){
   string scope=ScopeFor(s.Output);
   var prior=cfg.AppLevels.Find(r=>r.Key==key&&r.Output==scope);
   bool toggle=action=="appMute";
   if(prior!=null&&prior.Passive)continue;
   int cap=Math.Min(MixLimit(s.Output),AppCap(key));
   int n=toggle?(prior==null?s.Level:prior.Level):Math.Max(0,Math.Min(cap,s.Level+(action=="appUp"?cfg.Step:-cfg.Step)));
   bool silent=toggle?mute:s.Muted;
   if(!silent&&cfg.Warn&&Math.Min(n,cap)>200&&(toggle||n>s.Level)&&!mixWarnings.Contains(s.Output+key)){
    if(testing||MessageBox.Show(s.Name+" · "+P(Math.Min(n,cap))+"\n"+T("Yüksek sesle devam edilsin mi?","Continue at high volume?"),
      "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    mixWarnings.Add(s.Output+key);
   }
   changes.Add(new AppLevel{Key=key,Output=scope,Name=s.Name,Level=n,Muted=silent});
  }
  foreach(var change in changes)PutLevel(change.Output,key,change.Name,change.Level,change.Muted);
  mixDirty=true;mixSave.Stop();mixSave.Start();PollMixer(allApps:true);
 }
}
