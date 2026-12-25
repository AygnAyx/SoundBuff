using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Ses {
 static ImageSource AppIconSource(string file){
  if(String.IsNullOrEmpty(file)||file.Length<=2||file[1]!=':')return null;
  try{
   using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(file)){
    if(ico==null)return null;
    var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    source.Freeze();return source;
   }
  }catch{return null;}
 }
 static Image AppIconImage(ImageSource source,double size){
  var image=new Image{Source=source,Width=size,Height=size,Stretch=Stretch.Uniform,UseLayoutRounding=false,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
  return image;
 }
 static int AppCap(string key){return AppLevel.Ceiling(cfg.AppLevels,key);}
 static bool IsAppPassive(string key){return key!=null&&cfg.AppLevels.Any(p=>p.Key==key&&p.Passive);}
 static Border PassiveBadge(bool onIcon=false){
  var dot=new Border{Width=19,Height=19,Background=Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Right,
   VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
  if(!onIcon)dot.Child=new Border{Width=10,Height=10,CornerRadius=new CornerRadius(5),Background=new SolidColorBrush(Color.FromRgb(146,155,169))};
  string message=T("Pasif · SoundBuff bu uygulamayı kontrol etmiyor. Aygıt değiştirilmedi. Çıkışın ortak APO işlemesi devam edebilir.",
   "Paused · SoundBuff is not controlling this app. The output was not changed. Shared APO processing may still apply.");
  dot.ToolTip=new ToolTip{Content=new TextBlock{Text=message,MaxWidth=265,TextWrapping=TextWrapping.Wrap}};
  ToolTipService.SetInitialShowDelay(dot,150);AutomationProperties.SetName(dot,message);return dot;
 }
 static readonly SessionAudio mixer=new SessionAudio();
 static readonly Dictionary<string,AppRow> appRows=new Dictionary<string,AppRow>();
 static AppRow generalRow;
 static int lastMixLevel=-1;
 static bool appsTab,mixRunning,mixDirty;
 static readonly DispatcherTimer mixTimer=new DispatcherTimer();
 static readonly HashSet<string> mixWarnings=new HashSet<string>();
 static string mixerOutput;
 static bool mixerPaused,mixerMuted;
 static List<SoundSession> lastSessions=new List<SoundSession>();
 static readonly DispatcherTimer mixSave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
 static string MixScope{get{return cfg.ShareApps?"*":ActiveKey;}}
 static void SaveMix(){
  mixSave.Stop();
  if(mixDirty){Persist();mixDirty=false;}
 }
 static Dictionary<string,int> renderLimits;
 static bool historyOpen;
 static void ShowHistory(int count){
  Txt("historyTitle").Text=T("Geçmiş","History")+"  ·  "+count;
  Txt("historyArrow").Text=historyOpen?"\uE70D":"\uE76C";
  UI<Border>("pastCard").Visibility=historyOpen&&count>0?Visibility.Visible:Visibility.Collapsed;
 }
 static void BindMixer(){
  BindFeedback();
  UI<ContentControl>("mixGlyph").Content=MixerGlyph(16);
  Btn("historyButton").Click+=delegate{
   historyOpen=!historyOpen;ShowHistory(UI<StackPanel>("historyRows").Children.Count);
   if(historyOpen){
    var list=UI<ScrollViewer>("appScroll");
    list.UpdateLayout();UI<Grid>("historyHeading").BringIntoView();
    list.ScrollToVerticalOffset(Math.Max(0,UI<Grid>("historyHeading").TranslatePoint(new Point(),UI<StackPanel>("appRows")).Y-4));
   }
  };
  generalRow=new AppRow(null);
  UI<Grid>("mixHeader").Children.Add(generalRow.root);
  Btn("mainLevels").Click+=delegate{ShowApps(false);};
  Btn("appLevels").Click+=delegate{ShowApps(true);};
  UI<CheckBox>("shareApps").Click+=delegate{ShareApps(UI<CheckBox>("shareApps").IsChecked==true);};
  mixSave.Tick+=delegate{SaveMix();};
  if(testing)return;
  peakTimer.Tick+=delegate{ReadPeaks();};
  mixTimer.Interval=TimeSpan.FromMilliseconds(400);
  mixTimer.Tick+=delegate{PollMixer();};mixTimer.Start();
 }
 static void MixerLabels(){
  Tip("mainLevels",T("Genel","General"));
  Tip("appLevels",T("Uygulamalar","Applications"));
  Txt("generalTabLabel").Text=T("Genel","General");Txt("appsTabLabel").Text=T("Uygulamalar","Applications");
  ShowHistory(UI<StackPanel>("historyRows").Children.Count);
  Tip("micLevels",T("Mikrofon","Microphone"));
  Txt("micTabLabel").Text=T("Mikrofon","Microphone");
  Pick(Btn("micLevels"),micTab);Pick(Btn("mainLevels"),!appsTab&&!micTab);Pick(Btn("appLevels"),appsTab);
  var check=UI<CheckBox>("shareApps");
  Txt("shareLabel").Text=T("Tüm çıkışlarda aynı uygulama seviyelerini kullan","Use the same app levels on all outputs");
  AutomationProperties.SetName(check,Txt("shareLabel").Text);
  check.ToolTip=T("Bu çıkışta ayarladığın uygulama seviyelerini tüm çıkışlarda kullan. Kapatınca ayrı ayarlara dönersin.",
   "Use this output’s saved app levels on all outputs. Turn off to return to individual settings.");
  check.IsChecked=cfg.ShareApps;
  if(generalRow!=null)generalRow.UpdateGeneral();
 }
 static void ShowApps(bool enabled,bool microphone=false){
  CloseAppDetail();
  appsTab=enabled;micTab=microphone;
  if(!micTab)LeaveMic();
  UI<Grid>("micPanel").Visibility=micTab?Visibility.Visible:Visibility.Collapsed;
  if(micTab||appsTab)PollMic();
  UI<StackPanel>("mainVolume").Visibility=enabled||micTab?Visibility.Collapsed:Visibility.Visible;
  UI<StackPanel>("generalDetails").Visibility=enabled||micTab?Visibility.Collapsed:Visibility.Visible;
  UI<Grid>("appVolume").Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
  MixerLabels();
  if(enabled){PaintChrome();generalRow.UpdateGeneral();RenderMix(lastSessions,false);PollMixer();}
  else{SaveMix();PollMixer();}
 }
 static void MixerState(){
  bool changed=mixerOutput!=ActiveKey||mixerPaused!=cfg.Paused;
  bool levelChanged=lastMixLevel!=Level;
  if(!changed&&!cfg.Paused&&!applyingSwitch&&Available&&lastMixLevel>0&&Level>lastMixLevel)
   RaiseMaxApps(lastMixLevel,Level,MixScope);
  lastMixLevel=Level;
  generalRow.UpdateGeneral();
  bool muteChanged=mixerMuted!=Master.Muted;
  mixerMuted=Master.Muted;
  mixerOutput=ActiveKey;mixerPaused=cfg.Paused;
  UI<CheckBox>("shareApps").IsEnabled=!cfg.Paused&&!String.IsNullOrEmpty(ActiveKey);
  if(changed){
   UI<ScrollViewer>("appScroll").ScrollToTop();
   lastSessions.Clear();
   if(appsTab)RenderMix(lastSessions,false);
  }
  if(changed||levelChanged||muteChanged)PollMixer();
  if(muteChanged)foreach(var row in appRows.Values)row.Paint();
 }
 static void RaiseMaxApps(int before,int after,string scope){
  if(before<=0||before>=after)return;
  bool edited=false;
  foreach(var rule in cfg.AppLevels){
   // A saved value above the old ceiling was only temporarily clipped.
   if(IsAppPassive(rule.Key)||rule.Output!=scope||rule.Level!=before)continue;
   var session=lastSessions.Where(s=>(scope=="*"||s.Output==scope)&&s.Key==rule.Key)
    .OrderByDescending(s=>s.Playing).ThenByDescending(s=>s.Level).FirstOrDefault();
   // Keep a quieter Windows mixer setting, and leave dormant capped values intact.
   if(session!=null&&session.Level<before)continue;
   rule.Level=Math.Min(after,AppCap(rule.Key));
   edited=true;
  }
  if(edited){mixDirty=true;mixSave.Stop();mixSave.Start();}
 }
 static void PutLevel(string scope,string key,string name,int level,bool? muted=null){
  var old=cfg.AppLevels.Find(x=>x.Output==scope&&x.Key==key);
  cfg.AppLevels.RemoveAll(x=>x.Output==scope&&x.Key==key);
  if(level<0&&old!=null&&old.Cap<AppCap(key)){
   // Forgetting the endpoint volume must not remove the last app ceiling.
   cfg.AppLevels.RemoveAll(x=>x.Key==key&&x.Output==AppLevel.LimitOnly);
   cfg.AppLevels.Add(new AppLevel{Key=key,Name=name,Output=AppLevel.LimitOnly,Limit=old.Cap});
  }
  if(level>=0)cfg.AppLevels.Add(new AppLevel{Output=scope,Key=key,Name=name,Level=Math.Min(1000,level),Muted=muted,
   Limit=old==null?1000:old.Cap,Passive=old!=null&&old.Passive,Linked=old!=null&&old.Linked});
 }
 static void ShareApps(bool on){
  if(on==cfg.ShareApps||cfg.Paused||ActiveKey=="")return;
  if(on){
   // Preserve device-specific values so leaving shared mode is reversible.
   foreach(var r in cfg.AppLevels.Where(x=>x.Output==ActiveKey).ToArray()){
    PutLevel("*",r.Key,r.Name,r.Level,r.Muted);
    var shared=cfg.AppLevels.Find(x=>x.Output=="*"&&x.Key==r.Key);
    shared.Limit=Math.Min(shared.Cap,r.Cap);shared.Passive=r.Passive;
   }
  }
  cfg.ShareApps=on;
  MixerLabels();Persist();
  RenderMix(lastSessions,false);
  PollMixer();
 }
 static void StopMixer(){StopPeakBars();mixTimer.Stop();StopCopies();SaveMix();}
 static void PollMixer(int requested=-1,Dictionary<string,int> targets=null,bool allApps=false){
  if(testing||mixRunning||exiting)return;
  var passiveKeys=new HashSet<string>(cfg.AppLevels.Where(r=>r.Passive).Select(r=>r.Key));
  var rules=cfg.AppLevels.Where(x=>(cfg.ShareApps==(x.Output=="*")||x.Cap<1000)&&!passiveKeys.Contains(x.Key)).ToList();
  // A new Windows session can open on any endpoint, including while hidden.
  bool capped=!cfg.Paused&&rules.Any(r=>r.Cap<1000);
  if(take!=null&&!take.Done||ChoosingApps||WatchingApps)allApps=true;
  bool showing=appsTab&&w.IsVisible&&(UI<Grid>("appVolume").IsVisible||UI<Border>("appDetail").IsVisible)&&w.WindowState!=WindowState.Minimized;
  bool floating=panel!=null&&panel.MixerOpen;
  bool home=!appsTab&&w.IsVisible&&w.WindowState!=WindowState.Minimized&&UI<ScrollViewer>("outputScroll").IsVisible;
  bool copying=cfg.AppRoutes.Any(x=>!passiveKeys.Contains(x.Key));
  bool monitor=!cfg.Paused&&(showing&&UI<Grid>("appVolume").IsVisible&&cfg.AppMeters||floating&&cfg.FloatMeters);
  if(!monitor)StopPeakBars();
  if(cfg.Paused||!copying)StopCopies();
  if(cfg.Paused){
   mixer.Reset();
   if(!home&&!WatchingApps)return;
   rules.Clear();copying=false;
  }
  if(!cfg.Paused&&(cfg.AppDestinations.Any(x=>!passiveKeys.Contains(x.Key))||moves.Any(m=>DateTime.UtcNow<m.Value.Deadline.AddSeconds(1))))allApps=true;
  if(!allApps&&!home&&!floating&&!showing&&!copying&&rules.Count==0){mixer.Reset();return;}
  string output=ActiveKey;
  var ids=outputs.Where(x=>x.Online&&(allApps||capped||home||showing||floating||copying||cfg.ShareApps||rules.Any(r=>r.Output==x.Id))).Select(x=>x.Id)
   .Concat(new[]{output}).Where(id=>!String.IsNullOrEmpty(id)).Distinct().ToArray();
  mixRunning=true;
  try{
   var errors=new List<string>();
   var limits=new Dictionary<string,int>();
   if(requested>=0)targets=new Dictionary<string,int>{{output,requested}};
   var before=new Dictionary<string,int>();
   var readings=mixer.Read(ids,rules,cfg.ShareApps,errors,id=>{
    int actual=MixLimit(id),target;
    if(targets!=null&&targets.TryGetValue(id,out target)&&target>actual){
     before[id]=actual;actual=target;
    }
    limits[id]=actual;return actual;
   },before,targets==null&&(monitor||!cfg.Paused&&(home||showing||floating)&&gainChecks.Values.Any(c=>!c.Done)),
    ChoosingApps?new Action<string>(key=>plan.Heard[key]=DateTime.UtcNow.AddSeconds(3)):null);
   if(targets!=null){
    foreach(var bridge in bridges.Values){
     int target;
     if(!targets.TryGetValue(bridge.TargetId,out target)||target<=0)continue;
     var rule=rules.Find(r=>r.Key==bridge.App&&r.Output==ScopeFor(bridge.TargetId));
     int cap=AppCap(bridge.App);
     int wanted=rule==null?cap:Math.Min(cap,rule.Target);
     bridge.Gain=Math.Min(bridge.Gain,wanted/(float)target);
    }
    return;
   }
   mixErrors=new HashSet<string>(errors);
   silentOutputs.Clear();
   foreach(var id in ids.Where(i=>i!=output)){
    try{if(Master.OutputMuted("{0.0.0.00000000}."+id))silentOutputs.Add(id);}
    catch{mixErrors.Add(id);}
   }
   // Use the same endpoint sample for every app and copy in this frame.
   renderLimits=limits;
   if(cfg.MixerMuted.RemoveAll(id=>ids.Contains(id)&&!mixErrors.Contains(id)&&!OutputSilent(id))>0)Persist();
   if(!cfg.Paused&&cfg.AppDestinations.Count>0)FollowAppDestinations(readings);
   if(copying)AppendCopies(readings);
   lastSessions=readings;
   if(WatchingApps)ShareWindows(readings);
   if(ChromeConnected&&showing){PaintChrome();PollChromeTabs();}
   if(!cfg.Paused&&(home||showing||floating||allApps))InspectMix(readings,limits);
   if(appEditor!=null)appEditor.Refresh();
   if(!monitor)mixer.ReleaseMeters();
   if(home||showing)UpdatePlayingOutputs(readings,limits);
   if(showing){generalRow.UpdateGeneral();RenderMix(lastSessions,errors.Contains(output));}
   if(floating)panel.RenderMixer(lastSessions,errors.Contains(output));
   if(monitor)StartPeakBars();
  }finally{renderLimits=null;mixRunning=false;}
 }
 static double AppPosition(int n){return n<=100?n:100+(n-100)/9.0;}
 static int AppPercent(double x){return (int)Math.Round(x<=100?x:100+9*(x-100));}
 static void PaintLevelPalette(Slider bar,int n){
  var fill=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(7,0),
    EndPoint=new Point(7+Math.Max(1,bar.ActualWidth-14)*200/Math.Max(1,bar.Maximum),0)};
   fill.GradientStops.Add(new GradientStop(ReadingColor(0),0));
   fill.GradientStops.Add(new GradientStop(ReadingColor(100),.5));
   fill.GradientStops.Add(new GradientStop(ReadingColor(250),.5));
   fill.GradientStops.Add(new GradientStop(ReadingColor(500),.75));
   fill.GradientStops.Add(new GradientStop(ReadingColor(1000),1));
   fill.Freeze();bar.Foreground=fill;bar.Background=new SolidColorBrush(ReadingColor(n));
 }
 // A shared non-interactive readout, above any clipping scroll viewers.
 static class VolumeHint {
  static Slider owner;
  static readonly TextBlock label=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  static readonly TranslateTransform offset=new TranslateTransform();
  static readonly Border bubble=new Border{Child=label,IsHitTestVisible=false,Width=52,Height=24,
   BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),RenderTransform=offset,
   HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
  internal static string Text{get{return owner==null?null:label.Text;}}
  internal static void Bind(Slider bar){
   bar.PreviewMouseMove+=(sender,e)=>Show(bar,e.GetPosition(bar));
   bar.MouseLeave+=delegate{Hide(bar);};
   bar.PreviewMouseWheel+=delegate{Hide(bar);};
   bar.Unloaded+=delegate{Hide(bar);};
   bar.IsVisibleChanged+=delegate{if(!bar.IsVisible)Hide(bar);};
   bar.IsEnabledChanged+=delegate{if(!bar.IsEnabled)Hide(bar);};
   bar.ToolTipOpening+=(sender,e)=>{if(owner==bar)e.Handled=true;};
  }
  internal static void Hide(Slider bar){
   if(owner!=bar)return;
   owner=null;bubble.Visibility=Visibility.Collapsed;
  }
  internal static void Show(Slider bar,Point point){
   // LimitLines owns the pointer while a limit or blocked section is explained.
   if(!bar.IsEnabled||!ToolTipService.GetIsEnabled(bar)||point.X<0||point.X>bar.ActualWidth||
      point.Y<0||point.Y>bar.ActualHeight){Hide(bar);return;}
   var track=bar.Template.FindName("PART_Track",bar) as Track;
   if(track==null||track.ActualWidth<=0)return;
   double x=track.ValueFromPoint(bar.TranslatePoint(point,track));
   if(double.IsNaN(x))return;
   x=Math.Max(bar.Minimum,Math.Min(bar.Maximum,x));
   if(bar.IsSnapToTickEnabled&&bar.TickFrequency==1)x=Math.Floor(x+.5);
   int raw=bar==slider?At(x):AppPercent(x);
   if(generalRow!=null&&bar==generalRow.bar)raw=Math.Max(Min,raw);
   var window=Window.GetWindow(bar);
   if(window==null)return;
   var frame=window.Content as Border;
   var host=(frame==null?window.Content:frame.Child) as Grid;
   if(host==null)return;
   if(bubble.Parent!=host){
    if(bubble.Parent!=null)((Grid)bubble.Parent).Children.Remove(bubble);
    Panel.SetZIndex(bubble,1000);host.Children.Add(bubble);
   }
   owner=bar;label.Text=P(raw);label.Foreground=BrushOf("ink");
   bubble.Background=BrushOf("bg");bubble.BorderBrush=BrushOf("accent");
   var anchor=bar.TranslatePoint(new Point(point.X,bar.ActualHeight/2),host);
   offset.X=Math.Round(Math.Max(0,Math.Min(host.ActualWidth-bubble.Width,anchor.X-bubble.Width/2)));
   offset.Y=Math.Round(Math.Max(0,anchor.Y-bubble.Height-13));
   bubble.Visibility=Visibility.Visible;
  }
 }
 // Use the same scale and thumb inset as the mixer. The overlay never
 // takes mouse capture, including when a limit coincides with the thumb.
 internal sealed class LimitLines:FrameworkElement {
  sealed class Mark {
   internal int Level;
   internal bool Device;
   internal string Text;
  }
  readonly List<Mark> marks=new List<Mark>();
  readonly Slider slider;
  ToolTip tip;
  bool light;
  Pen stripes;
  internal int Barrier{get;private set;}
  internal string Reason{get;private set;}
  internal LimitLines(Grid host,Slider bar){
   Barrier=1000;slider=bar;Height=bar.Height;Margin=bar.Margin;VerticalAlignment=VerticalAlignment.Top;
   IsHitTestVisible=false;
   if(host.Background==null)host.Background=Brushes.Transparent;
   host.Children.Add(this);
   host.PreviewMouseMove+=(sender,e)=>{
    if(marks.Count==0&&Reason==null)return;
    var point=e.GetPosition(this);
    if(e.LeftButton==MouseButtonState.Pressed||point.Y<0||point.Y>ActualHeight){HideTip();return;}
    Hover(point.X);
   };
   host.MouseLeave+=delegate{HideTip();};
   host.PreviewMouseDown+=delegate{HideTip();};
   host.PreviewMouseWheel+=delegate{HideTip();};
   IsVisibleChanged+=delegate{if(!IsVisible)HideTip();};
   bar.ValueChanged+=delegate{if(marks.Count>0||Reason!=null)InvalidateVisual();};
  }
  internal double X(int raw){return 7+Math.Max(0,ActualWidth-14)*AppPosition(raw)/200;}
  internal string TipText{get{return tip!=null&&tip.IsOpen?((TextBlock)tip.Content).Text:null;}}
  internal void HideTip(){
   if(tip==null)return;
   tip.IsOpen=false;tip=null;ToolTipService.SetIsEnabled(slider,true);
  }
  internal void Hover(double x){
   string text=null;double location=0;
   foreach(var m in marks){
    if(Math.Abs(X(m.Level)-x)>7)continue;
    location=X(m.Level);
    text+=(text==null?"":"\n")+m.Text;
   }
   bool blocked=Reason!=null&&x>=X(Barrier)&&x<=ActualWidth;
   if(blocked&&text==null){text=Reason;location=X(Barrier);}
   if(text==null){HideTip();return;}
   if(TipText==text)return;
   HideTip();VolumeHint.Hide(slider);ToolTipService.SetIsEnabled(slider,false);
   tip=new ToolTip{PlacementTarget=this,Placement=PlacementMode.Top,PlacementRectangle=new Rect(location,0,1,Height),
    VerticalOffset=-4,IsHitTestVisible=false,Background=BrushOf("bg"),BorderBrush=BrushOf("line"),Padding=new Thickness(10,7,10,7),
    Content=new TextBlock{Text=text,FontSize=12,MaxWidth=300,TextWrapping=TextWrapping.Wrap,Foreground=BrushOf(blocked?"warn":"ink")}};
   tip.IsOpen=true;
  }
  internal void Update(int app,string id,int cap=1000,List<Endpoint> group=null){
   string reason=LimitReason(cap,app,id,group);
   var next=new List<Mark>();
   if(app<1000)next.Add(new Mark{Level=app,Text=T("Uygulama ses sınırı","App volume limit")+" · "+P(app)});
   if(group!=null){
    foreach(var ep in group)DeviceMark(next,ep);
   }else{
    var ep=outputs.Find(e=>e.Id==id);
    if(ep!=null)DeviceMark(next,ep);
   }
   if(Margin!=slider.Margin)Margin=slider.Margin;
   if(Reason==reason&&Barrier==cap&&light==cfg.Light&&marks.Count==next.Count&&!marks.Where((m,i)=>m.Text!=next[i].Text||m.Level!=next[i].Level).Any())return;
   Barrier=cap;Reason=reason;
   if(light!=cfg.Light)stripes=null;
   light=cfg.Light;HideTip();marks.Clear();marks.AddRange(next);
   var help=marks.Select(m=>m.Text).ToList();
   if(reason!=null)help.Add(reason);
   AutomationProperties.SetHelpText(slider,String.Join("\n",help));
   InvalidateVisual();
  }
  static void DeviceMark(List<Mark> list,Endpoint ep){
   var profile=cfg.SharedSettings?cfg.CommonProfile:cfg.Profiles.Find(p=>p.Id==ep.Id);
   if(profile==null||profile.Limit>=1000||profile.Limit<100)return;
   if(cfg.SharedSettings&&list.Any(m=>m.Device))return;
   string label=cfg.SharedSettings?T("Ortak aygıt sınırı","Shared device limit"):
    T("Aygıt ses sınırı","Device volume limit")+" · "+CompactDeviceName(ep);
   list.Add(new Mark{Level=profile.Limit,Device=true,Text=label+" · "+P(profile.Limit)});
  }
  protected override void OnRender(DrawingContext dc){
   if(ActualWidth<14)return;
   double thumb=X(AppPercent(slider.Value)),cy=Height/2;
   if(Reason!=null){
    if(stripes==null){
     stripes=new Pen(BrushOf("bg"),2.6);
     stripes.Freeze();
    }
    for(double x=Math.Round(X(Barrier))+1;x+4<ActualWidth-3;x+=6){
     if(x+4<=thumb-7||x>=thumb+7)dc.DrawLine(stripes,new Point(x,cy+2),new Point(x+3,cy-2));
    }
   }
   if(marks.Count==0)return;
   var device=new SolidColorBrush(light?Color.FromRgb(24,91,176):Color.FromRgb(139,201,255));
   var outline=new Pen(BrushOf("bg"),1);
   foreach(var m in marks){
    double x=Math.Round(X(m.Level));
    bool shared=marks.Any(other=>other.Device!=m.Device&&Math.Abs(X(other.Level)-x)<3);
    double top=cy-10,bottom=cy+7;
    if(shared){if(m.Device)top=cy;else bottom=cy;}
    var ink=m.Device?device:BrushOf("warn");
    dc.DrawRoundedRectangle(ink,outline,new Rect(x-1.5,top,3,bottom-top),1,1);
    if(Math.Abs(thumb-x)<7&&(!shared||!m.Device))
     dc.DrawRoundedRectangle(ink,outline,new Rect(x-3,top,6,3),1,1);
   }
  }
 }
 internal sealed partial class AppRow{
  const int TrackLeft=47,LabelLeft=TrackLeft+5;
  internal readonly LimitLines limits;
  internal readonly Grid root=new Grid{Height=70,Margin=new Thickness(0,0,7,0)};
  internal readonly Slider bar=new Slider{Minimum=0,Maximum=200,SmallChange=1,LargeChange=5,
   IsMoveToPointEnabled=true,Height=22,Cursor=Cursors.Hand,
   VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(TrackLeft,24,43,0)};
  internal readonly Button mute=new Button{Width=36,Height=36,FontSize=16,Margin=new Thickness(0,0,1,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  internal readonly Button mic=new Button{Width=34,Height=34,Margin=new Thickness(0,0,41,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  internal readonly Button assign=new Button{Width=34,Height=34,FontSize=16,Margin=new Thickness(0,0,80,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(0)};
  internal readonly MenuItem forget=new MenuItem();
  readonly TextBlock name=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(LabelLeft,5,102,0),
   VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
  readonly TextBlock amount=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,47,0),
   VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right};
  readonly Border icon=new Border{Width=36,Height=36,CornerRadius=new CornerRadius(10),HorizontalAlignment=HorizontalAlignment.Left};
  readonly string key;
  readonly bool compact;
  bool General{get{return key==null;}}
  internal readonly Border separator=new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Opacity=.68,Margin=new Thickness(LabelLeft,0,0,0)};
  string title,scope,output,iconPath;
  bool updating,muted,editingBar,sourceSilent,unverified,copyUnavailable;
  int requestedValue,appLimit=1000;
  bool passive;
  internal readonly Border passiveDot=PassiveBadge(true);
  bool fromChrome;
  int RowLimit(){return fromChrome&&ChromeConnected?(browser.active?1000:100):Math.Min(appLimit,MixLimit(output));}
  readonly TextBlock[] ticks=new TextBlock[3];
  internal string Reading{get{return amount.Text;}}
  internal readonly TextBlock deviceLabel;
  readonly DockPanel heading;
  internal void IdentifyOutput(Endpoint ep){
   bool show=ep!=null;
   deviceLabel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   deviceLabel.Text=show?CompactDeviceName(ep):"";
   deviceLabel.ToolTip=show?DisplayName(ep):null;
   heading.Margin=new Thickness(36,show?0:2,3,0);
   bar.Height=show?16:20;
   bar.Margin=new Thickness(31,(show?27:21)-(cfg.FloatMeters?2:0),0,0);
   LayoutSignal();
   if(show)AutomationProperties.SetName(bar,name.Text+" · "+DisplayName(ep));
  }
  internal AppRow(string id,bool small=false){
   compact=small;key=id;bar.Template=(ControlTemplate)w.FindResource("appSlider");
   mute.Style=(Style)w.FindResource("ico");
   icon.SetResourceReference(Border.BackgroundProperty,"chip");
   amount.SetResourceReference(TextBlock.ForegroundProperty,"accent");
   if(!General&&!compact){separator.SetResourceReference(Border.BackgroundProperty,"edge");root.Children.Add(separator);}
   root.Children.Add(icon);root.Children.Add(name);root.Children.Add(amount);root.Children.Add(bar);root.Children.Add(mute);
   if(General){
    name.SetResourceReference(TextBlock.ForegroundProperty,"accent");
    icon.Child=new Control{Template=(ControlTemplate)w.FindResource("mixerSpeaker"),Focusable=false,
     Background=BrushOf("accent"),Foreground=BrushOf("onAccent")};
   }else if(compact){
    root.Height=FloatingPanel.CompactRowHeight;root.Margin=new Thickness(0);
    icon.Width=icon.Height=28;icon.CornerRadius=new CornerRadius(8);
    bar.Height=20;bar.Margin=new Thickness(31,21,0,0);bar.Focusable=false;
    name.FontSize=12;amount.FontSize=12;
    root.Children.Remove(name);root.Children.Remove(amount);
    deviceLabel=new TextBlock{FontSize=10.5,Margin=new Thickness(36,14,3,0),VerticalAlignment=VerticalAlignment.Top,
     TextTrimming=TextTrimming.CharacterEllipsis,Visibility=Visibility.Collapsed};
    deviceLabel.SetResourceReference(TextBlock.ForegroundProperty,"sub");root.Children.Add(deviceLabel);
    heading=new DockPanel{Margin=new Thickness(36,2,3,0),VerticalAlignment=VerticalAlignment.Top};
    name.Margin=new Thickness(0);amount.Margin=new Thickness(5,0,0,0);
    DockPanel.SetDock(amount,Dock.Right);
    heading.Children.Add(amount);heading.Children.Add(name);root.Children.Add(heading);
    mute.Visibility=Visibility.Collapsed;
   }else{
    assign.Style=(Style)w.FindResource("ico");
    assign.Content="\uE713";
    assign.Click+=delegate{OpenRoutePicker(assign,key,title,output);};
    root.Children.Add(assign);
    mic.Style=(Style)w.FindResource("ico");
    mic.Click+=delegate{ToggleAppMic(key);};
    root.Children.Add(mic);
    root.Background=Brushes.Transparent;
    root.ContextMenu=new ContextMenu();
    root.ContextMenu.Items.Add(forget);
    root.ContextMenuOpening+=(sender,e)=>{if(!forget.IsEnabled)e.Handled=true;};
   }
   for(int i=0;i<3;i++){
    var t=ticks[i]=new TextBlock{Margin=new Thickness(LabelLeft,44,47,0),FontSize=12,
     VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=(HorizontalAlignment)i};
    t.SetResourceReference(TextBlock.ForegroundProperty,i==1?"accent":"sub");if(!compact)root.Children.Add(t);
   }
   root.Children.Add(signal);
   if(!compact)limits=new LimitLines(root,bar);
   VolumeHint.Bind(bar);
   if(!General){
    AddBadge(dot,Color.FromRgb(255,201,53),false);
    AddBadge(passiveDot,Color.FromRgb(146,155,169),true);
   }
   bar.SizeChanged+=delegate{Paint();};
   bar.PreviewMouseLeftButtonDown+=delegate{requestedValue=AppPercent(bar.Value);editingBar=true;};
   bar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{Finish();}),true);
   bar.LostMouseCapture+=delegate{Finish();};
   bar.ValueChanged+=delegate{
    if(updating)return;
    int min=General?Min:0,limit=General?MixerMaximum():RowLimit();
    requestedValue=AppPercent(bar.Value);
    double position=Math.Max(AppPosition(min),Math.Min(bar.Value,AppPosition(limit)));
    if(position!=bar.Value){updating=true;bar.Value=position;updating=false;}
    Paint();
    if(!editingBar)CommitValue(false);
   };
   mute.Click+=delegate{if(General)ToggleMixerMute();else CommitValue(true);};
   forget.Click+=delegate{
    if(scope!=ScopeFor(output)||cfg.Paused||IsAppPassive(key))return;
    issues.Remove("cap:"+Slot(output,key));
    PutLevel(scope,key,title,-1);Persist();RenderMix(lastSessions,false);PollMixer();
   };
  }
  internal void UpdateGeneral(){
   if(editingBar||updating)return;
   updating=true;
   try{
    var devices=MixOutputs();
    bool multi=devices.Count>1;
    title=name.Text=T("Genel ses","General volume");
    output=ActiveKey;
    var logo=(Control)icon.Child;
    logo.Background=BrushOf(cfg.Paused?"sub":"accent");logo.Foreground=BrushOf("onAccent");
    ticks[0].Text=P(0);ticks[1].Text=P(100);ticks[2].Text=P(1000);
    AutomationProperties.SetName(bar,title);
    bar.ToolTip=T("Genel ses ve uygulamaların üst sınırı","General volume and app volume ceiling");
    int maximum=devices.Select(OutputCap).DefaultIfEmpty(MaxLevel).Max();
    bar.IsEnabled=CanAdjust&&Min<maximum;
    int value=devices.Select(ep=>MixLimit(ep.Id)).DefaultIfEmpty(Level).Max();
    if(multi)bar.ToolTip=T("Tüm çıkışları ayarla · En yüksek seviye gösterilir","Set all outputs · Shows the highest level");
    unverified=devices.Any(e=>issues.ContainsKey("gain:"+e.Id)&&MixLimit(e.Id)==value);
    limits.Update(1000,null,maximum,devices);
    UpdateHint(multi);
    LayoutSignal();bar.Value=AppPosition(value);Paint();
   }finally{updating=false;}
  }
  internal void UpdateHint(bool multi){
    var hint=Txt("limitHint");
    bool notice=routeNotice!=null&&DateTime.UtcNow<noticeUntil;
    bool warn=limits.Reason!=null&&!cfg.Paused&&!notice&&(multi||!Master.Muted);
    var issue=cfg.Paused?null:issues.Values.LastOrDefault(i=>i.Key!=null&&!i.Seen)??issues.Values.LastOrDefault(i=>i.Key!=null);
    hint.Text=issue!=null?issue.Name+" · "+issue.Reason:notice?routeNotice:warn?limits.Reason:
     multi?T("Tüm çıkışlar aygıt sınırlarına göre ayarlanır.","All outputs respect their device limits."):
     Master.Muted?T("Genel ses kapalı. Uygulama seviyeleri korunuyor.","Muted. App levels are preserved."):
     T("Her uygulama kendi çıkışının ses seviyesiyle sınırlıdır.","Each app is limited by its output volume.");
    hint.ToolTip=issue!=null?issue.Detail:notice?routeNotice:null;
    hint.Foreground=BrushOf(issue!=null||warn?"warn":"sub");
  }
  void Finish(){if(editingBar){editingBar=false;CommitValue(false);}}
  internal void Paint(){
   int n=AppPercent(bar.Value);
   bool blocked=General?MixerSilent():OutputSilent(output)||sourceSilent;
   bool silent=blocked||muted;
   amount.Text=copyUnavailable?"—":(unverified&&n>100&&!silent?T("Hedef ","Target "):"")+P(muted&&!blocked?0:n);
   amount.ToolTip=n>100?T("Hedef seviye. Duyulan ses uygulamanın çıkışına bağlıdır.","Target level. Audible volume depends on the app’s audio path."):null;
   amount.Foreground=silent||passive?BrushOf("sub"):new SolidColorBrush(ReadingColor(n));
   bar.Opacity=passive?.45:silent?.4:1;
   mute.Content=silent?"\uE74F":"\uE767";
   mute.Background=BrushOf(silent?"tint":"chip");mute.Foreground=BrushOf(silent?"accent":"ink");
   mute.IsEnabled=General?!cfg.Paused&&master>=0:!blocked&&!passive&&!copyUnavailable;
   ToolTipService.SetShowOnDisabled(mute,true);
   mute.ToolTip=General?(MixOutputs().Count<=1?MuteLabel():blocked?T("Çıkışların sesini aç","Unmute outputs"):T("Tüm çıkışları sessize al","Mute all outputs")):blocked?T("Kaynak veya çıkış sessizde","Source or output muted"):
    muted?T("Sesi aç","Unmute")+" · "+P(n):T("Sessize al","Mute");
   AutomationProperties.SetName(mute,title+" · "+mute.ToolTip);
   PaintLevelPalette(bar,n);
  }
  void CommitValue(bool toggle){
   if(General){
    if(output==ActiveKey)ApplyMixerLevel(AppPercent(bar.Value));
    UpdateGeneral();return;
   }
   if(updating||scope!=ScopeFor(output)||cfg.Paused||toggle&&(OutputSilent(output)||sourceSilent)||
      output!=ActiveKey&&!outputs.Any(e=>e.Online&&e.Id==output))return;
   if(passive||IsAppPassive(key))return;
   int limit=RowLimit();
   int n=AppPercent(bar.Value);
   var existing=cfg.AppLevels.Find(x=>x.Key==key&&x.Output==scope);
   if(n>limit&&!toggle){
    n=limit;
    updating=true;bar.Value=AppPosition(n);updating=false;
   }
   if(cfg.Warn&&n>200&&(!toggle&&!muted||toggle&&muted)&&!mixWarnings.Contains(output+key)){
    updating=true;
    var reply=MessageBox.Show(compact?panel.MixerOwner:w,title+" · "+P(n)+"\n"+T("Yüksek sesle devam edilsin mi?",
     "Continue at high volume?"),"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No);
    updating=false;
    if(reply!=MessageBoxResult.Yes){
     if(compact)panel.RenderMixer(lastSessions,false);else RenderMix(lastSessions,false);
     return;
    }
    mixWarnings.Add(output+key);
   }
   if(fromChrome){
    if(ChromeConnected)SendMaster(DisplayVolume(n),toggle?!muted:muted);
    return;
   }
   if(!toggle)SetLimitIssue(key,output,title,requestedValue,limit,appLimit);
   bool? state=existing==null?(bool?)null:existing.Muted;
   if(toggle){muted=!muted;state=muted;}
   else if(state.HasValue)state=muted;
   int saved=toggle&&existing!=null&&existing.Level>limit?existing.Level:n;
   PutLevel(scope,key,title,saved,state);forget.IsEnabled=true;
   Paint();mixDirty=true;mixSave.Stop();mixSave.Start();PollMixer();
  }
  internal string AppKey{get{return key;}}
  internal ImageSource BadgeImage{get{return icon.Child is Image?((Image)icon.Child).Source:null;}}
  void Icon(string file){
   if(icon.Child!=null&&(file==null||file==iconPath))return;
   iconPath=file;
   if(key=="system"){
    var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 H8 V8 H0 Z M10,0 H18 V8 H10 Z M0,10 H8 V18 H0 Z M10,10 H18 V18 H10 Z"),
     HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    mark.SetResourceReference(System.Windows.Shapes.Path.FillProperty,"sub");icon.Child=mark;return;
   }
   var image=AppIconSource(file);
   if(image!=null){icon.Child=AppIconImage(image,compact?18:22);return;}
   icon.Child=new TextBlock{UseLayoutRounding=false,FontSize=16,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,
    VerticalAlignment=VerticalAlignment.Center,Text=String.IsNullOrEmpty(title)?"♪":System.Globalization.StringInfo.GetNextTextElement(title).ToUpperInvariant()};
  }
  internal void Update(SoundSession s,AppLevel r){
   if(updating||editingBar)return;
   output=s==null?ActiveKey:s.Output;scope=ScopeFor(output);
   title=s==null?r.Name:s.Name;
   string label=key=="system"?T("Sistem sesleri","System sounds"):title;
   muted=s!=null?s.Muted:r.Muted==true;sourceSilent=s!=null&&s.SourceSilent;
   fromChrome=LinkedChrome(s);
   if(fromChrome)muted=browser.muted;
   UpdateDot(s);
   MixIssue gainIssue;
   unverified=s!=null&&!s.Copied&&issues.TryGetValue("gain:"+output,out gainIssue)&&gainIssue.Key==key;
   copyUnavailable=s!=null&&s.Copied&&(s.Pending||s.Failed);
   passive=IsAppPassive(key);
   passiveDot.Visibility=passive?Visibility.Visible:Visibility.Collapsed;
   appLimit=passive?1000:AppCap(key);
   string status=s!=null&&s.Failed?T("Sınırlı","Limited"):"";
   if(!compact){
    bool canAssign=s!=null&&key!="system";
    assign.Visibility=canAssign?Visibility.Visible:Visibility.Collapsed;
    bool hasMic=canAssign&&PaintAppMic(mic,key,label);
    mic.Visibility=hasMic?Visibility.Visible:Visibility.Collapsed;
    assign.Margin=new Thickness(0,0,hasMic?80:41,0);
    int pad=hasMic?78:canAssign?39:0;
    name.Margin=new Thickness(LabelLeft,5,(unverified?128:102)+pad,0);
    amount.Margin=new Thickness(0,5,47+pad,0);
    bar.Margin=new Thickness(TrackLeft,24,43+pad,0);
    foreach(var tick in ticks)tick.Margin=new Thickness(LabelLeft,44,47+pad,0);
    if(canAssign){
     var rule=RouteFor(key);
     bool copied=s.Copied;
     if(copied)status=sourceSilent?T("Kaynak sessiz","Source silent"):s.Failed?T("Kopya hatası","Copy error"):s.Pending?T("Bağlanıyor","Connecting"):T("Kopya","Copy");
     else if(rule!=null)status="+"+rule.Copies.Count;
     assign.ToolTip=T("Uygulama ayarları · Taşı veya kopyala","App settings · Move or copy");
     AutomationProperties.SetName(assign,label+" · "+assign.ToolTip);
     Pick(assign,!passive&&rule!=null);
    }
   }
   if(passive)status=(s!=null&&s.Copied?T("Kopya · ","Copy · "):"")+T("Pasif","Paused");
   LayoutSignal(s!=null&&s.Playing);
   name.Text=label+(status==""?"":"  ·  "+status);
   name.ToolTip=name.Text;
   string file=s!=null?s.Path:key.StartsWith("exe:",StringComparison.Ordinal)?key.Substring(4):null;
   Icon(file);
   forget.Header=T("Kayıtlı seviyeyi unut","Forget saved level");
   forget.IsEnabled=r!=null&&!passive;
   AutomationProperties.SetName(forget,label+" · "+forget.Header);
   AutomationProperties.SetName(bar,label);
   if(bar.IsMouseCaptureWithin)return;
   updating=true;
   try{
    ticks[0].Text=P(0);ticks[1].Text=P(100);ticks[2].Text=P(1000);
    int actual=MixLimit(output),cap=Math.Min(actual,appLimit);
    int shown=s==null?Math.Min(cap,r.Target):Math.Min(actual,s.Level);
    if(fromChrome){
     actual=cap=RowLimit();shown=browser.master<=100?browser.master:BoostRaw(browser.master);
     appLimit=1000;unverified=false;
    }
    if(compact)bar.Maximum=AppPosition(Math.Max(shown,Math.Max(1,cap)));
    bar.IsEnabled=cap>0&&!copyUnavailable&&!passive;
    ToolTipService.SetShowOnDisabled(bar,true);
    bar.ToolTip=passive?T("Gelişmiş ayarlardan ses denetimini aç.","Resume volume control in advanced settings."):
     (appLimit<actual?T("Uygulama sınırı ","App limit "):T("Çıkış sınırı ","Output limit "))+P(cap)+
     (r!=null&&r.Level>cap?T("  ·  Kayıtlı ","  ·  Saved ")+P(r.Level):"");
    if(fromChrome)bar.ToolTip=T("Chrome genel sesi · Bağlı sekmeler\nWindows çıkışı ","Chrome volume · Linked tabs\nWindows output ")+(s.Muted?T("sessiz","muted"):P(s.Level));
    if(!compact)limits.Update(appLimit,output,passive||copyUnavailable?1000:cap);
    bar.Value=copyUnavailable?0:AppPosition(shown);Paint();
    if(copyUnavailable)mute.IsEnabled=false;
   }
   finally{updating=false;}
  }
 }
}
