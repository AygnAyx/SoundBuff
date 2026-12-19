using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

internal sealed class TakeSource {
 internal string Id,Name,Device,App;
 internal uint Pid;
 internal bool Mic,Muted;
 internal VoiceOptions Effects;
}

// Align independently clocked capture packets on one 48 kHz timeline.
// The writer trails the sources by 120 ms. Gaps stay silent.
internal sealed class CaptureBus {
 const int Capacity=48000*2;
 readonly int[] mix=new int[Capacity*2];
 long first;
 internal void Submit(long start,short[] block,int n){
  lock(mix){
   long end=Math.Min(first+Capacity,start+n/2);
   for(long frame=Math.Max(first,start);frame<end;frame++){
    int j=(int)(frame%Capacity)*2,i=(int)(frame-start)*2;
    mix[j]+=block[i];mix[j+1]+=block[i+1];
   }
  }
 }
 internal int Read(short[] dest,int frames){
  int peak=0;
  lock(mix){
   for(int i=0;i<frames*2;i++){
    int j=(int)((first*2+i)%mix.Length),v=mix[j];mix[j]=0;
    peak=Math.Max(peak,Math.Abs(v));
    dest[i]=(short)Math.Max(-32768,Math.Min(32767,v));
   }
   first+=frames;
  }
  return peak;
 }
}

