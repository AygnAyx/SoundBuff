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

 // The endpoint supplies peak levels only. No audio buffers are read.
 sealed class LevelMeter:FrameworkElement {
  const int Buckets=15,Steps=12,ExtraSteps=3,WindowMs=1000,SampleMs=32;
  const double RiseMs=150,FallMs=240;
  // Each column keeps the same loudness rank, never a moving time position.
  static readonly int[] ranks={13,9,3,6,10,0,1,8,5,2,11,14};
  static readonly int Columns=ranks.Length;
  readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
  readonly double[] peaks=new double[Buckets+1];
  readonly long[] times=new long[Buckets+1];
  readonly double[] ranked=new double[Buckets+1];
  readonly double[] smoothed=new double[Columns];
  readonly int[] heights=new int[Columns];
  long lastFrame,lastSound;
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
  IAudioMeterInformation reader;
  string endpoint;
  double boost;
  bool visibleSignal;
  internal bool Signal{get{return visibleSignal;}}
  readonly bool input;
  internal LevelMeter(bool microphone=false){
   input=microphone;
   timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
   timer.Tick+=delegate{ReadPeak();};
  }
  internal void SetLevel(int raw){
   double next=Math.Max(0,DisplayVolume(raw)-100)/400.0;
   if(next==boost)return;
   boost=next;
   tones=null;
   UpdateHeights();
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
     timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
    }
    float value;reader.GetPeakValue(out value);
    Sample(value,clock.ElapsedMilliseconds);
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
  internal void Sample(float value,long nowMs){
   // Keep the strongest reading per 1/15 s, including the two partial
   // intervals at the edges of a rolling second. Use elapsed time even
   // when the dispatcher misses frames.
   long bucket=nowMs*Buckets/WindowMs;
   int slot=(int)(bucket%peaks.Length);
   double level=value>0?Math.Max(0,1+20*Math.Log10(Math.Min(1,value))/48):0;
   if(level==0&&!visibleSignal)return;
   double elapsed=visibleSignal?Math.Max(0,nowMs-lastFrame):SampleMs;
   lastFrame=nowMs;
   if(level>0)lastSound=nowMs;
   if(times[slot]*Buckets/WindowMs!=bucket||level>=peaks[slot]){
    times[slot]=nowMs;
    peaks[slot]=level;
   }
   for(int i=0;i<peaks.Length;i++){
    double age=(nowMs-times[i])/(double)WindowMs;
    ranked[i]=age>=1?0:Steps*peaks[i]*(1-age*age);
   }
   Array.Sort(ranked);
   visibleSignal=ranked[Buckets]>0;
   // Smooth the display without slowing peak sampling or extending the one-second tail.
   double rise=1-Math.Exp(-elapsed/RiseMs),fall=1-Math.Exp(-elapsed/FallMs);
   double ceiling=visibleSignal?Steps*(1-(nowMs-lastSound)/(double)WindowMs):0;
   for(int col=0;col<Columns;col++){
    double delta=ranked[Buckets-ranks[col]]-smoothed[col];
    double change=delta>0?Math.Min(delta*rise,elapsed/50):delta*fall;
    smoothed[col]=Math.Min(ceiling,smoothed[col]+change);
   }
   if(UpdateHeights())InvalidateVisual();
  }
  bool UpdateHeights(){
   // Scale the unrounded reading into 12..15 rows. Only loud peaks use the extra space.
   double scale=1+boost*ExtraSteps/Steps;
   bool changed=false;
   for(int col=0;col<Columns;col++){
    double target=smoothed[col]*scale;
    // A small dead band keeps adjacent blocks and colors from flickering.
    if(Math.Abs(target-heights[col])<.7)continue;
    heights[col]=(int)Math.Round(target);
    changed=true;
   }
   return changed;
  }
  void Reset(){
   if(reader!=null){Marshal.ReleaseComObject(reader);reader=null;}
   visibleSignal=false;
   Array.Clear(peaks,0,peaks.Length);
   Array.Clear(smoothed,0,Columns);
   Array.Clear(heights,0,Columns);InvalidateVisual();
  }
  internal void Stop(){
   timer.Stop();endpoint=null;Reset();
   timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
  }
  static Color[] Palette(params string[] colors){
   return Array.ConvertAll(colors,s=>(Color)ColorConverter.ConvertFromString(s));
  }
  static readonly Color[] dark=Palette("#68E7CB","#80EAA3","#E0DE71","#FFBA59","#FF736A");
  static readonly Color[] darkBoost=Palette("#12AC96","#23B86F","#B3A32C","#D87522","#D4374F");
  static readonly Color[] light=Palette("#008A7D","#15A567","#AC9B11","#E78419","#E23F44");
  static readonly Color[] lightBoost=Palette("#004640","#086035","#665605","#984005","#971428");
  SolidColorBrush[] tones;
  bool lightTheme;
  void UpdateTones(){
   if(tones!=null&&lightTheme==cfg.Light)return;
   lightTheme=cfg.Light;
   var normal=lightTheme?light:dark;
   var deep=lightTheme?lightBoost:darkBoost;
   tones=new SolidColorBrush[normal.Length];
   for(int i=0;i<tones.Length;i++){
    tones[i]=new SolidColorBrush(Blend(normal[i],deep[i],boost));
    tones[i].Freeze();
   }
  }
  void DrawBlocks(DrawingContext dc,double x,double width,double step,int start,int end,Brush brush,double opacity){
   if(start>=end)return;
   dc.PushOpacity(opacity);
   for(int j=start;j<end;j++){
    double y=ActualHeight-(j+1)*step;
    dc.DrawRoundedRectangle(brush,null,new Rect(x,y,width,step-2),2,2);
   }
   dc.Pop();
  }
  protected override void OnRender(DrawingContext dc){
   if(!cfg.HomeMeter||cfg.Paused||ActualWidth<Columns*5||ActualHeight<(Steps+ExtraSteps)*4)return;
   double width=(ActualWidth+4)/Columns,step=ActualHeight/(Steps+ExtraSteps);
   UpdateTones();
   var empty=cfg.Light?Brushes.SlateGray:Brushes.LightSlateGray;
   for(int col=0;col<Columns;col++){
    int h=heights[col];
    var brush=tones[!cfg.MeterGradient||h<=4?0:h<=6?1:h<=8?2:h<=10?3:4];
    double side=Math.Abs(col-(Columns-1)*.5)/((Columns-1)*.5);
    double x=Math.Round(col*width),blockWidth=Math.Round((col+1)*width)-x-4;
    // Lower contrast under the percentage and the Windows / gain readout.
    double opacity=(cfg.Light?.14:.17)+.18*side;
    DrawBlocks(dc,x,blockWidth,step,0,h,brush,opacity);
    // The three upper rows stay completely transparent when unused.
    DrawBlocks(dc,x,blockWidth,step,h,Steps,empty,.08+.08*side);
   }
  }
 }
}
