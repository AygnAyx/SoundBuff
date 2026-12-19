using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace SoundBuff.Controls {
 // Icon fonts have different side bearings even when their advance is identical.
 // Cache the ink centre per glyph in em units, independent of the display scale.
 public sealed class SymbolText:TextBlock {
  static readonly System.Collections.Generic.Dictionary<char,Vector> offsets=new System.Collections.Generic.Dictionary<char,Vector>();
  static SymbolText(){
   TextProperty.OverrideMetadata(typeof(SymbolText),new FrameworkPropertyMetadata(AlignInk));
   FontSizeProperty.OverrideMetadata(typeof(SymbolText),new FrameworkPropertyMetadata(AlignInk));
  }
  public SymbolText(){
   UseLayoutRounding=false;
   FontFamily=new FontFamily("Segoe MDL2 Assets");
   FontWeight=FontWeights.Normal;
  }
  static void AlignInk(DependencyObject sender,DependencyPropertyChangedEventArgs args){
   var label=(SymbolText)sender;
   if(label.Text==null||label.Text.Length!=1){label.RenderTransform=Transform.Identity;return;}
   Vector offset;
   if(!offsets.TryGetValue(label.Text[0],out offset)){
    var text=new FormattedText(label.Text,System.Globalization.CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
     new Typeface("Segoe MDL2 Assets"),64,Brushes.Black,1);
    var ink=text.BuildGeometry(new Point()).Bounds;
    if(ink.IsEmpty)return;
    offset=new Vector((text.Width-ink.Left-ink.Right)/128,(text.Height-ink.Top-ink.Bottom)/128);
    offsets[label.Text[0]]=offset;
   }
   label.RenderTransform=offset.LengthSquared<1e-12?Transform.Identity:new TranslateTransform(offset.X*label.FontSize,offset.Y*label.FontSize);
  }
 }
}

