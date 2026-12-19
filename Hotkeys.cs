using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

public class Shortcut {
 public string Action;
 public int Modifiers,VirtualKey;
}

partial class Ses {
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")]
 static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 static readonly string[] commands={
  "up","down","mute","guard",
  "microphone","holdMic",
  "recordOutput","recordMic","recordPause",
  "toggleVolumeOverlay","toggleRecordOverlay",
  "home","mixer","power"};
 static readonly string[] appCommands={"appUp","appDown","appMute","appMic","appRecord"};
 static readonly Dictionary<int,Shortcut> registered=new Dictionary<int,Shortcut>();
 static HwndSource keySource;
 static int nextShortcut=0x3200;
 static string capturing;
 static Button recording;
 static bool handlingKey,simulatedMic;
 static string CommandName(string action){
  switch(action){
   case "mute":return T("Sesi kapat / aç","Mute / unmute output");
   case "microphone":return T("Mikrofonu kapat / aç","Mute / unmute mic");
   case "power":return T("Etkin / pasif","Enable / pause");
   case "guard":return T("Ani ses koruması","Peak protection");
   case "up":return T("Sesi artır","Volume up");
   case "down":return T("Sesi azalt","Volume down");
   case "toggleRecordOverlay":return T("Kayıt göstergesini aç / kapat","Toggle recording overlay");
   case "toggleVolumeOverlay":return T("Yüzen düğmeyi aç / kapat","Toggle floating button");
   case "recordPause":return T("Kaydı duraklat / sürdür","Pause / resume recording");
   case "recordOutput":return T("Ses çıkışı kaydı","Output recording");
   case "recordMic":return T("Mikrofon kaydı","Mic recording");
   case "holdMic":return HoldName(cfg.HoldMode);
   case "appMute":return T("Sesi kapat / aç","Mute / unmute audio");
   case "appUp":return T("Sesi artır","Volume up");
   case "appDown":return T("Sesi azalt","Volume down");
   case "appRecord":return T("Uygulama sesi kaydı","Record app audio");
   case "appMic":return T("Mikrofonu kapat / aç","Mute / unmute mic");
   case "home":return T("Ana pencereyi aç","Open main window");
   default:return T("Karıştırıcıyı aç","Open mixer");
  }
 }
 static string Combo(Shortcut s){
  if(s==null)return T("Tuş ata","Assign");
  string key=KeyInterop.KeyFromVirtualKey(s.VirtualKey).ToString();
  if(s.VirtualKey>=48&&s.VirtualKey<=57)key=((char)s.VirtualKey).ToString();
  return ((s.Modifiers&2)!=0?"Ctrl + ":"")+((s.Modifiers&1)!=0?"Alt + ":"")+((s.Modifiers&4)!=0?"Shift + ":"")+key;
 }
 static bool ValidKey(int mods,int vk){
  if(mods<0||mods>7||vk<1||vk>254||vk==123||vk==91||vk==92||vk==27||vk==9||
     vk==8||vk==46||vk==16||vk==17||vk==18||vk>=160&&vk<=165)return false;
  return (mods&3)!=0||vk>=112&&vk<=135||vk>=173&&vk<=179;
 }
 static int RegisterShortcut(Shortcut s){
  if(!ValidKey(s.Modifiers,s.VirtualKey))return 0;
  int id;
  do{
   id=nextShortcut++;
   if(nextShortcut>=0xBFFF)nextShortcut=0x3200;
  }while(registered.ContainsKey(id));
  if(!testing&&!RegisterHotKey(keySource.Handle,id,(uint)s.Modifiers|0x4000u,(uint)s.VirtualKey))return 0;
  registered.Add(id,s);return id;
 }
 static void ReleaseShortcut(int id){
  if(id==0)return;
  if(!testing&&keySource!=null&&!keySource.IsDisposed)UnregisterHotKey(keySource.Handle,id);
  registered.Remove(id);
 }
 static void StartHotkeys(){
  keySource=HwndSource.FromHwnd(new WindowInteropHelper(w).EnsureHandle());
  keySource.AddHook(KeyMessage);
  foreach(var name in commands.Concat(appCommands)){
   var s=cfg.Hotkeys.Find(x=>x.Action==name);
   if(s!=null&&RegisterShortcut(s)==0)NotifyKey(CommandName(name)+T(" için tuş kullanılamıyor."," shortcut unavailable."));
  }
  PollHoldAndButton();
 }
 static void StopHotkeys(){
  ReleaseHold();
  foreach(var id in registered.Keys.ToArray())ReleaseShortcut(id);
  if(keySource!=null&&!keySource.IsDisposed)keySource.RemoveHook(KeyMessage);
  keySource=null;
 }
 static IntPtr KeyMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  Shortcut s;
  if(msg!=0x0312||!registered.TryGetValue(wp.ToInt32(),out s))return IntPtr.Zero;
  handled=true;
  if(capturing!=null){CaptureKey(s.Modifiers,s.VirtualKey);return IntPtr.Zero;}
  if(!handlingKey){
   // Keep the process that owned the foreground window at key-down.
   var app=appCommands.Contains(s.Action)?ForegroundSession():null;
   w.Dispatcher.BeginInvoke(new Action(delegate{RunShortcut(s.Action,app:app);}));
  }
  return IntPtr.Zero;
 }
 static void NotifyKey(string text){
  if(shortcutsTab&&w.IsActive)Txt("info").Text=text;
  else if(tray!=null)tray.ShowBalloonTip(1600,"SoundBuff",text,System.Windows.Forms.ToolTipIcon.Info);
 }
 static void RunShortcut(string action,string target=null,SoundSession app=null){
  if(exiting||busy||handlingKey||dragging||AskingToUnmute||capturing!=null)return;
  handlingKey=true;
  try{
   switch(action){
    case "home":Open();Page(false);return;
    case "mixer":Open();Page(false);ShowApps(true);return;
    case "toggleRecordOverlay":
     cfg.ShowRecordIndicator=!cfg.ShowRecordIndicator;
     if(plan!=null)plan.Hidden=!cfg.ShowRecordIndicator;
     Persist();UpdateIndicator();
     if(section==Section.Recording&&UI<StackPanel>("options").IsVisible)Rows();
     NotifyKey(cfg.ShowRecordIndicator?T("Yüzen kayıt göstergesi açık","Recording indicator enabled"):T("Yüzen kayıt göstergesi kapalı","Recording indicator disabled"));
     return;
    case "toggleVolumeOverlay":
     bool enable=cfg.HideFloating==FloatRule.Always;
     if(!enable)cfg.RestoreAlwaysVisible=cfg.HideFloating==FloatRule.Never;
     cfg.HideFloating=!enable?FloatRule.Always:cfg.RestoreAlwaysVisible?FloatRule.Never:FloatRule.WhenPaused;
     Persist();
     if(panel!=null){panel.Update();if(enable)panel.Reveal();}
     if(floatingTab&&UI<StackPanel>("options").IsVisible)Rows();
     NotifyKey(enable?T("Yüzen düğme açık","Floating button enabled"):T("Yüzen düğme kapalı","Floating button disabled"));
     return;
    case "recordPause":PauseRecording();return;
    case "recordOutput":case "recordMic":
     ToggleRecording(action=="recordMic");return;
    case "holdMic":PressHold();return;
    case "microphone":
     if(LockMute||TalkArmed||holding!=null){NotifyKey(T("Mikrofonu basılı tutma tuşu yönetiyor.","Microphone controlled by hold key."));return;}
     bool off;
     try{
      if(testing){off=simulatedMic=micState==null?!simulatedMic:!micState.Muted;if(micState!=null)micState.Muted=off;}
      else {micState=Master.Input(cfg.MicId,-1,true);off=micState.Muted;}
      if(!testing)PollMic();
      if(panel!=null)panel.Update();}
     catch{NotifyKey(T("Seçilen mikrofona erişilemedi.","Selected microphone unavailable."));return;}
     MicFeedback(off);
     NotifyKey(off?T("Mikrofon kapalı","Microphone muted"):T("Mikrofon açık","Microphone on"));return;
    case "power":TogglePower();NotifyKey(cfg.Paused?PausedText():T("SoundBuff etkin","SoundBuff enabled"));return;
   }
   if(cfg.Paused){NotifyKey(T("SoundBuff pasif.","SoundBuff is paused."));return;}
   if(action=="appRecord"){ForegroundRecording(app);return;}
   if(appCommands.Contains(action)){AppShortcut(action,app!=null?app.Key:target);return;}
   if(action=="mute"){ToggleMute();return;}
   if(action=="up"||action=="down"){Step(action=="up"?cfg.Step:-cfg.Step);return;}
   if(action=="guard"){
    Refresh(true);
    if(!UI<CheckBox>("homeGuardOn").IsEnabled){NotifyKey(T("Bu çıkışta koruma kullanılamıyor.","Protection unavailable for this output."));return;}
    var p=Effective(ActiveProfile);
    SetGuard(p,!p.Guard,ModeIndex(p),activeOutput:true);
    NotifyKey(p.Guard?T("Ani ses koruması açık","Peak protection on"):T("Ani ses koruması kapalı","Peak protection off"));
   }
  }finally{handlingKey=false;}
 }
 static string KeyHelp(){
  if(foregroundKeys)return T("Kayıt tuşu öndeki uygulamayı seçer. Kaydı başlat ile onayla. Mikrofon kontrolü için ayrı bir sanal giriş gerekir.","The recording key selects the active app. Confirm with Start recording. Mic control requires a dedicated virtual input.");
  if(TalkArmed)return T("Bas-konuş etkin. Seçili mikrofon yalnızca tuşu basılı tutarken açılır.","Push-to-talk is on. Hold the key to unmute the selected mic.");
  return T("“Tuş ata”yı seçip tuşlara bas. Arka planda da çalışır.",
  "Select Assign and press the keys. Works in the background.");}
 static void KeyCaption(Button button,Shortcut s){
  button.Content=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=new TextBlock{Text=Combo(s),FontSize=12.5}};
  button.Background=BrushOf(s==null?"chip":"tint");
  button.Foreground=BrushOf(s==null?"ink":"accent");
 }
 static void CancelCapture(){
  if(recording==null)return;
  KeyCaption(recording,cfg.Hotkeys.Find(s=>s.Action==capturing));
  capturing=null;recording=null;Txt("info").Text=KeyHelp();
 }
 static void BeginCapture(Button b,string action){
  CancelCapture();capturing=action;recording=b;b.Focus();
  b.Content=T("Tuşlara bas…","Press keys…");b.Background=BrushOf("accent");b.Foreground=BrushOf("onAccent");
  Txt("info").Text=T("Ctrl veya Alt ile bir tuşa bas. F tuşlarını tek başına da kullanabilirsin. Esc ile iptal et.","Press Ctrl or Alt with a key, or a function key. Esc cancels.");
 }
 static bool HandleCapture(KeyEventArgs e){
  if(capturing==null)return false;
  e.Handled=true;
  Key k=e.Key==Key.System?e.SystemKey:e.Key;
  if(k==Key.Escape){CancelCapture();return true;}
  if(k==Key.Back||k==Key.Delete){AssignKey(capturing,null);return true;}
  int vk=KeyInterop.VirtualKeyFromKey(k);
  if(!e.IsRepeat&&vk>0&&!(vk>=160&&vk<=165)&&vk!=91&&vk!=92)CaptureKey((int)Keyboard.Modifiers,vk);
  return true;
 }
 static void CaptureKey(int mods,int vk){
  if(capturing==null)return;
  if(!ValidKey(mods,vk)){
   Txt("info").Text=T("Ctrl veya Alt ile başka bir tuş dene. F12 Windows’a ayrılmıştır.","Try another combination with Ctrl or Alt. F12 is reserved.");return;
  }
  AssignKey(capturing,new Shortcut{Action=capturing,Modifiers=mods,VirtualKey=vk});
 }
 static void AssignKey(string action,Shortcut next){
  var previous=cfg.Hotkeys.Find(x=>x.Action==action);
  int old=registered.FirstOrDefault(x=>x.Value.Action==action).Key;
  int id=0;
  if(next!=null){
   var match=cfg.Hotkeys.Find(x=>x.Modifiers==next.Modifiers&&x.VirtualKey==next.VirtualKey);
   if(match!=null&&match.Action!=action){
    Txt("info").Text=Combo(next)+T(" zaten atanmış · "," already assigned · ")+(appCommands.Contains(match.Action)?T("Öndeki uygulama · ","Active app · "):"")+CommandName(match.Action);return;
   }
   if(match!=null&&old!=0){CancelCapture();return;}
   id=RegisterShortcut(next);
   if(id==0){Txt("info").Text=T("Bu tuş birleşimi kullanılamıyor. Başka bir birleşim dene.","Shortcut unavailable. Try another combination.");return;}
  }
  cfg.Hotkeys.Remove(previous);
  if(next!=null)cfg.Hotkeys.Add(next);
  if(!TryPersist()){
   ReleaseShortcut(id);cfg.Hotkeys.Remove(next);
   if(previous!=null)cfg.Hotkeys.Add(previous);
   CancelCapture();return;
  }
  if(action=="holdMic")ReleaseHold();
  ReleaseShortcut(old);CancelCapture();Rows();
  if(action=="holdMic")PollHoldAndButton();
 }
 static string KeyGroup(string action){
  switch(action){
   case "up":return T("Ses çıkışı","Output audio");
   case "appUp":return T("Uygulama sesi","App audio");
   case "microphone":case "appMic":return T("Mikrofon","Microphone");
   case "recordOutput":case "appRecord":return T("Kayıt","Recording");
   case "toggleVolumeOverlay":return T("Görünürlük","Visibility");
   case "home":return "SoundBuff";
   default:return null;
  }
 }
 static void KeyboardRows(){
  var list=UI<StackPanel>("rows");
  Txt("info").Text=KeyHelp();
  foreach(string action in foregroundKeys?appCommands:commands){
   var s=cfg.Hotkeys.Find(x=>x.Action==action);
   string group=KeyGroup(action);
   if(group!=null)list.Children.Add(new TextBlock{Text=group,FontSize=13,Foreground=BrushOf("accent"),
    FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,list.Children.Count==0?8:14,0,3)});
   var button=new Button{Width=136,Height=32,Margin=new Thickness(0,0,30,0),Padding=new Thickness(6,0,6,0)};
   KeyCaption(button,s);
   Row(action=="holdMic"?"":CommandName(action),button);
   if(action=="holdMic"){
    var mode=ChoiceButton(HoldName(cfg.HoldMode),new[]{1,2},HoldName,SetHoldMode);
    mode.HorizontalAlignment=HorizontalAlignment.Left;mode.Width=157;mode.Height=32;
    mode.ToolTip=T("Bas-konuş tuşu bırakınca kapatır. Bas-sustur önceki duruma döner.","Push-to-talk mutes on release. Push-to-mute restores the prior state.");
    AutomationProperties.SetName(mode,T("Basılı tutma modu","Hold mode")+" · "+HoldName(cfg.HoldMode));
    ((Grid)list.Children[list.Children.Count-1]).Children.Add(mode);
   }
   AutomationProperties.SetName(button,CommandName(action)+" · "+Combo(s));
   button.Click+=delegate{BeginCapture(button,action);};
   button.LostKeyboardFocus+=delegate{if(recording==button)CancelCapture();};
   if(foregroundKeys)button.ToolTip=KeyHelp();
   if(action=="appRecord")button.ToolTip=T("Öndeki uygulamayı seçer. Kaydı başlat ile onayla. Tek başına kaydedilirken aynı tuş kaydı bitirir.","Selects the foreground app. Confirm with Start recording. Press again to stop a solo recording of that app.");
   if(action=="recordOutput"||action=="recordMic")button.ToolTip=T("Kaynak seçimini açar. Kayıt sırasında kaydı bitirir.","Opens source selection. Stops an active recording.");
   if(action=="toggleRecordOverlay")button.ToolTip=T("Sağ üstteki kayıt göstergesini açar veya kapatır. Kaydı etkilemez.","Toggle the top-right indicator without affecting recording.");
   if(action=="toggleVolumeOverlay")button.ToolTip=T("Yüzen düğmeyi gösterir veya gizler. Ses düzeyi değişmez.","Show or hide the floating button without changing the volume.");
   if(action=="recordPause")button.ToolTip=T("Kaydı duraklat veya kaldığın yerden devam et.","Pause or resume the current recording.");
   if(action=="microphone")button.ToolTip=T("Mikrofon sekmesinde seçilen giriş","Selected microphone input");
   if(s==null)continue;
   var clear=new Button{Content="\uE711",ContentTemplate=(DataTemplate)w.FindResource("symbolFace"),UseLayoutRounding=false,FontSize=11,Width=26,Height=28,
    Background=Brushes.Transparent,Padding=new Thickness(0),Foreground=BrushOf("sub"),HorizontalAlignment=HorizontalAlignment.Right};
   clear.ToolTip=T("Atamayı kaldır","Remove shortcut");AutomationProperties.SetName(clear,clear.ToolTip+" · "+CommandName(action));
   clear.Click+=delegate{AssignKey(action,null);};
   ((Grid)list.Children[list.Children.Count-1]).Children.Add(clear);
   if(button.IsEnabled&&!registered.Values.Any(x=>x.Action==action)){
    button.Foreground=BrushOf("warn");Txt("info").Text=T("Sarı işaretli kısayol başka bir uygulamada kullanımda olabilir.","A highlighted shortcut may already be in use.");
   }
  }
 }
}
