using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Ses {
 static FloatingPanel panel;

 sealed partial class FloatingPanel {
  internal readonly Window win;
  readonly Button less,more,expand,leftMini,rightMini;
  readonly DispatcherTimer timer=new DispatcherTimer();
  readonly Stopwatch clock=Stopwatch.StartNew();
  readonly HwndSource source;
  const int MarginRight=18,MarginBottom=16;
  long leftAt;
  int ticks,wheel;
  bool inside,active;
  Rect bounds;
  [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]
  static extern IntPtr GetStyle(IntPtr h,int index);
  [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]
  static extern IntPtr SetStyle(IntPtr h,int index,IntPtr style);

  Button previewLeft,previewRight,previewRead,previewLess,previewMore;
  internal void CreatePreview(Border host){
   if(host.Child==null){
    Window sample;
    using(var s=typeof(Ses).Assembly.GetManifestResourceStream("float.xaml"))sample=(Window)XamlReader.Load(s);
    var body=(Border)sample.Content;
    previewLeft=(Button)sample.FindName("leftMini");previewRight=(Button)sample.FindName("rightMini");
    previewRead=(Button)sample.FindName("expand");
    previewLess=(Button)sample.FindName("less");previewMore=(Button)sample.FindName("more");
    sample.Content=null;
    body.Resources=sample.Resources;body.Width=200;body.Height=60;
    body.HorizontalAlignment=HorizontalAlignment.Center;
    previewLess.IsHitTestVisible=previewRead.IsHitTestVisible=previewMore.IsHitTestVisible=false;
    previewLeft.Click+=delegate{EditPreviewButton(true);};
    previewRight.Click+=delegate{EditPreviewButton(false);};
    previewLeft.Focusable=previewRight.Focusable=true;
    host.Child=body;sample.Close();
   }
   ((Border)host.Child).Resources["card"]=BrushOf("bg");
   PreviewButton(previewLeft,cfg.LeftAction,T("Sol düğme","Left button"));
   PreviewButton(previewRight,cfg.RightAction,T("Sağ düğme","Right button"));
   previewRead.FontSize=expand.FontSize;previewRead.Content=expand.Content;SourceLabel(previewRead,(string)expand.Tag);previewRead.Foreground=expand.Foreground;
   previewLess.Visibility=previewMore.Visibility=less.Visibility;
   previewLess.IsEnabled=less.IsEnabled;previewMore.IsEnabled=more.IsEnabled;
   Grid.SetColumn(previewRead,Grid.GetColumn(expand));Grid.SetColumnSpan(previewRead,Grid.GetColumnSpan(expand));
  }
  void PreviewButton(Button button,MiniAction action,string label){
   MiniButton(button,action);
   // The preview edits the assignment even if the live command is unavailable.
   button.IsEnabled=true;
   string hint=label+" · "+ActionLabel(action)+T(" · Görevi değiştir"," · Change action");
   button.ToolTip=hint;
   System.Windows.Automation.AutomationProperties.SetName(button,hint);
  }
  internal FloatingPanel(){
   using(var s=typeof(Ses).Assembly.GetManifestResourceStream("float.xaml"))
    win=(Window)XamlReader.Load(s);
   less=(Button)win.FindName("less");
   more=(Button)win.FindName("more");
   expand=(Button)win.FindName("expand");
   leftMini=(Button)win.FindName("leftMini");
   rightMini=(Button)win.FindName("rightMini");
   BindMini(leftMini,()=>cfg.LeftAction);
   BindMini(rightMini,()=>cfg.RightAction);
   less.Click+=delegate{Adjust(-cfg.Step);};
   more.Click+=delegate{Adjust(cfg.Step);};
   expand.Click+=delegate{if(moved)return;if(cfg.Paused)TogglePower();else Open();};
   expand.PreviewMouseLeftButtonDown+=delegate{anchor=CursorPoint();origin=bounds.TopLeft;moved=false;};
   expand.PreviewMouseMove+=delegate{
    if(!cfg.Manual||!expand.IsMouseCaptured||Mouse.LeftButton!=MouseButtonState.Pressed)return;
    Vector delta=CursorPoint()-anchor;
    if(!moved&&delta.Length<5)return;
    moved=true;Move(origin+delta);
   };
   expand.LostMouseCapture+=delegate{if(moved)Persist();};
   expand.PreviewMouseLeftButtonUp+=delegate{
    if(!moved)return;
    expand.ReleaseMouseCapture();
    win.Dispatcher.BeginInvoke(new Action(delegate{moved=false;}));
   };
   var handle=new WindowInteropHelper(win).EnsureHandle();
   source=HwndSource.FromHwnd(handle);
   // A tool window can receive clicks without taking focus from the player.
   SetStyle(handle,-20,new IntPtr(GetStyle(handle,-20).ToInt64()|0x08000080L));
   source.AddHook(Hook);
   Place(SystemParameters.WorkArea);
   timer.Interval=TimeSpan.FromMilliseconds(65);
   timer.Tick+=delegate{Poll();};
   ThemePanel();Update();
  }

  Point anchor,origin;
  bool moved,dimmed;
  Point CursorPoint(){
   var p=System.Windows.Forms.Cursor.Position;
   return source.CompositionTarget.TransformFromDevice.Transform(new Point(p.X,p.Y));
  }
  internal void ThemePanel(){
   foreach(string key in new[]{"card","edge","ink","chip","accent","onAccent","hover","miniHover"})win.Resources[key]=BrushOf(key);
   System.Windows.Automation.AutomationProperties.SetName(less,T("Ses azalt","Decrease volume"));
   System.Windows.Automation.AutomationProperties.SetName(more,T("Ses artır","Increase volume"));
   System.Windows.Automation.AutomationProperties.SetName(expand,cfg.Paused?PowerLabel():T("Pencereyi aç","Open window"));
   if(cfg.Paused){
    win.Resources["card"]=cfg.Light?Brushes.WhiteSmoke:Brushes.DimGray;
    win.Resources["edge"]=Brushes.DarkGray;
    win.Resources["ink"]=cfg.Light?Brushes.DimGray:Brushes.WhiteSmoke;
    win.Resources["accent"]=cfg.Light?Brushes.Black:Brushes.White;
   }
  }
  internal void Move(Point p){
   if(!cfg.Manual)return;
   cfg.Positioned=true;cfg.X=p.X;cfg.Y=p.Y;
   Place(SystemParameters.WorkArea);
   cfg.X=bounds.Left;cfg.Y=bounds.Top;
  }
  internal void Place(Rect work){
   workArea=work;
   double x=cfg.Positioned?cfg.X:work.Right-win.Width-MarginRight;
   double y=cfg.Positioned?cfg.Y:work.Bottom-win.Height-MarginBottom;
   bounds=new Rect(Math.Max(work.Left,Math.Min(work.Right-win.Width,x)),Math.Max(work.Top,Math.Min(work.Bottom-win.Height,y)),win.Width,win.Height);
   win.Left=bounds.X;win.Top=bounds.Y;
   if(FlyoutOpen)PositionFlyout();
  }
  internal void Start(){timer.Start();}
  internal void Stop(){timer.Stop();if(mixWin!=null)mixWin.Close();source.RemoveHook(Hook);win.Close();}
  MiniTarget Destination(Button button,MiniAction action){
   return ResolveTarget(action,button==leftMini||button==previewLeft?cfg.LeftDouble:cfg.RightDouble);
  }
  void BindMini(Button button,Func<MiniAction> assigned){
   // Flyouts can open immediately. Defer a conflicting action (especially
   // quit) until Windows' double-click interval expires.
   var wait=new DispatcherTimer();
   MiniAction pending=MiniAction.None;
   wait.Tick+=delegate{
    wait.Stop();
    if(assigned()==pending)RunMini(pending);
   };
   win.IsVisibleChanged+=delegate{if(!win.IsVisible)wait.Stop();};
   bool twice=false;
   button.PreviewMouseLeftButtonDown+=(sender,e)=>{
    twice=e.ClickCount==2;
    if(twice)wait.Stop();
   };
   button.Click+=delegate{
    var action=assigned();
    var target=Destination(button,action);
    bool jump=twice;twice=false;
    if(target!=MiniTarget.None&&jump){OpenTarget(target);return;}
    if(target!=MiniTarget.None&&action!=MiniAction.Device&&action!=MiniAction.Mixer&&
       !(action==MiniAction.Settings&&target==MiniTarget.Settings)){
     pending=action;
     wait.Interval=TimeSpan.FromMilliseconds(System.Windows.Forms.SystemInformation.DoubleClickTime);
     wait.Start();return;
    }
    RunMini(action);
   };
  }
  void OpenTarget(MiniTarget target){
   if(!CanFloat||cfg.Paused||busy||!win.IsVisible||target==MiniTarget.None)return;
   Open();
   switch(target){
    case MiniTarget.General:Page(false);break;
    case MiniTarget.Mixer:Page(false);ShowApps(true);break;
    case MiniTarget.Devices:DeviceSettings(ActiveKey);break;
    case MiniTarget.Sound:SoundPage(null);break;
    case MiniTarget.Floating:miniButtons=false;section=Section.Floating;Page(true);break;
    case MiniTarget.Settings:section=Section.App;Page(true);break;
   }
  }
  void RunMini(MiniAction action){
   if(!CanFloat||cfg.Paused||busy||!win.IsVisible)return;
   switch(action){
    case MiniAction.Settings:OpenTarget(MiniTarget.Settings);return;
    case MiniAction.Pin:cfg.Manual=!cfg.Manual;break;
    case MiniAction.Mute:ToggleMute();return;
    case MiniAction.Microphone:RunShortcut("microphone");Update();return;
    case MiniAction.RecordOutput:RunShortcut("recordOutput");return;
    case MiniAction.RecordMic:RunShortcut("recordMic");return;
    case MiniAction.Device:
    case MiniAction.Mixer:ToggleFlyout(action);return;
    case MiniAction.Pause:TogglePower();return;
    case MiniAction.Hide:cfg.HideFloating=FloatRule.Always;break;
    case MiniAction.Exit:Quit();return;
    default:return;
   }
   Persist();Update();
   if(floatingTab&&UI<StackPanel>("options").IsVisible)Rows();
  }
  void MiniButton(Button button,MiniAction action){
   bool hidden=cfg.Paused||action==MiniAction.None;
   button.Visibility=hidden?Visibility.Collapsed:Visibility.Visible;
   if(hidden)return;
   bool recorder=action==MiniAction.RecordOutput||action==MiniAction.RecordMic;
   bool active=recorder&&take!=null&&take.Mic==(action==MiniAction.RecordMic);
   string key=action.ToString()+MiniSymbol(action)+MiniAngle(action)+(active?"stop":"");
   if(!key.Equals(button.Tag)){
    button.Tag=key;
    button.Content=ActionGlyph(action,true);
   }
   string hint=ActionLabel(action);
   bool selected=action==MiniAction.Pin&&!cfg.Manual||action==flyout;
   bool warning=action==MiniAction.Mute&&Master.Muted||action==MiniAction.Microphone&&micState!=null&&micState.Muted;
   button.IsEnabled=action!=MiniAction.Mute||master>=0;
   if(recorder){
    button.IsEnabled=!savingTake&&(take==null||active&&!take.Stopping);
    hint=active?T("Kaydı bitir","Stop recording"):take!=null?T("Önce süren kaydı bitir.","Finish the active recording first."):
     action==MiniAction.RecordMic?T("Kayıt için mikrofon seç","Choose recording microphone"):T("Kayıt için ses kaynağı seç","Choose recording sources");
    ToolTipService.SetShowOnDisabled(button,true);
   }
   if(action==MiniAction.Pin)hint=cfg.Manual?T("Konumu sabitle","Lock position"):T("Sabitlemeyi kaldır","Unlock position");
   if(action==MiniAction.Mute)hint=MuteLabel();
   if(action==MiniAction.Microphone){
    button.IsEnabled=micState!=null&&!TalkArmed&&holding==null;
    hint=TalkArmed?T("Bas-konuş etkin","Push-to-talk active"):micState==null?T("Mikrofon bulunamadı","No microphone"):
     micState.Muted?T("Mikrofonu aç","Unmute microphone"):T("Mikrofonu kapat","Mute microphone");
    ToolTipService.SetShowOnDisabled(button,true);
   }
   var target=Destination(button,action);
   if(target!=MiniTarget.None)hint+=T("\nÇift tıkla · ","\nDouble-click · ")+TargetLabel(target);
   button.ToolTip=hint;
   System.Windows.Automation.AutomationProperties.SetName(button,hint);
   button.Background=BrushOf(active?"minusFill":action==MiniAction.Exit?"miniExit":warning?"miniMute":selected?"miniActive":"miniFill");
   button.Foreground=BrushOf(recorder?"minusInk":"ink");
  }
  static void SourceLabel(Button b,string value){
   if((string)b.Tag==value)return;
   b.Tag=value;b.ApplyTemplate();
   var clip=(Grid)b.Template.FindName("labelClip",b);
   var text=(TextBlock)b.Template.FindName("labelText",b);
   if(clip==null||text==null)return;
   clip.Width=double.NaN;text.Width=double.NaN;text.Margin=new Thickness(0);
   text.RenderTransform=Transform.Identity;
   if(take==null)return;
   double full=Math.Ceiling(new FormattedText(value,inv,FlowDirection.LeftToRight,
    new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),12,Brushes.White,
    VisualTreeHelper.GetDpi(text).PixelsPerDip).Width)+2;
   if(full<=66)return;
   clip.Width=66;text.Width=full;text.Margin=new Thickness(0,0,66-full,0);
   var slide=new TranslateTransform();text.RenderTransform=slide;
   var frames=new DoubleAnimationUsingKeyFrames{RepeatBehavior=RepeatBehavior.Forever};
   double seconds=.7+(full-66)/30;
   frames.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.FromSeconds(.7)));
   frames.KeyFrames.Add(new LinearDoubleKeyFrame(66-full,TimeSpan.FromSeconds(seconds)));
   frames.KeyFrames.Add(new LinearDoubleKeyFrame(66-full,TimeSpan.FromSeconds(seconds+.8)));
   slide.BeginAnimation(TranslateTransform.XProperty,frames);
  }
  internal void UpdateRecordingReadout(){
   expand.FontSize=take.ElapsedText.Length>5?16:20;
   expand.Content=take.ElapsedText;
   SourceLabel(expand,(take.Paused?"Ⅱ  ":"")+take.Caption);
   if(previewRead!=null){
    previewRead.FontSize=expand.FontSize;previewRead.Content=expand.Content;SourceLabel(previewRead,(string)expand.Tag);
   }
  }
  internal void UpdateRecording(){
   Update();
   if(floatingTab&&UI<Border>("floatPreview").IsVisible)PreviewFloating();
  }
  internal void Update(){
   ((Border)win.Content).BorderBrush=take==null?(Brush)win.Resources["edge"]:recordingRed;
   if(!FloatAllowed)Dismiss();
   if(FlyoutOpen&&(cfg.Paused||cfg.LeftAction!=flyout&&cfg.RightAction!=flyout))CloseFlyout();
   if((less.Visibility==Visibility.Collapsed)!=cfg.Paused)ThemePanel();
   less.Visibility=more.Visibility=cfg.Paused?Visibility.Collapsed:Visibility.Visible;
   Grid.SetColumn(expand,cfg.Paused?0:1);
   Grid.SetColumnSpan(expand,cfg.Paused?3:1);
   MiniButton(leftMini,cfg.LeftAction);
   MiniButton(rightMini,cfg.RightAction);
   if(take!=null)UpdateRecordingReadout();
   else{
    expand.FontSize=20;
    expand.Content=cfg.Paused?T("Etkinleştir","Enable"):Master.Muted?P(0):Available?P(Level):"—";
    SourceLabel(expand,cfg.Paused?PausedText():Master.Muted?(Available?"→ "+P(Level):T("Sessiz","Muted")):Available?Db(current):T("Profil","Profile"));
   }
   expand.Foreground=cfg.Paused?(cfg.Light?Brushes.DimGray:Brushes.Gainsboro):BrushOf(!Master.Muted&&linked&&Available?"accent":"warn");
   less.IsEnabled=CanAdjust&&Level>Min;
   more.IsEnabled=CanAdjust&&Level<MaxLevel;
  }
  void Adjust(int delta){if(!busy&&CanFloat&&!cfg.Paused)Step(delta);}
  internal void Scroll(int delta){
   wheel+=delta;
   int steps=wheel/120;wheel%=120;
   if(steps!=0)Adjust(steps*cfg.Step);
  }
  IntPtr Hook(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(msg==0x20){handled=true;return new IntPtr(3);}
   if(msg==0x20A && win.IsVisible){
    int delta=unchecked((short)(wp.ToInt64()>>16));
    handled=true;
    win.Dispatcher.BeginInvoke(new Action(delegate{Scroll(delta);}));
   }
   return IntPtr.Zero;
  }
  void Poll(){
   if(!CanFloat||busy||exiting){Dismiss();return;}
   if(++ticks>=15){Place(SystemParameters.WorkArea);ticks=0;}
   if(FlyoutOpen){
    if(GetAsyncKeyState(0x1B)<0||MouseDownNow()&&!OverFlyout(CursorPoint())&&!bounds.Contains(CursorPoint())&&!mixWin.IsMouseCaptureWithin)CloseFlyout();
    else if(mixWin.IsMouseCaptureWithin)return;
   }
   if(!win.IsMouseCaptureWithin)Sample(CursorPoint(),clock.ElapsedMilliseconds);
  }
  void Fade(double target,int ms){
   double from=win.Opacity;
   win.BeginAnimation(Window.OpacityProperty,null);
   win.Opacity=target;
   win.BeginAnimation(Window.OpacityProperty,new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop});
  }
  internal void Reveal(){
   if(!CanFloat){Dismiss();return;}
   if(!testing)Place(SystemParameters.WorkArea);
   active=inside=true;dimmed=false;
   win.BeginAnimation(Window.OpacityProperty,null);win.Opacity=1;win.Show();
  }
  internal void Dismiss(){
   CloseFlyout();
   if(!active)return;
   active=inside=dimmed=false;wheel=0;
   win.Hide();win.BeginAnimation(Window.OpacityProperty,null);win.Opacity=0;
  }
  internal void Sample(Point pt,long now){
   if(!CanFloat){Dismiss();return;}
   double dx=Math.Max(0,Math.Abs(pt.X-(bounds.Left+bounds.Width/2))-(bounds.Width-bounds.Height)/2);
   double dy=pt.Y-(bounds.Top+bounds.Height/2);
   bool hit=dx*dx+dy*dy<=bounds.Height*bounds.Height/4||OverFlyout(pt);
   if(hit){
    if(inside||(!testing&&!active&&Mouse.LeftButton==MouseButtonState.Pressed))return;
    inside=true;dimmed=false;
    if(!active){active=true;win.Opacity=0;win.Show();}
    Fade(1,110);if(FlyoutOpen)mixWin.Opacity=1;return;
   }
   if(!active)return;
   if(inside){inside=false;leftAt=now;wheel=0;}
   if(cfg.Hide>=0&&now-leftAt>=cfg.Hide*1000){Dismiss();return;}
   if(!dimmed&&cfg.Dim>=0&&now-leftAt>=cfg.Dim*1000){dimmed=true;Fade(cfg.Opacity/100.0,150);if(FlyoutOpen)mixWin.Opacity=cfg.Opacity/100.0;}
  }
  void PanelShot(string filename){
   var root=(FrameworkElement)win.Content;
   root.Measure(new Size(win.Width,win.Height));
   root.Arrange(new Rect(0,0,win.Width,win.Height));
   root.UpdateLayout();
   foreach(Button button in new[]{leftMini,rightMini,less,more})CheckPathCenter(button);
   CheckRenderScales(root);
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.Width,(int)win.Height,96,96,PixelFormats.Pbgra32);
   bmp.Render(root);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using(var file=System.IO.File.Create(filename+".png"))png.Save(file);
  }
  internal void Check(){
   Assert(cfg.LeftAction==MiniAction.Device&&cfg.RightAction==MiniAction.Mixer,"default mini buttons");
   var mute=leftMini;var pin=rightMini;
   var area=new Rect(-15000,-15000,800,600);Place(area);
   Point center=new Point(area.Right-MarginRight-win.Width/2,area.Bottom-46),away=area.TopLeft;
   Sample(away,0);Assert(!win.IsVisible,"initial");
   Assert(cfg.HideFloating==FloatRule.WhenPaused,"default float setting");
   cfg.HideFloating=FloatRule.Always;
   Reveal();Sample(center,5);Assert(!win.IsVisible,"always off");
   cfg.HideFloating=FloatRule.WhenPaused;
   TogglePower();Reveal();Sample(center,10);
   Assert(cfg.Paused&&!win.IsVisible,"hide when paused");CheckIcon("pausedIcon",true);
   cfg.HideFloating=FloatRule.Never;Persist();ReadSettings();Update();Reveal();
   Assert(win.IsVisible&&Grid.GetColumnSpan(expand)==3&&less.Visibility==Visibility.Collapsed&&pin.Visibility==Visibility.Collapsed&&mute.Visibility==Visibility.Collapsed,"paused click area");
   PanelShot("floatPaused");
   expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!cfg.Paused&&!w.IsVisible&&Level==100&&Grid.GetColumnSpan(expand)==1,"float resume");
   CheckIcon("resumedIcon",false);Dismiss();cfg.HideFloating=FloatRule.WhenPaused;
   Sample(center,100);Assert(win.IsVisible,"hover");
   more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(Level==110,"more");
   PanelShot("floatActive");CheckIconCenters(leftMini.Style);
   CheckOutputFlyout(center);
   CheckMiniNavigation();
   CheckMixer(center,away);
   Assert(win.Width==200&&win.Height==60,"compact panel");
   var surface=(FrameworkElement)win.Content;
   foreach(var button in new[]{less,more,expand,mute,pin}){
    var pt=button.TranslatePoint(new Point(button.ActualWidth/2,button.ActualHeight/2),surface);
    var hit=surface.InputHitTest(pt) as DependencyObject;
    Assert(hit==button||button.IsAncestorOf(hit),"click target "+button.Name);
   }
   foreach(var pair in new[]{new[]{less,mute},new[]{more,pin}}){
    var disc=(Border)pair[0].Template.FindName("circle",pair[0]);
    var mini=pair[1];
    var a=disc.TranslatePoint(new Point(disc.ActualWidth/2,disc.ActualHeight/2),surface);
    var b=mini.TranslatePoint(new Point(mini.ActualWidth/2,mini.ActualHeight/2),surface);
    Assert(Math.Abs(a.X-b.X)==20&&a.Y-b.Y==14&&disc.ActualWidth==42&&disc.ActualHeight==42&&mini.ActualWidth==26,"centered larger step buttons keep shortcut positions");
    var face=(System.Windows.Shapes.Ellipse)mini.Template.FindName("disc",mini);
    Assert(face.Stroke==null&&face.Fill!=BrushOf("card")&&face.Fill!=BrushOf("chip"),"distinct solid shortcuts");
   }
   foreach(var step in new[]{less,more}){
    var circle=(Border)step.Template.FindName("circle",step);
    var tint=(Border)step.Template.FindName("tint",step);
    Assert(circle.Child==tint&&!tint.IsHitTestVisible&&tint.Opacity==0&&tint.Effect==null&&circle.Effect==null,"flat hover tint inside button");
    tint.Opacity=.20;
    PanelShot(step==less?"floatMinusHover":"floatPlusHover");
    Assert(circle.Background==step.Background&&circle.BorderThickness==new Thickness(0)&&tint.RenderSize==circle.RenderSize&&tint.CornerRadius==circle.CornerRadius,"hover stays within circle without border");
    tint.Opacity=0;
   }
   expand.Content=P(1000);expand.Tag=Db(20);PanelShot("floatMax");
   var reading=(TextBlock)expand.Template.FindName("reading",expand);
   Assert(reading.TranslatePoint(new Point(),surface).X>=mute.TranslatePoint(new Point(mute.ActualWidth,0),surface).X&&
    reading.TranslatePoint(new Point(reading.ActualWidth,0),surface).X<=pin.TranslatePoint(new Point(),surface).X,"percentage clearance");
   Update();
   mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Master.Muted&&Level==110&&expand.Content.ToString()==P(0),"float mute");
   PanelShot("floatMuted");
   mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!Master.Muted&&Level==110&&expand.Content.ToString()==P(110),"float unmute");
   pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadSettings();
   Assert(cfg.Manual&&pin.Background==BrushOf("miniFill"),"float unlock");
   PanelShot("floatUnlocked");
   pin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadSettings();
   Assert(!cfg.Manual&&pin.Background==BrushOf("miniActive"),"float lock");
   cfg.LeftAction=MiniAction.Pin;cfg.RightAction=MiniAction.Mute;Persist();cfg=new Preferences();ReadSettings();Update();
   Assert(cfg.LeftAction==MiniAction.Pin&&cfg.RightAction==MiniAction.Mute,"saved assignments");
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Master.Muted&&rightMini.ToolTip.ToString()==MuteLabel(),"mute reassigned to right");
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(cfg.Manual&&leftMini.Background==BrushOf("miniFill"),"pin reassigned to left");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var recordingInput=new Endpoint{Id="sim",Name="Mikrofon",Driver="USB Audio",Online=true};
   inputs.Add(recordingInput);
   micState=new MicState{Path=CapturePrefix+"sim",Level=63};
   cfg.LeftAction=MiniAction.Microphone;Update();
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(micState.Muted&&leftMini.Background==BrushOf("miniMute"),"floating mic mute");
   PanelShot("floatMic");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!micState.Muted,"floating mic restored");
   cfg.LeftAction=MiniAction.RecordOutput;cfg.RightAction=MiniAction.RecordMic;Persist();ReadSettings();Update();
   PanelShot("floatRecordButtons");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(take==null&&plan.Output,"float prepares audio");ConfirmRecording();
   Assert(take!=null&&!take.Mic&&!rightMini.IsEnabled&&leftMini.IsEnabled,"floating output recording");
   ShowRecordingProgress(new TimeSpan(0,1,23),83*192000L+44);PanelShot("floatOutputRecord");
   Assert(expand.Content.ToString()=="01:23"&&expand.Tag.ToString()==take.Caption&&!String.IsNullOrEmpty(take.Caption),"floating recording clock and source");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(take.Stopping,"floating record toggle stops output");take=null;RefreshRecordingControls();
   Assert(expand.Content.ToString()==P(Level),"floating volume restored");
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(take==null&&plan.Input,"float prepares mic");ConfirmRecording();
   Assert(RecordingMic&&!leftMini.IsEnabled&&rightMini.IsEnabled,"floating mic recording");
   ShowRecordingProgress(new TimeSpan(1,23,45),5025*192000L+44);PanelShot("floatMicRecord");
   Assert(expand.Content.ToString()=="1:23:45"&&reading.ActualWidth<74,"hour display fits between buttons");
   RunShortcut("recordMic");Assert(take.Stopping,"stop mic from hotkey");take=null;RefreshRecordingControls();
   inputs.Remove(recordingInput);micState=null;
   cfg.LeftAction=MiniAction.None;cfg.RightAction=MiniAction.Mute;Update();
   Assert(leftMini.Visibility==Visibility.Collapsed&&rightMini.IsVisible&&win.IsVisible,"hide left only");
   cfg.RightAction=MiniAction.None;Update();
   Assert(!leftMini.IsVisible&&!rightMini.IsVisible&&more.IsVisible&&less.IsVisible,"hide both");
   PanelShot("floatNone");
   cfg.LeftAction=MiniAction.Pause;cfg.RightAction=MiniAction.Exit;cfg.HideFloating=FloatRule.Never;Update();
   PanelShot("floatPower");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(cfg.Paused&&!leftMini.IsVisible&&!rightMini.IsVisible&&win.IsVisible,"mini pause");
   expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!cfg.Paused&&Level==110&&rightMini.IsVisible,"resume mini actions");
   cfg.RightAction=MiniAction.Hide;Update();PanelShot("floatHide");
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadSettings();
   Assert(!win.IsVisible&&!exiting&&cfg.HideFloating==FloatRule.Always,"disable floating without quitting");
   cfg.HideFloating=FloatRule.WhenPaused;cfg.LeftAction=MiniAction.Mute;cfg.RightAction=MiniAction.Pin;
   Persist();Update();Sample(center,150);
   Scroll(60);Scroll(60);Assert(Level==120,"wheel");
   less.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(Level==110,"less");
   Scroll(-120);Assert(Level==100,"reverse");
   Sample(away,200);Assert(dimmed,"opacity");
   Sample(away,10199);Assert(win.IsVisible,"timeout early");
   Sample(center,10200);Sample(center,25000);Assert(win.IsVisible&&!dimmed,"re-entry");
   Sample(away,26000);Sample(away,36000);Assert(!win.IsVisible,"timeout");
   Sample(center,37000);Assert(win.IsVisible,"reveal");
   expand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!win.IsVisible&&w.IsVisible,"expand");
   Btn("mini").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(w.IsVisible&&w.WindowState==WindowState.Minimized&&win.IsVisible,"minimize to taskbar");
   Adjust(10);Assert(Level==110,"adjust while minimized");Adjust(-10);
   Open();Assert(w.WindowState==WindowState.Normal&&!win.IsVisible,"restore from taskbar");
   Btn("quit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!w.IsVisible&&!exiting&&win.IsVisible,"hide to tray");
   cfg.Dim=3;cfg.Hide=5;Sample(away,40000);Sample(away,42999);Assert(!dimmed,"delay");
   Sample(away,43000);Assert(dimmed,"3s");
   Sample(away,45000);Assert(!win.IsVisible,"5s");
   cfg.Dim=-1;cfg.Hide=-1;Sample(center,46000);Sample(away,47000);Sample(away,80000);
   Assert(!dimmed&&win.IsVisible,"never");
   cfg.Hide=0;Sample(away,80001);Assert(!win.IsVisible,"immediate");
   cfg.Manual=true;Move(new Point(125,120));cfg.Manual=false;Move(new Point(500,320));
   Assert(bounds.X==125&&bounds.Y==120,"pin");
  }
  void FlyoutShot(string name){
   win.UpdateLayout();mixWin.UpdateLayout();
   var drawing=new DrawingVisual();
   using(var canvas=drawing.RenderOpen()){
    canvas.DrawRectangle(new VisualBrush((Visual)mixWin.Content),null,new Rect(0,0,mixWin.Width,mixWin.Height));
    canvas.DrawRectangle(new VisualBrush((Visual)win.Content),null,new Rect(bounds.Left-mixWin.Left,bounds.Top-mixWin.Top,win.Width,win.Height));
   }
   var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)mixWin.Width,(int)(bounds.Bottom-mixWin.Top),96,96,PixelFormats.Pbgra32);
   image.Render(drawing);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
   png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
   using(var f=System.IO.File.Create(name+".png"))png.Save(f);
  }
  void CheckOutputFlyout(Point center){
   var saved=outputs;
   outputs=MenuSamples();
   testOutputRequest=null;
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(FlyoutOpen&&!MixerOpen&&mixList.Children.Count==3&&!mixWin.IsActive,"output flyout, online only");
   Sample(new Point(center.X,bounds.Top-2),101);
   Sample(new Point(center.X,mixWin.Top+15),102);
   Assert(win.IsVisible&&mixWin.IsVisible&&!dimmed,"hover through gap");
   FlyoutShot("floatOutputs");
   ((Button)mixList.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!FlyoutOpen&&testOutputRequest=="headset"&&!w.IsVisible,"floating selection without opening main");
   testOutputRequest=null;
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   outputs[2].Online=false;
   ((Button)mixList.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(testOutputRequest==null&&!FlyoutOpen,"reject disconnected target");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(MixerOpen&&mixList.Children.Count==compactRows.Count,"mixer replaces outputs");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(!MixerOpen&&mixList.Children.Count==2,"outputs replace mixer");
   outputs.Clear();RefreshOutputs();
   Assert(mixList.Children.Count==1&&mixList.Children[0] is TextBlock,"empty list");
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   outputs=saved;
   cfg.RightAction=MiniAction.Device;cfg.LeftAction=MiniAction.Mixer;Update();
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(flyout==MiniAction.Device,"device on right");
   cfg.RightAction=MiniAction.Mixer;cfg.LeftAction=MiniAction.Mute;Update();
   Assert(!FlyoutOpen,"close after reassignment");cfg.LeftAction=MiniAction.Device;Update();
  }
  void CheckMiniNavigation(){
   // Feed the WPF click count to the same handlers used by either shortcut.
   Action<Button,int> click=(button,count)=>{
    var down=new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
     RoutedEvent=UIElement.PreviewMouseLeftButtonDownEvent};
    typeof(MouseButtonEventArgs).GetProperty("ClickCount").SetValue(down,count,null);
    button.RaiseEvent(down);
    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   };
   click(leftMini,1);
   Assert(flyout==MiniAction.Device&&!w.IsVisible,"first click opens output picker");
   click(leftMini,2);
   Assert(!FlyoutOpen&&!win.IsVisible&&w.IsVisible&&devicesTab&&UI<StackPanel>("options").IsVisible&&editing==ActiveKey,"jump to device settings");
   Mini();click(rightMini,1);
   Assert(MixerOpen&&w.WindowState==WindowState.Minimized,"single click keeps main minimized");
   click(rightMini,2);
   Assert(!FlyoutOpen&&!win.IsVisible&&w.WindowState==WindowState.Normal&&appsTab&&UI<Grid>("appVolume").IsVisible,"jump to full mixer");
   ToTray();cfg.LeftAction=MiniAction.Mixer;cfg.RightAction=MiniAction.Settings;Update();
   Persist();ReadSettings();
   Assert(cfg.RightAction==MiniAction.Settings&&rightMini.Content is System.Windows.Shapes.Path,"settings shortcut saved");
   PanelShot("floatSettingsShortcut");
   click(leftMini,1);click(leftMini,2);
   Assert(appsTab&&!FlyoutOpen&&w.IsVisible,"swapped mixer shortcut");
   ToTray();click(rightMini,1);
   Assert(section==Section.App&&UI<StackPanel>("options").IsVisible&&!appsTab&&!win.IsVisible,"settings shortcut opens app settings");
   section=Section.Floating;Page(true);Shot("floatShortcutOptions");
   Page(false);ToTray();
   cfg.LeftAction=MiniAction.Mute;cfg.RightAction=MiniAction.Pin;Update();
   bool muted=Master.Muted,manual=cfg.Manual;
   click(leftMini,1);click(leftMini,2);
   click(rightMini,1);click(rightMini,2);
   Assert(!w.IsVisible&&win.IsVisible&&Master.Muted==muted&&cfg.Manual==manual,"mute and pin stay on floating panel");
   cfg.LeftAction=MiniAction.Exit;cfg.LeftDouble=MiniTarget.Sound;
   cfg.RightAction=MiniAction.Device;cfg.RightDouble=MiniTarget.Floating;
   Persist();ReadSettings();Update();
   Assert(cfg.LeftDouble==MiniTarget.Sound&&cfg.RightDouble==MiniTarget.Floating,"double click choices saved separately");
   click(leftMini,1);Assert(!exiting&&!w.IsVisible,"wait for second click before destructive single action");
   click(leftMini,2);Assert(!exiting&&soundTab&&UI<StackPanel>("options").IsVisible,"custom left double click");
   ToTray();click(rightMini,1);click(rightMini,2);
   Assert(floatingTab&&UI<StackPanel>("options").IsVisible&&!FlyoutOpen,"custom right double click");
   Page(false);ToTray();cfg.RightDouble=MiniTarget.None;Update();
   click(rightMini,1);click(rightMini,2);Assert(!w.IsVisible&&!FlyoutOpen,"disable double navigation");
   cfg.LeftDouble=cfg.RightDouble=MiniTarget.Auto;
   cfg.LeftAction=MiniAction.Device;cfg.RightAction=MiniAction.Mixer;section=Section.App;Update();
  }
  void CheckMixer(Point center,Point away){
   int hide=cfg.Hide;
   cfg.Hide=0;cfg.RightAction=MiniAction.Mixer;Persist();ReadSettings();Update();
   Assert(cfg.RightAction==MiniAction.Mixer&&rightMini.Content is System.Windows.Shapes.Path,"mixer action persisted");
   var a=new SoundSession{Output=ActiveKey,Key="test-browser",Name="Google Chrome",Playing=true,Level=85,Path=@"C:\Program Files\Google\Chrome\Application\chrome.exe"};
   var b=new SoundSession{Output=ActiveKey,Key="test-player",Name="VLC media player",Playing=true,Level=55,Path=@"C:\Program Files\VideoLAN\VLC\vlc.exe"};
   var prior=lastSessions;
   lastSessions=new System.Collections.Generic.List<SoundSession>{a,b,a,
    new SoundSession{Output=ActiveKey,Key="system",Playing=true},
    new SoundSession{Output=ActiveKey,Key="inactive",Playing=false},
    new SoundSession{Output="elsewhere",Key="away",Playing=true}};
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(MixerOpen&&compactRows.Count==2&&compactRows.ContainsKey(a.Key)&&compactRows.ContainsKey(b.Key),"only playing apps");
   Assert(mixWin.IsVisible&&!mixWin.IsActive&&mixWin.Top+mixWin.Height<bounds.Top&&workArea.Contains(new Rect(mixWin.Left,mixWin.Top,mixWin.Width,mixWin.Height)),"upward anchored panel");
   Sample(new Point(center.X,bounds.Top-3),111);Sample(new Point(center.X,mixWin.Top+20),112);
   Assert(MixerOpen&&win.IsVisible&&!dimmed,"bridge immediate hide");
   FlyoutShot("floatMixer");
   var row=compactRows[a.Key];
   Assert(row.bar.ActualWidth>120&&!row.mute.IsVisible&&mixWin.Width==win.Width&&mixWin.Height==10+2*CompactRowHeight,"compact bar layout");
   row.bar.Value=200;
   Assert(cfg.AppLevels.Exists(x=>x.Key==a.Key&&x.Level==Level)&&Level==110,"floating cap");
   row.bar.Value=40;SaveMix();ReadSettings();
   Assert(cfg.AppLevels.Exists(x=>x.Key==a.Key&&x.Level==40)&&Level==110,"floating edit saved");
   var previousOutputs=outputs;
   var second=new Endpoint{Id="float-second",Name="USB Kulaklık",Online=true};
   outputs=new System.Collections.Generic.List<Endpoint>{new Endpoint{Id=ActiveKey,Name="1 - VX279",Online=true},second};
   var copy=new SoundSession{Output=second.Id,Key=a.Key,Name=a.Name,Path=a.Path,Level=65,Playing=true,Copied=true};
   var pairs=new System.Collections.Generic.List<SoundSession>{a,a,copy,b};
   RenderMixer(pairs,false);
   peaks.Clear();AddPeak(a.Output,a.Key,.34f);AddPeak(b.Output,b.Key,.034f);AddPeak(second.Id,a.Key,.12f);
   PaintPeaks();FlyoutShot("floatMixerOutputs");
   Assert(row.signal.Value>compactRows[RowId(second.Id,a.Key)].signal.Value&&row.signal.Margin.Top+row.signal.Height<=CompactRowHeight,"floating meter fits, separate peak for copy");
   peaks.Clear();PaintPeaks();
   var other=compactRows[RowId(second.Id,a.Key)];
   Assert(compactRows.Count==3&&row.deviceLabel.Text=="1 - VX279"&&other.deviceLabel.Text==second.Name,"one floating row per output");
   Assert(mixWin.Width==win.Width&&mixWin.Height==10+3*CompactRowHeight&&other.bar.ActualWidth>120,"device caption fits");
   other.bar.Value=30;
   Assert(cfg.AppLevels.Exists(x=>x.Output==second.Id&&x.Key==a.Key&&x.Level==30)&&
    cfg.AppLevels.Exists(x=>x.Output==ActiveKey&&x.Key==a.Key&&x.Level==40),"floating edit isolates copy");
   cfg.AppLevels.RemoveAll(x=>x.Output==second.Id);cfg.Profiles.RemoveAll(x=>x.Id==second.Id);
   outputs=previousOutputs;RenderMixer(lastSessions,false);
   Assert(row.deviceLabel.Visibility==Visibility.Collapsed&&compactRows.Count==2,"hide label after disconnect");
   a.Playing=false;RenderMixer(lastSessions,false);
   Assert(mixWin.Height==10+CompactRowHeight,"single row mixer");
   Assert(compactRows.Count==1&&compactRows.ContainsKey(b.Key),"inactive removed");
   b.Playing=false;RenderMixer(lastSessions,false);
   Assert(compactRows.Count==0&&mixEmpty.IsVisible,"empty mixer");
   var many=new System.Collections.Generic.List<SoundSession>();
   for(int i=0;i<7;i++)many.Add(new SoundSession{Output=ActiveKey,Playing=true,Key="test"+i,Name="App "+i,Level=70});
   RenderMixer(many,false);mixWin.UpdateLayout();
   Assert(mixScroll.ScrollableHeight>0&&mixWin.Top>=workArea.Top,"many sessions scroll upward");
   var area=workArea;
   Place(new Rect(area.Left,area.Top,area.Width,155));mixWin.UpdateLayout();
   Assert(mixWin.Top>=workArea.Top&&mixWin.Top+mixWin.Height<=bounds.Top,"small work area");
   Place(area);
   rightMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!MixerOpen&&!mixWin.IsVisible,"toggle closed");
   cfg.LeftAction=MiniAction.Mixer;cfg.RightAction=MiniAction.Pin;Update();
   leftMini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(MixerOpen,"left assignment");
   Sample(away,113);Assert(!win.IsVisible&&!mixWin.IsVisible,"dismiss both");
   lastSessions=prior;cfg.AppLevels.RemoveAll(x=>x.Key==a.Key);
   cfg.LeftAction=MiniAction.Mute;cfg.Hide=hide;Persist();Update();Sample(center,114);
  }
 }
}




