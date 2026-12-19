using System;
using System.IO;
using System.Media;
using System.Threading;
using Microsoft.Win32;

partial class Ses {
 static volatile bool sessionLocked;
 static readonly object soundLock=new object();
 static int chimeIndex;
 static byte[] MicTone(bool muted){
  const int rate=24000,half=1440;
  using(var bytes=new MemoryStream())
  using(var wav=new BinaryWriter(bytes)){
   wav.Write(0x46464952);wav.Write(36+4*half);wav.Write(0x45564157);
   wav.Write(0x20746D66);wav.Write(16);wav.Write((short)1);wav.Write((short)1);
   wav.Write(rate);wav.Write(rate*2);wav.Write((short)2);wav.Write((short)16);
   wav.Write(0x61746164);wav.Write(4*half);
   for(int i=0;i<2*half;i++){
    double freq=(i<half)==muted?880:587;
    double envelope=Math.Sin(Math.PI*(i%half)/half);
    wav.Write((short)(320*envelope*envelope*Math.Sin(2*Math.PI*freq*(i%half)/rate)));
   }
   return bytes.ToArray();
  }
 }
 static void MicFeedback(bool muted){
  if(testing||!cfg.MicChime||sessionLocked||Master.Muted||master<=0||exiting)return;
  int order=Interlocked.Increment(ref chimeIndex);
  ThreadPool.QueueUserWorkItem(delegate{
   lock(soundLock){
    if(order!=Volatile.Read(ref chimeIndex)||exiting||sessionLocked||!cfg.MicChime)return;
    try{
     using(var stream=new MemoryStream(MicTone(muted)))
     using(var sound=new SoundPlayer(stream))sound.PlaySync();
    }catch(Exception){/* An unavailable output must never interrupt mute. */}
   }
  });
 }
 static void BindLockMute(){
  SystemEvents.SessionSwitch+=SessionChanged;
  w.Closed+=delegate{SystemEvents.SessionSwitch-=SessionChanged;};
 }
 static void SessionChanged(object sender,SessionSwitchEventArgs e){
  if(e.Reason!=SessionSwitchReason.SessionLock&&e.Reason!=SessionSwitchReason.SessionUnlock)return;
  bool locked=e.Reason==SessionSwitchReason.SessionLock;
  if(!exiting&&!w.Dispatcher.HasShutdownStarted)
   w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send,new Action(delegate{OnLock(locked);}));
 }
 static void OnLock(bool locked){
  sessionLocked=locked;UpdateIndicator();
  if(locked&&take!=null)StopRecording();
  if(!locked)DrawRecording();
  if(!locked||!cfg.MicLock||exiting)return;
  lock(holdLock){
   // Releasing push-to-mute after a lock must not reopen the mic.
   if(holding!=null)holding.Restore=true;
   ReleaseHold();
  }
  StopPreview();StopFeeds();
  EnforceLock();
  if(micTab)DrawMic();
  if(panel!=null)panel.Update();
 }
 static bool LockMute{get{return sessionLocked&&cfg.MicLock;}}
 static void EnforceLock(){
  try{
   if(testing){if(micState!=null)micState.Muted=true;}
   else micState=Master.Input(cfg.MicId,desired:true);
  }catch{micState=null;}
 }
}
