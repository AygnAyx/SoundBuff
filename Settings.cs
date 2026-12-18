using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Xml.Serialization;
using System.Windows.Automation;

public enum FloatRule { Always, WhenPaused, Never }
public enum MiniAction { Pin, Mute, Device, Mixer, Settings, Pause, Hide, Exit, None, Microphone }
public enum MiniTarget { Auto, General, Mixer, Settings, Sound, Floating, Devices, None }
public class Preferences {
 public FloatRule HideFloating=FloatRule.WhenPaused;
 public int ButtonLayout;
 public MiniTarget LeftDouble,RightDouble;
 public bool ShouldSerializeLeftDouble(){return LeftDouble!=MiniTarget.Auto;}
 public bool ShouldSerializeRightDouble(){return RightDouble!=MiniTarget.Auto;}
 public MiniAction LeftAction=MiniAction.Device,RightAction=MiniAction.Mixer;
 public bool SetupDone,Calls,HoldLevel,Paused;
 public string UpdateSource="",PreferredOutput="";
 public int CommonLevel=-1;
 public bool SharedSettings;
 public bool ShareApps;
 public string MicId="";
 public bool VirtualMic;
 [System.ComponentModel.DefaultValue(false)] public bool MicNoise,MicGate,MicAuto,MicCompressor,MicBoost,MicEcho;
 [System.ComponentModel.DefaultValue(-45)] public int MicGateDb=-45;
 [System.ComponentModel.DefaultValue(-20)] public int MicNoiseDb=-20;
 [System.ComponentModel.DefaultValue(100)] public int MicExtra=100;
 [System.ComponentModel.DefaultValue(1)] public int HoldMode=1;
 [System.ComponentModel.DefaultValue(false)] public bool MicChime,MicLock,MicProtect,MicEq;
 [System.ComponentModel.DefaultValue(-3)] public int MicCeiling=-3;
 [System.ComponentModel.DefaultValue(0)] public int MicFx;
 public int[] MicBands;
 public string BoostInput="";
 public bool ShouldSerializeBoostInput(){return !String.IsNullOrEmpty(BoostInput);}
 public System.Collections.Generic.List<AppLevel> MicLevels=new System.Collections.Generic.List<AppLevel>();
 public bool ShouldSerializeMicId(){return !String.IsNullOrEmpty(MicId);}
 public bool ShouldSerializeMicLevels(){return MicLevels.Count>0;}
 public bool ShouldSerializeVirtualMic(){return VirtualMic;}
 public System.Collections.Generic.List<Shortcut> Hotkeys=new System.Collections.Generic.List<Shortcut>();
 public bool ShouldSerializeHotkeys(){return Hotkeys.Count>0;}
 public bool HomeMeter=true,AppMeters=true,FloatMeters=true,MeterGradient=true;
 public int MeterThickness=2,MeterSpeed=1,MeterOpacity=100;
 public System.Collections.Generic.List<string> MixerMuted=new System.Collections.Generic.List<string>();
 public bool ShouldSerializeMixerMuted(){return MixerMuted.Count>0;}
 public System.Collections.Generic.List<AppRoute> AppRoutes=new System.Collections.Generic.List<AppRoute>();
 public bool ShouldSerializeAppRoutes(){return AppRoutes.Count!=0;}
 public System.Collections.Generic.List<AppLevel> AppLevels=new System.Collections.Generic.List<AppLevel>();
 public OutputProfile CommonProfile=new OutputProfile();
 public bool History=true,Notify=true;
 public System.Collections.Generic.List<OutputProfile> Profiles=new System.Collections.Generic.List<OutputProfile>();
 public bool English,Light,Manual,Positioned;
 public bool Integrated=true,Warn=true;
 public int Limit=1000,Step=10,Dim=0,Hide=10,Opacity=50;
 public double X,Y;
}
partial class Ses {
 static Preferences cfg=new Preferences();
 static string prefs;
 enum Section { App, Appearance, Volume, Sound, Devices, Meters, Floating, Shortcuts, Mic }
 static bool mouseShortcuts,foregroundKeys;
 static bool shortcutsTab{get{return section==Section.Shortcuts;}}
 static bool showFloatPreview{get{return floatingTab||shortcutsTab&&mouseShortcuts;}}
 static Section section;
 static bool devicesTab{get{return section==Section.Devices;}}
 static bool floatingTab{get{return section==Section.Floating;}}
 static bool soundTab{get{return section==Section.Sound;}}
 static string T(string tr,string en){return cfg.English?en:tr;}
 // Presentation only. Sliders, stored rules, APO dB and PCM multipliers
 // continue to use the original 0..100..1000 scale.
 static int DisplayVolume(int raw){
  if(raw<=100)return raw;
  if(raw>=1000)return 500;
  return Math.Max(101,Math.Min(499,100+(int)Math.Round((raw-100)*400.0/900)));
 }
 static string PercentText(int value){return cfg.English?value+"%":"%"+value;}
 static string P(int raw){return PercentText(DisplayVolume(raw));}
 static string TimeLabel(int seconds){return seconds<0?T("Hiç","Never"):seconds==0?T("Hemen","Immediately"):seconds+T(" sn"," sec");}
 static void ReadSettings(){
  try{
   using(var f=File.OpenRead(prefs))cfg=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(f);
   if(cfg.ButtonLayout==0&&cfg.LeftAction==MiniAction.Mute&&cfg.RightAction==MiniAction.Mixer)
    cfg.LeftAction=MiniAction.Device;
   if(cfg.Limit<100||cfg.Limit>1000||cfg.Step<1||cfg.Step>100||cfg.Opacity<10||cfg.Opacity>90)cfg=new Preferences();
  }catch{cfg=new Preferences();}
 }
 static void Persist(){TryPersist();}
 static bool TryPersist(){
  try{
   cfg.ButtonLayout=1;
   Directory.CreateDirectory(Path.GetDirectoryName(prefs));
   string tmp=prefs+".tmp";
   using(var f=File.Create(tmp))new XmlSerializer(typeof(Preferences)).Serialize(f,cfg);
   if(File.Exists(prefs))File.Replace(tmp,prefs,null);else File.Move(tmp,prefs);
   return true;
  }catch(Exception e){MessageBox.Show(T("Ayarlar kaydedilemedi. ","Unable to save preferences. ")+e.Message,"SoundBuff");return false;}
 }
 static Brush BrushOf(string s){return (Brush)w.Resources[s];}
 static void Theme(){
  string[] keys={"bg","card","chip","line","edge","ink","sub","accent","onAccent","hover","tint","warn","muteFill","miniFill","miniActive","miniMute","miniHover","miniExit"};
  string[] palette=(cfg.Light?"EFF3F6 FFFFFF E9EFF4 B9C9D6 CCD7DE 142635 526679 007963 FFFFFF D2E6E4 D9F4ED 965400 FFEABB A9C0D1 89D6C7 F9CC82 81BDBF F7B3B4":"10141D 1B2230 2B3446 435168 323E51 F5F8FF B0BDD2 80E9CC 102B2B 40536A 203E40 FFD18D 513D29 576E89 276C65 88542A 397F84 9D3F48").Split(' ');
  for(int i=0;i<keys.Length;i++)w.Resources[keys[i]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+palette[i]));
  if(panel!=null)panel.ThemePanel();
 }
 static void Pick(Button b,bool active){
  bool homeTab=b.Name=="mainLevels"||b.Name=="appLevels"||b.Name=="micLevels";
  if(b.Name=="stereoTab"||b.Name=="monoTab"){
   b.Background=BrushOf(active?"tint":"chip");b.Foreground=BrushOf(active?"accent":"sub");b.Tag=active?"preset":null;return;
  }
  if(homeTab||b.Name.EndsWith("Tab",StringComparison.Ordinal)){
   b.Tag=active?"selectedTab":null;
   b.Background=BrushOf(active?"accent":"card");
   b.Foreground=BrushOf(active?"onAccent":"sub");
   return;
  }
  if(b.Name.Length==2&&b.Name[0]=='p'&&Char.IsDigit(b.Name[1]))b.Tag=active?"preset":null;
  b.Background=BrushOf(active?"tint":"chip");b.Foreground=BrushOf(active?"accent":"ink");
 }
 static void Tip(string id,string text){
  var b=Btn(id);b.ToolTip=text;AutomationProperties.SetName(b,text);
 }
 static void Labels(){
  Tip("settings",T("Ayarlar","Settings"));Tip("mini",T("Görev çubuğuna küçült","Minimize to taskbar"));
  Tip("quit",T("Sistem tepsisine gizle","Hide in system tray"));Tip("back",T("Geri","Back"));
  Tip("minus",T("Bir adım azalt","Decrease one step"));Tip("plus",T("Bir adım artır","Increase one step"));
  Txt("levelTitle").Text=T("Genel ses","General volume");
  AutomationProperties.SetName(slider,Txt("levelTitle").Text);
  MixerLabels();


  Btn("device").Content=T("Yönet  ›","Manage  ›");Txt("outputHeading").Text=T("Ses çıkışı","Audio output");

  Tip("manageOutputs",T("Aygıt ekle / kaldır ve yeniden tara","Scan, add or remove audio devices"));
  Txt("scanTitle").Text=T("Ses aygıtları","Audio devices");
  Btn("rescan").Content=T("Yeniden tara","Scan again");
  Tip("scanBack",T("Geri","Back"));
  Txt("scanHelp").Text=T("Kaldırma işlemi yalnızca bu listeyi etkiler. Ayarlar korunur. Aygıtı geri ekleyebilir veya Windows’ta varsayılan çıkış olarak seçebilirsin.","Removed devices stay in Windows and keep their settings. Use Restore or select the device as the default output in Windows to add it back.");
  Btn("devicesTab").Content=T("Aygıtlar","Devices");
  Txt("setTitle").Text=T("Ayarlar","Settings");
  Btn("meterTab").Content=T("Göstergeler","Meters");
  Btn("appearanceTab").Content=T("Görünüm","Appearance");
  Btn("volumeTab").Content=T("Ses düzeyi","Volume");
  Btn("shortcutsTab").Content=T("Kısayollar","Shortcuts");
  Btn("keyboardMode").Content=T("Genel tuşlar","Global keys");
  Btn("foregroundMode").Content=T("Öndeki uygulama","Active app");
  Btn("mouseMode").Content=T("Yüzen düğme","Floating button");
  Btn("appTab").Content=T("Uygulama","Application");
  Btn("soundTab").Content=T("Ses işleme","Processing");
  Btn("micSettingsTab").Content=T("Mikrofon","Microphone");
  Btn("floatTab").Content=T("Yüzen düğme","Floating");
 }
 static string rowGroup="rows";
 static void Row(string name,Control c){
  var rows=UI<StackPanel>(rowGroup);
  Grid row=new Grid{Height=devicesTab?36:shortcutsTab&&!mouseShortcuts&&!foregroundKeys?36:shortcutsTab||section==Section.Meters?40:section==Section.Mic?(micTools?42:36):48};
  if(rows.Children.Count>0)row.Children.Add(new Border{Height=1,Background=BrushOf("edge"),VerticalAlignment=VerticalAlignment.Top});
  row.Children.Add(new TextBlock{Text=name,FontSize=13,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Medium});
  c.HorizontalAlignment=HorizontalAlignment.Right;c.VerticalAlignment=VerticalAlignment.Center;
  AutomationProperties.SetName(c,name);row.Children.Add(c);rows.Children.Add(row);
 }
 static void Change(Action run){
  run();Persist();Theme();Labels();Rows();Refresh(true);RenderDevices();
  if(panel!=null)panel.Place(SystemParameters.WorkArea);
 }
 static void Toggle(string name,bool val,Action<bool> set){
  var box=new CheckBox{IsChecked=val};
  box.Click+=delegate{Change(delegate{set(box.IsChecked==true);});};
  Row(name,box);
 }
 const int FloatChoiceWidth=120,FloatChoiceHeight=32,ActionListWidth=172;
 static void FitFloatingChoice(Button b,bool actionList=false){
  b.Width=actionList?ActionListWidth:FloatChoiceWidth;
  b.Height=FloatChoiceHeight;b.Padding=new Thickness(8,0,8,0);
 }
 static string ShortActionLabel(MiniAction action){
  switch(action){
   case MiniAction.Microphone:return T("Mikrofon","Mic");
   case MiniAction.Pin:return T("Sabitle","Pin");
   case MiniAction.Device:return T("Aygıt","Output");
   case MiniAction.Mixer:return T("Karıştırıcı","Mixer");
   case MiniAction.Hide:return T("Gizle","Hide");
   case MiniAction.Exit:return T("Çıkış","Quit");
   default:return ActionLabel(action);
  }
 }
 static object FloatingChoiceFace(string text,bool opener,MiniAction? action=null,double width=FloatChoiceWidth){
  var grid=new Grid{Width=(action.HasValue&&!opener?ActionListWidth:width)-16,Height=23};
  if(action.HasValue){
   if(opener)text=ShortActionLabel(action.Value);
   var icon=ActionGlyph(action.Value);
   icon.HorizontalAlignment=HorizontalAlignment.Left;
   grid.Children.Add(icon);
  }
  var caption=new TextBlock{Text=text,FontSize=action.HasValue?12.5:13,FontWeight=FontWeights.SemiBold};
  var box=new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Child=caption,
   VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=action.HasValue?HorizontalAlignment.Left:HorizontalAlignment.Center,
   Margin=new Thickness(action.HasValue?21:11,0,opener?12:0,0)};
  grid.Children.Add(box);
  if(opener){
   var arrow=ChoiceGlyph("M1,1 L5,5 L9,1",9,5);
   arrow.HorizontalAlignment=HorizontalAlignment.Right;grid.Children.Add(arrow);
  }
  return grid;
 }
 static void Choice(string name,string shown,int[] values,Func<int,string> format,Action<int> set,MiniAction? action=null){
  Row(name,ChoiceButton(shown,values,format,set,action));
 }
 static Button ChoiceButton(string shown,int[] values,Func<int,string> format,Action<int> set,MiniAction? action=null){
  bool floating=showFloatPreview;
  var opener=new Button{Content=FloatingChoiceFace(shown,true,action)};
  FitFloatingChoice(opener);
  if(action.HasValue)opener.ToolTip=shown;
  opener.Click+=delegate{
   ChoicePopup(opener,shown,values,format,set,floating,action.HasValue).IsOpen=true;
  };
  return opener;
 }
 static Popup ChoicePopup(Button opener,string shown,int[] values,Func<int,string> format,Action<int> set,bool floating,bool mini){
   var items=new StackPanel();
   var pop=new Popup{PlacementTarget=opener,Placement=mini?PlacementMode.Top:PlacementMode.Bottom,
    HorizontalOffset=mini?FloatChoiceWidth-ActionListWidth-7:-7,StaysOpen=false,AllowsTransparency=true};
   // Long lists can extend beyond the working area when opened near the screen edge.
   FrameworkElement choices=items;
   bool scroll=mini?(FloatChoiceHeight+2)*values.Length+12>SystemParameters.WorkArea.Height*.55:values.Length>8;
   if(scroll){
    choices=new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
      HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Min((FloatChoiceHeight+2)*7,SystemParameters.WorkArea.Height*.55)};
    pop.HorizontalOffset-=SystemParameters.VerticalScrollBarWidth;
   }
   pop.Child=new Border{CornerRadius=new CornerRadius(12),Background=BrushOf("bg"),BorderBrush=BrushOf("edge"),BorderThickness=new Thickness(1),Padding=new Thickness(5),Child=choices};
   foreach(System.Collections.DictionaryEntry entry in w.Resources)((Border)pop.Child).Resources[entry.Key]=entry.Value;
   foreach(int v in values){
    int n=v;
    object face=floating?FloatingChoiceFace(format(n),false,mini?(MiniAction?)n:null):format(n);
    var b=new Button{Content=face,MinWidth=112,Style=(Style)w.FindResource(typeof(Button)),Margin=new Thickness(1),FontFamily=w.FontFamily};
    FitFloatingChoice(b,mini);
    if(!mini)b.Width=opener.Width;
    AutomationProperties.SetName(b,format(n));
    Pick(b,format(n)==shown);
    if(scroll&&format(n)==shown)b.Loaded+=delegate{b.BringIntoView();};
    b.Click+=delegate{pop.IsOpen=false;Change(delegate{set(n);});};
    items.Children.Add(b);
   }
   return pop;
 }
 static string ActionLabel(MiniAction action){
  switch(action){
   case MiniAction.Pin:return T("Sabitleme","Pin position");
   case MiniAction.Microphone:return T("Mikrofon aç / kapat","Toggle microphone");
   case MiniAction.Mute:return T("Sessize al","Mute");
   case MiniAction.Device:return T("Aygıt seç","Select output");
   case MiniAction.Mixer:return T("Ses düzeyi karıştırıcısı","Volume mixer");
   case MiniAction.Settings:return T("Ayarlar","Settings");
   case MiniAction.Pause:return T("Pasife al","Pause");
   case MiniAction.Hide:return T("Yüzen butonu kapat","Hide floating button");
   case MiniAction.Exit:return T("Uygulamayı kapat","Quit application");
   default:return T("Yok","None");
  }
 }
 static MiniTarget ResolveTarget(MiniAction action,MiniTarget selected){
  if(action==MiniAction.None)return MiniTarget.None;
  if(selected!=MiniTarget.Auto)return selected;
  if(action==MiniAction.Device)return MiniTarget.Devices;
  if(action==MiniAction.Mixer)return MiniTarget.Mixer;
  if(action==MiniAction.Settings)return MiniTarget.Settings;
  return MiniTarget.None;
 }
 static string TargetLabel(MiniTarget target){
  switch(target){
   case MiniTarget.Auto:return T("Otomatik","Automatic");
   case MiniTarget.General:return T("Genel","General");
   case MiniTarget.Mixer:return T("Uygulamalar","Applications");
   case MiniTarget.Settings:return T("Ayarlar","Settings");
   case MiniTarget.Sound:return T("Ses","Sound");
   case MiniTarget.Floating:return T("Yüzen düğme","Floating");
   case MiniTarget.Devices:return T("Aygıtlar","Devices");
   default:return T("Yok","None");
  }
 }
 const int ShortcutSpacing=FloatChoiceWidth+8;
 static void ShortcutRows(){
  var head=new Grid{Height=25};
  head.Children.Add(new Border{Height=1,Background=BrushOf("edge"),VerticalAlignment=VerticalAlignment.Top});
  for(int i=0;i<2;i++)head.Children.Add(new TextBlock{
   Text=i==0?T("Tek tık","Single click"):T("Çift tık","Double click"),FontSize=12,
   FontWeight=FontWeights.SemiBold,Foreground=BrushOf("sub"),TextAlignment=TextAlignment.Center,
   Width=FloatChoiceWidth,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,5,(1-i)*ShortcutSpacing,0)});
  UI<StackPanel>("rows").Children.Add(head);
  ShortcutRow(T("Sol kısayol","Left button"),cfg.LeftAction,v=>cfg.LeftAction=v,cfg.LeftDouble,v=>cfg.LeftDouble=v);
  ShortcutRow(T("Sağ kısayol","Right button"),cfg.RightAction,v=>cfg.RightAction=v,cfg.RightDouble,v=>cfg.RightDouble=v);
 }
 static void ShortcutRow(string label,MiniAction action,Action<MiniAction> setAction,MiniTarget target,Action<MiniTarget> setTarget){
  var actions=(MiniAction[])Enum.GetValues(typeof(MiniAction));
  var single=ChoiceButton(ActionLabel(action),Array.ConvertAll(actions,a=>(int)a),
   v=>ActionLabel((MiniAction)v),v=>setAction((MiniAction)v),action);
  single.Margin=new Thickness(0,0,ShortcutSpacing,0);
  Row(label,single);
  AutomationProperties.SetName(single,label+" · "+T("Tek tık","Single click"));
  var targets=(MiniTarget[])Enum.GetValues(typeof(MiniTarget));
  var resolved=ResolveTarget(action,target);
  var twice=ChoiceButton(TargetLabel(target),Array.ConvertAll(targets,t=>(int)t),
   v=>TargetLabel((MiniTarget)v),v=>setTarget((MiniTarget)v));
  twice.Content=FloatingChoiceFace(TargetLabel(resolved),true);
  twice.IsEnabled=action!=MiniAction.None;
  twice.ToolTip=(target==MiniTarget.Auto?TargetLabel(target)+" · ":"")+TargetLabel(resolved);
  twice.HorizontalAlignment=HorizontalAlignment.Right;
  AutomationProperties.SetName(twice,label+" · "+T("Çift tık","Double click")+" · "+twice.ToolTip);
  ((Grid)single.Parent).Children.Add(twice);
 }
 static void PreviewFloating(){
  if(panel!=null)panel.CreatePreview(UI<Border>("floatPreview"));
 }
 static void Rows(){
  CancelCapture();
  string[] tabs={"appTab","appearanceTab","volumeTab","soundTab","devicesTab","meterTab","floatTab","shortcutsTab","micSettingsTab"};
  for(int i=0;i<tabs.Length;i++){
   var tab=Btn(tabs[i]);bool selected=(int)section==i;
   tab.Tag=selected?"selectedTab":null;tab.Foreground=BrushOf(selected?"accent":"sub");
  }
  UI<Border>("micMenu").Visibility=section==Section.Mic?Visibility.Visible:Visibility.Collapsed;
  UI<Border>("shortcutMenu").Visibility=shortcutsTab?Visibility.Visible:Visibility.Collapsed;
  Pick(Btn("keyboardMode"),!mouseShortcuts&&!foregroundKeys);Pick(Btn("foregroundMode"),foregroundKeys&&!mouseShortcuts);Pick(Btn("mouseMode"),mouseShortcuts);
  UI<StackPanel>("rows").Children.Clear();
  var controls=UI<StackPanel>("controls");
  controls.Children.Clear();
  controls.InvalidateMeasure();((StackPanel)controls.Parent).InvalidateMeasure();UI<Border>("controlCard").InvalidateMeasure();
  UI<Border>("controlCard").Margin=new Thickness(0,section==Section.Volume?0:12,0,0);
  UI<Border>("controlCard").Visibility=section==Section.Volume||section==Section.Meters?Visibility.Visible:Visibility.Collapsed;
  UI<Border>("floatPreview").Visibility=showFloatPreview?Visibility.Visible:Visibility.Collapsed;
  if(showFloatPreview)PreviewFloating();
  UI<StackPanel>("rows").InvalidateMeasure();
  UI<Border>("standardPanel").InvalidateMeasure();
  var body=UI<ScrollViewer>("settingsBody");
  body.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  ((StackPanel)body.Content).InvalidateMeasure();
  body.InvalidateMeasure();
  UI<Border>("updatesPanel").Visibility=section==Section.App?Visibility.Visible:Visibility.Collapsed;
  UI<Border>("standardPanel").Visibility=devicesTab||soundTab||section==Section.Volume?Visibility.Collapsed:Visibility.Visible;
  UI<StackPanel>("devicePanel").Visibility=devicesTab?Visibility.Visible:Visibility.Collapsed;
  UI<Grid>("soundCards").Visibility=soundTab?Visibility.Visible:Visibility.Collapsed;
  Txt("info").Visibility=section==Section.Mic||section==Section.Meters||shortcutsTab||floatingTab?Visibility.Visible:Visibility.Collapsed;
  rowGroup="rows";
  if(section==Section.Mic){MicrophoneRows();return;}
  if(shortcutsTab){
   if(mouseShortcuts){
    ShortcutRows();
    Txt("info").Text=T("Otomatik seçilirse çift tık ilgili sekmeyi açar.","Automatic opens the tab linked to the single click.");
   }else KeyboardRows();
   return;
  }
  if(section==Section.Meters){
   UI<StackPanel>("rows").Children.Add(new TextBlock{Text=T("Gösterilecek alanlar","Show meters on"),FontSize=14,
    Foreground=BrushOf("accent"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,7,0,3)});
   MeterOptions();return;
  }
  if(devicesTab){DeviceRows();return;}
  if(soundTab){DrawSound();DrawGuard();BalanceLabels();ReadBalance();return;}
  if(section==Section.App){
   AppOptions();
   Choice(T("Dil","Language"),T("Türkçe","English"),new[]{0,1},v=>v==0?"Türkçe":"English",v=>cfg.English=v==1);
   return;
  }
  if(section==Section.Appearance){
   Toggle(T("Açık tema","Light theme"),cfg.Light,v=>cfg.Light=v);
   Choice(T("Yüzen düğme opaklığı","Dimmed opacity"),PercentText(cfg.Opacity),new[]{25,40,50,60,75},PercentText,v=>cfg.Opacity=v);
   var meters=new Button{Content=T("Göstergeler  ›","Meters  ›"),Width=120};
   meters.Click+=delegate{section=Section.Meters;Page(true);};
   Row(T("Canlı ses görünümü","Live signal display"),meters);
   return;
  }
  if(section==Section.Volume){
   rowGroup="controls";Txt("controlTitle").Text=T("Ses kontrolü","Volume controls");
   Toggle(T("Yüksek ses uyarısı","High volume warning"),cfg.Warn,v=>{cfg.Warn=v;confirmed=200;});
   Toggle(T("Windows sesiyle eşitle","Sync with Windows volume"),cfg.Integrated,v=>{cfg.Integrated=v;});
   var syncRow=(Grid)UI<StackPanel>("controls").Children[1];
   syncRow.Height=54;
   ((TextBlock)syncRow.Children[1]).VerticalAlignment=VerticalAlignment.Top;
   ((TextBlock)syncRow.Children[1]).Margin=new Thickness(0,7,0,0);
   syncRow.Children.Add(new TextBlock{Text=cfg.Integrated?T("%100’e kadar Windows sesi ayarlanır.","Uses Windows volume up to 100%."):T("Yalnızca kazanç değişir.","Only gain changes."),FontSize=12,Foreground=BrushOf("sub"),Margin=new Thickness(0,26,0,0)});
   Choice(T("Genel üst sınır","General limit"),P(cfg.Limit),new[]{100,125,150,200,250,300,400,500,600,750,1000},P,v=>{
    if(v<Percent(current)&&ready){ApplyLevel(v,true);if(Percent(current)>v)return;}
    if(managed){
     double ceiling=Gain(v);
     var old=cfg.Profiles.ConvertAll(x=>x.Gain);
     try{foreach(var item in cfg.Profiles)item.Gain=Math.Min(item.Gain,ceiling);StoreFilters();}
     catch(Exception error){for(int i=0;i<old.Count;i++)cfg.Profiles[i].Gain=old[i];MessageBox.Show(w,error.Message,"SoundBuff");return;}
    }
    cfg.Limit=v;
   });
   Choice(T("Ses adımı","Volume step"),PercentText(cfg.Step),new[]{1,2,5,10,20,25,50},PercentText,v=>cfg.Step=v);
   rowGroup="rows";syncRow.ToolTip=cfg.Integrated?T("Orta nokta Windows sesinin %100 olduğu seviyedir. Daha yüksek seviyelerde Equalizer APO devreye girer.","The midpoint sets Windows volume to 100%. Higher levels use Equalizer APO."):T("Yalnızca Equalizer APO kazancı değişir. Windows sesi aynı kalır.","Only Equalizer APO gain changes. Windows volume stays the same.");
  }else{
   Func<int,string> hide=v=>v==0?T("Hiçbir zaman","Never"):v==1?T("Aktifken","When active"):T("Her zaman","Always");
   Choice(T("Yüzen düğmeyi göster","Show floating button"),hide((int)cfg.HideFloating),new[]{0,1,2},hide,v=>cfg.HideFloating=(FloatRule)v);
   Func<int,string> pos=v=>v==0?T("Sabit","Fixed"):T("Manuel","Manual");
   Choice(T("Konum","Position"),pos(cfg.Manual?1:0),new[]{0,1},pos,v=>cfg.Manual=v==1);
   Choice(T("Soluklaşma","Dim after"),TimeLabel(cfg.Dim),new[]{0,3,5,-1},TimeLabel,v=>cfg.Dim=v);
   Choice(T("Gizlenme","Hide after"),TimeLabel(cfg.Hide),new[]{0,3,5,10,-1},TimeLabel,v=>cfg.Hide=v);
   Choice(T("Soluk görünüm","Dimmed opacity"),PercentText(cfg.Opacity),new[]{25,40,50,60,75},PercentText,v=>cfg.Opacity=v);
   var reset=new Button{Content=T("Sağ alta taşı","Bottom right")};
   FitFloatingChoice(reset);
   reset.Click+=delegate{Change(delegate{cfg.Positioned=false;});};
   Row(T("Konumu sıfırla","Reset position"),reset);
   var shortcuts=new Button{Content=T("Kısayollar  ›","Shortcuts  ›")};
   FitFloatingChoice(shortcuts);
   shortcuts.Click+=delegate{mouseShortcuts=true;section=Section.Shortcuts;Page(true);};
   Row(T("Tek ve çift tıklama","Single and double click"),shortcuts);
   Txt("info").Visibility=Visibility.Collapsed;
  }
 }
 static void Page(bool settings){
  CancelCapture();ResetMixerView();
  if(!settings||!soundTab)soundOverride=null;
  UI<Grid>("management").Visibility=Visibility.Collapsed;
  UI<StackPanel>("setup").Visibility=Visibility.Collapsed;
  UI<ScrollViewer>("home").Visibility=settings?Visibility.Collapsed:Visibility.Visible;
  UI<StackPanel>("options").Visibility=settings?Visibility.Visible:Visibility.Collapsed;
  if(settings){UI<ScrollViewer>("settingsBody").ScrollToTop();Rows();}
 }
}





