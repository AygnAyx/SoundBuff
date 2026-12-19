using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

partial class Ses {
 static System.Windows.Shapes.Path ChoiceGlyph(string path,double width=16,double height=16){
  var icon=new System.Windows.Shapes.Path{
   Width=width,Height=height,Stretch=Stretch.Uniform,StrokeThickness=1.45,
   VerticalAlignment=VerticalAlignment.Center,StrokeLineJoin=PenLineJoin.Round,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
   Data=Geometry.Parse(path)};
  icon.SetBinding(System.Windows.Shapes.Path.StrokeProperty,new Binding("Foreground"){
   RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(Button),1)});
  return icon;
 }
 // Split the lines at the rings to keep their centres transparent.
 static System.Windows.Shapes.Path MixerGlyph(double size){
  return ChoiceGlyph("M0,3 H2 M8,3 H22 M2,3 A3,3 0 1 0 8,3 A3,3 0 1 0 2,3 Z "+
    "M0,11 H14 M20,11 H22 M14,11 A3,3 0 1 0 20,11 A3,3 0 1 0 14,11 Z "+
    "M0,19 H2 M8,19 H22 M2,19 A3,3 0 1 0 8,19 A3,3 0 1 0 2,19 Z",size,size);
 }
 static string MiniSymbol(MiniAction action){
  switch(action){
   case MiniAction.Microphone:return micState!=null&&micState.Muted?"\uEC54":"\uE720";
   case MiniAction.RecordOutput:return "\uE7C8";
   case MiniAction.RecordMic:return "\uE720";
   case MiniAction.Device:return "\uE7F5";
   case MiniAction.Settings:return "\uE713";
   case MiniAction.Pin:return "\uE718";
   case MiniAction.Mute:return Master.Muted?"\uE74F":"\uE767";
   case MiniAction.Pause:return "\uE769";
   case MiniAction.Hide:return "\uE711";
   case MiniAction.Exit:return "\uE7E8";
   default:return "";
  }
 }
 static double MiniAngle(MiniAction action){return action==MiniAction.Pin?(cfg.Manual?-45:-90):0;}
 const double ActionIconSize=15;
 static string ChoiceSymbol(MiniAction action){return action==MiniAction.Mute?"\uE74F":MiniSymbol(action);}
 static System.Windows.Shapes.Path ActionGlyph(MiniAction action,bool live=false){
  if(action==MiniAction.Mixer)return MixerGlyph(ActionIconSize);
  if(action==MiniAction.None)return ChoiceGlyph("M1,10 A9,9 0 1 1 19,10 A9,9 0 1 1 1,10 Z M4,4 L16,16",ActionIconSize,ActionIconSize);
  // Scale the visible outline, excluding the icon font's varying side bearings.
  var glyph=new FormattedText(live?MiniSymbol(action):ChoiceSymbol(action),inv,FlowDirection.LeftToRight,
   new Typeface("Segoe MDL2 Assets"),64,Brushes.Black,VisualTreeHelper.GetDpi(w).PixelsPerDip).BuildGeometry(new Point());
  if(action==MiniAction.RecordMic||action==MiniAction.RecordOutput){
   if(live&&take!=null&&take.Mic==(action==MiniAction.RecordMic))
    glyph=new RectangleGeometry(new Rect(0,0,15,15),2,2);
   else if(action==MiniAction.RecordMic){
    var b=glyph.Bounds;
    glyph=new GeometryGroup{FillRule=FillRule.Nonzero,Children={glyph,new EllipseGeometry(new Point(b.Right+4,b.Top+7),8,8)}};
   }
  }
  var matrix=Matrix.Identity;
  matrix.Rotate(MiniAngle(action));
  glyph.Transform=new MatrixTransform(matrix);
  var bounds=glyph.Bounds;
  double scale=ActionIconSize/Math.Max(bounds.Width,bounds.Height);
  matrix.Translate(-bounds.X-bounds.Width/2,-bounds.Y-bounds.Height/2);
  matrix.Scale(scale,scale);
  matrix.Translate(ActionIconSize/2,ActionIconSize/2);
  glyph.Transform=new MatrixTransform(matrix);glyph.Freeze();
  var icon=new System.Windows.Shapes.Path{Data=glyph,Width=ActionIconSize,Height=ActionIconSize,
   VerticalAlignment=VerticalAlignment.Center,Stretch=Stretch.None};
  icon.SetBinding(System.Windows.Shapes.Path.FillProperty,new Binding("Foreground"){
   RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(Button),1)});
  return icon;
 }

 sealed partial class FloatingPanel {
  internal const int CompactRowHeight=44;
  const int MixerGap=6;
  Window mixWin;
  Rect workArea;
  ScrollViewer mixScroll;
  StackPanel mixList;
  TextBlock mixEmpty;
  internal readonly Dictionary<string,AppRow> compactRows=new Dictionary<string,AppRow>();
  MiniAction flyout=MiniAction.None;
  bool FlyoutOpen{get{return flyout!=MiniAction.None;}}
  internal bool MixerOpen{get{return flyout==MiniAction.Mixer;}}
  internal Window MixerOwner{get{return mixWin;}}

  void BuildFlyout(){
   mixList=new StackPanel();
   mixEmpty=new TextBlock{FontSize=12,Height=32,TextAlignment=TextAlignment.Center,Padding=new Thickness(0,7,0,0)};
   var body=new Grid();body.Children.Add(mixList);body.Children.Add(mixEmpty);
   mixScroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=body,Focusable=false};
   var layers=new Grid();layers.Children.Add(mixScroll);
   var frame=new Border{BorderThickness=new Thickness(1),Padding=new Thickness(8,4,8,4),
    CornerRadius=new CornerRadius(14),Child=layers};
   frame.SetResourceReference(Border.BackgroundProperty,"card");
   frame.SetResourceReference(Border.BorderBrushProperty,"edge");
   mixEmpty.SetResourceReference(TextBlock.ForegroundProperty,"sub");
   mixWin=new Window{Title="SoundBuff · "+ActionLabel(MiniAction.Mixer),Width=win.Width,Height=48,
    WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
    Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Topmost=true,
    FontFamily=w.FontFamily,UseLayoutRounding=true,WindowStartupLocation=WindowStartupLocation.Manual,
    Content=frame};
   mixWin.SourceInitialized+=delegate{
    var handle=new WindowInteropHelper(mixWin).Handle;
    SetStyle(handle,ExStyle,new IntPtr(GetStyle(handle,ExStyle).ToInt64()|NoActivate|ToolWindow));
    HwndSource.FromHwnd(handle).AddHook(QuickHook);
   };
  }
  void ToggleFlyout(MiniAction action){
   bool same=flyout==action;
   CloseFlyout();
   if(same)return;
   if(action==MiniAction.Device){if(!testing)Refresh(false);Discover();}
   if(mixWin==null)BuildFlyout();
   foreach(System.Collections.DictionaryEntry r in w.Resources)mixWin.Resources[r.Key]=r.Value;
   mixWin.Foreground=BrushOf("ink");mixWin.Title="SoundBuff · "+ActionLabel(action);
   flyout=action;mixWin.Opacity=1;
   mixScroll.ScrollToTop();
   if(action==MiniAction.Device)RefreshOutputs();
   else if(testing)RenderMixer(lastSessions,false);else PollMixer();
   PositionFlyout();mixWin.Show();
   if(!testing&&SystemParameters.ClientAreaAnimation){
    var rise=new TranslateTransform();
    ((Border)mixWin.Content).RenderTransform=rise;
    rise.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(140)){
     EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
   }
   Update();
  }
  internal void RefreshOutputs(){
   if(flyout!=MiniAction.Device)return;
   mixEmpty.Visibility=Visibility.Collapsed;
   FillOutputs(mixList,CloseFlyout);
   PositionFlyout();
  }
  void CloseFlyout(){
   if(!FlyoutOpen)return;
   if(MixerOpen)SaveMix();
   flyout=MiniAction.None;mixWin.Hide();
   compactRows.Clear();mixList.Children.Clear();
   Place(workArea);
   MiniButton(leftMini,cfg.LeftAction);MiniButton(rightMini,cfg.RightAction);
  }
  internal void RenderMixer(List<SoundSession> sessions,bool failed){
   if(!MixerOpen||mixWin.IsMouseCaptureWithin)return;
   var devices=MixOutputs();
   var live=sessions.Where(s=>s.Playing&&!(s.Copied&&s.Failed)&&!s.Pending&&s.Key!="system"&&devices.Any(e=>e.Id==s.Output))
    .GroupBy(s=>RowId(s.Output,s.Key)).Select(g=>g.First())
    .OrderBy(s=>devices.FindIndex(e=>e.Id==s.Output)).ThenBy(s=>s.Name).ToList();
   bool identify=live.Any(s=>s.Output!=ActiveKey);
   foreach(string key in compactRows.Keys.Except(live.Select(s=>RowId(s.Output,s.Key))).ToArray()){
    mixList.Children.Remove(compactRows[key].root);compactRows.Remove(key);
   }
   int index=0;
   foreach(var session in live){
    AppRow row;
    string key=RowId(session.Output,session.Key);
    if(!compactRows.TryGetValue(key,out row))compactRows[key]=row=new AppRow(session.Key,true);
    if(mixList.Children.IndexOf(row.root)!=index){
     mixList.Children.Remove(row.root);mixList.Children.Insert(index,row.root);
    }
    row.Update(session,cfg.AppLevels.Find(r=>r.Output==ScopeFor(session.Output)&&r.Key==session.Key));
    row.IdentifyOutput(identify?devices.Find(e=>e.Id==session.Output):null);
    index++;
   }
   mixEmpty.Visibility=index==0?Visibility.Visible:Visibility.Collapsed;
   mixEmpty.Text=failed?T("Ses oturumları okunamadı","Could not read audio sessions"):
    T("Ses çalan uygulama yok","No apps playing audio");
   PositionFlyout();
  }
  void PositionFlyout(){
   double width=Math.Min(win.Width,workArea.Width);
   double wanted=10+(MixerOpen?(compactRows.Count==0?32:CompactRowHeight*Math.Min(compactRows.Count,5)):
    OutputRowHeight*Math.Min(mixList.Children.Count,5));
   // A manually positioned button can be too close to the top edge.
   // Leave room for one row without changing the saved position.
   double minimum=workArea.Top+10+CompactRowHeight+MixerGap;
   if(bounds.Top<minimum){
    bounds.Y=minimum;win.Top=bounds.Top;
   }
   mixWin.Width=width;
   mixWin.Height=Math.Min(wanted,bounds.Top-workArea.Top-MixerGap);
   mixWin.Left=Math.Max(workArea.Left,Math.Min(workArea.Right-width,bounds.Left+(bounds.Width-width)/2));
   mixWin.Top=bounds.Top-MixerGap-mixWin.Height;
  }
  bool OverFlyout(Point pt){
   if(!FlyoutOpen)return false;
   // Include the small gap between the two windows even for immediate auto-hide.
   return pt.X>=mixWin.Left&&pt.X<=mixWin.Left+mixWin.Width&&pt.Y>=mixWin.Top&&pt.Y<=bounds.Top+4;
  }
 }
}
