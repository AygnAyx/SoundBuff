using System;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;

partial class Ses {
 static bool micTools;
 static string OutputEffect(int effect){
  switch(effect){
   case 1:return T("Bas vurgusu","Bass boost");
   case 2:return T("Parlak","Bright");
   case 3:return T("Radyo","Radio");
   case 4:return T("Sinema","Cinema");
   case 5:return T("Çapraz besleme","Crossfeed");
   case 6:return T("Sol ↔ Sağ","Left ↔ Right");
   case 7:return T("Geniş sahne","Wide stage");
   default:return T("Kapalı","Off");
  }
 }
 static void AppendOutputEffect(StringBuilder sb,int effect){
  // Keep headroom for the positive shelf gains. Stereo matrix coefficients
  // sum to unity and run before the existing output dynamics processor.
  switch(effect){
   case 1:
    sb.AppendLine("Preamp: -5 dB");
    sb.AppendLine("Filter: ON LS Fc 140 Hz Gain 5 dB");break;
   case 2:
    sb.AppendLine("Preamp: -3 dB");
    sb.AppendLine("Filter: ON HS Fc 4200 Hz Gain 3 dB");break;
   case 3:
    sb.AppendLine("Filter: ON HP Fc 330 Hz");
    sb.AppendLine("Filter: ON LP Fc 3400 Hz");break;
   case 4:
    sb.AppendLine("Preamp: -4 dB");
    sb.AppendLine("Filter: ON LS Fc 95 Hz Gain 4 dB");
    sb.AppendLine("Filter: ON HS Fc 6500 Hz Gain 2 dB");break;
   case 5:sb.AppendLine("Copy: L=0.82*L+0.18*R R=0.82*R+0.18*L");break;
   case 6:sb.AppendLine("Copy: L=R R=L");break;
   case 7:
    sb.AppendLine("Channel: R");
    sb.AppendLine("Delay: 8 ms");
    sb.AppendLine("Channel: all");break;
  }
 }
 static void DrawOutputEffect(OutputProfile p){
  Txt("outFxLabel").Text=T("Efekt","Effect");
  var b=Btn("outFx");
  b.Content=FloatingChoiceFace(OutputEffect(p.Effect),true,null,b.Width);
  Tip("outFx",Txt("outFxLabel").Text+" · "+OutputEffect(p.Effect));
 }
 static void SaveOutputEffect(OutputProfile p,int effect){
  if(!CanEditSound||p!=SoundProfile||busy||exiting||!p.Enhance)return;
  int prior=p.Effect;
  try{
   p.Effect=effect;
   if(cfg.SharedSettings||p!=cfg.CommonProfile)ApplyProfileChanges();
   Persist();
  }catch(Exception e){p.Effect=prior;ProfileError(e);}
  DrawSound();
 }
 static string VoiceEffect(int effect){
  switch(effect){
   case 1:return T("Radyo","Radio");
   case 2:return T("Robot","Robot");
   case 3:return T("Yankı","Echo");
   case 4:return T("Tremolo","Tremolo");
   case 5:return T("Sincap","Chipmunk");
   case 6:return T("Dev","Giant");
   case 7:return T("Atari","Arcade");
   case 8:return T("Mağara","Cavern");
   default:return T("Kapalı","Off");
  }
 }
 static int[] MicBands(){
  var result=new int[frequencies.Length];
  if(cfg.MicBands!=null)for(int i=0;i<Math.Min(result.Length,cfg.MicBands.Length);i++)
   result[i]=Math.Max(-6,Math.Min(6,cfg.MicBands[i]));
  return result;
 }
 static void MicExtras(){
  Choice(T("Mikrofon efekti","Microphone effect"),VoiceEffect(cfg.MicFx),new[]{0,1,2,3,4,5,6,7,8},VoiceEffect,v=>{cfg.MicFx=v;UpdateVoice();});
  string intensity=T("Efekt şiddeti","Effect intensity");
  var mix=new Slider{Minimum=0,Maximum=100,Value=Math.Max(0,Math.Min(100,cfg.MicFxMix)),
   TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Width=145,Height=28,
   VerticalAlignment=VerticalAlignment.Center,Template=slider.Template,Foreground=BrushOf("accent"),Background=BrushOf("accent")};
  AutomationProperties.SetName(mix,intensity);
  var amount=new TextBlock{Width=48,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center,
   Foreground=BrushOf("accent"),Text=PercentText((int)mix.Value)};
  var line=new StackPanel{Orientation=Orientation.Horizontal};
  line.Children.Add(mix);line.Children.Add(amount);
  Row(intensity,new ContentControl{Content=line,IsEnabled=cfg.MicFx!=0,Opacity=cfg.MicFx==0?.45:1});
  mix.ValueChanged+=delegate{
   cfg.MicFxMix=(int)Math.Round(mix.Value);amount.Text=PercentText(cfg.MicFxMix);
   UpdateVoice();mixDirty=true;mixSave.Stop();mixSave.Start();
  };
  MicOption(T("Ekolayzer (dB)","Equalizer (dB)"),cfg.MicEq,v=>cfg.MicEq=v);
  var list=UI<StackPanel>("rows");
  var header=(Grid)list.Children[2];
  var reset=new Button{Content=T("Sıfırla","Reset"),FontSize=12,Height=27,Padding=new Thickness(9,0,9,0),
   Margin=new Thickness(0,0,56,0),Foreground=BrushOf("accent"),HorizontalAlignment=HorizontalAlignment.Right};
  reset.Click+=delegate{Change(delegate{cfg.MicBands=null;UpdateVoice();});};
  header.Children.Add(reset);
  var bands=new UniformGrid{Rows=1,Margin=new Thickness(-5,2,-5,9),IsEnabled=cfg.MicEq,Opacity=cfg.MicEq?1:.45};
  list.Children.Add(bands);
  var values=MicBands();
  reset.IsEnabled=values.Any(v=>v!=0);
  for(int j=0;j<values.Length;j++){
   int i=j;
   var column=new StackPanel();
   var label=new TextBlock{TextAlignment=TextAlignment.Center,FontSize=12,Height=19,FontWeight=FontWeights.SemiBold};
   var bar=new Slider{Minimum=-6,Maximum=6,Value=values[i],SmallChange=1,LargeChange=2,TickFrequency=1,
    Orientation=Orientation.Vertical,IsMoveToPointEnabled=true,IsSnapToTickEnabled=true,Height=76,
    Template=(ControlTemplate)w.FindResource("eqSlider"),Cursor=Cursors.Hand};
   AutomationProperties.SetName(bar,frequencies[i]+" Hz");
   Action readout=delegate{
    label.Text=SignedDb(bar.Value);label.Foreground=BrushOf(bar.Value==0?"sub":"accent");
    bar.ToolTip=frequencies[i]+" Hz · "+label.Text+" dB";
   };
   readout();
   bar.ValueChanged+=delegate{
    readout();
    var db=MicBands();db[i]=(int)Math.Round(bar.Value);
    cfg.MicBands=db;reset.IsEnabled=db.Any(v=>v!=0);
    UpdateVoice();mixDirty=true;mixSave.Stop();mixSave.Start();
   };
   column.Children.Add(label);column.Children.Add(bar);
   column.Children.Add(new TextBlock{Text=new[]{"63","160","400","1k","2.5k","6.3k","16k"}[i],
    FontSize=11.5,Height=18,Foreground=BrushOf("sub"),TextAlignment=TextAlignment.Center});
   bands.Children.Add(column);
  }
  Toggle(T("Mikrofon açma / kapama sesi","Mic on / off sound"),cfg.MicChime,v=>cfg.MicChime=v);
  Toggle(T("Bilgisayar kilitlenince sessize al","Mute mic when Windows locks"),cfg.MicLock,v=>cfg.MicLock=v);
  Txt("info").Text=T("Efektler ve ekolayzer testte, kayıtta ve sanal girişlerde çalışır. Kilidi açtığında mikrofon sessiz kalır.",
    "Effects and EQ apply to tests, recordings and virtual inputs. Unlocking keeps the microphone muted.");
 }
}
