using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;

partial class Ses {
 static Window w;
 static System.Threading.EventWaitHandle showEvent;
 static System.Threading.RegisteredWaitHandle listener;
 static T UI<T>(string id) where T:class { return (T)w.FindName(id); }
 static Button Btn(string id){return UI<Button>(id);}
 static TextBlock Txt(string id){return UI<TextBlock>(id);}
 static Slider slider;
 static string dir, profile, original;
 static double current;
 static bool ready,testing;
 static readonly CultureInfo inv=CultureInfo.InvariantCulture;
 static readonly Regex pattern=new Regex(@"\A\s*Device:\s*all\s+Channel:\s*all\s+Preamp:\s*([+-]?\d+(?:\.\d+)?)\s+dB\s*\z",RegexOptions.IgnoreCase);
 static string Db(double d){return d.ToString("+0.0;-0.0;0.0",cfg.English?inv:CultureInfo.GetCultureInfo("tr-TR"))+" dB";}
 static System.Windows.Forms.NotifyIcon tray;

 static bool exiting,busy,sync,linked;
 static int confirmed=200;
 static int Percent(double d){return (int)Math.Round(100*Math.Pow(10,d/20));}
 static double Gain(double p){return Math.Round(20*Math.Log10(Math.Max(100,Math.Min(1000,p))/100),3);}

