using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Ses {
 static readonly DispatcherTimer noticeTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
 static readonly Brush recordingRed=new SolidColorBrush(Color.FromRgb(235,71,82));
 enum NoticeKind { Warning, Info, Saved, Partial }
 static void RecordingNotice(string message,NoticeKind kind=NoticeKind.Warning,string heading=null){
  bool warn=kind==NoticeKind.Warning||kind==NoticeKind.Partial;
  string title=heading??(kind==NoticeKind.Saved?T("Dosya kaydedildi","Recording saved"):
   kind==NoticeKind.Partial?T("Alınan bölüm kaydedildi","Captured portion saved"):
   kind==NoticeKind.Info?T("Kayıt bilgisi","Recording info"):T("Kaydı kontrol et","Check recording"));
  if(!testing&&(!w.IsVisible||w.WindowState==WindowState.Minimized||!w.IsActive)&&tray!=null)
   tray.ShowBalloonTip(3500,"SoundBuff · "+title,message,warn?System.Windows.Forms.ToolTipIcon.Warning:System.Windows.Forms.ToolTipIcon.Info);
  var toast=UI<Border>("recordToast");
  toast.Margin=new Thickness(21,UI<ScrollViewer>("home").Visibility==Visibility.Visible?127:68,21,0);
  UI<Border>("recordBadge").Background=BrushOf(warn?"muteFill":"tint");
  Txt("recordNoticeIcon").Foreground=BrushOf(warn?"warn":"accent");
  Txt("recordNoticeIcon").Text=warn?"\uE7BA":kind==NoticeKind.Saved?"\uE73E":"\uE946";
  Txt("recordToastTitle").Text=title;
  bool withTitle=heading!=null||kind==NoticeKind.Saved||kind==NoticeKind.Partial;
  Txt("recordToastTitle").Visibility=withTitle?Visibility.Visible:Visibility.Collapsed;
  var body=Txt("recordMessage");
  body.Text=message;
  body.TextWrapping=withTitle?TextWrapping.NoWrap:TextWrapping.Wrap;
  body.FontSize=withTitle?12:13;
  body.Foreground=BrushOf(withTitle?"sub":"ink");
  Tip("recordDismiss",T("Bildirimi kapat","Dismiss notification"));
  SetNoticeText(toast,title,message);
  toast.Visibility=Visibility.Visible;
  ShowFeedback();
  noticeTimer.Stop();if(!testing)noticeTimer.Start();
 }
 static void ClearRecordingNotice(){
  noticeTimer.Stop();UI<Border>("recordToast").Visibility=Visibility.Collapsed;
  ShowFeedback();
 }
 static string SaveFolder(){
  if(!String.IsNullOrWhiteSpace(cfg.RecordingFolder))return cfg.RecordingFolder;
  var path=Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
  return String.IsNullOrEmpty(path)?Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments):path;
 }
 static int SizeSetting(){return cfg.RecordingLimitMB>=32&&cfg.RecordingLimitMB<=4095?cfg.RecordingLimitMB:1024;}
 static bool LargerUnit(bool time){return time?cfg.RecordingHours:cfg.RecordingGB;}
 static string LimitUnit(bool time,bool large){
  return time?(large?T("saat","hr"):T("dk","min")):(large?"GB":"MB");
 }
 static string LimitNumber(int value,bool time){
  if(!LargerUnit(time))return value.ToString(inv);
  string number=(value/(time?60m:1024m)).ToString(time?"0.####":"0.#####",inv);
  return cfg.English?number:number.Replace('.',',');
 }
 static int ParseLimit(string text,bool time){
  decimal value;
  bool large=LargerUnit(time);
  var style=large?System.Globalization.NumberStyles.AllowDecimalPoint:System.Globalization.NumberStyles.None;
  if(!decimal.TryParse(text.Trim().Replace(',','.'),style,inv,out value)||value>4095)return -1;
  decimal units=large?value*(time?60:1024):value;
  if(units>(time?360:4095)||(!time&&units<32))return -1;
  int n=(int)Math.Round(units,MidpointRounding.AwayFromZero);
  return n==0&&value!=0?-1:n;
 }
 static string SizeLabel(int n){return LimitNumber(n,false)+" "+LimitUnit(false,cfg.RecordingGB);}
 static int DurationMinutes(){return cfg.RecordingMinutes>0&&cfg.RecordingMinutes<=360?cfg.RecordingMinutes:0;}
 static string DurationLabel(int minutes){
  if(minutes==0)return T("Sınırsız","Unlimited");
  return LimitNumber(minutes,true)+" "+LimitUnit(true,cfg.RecordingHours);
 }
 static int RecordMode{get{return Math.Max(0,Math.Min(2,cfg.IndicatorMode));}}
 static string IndicatorLabel(int mode){
  if(mode==0)return T("Kırmızı nokta","Red dot");
  return mode==1?T("Yüzen görünüm","Floating panel"):T("Yüzen simge","Floating icon");
 }
 static int IndicatorOpacity{get{return Math.Min(100,Math.Max(0,RecordMode==1?cfg.CardOpacity:cfg.IconOpacity));}}
 static void LimitRow(bool time){
  string name=time?T("Kayıt süresi sınırı","Recording time limit"):cfg.RecordingMp3?T("Geçici WAV sınırı","Temporary WAV limit"):T("Kayıt boyutu sınırı","Recording size limit");
  Func<string> range=()=>time?(cfg.RecordingHours?T("0–6 saat","0–6 hr"):T("0–360 dk","0–360 min")):
   cfg.RecordingGB?T("En çok 3,999 GB","Max 3.999 GB"):"32–4095 MB";
  Func<string> saved=()=>LimitNumber(time?DurationMinutes():SizeSetting(),time);
  var hint=new TextBlock{FontSize=11.5,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
  var box=new TextBox{Text=saved(),FontSize=13,FontWeight=FontWeights.SemiBold,
   Background=Brushes.Transparent,Foreground=BrushOf("ink"),CaretBrush=BrushOf("accent"),BorderThickness=new Thickness(0),
   VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,Padding=new Thickness(0)};
  var inner=new DockPanel();
  var units=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,2,0)};
  DockPanel.SetDock(units,Dock.Right);inner.Children.Add(units);inner.Children.Add(box);
  var border=new Border{Child=inner,Width=160,Height=31,BorderThickness=new Thickness(1),Background=BrushOf("chip"),CornerRadius=new CornerRadius(9)};
  var group=new StackPanel{Orientation=Orientation.Horizontal};
  if(time)group.Children.Add(hint);
  group.Children.Add(border);
  var control=new ContentControl{Content=group,Focusable=false,ToolTip=time?
   T("0 sınırsızdır. Duraklamalar süreye dahil edilmez.","0 means unlimited. Pauses do not count."):
   T("Sınır geçici WAV dosyasına uygulanır. MP3 kayıt bitince oluşturulur.","Limit applies to the temporary WAV before MP3 conversion.")};
  Func<int> read=()=>ParseLimit(box.Text,time);
  Action paint=delegate{
   bool valid=read()>=0;
   hint.Text=time&&valid?T("0 = sınırsız","0 = unlimited"):range();
   AutomationProperties.SetName(box,name+" ("+LimitUnit(time,LargerUnit(time))+")");
   for(int i=0;i<units.Children.Count;i++){
    var option=(Button)units.Children[i];
    bool selected=(i==1)==LargerUnit(time);
    option.Foreground=BrushOf(selected?"accent":"sub");
    option.Background=selected?BrushOf("bg"):Brushes.Transparent;
   }
   hint.Foreground=BrushOf(valid?"sub":"warn");
   border.BorderBrush=!valid?BrushOf("warn"):box.IsKeyboardFocused?BrushOf("accent"):Brushes.Transparent;
  };
  Action commit=delegate{
   int n=read(),previous=time?DurationMinutes():SizeSetting();
   if(n<0){
    RecordingNotice(name+" · "+range()+T(" gir. Önceki değer korundu."," required. Previous value kept."));
    n=previous;
   }
   if(n!=previous){
    if(time)cfg.RecordingMinutes=n;else cfg.RecordingLimitMB=n;
    Persist();
    if(recordIndicator!=null)recordIndicator.RefreshPlan(true);
   }
   box.Text=saved();paint();
  };
  foreach(bool large in new[]{false,true}){
   string unit=LimitUnit(time,large);
   var button=new Button{Content=unit,Padding=new Thickness(0),Width=39,Height=25,FontSize=12};
   AutomationProperties.SetName(button,name+" · "+unit);
   button.Click+=delegate{
    if(LargerUnit(time)==large)return;
    commit();
    if(time)cfg.RecordingHours=large;else cfg.RecordingGB=large;
    box.Text=saved();paint();Persist();
    if(recordIndicator!=null)recordIndicator.RefreshPlan(true);
   };
   units.Children.Add(button);
  }
  box.TextChanged+=delegate{paint();};
  box.GotKeyboardFocus+=delegate{box.SelectAll();paint();};
  box.LostKeyboardFocus+=delegate{commit();};
  box.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.Escape)box.Text=saved();
   else if(e.Key!=System.Windows.Input.Key.Enter)return;
   e.Handled=true;
   if(read()<0){box.SelectAll();return;}
   commit();Btn("recordingTab").Focus();
  };
  border.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(units.IsMouseOver)return;
   if(!box.IsKeyboardFocused||!box.IsMouseOver){box.Focus();box.SelectAll();e.Handled=true;}
  };
  paint();Row(name,control);
 }
 static void RecordingOptions(){
  var pick=new Button{Width=208,Height=32,Padding=new Thickness(9,0,9,0),ToolTip=SaveFolder()};
  var path=SaveFolder();
  pick.Content=new TextBlock{Text="…  "+(String.IsNullOrEmpty(path)?T("Klasör seç","Choose folder"):new DirectoryInfo(path).Name),
   MaxWidth=182,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12.5};
  pick.Click+=delegate{
   try{
    var folder=FolderPicker.Select(new System.Windows.Interop.WindowInteropHelper(w).Handle,SaveFolder(),
     T("Kayıt klasörü","Recording folder"),T("Klasör seç","Select folder"));
    if(!String.IsNullOrEmpty(folder))Change(delegate{cfg.RecordingFolder=folder;});
   }catch(Exception e){RecordingNotice(T("Klasör seçilemedi. ","Could not select folder. ")+e.Message);}
  };
  Row(T("Kayıt klasörü","Recording folder"),pick);
  Toggle(T("Kayıt bitince sorma","Save without asking"),cfg.RecordingAuto,v=>cfg.RecordingAuto=v);
  Choice(T("Kayıt türü","Recording format"),cfg.RecordingMp3?"MP3":"WAV",new[]{0,1},i=>i==1?"MP3":"WAV",i=>cfg.RecordingMp3=i==1);
  LimitRow(false);
  LimitRow(true);
  rowGroup="controls";Txt("controlTitle").Text=T("Kayıt göstergesi","Recording indicator");
  Toggle(T("Sağ üstte göster","Show at top right"),cfg.ShowRecordIndicator,v=>cfg.ShowRecordIndicator=v);
  if(cfg.ShowRecordIndicator){
   var mode=ChoiceButton(IndicatorLabel(RecordMode),new[]{0,1,2},IndicatorLabel,n=>cfg.IndicatorMode=n);
   mode.Width=158;Row(T("Görünüm","Style"),mode);
   if(RecordMode!=0){
    Choice(T("Opaklık","Opacity"),PercentText(IndicatorOpacity),new[]{0,10,20,30,40,50,60,70,80,85,90,100},PercentText,
     v=>{if(RecordMode==1)cfg.CardOpacity=v;else cfg.IconOpacity=v;});
    Toggle(T("Otomatik simgeye küçült","Collapse to icon automatically"),cfg.IndicatorAutoIcon,v=>cfg.IndicatorAutoIcon=v);
    Toggle(T("Yalnızca kayıtta göster","Only while recording"),cfg.IndicatorOnlyLive,v=>cfg.IndicatorOnlyLive=v);
   }
  }
  rowGroup="rows";
 }
 static bool HasRecordingInput{get{var input=SelectedInput();return input!=null&&input.Online;}}
 static bool CanRecordMic{get{return HasRecordingInput&&!micBlocked&&!micState.Muted&&micState.Level>0;}}
 static bool CanRecordOutput{get{return !Master.Muted&&master>0&&Level>0&&!String.IsNullOrEmpty(ActiveKey);}}
 static void PauseRecording(){
  if(take==null||take.Stopping){RecordingNotice(T("Süren kayıt yok.","No recording in progress."));return;}
  take.Pause();RefreshRecordingControls();
 }
 static void RecordingLayout(){
  bool live=take!=null,mic=RecordingMic,main=live&&!mic;
  UI<Border>("pageBody").BorderBrush=live?recordingRed:BrushOf("edge");
  UI<Grid>("micSources").Visibility=mic?Visibility.Visible:Visibility.Collapsed;
  UI<Border>("micAppsPanel").Visibility=mic?Visibility.Collapsed:Visibility.Visible;
  UI<Grid>("outputSources").Visibility=main?Visibility.Visible:Visibility.Collapsed;
  UI<StackPanel>("outputPanel").Visibility=main?Visibility.Collapsed:Visibility.Visible;
  Btn("statusButton").Visibility=live?Visibility.Collapsed:Visibility.Visible;
  Btn("outputPause").Visibility=live?Visibility.Visible:Visibility.Collapsed;
  if(!live)return;
  string label=take.Paused?T("Devam et","Resume"):T("Duraklat","Pause");
  Txt("outputPauseLabel").Text=label;
  Txt("outputPauseIcon").Text=take.Paused?"\uE768":"\uE769";
  Btn("outputPause").IsEnabled=!take.Stopping;
  Tip("outputPause",label);Pick(Btn("outputPause"),take.Paused);
  if(mic){
   Txt("micTestLabel").Text=label;
   Txt("micTestIcon").Text=take.Paused?"\uE768":"\uE769";
   Btn("micTest").IsEnabled=!take.Stopping;
   Tip("micTest",label);Pick(Btn("micTest"),take.Paused);
  }
 }
 static readonly HashSet<string> recordDevices=new HashSet<string>(),recordApps=new HashSet<string>();
 static readonly HashSet<string> recordInputs=new HashSet<string>();
 static bool LastGeneralSource{
  get{return !take.Mic&&recordDevices.Count+recordApps.Count+recordInputs.Count<=1;}
 }
 static MicState RecordingInput(string path){
  if(testing)return micState!=null&&micState.Path==path?micState:null;
  try{return Master.Input(path);}
  catch(System.Runtime.InteropServices.COMException){return null;}
  catch(InvalidOperationException){return null;}
 }
 static void ToggleRecordingInput(string path){
  if(take==null||take.Mic||take.Stopping)return;
  if(recordInputs.Contains(path)){
   if(LastGeneralSource){
    RecordingNotice(T("Önce başka bir kaynak seç.","Select another source first."));return;
   }
   recordInputs.Remove(path);
  }else{
   if(sessionLocked||cfg.Paused)return;
   if(micBlocked||MicAccessBlocked()){
    RecordingNotice(T("Mikrofon eklenemedi. Windows erişimini aç.","Allow microphone access in Windows first."));return;
   }
   var state=RecordingInput(path);
   if(state==null||state.Muted||state.Level<=0){
    RecordingNotice(state==null?T("Mikrofon kullanılamıyor.","Microphone unavailable."):
     T("Kayda eklemek için mikrofonun sesini aç.","Unmute the microphone to include it."));return;
   }
   recordInputs.Add(path);
  }
  ClearRecordingNotice();RefreshSources(true);
 }
 static void AddRecordingInputs(List<TakeSource> specs,System.Text.StringBuilder stamp){
  if(!testing&&DateTime.UtcNow>=nextMicScan){
   nextMicScan=DateTime.UtcNow.AddSeconds(2);
   micBlocked=MicAccessBlocked();
   try{ScanInputs();}catch{inputs.Clear();}
  }
  bool lost=recordInputs.RemoveWhere(path=>micBlocked||!inputs.Any(e=>e.Online&&CapturePrefix+e.Id==path))>0;
  foreach(var ep in inputs.Where(e=>e.Online)){
   string path=CapturePrefix+ep.Id,name=InputName(ep);
   if(recordInputs.Contains(path)){
    var state=RecordingInput(path);
    if(state==null){recordInputs.Remove(path);lost=true;}
    else specs.Add(new TakeSource{Id="mic:"+path,Device=path,Name=name,Mic=true,
     Effects=InputEffects(state),Muted=state.Muted||state.Level<=0});
   }
   stamp.Append("|mic:"+path+name+recordInputs.Contains(path));
  }
  if(lost)RecordingNotice(T("Mikrofon bağlantısı veya izni kayboldu. Mikrofon kayıttan çıkarıldı.",
   "Microphone removed from the recording after losing connection or permission."));
 }
 static readonly Dictionary<string,ImageSource> recordingIcons=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
 static FrameworkElement RecordingAppIcon(SoundSession app){
  ImageSource image=null;
  if(!String.IsNullOrEmpty(app.Path)&&!recordingIcons.TryGetValue(app.Path,out image)){
   image=AppIconSource(app.Path);
   recordingIcons[app.Path]=image;
  }
  if(image!=null)return AppIconImage(image,18);
  var initial=String.IsNullOrEmpty(app.Name)?"♪":System.Globalization.StringInfo.GetNextTextElement(app.Name).ToUpperInvariant();
  return new Border{Width=18,Height=18,CornerRadius=new CornerRadius(5),Background=BrushOf("card"),
   Child=new TextBlock{Text=initial,FontSize=12,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,
    HorizontalAlignment=HorizontalAlignment.Center}};
 }
 static string sourceStamp;
 static AudioTake sourceOwner;
 static DateTime nextSources,windowScan;
 static List<SoundSession> windowApps=new List<SoundSession>();
 static bool readingWindows;
 static void RefreshWindowApps(){
  if(testing||readingWindows||DateTime.UtcNow<windowScan)return;
  windowScan=DateTime.UtcNow.AddSeconds(3);readingWindows=true;
  System.Threading.Tasks.Task.Run(delegate{
   var found=new List<SoundSession>();
   try{
    using(var current=Process.GetCurrentProcess()){
     foreach(var p in Process.GetProcesses())using(p){
      try{
       if(p.Id==current.Id||p.SessionId!=current.SessionId||p.MainWindowHandle==IntPtr.Zero)continue;
       var s=new SoundSession{Name=p.ProcessName};
       SessionAudio.IdentifyProcess(s,(uint)p.Id);
       if(!String.IsNullOrEmpty(s.Key))found.Add(s);
      }catch(Exception){}
     }
    }
   }finally{
    if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(delegate{if(take!=null||plan!=null)windowApps=found;readingWindows=false;}));
   }
  });
 }
 static void RefreshSources(bool force=false){
  if(take==null)return;
  if(sourceOwner!=take){
   sourceOwner=take;recordingIcons.Clear();recordDevices.Clear();recordApps.Clear();recordInputs.Clear();sourceStamp=null;
   if(!take.Mic)recordDevices.Add(take.Device);
   force=true;
  }
  if(!force&&DateTime.UtcNow<nextSources)return;
  nextSources=DateTime.UtcNow.AddMilliseconds(450);
  if(recordApps.Count>0||UI<Grid>(take.Mic?"micSources":"outputSources").IsVisible)RefreshWindowApps();
  var specs=new List<TakeSource>();
  if(take.Mic){
   var mic=inputs.Find(e=>CapturePrefix+e.Id==take.Device);
   specs.Add(new TakeSource{Id="mic",Device=take.Device,Mic=true,Name=mic==null?T("Mikrofon","Microphone"):InputName(mic)});
  }
  var devices=MixOutputs();
  var active=RecordingSessions();
  var apps=active.Concat(windowApps).GroupBy(s=>s.Key).OrderByDescending(g=>g.Any(s=>s.Playing)).ThenBy(g=>g.First().Name).ToList();
  bool removed=recordDevices.RemoveWhere(id=>!devices.Any(d=>d.Id==id))>0;
  removed|=recordApps.RemoveWhere(key=>!apps.Any(g=>g.Key==key))>0;
  if(removed)RecordingNotice(T("Bir kayıt kaynağı artık kullanılamıyor.","A recording source became unavailable."));
  var left=new List<Button>();var right=new List<Button>();
  var stamp=new System.Text.StringBuilder(cfg.English+"|"+cfg.Light);
  foreach(var ep in devices){
   string id=ep.Id,name=CompactDeviceName(ep);
   bool selected=recordDevices.Contains(id);
   stamp.Append(id+name+selected);
   if(selected)specs.Add(new TakeSource{Id="device:"+id,Device=id,Name=name,Muted=OutputSilent(id)||MixLimit(id)<=0});
  }
  if(!take.Mic)AddRecordingInputs(specs,stamp);
  var covered=new HashSet<string>(active.Where(s=>s.Playing&&recordDevices.Contains(s.Output)).Select(s=>s.Key));
  foreach(var g in apps){
   string key=g.Key,name=g.First().Name;
   bool included=covered.Contains(key),chosen=recordApps.Contains(key);
   stamp.Append(key+name+g.First().Path+included+chosen);
   if(!chosen||included)continue;
   var group=g.GroupBy(s=>s.Pid).Select(x=>x.First()).ToList();
   var roots=group.Count==1?new HashSet<uint>{group[0].Pid}:SessionAudio.AudioRoots(group);
   foreach(uint pid in roots)specs.Add(new TakeSource{Id="pid:"+pid+":"+key,Pid=pid,Name=name,App=key});
  }
  if(specs.Count==0&&!testing){StopRecording();return;}
  take.Sources=specs.ToArray();
  string caption=String.Join("   ·   ",specs.Select(s=>s.Name).Distinct());
  if(caption!=take.Caption){
   take.Caption=caption;DrawRecordingHeader();
   if(panel!=null)panel.UpdateRecordingReadout();
   UpdateIndicator();
  }
  if(stamp.ToString()==sourceStamp)return;
  sourceStamp=stamp.ToString();
  foreach(var ep in devices){
   string id=ep.Id;
   left.Add(SourceButton(CompactDeviceName(ep),recordDevices.Contains(id),false,delegate{
    if(!recordDevices.Contains(id)){
     recordDevices.Add(id);
     recordApps.RemoveWhere(k=>active.Any(s=>s.Key==k&&s.Playing&&s.Output==id));
    }else if(LastGeneralSource){
     RecordingNotice(T("Önce başka bir kaynak seç.","Select another source first."));return;
    }else recordDevices.Remove(id);
    RefreshSources(true);
   }));
  }
  foreach(var g in apps){
   string key=g.Key;
   bool all=covered.Contains(key);
   var b=SourceButton(g.First().Name,recordApps.Contains(key)||all,all,delegate{
    if(!ProcessAudio.Supported){RecordingNotice(T("Uygulama kaydı bu Windows sürümünde desteklenmiyor.","App recording is unsupported on this Windows version."));return;}
    if(all){
     foreach(var s in active.Where(s=>s.Key==key&&s.Playing))recordDevices.Remove(s.Output);
     recordApps.Add(key);
     RecordingNotice(T("Bu çıkışta yalnızca seçilen uygulama kayda dahil.","Only the selected app on this output is included."),NoticeKind.Info);
    }else if(!recordApps.Contains(key))recordApps.Add(key);
    else if(LastGeneralSource){
     RecordingNotice(T("Önce başka bir kaynak seç.","Select another source first."));return;
    }else recordApps.Remove(key);
    RefreshSources(true);
   },RecordingAppIcon(g.First()));
   right.Add(b);
  }
  var host=UI<Grid>(take.Mic?"micSources":"outputSources");
  host.Children.Clear();
  if(host.ColumnDefinitions.Count==0){host.ColumnDefinitions.Add(new ColumnDefinition());host.ColumnDefinitions.Add(new ColumnDefinition());}
  List<Button> mics=null;
  if(!take.Mic){
   mics=new List<Button>();
   foreach(var ep in inputs.Where(e=>e.Online)){
    string path=CapturePrefix+ep.Id;
    var button=SourceButton(InputName(ep),recordInputs.Contains(path),false,()=>ToggleRecordingInput(path));
    button.Tag=path;mics.Add(button);
   }
  }
  SourceColumn(host,0,T("Ses çıkışları","Outputs"),left,mics);
  SourceColumn(host,1,T("Uygulamalar","Apps"),right);
 }
 static Button SourceButton(string name,bool selected,bool covered,Action onClick,FrameworkElement appIcon=null){
  var face=new DockPanel();
  var mark=Glyph(covered?"\uE71B":selected?"\uE73E":"\uE710");
  mark.FontSize=13;
  if(appIcon!=null){
   appIcon.Margin=new Thickness(0,0,7,0);face.Children.Add(appIcon);
   DockPanel.SetDock(mark,Dock.Right);mark.Margin=new Thickness(5,0,0,0);
  }else mark.Margin=new Thickness(0,0,7,0);
  face.Children.Add(mark);
  face.Children.Add(new TextBlock{Text=name,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
  var b=new Button{Height=32,Padding=new Thickness(8,0,8,0),FontSize=12,Margin=new Thickness(0,0,2,4),
   Content=face,HorizontalContentAlignment=HorizontalAlignment.Stretch,ToolTip=name+" · "+(covered?
   T("Çıkıştan dahil. Yalnız bu uygulamayı almak için tıkla.","Included via output. Click to isolate this app."):
   selected?T("Kayıttan çıkar","Remove from recording"):T("Kayda ekle","Include in recording"))};
  AutomationProperties.SetName(b,(string)b.ToolTip);Pick(b,selected);
  b.Click+=delegate{if(take!=null&&!take.Stopping)onClick();};return b;
 }
 static DockPanel SourceList(string label,List<Button> buttons,bool compact){
  var body=new DockPanel();
  var heading=new TextBlock{Text=label,FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(3,0,0,compact?5:8)};
  DockPanel.SetDock(heading,Dock.Top);body.Children.Add(heading);
  var rows=new StackPanel();
  foreach(var b in buttons){
   if(compact){b.Height=28;b.Margin=new Thickness(0,0,2,3);}
   rows.Children.Add(b);
  }
  if(buttons.Count==0)rows.Children.Add(new TextBlock{Text=T("Kaynak yok","No sources"),Foreground=BrushOf("sub"),FontSize=12});
  body.Children.Add(new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  return body;
 }
 static void SourceColumn(Grid host,int column,string label,List<Button> buttons,List<Button> mics=null){
  FrameworkElement body=SourceList(label,buttons,mics!=null);
  if(mics!=null){
   var groups=new Grid();
   groups.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
   groups.RowDefinitions.Add(new RowDefinition{Height=new GridLength(mics.Count>1?89:59)});
   if(mics.Count>1)body.Margin=new Thickness(0,0,0,4);
   groups.Children.Add(body);
   var micGroup=SourceList(T("Ses girişleri","Inputs"),mics,true);
   micGroup.Margin=new Thickness(0,5,0,0);
   Grid.SetRow(micGroup,1);groups.Children.Add(micGroup);
   body=groups;
  }
  var card=new Border{Child=body,CornerRadius=new CornerRadius(15),Padding=new Thickness(10,11,8,6),
   Background=BrushOf("card"),Margin=new Thickness(column==0?0:4,0,column==0?4:0,0)};
  Grid.SetColumn(card,column);host.Children.Add(card);
 }
}
