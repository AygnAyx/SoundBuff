using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

// Only open the playback reference while an active mic stream requests AEC.
// Keep at most 40 ms of mono reference audio in memory.
internal sealed class EchoReference:IDisposable {
 ProcessAudio.Client client;
 ProcessAudio.Capture capture;
 readonly short[] ring=new short[1920],packet=new short[9600];
 int pos,available;
 internal EchoReference(string id){
  try{
   client=ProcessAudio.Output(id);
   var format=ProcessAudio.Wave.Stereo;
   client.Initialize(0,0x88020000,800000,0,ref format,IntPtr.Zero);
   object o;Guid iid=typeof(ProcessAudio.Capture).GUID;
   client.GetService(ref iid,out o);capture=(ProcessAudio.Capture)o;
   client.Start();
  }catch{Dispose();throw;}
 }
 internal void Read(short[] block){
  uint count;
  for(int pass=0;pass<16;pass++){
   capture.GetNextPacketSize(out count);if(count==0)break;
   uint frames,flags;IntPtr data;
   capture.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
   try{
    int n=checked((int)frames*2);
    if(n>packet.Length)throw new InvalidDataException();
    if((flags&2)!=0||data==IntPtr.Zero)Array.Clear(packet,0,n);
    else Marshal.Copy(data,packet,0,n);
    for(int i=0;i<n;i+=2){
     ring[pos]=(short)((packet[i]+packet[i+1])/2);
     pos=(pos+1)%ring.Length;
    }
    available=Math.Min(available+n/2,ring.Length);
   }finally{capture.ReleaseBuffer(frames);}
  }
  int j=Math.Min(block.Length,available);
  for(int i=0;i<j;i++)block[i]=ring[(pos+ring.Length-available+i)%ring.Length];
  available-=j;
  Array.Clear(block,j,block.Length-j);
 }
 public void Dispose(){
  if(client!=null)try{client.Stop();}catch(COMException){}
  ProcessAudio.Release(capture);ProcessAudio.Release(client);client=null;capture=null;
  Array.Clear(ring,0,ring.Length);Array.Clear(packet,0,packet.Length);
 }
}

internal static class SpeechEngine {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
 static extern IntPtr GetProcAddress(IntPtr handle,string name);
 internal delegate IntPtr Create(int suppression,int agc,int echo);
 internal delegate void Run(IntPtr state,[In]short[] input,[In]short[] reference,[Out]short[] output);
 internal delegate void Free(IntPtr state);
 internal static readonly Create Init;
 internal static readonly Run Process;
 internal static readonly Free Destroy;
 static string Extract(string resource,string folder=null){
  using(var hash=SHA256.Create())
  using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)){
   byte[] expected=hash.ComputeHash(src);
   string dir=folder??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SoundBuff","Voice",BitConverter.ToString(expected,0,8));
   Directory.CreateDirectory(dir);
   // Package checkouts may normalize line endings in the license. Give
   // each copy its own verified name even when the library is unchanged.
   string path=Path.Combine(dir,folder==null?resource:"SpeexDSP-LICENSE-"+BitConverter.ToString(expected,0,8)+".txt");
   if(!File.Exists(path)){
    string temp=path+Guid.NewGuid().ToString("N");
    try{
     src.Position=0;using(var f=File.Open(temp,FileMode.CreateNew,FileAccess.Write))src.CopyTo(f);
     try{File.Move(temp,path);}catch(IOException){if(!File.Exists(path))throw;}
    }finally{if(File.Exists(temp))File.Delete(temp);}
   }
   using(var f=File.OpenRead(path))if(!System.Linq.Enumerable.SequenceEqual(hash.ComputeHash(f),expected))throw new InvalidDataException();
   return path;
  }
 }
 static SpeechEngine(){
  string library=Extract("SoundBuffVoice.dll");
  Extract("SpeexDSP-LICENSE.txt",Path.GetDirectoryName(library));
  var h=LoadLibraryEx(library,IntPtr.Zero,0x800);
  if(h==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
  Init=(Create)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"voice_create"),typeof(Create));
  Process=(Run)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"voice_process"),typeof(Run));
  Destroy=(Free)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h,"voice_free"),typeof(Free));
 }
}

