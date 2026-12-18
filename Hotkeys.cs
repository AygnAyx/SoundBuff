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
 static readonly string[] commands={"mute","microphone","power","guard","up","down","home","mixer","holdMic"};
 static readonly string[] appCommands={"appMute","appUp","appDown","appMic"};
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
   case "holdMic":return HoldName(cfg.HoldMode);
   case "appMute":return T("Sesi kapat / aç","Mute / unmute audio");
   case "appUp":return T("Sesi artır","Volume up");
   case "appDown":return T("Sesi azalt","Volume down");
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
   if(name=="holdMic"&&cfg.HoldMode==0)continue;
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
   string target=appCommands.Contains(s.Action)?ForegroundApp():null;
   w.Dispatcher.BeginInvoke(new Action(delegate{RunShortcut(s.Action,target);}));
  }
  return IntPtr.Zero;
 }
 static void NotifyKey(string text){
  if(shortcutsTab&&!mouseShortcuts&&w.IsActive)Txt("info").Text=text;
  else if(tray!=null)tray.ShowBalloonTip(1600,"SoundBuff",text,System.Windows.Forms.ToolTipIcon.Info);
 }
 static void RunShortcut(string action,string target=null){
  if(exiting||busy||handlingKey||dragging||AskingToUnmute||capturing!=null)return;
  handlingKey=true;
  try{
   switch(action){
    case "home":Open();Page(false);return;
    case "mixer":Open();Page(false);ShowApps(true);return;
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
   if(appCommands.Contains(action)){AppShortcut(action,target);return;}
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
  if(foregroundKeys)return T("Tuşlar öndeki uygulamayı kontrol eder. Mikrofon için ayrı bir sanal giriş bağla.","Keys control the foreground app. Connect a dedicated virtual input for microphone control.");
  if(TalkArmed)return T("Bas-konuş etkin. Seçili mikrofon yalnızca tuşu basılı tutarken açılır.","Push-to-talk is on. Hold the key to unmute the selected mic.");
  return T("“Tuş ata”yı seçip tuşlara bas. Kısayollar arka planda da çalışır.",
  "Choose Assign and press a shortcut. Shortcuts also work in the background.");}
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
 static void KeyboardRows(){
  var list=UI<StackPanel>("rows");
  Txt("info").Text=KeyHelp();
  foreach(string action in foregroundKeys?appCommands:commands){
   var s=cfg.Hotkeys.Find(x=>x.Action==action);
   var button=new Button{Width=150,Height=31,Margin=new Thickness(0,0,31,0),Padding=new Thickness(6,0,6,0)};
   KeyCaption(button,s);
   Row(action=="holdMic"?"":CommandName(action),button);
   if(action=="holdMic"){
    button.IsEnabled=cfg.HoldMode!=0;
    var mode=ChoiceButton(HoldName(cfg.HoldMode),new[]{1,2,0},HoldName,SetHoldMode);
    mode.HorizontalAlignment=HorizontalAlignment.Left;mode.Width=157;
    mode.ToolTip=T("Bas-konuş tuşu bırakınca kapatır. Bas-sustur önceki duruma döner.","Push-to-talk mutes on release. Push-to-mute restores the prior state.");
    AutomationProperties.SetName(mode,T("Basılı tutma modu","Hold mode")+" · "+HoldName(cfg.HoldMode));
    ((Grid)list.Children[list.Children.Count-1]).Children.Add(mode);
   }
   AutomationProperties.SetName(button,CommandName(action)+" · "+Combo(s));
   button.Click+=delegate{BeginCapture(button,action);};
   button.LostKeyboardFocus+=delegate{if(recording==button)CancelCapture();};
   if(foregroundKeys)button.ToolTip=KeyHelp();
   if(action=="microphone")button.ToolTip=T("Mikrofon sekmesinde seçilen giriş","Selected microphone input");
   if(s==null)continue;
   var clear=new Button{Content="\uE711",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=11,Width=26,Height=28,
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
