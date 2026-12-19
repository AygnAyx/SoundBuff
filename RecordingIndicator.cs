using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

partial class Ses {
 static RecordingIndicator recordIndicator;
 static bool IndicatorVisible{
  get{return !exiting&&!sessionLocked&&!savingTake&&cfg.ShowRecordIndicator&&
   (take!=null?!take.Stopping&&!take.Done:RecordMode!=0&&!cfg.IndicatorOnlyLive&&!cfg.Paused);}
 }
 static void UpdateIndicator(){
  if(plan!=null&&(exiting||sessionLocked||cfg.Paused))plan=null;
  if(plan!=null){
   if(plan.Hidden&&!cfg.ShowRecordIndicator){if(recordIndicator!=null)recordIndicator.Hide();return;}
   plan.Hidden=false;
   if(testing&&recordIndicator==null)return;
   if(recordIndicator==null)recordIndicator=new RecordingIndicator();
   recordIndicator.ShowPlan();return;
  }
  if(testing&&recordIndicator==null)return;
  if(!IndicatorVisible){
   if(recordIndicator!=null)recordIndicator.Hide();
   return;
  }
  if(recordIndicator==null)recordIndicator=new RecordingIndicator();
  recordIndicator.Update();
 }
 // Independent of the lower volume panel. Neither the badge nor its controls
 // should take keyboard focus away from the application being recorded.
 sealed partial class RecordingIndicator {
  internal readonly Window win=new Window{Title="SoundBuff",Width=20,Height=20,WindowStyle=WindowStyle.None,
   AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
   ShowInTaskbar=false,ShowActivated=false,Topmost=true,UseLayoutRounding=true,FontFamily=w.FontFamily};
  readonly DispatcherTimer pointer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(30)};
  DateTime outsideSince,fadeStart;
  bool pressed,hovered,foldedIcon;
  bool AutoIcon{get{return cfg.ShowRecordIndicator&&RecordMode!=0&&cfg.IndicatorAutoIcon;}}
  bool minimized,preview;
  int RestMode{get{return AutoIcon?(preview?1:minimized?2:RecordMode):RecordMode;}}
  bool WaitingCard{get{return AutoIcon&&(mode==1||mode==4&&preview)&&!expanded;}}
  bool Fading{get{return fadeStart!=DateTime.MinValue;}}
  readonly DispatcherTimer reveal=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
  void SetOpacity(double opacity){
   win.Opacity=opacity;
   // A fully transparent layered window can stop receiving mouse-enter events.
   if(opacity==0&&!testing&&!reveal.IsEnabled)reveal.Start();
   if(opacity>0)reveal.Stop();
  }
  bool ContainsPointer(){
   var pos=System.Windows.Forms.Cursor.Position;
   return new Rect(win.RenderSize).Contains(win.PointFromScreen(new Point(pos.X,pos.Y)));
  }
  internal void Hover(bool inside){
   hovered=inside;
   if(expanded||mode<=0||mode==4&&!foldedIcon)return;
   if(AutoIcon&&inside){
    if(Fading)EndTransition(true);
    outsideSince=DateTime.MinValue;
    if(!preview){
     preview=true;
     if(mode==4)FoldPlan();else Update();
    }
   }
   if(!Fading)SetOpacity(inside||WaitingCard?1:IndicatorOpacity/100.0);
  }
  Canvas oldFace;
  FrameworkElement targetIcon;
  double startWidth,startHeight,rightEdge;
  void EndTransition(bool restore){
   fadeStart=DateTime.MinValue;
   pointer.Interval=TimeSpan.FromMilliseconds(30);
   if(oldFace==null)return;
   if(restore){
    var holder=(Border)oldFace.Children[0];var content=holder.Child;holder.Child=null;frame.Child=content;
    frame.CornerRadius=new CornerRadius(14);
    win.Width=startWidth;win.Left=rightEdge-startWidth;win.Height=startHeight;
   }
   oldFace=null;targetIcon=null;
  }
  void Narrow(double progress){
   if(oldFace==null){
    startWidth=win.Width;startHeight=win.Height;rightEdge=win.Left+startWidth;
    var content=frame.Child;frame.Child=null;
    oldFace=new Canvas{Width=startWidth-2,Height=startHeight-2,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
    var fixedFace=new Border{Width=oldFace.Width,Height=oldFace.Height,Child=content};
    oldFace.Children.Add(fixedFace);
    targetIcon=CompactIcon();
    var animation=new Grid{ClipToBounds=true,IsHitTestVisible=false};
    animation.Children.Add(oldFace);animation.Children.Add(targetIcon);frame.Child=animation;
   }
   double t=progress*progress*(3-2*progress);
   oldFace.Opacity=Math.Max(0,1-t*2.5);
   targetIcon.Opacity=Math.Min(1,t*2.5);
   frame.CornerRadius=new CornerRadius(14+6*t);
   win.Width=Math.Round(startWidth-(startWidth-40)*t);
   win.Height=Math.Round(startHeight-(startHeight-40)*t);
   win.Left=rightEdge-win.Width;
  }
  readonly Border frame=new Border();
  TextBlock clock,source,details,kindLabel;
  internal Button primary,secondary;
  internal bool expanded;
  AudioTake current;
  int mode=-1;
  bool paused,english,light;
  IntPtr handle;
  internal RecordingIndicator(){
   win.Content=frame;InitPlan();
   win.MouseEnter+=delegate{Hover(true);};
   win.MouseLeave+=delegate{Hover(false);};
   win.SourceInitialized+=delegate{
    handle=new WindowInteropHelper(win).Handle;
    HwndSource.FromHwnd(handle).AddHook(QuickHook);
    StyleWindow();
   };
   reveal.Tick+=delegate{
    if(!win.IsVisible||win.Opacity>0){reveal.Stop();return;}
    if(ContainsPointer())Hover(true);
   };
   pointer.Tick+=delegate{
    if(!win.IsVisible||(!expanded&&!WaitingCard)){pointer.Stop();return;}
    CheckPointer(ContainsPointer()||win.IsMouseCaptureWithin,MouseDownNow(),DateTime.UtcNow);
   };
  }
  void WatchPointer(){
   if(testing||pointer.IsEnabled||(!expanded&&!WaitingCard))return;
   pressed=MouseDownNow();outsideSince=DateTime.MinValue;pointer.Start();
  }
  internal void CheckPointer(bool inside,bool down,DateTime now){
   bool click=down&&!pressed;pressed=down;
   if(!expanded&&!WaitingCard)return;
   hovered=inside;
   if(inside){
    outsideSince=DateTime.MinValue;
    if(Fading){EndTransition(true);SetOpacity(1);}
    return;
   }
   if(outsideSince==DateTime.MinValue)outsideSince=now;
   if(!Fading&&!click&&now-outsideSince<TimeSpan.FromMilliseconds(preview?140:3000))return;
   if(AutoIcon){
    if(!Fading){fadeStart=now;pointer.Interval=TimeSpan.FromMilliseconds(16);}
    double elapsed=Math.Max(0,(now-fadeStart).TotalMilliseconds);
    if(elapsed<320){
     SetOpacity(1);Narrow(elapsed/320);return;
    }
    if(elapsed<560){
     Narrow(1);
     double t=(elapsed-320)/240;
     SetOpacity(1-(1-IndicatorOpacity/100.0)*t*t*(3-2*t));return;
    }
    minimized=true;
   }
   Expand(false);
  }
  void StyleWindow(){
   if(handle==IntPtr.Zero)return;
   long flags=GetWindowStyle(handle,ExStyle).ToInt64()|ToolWindow|NoActivate;
   // The dot is purely informational, even over another window's controls.
   SetWindowStyle(handle,ExStyle,new IntPtr(mode==0?flags|0x20L:flags&~0x20L));
  }
  internal void Hide(){
   if(mode<0&&!win.IsVisible)return;
   EndTransition(false);reveal.Stop();preview=minimized=false;hovered=false;ClearPlanControls();pointer.Stop();expanded=false;current=null;mode=-1;
   if(win.IsVisible)win.Hide();
   frame.Child=null;primary=secondary=null;clock=source=details=null;
  }
  internal void Close(){Hide();win.Close();}
  internal void Expand(bool show){
   EndTransition(false);
   if(preview&&mode==4)mode=-1;
   preview=false;
   if(!show&&AutoIcon)minimized=true;
   if(plan!=null){
    if(show)OpenRecordingPlan(-1);
    else if(!plan.Any)CloseRecordingPlan();
    else{plan.Folded=true;UpdateIndicator();}
    return;
   }
   if(!IndicatorVisible||RecordMode==0)return;
   if(show&&take==null){OpenRecordingPlan(-1);return;}
   pointer.Stop();expanded=show;mode=-1;Update();
  }
  void Go(bool settings){
   Expand(false);Open();
   if(settings){section=Section.Recording;Page(true);}
   else{Page(false);ShowApps(false,RecordingMic);}
  }
  static TextBlock Label(string text,double size,string color){
   return new TextBlock{Text=text,FontSize=size,Foreground=BrushOf(color),VerticalAlignment=VerticalAlignment.Center,
    FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
  }
  static Button ActionButton(string label,Action click){
   var button=new Button{Content=label,Style=(Style)w.FindResource(typeof(Button)),Height=32,
    Margin=new Thickness(3,0,3,0),Padding=new Thickness(4,0,4,0),FontSize=12.5,Focusable=false};
   AutomationProperties.SetName(button,label);
   button.Click+=delegate{click();};return button;
  }
  Border Dot(double size,bool blink){
   var dot=new Border{Width=size,Height=size,CornerRadius=new CornerRadius(size/2),
    Background=current==null?BrushOf("sub"):paused?BrushOf("warn"):recordingRed,VerticalAlignment=VerticalAlignment.Center};
   if(blink&&!paused&&!testing)
    dot.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,.12,TimeSpan.FromMilliseconds(550)){
     AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
   return dot;
  }
  static Border ReadyIcon(){
   return new Border{Width=19,Height=19,CornerRadius=new CornerRadius(10),
    BorderBrush=BrushOf("accent"),BorderThickness=new Thickness(1.5),
    Child=new Border{Width=9,Height=9,CornerRadius=new CornerRadius(5),Background=BrushOf("accent")}};
  }
  string Kind{get{return RecordingKinds(current,!expanded);}}
  Grid CompactIcon(){
   var icon=new Grid{Width=38,Height=38,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
   if(current==null){
    string symbol=plan==null?null:PlanSymbol();
    if(symbol==null)icon.Children.Add(ReadyIcon());
    else{var mark=Glyph(symbol);mark.Foreground=BrushOf("accent");icon.Children.Add(mark);}
   }else{
    var mark=Glyph(current.Mic?"\uE720":current.AppOnly?"\uECAA":"\uE767");
    mark.Foreground=BrushOf("ink");mark.FontSize=18;icon.Children.Add(mark);
    var dot=Dot(8,false);dot.HorizontalAlignment=HorizontalAlignment.Right;dot.VerticalAlignment=VerticalAlignment.Top;
    dot.Margin=new Thickness(0,4,4,0);icon.Children.Add(dot);
   }
   return icon;
  }
  void Build(){
   kindLabel=clock=source=details=null;primary=secondary=null;
   foreach(string key in new[]{"chip","hover","ink","accent","edge","minusHover","plusHover"})win.Resources[key]=BrushOf(key);
   frame.CornerRadius=new CornerRadius(mode==2&&!expanded?20:14);
   frame.Background=mode==0?Brushes.Transparent:BrushOf("card");
   frame.BorderThickness=new Thickness(mode==0?0:1);
   frame.BorderBrush=current==null?BrushOf("edge"):paused?BrushOf("warn"):recordingRed;
   frame.ToolTip=null;
   if(mode==0){
    win.Width=win.Height=18;frame.Child=Dot(12,true);return;
   }
   if(expanded){BuildDetails();return;}
   bool small=mode==2;
   win.Width=small?40:current==null?168:206;win.Height=small?40:48;
   string title=mode==4?T("Kayıt seçimi","Recording setup"):T("Kayıt ayrıntıları","Recording details");
   var body=new Grid{Background=Brushes.Transparent,Cursor=Cursors.Hand};
   body.MouseLeftButtonUp+=(sender,e)=>{e.Handled=true;Expand(true);};
   AutomationProperties.SetName(body,title);
   frame.Child=body;
   body.Children.Add(CompactIcon());
   if(small)return;
   var lines=new StackPanel{Margin=new Thickness(41,0,10,0),VerticalAlignment=VerticalAlignment.Center};
   var top=new DockPanel();
   if(current!=null){
    clock=Label("",13,"ink");DockPanel.SetDock(clock,Dock.Right);top.Children.Add(clock);
   }else{
    var arrow=Glyph("\uE76C");arrow.FontSize=12;arrow.Foreground=BrushOf("sub");
    arrow.HorizontalAlignment=HorizontalAlignment.Right;arrow.Margin=new Thickness(0,0,12,0);
    body.Children.Add(arrow);
   }
   top.Children.Add(kindLabel=Label(paused?T("Duraklatıldı","Paused"):mode==4?title:current==null?T("Kayda hazır","Ready to record"):Kind,
    13,current==null?"ink":paused?"warn":"minusInk"));
   lines.Children.Add(top);
   source=Label("",11.5,current==null?"accent":"sub");source.Margin=new Thickness(0,1,0,0);
   lines.Children.Add(source);body.Children.Add(lines);
   if(preview&&!testing)lines.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));
  }
  void BuildDetails(){
   win.Width=292;win.Height=197;
   var stack=new StackPanel{Margin=new Thickness(10,6,10,7)};
   var head=new DockPanel();
   var close=ActionButton(T("Küçült","Collapse"),()=>Expand(false));
   close.Content=Glyph("\uE70E");close.Width=28;close.Height=27;close.Margin=new Thickness(7,0,0,0);
   close.Background=Brushes.Transparent;DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
   clock=Label("",16,"ink");DockPanel.SetDock(clock,Dock.Right);head.Children.Add(clock);
   var dot=Dot(10,false);dot.Margin=new Thickness(0,0,8,0);head.Children.Add(dot);
   head.Children.Add(kindLabel=Label(paused?T("Duraklatıldı","Paused"):Kind,14,paused?"warn":"ink"));
   stack.Children.Add(head);
   {
    source=Label("",12.5,"accent");source.TextWrapping=TextWrapping.Wrap;
    stack.Children.Add(new ScrollViewer{Height=43,Content=source,Margin=new Thickness(0,3,0,0),
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    details=Label("",12,"sub");details.Height=23;stack.Children.Add(details);
   }
   var buttons=new UniformGrid{Rows=1,Margin=new Thickness(-3,6,-3,0)};
   primary=ActionButton(paused?T("Devam et","Resume"):T("Duraklat","Pause"),PauseRecording);
   secondary=ActionButton(T("Kaydı bitir","Stop recording"),StopRecording);
   secondary.Background=BrushOf("minusFill");secondary.Foreground=BrushOf("minusInk");
   buttons.Children.Add(primary);buttons.Children.Add(secondary);stack.Children.Add(buttons);
   var links=new UniformGrid{Rows=1,Margin=new Thickness(-3,7,-3,0)};
   links.Children.Add(ActionButton(T("Kaynakları ayarla","Edit sources"),()=>Go(false)));
   links.Children.Add(ActionButton(T("Kayıt ayarları","Recording settings"),()=>Go(true)));
   stack.Children.Add(links);frame.Child=stack;
  }
  internal void Update(){
   if(Fading&&!AutoIcon)EndTransition(true);
   if(mode>=3)ClearPlanControls();
   if(mode>=3||current!=take||RecordMode==0)expanded=false;
   if(current!=take||!AutoIcon)preview=minimized=false;
   if(!expanded&&!WaitingCard)pointer.Stop();
   bool hold=take!=null&&take.Paused;
   if(mode!=RestMode||current!=take||paused!=hold||english!=cfg.English||light!=cfg.Light){
    EndTransition(false);current=take;paused=hold;mode=RestMode;english=cfg.English;light=cfg.Light;
    StyleWindow();Build();
   }
   if(mode!=0){
    if(clock!=null)clock.Text=current==null?"":current.ElapsedText;
    if(kindLabel!=null&&current!=null&&!paused)kindLabel.Text=Kind;
    string caption=current==null?T("Kaynak seç","Select sources"):current.Caption;
    if(source!=null)source.Text=expanded?String.Join("\n",current.Sources.Select(s=>s.Name).Distinct()):caption;
    if(details!=null)details.Text=(current.Mp3?T("MP3 · Geçici WAV","MP3 · Temp WAV"):"WAV")+"   ·   "+current.SizeText+" / "+SizeLabel((int)(current.MaxBytes/1048576))+
     (current.LimitSeconds>0?"   ·   "+DurationLabel(current.LimitSeconds/60):"");
    if(!expanded)frame.ToolTip=AutoIcon?null:current==null?T("Kayıt seçenekleri","Recording options"):caption;
   }
   var area=SystemParameters.WorkArea;
   win.Left=Math.Max(area.Left,area.Right-win.Width-18);
   win.Top=area.Top+Math.Max(0,Math.Min(44,area.Height-win.Height));
   if(!Fading)SetOpacity(expanded||WaitingCard||mode==0||hovered?1:IndicatorOpacity/100.0);
   if(!testing&&!win.IsVisible)win.Show();
   WatchPointer();
  }
 }
}
