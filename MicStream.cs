using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

// Shared-mode WASAPI. A test and a cable have different lifetimes. Never
// monitor a microphone live on the speakers or save samples to disk.
internal sealed class MicStream:IDisposable {
 const int Rate=48000;
 const uint ConvertPcm=0x88000000;
 readonly bool test;
 readonly string destination;
 internal readonly string Input;
 internal volatile bool Playing,Finished,Failed;
 internal volatile float Gain;
 internal volatile VoiceOptions Effects;
 internal volatile bool EchoUnavailable;
 volatile bool stop;
 long deadline;
 internal MicStream(string input,string output,float gain,bool preview,VoiceOptions options){
  Effects=options;
  Input=input;destination=output;test=preview;
  Renew(gain);
  var thread=new Thread(Pump){IsBackground=true,Name=preview?"SoundBuff mic test":"SoundBuff virtual mic"};
  thread.SetApartmentState(ApartmentState.MTA);thread.Start();
 }
 public void Dispose(){stop=true;Gain=0;}
 internal void Renew(float gain){
  Gain=Math.Max(0,Math.Min(1,gain));
  Interlocked.Exchange(ref deadline,Stopwatch.GetTimestamp()+Stopwatch.Frequency*2);
 }
 bool Cancelled{get{return stop||!test&&Stopwatch.GetTimestamp()>Interlocked.Read(ref deadline);}}
 internal static void Attenuate(short[] samples,int length,float gain){
  if(gain<=0){Array.Clear(samples,0,length);return;}
  if(gain<1)for(int i=0;i<length;i++)samples[i]=(short)(samples[i]*gain);
 }
 void Pump(){
  ProcessAudio.Client source=null,sink=null;
  object reader=null,writer=null;
  var processor=new VoiceProcessor();
  short[] clip=test?new short[Rate*3*2]:null;
  short[] packet=new short[Rate/5*2];
  try{
   var watch=Stopwatch.StartNew();
   var format=ProcessAudio.Wave.Stereo;
   source=ProcessAudio.Output(Input,true);
   source.Initialize(0,ConvertPcm,800000,0,ref format,IntPtr.Zero);
   Guid iid=typeof(ProcessAudio.Capture).GUID;
   source.GetService(ref iid,out reader);
   var capture=(ProcessAudio.Capture)reader;
   sink=ProcessAudio.Output(destination);
   sink.Initialize(0,ConvertPcm,800000,0,ref format,IntPtr.Zero);
   iid=typeof(ProcessAudio.Render).GUID;sink.GetService(ref iid,out writer);
   var output=(ProcessAudio.Render)writer;
   uint capacity;sink.GetBufferSize(out capacity);
   if(Cancelled)return;
   source.Start();
   int saved=0;bool started=false;
   while(!Cancelled){
    uint count;
    capture.GetNextPacketSize(out count);
    if(watch.ElapsedMilliseconds>5500)throw new TimeoutException();
    if(count==0){Thread.Sleep(4);continue;}
    uint flags,frames;IntPtr data;
    capture.GetBuffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
    int n=checked((int)frames*2);
    try{
     if(packet.Length<n)packet=new short[n];
     if((flags&2)!=0||data==IntPtr.Zero)Array.Clear(packet,0,n);
     else Marshal.Copy(data,packet,0,n);
    }finally{capture.ReleaseBuffer(frames);}
    processor.Apply(packet,n,Effects);EchoUnavailable=processor.EchoUnavailable;
    if(test){
     n=Math.Min(n,clip.Length-saved);
     Array.Copy(packet,0,clip,saved,n);saved+=n;
     if(saved==clip.Length)break;
     continue;
    }
    watch.Restart();
    uint used;sink.GetCurrentPadding(out used);
    if(frames==0||frames>capacity-used||Cancelled)continue;
    Attenuate(packet,n,Gain);
    Write(output,packet,0,frames);
    if(!started&&used+frames>=Math.Min(capacity/2,960u)){sink.Start();started=true;}
   }
   if(!test||Cancelled)return;
   source.Stop();Playing=true;
   Attenuate(clip,saved,Gain);
   watch.Restart();
   int pos=0;
   while(!Cancelled){
    if(watch.ElapsedMilliseconds>5500)throw new TimeoutException();
    uint used;sink.GetCurrentPadding(out used);
    if(pos==saved&&used==0)break;
    uint frames=Math.Min(capacity-used,(uint)(saved-pos)/2);
    if(frames==0){Thread.Sleep(4);continue;}
    Write(output,clip,pos,frames);pos+=(int)frames*2;
    if(!started){sink.Start();started=true;}
   }
  }catch(Exception){Failed=!stop;}
  finally{
   if(source!=null)try{source.Stop();}catch(COMException){}
   if(sink!=null)try{sink.Stop();}catch(COMException){}
   processor.Dispose();
   ProcessAudio.Release(reader);ProcessAudio.Release(writer);
   ProcessAudio.Release(source);ProcessAudio.Release(sink);
   if(clip!=null)Array.Clear(clip,0,clip.Length);
   Array.Clear(packet,0,packet.Length);
   Finished=true;
  }
 }
 static void Write(ProcessAudio.Render writer,short[] samples,int pos,uint frames){
  IntPtr data;writer.GetBuffer(frames,out data);
  try{Marshal.Copy(samples,pos,data,(int)frames*2);}
  finally{writer.ReleaseBuffer(frames,0);}
 }
}
