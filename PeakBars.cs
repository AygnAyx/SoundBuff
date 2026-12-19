using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Ses {
 static void MeterOptions(){
  Toggle(T("Genel ve mikrofon arka planı","Volume and mic backgrounds"),cfg.HomeMeter,v=>cfg.HomeMeter=v);
  Toggle(T("Genel ses çubuğu","Main volume meter"),cfg.HomeBar,v=>cfg.HomeBar=v);
  Toggle(T("Uygulama çubukları","Application meters"),cfg.AppMeters,v=>cfg.AppMeters=v);
  Toggle(T("Yüzen karıştırıcı","Floating mixer"),cfg.FloatMeters,v=>cfg.FloatMeters=v);
  rowGroup="controls";Txt("controlTitle").Text=T("Gösterge görünümü","Meter appearance");
  Toggle(T("Seviyeye göre renklendir","Color by level"),cfg.MeterGradient,v=>cfg.MeterGradient=v);
  Choice(T("Belirginlik","Opacity"),PercentText(cfg.MeterOpacity),new[]{25,50,75,100},PercentText,v=>cfg.MeterOpacity=v);
  Func<int,string> thickness=v=>v==1?T("İnce","Thin"):v==3?T("Kalın","Thick"):T("Normal","Normal");
  Choice(T("Çubuk kalınlığı","Bar thickness"),thickness(cfg.MeterThickness),new[]{1,2,3},thickness,v=>cfg.MeterThickness=v);
  Func<int,string> rate=v=>v==0?T("Yavaş","Slow"):v==2?T("Hızlı","Fast"):T("Normal","Normal");
  Choice(T("Çubuk düşüş hızı","Bar decay"),rate(cfg.MeterSpeed),new[]{0,1,2},rate,v=>cfg.MeterSpeed=v);
  var preview=new PeakBar{Width=204,VerticalAlignment=VerticalAlignment.Center};
  preview.Configure(true);preview.SetPeak(.43f);
  Row(T("Önizleme","Preview"),new ContentControl{Content=preview,IsHitTestVisible=false});
  Txt("info").Text=T("İnce çubuklar anlık sesi, yüzdeler seçtiğin seviyeyi gösterir.",
   "The thin bars show the current signal. The percentage is your volume setting.");
 }
 internal sealed class PeakBar:FrameworkElement {
  internal double Value{get;private set;}
  Brush ramp;
  double width;
  bool light;
  internal PeakBar(){IsHitTestVisible=false;VerticalAlignment=VerticalAlignment.Top;}
  internal void Configure(bool enabled){
   Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
   Opacity=Math.Max(20,Math.Min(100,cfg.MeterOpacity))/100.0;
   Height=Math.Max(1,Math.Min(3,cfg.MeterThickness));
   if(!enabled)SetPeak(0,true);
  }
  internal void SetPeak(float peak,bool reset=false){
   // Logarithmic -54..0 dBFS display, immediate attack with a controlled fall.
   double target=peak>0?Math.Max(0,Math.Min(1,1+20*Math.Log10(peak)/54)):0;
   double next=reset?0:Math.Max(target,Value-(cfg.MeterSpeed==0?.035:cfg.MeterSpeed==2?.14:.07));
   if(next==Value)return;
   Value=next;InvalidateVisual();
  }
  protected override void OnRender(DrawingContext dc){
   if(ActualWidth<=0||ActualHeight<=0)return;
   dc.PushOpacity(.48);
   dc.DrawRoundedRectangle(BrushOf("line"),null,new Rect(RenderSize),1.5,1.5);
   dc.Pop();
   if(Value==0)return;
   if(ramp==null||width!=ActualWidth||light!=cfg.Light){
    width=ActualWidth;light=cfg.Light;
    var g=new LinearGradientBrush{MappingMode=BrushMappingMode.Absolute,StartPoint=new Point(),EndPoint=new Point(width,0)};
    g.GradientStops.Add(new GradientStop(((SolidColorBrush)BrushOf("accent")).Color,0));
    g.GradientStops.Add(new GradientStop(((SolidColorBrush)BrushOf("accent")).Color,.52));
    g.GradientStops.Add(new GradientStop(ReadingColor(250),.74));
    g.GradientStops.Add(new GradientStop(ReadingColor(1000),.98));
    g.Freeze();ramp=g;
   }
   dc.DrawRoundedRectangle(cfg.MeterGradient?ramp:BrushOf("accent"),null,new Rect(0,0,ActualWidth*Value,ActualHeight),1.5,1.5);
  }
 }
 internal sealed partial class AppRow {
  internal readonly PeakBar signal=new PeakBar();
  void LayoutSignal(bool live=true){
   bool enabled=live&&(compact?cfg.FloatMeters:cfg.AppMeters);
   signal.Configure(enabled);
   signal.Margin=new Thickness(bar.Margin.Left+6,bar.Margin.Top+bar.Height/2+8,bar.Margin.Right+6,0);
   if(!compact)foreach(var tick in ticks)tick.Margin=new Thickness(tick.Margin.Left,enabled?47:44,tick.Margin.Right,0);
  }
 }

 static readonly DispatcherTimer peakTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(33)};
 static readonly Dictionary<string,float> peaks=new Dictionary<string,float>();
 static void StartPeakBars(){
  foreach(var b in bridges.Values)b.Metering=true;
  if(!peakTimer.IsEnabled)peakTimer.Start();
 }
 static void StopPeakBars(){
  mixer.ReleaseMeters();
  if(!peakTimer.IsEnabled)return;
  peakTimer.Stop();
  foreach(var b in bridges.Values){b.Metering=false;b.TakePeak();}
  peaks.Clear();
  PaintPeaks();
 }
 static void AddPeak(string id,string key,float value){
  string slot=RowId(id,key);
  float prior;
  if(!peaks.TryGetValue(slot,out prior)||prior<value)peaks[slot]=value;
 }
 static void ReadPeaks(){
  bool main=cfg.AppMeters&&appsTab&&w.WindowState!=WindowState.Minimized&&UI<Grid>("appVolume").IsVisible;
  bool floating=cfg.FloatMeters&&panel!=null&&panel.MixerOpen;
  if(cfg.Paused||exiting||(!main&&!floating)){StopPeakBars();return;}
  peaks.Clear();
  foreach(var s in lastSessions){
   if(s.Meter==null||s.Muted||s.Level<=0||OutputSilent(s.Output))continue;
   try{
    float value;s.Meter.GetPeakValue(out value);AddPeak(s.Output,s.Key,value);
   }catch(COMException){}catch(InvalidComObjectException){}
  }
  foreach(var b in bridges.Values){
   float value=b.TakePeak();
   if(b.Ready&&!b.Failed&&b.Gain>0&&!OutputSilent(b.TargetId))AddPeak(b.TargetId,b.App,value);
  }
  PaintPeaks();
 }
 static void PaintPeaks(){
  float max=0;
  foreach(float n in peaks.Values)max=Math.Max(n,max);
  generalRow.signal.SetPeak(max,peaks.Count==0);
  PaintPeaks(appRows);
  if(panel!=null&&panel.MixerOpen)PaintPeaks(panel.compactRows);
 }
 static void PaintPeaks(Dictionary<string,AppRow> rows){
  foreach(var row in rows){
   float n;
   bool active=peaks.TryGetValue(row.Key,out n)&&row.Value.signal.Visibility==Visibility.Visible;
   row.Value.signal.SetPeak(n,!active);
  }
 }
}
