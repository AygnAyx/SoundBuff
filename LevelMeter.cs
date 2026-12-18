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
  const int Steps=15,ExtraSteps=5,SampleMs=32,FadeMs=500;
  const double JitterSteps=.30,ColorResponseMs=240;
  const int ShadesPerStop=32;
  // One live endpoint peak. The side columns only shape the graphic.
  static readonly double[] shape={.34,.56,.84,.60,1,1,.60,.84,.56,.34};
  static readonly int Columns=shape.Length;
  readonly int[] heights=new int[Columns];
  readonly int[] previousHeights=new int[Columns];
  readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
  long frameMs,fadeUntil;
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
  IAudioMeterInformation reader;
  string endpoint;
  double boost,level,colorPeak,previousColorPeak;
  double ScaleHeight{get{return Steps+boost*ExtraSteps;}}
  internal int PeakHeight{get{return heights[Columns/2];}}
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
   // Map only the latest reading (-48..0 dBFS) to the display.
   double next=value>0?Math.Max(0,1+20*Math.Log10(Math.Min(1,value))/48):0;
   long elapsed=Math.Max(0,Math.Min(2*SampleMs,nowMs-frameMs));
   frameMs=nowMs;
   bool fading=fadeUntil!=0;
   if(nowMs>=fadeUntil)fadeUntil=0;
   // Compare with the last accepted value so a gradual rise still registers.
   // Silence and full-scale peaks always register on the first reading.
   if(next>0&&next<1&&Math.Abs(next-level)*ScaleHeight<JitterSteps)next=level;
   double target=next*ScaleHeight;
   if(next==level&&!fading&&colorPeak==target)return;
   level=next;
   bool changed=UpdateHeights();
   // Only the hue follows a slower envelope. Keep updating it at a steady level.
   if(colorPeak!=target){
    colorPeak+=(target-colorPeak)*(1-Math.Exp(-elapsed/ColorResponseMs));
    if(Math.Abs(target-colorPeak)<.01)colorPeak=target;
    if(cfg.MeterGradient&&PeakHeight>0)changed=true;
   }
   if(changed||fading)InvalidateVisual();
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
     previousColorPeak=colorPeak;
     fadeUntil=h<heights[col]?frameMs+FadeMs:0;
     changed=true;
    }
    heights[col]=h;
   }
   return changed;
  }
  void Reset(){
   if(reader!=null){Marshal.ReleaseComObject(reader);reader=null;}
   level=colorPeak=previousColorPeak=0;
   fadeUntil=0;
   Array.Clear(previousHeights,0,Columns);
   Array.Clear(heights,0,Columns);InvalidateVisual();
  }
  internal void Stop(){
   timer.Stop();endpoint=null;Reset();
   timer.Interval=TimeSpan.FromMilliseconds(SampleMs);
  }
  static Color[] Palette(params string[] colors){
   return Array.ConvertAll(colors,s=>(Color)ColorConverter.ConvertFromString(s));
  }
  static readonly Color[] dark=Palette("#68E7CB","#80EAA3","#E0DE71","#FF9D38","#FF273B");
  static readonly Color[] darkBoost=Palette("#12AC96","#23B86F","#B3A32C","#EC691B","#FF0535");
  static readonly Color[] light=Palette("#008A7D","#15A567","#AC9B11","#E78419","#E4162D");
  static readonly Color[] lightBoost=Palette("#004640","#086035","#665605","#AB4205","#F00026");
  readonly Color[] stops=new Color[dark.Length];
  SolidColorBrush[] tones;
  bool lightTheme;
  void UpdateTones(){
   if(tones!=null&&lightTheme==cfg.Light)return;
   lightTheme=cfg.Light;
   var normal=lightTheme?light:dark;
   var deep=lightTheme?lightBoost:darkBoost;
   for(int i=0;i<stops.Length;i++)stops[i]=Blend(normal[i],deep[i],boost);
   tones=new SolidColorBrush[(stops.Length-1)*ShadesPerStop+1];
  }
  SolidColorBrush Tone(double height){
   // Keep the palette relative to the normal range, reaching red near 80%.
   double position=cfg.MeterGradient?Math.Max(0,Math.Min(stops.Length-1,(height/Steps-.25)/.135)):0;
   int index=(int)Math.Round(position*ShadesPerStop);
   if(tones[index]==null){
    int low=Math.Min(index/ShadesPerStop,stops.Length-2);
    var brush=new SolidColorBrush(Blend(stops[low],stops[low+1],index/(double)ShadesPerStop-low));
    brush.Freeze();
    tones[index]=brush;
   }
   return tones[index];
  }
  void DrawBlocks(DrawingContext dc,double x,double width,double step,int start,int end,Brush brush,double opacity){
   if(start>=end)return;
   dc.PushOpacity(opacity);
   for(int j=start;j<end;j++){
    double y=ActualHeight-(j+1)*step;
    dc.DrawRoundedRectangle(brush,null,new Rect(x,y,width,step-Math.Min(2,step*.4)),2,2);
   }
   dc.Pop();
  }
  void DrawSignal(DrawingContext dc,double x,double width,double step,int start,int end,double colorHeight,double opacity,double fade){
   int normalEnd=cfg.MeterGradient?Math.Min(end,Steps-1):end;
   DrawBlocks(dc,x,width,step,start,normalEnd,Tone(colorHeight),opacity*fade);
   // The 100% row is always red, even for a brief peak. Extra rows grow brighter.
   for(int j=Math.Max(start,normalEnd);j<end;j++){
    double strength=.40+.45*(j-Steps+1)/ExtraSteps;
    DrawBlocks(dc,x,width,step,j,j+1,Tone(Steps),strength*fade);
   }
  }
  protected override void OnRender(DrawingContext dc){
   // Reserve space for extra rows only as the selected boost unlocks them.
   // The live signal never changes the spacing.
   int rows=(int)Math.Round(ScaleHeight);
   if(!cfg.HomeMeter||cfg.Paused||ActualWidth<Columns*5||ActualHeight<rows*3)return;
   double width=(ActualWidth+4)/Columns,step=ActualHeight/rows;
   UpdateTones();
   var empty=cfg.Light?Brushes.SlateGray:Brushes.LightSlateGray;
   for(int col=0;col<Columns;col++){
    int h=heights[col];
    double side=Math.Abs(col-(Columns-1)*.5)/((Columns-1)*.5);
    double x=Math.Round(col*width),blockWidth=Math.Round((col+1)*width)-x-4;
    // Lower contrast under the percentage and the Windows / gain readout.
    double opacity=(cfg.Light?.14:.17)+.18*side;
    DrawSignal(dc,x,blockWidth,step,0,h,colorPeak*shape[col],opacity,1);
    // The extra rows stay completely transparent when unused.
    DrawBlocks(dc,x,blockWidth,step,h,Steps,empty,.08+.08*side);
    int previous=Math.Min(rows,previousHeights[col]);
    if(fadeUntil>frameMs&&previous>h){
     double remaining=(fadeUntil-frameMs)/(double)FadeMs;
     // Ease only the old color. The current blocks never wait for the fade.
     double fade=remaining*remaining*(3-2*remaining);
     DrawSignal(dc,x,blockWidth,step,h,previous,previousColorPeak*shape[col],opacity,.70*fade);
    }
   }
  }
 }
}
