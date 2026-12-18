using System;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

partial class Ses {
 static readonly int[] frequencies={63,160,400,1000,2500,6300,16000};
 static readonly Slider[] eqBars=new Slider[frequencies.Length];
 static readonly TextBlock[] eqNumbers=new TextBlock[frequencies.Length];
 static OutputProfile soundOverride,dragProfile;
 static Slider movingBand;
 static bool paintingBands;
 static OutputProfile SoundProfile{get{return soundOverride??Effective(ActiveProfile);}}
 static bool CanEditSound{get{return soundOverride!=null||cfg.SharedSettings||!String.IsNullOrEmpty(ActiveKey);}}
 static void SoundPage(OutputProfile profile){
  section=Section.Sound;
  soundOverride=profile==Effective(ActiveProfile)?null:profile;
  Page(true);
 }
 static string SoundTarget(){
  if(cfg.SharedSettings)return T("Tüm aygıtlar","All devices");
  if(soundOverride==cfg.CommonProfile)return DefaultName;
  var ep=soundOverride==null?Selected:outputs.Find(x=>x.Id==soundOverride.Id);
  if(ep!=null)return CompactDeviceName(ep);
  if(soundOverride==null)return T("Etkin aygıt","Current output");
  return String.IsNullOrWhiteSpace(soundOverride.Name)?T("Ses aygıtı","Audio device"):soundOverride.Name;
 }
 static string SoundStatus(){
  if(!CanEditSound)return T("Çıkış bulunamadı","No output");
  if(soundOverride==cfg.CommonProfile)return T("Varsayılan · Uygulanmıyor","Default · Not applied");
  if(cfg.Paused)return SoundTarget()+" · "+PausedText();
  if(soundOverride!=null)return SoundTarget()+T(" · Kayıtlı profil"," · Saved profile");
  if(!testing&&(!linked||!managed||!ready))return T("APO bağlı değil · Ayarlar kaydedilir","Saved only · APO not connected");
  return SoundTarget();
 }
 static string PresetName(int i){
  switch(i){
   case 1:return T("Konuşma","Speech");
   case 2:return T("Bas azalt","Less bass");
   case 3:return T("Yumuşak","Soft");
   default:return T("Düz","Flat");
  }
 }
 static int[] BandsOf(OutputProfile p){
  var result=new int[frequencies.Length];
  if(p.Bands!=null)for(int i=0;i<Math.Min(result.Length,p.Bands.Length);i++)
   result[i]=Math.Max(-6,Math.Min(6,p.Bands[i]));
  return result;
 }
 static void AppendEqualizer(StringBuilder sb,OutputProfile p){
  if(p.Bands==null)return;
  var db=BandsOf(p);
  if(db.All(v=>v==0))return;
  // Preserve headroom without changing the user's general volume or the dynamics boost.
  int trim=Math.Max(0,db.Max());
  if(trim>0)sb.AppendLine("Preamp: -"+trim+" dB");
  sb.AppendLine("GraphicEQ: "+String.Join("; ",frequencies.Select((hz,i)=>hz.ToString(inv)+" "+db[i].ToString(inv))));
 }
 static void SaveTone(OutputProfile p,bool on,int preset,int[] values){
  if(!CanEditSound||p!=SoundProfile||busy||exiting){DrawSound();return;}
  var previous=p.Bands;bool enabled=p.Enhance;int prior=p.Eq;
  try{
   p.Bands=values;p.Enhance=on;p.Eq=preset;
   if(cfg.SharedSettings||p!=cfg.CommonProfile)ApplyProfileChanges();
   Persist();
  }catch(Exception e){p.Bands=previous;p.Enhance=enabled;p.Eq=prior;ProfileError(e);}
  DrawSound();
 }
 static void WriteBand(int i,OutputProfile owner){
  var levels=BandsOf(owner);
  int value=(int)Math.Round(eqBars[i].Value);
  if(value==levels[i])return;
  levels[i]=value;
  SaveTone(owner,true,owner.Eq,levels);
 }
 static void EndBandDrag(int i){
  if(movingBand!=eqBars[i])return;
  var owner=dragProfile;movingBand=null;dragProfile=null;
  if(soundTab&&owner==SoundProfile)WriteBand(i,owner);
  DrawSound();
 }
 static void ShowBand(int i){
  var slider=eqBars[i];
  eqNumbers[i].Text=SignedDb(slider.Value);
  eqNumbers[i].Foreground=BrushOf(slider.Value==0?"sub":"accent");
  slider.ToolTip=frequencies[i]+" Hz  ·  "+eqNumbers[i].Text+" dB";
 }
 static void DrawSound(){
  var p=SoundProfile;
  Txt("eqTitle").Text=T("Ses iyileştirme","Sound enhancement");
  Txt("eqTarget").Text=SoundStatus();
  Txt("eqTarget").ToolTip=SoundTarget();
  Txt("presetLabel").Text=T("Profil","Profile");
  DrawOutputEffect(p);
  Txt("eqLabel").Text=T("Ekolayzer","Equalizer")+"  (dB)";
  Txt("eqLabel").ToolTip=T("Profilin üzerine uygulanır. En yüksek artış kadar ön kazanç düşürülür.",
   "Applied on top of the preset. Preamp is reduced by the largest boost.");
  var sw=UI<CheckBox>("enhanceOn");
  var details=UI<StackPanel>("eqDetails");
  details.IsEnabled=p.Enhance&&CanEditSound;
  // Buttons already dim themselves when disabled.
  Txt("outFxLabel").Opacity=Txt("presetLabel").Opacity=Txt("eqLabel").Opacity=UI<UniformGrid>("bands").Opacity=details.IsEnabled?1:.55;
  sw.IsChecked=p.Enhance;sw.IsEnabled=CanEditSound;
  AutomationProperties.SetName(sw,Txt("eqTitle").Text);
  var select=Btn("presetSelect");
  select.Content=FloatingChoiceFace(PresetName(p.Eq),true,null,select.Width);
  AutomationProperties.SetName(select,Txt("presetLabel").Text+" · "+PresetName(p.Eq));
  var db=BandsOf(p);
  Btn("resetBands").Content=T("Sıfırla","Reset");
  Btn("resetBands").IsEnabled=CanEditSound&&db.Any(v=>v!=0);
  bool other=soundOverride!=null&&p!=Effective(ActiveProfile);
  UI<Border>("balancePanel").Visibility=soundTab&&!other?Visibility.Visible:Visibility.Collapsed;
  if(other){
   Txt("soundInfo").Text=T("Bu profili düzenlemek ses çıkışını değiştirmez. Etkin aygıta ve kanal dengesine dönmek için Ses sekmesine tıkla.",
    "Editing this profile keeps your output unchanged. Click Sound to return to the current output and channel balance.");
  }
  Txt("soundInfo").Visibility=other?Visibility.Visible:Visibility.Collapsed;
  paintingBands=true;
  try{
   for(int i=0;i<db.Length;i++){
    if(eqBars[i]!=movingBand)eqBars[i].Value=db[i];
    ShowBand(i);
   }
  }finally{paintingBands=false;}
 }
 static void BindSound(){
  Btn("outFx").Click+=delegate{
   var owner=SoundProfile;
   ChoicePopup(Btn("outFx"),OutputEffect(owner.Effect),new[]{0,1,2,3,4,5,6,7},OutputEffect,
    v=>SaveOutputEffect(owner,v),false,false).IsOpen=true;
  };
  var sw=UI<CheckBox>("enhanceOn");
  sw.Click+=delegate{
   var p=SoundProfile;
   bool on=sw.IsChecked==true;
   int preset=on&&p.Eq==0&&p.Effect==0&&BandsOf(p).All(x=>x==0)?1:p.Eq;
   SaveTone(p,on,preset,p.Bands);
  };
  Btn("resetBands").Click+=delegate{var p=SoundProfile;SaveTone(p,p.Enhance,p.Eq,null);};
  var select=Btn("presetSelect");
  select.Click+=delegate{
   var p=SoundProfile;
   var pop=ChoicePopup(select,PresetName(p.Eq),new[]{0,1,2,3},PresetName,
    v=>SaveTone(p,v!=0||p.Effect!=0||BandsOf(p).Any(x=>x!=0),v,p.Bands),false,false);
   pop.IsOpen=true;
  };
  for(int index=0;index<frequencies.Length;index++){
   int i=index;
   var box=new StackPanel();
   eqNumbers[i]=new TextBlock{TextAlignment=TextAlignment.Center,Height=16,FontSize=11.5,FontWeight=FontWeights.SemiBold};
   var bar=eqBars[i]=new Slider{Minimum=-6,Maximum=6,SmallChange=1,LargeChange=2,TickFrequency=1,
    Orientation=Orientation.Vertical,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,Height=50,
    Template=(ControlTemplate)w.FindResource("eqSlider"),Cursor=Cursors.Hand};
   AutomationProperties.SetName(bar,frequencies[i]+" Hz");
   bar.PreviewMouseLeftButtonDown+=delegate{movingBand=bar;dragProfile=SoundProfile;};
   bar.AddHandler(UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{EndBandDrag(i);}),true);
   bar.LostMouseCapture+=delegate{EndBandDrag(i);};
   bar.MouseLeave+=delegate{if(!bar.IsMouseCaptureWithin)EndBandDrag(i);};
   bar.ValueChanged+=delegate{
    if(paintingBands)return;
    ShowBand(i);
    if(movingBand==null)WriteBand(i,SoundProfile);
   };
   var hz=new TextBlock{Text=new[]{"63","160","400","1k","2.5k","6.3k","16k"}[i],
    TextAlignment=TextAlignment.Center,FontSize=11.5,Height=16};
   hz.SetResourceReference(TextBlock.ForegroundProperty,"sub");
   box.Children.Add(eqNumbers[i]);box.Children.Add(bar);box.Children.Add(hz);
   UI<UniformGrid>("bands").Children.Add(box);
  }
 }
}
