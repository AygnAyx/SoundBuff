using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

partial class Ses {
 // This stage holds identifiers only. No audio client, file or timer is started
 // before the explicit confirmation.
 sealed class RecordingPlan {
  internal bool Output,Input,Apps,MicFirst,Folded,Hidden;
  internal string OutputId,InputPath,Error,Foreground;
  internal int List=-1;
  internal readonly HashSet<string> Selected=new HashSet<string>();
  internal readonly Dictionary<string,DateTime> Heard=new Dictionary<string,DateTime>();
  internal bool Any{get{return Output||Input||Apps;}}
  internal bool Ready{get{return Any&&(!Output||OutputId!=null)&&(!Input||InputPath!=null)&&(!Apps||Selected.Count>0);}}
  internal void Enable(int kind,bool on){
   if(!Any&&on)MicFirst=kind==1;
   if(kind==0)Output=on;
   if(kind==1){Input=on;if(!on)MicFirst=false;}
   if(kind==2)Apps=on;
   if(Input&&!Output&&!Apps)MicFirst=true;
   List=on&&kind==2?kind:-1;Error=null;
  }
 }
 static RecordingPlan plan;
 static bool ChoosingApps{get{return plan!=null&&!plan.Hidden&&!plan.Folded&&plan.List==2;}}
 [DllImport("user32.dll",EntryPoint="GetWindow")]static extern IntPtr NextRecordingWindow(IntPtr window,uint command);
 [DllImport("user32.dll",EntryPoint="IsWindowVisible")]static extern bool VisibleRecordingWindow(IntPtr window);
 [DllImport("user32.dll",EntryPoint="IsIconic")]static extern bool MinimizedRecordingWindow(IntPtr window);
 static string TopRecordingApp(IEnumerable<SoundSession> candidates){
  if(testing)return plan.Foreground;
  var front=ForegroundApp();
  if(front!=null)return front;
  // When SoundBuff itself is active, use the highest visible candidate below it.
  var windows=candidates.Where(s=>s.Pid!=0).GroupBy(s=>s.Pid).ToDictionary(g=>g.Key,g=>g.First().Key);
  var h=GetForegroundWindow();
  for(int i=0;i<256&&h!=IntPtr.Zero;i++,h=NextRecordingWindow(h,2)){
   if(!VisibleRecordingWindow(h)||MinimizedRecordingWindow(h))continue;
   uint pid;GetWindowThreadProcessId(h,out pid);string key;
   if(windows.TryGetValue(pid,out key))return key;
  }
  return null;
 }
 static List<SoundSession> RecordingSessions(){
  return lastSessions.Where(s=>!s.Copied&&s.Pid>0&&!String.IsNullOrEmpty(s.Key)&&s.Key!="system").ToList();
 }
 static List<SoundSession> PlanApps(){
  var all=RecordingSessions().Concat(windowApps).ToList();
  plan.Foreground=TopRecordingApp(all);
  return all.GroupBy(s=>s.Key).Select(g=>g.First()).OrderByDescending(s=>s.Key==plan.Foreground)
   .ThenByDescending(s=>HeardApp(s.Key)).ThenBy(s=>s.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
 }
 static bool HeardApp(string key){
  DateTime until;return plan.Heard.TryGetValue(key,out until)&&until>DateTime.UtcNow;
 }
 static void ForegroundRecording(SoundSession app){
  if(app==null||String.IsNullOrEmpty(app.Key)){
   NotifyKey(T("Öndeki uygulamaya erişilemedi.","Active application unavailable."));return;
  }
  if(take!=null){
   if(take.AppOnly&&recordApps.Count==1&&recordApps.Contains(app.Key))StopRecording();
   else RecordingNotice(T("Önce süren kaydı bitir.","Finish the active recording first."));
   return;
  }
  if(!testing&&!ProcessAudio.Supported){
   RecordingNotice(T("Windows uygulama kaydını desteklemiyor.","App recording is unsupported."));return;
  }
  OpenRecordingPlan(2,app);
 }
 static void OpenRecordingPlan(int kind,SoundSession app=null){
  if(take!=null||savingTake||sessionLocked||exiting||cfg.Paused)return;
  if(plan==null){
   if(!testing){Refresh(false);PollMic(true);windowScan=DateTime.MinValue;}
   var device=MixOutputs().FirstOrDefault();
   var input=SelectedInput()??inputs.FirstOrDefault(x=>x.Online);
   plan=new RecordingPlan{OutputId=device==null?null:device.Id,InputPath=input==null?null:CapturePrefix+input.Id};
  }
  plan.Hidden=plan.Folded=false;
  if(kind>=0)plan.Enable(kind,true);
  if(app!=null){
   if(!windowApps.Any(x=>x.Pid==app.Pid&&x.Key==app.Key))windowApps.Add(app);
   plan.Selected.Add(app.Key);plan.Foreground=app.Key;
   if(!testing){PollMixer(allApps:true);RefreshWindowApps();}
  }
  ClearRecordingNotice();
  UpdateIndicator();
  if(recordIndicator!=null)recordIndicator.RefreshPlan(true);
 }
 static void CloseRecordingPlan(){
  plan=null;windowApps.Clear();recordingIcons.Clear();
  UpdateIndicator();
 }
 static void PlanError(string error){
  plan.Error=error;
  if(recordIndicator!=null)recordIndicator.RefreshPlan(true);
 }
 static void ConfirmRecording(){
  var p=plan;
  if(p==null||p.Hidden||p.Folded||!p.Ready||take!=null||savingTake||exiting||sessionLocked||cfg.Paused)return;
  if(!testing){Refresh(false);PollMixer(allApps:true);if(p.Input)PollMic(true);}
  if(plan!=p)return;
  if(p.Output&&(!MixOutputs().Any(x=>x.Id==p.OutputId)||OutputSilent(p.OutputId)||
    (p.OutputId==ActiveKey?!CanRecordOutput:MixLimit(p.OutputId)<=0))){
   PlanError(T("Çıkışı aç veya başka bir aygıt seç.","Unmute the output or choose another device."));return;
  }
  MicState input=null;
  if(p.Input){
   if(micBlocked||MicAccessBlocked()){PlanError(T("Windows mikrofon iznini aç.","Allow microphone access in Windows."));return;}
   input=RecordingInput(p.InputPath);
   if(input==null||!inputs.Any(e=>e.Online&&CapturePrefix+e.Id==p.InputPath)||input.Muted||input.Level<=0){
    PlanError(T("Mikrofonu aç veya başka bir giriş seç.","Unmute the microphone or choose another input."));return;
   }
  }
  if(p.Apps){
   if(!testing&&!ProcessAudio.Supported){PlanError(T("Windows uygulama kaydını desteklemiyor.","App recording is unsupported."));return;}
   var apps=RecordingSessions().Concat(windowApps).ToList();
   foreach(var key in p.Selected.ToArray()){
    if(!apps.Any(s=>s.Key==key&&(testing||SessionAudio.Matches(s.Pid,key)))){
     p.Selected.Remove(key);p.List=2;
     PlanError(T("Uygulama kapandı. Seçimi güncelle.","An app closed. Update your selection."));return;
    }
    var streams=apps.Where(s=>s.Key==key&&s.Playing).ToList();
    if(streams.Count>0&&streams.All(s=>s.Muted||s.Level==0||OutputSilent(s.Output))){
     PlanError(streams[0].Name+T(" sessizde. Sesini aç."," is muted. Unmute it first."));return;
    }
   }
  }
  bool mic=p.Input&&p.MicFirst;
  plan=null;ClearRecordingNotice();
  if(p.Input)StopPreview();
  try{
   take=new AudioTake(mic,mic?p.InputPath:p.Output?p.OutputId:null,mic?InputEffects(input):null){
    Input=mic?input:null,AppOnly=p.Apps&&!p.Output&&!p.Input,
    MaxBytes=SizeSetting()*1024L*1024,LimitSeconds=DurationMinutes()*60,Mp3=cfg.RecordingMp3,Auto=cfg.RecordingAuto,Folder=SaveFolder()};
   sourceOwner=take;sourceStamp=null;
   recordDevices.Clear();recordInputs.Clear();recordApps.Clear();
   if(p.Output)recordDevices.Add(p.OutputId);
   if(p.Input&&!mic)recordInputs.Add(p.InputPath);
   if(p.Apps)recordApps.UnionWith(p.Selected);
   RefreshSources(true);
   if(take.Stopping||take.Sources.Length==0)throw new InvalidOperationException(T("Kaynak bulunamadı.","No sources available."));
   if(!testing){Page(false);ShowApps(false,mic);take.Start();takeTimer.Start();}
  }catch(Exception e){
   if(take!=null)take.Stopping=true;
   take=null;sourceOwner=null;plan=p;PlanError(T("Kayıt başlatılamadı. ","Could not record. ")+e.Message);
  }
  RefreshRecordingControls();
 }

 sealed partial class RecordingIndicator {
  readonly DispatcherTimer scan=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
  internal Button startRecording,chooseApps;
  string layoutKey;
  internal ScrollViewer choices;
  int previousList=-1;
  void ClearPlanControls(){
   scan.Stop();startRecording=chooseApps=null;choices=null;layoutKey=null;
  }
  void InitPlan(){
   scan.Tick+=delegate{
    if(plan==null){scan.Stop();return;}
    if(win.IsMouseCaptureWithin||Fading)return;
    if(ChoosingApps){RefreshWindowApps();PollMixer(allApps:true);}
    else if(plan.List==1)PollMic(true);
    RefreshPlan(false);
   };
  }
  static string PlanSymbol(){
   return plan.Input&&!plan.Output&&!plan.Apps?"\uE720":plan.Output&&!plan.Input&&!plan.Apps?"\uE767":plan.Apps&&!plan.Output&&!plan.Input?"\uECAA":null;
  }
  void FoldPlan(){
   EndTransition(false);
   pointer.Stop();ClearPlanControls();foldedIcon=AutoIcon;
   if(!foldedIcon)preview=false;
   current=null;primary=secondary=null;expanded=false;mode=4;light=cfg.Light;english=cfg.English;StyleWindow();
   frame.CornerRadius=new CornerRadius(12);frame.Background=BrushOf("card");frame.BorderBrush=BrushOf("edge");
   var bar=new DockPanel{Margin=new Thickness(3)};
   var cancel=PlanButton(T("Vazgeç","Cancel"),CloseRecordingPlan,28);
   cancel.Width=28;cancel.Content=Glyph("\uE8BB");cancel.Padding=new Thickness(0);cancel.Background=Brushes.Transparent;
   DockPanel.SetDock(cancel,Dock.Right);bar.Children.Add(cancel);
   string title=T("Kayıt seçimi","Recording setup");
   var open=PlanButton(title,()=>Expand(true),28);
   open.Background=Brushes.Transparent;
   if(foldedIcon&&preview){
    paused=false;Build();source.Text=T("Seçimi düzenle","Edit selection");
    SetOpacity(1);WatchPointer();
   }else if(foldedIcon){
    frame.CornerRadius=new CornerRadius(20);
    open.Content=CompactIcon();
    open.Height=open.Width=38;open.Padding=new Thickness(0);
    open.HorizontalContentAlignment=HorizontalAlignment.Center;
    frame.Child=open;win.Width=win.Height=40;SetOpacity(hovered?1:IndicatorOpacity/100.0);
   }else{
    open.Content=WithIcon(Glyph("\uE7C8"),title,"accent","\uE70D");
    bar.Children.Add(open);frame.Child=bar;
    win.Width=cfg.English?194:172;win.Height=36;SetOpacity(1);
   }
   var area=SystemParameters.WorkArea;
   win.Left=Math.Max(area.Left,area.Right-win.Width-18);win.Top=area.Top+44;
  }
  internal void ShowPlan(){
   if(Fading&&!AutoIcon){EndTransition(true);SetOpacity(1);}
   if(plan.Folded){
    if(mode!=4||light!=cfg.Light||english!=cfg.English||foldedIcon!=AutoIcon)FoldPlan();
    else if(foldedIcon&&!Fading)SetOpacity(preview||hovered?1:IndicatorOpacity/100.0);
    if(!testing&&!win.IsVisible)win.Show();
    return;
   }
   if(mode!=3||light!=cfg.Light||english!=cfg.English){
    EndTransition(false);
    preview=false;current=null;expanded=true;mode=3;light=cfg.Light;english=cfg.English;StyleWindow();
    layoutKey=null;previousList=-1;choices=null;
    foreach(string key in new[]{"chip","hover","ink","accent","edge","minusHover","plusHover"})win.Resources[key]=BrushOf(key);
    frame.ToolTip=null;frame.CornerRadius=new CornerRadius(14);frame.Background=BrushOf("bg");
    frame.BorderThickness=new Thickness(1);frame.BorderBrush=BrushOf("edge");
    if(!testing)scan.Start();
    RefreshPlan(true);
   }
   if(!testing&&!win.IsVisible)win.Show();
   WatchPointer();
  }
  internal void Choose(int kind,bool picker){
   var p=plan;if(p==null)return;
   bool active=kind==0?p.Output:kind==1?p.Input:p.Apps;
   int open=p.List;
   p.Enable(kind,picker||!active);
   if(picker)p.List=open==kind?-1:kind;
   if(ChoosingApps){RefreshWindowApps();PollMixer(allApps:true);}
   if(p.List==1&&!testing)PollMic(true);
   RefreshPlan(true);
  }
  Button PlanButton(string text,Action action,double height=38){
   var b=ActionButton(text,action);b.Margin=new Thickness(0);b.Height=height;
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Padding=new Thickness(7,0,7,0);
   return b;
  }
  static DockPanel WithIcon(FrameworkElement icon,string title,string color,string end=null){
   var face=new DockPanel();icon.Margin=new Thickness(0,0,6,0);face.Children.Add(icon);
   if(end!=null){
    var suffix=Glyph(end);suffix.FontSize=12;suffix.Margin=new Thickness(4,0,0,0);suffix.Foreground=BrushOf(color);
    DockPanel.SetDock(suffix,Dock.Right);face.Children.Add(suffix);
   }
   face.Children.Add(Label(title,12.5,color));return face;
  }
  Grid Category(int kind,string title,string symbol,bool active,string text){
   var row=new Grid{Margin=new Thickness(0,0,0,5)};
   row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(144)});row.ColumnDefinitions.Add(new ColumnDefinition());
   string ink=active?"accent":"ink";
   var select=PlanButton(title,()=>Choose(kind,false),34);
   var icon=Glyph(symbol);icon.Foreground=BrushOf(ink);
   select.Content=WithIcon(icon,title,ink,active?"\uE73E":null);
   select.Background=BrushOf(active?"tint":"card");
   if(kind==0)primary=select;else if(kind==1)secondary=select;else chooseApps=select;
   row.Children.Add(select);
   var pick=PlanButton(text,()=>Choose(kind,true),34);
   pick.ToolTip=text;pick.Margin=new Thickness(6,0,0,0);pick.Background=BrushOf("card");
   var line=new DockPanel();
   var arrow=Glyph(plan.List==kind?"\uE70E":"\uE70D");arrow.FontSize=12;arrow.Foreground=BrushOf("sub");
   DockPanel.SetDock(arrow,Dock.Right);line.Children.Add(arrow);
   var label=Label(text,12,active?"ink":"sub");label.Margin=new Thickness(0,0,5,0);line.Children.Add(label);
   pick.Content=line;Grid.SetColumn(pick,1);row.Children.Add(pick);return row;
  }
  Button Option(string name,FrameworkElement icon,bool selected,Action action,string status=null){
   var b=PlanButton(name,action,30);b.Margin=new Thickness(0,0,0,3);
   b.ToolTip=name;b.Background=BrushOf(selected?"tint":"card");
   var face=WithIcon(icon,name,selected?"accent":"ink",selected?"\uE73E":"\uE710");
   if(status!=null){
    var tag=Label(status,11,"accent");tag.Margin=new Thickness(5,0,2,0);
    DockPanel.SetDock(tag,Dock.Right);face.Children.Insert(face.Children.Count-1,tag);
   }
   b.Content=face;return b;
  }
  internal void RefreshPlan(bool force){
   var p=plan;if(p==null||mode!=3)return;
   var outputs=MixOutputs();var mics=inputs.Where(i=>i.Online).ToList();
   var apps=p.Apps||p.List==2?PlanApps():new List<SoundSession>();
   var output=outputs.Find(x=>x.Id==p.OutputId);
   var mic=mics.Find(x=>CapturePrefix+x.Id==p.InputPath);
   string outputName=output==null?T("Çıkış seç","Select output"):CompactDeviceName(output);
   string inputName=mic==null?T("Mikrofon seç","Select mic"):InputName(mic);
   string appName=T("Uygulama seç","Choose apps");
   if(p.Selected.Count>1)appName=p.Selected.Count+T(" uygulama"," apps");
   else if(p.Selected.Count==1){
    var chosen=apps.Find(x=>p.Selected.Contains(x.Key));
    if(chosen!=null)appName=chosen.Name;
   }
   string stamp=outputName+inputName+appName+p.Foreground+String.Join(",",apps.Select(x=>x.Key+x.Name+HeardApp(x.Key)))+
    String.Join(",",outputs.Select(x=>x.Id))+String.Join(",",mics.Select(x=>x.Id));
   if(!force&&layoutKey==stamp)return;
   layoutKey=stamp;
   double scroll=choices!=null&&p.List==previousList?choices.VerticalOffset:0;
   previousList=p.List;choices=null;
   var stack=new StackPanel{Margin=new Thickness(10,6,10,10)};
   var top=new DockPanel{Margin=new Thickness(0,0,0,5)};
   var close=PlanButton(T("Vazgeç","Cancel"),CloseRecordingPlan,30);
   close.Content=Glyph("\uE8BB");close.Width=32;close.Padding=new Thickness(0);close.Background=Brushes.Transparent;
   DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
   var gear=PlanButton(T("Kayıt ayarları","Recording settings"),delegate{CloseRecordingPlan();Go(true);},30);
   gear.Content=Glyph("\uE713");gear.Width=32;gear.Padding=new Thickness(0);gear.Background=Brushes.Transparent;
   DockPanel.SetDock(gear,Dock.Right);top.Children.Add(gear);
   var badge=Glyph("\uE7C8");badge.Foreground=BrushOf("minusInk");badge.Margin=new Thickness(3,0,9,0);top.Children.Add(badge);
   top.Children.Add(Label(T("Kayıt kaynakları","Recording sources"),14,"ink"));stack.Children.Add(top);
   stack.Children.Add(Category(0,T("Ses kaydı","Output audio"),"\uE767",p.Output,p.Output?outputName:T("Çıkış seç","Select output")));
   stack.Children.Add(Category(1,T("Mikrofon kaydı","Microphone"),"\uE720",p.Input,p.Input?inputName:T("Mikrofon seç","Select mic")));
   stack.Children.Add(Category(2,T("Uygulama kaydı","App audio"),"\uECAA",p.Apps,appName));
   if(p.List>=0){
    var rows=new StackPanel();
    if(p.List==0)foreach(var item in outputs){
     string id=item.Id;
     rows.Children.Add(Option(CompactDeviceName(item),Glyph(OutputGlyph(item)),id==p.OutputId,
      delegate{p.OutputId=id;p.List=-1;p.Error=null;RefreshPlan(true);},id==ActiveKey?T("Varsayılan","Default"):null));
    }
    if(p.List==1)foreach(var item in mics){
     string path=CapturePrefix+item.Id;
     rows.Children.Add(Option(InputName(item),Glyph("\uE720"),path==p.InputPath,
      delegate{p.InputPath=path;p.List=-1;p.Error=null;RefreshPlan(true);}));
    }
    if(p.List==2)foreach(var item in apps){
     string key=item.Key;
     rows.Children.Add(Option(item.Name,RecordingAppIcon(item),p.Selected.Contains(key),delegate{
      if(!p.Selected.Remove(key))p.Selected.Add(key);p.Error=null;RefreshPlan(true);
     },p.Foreground==key?T("Önde","Foreground"):HeardApp(key)?T("Ses var","Audio"):null));
    }
    if(rows.Children.Count==0)rows.Children.Add(Label(T("Kullanılabilir kaynak yok","No available sources"),12,"sub"));
    choices=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(70,Math.Min(165,SystemParameters.WorkArea.Height-295)),
     Margin=new Thickness(0,1,0,5)};
    stack.Children.Add(choices);if(scroll>0)choices.ScrollToVerticalOffset(scroll);
   }
   bool overlap=p.Output&&p.Apps&&lastSessions.Any(x=>p.Selected.Contains(x.Key)&&x.Output==p.OutputId&&x.Playing&&!x.Copied);
   string message=p.Error??(overlap?T("Uygulama bu çıkışta zaten duyuluyor. Yalnızca uygulama için “Ses kaydı” seçimini kaldır.","Output already includes this app. Deselect output to isolate it."):
    p.Apps&&p.Selected.Count==0?T("Listeden en az bir uygulama seç.","Select at least one app."):
    !p.Any?T("Bir veya birden fazla kaynak seç.","Choose one or more sources."):
    (cfg.RecordingMp3?"MP3":"WAV")+"   ·   "+SizeLabel(SizeSetting())+"   ·   "+DurationLabel(DurationMinutes()));
   var help=Label(message,12,p.Error==null?"sub":"warn");help.TextWrapping=TextWrapping.Wrap;
   help.Margin=new Thickness(3,3,2,2);stack.Children.Add(help);
   startRecording=null;
   if(p.Any){
    var start=startRecording=PlanButton(T("Kaydı başlat","Start recording"),ConfirmRecording,33);
    start.Margin=new Thickness(0,6,0,0);start.Background=BrushOf("accent");start.Foreground=BrushOf("onAccent");
    var face=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
    face.Children.Add(new Border{Width=12,Height=12,CornerRadius=new CornerRadius(6),Background=recordingRed,Margin=new Thickness(0,0,8,0)});
    face.Children.Add(Label(T("Kaydı başlat","Start recording"),14,"onAccent"));start.Content=face;
    start.IsEnabled=p.Ready&&(!p.Output||output!=null)&&(!p.Input||mic!=null);
    start.Opacity=start.IsEnabled?1:.5;stack.Children.Add(start);
   }
   win.Width=344;frame.Child=stack;stack.Measure(new Size(win.Width-2,double.PositiveInfinity));
   win.Height=Math.Ceiling(stack.DesiredSize.Height)+2;if(!Fading)SetOpacity(1);
   var area=SystemParameters.WorkArea;
   win.Left=Math.Max(area.Left,area.Right-win.Width-18);
   win.Top=area.Top+Math.Max(0,Math.Min(44,area.Height-win.Height));
  }
 }
}
