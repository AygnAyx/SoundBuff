using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Ses {
 static void BindMic(){
  micMeter=new LevelMeter(true);
  UI<Grid>("micMeterHost").Children.Add(micMeter);
  micMeter.IsVisibleChanged+=delegate{micMeter.Sync();};
  UI<Slider>("micGain").Template=slider.Template;
  VolumeHint.Bind(UI<Slider>("micGain"));
  UI<Slider>("micGain").ValueChanged+=(s,e)=>ChangeMic(AppPercent(e.NewValue));
  Btn("micLevels").Click+=delegate{ShowApps(false,true);};
  Btn("micDevice").Click+=delegate{PickInput();};
  Btn("micMute").Click+=delegate{ChangeMic(-1,true);};
  Btn("micMinus").Click+=delegate{if(PanelInput!=null)ChangeMic(Math.Max(0,MicLevel-cfg.Step));};
  Btn("micPlus").Click+=delegate{if(PanelInput!=null)ChangeMic(Math.Min(cfg.MicBoost?1000:100,MicLevel+cfg.Step));};
  Btn("micProcess").Click+=delegate{micTools=false;Rows();};
  Btn("micExtras").Click+=delegate{micTools=true;Rows();};
  Btn("micSettingsTab").Click+=delegate{OpenMicSettings();};
  Btn("openNoise").Click+=delegate{OpenMicSettings();};
  UI<CheckBox>("micNoiseOn").Click+=delegate{
   cfg.MicNoise=UI<CheckBox>("micNoiseOn").IsChecked==true;Persist();UpdateVoice();DrawMic();
  };
  Btn("micTest").Click+=delegate{if(RecordingMic)PauseRecording();else if(previewMic==null&&micBlocked)OpenMicPrivacy();else TestMic();};
  Btn("stopLiveTest").Click+=delegate{StopPreview();DrawMic();};
  Btn("micHelp").Click+=delegate{MicHelp();};
  UI<CheckBox>("virtualMic").Click+=delegate{
   cfg.VirtualMic=UI<CheckBox>("virtualMic").IsChecked==true;
   if(!cfg.VirtualMic)StopFeeds();
   micError=null;Persist();PollMic(true);
  };
  if(testing)return;
  BindLockMute();
  micTimer.Tick+=delegate{PollMic();};micTimer.Start();
 }
 static void PickInput(){
  PollMic(true);
  var b=Btn("micDevice");
  var pop=new Popup{PlacementTarget=b,Placement=PlacementMode.Bottom,VerticalOffset=3,AllowsTransparency=true,StaysOpen=false};
  var rows=new StackPanel();
  var box=new Border{CornerRadius=new CornerRadius(12),Background=BrushOf("bg"),BorderBrush=BrushOf("edge"),BorderThickness=new Thickness(1),
   Width=b.ActualWidth,Padding=new Thickness(5),Child=new ScrollViewer{Content=rows,MaxHeight=235,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}};
  foreach(System.Collections.DictionaryEntry e in w.Resources)box.Resources[e.Key]=e.Value;
  pop.Child=box;
  foreach(var input in new Endpoint[]{null}.Concat(inputs)){
   string path=input==null?"":CapturePrefix+input.Id;
   string title=input==null?T("Windows varsayılanı","Windows default"):InputName(input);
   var choice=new Button{Style=(Style)w.FindResource(typeof(Button)),Height=36,Margin=new Thickness(1),HorizontalContentAlignment=HorizontalAlignment.Stretch,
    Content=new TextBlock{Text=title,TextTrimming=TextTrimming.CharacterEllipsis},ToolTip=title,FontFamily=w.FontFamily};
   AutomationProperties.SetName(choice,title);
   Pick(choice,cfg.MicId==path);
   choice.Click+=delegate{
    pop.IsOpen=false;ReleaseHold();StopPreview();StopFeeds();cfg.MicId=path;micError=null;Persist();PollMic(true);
   };
   rows.Children.Add(choice);
  }
  pop.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)pop.IsOpen=false;};
  pop.IsOpen=true;
 }
 static void MicHelp(){
  var text=T("1. VB-CABLE sürücüsünü kur ve bilgisayarı yeniden başlat.\n\n2. SoundBuff’ta fiziksel mikrofonu seç ve Sanal mikrofon’u aç.\n\n3. Hedef uygulamanın mikrofon ayarında CABLE Output’u seç. Mikrofonu kullanırken aşağıdaki listede Bağla’ya bas.\n\nHer uygulama için ayrı bir kablo gerekir. Kabloyu varsayılan çıkış yapma. Doğrudan mikrofon kullanan uygulamalar bu ayardan etkilenmez.\n\nVB-CABLE sayfası açılsın mı?",
   "1. Install VB-CABLE and restart Windows.\n\n2. Select a physical microphone and enable Virtual mic.\n\n3. Select CABLE Output in the target app and start using its mic. Click Connect in the list below.\n\nUse a separate cable per app. Keep it off the default output. Apps accessing the physical input directly are unaffected.\n\nOpen the VB-CABLE website?");
  if(MessageBox.Show(w,text,"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.No)==MessageBoxResult.Yes){
   try{System.Diagnostics.Process.Start("https://vb-audio.com/Cable/");}catch{MessageBox.Show(w,"https://vb-audio.com/Cable/","SoundBuff");}
  }
 }
 static void DrawMic(){
  if(!micTab||paintingMic)return;
  paintingMic=true;
  try{
   var state=PanelInput;
   var source=state==null?null:inputs.Find(x=>CapturePrefix+x.Id==state.Path);
   bool ok=state!=null,enabled=ok&&!cfg.Paused,muted=ok&&state.Muted;
   int level=MicLevel;
   string label=source==null?T("Giriş aygıtı bulunamadı","Input unavailable"):InputName(source);
   if(source!=null&&cfg.MicId==""&&micState!=null&&micState.Path==state.Path)label=T("Varsayılan","Default")+" · "+label;
   if(source==null&&inputs.Count>0)label=T("Bir giriş aygıtı seç","Select an input device");
   Txt("micName").Text=label;Tip("micDevice",label);
   Tip("micPlus",T("Mikrofon sesini artır","Increase input volume"));Tip("micMinus",T("Mikrofon sesini azalt","Decrease input volume"));
   Btn("micPlus").IsEnabled=enabled&&level<(cfg.MicBoost?1000:100);Btn("micMinus").IsEnabled=enabled&&level>0;
   Txt("micValue").Text=ok?P(muted?0:level):"—";
   Txt("micValue").Foreground=enabled&&!muted?new SolidColorBrush(ReadingColor(level)):BrushOf("sub");
   var bar=UI<Slider>("micGain");
   AutomationProperties.SetName(bar,T("Mikrofon ses seviyesi","Microphone volume"));
   PaintMicBar(bar,level);
   bar.IsEnabled=enabled;bar.Opacity=muted||!enabled?.4:1;

   Btn("micMute").IsEnabled=enabled&&!TalkArmed&&holding==null;Pick(Btn("micMute"),muted);
   Txt("micMuteIcon").Text=muted?"\uEC54":"\uE720";
   Txt("micMuteLabel").Text=TalkArmed?T("Bas-konuş","Push-to-talk"):muted?T("Mikrofonu aç","Unmute mic"):T("Sessize al","Mute mic");
   Tip("micMute",Txt("micMuteLabel").Text);
   bool testingMic=previewMic!=null;
   Btn("stopLiveTest").Content=T("Testi durdur","Stop test");
   Btn("stopLiveTest").Visibility=testingMic?Visibility.Visible:Visibility.Collapsed;
   Btn("micTest").IsEnabled=testingMic||enabled&&!muted&&level>0&&!Master.Muted&&master>0;
   Txt("micTestIcon").Text=testingMic?"\uE71A":"\uE768";
   Txt("micTestLabel").Text=testingMic?T("Durdur","Stop"):T("Test et","Test mic");
   if(micBlocked&&!testingMic){
    Btn("micTest").IsEnabled=true;
    Txt("micTestLabel").Text=T("İzin ayarları","Permissions");
    Txt("micTestIcon").Text="\uE713";
   }
   Tip("micTest",Txt("micTestLabel").Text);Pick(Btn("micTest"),testingMic);
   Txt("micHint").Text=micError??(cfg.Paused?T("SoundBuff pasif.","SoundBuff is paused."):
    !ok?(inputs.Count==0?T("Mikrofonu bağla veya Windows’ta etkinleştir.","Connect or enable a microphone in Windows."):T("Bağlı bir mikrofon seç.","Choose a connected microphone.")):
    (testingMic&&previewMic.EchoUnavailable||feeds.Values.Any(f=>f.EchoUnavailable))?T("Yankı için varsayılan çıkışa erişilemiyor.","Echo reference unavailable."):
    testingMic?(previewMic.Playing?T("Canlı dinleme açık · Bitirmek için Durdur’a bas.","Monitoring live · Press Stop to finish."):T("Canlı dinleme başlatılıyor…","Starting live monitoring…")):
    muted?T("Mikrofon kapalı · Kayıtlı düzey ","Mic muted · Saved level ")+P(level):
    Master.Muted||master<=0?T("Test için varsayılan çıkışın sesini aç.","Unmute the default output to test."):
    level>100?T("Yükseltme testte, kayıtta ve sanal girişlerde geçerli.","Boost applies to tests, recordings and virtual inputs."):
    T("Canlı test için kulaklık kullan. Hoparlörde ötme olabilir.","Use headphones for live monitoring to avoid feedback."));
   if(micBlocked&&!testingMic)Txt("micHint").Text=T("Windows’ta mikrofon ve masaüstü uygulama erişimini aç.","Allow microphone and desktop app access in Windows.");
   micMeter.SetLevel(level);
   micMeter.Sync();
   Txt("micAppsTitle").Text=T("Uygulamalar","Applications");
   Txt("virtualTitle").Text=T("Sanal mikrofon","Virtual mic");
   var toggle=UI<CheckBox>("virtualMic");
   toggle.IsChecked=cfg.VirtualMic;AutomationProperties.SetName(toggle,Txt("virtualTitle").Text);
   Btn("micHelp").Content=T("Kurulum","Set up");
   Txt("micAdvice").Text=!cfg.VirtualMic?T("Ayrı ses düzeyleri için sanal mikrofonu aç.","Enable virtual mic for per-app controls."):
    cables.Count==0?T("VB-CABLE bulunamadı. Kurulum adımlarına bak.","VB-CABLE missing. See setup instructions."):
    !SourceAllowed()?T("Kaynak olarak fiziksel mikrofon seç.","Select a physical microphone as source."):
    T("Her uygulamada farklı bir CABLE Output seç.","Select a separate CABLE Output in each app.");
   DrawRecording();DrawMicRows();
  }finally{paintingMic=false;}
 }
 static bool PaintAppMic(Button button,string key,string title){
  var s=listeners.Find(x=>x.Key==key&&x.Playing);
  var rule=MicRule(s);
  bool off=rule!=null&&rule.Muted==true;
  button.Content=off?"\uEC54":"\uE720";
  button.IsEnabled=rule!=null;
  button.Background=BrushOf(off?"tint":"chip");button.Foreground=BrushOf(off?"accent":"ink");
  button.ToolTip=rule==null?T("Mikrofon sekmesinde sanal giriş bağla","Connect a virtual input in Microphone"):
   off?T("Uygulama mikrofonunu aç","Unmute app mic"):T("Uygulama mikrofonunu kapat","Mute app mic");
  ToolTipService.SetShowOnDisabled(button,true);
  AutomationProperties.SetName(button,title+" · "+button.ToolTip);
  return rule!=null;
 }
 sealed class MicRow {
  internal readonly Grid Root=new Grid{Height=60,Margin=new Thickness(0,0,4,0)};
  readonly TextBlock name=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,7,100,0),VerticalAlignment=VerticalAlignment.Top,TextTrimming=TextTrimming.CharacterEllipsis};
  readonly TextBlock amount=new TextBlock{FontSize=13,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,7,48,0)};
  readonly Slider bar=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=5,IsMoveToPointEnabled=true,Height=24,Margin=new Thickness(0,27,45,0),VerticalAlignment=VerticalAlignment.Top};
  readonly Button mute=new Button{Style=(Style)w.FindResource("ico"),HorizontalAlignment=HorizontalAlignment.Right};
  readonly Button link=new Button{HorizontalAlignment=HorizontalAlignment.Right,Height=32,Padding=new Thickness(10,0,10,0)};
  readonly TextBlock status=new TextBlock{FontSize=12,Margin=new Thickness(0,30,77,0),TextTrimming=TextTrimming.CharacterEllipsis};
  SoundSession session;
  bool updating;
  internal MicRow(){
   var forget=new MenuItem();
   Root.ContextMenu=new ContextMenu();Root.ContextMenu.Items.Add(forget);
   Root.ContextMenuOpening+=(sender,args)=>{
    if(MicRule(session)==null){args.Handled=true;return;}
    forget.Header=T("Sanal bağlantıyı kaldır","Disconnect virtual mic");
   };
   forget.Click+=delegate{
    var rule=MicRule(session);if(rule==null)return;
    cfg.MicLevels.Remove(rule);SyncFeeds();Persist();DrawMic();
   };
   bar.Template=(ControlTemplate)w.FindResource("appSlider");
   VolumeHint.Bind(bar);
   Root.Children.Add(new Border{Height=1,Background=BrushOf("edge"),VerticalAlignment=VerticalAlignment.Top});
   foreach(var item in new UIElement[]{name,amount,bar,mute,link,status})Root.Children.Add(item);
   link.Click+=delegate{
    if(!Eligible(session))return;
    micError=null;
    cfg.MicLevels.RemoveAll(x=>x.Key==session.Key&&x.Output==MicScope(session));
    cfg.MicLevels.Add(new AppLevel{Key=session.Key,Name=session.Name,Output=MicScope(session),Level=100,Muted=false});
    Persist();SyncFeeds();DrawMic();
   };
   mute.Click+=delegate{ToggleAppMic(session.Key);};
   bar.ValueChanged+=delegate{
    if(updating)return;
    var r=MicRule(session);if(r==null)return;
    r.Level=(int)bar.Value;amount.Text=P(r.Level);
    SyncFeeds();mixDirty=true;mixSave.Stop();mixSave.Start();
   };
  }
  internal void Refresh(SoundSession s){
   session=s;var r=MicRule(s);
   var input=inputs.Find(e=>e.Id==s.Output);
   name.Text=s.Name;name.ToolTip=input==null?s.Name:s.Name+" · "+InputName(input);
   bool connected=r!=null;
   bar.Visibility=amount.Visibility=connected?Visibility.Visible:Visibility.Collapsed;
   status.Visibility=connected?Visibility.Collapsed:Visibility.Visible;
   bool canLink=Eligible(s)&&!connected;
   link.Visibility=canLink?Visibility.Visible:Visibility.Collapsed;
   mute.Visibility=canLink?Visibility.Collapsed:Visibility.Visible;
   link.Content=T("Bağla","Connect");
   PaintAppMic(mute,s.Key,s.Name);
   status.Foreground=BrushOf("sub");
   status.Text=canLink?input.Name:!cfg.VirtualMic||!cables.ContainsKey(s.Output)?T("Doğrudan giriş","Direct input")+(input==null?"":" · "+input.Name):
    cfg.Paused?PausedText():!SourceAllowed()?T("Mikrofon seç","Select a mic"):cables[s.Output]==ActiveKey?T("Kablo varsayılan çıkışta","Cable is the default output"):T("Paylaşılan veya birden çok giriş","Shared or multiple inputs");
   status.ToolTip=status.Text;
   if(!connected)return;
   amount.Text=P(r.Level);amount.Foreground=bar.Background=bar.Foreground=BrushOf("accent");
   bar.Opacity=r.Muted==true||micState.Muted?.4:1;
   AutomationProperties.SetName(bar,s.Name+" · "+T("Mikrofon","Microphone"));
   updating=true;if(!bar.IsMouseCaptureWithin)bar.Value=r.Level;updating=false;
  }
 }
 static readonly Dictionary<string,MicRow> micRows=new Dictionary<string,MicRow>();
 static void DrawMicRows(){
  var host=UI<StackPanel>("micRows");
  var seen=new HashSet<string>();
  foreach(var s in listeners.OrderBy(s=>s.Name)){
   if(String.IsNullOrEmpty(s.Key)||s.Key=="system"||!seen.Add(s.Key))continue;
   MicRow row;
   if(!micRows.TryGetValue(s.Key,out row))micRows[s.Key]=row=new MicRow();
   PlaceAt(host,row.Root,seen.Count-1);row.Refresh(s);
  }
  foreach(var key in micRows.Keys.Except(seen).ToArray()){host.Children.Remove(micRows[key].Root);micRows.Remove(key);}
  Txt("micEmpty").Text=seen.Count==0?T("Şu anda mikrofonu kullanan uygulama yok.","No apps are currently using a microphone."):"";
 }
}
