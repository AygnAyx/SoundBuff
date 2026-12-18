using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
partial class Ses{
 static void Assert(bool ok,string error){if(!ok)throw new Exception(error);}
 static void CheckIcon(string name,bool paused){
  var hwnd=new System.Windows.Interop.WindowInteropHelper(w).Handle;
  Color expected=paused?PassiveGray:((SolidColorBrush)BrushOf("accent")).Color;
  Assert(hwnd!=IntPtr.Zero&&shellColor==expected,"shell state");
  for(int kind=0;kind<2;kind++)
   Assert(IconMessage(hwnd,0x7F,new IntPtr(kind),IntPtr.Zero)==shellIcon.Handle,"native icon "+kind);
  using(var img=shellIcon.ToBitmap()){
   var color=img.GetPixel(6,6);
   Assert(color.A==255&&color.R==expected.R&&color.G==expected.G&&color.B==expected.B,"tray icon color");
   img.Save(name+".png",System.Drawing.Imaging.ImageFormat.Png);
  }
  var bitmap=(BitmapSource)w.Icon;
  byte[] pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(6,6,1,1),pixel,4,0);
  Assert(pixel[3]==255&&pixel[2]==expected.R&&pixel[1]==expected.G&&pixel[0]==expected.B,"window icon color");
 }
 static void WriteBuildIcon(){
  foreach(int size in new[]{16,128,512,1024}){
   var png=new PngBitmapEncoder();
   png.Frames.Add(BitmapFrame.Create(RenderShellIcon(size,ActiveMint)));
   using(var output=File.Create("logo-"+size+".png"))png.Save(output);
  }
  int[] sizes={16,20,24,32,40,48,64,96,128,256};
  using(var file=new BinaryWriter(File.Create("mint.ico"))){
   file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)sizes.Length);
   int offset=6+16*sizes.Length;
   var frames=new System.Collections.Generic.List<byte[]>();
   foreach(int size in sizes){
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(RenderShellIcon(size,ActiveMint)));
    using(var buffer=new MemoryStream()){
     encoder.Save(buffer);frames.Add(buffer.ToArray());
     file.Write((byte)size);file.Write((byte)size);file.Write((ushort)0);
     file.Write((ushort)1);file.Write((ushort)32);file.Write((int)buffer.Length);file.Write(offset);
     offset+=(int)buffer.Length;
    }
   }
   foreach(byte[] frame in frames)file.Write(frame);
  }
 }
 static void CheckBrand(TextBlock brand){
  var runs=brand.Inlines.Cast<System.Windows.Documents.Run>().ToArray();
  Assert(String.Concat(runs.Select(r=>r.Text))=="SoundBuff"&&runs.Length==3&&runs[1].Text=="dB"&&runs[1].Foreground==BrushOf("accent"),"SoundBuff title with dB accent");
 }
 static void CheckWindowFit(){
  var area=new Rect(0,0,1093,568);
  FitWindow(area);w.UpdateLayout();
  Assert(w.Width<=area.Width-16&&w.Height<=area.Height-16,"small work area fit");
  var last=UI<ScrollViewer>("outputScroll");
  var bottom=last.TranslatePoint(new Point(last.ActualWidth,last.ActualHeight),w);
  Assert(bottom.X<=w.Width&&bottom.Y<=w.Height&&bottom.Y>w.Height-35,"scaled outputs fit");
  FitWindow(new Rect(0,0,1920,1032));w.UpdateLayout();
  Assert(w.Width==448&&w.Height==672,"restore full size");
 }
 static void CheckRenderScales(FrameworkElement root){
  foreach(double k in new[]{1.25,1.5,2}){
   int width=(int)Math.Ceiling(root.ActualWidth*k),height=(int)Math.Ceiling(root.ActualHeight*k);
   var bitmap=new RenderTargetBitmap(width,height,96*k,96*k,PixelFormats.Pbgra32);
   bitmap.Render(root);
   byte[] center=new byte[4];
   bitmap.CopyPixels(new Int32Rect(width/2,height/2,1,1),center,4,0);
   Assert(center[3]>0,"scaled surface "+k);
  }
 }
 static void Shot(string path){
  var root=(FrameworkElement)w.Content;
  root.Measure(new Size(w.Width,w.Height));root.Arrange(new Rect(0,0,w.Width,w.Height));root.UpdateLayout();
  if(path=="apps"||path=="guardHome"||path=="manual"||path=="settings"){
   if(path=="apps"||path=="guardHome"){
    var home=UI<ScrollViewer>("home");
    Assert(home.Content is FrameworkElement&&((FrameworkElement)home.Content).ActualHeight<=home.ActualHeight,"main content fits");
    Assert(Math.Abs(Btn("mainLevels").TranslatePoint(new Point(),root).X+Btn("micLevels").TranslatePoint(new Point(Btn("micLevels").ActualWidth,0),root).X-root.ActualWidth)<2,"tabs centered");
   }
   CheckRenderScales(root);
  }
  var bmp=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);
  bmp.Render(root);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var f=File.Create(path+".png"))enc.Save(f);
 }
 static void MenuShot(string name){
  var card=(Border)quick.Content;
  card.Measure(new Size(quick.Width,quick.Height));card.Arrange(new Rect(0,0,quick.Width,quick.Height));card.UpdateLayout();
  if(name=="tray")CheckRenderScales(card);
  var bmp=new RenderTargetBitmap((int)quick.Width,(int)quick.Height,96,96,PixelFormats.Pbgra32);
  bmp.Render(card);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create(name+".png"))enc.Save(file);
 }
 static void CheckFloatChoices(string fileName){
  var rows=UI<StackPanel>("rows");
  w.UpdateLayout();
  var buttons=rows.Children.OfType<Grid>().SelectMany(r=>r.Children.OfType<Button>()).ToArray();
  var editor=UI<ScrollViewer>("settingsBody");
  Assert(editor.ScrollableHeight<1,"floating settings fit");
  Assert(buttons.Length==7&&buttons.All(b=>b.ActualWidth==FloatChoiceWidth&&b.ActualHeight==FloatChoiceHeight),"floating choices fit");
  Btn("shortcutsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Shot(fileName+"Keys");
  Assert(editor.ScrollableHeight<1,"keyboard settings fit in both languages");
  Btn("mouseMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Shot(fileName+"Mouse");
  buttons=rows.Children.OfType<Grid>().SelectMany(r=>r.Children.OfType<Button>()).ToArray();
  Assert(buttons.Length==4&&buttons.All(b=>b.ActualWidth==FloatChoiceWidth&&b.ActualHeight==FloatChoiceHeight),"compact floating choices");
  foreach(Grid row in rows.Children){
   var controls=row.Children.OfType<Button>().ToArray();
   if(controls.Length==0)continue;
   var label=row.Children.OfType<TextBlock>().Single();
   Assert(label.DesiredSize.Width+8<=controls[0].TranslatePoint(new Point(),row).X,"setting label fits");
   if(controls.Length==2)Assert(controls[0].TranslatePoint(new Point(FloatChoiceWidth,0),row).X+7<=
    controls[1].TranslatePoint(new Point(),row).X,"double click choice fits");
  }
  var limits=new[]{100,125,150,200,250,300,400,500,600,750,1000};
  var capPopup=ChoicePopup(buttons[0],P(1000),limits,P,v=>{},false,false);
  var capFace=(Border)capPopup.Child;
  capFace.Measure(new Size(360,520));capFace.Arrange(new Rect(capFace.DesiredSize));capFace.UpdateLayout();
  var capList=(ScrollViewer)capFace.Child;
  Assert(capList.ScrollableHeight>0&&capList.ScrollableWidth==0&&capList.ActualHeight<=239,"compact volume limit list");
  capList.ScrollToBottom();capFace.UpdateLayout();
  var last=(Button)((StackPanel)capList.Content).Children[limits.Length-1];
  Assert(last.TranslatePoint(new Point(0,last.ActualHeight),capList).Y<=capList.ActualHeight+1&&last.ActualWidth>=FloatChoiceWidth,"last limit fits");
  var values=(MiniAction[])Enum.GetValues(typeof(MiniAction));
  var popup=ChoicePopup(buttons[2],ActionLabel(MiniAction.Mixer),Array.ConvertAll(values,x=>(int)x),v=>ActionLabel((MiniAction)v),v=>{},true,true);
  var panelFace=(Border)popup.Child;

  panelFace.Measure(new Size(400,500));panelFace.Arrange(new Rect(panelFace.DesiredSize));panelFace.UpdateLayout();
  var scroller=panelFace.Child as ScrollViewer;
  var list=(StackPanel)(scroller==null?panelFace.Child:scroller.Content);
  Assert(list.Children.Count==values.Length,"all actions present");
  foreach(Button b in list.Children){
   var grid=(Grid)b.Content;
   Assert(b.ActualWidth==ActionListWidth&&b.ActualHeight==FloatChoiceHeight,"action sizes");
   var action=values[list.Children.IndexOf(b)];
   var icon=(System.Windows.Shapes.Path)grid.Children[0];
   Assert(icon.Width==ActionIconSize&&icon.Height==ActionIconSize,"uniform icon size "+action+" "+icon.Width+"x"+icon.Height);
   if(action==MiniAction.Mixer||action==MiniAction.None)Assert(icon.Stroke!=null,"action icon visible");
   else{
    var bounds=icon.Data.Bounds;
    Assert(icon.Fill!=null&&Math.Abs(Math.Max(bounds.Width,bounds.Height)-ActionIconSize)<.01,"visible icon size "+action);
    Assert(ChoiceSymbol(action)==(action==MiniAction.Mute?"\uE74F":MiniSymbol(action)),"settings symbol "+action);
   }
   var caption=(Viewbox)grid.Children[1];
   Assert(caption.ActualWidth>=caption.Child.DesiredSize.Width*.95,"caption fits");
  }
  foreach(var action in values){
   var selected=(Grid)FloatingChoiceFace(ActionLabel(action),true,action);
   selected.Measure(new Size(FloatChoiceWidth-16,FloatChoiceHeight));selected.Arrange(new Rect(selected.DesiredSize));
   var box=(Viewbox)selected.Children[1];
   Assert(box.ActualWidth>=box.Child.DesiredSize.Width*.95,"selected caption fits "+action);
  }
  var image=new RenderTargetBitmap((int)panelFace.ActualWidth,(int)panelFace.ActualHeight,96,96,PixelFormats.Pbgra32);
  image.Render(panelFace);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
  using(var f=File.Create(fileName+".png"))png.Save(f);
 }
 sealed class ReleaseResponse:HttpMessageHandler {
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
   Assert(request.Method==HttpMethod.Get&&request.Headers.UserAgent.ToString().StartsWith("SoundBuff/"),"request headers");
   Assert(request.RequestUri.AbsoluteUri=="https://api.github.com/repos/example/SoundBuff/releases/latest","latest release URL");
   return Task.FromResult(new HttpResponseMessage{Content=new StringContent("{\"tag_name\":\"v1.1.0\",\"url\":\"https://example.org\"}")});
  }
 }
 static void CheckAppOptions(){
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"app options fit");
  Btn("appearanceTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("appearance");
  Btn("volumeTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("volumeOptions");
  Assert(UI<StackPanel>("controls").ActualHeight>=170,"volume controls laid out");
  Btn("appTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(UI<Border>("updatesPanel").IsVisible&&startWithWindows.IsVisible,"application controls");
  Assert(StartupLink.StartsWith(dir)&&!StartupState(),"isolated startup");
  startWithWindows.IsChecked=true;
  startWithWindows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(StartupState(),"startup link created");
  startWithWindows.IsChecked=false;
  startWithWindows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!File.Exists(StartupLink),"startup link removed");
  Assert(!Btn("checkUpdates").IsEnabled&&w.FindName("updateAddress")==null&&UI<Border>("updatesPanel").ActualHeight<50,"single inactive update row");
  Assert(UpdateFeed("file:///C:/Temp/x")==null&&UpdateFeed("https://user:secret@example.com/")==null,"reject local files and credentials");
  var feed=UpdateFeed("https://github.com/example/SoundBuff/releases");
  using(var client=new HttpClient(new ReleaseResponse()))Assert(FetchRelease(feed,client).GetAwaiter().GetResult()>appVersion,"version parser");
  CheckOutputPriority();CheckKeys();
  Btn("meterTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("meterOptions");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1&&section==Section.Meters,"meter settings fit");
  Assert(ProcessAudio.Peak(new short[]{-32768,220,0},3)==32768,"copy meter supports signed minimum");
  cfg.AppMeters=false;cfg.MeterSpeed=2;cfg.MeterThickness=3;cfg.MeterOpacity=50;cfg.MeterGradient=false;
  Persist();ReadSettings();Rows();
  Assert(!cfg.AppMeters&&cfg.FloatMeters&&cfg.MeterSpeed==2&&cfg.MeterThickness==3&&cfg.MeterOpacity==50&&!cfg.MeterGradient,"persist separate meter settings");
  generalRow.UpdateGeneral();Assert(generalRow.signal.Visibility==Visibility.Collapsed,"disable application meters");
  cfg.AppMeters=true;cfg.MeterSpeed=1;cfg.MeterThickness=2;cfg.MeterOpacity=100;cfg.MeterGradient=true;
  Persist();section=Section.App;Rows();
 }
 static void CheckKeys(){
  Btn("shortcutsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("keys");
  Assert(shortcutsTab&&!mouseShortcuts&&UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"keyboard settings fit");
  var rows=UI<StackPanel>("rows");
  Func<int,Button> assign=i=>((Grid)rows.Children[i]).Children.OfType<Button>().First();
  Assert(rows.Children.Count==commands.Length&&cfg.Hotkeys.Count==0,"unassigned shortcuts by default");
  assign(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(0,65);
  Assert(cfg.Hotkeys.Count==0&&capturing=="mute","reject plain letter");
  CaptureKey(2,123);Assert(cfg.Hotkeys.Count==0,"reject F12");
  CaptureKey(6,77);Assert(cfg.Hotkeys.Count==1&&registered.Count==1,"assign output mute");
  assign(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,77);
  Assert(capturing=="microphone"&&cfg.Hotkeys.Count==1,"duplicate shortcut not accepted");
  CaptureKey(6,68);
  assign(2).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(3,80);
  assign(3).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,71);
  ReadSettings();Rows();Shot("keysAssigned");
  Assert(cfg.Hotkeys.Count==4&&cfg.Hotkeys[0].VirtualKey==77,"keyboard assignments persist");
  assign(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,78);
  Assert(registered.Count==4&&!registered.Values.Any(x=>x.VirtualKey==68),"replace previously registered key");
  assign(0).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CancelCapture();
  Assert(capturing==null&&cfg.Hotkeys.Count==4,"cancel keeps binding");
  bool handled=false;
  var muteId=registered.Single(pair=>pair.Value.Action=="mute").Key;
  assign(2).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  KeyMessage(IntPtr.Zero,0x0312,new IntPtr(muteId),IntPtr.Zero,ref handled);
  Assert(handled&&capturing=="power"&&cfg.Hotkeys.Count==4,"registered chord during assignment is a conflict, not a command");
  CancelCapture();
  RunShortcut("microphone");Assert(simulatedMic,"microphone muted in simulation");
  RunShortcut("microphone");Assert(!simulatedMic,"microphone restored in simulation");
  foreach(string action in commands)if(cfg.Hotkeys.Any(x=>x.Action==action))AssignKey(action,null);
  Assert(registered.Count==0&&cfg.Hotkeys.Count==0,"remove and unregister");
  micState=new MicState{Path=CapturePrefix+"hold",Level=65};
  assign(commands.Length-1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(2,113);
  Assert(TalkArmed&&micState.Muted,"push to talk starts muted");
  RunShortcut("holdMic");Assert(!micState.Muted,"talk key opens");
  ReleaseHold();Assert(micState.Muted,"talk release mutes");
  SetHoldMode(0);Assert(!TalkArmed&&HoldBinding==null&&cfg.Hotkeys.Any(x=>x.Action=="holdMic"),"disabled hold frees system key");
  SetHoldMode(2);Assert(HoldBinding!=null,"restore disabled chord");RunShortcut("holdMic");ReleaseHold();Assert(micState.Muted,"push mute preserves prior mute");
  micState.Muted=false;RunShortcut("holdMic");Assert(micState.Muted,"hold mute");
  ReleaseHold();Assert(!micState.Muted,"push mute restores");
  OnLock(true);Assert(!micState.Muted,"lock mute opt-in");OnLock(false);
  cfg.MicLock=true;
  RunShortcut("holdMic");OnLock(true);ReleaseHold();OnLock(false);
  Assert(micState.Muted&&holding==null,"lock overrides hold restoration");
  SetHoldMode(1);RunShortcut("holdMic");OnLock(true);RunShortcut("holdMic");
  Assert(micState.Muted&&holding==null,"locked session blocks push to talk");
  OnLock(false);cfg.MicLock=false;
  SetHoldMode(1);RunShortcut("holdMic");AssignKey("holdMic",null);
  Assert(micState.Muted&&!TalkArmed&&holding==null,"unbinding releases safely");
  micState=null;
  Btn("foregroundMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("keysApp");
  Assert(foregroundKeys&&rows.Children.Count==4,"foreground key group");
  assign(3).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,77);
  ReadSettings();Assert(cfg.Hotkeys.Single().Action=="appMic","foreground shortcut persists");
  AssignKey("appMic",null);
  Btn("keyboardMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("appTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 static void CheckOutputPriority(){
  var saved=outputs;var user=cfg;
  var current=ActiveKey;
  outputs=MenuSamples();cfg=new Preferences{SetupDone=true,SharedSettings=true};
  For(current).LastUsedUtc=10;For("optical").LastUsedUtc=20;
  For("headset").LastUsedUtc=30;For("offline").LastUsedUtc=40;
  var picker=BuildDevicePicker(true);
  var frame=(Border)picker.Child;
  frame.Measure(new Size(440,440));frame.Arrange(new Rect(0,0,frame.Width,frame.Height));frame.UpdateLayout();
  var list=(StackPanel)((ScrollViewer)frame.Child).Content;
  var headset=(Button)list.Children[3];
  Assert(headset.IsEnabled&&list.Children.Count==outputs.Count+1,"preferred output independent of common profile");
  var bitmap=new RenderTargetBitmap((int)frame.Width,(int)frame.Height,96,96,PixelFormats.Pbgra32);
  bitmap.Render(frame);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));
  using(var f=File.Create("preferredPicker.png"))enc.Save(f);
  testOutputRequest=null;
  headset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ApplyPriority();
  Assert(testOutputRequest=="headset"&&preferredLabel.Text==outputs[2].Name,"pick connected output");
  ReadSettings();Assert(cfg.PreferredOutput=="headset","default persisted");
  var policy=new OutputPriority();
  policy.Observe(outputs,current,cfg);Assert(policy.Pending=="headset","launch preference");
  policy.Observe(outputs,"headset",cfg);Assert(policy.Pending==null,"already active");
  policy.Observe(outputs,current,cfg);policy.Observe(outputs,current,cfg);
  Assert(policy.Pending==null,"manual change survives scans");
  outputs[2].Online=false;
  policy.Observe(outputs,current,cfg);Assert(policy.Pending==null,"manual choice survives unused preferred device removal");
  outputs[2].Online=true;
  policy.Observe(outputs,current,cfg);Assert(policy.Pending=="headset","reconnected preference");
  policy.Observe(outputs,"headset",cfg);
  outputs[2].Online=false;
  policy.Observe(outputs,current,cfg);Assert(policy.Pending=="optical","latest connected fallback, not provisional Windows selection");
  policy.Observe(outputs,"optical",cfg);
  Assert(policy.Pending==null,"no repeated switch");
  policy.Reset();policy.Observe(outputs,"",cfg);policy.Observe(outputs,current,cfg);
  Assert(policy.Pending=="optical","keep fallback across transition without active output");
  policy.Reset();policy.Observe(outputs,current,cfg);
  Assert(policy.Pending=="optical","offline on startup uses history");
  For("optical").Removed=true;
  policy.Reset();policy.Observe(outputs,current,cfg);Assert(policy.Pending==null,"ignore removed history");
  For("optical").Removed=false;
  testOutputRequest=null;
  SetPreferred("headset");ApplyPriority();Shot("preferredOffline");
  Assert(testOutputRequest=="optical"&&preferredState.Text.Contains("bağlı değil")&&preferredState.Text.Contains(outputs[0].Name),"offline preference keeps selection and displays active output");
  outputs[2].Online=true;cfg.Paused=true;
  policy.Observe(outputs,current,cfg);Assert(policy.Pending==null,"paused");
  cfg.Paused=false;policy.Observe(outputs,current,cfg);Assert(policy.Pending=="headset","resume");
  policy.Cancel();policy.Observe(outputs,current,cfg);Assert(policy.Pending==null,"cancelled prompt doesn't repeat");
  SetPreferred("");Assert(priority.Pending==null&&preferredLabel.Text==NoPreference,"clear preference");
  policy.Observe(outputs,current,cfg);Assert(policy.Pending==null,"no default leaves Windows alone");
  testOutputRequest=null;outputs=saved;cfg=user;priority.Reset();Persist();PaintPreferred();
 }
 static void CheckNavigation(){
  ShowApps(true);Btn("settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("soundTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!appsTab&&slider.IsVisible,"settings back to general");
  ShowApps(true);Mini();Open();
  Assert(!appsTab&&slider.IsVisible,"restore opens general");
  ShowApps(true);ToTray();Open();
  Assert(!appsTab&&slider.IsVisible,"tray opens general");
  ShowApps(true);Open();Assert(!appsTab&&slider.IsVisible,"reopen active window");
  section=Section.App;
 }
 static void CheckSpeech(){
  // Exercise the embedded x64 library on synthetic PCM only.
  using(var dsp=new VoiceProcessor()){
   var pcm=new short[]{1000,-1000,26000,-30000};
   dsp.Apply(pcm,4,new VoiceOptions{Boost=2});
   Assert(pcm.SequenceEqual(new short[]{2000,-2000,32767,-32768}),"boost saturates without wrap");
   dsp.Apply(pcm,4,new VoiceOptions{Compressor=true});
   Assert(pcm[2]<16000&&pcm[3]>-16000,"compressor reduces peaks");
   var low=Enumerable.Repeat((short)50,960).ToArray();
   var gate=new VoiceOptions{GateDb=-40};
   for(int i=0;i<60;i++)dsp.Apply(low,low.Length,gate);
   Assert(low.Last()==0,"gate closes on low input");
   var voice=Enumerable.Repeat((short)5000,960).ToArray();dsp.Apply(voice,960,gate);
   Assert(voice.Last()>4800,"gate opens on voice");
   var rand=new Random(13);
   var opt=new VoiceOptions{Suppression=-25};var noise=new short[962];
   double clean=0,raw=0;
   for(int block=0;block<300;block++){
    for(int i=0;i<noise.Length;i+=2)noise[i]=noise[i+1]=(short)rand.Next(-500,501);
    if(block>=250)raw+=noise.Sum(v=>(double)v*v);
    dsp.Apply(noise,noise.Length,opt);
    if(block>=250)clean+=noise.Sum(v=>(double)v*v);
   }
   Assert(clean>0&&clean<raw*.65,"stationary noise reduced");
   var auto=new VoiceOptions{Agc=true};
   for(int block=0;block<300;block++){
    for(int j=0;j<480;j++)noise[2*j]=noise[2*j+1]=(short)(1500*Math.Sin(Math.PI*j/40));
    dsp.Apply(noise,960,auto);
   }
   Assert(noise.Take(960).Max()>1600,"automatic gain increases quiet speech");
  }
  var aec=SpeechEngine.Init(0,0,1);
  try{
   var rand=new Random(31);var far=new short[480];var echo=new short[480];var result=new short[480];
   double before=0,after=0;
   for(int block=0;block<300;block++){
    for(int j=0;j<480;j++){echo[j]=(short)(far[j]/2);far[j]=(short)rand.Next(-8000,8000);}
    SpeechEngine.Process(aec,echo,far,result);
    if(block>=250){before+=echo.Sum(v=>(double)v*v);after+=result.Sum(v=>(double)v*v);}
   }
   Assert(after<before*.3,"delayed speaker echo reduced");
  }finally{SpeechEngine.Destroy(aec);}
 }
 static void CheckMicOptions(){
  var noise=UI<CheckBox>("micNoiseOn");
  noise.IsChecked=true;noise.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.MicNoise&&Effects().Suppression==-20,"noise shortcut");
  Btn("openNoise").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(section==Section.Mic&&!micTab,"noise shortcut opens mic preferences");
  var rows=UI<StackPanel>("rows");
  Assert(rows.Children.Count==9,"seven voice options and two thresholds");
  foreach(int i in new[]{2,4,5,6,7,8}){
   var box=((Grid)rows.Children[i]).Children.OfType<CheckBox>().Single();
   box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  Shot("micSettings");ReadSettings();
  Assert(cfg.MicGate&&cfg.MicNoise&&cfg.MicAuto&&cfg.MicEcho&&cfg.MicCompressor&&cfg.MicBoost,"voice settings persist");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"mic settings fit");
  Assert(cfg.MicProtect&&Effects().Ceiling==-3,"peak protection persisted");
  Btn("micExtras").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  foreach(int i in new[]{1,3,4}){
   var box=((Grid)rows.Children[i]).Children.OfType<CheckBox>().Single();
   box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  var eq=(System.Windows.Controls.Primitives.UniformGrid)rows.Children[2];
  int[] bands={-3,-1,1,2,3,1,0};
  for(int i=0;i<7;i++)((StackPanel)eq.Children[i]).Children.OfType<Slider>().Single().Value=bands[i];
  cfg.MicFx=1;SaveMix();ReadSettings();Rows();Shot("micExtras");
  Assert(micTools&&cfg.MicChime&&cfg.MicLock&&cfg.MicEq&&Effects().Effect==1&&Effects().Bands.SequenceEqual(bands),"mic tools persist");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"mic extras fit");
  cfg.Light=cfg.English=true;Theme();Labels();Rows();w.UpdateLayout();Shot("micExtrasEn");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"English mic extras fit");
  cfg.Light=cfg.English=false;Theme();Labels();
  ((Grid)rows.Children[1]).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(MicBands().All(v=>v==0),"mic eq reset");
  cfg.MicFx=0;cfg.MicEq=cfg.MicLock=cfg.MicChime=cfg.MicProtect=false;
  Btn("micProcess").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Page(false);ShowApps(false,true);
  var gain=UI<Slider>("micGain");
  Assert(gain.Maximum==200&&Txt("micMid").Text==P(100),"mic boost scale");
  gain.Value=150;
  Assert(MicLevel==550&&micState.Level==100&&Effects().Boost==5.5f,"software gain above hardware ceiling");
  micMeter.Stop();
  micMeter.Sample(.45f);
  Shot("micBoost");gain.Value=200;
  Assert(MicLevel==1000&&Effects().Boost==10f&&Txt("micMax").Text=="%500"&&Txt("micValue").Text=="%500","mic gain unchanged at display maximum");
  Shot("micMaximum");
  gain.Value=74;Assert(micState.Level==74&&Effects().Boost==1,"clear software gain");
  cfg.MicGate=cfg.MicNoise=cfg.MicAuto=cfg.MicEcho=cfg.MicCompressor=cfg.MicBoost=false;
  section=Section.App;DrawMic();Assert(gain.Maximum==100,"normal scale");
  Persist();
 }
 static void CheckExtras(){
  var up=MicTone(false);var down=MicTone(true);
  Assert(up.Length==5804&&down.Length==up.Length&&BitConverter.ToInt32(up,40)==up.Length-44&&!up.SequenceEqual(down),"two distinct WAV cues");
  using(var engine=new VoiceProcessor()){
   var frame=new short[]{32767,-32768,24000,-23000};
   engine.Apply(frame,4,new VoiceOptions{Boost=10,Ceiling=-6});
   Assert(frame.All(v=>Math.Abs((int)v)<=16422)&&frame[0]>16000,"mic ceiling after boost");
  }
  using(var engine=new VoiceProcessor()){
   var signal=new short[9600];
   for(int i=0;i<4800;i++)signal[2*i]=signal[2*i+1]=(short)(1000*Math.Sin(Math.PI*i/24));
   engine.Apply(signal,signal.Length,new VoiceOptions{Bands=new[]{0,0,0,6,0,0,0}});
   Assert(signal.Skip(4800).Max()>1900,"1 kHz boost");
  }
  for(int effect=1;effect<=4;effect++)using(var engine=new VoiceProcessor()){
   var audio=Enumerable.Repeat((short)4000,19200).ToArray();
   engine.Apply(audio,audio.Length,new VoiceOptions{Effect=effect});
   Assert(audio.Any(v=>v!=4000)&&audio.Any(v=>v!=0),"mic effect "+effect);
   if(effect==3)Assert(audio[0]!=audio[18000],"delayed reflection");
  }
 }
 static void CheckMicrophone(){
  CheckExtras();CheckSpeech();
  int before=Level;
  Assert(!cfg.VirtualMic&&cfg.MicLevels.Count==0,"mic routing opt-in");
  var samples=new short[]{-32768,2000,32767};
  MicStream.Attenuate(samples,3,.5f);Assert(samples.SequenceEqual(new short[]{-16384,1000,16383}),"mic attenuation");
  MicStream.Attenuate(samples,3,0);Assert(samples.All(v=>v==0),"mic silence");
  Btn("micLevels").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("micEmpty");
  Assert(micTab&&!appsTab&&!slider.IsVisible&&!Btn("micTest").IsEnabled,"no input available");
  var physical=new Endpoint{Id="physical",Name="Mikrofon",Driver="USB Audio",Online=true};
  var cable=new Endpoint{Id="virtual",Name="CABLE Output",Driver="VB-Audio Virtual Cable",Online=true};
  Assert(Cable(physical,true)==null&&Cable(cable,true)=="CABLE"&&Cable(cable,false)==null,"pair cable direction");
  inputs.Add(physical);inputs.Add(cable);
  micState=new MicState{Path=CapturePrefix+physical.Id,Level=65};
  var s=new SoundSession{Name="Discord",Key="voice",Output=cable.Id,Playing=true};
  var alt=new SoundSession{Name="Google Chrome",Key="web",Output=physical.Id,Playing=true};
  listeners.Add(s);listeners.Add(alt);
  DrawMic();Shot("micOff");
  Assert(!Eligible(s)&&Btn("micTest").IsEnabled,"mic test available without routing");
  Btn("micPlus").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(micState.Level==65+cfg.Step,"mic step");
  UI<Slider>("micGain").Value=74;
  Btn("micMute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(micState.Muted&&micState.Level==74&&!Btn("micTest").IsEnabled&&Txt("micValue").Text==P(0),"mute mic only");
  Btn("micMute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!micState.Muted&&micState.Level==74&&Level==before,"restore mic independent of master");
  cables.Add(cable.Id,"virtualOutput");
  var toggle=UI<CheckBox>("virtualMic");toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Eligible(s)&&MicRule(s)==null&&!Eligible(alt),"requires explicit connection");
  var row=micRows[s.Key].Root;
  row.Children.OfType<Button>().Single(x=>x.IsVisible).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  row.Children.OfType<Slider>().Single().Value=58;
  Assert(MicRule(s).Level==58,"mic level");
  SaveMix();ReadSettings();
  Assert(cfg.VirtualMic&&MicRule(s).Level==58,"mic link and level persist");
  micState.Path=CapturePrefix+"changed";Assert(MicRule(s)==null,"never share a replacement input without consent");
  micState.Path=CapturePrefix+physical.Id;
  Assert(MicRule(s).Level==58,"restore selected input");
  var previous=cfg.Paused;cfg.Paused=true;Assert(MicRule(s)==null,"pause blocks routes");cfg.Paused=previous;
  micMeter.Sample(.35f);
  Shot("mic");
  Assert(UI<ScrollViewer>("home").ScrollableHeight==0&&micMeter.PeakHeight>0,"mic view fits");
  CheckMicOptions();
  RunShortcut("appMic",s.Key);Assert(MicRule(s).Muted==true&&!micState.Muted,"mute routed microphone only");
  Shot("micMuted");
  alt.Output=cable.Id;Assert(!Eligible(s)&&!Eligible(alt),"shared cable blocked");
  alt.Output=physical.Id;
  var app=new SoundSession{Name=s.Name,Key=s.Key,Playing=true,Level=80,Output=ActiveKey};
  lastSessions.Add(app);
  ShowApps(true);Shot("micInApps");
  Assert(appRows[app.Key].mic.IsEnabled,"mic button in mixer");
  appRows[app.Key].mic.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(MicRule(s).Muted==false,"restore from mixer");
  RunShortcut("appMute",app.Key);
  Assert(cfg.AppLevels.Single(x=>x.Key==app.Key).Muted==true&&!Master.Muted,"active app mute");
  app.Muted=true;RunShortcut("appMute",app.Key);
  Assert(cfg.AppLevels.Single(x=>x.Key==app.Key).Muted==false,"active app unmute");
  app.Muted=false;
  RunShortcut("appUp",app.Key);Assert(cfg.AppLevels.Single(x=>x.Key==app.Key).Level==80+cfg.Step,"active app up");
  RunShortcut("appDown",app.Key);Assert(cfg.AppLevels.Single(x=>x.Key==app.Key).Level==80-cfg.Step,"active app down");
  RunShortcut("appMute","missing");Assert(Level==before&&!Master.Muted,"missing app does not change master");
  ShowApps(false,true);cfg.Light=true;cfg.English=true;Theme();Labels();DrawMic();w.UpdateLayout();Shot("micEn");
  cfg.Light=cfg.English=false;Theme();Labels();
  toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!cfg.VirtualMic&&MicRule(s)==null,"opt out stops virtual routing");
  Btn("settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Page(false);
  Assert(!micTab&&slider.IsVisible,"leave microphone on navigation");
  ShowApps(false);lastSessions.Clear();cfg.AppLevels.RemoveAll(x=>x.Key==s.Key);
  micState=null;listeners.Clear();inputs.Clear();cables.Clear();cfg.MicLevels.Clear();SaveMix();Persist();
 }
 static void CheckApps(){
  string baseline=File.ReadAllText(ManagedFile),first=ActiveKey,second=Guid.NewGuid().ToString("B");
  var engine=new SessionAudio();
  var chrome=new SoundSession{Key="chrome",Output=first,Name="Google Chrome",Instance="a",Level=100,Playing=true,Path=@"C:\Program Files\Google\Chrome\Application\chrome.exe"};
  var vlc=new SoundSession{Key="vlc",Output=first,Name="VLC media player",Instance="b",Level=100,Path=@"C:\Program Files\VideoLAN\VLC\vlc.exe"};
  var system=new SoundSession{Key="system",Output=first,Name="Windows",Instance="c",Level=100};
  var more=new SoundSession{Key="chrome",Output=first,Name=chrome.Name,Instance="d",Level=100};
  var alt=new SoundSession{Key="chrome",Output=second,Name=chrome.Name,Instance="e",Level=100};
  lastSessions=new System.Collections.Generic.List<SoundSession>{chrome,vlc,system,more,alt};
  Btn("appLevels").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("appStart");
  Assert(appsTab&&appRows.Count==3&&!slider.IsVisible&&appRows["chrome"].bar.IsVisible,"group sessions by app and output");
  Assert(!Btn("openGuard").IsVisible&&!Btn("device").IsVisible&&UI<Grid>("appVolume").ActualHeight>500,"expanded mixer");
  Assert(Txt("generalTabLabel").Text=="Genel"&&Txt("appsTabLabel").Text=="Uygulamalar"&&UI<ContentControl>("mixGlyph").Content is System.Windows.Shapes.Path,"icon tabs");
  Assert(!UI<Grid>("historyHeading").IsVisible,"history empty");
  appRows["chrome"].bar.Value=65;appRows["vlc"].bar.Value=85;appRows["system"].bar.Value=20;
  SaveMix();ReadSettings();
  int writes=0;
  foreach(var s in lastSessions){s.Raw=1;s.Write=n=>writes++;s.Silence=on=>{};}
  Action<SoundSession> visit=s=>engine.Balance(s,cfg.AppLevels,cfg.ShareApps,s.Output==first?MixLimit(first):100);
  lastSessions.ForEach(visit);
  Assert(writes==4&&chrome.Level==65&&more.Level==65&&vlc.Level==85&&alt.Level==100,"per-output restore all sessions");
  PutLevel(second,"chrome",chrome.Name,30);visit(alt);
  Assert(alt.Level==30,"second device level");
  var check=UI<CheckBox>("shareApps");check.IsChecked=true;check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  lastSessions.ForEach(visit);RenderMix(lastSessions,false);Shot("apps");
  Assert(alt.Level==65&&cfg.ShareApps&&UI<ScrollViewer>("home").ScrollableHeight==0,"share without resizing home");
  for(int i=0;i<=1000;i++)Assert(AppPercent(AppPosition(i))==i,"app mapping");
  Action balance=delegate{lastSessions.ForEach(visit);RenderMix(lastSessions,false);};
  var row=appRows["chrome"];
  Assert(generalRow.root.IsVisible&&generalRow.Reading==P(100),"pinned general");
  row.bar.Value=200;balance();
  Assert(row.Reading==P(100)&&Level==100&&chrome.Raw==1&&File.ReadAllText(ManagedFile)==baseline,"general limits app edits");
  engine.Balance(chrome,cfg.AppLevels,true,755,100);
  Assert(chrome.Raw==1,"full app stays at max during preparation");
  balance();
  generalRow.bar.Value=AppPosition(755);balance();
  var masterOnly=File.ReadAllText(ManagedFile);
  Assert(Level==755&&generalRow.Reading==P(755)&&vlc.Level==85&&chrome.Level==755&&more.Level==755&&system.Level==20,"max follows, quieter levels unchanged");
  Assert(cfg.AppLevels.Any(x=>x.Key==chrome.Key&&x.Output=="*"&&x.Level==755)&&cfg.AppLevels.Any(x=>x.Key==chrome.Key&&x.Output==second&&x.Level==30),"respect mix scope");
  row.bar.Value=AppPosition(1000);balance();
  Assert(chrome.Level==755&&row.Reading==P(755)&&chrome.Raw==1&&more.Raw==1&&File.ReadAllText(ManagedFile)==masterOnly,"755 cap");
  appRows["vlc"].bar.Value=AppPosition(350);balance();
  string edge=@"exe:c:\program files (x86)\microsoft\edge\application\msedge.exe";
  string player=@"exe:c:\program files\windows media player\wmplayer.exe";
  PutLevel("*",player,"Windows Media Player",50);
  PutLevel("*",edge,"Microsoft Edge",125);balance();Shot("apps");Shot("appsAt755");
  Assert(UI<Grid>("historyHeading").IsVisible&&UI<StackPanel>("historyRows").Children.Count==2&&sections[first].rows.Children.OfType<Grid>().Count()==3,"history follows active sessions");
  Assert(appRows[edge].root.Parent==UI<StackPanel>("historyRows")&&appRows["system"].root.Parent==sections[first].rows,"system sounds above saved apps");
  var resumed=new SoundSession{Key=edge,Name="Microsoft Edge",Output=first,Playing=true,Raw=1,Instance="f",Write=n=>{}};
  lastSessions.Add(resumed);balance();
  Assert(appRows.Count==5&&appRows[edge].root.Parent==sections[first].rows&&resumed.Level==125,"reopen from history");
  lastSessions.Remove(resumed);
  for(int extra=0;extra<4;extra++)PutLevel("*","past"+extra,"Offline "+extra,75);
  balance();w.UpdateLayout();
  var scroll=UI<ScrollViewer>("appScroll");
  var pos=generalRow.root.TranslatePoint(new Point(),w);
  Assert(!UI<Border>("pastCard").IsVisible,"collapsed history");
  Btn("historyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(UI<Border>("pastCard").IsVisible,"expand history");Shot("history");
  scroll.ScrollToBottom();w.UpdateLayout();
  Assert(scroll.VerticalOffset>0&&generalRow.root.TranslatePoint(new Point(),w)==pos,"general stays fixed");
  Btn("historyButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  scroll.ScrollToHome();w.UpdateLayout();
  cfg.AppLevels.RemoveAll(x=>x.Key.StartsWith("past")||x.Key==edge||x.Key==player);balance();
  generalRow.bar.Value=AppPosition(250);balance();
  Assert(row.Reading==P(250)&&vlc.Level==250&&chrome.Raw==1&&vlc.Raw==1&&system.Level==20,"temporary ceiling");
  appRows["vlc"].mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));balance();
  generalRow.mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("appsMuted");
  Assert(Master.Muted&&generalRow.mute.IsEnabled&&appRows.Values.All(x=>!x.mute.IsEnabled&&x.bar.Opacity<1)&&row.Reading==P(250),"general mute");
  generalRow.mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));balance();
  Assert(!Master.Muted&&vlc.Muted&&!chrome.Muted&&row.bar.Opacity==1,"preserve individual mute");
  appRows["vlc"].mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));balance();
  generalRow.bar.Value=45;balance();
  Assert(Level==45&&chrome.Level==45&&vlc.Level==45&&system.Level==20&&Math.Abs(system.Raw*45-20)<.001,"below 100 ceiling");
  generalRow.bar.Value=0;balance();
  Assert(Level==0&&appRows.Values.All(x=>x.Reading==P(0)&&!x.bar.IsEnabled),"zero master");
  generalRow.bar.Value=200;balance();
  Assert(generalRow.Reading=="%500"&&row.Reading=="%391","mixer display scale");
  Assert(Level==1000&&chrome.Level==755&&vlc.Level==350&&system.Level==20&&Math.Abs(chrome.Raw-.755)<.00001,"restore saved levels");
  generalRow.bar.Value=100;balance();
  Assert(File.ReadAllText(ManagedFile)==baseline&&appRows.Values.All(x=>AppPercent(x.bar.Value)<=100),"back to 100");
  appRows["chrome"].bar.Value=0;lastSessions.ForEach(visit);SaveMix();ReadSettings();
  Assert(cfg.ShareApps&&alt.Level==0&&chrome.Level==0,"save zero across outputs");
  visit(chrome);chrome.Raw=.41f;visit(chrome);Assert(chrome.Level==41,"respect external change "+chrome.Level+" raw "+chrome.Raw+" failed "+chrome.Failed);
  chrome.Instance="restarted";visit(chrome);Assert(chrome.Level==0,"restore on new instance");
  check.IsChecked=false;check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  lastSessions.ForEach(visit);Assert(alt.Level==30&&chrome.Level==65,"restore separate preferences");
  lastSessions.Clear();RenderMix(lastSessions,false);
  Assert(appRows.Count==3&&appRows["chrome"].bar.Value==65,"offline edit");
  generalRow.bar.Value=35;balance();
  Assert(appRows["chrome"].bar.Value==35,"offline level respects ceiling");
  generalRow.bar.Value=100;balance();
  Assert(appRows["chrome"].bar.Value==65,"offline level restores");
  appRows["chrome"].bar.Value=80;visit(chrome);Assert(chrome.Level==80,"edit saved level");
  appRows["chrome"].forget.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
  Assert(!appRows.ContainsKey("chrome")&&cfg.AppLevels.Any(x=>x.Output==second&&x.Level==30),"forget only current output");
  cfg.AppLevels.Clear();SaveMix();Persist();RenderMix(lastSessions,false);
  Assert(appRows.Count==0&&Txt("appEmpty").IsVisible,"empty state");
  Shot("appsEmpty");Assert(generalRow.bar.ActualWidth>150,"pinned bar in empty state");
  Btn("mainLevels").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(slider.IsVisible&&Level==100&&File.ReadAllText(ManagedFile)==baseline,"independent from master and APO");
  Assert(Btn("openGuard").IsVisible&&Btn("device").IsVisible,"general details restored");
 }
 static void CheckRouting(){
  var before=outputs;var saved=cfg;
  var main=new Endpoint{Id=ActiveKey,Name="1 - VX279",Online=true,Attached=true};
  var usb=new Endpoint{Id="{13372567-8387-4567-8967-102938475689}",Name="USB Kulaklık",Online=true,Attached=true};
  var tv=new Endpoint{Id="{25673412-8999-4477-8abc-819273645987}",Name="Oturma Odası TV · HDMI",Online=true};
  outputs=new System.Collections.Generic.List<Endpoint>{main,usb,tv};
  cfg=new Preferences{SetupDone=true};
  var web=new SoundSession{Pid=44,Key="web",Name="Google Chrome",Output=main.Id,Playing=true,Level=100,Path=@"C:\Program Files\Google\Chrome\Application\chrome.exe"};
  var music=new SoundSession{Pid=55,Key="music",Name="VLC media player",Output=usb.Id,Playing=true,Level=85,Path=@"C:\Program Files\VideoLAN\VLC\vlc.exe"};
  Action refresh=delegate{
   lastSessions=new System.Collections.Generic.List<SoundSession>{web,music};
   AppendCopies(lastSessions);RenderMix(lastSessions,false);w.UpdateLayout();
  };
  UI<ScrollViewer>("appScroll").ScrollToTop();
  ShowApps(true);refresh();
  Assert(sections.Count==3&&appRows.Count==2&&appRows[RowId(usb.Id,"music")].assign.IsVisible,"separate outputs");
  var chrome=appRows["web"];
  Assert(chrome.assign.IsVisible&&chrome.bar.ActualWidth>150,"assignment button");
  sections[main.Id].header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));refresh();
  Assert(!chrome.root.IsVisible&&sections[usb.Id].rows.IsVisible,"independent persistent fold");
  Shot("routingFolded");
  sections[main.Id].header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Action<Border,string> snapshot=(card,path)=>{
   card.Measure(new Size(352,650));card.Arrange(new Rect(card.DesiredSize));card.UpdateLayout();
   var bmp=new RenderTargetBitmap((int)card.ActualWidth,(int)Math.Ceiling(card.ActualHeight),96,96,PixelFormats.Pbgra32);
   bmp.Render(card);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
   using(var f=File.Create(path+".png"))encoder.Save(f);
  };
  var menu=BuildRoutePicker("web",web.Name,main.Id,delegate{});
  var stack=(StackPanel)menu.Child;
  var choices=(StackPanel)((ScrollViewer)stack.Children[2]).Content;
  Assert(choices.Children.Count==3,"three choices");
  var secondary=(Grid)choices.Children[1];
  var extra=(Button)secondary.Children[2];
  snapshot(menu,"assignStart");
  extra.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ReadSettings();refresh();
  string slot=RowId(usb.Id,web.Key);
  Assert(appRows.ContainsKey(slot)&&lastSessions.Single(s=>s.Copied).Output==usb.Id,"copy saved on second device");
  appRows[slot].bar.Value=AppPosition(65);SaveMix();refresh();
  Assert(appRows[slot].Reading==P(65)&&chrome.Reading==P(100),"independent copy level");
  appRows[slot].mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));refresh();
  Assert(lastSessions.Single(s=>s.Copied).Muted&&!web.Muted,"isolated mute");
  appRows[slot].mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));SaveMix();refresh();
  routeNotice=null;noticeUntil=DateTime.MinValue;generalRow.UpdateGeneral();
  Shot("routing");
  snapshot(BuildRoutePicker("web",web.Name,usb.Id,delegate{}),"assign");
  Assign("web",web.Name,main.Id,tv.Id,true);refresh();
  Assert(lastSessions.Count(s=>s.Copied)==2,"multiple copies");
  // Home lists the default first, then currently playing outputs, then history.
  var idle=new Endpoint{Id="{88686362-a078-4bd2-b23d-358d017e768c}",Name="Realtek Digital Output",Online=true};
  outputs.Insert(1,idle);
  var levels=new System.Collections.Generic.Dictionary<string,int>{{main.Id,100},{usb.Id,70},{tv.Id,55},{idle.Id,90}};
  ShowApps(false);
  UpdatePlayingOutputs(lastSessions,levels);
  var homeRows=UI<StackPanel>("outputs");
  var badge=UI<Border>("playingBadge");
  Assert(liveOutputLevels.Count==3&&Txt("playingCount").Text=="3 aktif"&&badge.IsVisible,"one indicator per playing output");
  Assert(homeRows.Children.OfType<Grid>().Take(3).Select(x=>(string)x.Tag).SequenceEqual(new[]{main.Id,usb.Id,tv.Id}),"playing rows ahead of idle");
  Assert(volumeLabels[usb.Id].Text==P(70)&&volumeLabels[tv.Id].Text==P(55),"use endpoint levels on active outputs");
  Shot("activeOutputs");
  cfg.Light=true;cfg.English=true;Theme();Labels();Refresh(true);RenderHomeOutputs();w.UpdateLayout();Shot("activeOutputsEn");
  Assert(Txt("playingCount").Text=="3 active"&&Txt("outputHeading").ActualWidth>=85,"English active heading fits");
  cfg.Light=false;cfg.English=false;Theme();Labels();Refresh(true);RenderHomeOutputs();
  Assert(UI<ScrollViewer>("outputScroll").ActualHeight==150,"three rows fit");
  var mirror=lastSessions.Single(s=>s.Copied&&s.Output==tv.Id);
  mirror.Pending=true;UpdatePlayingOutputs(lastSessions,levels);
  Assert(!liveOutputLevels.ContainsKey(tv.Id)&&liveOutputLevels.Count==2,"pending bridge excluded");
  mirror.Pending=false;mirror.Failed=true;UpdatePlayingOutputs(lastSessions,levels);
  Assert(!liveOutputLevels.ContainsKey(tv.Id),"failed bridge excluded");
  mirror.Failed=false;mirror.SourceSilent=true;UpdatePlayingOutputs(lastSessions,levels);
  Assert(quietStreams.Contains(tv.Id)&&Txt("playingCount").Text=="2 aktif  ·  1 sessiz","silent source identified");
  mirror.SourceSilent=false;web.Playing=false;refresh();UpdatePlayingOutputs(lastSessions,levels);
  Assert(liveOutputLevels.Count==1&&liveOutputLevels.ContainsKey(usb.Id)&&(string)((Grid)homeRows.Children[0]).Tag==main.Id,"idle default still first");
  levels[usb.Id]=38;UpdatePlayingOutputs(lastSessions,levels);
  Assert(volumeLabels[usb.Id].Text==P(38),"live volume updated");
  silentOutputs.Add(usb.Id);UpdatePlayingOutputs(lastSessions,levels);
  Assert(quietStreams.Contains(usb.Id)&&volumeLabels[usb.Id].Text=="Sessiz","muted device still in use");
  web.Playing=true;refresh();UpdatePlayingOutputs(lastSessions,levels);Shot("mutedStreams");
  Assert(Txt("playingCount").Text=="2 aktif  ·  1 sessiz","muted row displayed separately");
  UpdatePlayingOutputs(new SoundSession[0],levels);
  Assert(!badge.IsVisible&&liveOutputLevels.Count==0,"no streams hides badge");
  silentOutputs.Remove(usb.Id);outputs.Remove(idle);ShowApps(true);refresh();
  web.Muted=true;refresh();
  Assert(lastSessions.Where(s=>s.Copied).All(s=>s.SourceSilent),"source mute silences all copies");
  web.Muted=false;refresh();
  usb.Online=false;refresh();
  Assert(!sections.ContainsKey(usb.Id)&&lastSessions.Single(s=>s.Copied).Output==tv.Id,"disconnect isolates one copy");
  usb.Online=true;refresh();
  Assert(lastSessions.Count(s=>s.Copied)==2,"reconnect restores");
  cfg.Warn=false;For(main.Id).Limit=150;For(usb.Id).Limit=500;
  PutLevel(usb.Id,music.Key,music.Name,100);music.Level=100;
  generalRow.bar.Value=AppPosition(750);
  web.Level=MixLimit(main.Id);music.Level=MixLimit(usb.Id);refresh();
  Assert(generalRow.Reading==P(500)&&Level==150&&music.Level==500&&MixLimit(tv.Id)==100,"highest output sets range, Windows-only capped");
  Assert(cfg.AppLevels.Any(x=>x.Key==music.Key&&x.Output==usb.Id&&x.Level==500),"secondary max follows group");
  Assert(appRows[slot].Reading==P(65)&&appRows[RowId(tv.Id,web.Key)].Reading==P(100),"quiet copy stays low, HDMI respects its cap");
  Assert(Percent(For(main.Id).Gain)==150&&Percent(For(usb.Id).Gain)==500&&For(tv.Id).Gain==0,"per-device APO gains");
  Assert(For(usb.Id).LastLevel==500&&For(main.Id).LastLevel==150&&For(tv.Id).LastLevel==100,"save clipped device levels");
  routeNotice=null;noticeUntil=DateTime.MinValue;generalRow.UpdateGeneral();
  peaks.Clear();
  AddPeak(main.Id,web.Key,.3f);AddPeak(main.Id,web.Key,.005f);
  AddPeak(usb.Id,music.Key,.77f);AddPeak(usb.Id,web.Key,.027f);
  PaintPeaks();
  Assert(chrome.signal.Value>appRows[slot].signal.Value&&generalRow.signal.Value>chrome.signal.Value,"independent app and copy peaks, max per group");
  Shot("mixLimits");
  double peakBefore=chrome.signal.Value;
  peaks.Clear();AddPeak(main.Id,web.Key,0);PaintPeaks();
  Assert(chrome.signal.Value<peakBefore&&chrome.signal.Value>0&&appRows[slot].signal.Value==0,"smooth decay and immediate reset");
  peaks.Clear();PaintPeaks();
  Assert(generalRow.signal.Value==0&&chrome.signal.Value==0,"silence clears meters");
  silentOutputs.Add(tv.Id);
  generalRow.mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));refresh();
  Assert(MixerSilent()&&OutputSilent(usb.Id)&&cfg.MixerMuted.Count==2,"mute active outputs together");
  generalRow.mute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));refresh();
  Assert(!Master.Muted&&!OutputSilent(usb.Id)&&OutputSilent(tv.Id)&&!cfg.MixerMuted.Any(),"preserve pre-muted endpoint");
  silentOutputs.Remove(tv.Id);
  var engine=new SessionAudio();
  music.Raw=1;music.Instance="music";music.Write=v=>{};
  cfg.ShareApps=true;PutLevel("*",web.Key,web.Name,450);PutLevel("*",music.Key,music.Name,350);
  engine.Balance(music,cfg.AppLevels,true,MixLimit(usb.Id));refresh();
  Assert(Math.Abs(music.Raw-.7)<.0001&&appRows[slot].Reading==P(450)&&appRows["web"].Reading==P(150)&&
   appRows[RowId(tv.Id,web.Key)].Reading==P(100),"shared preference clipped per output");
  generalRow.bar.Value=40;engine.Balance(music,cfg.AppLevels,true,MixLimit(usb.Id));refresh();
  Assert(outputs.All(e=>MixLimit(e.Id)==40)&&music.Level==40&&appRows[slot].Reading==P(40),"decrease Windows levels on all");
  generalRow.bar.Value=AppPosition(500);engine.Balance(music,cfg.AppLevels,true,MixLimit(usb.Id));refresh();
  Assert(music.Level==350&&appRows[slot].Reading==P(450),"temporary ceiling must not overwrite quieter preferences");
  generalRow.bar.Value=0;refresh();
  Assert(outputs.All(e=>MixLimit(e.Id)==0)&&appRows.Values.All(r=>!r.bar.IsEnabled),"zero on every output");
  generalRow.bar.Value=AppPosition(500);engine.Balance(music,cfg.AppLevels,true,MixLimit(usb.Id));refresh();
  Assert(music.Level==350&&appRows[slot].Reading==P(450)&&MixLimit(main.Id)==150,"restore saved levels after zero");
  cfg.Limit=250;generalRow.bar.Value=AppPosition(300);refresh();
  Assert(MixLimit(usb.Id)==250&&MixLimit(main.Id)==150&&MixLimit(tv.Id)==100,"global cap and individual caps");
  cfg.SharedSettings=true;cfg.CommonProfile.Limit=125;generalRow.bar.Value=AppPosition(125);refresh();
  Assert(MixLimit(usb.Id)==125&&MixLimit(main.Id)==125&&MixLimit(tv.Id)==100,"common profile still respects Windows-only cap");
  cfg.SharedSettings=false;cfg.ShareApps=false;
  generalRow.bar.Value=100;refresh();simulatedLevels.Clear();
  Assign("web",web.Name,main.Id,usb.Id,true);refresh();
  Assert(lastSessions.Single(s=>s.Copied).Output==tv.Id,"remove only one");
  web.Output=tv.Id;refresh();
  Assert(!lastSessions.Any(s=>s.Copied),"never copy to actual device");
  Assign("web",web.Name,tv.Id,main.Id,false);refresh();
  Assert(cfg.AppRoutes.Count==0&&appRows.ContainsKey(RowId(tv.Id,"web")),"follow observed output until Windows moves session");
  lastSessions.Clear();outputs=before;cfg=saved;StoreFilters();Persist();noticeUntil=DateTime.MinValue;routeNotice=null;
  RenderHomeOutputs();Refresh(true);
  ShowApps(false);
 }
 static void CheckLevelMeter(){
  Assert(meter.IsVisible&&!meter.IsHitTestVisible&&meter.ActualHeight==128,"96 normal pixels plus 32 for peaks");
  foreach(var display in new[]{meter,micMeter}){
   display.SetLevel(100);
   display.Sample((float)Math.Pow(10,(6.45/15-1)*48/20));
   display.Sample((float)Math.Pow(10,(6.55/15-1)*48/20));
   Assert(display.PeakHeight==6,"ignore small oscillations at a block boundary");
   display.Sample((float)Math.Pow(10,(6.85/15-1)*48/20));
   Assert(display.PeakHeight==7,"gradual changes still register");
   display.Sample(.1f);
   int quiet=display.PeakHeight;
   display.Sample(1);
   Assert(quiet>0&&display.PeakHeight==15,"full normal range at 100 percent");
   display.SetLevel(1000);
   Assert(display.PeakHeight==20,"five extra rows at maximum boost");
   display.SetLevel(100);
   display.Sample(.1f);
   Assert(display.PeakHeight==quiet,"no previous peak retained");
   display.Sample(0);
   Assert(display.PeakHeight==0,"silence clears the first frame");
  }
  meter.Sample(.45f);
  Shot("levelMeter");CheckRenderScales((FrameworkElement)w.Content);
  cfg.Light=true;Theme();Labels();RenderHomeOutputs();Refresh(true);meter.InvalidateVisual();Shot("levelMeterLight");
  cfg.Light=false;Theme();Labels();RenderHomeOutputs();Refresh(true);
  meter.Stop();
  Assert(meter.PeakHeight==0,"meter reset on stop");
 }
 static void CheckGuard(){
  var toggle=UI<CheckBox>("guardOn");
  string baseline=File.ReadAllText(ManagedFile);
  Assert(!baseline.Contains("VSTPlugin:")&&toggle.IsChecked==false,"old configuration opt-in");
  Assert(UI<ScrollViewer>("home").ScrollableHeight==0,"home fits");
  var shortcut=UI<CheckBox>("homeGuardOn");
  Assert(shortcut.IsVisible&&!toggle.IsVisible&&!Btn("guardSelect").IsVisible,"home shortcut only");
  shortcut.IsChecked=true;shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(UI<ScrollViewer>("home").IsVisible,"switch stays on home");
  Assert(ActiveProfile.Guard&&toggle.IsChecked==true&&Txt("homeGuardProfile").Text==GuardName(0),"home switch enables settings");
  ApplyLevel(100,false);Shot("guardHome");CheckWindowFit();
  RunShortcut("mute");Assert(Master.Muted,"keyboard mute");
  RunShortcut("mute");Assert(!Master.Muted,"keyboard unmute");
  RunShortcut("down");Assert(Level==100-cfg.Step,"keyboard step down");
  RunShortcut("up");Assert(Level==100,"keyboard step up");
  RunShortcut("power");Assert(cfg.Paused,"keyboard pause");
  RunShortcut("power");Assert(!cfg.Paused,"keyboard resume");
  RunShortcut("guard");Assert(!ActiveProfile.Guard,"keyboard disable protection");
  RunShortcut("guard");Assert(ActiveProfile.Guard,"keyboard enable protection");
  RunShortcut("mixer");Assert(appsTab,"keyboard opens mixer");
  RunShortcut("home");Assert(!appsTab,"keyboard opens general");
  CheckLevelMeter();
  CheckMicrophone();CheckApps();CheckRouting();
  shortcut.IsChecked=false;shortcut.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!ActiveProfile.Guard&&toggle.IsChecked==false,"home switch disables settings");
  ApplyLevel(967,false);
  section=Section.Devices;
  Btn("openGuard").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(soundTab&&toggle.IsVisible&&UI<Border>("guardPanel").IsVisible,"guard shortcut to sound settings");
  var draft=GuardPopup(Btn("guardSelect"),ActiveProfile);
  ((Button)((StackPanel)((Border)draft.Child).Child).Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!ActiveProfile.Guard&&ActiveProfile.GuardMode==1&&toggle.IsChecked==false&&File.ReadAllText(ManagedFile)==baseline,"profile choice preserves off");
  SetGuard(ActiveProfile,false,0);
  toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(ActiveProfile.Guard&&File.Exists(EnsureDynamics()),"processor installed");
  Shot("guardBalanced");
  var menu=GuardPopup(Btn("guardSelect"),ActiveProfile);
  var face=(Border)menu.Child;
  face.Measure(new Size(400,500));face.Arrange(new Rect(face.DesiredSize));face.UpdateLayout();
  var image=new RenderTargetBitmap((int)face.ActualWidth,(int)face.ActualHeight,96,96,PixelFormats.Pbgra32);
  image.Render(face);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
  using(var f=File.Create("modes.png"))png.Save(f);
  var options=(StackPanel)face.Child;
  for(int i=0;i<5;i++){
   ((Button)options.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(shortcut.IsChecked==true&&Txt("homeGuardProfile").Text==GuardName(i),"home reflects profile choice");
   var text=File.ReadAllText(ManagedFile);
   Assert(text.Contains(" Mode "+(i*.25).ToString(inv)+" Boost ")&&text.Contains("# SesArtiBoost: 19.709 dB"),"mode and gain");
   Assert(ActiveProfile.GuardMode==i&&Level==967&&Txt("guardHint").Text==GuardStats(i,ActiveProfile),"mode "+i);
  }
  Assert(options.Children.Count==6,"manual entry");
  ((Button)options.Children[5]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  quietInput.field.Text="5,5";quietInput.Commit();
  peakInput.field.Text="-8.5";peakInput.Commit();
  Shot("manual");
  Assert(ActiveProfile.QuietGain==5.5&&ActiveProfile.PeakLimit==-8.5&&UI<Grid>("guardManual").IsVisible&&!Txt("guardHint").IsVisible,"manual inputs");
  string manualText=File.ReadAllText(ManagedFile);
  Assert(manualText.Contains(" Lift 0.470912 Peak 0.375837"),"manual VST values");
  quietInput.field.Text="13";quietInput.Commit();
  peakInput.field.Text="-25";peakInput.Commit();
  Assert(File.ReadAllText(ManagedFile)==manualText&&quietInput.field.Text==SignedDb(5.5)&&peakInput.field.Text==SignedDb(-8.5),"invalid values reverted");
  ReadSettings();disk=null;Refresh(true);
  Assert(ActiveProfile.GuardMode==5&&ActiveProfile.QuietGain==5.5&&ActiveProfile.PeakLimit==-8.5,"manual persisted");
  ShareProfile(true,ActiveProfile);
  Assert(cfg.CommonProfile.QuietGain==5.5&&cfg.CommonProfile.PeakLimit==-8.5,"manual shared");
  ShareProfile(false,ActiveProfile);
  SetGuard(ActiveProfile,true,1);ApplyLevel(250,false);Shot("guard");
  Assert(!UI<Grid>("guardManual").IsVisible&&Txt("guardHint").IsVisible&&!File.ReadAllText(ManagedFile).Contains(" Lift "),"preset restores limits");
  Assert(File.ReadAllText(ManagedFile).Contains("Preamp: 0.0 dB\r\n# SesArtiBoost: 7.959 dB"),"no unguarded preamp");
  UpdateProfile(ActiveProfile,true,1,1000);
  string eqAndDynamics=File.ReadAllText(ManagedFile);
  Assert(eqAndDynamics.Contains("Fc 240")&&eqAndDynamics.IndexOf("Fc 240")<eqAndDynamics.IndexOf("VSTPlugin:"),"EQ before dynamics");
  UpdateProfile(ActiveProfile,false,0,1000);
  Persist();ReadSettings();disk=null;Refresh(true);
  Assert(Level==250&&ActiveProfile.GuardMode==1&&ActiveProfile.Guard,"restore dynamics");
  TogglePower();Assert(!shortcut.IsEnabled&&File.ReadAllLines(ManagedFile).All(l=>l.StartsWith("#")),"pause dynamics");
  TogglePower();Assert(Level==250&&ActiveProfile.Guard&&current>0,"resume dynamics");
  var extra=For("{7dfd722a-7540-43fe-afa8-e49ae9df088c}");
  Assert(!extra.Guard,"device independence");
  string savedId=testId;
  testId=extra.Id;Refresh(true);
  Assert(toggle.IsChecked==false&&shortcut.IsChecked==false&&Level==100,"second output has no protection");
  testId=savedId;Refresh(true);
  Assert(toggle.IsChecked==true&&Level==250&&ActiveProfile.GuardMode==1,"protection follows selection");
  ShareProfile(true,ActiveProfile);
  Assert(Effective(extra).Guard&&Effective(extra).GuardMode==1,"shared protection");
  Assert(File.ReadAllText(ManagedFile).Split(new[]{"VSTPlugin:"},StringSplitOptions.None).Length-1==cfg.Profiles.Count,"one per output");
  ShareProfile(false,ActiveProfile);cfg.Profiles.Remove(extra);
  Assert(!Effective(extra).Guard,"restore separate protection");
  ApplyLevel(967,false);
  toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Level==967&&!ActiveProfile.Guard&&File.ReadAllText(ManagedFile)==baseline,"restore original filters");
  Page(false);
 }
 static void CheckSound(){
  string baseline=File.ReadAllText(ManagedFile);
  int level=Level;
  var old=ActiveProfile;
  int oldMode=old.GuardMode;
  var other=cfg.Profiles.FirstOrDefault(p=>p.Id!=ActiveKey);
  Btn("appTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("soundTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(soundTab&&UI<Border>("eqPanel").IsVisible&&UI<Border>("guardPanel").IsVisible&&
    UI<Border>("balancePanel").IsVisible&&!UI<Border>("standardPanel").IsVisible,"sound tab groups");
  var eq=UI<CheckBox>("enhanceOn");
  eq.IsChecked=true;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(old.Enhance&&old.Eq==1,"enable speech preset");
  w.UpdateLayout();foreach(var bar in eqBars)Assert(bar.IsVisible&&bar.ActualHeight>=50,"visible EQ");
  int[] custom={3,1,-2,0,2,1,-1};
  for(int i=0;i<custom.Length;i++)eqBars[i].Value=custom[i];
  string file=File.ReadAllText(ManagedFile);
  Assert(file.Contains("GraphicEQ: 63 3; 160 1; 400 -2; 1000 0; 2500 2; 6300 1; 16000 -1")&&file.Contains("Preamp: -3 dB"),"graphic EQ + trim");
  Assert(file.Contains("Fc 240")&&Level==level&&old.Bands.SequenceEqual(custom),"profile and custom bands coexist");
  SetGuard(old,true,1);
  file=File.ReadAllText(ManagedFile);
  Assert(file.IndexOf("GraphicEQ:")<file.IndexOf("VSTPlugin:"),"EQ before dynamics");
  Shot("sound");
  string[] signatures={"","LS Fc 140","HS Fc 4200","HP Fc 330","LS Fc 95","Copy: L=0.82","Copy: L=R R=L","Delay: 8 ms"};
  for(int effect=1;effect<signatures.Length;effect++){
   SaveOutputEffect(old,effect);
   var text=File.ReadAllText(ManagedFile);
   int pos=text.IndexOf(signatures[effect]);
   Assert(pos>=0&&text.IndexOf("VSTPlugin:",pos)>pos&&Level==level,"output effect before limiter "+effect);
   if(effect==4)Shot("outEffect");
  }
  SaveOutputEffect(old,0);
  Assert(File.ReadAllText(ManagedFile)==file,"output FX off restores EQ and guard");
  SetGuard(old,true,ManualMode);Shot("soundFull");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"manual protection, EQ and balance fit together");
  SetGuard(old,false,oldMode);
  eq.IsChecked=false;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  w.UpdateLayout();Shot("soundOff");
  var details=UI<StackPanel>("eqDetails");
  var balanceTop=UI<Border>("balancePanel").TranslatePoint(new Point(),w).Y;
  Assert(details.IsVisible&&!details.IsEnabled&&UI<FrameworkElement>("bands").Opacity>0&&UI<FrameworkElement>("bands").Opacity<1&&eq.IsEnabled,"dimmed EQ with usable switch");
  Assert(!Btn("presetSelect").IsEnabled&&!Btn("resetBands").IsEnabled&&eqBars.All(b=>b.IsVisible&&!b.IsEnabled),"inactive EQ controls");
  var card=UI<Border>("balancePanel");
  double gap=w.Height-card.TranslatePoint(new Point(0,card.ActualHeight),w).Y;
  Assert(w.Height==DesignHeight&&gap>=16&&gap<=24,"fixed sound tab padding "+gap+" height "+w.Height);
  var protection=UI<Border>("guardPanel");var equalizer=UI<Border>("eqPanel");
  double above=equalizer.TranslatePoint(new Point(),w).Y-protection.TranslatePoint(new Point(0,protection.ActualHeight),w).Y;
  double below=card.TranslatePoint(new Point(),w).Y-equalizer.TranslatePoint(new Point(0,equalizer.ActualHeight),w).Y;
  Assert(Math.Abs(card.ActualWidth-UI<ScrollViewer>("settingsBody").ActualWidth)<1,"sound cards fill settings width");
  Assert(above>=10&&Math.Abs(above-below)<=1,"balanced card gaps "+above+" / "+below);
  Assert(!old.Enhance&&old.Bands.SequenceEqual(custom)&&File.ReadAllText(ManagedFile)==baseline,"bypass preserves values");
  eq.IsChecked=true;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  w.UpdateLayout();Assert(w.Height==DesignHeight,"full height after enabling EQ");
  Assert(Math.Abs(card.ActualWidth-UI<ScrollViewer>("settingsBody").ActualWidth)<1,"full width with EQ");
  Assert(card.TranslatePoint(new Point(),w).Y==balanceTop&&equalizer.TranslatePoint(new Point(),w).Y-protection.TranslatePoint(new Point(0,protection.ActualHeight),w).Y==above,"stable layout across EQ toggle");
  Assert(details.IsEnabled&&UI<FrameworkElement>("bands").Opacity==1&&Btn("presetSelect").IsEnabled&&Btn("resetBands").IsEnabled&&eqBars.All(b=>b.IsEnabled),"EQ controls restored");
  ShareProfile(true,old);Assert(cfg.CommonProfile.Bands.SequenceEqual(custom)&&cfg.CommonProfile.Bands!=old.Bands,"copy bands by value");
  ShareProfile(false,old);Persist();ReadSettings();Refresh(true);
  Assert(BandsOf(ActiveProfile).SequenceEqual(custom),"bands persist");
  Btn("resetBands").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!File.ReadAllText(ManagedFile).Contains("GraphicEQ:")&&ActiveProfile.Eq==1,"reset keeps preset");
  SaveTone(ActiveProfile,false,0,null);
  if(other!=null){
   var alternate=For(other.Id);
   SoundPage(alternate);w.UpdateLayout();
   Assert(!UI<Border>("balancePanel").IsVisible,"balance always targets live device");Shot("otherSound");
   eqBars[3].Value=-4;
   Assert(BandsOf(alternate)[3]==-4&&BandsOf(ActiveProfile)[3]==0,"edit other device");
   SaveTone(alternate,false,0,null);
  }
  SoundPage(cfg.CommonProfile);
  eqBars[0].Value=5;SetGuard(cfg.CommonProfile,true,1);
  Assert(File.ReadAllText(ManagedFile)==baseline&&!ActiveProfile.Guard,"inactive default keeps audio unchanged");
  SetGuard(cfg.CommonProfile,false,0);SaveTone(cfg.CommonProfile,false,0,null);
  Btn("soundTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(SoundProfile==ActiveProfile&&Level==level&&UI<Border>("balancePanel").IsVisible,"return to current output");
  Assert(w.Height==DesignHeight,"fixed after switching sound profiles");
  Btn("appTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(w.Height==DesignHeight,"restore height on other tabs");
  SoundPage(null);w.UpdateLayout();Page(false);w.UpdateLayout();
  Assert(w.Height==DesignHeight,"restore home height");
  SoundPage(null);w.UpdateLayout();
  Assert(w.Height==DesignHeight,"reopen fixed sound tab");
  FitWindow(new Rect(0,0,1093,568));w.UpdateLayout();
  var last=card.TranslatePoint(new Point(0,card.ActualHeight),w).Y;
  Assert(last<w.Height&&w.Height-last<=24&&w.Height==552,"scaled fixed sound");
  Page(false);w.UpdateLayout();
  Assert(w.Height==552,"scaled home after sound");
  FitWindow(new Rect(0,0,1920,1032));w.UpdateLayout();section=Section.App;
 }
 static void CheckBalance(){
  var mono=Btn("monoTab");
  Assert(mono.IsVisible&&Channel(0).IsEnabled&&Channel(1).IsEnabled,"balance card");
  string oldId=testId;
  simChannels=new[]{1.2f,100f};ReadBalance();
  Assert(Txt("leftPercent").Text=="%1,2"&&Txt("rightPercent").Text=="%100","fractional Windows levels");
  mono.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(simMono&&simChannels[0]==1.2f&&simChannels[1]==100,"mono independent of balance");
  Shot("balanceUneven");
  Btn("resetBalance").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(simChannels[0]==100&&simChannels[1]==100,"equalize to current higher level");Shot("balance");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"sound should fit");
  Channel(0).Value=0;Assert(simChannels[0]==0&&simChannels[1]==100,"left only");
  Channel(1).Value=37;Assert(simChannels[0]==0&&simChannels[1]==37,"right only");
  testId=Guid.NewGuid().ToString("B");Channel(0).Value=98;
  Assert(simChannels[0]==0&&Channel(0).Value==0,"reject stale output");
  testId=oldId;simChannels=null;ReadBalance();
  Assert(!Channel(0).IsEnabled&&!Channel(1).IsEnabled&&mono.IsEnabled,"unsupported channels");
  simChannels=new[]{35f,60f};simMono=false;ReadBalance();
  Assert(Channel(0).Value==35&&Channel(1).Value==60&&Btn("stereoTab").Foreground==BrushOf("accent")&&Btn("monoTab").Foreground==BrushOf("sub"),"external changes");
 }
 static string testOutputRequest;
 static System.Collections.Generic.List<Endpoint> MenuSamples(){
  return new System.Collections.Generic.List<Endpoint>{
   new Endpoint{Id=ActiveKey,Name="1 - VX279",Online=true},
   new Endpoint{Id="offline",Name="USB",Online=false},
   new Endpoint{Id="headset",Name="Logitech G633 Gaming Headset",Online=true},
   new Endpoint{Id="optical",Name="Realtek Digital Output",Online=true}};
 }
 static void CheckQuickOutputs(){
  var saved=outputs;
  outputs=MenuSamples();
  testOutputRequest=null;
  bool visible=w.IsVisible;
  quickDevice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));quick.UpdateLayout();
  Assert(quickOutputs.IsVisible&&!quickMain.IsVisible&&quickList.Children.Count==3&&w.IsVisible==visible,"tray output list");
  Assert((string)((Button)quickList.Children[0]).Tag==ActiveKey,"current output first");
  MenuShot("trayOutputs");
  quickBack.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));quick.UpdateLayout();
  Assert(quickMain.IsVisible&&!quickOutputs.IsVisible&&menuOpen,"tray back");
  quickDevice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));quick.UpdateLayout();
  ((Button)quickList.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(testOutputRequest=="headset"&&!menuOpen&&w.IsVisible==visible,"tray switches without opening main");
  outputs=saved;ShowQuick();
 }
 static void CheckLayoutMigration(){
  File.WriteAllText(prefs,"<Preferences><LeftAction>Mute</LeftAction><RightAction>Mixer</RightAction></Preferences>");
  ReadSettings();Assert(cfg.LeftAction==MiniAction.Device&&cfg.RightAction==MiniAction.Mixer,"migrate old defaults");
  cfg.LeftAction=MiniAction.Mute;Persist();ReadSettings();
  Assert(cfg.LeftAction==MiniAction.Mute,"remember deliberate mute reassignment");
  File.WriteAllText(prefs,"<Preferences><LeftAction>Mute</LeftAction><RightAction>Pin</RightAction></Preferences>");
  ReadSettings();Assert(cfg.LeftAction==MiniAction.Mute&&cfg.RightAction==MiniAction.Pin,"preserve custom buttons");
  cfg=new Preferences();Persist();
 }
 static void Tests(){
  CheckLayoutMigration();
  WriteBuildIcon();
  w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;
  Assert(Position(0)==0&&Position(100)==100&&Position(1000)==200,"range");
  for(int raw=0;raw<=100;raw++)Assert(DisplayVolume(raw)==raw,"Windows scale unchanged");
  for(int raw=101;raw<=1000;raw++)Assert(DisplayVolume(raw)>=DisplayVolume(raw-1)&&DisplayVolume(raw)<=500,"monotonic display");
  Assert(DisplayVolume(101)>100&&DisplayVolume(999)<500&&DisplayVolume(550)==300,"boost display boundaries");
  Assert(Gain(1000)==20&&Gain(500)==13.979&&Percent(20)==1000&&MaxLevel==1000,"unchanged actual gain");
  cfg.English=true;Assert(P(1000)=="500%"&&P(100)=="100%","English display");cfg.English=false;
  for(int i=0;i<=1000;i++)Assert(At(Position(i))==i,"mapping");
  outputs=Endpoint.Scan().Where(x=>x.Known||x.Online).OrderByDescending(x=>x.Attached).ThenByDescending(x=>x.Online).ToList();
  if(outputs.Count>0)testId=outputs[0].Id;
  foreach(var endpoint in outputs.Where(x=>x.Online&&x.Id!=testId)){
   try{For(endpoint.Id).LastLevel=Master.Inspect(endpoint.PathId);}catch{}
  }
  inventory=outputs.ToList();
  RenderDevices();Shot("main");
  var gear=Btn("settings");
  Assert(gear.Foreground==BrushOf("ink"),"home gear");
  gear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("gear");
  Assert(gear.Foreground==BrushOf("accent")&&gear.Background==BrushOf("tint"),"active gear");
  Btn("back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(gear.Foreground==BrushOf("ink"),"gear after back");
  Choose();Shot("setup");foreach(var e in outputs.Where(ep=>ep.Online))requestedOutputs.Add(e.Id);
  SetStage(1);Shot("setup2");
  Assert(Btn("finish").TranslatePoint(new Point(0,Btn("finish").ActualHeight),w).Y<w.Height-8,"setup fits many devices");SetStage(2);Shot("setup3");
  Assert(stage==2&&Btn("finish").IsVisible,"registration check");
  Btn("wizardBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(stage==1,"wizard back");
  File.WriteAllText(profile,"Device: all\r\nChannel: all\r\nPreamp: 19.709 dB\r\n");
  linked=true;EnableProfiles();cfg.SetupDone=true;Page(false);Refresh(true);
  Assert(File.ReadAllText(ManagedFile).Contains("Device: "+testId),"APO identifier format");
  Assert(Level==967&&Directory.GetFiles(dir,"*.bak").Length==1,"migration");
  Assert(File.ReadAllText(profile).Contains("19.709"),"peace preserved");
  cfg.Warn=false;ApplyLevel(967,false);Assert(Level==967,"high level");Shot("boost");
  CheckGuard();CheckSound();CheckNavigation();
  double pos=slider.Value;string beforeMute=File.ReadAllText(ManagedFile);
  ToggleMute();Shot("mutedBoost");
  Assert(Txt("value").Text==P(0)&&Txt("hint").Text.Contains(P(967))&&slider.Value==pos&&slider.Opacity==.45,"muted boost");
  Assert(VolumeSummary().Contains(P(0))&&VolumeSummary().Contains(P(967)),"tray muted");
  cfg.Warn=true;ToggleMute();Shot("unmute");
  Assert(AskingToUnmute&&Master.Muted,"warn before unmute");
  Btn("resumeCancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!AskingToUnmute&&Master.Muted,"cancel stays muted");
  ToggleMute();Btn("resumeKeep").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));cfg.Warn=false;
  Assert(Txt("value").Text==P(967)&&slider.Opacity==1&&slider.Value==pos&&File.ReadAllText(ManagedFile)==beforeMute,"restore boost");
  cfg.Warn=true;ToggleMute();ToggleMute();Btn("resumeNormal").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Level==100&&!Master.Muted&&!AskingToUnmute,"unmute at normal level");
  cfg.Warn=false;ApplyLevel(967,false);
  var other=inventory.FirstOrDefault(x=>x.Id!=ActiveKey);
  if(other!=null){
   var beforeScan=File.ReadAllText(ManagedFile);
   Assert(w.FindName("scanOutputs")==null,"no management on home");
   Btn("device").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(devicesTab&&Btn("manageOutputs").IsVisible,"settings entry");
   Btn("manageOutputs").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(UI<Grid>("management").IsVisible,"management from settings");Shot("scan");
   SetRemoved(ActiveKey,true);Assert(!For(ActiveKey).Removed,"active protected");
   SetRemoved(other.Id,true);Assert(!outputs.Any(x=>x.Id==other.Id),"remove");
   cfg=new Preferences();ReadSettings();FilterOutputs(ActiveKey);ScanNow();
   Assert(!outputs.Any(x=>x.Id==other.Id)&&For(other.Id).Removed,"persist removal");
   Shot("removed");
   SetRemoved(other.Id,false);Assert(outputs.Any(x=>x.Id==other.Id)&&!For(other.Id).Removed,"restore");
   Assert(File.ReadAllText(ManagedFile)==beforeScan&&Level==967,"unchanged audio");
   Btn("scanBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(devicesTab&&Btn("manageOutputs").IsVisible&&!UI<Grid>("management").IsVisible,"return to settings");
   Page(false);section=Section.App;
  }
  CheckIcon("activeIcon",false);
  Assert(presets.SequenceEqual(new[]{25,50,100,250,500}),"five presets");
  cfg.Warn=false;
  for(int i=0;i<presets.Length;i++){
   var preset=Btn("p"+i);preset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(Level==presets[i]&&preset.Content.ToString()==P(Level),"preset "+i);Shot("volume"+Level);
  }
  Assert(Txt("halfText").Text=="%50"&&Txt("boostText").Text=="%300"&&Txt("maxText").Text=="%500","display scale");
  Assert(P(250)=="%167"&&P(500)=="%278"&&P(1000)=="%500","preset labels preserve original gains");
  Assert(Btn("minus").ActualWidth==Btn("plus").ActualWidth&&Btn("minus").ActualHeight==44,"main controls symmetric");
  Assert(Enumerable.Range(0,5).All(i=>Math.Abs(Btn("p"+i).ActualWidth-Btn("p0").ActualWidth)<=1&&Btn("p"+i).ActualHeight==36),"preset size consistency");
  Assert(colorLevels.Select(ReadingColor).Distinct().Count()==9,"nine levels");
  foreach(int value in colorLevels){
   ApplyLevel(value,false);
   if(value==1000){
    Assert(Txt("value").Text=="%500"&&current==20&&slider.Value==200&&VolumeSummary().Contains("%500"),"display maximum keeps +20 dB");
    Shot("maxLevel");
    double end=Txt("value").TranslatePoint(new Point(Txt("value").ActualWidth,0),w).X;
    Assert(end+12<=Btn("plus").TranslatePoint(new Point(),w).X,"four-digit value fits");
   }
   Assert(((SolidColorBrush)Txt("value").Foreground).Color==ReadingColor(value),"color at "+value);
  }
  ApplyLevel(550,false);Shot("middle");
  Assert(slider.Foreground is LinearGradientBrush,"boost color");
  ApplyLevel(1000,false);Assert(((SolidColorBrush)slider.Background).Color==Color.FromRgb(255,67,82),"red at maximum");
  cfg.Warn=true;
  ApplyLevel(0,false);Assert(simulated==0&&current==0,"zero");
  slider.Value=100;Assert(Level==100&&simulated==100,"slider center");
  var stops=((LinearGradientBrush)slider.Foreground).GradientStops;
  Assert(stops[0].Color==Colors.White&&stops[1].Color==((SolidColorBrush)BrushOf("accent")).Color&&stops[1].Offset==.5,"normal gradient");
  Step(-10);Assert(simulated==90,"master step");
  Assert(w.FindName("undo")==null&&w.FindName("apply")==null,"old actions removed");
  Btn("mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Master.Muted&&simulated==90&&Level==90&&Txt("value").Text==P(0)&&slider.Value==90,"mute");Shot("muted");
  Assert(OutputLevel(ActiveKey)==T("Sessiz","Muted")&&volumeLabels[ActiveKey].Text==OutputLevel(ActiveKey),"selected output mute indicator");
  Btn("mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(volumeLabels[ActiveKey].Text==P(90),"selected output restored");
  Assert(!Master.Muted&&Level==90&&Txt("value").Text==P(90)&&slider.Opacity==1,"unmute");Step(10);
  Assert(simulated==100,"master restored");
  cfg.Limit=300;Assert(At(100)==100&&At(200)==300,"cap");cfg.Limit=1000;
  ApplyLevel(50,false);Assert(simulated==50&&current==0&&Level==50,"master");
  ApplyLevel(150,false);Assert(simulated==100&&Percent(current)==150,"boost");
  simulated=62;Refresh(false);Assert(current==0&&Level==62,"external");
  cfg.Integrated=false;ApplyLevel(180,false);Assert(simulated==62&&Level==180,"independent");
  cfg.Limit=200;ApplyLevel(500,false);Assert(Level==200,"limit");
  Assert(!Btn("p0").IsEnabled&&!Btn("p4").IsEnabled&&Txt("boostText").Text=="","respect cap and min");
  cfg.Integrated=true;cfg.Limit=1000;ApplyLevel(100,false);
  var first=testId;ApplyLevel(175,false);testId="{aabbccdd-1122-3344-aabb-ccddeeff0000}";Refresh(true);
  Assert(Level==100,"fresh device");
  UpdateProfile(ActiveProfile,true,1,125);ApplyLevel(150,false);Assert(Level==125,"device limit");
  Assert(File.ReadAllText(ManagedFile).Contains("Fc 240"),"filter");
  var savedFilters=File.ReadAllText(ManagedFile);
  var savedSecond=testId;
  Btn("power").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.Paused&&current==0&&ActiveProfile.LastLevel==125&&!slider.IsEnabled&&simulated==100,"paused without changing Windows");
  Assert(File.ReadAllLines(ManagedFile).All(line=>line.StartsWith("#")),"all gains and filters bypassed");
  Step(10);ToggleMute();Assert(!Master.Muted&&simulated==100,"paused controls");
  cfg=new Preferences();ReadSettings();disk=null;Refresh(true);
  Assert(cfg.Paused&&current==0&&Percent(ActiveProfile.Gain)==125,"paused restart");
  testId=first;simulated=47;Refresh(true);
  Assert(simulated==47&&current==0&&ActiveProfile.LastLevel==175,"paused output change");
  testId=savedSecond;simulated=100;Refresh(true);
  BuildQuick();quickPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!cfg.Paused&&Level==125&&savedFilters==File.ReadAllText(ManagedFile),"exact gain and EQ restoration");
  disk=null;testId=first;Refresh(true);Assert(Level==175,"restore gain");ApplyLevel(100,false);
  string second="{aabbccdd-1122-3344-aabb-ccddeeff0000}";
  ApplyLevel(45,false);
  testId=second;simulated=72;Refresh(true);
  Assert(Level==125&&simulated==100,"restore separate boosted level");
  ApplyLevel(30,false);
  testId=first;simulated=90;Refresh(true);
  Assert(Level==45&&simulated==45,"remember system volume");
  Hold(true);
  ApplyLevel(160,false);Assert(ActiveProfile.LastLevel==45&&cfg.CommonLevel==160,"keep independent history");
  testId=second;simulated=30;Refresh(true);
  Assert(Level==125&&cfg.CommonLevel==160&&ActiveProfile.LastLevel==30,"held level capped");
  testId=first;simulated=100;Refresh(true);
  Assert(Level==160,"held volume returns");
  ApplyLevel(55,false);testId=second;simulated=100;Refresh(true);
  Assert(Level==55&&ActiveProfile.LastLevel==30,"hold lower system volume");
  Persist();cfg=new Preferences();ReadSettings();
  Assert(cfg.HoldLevel&&cfg.CommonLevel==55&&For(first).LastLevel==45&&For(second).LastLevel==30,"saved device volumes");
  Hold(false);Assert(Level==30&&simulated==30,"restore on uncheck");
  testId=first;simulated=60;Refresh(true);Assert(Level==45,"restore after leaving hold");
  ApplyLevel(100,false);
  var keyBefore=ActiveKey;
  var a=For(first);var b=For(second);
  Assert(b.Enhance&&b.Eq==1&&b.Limit==125&&a.Limit==1000,"independent profiles before sharing");
  ShareProfile(true,b);Assert(MaxLevel==125&&Effective(a).Eq==1,"link settings");
  var third=For("{00000000-0000-0000-0000-000000005555}");
  Assert(DeviceCap(third)==125&&Effective(third).Enhance,"new device inherits");
  ApplyLevel(150,false);Assert(Level==125,"shared maximum");
  UpdateProfile(cfg.CommonProfile,true,3,200);
  Assert(Effective(third).Eq==3&&Effective(b).Limit==200,"change common settings");
  Assert(File.ReadAllText(ManagedFile).Split(new[]{"Fc 4500"},StringSplitOptions.None).Length-1==cfg.Profiles.Count,"shared filter file");
  Persist();cfg=new Preferences();ReadSettings();
  Assert(cfg.SharedSettings&&Effective(For(first)).Eq==3&&cfg.CommonProfile.Limit==200,"shared persistence");
  ShareProfile(false,For(first));Assert(!For(first).Enhance&&MaxLevel==1000&&For(second).Limit==125&&For(second).Eq==1,"restore separate settings");
  Assert(!cfg.HoldLevel&&ActiveKey==keyBefore,"independent volume settings");
  ApplyLevel(100,false);
  w.Hide();panel.Check();
  cfg.English=true;cfg.Light=true;Persist();cfg=new Preferences();ReadSettings();
  Assert(cfg.English&&cfg.Light&&cfg.X==125&&cfg.Hide==0,"prefs");
  Theme();Labels();Refresh(true);RenderDevices();Open();w.UpdateLayout();Shot("light");cfg.Warn=false;ApplyLevel(950,false);Shot("lightBoost");Page(true);Shot("settingsEn");
  SoundPage(null);Shot("soundEn");section=Section.Floating;Rows();Shot("floatingEn");Assert(!UI<Border>("balancePanel").IsVisible,"balance hidden on floating settings");CheckFloatChoices("actionsEn");section=Section.App;
  cfg=new Preferences();Theme();Labels();Refresh(true);Rows();Shot("settings");CheckAppOptions();Assert(!UI<Border>("balancePanel").IsVisible,"settings separated");SoundPage(null);CheckBalance();section=Section.Floating;Rows();Shot("floating");
  Assert(UI<Border>("floatPreview").Child!=null,"shortcut preview");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<=1,"floating settings fit");
  CheckFloatChoices("actions");Shot("mixerSettings");
  DeviceSettings(ActiveKey);Shot("devices");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"device settings fit");
  Assert(!UI<CheckBox>("guardOn").IsVisible&&UI<StackPanel>("profileRows").Children.Count==2,"guard removed from devices");
  Assert(gear.Foreground==BrushOf("accent"),"device settings gear");
  var pick=Btn("pickDevice");var manage=Btn("manageOutputs");
  Assert(manage.IsVisible&&manage.Parent==Btn("setupDevices").Parent,"device management shortcuts");
  var name=Txt("pickLabel");var saved=name.Text;
  var clip=UI<Grid>("pickClip");double originalWidth=clip.ActualWidth;
  name.Text="Hoparlör · Logitech G633 Gaming Headset · USB Audio Device";
  w.UpdateLayout();
  pick.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
  w.UpdateLayout();
  var move=(TranslateTransform)name.RenderTransform;
  Assert(move.HasAnimatedProperties&&name.ActualWidth>originalWidth&&clip.ActualWidth==originalWidth,"long device name scrolls within button");
  move.BeginAnimation(TranslateTransform.XProperty,null);move.X=originalWidth-name.ActualWidth;
  Shot("hover");
  pick.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
  Assert(move.X==0&&double.IsNaN(name.Width)&&name.TextTrimming==TextTrimming.CharacterEllipsis,"restore name on leave");
  name.Text=saved;w.UpdateLayout();
  var drop=BuildDevicePicker();
  var face=(Border)drop.Child;
  face.Measure(new Size(600,600));face.Arrange(new Rect(0,0,face.Width,face.Height));face.UpdateLayout();
  Assert(face.ActualWidth==pick.ActualWidth+24&&face.ActualHeight==188,"fixed device list");
  var viewport=(ScrollViewer)face.Child;
  var pickerRows=(StackPanel)viewport.Content;
  var defaultRow=(Button)pickerRows.Children[0];
  Assert(pickerRows.Children.Count==outputs.Count+1&&System.Windows.Automation.AutomationProperties.GetName(defaultRow)=="Varsayılan","default preset first");
  if(outputs.Count>=4)Assert(viewport.ScrollableHeight>0,"popup scrolls");
  var image=new RenderTargetBitmap((int)face.Width,(int)face.Height,96,96,PixelFormats.Pbgra32);
  image.Render(face);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
  using(var target=File.Create("picker.png"))png.Save(target);
  var sharing=UI<CheckBox>("shareProfile");
  Assert(sharing.IsChecked==false&&UI<StackPanel>("allRows").Children.Count==4,"one checkbox for sharing");
  string unchanged=File.ReadAllText(ManagedFile);
  defaultRow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(ShowingDefault&&name.Text==DefaultName&&!cfg.SharedSettings&&Btn("useDevice").Visibility==Visibility.Collapsed,"edit default separately");
  Change(delegate{UpdateProfile(EditingProfile,true,2,750);});
  Assert(cfg.CommonProfile.Eq==2&&File.ReadAllText(ManagedFile)==unchanged&&ActiveKey==keyBefore,"editing inactive default is silent");
  sharing.IsChecked=true;sharing.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.SharedSettings&&name.Text==DefaultName&&Effective(ActiveProfile).Eq==2,"apply saved default");
  SelectProfile(ActiveKey);Assert(ShowingDefault&&name.Text==DefaultName,"shared selection stays default");
  sharing.IsChecked=false;sharing.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!cfg.SharedSettings&&!ShowingDefault&&editing==keyBefore&&ActiveProfile.Eq==0,"uncheck restores device");
  drop.Child=null;
  var candidate=outputs.FirstOrDefault(x=>x.Id!=ActiveKey&&x.Online);
  if(candidate!=null){
   SelectProfile(candidate.Id);
   Assert(editing==candidate.Id&&ActiveKey==keyBefore&&Btn("useDevice").Visibility==Visibility.Visible,"edit without switching");
   Shot("alternate");
  }
  var priorSelection=editing;
  var sourceProfile=EditingProfile;
  Change(delegate{UpdateProfile(sourceProfile,true,1,500);});
  sharing.IsChecked=true;sharing.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(name.Text==DefaultName&&cfg.SharedSettings&&cfg.CommonProfile.Eq==1&&cfg.CommonProfile.Limit==500&&ActiveKey==keyBefore,"checkbox copies selected device");
  ReadSettings();Rows();Shot("shared");
  Assert(sharing.IsChecked==true&&name.Text==DefaultName&&cfg.CommonProfile.Eq==1,"shared preset reload");
  Change(delegate{UpdateProfile(EditingProfile,false,0,1000);});
  sharing.IsChecked=false;sharing.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(editing==priorSelection&&EditingProfile.Eq==1&&EditingProfile.Limit==500&&!cfg.SharedSettings,"original profile intact");
  var sample=new System.Collections.Generic.List<Endpoint>{
   new Endpoint{Id="current"},new Endpoint{Id="older",Online=true},new Endpoint{Id="latest"},new Endpoint{Id="unknown",Online=true}};
  For("older").LastUsedUtc=1000;For("latest").LastUsedUtc=2000;Persist();cfg=new Preferences();ReadSettings();
  Assert(String.Join(",",RecentOutputs(sample,"current").Select(x=>x.Id))=="current,latest,older,unknown","recent devices");
  Btn("quit").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!exiting&&!w.IsVisible,"X keeps running");
  Open();Assert(w.IsVisible&&!panel.win.IsVisible,"reopen");
  Page(false);RenderDevices();cfg.Warn=false;ApplyLevel(175,false);
  BuildQuick();
  var card=(Border)quick.Content;
  MenuShot("tray");
  Assert(w.Title=="SoundBuff"&&quick.Title==w.Title,"window titles");
  CheckBrand(Txt("brandName"));CheckBrand(quickHeading);
  Assert(Txt("brandName").TranslatePoint(new Point(Txt("brandName").ActualWidth,0),w).X+12<=Btn("statusButton").TranslatePoint(new Point(),w).X,"title fits");
  Assert(quickValue.Text==P(175)&&Txt("hint").Text.Contains(Db(current)),"gain only in main window");
  var header=(DockPanel)quickTitle.Content;
  var logo=(Control)quickPower.Content;
  var mainLogo=(Control)Btn("power").Content;
  Assert(mainLogo.Background==BrushOf("accent")&&logo.Background==mainLogo.Background,"active logo colors");
  Assert(quickHeading.TranslatePoint(new Point(),card).X-logo.TranslatePoint(new Point(logo.ActualWidth,0),card).X>=10,"logo gap");
  var glow=(System.Windows.Media.Effects.DropShadowEffect)mainLogo.Effect;
  GlowLogo(true);
  Assert(glow.HasAnimatedProperties&&glow.Color==((SolidColorBrush)mainLogo.Background).Color,"logo hover");
  glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty,null);
  glow.Opacity=.85;Shot("glow");glow.Opacity=0;
  GlowLogo(false);
  Assert(logo.ActualWidth==20&&logo.ActualHeight==20&&logo.Template==w.FindResource("appLogo"),"shared menu logo");
  foreach(var hint in new[]{"SoundBuff","Sessize al","Etkinleştir","Volume down"}){
   QuickHint(hint=="SoundBuff"?null:hint);quickValue.Text=P(1000);card.UpdateLayout();
   if(hint=="SoundBuff")MenuShot("trayMax");
   double endOfHint=quickHeading.TranslatePoint(new Point(quickHeading.ActualWidth,0),header).X;
   Assert(endOfHint<=(hint=="SoundBuff"?quickValue.TranslatePoint(new Point(),header).X-4:header.ActualWidth),"menu header spacing");
   Assert(((Viewbox)quickHeading.Parent).ActualWidth>=quickHeading.ActualWidth-1,"inline hint at full size "+hint+" "+((Viewbox)quickHeading.Parent).ActualWidth+"/"+quickHeading.ActualWidth+" header "+header.ActualWidth);
  }
  foreach(var button in new[]{quickUp,quickDown}){
   button.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
   card.UpdateLayout();
   Assert(quickValue.Visibility==Visibility.Visible&&quickHeading.TranslatePoint(new Point(quickHeading.ActualWidth,0),header).X<=quickValue.TranslatePoint(new Point(),header).X-4,"volume visible while adjusting");
  }
  MenuShot("trayStep");
  QuickHint(null);UpdateQuick();card.UpdateLayout();
  Assert(quick.Width==190&&quick.Height==216&&quickMute.ActualWidth>=50&&quickMute.ActualHeight>=32,"compact controls");
  Assert(Math.Abs(quickDown.ActualWidth-quickUp.ActualWidth)<=1&&Math.Abs(quickDown.ActualWidth-quickMute.ActualWidth)<=1,"equal menu control widths");
  Assert(quickExit.TranslatePoint(new Point(0,quickExit.ActualHeight),card).Y<=card.ActualHeight-5,"exit fits");
  quickName.Text="Hoparlör · Logitech G633 Gaming Headset · USB Audio Device";
  card.UpdateLayout();
  quickDevice.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
  card.UpdateLayout();
  Assert(((TranslateTransform)quickName.RenderTransform).HasAnimatedProperties&&quickName.ActualWidth>quick.Width,"compact device marquee");
  quickDevice.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
  IntPtr beforeMenu=GetForegroundWindow();
  ShowQuick();
  var menuHandle=new System.Windows.Interop.WindowInteropHelper(quick).Handle;
  Assert(!quick.ShowActivated&&!quick.IsActive&&GetForegroundWindow()==beforeMenu,"foreground preserved on show");
  Assert((GetWindowStyle(menuHandle,ExStyle).ToInt64()&NoActivate)!=0,"nonactivating window");
  bool handled=false;
  Assert(QuickHook(menuHandle,0x21,IntPtr.Zero,IntPtr.Zero,ref handled).ToInt32()==3&&handled,"nonactivating clicks");
  Assert(quickTimer.IsEnabled&&menuOpen&&!quickMute.Focusable,"watching outside presses");
  quickPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.Paused&&quickValue.Text==PausedText()&&Txt("statusLabel").Text==PausedText()&&quick.IsVisible&&!quickUp.IsEnabled,"pause both views");
  var gray=((SolidColorBrush)mainLogo.Background).Color;
  Assert(gray.R==gray.G&&gray.G==gray.B&&mainLogo.Background==((Control)quickPower.Content).Background,"gray paused logos");
  MenuShot("trayPaused");Shot("paused");
  Assert(quickToggle.IsChecked==false,"switch reflects paused");
  CheckQuickOutputs();
  Assert(cfg.Paused&&quickToggle.IsChecked==false,"output selection stays paused");
  quickToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(quickToggle.IsChecked==true&&!cfg.Paused&&menuOpen,"enable via tray switch");
  quickToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(quickToggle.IsChecked==false&&cfg.Paused&&menuOpen,"pause via tray switch");
  Btn("power").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!cfg.Paused&&Level==175&&quickValue.Text==P(175)&&quickUp.IsEnabled,"resume both views");
  for(int y=(int)quick.Height-4;y>=18;y-=4)CheckQuick(false,false,new Point(quick.Width/2,y));
  quickMute.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
  Assert(quickHeading.Text==MuteLabel()&&quickMute.ToolTip==null,"inline hint without tooltip window");
  quickMute.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseLeaveEvent});
  CheckBrand(quickHeading);
  CheckQuick(true,false,new Point(quick.Width/2,56));
  bool muteBefore=Master.Muted;
  quickMute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Master.Muted!=muteBefore&&quick.IsVisible&&!quick.IsActive,"upper menu control");
  Assert(quickValue.Text==T("Sessiz","Muted"),"muted status");
  quickPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Master.Muted&&cfg.Paused&&simulated==100,"pause preserves mute");
  quickPower.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Master.Muted&&!cfg.Paused&&Level==175,"resume preserves mute and gain");
  quickMute.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  simulated=61;Refresh(false);
  Assert(quickValue.Text==P(61),"live external level");
  CheckQuick(false,false,new Point(-5,10));
  Assert(menuOpen&&quick.IsVisible&&GetForegroundWindow()==beforeMenu,"hover leaves focus alone");
  CheckQuick(true,false,new Point(-5,10));
  Assert(!menuOpen&&!quick.IsVisible&&!quickTimer.IsEnabled,"outside click");
  ShowQuick();CheckQuick(false,true,new Point(40,70));
  Assert(!menuOpen&&!quick.IsVisible,"escape");
  ShowQuick();
  quickSettings.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!menuOpen&&!quick.IsVisible&&w.IsVisible,"menu settings");
  w.Close();Assert(!exiting&&!w.IsVisible,"system close hides to tray");
  if(Environment.GetCommandLineArgs().Contains("--test-mini-exit")){
   cfg.RightAction=MiniAction.Exit;panel.Update();panel.Reveal();
   ((Button)panel.win.FindName("rightMini")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(exiting&&!panel.win.IsVisible,"float exit");
  }else{
   ShowQuick();
   quickExit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(exiting,"tray exit");
  }
  foreach(string f in new[]{profile,profile+".SesArti.bak",prefs,Path.Combine(dir,"config.txt")})File.Delete(f);
  foreach(string f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);File.WriteAllText("result.txt","OK");
 }
}