 static int master=-1,simulated=100;
 // Convert displayed boost percentages to the stored 100..1000 scale.
 static int BoostRaw(int displayed){return 100+(int)Math.Round((displayed-100)*900.0/400);}
 static bool dragging;
 static string audioState,deviceId;
 static int Min{get{return cfg.Integrated?0:100;}}
 static int Level{get{return cfg.Paused&&master>=0?master:cfg.Integrated&&master>=0&&master<100?master:Percent(current);}}
 static bool Available{get{return ready&&(!cfg.Integrated||master>=0);}}
 static bool CanAdjust{get{return Available&&!cfg.Paused;}}
 static string PowerLabel(){return cfg.Paused?T("SoundBuff’ı etkinleştir","Enable SoundBuff"):T("SoundBuff’ı pasife al","Pause SoundBuff");}
 static string PausedText(){return T("Pasif","Paused");}
 static void TogglePower(){
  if(busy||dragging||exiting)return;
  Refresh(true);
  bool wasPaused=cfg.Paused;
  busy=true;
  try{
   if(HasApo){
    if(!managed&&HasLink(ReadAudioFile(MainFile)))ReadProfile();
    if(!managed&&ready)EnableProfiles();
    if(!managed)throw new IOException(T("Önce ses aygıtı kurulumunu tamamlayın.","Complete device setup first."));
   }
   wasPaused=cfg.Paused;
   if(wasPaused&&managed&&cfg.Warn&&Percent(ActiveProfile.Gain)>200){
    if(testing)throw new Exception("Unexpected resume warning");
    Open();
    string prompt=P(Percent(ActiveProfile.Gain))+" ("+Db(ActiveProfile.Gain)+")\n"+
     T("Yüksek sesle devam edilsin mi?","Resume at high volume?");
    if(MessageBox.Show(w,prompt,"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   }
   cfg.Paused=!wasPaused;
   if(cfg.Paused){if(take!=null)StopRecording();ReleaseHold();StopMic();}
   if(cfg.Paused)priority.Reset();
   if(managed)StoreFilters();
   confirmed=cfg.Paused?200:Math.Max(200,Percent(ActiveProfile.Gain));
   volumeDevice=ActiveKey;
   Persist();
  }catch(Exception ex){
   cfg.Paused=wasPaused;
   if(testing)throw;
   CloseQuick();MessageBox.Show(ex.Message,"SoundBuff");
  }finally{busy=false;Refresh(true);}
 }
 static int SystemLevel(){return testing?simulated:Master.Read();}
 static void SetSystem(int n){
  if(testing){simulated=n;return;}
  if(Master.Access(n,deviceId)!=n)throw new InvalidOperationException(T("Windows ses düzeyi değişmedi.","Windows did not accept the volume level."));
 }
 static double Position(int n){
  n=Math.Min(MaxLevel,Math.Max(Min,n));
  if(MaxLevel==100)return cfg.Integrated?n:0;
  if(!cfg.Integrated)return 200.0*(n-100)/(MaxLevel-100);
  return n<=100?n:100+100.0*(n-100)/(MaxLevel-100);
 }
 static int At(double x){
  if(MaxLevel==100)return cfg.Integrated?(int)Math.Round(x):100;
  if(!cfg.Integrated)return 100+(int)Math.Round(x*(MaxLevel-100)/200);
  return x<=100?(int)Math.Round(x):100+(int)Math.Round((x-100)*(MaxLevel-100)/100);
 }
 static void Refresh(bool force){
  if(busy||dragging||exiting)return;
  int old=master;
  bool mutedBefore=Master.Muted;
  try{master=SystemLevel();}catch{master=-1;}

  if(master<0&&!testing){deviceId=null;ready=false;linked=false;current=0;Draw();return;}
  if(deviceId!=Master.Id){deviceId=Master.Id;old=-1;force=true;confirmed=200;Discover();}
  string prior=audioState;
  audioState=AudioCheck.Status();linked=audioState=="APO kayıtlı";
  if(!HasApo&&!testing){ready=master>=0;linked=false;current=0;SyncDeviceLevel();Draw();return;}
  try{
   string s=ReadProfile();
   if(!force&&original==s&&old==master&&prior==audioState&&mutedBefore==Master.Muted&&ready&&volumeDevice==ActiveKey)return;
   if(original!=s||force){

    original=s;current=double.Parse(pattern.Match(s).Groups[1].Value,inv);
    if(current<0||current>20)throw new Exception();
   }

   ready=true;
  }catch{original=null;ready=false;current=0;}
  if(!cfg.Paused&&cfg.Integrated&&old>=0&&master>=0&&master!=old){

   // Returning below the midpoint from the Windows mixer ends boost.
   if(master<100&&current>0&&ready){
    try{WriteGain(0);original=ReadProfile();current=0;confirmed=200;}
    catch{original=null;ready=false;}
   }
  }
  SyncDeviceLevel();Draw();
 }
 static readonly int[] colorLevels={0,25,50,75,100,250,500,750,1000};
 static readonly Color[] darkScale={
  Colors.White,Color.FromRgb(218,244,255),Color.FromRgb(181,232,255),Color.FromRgb(136,226,239),Color.FromRgb(128,233,204),
  Color.FromRgb(255,218,68),Color.FromRgb(255,166,58),Color.FromRgb(255,111,59),Color.FromRgb(255,67,82)};
 static readonly Color[] lightScale={
  Color.FromRgb(39,52,68),Color.FromRgb(33,74,112),Color.FromRgb(26,94,146),Color.FromRgb(8,111,132),Color.FromRgb(0,121,99),
  Color.FromRgb(147,101,0),Color.FromRgb(175,75,0),Color.FromRgb(187,54,12),Color.FromRgb(196,32,54)};
 static Color ReadingColor(int level){
  int i=colorLevels.Length-1;
  while(i>0&&level<colorLevels[i])i--;
  return (cfg.Light?lightScale:darkScale)[i];
 }
 static void ScaleLabel(string id,int n){
  var label=Txt(id);
  label.Text=n>Min&&n<MaxLevel?P(n):"";
  if(label.Text.Length==0||slider.ActualWidth<=22)return;
  double x=11+(slider.ActualWidth-22)*Position(n)/slider.Maximum;
  label.Margin=new Thickness(x-label.Width/2,0,0,0);
 }
 static void BindScaleLabel(string id,Func<int> target){
  var label=Txt(id);
  label.MouseLeftButtonDown+=(sender,e)=>{
   if(!CanAdjust||String.IsNullOrEmpty(label.Text))return;
   e.Handled=true;
   ApplyLevel(target(),false);
  };
 }
 static void UpdateScale(){
  Txt("minText").Text=P(Min);
  Txt("midText").Text=cfg.Integrated&&MaxLevel>100?P(100):"";
  Txt("maxText").Text=MaxLevel==Min?"":P(MaxLevel);
  ScaleLabel("halfText",50);ScaleLabel("boostText",BoostRaw(300));
 }
 static Color Blend(Color a,Color b,double f){
  return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*f),(byte)Math.Round(a.G+(b.G-a.G)*f),(byte)Math.Round(a.B+(b.B-a.B)*f));
 }
 static void PaintVolume(int n){
  var accent=((SolidColorBrush)BrushOf("accent")).Color;
  var low=cfg.Light?Color.FromRgb(93,154,170):Colors.White;
  int limit=MaxLevel;
  Color yellow=cfg.Light?Color.FromRgb(232,170,0):Color.FromRgb(255,218,68);
  Color orange=cfg.Light?Color.FromRgb(245,109,19):Color.FromRgb(255,143,44);
  Color red=cfg.Light?Color.FromRgb(218,39,55):Color.FromRgb(255,67,82);
  // The thumb travels between 11px insets. Keep the change to yellow at its midpoint.
  double width=Math.Max(1,slider.ActualWidth-22);
  double split=cfg.Integrated?(limit==100?1:.5):0;
  var fill=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,
   StartPoint=new Point(11,0),EndPoint=new Point(11+width,0)};
  if(cfg.Integrated){
   fill.GradientStops.Add(new GradientStop(low,0));
   fill.GradientStops.Add(new GradientStop(accent,split));
  }
  if(limit>100){
   fill.GradientStops.Add(new GradientStop(yellow,split));
   fill.GradientStops.Add(new GradientStop(orange,(1+split)/2));
   fill.GradientStops.Add(new GradientStop(red,1));
  }
  fill.Freeze();slider.Foreground=fill;
  double f=Math.Min(1,Math.Max(0,(n-100.0)/Math.Max(1,limit-100)))*2;
  Color thumb=n<=100?Blend(low,accent,n/100.0):f<=1?Blend(yellow,orange,f):Blend(orange,red,f-1);
  slider.Background=new SolidColorBrush(thumb);
 }
 static void Preview(int n){
  meter.SetLevel(n);
  PaintVolume(n);
  int sys=cfg.Integrated&&dragging?Math.Min(100,n):master;
  double db=Gain(n);
  if(n==Level&&!dragging)db=current;
  Txt("value").Text=Master.Muted?P(0):Available?P(n):"—";
  Txt("value").Foreground=cfg.Paused||!Available?BrushOf("sub"):new SolidColorBrush(ReadingColor(Master.Muted?0:n));
  slider.Opacity=Master.Muted||cfg.Paused?.45:1;
  UI<Border>("marker").Opacity=Master.Muted?.32:.72;
  Txt("hint").Text=!Available?T("Ses aygıtı veya Peace profili okunamadı","Audio device or Peace profile unavailable"):
   (Master.Muted?T("Ses açılınca ","On unmute ")+P(n):"Windows "+(sys<0?"—":P(sys)))+"    ·    "+T("Kazanç ayarı ","Gain setting ")+Db(db);
  if(n>100&&!dragging&&!Master.Muted&&Available&&issues.ContainsKey("gain:"+ActiveKey))
   Txt("hint").Text=T("Hedef ","Target ")+P(n)+T(" · Yükseltme doğrulanamadı"," · Boost unverified");
  Txt("statusLabel").Text=cfg.Paused?T("Aktif et","Enable"):T("Pasife al","Pause");
  Tip("statusButton",PowerLabel());Pick(Btn("statusButton"),cfg.Paused);
  if(cfg.Paused)Txt("hint").Text=T("SoundBuff duraklatıldı","SoundBuff is paused");
  else if(!Master.Muted&&Available&&MaxLevel==100&&!linked)Txt("hint").Text=T("Windows sesi · Yükseltme için aygıtı kur","Windows volume · Set up boost for this device");
  UI<Border>("marker").Visibility=cfg.Integrated&&MaxLevel>100&&n!=100?Visibility.Visible:Visibility.Hidden;
 }
 static string VolumeSummary(){
  if(cfg.Paused)return PausedText()+"  ·  "+(master<0?"—":P(Master.Muted?0:master));
  if(Master.Muted)return P(0)+"  ·  "+T("Sessiz","Muted")+(Available?"  →  "+P(Level):"");
  return Available?P(Level)+"  ·  "+Db(current):T("Bağlantı yok","Unavailable");
 }
 static string MuteLabel(){return Master.Muted?T("Sesi aç","Unmute"):T("Sessize al","Mute");}
 static string pendingOutput;
 static int pendingLevel;
 static bool AskingToUnmute{get{return UI<Border>("unmuteDialog").Visibility==Visibility.Visible;}}
 static void EndPrompt(){
  UI<Border>("unmuteDialog").Visibility=Visibility.Collapsed;
  UI<Border>("pageBody").IsEnabled=true;
 }
 static void ResumeAudio(bool normal){
  if(!AskingToUnmute)return;
  EndPrompt();Refresh(true);
  if(!Master.Muted||!CanAdjust||pendingOutput!=ActiveKey||Level!=pendingLevel)return;
  if(normal){
   ApplyLevel(100,true);
   Refresh(true);
   if(!Master.Muted||!CanAdjust||pendingOutput!=ActiveKey||Percent(current)>100)return;
  }
  SetMuted(false);
 }
 static void ToggleMute(){
  if(busy||dragging||cfg.Paused)return;
  Refresh(false);
  if(master<0||AskingToUnmute)return;
  if(Master.Muted&&cfg.Warn&&Level>200){
   if(!w.IsVisible||w.WindowState==WindowState.Minimized||!w.IsActive)Open();
   else CloseQuick();
   pendingOutput=ActiveKey;pendingLevel=Level;
   Txt("resumeTitle").Text=T("Yüksek sesle devam edilsin mi?","Resume at high volume?");
   Txt("resumeHint").Text=T("Ses açıldığında "+P(Level)+" düzeyine dönecek. İstersen %100 ile başlayabilirsin.",
      "Unmuting will restore "+P(Level)+". You can start at 100% instead.");
   Btn("resumeCancel").Content=T("Vazgeç","Cancel");
   Btn("resumeKeep").Content=T("Aynı düzeyde aç","Keep level");
   Btn("resumeNormal").Content=T("%100 ile aç","Start at 100%");
   UI<Border>("pageBody").IsEnabled=false;
   UI<Border>("unmuteDialog").Visibility=Visibility.Visible;
   Btn("resumeCancel").Focus();return;
  }
  SetMuted(!Master.Muted);
 }
 static void SetMuted(bool requested){
  try{
   if(testing)Master.Muted=requested;
   else Master.Access(-1,deviceId,requested);
  }catch(Exception e){MessageBox.Show(T("Ses durumu değiştirilemedi. ","Could not change mute state. ")+e.Message,"SoundBuff");}
  Refresh(true);
 }
 static void Draw(){
  if(AskingToUnmute&&(!Master.Muted||!CanAdjust||pendingOutput!=ActiveKey||Level!=pendingLevel))EndPrompt();
  sync=true;
  try{
   SetLogo(Btn("power"));
   DrawGuard();
   if(soundTab&&UI<StackPanel>("options").IsVisible)DrawSound();
   MixerState();
   UpdateIcons();
   Tip("power",PowerLabel());
   Txt("muteIcon").Text=MiniSymbol(MiniAction.Mute);Txt("muteLabel").Text=MuteLabel();
   Btn("mute").IsEnabled=!cfg.Paused&&master>=0;
   Btn("mute").Background=BrushOf(Master.Muted?"muteFill":"chip");
   Btn("mute").Foreground=BrushOf(Master.Muted?"warn":"ink");
   Tip("mute",MuteLabel());
   slider.Maximum=MaxLevel==100?100:200;
   slider.IsEnabled=CanAdjust&&Min<MaxLevel;
   slider.Value=Position(Level);
   UpdateScale();

   Btn("minus").IsEnabled=CanAdjust&&Level>Min;
   Btn("plus").IsEnabled=CanAdjust&&Level<MaxLevel;
   Preview(Level);
   meter.Sync();
   if(panel!=null){panel.Update();if(floatingTab&&UI<Border>("floatPreview").IsVisible)PreviewFloating();}
   if(quick!=null&&quick.IsVisible)UpdateQuick();
   DrawRecording();
   if(tray!=null)tray.Text=TrayCaption();
  }finally{sync=false;}
 }
 static void ResetMixerView(){
  if(!appsTab&&micTab==RecordingMic)return;
  ShowApps(false,RecordingMic);
  UI<ScrollViewer>("home").ScrollToTop();
  UI<ScrollViewer>("appScroll").ScrollToTop();
 }
 static void RestoreHome(){
  ResetMixerView();
  if(UI<StackPanel>("options").Visibility==Visibility.Visible)Page(false);
 }
 const double DesignWidth=448,DesignHeight=672;
 static void FitWindow(Rect area){
  double scale=Math.Min(1,Math.Min(Math.Max(1,area.Width-16)/DesignWidth,Math.Max(1,area.Height-16)/DesignHeight));
  var root=(FrameworkElement)w.Content;
  root.Width=DesignWidth;root.Height=DesignHeight;
  root.LayoutTransform=scale<1?new ScaleTransform(scale,scale):Transform.Identity;
  w.Width=Math.Ceiling(DesignWidth*scale);w.Height=Math.Ceiling(DesignHeight*scale);
 }
 static void Open(){
  CloseQuick();
  if(panel!=null)panel.Dismiss();
  RestoreHome();
  if(!testing)FitWindow(SystemParameters.WorkArea);
  if(!w.IsVisible){
   var a=SystemParameters.WorkArea;
   w.Left=Math.Max(a.Left,a.Right-w.Width-18);w.Top=Math.Max(a.Top,a.Bottom-w.Height-16);
  }
  w.WindowState=WindowState.Normal;w.Show();if(w.ShowActivated)w.Activate();Refresh(false);
 }
 static bool FloatAllowed{get{return cfg.HideFloating==FloatRule.Never||cfg.HideFloating==FloatRule.WhenPaused&&!cfg.Paused;}}
 static bool CanFloat{get{return !AskingToUnmute&&FloatAllowed&&!exiting&&!menuOpen&&(!w.IsVisible||w.WindowState==WindowState.Minimized||!w.IsActive);}}
 static void Mini(){w.WindowState=WindowState.Minimized;}
 static void ToTray(){CancelCapture();EndPrompt();w.Hide();ResetMixerView();if(!exiting)panel.Reveal();}
 static void Quit(){
  if(take!=null||savingTake){quitAfterTake=true;StopRecording();return;}
  exiting=true;CloseQuick();w.Close();
 }
 static void Step(int delta){if(!busy){Refresh(false);ApplyLevel(Level+delta,false);}}
 static void ApplyLevel(int n,bool gainOnly){
  n=Math.Max(Min,Math.Min(MaxLevel,n));
  if(!CanAdjust||busy)return;
  int sys=cfg.Integrated&&!gainOnly?Math.Min(100,n):master;
  Commit(sys,Gain(n));
 }
 static bool ConfirmLevel(int n,bool rising){
  if(!cfg.Warn||n<=confirmed||!rising)return true;
  if(testing)throw new Exception("Unexpected warning");
  if(!w.IsVisible||w.WindowState==WindowState.Minimized||!w.IsActive)Open();
  string prompt=T("Yüksek ses işitmeye zarar verebilir ve sesi bozabilir. ","High volume can damage hearing and cause distortion. ")+P(n)+" ("+Db(Gain(n))+") "+T("uygulansın mı?","— continue?");
  if(MessageBox.Show(w,prompt,"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
  confirmed=n;
  return true;
 }
 static void Commit(int sys,double db){
  if(!CanAdjust||busy)return;
  int before=master;
  busy=true;
  try{
   if(!ConfirmLevel(Percent(db),db>current||(cfg.Integrated&&sys>master)))return;
   if(db==current&&(!cfg.Integrated||sys==master))return;
   if(HasApo&&ReadProfile()!=original)throw new Exception(T("Profil değişti.","Profile changed."));
   // Lower gain before raising master volume. Raise gain only after Windows accepts the new level.
   if(cfg.Integrated&&!testing){
    int live=SystemLevel();
    if(deviceId!=Master.Id||live!=master)throw new Exception(T("Windows ses ayarı değişti. Tekrar deneyin.","Windows volume changed. Try again."));
   }
   int requested=cfg.Integrated&&sys<100?sys:Percent(db);
   if(requested>Level)PollMixer(requested);
   if(db<current)WriteGain(db);
   if(cfg.Integrated&&sys!=master)SetSystem(sys);
   if(db>current){
    try{WriteGain(db);}catch{
     if(cfg.Integrated&&sys!=before)SetSystem(before);
     throw;
    }
   }

   if(cfg.Integrated)master=sys;
   if(cfg.HoldLevel&&!applyingSwitch){
    cfg.CommonLevel=cfg.Integrated&&sys<100?sys:Percent(db);Persist();
   }
   if(db==0)confirmed=200;
   issues.Remove("device:"+ActiveKey);
  }catch(Exception e){
   if(testing)throw;
   OutputError(ActiveKey,e.Message);
   Open();MessageBox.Show(w,e.Message,"SoundBuff");
  }finally{busy=false;Refresh(true);}
 }
 static void FinishSlider(){
  if(!dragging||busy)return;
  int n=At(slider.Value);dragging=false;ApplyLevel(n,false);
 }
 static void Bind(){
  ShowBrand(Txt("brandName"));BindConnections();
  w.SourceInitialized+=delegate{ApplyWindowIcons();};
  w.ContentRendered+=delegate{ApplyWindowIcons();};
  UI<Grid>("titleBar").MouseLeftButtonDown+=(s,e)=>{if(!e.Handled&&e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)w.DragMove();};
  Marquee(Btn("pickDevice"),UI<Grid>("pickClip"),Txt("pickLabel"));
  Btn("quit").Click+=delegate{ToTray();};
  w.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;ToTray();}};
  Btn("mini").Click+=BtnMini;
  Btn("power").Click+=delegate{TogglePower();};
  BindGuard();
  BindBalance();BindSound();
  BindMixer();BindMeter();BindMic();BindRecording();
  Btn("power").MouseEnter+=delegate{GlowLogo(true);};
  Btn("power").MouseLeave+=delegate{GlowLogo(false);};
  Btn("resumeCancel").Click+=delegate{EndPrompt();};
  Btn("resumeKeep").Click+=delegate{ResumeAudio(false);};
  Btn("resumeNormal").Click+=delegate{ResumeAudio(true);};
  Btn("mute").Click+=delegate{ToggleMute();};
  Btn("statusButton").Click+=delegate{TogglePower();};
  UI<CheckBox>("shareProfile").Click+=delegate{ChangeSharing(UI<CheckBox>("shareProfile").IsChecked==true);};

  Btn("settings").Click+=delegate{Page(!UI<StackPanel>("options").IsVisible);};
  Btn("checkUpdates").Click+=async delegate{await CheckUpdates();};
  Btn("back").Click+=delegate{if(section==Section.Connections)ConnectionBack();else Page(false);};
  Btn("recordingTab").Click+=delegate{section=Section.Recording;Page(true);};
  Btn("shortcutsTab").Click+=delegate{section=Section.Shortcuts;foregroundKeys=false;Page(true);};
  Btn("keyboardMode").Click+=delegate{foregroundKeys=false;UI<ScrollViewer>("settingsBody").ScrollToTop();Rows();};
  Btn("foregroundMode").Click+=delegate{foregroundKeys=true;UI<ScrollViewer>("settingsBody").ScrollToTop();Rows();};
  Btn("floatGeneralMode").Click+=delegate{miniButtons=false;Rows();};
  Btn("floatButtonsMode").Click+=delegate{miniButtons=true;Rows();};
  Btn("meterTab").Click+=delegate{section=Section.Meters;Page(true);};
  Btn("appTab").Click+=delegate{section=Section.App;Page(true);};
  Btn("soundTab").Click+=delegate{SoundPage(null);};
  Btn("floatTab").Click+=delegate{miniButtons=false;section=Section.Floating;Page(true);};
  w.PreviewMouseDown+=delegate{
   var field=System.Windows.Input.Keyboard.FocusedElement as TextBox;
   if(section==Section.Recording&&field!=null&&!field.IsMouseOver)Btn("recordingTab").Focus();
  };
  w.PreviewKeyDown+=(s,e)=>{
   if(HandleCapture(e))return;
   if(plan!=null&&!plan.Hidden&&!plan.Folded&&!(e.OriginalSource is TextBox)&&e.Key==System.Windows.Input.Key.Escape){CloseRecordingPlan();e.Handled=true;return;}
   if(e.Key!=System.Windows.Input.Key.Escape||e.OriginalSource is TextBox)return;
   if(AskingToUnmute)EndPrompt();
   else if(section==Section.Connections&&UI<StackPanel>("options").IsVisible)ConnectionBack();
   else if(appEditor!=null&&appEditor.ListOpen)appEditor.CloseList();
   else if(UI<Border>("appDetail").IsVisible)CloseAppDetail();
   else Page(UI<Grid>("management").IsVisible);
   e.Handled=true;
  };
  w.StateChanged+=delegate{if(exiting)return;if(w.WindowState==WindowState.Minimized){CancelCapture();EndPrompt();RestoreHome();panel.Reveal();}else panel.Dismiss();};
  w.Deactivated+=delegate{CancelCapture();if(appEditor!=null)appEditor.CloseList();};
  w.Closed+=delegate{StopHotkeys();StopMic();StopMixer();exiting=true;if(quick!=null)quick.Close();if(panel!=null)panel.Stop();if(recordIndicator!=null)recordIndicator.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}if(shellIcon!=null)shellIcon.Dispose();};
  VolumeHint.Bind(slider);
  slider.SizeChanged+=delegate{PaintVolume(At(slider.Value));UpdateScale();};
  slider.PreviewMouseLeftButtonDown+=delegate{dragging=true;};
  slider.ValueChanged+=delegate{if(sync)return;if(dragging)Preview(At(slider.Value));else ApplyLevel(At(slider.Value),false);};
  slider.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new System.Windows.Input.MouseButtonEventHandler(delegate{FinishSlider();}),true);
  slider.LostMouseCapture+=delegate{FinishSlider();};
  slider.MouseLeave+=delegate{if(dragging&&!slider.IsMouseCaptureWithin)FinishSlider();};
  w.Deactivated+=delegate{if(dragging){dragging=false;Draw();}};
  slider.PreviewMouseWheel+=(s,e)=>{e.Handled=true;Step(Math.Sign(e.Delta)*cfg.Step);};
  slider.PreviewKeyDown+=(s,e)=>{
   string key=e.Key.ToString();
   if(key=="Left"||key=="Down"||key=="Right"||key=="Up"){e.Handled=true;Step(key=="Left"||key=="Down"?-1:1);}
  };
  BindScaleLabel("minText",()=>Min);
  BindScaleLabel("halfText",()=>50);
  BindScaleLabel("midText",()=>100);
  BindScaleLabel("boostText",()=>BoostRaw(300));
  BindScaleLabel("maxText",()=>MaxLevel);
  Btn("minus").Click+=delegate{Step(-cfg.Step);};Btn("plus").Click+=delegate{Step(cfg.Step);};

  Btn("device").Click+=delegate{DeviceSettings(ActiveKey);};
  Btn("pickDevice").Click+=delegate{DevicePicker();};
  Btn("useDevice").Click+=delegate{
   var e=outputs.Find(x=>x.Id==editing);
   if(e!=null&&e.Online&&e.Id!=ActiveKey){SwitchOutput(e);Rows();}
  };
  Btn("setupDevices").Click+=delegate{Choose();};

  Btn("manageOutputs").Click+=delegate{Manage();};
  Btn("scanBack").Click+=delegate{Page(true);};
  Btn("rescan").Click+=delegate{ScanNow();};
  Btn("devicesTab").Click+=delegate{DeviceSettings(ActiveKey);};
  Btn("wizardBack").Click+=delegate{if(stage>0)SetStage(stage-1);else Page(false);};
  Btn("install").Click+=delegate{if(stage==0)SetStage(1);else SetupAction(stage==1);};
  Btn("finish").Click+=delegate{if(stage==0)SetupAction(false);else SetStage(2);};
 }
 static void BtnMini(object sender,RoutedEventArgs e){Mini();}
 static void Tray(){
  tray=new System.Windows.Forms.NotifyIcon{Icon=shellIcon};
  tray.MouseClick+=(s,e)=>{
   if(e.Button==System.Windows.Forms.MouseButtons.Left)Open();
   if(e.Button==System.Windows.Forms.MouseButtons.Right)ShowQuick();
  };
  tray.Visible=true;Draw();
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
  int ticks=0;timer.Tick+=delegate{if(!dragging&&!busy&&!exiting){Refresh(false);if(UI<Border>("balancePanel").IsVisible)ReadBalance();if(++ticks%5==0){Discover();if(UI<StackPanel>("setup").IsVisible)WizardLabels();}}};timer.Start();
 }
 [STAThread] static void Main(string[] args){
  try{
   testing=args.Contains("--test");
   if(!testing){
    bool first;
    showEvent=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\SesArti_Tray_V2",out first);
    if(!first){if(!args.Contains("--startup"))showEvent.Set();return;}
   }
   dir=testing?Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()):(string)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\EqualizerAPO","ConfigPath",null);
   if(dir==null)dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"EqualizerAPO","config");
   profile=Path.Combine(dir,"peace.txt");
   prefs=Path.Combine(testing?dir:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SesArti"),"preferences.xml");
   if(testing){
    Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"config.txt"),"Include: peace.txt");
    File.WriteAllText(profile,"Device: all\r\nChannel: all\r\nPreamp: 0.0 dB\r\n");
   }
   ReadSettings();
   var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
   using(var stream=typeof(Ses).Assembly.GetManifestResourceStream("ui.xaml"))w=(Window)XamlReader.Load(stream);
   app.Resources["soundMark"]=w.FindResource("soundMark");
   app.Resources["soundMarkSlots"]=w.FindResource("soundMarkSlots");
   app.SessionEnding+=delegate{if(take!=null)take.Stopping=true;ReleaseHold();StopMic();StopMixer();exiting=true;};
   app.MainWindow=w;slider=UI<Slider>("gain");
   Theme();Labels();Bind();Refresh(true);Discover();RenderDevices();panel=new FloatingPanel();
   if(!testing&&cfg.SharedSettings&&managed&&ready){
    try{StoreFilters();}catch(Exception ex){MessageBox.Show(ex.Message,"SoundBuff");}
   }

   w.Activated+=delegate{panel.Dismiss();Refresh(false);Discover();if(startWithWindows!=null&&startWithWindows.IsVisible)ReadStartup();};
   if(testing){Tests();return;}
   listener=System.Threading.ThreadPool.RegisterWaitForSingleObject(showEvent,delegate(object state,bool timed){w.Dispatcher.BeginInvoke(new Action(Open));},null,-1,false);
   Tray();StartHotkeys();panel.Start();UpdateIndicator();StartChrome();
   if(!cfg.SetupDone||args.Contains("--setup"))Choose();
   else if(args.Contains("--startup"))new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
   else {
    Open();
    if(args.Contains("--balance")||args.Contains("--sound"))SoundPage(null);
    if(args.Contains("--settings"))Page(true);
   }
   app.Run();
   StopChrome(false);listener.Unregister(null);showEvent.Dispose();
   if(restartAfterImport)System.Diagnostics.Process.Start(typeof(Ses).Assembly.Location,"--settings");
  }catch(Exception e){if(testing)File.WriteAllText("result.txt",e.ToString());else MessageBox.Show(e.Message,"SoundBuff");}
 }
}









