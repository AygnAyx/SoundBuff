using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Ses {
 static readonly string[] sides={"left","right"};
 static bool paintingBalance,simMono;
 static float[] simChannels={35,60};
 static string balanceId;
 static string BalanceKey { get { return testing?testId:deviceId; } }
 static Slider Channel(int i){return UI<Slider>(sides[i]+"Channel");}
 static void BalanceLabels(){
  Txt("balanceTitle").Text=T("Ses dengesi","Audio balance");
  Btn("resetBalance").Content=T("Sıfırla","Reset");
  Tip("resetBalance",T("Dengeyi sıfırla · İki kanalı da yüksek olan seviyeye eşitle","Reset balance · Match both channels to the higher level"));
  var mono=Btn("monoTab");
  AutomationProperties.SetName(mono,T("Mono ses","Mono audio"));
  mono.ToolTip=T("Windows'ta tüm çıkışlar için sol ve sağ sesi birleştirir. Kanal seviyeleri ayrı kalır.",
   "Mix left and right audio for all Windows outputs. Each channel keeps its own level.");
  for(int i=0;i<2;i++){
   string name=i==0?T("Sol kanal","Left"):T("Sağ kanal","Right");
   Txt(sides[i]+"Label").Text=name;
   AutomationProperties.SetName(Channel(i),name);
  }
 }
 static void PaintChannels(float[] values){
  var output=Selected;
  string label=output==null?AudioCheck.Name:DisplayName(output);
  if(output!=null&&!String.IsNullOrEmpty(output.Driver)&&(output.Name=="Hoparlör"||output.Name=="Speakers"))label=output.Driver;
  if(values==null)label=String.IsNullOrEmpty(BalanceKey)?T("Çıkış bulunamadı","No output"):T("Kanal ayarı desteklenmiyor","Channel control unavailable");
  Txt("balanceDevice").Text=label;Txt("balanceDevice").ToolTip=label;
  Btn("resetBalance").IsEnabled=values!=null&&Math.Abs(values[0]-values[1])>=.5;
  paintingBalance=true;
  try{
   for(int i=0;i<2;i++){
    var bar=Channel(i);
    bar.IsEnabled=values!=null;bar.Opacity=values==null?.4:1;
    double v=values==null?0:values[i];
    if(!bar.IsMouseCaptureWithin||values==null)bar.Value=v;
    var pct=v.ToString("0.#",cfg.English?inv:CultureInfo.GetCultureInfo("tr-TR"));
    Txt(sides[i]+"Percent").Text=values==null?"—":cfg.English?pct+"%":"%"+pct;
   }
  }finally{paintingBalance=false;}
 }
 static void ReadBalance(){
  var mono=Btn("monoTab");var stereo=Btn("stereoTab");
  try{
   bool on=testing?simMono:MonoAudio.Read();
   Pick(mono,on);Pick(stereo,!on);mono.IsEnabled=stereo.IsEnabled=true;
  }catch{mono.IsEnabled=stereo.IsEnabled=false;}
  // Keep an in-progress drag bound to its original endpoint until release.
  if(Channel(0).IsMouseCaptureWithin||Channel(1).IsMouseCaptureWithin)return;
  balanceId=BalanceKey;
  float[] levels=null;
  if(!String.IsNullOrEmpty(balanceId)){
   try{levels=testing?simChannels:Master.Channels(balanceId);}catch{}
  }
  PaintChannels(levels);
 }
 static void ChangeChannel(int i){
  var bar=Channel(i);
  if(paintingBalance||exiting||!bar.IsEnabled||busy)return;
  if(balanceId!=BalanceKey||String.IsNullOrEmpty(balanceId)){ReadBalance();return;}
  int value=(int)Math.Round(bar.Value);
  try{
   if(testing){simChannels[i]=value;PaintChannels(simChannels);}
   else PaintChannels(Master.Channels(balanceId,i,value));
  }catch{
   PaintChannels(null);
   Txt("balanceDevice").Text=T("Kanal ayarlanamadı","Could not set channel level");
  }
 }
 static void BindBalance(){
  for(int i=0;i<2;i++){
   int index=i;
   VolumeHint.Bind(Channel(i));
   Channel(i).ValueChanged+=delegate{ChangeChannel(index);};
   Channel(i).LostMouseCapture+=delegate{if(!paintingBalance&&!testing){Refresh(false);ReadBalance();}};
  }
  Btn("resetBalance").Click+=delegate{
   if(balanceId!=BalanceKey||busy)return;
   double l=Channel(0).Value,r=Channel(1).Value;
   Channel(l<r?0:1).Value=Math.Max(l,r);ReadBalance();
  };
  Btn("monoTab").Click+=delegate{SetMonoMode(true);};
  Btn("stereoTab").Click+=delegate{SetMonoMode(false);};
 }
 static void SetMonoMode(bool target){
   if(testing){simMono=target;ReadBalance();return;}
   try{
    if(MonoAudio.Access(target)!=target)throw new InvalidOperationException();
   }catch{
    ReadBalance();
    if(MessageBox.Show(w,T("Mono ses doğrudan değiştirilemedi. Windows ses ayarları açılsın mı?",
     "Unable to change mono audio directly. Open Windows sound settings?"),"SoundBuff",
     MessageBoxButton.YesNo,MessageBoxImage.Information)==MessageBoxResult.Yes){
     try{Process.Start("ms-settings:sound");}catch(Exception e){MessageBox.Show(w,e.Message,"SoundBuff");}
    }
   }
  ReadBalance();
 }
}
