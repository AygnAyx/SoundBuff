using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Automation;
using Microsoft.Win32;

partial class Ses{
 static List<Endpoint> outputs=new List<Endpoint>();
 static string editing,stamp;
 static bool editingDefault;
 static bool ShowingDefault{get{return cfg.SharedSettings||editingDefault||outputs.Count==0;}}
 static string DefaultName{get{return T("Varsayılan","Default");}}
 static OutputProfile EditingProfile{get{return ShowingDefault?cfg.CommonProfile:For(editing);}}
 static Endpoint Selected{get{return outputs.Find(x=>x.Id==ActiveKey);}}
 static bool HasApo{get{return testing||File.Exists(MainFile)&&File.Exists(Path.Combine(Directory.GetParent(dir).FullName,"DeviceSelector.exe"));}}
 static bool ActiveBoost{get{return testing||linked&&(managed||!cfg.SetupDone);}}
 static int MaxLevel{get{return ActiveBoost?DeviceCap(ActiveProfile):100;}}
 static string lastObserved;
 static string volumeDevice;
 static string approvedOutput;
 static bool applyingSwitch;
 static readonly Dictionary<string,TextBlock> volumeLabels=new Dictionary<string,TextBlock>();
 static readonly Dictionary<string,DeviceVolumeControl> homeVolumes=new Dictionary<string,DeviceVolumeControl>();
 static int Desired(OutputProfile p,int max){
  int value=cfg.HoldLevel?cfg.CommonLevel:p.LastLevel;
  if(value<0)return -1;
  return Math.Max(Min,Math.Min(max,value));
 }
 static string SavedText(string id){
  int n=For(id).LastLevel;
  return n<0?"—":P(n);
 }
 static string OutputLevel(string id){
  if(id!=ActiveKey)return SavedText(id);
  if(Master.Muted)return T("Sessiz","Muted");
  return Available?P(Level):SavedText(id);
 }
 static void UpdatePickStatus(){
  if(ShowingDefault){
   Txt("pickStatus").Text=cfg.SharedSettings?T("Tüm aygıtlarda kullanılıyor","Used on all devices"):T("Ortak profil · Etkin değil","Shared profile · Inactive");
   return;
  }
  var e=outputs.Find(x=>x.Id==editing);
  bool active=e!=null&&e.Id==ActiveKey;
  Txt("pickStatus").Text=e==null?"":(active?T("Kullanımda  ·  ","In use  ·  "):"")+State(e)+"  ·  "+OutputLevel(e.Id);
 }
 static void UpdateVolumeLabels(){
  if(devicesTab)UpdatePickStatus();
  foreach(var entry in volumeLabels){
   bool active=entry.Key==ActiveKey;
   var text=entry.Value;
   int live=0;
   bool playing=!active&&liveOutputLevels.TryGetValue(entry.Key,out live)&&outputs.Any(o=>o.Id==entry.Key&&o.Online);
   var ep=outputs.Find(o=>o.Id==entry.Key&&o.Online);
   int? level=playing?(int?)live:ReadOutputLevel(ep);
   text.Text=ep!=null&&OutputSilent(entry.Key)?T("Sessiz","Muted"):level.HasValue?P(level.Value):OutputLevel(entry.Key);
   if(!Master.Muted&&!cfg.Paused&&active&&cfg.HoldLevel&&For(entry.Key).LastLevel>=0&&For(entry.Key).LastLevel!=Level)
    text.Text=SavedText(entry.Key)+" → "+P(Level);
   if(!cfg.Paused&&!OutputSilent(entry.Key)&&issues.ContainsKey("gain:"+entry.Key))text.Text="≈"+text.Text;
   text.ToolTip=ep==null?T("Son aygıt seviyesi  ","Last device volume  ")+SavedText(entry.Key):null;
   DeviceVolumeControl control;if(homeVolumes.TryGetValue(entry.Key,out control)&&control.root.IsVisible)control.Update();
  }
 }
 static void RememberVolume(bool switched){
  if(cfg.Paused)return;
  if(applyingSwitch||!Available||String.IsNullOrEmpty(ActiveKey))return;
  string id=ActiveKey;
  var p=For(id);bool changed=false;
  if(!cfg.HoldLevel||p.LastLevel<0){
   if(p.LastLevel!=Level){p.LastLevel=Level;changed=true;}
  }
  if(cfg.HoldLevel&&(!switched||cfg.CommonLevel<0)&&cfg.CommonLevel!=Level){
   if(cfg.CommonLevel<0||Level!=MaxLevel||cfg.CommonLevel<MaxLevel){cfg.CommonLevel=Level;changed=true;}
  }
  if(changed)Persist();
  UpdateVolumeLabels();
 }
 static void SyncDeviceLevel(){
  if(cfg.Paused){volumeDevice=ActiveKey;approvedOutput=null;UpdateVolumeLabels();return;}
  if(applyingSwitch||!Available||String.IsNullOrEmpty(ActiveKey))return;
  string id=ActiveKey;
  bool switched=volumeDevice!=null&&volumeDevice!=id;
  volumeDevice=id;
  if(switched){
   int wanted=Desired(ActiveProfile,MaxLevel);
   if(approvedOutput==id)confirmed=Math.Max(confirmed,wanted);
   approvedOutput=null;
   if(wanted>=0)RestoreLevel(wanted);
  }
  RememberVolume(switched);
 }
 static void RestoreLevel(int wanted){
  if(wanted<0||!Available||applyingSwitch)return;
  if(wanted==Level&&Math.Abs(Gain(wanted)-current)<.005)return;
  applyingSwitch=true;
  try{ApplyLevel(wanted,false);}finally{applyingSwitch=false;}
 }
 static void Hold(bool on){
  if(cfg.HoldLevel==on)return;
  Refresh(false);
  if(on){
   if(CanAdjust)ActiveProfile.LastLevel=Level;
   cfg.CommonLevel=CanAdjust?Level:ActiveProfile.LastLevel;
   cfg.HoldLevel=true;
  }else{
   cfg.HoldLevel=false;cfg.CommonLevel=-1;
   RestoreLevel(Desired(ActiveProfile,MaxLevel));
  }

  Persist();RenderDevices();
 }
 static List<Endpoint> RecentOutputs(List<Endpoint> list,string active){
  var times=cfg.Profiles.ToDictionary(p=>p.Id,p=>p.LastUsedUtc);
  return list.OrderByDescending(x=>x.Id==active)
   .ThenByDescending(x=>times.ContainsKey(x.Id)?times[x.Id]:0L)
   .ThenByDescending(x=>x.Online).ThenBy(x=>x.Name).ThenBy(x=>x.Id).ToList();
 }