internal sealed class VoiceOptions {
 internal int Suppression,GateDb,Ceiling,Effect,EffectMix=100;
 internal int[] Bands;
 internal bool Agc,Compressor;
 internal string Reference;
 internal float Boost=1;
 internal bool Native{get{return Suppression!=0||Agc||Reference!=null;}}
}

internal sealed class VoiceProcessor:IDisposable {
 readonly short[] input=new short[480],reference=new short[480],output=new short[480];
 IntPtr state;
 EchoReference echo;
 int index,hang;
 double gate,compress=1;
 readonly VoiceFx effects=new VoiceFx();
 VoiceOptions current;
 internal bool EchoUnavailable;
 void Configure(VoiceOptions opt){
  if(current!=null&&current.Suppression==opt.Suppression&&current.Agc==opt.Agc&&current.Reference==opt.Reference)return;
  Dispose();current=opt;EchoUnavailable=false;index=0;
  Array.Clear(output,0,output.Length);
  if(!opt.Native)return;
  if(opt.Reference!=null){
   try{echo=new EchoReference(opt.Reference);}catch(COMException){EchoUnavailable=true;}
  }
  if(echo!=null||opt.Agc||opt.Suppression!=0){
   state=SpeechEngine.Init(opt.Suppression,opt.Agc?1:0,echo==null?0:1);
   if(state==IntPtr.Zero)throw new InvalidOperationException();
  }
 }
 internal static short Limit(double x){return (short)Math.Max(-32768,Math.Min(32767,x));}
 internal void Apply(short[] samples,int n,VoiceOptions opt){
  Configure(opt);
  if(state!=IntPtr.Zero){
   // SpeexDSP takes fixed 10 ms speech frames. WASAPI packets may split a frame.
   for(int i=0;i<n;i+=2){
    input[index]=(short)((samples[i]+samples[i+1])/2);
    samples[i]=samples[i+1]=output[index];
    if(++index==480){
     if(echo!=null){
      try{echo.Read(reference);}
      catch(COMException){echo.Dispose();echo=null;EchoUnavailable=true;Array.Clear(reference,0,480);}
     }
     SpeechEngine.Process(state,input,reference,output);index=0;
    }
   }
  }
  effects.Configure(opt);
  if(opt.GateDb==0&&!opt.Compressor&&opt.Boost==1&&!effects.Enabled)return;
  double threshold=32768*Math.Pow(10,opt.GateDb/20.0);
  for(int i=0;i<n;i+=2){
   double level=Math.Max(Math.Abs((int)samples[i]),Math.Abs((int)samples[i+1]));
   if(opt.GateDb==0)gate=1;
   else{
    if(level>=threshold)hang=7200;
    if(hang>0){hang--;gate+=(1-gate)*.012;}
    else gate*=.9995;
   }
   double gain=gate*opt.Boost;
   if(opt.Compressor){
    // 4:1 above -12 dBFS with fast attack and gradual release.
    double target=level*gain>8231?Math.Pow(8231/(level*gain),.75):1;
    compress=target<compress?target:compress+(target-compress)*.00018;
    gain*=compress;
   }
   double l=samples[i]*gain,r=samples[i+1]*gain;
   if(effects.Enabled)effects.Process(ref l,ref r);
   samples[i]=Limit(l);samples[i+1]=Limit(r);
  }
 }
 public void Dispose(){
  if(echo!=null){echo.Dispose();echo=null;}
  if(state!=IntPtr.Zero){SpeechEngine.Destroy(state);state=IntPtr.Zero;}
  current=null;
 }
}
