using System;
using System.Runtime.InteropServices;
using System.Threading;

// One isolated WASAPI process-loopback stream per (process, additional output).
// No microphone, endpoint-wide capture, file recording or system volume writes.
internal sealed class ProcessAudio : IDisposable {
 [StructLayout(LayoutKind.Sequential,Pack=2)]
 internal struct Wave {
  public ushort tag,channels;
  public uint rate,bytes;
  public ushort align,bits,extra;
  public static Wave Stereo{get{return new Wave{tag=1,channels=2,rate=48000,bytes=192000,align=4,bits=16};}}
 }
 [ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface Client {
  void Initialize(int mode,uint flags,long duration,long period,ref Wave format,IntPtr session);
  void GetBufferSize(out uint size);void GetStreamLatency(out long latency);void GetCurrentPadding(out uint frames);
  void IsFormatSupported();void GetMixFormat();void GetDevicePeriod();void Start();void Stop();void Reset();
  void SetEventHandle(IntPtr handle);
  void GetService(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object service);
 }
 [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface Capture {
  void GetBuffer(out IntPtr data,out uint frames,out uint flags,IntPtr position,IntPtr clock);
  void ReleaseBuffer(uint frames);void GetNextPacketSize(out uint frames);
 }
 [ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 internal interface Render {
  void GetBuffer(uint frames,out IntPtr data);void ReleaseBuffer(uint frames,uint flags);
 }
 [StructLayout(LayoutKind.Explicit,Size=24)]
 struct Activation {
  [FieldOffset(0)]public ushort type;
  [FieldOffset(8)]public int length;
  [FieldOffset(16)]public IntPtr blob;
 }
 [DllImport("Mmdevapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int ActivateAudioInterfaceAsync(string path,ref Guid iid,ref Activation options,
  IAudioReady complete,out IAudioActivation pending);
 internal static bool Supported{get{return Environment.OSVersion.Version.Build>=20348||Build()>=20348;}}
 static int Build(){
  int b;return int.TryParse(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","") as string,out b)?b:0;
 }
 internal static Client Activate(uint pid){
  var done=new AudioReady();
  IntPtr blob=Marshal.AllocHGlobal(12);
  IAudioActivation pending=null;
  try{
   Marshal.WriteInt32(blob,0,1);Marshal.WriteInt32(blob,4,(int)pid);Marshal.WriteInt32(blob,8,0);
   var options=new Activation{type=65,length=12,blob=blob};
   Guid iid=typeof(Client).GUID;
   Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref iid,ref options,done,out pending));
   lock(done){
    if(!done.Complete&&!Monitor.Wait(done,5000)){done.Abandoned=true;throw new TimeoutException();}
    Marshal.ThrowExceptionForHR(done.Result);
    return (Client)done.Audio;
   }
  }finally{Release(pending);Marshal.FreeHGlobal(blob);GC.KeepAlive(done);}
 }
 internal static Client Output(string id,bool capture=false){
  Devices devices=null;Device device=null;
  try{
   devices=(Devices)new Enumerator();devices.GetDevice(capture?id:"{0.0.0.00000000}."+id,out device);
   Guid iid=typeof(Client).GUID;object obj;
   device.Activate(ref iid,23,IntPtr.Zero,out obj);
   return (Client)obj;
  }finally{Release(device);Release(devices);}
 }
 internal static void Release(object obj){if(obj!=null&&Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
 readonly uint pid;
 readonly string output;
 readonly string app;
 internal string App{get{return app;}}
 internal string TargetId{get{return output;}}
 readonly Thread worker;
 volatile bool ending;
 internal volatile float Gain;
 internal volatile VoiceOptions Effects;
 internal volatile bool Metering;
 int peak;
 internal float TakePeak(){return Interlocked.Exchange(ref peak,0)/32768f;}
 internal static int Peak(short[] samples,int n){
  int max=0;
  for(int i=0;i<n;i++)max=Math.Max(max,Math.Abs((int)samples[i]));
  return max;
 }
 void RecordPeak(short[] samples,int n){
  int incoming=Peak(samples,n),old;
  do{old=Volatile.Read(ref peak);if(old>=incoming)return;}
  while(Interlocked.CompareExchange(ref peak,incoming,old)!=old);
 }
 internal volatile bool Ready,Failed;
 internal string Error;
 internal long Captured,Written;
 internal ProcessAudio(uint processId,string id,string appKey,float gain,VoiceOptions effects=null){
  pid=processId;output=id;app=appKey;Gain=gain;Effects=effects;
  worker=new Thread(Run){IsBackground=true,Name="SoundBuff output"};
  worker.SetApartmentState(ApartmentState.MTA);worker.Start();
 }
 public void Dispose(){Gain=0;ending=true;}
 void Run(){
  try{Pump();}
  catch(Exception ex){Error=ex.ToString();Failed=true;}
  finally{Ready=false;}
 }
 void Pump(){
  Client source=null,sink=null;
  object reader=null,writer=null;
  using(var processor=new VoiceProcessor())
  using(var tick=new AutoResetEvent(false)){
   try{
    if(!SessionAudio.Matches(pid,app))throw new InvalidOperationException("The audio process changed.");
    source=Activate(pid);
    if(ending)return;
    Wave format=Wave.Stereo;
    const uint Loopback=0x20000,EventCallback=0x40000,AutoConvert=0x80000000,Quality=0x08000000;
    source.Initialize(0,Loopback|EventCallback,200000,0,ref format,IntPtr.Zero);
    source.SetEventHandle(tick.SafeWaitHandle.DangerousGetHandle());
    Guid iid=typeof(Capture).GUID;source.GetService(ref iid,out reader);
    var input=(Capture)reader;
    sink=Output(output);
    sink.Initialize(0,AutoConvert|Quality,800000,0,ref format,IntPtr.Zero);
    uint capacity;sink.GetBufferSize(out capacity);
    iid=typeof(Render).GUID;sink.GetService(ref iid,out writer);
    var target=(Render)writer;
    short[] samples=new short[9600];
    bool processing=false;
    source.Start();bool started=false;
    while(!ending){
     tick.WaitOne(30);
     uint count;input.GetNextPacketSize(out count);
     while(count>0&&!ending){
      IntPtr data;uint frames,flags;
      input.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
      try{
       if(frames==0)break;
       int n=checked((int)frames*2);
       if(samples.Length<n)samples=new short[n];
       if((flags&2)!=0||data==IntPtr.Zero)Array.Clear(samples,0,n);
       else Marshal.Copy(data,samples,0,n);
       Interlocked.Add(ref Captured,frames);
      }finally{input.ReleaseBuffer(frames);}
      uint padding;sink.GetCurrentPadding(out padding);
      // Bound latency even after an endpoint stall. Prime with two packets.
      if(frames<=capacity-padding){
       int n=(int)frames*2;
       float scale=Math.Min(1f,Math.Max(0f,Gain));
       if(scale>0&&scale<1)for(int i=0;i<n;i++)samples[i]=(short)(samples[i]*scale);
       var effects=Effects;
       if(scale>0&&effects!=null){processor.Apply(samples,n,effects);processing=true;}
       else if(processing){
        // Clear delay lines when muting or disabling copy effects.
        processor.Apply(samples,0,new VoiceOptions());processing=false;
       }
       IntPtr ptr;target.GetBuffer(frames,out ptr);
       try{if(scale>0)Marshal.Copy(samples,0,ptr,n);}
       finally{target.ReleaseBuffer(frames,scale>0?0u:2u);}
       if(Metering&&scale>0)RecordPeak(samples,n);
       Interlocked.Add(ref Written,frames);
       if(!started&&(padding+frames>=Math.Min(capacity/2,960u)||padding+frames*2>capacity)){sink.Start();started=true;Ready=true;}
      }
      input.GetNextPacketSize(out count);
     }
    }
   }finally{
    if(source!=null)try{source.Stop();}catch(COMException){}
    if(sink!=null)try{sink.Stop();}catch(COMException){}
    Release(reader);Release(writer);Release(source);Release(sink);
   }
  }
 }
}
[ComImport,Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioActivation {
 [PreserveSig]int GetActivateResult(out int result,[MarshalAs(UnmanagedType.IUnknown)]out object audio);
}
[ComVisible(true),Guid("41D949AB-9862-444A-80F6-C261334DA5EB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioReady {
 [PreserveSig]int ActivateCompleted(IAudioActivation operation);
}
[ComVisible(true),Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioAgile {}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class AudioReady:IAudioReady,IAudioAgile {
 internal bool Complete,Abandoned;
 internal int Result;
 internal object Audio;
 public int ActivateCompleted(IAudioActivation operation){
  lock(this){
   try{
    int hr=operation.GetActivateResult(out Result,out Audio);
    if(hr<0)Result=hr;
    if(Abandoned)ProcessAudio.Release(Audio);
   }catch(Exception e){Result=e.HResult;}
   Complete=true;Monitor.PulseAll(this);
  }
  return 0;
 }
}