 static List<Endpoint> inventory=new List<Endpoint>();
 static void Manage(){
  section=Section.Devices;
  UI<ScrollViewer>("home").Visibility=Visibility.Collapsed;
  UI<StackPanel>("options").Visibility=Visibility.Collapsed;
  UI<StackPanel>("setup").Visibility=Visibility.Collapsed;
  UI<Grid>("management").Visibility=Visibility.Visible;
  UI<ScrollViewer>("scanScroll").ScrollToTop();
  ScanNow();
 }
 static void ScanNow(){
  try{
   Refresh(false);
   Discover();
   ShowInventory();
  }catch(Exception error){
   if(testing)throw;
   MessageBox.Show(w,error.Message,T("Tarama tamamlanamadı","Scan failed"));
  }
 }
 static void FilterOutputs(string active){
  var hidden=new HashSet<string>(cfg.Profiles.Where(p=>p.Removed).Select(p=>p.Id));
  outputs=inventory.Where(x=>x.Id==active||!hidden.Contains(x.Id)).ToList();
 }
 static void SetRemoved(string id,bool remove){
  if(remove&&(id==ActiveKey||(!testing&&String.Equals(Endpoint.Default(1),"{0.0.0.00000000}."+id,StringComparison.OrdinalIgnoreCase))))return;
  var target=For(id);
  target.Removed=remove;
  if(remove&&cfg.PreferredOutput==id){cfg.PreferredOutput="";priority.Reset();}
  Persist();
  FilterOutputs(ActiveKey);
  if(remove&&editing==id)editing=ActiveKey;
  RenderDevices();
  ShowInventory();
 }
 static void ShowInventory(){
  var box=UI<StackPanel>("scanList");
  box.Children.Clear();
  int count=inventory.Count(x=>x.Online);
  Txt("scanSummary").Text=DateTime.Now.ToString("HH:mm:ss")+"   ·   "+count+T(" bağlı"," connected")+"   ·   "+(inventory.Count-count)+T(" bağlı değil"," offline");
  foreach(bool removed in new[]{false,true}){
   var group=inventory.Where(x=>For(x.Id).Removed==removed).ToList();
   if(group.Count==0)continue;
   if(removed)box.Children.Add(new TextBlock{Text=T("Listeden kaldırılanlar","Removed from list"),FontWeight=FontWeights.SemiBold,Foreground=BrushOf("sub"),FontSize=13,Margin=new Thickness(5,9,0,8)});
   foreach(var item in group){
    var e=item;bool active=e.Id==ActiveKey;
    var row=new Grid{Height=60};
    var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(13,0,107,0)};
    string name=inventory.Count(x=>x.Name==e.Name)>1?e.Name+" · "+e.Driver:e.Name;
    labels.Children.Add(new TextBlock{Text=name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13,ToolTip=e.Name+" · "+e.Driver});
    labels.Children.Add(new TextBlock{Text=State(e)+"  ·  "+OutputLevel(e.Id),Margin=new Thickness(0,3,0,0),FontSize=12,Foreground=BrushOf(active?"accent":"sub")});
    row.Children.Add(labels);
    if(active){
     row.Children.Add(new TextBlock{Text=T("Kullanımda","In use"),Foreground=BrushOf("accent"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,15,0),FontWeight=FontWeights.SemiBold,FontSize=12});
    }else{
     bool restore=removed;
     var action=new Button{Content=restore?T("Geri ekle","Restore"):T("Kaldır","Remove"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),MinWidth=80,FontSize=12,Foreground=BrushOf(restore?"accent":"ink")};
     action.ToolTip=restore?T("Listeye geri ekle","Restore to list"):T("SoundBuff listesinden kaldır","Remove from SoundBuff");
     AutomationProperties.SetName(action,name+" · "+action.Content);
     action.Click+=delegate{SetRemoved(e.Id,!restore);};
     row.Children.Add(action);
    }
    box.Children.Add(new Border{Background=BrushOf(active?"tint":"card"),CornerRadius=new CornerRadius(14),Margin=new Thickness(0,0,0,7),Child=row});
   }
  }
  if(inventory.Count==0)box.Children.Add(new TextBlock{Text=T("Ses çıkışı bulunamadı. Bir aygıt bağlayıp yeniden tara.","No outputs found. Connect a device and scan again."),TextWrapping=TextWrapping.Wrap});
 }
 static void Discover(){
  if(testing)return;
  var all=Endpoint.Scan();
  bool changed=false;
  foreach(var e in all.Where(x=>x.Online||x.Known||x.Attached)){
   var known=cfg.Profiles.Find(q=>q.Id==e.Id);
   if(known==null&&stamp!=null&&e.Online&&!e.Attached&&cfg.Notify&&tray!=null)
    tray.ShowBalloonTip(4000,"SoundBuff",e.Name+T(" bağlandı. Yükseltme için Aygıtlar sekmesini açın."," connected. Enable boost under Devices."),System.Windows.Forms.ToolTipIcon.Info);
   var p=For(e.Id);
   if(e.Online&&p.LastLevel<0&&e.Id!=ActiveKey){
    try{
     int sys=Master.Inspect(e.PathId);
     p.LastLevel=cfg.Integrated&&sys<100?sys:e.Attached?Percent(p.Gain):100;
     changed=true;
    }catch{}
   }
   if(p.Name!=e.Name||p.Driver!=e.Driver){p.Name=e.Name;p.Driver=e.Driver;changed=true;}
  }
  string active=ActiveKey;
  // Resolve fallback before Windows' temporary choice gets a new history timestamp.
  ObservePriority(all,active);
  bool newSelection=active!=lastObserved&&all.Any(e=>e.Id==active&&e.Online);
  if(newSelection){
   For(active).Removed=false;
   For(active).LastUsedUtc=DateTime.UtcNow.Ticks;
   lastObserved=active;changed=true;
  }
  if(changed){
   Persist();
   if(managed&&cfg.SharedSettings&&ready){
    try{StoreFilters();}catch(Exception ex){if(tray!=null)tray.ShowBalloonTip(4000,"SoundBuff",ex.Message,System.Windows.Forms.ToolTipIcon.Warning);}
   }
  }
  var list=all.Where(e=>e.Online||cfg.Profiles.Any(p=>p.Id==e.Id)).ToList();
  foreach(var p in cfg.Profiles)if(!String.IsNullOrEmpty(p.Name)&&!list.Any(x=>x.Id==p.Id))list.Add(new Endpoint{Id=p.Id,Name=p.Name,Driver=p.Driver});
  inventory=RecentOutputs(list,active);
  FilterOutputs(active);
  string key=ActiveKey+"|"+String.Join(";",inventory.Select(x=>x.Id+x.Name+x.Driver+x.Online+x.Attached+x.Disabled));
  if(key!=stamp){stamp=key;RenderDevices();RefreshOutputMenus();PaintPreferred();if(UI<Grid>("management").IsVisible)ShowInventory();if(newSelection)UI<ScrollViewer>("outputScroll").ScrollToTop();if(devicesTab&&UI<StackPanel>("options").IsVisible)Rows();}
 }
 static string State(Endpoint e){
  if(!e.Online)return T("Bağlı değil","Disconnected");
  if(e.Disabled)return T("Efektler kapalı","Effects off");
  if(!e.Attached)return T("Yalnızca Windows sesi","Windows only");
  return T("Yükseltme kurulu","Boost installed");
 }
 // Active Windows sessions and running copies count once per physical output.
 // The Windows default remains a separate selection even when it is idle.
 static readonly HashSet<string> quietStreams=new HashSet<string>();
 static readonly Dictionary<string,int> liveOutputLevels=new Dictionary<string,int>();
 static void UpdatePlayingOutputs(IEnumerable<SoundSession> sessions,Dictionary<string,int> limits){
  var playing=sessions.Where(s=>s.Playing&&!s.Pending&&!(s.Copied&&s.Failed))
   .ToLookup(s=>s.Output);
  var next=outputs.Where(e=>e.Online&&playing.Contains(e.Id)&&limits.ContainsKey(e.Id))
   .ToDictionary(e=>e.Id,e=>limits[e.Id]);
  var quiet=next.Keys.Where(id=>OutputSilent(id)||playing[id].All(s=>s.Muted||s.SourceSilent||s.Level==0)).ToList();
  bool changed=!quietStreams.SetEquals(quiet)||next.Count!=liveOutputLevels.Count||next.Keys.Any(id=>!liveOutputLevels.ContainsKey(id));
  if(!changed&&next.All(kv=>liveOutputLevels[kv.Key]==kv.Value))return;
  quietStreams.Clear();quietStreams.UnionWith(quiet);
  liveOutputLevels.Clear();
  foreach(var kv in next)liveOutputLevels.Add(kv.Key,kv.Value);
  if(changed)RenderHomeOutputs();
  else UpdateVolumeLabels();
 }
 static void RenderHomeOutputs(){
  var home=UI<StackPanel>("outputs");
  home.Children.Clear();volumeLabels.Clear();homeVolumes.Clear();
  int count=outputs.Count(e=>e.Online&&liveOutputLevels.ContainsKey(e.Id));
  UI<Border>("playingBadge").Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
  int muted=outputs.Count(e=>e.Online&&quietStreams.Contains(e.Id));
  Txt("playingCount").Text=(count-muted)+T(" aktif"," active")+(muted==0?"":"  ·  "+muted+T(" sessiz"," muted"));
  // Sort this view only. Keep history and device switch priorities intact.
  foreach(var e in outputs.Where(x=>x.Online||cfg.History).OrderByDescending(x=>x.Id==ActiveKey)
   .ThenByDescending(x=>x.Online&&liveOutputLevels.ContainsKey(x.Id)))
   home.Children.Add(DeviceRow(e,false));
  if(home.Children.Count==0)home.Children.Add(new TextBlock{Text=T("Bağlı çıkış bulunamadı.","No connected output."),Margin=new Thickness(10)});
  UpdateVolumeLabels();
 }
 static void RenderDevices(){
  RenderHomeOutputs();
  var list=UI<StackPanel>("setupList");
  list.Children.Clear();
  foreach(var e in outputs)
   if((e.Online||e.Attached)&&(stage==0||requestedOutputs.Contains(e.Id)))list.Children.Add(DeviceRow(e,true));
  if(list.Children.Count==0)list.Children.Add(new TextBlock{Text=T("Bağlı çıkış bulunamadı.","No connected outputs."),Margin=new Thickness(8)});
  WizardLabels();
 }
 static string OutputGlyph(Endpoint e){
  string d=(e.Name+" "+e.Driver).ToLowerInvariant();
  if(d.Contains("kulak")||d.Contains("head")||d.Contains("g633"))return "\uE7F6";
  if(d.Contains("hdmi")||d.Contains("amd high")||d.Contains("nvidia high")||d.Contains("vx279"))return "\uE7F4";
  return "\uE7F5";
 }
 static FrameworkElement DeviceRow(Endpoint e,bool setup){
  bool active=e.Id==ActiveKey;
  bool playing=!setup&&e.Online&&liveOutputLevels.ContainsKey(e.Id);
  bool quiet=playing&&quietStreams.Contains(e.Id);
  bool highlighted=active||playing&&!quiet;
  Grid row=new Grid{Height=50,Tag=e.Id};
  TextBlock icon=new SoundBuff.Controls.SymbolText{Text=OutputGlyph(e),FontSize=16,Foreground=BrushOf(highlighted?"accent":"sub"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,0,0)};
  StackPanel desc=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(30,0,0,0)};
  string name=e.Name;
  if(outputs.Count(x=>x.Name==name)>1)name+=" · "+e.Driver;
  var title=new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold,FontSize=13};
  var clip=new Grid{ClipToBounds=true};clip.Children.Add(title);desc.Children.Add(clip);
  string detail=(active?T("Seçili  ·  ","Selected  ·  "):"")+State(e);
  if(!setup){
   if(quiet)detail=(active?DefaultName:T("Kullanımda","In use"))+"  ·  "+
    (OutputSilent(e.Id)?State(e):T("Sessiz","Muted"));
   else if(active)detail=DefaultName+"  ·  "+(playing?T("Aktif","Active"):State(e));
   else if(playing)detail=T("Aktif  ·  ","Active  ·  ")+State(e);
  }
  if(setup&&stage==2)detail=State(e);
  if(setup&&stage==0&&e.Online){
   desc.Margin=new Thickness(30,0,60,0);
   var mark=new CheckBox{IsChecked=requestedOutputs.Contains(e.Id),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)};
   AutomationProperties.SetName(mark,name);
   mark.Click+=delegate{
    if(mark.IsChecked==true)requestedOutputs.Add(e.Id);else requestedOutputs.Remove(e.Id);
    WizardLabels();
   };
   row.Children.Add(mark);Panel.SetZIndex(mark,1);
  }
  var line=new DockPanel();
  if(quiet){
   var mute=Glyph("\uE74F");
   mute.FontSize=13;mute.Margin=new Thickness(0,0,5,0);mute.Foreground=BrushOf("sub");
   line.Children.Add(mute);
  }else if(playing){
   line.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M1,4 V8 M4,2 V10 M7,0 V12 M10,3 V9 M13,5 V7"),
    Width=15,Height=13,Margin=new Thickness(0,0,5,0),Stroke=BrushOf("accent"),StrokeThickness=1.7,
    StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,VerticalAlignment=VerticalAlignment.Center});
  }
  line.Children.Add(new TextBlock{Text=detail,FontWeight=FontWeights.Normal,FontSize=12,Foreground=BrushOf(highlighted?"accent":"sub"),TextTrimming=TextTrimming.CharacterEllipsis});
  desc.Children.Add(line);
  var content=new Grid();content.Children.Add(icon);content.Children.Add(desc);
  if(!setup){
   bool two=active&&cfg.HoldLevel;
   desc.Margin=new Thickness(30,0,two?105:56,0);
   var volume=new TextBlock{FontSize=two?12:13,FontWeight=FontWeights.SemiBold,Foreground=BrushOf(highlighted?"accent":"sub"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
   volumeLabels[e.Id]=volume;content.Children.Add(volume);
   if(e.Online)BindOutputPopup(e,volume);
  }
  bool install=!setup&&e.Online&&(!e.Attached||e.Disabled);
  var face=new Button{Content=content,HorizontalContentAlignment=HorizontalAlignment.Stretch,Background=BrushOf(active?"tint":"card"),Margin=new Thickness(0,1,setup?0:54,1),Padding=new Thickness(6,1,9,1),ToolTip=e.Name+" · "+e.Driver};
  Marquee(face,clip,title);
  if(playing)face.ToolTip=name+" · "+detail+(active?" · "+State(e):"");
  AutomationProperties.SetName(face,name+" "+detail+(quiet&&OutputSilent(e.Id)?T(" · Sessiz"," · Muted"):""));
  face.Focusable=!setup&&e.Online;
  if(!face.Focusable)face.Cursor=System.Windows.Input.Cursors.Arrow;
  face.Click+=delegate{if(!face.Focusable)return;if(active)DeviceSettings(e.Id);else SwitchOutput(e);};
  row.Children.Add(face);
  if(!setup){
   var button=new Button{Content="\uE713",ContentTemplate=(DataTemplate)w.FindResource("symbolFace"),UseLayoutRounding=false,FontWeight=FontWeights.Normal,FontSize=16,Width=48,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,1,1,1),Padding=new Thickness(0),ToolTip=T("Aygıt profili","Device profile")};
   button.Background=Brushes.Transparent;button.Foreground=BrushOf(active?"accent":"sub");
   if(install){
    button=new Button{Content=T("Kur","Set up"),ToolTip=T("Yükseltmeyi kur","Set up boost"),Width=48,Margin=new Thickness(0,1,1,1),Padding=new Thickness(1),FontSize=12,Background=Brushes.Transparent,Foreground=BrushOf("accent"),HorizontalAlignment=HorizontalAlignment.Right};
    button.Click+=delegate{Choose(e.Id);};
   }else button.Click+=delegate{DeviceSettings(e.Id);};
   row.Children.Add(button);
  }
  return row;
 }
 static void BindOutputPopup(Endpoint e,TextBlock target){
  var control=new DeviceVolumeControl(e.Id);homeVolumes[e.Id]=control;
  control.root.Margin=new Thickness(0);
  var caption=new TextBlock{Text=CompactDeviceName(e),FontSize=12,Foreground=BrushOf("sub"),TextTrimming=TextTrimming.CharacterEllipsis};
  var content=new StackPanel{Width=205};content.Children.Add(caption);content.Children.Add(control.root);
  var face=new Border{Background=BrushOf("card"),BorderBrush=BrushOf("line"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(11),Padding=new Thickness(10,7,10,5),Child=content};
  var popup=new Popup{PlacementTarget=target,Placement=PlacementMode.Top,AllowsTransparency=true,StaysOpen=true,Child=face,VerticalOffset=-4,HorizontalOffset=-120};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
  timer.Tick+=delegate{
   if(target.IsMouseOver||face.IsMouseOver||control.bar.IsMouseCaptureWithin)return;
   timer.Stop();popup.IsOpen=false;
  };
  target.Cursor=Cursors.Hand;
  target.MouseEnter+=delegate{control.Update();if(!cfg.Paused&&control.bar.IsEnabled){popup.IsOpen=true;timer.Start();}};
  target.MouseLeave+=delegate{if(popup.IsOpen)timer.Start();};
  target.PreviewMouseLeftButtonDown+=(sender,args)=>{args.Handled=true;};
  target.PreviewMouseLeftButtonUp+=(sender,args)=>{args.Handled=true;};
  target.PreviewMouseWheel+=(sender,args)=>{control.Update();if(!control.bar.IsEnabled)return;args.Handled=true;control.Wheel(args.Delta);};
  target.Unloaded+=delegate{timer.Stop();popup.IsOpen=false;};
  target.IsVisibleChanged+=delegate{if(!target.IsVisible){timer.Stop();popup.IsOpen=false;}};
 }
 static void SwitchOutput(Endpoint e){
  if(!e.Online)return;
  priority.Cancel();
  if(testing){testOutputRequest=e.Id;return;}
  try{
   if(!managed&&HasApo)EnableProfiles();
   Refresh(false);
   var target=For(e.Id);
   int cap=e.Attached&&!e.Disabled&&managed?DeviceCap(target):100;
   int wanted=cfg.Paused?-1:Desired(target,cap);
   if(!cfg.Paused&&wanted<0&&target.Gain>0)wanted=Math.Min(cap,Percent(target.Gain));
   if(cfg.Warn&&wanted>200&&MessageBox.Show(w,e.Name+"  ·  "+P(wanted)+"\n"+T("Yüksek ses seviyesiyle geçiş yapılsın mı?","Switch at this high volume?"),"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   double oldGain=target.Gain;
   bool lower=managed&&wanted>=0&&Gain(wanted)<target.Gain;
   if(lower){target.Gain=Gain(wanted);try{StoreFilters();}catch{target.Gain=oldGain;throw;}}
   approvedOutput=e.Id;
   try{e.Switch(cfg.Calls);}catch{
    approvedOutput=null;
    if(lower){target.Gain=oldGain;StoreFilters();}
    throw;
   }Refresh(true);Discover();
   if(!String.Equals(Endpoint.Default(1),e.PathId,StringComparison.OrdinalIgnoreCase))throw new Exception(T("Windows değişikliği doğrulamadı.","Windows did not confirm the change."));
  }catch(Exception ex){
   if(MessageBox.Show(w,T("Çıkış değiştirilemedi. Windows ses ayarları açılsın mı?","Could not switch. Open Windows sound settings?")+"\n"+ex.Message,"SoundBuff",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Process.Start("ms-settings:sound");
  }
 }
 static void DeviceSettings(string id){
  editing=id;editingDefault=false;section=Section.Devices;Page(true);
 }
 static string DisplayName(Endpoint e){
  return outputs.Count(x=>x.Name==e.Name)>1?e.Name+" · "+e.Driver:e.Name;
 }
 static void SelectProfile(string id){
  if(cfg.SharedSettings)return;
  editingDefault=id==null;
  if(!editingDefault)editing=id;
  Rows();
 }
 static void ChangeSharing(bool enabled){
  var source=EditingProfile;
  Change(delegate{
   ShareProfile(enabled,source);
   if(cfg.SharedSettings==enabled)editingDefault=false;
  });
 }
 static System.Windows.Controls.Primitives.Popup BuildDevicePicker(bool preferred=false){
  // Extend toward the window edge, leaving a small inset.
  var anchor=preferred?preferredButton:Btn("pickDevice");
  double width=preferred?294:anchor.Width+24;
  var menu=new System.Windows.Controls.Primitives.Popup{
   PlacementTarget=anchor,HorizontalOffset=preferred?anchor.Width-width:0,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
   StaysOpen=false,AllowsTransparency=true,VerticalOffset=4};
  var choices=new StackPanel();
  // The shared preset is a settings choice, never a Windows output.
  foreach(var item in new Endpoint[]{null}.Concat(outputs)){
   var ep=item;
   string name=ep==null?(preferred?NoPreference:DefaultName):(preferred?CompactDeviceName(ep):DisplayName(ep));
   string state=ep==null?T("Tüm aygıtlar için ortak profil","Shared profile for all devices"):
    (ep.Id==ActiveKey?T("Kullanımda  ·  ","In use  ·  "):"")+State(ep);
   if(preferred)state=ep==null?T("Windows seçimini kullan","Use Windows selection"):
    ep.Id==ActiveKey&&ep.Online?T("Kullanımda","In use"):ep.Online?T("Bağlı","Connected"):T("Bağlı değil","Disconnected");
   var label=new StackPanel{Width=width-46};
   var title=new TextBlock{Text=name,TextWrapping=TextWrapping.NoWrap,FontSize=12,TextTrimming=TextTrimming.CharacterEllipsis};
   var clip=new Grid{ClipToBounds=true};clip.Children.Add(title);label.Children.Add(clip);
   label.Children.Add(new TextBlock{Text=state,TextWrapping=TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=11,Foreground=BrushOf("sub")});
   var option=new Button{Content=label,Height=42,ToolTip=name,Padding=new Thickness(6,3,6,3),
     Style=(Style)w.FindResource(typeof(Button)),Margin=new Thickness(0,1,0,1)};
   Marquee(option,clip,title);
   option.IsEnabled=preferred||ep==null||!cfg.SharedSettings;
   Pick(option,preferred?(ep==null?String.IsNullOrEmpty(cfg.PreferredOutput):ep.Id==cfg.PreferredOutput):
    (ep==null?ShowingDefault:!ShowingDefault&&ep.Id==editing));
   AutomationProperties.SetName(option,name);
   option.Click+=delegate{
    menu.IsOpen=false;
    if(preferred)SetPreferred(ep==null?"":ep.Id);
    else SelectProfile(ep==null?null:ep.Id);
   };
   choices.Children.Add(option);
  }
  var scroll=new ScrollViewer{Content=choices,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Height=176,CanContentScroll=false,Style=null};
  menu.Child=new Border{Width=width,Height=188,Child=scroll,Padding=new Thickness(5),CornerRadius=new CornerRadius(14),Background=BrushOf("bg"),BorderBrush=BrushOf("edge"),BorderThickness=new Thickness(1)};
  foreach(System.Collections.DictionaryEntry entry in w.Resources) ((Border)menu.Child).Resources[entry.Key]=entry.Value;
  return menu;
 }
 static void DevicePicker(bool preferred=false){
  var menu=BuildDevicePicker(preferred);
  var scroll=(ScrollViewer)((Border)menu.Child).Child;
  int selected=preferred?1+outputs.FindIndex(ep=>ep.Id==cfg.PreferredOutput):ShowingDefault?0:1+outputs.FindIndex(ep=>ep.Id==editing);
  menu.Opened+=delegate{scroll.ScrollToVerticalOffset(Math.Max(0,selected-2)*44);};
  menu.IsOpen=true;
 }
 static void DeviceRows(){
  var e=outputs.Find(x=>x.Id==editing)??Selected??outputs.FirstOrDefault();
  editing=e==null?null:e.Id;
  var p=EditingProfile;
  Txt("profileTitle").Text=ShowingDefault?T("Ortak profil","Shared profile"):T("Ses profili","Sound profile");
  Txt("allTitle").Text=T("Geçiş davranışı","Output switching");
  Btn("setupDevices").Content=T("Toplu kurulum","Set up devices");
  Txt("pickLabel").Text=ShowingDefault?DefaultName:DisplayName(e);
  Tip("pickDevice",Txt("pickLabel").Text);
  UpdatePickStatus();
  Btn("useDevice").Content=T("Bu aygıta geç","Switch output");
  Btn("useDevice").Visibility=!ShowingDefault&&e!=null&&e.Online&&e.Id!=ActiveKey?Visibility.Visible:Visibility.Collapsed;
  rowGroup="profileRows";
  UI<StackPanel>(rowGroup).Children.Clear();
  var editSound=new Button{Content=PresetName(p.Eq)+"   ›",Width=FloatChoiceWidth,Height=FloatChoiceHeight,Padding=new Thickness(4,0,4,0)};
  editSound.Click+=delegate{SoundPage(p);};
  Row(T("Ses profili ve denge","Profile and balance"),editSound);
  Choice(T("Aygıt üst sınırı","Device limit"),P(p.Limit),volumeLimits,P,v=>UpdateProfile(p,p.Enhance,p.Eq,v));
  var share=UI<CheckBox>("shareProfile");
  Txt("shareProfileLabel").Text=T("Tüm aygıtlarda aynı profili kullan","Use the same profile on all devices");
  AutomationProperties.SetName(share,Txt("shareProfileLabel").Text);
  Txt("devicesCaption").Text=T("Ses aygıtları","Audio devices");
  Btn("manageOutputs").Content=T("Yönet   ›","Manage   ›");
  share.IsChecked=cfg.SharedSettings;
  rowGroup="allRows";UI<StackPanel>(rowGroup).Children.Clear();
  Toggle(T("Aygıt değiştirirken sesi koru","Keep volume when switching"),cfg.HoldLevel,v=>Hold(v));
  Toggle(T("Bağlı olmayanları göster","Show offline outputs"),cfg.History,v=>cfg.History=v);
  Toggle(T("Yeni aygıt bildirimi","New output notification"),cfg.Notify,v=>cfg.Notify=v);
  Toggle(T("Aramalarda da aynı çıkışı kullan","Use the same output for calls"),cfg.Calls,v=>cfg.Calls=v);
  rowGroup="rows";
  Txt("info").Visibility=Visibility.Collapsed;
  Txt("deviceLimitHint").Text=T("Genel sınır "+P(cfg.Limit)+". Düşük olan sınır geçerli.","General limit "+P(cfg.Limit)+". The lower limit applies.");
  ((Grid)UI<StackPanel>("allRows").Children[0]).ToolTip=T("Kapalıyken her çıkış son ses seviyesini hatırlar.","When off, each output remembers its last volume.");
 }
 static void ShareProfile(bool enable,OutputProfile source){
  if(enable==cfg.SharedSettings)return;
  var prior=cfg.CommonProfile;
  var copy=new OutputProfile{Enhance=source.Enhance,Eq=source.Eq,Effect=source.Effect,Bands=BandsOf(source),Limit=source.Limit,Guard=source.Guard,
   GuardMode=ModeIndex(source),QuietGain=QuietDb(source),PeakLimit=PeakDb(source)};
  if(enable)cfg.CommonProfile=copy;
  cfg.SharedSettings=enable;
  try{ApplyProfileChanges();}
  catch(Exception ex){cfg.SharedSettings=!enable;cfg.CommonProfile=prior;ProfileError(ex);}
 }
 static void ProfileError(Exception error){
  if(testing)throw error;
  MessageBox.Show(w,error.Message,"SoundBuff");
 }
 static void ApplyProfileChanges(){
  if(!HasApo)return;
  if(!managed)EnableProfiles();
  var old=cfg.Profiles.ConvertAll(x=>x.Gain);
  try{
   foreach(var output in cfg.Profiles)output.Gain=Math.Min(output.Gain,Gain(DeviceCap(output)));
   StoreFilters();
  }catch{
   for(int i=0;i<old.Count;i++)cfg.Profiles[i].Gain=old[i];
   throw;
  }
 }
 static void UpdateProfile(OutputProfile output,bool enhance,int eq,int limit){
  var p=Effective(output);
  int a=p.Eq,b=p.Limit;bool c=p.Enhance;
  try{
   p.Limit=limit;p.Eq=eq;p.Enhance=enhance;
   if(cfg.SharedSettings||p!=cfg.CommonProfile)ApplyProfileChanges();
  }catch(Exception ex){p.Eq=a;p.Limit=b;p.Enhance=c;ProfileError(ex);}
 }
 static int stage;
 static readonly HashSet<string> requestedOutputs=new HashSet<string>();
 static void SetStage(int step){
  stage=step;Discover();RenderDevices();
 }
 static void WizardLabels(){
  if(!UI<StackPanel>("setup").IsVisible)return;
  bool first=stage==0,second=stage==1;
  bool any=outputs.Any(e=>e.Online&&requestedOutputs.Contains(e.Id));
  Txt("setupHeading").Text=T("Yükseltme kurulumu","Set up boost");
  Txt("stepNumber").Text=T("ADIM ","STEP ")+(stage+1)+" / 3";
  for(int i=0;i<3;i++)UI<Border>("stage"+i).Background=BrushOf(i<=stage?"accent":"chip");
  Txt("installLabel").Text=T("Bu bilgisayara kur ve Başlat’a ekle","Install for this user and add to Start");
  Txt("welcome").Text=first?T("Ses çıkışlarını seç","Choose audio outputs"):second?T("Yükseltmeyi kur","Install boost"):T("Kurulumu kontrol et","Check setup");
  Txt("intro").Text=first?T("%100’ün üzerinde ses kullanmak istediğin çıkışları seç.","Choose outputs you want to boost above 100%."):
   second?T("Aşağıdaki seçimi Equalizer APO penceresinde de işaretle.","Select these outputs in Equalizer APO as well."):
   T("Seçtiğin aygıtların güncel kayıt durumu aşağıda.","Current registration status of your chosen outputs.");
  Txt("how").Visibility=second?Visibility.Visible:Visibility.Collapsed;
  Txt("how").Text=HasApo?T("1. Playback devices bölümünü aç.\n2. Seçtiğin çıkışları işaretle. Mikrofonları değiştirme.\n3. OK ile onayla ve testin bitmesini bekle.","1. Open Playback devices.\n2. Check your outputs. Leave microphones unchanged.\n3. Select OK and wait for the test."):T("Önce Equalizer APO’yu kurup buraya dön.","Install Equalizer APO and return here.");
  Txt("setupNote").Text=first?T("Bu seçim kurulum listesini hazırlar. Kayıtlı çıkışları yeniden kurman gerekmez.","This prepares your list. Registered outputs need no further setup."):
   second?T("Kurulum sırasında ses kısa süre kesilebilir. Mevcut yapılandırman yedeklenir.","Audio may pause briefly. Your existing configuration will be backed up."):
   T("Kayıt durumu sesin yükseldiğini doğrulamaz. Düşük seviyede dinleyerek kontrol et.","Registration alone does not confirm boost. Listen at low volume to check.");
  Btn("install").IsEnabled=!first||any;
  Btn("install").Content=first?T("Devam et","Continue"):second?(HasApo?T("Equalizer APO’yu aç  ↗","Open Equalizer APO  ↗"):T("Equalizer APO’yu indir  ↗","Download Equalizer APO  ↗")):T("Genel ekrana dön","Return to General");
  Btn("finish").Content=first?T("Mevcut aygıtlarla devam et","Continue with current devices"):second?T("Kurulumu kontrol et","Check setup"):T("Yeniden tara","Scan again");
  Tip("wizardBack",T("Geri","Back"));
 }
 static void Choose(string single=null){
  Open();UI<Grid>("management").Visibility=Visibility.Collapsed;UI<ScrollViewer>("home").Visibility=Visibility.Collapsed;UI<StackPanel>("options").Visibility=Visibility.Collapsed;UI<StackPanel>("setup").Visibility=Visibility.Visible;
  Discover();requestedOutputs.Clear();
  foreach(var e in outputs.Where(e=>e.Online&&(single==null?e.Id==ActiveKey||e.Attached:e.Id==single)))requestedOutputs.Add(e.Id);
  SetStage(0);
 }
 static void InstallLocal(){
  string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","SoundBuff");
  Directory.CreateDirectory(root);
  string dest=Path.Combine(root,"SoundBuff.exe");
  string exe=typeof(Ses).Assembly.Location;
  if(!String.Equals(exe,dest,StringComparison.OrdinalIgnoreCase))File.Copy(exe,dest,true);
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic link=shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"SoundBuff.lnk"));
  link.TargetPath=dest;link.WorkingDirectory=root;link.IconLocation=dest+",0";link.Save();
 }
 static void SetupAction(bool launch){
  try{
   if(!HasApo&&launch){Process.Start("https://sourceforge.net/projects/equalizerapo/");return;}
   if(HasApo)EnableProfiles();
   if(launch){
    string root=Directory.GetParent(dir).FullName;
    Process.Start(new ProcessStartInfo(Path.Combine(root,"DeviceSelector.exe")){WorkingDirectory=root,UseShellExecute=true});return;
   }
   if(!testing&&UI<CheckBox>("localInstall").IsChecked==true)InstallLocal();
   bool checkMic=!cfg.SetupDone||UI<CheckBox>("localInstall").IsChecked==true;
   cfg.SetupDone=true;Persist();Page(false);Refresh(true);Discover();RenderDevices();
   if(checkMic&&MicAccessBlocked())OpenMicPrivacy();
  }catch(OperationCanceledException){}catch(Exception ex){MessageBox.Show(w,ex.Message,"SoundBuff");}
 }
}



