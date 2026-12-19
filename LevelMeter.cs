using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioMeterInformation {
 void GetPeakValue(out float peak);
}

partial class Ses {
 static LevelMeter meter;
 static void BindMeter(){
  meter=new LevelMeter();
  UI<Grid>("homeBarHost").Children.Add(meter.bar);
  UI<Grid>("meterHost").Children.Add(meter);
  meter.IsVisibleChanged+=delegate{meter.Sync();};
  w.StateChanged+=delegate{meter.Sync();};
  w.Closed+=delegate{meter.Stop();};
 }

 // The endpoint supplies peak levels only. No audio buffers are read.
 sealed class LevelMeter:FrameworkElement {
  const int Steps=10,ExtraSteps=4,SampleMs=32,FadeMs=500;
  const double JitterSteps=.30;
  // One live endpoint peak. The side columns only shape the graphic.
  static readonly double[] shape={.34,.64,.50,.84,1,1,.84,.50,.64,.34};
  static readonly int Columns=shape.Length;
  readonly int[] heights=new int[Columns];
  readonly int[] previousHeights=new int[Columns];
  readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
  long frameMs,fadeUntil;
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
  IAudioMeterInformation reader;
  string endpoint;
  double boost,level;
  double ScaleHeight{get{return Steps+boost*ExtraSteps;}}
  internal int PeakHeight{get{return heights[Columns/2];}}
  readonly bool input;
  internal readonly PeakBar bar;
  internal LevelMeter(bool microphone=false){
   input=microphone;
   if(!input)bar=new PeakBar();
   timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
   timer.Tick+=delegate{ReadPeak();};
  }
  internal void SetLevel(int raw){
   double next=Math.Max(0,DisplayVolume(raw)-100)/400.0;
   if(next==boost)return;
   boost=next;
   UpdateHeights();
   InvalidateVisual();
  }
  internal void Sync(){
   Opacity=Math.Max(20,Math.Min(100,cfg.MeterOpacity))/100.0;
   if(bar!=null)bar.Configure(cfg.HomeBar);
   if(testing)return;
   string path=input?(PanelInputSilent?null:PanelInput.Path):(Master.Muted||master<=0?null:deviceId);
   if((!cfg.HomeMeter&&(input||!cfg.HomeBar))||!IsVisible||exiting||w.WindowState==WindowState.Minimized||
      cfg.Paused||String.IsNullOrEmpty(path)){Stop();return;}
   if(endpoint!=path){
    Stop();endpoint=path;
   }
   if(!timer.IsEnabled)timer.Start();
   InvalidateVisual();
  }
  internal static IAudioMeterInformation Connect(string id){
   Devices list=null;Device device=null;
   try{
    list=(Devices)new Enumerator();
    list.GetDevice(id,out device);
    Guid iid=typeof(IAudioMeterInformation).GUID;
    object obj;device.Activate(ref iid,23,IntPtr.Zero,out obj);
    return (IAudioMeterInformation)obj;
   }finally{
    if(device!=null)Marshal.ReleaseComObject(device);
    if(list!=null)Marshal.ReleaseComObject(list);
   }
  }
  void ReadPeak(){
   try{
    if(reader==null){
     reader=Connect(endpoint);
     timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
    }
    float value;reader.GetPeakValue(out value);
    Sample(value);
   }catch(COMException){
    Retry();
   }catch(InvalidCastException){
    Retry();
   }
  }
  void Retry(){
   Reset();
   timer.Interval=TimeSpan.FromSeconds(2);
  }
  internal void Sample(float value){Sample(value,clock.ElapsedMilliseconds);}
  internal void Sample(float value,long nowMs){
   if(bar!=null&&cfg.HomeBar)bar.SetPeak(value);
   if(!cfg.HomeMeter)return;
   // Map only the latest reading (-48..0 dBFS) to the display.
   double next=value>0?Math.Max(0,1+20*Math.Log10(Math.Min(1,value))/48):0;
   frameMs=nowMs;
   bool fading=fadeUntil!=0;
   if(nowMs>=fadeUntil)fadeUntil=0;
   // Compare with the last accepted value so a gradual rise still registers.
   // Silence and full-scale peaks always register on the first reading.
   if(next>0&&next<1&&Math.Abs(next-level)*ScaleHeight<JitterSteps)next=level;
   if(next==level&&!fading)return;
   level=next;
   if(UpdateHeights()||fading)InvalidateVisual();
  }
  bool UpdateHeights(){
   double peak=level*ScaleHeight;
   bool changed=false;
   for(int col=0;col<Columns;col++){
    int h=(int)Math.Round(peak*shape[col]);
    if(h==heights[col])continue;
    // Snapshot the entire previous display once, including unchanged columns.
    if(!changed){
     Array.Copy(heights,previousHeights,Columns);
     fadeUntil=h<heights[col]?frameMs+FadeMs:0;
     changed=true;
    }
    heights[col]=h;
   }
   return changed;
  }
  void Reset(){
   if(reader!=null){Marshal.ReleaseComObject(reader);reader=null;}
   if(bar!=null)bar.SetPeak(0,true);
   level=0;
   fadeUntil=0;
   Array.Clear(previousHeights,0,Columns);
   Array.Clear(heights,0,Columns);InvalidateVisual();
  }
  internal void Stop(){
   timer.Stop();endpoint=null;Reset();
   timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
  }
  // Color belongs to the row. Peaks can extend above row 10 without moving
  // any of the normal rows or recoloring the blocks below them.
  static SolidColorBrush[] RowColors(params string[] colors){
   return Array.ConvertAll(colors,s=>{
    var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));
    brush.Freeze();return brush;
   });
  }
  static readonly SolidColorBrush[] dark=RowColors(
   "#438AFF","#22D2E0","#1EDFA5",
   "#65EA5A","#A7EA45","#FFE33C",
   "#FFC537","#FFA02F","#FF4937","#FF2034");
  static readonly SolidColorBrush[] light=RowColors(
   "#1255D6","#009DAE","#009979",
   "#4DA815","#8DAA00","#EAB600",
   "#EE9200","#F27400","#F1450E","#E50020");
  double rowTop,blockHeight;
  void DrawBlocks(DrawingContext dc,double x,double width,double step,int start,int end,Brush empty,double opacity){
   if(start>=end)return;
   var palette=cfg.Light?light:dark;
   if(empty==null&&!cfg.MeterGradient)empty=BrushOf("accent");
   dc.PushOpacity(opacity);
   for(int j=start;j<end;j++){
    Brush brush=empty??palette[Math.Min(j,Steps-1)];
    double y=rowTop+(Steps+ExtraSteps-1-j)*step;
    dc.DrawRoundedRectangle(brush,null,new Rect(x,y,width,blockHeight),2,2);
   }
   dc.Pop();
  }
  void DrawSignal(DrawingContext dc,double x,double width,double step,int start,int end,double opacity,double fade){
   int normalEnd=cfg.MeterGradient?Math.Min(end,Steps-1):end;
   DrawBlocks(dc,x,width,step,start,normalEnd,null,opacity*fade);
   for(int j=Math.Max(start,normalEnd);j<end;j++){
    double strength=.42+.48*(j-Steps+1)/ExtraSteps;
    DrawBlocks(dc,x,width,step,j,j+1,null,strength*fade);
   }
  }
  protected override void OnRender(DrawingContext dc){
   const int rows=Steps+ExtraSteps;
   if(!cfg.HomeMeter||cfg.Paused||ActualWidth<Columns*5||ActualHeight<rows*3)return;
   double width=(ActualWidth+4)/Columns;
   // Center equal pixel-height rows with clearance at both clipping edges.
   var dpi=VisualTreeHelper.GetDpi(this);
   double scale=dpi.DpiScaleY, pixels=Math.Floor(ActualHeight*scale);
   double pitch=Math.Floor(pixels/rows);
   double gap=Math.Max(2,Math.Round(Math.Min(2*scale,pitch*.4)));
   double step=pitch/scale;
   blockHeight=(pitch-gap)/scale;
   rowTop=Math.Floor((pixels-rows*pitch+gap)/2)/scale;
   var empty=cfg.Light?Brushes.SlateGray:Brushes.LightSlateGray;
   for(int col=0;col<Columns;col++){
    int h=heights[col];
    double side=Math.Abs(col-(Columns-1)*.5)/((Columns-1)*.5);
    double x=Math.Round(col*width),blockWidth=Math.Round((col+1)*width)-x-4;
    // Lower contrast under the percentage and the Windows / gain readout.
    double opacity=(cfg.Light?.19:.23)+.16*side;
    DrawSignal(dc,x,blockWidth,step,0,h,opacity,1);
    // The extra rows stay completely transparent when unused.
    DrawBlocks(dc,x,blockWidth,step,h,Steps,empty,.08+.08*side);
    int previous=previousHeights[col];
    if(fadeUntil>frameMs&&previous>h){
     double remaining=(fadeUntil-frameMs)/(double)FadeMs;
     // Ease only the old color. The current blocks never wait for the fade.
     double fade=remaining*remaining*(3-2*remaining);
     DrawSignal(dc,x,blockWidth,step,h,previous,opacity,.70*fade);
    }
   }
  }
 }
}
