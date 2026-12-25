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
 static void CheckPathCenter(Button button){
  if(button.Visibility!=Visibility.Visible)return;
  var icon=(System.Windows.Shapes.Path)button.Content;
  var rect=icon.RenderedGeometry.Bounds;
  var center=icon.TranslatePoint(new Point(rect.X+rect.Width/2,rect.Y+rect.Height/2),button);
  Assert(Math.Abs(center.X-button.ActualWidth/2)<.02&&Math.Abs(center.Y-button.ActualHeight/2)<.02,"aligned icon "+button.Name+" "+button.Tag+" "+center);
 }
 static void CheckIconCenters(Style style){
  var icons=new System.Windows.Controls.Primitives.UniformGrid{Columns=6,Rows=2,Width=228,Height=76,UseLayoutRounding=true,Background=BrushOf("bg")};
  foreach(MiniAction action in Enum.GetValues(typeof(MiniAction))){
   var button=new Button{Style=style,Content=ActionGlyph(action,true),Tag=action,Margin=new Thickness(6),
    Background=BrushOf(action==MiniAction.Exit?"miniExit":"miniFill"),Foreground=BrushOf("ink")};
   icons.Children.Add(button);
  }
  icons.Measure(new Size(228,76));icons.Arrange(new Rect(0,0,228,76));icons.UpdateLayout();
  foreach(Button button in icons.Children)CheckPathCenter(button);
  CheckRenderScales(icons);
  var bmp=new RenderTargetBitmap(456,152,192,192,PixelFormats.Pbgra32);bmp.Render(icons);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create("miniIcons.png"))png.Save(file);
  var label=Glyph("");
  foreach(char code in "\uE7E8\uE767\uE720\uE713\uE711\uE710\uE738\uE921\uE8BB\uE72B\uECAA\uE7F5\uE74F\uE81C\uEC54\uE76C\uE70D\uE70E\uE73E\uE768\uE769\uE71A\uE7BA"){
   label.Text=code.ToString();
   foreach(int size in new[]{11,12,13,14,15,16,17,18,21}){
    label.FontSize=size;
    label.Measure(new Size(36,36));label.Arrange(new Rect(0,0,36,36));label.UpdateLayout();
    var ink=VisualTreeHelper.GetDrawing(label).Bounds;
    var origin=VisualTreeHelper.GetOffset(label)+(Vector)label.RenderTransform.Transform(new Point());
    Assert(Math.Abs(origin.X+ink.X+ink.Width/2-18)<.05&&Math.Abs(origin.Y+ink.Y+ink.Height/2-18)<.05,"centered symbol "+((int)code).ToString("X")+" at "+size);
   }
  }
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
  Assert(buttons.Length==6&&buttons.All(b=>b.ActualWidth==FloatChoiceWidth&&b.ActualHeight==FloatChoiceHeight),"floating choices fit");
  Btn("shortcutsTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Shot(fileName+"Keys");
  Assert(editor.ScrollableHeight>100&&Txt("keyStatus").IsVisible,"keyboard settings scroll in both languages");
  Assert(!UI<Border>("floatMenu").IsVisible&&!UI<Border>("floatPreview").IsVisible&&w.FindName("mouseMode")==null,"shortcuts show keyboard groups only");
  Btn("floatTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  var preview=UI<Border>("floatPreview");
  var menu=UI<Border>("floatMenu");
  var face=preview.Child;
  Assert(preview.IsVisible&&menu.IsVisible&&!miniButtons&&face!=null&&preview.TranslatePoint(new Point(0,preview.ActualHeight),menu).Y<=0,"floating subtabs below shared preview");
  var leftPreview=(Button)LogicalTreeHelper.FindLogicalNode(face,"leftMini");
  var rightPreview=(Button)LogicalTreeHelper.FindLogicalNode(face,"rightMini");
  CheckPathCenter(leftPreview);CheckPathCenter(rightPreview);
  Assert(leftPreview.IsHitTestVisible&&rightPreview.IsHitTestVisible&&!((Button)LogicalTreeHelper.FindLogicalNode(face,"more")).IsHitTestVisible,"only mini controls interactive in preview");
  var oldLeft=cfg.LeftAction;var oldRight=cfg.RightAction;var priorPlan=plan;
  leftPreview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(miniButtons&&miniChoice!=null&&miniChoice.IsOpen&&miniChoice.PlacementTarget==leftChoice,"left preview opens left single click picker from general");
  miniChoice.IsOpen=false;
  rightPreview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(miniChoice!=null&&miniChoice.IsOpen&&miniChoice.PlacementTarget==rightChoice,"right preview opens right single click picker from buttons");
  miniChoice.IsOpen=false;
  Assert(cfg.LeftAction==oldLeft&&cfg.RightAction==oldRight&&plan==priorPlan,"opening preview leaves actions unchanged");
  Action<Button,MiniAction> choosePreview=(mini,action)=>{
   mini.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   var content=((Border)miniChoice.Child).Child;
   var options=(StackPanel)(content is ScrollViewer?((ScrollViewer)content).Content:content);
   ((Button)options.Children[(int)action]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   w.UpdateLayout();
  };
  choosePreview(leftPreview,MiniAction.RecordOutput);
  Assert(cfg.LeftAction==MiniAction.RecordOutput&&cfg.RightAction==oldRight&&leftPreview.ToolTip.ToString().Contains(ActionLabel(MiniAction.RecordOutput)),"left selection updates only left preview");
  choosePreview(rightPreview,MiniAction.RecordMic);
  Assert(cfg.LeftAction==MiniAction.RecordOutput&&cfg.RightAction==MiniAction.RecordMic&&plan==priorPlan,"selecting a record action does not start recording");
  choosePreview(leftPreview,oldLeft);choosePreview(rightPreview,oldRight);
  Assert(cfg.LeftAction==oldLeft&&cfg.RightAction==oldRight&&plan==priorPlan,"record preview opens assignments without invoking recorder");
  Btn("floatButtonsMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Shot(fileName+"Mouse");
  Assert(floatingTab&&miniButtons&&face==preview.Child&&!UI<Border>("shortcutMenu").IsVisible&&editor.ScrollableHeight<1,"buttons below floating preview");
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
  var limits=volumeLimits;
  Assert(limits.Select(DisplayVolume).SequenceEqual(new[]{100,125,150,175,200,250,300,350,400,450,500}),"round visible device and general caps");
  Assert(limits.All(n=>Percent(Gain(n))==n),"limit gain round trip");
  var capPopup=ChoicePopup(buttons[0],P(1000),limits,P,v=>{},false,false);
  var capFace=(Border)capPopup.Child;
  capFace.Measure(new Size(360,520));capFace.Arrange(new Rect(capFace.DesiredSize));capFace.UpdateLayout();
  var capList=(ScrollViewer)capFace.Child;
  Assert(capList.ScrollableHeight>0&&capList.ScrollableWidth==0&&capList.ActualHeight<=239,"compact volume limit list");
  capList.ScrollToBottom();capFace.UpdateLayout();
  var last=(Button)((StackPanel)capList.Content).Children[limits.Length-1];
  Assert(last.TranslatePoint(new Point(0,last.ActualHeight),capList).Y<=capList.ActualHeight+1&&last.ActualWidth>=FloatChoiceWidth,"last limit fits");
  if(!cfg.English){
   var menuImage=new RenderTargetBitmap((int)capFace.ActualWidth,(int)capFace.ActualHeight,96,96,PixelFormats.Pbgra32);
   menuImage.Render(capFace);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(menuImage));
   using(var file=File.Create("volumeLimits.png"))encoder.Save(file);
  }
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
  Btn("floatGeneralMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(!miniButtons&&floatingTab&&preview.Child==face&&rows.Children.Count==6&&editor.ScrollableHeight<1,"return to general float settings");
 }
 sealed class ReleaseResponse:HttpMessageHandler {
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
   Assert(request.Method==HttpMethod.Get&&request.Headers.UserAgent.ToString().StartsWith("SoundBuff/"),"request headers");
   Assert(request.RequestUri.AbsoluteUri=="https://api.github.com/repos/AygnAyx/SoundBuff-Releases/releases/latest","latest release URL");
   return Task.FromResult(new HttpResponseMessage{Content=new StringContent("{\"tag_name\":\"v99.0.0\",\"url\":\"https://example.org\"}")});
  }
 }
 static void CheckAppOptions(){
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"app options fit");
  Func<string,string[]> captions=id=>UI<StackPanel>(id).Children.OfType<Grid>().Select(row=>row.Children.OfType<TextBlock>().First().Text).ToArray();
  Assert(Txt("controlTitle").Text=="Ses düzeyi"&&UI<Border>("controlCard").IsVisible&&w.FindName("volumeTab")==null&&
   captions("controls").SequenceEqual(new[]{"Yüksek ses uyarısı","Windows sesiyle eşitle","Genel üst sınır","Ses adımı"}),"volume grouped under application");
  Assert(captions("rows").SequenceEqual(new[]{"Windows ile başlat","Ayar yedeği","Öncelikli çıkış","Dil","Açık tema"})&&UI<StackPanel>("rows").Children.Count==5,"no status row or duplicate toggles");
  TestConnections();
  Btn("recordingTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("recordingSettings");
  Assert(section==Section.Recording&&Btn("recordingTab").Content.ToString()=="Kayıt"&&
   UI<Border>("controlCard").IsVisible&&!UI<Border>("updatesPanel").IsVisible&&
   UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"recording page fits");
  Assert(captions("rows").SequenceEqual(new[]{"Kayıt klasörü","Kayıt bitince sorma","Kayıt türü","Kayıt boyutu sınırı","Kayıt süresi sınırı"}),"all recording settings");
  var fields=UI<StackPanel>("rows").Children.OfType<Grid>().SelectMany(r=>r.Children.OfType<ContentControl>())
   .Select(c=>c.Content).OfType<StackPanel>().SelectMany(g=>g.Children.OfType<Border>()).Select(b=>b.Child)
   .OfType<DockPanel>().SelectMany(d=>d.Children.OfType<TextBox>()).ToArray();
  Assert(fields.Length==2,"two numeric recording limits");
  Action<TextBox,string> enterLimit=(b,text)=>{
   b.Focus();b.Text=text;Btn("recordingTab").Focus();
  };
  Assert(cfg.RecordingGB&&fields[0].Text=="1"&&SizeLabel(SizeSetting())=="1 GB","default size is 1 GB");
  var sizePanel=(StackPanel)((Border)((DockPanel)fields[0].Parent).Parent).Parent;
  Assert(!sizePanel.Children.OfType<TextBlock>().Any(),"no size range beside the field");
  var sizeUnits=((DockPanel)fields[0].Parent).Children.OfType<StackPanel>().Single();
  ((Button)sizeUnits.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(fields[0].Text=="1024","switch 1 GB to MB");
  enterLimit(fields[0],"743");enterLimit(fields[1],"37");
  ReadSettings();Assert(SizeSetting()==743&&DurationMinutes()==37,"custom limits saved");
  enterLimit(fields[0],"31");enterLimit(fields[1],"361");
  Assert(SizeSetting()==743&&DurationMinutes()==37&&fields[0].Text=="743"&&fields[1].Text=="37","reject invalid recording limits");
  Action<int,int> switchUnit=(index,unit)=>{
   var modes=((DockPanel)fields[index].Parent).Children.OfType<StackPanel>().Single();
   ((Button)modes.Children[unit]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  };
  switchUnit(0,1);switchUnit(1,1);
  Assert(ParseLimit(fields[0].Text,false)==743&&ParseLimit(fields[1].Text,true)==37,"units keep arbitrary limits");
  for(int n=32;n<=4095;n++)Assert(ParseLimit(LimitNumber(n,false),false)==n,"MB to GB roundtrip");
  for(int n=0;n<=360;n++)Assert(ParseLimit(LimitNumber(n,true),true)==n,"min to hour roundtrip");
  enterLimit(fields[0],"1,5");enterLimit(fields[1],"1.25");
  ReadSettings();Assert(cfg.RecordingGB&&cfg.RecordingHours&&SizeSetting()==1536&&DurationMinutes()==75,"fractional limits persist");
  Assert(ParseLimit("4",false)<0&&ParseLimit("6,1",true)<0&&ParseLimit("0",true)==0,"unit ranges");
  ClearRecordingNotice();Shot("recordingUnits");
  switchUnit(0,0);switchUnit(1,0);
  Assert(fields[0].Text=="1536"&&fields[1].Text=="75","convert to small units");
  enterLimit(fields[0],"1024");enterLimit(fields[1],"0");switchUnit(0,1);ClearRecordingNotice();
  FolderPicker.Select(IntPtr.Zero,dir,"SoundBuff","OK",true);
  Assert(RecordMode==0&&cfg.ShowRecordIndicator&&!IndicatorVisible&&DurationMinutes()==0,"recording defaults");
  cfg.IndicatorMode=1;cfg.CardOpacity=70;cfg.RecordingMinutes=15;cfg.IndicatorOnlyLive=false;
  Persist();ReadSettings();Rows();Shot("recordingCardSettings");
  Assert(DurationMinutes()==15&&RecordMode==1&&IndicatorOpacity==70&&IndicatorVisible&&
   UI<ScrollViewer>("settingsBody").ScrollableHeight<1&&captions("controls").Length==5&&cfg.IndicatorAutoIcon,"persisted panel settings fit");
  cfg.IndicatorMode=2;cfg.IconOpacity=40;cfg.IndicatorOnlyLive=true;Rows();Shot("recordingIconSettings");
  Assert(!IndicatorVisible&&IndicatorOpacity==40&&cfg.CardOpacity==70,"independent opacities and recording only");
  cfg.ShowRecordIndicator=false;Rows();Assert(captions("controls").Length==1,"hidden overlay options");
  cfg.ShowRecordIndicator=true;cfg.IndicatorMode=0;cfg.RecordingMinutes=0;cfg.IconOpacity=85;cfg.CardOpacity=90;Rows();
  Func<CheckBox> autoSave=()=>UI<StackPanel>("rows").Children.OfType<Grid>().SelectMany(row=>row.Children.OfType<CheckBox>()).Single();
  bool previous=cfg.RecordingAuto;
  autoSave().IsChecked=!previous;autoSave().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  ReadSettings();Assert(cfg.RecordingAuto!=previous&&section==Section.Recording,"recording options persist");
  autoSave().IsChecked=previous;autoSave().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Btn("appTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("volumeOptions");
  Assert(UI<StackPanel>("controls").ActualHeight>=160,"volume controls laid out");
  Assert(UI<Border>("updatesPanel").IsVisible&&startWithWindows.IsVisible,"application controls");
  Assert(StartupLink.StartsWith(dir)&&!StartupState(),"isolated startup");
  startWithWindows.IsChecked=true;
  startWithWindows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(StartupState(),"startup link created");
  startWithWindows.IsChecked=false;
  startWithWindows.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!File.Exists(StartupLink),"startup link removed");
  Assert(Btn("checkUpdates").IsEnabled&&w.FindName("updateAddress")==null&&UI<Border>("updatesPanel").ActualHeight<50,"single update row");
  Assert(releases.Release.AbsoluteUri=="https://github.com/AygnAyx/SoundBuff-Releases/releases/latest","repository link");
  CheckUpdates(()=>Task.FromResult(appVersion)).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Current&&Btn("checkUpdates").IsEnabled,"same version current");Shot("updatesCurrent");
  CheckUpdates(()=>Task.FromResult(new Version(1,0,0,0))).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Current,"no downgrade");
  CheckUpdates(delegate{throw new ReleaseRateLimit();}).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Busy&&Btn("checkUpdates").IsEnabled,"rate limited");Shot("updatesBusy");
  CheckUpdates(delegate{throw new HttpRequestException();}).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Offline&&Btn("checkUpdates").IsEnabled,"retry after network failure");
  CheckUpdates(()=>Task.FromResult(ParseRelease(releases,"v1.2.0-beta"))).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Invalid,"exclude preview tags");
  foreach(var invalid in new[]{@"{""tag_name"":""v9.9.9"",""draft"":true}",@"{""tag_name"":""v9.9.9"",""prerelease"":true}"}){
   CheckUpdates(()=>Task.FromResult(ParseRelease(releases,invalid))).GetAwaiter().GetResult();
   Assert(updateStatus==UpdateStatus.Invalid,"exclude drafts and preview releases");
  }
  CheckUpdates(()=>Task.FromResult(new Version(appVersion.Major,appVersion.Minor+1,0,0))).GetAwaiter().GetResult();
  Assert(updateStatus==UpdateStatus.Available&&Btn("checkUpdates").IsEnabled,"new release available");Shot("updatesAvailable");
  updateStatus=UpdateStatus.Ready;latestVersion=null;DrawUpdates();
  Assert(UpdateFeed("file:///C:/Temp/x")==null&&UpdateFeed("https://user:secret@example.com/")==null,"reject local files and credentials");
  var feed=releases;
  using(var client=new HttpClient(new ReleaseResponse()))Assert(FetchRelease(feed,client).GetAwaiter().GetResult()>appVersion,"version parser");
  CheckOutputPriority();CheckKeys();
  Btn("meterTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("meterOptions");
  CheckChoiceGaps("controls",3);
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
  var editor=UI<ScrollViewer>("settingsBody");
  Assert(shortcutsTab&&!foregroundKeys&&editor.ScrollableHeight>100,"keyboard settings scroll");
  var top=Btn("keyboardMode").TranslatePoint(new Point(),w);
  editor.ScrollToBottom();Shot("keysBottom");
  Assert(editor.VerticalOffset>100&&Btn("keyboardMode").TranslatePoint(new Point(),w)==top,"shortcut tabs remain accessible");
  editor.ScrollToTop();w.UpdateLayout();
  var rows=UI<StackPanel>("rows");
  Func<string,Button> assign=name=>rows.Children.OfType<Grid>().ElementAt(Array.IndexOf(foregroundKeys?appCommands:commands,name)).Children.OfType<Button>().First();
  Assert(rows.Children.OfType<Grid>().Count()==commands.Length&&cfg.Hotkeys.Count==0,"unassigned shortcuts by default");
  assign("mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(0,65);
  Assert(cfg.Hotkeys.Count==0&&capturing=="mute","reject plain letter");
  CaptureKey(2,123);Assert(cfg.Hotkeys.Count==0,"reject F12");
  CaptureKey(6,77);Assert(cfg.Hotkeys.Count==1&&registered.Count==1,"assign output mute");
  assign("microphone").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,77);
  Assert(capturing=="microphone"&&cfg.Hotkeys.Count==1,"duplicate shortcut not accepted");
  CaptureKey(6,68);
  assign("power").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(3,80);
  assign("guard").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,71);
  ReadSettings();Rows();Shot("keysAssigned");
  Assert(cfg.Hotkeys.Count==4&&cfg.Hotkeys[0].VirtualKey==77,"keyboard assignments persist");
  assign("microphone").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,78);
  Assert(registered.Count==4&&!registered.Values.Any(x=>x.VirtualKey==68),"replace previously registered key");
  assign("mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CancelCapture();
  Assert(capturing==null&&cfg.Hotkeys.Count==4,"cancel keeps binding");
  bool handled=false;
  var muteId=registered.Single(pair=>pair.Value.Action=="mute").Key;
  assign("power").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  KeyMessage(IntPtr.Zero,0x0312,new IntPtr(muteId),IntPtr.Zero,ref handled);
  Assert(handled&&capturing=="power"&&cfg.Hotkeys.Count==4,"registered chord during assignment is a conflict, not a command");
  CancelCapture();
  RunShortcut("microphone");Assert(simulatedMic,"microphone muted in simulation");
  RunShortcut("microphone");Assert(!simulatedMic,"microphone restored in simulation");
  assign("recordOutput").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,82);
  assign("recordMic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,73);
  assign("toggleRecordOverlay").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,74);
  assign("toggleVolumeOverlay").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,75);
  ReadSettings();Rows();Shot("recordKeys");
  Assert(cfg.Hotkeys.Any(h=>h.Action=="toggleRecordOverlay"&&h.VirtualKey==74)&&cfg.Hotkeys.Any(h=>h.Action=="toggleVolumeOverlay"&&h.VirtualKey==75),"overlay hotkeys persisted");
  RunShortcut("toggleVolumeOverlay");Assert(!FloatAllowed&&cfg.HideFloating==FloatRule.Always,"disable floating controls");
  RunShortcut("toggleVolumeOverlay");ReadSettings();Assert(FloatAllowed&&cfg.HideFloating==FloatRule.WhenPaused,"restore floating controls");
  Assert(cfg.Hotkeys.Any(h=>h.Action=="recordOutput"&&h.VirtualKey==82)&&cfg.Hotkeys.Any(h=>h.Action=="recordMic"&&h.VirtualKey==73),"record assignments persisted");
  RunShortcut("recordOutput");Assert(take==null&&plan.Output,"hotkey prepares output only");
  RunShortcut("toggleRecordOverlay");Assert(!cfg.ShowRecordIndicator&&plan.Hidden,"hide recording setup");
  RunShortcut("toggleRecordOverlay");Assert(cfg.ShowRecordIndicator&&!plan.Hidden&&plan.Output,"restore selection");
  ConfirmRecording();Assert(take!=null&&!take.Mic,"confirm output after hotkey");
  RunShortcut("toggleRecordOverlay");ReadSettings();
  Assert(!cfg.ShowRecordIndicator&&!take.Stopping&&!take.Paused,"hiding overlay leaves recording running");
  RunShortcut("toggleRecordOverlay");Assert(cfg.ShowRecordIndicator&&!take.Stopping,"restore recording overlay");
  RunShortcut("recordMic");Assert(!take.Mic&&!take.Stopping,"other source does not switch or stop");
  ClearRecordingNotice();
  RunShortcut("recordOutput");Assert(take.Stopping,"output hotkey stops");
  take=null;RefreshRecordingControls();
  foreach(string action in commands)if(cfg.Hotkeys.Any(x=>x.Action==action))AssignKey(action,null);
  Assert(registered.Count==0&&cfg.Hotkeys.Count==0,"remove and unregister");
  micState=new MicState{Path=CapturePrefix+"hold",Level=65};
  cfg.HoldMode=0;cfg.Hotkeys.Add(new Shortcut{Action="holdMic",Modifiers=2,VirtualKey=113});
  Persist();ReadSettings();Rows();
  Assert(cfg.HoldMode==1&&!cfg.Hotkeys.Any(x=>x.Action=="holdMic")&&!TalkArmed,"legacy disabled hold remains unbound");
  assign("holdMic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(2,113);
  Assert(TalkArmed&&micState.Muted,"push to talk starts muted");
  RunShortcut("holdMic");Assert(!micState.Muted,"talk key opens");
  ReleaseHold();Assert(micState.Muted,"talk release mutes");
  AssignKey("holdMic",null);Assert(!TalkArmed&&HoldBinding==null&&!cfg.Hotkeys.Any(x=>x.Action=="holdMic"),"removing hold frees system key");
  assign("holdMic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(2,113);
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
  Assert(foregroundKeys&&rows.Children.OfType<Grid>().Count()==5&&editor.VerticalOffset==0&&editor.ScrollableHeight<1,"foreground key group");
  assign("appMic").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(6,77);
  ReadSettings();Assert(cfg.Hotkeys.Single().Action=="appMic","foreground shortcut persists");
  AssignKey("appMic",null);
  assign("appRecord").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));CaptureKey(3,82);
  ReadSettings();Assert(cfg.Hotkeys.Single().Action=="appRecord","app record key persists");
  var targets=RecordingTestApps();
  RunShortcut("appRecord");Assert(plan==null&&take==null,"missing app never falls back to desktop capture");
  RunShortcut("appRecord",app:targets[0]);
  Assert(take==null&&plan.Apps&&plan.Selected.SetEquals(new[]{"audio"})&&!plan.Output&&!plan.Input,"app key prepares just foreground app");
  ConfirmRecording();
  Assert(take!=null&&take.AppOnly&&take.Sources.Length==1&&take.Sources[0].Pid==targets[0].Pid,"capture selected foreground pid after confirmation");
  RunShortcut("appRecord",app:targets[1]);Assert(!take.Stopping,"foreign target does not stop recording");
  RunShortcut("appRecord",app:targets[0]);Assert(take.Stopping,"same app key stops confirmed recording");
  take=null;windowApps.Clear();ClearRecordingNotice();RefreshRecordingControls();
  AssignKey("appRecord",null);Assert(cfg.Hotkeys.Count==0&&registered.Count==0,"unassigned app hotkey");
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
  Assert(testOutputRequest=="optical"&&preferredButton.ToolTip.ToString().Contains("bağlı değil")&&preferredButton.ToolTip.ToString().Contains(outputs[0].Name),"offline preference keeps selection and reports active output on hover");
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
 static void CheckChoiceGaps(string name,int count){
  var buttons=UI<StackPanel>(name).Children.OfType<Grid>().SelectMany(row=>row.Children.OfType<Button>()).ToList();
  Assert(buttons.Count==count,"settings choice count "+name);
  for(int i=1;i<buttons.Count;i++)
   Assert(buttons[i].TranslatePoint(new Point(),buttons[i-1]).Y-buttons[i-1].ActualHeight>=8,"settings choice spacing "+name);
 }
 static void CheckMicOptions(){
  var noise=UI<CheckBox>("micNoiseOn");
  var shortcut=Btn("openNoise");
  var strip=(Grid)noise.Parent;
  var origin=noise.TranslatePoint(new Point(),strip);
  Assert(shortcut.ActualWidth+9<=origin.X,"noise switch outside settings hit area");
  foreach(var point in new[]{new Point(-5,12),new Point(21,-6),new Point(21,30),new Point(48,12)}){
   var hit=strip.InputHitTest(noise.TranslatePoint(point,strip)) as DependencyObject;
   Assert(hit==null||hit!=shortcut&&!shortcut.IsAncestorOf(hit),"click around noise switch must not navigate");
  }
  Assert(noise.IsAncestorOf((DependencyObject)strip.InputHitTest(noise.TranslatePoint(new Point(21,12),strip))),"noise switch still clickable");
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
  foreach(int i in new[]{2,4,5}){
   var box=((Grid)rows.Children[i]).Children.OfType<CheckBox>().Single();
   box.IsChecked=true;box.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  var eq=(System.Windows.Controls.Primitives.UniformGrid)rows.Children[3];
  int[] bands={-3,-1,1,2,3,1,0};
  for(int i=0;i<7;i++)((StackPanel)eq.Children[i]).Children.OfType<Slider>().Single().Value=bands[i];
  cfg.MicFx=1;SaveMix();ReadSettings();Rows();Shot("micExtras");
  Assert(micTools&&cfg.MicChime&&cfg.MicLock&&cfg.MicEq&&Effects().Effect==1&&Effects().Bands.SequenceEqual(bands),"mic tools persist");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"mic extras fit");
  cfg.Light=cfg.English=true;Theme();Labels();Rows();w.UpdateLayout();Shot("micExtrasEn");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<1,"English mic extras fit");
  cfg.Light=cfg.English=false;Theme();Labels();
  ((Grid)rows.Children[2]).Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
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
  for(int effect=1;effect<=8;effect++)using(var engine=new VoiceProcessor()){
   var audio=Enumerable.Repeat((short)4000,19200).ToArray();
   engine.Apply(audio,audio.Length,new VoiceOptions{Effect=effect});
   Assert(audio.Any(v=>v!=4000)&&audio.Any(v=>v!=0),"mic effect "+effect);
   if(effect==3)Assert(audio[0]!=audio[18000],"delayed reflection");
   var dry=Enumerable.Repeat((short)4000,960).ToArray();
   engine.Apply(dry,dry.Length,new VoiceOptions{Effect=effect,EffectMix=0});
   Assert(dry.All(v=>v==4000),"zero intensity "+effect);
  }
 }
 static void IndicatorShot(string path){
  var overlay=recordIndicator.win;var root=(FrameworkElement)overlay.Content;
  root.Measure(new Size(overlay.Width,overlay.Height));root.Arrange(new Rect(0,0,overlay.Width,overlay.Height));root.UpdateLayout();
  Assert(root.DesiredSize.Height<=overlay.Height&&root.DesiredSize.Width<=overlay.Width,"indicator fits");
  var bmp=new RenderTargetBitmap((int)overlay.Width,(int)overlay.Height,96,96,PixelFormats.Pbgra32);
  bmp.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create(path+".png"))png.Save(file);
 }
 static void CheckIndicator(){
  recordIndicator=new RecordingIndicator();
  try{
   var overlayHandle=new System.Windows.Interop.WindowInteropHelper(recordIndicator.win).EnsureHandle();
   UpdateIndicator();IndicatorShot("recordDot");
   Assert((GetWindowStyle(overlayHandle,ExStyle).ToInt64()&0x20)!=0,"click through dot");
   cfg.IndicatorMode=1;UpdateIndicator();
   Assert(recordIndicator.win.Width==206&&recordIndicator.win.Opacity==1,"auto card begins at full opacity");
   var start=DateTime.UtcNow;
   recordIndicator.CheckPointer(false,false,start);
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(3000));
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(3160));
   Assert(recordIndicator.win.Width<206&&recordIndicator.win.Width>40,"narrowing live card");
   recordIndicator.CheckPointer(true,false,start.AddMilliseconds(3400));
   Assert(recordIndicator.win.Width==206&&recordIndicator.win.Opacity==1,"return cancels transition");
   recordIndicator.CheckPointer(false,true,start.AddSeconds(4));
   recordIndicator.CheckPointer(false,false,start.AddSeconds(5));
   Assert(recordIndicator.win.Width==40&&recordIndicator.win.Opacity==.9,"auto icon after card");
   recordIndicator.Hover(true);UpdateIndicator();
   Assert(recordIndicator.win.Width==206&&recordIndicator.win.Opacity==1&&!recordIndicator.expanded,"hover opens compact live card");
   recordIndicator.Hover(false);
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(5100));
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(5250));
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(5410));
   Assert(recordIndicator.win.Width>40&&recordIndicator.win.Width<206&&recordIndicator.win.Opacity==1,"shrink while opaque");
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(5690));
   Assert(recordIndicator.win.Width==40&&recordIndicator.win.Opacity<1&&recordIndicator.win.Opacity>.9,"fade only at icon size");
   recordIndicator.CheckPointer(false,false,start.AddMilliseconds(5850));
   Assert(recordIndicator.win.Opacity==.9,"restore opacity on leave");
   recordIndicator.Hover(true);
   recordIndicator.Expand(true);
   var fadeTime=DateTime.UtcNow;
   recordIndicator.CheckPointer(false,true,fadeTime);
   recordIndicator.CheckPointer(false,false,fadeTime.AddMilliseconds(110));UpdateIndicator();
   Assert(recordIndicator.expanded&&recordIndicator.win.Opacity==1&&recordIndicator.win.Width>40,"collapse before fade");
   var right=recordIndicator.win.Left+recordIndicator.win.Width;
   recordIndicator.CheckPointer(false,false,fadeTime.AddMilliseconds(400));UpdateIndicator();
   Assert(recordIndicator.win.Width==40&&recordIndicator.win.Opacity<1&&Math.Abs(recordIndicator.win.Left+recordIndicator.win.Width-right)<1,"anchored details shrink");
   recordIndicator.CheckPointer(false,false,fadeTime.AddMilliseconds(570));
   Assert(!recordIndicator.expanded&&recordIndicator.win.Width==40&&take!=null&&!take.Stopping,"collapse live card to icon");
   cfg.CardOpacity=0;UpdateIndicator();Assert(recordIndicator.win.Opacity==0,"zero opacity");
   recordIndicator.Hover(true);Assert(recordIndicator.win.Opacity==1&&recordIndicator.win.Width==206,"reveal hidden icon as card");
   recordIndicator.Hover(false);recordIndicator.CheckPointer(false,true,fadeTime.AddSeconds(1));
   recordIndicator.CheckPointer(false,false,fadeTime.AddSeconds(2));Assert(recordIndicator.win.Opacity==0,"hide after hover");
   cfg.CardOpacity=90;cfg.IndicatorAutoIcon=false;UpdateIndicator();IndicatorShot("recordCard");
   Assert(recordIndicator.win.Opacity==.9&&take.Caption.Length>0,"card opacity and source");
   Assert((GetWindowStyle(overlayHandle,ExStyle).ToInt64()&0x20)==0,"interactive recording card");
   recordIndicator.Expand(true);IndicatorShot("recordDetails");
   var now=DateTime.UtcNow;
   recordIndicator.CheckPointer(false,true,now);
   Assert(!recordIndicator.expanded&&take!=null&&!take.Stopping,"outside click collapses live details");
   recordIndicator.Expand(true);
   recordIndicator.primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(take.Paused,"panel pause");
   ShowRecordingProgress(new TimeSpan(0,2,17),137*192000L+44);IndicatorShot("recordPaused");
   recordIndicator.primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!take.Paused,"panel resume");
   cfg.IndicatorMode=2;recordIndicator.Expand(false);IndicatorShot("recordSymbol");
   recordIndicator.Expand(true);Assert(recordIndicator.expanded&&recordIndicator.secondary!=null,"icon details");
   var live=take;take=null;cfg.IndicatorOnlyLive=false;cfg.IndicatorMode=1;
   UpdateIndicator();IndicatorShot("recordIdle");
   cfg.IndicatorAutoIcon=true;cfg.IndicatorMode=2;UpdateIndicator();
   Assert(recordIndicator.win.Width==40,"symbol starts small");recordIndicator.Hover(true);
   Assert(recordIndicator.win.Width==168&&take==null&&plan==null,"hover previews idle card without opening setup");
   recordIndicator.Hover(false);cfg.IndicatorAutoIcon=false;cfg.IndicatorMode=1;UpdateIndicator();
   recordIndicator.Expand(true);IndicatorShot("recordReady");
   Assert(plan!=null&&take==null&&recordIndicator.startRecording==null,"no recording before selection");
   Action<Button> click=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   click(recordIndicator.primary);click(recordIndicator.secondary);
   Assert(plan.Input&&plan.Output&&take==null&&recordIndicator.startRecording.IsEnabled,"combine mic and output before recording");
   IndicatorShot("recordCombined");
   recordIndicator.Choose(0,true);IndicatorShot("recordOutputs");
   recordIndicator.Choose(1,true);IndicatorShot("recordInputs");
   plan.Foreground="music";plan.Heard["audio"]=DateTime.UtcNow.AddSeconds(3);
   click(recordIndicator.chooseApps);
   Assert(PlanApps().Select(x=>x.Key).SequenceEqual(new[]{"music","audio","web"}),"foreground then audible then alphabetic");
   Assert(!recordIndicator.startRecording.IsEnabled,"require specific app before recording");
   click((Button)((StackPanel)recordIndicator.choices.Content).Children[1]);
   IndicatorShot("recordApps");
   recordIndicator.CheckPointer(false,false,now);
   recordIndicator.CheckPointer(false,false,now.AddSeconds(2));
   Assert(recordIndicator.expanded,"allow return to panel");
   recordIndicator.CheckPointer(true,false,now.AddSeconds(2));
   recordIndicator.CheckPointer(false,false,now.AddSeconds(3));
   recordIndicator.CheckPointer(false,false,now.AddSeconds(5));
   Assert(recordIndicator.expanded,"reentry resets timeout");
   recordIndicator.CheckPointer(false,false,now.AddSeconds(6));
   Assert(!recordIndicator.expanded&&plan.Folded&&!ChoosingApps&&take==null,"auto fold suspends list");
   IndicatorShot("recordFolded");ConfirmRecording();Assert(take==null,"folded plan cannot start");
   cfg.IndicatorAutoIcon=true;UpdateIndicator();IndicatorShot("recordSetupIcon");
   Assert(recordIndicator.win.Width==40&&!recordIndicator.expanded,"selected sources fold to icon");
   recordIndicator.Hover(true);
   Assert(recordIndicator.win.Opacity==1&&!recordIndicator.expanded&&recordIndicator.win.Width==168&&plan.Folded,"preview folded selection");
   IndicatorShot("recordSetupPreview");
   recordIndicator.Hover(false);
   cfg.IndicatorAutoIcon=false;UpdateIndicator();
   recordIndicator.Expand(true);
   Assert(plan.Input&&plan.Output&&plan.Selected.Contains("audio")&&ChoosingApps,"restore all choices");
   recordIndicator.CheckPointer(false,true,now.AddSeconds(7));
   Assert(plan.Folded,"outside click folds setup");recordIndicator.Expand(true);
   Assert(take==null&&plan.Selected.Contains("audio"),"choosing an app must not record");
   click(recordIndicator.startRecording);
   Assert(take!=null&&take.Sources.Length==2&&take.Sources.Any(x=>x.Mic)&&take.Sources.Any(x=>x.Device==ActiveKey),"mix selected mic and output without duplicate app");
   take=null;UpdateIndicator();
   recordIndicator.Expand(true);click(recordIndicator.chooseApps);
   click((Button)((StackPanel)recordIndicator.choices.Content).Children[0]);
   IndicatorShot("recordAppOnly");
   click(recordIndicator.startRecording);
   Assert(take.AppOnly&&take.Sources.Length==1&&take.Sources[0].Pid!=0,"app-only does not capture default output");
   take=null;UpdateIndicator();
   recordIndicator.Expand(true);click(recordIndicator.primary);CloseRecordingPlan();
   Assert(take==null&&plan==null,"cancel leaves recorder stopped");
   OpenRecordingPlan(0);plan.OutputId="missing";ConfirmRecording();
   Assert(take==null&&plan.Error!=null&&!recordIndicator.startRecording.IsEnabled,"unplugged output");CloseRecordingPlan();
   OpenRecordingPlan(1);micState.Muted=true;ConfirmRecording();micState.Muted=false;
   Assert(take==null&&plan.Error!=null,"mic muted after selection");CloseRecordingPlan();
   OpenRecordingPlan(2);plan.Selected.Add("closed");ConfirmRecording();
   Assert(take==null&&plan.Error!=null&&plan.Selected.Count==0&&plan.List==2,"closed app");CloseRecordingPlan();
   cfg.IndicatorOnlyLive=true;UpdateIndicator();Assert(!recordIndicator.expanded,"idle card hidden");
   take=live;sourceOwner=live;recordApps.Clear();recordInputs.Clear();recordDevices.Clear();recordDevices.Add(ActiveKey);
   recordInputs.Add(micState.Path);RefreshSources(true);UpdateIndicator();recordIndicator.Expand(true);
   cfg.ShowRecordIndicator=false;UpdateIndicator();Assert(!recordIndicator.expanded,"indicator disabled");
  }finally{
   cfg.ShowRecordIndicator=true;cfg.IndicatorAutoIcon=true;cfg.IndicatorMode=0;recordIndicator.Close();recordIndicator=null;
  }
 }
 static void CheckTakeEngine(){
  var timed=new AudioTake(false,"test",null){LimitSeconds=1};
  using(timed.Data=new WaveTake(timed.CaptureBytes)){
   timed.WriteUntil(48100,new short[1920]);
   Assert(timed.Data.Frames==48000&&timed.TimeLimitHit,"duration ends at exact sample");
  }
  timed.MaxBytes=444;
  using(timed.Data=new WaveTake(timed.CaptureBytes)){
   timed.WriteUntil(48100,new short[1920]);
   Assert(timed.Data.Frames==100&&timed.Data.Full&&!timed.TimeLimitHit,"size can finish first");
  }
  using(var wav=new WaveTake(444)){
   wav.Pad(200);wav.Finish();
   Assert(wav.Full&&wav.FileBytes==444&&wav.Frames==100,"exact file cap");
  }
  var mix=new CaptureBus();
  mix.Submit(0,new short[]{30000,-30000,500,-500},4);
  mix.Submit(0,new short[]{4000,-4000,500,-500},4);
  var block=new short[6];mix.Read(block,3);
  Assert(block.SequenceEqual(new short[]{32767,-32768,1000,-1000,0,0}),"saturating stereo mix and gap");
  var mixed=new AudioTake(false,"test",null);
  using(mixed.Data=new WaveTake()){
   mixed.Submit(0,new short[]{2000,-100},2,false);
   mixed.Submit(0,new short[]{500,700},2,true);
   mixed.WriteUntil(1,new short[2]);mixed.Data.Finish();
   var target=Path.GetFullPath("combined.wav");
   mixed.Data.Save(target,true);
   var wave=File.ReadAllBytes(target);
   Assert(BitConverter.ToInt16(wave,44)==2500&&BitConverter.ToInt16(wave,46)==600,"WAV includes both microphone and output signal");
  }
  var rec=new AudioTake(true,"test",new VoiceOptions());
  using(rec.Data=new WaveTake()){
   var packet=new short[1920];
   rec.WriteUntil(15*48000,packet);
   Assert(rec.MicQuiet&&rec.Quiet,"silence detection");
   rec.Submit(rec.Data.Frames,new short[]{500,-1000},2,true);
   rec.WriteUntil(rec.Data.Frames+2,packet);
   Assert(!rec.MicQuiet&&!rec.Quiet,"signal restarts silence interval");
  }
  using(var audio=new WaveTake()){
   var tone=new short[96000];
   for(int i=0;i<48000;i++)tone[2*i]=tone[2*i+1]=(short)(10000*Math.Sin(2*Math.PI*440*i/48000));
   audio.Append(tone,tone.Length);audio.Finish();
   string mp3=Path.GetFullPath("sample-test.mp3");
   audio.Save(mp3,true);
   Assert(new FileInfo(mp3).Length>=24000,"complete one-second MP3 at 192 kbps");
   Assert(UniqueRecordingPath(Path.GetDirectoryName(mp3),Path.GetFileName(mp3))!=mp3,"automatic save keeps prior recording");
   Assert(RecordingDialog(true,true).FilterIndex==2&&RecordingDialog(true,true).FileName.EndsWith(".mp3"),"MP3 preference");
   audio.Save(Path.GetFullPath("sample-test.wav"),true);
  }
 }
 static System.Collections.Generic.List<SoundSession> RecordingTestApps(){
  string programs=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
  return new System.Collections.Generic.List<SoundSession>{
   new SoundSession{Key="audio",Name="VLC media player",Pid=3211,Level=100,Path=Path.Combine(programs,@"VideoLAN\VLC\vlc.exe"),Playing=true,Output=ActiveKey},
   new SoundSession{Key="web",Name="Google Chrome",Pid=3212,Level=100,Path=Path.Combine(programs,@"Google\Chrome\Application\chrome.exe"),Playing=true,Output="second"},
   new SoundSession{Key="music",Name="Music",Pid=3213,Playing=false,Output="second"}};
 }
 static void CheckRecordingIcons(string panelName){
  var card=(Border)UI<Grid>(panelName).Children[1];
  var scroll=(ScrollViewer)((DockPanel)card.Child).Children[1];
  var rows=(StackPanel)scroll.Content;
  Assert(rows.Children.Count==3,"recording application rows");
  foreach(Button b in rows.Children){
   var face=(DockPanel)b.Content;
   var icon=(FrameworkElement)face.Children[0];
   var text=(TextBlock)face.Children[2];
   var app=lastSessions.Single(x=>x.Name==text.Text);
   Assert(icon.ActualWidth==18&&icon.TranslatePoint(new Point(),face).X+18<text.TranslatePoint(new Point(),face).X,
    "icon left of recording application name");
   Assert(DockPanel.GetDock(face.Children[1])==Dock.Right,"keep recording selection marker");
   if(app.Path==null)Assert(icon is Border,"initial when app path unavailable");
   else if(File.Exists(app.Path))Assert(icon is Image&&((Image)icon).Source==recordingIcons[app.Path],"use cached application icon");
  }
 }
 static void CheckRecording(){
  var dialog=RecordingDialog(false);
  Assert(dialog.AddExtension&&dialog.OverwritePrompt&&dialog.FileName.EndsWith(".wav")&&
   RecordingDialog(true).FileName.Contains("Mikrofon"),"Windows save as, source and WAV extension");
  string path=Path.Combine(dir,"Kayıt denemesi.wav");
  var data=new WaveTake();
  using(data){
   var samples=new short[]{-32768,32767,1234,-4321};
   data.Append(samples,4);data.Pad(47998);data.Append(samples,4);data.Finish();
   data.Save(path,false);
   var wave=File.ReadAllBytes(path);
   Assert(data.FileBytes==wave.Length&&RecordingSize(data.FileBytes).EndsWith(" KB")&&
    RecordingSize(1073741824).EndsWith(" GB"),"file size matches WAV including header and silence");
   Assert(wave.Length==192044&&System.Text.Encoding.ASCII.GetString(wave,0,4)=="RIFF"&&
    System.Text.Encoding.ASCII.GetString(wave,8,8)=="WAVEfmt "&&BitConverter.ToUInt32(wave,4)==192036&&
    BitConverter.ToUInt32(wave,24)==48000&&BitConverter.ToUInt16(wave,22)==2&&BitConverter.ToUInt16(wave,34)==16&&
    BitConverter.ToUInt32(wave,40)==192000,"one-second stereo WAV");
   Assert(BitConverter.ToInt16(wave,44)==-32768&&BitConverter.ToInt16(wave,46)==32767&&wave.Skip(52).Take(191984).All(b=>b==0)&&
    BitConverter.ToInt16(wave,192042)==-4321,"sample order and silent gaps");
   bool refused=false;
   try{data.Save(path,false);}catch(IOException){refused=true;}
   Assert(refused&&File.ReadAllBytes(path).SequenceEqual(wave),"unapproved overwrite refused");
   File.WriteAllText(path,"previous file");data.Save(path,true);
   Assert(File.ReadAllBytes(path).SequenceEqual(wave),"retry and confirmed overwrite");
  }
  File.Delete(path);
  Assert(Btn("outputRecord").IsEnabled&&Txt("outputRecordLabel").Text=="Kayıt","general record button");
  bool wasMuted=Master.Muted;Master.Muted=true;ToggleRecording(false);
  Assert(take==null&&UI<Border>("recordToast").Visibility==Visibility.Visible,"muted recording blocked with warning");
  Master.Muted=wasMuted;ClearRecordingNotice();
  int previousMaster=master;master=0;ToggleRecording(false);
  Assert(take==null&&UI<Border>("recordToast").Visibility==Visibility.Visible,"zero output blocked");
  master=previousMaster;ClearRecordingNotice();
  CheckTakeEngine();
  var oldSessions=lastSessions;
  lastSessions=RecordingTestApps();
  var formerInputs=inputs;var formerState=micState;string savedMic=cfg.MicId;
  var desk=new Endpoint{Id="rec_test",Name="Mikrofon",Driver="USB Audio",Online=true};
  inputs=new System.Collections.Generic.List<Endpoint>{desk};
  micState=new MicState{Path=CapturePrefix+desk.Id,Level=65};
  ToggleRecording(false);
  Assert(take==null&&plan.Output,"choose before output recording");ConfirmRecording();
  Assert(take!=null&&take.Sources.Any(x=>x.Device==ActiveKey)&&UI<Grid>("outputSources").Children.Count==2,"output sources created");
  Preview(Level);ShowRecordingProgress(new TimeSpan(0,2,17),137*192000L+44);Shot("outputRecording");CheckRecordingIcons("outputSources");
  Assert(Btn("outputPause").Visibility==Visibility.Visible&&Btn("statusButton").Visibility==Visibility.Collapsed&&Txt("outputPauseLabel").Text=="Duraklat","pause replaces power");
  Assert(!take.Sources.Any(x=>x.Mic),"general starts without mic");
  string pathIn=micState.Path;
  micState.Muted=true;ToggleRecordingInput(pathIn);
  Assert(!take.Sources.Any(x=>x.Mic)&&UI<Border>("recordToast").Visibility==Visibility.Visible,"block muted optional input");
  micState.Muted=false;
  var left=(Border)UI<Grid>("outputSources").Children[0];
  var group=(DockPanel)((Grid)left.Child).Children[1];
  var list=(StackPanel)((ScrollViewer)group.Children[1]).Content;
  var button=(Button)list.Children[0];Assert((string)button.Tag==pathIn,"input listed below outputs");
  button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!take.Mic&&take.Sources.Count(x=>x.Mic&&x.Device==pathIn&&x.Effects!=null)==1&&take.Sources.Length==2&&cfg.MicId==savedMic&&take.Caption.Contains("USB Audio"),"optional mic in same recording");
  Assert(Txt("recordClock").Text.StartsWith("Çıkış + Mikrofon")&&!Btn("recordStop").IsAncestorOf(Txt("recordClock")),"dual source clock and separate stop");
  Shot("outputWithMic");
  var originalSources=take.Sources;
  take.Sources=new[]{new TakeSource{Mic=true},new TakeSource{Pid=9}};
  ShowRecordingProgress(new TimeSpan(1,2,3),3723*192000L+44);w.UpdateLayout();
  var header=UI<Border>("recordHeader");
  Assert(Txt("recordClock").Text.StartsWith("Mikrofon + Uygulama")&&header.TranslatePoint(new Point(header.ActualWidth,0),Btn("settings")).X<0,"combined sources fit beside settings");
  take.Sources=originalSources;ShowRecordingProgress(new TimeSpan(0,2,17),137*192000L+44);
  CheckIndicator();
  inputs.Add(new Endpoint{Id="rec_headset",Name="Kulaklık",Driver="Logitech",Online=true});
  inputs.Add(new Endpoint{Id="rec_cam",Name="Kamera",Driver="USB",Online=true});
  RefreshSources(true);Shot("outputMoreMics");
  left=(Border)UI<Grid>("outputSources").Children[0];
  group=(DockPanel)((Grid)left.Child).Children[1];
  Assert(((ScrollViewer)group.Children[1]).ScrollableHeight>0,"more recording inputs scroll");
  Assert(take.Sources.Count(s=>s.Mic)==1,"newly connected mics remain off");
  inputs.RemoveRange(1,2);
  take.Errors.Enqueue(take.Sources.Single(x=>x.Mic));PollRecording();
  Assert(take.Sources.Length==1&&!take.Stopping&&recordInputs.Count==0&&!Txt("recordClock").Text.Contains("Mikrofon"),"failed mic leaves output live");
  ToggleRecordingInput(pathIn);
  micState.Muted=true;RefreshSources(true);Assert(take.Sources.Single(x=>x.Mic).Muted,"optional mute");
  micState.Muted=false;ToggleRecordingInput(pathIn);Assert(!take.Sources.Any(x=>x.Mic),"remove optional input");
  ToggleRecordingInput(pathIn);inputs.Clear();RefreshSources(true);
  Assert(!take.Stopping&&take.Sources.Length==1&&!take.Sources[0].Mic&&UI<Border>("recordToast").Visibility==Visibility.Visible,"unplugged mic keeps output running");
  ClearRecordingNotice();
  inputs=formerInputs;micState=formerState;
  ShowRecordingProgress(new TimeSpan(0,2,17),137*192000L+44);
  Assert(Txt("outputSize").Text.Contains("25,1 MB")&&Txt("hint").Visibility==Visibility.Hidden,"output WAV size");
  Assert(Txt("outputElapsed").Visibility==Visibility.Visible&&Txt("outputElapsed").Text=="02:17"&&
   Txt("recordClock").Text.EndsWith("02:17")&&Txt("value").Visibility==Visibility.Hidden&&
   Txt("micValue").Visibility==Visibility.Visible&&Txt("micElapsed").Visibility==Visibility.Collapsed,"output clock only");
  ShowRecordingProgress(new TimeSpan(1,2,3),3723*192000L+44);Shot("longRecording");
  Assert(Txt("outputElapsed").Text=="1:02:03"&&Txt("outputElapsed").ActualWidth+2*Btn("plus").ActualWidth<slider.ActualWidth,"hour counter fits");
  Assert(Btn("recordStop").Visibility==Visibility.Visible&&Btn("recordStop").ActualWidth>0&&!Btn("micRecord").IsEnabled,"visible timer and single active recording");
  Btn("outputPause").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(take.Paused&&Txt("outputPauseLabel").Text=="Devam et","pause output");
  RunShortcut("recordPause");Assert(!take.Paused,"resume output hotkey");
  recordApps.Add("audio");recordApps.Add("web");RefreshSources(true);
  Assert(take.Sources.Length==2&&take.Sources.Any(x=>x.Pid==3212)&&!take.Sources.Any(x=>x.Pid==3211),"avoid doubled output while app included");
  lastSessions=oldSessions;
  Btn("recordStop").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(take.Stopping,"stop from title");take=null;DrawRecording();
  Assert(Txt("outputElapsed").Visibility==Visibility.Collapsed&&Txt("value").Visibility==Visibility.Visible,"restore output level");
  Assert(Btn("statusButton").Visibility==Visibility.Visible&&Btn("outputPause").Visibility==Visibility.Collapsed&&Txt("statusLabel").Text=="Pasife al","restore general power");
  RecordingNotice("SoundBuff - 2026-12-19.wav",NoticeKind.Saved);
  Shot("recordSaved");
  Assert(Txt("recordNoticeIcon").Foreground==BrushOf("accent")&&UI<Border>("recordToast").ActualHeight<=56,"compact recording success notice");
  ClearRecordingNotice();
 }
 static void CheckMicrophone(){
  CheckExtras();CheckSpeech();
  int before=Level;
  Assert(!cfg.VirtualMic&&cfg.MicLevels.Count==0,"mic routing opt-in");
  var samples=new short[]{-32768,2000,32767};
  MicStream.Attenuate(samples,3,.5f);Assert(samples.SequenceEqual(new short[]{-16384,1000,16383}),"mic attenuation");
  MicStream.Attenuate(samples,3,0);Assert(samples.All(v=>v==0),"mic silence");
  ShowApps(false);w.UpdateLayout();
  var minusPoint=Btn("minus").TranslatePoint(new Point(),w);
  var plusPoint=Btn("plus").TranslatePoint(new Point(),w);
  var title=Txt("generalVolumeTitle");
  Assert(title.Text=="Genel ses"&&title.TranslatePoint(new Point(),w).X==minusPoint.X,"general title at left edge");
  Btn("micLevels").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("micEmpty");
  Assert(minusPoint==Btn("micMinus").TranslatePoint(new Point(),w)&&plusPoint==Btn("micPlus").TranslatePoint(new Point(),w),
   "general and microphone buttons align");
  Assert(micTab&&!appsTab&&!slider.IsVisible&&!Btn("micTest").IsEnabled&&!Btn("micRecord").IsEnabled,"no input available");
  ToggleRecording(true);
  Assert(take==null&&UI<Border>("recordToast").Visibility==Visibility.Visible,"no mic warning");
  ClearRecordingNotice();
  var physical=new Endpoint{Id="physical",Name="Mikrofon",Driver="USB Audio",Online=true};
  var cable=new Endpoint{Id="virtual",Name="CABLE Output",Driver="VB-Audio Virtual Cable",Online=true};
  Assert(Cable(physical,true)==null&&Cable(cable,true)=="CABLE"&&Cable(cable,false)==null,"pair cable direction");
  inputs.Add(physical);inputs.Add(cable);
  micState=new MicState{Path=CapturePrefix+physical.Id,Level=65};
  var s=new SoundSession{Name="Discord",Key="voice",Output=cable.Id,Playing=true};
  var alt=new SoundSession{Name="Google Chrome",Key="web",Output=physical.Id,Playing=true};
  listeners.Add(s);listeners.Add(alt);
  DrawMic();Shot("micOff");
  var micBar=UI<Slider>("micGain");
  VolumeHint.Show(micBar,new Point(micBar.ActualWidth/2,16));
  Assert(VolumeHint.Text==P(50)&&micState.Level==65,"microphone hover only previews");
  VolumeHint.Hide(micBar);
  Assert(Btn("micRecord").IsEnabled&&Btn("micRecord").TranslatePoint(new Point(),w).X>Btn("micMute").TranslatePoint(new Point(),w).X&&
   Btn("micRecord").TranslatePoint(new Point(),w).X<Btn("micTest").TranslatePoint(new Point(),w).X,"record between mute and test");
  micState.Muted=true;RunShortcut("recordMic");
  Assert(take==null&&UI<Border>("recordToast").Visibility==Visibility.Visible,"muted mic warning");
  ClearRecordingNotice();micState.Muted=false;micState.Level=0;ToggleRecording(true);
  Assert(take==null&&UI<Border>("recordToast").Visibility==Visibility.Visible,"zero mic warning");
  ClearRecordingNotice();micState.Level=65;
  RunShortcut("recordMic");Assert(take==null&&plan.Input,"choose before mic recording");
  ConfirmRecording();Assert(take!=null&&take.Mic,"confirm mic after shortcut");
  take.MicQuiet=true;PollRecording();
  Assert(UI<Border>("recordToast").Visibility==Visibility.Visible&&Txt("recordToastTitle").Text.Contains("15"),"mic silence toast");
  Assert(UI<Border>("recordToast").ActualHeight<=56,"silence notice leaves volume visible");
  Shot("silenceNotice");
  Assert(Txt("recordToastTitle").IsVisible&&Txt("recordMessage").Text.Contains("kontrol et")&&Txt("recordMessage").IsVisible,"silence notice displays both lines");
  Btn("recordDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PollRecording();
  Assert(UI<Border>("recordToast").Visibility==Visibility.Collapsed,"no repeated silence toast");
  take.MicQuiet=false;
  ShowApps(false,false);ResetMixerView();Assert(micTab&&!appsTab,"restore recording tab");
  micState.Muted=true;PollRecording();Assert(take.Silent,"mic muted during recording");
  micState.Muted=false;PollRecording();Assert(!take.Silent,"mic unmuted during recording");
  using(take.Data=new WaveTake()){
   take.Data.Pad(38*48000);
   var priorSessions=lastSessions;lastSessions=RecordingTestApps();RefreshSources(true);
   DrawMic();DrawClock(new TimeSpan(0,0,38));Shot("micRecording");CheckRecordingIcons("micSources");
   recordIndicator=new RecordingIndicator();cfg.IndicatorMode=2;
   UpdateIndicator();IndicatorShot("recordMicSymbol");
   recordIndicator.Close();recordIndicator=null;cfg.IndicatorMode=0;
   lastSessions=priorSessions;RefreshSources(true);
   Assert(Txt("micSize").IsVisible&&Txt("micSize").Text.Contains("7,0 MB")&&!Txt("micHint").IsVisible,"mic WAV size");
  }
  Assert(Txt("micElapsed").IsVisible&&Txt("micElapsed").Text=="00:38"&&!Txt("micValue").IsVisible&&
   Txt("recordClock").Text.EndsWith("00:38")&&Txt("value").Visibility==Visibility.Visible&&
   Txt("outputElapsed").Visibility==Visibility.Collapsed,"mic clock only");
  Assert(!Btn("micDevice").IsEnabled&&Btn("micRecord").IsEnabled&&!Btn("outputRecord").IsEnabled,"recording input stays selected");
  Btn("micTest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(take.Paused&&Txt("micTestLabel").Text=="Devam et","mic test replaced with resume");
  Btn("micTest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(!take.Paused,"resume mic");
  Btn("micRecord").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(take.Stopping,"stop from microphone");take=null;DrawMic();
  Assert(Txt("micValue").IsVisible&&Txt("micValue").Text==P(65)&&!Txt("micElapsed").IsVisible&&Txt("micHint").IsVisible&&!Txt("micSize").IsVisible,"restore current microphone level");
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
  var appMic=appRows[app.Key];
  Assert(appMic.mic.IsVisible&&appMic.mic.IsEnabled&&appMic.assign.Margin.Right==80,"linked mic can be unmuted from mixer");
  double narrow=appMic.bar.ActualWidth;
  listeners.Remove(s);RenderMix(lastSessions,false);w.UpdateLayout();
  Assert(!appMic.mic.IsVisible&&appMic.bar.ActualWidth>=narrow+38&&appMic.assign.Margin.Right==41,"detached mic leaves no gap");
  listeners.Add(s);RenderMix(lastSessions,false);w.UpdateLayout();
  Assert(appMic.mic.IsVisible&&appMic.bar.ActualWidth==narrow,"linked mic restores row layout");
  appRows[app.Key].mic.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(MicRule(s).Muted==false,"restore from mixer");
  var micMenu=BuildRoutePicker(app.Key,app.Name,app.Output,delegate{});
  TapApp(micMenu,"appAdvanced");TapApp(appEditor.Root,"appPage1Tab");
  ((Slider)LogicalTreeHelper.FindLogicalNode(appEditor.Root,"appMicLevel")).Value=42;
  Shot("appMicSettings");CloseAppDetail();
  Assert(MicRule(s).Level==42&&micState.Level==74&&!micState.Muted,"advanced mic linked input only");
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
 static void CheckMovedCap(){
  cfg.AppLevels.Add(new AppLevel{Key="forget-demo",Name="Demo",Level=50,Output="usb",Limit=415});
  PutLevel("usb","forget-demo","Demo",-1);
  Assert(AppCap("forget-demo")==415&&!cfg.AppLevels.Any(r=>r.Key=="forget-demo"&&r.Output=="usb"),"forget level preserves the app ceiling");
  cfg.AppLevels.RemoveAll(r=>r.Key=="forget-demo");
  var engine=new SessionAudio();
  var source=new AppLevel{Key="player",Output="vx",Level=641,Limit=641,Linked=true,Muted=true};
  var target=new AppLevel{Key="player",Output="usb",Level=893,Linked=true};
  var rules=new System.Collections.Generic.List<AppLevel>{source,target};
  int writes=0;
  var s=new SoundSession{Key="player",Instance="usb/1",Output="usb",Raw=1,Playing=true,Write=n=>writes++};
  engine.Balance(s,rules,false,893);
  Assert(s.Level==641&&writes==1&&!s.Muted&&!s.Failed,"move respects app cap despite older louder target");
  s.Raw=1;engine.Balance(s,rules,false,893);
  Assert(s.Level==641&&writes==2,"external volume after move still capped");
  s.Raw=.2f;engine.Balance(s,rules,false,893);
  Assert(s.Level==179&&writes==2,"quieter external volume left alone");
  target.Level=50;s.Instance="usb/2";s.Raw=1;
  engine.Balance(s,rules,false,893);
  Assert(s.Level==50,"quieter saved target retained");
  s.Instance="new/3";s.Output="new";s.Raw=.3f;
  engine.Balance(s,rules,false,893);
  Assert(s.Level==268&&!s.Muted&&!s.Failed,"unconfigured endpoint retains own volume and mute");
  s.Raw=1;engine.Balance(s,rules,false,893);
  Assert(s.Level==641,"new endpoint honors cap");
  s.Instance="shared/4";s.Raw=1;engine.Balance(s,rules,true,893);
  Assert(s.Level==641,"cap applies in shared mode without a shared volume");
  s.Instance="other/5";s.Key="other";s.Raw=1;engine.Balance(s,rules,false,893);
  Assert(s.Level==893,"other apps unaffected");
  int attempts=0;
  var delayed=new SoundSession{Key="player",Instance="new/6",Output="new",Raw=1,Playing=true,
   Write=n=>{if(++attempts==1)throw new IOException();}};
  engine.Balance(delayed,rules,false,893);
  Assert(delayed.Failed&&delayed.Level==893,"show rejected cap on move");
  engine.Balance(delayed,rules,false,893);Assert(attempts==1,"avoid flooding rejected session");
  System.Threading.Thread.Sleep(450);engine.Balance(delayed,rules,false,893);
  Assert(attempts==2&&!delayed.Failed&&delayed.Level==641,"retry cap on new output");
 }
 static void CheckApps(){
  CheckMovedCap();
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
  browser=new ChromeState{active=true,master=100,tabs=new[]{new ChromeItem{id=2,title="YouTube · Music",host="youtube.com",level=120,cap=500,audible=true,recording=true},new ChromeItem{id=3,title="Podcast",host="example.org",level=70,cap=500},new ChromeItem{id=4,title="Browser audio",host="audio.test",level=35,cap=100,unlinked=true,direct=true,audible=true}}};
  chromeSend=new System.Collections.Concurrent.BlockingCollection<string>();
  PaintChrome();balance();Assert(row.Reading==P(100),"Chrome mirrors extension");
  Shot("chrome-mixer");
  row.bar.Value=AppPosition(75);
  string msg;
  Assert(chromeSend.TryTake(out msg)&&msg.Contains("\"master\":75")&&chrome.Raw==1&&File.ReadAllText(ManagedFile)==masterOnly,"only one Chrome gain");
  chromeSend=null;browser=null;PaintChrome();balance();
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
  int externalWrites=writes;
  engine.Balance(chrome,cfg.AppLevels,true,1000,100);
  engine.Balance(chrome,cfg.AppLevels,true,1000);
  Assert(writes==externalWrites&&chrome.Level==410,"master boost preserves external ratio");
  chrome.Raw=.9f;
  engine.Balance(chrome,cfg.AppLevels,true,1000);
  engine.Balance(chrome,cfg.AppLevels,true,100);
  Assert(writes==externalWrites&&chrome.Level==90,"external raise stays proportional");
  chrome.Raw=0;visit(chrome);
  engine.Balance(chrome,cfg.AppLevels,true,1000);
  Assert(chrome.Raw==0&&writes==externalWrites,"external zero stays silent");
  PutLevel("*","chrome",chrome.Name,55);visit(chrome);
  Assert(chrome.Level==55,"explicit SoundBuff app edit takes control again");
  PutLevel("*","chrome",chrome.Name,0);visit(chrome);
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
 static void TapApp(FrameworkElement root,string id){
  var b=LogicalTreeHelper.FindLogicalNode(root,id) as System.Windows.Controls.Primitives.ButtonBase;
  Assert(b!=null&&b.IsEnabled,"missing app control "+id);
  var toggle=b as CheckBox;if(toggle!=null)toggle.IsChecked=toggle.IsChecked!=true;
  b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }
 static FrameworkElement OpenEditorList(FrameworkElement root,string buttonId,string shot){
  w.UpdateLayout();
  var anchor=(Button)LogicalTreeHelper.FindLogicalNode(root,buttonId);
  var scroll=UI<ScrollViewer>("appDetailScroll");
  double height=scroll.ExtentHeight,offset=scroll.VerticalOffset;
  var before=anchor.TranslatePoint(new Point(),root);
  TapApp(root,buttonId);w.UpdateLayout();
  var pop=appEditor.listPopup;
  Assert(pop!=null&&pop.IsOpen&&!pop.StaysOpen&&pop.PlacementTarget==anchor&&pop.Placement==System.Windows.Controls.Primitives.PlacementMode.Bottom,"anchored popup");
  Assert(scroll.ExtentHeight==height&&scroll.VerticalOffset==offset&&anchor.TranslatePoint(new Point(),root)==before,"no page movement");
  var card=(Border)pop.Child;card.UpdateLayout();
  Assert(card.ActualWidth>=anchor.ActualWidth&&card.ActualHeight>90,"popup fits options");
  var bitmap=new RenderTargetBitmap((int)Math.Ceiling(card.ActualWidth),(int)Math.Ceiling(card.ActualHeight),96,96,PixelFormats.Pbgra32);
  bitmap.Render(card);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
  using(var output=File.Create(shot+".png"))encoder.Save(output);
  return card;
 }
 static void CheckAppEditor(SoundSession web,SoundSession music){
  int before=Level;string baseline=File.ReadAllText(ManagedFile);
  Func<StackPanel> open=delegate{
   if(appEditor!=null)CloseAppDetail();
   var anchor=appRows[RowId(web.Output,web.Key)].assign;
   OpenRoutePicker(anchor,web.Key,web.Name,web.Output);
   Assert(routePopup!=null&&routePopup.IsOpen&&UI<Grid>("appVolume").IsVisible,"gear opens popup");
   var menu=(Border)routePopup.Child;
   TapApp(menu,"appAdvanced");Assert(routePopup==null||!routePopup.IsOpen,"advanced closes popup");
   return appEditor.Root;
  };
  var menu1=open();
  Assert(!((Button)LogicalTreeHelper.FindLogicalNode(menu1,"appPage1Tab")).IsEnabled,"unused mic tab disabled");
  Assert(LogicalTreeHelper.FindLogicalNode(menu1,"appSave")==null&&LogicalTreeHelper.FindLogicalNode(menu1,"appCancel")==null,"no manual save");
  Shot("appVolumeSettings");
  var warning=(TextBlock)LogicalTreeHelper.FindLogicalNode(menu1,"appLevelWarning");
  var levelBar=(Slider)LogicalTreeHelper.FindLogicalNode(menu1,"appLevel");
  var barrier=((Grid)levelBar.Parent).Children.OfType<LimitLines>().Single();
  Assert(warning.IsVisible&&warning.Text.Contains("genel sesi")&&barrier.Barrier==100,"output volume limits the app editor");
  barrier.Hover(barrier.X(600));Assert(barrier.TipText==warning.Text,"explain blocked range without saved limits");
  var capBar=(Slider)LogicalTreeHelper.FindLogicalNode(menu1,"appLimit");
  capBar.Value=0;
  Assert(barrier.Barrier==0&&!levelBar.IsEnabled&&capBar.IsEnabled&&warning.Text.Contains(P(0)),"zero limit leaves cap editable");
  capBar.Value=25;
  Assert(barrier.TipText==null&&barrier.Barrier==25&&warning.Text.Contains("Uygulama")&&warning.Text.Contains(P(25)),"editor shows updated ceiling");
  Assert(((Grid)capBar.Parent).Children.OfType<LimitLines>().Single().Reason==null,"allow raising the configured limit");
  levelBar.Value=200;
  Assert(levelBar.Value==25&&issues["cap:"+Slot(web.Output,web.Key)].Detail==warning.Text,"blocked request explained and clamped");
  Shot("appLimitWarning");
  Assert(UI<Border>("appDetail").IsVisible&&!UI<Grid>("appVolume").IsVisible,"settings are inline");
  TapApp(menu1,"appMute");Assert(cfg.AppLevels.Single().Muted==true,"live mute");TapApp(menu1,"appMute");
  TapApp(menu1,"appBack");Shot("appRoutingPage");
  ReadSettings();Assert(cfg.AppLevels.Single().Cap==25&&cfg.AppLevels.Single().Muted==false,"back keeps edits");
  var menu2=open();
  ((Slider)LogicalTreeHelper.FindLogicalNode(menu2,"appLimit")).Value=50;
  ((Slider)LogicalTreeHelper.FindLogicalNode(menu2,"appLevel")).Value=50;ReadSettings();
  var rule=cfg.AppLevels.Single(x=>x.Key==web.Key);
  Assert(rule.Level==50&&rule.Cap==50&&rule.Output==web.Output,"level preset and cap persisted");
  var engine=new SessionAudio();
  var s=new SoundSession{Key=web.Key,Output=web.Output,Instance="editor",Raw=1,Write=value=>{}};
  engine.Balance(s,cfg.AppLevels,false,100);
  Assert(s.Level==50,"limited app");
  s.Raw=.9f;engine.Balance(s,cfg.AppLevels,false,100);
  Assert(s.Level==50,"external controls respect explicit cap");
  var other=new SoundSession{Key=music.Key,Output=web.Output,Instance="other",Raw=.9f};
  engine.Balance(other,cfg.AppLevels,false,100);
  Assert(other.Level==90,"other app unaffected");
  var menu3=open();TapApp(menu3,"appPause");
  Shot("appPaused");
  Assert(!((TextBlock)LogicalTreeHelper.FindLogicalNode(menu3,"appLevelWarning")).IsVisible,"no active limit warning while paused");
  Assert(appRows[web.Key].passiveDot.Visibility==Visibility.Visible&&appRows[web.Key].passiveDot.ToolTip!=null,"passive indicator");
  engine.ReleaseOnce(new[]{s},s.Key);engine.Balance(s,cfg.AppLevels,false,500);
  Assert(s.Level==100,"normalize once under shared output boost");
  s.Raw=.83f;engine.Balance(s,cfg.AppLevels,false,100);
  Assert(s.Level==83&&cfg.AppLevels.Single().Passive&&!appRows[web.Key].bar.IsEnabled&&appRows[web.Key].assign.IsEnabled,"passive volume and usable gear");
  var menu4=open();TapApp(menu4,"appPause");
  engine.Balance(s,cfg.AppLevels,false,100);Assert(s.Level==50,"resume saved limit");
  var menu5=open();TapApp(menu5,"appEffects");TapApp(menu5,"appTone1");TapApp(menu5,"appGuard");
  UI<ScrollViewer>("appDetailScroll").ScrollToBottom();
  Shot("appCopySettings");ReadSettings();
  var profile=cfg.CopyProfiles.Single(x=>x.Key==web.Key);
  Assert(profile.Guard&&profile.Values()[0]==-5&&profile.Values()[3]==2,"copy EQ and guard persist");
  Assert(File.ReadAllText(ManagedFile)==baseline&&Level==before&&cfg.AppRoutes.Count==0,"no global filters or implicit routing");
  var impulse=new short[960];impulse[0]=impulse[1]=32767;
  using(var processor=new VoiceProcessor())processor.Apply(impulse,impulse.Length,profile.Options());
  Assert(ProcessAudio.Peak(impulse,impulse.Length)<=16423&&impulse.Skip(2).Any(v=>v!=0),"copy EQ and -6 dBFS protection");
  cfg.Light=true;cfg.English=true;Theme();
  var english=open();UI<ScrollViewer>("appDetailScroll").ScrollToBottom();Shot("appCopyEn");
  cfg.Light=false;cfg.English=false;Theme();
  var prefPage=open();
  OpenEditorList(prefPage,"appPreferred","appDeviceList");
  appEditor.CloseList();
  typeof(Application).GetMethod("OnActivated",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
   .Invoke(Application.Current,new object[]{EventArgs.Empty});
  Assert(appsTab&&appEditor!=null&&appEditor.Root==prefPage&&prefPage.IsVisible&&!appEditor.ListOpen,"activation keeps selected page");
  var deviceMenu=OpenEditorList(prefPage,"appPreferred","appDevicesReopened");
  TapApp(deviceMenu,"appOutput3");
  Assert(!appEditor.ListOpen&&prefPage.IsVisible,"close device list after selection");
  Assert(cfg.AppDestinations.Single().Device==music.Output&&moves[web.Key].Target==music.Output,"choose per-app output");
  var otherDevice=outputs.Find(e=>e.Id==music.Output);
  ReadSettings();otherDevice.Online=false;
  FollowAppDestinations(lastSessions);
  Assert(!moves.ContainsKey(web.Key)&&DestinationTarget(cfg.AppDestinations.Single())==""&&ActiveKey==web.Output,"offline falls back to Windows default");
  otherDevice.Online=true;FollowAppDestinations(lastSessions);
  Assert(moves[web.Key].Target==otherDevice.Id,"reconnect restores output");
  var firstTry=moves[web.Key];FollowAppDestinations(lastSessions);
  Assert(moves[web.Key]==firstTry,"stable policy is not rewritten on every poll");
  web.Pid++;FollowAppDestinations(lastSessions);
  Assert(moves[web.Key]!=firstTry,"new app process rechecks policy");web.Pid--;
  CloseAppDetail();moves.Clear();
  Assign(web.Key,web.Name,web.Output,music.Output,true);
  var tv=outputs.Last();
  Assign(web.Key,web.Name,web.Output,tv.Id,true);
  Action copies=delegate{lastSessions.RemoveAll(x=>x.Copied);AppendCopies(lastSessions);RenderMix(lastSessions,false);};
  copies();
  Assert(lastSessions.Count(x=>x.Copied&&x.Level==50)==2,"new copies inherit advanced levels");
  OpenAdvanced(web.Key,web.Name,music.Output);
  var linkedPanel=appEditor.Root;
  ((Slider)LogicalTreeHelper.FindLogicalNode(linkedPanel,"appLevel")).Value=42;
  copies();
  Assert(cfg.AppLevels.Count==3&&cfg.AppLevels.All(r=>r.Key==web.Key&&r.Level==42)&&lastSessions.Where(x=>x.Copied).All(x=>x.Level==42),"main and copies share edit");
  ((Slider)LogicalTreeHelper.FindLogicalNode(linkedPanel,"appLimit")).Value=28;
  Assert(cfg.AppLevels.All(r=>r.Cap==28&&r.Level==28),"all copy ceilings");
  TapApp(linkedPanel,"appMute");copies();
  Assert(cfg.AppLevels.All(r=>r.Muted==true)&&lastSessions.Where(x=>x.Copied).All(x=>x.Muted),"mute source and copies");
  TapApp(linkedPanel,"appMute");copies();
  UI<ScrollViewer>("appDetailScroll").ScrollToBottom();w.UpdateLayout();
  var fxMenu=OpenEditorList(linkedPanel,"appEffectPicker","appEffectList");
  TapApp(fxMenu,"appFx3");
  Assert(!appEditor.ListOpen&&linkedPanel.IsVisible,"effect menu closes without leaving editor");
  Shot("appEffectSelected");
  Assert(cfg.CopyProfiles.Single().Options().Effect==3,"copy-only echo saved");
  var reopened=OpenEditorList(linkedPanel,"appEffectPicker","appEffectReopened");
  TapApp(reopened,"appFx8");
  Assert(cfg.CopyProfiles.Single().Options().Effect==8,"last effect selectable");
  var lastEffect=(Border)OpenEditorList(linkedPanel,"appEffectPicker","appEffectLast");
  var listScroll=(ScrollViewer)lastEffect.Child;
  Assert(listScroll.VerticalOffset==listScroll.ScrollableHeight,"last selection visible");
  appEditor.CloseList();
  TapApp(linkedPanel,"appEffects");
  Assert(cfg.CopyProfiles.Single().Options().Effect==0&&cfg.CopyProfiles.Single().Options().Ceiling==-6,"copy effects off preserves guard");
  TapApp(linkedPanel,"appPause");copies();FollowAppDestinations(lastSessions);
  Assert(!lastSessions.Any(x=>x.Copied)&&moves.Count==0&&cfg.AppRoutes.Count==1,"passive suspends copies and output policy");
  Assert(!((Button)LogicalTreeHelper.FindLogicalNode(linkedPanel,"appPreferred")).IsEnabled&&
   !((Button)LogicalTreeHelper.FindLogicalNode(linkedPanel,"appMute")).IsEnabled,"passive disables controls");
  CloseAppDetail();Shot("appPassiveList");
  var paused=appRows[web.Key];
  var grey=(Border)paused.passiveDot.Child;
  var yellow=(Border)paused.dot.Child;
  var corner=grey.TranslatePoint(new Point(grey.ActualWidth/2,grey.ActualHeight/2),paused.root);
  Assert(grey.Width==yellow.Width&&grey.Height==yellow.Height&&corner.X>=27&&corner.X<=36&&corner.Y>=17&&corner.Y<=26,"paused dot at icon top right");
  RunShortcut("appUp",web.Key);Assert(cfg.AppLevels.All(r=>r.Level==28),"passive blocks shortcuts");
  OpenAdvanced(web.Key,web.Name,web.Output);TapApp(appEditor.Root,"appPause");copies();
  Assert(lastSessions.Count(x=>x.Copied&&x.Level==28)==2&&cfg.AppLevels.All(r=>!r.Passive),"active restores both copies");
  CloseAppDetail();cfg.AppRoutes.Clear();lastSessions.RemoveAll(sx=>sx.Copied);
  cfg.AppDestinations.Clear();moves.Clear();
  // Simulate an older, uncapped destination and a quieter disconnected output.
  string origin=web.Output;
  var oldTarget=cfg.AppLevels.Single(r=>r.Output==music.Output);
  oldTarget.Limit=1000;oldTarget.Level=100;
  var quiet=cfg.AppLevels.Single(r=>r.Output==tv.Id);
  quiet.Level=12;quiet.Muted=true;
  Assign(web.Key,web.Name,origin,music.Output,false);
  web.Output=music.Output;web.Instance="move/usb";web.Raw=1;web.Write=n=>{};
  engine.Balance(web,cfg.AppLevels,false,100);
  RenderMix(lastSessions,false);
  Assert(web.Level==28&&appRows[RowId(web.Output,web.Key)].limits.Barrier==28,"move enforces the same app barrier on destination");
  OpenAdvanced(web.Key,web.Name,web.Output);
  var movedCap=(Slider)LogicalTreeHelper.FindLogicalNode(appEditor.Root,"appLimit");
  Assert(movedCap.Value==28,"advanced settings show inherited cap");
  movedCap.Value=60;ReadSettings();
  Assert(AppCap(web.Key)==60&&cfg.AppLevels.All(r=>r.Cap==60),"raising cap replaces old device caps");
  TapApp(appEditor.Root,"appResetLimit");ReadSettings();
  Assert(AppCap(web.Key)==1000&&cfg.AppLevels.All(r=>r.Cap==1000),"reset removes every saved copy of cap");
  Assert(cfg.AppLevels.Any(r=>r.Output==tv.Id&&r.Level==12&&r.Muted==true),"reset retains quiet device and mute");
  CloseAppDetail();moves.Clear();
  web.Output=origin;web.Level=100;web.Raw=1;web.Instance=null;web.Write=null;
  cfg.AppLevels.Clear();cfg.CopyProfiles.Clear();Persist();RenderMix(lastSessions,false);
 }
 sealed class FixedPeak:IAudioMeterInformation {
  public void GetPeakValue(out float peak){peak=.18f;}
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
  Assert(generalRow.limits.Barrier==1000&&generalRow.limits.Reason==null,"no general warning with full range");
  Assert(chrome.assign.IsVisible&&chrome.bar.ActualWidth>150&&!chrome.mic.IsVisible&&
   (string)chrome.assign.Content=="\uE713","gear without an inactive mic");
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
  var advanced=((DockPanel)stack.Children[0]).Children.OfType<Button>().Single(b=>b.Name=="appAdvanced");
  Assert(advanced.Name=="appAdvanced","advanced settings in routing header");
  var choices=(StackPanel)((ScrollViewer)stack.Children[2]).Content;
  Assert(choices.Children.Count==3,"three choices");
  var secondary=(Grid)choices.Children[1];
  var extra=(Button)secondary.Children[2];
  snapshot(menu,"assignStart");
  CheckAppEditor(web,music);refresh();chrome=appRows[web.Key];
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
  web.Level=0;refresh();
  Assert(lastSessions.Any(s=>s.Copied)&&lastSessions.Where(s=>s.Copied).All(s=>s.SourceSilent),"zero level blocks copies");
  web.Level=100;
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
  Assert(generalRow.limits.Barrier==500&&generalRow.limits.Reason.Contains(P(500)),"general barrier at highest supported output");
  Assert(chrome.limits.Barrier==150&&chrome.limits.Reason.Contains("Aygıt"),"local device cap reason");
  Assert(appRows[RowId(tv.Id,web.Key)].limits.Reason.Contains("yükseltme"),"Windows-only output reason");
  chrome.limits.Hover(chrome.limits.X(850));
  Assert(chrome.limits.TipText==chrome.limits.Reason,"explain stripes on mixer row");
  chrome.limits.HideTip();
  Assert(chrome.bar.Margin.Left>=46&&generalRow.bar.Margin.Left==chrome.bar.Margin.Left&&
   chrome.limits.ActualWidth==chrome.bar.ActualWidth&&!chrome.limits.IsHitTestVisible,"mixer gutter and click-through limit markers");
  var customLimit=new AppLevel{Key=web.Key,Output=main.Id,Name=web.Name,Level=50,Limit=80};
  cfg.AppLevels.Add(customLimit);web.Level=50;refresh();
  var marker=chrome.limits;
  Assert(Math.Abs(marker.X(100)-chrome.bar.ActualWidth/2)<.01,"marker midpoint matches slider");
  VolumeHint.Show(chrome.bar,new Point(marker.X(40),11));
  Assert(VolumeHint.Text==P(40),"mixer hover");
  marker.Hover(marker.X(80));
  Assert(VolumeHint.Text==null,"limit takes priority");
  Assert(marker.TipText.Contains("Uygulama")&&marker.TipText.Contains(P(80)),"app limit tooltip");
  marker.Hover(marker.X(150));
  Assert(marker.TipText.Contains("VX279")&&marker.TipText.Contains(P(150)),"specific device limit tooltip");
  marker.Hover(marker.X(0));Assert(marker.TipText==null,"hide tooltip away from marker");
  generalRow.limits.Hover(generalRow.limits.X(500));
  Assert(generalRow.limits.TipText.Contains("USB")&&generalRow.limits.TipText.Contains(P(500)),"individual limits on general mixer");
  generalRow.limits.HideTip();Shot("limitLines");
  customLimit.Limit=150;refresh();marker.Hover(marker.X(150));
  Assert(marker.TipText.Contains("Uygulama")&&marker.TipText.Contains("VX279"),"coincident caps share a tooltip");
  cfg.AppLevels.Remove(customLimit);web.Level=150;refresh();
  Assert(marker.TipText==null&&ToolTipService.GetIsEnabled(chrome.bar),"refresh removes stale limit tooltip");
  marker.Hover(marker.X(80));Assert(marker.TipText==null,"reset removes application marker");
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
  int mainBefore=MixLimit(main.Id),usbBefore=MixLimit(usb.Id);
  sections[tv.Id].volume.bar.Value=65;refresh();
  Assert(MixLimit(tv.Id)==65&&MixLimit(main.Id)==mainBefore&&MixLimit(usb.Id)==usbBefore,"independent output slider");
  sections[tv.Id].volume.Wheel(-120);refresh();
  Assert(MixLimit(tv.Id)==65-cfg.Step&&MixLimit(main.Id)==mainBefore,"independent output wheel");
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
  Assert(!OnRequestedOutput(lastSessions,"web",main.Id)&&OnRequestedOutput(lastSessions,"web",tv.Id),"verify playing source");
  Assign("web",web.Name,tv.Id,main.Id,false);refresh();
  var levelsById=outputs.ToDictionary(e=>e.Id,e=>100);
  issues.Clear();
  InspectMix(lastSessions,levelsById);
  Assert(!issues.ContainsKey("move:web"),"grace period");
  moves[web.Key].Deadline=DateTime.MinValue;
  InspectMix(lastSessions,levelsById);refresh();
  var warning=appRows[RowId(tv.Id,"web")].dot;
  Assert(warning.IsVisible&&warning.ToolTip!=null&&((string)warning.Tag).Contains("VX279"),"move warning shows target");
  Assert(!UI<Border>("mixToast").IsVisible,"toast belongs to general");
  Shot("moveWarning");
  ShowApps(false);w.UpdateLayout();
  Assert(UI<Border>("mixToast").IsVisible&&Txt("mixToastTitle").Text.Contains(web.Name),"deferred toast");
  Assert(UI<Border>("mixToast").ActualHeight<=56&&Btn("showIssue").IsVisible,"compact actionable mix warning");
  Shot("moveToast");
  Report("test:next",null,tv.Id,"TV","Test","Test");
  ShowFeedback();
  Assert(!issues["test:next"].Seen&&visibleIssue==issues["move:web"],"new notices wait their turn");
  issues.Remove("test:next");
  closedSections.Add(tv.Id);Btn("showIssue").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));w.UpdateLayout();
  Assert(appsTab&&!closedSections.Contains(tv.Id)&&warning.IsVisible,"toast opens the live application");
  ShowApps(false);
  web.Playing=false;InspectMix(lastSessions,levelsById);
  Assert(moves.ContainsKey("web"),"idle session is not confirmation");
  web.Playing=true;web.Output=main.Id;
  InspectMix(lastSessions,levelsById);InspectMix(lastSessions,levelsById);
  Assert(!issues.ContainsKey("move:web")&&!UI<Border>("mixToast").IsVisible,"clear after real move");
  ShowApps(true);web.Output=tv.Id;refresh();
  var refused=new SoundSession{Key="blocked",Name="Player",Instance="blocked",Output=main.Id,Playing=true,Raw=.42f};
  int attempts=0;
  refused.Write=n=>attempts++;refused.ReadLevel=()=>.42f;
  var testRules=new System.Collections.Generic.List<AppLevel>{new AppLevel{Key="blocked",Output=main.Id,Level=90}};
  var testMixer=new SessionAudio();
  testMixer.Balance(refused,testRules,false,100);testMixer.Balance(refused,testRules,false,100);
  Assert(refused.Failed&&refused.Level==42&&attempts==1,"refused volume readback without retry loop");
  lastSessions.Add(refused);InspectMix(lastSessions,levelsById);RenderMix(lastSessions,false);
  Assert(appRows["blocked"].Reading==P(42)&&appRows["blocked"].dot.IsVisible,"failed slider shows readback");
  refused.Raw=.9f;testMixer.Balance(refused,testRules,false,100);
  InspectMix(lastSessions,levelsById);refresh();
  Assert(!refused.Failed&&issues.Count==0,"delayed volume acknowledgement");
  var probe=new GainCheck();
  for(int i=0;i<10;i++)probe.Sample(0,0);
  Assert(!probe.Inconclusive,"silence is not failed gain");
  for(int i=0;i<5;i++)probe.Sample(.2f,.2f);
  Assert(probe.Inconclusive,"repeated unity peaks are unverified");
  var boosted=new GainCheck();
  for(int i=0;i<8;i++)boosted.Sample(.1f,.4f);
  Assert(!boosted.Inconclusive,"amplified signal");
  music.Instance="music1";music.Raw=.97f;music.Meter=new FixedPeak();
  levelsById[usb.Id]=500;music.Level=485;
  renderLimits=levelsById;
  for(int i=0;i<7;i++)InspectMix(lastSessions,levelsById);
  refresh();
  var playerRow=appRows[RowId(usb.Id,music.Key)];
  Assert(playerRow.dot.IsVisible&&playerRow.Reading=="Hedef "+P(485)&&!warning.IsVisible,"unverified boost limited to affected player");
  Assert(Txt("limitHint").Text.Contains(music.Name)&&Txt("limitHint").Text.Contains("doğrulanamadı"),"unverified boost takes priority over the last successful move");
  Shot("gainWarning");
  lastSessions.Add(new SoundSession{Output=usb.Id,Key="other",Playing=true,Raw=1,Level=500});
  InspectMix(lastSessions,levelsById);
  Assert(!issues.ContainsKey("gain:"+usb.Id),"mixed output cannot establish app gain");
  refresh();
  levelsById[usb.Id]=100;music.Level=97;music.Meter=null;
  InspectMix(lastSessions,levelsById);refresh();
  Assert(!playerRow.dot.IsVisible&&issues.Count==0,"gain warning cleared");
  playerRow.bar.Value=AppPosition(400);InspectMix(lastSessions,levelsById);refresh();
  Assert(playerRow.dot.IsVisible&&playerRow.Reading==P(97)&&((string)playerRow.dot.Tag).Contains(P(100)),"cap warning with actual level");
  playerRow.bar.Value=60;InspectMix(lastSessions,levelsById);refresh();
  Assert(!playerRow.dot.IsVisible&&issues.Count==0,"within limit clears warning");
  renderLimits=null;
  Assign(web.Key,web.Name,tv.Id,main.Id,false);
  Assign(music.Key,music.Name,usb.Id,main.Id,false);
  moves[web.Key].Deadline=moves[music.Key].Deadline=DateTime.MinValue;
  lastSessions.Add(new SoundSession{Key=web.Key,Output=main.Id,Playing=true,Copied=true});
  InspectMix(lastSessions,levelsById);InspectMix(lastSessions,levelsById);
  Assert(moves.Count==2&&issues.Count==2,"concurrent moves cannot be confirmed by copies");
  web.Output=music.Output=main.Id;refresh();
  InspectMix(lastSessions,levelsById);InspectMix(lastSessions,levelsById);
  Assert(moves.Count==0&&issues.Count==0,"both moves completed");
  web.Output=tv.Id;music.Output=usb.Id;refresh();SaveMix();
  Assert(cfg.AppRoutes.Count==0&&appRows.ContainsKey(RowId(tv.Id,"web")),"follow observed output until Windows moves session");
  lastSessions.Clear();outputs=before;cfg=saved;StoreFilters();Persist();noticeUntil=DateTime.MinValue;routeNotice=null;
  RenderHomeOutputs();Refresh(true);
  ShowApps(false);
 }
 static void CheckLevelMeter(){
  Assert(meter.IsVisible&&!meter.IsHitTestVisible&&meter.ActualHeight==128,"96 normal pixels plus 32 for peaks");
  foreach(var display in new[]{meter,micMeter}){
   display.SetLevel(100);
   display.Sample((float)Math.Pow(10,(6.45/10-1)*48/20));
   display.Sample((float)Math.Pow(10,(6.55/10-1)*48/20));
   Assert(display.PeakHeight==6,"ignore small oscillations at a block boundary");
   display.Sample((float)Math.Pow(10,(6.85/10-1)*48/20));
   Assert(display.PeakHeight==7,"gradual changes still register");
   display.Sample(.1f);
   int quiet=display.PeakHeight;
   display.Sample(1);
   Assert(quiet>0&&display.PeakHeight==10,"full normal range at 100 percent");
   display.SetLevel(1000);
   Assert(display.PeakHeight==14,"four extra rows at maximum boost");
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
  w.UpdateLayout();foreach(var bar in eqBars)Assert(bar.IsVisible&&bar.ActualHeight>=66,"visible EQ");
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
  var eqTop=eq.TranslatePoint(new Point(),w).Y;
  SetGuard(old,true,ManualMode);Shot("soundFull");
  Assert(eq.TranslatePoint(new Point(),w).Y==eqTop,"stable enhancement switch across guard profiles");
  var body=UI<ScrollViewer>("settingsBody");
  var card=UI<Border>("balancePanel");
  var protection=UI<Border>("guardPanel");var equalizer=UI<Border>("eqPanel");
  Assert(body.ScrollableHeight>0&&equalizer.TranslatePoint(new Point(0,equalizer.ActualHeight),body).Y<=body.ViewportHeight,"manual protection and EQ in view");
  body.ScrollToBottom();w.UpdateLayout();Shot("soundBalance");
  Assert(card.TranslatePoint(new Point(),body).Y>=0&&card.TranslatePoint(new Point(0,card.ActualHeight),body).Y<=body.ViewportHeight+1,"balance reachable with EQ");
  SetGuard(old,false,oldMode);
  eq.IsChecked=false;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  w.UpdateLayout();Shot("soundOff");
  var details=UI<StackPanel>("eqDetails");
  Assert(details.Visibility==Visibility.Collapsed&&!details.IsEnabled&&eq.IsVisible&&eq.IsEnabled,"collapsed EQ with usable switch");
  Assert(!Btn("presetSelect").IsVisible&&!Btn("outFx").IsVisible&&!Btn("resetBands").IsVisible&&eqBars.All(b=>!b.IsVisible&&!b.IsEnabled),"hidden EQ controls");
  Assert(body.ScrollableHeight<1&&body.VerticalOffset<1,"closing EQ restores full sound page");
  double gap=w.Height-card.TranslatePoint(new Point(0,card.ActualHeight),w).Y;
  Assert(w.Height==DesignHeight&&gap>=16&&gap<=24,"fixed sound tab padding "+gap+" height "+w.Height);
  double above=equalizer.TranslatePoint(new Point(),w).Y-protection.TranslatePoint(new Point(0,protection.ActualHeight),w).Y;
  double below=card.TranslatePoint(new Point(),w).Y-equalizer.TranslatePoint(new Point(0,equalizer.ActualHeight),w).Y;
  Assert(Math.Abs(card.ActualWidth-UI<ScrollViewer>("settingsBody").ActualWidth)<1,"sound cards fill settings width");
  Assert(above>=10&&Math.Abs(above-below)<=1,"balanced card gaps "+above+" / "+below);
  Assert(!old.Enhance&&old.Bands.SequenceEqual(custom)&&File.ReadAllText(ManagedFile)==baseline,"bypass preserves values");
  eq.IsChecked=true;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  w.UpdateLayout();Assert(w.Height==DesignHeight,"full height after enabling EQ");
  Assert(Math.Abs(card.ActualWidth-body.ViewportWidth)<1&&equalizer.ActualWidth==card.ActualWidth,"sound cards fill scrollable area");
  Assert(details.IsVisible&&details.IsEnabled&&Btn("presetSelect").IsEnabled&&Btn("resetBands").IsEnabled&&eqBars.All(b=>b.IsVisible&&b.IsEnabled),"EQ controls restored");
  Assert(eqBars.Select(b=>(int)b.Value).SequenceEqual(custom),"restored EQ slider values");
  ShareProfile(true,old);Assert(cfg.CommonProfile.Bands.SequenceEqual(custom)&&cfg.CommonProfile.Bands!=old.Bands,"copy bands by value");
  ShareProfile(false,old);Persist();ReadSettings();Refresh(true);
  Assert(BandsOf(ActiveProfile).SequenceEqual(custom)&&details.IsVisible,"bands persist and enabled EQ reopens");
  Btn("resetBands").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(!File.ReadAllText(ManagedFile).Contains("GraphicEQ:")&&ActiveProfile.Eq==1,"reset keeps preset");
  SaveTone(ActiveProfile,false,0,null);
  if(other!=null){
   var alternate=For(other.Id);
   SoundPage(alternate);w.UpdateLayout();
   Assert(!UI<Border>("balancePanel").IsVisible,"balance always targets live device");Shot("otherSound");
   eq.IsChecked=true;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(details.IsVisible,"alternate output EQ expands");
   eqBars[3].Value=-4;
   Assert(BandsOf(alternate)[3]==-4&&BandsOf(ActiveProfile)[3]==0,"edit other device");
   SaveTone(alternate,false,0,null);
  }
  SoundPage(cfg.CommonProfile);
  eq.IsChecked=true;eq.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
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
 static void CheckFileRetry(){
  string path=Path.Combine(dir,"locked.txt");
  File.WriteAllText(path,"old");
  int calls=0;
  using(var held=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)){
   string read=WithFileRetry(path,delegate{
    if(++calls==2)held.Dispose();
    return File.ReadAllText(path);
   });
   Assert(read=="old"&&calls==2,"retry temporary lock");
  }
  Atomic(path,"new","old");
  bool rejected=false;
  try{Atomic(path,"bad","old");}catch(IOException){rejected=true;}
  Assert(rejected&&File.ReadAllText(path)=="new","stale write still rejected");
  File.Delete(path);
 }
 static void Tests(){
  CheckFileRetry();
  CheckLayoutMigration();CheckTransfers();CheckChrome();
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
  double initialValue=slider.Value;
  foreach(double hoverFraction in new[]{0.0,.25,.5,.75,1.0}){
   VolumeHint.Show(slider,new Point(11+(slider.ActualWidth-22)*hoverFraction,slider.ActualHeight/2));
   Assert(VolumeHint.Text==P(At(hoverFraction*200))&&slider.Value==initialValue,"general volume hover "+hoverFraction+" got "+VolumeHint.Text);
   if(hoverFraction==.75)Shot("volumeHover");
  }
  VolumeHint.Hide(slider);Assert(VolumeHint.Text==null,"hover dismissed");
  CheckRecording();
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
  Persist();CheckProfileImport();CheckGuard();CheckSound();CheckNavigation();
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
  cfg.Warn=false;
  foreach(int value in new[]{25,50,100,BoostRaw(150),BoostRaw(200)}){
   ApplyLevel(value,false);
   Assert(Level==value,"volume "+value);Shot("volume"+Level);
  }
  Assert(Txt("halfText").Text=="%50"&&Txt("boostText").Text=="%300"&&Txt("maxText").Text=="%500","display scale");
  Assert(P(250)=="%167"&&P(500)=="%278"&&P(1000)=="%500","labels preserve original gains");
  Assert(Btn("minus").ActualWidth==Btn("plus").ActualWidth&&Btn("minus").ActualHeight==44,"main controls symmetric");
  Assert(new[]{"mute","outputRecord","statusButton"}.All(id=>Math.Abs(Btn(id).ActualWidth-Btn("mute").ActualWidth)<=1&&Btn(id).ActualHeight==36),"three matching controls");
  Assert(Btn("mute").TranslatePoint(new Point(),w).X<Btn("outputRecord").TranslatePoint(new Point(),w).X&&
   Btn("outputRecord").TranslatePoint(new Point(),w).X<Btn("statusButton").TranslatePoint(new Point(),w).X,"mute record power order");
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
  Assert(!Btn("plus").IsEnabled&&Txt("boostText").Text=="","respect cap and min");
  cfg.Integrated=true;cfg.Limit=1000;ApplyLevel(100,false);
  var first=testId;ApplyLevel(175,false);testId="{aabbccdd-1122-3344-aabb-ccddeeff0000}";Refresh(true);
  Assert(Level==100,"fresh device");
  UpdateProfile(ActiveProfile,true,1,125);ApplyLevel(150,false);Assert(Level==125,"device limit");
  Assert(File.ReadAllText(ManagedFile).Contains("Fc 240"),"filter");
  var savedFilters=File.ReadAllText(ManagedFile);
  var savedSecond=testId;
  Btn("statusButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(Txt("statusLabel").Text=="Aktif et"&&cfg.Paused&&current==0&&ActiveProfile.LastLevel==125&&!slider.IsEnabled&&simulated==100,"paused without changing Windows");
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
  Btn("recordingTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Shot("recordingSettingsEn");
  Assert(Btn("recordingTab").Content.ToString()=="Recording","English recording tab");
  SoundPage(null);Shot("soundEn");section=Section.Floating;Rows();Shot("floatingEn");Assert(!UI<Border>("balancePanel").IsVisible,"balance hidden on floating settings");CheckFloatChoices("actionsEn");section=Section.App;
  cfg=new Preferences();Theme();Labels();Refresh(true);Rows();Shot("settings");CheckAppOptions();Assert(!UI<Border>("balancePanel").IsVisible,"settings separated");SoundPage(null);CheckBalance();section=Section.Floating;Rows();Shot("floating");
  Assert(UI<Border>("floatPreview").Child!=null,"shortcut preview");
  Assert(UI<ScrollViewer>("settingsBody").ScrollableHeight<=1,"floating settings fit");
  CheckFloatChoices("actions");Shot("mixerSettings");
  DeviceSettings(ActiveKey);Shot("devices");
  CheckChoiceGaps("profileRows",2);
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
  Assert(Txt("brandName").TranslatePoint(new Point(Txt("brandName").ActualWidth,0),w).X+12<=Btn("settings").TranslatePoint(new Point(),w).X,"title fits");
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
  Assert(cfg.Paused&&quickValue.Text==PausedText()&&Txt("statusLabel").Text=="Aktif et"&&quick.IsVisible&&!quickUp.IsEnabled,"pause both views");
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













