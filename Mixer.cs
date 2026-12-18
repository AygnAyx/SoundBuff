using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Ses {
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
  appsTab=enabled;micTab=microphone;
  if(!micTab)LeaveMic();
  UI<Grid>("micPanel").Visibility=micTab?Visibility.Visible:Visibility.Collapsed;
  if(micTab||appsTab)PollMic();
  UI<StackPanel>("mainVolume").Visibility=enabled||micTab?Visibility.Collapsed:Visibility.Visible;
  UI<StackPanel>("generalDetails").Visibility=enabled||micTab?Visibility.Collapsed:Visibility.Visible;
  UI<Grid>("appVolume").Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
  MixerLabels();
  if(enabled){generalRow.UpdateGeneral();RenderMix(lastSessions,false);PollMixer();}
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
   if(rule.Output!=scope||rule.Level!=before)continue;
   var session=lastSessions.Where(s=>(scope=="*"||s.Output==scope)&&s.Key==rule.Key)
    .OrderByDescending(s=>s.Playing).ThenByDescending(s=>s.Level).FirstOrDefault();
   // Keep a quieter Windows mixer setting, and leave dormant capped values intact.
   if(session!=null&&session.Level<before)continue;
   rule.Level=after;
   edited=true;
  }
  if(edited){mixDirty=true;mixSave.Stop();mixSave.Start();}
 }
 static void PutLevel(string scope,string key,string name,int level,bool? muted=null){
  cfg.AppLevels.RemoveAll(x=>x.Output==scope&&x.Key==key);
  if(level>=0)cfg.AppLevels.Add(new AppLevel{Output=scope,Key=key,Name=name,Level=Math.Min(1000,level),Muted=muted});
 }
 static void ShareApps(bool on){
  if(on==cfg.ShareApps||cfg.Paused||ActiveKey=="")return;
  if(on){
   // Preserve device-specific values so leaving shared mode is reversible.
   foreach(var r in cfg.AppLevels.Where(x=>x.Output==ActiveKey).ToArray())
    PutLevel("*",r.Key,r.Name,r.Level,r.Muted);
  }
  cfg.ShareApps=on;
  MixerLabels();Persist();
  RenderMix(lastSessions,false);
  PollMixer();
 }
 static void StopMixer(){StopPeakBars();mixTimer.Stop();StopCopies();SaveMix();}
 static void PollMixer(int requested=-1,Dictionary<string,int> targets=null,bool allApps=false){
  if(testing||mixRunning||exiting)return;
  var rules=cfg.AppLevels.Where(x=>cfg.ShareApps==(x.Output=="*")).ToList();
  bool showing=appsTab&&w.IsVisible&&UI<Grid>("appVolume").IsVisible&&w.WindowState!=WindowState.Minimized;
  bool floating=panel!=null&&panel.MixerOpen;
  bool home=!appsTab&&w.IsVisible&&w.WindowState!=WindowState.Minimized&&UI<ScrollViewer>("outputScroll").IsVisible;
  bool copying=cfg.AppRoutes.Count!=0;
  bool monitor=!cfg.Paused&&(showing&&cfg.AppMeters||floating&&cfg.FloatMeters);
  if(!monitor)StopPeakBars();
  if(cfg.Paused||!copying)StopCopies();
  if(cfg.Paused){
   mixer.Reset();
   if(!home)return;
   rules.Clear();copying=false;
  }
  if(!allApps&&!home&&!floating&&!showing&&!copying&&rules.Count==0){mixer.Reset();return;}
  string output=ActiveKey;
  var ids=outputs.Where(x=>x.Online&&(allApps||home||showing||floating||copying||cfg.ShareApps||rules.Any(r=>r.Output==x.Id))).Select(x=>x.Id)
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
   },before,monitor&&targets==null);
   if(targets!=null){
    foreach(var bridge in bridges.Values){
     int target;
     if(!targets.TryGetValue(bridge.TargetId,out target)||target<=0)continue;
     var rule=rules.Find(r=>r.Key==bridge.App&&r.Output==ScopeFor(bridge.TargetId));
     if(rule!=null)bridge.Gain=Math.Min(bridge.Gain,rule.Level/(float)target);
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
   if(copying)AppendCopies(readings);
   lastSessions=readings;
   if(home||showing)UpdatePlayingOutputs(readings,limits);
   if(showing){generalRow.UpdateGeneral();RenderMix(lastSessions,errors.Contains(output));}
   if(floating)panel.RenderMixer(lastSessions,errors.Contains(output));
   if(monitor)StartPeakBars();
  }finally{renderLimits=null;mixRunning=false;}
 }
 static double AppPosition(int n){return n<=100?n:100+(n-100)/9.0;}
 static int AppPercent(double x){return (int)Math.Round(x<=100?x:100+9*(x-100));}
 internal sealed partial class AppRow{
  internal readonly Grid root=new Grid{Height=70,Margin=new Thickness(0,0,7,0)};
  internal readonly Slider bar=new Slider{Minimum=0,Maximum=200,SmallChange=1,LargeChange=5,
   IsMoveToPointEnabled=true,Height=22,Cursor=Cursors.Hand,
   VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(39,24,43,0)};
  internal readonly Button mute=new Button{Width=36,Height=36,FontSize=16,Margin=new Thickness(0,0,1,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  internal readonly Button mic=new Button{Width=34,Height=34,Margin=new Thickness(0,0,41,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  internal readonly Button assign=new Button{Width=34,Height=34,FontSize=16,Margin=new Thickness(0,0,80,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Padding=new Thickness(0)};
  internal readonly MenuItem forget=new MenuItem();
  readonly TextBlock name=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(44,5,102,0),
   VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
  readonly TextBlock amount=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,47,0),
   VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Right};
  readonly Border icon=new Border{Width=36,Height=36,CornerRadius=new CornerRadius(10),HorizontalAlignment=HorizontalAlignment.Left};
  readonly string key;
  readonly bool compact;
  bool General{get{return key==null;}}
  internal readonly Border separator=new Border{Height=1,VerticalAlignment=VerticalAlignment.Top,Opacity=.68,Margin=new Thickness(44,0,0,0)};
  readonly Border ceiling=new Border{Height=5,HorizontalAlignment=HorizontalAlignment.Left,
   VerticalAlignment=VerticalAlignment.Top,IsHitTestVisible=false,CornerRadius=new CornerRadius(1)};
  string title,scope,output,iconPath;
  bool updating,muted,editingBar,sourceSilent;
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
    icon.Child=new Control{Template=(ControlTemplate)w.FindResource("appLogo"),Focusable=false,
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
    assign.Content="\uE8AB";
    assign.Click+=delegate{OpenRoutePicker(assign,key,title,output);};
    root.Children.Add(assign);
    mic.Style=(Style)w.FindResource("ico");
    mic.Click+=delegate{ToggleAppMic(key);};
    root.Children.Add(mic);
    root.Background=Brushes.Transparent;
    root.ContextMenu=new ContextMenu();
    root.ContextMenu.Items.Add(forget);
    root.ContextMenuOpening+=(sender,e)=>{if(!forget.IsEnabled)e.Handled=true;};
    var stripes=new DrawingBrush{TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,6,6),
     Drawing=new GeometryDrawing(null,new Pen(BrushOf("bg"),3),Geometry.Parse("M0,6 L4,0"))};
    stripes.Freeze();ceiling.Background=stripes;root.Children.Add(ceiling);
   }
   for(int i=0;i<3;i++){
    var t=ticks[i]=new TextBlock{Margin=new Thickness(44,44,47,0),FontSize=12,
     VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=(HorizontalAlignment)i};
    t.SetResourceReference(TextBlock.ForegroundProperty,i==1?"accent":"sub");if(!compact)root.Children.Add(t);
   }
   root.Children.Add(signal);
   bar.SizeChanged+=delegate{Paint();};
   bar.PreviewMouseLeftButtonDown+=delegate{editingBar=true;};
   bar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{Finish();}),true);
   bar.LostMouseCapture+=delegate{Finish();};
   bar.ValueChanged+=delegate{
    if(updating)return;
    int min=General?Min:0,limit=General?MixerMaximum():MixLimit(output);
    double position=Math.Max(AppPosition(min),Math.Min(bar.Value,AppPosition(limit)));
    if(position!=bar.Value){updating=true;bar.Value=position;updating=false;}
    Paint();
    if(!editingBar)CommitValue(false);
   };
   mute.Click+=delegate{if(General)ToggleMixerMute();else CommitValue(true);};
   forget.Click+=delegate{
    if(scope!=ScopeFor(output)||cfg.Paused)return;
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
    Txt("limitHint").Text=multi?T("Tüm çıkışlar aygıt sınırlarına göre ayarlanır.","All outputs respect their device limits."):Master.Muted?T("Genel ses kapalı. Uygulama seviyeleri korunuyor.","Muted. App levels are preserved."):
     T("Her uygulama kendi çıkışının ses seviyesiyle sınırlıdır.","Each app is limited by its output volume.");
    if(routeNotice!=null&&DateTime.UtcNow<noticeUntil)Txt("limitHint").Text=routeNotice;
    else Txt("limitHint").ToolTip=null;
    output=ActiveKey;
    var logo=(Control)icon.Child;
    logo.Background=BrushOf(cfg.Paused?"sub":"accent");logo.Foreground=BrushOf("onAccent");
    ticks[0].Text=P(0);ticks[1].Text=P(100);ticks[2].Text=P(1000);
    AutomationProperties.SetName(bar,title);
    bar.ToolTip=T("Genel ses ve uygulamaların üst sınırı","General volume and app volume ceiling");
    bar.IsEnabled=CanAdjust&&Min<MixerMaximum();
    int value=devices.Select(ep=>MixLimit(ep.Id)).DefaultIfEmpty(Level).Max();
    if(multi)bar.ToolTip=T("Tüm çıkışları ayarla · En yüksek seviye gösterilir","Set all outputs · Shows the highest level");
    LayoutSignal();bar.Value=AppPosition(value);Paint();
   }finally{updating=false;}
  }
  void Finish(){if(editingBar){editingBar=false;CommitValue(false);}}
  internal void Paint(){
   int n=AppPercent(bar.Value);
   if(!General&&!compact){
    int limit=MixLimit(output);
    double start=Math.Max(0,bar.ActualWidth-14)*AppPosition(limit)/200;
    ceiling.Width=Math.Max(0,bar.ActualWidth-14-start-6);
    ceiling.Margin=new Thickness(52+start,33,0,0);
   }
   bool blocked=General?MixerSilent():OutputSilent(output)||sourceSilent;
   bool silent=blocked||muted;
   amount.Text=P(muted&&!blocked?0:n);
   amount.Foreground=silent?BrushOf("sub"):new SolidColorBrush(ReadingColor(n));
   bar.Opacity=silent?.4:1;
   mute.Content=silent?"\uE74F":"\uE767";
   mute.Background=BrushOf(silent?"tint":"chip");mute.Foreground=BrushOf(silent?"accent":"ink");
   mute.IsEnabled=General?!cfg.Paused&&master>=0:!blocked;
   ToolTipService.SetShowOnDisabled(mute,true);
   mute.ToolTip=General?(MixOutputs().Count<=1?MuteLabel():blocked?T("Çıkışların sesini aç","Unmute outputs"):T("Tüm çıkışları sessize al","Mute all outputs")):blocked?T("Kaynak veya çıkış sessizde","Source or output muted"):
    muted?T("Sesi aç","Unmute")+" · "+P(n):T("Sessize al","Mute");
   AutomationProperties.SetName(mute,title+" · "+mute.ToolTip);
   var fill=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(7,0),
    EndPoint=new Point(7+Math.Max(1,bar.ActualWidth-14)*200/Math.Max(1,bar.Maximum),0)};
   fill.GradientStops.Add(new GradientStop(ReadingColor(0),0));
   fill.GradientStops.Add(new GradientStop(ReadingColor(100),.5));
   fill.GradientStops.Add(new GradientStop(ReadingColor(250),.5));
   fill.GradientStops.Add(new GradientStop(ReadingColor(500),.75));
   fill.GradientStops.Add(new GradientStop(ReadingColor(1000),1));
   fill.Freeze();bar.Foreground=fill;bar.Background=new SolidColorBrush(ReadingColor(n));
  }
  void CommitValue(bool toggle){
   if(General){
    if(output==ActiveKey)ApplyMixerLevel(AppPercent(bar.Value));
    UpdateGeneral();return;
   }
   if(updating||scope!=ScopeFor(output)||cfg.Paused||toggle&&(OutputSilent(output)||sourceSilent)||
      output!=ActiveKey&&!outputs.Any(e=>e.Online&&e.Id==output))return;
   int limit=MixLimit(output);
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
   bool? state=existing==null?(bool?)null:existing.Muted;
   if(toggle){muted=!muted;state=muted;}
   else if(state.HasValue)state=muted;
   int saved=toggle&&existing!=null&&existing.Level>limit?existing.Level:n;
   PutLevel(scope,key,title,saved,state);forget.IsEnabled=true;
   Paint();mixDirty=true;mixSave.Stop();mixSave.Start();PollMixer();
  }
  void Icon(string file){
   if(icon.Child!=null&&(file==null||file==iconPath))return;
   iconPath=file;
   if(key=="system"){
    var mark=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 H8 V8 H0 Z M10,0 H18 V8 H10 Z M0,10 H8 V18 H0 Z M10,10 H18 V18 H10 Z"),
     HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    mark.SetResourceReference(System.Windows.Shapes.Path.FillProperty,"sub");icon.Child=mark;return;
   }
   if(!String.IsNullOrEmpty(file)&&file.Length>2&&file[1]==':'){
    try{
     using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(file)){
      var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
      source.Freeze();icon.Child=new Image{Width=compact?18:22,Height=compact?18:22,Source=source};return;
     }
    }catch{}
   }
   icon.Child=new TextBlock{FontSize=16,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,
    VerticalAlignment=VerticalAlignment.Center,Text=String.IsNullOrEmpty(title)?"♪":System.Globalization.StringInfo.GetNextTextElement(title).ToUpperInvariant()};
  }
  internal void Update(SoundSession s,AppLevel r){
   if(updating||editingBar)return;
   output=s==null?ActiveKey:s.Output;scope=ScopeFor(output);
   title=s==null?r.Name:s.Name;
   string label=key=="system"?T("Sistem sesleri","System sounds"):title;
   muted=s!=null?s.Muted:r.Muted==true;sourceSilent=s!=null&&s.SourceSilent;
   string status=s!=null&&s.Failed?T("Sınırlı","Limited"):"";
   if(!compact){
    bool canAssign=s!=null&&key!="system";
    assign.Visibility=canAssign?Visibility.Visible:Visibility.Collapsed;
    mic.Visibility=assign.Visibility;
    if(canAssign)PaintAppMic(mic,key,label);
    int pad=canAssign?78:0;
    name.Margin=new Thickness(44,5,102+pad,0);
    amount.Margin=new Thickness(0,5,47+pad,0);
    bar.Margin=new Thickness(39,24,43+pad,0);
    foreach(var tick in ticks)tick.Margin=new Thickness(44,44,47+pad,0);
    if(canAssign){
     var rule=RouteFor(key);
     bool copied=s.Copied;
     if(copied)status=s.Failed?T("Kopya hatası","Copy error"):s.Pending?T("Bağlanıyor","Connecting"):T("Kopya","Copy");
     else if(rule!=null)status="+"+rule.Copies.Count;
     assign.Content=copied?"\uE8C8":"\uE8AB";
     assign.ToolTip=T("Çıkış ata · Taşı veya kopyala","Assign output · Move or copy");
     AutomationProperties.SetName(assign,label+" · "+assign.ToolTip);
     Pick(assign,rule!=null);
    }
   }
   LayoutSignal(s!=null&&s.Playing);
   name.Text=label+(status==""?"":"  ·  "+status);
   name.ToolTip=name.Text;
   string file=s!=null?s.Path:key.StartsWith("exe:",StringComparison.Ordinal)?key.Substring(4):null;
   Icon(file);
   forget.Header=T("Kayıtlı seviyeyi unut","Forget saved level");
   forget.IsEnabled=r!=null;
   AutomationProperties.SetName(forget,label+" · "+forget.Header);
   AutomationProperties.SetName(bar,label);
   if(bar.IsMouseCaptureWithin)return;
   updating=true;
   try{
    ticks[0].Text=P(0);ticks[1].Text=P(100);ticks[2].Text=P(1000);
    int cap=MixLimit(output);
    if(compact)bar.Maximum=AppPosition(Math.Max(1,cap));
    bar.IsEnabled=cap>0;
    bar.ToolTip=T("Çıkış sınırı ","Output limit ")+P(cap)+
     (r!=null&&r.Level>cap?T("  ·  Kayıtlı ","  ·  Saved ")+P(r.Level):"");
    bar.Value=AppPosition(Math.Min(cap,s==null?r.Level:s.Level));Paint();
   }
   finally{updating=false;}
  }
 }
}
