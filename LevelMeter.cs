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
  UI<Grid>("meterHost").Children.Add(meter);
  meter.IsVisibleChanged+=delegate{meter.Sync();};
  w.StateChanged+=delegate{meter.Sync();};
  w.Closed+=delegate{meter.Stop();};
 }

 // The endpoint exposes a single peak across channels. Each column is a
 // short time slice, with the newest on the right. No audio buffers are read.
 sealed class LevelMeter:FrameworkElement {
  const int Columns=15,Steps=12;
  readonly int[] heights=new int[Columns];
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
  IAudioMeterInformation reader;
  string endpoint;
  int samples;
  float peak;
  double boost;
  bool visibleSignal;
  internal bool Signal{get{return visibleSignal;}}
  readonly bool input;
  internal LevelMeter(bool microphone=false){
   input=microphone;
   timer.Interval=TimeSpan.FromMilliseconds(32);
   timer.Tick+=delegate{ReadPeak();};
  }
  internal void SetLevel(int raw){
   // Only the tint follows the displayed gain. Heights always follow live peaks.
   double next=Math.Max(0,DisplayVolume(raw)-100)/400.0;
   if(next==boost)return;
   boost=next;
   InvalidateVisual();
  }
  internal void Sync(){
   Opacity=Math.Max(20,Math.Min(100,cfg.MeterOpacity))/100.0;
   if(testing)return;
   string path=input?(micState==null||micState.Muted||micState.Level<=0?null:micState.Path):(Master.Muted||master<=0?null:deviceId);
   if(!cfg.HomeMeter||!IsVisible||exiting||w.WindowState==WindowState.Minimized||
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
     timer.Interval=TimeSpan.FromMilliseconds(32);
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
  internal void Sample(float value){
   if(value>peak)peak=Math.Min(1,value);
   if(++samples<3)return;
   // Map -48..0 dBFS onto the available steps, suppressing near silence.
   int level=peak<=0?0:Math.Max(0,(int)Math.Ceiling(Steps*(1+20*Math.Log10(peak)/48)));
   peak=0;samples=0;
   if(level==0&&!visibleSignal)return;
   Array.Copy(heights,1,heights,0,Columns-1);
   heights[Columns-1]=level;
   visibleSignal=Array.Exists(heights,n=>n!=0);
   InvalidateVisual();
  }
  void Reset(){
   if(reader!=null){Marshal.ReleaseComObject(reader);reader=null;}
   peak=0;samples=0;visibleSignal=false;
   Array.Clear(heights,0,Columns);InvalidateVisual();
  }
  internal void Stop(){
   timer.Stop();endpoint=null;Reset();
   timer.Interval=TimeSpan.FromMilliseconds(32);
  }
  static SolidColorBrush[] Palette(params string[] colors){
   return Array.ConvertAll(colors,s=>{
    var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));b.Freeze();return b;
   });
  }
  static readonly SolidColorBrush[] dark=Palette("#68E7CB","#80EAA3","#E0DE71","#FFBA59","#FF736A");
  static readonly SolidColorBrush[] light=Palette("#008A7D","#15A567","#AC9B11","#E78419","#E23F44");
  void DrawBlocks(DrawingContext dc,double x,double width,double step,int start,int end,Brush brush,double opacity){
   if(start>=end)return;
   dc.PushOpacity(opacity);
   for(int j=start;j<end;j++){
    double y=ActualHeight-(j+1)*step;
    dc.DrawRoundedRectangle(brush,null,new Rect(x,y,width,step-2.5),2,2);
   }
   dc.Pop();
  }
  protected override void OnRender(DrawingContext dc){
   if(!cfg.HomeMeter||cfg.Paused||ActualWidth<Columns*5||ActualHeight<Steps*4)return;
   double width=(ActualWidth+4)/Columns,step=ActualHeight/Steps;
   var colors=cfg.Light?light:dark;
   var empty=cfg.Light?Brushes.SlateGray:Brushes.LightSlateGray;
   for(int col=0;col<Columns;col++){
    int h=heights[col];
    var brush=colors[!cfg.MeterGradient||h<=4?0:h<=6?1:h<=8?2:h<=10?3:4];
    double side=Math.Abs(col-(Columns-1)*.5)/((Columns-1)*.5);
    double x=Math.Round(col*width),blockWidth=Math.Round((col+1)*width)-x-4;
    // Lower contrast under the percentage and the Windows / gain readout.
    double intensity=(cfg.Light?.10:.12)+.13*side+boost*(.08+.16*side);
    DrawBlocks(dc,x,blockWidth,step,0,h,brush,intensity);
    DrawBlocks(dc,x,blockWidth,step,h,Steps,empty,.08+.08*side);
   }
  }
 }
}