internal sealed class AudioTake {
 internal readonly bool Mic;
 internal bool AppOnly;
 internal MicState Input;
 internal readonly string Device;
 internal readonly Stopwatch Timer=new Stopwatch();
 internal volatile VoiceOptions Options;
 internal volatile bool Stopping,Done,Silent,Paused;
 internal volatile WaveTake Data;
 internal volatile TakeSource[] Sources=new TakeSource[0];
 internal readonly System.Collections.Concurrent.ConcurrentQueue<TakeSource> Errors=new System.Collections.Concurrent.ConcurrentQueue<TakeSource>();
 internal Exception Error;
 internal string ElapsedText="00:00",SizeText="0 B",Caption="";
 internal long MaxBytes=1024L*1024*1024;
 internal int LimitSeconds;
 internal long CaptureBytes{get{return LimitSeconds>0?Math.Min(MaxBytes,44L+LimitSeconds*192000L):MaxBytes;}}
 internal bool TimeLimitHit{get{return LimitSeconds>0&&Data!=null&&Data.Frames>=LimitSeconds*48000L;}}
 internal bool Mp3,Auto;
 internal string Folder;
 internal volatile bool Quiet,MicQuiet,LowDisk,Opened;
 internal bool Warned,MicWarned;
 internal int PauseCount;
 readonly CaptureBus bus=new CaptureBus();
 readonly object clockLock=new object();
 long lastSound,lastMic;
 bool hasMic;
 volatile int generation;
 internal AudioTake(bool mic,string device,VoiceOptions options){
  Mic=mic;hasMic=mic;Device=device;Options=options;
 }
 internal void Start(){
  var worker=new Thread(Capture){Name="SoundBuff WAV",IsBackground=true};
  worker.SetApartmentState(ApartmentState.MTA);worker.Start();
 }
 internal void Pause(){
  lock(clockLock){
   if(Stopping||Done)return;
   if(Paused){generation++;Timer.Start();Paused=false;}
   else{Paused=true;Timer.Stop();generation++;PauseCount++;}
  }
 }
 internal long Now{get{lock(clockLock)return Timer.ElapsedTicks*48000/Stopwatch.Frequency;}}
 internal void WriteUntil(long until,short[] packet){
  while(Data.Frames<until&&!Data.Full){
   int frames=(int)Math.Min(until-Data.Frames,packet.Length/2);
   int peak=bus.Read(packet,frames);
   Data.Append(packet,frames*2);
   if(peak>32)lastSound=Data.Frames;
   Quiet=Data.Frames-lastSound>=48000L*15;
   MicQuiet=hasMic&&Data.Frames-Interlocked.Read(ref lastMic)>=48000L*15;
  }
 }
 internal void Submit(long at,short[] packet,int n,bool mic){
  if(mic&&ProcessAudio.Peak(packet,n)>32)Interlocked.Exchange(ref lastMic,at+n/2);
  bus.Submit(at,packet,n);
 }
 void Capture(){
  var feeds=new Dictionary<string,Feed>();
  try{
   Data=new WaveTake(CaptureBytes);
   var packet=new short[960*2];
   var disk=new DriveInfo(Path.GetPathRoot(Path.GetTempPath()));
   long checkDisk=0;
   lock(clockLock)if(!Paused)Timer.Start();
   TakeSource[] previous=null;
   while(!Stopping&&!Data.Full&&(LimitSeconds<=0||Now<LimitSeconds*48000L)){
    var wanted=Sources;
    if(previous!=wanted){
     bool wantMic=wanted.Any(s=>s.Mic);
     if(wantMic!=hasMic){
      hasMic=wantMic;MicQuiet=false;
      Interlocked.Exchange(ref lastMic,Now);
     }
     previous=wanted;
     foreach(string id in feeds.Keys.Where(id=>!wanted.Any(s=>s.Id==id)).ToArray()){
      feeds[id].End=true;feeds.Remove(id);
     }
     foreach(var spec in wanted){
      Feed feed;
      if(!feeds.TryGetValue(spec.Id,out feed)){
       feed=feeds[spec.Id]=new Feed(this,spec);feed.Start();
      }else feed.Source=spec;
     }
    }
    if(feeds.Count>0&&feeds.Values.All(f=>f.Failed))throw new IOException("Audio source unavailable");
    if(Now>=checkDisk){
     checkDisk=Now+48000*3;
     if(disk.IsReady&&disk.AvailableFreeSpace<32L*1024*1024){LowDisk=true;break;}
    }
    if(!Paused)WriteUntil(Now-5760,packet);
    Thread.Sleep(10);
   }
   lock(clockLock)Timer.Stop();
   foreach(var feed in feeds.Values)feed.End=true;
   if(!LowDisk)WriteUntil(Now,packet);
  }catch(Exception e){Error=e;}
  finally{
   Stopping=true;
   lock(clockLock)Timer.Stop();
   foreach(var feed in feeds.Values)feed.End=true;
   if(Data!=null)try{Data.Finish();}catch(Exception e){
    Error=e;try{Data.Dispose();}catch(IOException){}Data=null;
   }
   Done=true;
  }
 }
 sealed class Feed {
  readonly AudioTake owner;
  internal volatile TakeSource Source;
  internal volatile bool End,Failed;
  internal Feed(AudioTake parent,TakeSource spec){owner=parent;Source=spec;}
  internal void Start(){
   var thread=new Thread(Pump){IsBackground=true,Name="SoundBuff input"};
   thread.SetApartmentState(ApartmentState.MTA);thread.Start();
  }
  void Pump(){
   ProcessAudio.Client client=null;
   object reader=null;
   AutoResetEvent signal=null;
   VoiceProcessor processor=null;
   try{
    var spec=Source;
    if(spec.Mic)processor=new VoiceProcessor();
    var format=ProcessAudio.Wave.Stereo;
    if(spec.Pid!=0){
     if(!SessionAudio.Matches(spec.Pid,spec.App))throw new InvalidOperationException();
     client=ProcessAudio.Activate(spec.Pid);
     signal=new AutoResetEvent(false);
     client.Initialize(0,0x60000,200000,0,ref format,IntPtr.Zero);
     client.SetEventHandle(signal.SafeWaitHandle.DangerousGetHandle());
    }else{
     client=ProcessAudio.Output(spec.Device,spec.Mic);
     client.Initialize(0,spec.Mic?0x88000000u:0x88020000u,1000000,0,ref format,IntPtr.Zero);
    }
    var iid=typeof(ProcessAudio.Capture).GUID;
    client.GetService(ref iid,out reader);
    var input=(ProcessAudio.Capture)reader;
    var packet=new short[9600];
    if(End||owner.Stopping)return;
    client.Start();
    if(!owner.Mic||spec.Mic)owner.Opened=true;
    long cursor=-1;
    int epoch=owner.generation;
    var idle=Stopwatch.StartNew();
    while(!End&&!owner.Stopping){
     uint count;input.GetNextPacketSize(out count);
     if(count==0){
      if(owner.Paused)idle.Restart();
      else if(spec.Mic&&idle.ElapsedMilliseconds>20000)throw new TimeoutException();
      if(signal==null)Thread.Sleep(5);else signal.WaitOne(15);
      continue;
     }
     uint frames,flags;IntPtr buffer;
     input.GetBuffer(out buffer,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
     int n;
     try{
      n=checked((int)frames*2);
      if(packet.Length<n)packet=new short[n];
      if((flags&2)!=0||buffer==IntPtr.Zero)Array.Clear(packet,0,n);
      else Marshal.Copy(buffer,packet,0,n);
     }finally{input.ReleaseBuffer(frames);}
     idle.Restart();
     if(owner.Paused||epoch!=owner.generation){
      if(processor!=null&&epoch!=owner.generation){processor.Dispose();processor=new VoiceProcessor();}
      epoch=owner.generation;cursor=-1;continue;
     }
     long start=owner.Now-frames;
     if(cursor<0||Math.Abs(start-cursor)>1200)cursor=Math.Max(0,start);
     var current=Source;
     if(!current.Muted&&!(spec.Mic&&owner.Silent)){
      if(spec.Mic)processor.Apply(packet,n,current.Effects??owner.Options);
      if(!End&&!owner.Stopping&&!owner.Paused&&epoch==owner.generation)owner.Submit(cursor,packet,n,spec.Mic);
     }
     cursor+=frames;
    }
   }catch(Exception){
    if(!End&&!owner.Stopping){owner.Errors.Enqueue(Source);Failed=true;}
   }finally{
    if(client!=null)try{client.Stop();}catch(COMException){}
    ProcessAudio.Release(reader);ProcessAudio.Release(client);
    if(signal!=null)signal.Dispose();
    if(processor!=null)processor.Dispose();
   }
  }
 }
}
