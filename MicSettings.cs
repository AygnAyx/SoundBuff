using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Ses {
 static MicState PanelInput{get{return RecordingMic?take.Input:micState;}}
 static bool PanelInputSilent{get{return PanelInput==null||PanelInput.Muted||PanelInput.Level==0;}}
 static int MicLevel{get{return InputLevel(PanelInput);}}
 static int InputLevel(MicState input){
  if(input==null)return 0;
  return !cfg.Paused&&cfg.MicBoost&&input.Level==100&&cfg.BoostInput==input.Path?
   Math.Min(1000,Math.Max(100,cfg.MicExtra)):input.Level;
 }
 static VoiceOptions Effects(){return InputEffects(micState);}
 static VoiceOptions InputEffects(MicState input){
  return new VoiceOptions{
   Suppression=cfg.MicNoise?Math.Max(-40,Math.Min(-6,cfg.MicNoiseDb)):0,
   GateDb=cfg.MicGate?Math.Max(-70,Math.Min(-15,cfg.MicGateDb)):0,
   Agc=cfg.MicAuto,Compressor=cfg.MicCompressor,
   Ceiling=cfg.MicProtect?Math.Max(-12,Math.Min(-1,cfg.MicCeiling)):0,
   Bands=cfg.MicEq?MicBands():null,Effect=cfg.MicFx,EffectMix=cfg.MicFxMix,
   Reference=cfg.MicEcho&&!String.IsNullOrEmpty(ActiveKey)?ActiveKey:null,
   Boost=Math.Max(100,InputLevel(input))/100f};
 }
 static void UpdateVoice(){
  var options=Effects();
  if(RecordingMic)take.Options=InputEffects(take.Input);
  if(previewMic!=null)previewMic.Effects=options;
  foreach(var stream in feeds.Values)stream.Effects=options;
 }
 static void MicOption(string label,bool value,Action<bool> apply){
  Toggle(label,value,on=>{apply(on);UpdateVoice();});
 }
 static void MicrophoneRows(){
  Btn("micProcess").Content=T("Ses işleme","Processing");
  Btn("micExtras").Content=T("Efektler ve denetim","Effects and controls");
  Pick(Btn("micProcess"),!micTools);Pick(Btn("micExtras"),micTools);
  if(micTools){MicExtras();return;}
  MicOption(T("Gürültü engelleme","Noise suppression"),cfg.MicNoise,v=>cfg.MicNoise=v);
  Func<int,string> db=v=>v+" dB";
  Action<bool> enable=on=>{
   var last=UI<StackPanel>("rows").Children.Cast<Grid>().Last();
   last.IsEnabled=on;last.Opacity=on?1:.52;
  };
  Choice(T("Gürültü azaltma","Noise reduction"),db(cfg.MicNoiseDb),new[]{-10,-15,-20,-25,-30},db,v=>{cfg.MicNoiseDb=v;UpdateVoice();});
  enable(cfg.MicNoise);
  MicOption(T("Gürültü kapısı (Noise Gate)","Noise gate"),cfg.MicGate,v=>cfg.MicGate=v);
  Func<int,string> threshold=v=>v+" dBFS";
  Choice(T("Açılma eşiği","Open threshold"),threshold(cfg.MicGateDb),new[]{-60,-55,-50,-45,-40,-35,-30,-25},threshold,v=>{cfg.MicGateDb=v;UpdateVoice();});
  enable(cfg.MicGate);
  MicOption(T("Otomatik ses dengesi","Automatic gain control"),cfg.MicAuto,v=>cfg.MicAuto=v);
  MicOption(T("Kompresör","Compressor"),cfg.MicCompressor,v=>cfg.MicCompressor=v);
  MicOption(T("Mikrofon yükseltme","Microphone boost"),cfg.MicBoost,v=>{
   cfg.MicBoost=v;
   if(!v){cfg.MicExtra=100;cfg.BoostInput="";}
  });
  MicOption(T("Yankı engelleme","Echo cancellation"),cfg.MicEcho,v=>cfg.MicEcho=v);
  MicOption(T("Ani ses koruması","Peak protection"),cfg.MicProtect,v=>cfg.MicProtect=v);
  var protection=UI<StackPanel>("rows").Children.Cast<Grid>().Last();
  var cap=ChoiceButton(threshold(cfg.MicCeiling),new[]{-1,-3,-6,-9,-12},threshold,v=>{cfg.MicCeiling=v;UpdateVoice();});
  cap.HorizontalAlignment=HorizontalAlignment.Right;cap.Margin=new Thickness(0,0,56,0);cap.IsEnabled=cfg.MicProtect;
  cap.ToolTip=T("Tepe sınırı","Peak limit");System.Windows.Automation.AutomationProperties.SetName(cap,cap.ToolTip.ToString());
  protection.Children.Add(cap);
  Txt("info").Text=T("Efektler testte, kayıtta ve sanal mikrofon çıkışlarında çalışır. Yankı engelleme, varsayılan çıkışın sesini anlık olarak kullanır.",
   "Effects apply to tests, recordings and virtual mics. Echo cancellation uses live audio from your default output.");
 }
 static void OpenMicSettings(){micTools=false;section=Section.Mic;Page(true);}
 static void PaintMicBar(Slider bar,int level){
  bool wide=cfg.MicBoost&&!cfg.Paused;
  bar.Maximum=wide?200:100;
  bar.SmallChange=wide&&level>100?cfg.Step/9.0:1;
  if(!bar.IsMouseCaptureWithin)bar.Value=AppPosition(level);
  Txt("micMin").Text=P(0);Txt("micMid").Text=P(wide?100:50);Txt("micMax").Text=P(wide?1000:100);
  UI<Border>("micMark").Visibility=wide?Visibility.Visible:Visibility.Collapsed;
  double width=Math.Max(1,bar.ActualWidth-22);
  var fill=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(11,0),EndPoint=new Point(11+width,0)};
  fill.GradientStops.Add(new GradientStop(ReadingColor(0),0));
  fill.GradientStops.Add(new GradientStop(ReadingColor(100),wide?.5:1));
  if(wide){
   fill.GradientStops.Add(new GradientStop(ReadingColor(250),.5));
   fill.GradientStops.Add(new GradientStop(ReadingColor(500),.75));
   fill.GradientStops.Add(new GradientStop(ReadingColor(1000),1));
  }
  bar.Foreground=fill;bar.Background=new SolidColorBrush(ReadingColor(level));
  Txt("micNoiseTitle").Text=T("Gürültü engelleme","Noise suppression");
  Txt("micNoiseState").Text=(cfg.MicNoise?cfg.MicNoiseDb+" dB":T("Kapalı","Off"))+"   ›";
  var toggle=UI<CheckBox>("micNoiseOn");
  toggle.IsChecked=cfg.MicNoise;
  System.Windows.Automation.AutomationProperties.SetName(toggle,Txt("micNoiseTitle").Text);
  Tip("openNoise",T("Mikrofon ayarları","Microphone settings"));
 }
}
