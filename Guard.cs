using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Globalization;

partial class Ses {
 static byte[] processor;
 static string processorHash;
 static string EnsureDynamics(){
  if(processor==null){
   using(var src=typeof(Ses).Assembly.GetManifestResourceStream("SesArtiDynamics.dll"))
   using(var buffer=new MemoryStream()){
    src.CopyTo(buffer);processor=buffer.ToArray();
   }
   using(var sha=SHA256.Create())processorHash=BitConverter.ToString(sha.ComputeHash(processor)).Replace("-","");
  }
  string path=Path.Combine(dir,"SesArtiDynamics-"+processorHash.Substring(0,12)+".dll");
  if(!File.Exists(path)){
   string temp=path+"."+Guid.NewGuid()+".tmp";
   try{
    File.WriteAllBytes(temp,processor);
    File.Move(temp,path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  if(!File.ReadAllBytes(path).SequenceEqual(processor))
   throw new IOException(T("Ani ses koruması eklentisi doğrulanamadı.","Could not verify the dynamics plug-in."));
  return path;
 }
 const int ManualMode=5;
 static readonly int[] ceilings={1,6,3,1,1};
 static readonly double[] lifts={3,6,4.5,1.5,0};
 static int ModeIndex(OutputProfile p){return p.GuardMode>=0&&p.GuardMode<=ManualMode?p.GuardMode:0;}
 static double QuietDb(OutputProfile p){return p.QuietGain>=0&&p.QuietGain<=12?p.QuietGain:3;}
 static double PeakDb(OutputProfile p){return p.PeakLimit>=-24&&p.PeakLimit<=0?p.PeakLimit:-3;}
 static string GuardTitle(){return T("Ani ses koruması","Peak control");}
 static string GuardName(int mode){
  switch(mode){
   case 0:return T("Dengeli","Balanced");
   case 1:return T("Gece","Night");
   case 2:return T("Konuşma","Speech");
   case 3:return T("Müzik","Music");
   case 4:return T("Sadece sınırla","Limiter only");
   case ManualMode:return T("Manuel","Manual");
   default:return T("Kapalı","Off");
  }
 }
 static string SignedDb(double n){
  return n.ToString("+0.#;-0.#;0",cfg.English?inv:CultureInfo.GetCultureInfo("tr-TR")).Replace('-','−');
 }
 static string GuardStats(int mode,OutputProfile p){
  double low=mode==ManualMode?QuietDb(p):lifts[mode];
  double peak=mode==ManualMode?PeakDb(p):-ceilings[mode];
  return T("Kısık sesler ","Quiet sounds ")+SignedDb(low)+" dB   ·   "+T("Tepe ","Peak ")+SignedDb(peak)+" dBFS";
 }
 static void DrawGuard(){
  var activeProfile=Effective(ActiveProfile);
  int activeMode=ModeIndex(activeProfile);
  bool available=CanAdjust&&HasApo&&managed&&(testing||linked);
  var home=UI<CheckBox>("homeGuardOn");
  home.IsEnabled=available;home.IsChecked=activeProfile.Guard;
  AutomationProperties.SetName(home,GuardTitle()+" · "+GuardName(activeMode));
  bool active=activeProfile.Guard&&available;
  Txt("homeGuardTitle").Text=GuardTitle();
  Txt("homeGuardProfile").Text=active?GuardName(activeMode):T("Kapalı","Off");
  Txt("homeGuardProfile").Foreground=BrushOf(active?"accent":"sub");
  UI<System.Windows.Shapes.Path>("homeGuardIcon").Stroke=Txt("homeGuardProfile").Foreground;
  UI<Border>("homeGuardBadge").Background=System.Windows.Media.Brushes.Transparent;
  AutomationProperties.SetName(Btn("openGuard"),GuardTitle()+" · "+GuardName(activeMode));
  var p=SoundProfile;
  int mode=ModeIndex(p);
  var sw=UI<CheckBox>("guardOn");
  sw.IsEnabled=CanEditSound;sw.IsChecked=p.Guard;
  AutomationProperties.SetName(sw,GuardTitle()+" · "+GuardName(mode));
  Txt("guardTitle").Text=GuardTitle();
  Txt("guardTarget").Text=SoundStatus();
  Txt("guardTarget").ToolTip=SoundTarget();
  Txt("guardLabel").Text=T("Koruma profili","Protection profile");
  Txt("guardHint").Text=GuardStats(mode,p);
  Txt("guardHint").Visibility=mode==ManualMode?Visibility.Collapsed:Visibility.Visible;
  UI<Grid>("guardManual").Visibility=mode==ManualMode?Visibility.Visible:Visibility.Collapsed;
  UI<Grid>("guardManual").IsEnabled=CanEditSound;
  quietInput.Show(p);peakInput.Show(p);
  var b=Btn("guardSelect");
  b.Content=FloatingChoiceFace(GuardName(mode),true,null,b.Width);b.IsEnabled=CanEditSound;
  AutomationProperties.SetName(b,GuardTitle()+" · "+GuardName(mode));
  Pick(b,p.Guard&&CanEditSound);
 }
 static void SetGuard(OutputProfile p,bool enabled,int index,double? quiet=null,double? peak=null,bool activeOutput=false){
  if(busy||exiting)return;
  bool old=p.Guard;int previous=p.GuardMode;
  double oldQuiet=p.QuietGain,oldPeak=p.PeakLimit;
  if(p!=(activeOutput?Effective(ActiveProfile):SoundProfile)){DrawGuard();return;}
  if(old&&!enabled&&p==Effective(ActiveProfile)&&!cfg.Paused&&cfg.Warn&&Percent(current)>200){
   if(testing)throw new Exception("Unexpected guard warning");
   if(MessageBox.Show(w,T("Koruma kapanınca ses aniden yükselebilir. Devam edilsin mi?","Turning off peak control may increase the volume suddenly. Continue?"),
       "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){Draw();return;}
  }
  try{
   p.Guard=enabled;p.GuardMode=index;
   if(quiet.HasValue)p.QuietGain=quiet.Value;
   if(peak.HasValue)p.PeakLimit=peak.Value;
   if((old||enabled)&&(p!=cfg.CommonProfile||cfg.SharedSettings))ApplyProfileChanges();
   Persist();
  }catch(Exception e){
   p.Guard=old;p.GuardMode=previous;p.QuietGain=oldQuiet;p.PeakLimit=oldPeak;ProfileError(e);
  }
  Refresh(true);
 }
 static Popup GuardPopup(Button anchor,OutputProfile p){
  var list=new StackPanel();
  const int width=374;
  var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,
   HorizontalOffset=anchor.ActualWidth-width,VerticalOffset=4,StaysOpen=false,AllowsTransparency=true};
  var face=new Border{Child=list,Width=width,Background=BrushOf("bg"),Padding=new Thickness(5),BorderBrush=BrushOf("edge"),
   BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14)};
  foreach(System.Collections.DictionaryEntry entry in w.Resources)face.Resources[entry.Key]=entry.Value;
  popup.Child=face;
  for(int i=0;i<=ManualMode;i++){
   int index=i;
   var content=new Grid{Width=338};
   content.Children.Add(new TextBlock{Text=GuardName(i),FontSize=13,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
   content.Children.Add(new TextBlock{Text=GuardStats(i,p),FontWeight=FontWeights.Normal,FontSize=12,Foreground=BrushOf("sub"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center});
   var b=new Button{Content=content,Height=40,Padding=new Thickness(2),Margin=new Thickness(0,1,0,1),Style=(Style)w.FindResource(typeof(Button))};
   AutomationProperties.SetName(b,GuardName(i)+" · "+GuardStats(i,p));
   Pick(b,ModeIndex(p)==i);
   b.Click+=delegate{
    popup.IsOpen=false;
    SetGuard(p,p.Guard,index);
   };
   list.Children.Add(b);
  }
  return popup;
 }
 static GuardInput quietInput,peakInput;
 sealed class GuardInput {
  internal readonly TextBox field=new TextBox{FontSize=13,FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),
   Background=System.Windows.Media.Brushes.Transparent,Width=45,VerticalContentAlignment=VerticalAlignment.Center,
   TextAlignment=TextAlignment.Center,MaxLength=6,Padding=new Thickness(0)};
  readonly TextBlock caption=new TextBlock{VerticalAlignment=VerticalAlignment.Center,FontSize=12,FontWeight=FontWeights.Medium};
  readonly bool low;
  readonly double min,max;
  readonly Button minus,plus;
  OutputProfile profile;
  double value;
  internal GuardInput(bool quiet){
   low=quiet;min=low?0:-24;max=low?12:0;
   var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=low?HorizontalAlignment.Left:HorizontalAlignment.Right};
   row.Children.Add(caption);
   var group=new StackPanel{Orientation=Orientation.Horizontal};
   var box=new Border{Child=group,CornerRadius=new CornerRadius(10),Margin=new Thickness(6,0,0,0)};
   box.SetResourceReference(Border.BackgroundProperty,"chip");
   field.SetResourceReference(Control.ForegroundProperty,"ink");
   minus=StepButton(-1);plus=StepButton(1);
   group.Children.Add(minus);group.Children.Add(field);
   var unit=new TextBlock{Text=low?"dB":"dBFS",FontSize=11,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0)};
   unit.SetResourceReference(TextBlock.ForegroundProperty,"sub");
   group.Children.Add(unit);group.Children.Add(plus);row.Children.Add(box);
   UI<Grid>("guardManual").Children.Add(row);
   field.GotKeyboardFocus+=delegate{field.SelectAll();};
   field.PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape||e.Key==Key.Enter){
     if(e.Key==Key.Escape)field.Text=SignedDb(value);
     e.Handled=true;Btn("guardSelect").Focus();
    }
   };
   field.LostKeyboardFocus+=delegate{Commit();};
  }
  Button StepButton(int direction){
   var b=new Button{Content=direction<0?"−":"+",Height=32,Width=30,FontSize=16,Padding=new Thickness(0),Background=System.Windows.Media.Brushes.Transparent};
   b.Click+=delegate{Apply(value+direction*.5);};
   return b;
  }
  internal void Commit(){
   double n;
   if(double.TryParse(field.Text.Trim().Replace('−','-').Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,inv,out n)&&n>=min&&n<=max)
    Apply(n);
   field.Text=SignedDb(value);
  }
  void Apply(double n){
   if(profile==null||ModeIndex(profile)!=ManualMode)return;
   n=Math.Round(Math.Max(min,Math.Min(max,n)),1,MidpointRounding.AwayFromZero);
   if(n==value)return;
   if(low)SetGuard(profile,profile.Guard,ManualMode,quiet:n);
   else SetGuard(profile,profile.Guard,ManualMode,peak:n);
  }
  internal void Show(OutputProfile p){
   bool changed=profile!=p;
   profile=p;value=low?QuietDb(p):PeakDb(p);
   caption.Text=low?T("Kısık","Quiet"):T("Tepe","Peak");
   string name=low?T("Kısık ses kazancı","Quiet gain"):T("Tepe sınırı","Peak limit");
   field.ToolTip=name+" ("+SignedDb(min)+" … "+SignedDb(max)+(low?" dB)":" dBFS)");
   AutomationProperties.SetName(field,name);
   AutomationProperties.SetName(minus,name+" −0,5 dB");
   AutomationProperties.SetName(plus,name+" +0,5 dB");
   minus.IsEnabled=value>min;plus.IsEnabled=value<max;
   if(changed||!field.IsKeyboardFocused)field.Text=SignedDb(value);
  }
 }
 static void BindGuard(){
  quietInput=new GuardInput(true);peakInput=new GuardInput(false);
  Btn("openGuard").Click+=delegate{
   SoundPage(null);Btn("guardSelect").Focus();Btn("guardSelect").BringIntoView();
  };
  RoutedEventHandler toggle=(sender,e)=>{
   var p=SoundProfile;
   SetGuard(p,((CheckBox)sender).IsChecked==true,ModeIndex(p));
  };
  UI<CheckBox>("guardOn").Click+=toggle;
  UI<CheckBox>("homeGuardOn").Click+=toggle;
  var b=Btn("guardSelect");
  b.Click+=delegate{GuardPopup(b,SoundProfile).IsOpen=true;};
 }
}
