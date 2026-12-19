using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

// Only SoundBuff's own PCM copies pass through this profile. The device
// configuration and the source application's Windows stream stay untouched.
public sealed class CopyProfile {
 public string Key;
 public int[] Bands;
 public bool Guard;
 [System.ComponentModel.DefaultValue(0)] public int Effect;
 [System.ComponentModel.DefaultValue(false)] public bool Bypass;
 internal int[] Values(){
  var values=new int[7];
  if(Bands!=null)for(int i=0;i<Math.Min(7,Bands.Length);i++)values[i]=Math.Max(-6,Math.Min(6,Bands[i]));
  return values;
 }
 internal VoiceOptions Options(){
  var bands=Bypass?new int[7]:Values();
  int fx=Bypass||Effect<0||Effect>8?0:Effect;
  if(!Guard&&fx==0&&bands.All(b=>b==0))return null;
  return new VoiceOptions{Bands=bands,Effect=fx,Ceiling=Guard?-6:0,Boost=(float)Math.Pow(10,-Math.Max(0,bands.Max())/20.0)};
 }
}

partial class Ses {
 sealed class AppEditor {
  internal readonly StackPanel Root=new StackPanel();
  readonly string key,title,output;
  readonly StackPanel levelPage=new StackPanel(),copyPage=new StackPanel(),micPage=new StackPanel();
  readonly TextBlock outputState=Label("",true),deviceLabel=Label(""),copyState=Label("",true),micNote=Label("",true);
  readonly TextBlock effectLabel=Label("");
  internal Popup listPopup;
  TextBlock openCaret;
  internal bool ListOpen{get{return listPopup!=null&&listPopup.IsOpen;}}
  readonly Button volumeTab=ActionButton("appPage0Tab",T("Uygulama","Application"));
  readonly Button micTabButton=ActionButton("appPage1Tab",T("Mikrofon","Microphone"));
  readonly StackPanel micControls=new StackPanel();
  Slider level,limit,micLevel;
  readonly LimitLines levelLines,limitLines;
  readonly DockPanel warningRow=new DockPanel{Margin=new Thickness(3,3,3,1),Visibility=Visibility.Collapsed};
  readonly TextBlock warning=Label("",true);
  Button mute,reset,preferred;
  readonly Border pausedDot=PassiveBadge();
  CheckBox pause,guard,toneOn,micMute;
  AppLevel micRule;
  int[] bands;
  int effect;
  bool updating,isMuted;
  AppLevel Preference{get{return cfg.AppLevels.Find(r=>r.Key==key&&r.Output==ScopeFor(output));}}
  SoundSession Source{get{return lastSessions.Where(s=>s.Key==key&&!s.Copied).OrderByDescending(s=>s.Playing).ThenByDescending(s=>s.Output==output).FirstOrDefault();}}
  static TextBlock Label(string text,bool small=false){
   return new TextBlock{Text=text,FontSize=small?12:13,FontWeight=small?FontWeights.Normal:FontWeights.SemiBold,
    Foreground=BrushOf(small?"sub":"ink"),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
  }
  static Button ActionButton(string id,string text){
   return new Button{Name=id,Content=text,Height=32,Padding=new Thickness(5,0,5,0),Margin=new Thickness(2,0,2,0),FontSize=12};
  }
  static CheckBox ToggleRow(StackPanel page,string text,bool value,string id){
   var line=new DockPanel{Margin=new Thickness(3,9,3,3)};
   var toggle=new CheckBox{Name=id,IsChecked=value};
   AutomationProperties.SetName(toggle,text);
   DockPanel.SetDock(toggle,Dock.Right);line.Children.Add(toggle);line.Children.Add(Label(text));page.Children.Add(line);
   return toggle;
  }
  static void Hint(StackPanel page,string text){
   var hint=Label(text,true);hint.Margin=new Thickness(3,0,3,2);page.Children.Add(hint);
  }
  static Slider LevelRow(StackPanel page,string caption,string id,Button side=null,bool microphone=false){
   var row=new DockPanel{Margin=new Thickness(0,7,0,0)};
   if(side!=null){DockPanel.SetDock(side,Dock.Right);row.Children.Add(side);}
   var body=new StackPanel();row.Children.Add(body);page.Children.Add(row);
   var line=new DockPanel{Margin=new Thickness(3,0,3,0)};
   var amount=Label("");DockPanel.SetDock(amount,Dock.Right);line.Children.Add(amount);line.Children.Add(Label(caption));
   body.Children.Add(line);
   var bar=new Slider{Name=id,Height=24,Minimum=0,Maximum=microphone?100:200,IsMoveToPointEnabled=true,Cursor=Cursors.Hand,
    Template=(ControlTemplate)w.FindResource("appSlider"),SmallChange=1,LargeChange=5};
   VolumeHint.Bind(bar);
   AutomationProperties.SetName(bar,caption);
   var host=new Grid();host.Children.Add(bar);
   if(!microphone){
    var marker=new Border{Width=2,Height=11,Background=BrushOf("ink"),Opacity=.7,IsHitTestVisible=false};
    host.Children.Add(marker);
    bar.ValueChanged+=delegate{marker.Visibility=Math.Abs(bar.Value-100)<6?Visibility.Hidden:Visibility.Visible;};
   }
   body.Children.Add(host);
   var ticks=new Grid{Margin=new Thickness(3,-2,3,0)};
   for(int i=0;i<3;i++){
    var tick=Label(P(i==0?0:i==1?(microphone?50:100):microphone?100:1000),true);
    tick.HorizontalAlignment=(HorizontalAlignment)i;tick.FontSize=11.5;
    if(i==1)tick.Foreground=BrushOf("accent");ticks.Children.Add(tick);
   }
   body.Children.Add(ticks);
   Action paint=delegate{
    int n=AppPercent(bar.Value);amount.Text=P(n);
    var fill=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(7,0),EndPoint=new Point(Math.Max(8,bar.ActualWidth-7),0)};
    fill.GradientStops.Add(new GradientStop(ReadingColor(0),0));
    fill.GradientStops.Add(new GradientStop(ReadingColor(100),microphone?1:.5));
    if(!microphone){
     fill.GradientStops.Add(new GradientStop(ReadingColor(250),.5));
     fill.GradientStops.Add(new GradientStop(ReadingColor(500),.75));
     fill.GradientStops.Add(new GradientStop(ReadingColor(1000),1));
    }
    fill.Freeze();bar.Foreground=fill;amount.Foreground=bar.Background=new SolidColorBrush(ReadingColor(n));
   };
   bar.SizeChanged+=delegate{paint();};bar.ValueChanged+=delegate{paint();};paint();
   return bar;
  }
  internal AppEditor(string id,string name,string device){
   key=id;title=name;output=device;updating=true;
   var header=new DockPanel{Margin=new Thickness(0,0,0,8)};
   var back=new Button{Name="appBack",Style=(Style)w.FindResource("ico"),Content="\uE72B",ToolTip=T("Geri","Back"),Margin=new Thickness(0,0,6,0)};
   back.Click+=delegate{CloseAppDetail();};header.Children.Add(back);header.Children.Add(AppBadge(key,title));
   DockPanel.SetDock(pausedDot,Dock.Right);header.Children.Add(pausedDot);
   var label=Label(title);label.FontSize=16;label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
   label.ToolTip=title;header.Children.Add(label);Root.Children.Add(header);
   var tabs=new UniformGrid{Rows=1,Margin=new Thickness(0,0,0,4)};
   tabs.Children.Add(volumeTab);tabs.Children.Add(micTabButton);Root.Children.Add(tabs);
   volumeTab.Click+=delegate{SelectMic(false);};micTabButton.Click+=delegate{SelectMic(true);};
   Root.Children.Add(levelPage);Root.Children.Add(micPage);
   BuildVolume();BuildCopies();BuildMic();SelectMic(false);
   levelLines=new LimitLines((Grid)level.Parent,level);
   limitLines=new LimitLines((Grid)limit.Parent,limit);
   Root.Unloaded+=delegate{CloseList();};
   Root.LostMouseCapture+=delegate{if(mixDirty)SaveMix();};updating=false;
  }
  void SelectMic(bool select){
   CloseList();Pick(volumeTab,!select);Pick(micTabButton,select);
   levelPage.Visibility=select?Visibility.Collapsed:Visibility.Visible;
   micPage.Visibility=select?Visibility.Visible:Visibility.Collapsed;
   UI<ScrollViewer>("appDetailScroll").ScrollToTop();
  }
  static string GuardStatus(string id){
   var device=outputs.Find(e=>e.Id==id&&e.Online);
   if(device==null)return T("Bağlı değil","Offline");
   var profile=Effective(For(id));
   bool available=managed&&!cfg.Paused&&device.Attached&&!device.Disabled;
   return available&&profile.Guard?GuardName(ModeIndex(profile)):T("Kapalı","Off");
  }
  internal void CloseList(){
   var pop=listPopup;
   if(pop==null)return;
   listPopup=null;openCaret.Text="\uE70D";openCaret=null;
   pop.IsOpen=false;
  }
  Button Picker(StackPanel page,string id,string caption,TextBlock label,bool device){
   var line=new DockPanel{Margin=new Thickness(3,6,3,device?0:9)};
   var heading=Label(caption);heading.Margin=new Thickness(0,0,12,0);line.Children.Add(heading);
   var button=ActionButton(id,"");
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(10,0,10,0);
   var face=new DockPanel();
   var caret=Glyph("\uE70D");caret.Foreground=BrushOf("sub");caret.FontSize=11;caret.VerticalAlignment=VerticalAlignment.Center;
   DockPanel.SetDock(caret,Dock.Right);face.Children.Add(caret);
   label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;label.Foreground=BrushOf("accent");
   face.Children.Add(label);button.Content=face;line.Children.Add(button);page.Children.Add(line);
   AutomationProperties.SetName(button,caption);
   button.Click+=delegate{
    if(ListOpen&&listPopup.PlacementTarget==button){CloseList();return;}
    CloseList();
    var items=new StackPanel();
    if(device)DeviceItems(items);else EffectItems(items);
    double width=device?Math.Max(button.ActualWidth,line.ActualWidth-4):button.ActualWidth;
    double height=device?285:324;
    if(PresentationSource.FromVisual(button)!=null){
     var bottom=button.PointToScreen(new Point(0,button.ActualHeight));
     var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)bottom.X,(int)bottom.Y));
     double scale=PresentationSource.FromVisual(button).CompositionTarget.TransformToDevice.M22;
     double space=(screen.WorkingArea.Bottom-bottom.Y)/scale-22;
     if(space>=106)height=Math.Min(height,space);
    }
    double rowHeight=device?56:36;
    height=Math.Max(1,Math.Floor(height/rowHeight))*rowHeight;
    var scroll=new ScrollViewer{Content=items,MaxHeight=height,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    var card=new Border{Width=width,Padding=new Thickness(5),CornerRadius=new CornerRadius(12),Background=BrushOf("bg"),
     BorderBrush=BrushOf("line"),BorderThickness=new Thickness(1),Child=scroll};
    foreach(System.Collections.DictionaryEntry entry in w.Resources)card.Resources[entry.Key]=entry.Value;
    System.Windows.Documents.TextElement.SetFontFamily(card,w.FontFamily);
    System.Windows.Documents.TextElement.SetForeground(card,BrushOf("ink"));
    var pop=new Popup{Child=card,PlacementTarget=button,Placement=PlacementMode.Bottom,
     HorizontalOffset=button.ActualWidth-width,VerticalOffset=4,AllowsTransparency=true,StaysOpen=false};
    pop.PreviewKeyDown+=(sender,e)=>{if(e.Key==Key.Escape){pop.IsOpen=false;e.Handled=true;}};
    pop.Closed+=delegate{
     if(listPopup==pop){caret.Text="\uE70D";openCaret=null;listPopup=null;}
    };
    openCaret=caret;caret.Text="\uE70E";listPopup=pop;pop.IsOpen=true;
    if(items.Tag is int){
     int index=(int)items.Tag;
     if((index+1)*rowHeight>height)scroll.ScrollToVerticalOffset((index+1)*rowHeight-height);
    }
   };
   return button;
  }
  void EffectItems(StackPanel items){
   for(int i=0;i<=8;i++){
    int index=i;
    var button=ActionButton("appFx"+i,VoiceEffect(i));
    button.HorizontalContentAlignment=HorizontalAlignment.Left;
    button.Padding=new Thickness(12,0,12,0);button.Margin=new Thickness(1,2,1,2);
    Pick(button,effect==i);
    if(effect==i)items.Tag=i;
    button.Click+=delegate{CloseList();effect=index;ApplyTone();};
    items.Children.Add(button);
   }
  }
  void DeviceItems(StackPanel targets){
   var selected=cfg.AppDestinations.Find(d=>d.Key==key);
   var current=selected==null?"":selected.Device;
   Action<string,string> add=(id,name)=>{
    var button=ActionButton("appOutput"+(targets.Children.Count+1),name);
    button.Height=52;button.Margin=new Thickness(2,4,2,0);
    var description=new StackPanel();
    description.Children.Add(new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=name,FontSize=13});
    var status=Label(T("Ani ses koruması · ","Peak protection · ")+GuardStatus(id==""?ActiveKey:id),true);
    description.Children.Add(status);button.Content=description;
    AutomationProperties.SetName(button,name+" · "+status.Text);
    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    button.Padding=new Thickness(12,0,12,0);Pick(button,id==current);
    if(id==current)targets.Tag=targets.Children.Count;
    button.Click+=delegate{
     CloseList();
     if(ChooseAppDestination(key,title,id))Refresh();
    };
    targets.Children.Add(button);
   };
   add("",T("Windows varsayılanı","Windows default"));
   foreach(var e in MixOutputs())add(e.Id,DisplayName(e));
   if(selected!=null&&current!=""&&DestinationTarget(selected)=="")add(current,selected.DeviceName);
  }
  void BuildVolume(){
   preferred=Picker(levelPage,"appPreferred",T("Varsayılan aygıt","Default device"),deviceLabel,true);
   preferred.ToolTip=T("Aygıt bağlı değilse Windows varsayılanına dönülür.","Windows default is used if this device is offline.");
   outputState.Margin=new Thickness(3,3,3,0);outputState.TextWrapping=TextWrapping.NoWrap;outputState.TextTrimming=TextTrimming.CharacterEllipsis;
   levelPage.Children.Add(outputState);
   mute=new Button{Name="appMute",Style=(Style)w.FindResource("ico"),Margin=new Thickness(10,0,2,0),VerticalAlignment=VerticalAlignment.Center};
   mute.Click+=delegate{EditVolume("mute");};
   level=LevelRow(levelPage,T("Ses seviyesi","Volume"),"appLevel",mute);
   var alert=Glyph("\uE7BA");
   alert.FontSize=14;alert.Margin=new Thickness(0,0,6,0);
   warning.Name="appLevelWarning";alert.Foreground=warning.Foreground=BrushOf("warn");
   warningRow.Children.Add(alert);warningRow.Children.Add(warning);levelPage.Children.Add(warningRow);
   reset=new Button{Name="appResetLimit",Style=(Style)w.FindResource("ico"),Content="\uE72C",ToolTip=T("Sınırı kaldır","Clear limit"),
    Margin=new Thickness(10,0,2,0),VerticalAlignment=VerticalAlignment.Center};
   limit=LevelRow(levelPage,T("Uygulama ses sınırı","App volume limit"),"appLimit",reset);
   reset.Click+=delegate{limit.Value=200;};
   level.ValueChanged+=delegate{if(!updating)EditVolume("level");};
   limit.ValueChanged+=delegate{if(!updating)EditVolume("limit");};
   pause=ToggleRow(levelPage,T("Pasife al","Pause processing"),false,"appPause");
   Hint(levelPage,T("Sesi bir kez %100’e getirir ve denetimi bırakır.","Returns volume to 100% once and releases control."));
   pause.Click+=delegate{EditVolume("pause");};
  }
  void BuildCopies(){
   var tone=cfg.CopyProfiles.Find(x=>x.Key==key)??new CopyProfile{Key=key,Bypass=true};
   bands=tone.Values();effect=Math.Max(0,Math.Min(8,tone.Effect));
   levelPage.Children.Add(new Border{Background=BrushOf("edge"),Height=1,Margin=new Thickness(3,8,3,0)});
   guard=ToggleRow(levelPage,T("Ani ses koruması","Peak protection"),tone.Guard,"appGuard");
   guard.Click+=delegate{ApplyTone();};
   Hint(levelPage,T("Yalnızca kopyalardaki ses tepelerini −6 dBFS ile sınırlar.","Limits peaks to −6 dBFS on copies only."));
   toneOn=ToggleRow(levelPage,T("Ses efektleri ve ekolayzer","Effects and equalizer"),!tone.Bypass,"appEffects");
   Hint(levelPage,T("Yalnızca kopyaları etkiler. Ana çıkış değişmez.","Applies to copies only. The primary output stays unchanged."));
   toneOn.Click+=delegate{ApplyTone();};
   levelPage.Children.Add(copyPage);
   Picker(copyPage,"appEffectPicker",T("Ses efekti","Sound effect"),effectLabel,false);
   copyPage.Children.Add(Label(T("Ekolayzer","Equalizer")));
   var presets=new UniformGrid{Rows=1,Margin=new Thickness(0,6,0,5)};copyPage.Children.Add(presets);
   var grid=new UniformGrid{Rows=1};copyPage.Children.Add(grid);
   var bars=new Slider[7];
   for(int j=0;j<7;j++){
    int i=j;
    var col=new StackPanel();
    var readout=Label("",true);readout.TextAlignment=TextAlignment.Center;
    var bar=bars[i]=new Slider{Name="appBand"+i,Minimum=-6,Maximum=6,Value=bands[i],SmallChange=1,LargeChange=2,TickFrequency=1,
     Orientation=Orientation.Vertical,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,Height=78,
     Template=(ControlTemplate)w.FindResource("eqSlider"),Cursor=Cursors.Hand};
    AutomationProperties.SetName(bar,frequencies[i]+" Hz");
    Action update=delegate{
     bands[i]=(int)bar.Value;readout.Text=SignedDb(bar.Value);
     readout.Foreground=BrushOf(bands[i]==0?"sub":"accent");bar.ToolTip=frequencies[i]+" Hz · "+readout.Text+" dB";
    };
    update();bar.ValueChanged+=delegate{update();ApplyTone();};
    var hz=Label(new[]{"63","160","400","1k","2.5k","6.3k","16k"}[i],true);hz.TextAlignment=TextAlignment.Center;
    col.Children.Add(readout);col.Children.Add(bar);col.Children.Add(hz);grid.Children.Add(col);
   }
   var curves=new[]{new int[7],new[]{-5,-3,-1,2,3,1,-2},new[]{-5,-3,-1,0,0,0,0},new[]{0,0,0,0,-1,-3,-4}};
   for(int j=0;j<curves.Length;j++){
    int index=j;var b=ActionButton("appTone"+j,PresetName(j));
    b.Click+=delegate{updating=true;for(int i=0;i<7;i++)bars[i].Value=curves[index][i];updating=false;ApplyTone();};presets.Children.Add(b);
   }
   copyState.Margin=new Thickness(3,6,3,5);levelPage.Children.Add(copyState);
   ShowEffects();
  }
  void ShowEffects(){
   copyPage.Visibility=toneOn.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
   effectLabel.Text=VoiceEffect(effect);
  }
  void BuildMic(){
   micNote.Margin=new Thickness(3,10,3,6);micPage.Children.Add(micNote);micPage.Children.Add(micControls);
   micLevel=LevelRow(micControls,T("Mikrofon seviyesi","Microphone level"),"appMicLevel",null,true);
   micMute=ToggleRow(micControls,T("Mikrofonu sessize al","Mute microphone"),false,"appMicMute");
   micLevel.ValueChanged+=delegate{EditMic();};micMute.Click+=delegate{EditMic();};
   ToolTipService.SetShowOnDisabled(micTabButton,true);
  }
  void RefreshMic(){
   var input=IsAppPassive(key)?null:listeners.Find(s=>s.Key==key&&s.Playing);
   micRule=MicRule(input);
   micTabButton.IsEnabled=input!=null;
   micTabButton.Opacity=input==null?.84:1;
   micTabButton.ToolTip=input==null?T("Uygulama mikrofonu kullanmıyor.","This app is not using a microphone."):null;
   if(input==null&&micPage.Visibility==Visibility.Visible)SelectMic(false);
   micControls.Visibility=micRule==null?Visibility.Collapsed:Visibility.Visible;
   micNote.Text=micRule==null?T("Giriş doğrudan kullanılıyor. Ayrı ses denetimi için Mikrofon sekmesinden sanal giriş bağla.",
    "Direct input in use. Connect a virtual input in Microphone to adjust this app separately."):
    T("Yalnızca bu uygulamanın bağlı mikrofonu etkilenir.","Only this app’s connected mic is affected.");
   if(micRule!=null&&!micControls.IsMouseCaptureWithin){micLevel.Value=micRule.Level;micMute.IsChecked=micRule.Muted==true;}
  }
  internal void Refresh(){
   if(updating)return;
   var current=Source;
   if(current!=null&&current.Playing&&current.Output!=output&&!Root.IsMouseCaptureWithin&&appEditor==this){
    OpenAdvanced(key,title,current.Output);return;
   }
   updating=true;
   try{
    var choice=cfg.AppDestinations.Find(x=>x.Key==key);
    deviceLabel.Text=choice==null||String.IsNullOrEmpty(choice.Device)?T("Windows varsayılanı","Windows default"):
     DestinationTarget(choice)==""?choice.DeviceName+T(" · Bağlı değil"," · Offline"):OutputName(choice.Device);
    deviceLabel.ToolTip=deviceLabel.Text;
    string actual=current==null||!current.Playing?T("Oynatma bekleniyor","Waiting for playback"):T("Çalan aygıt · ","Playing on · ")+OutputName(current.Output);
    MixIssue issue;
    outputState.Text=issues.TryGetValue("move:"+key,out issue)?issue.Reason+" · "+actual:
     moves.ContainsKey(key)?T("Geçiş bekleniyor","Switch pending")+" · "+actual:actual;
    outputState.ToolTip=issue==null?actual:issue.Detail;
    outputState.Foreground=BrushOf(issue==null?"sub":"warn");
    int count=lastSessions.Count(s=>s.Key==key&&s.Copied&&s.Playing&&!s.Failed&&!s.Pending);
    copyState.Text=count>0?count+T(" etkin kopya"," active copies"):T("Etkin kopya yok. Ayarlar sonraki kopyada kullanılır.","No active copies. Settings apply to the next copy.");
    var rule=Preference;
    bool off=IsAppPassive(key);
    bool active=current!=null&&!cfg.Paused;
    pausedDot.Visibility=off?Visibility.Visible:Visibility.Collapsed;
    pause.IsEnabled=active||off&&!cfg.Paused;pause.IsChecked=off;
    mute.IsEnabled=active&&!off;
    preferred.IsEnabled=guard.IsEnabled=toneOn.IsEnabled=copyPage.IsEnabled=!off&&!cfg.Paused;
    copyPage.Opacity=guard.Opacity=toneOn.Opacity=off?.45:1;
    if(off){
     CloseList();copyState.Text=T("Pasif · Aygıtın ortak APO işlemesi sürebilir.","Paused · Shared device APO processing may still apply.");
    }
    int ceiling=off&&rule!=null?rule.Cap:AppCap(key);
    int available=Math.Min(ceiling,MixLimit(output));
    levelLines.Update(off?1000:ceiling,output,active&&!off?available:1000);
    limitLines.Update(1000,output);
    warning.Text=levelLines.Reason??"";
    warningRow.Visibility=levelLines.Reason==null?Visibility.Collapsed:Visibility.Visible;
    reset.IsEnabled=active&&!off&&ceiling<1000;
    limit.IsEnabled=active&&!off;
    level.IsEnabled=active&&!off&&available>0;
    if(!limit.IsMouseCaptureWithin)limit.Value=AppPosition(ceiling);
    if(!level.IsMouseCaptureWithin&&current!=null){
     int shown=testing&&rule!=null&&!off?Math.Min(rule.Target,available):current.Level;
     level.Value=AppPosition(shown);
    }
    isMuted=testing&&rule!=null&&rule.Muted.HasValue?rule.Muted.Value:current!=null&&current.Muted;
    level.Opacity=off||isMuted?.5:1;limit.Opacity=off?.5:1;
    mute.Content=isMuted?"\uE74F":"\uE767";
    mute.ToolTip=isMuted?T("Sesi aç","Unmute"):T("Sessize al","Mute");
    mute.Background=BrushOf(isMuted?"tint":"chip");mute.Foreground=BrushOf(isMuted?"accent":"ink");
    AutomationProperties.SetName(mute,(string)mute.ToolTip);
    RefreshMic();
   }finally{updating=false;}
  }
  bool Store(){
   if(Root.IsMouseCaptureWithin&&Mouse.Captured is Thumb){
    mixDirty=true;mixSave.Stop();mixSave.Start();return true;
   }
   return TryPersist();
  }
  void Edited(){
   PollMixer(allApps:true);
   if(testing)RenderMix(lastSessions,false);
   Refresh();
  }
  void EditMic(){
   if(updating||cfg.Paused||micRule==null||micRule!=MicRule(listeners.Find(s=>s.Key==key&&s.Playing)))return;
   int before=micRule.Level;bool? prior=micRule.Muted;
   micRule.Level=(int)Math.Round(micLevel.Value);micRule.Muted=micMute.IsChecked;
   if(!Store()){micRule.Level=before;micRule.Muted=prior;Refresh();return;}
   SyncFeeds();if(testing)RenderMix(lastSessions,false);
  }
  void ApplyTone(){
   if(updating||cfg.Paused||IsAppPassive(key))return;
   var old=cfg.CopyProfiles.Find(x=>x.Key==key);
   var next=new CopyProfile{Key=key,Bands=(int[])bands.Clone(),Guard=guard.IsChecked==true,Effect=effect,Bypass=toneOn.IsChecked!=true};
   if(old!=null)cfg.CopyProfiles.Remove(old);
   cfg.CopyProfiles.Add(next);
   if(!Store()){
    cfg.CopyProfiles.Remove(next);if(old!=null)cfg.CopyProfiles.Add(old);OpenAdvanced(key,title,output);return;
   }
   ShowEffects();Edited();
  }
  void EditVolume(string change){
   var source=Source;
   if(updating||cfg.Paused||IsAppPassive(key)&&change!="pause"||source==null&&change!="pause"||source!=null&&source.Output!=output){Refresh();return;}
   if(source==null)source=new SoundSession{Key=key,Output=output,Name=title,Level=Preference==null?100:Preference.Level};
   var route=RouteFor(key);
   var ids=lastSessions.Where(s=>s.Key==key&&(s.Playing||s.Copied)).Select(s=>s.Output).Concat(new[]{output});
   if(route!=null)ids=ids.Concat(route.Copies);
   var destinations=ids.Distinct().ToArray();
   var scopes=destinations.Select(ScopeFor).Distinct().ToArray();
   var prior=cfg.AppLevels.Where(r=>r.Key==key&&scopes.Contains(r.Output)).ToList();
   var changes=new List<AppLevel>();
   int upper=AppPercent(limit.Value);
   int requested=AppPercent(level.Value);
   int max=Math.Min(upper,MixLimit(output));
   int n=Math.Min(requested,max);
   bool off=pause.IsChecked==true;
   foreach(string scope in scopes){
    var old=prior.Find(r=>r.Output==scope);
    var session=lastSessions.Find(s=>s.Key==key&&ScopeFor(s.Output)==scope)??source;
    int saved=old==null?session.Level:old.Level;
    if(change=="level")saved=n;
    else if(change=="limit")saved=Math.Min(Math.Min(saved,session.Level),upper);
    else if(change=="mute"&&!(old!=null&&old.Passive))saved=session.Level;
    var next=new AppLevel{Key=key,Name=title,Output=scope,Level=Math.Min(saved,upper),Limit=upper,Passive=off,Linked=true,
     Muted=change=="mute"?(bool?)!isMuted:change=="pause"&&old!=null?old.Muted:session.Muted};
    changes.Add(next);
   }
   // Editing or clearing a cap also replaces stale caps on disconnected
   // devices. Preserve their independent mute and quieter saved levels.
   if(change=="limit"){
    foreach(var old in cfg.AppLevels.Where(r=>r.Key==key&&!scopes.Contains(r.Output))){
     prior.Add(old);
     if(old.Output==AppLevel.LimitOnly)continue;
     changes.Add(new AppLevel{Key=key,Name=old.Name,Output=old.Output,Level=Math.Min(old.Target,upper),
      Limit=upper,Linked=old.Linked,Passive=old.Passive,Muted=old.Muted});
    }
   }
   int loud=0;
   foreach(string id in destinations){
    var target=changes.Find(x=>x.Output==ScopeFor(id));
    var current=lastSessions.Find(s=>s.Key==key&&s.Output==id);
    int desired=Math.Min(target.Target,MixLimit(id));
    if(!off&&target.Muted!=true&&desired>200&&(current==null||current.Muted||desired>current.Level)&&!mixWarnings.Contains(id+key))
     loud=Math.Max(loud,desired);
   }
   if(cfg.Warn&&loud>200){
    if(testing||MessageBox.Show(w,title+" · "+P(loud)+"\n"+T("Yüksek sesle devam edilsin mi?","Continue at high volume?"),
     "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){
     OpenAdvanced(key,title,output);return;
    }
    foreach(string id in destinations)mixWarnings.Add(id+key);
   }
   var inactive=cfg.AppLevels.Where(x=>x.Key==key&&x.Passive&&!prior.Contains(x)).ToArray();
   if(!off)foreach(var entry in inactive)entry.Passive=false;
   foreach(var old in prior)cfg.AppLevels.Remove(old);
   cfg.AppLevels.AddRange(changes);
   if(!Store()){
    foreach(var entry in inactive)entry.Passive=true;
    foreach(var temp in changes)cfg.AppLevels.Remove(temp);
    cfg.AppLevels.AddRange(prior);OpenAdvanced(key,title,output);return;
   }
   if(change=="pause"){
    var pref=cfg.AppDestinations.Find(x=>x.Key==key);
    if(pref!=null)pref.Observed=null;
    moves.Remove(key);issues.Remove("move:"+key);
    Notice(title+(off?T(" · Pasif"," · Paused"):T(" · Ses denetimi açık"," · Volume control enabled")));
    SyncFeeds();
    if(off)mixer.ReleaseOnce(lastSessions,key);
   }
   foreach(string id in destinations)issues.Remove("cap:"+Slot(id,key));
   if(change=="level"){
    SetLimitIssue(key,output,title,requested,max,upper);
    updating=true;level.Value=AppPosition(n);updating=false;
   }
   try{Edited();}finally{if(off)mixer.EndRelease();}
  }
 }
}