partial class Ses{
 static Window quick;
 const int MenuWidth=190, MenuContentWidth=MenuWidth-32, MenuRowHeight=36;
 static bool menuOpen;
 static CheckBox quickToggle;
 static Button quickPower,quickTitle,quickDown,quickUp,quickMute,quickDevice,quickSettings,quickExit;
 static TextBlock outputGlyph,quickValue,quickName,quickHeading;
 static System.Drawing.Icon shellIcon;
 static Color? shellColor;
 static readonly Color ActiveMint=Color.FromRgb(128,233,204);
 static readonly Color PassiveGray=Color.FromRgb(169,169,169);
 [DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr IconMessage(IntPtr hwnd,int msg,IntPtr kind,IntPtr icon);
 static void ApplyWindowIcons(){
  var hwnd=new WindowInteropHelper(w).Handle;
  if(hwnd==IntPtr.Zero||shellIcon==null)return;
  // Set both sizes, including the native icon requested by the Windows taskbar.
  IconMessage(hwnd,0x80,IntPtr.Zero,shellIcon.Handle);
  IconMessage(hwnd,0x80,new IntPtr(1),shellIcon.Handle);
 }
 [DllImport("user32.dll")]
 static extern bool DestroyIcon(IntPtr icon);
 static BitmapSource RenderShellIcon(int size,Color color){
  var mark=new Control{Width=size,Height=size,Template=(ControlTemplate)w.FindResource("appLogo"),
   Background=new SolidColorBrush(color),Foreground=new SolidColorBrush(color==ActiveMint?Color.FromRgb(16,43,43):Color.FromRgb(10,28,41))};
  mark.Measure(new Size(size,size));mark.Arrange(new Rect(0,0,size,size));mark.UpdateLayout();
  var bitmap=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);
  bitmap.Render(mark);bitmap.Freeze();
  return bitmap;
 }
 static void UpdateIcons(){
  Color color=cfg.Paused?PassiveGray:ActiveMint;
  if(shellColor==color)return;
  var bitmap=RenderShellIcon(48,color);
  var encoder=new PngBitmapEncoder();
  encoder.Frames.Add(BitmapFrame.Create(bitmap));
  System.Drawing.Icon next;
  using(var stream=new System.IO.MemoryStream()){
   encoder.Save(stream);stream.Position=0;
   using(var image=new System.Drawing.Bitmap(stream)){
    var handle=image.GetHicon();
    try{next=(System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone();}
    finally{DestroyIcon(handle);}
   }
  }
  var old=shellIcon;
  w.Icon=bitmap;
  if(tray!=null)tray.Icon=next;
  shellIcon=next;shellColor=color;
  ApplyWindowIcons();
  if(old!=null)old.Dispose();
 }
 static void SetLogo(Button target){
  var logo=(Control)target.Content;
  logo.Background=cfg.Paused?(cfg.Light?Brushes.DimGray:Brushes.DarkGray):BrushOf("accent");
  logo.Foreground=cfg.Paused?(cfg.Light?Brushes.White:Brushes.Black):BrushOf("onAccent");
  var glow=logo.Effect as DropShadowEffect;
  if(glow!=null)glow.Color=((SolidColorBrush)logo.Background).Color;
 }
 static void GlowLogo(bool hover){
  var glow=(DropShadowEffect)((Control)Btn("power").Content).Effect;
  glow.BeginAnimation(DropShadowEffect.OpacityProperty,new DoubleAnimation(hover?.85:0,TimeSpan.FromMilliseconds(hover?140:190)));
 }
 static readonly DispatcherTimer quickTimer=new DispatcherTimer(DispatcherPriority.Input);
 static bool quickPressed;
 const int ExStyle=-20, ToolWindow=0x80, NoActivate=0x08000000;
 [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]
 static extern IntPtr GetWindowStyle(IntPtr handle,int index);
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]
 static extern IntPtr SetWindowStyle(IntPtr handle,int index,IntPtr value);
 [DllImport("user32.dll")]
 static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]
 static extern IntPtr GetForegroundWindow();

 static IntPtr QuickHook(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
  if(msg==0x21){handled=true;return new IntPtr(3);} // WM_MOUSEACTIVATE: click without activation
  return IntPtr.Zero;
 }
 static bool MouseDownNow(){
  return GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0||GetAsyncKeyState(4)<0;
 }
 static void CheckQuick(bool down,bool escape,Point cursor){
  bool pressed=down&&!quickPressed;
  quickPressed=down;
  if(escape||(pressed&&!new Rect(quick.RenderSize).Contains(cursor)))CloseQuick();
 }
 static void WatchQuick(object sender,EventArgs e){
  if(!menuOpen||!quick.IsVisible){quickTimer.Stop();return;}
  var pt=System.Windows.Forms.Cursor.Position;
  CheckQuick(MouseDownNow(),GetAsyncKeyState(0x1B)<0,quick.PointFromScreen(new Point(pt.X,pt.Y)));
 }

 // Keep layout fixed. Only move the text that overflows its viewport.
 static void Marquee(Button owner,Grid viewport,TextBlock text){
  var move=new TranslateTransform();
  var margin=text.Margin;
  text.RenderTransform=move;viewport.ClipToBounds=true;
  Action reset=delegate{
   move.BeginAnimation(TranslateTransform.XProperty,null);move.X=0;
   text.Margin=margin;text.Width=double.NaN;text.HorizontalAlignment=HorizontalAlignment.Stretch;
   text.TextTrimming=TextTrimming.CharacterEllipsis;
  };
  owner.MouseEnter+=delegate{
   reset();
   if(viewport.ActualWidth<=0)return;
   text.TextTrimming=TextTrimming.None;
   text.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   double full=Math.Ceiling(text.DesiredSize.Width)+1;
   double distance=full-viewport.ActualWidth;
   if(distance<=2){reset();return;}
   // Allow the entire line to render. Only the stationary viewport should clip it.
   text.Margin=new Thickness(margin.Left,margin.Top,margin.Right-distance-2,margin.Bottom);
   text.HorizontalAlignment=HorizontalAlignment.Left;text.Width=full;
   var anim=new DoubleAnimationUsingKeyFrames{RepeatBehavior=RepeatBehavior.Forever};
   double end=.45+Math.Max(1,distance/38);
   anim.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.FromSeconds(.45)));
   anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,TimeSpan.FromSeconds(end)));
   anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,TimeSpan.FromSeconds(end+.85)));
   anim.KeyFrames.Add(new LinearDoubleKeyFrame(0,TimeSpan.FromSeconds(end+1.35)));
   move.BeginAnimation(TranslateTransform.XProperty,anim);
  };
  owner.MouseLeave+=delegate{reset();};
  owner.Unloaded+=delegate{reset();};
  ToolTipService.SetIsEnabled(owner,false);
 }
 static TextBlock Glyph(string icon){
  return new SoundBuff.Controls.SymbolText{Text=icon,FontSize=16,
   FontWeight=FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }
 static void ShowBrand(TextBlock text){
  text.Inlines.Clear();
  text.Inlines.Add(new System.Windows.Documents.Run("Soun"));
  var db=new System.Windows.Documents.Run("dB"){FontWeight=FontWeights.Bold};
  db.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty,"accent");
  text.Inlines.Add(db);
  text.Inlines.Add(new System.Windows.Documents.Run("uff"));
 }
 static void QuickHint(string label,bool keepVolume=false){
  if(label==null)ShowBrand(quickHeading);
  else{
   quickHeading.Inlines.Clear();
   quickHeading.Text=label;
  }
  quickValue.Visibility=label==null||keepVolume?Visibility.Visible:Visibility.Collapsed;
 }
 static Button QuickButton(object content,Action action,bool dismiss){
  var b=new Button{Content=content,Height=MenuRowHeight,Focusable=false,Padding=new Thickness(0),Background=Brushes.Transparent,
   Style=(Style)w.FindResource(typeof(Button))};
  b.Click+=delegate{if(dismiss)CloseQuick();action();};
  return b;
 }
 static Button QuickRow(string icon,string title,Action action,bool dismiss=true){
  var g=new Grid{Width=MenuContentWidth};var glyph=Glyph(icon);glyph.HorizontalAlignment=HorizontalAlignment.Left;
  g.Children.Add(glyph);g.Children.Add(new TextBlock{Text=title,Margin=new Thickness(25,0,0,0),FontSize=13,
    VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Medium});
  var b=QuickButton(g,action,dismiss);
  AutomationProperties.SetName(b,title);return b;
 }
 static Border QuickLine(){
  return new Border{Height=1,Background=BrushOf("edge"),Margin=new Thickness(8,3,8,3)};
 }
 static void BuildQuick(){
  if(quick!=null)quick.Close();
  quick=new Window{
   Title="SoundBuff",WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,ShowActivated=false,Focusable=false,Topmost=true,Width=MenuWidth,Height=5*MenuRowHeight+36,
   WindowStartupLocation=WindowStartupLocation.Manual,UseLayoutRounding=true,FontFamily=w.FontFamily,Foreground=BrushOf("ink")};
  foreach(System.Collections.DictionaryEntry entry in w.Resources)quick.Resources[entry.Key]=entry.Value;
  var pages=new Grid();
  var stack=quickMain=new StackPanel();pages.Children.Add(stack);
  quick.Content=new Border{Child=pages,BorderBrush=BrushOf("edge"),BorderThickness=new Thickness(1),
   Background=BrushOf("bg"),CornerRadius=new CornerRadius(14),Padding=new Thickness(7,6,7,6)};
  var top=new DockPanel();
  quickPower=QuickButton(new Control{Template=(ControlTemplate)w.FindResource("appLogo"),
   Width=20,Height=20,Focusable=false,IsHitTestVisible=false},TogglePower,false);
  quickPower.Width=30;top.Children.Add(quickPower);
  quickPower.MouseEnter+=delegate{QuickHint(PowerHint());};
  quickPower.MouseLeave+=delegate{QuickHint(null);};
  quickToggle=new CheckBox{Focusable=false,VerticalAlignment=VerticalAlignment.Center,LayoutTransform=new ScaleTransform(.76,.76),
   Margin=new Thickness(0)};
  quickToggle.Click+=delegate{TogglePower();quickToggle.IsChecked=!cfg.Paused;};
  quickToggle.MouseEnter+=delegate{QuickHint(PowerHint());};
  quickToggle.MouseLeave+=delegate{QuickHint(null);};
  DockPanel.SetDock(quickToggle,Dock.Right);top.Children.Add(quickToggle);
  var heading=new DockPanel{Margin=new Thickness(5,0,4,0)};
  quickHeading=new TextBlock{FontSize=12,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
  ShowBrand(quickHeading);
  quickValue=new TextBlock{FontSize=12,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Right,
   VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0),Foreground=BrushOf("accent")};
  DockPanel.SetDock(quickValue,Dock.Right);heading.Children.Add(quickValue);
  heading.Children.Add(new Viewbox{Child=quickHeading,StretchDirection=StretchDirection.DownOnly,
   HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center});
  quickTitle=QuickButton(heading,delegate{Open();Page(false);},true);
  quickTitle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
  AutomationProperties.SetName(quickTitle,T("SoundBuff’ı aç","Open SoundBuff"));top.Children.Add(quickTitle);stack.Children.Add(top);
  var tools=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Margin=new Thickness(0,4,0,4)};
  quickDown=QuickButton(Glyph("\uE738"),delegate{Step(-cfg.Step);},false);
  quickMute=QuickButton(Glyph("\uE767"),ToggleMute,false);
  quickUp=QuickButton(Glyph("\uE710"),delegate{Step(cfg.Step);},false);
  foreach(var b in new[]{quickDown,quickMute,quickUp}){
   ((TextBlock)b.Content).FontSize=17;
   b.Margin=new Thickness(3,0,3,0);b.Background=BrushOf("chip");tools.Children.Add(b);
   b.MouseEnter+=(sender,e)=>{
    if(sender==quickMute)QuickHint(MuteLabel());
    else QuickHint(sender==quickDown?T("Azalt","Lower"):T("Artır","Raise"),true);
   };
   b.MouseLeave+=delegate{QuickHint(null);};
  }
  AutomationProperties.SetName(quickDown,T("Sesi azalt","Volume down"));
  AutomationProperties.SetName(quickUp,T("Sesi artır","Volume up"));
  stack.Children.Add(tools);
  stack.Children.Add(QuickLine());
  var device=new Grid{Width=MenuContentWidth};
  var sp=outputGlyph=Glyph("\uE7F5");sp.HorizontalAlignment=HorizontalAlignment.Left;device.Children.Add(sp);
  var crop=new Grid{Margin=new Thickness(25,0,16,0),VerticalAlignment=VerticalAlignment.Center};
  quickName=new TextBlock{FontSize=13,FontWeight=FontWeights.Medium,TextTrimming=TextTrimming.CharacterEllipsis};
  crop.Children.Add(quickName);device.Children.Add(crop);
  var arrow=Glyph("\uE76C");arrow.FontSize=11;arrow.HorizontalAlignment=HorizontalAlignment.Right;device.Children.Add(arrow);
  quickDevice=QuickButton(device,BuildQuickOutputs(),false);
  pages.Children.Add(quickOutputs);
  Marquee(quickDevice,crop,quickName);stack.Children.Add(quickDevice);
  quickSettings=QuickRow("\uE713",T("Ayarlar","Settings"),delegate{Open();Page(true);});
  stack.Children.Add(quickSettings);stack.Children.Add(QuickLine());
  quickExit=QuickRow("\uE7E8",T("Çıkış","Quit"),Quit);
  quickExit.Foreground=new SolidColorBrush(cfg.Light?Color.FromRgb(176,44,51):Color.FromRgb(255,143,147));
  stack.Children.Add(quickExit);
  quick.SourceInitialized+=delegate{
   var handle=new WindowInteropHelper(quick).Handle;
   var style=GetWindowStyle(handle,ExStyle).ToInt64()|ToolWindow|NoActivate;
   SetWindowStyle(handle,ExStyle,new IntPtr(style));
   HwndSource.FromHwnd(handle).AddHook(QuickHook);
  };
  quick.Closed+=delegate{quickTimer.Stop();};
  UpdateQuick();
 }
 static string PowerHint(){return cfg.Paused?T("Etkinleştir","Enable"):T("Pasife al","Pause");}
 static void UpdateQuick(){
  SetLogo(quickPower);
  AutomationProperties.SetName(quickPower,PowerLabel());
  quickToggle.IsChecked=!cfg.Paused;AutomationProperties.SetName(quickToggle,PowerLabel());
  if(quickPower.IsMouseOver||quickToggle.IsMouseOver)QuickHint(PowerHint());
  quickValue.Text=cfg.Paused?PausedText():Master.Muted?T("Sessiz","Muted"):Available?P(Level):"—";
  quickValue.Foreground=BrushOf(cfg.Paused?"warn":"accent");
  outputGlyph.Text=Selected==null?"\uE7F5":OutputGlyph(Selected);
  quickName.Text=Selected==null?OutputsLabel():CompactDeviceName(Selected);
  AutomationProperties.SetName(quickDevice,ActionLabel(MiniAction.Device)+" · "+quickName.Text);
  quickDown.IsEnabled=CanAdjust&&Level>Min;quickUp.IsEnabled=CanAdjust&&Level<MaxLevel;
  quickMute.IsEnabled=!cfg.Paused&&master>=0;
  quickMute.Content=Glyph(Master.Muted?"\uE74F":"\uE767");
  ((TextBlock)quickMute.Content).FontSize=17;
  quickMute.Background=BrushOf(Master.Muted?"tint":"chip");
  quickMute.Foreground=BrushOf(Master.Muted?"accent":"ink");
  AutomationProperties.SetName(quickMute,MuteLabel());
  if(quickMute.IsMouseOver)QuickHint(MuteLabel());
 }
 static void CloseQuick(){
  quickTimer.Stop();
  menuOpen=false;
  if(quick!=null&&quick.IsVisible)quick.Hide();
 }
 static void ShowQuick(){
  if(exiting||busy)return;
  if(menuOpen){CloseQuick();return;}
  Refresh(false);Discover();BuildQuick();
  var mouse=System.Windows.Forms.Cursor.Position;
  var rect=System.Windows.Forms.Screen.FromPoint(mouse).WorkingArea;
  var transform=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle).CompositionTarget.TransformFromDevice;
  var cursor=transform.Transform(new Point(mouse.X,mouse.Y));
  var tl=transform.Transform(new Point(rect.Left,rect.Top));
  var br=transform.Transform(new Point(rect.Right,rect.Bottom));
  quick.Left=Math.Max(tl.X+6,Math.Min(cursor.X-quick.Width/2,br.X-quick.Width-6));
  quick.Top=Math.Max(tl.Y+6,Math.Min(cursor.Y-quick.Height-6,br.Y-quick.Height-6));
  if(testing)quick.Opacity=0;
  panel.Dismiss();menuOpen=true;quick.Show();
  // Non-activating menus do not get a Deactivated event on outside clicks.
  quickPressed=MouseDownNow();
  quickTimer.Interval=TimeSpan.FromMilliseconds(16);
  quickTimer.Tick-=WatchQuick;
  quickTimer.Tick+=WatchQuick;
  quickTimer.Start();
 }
}
