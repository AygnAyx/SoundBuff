using System;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

partial class Ses {
 sealed class HeldInput {
  internal string Path;
  internal bool Restore;
  internal Shortcut Binding;
  internal Timer Watch;
 }
 static readonly object holdLock=new object();
 static volatile HeldInput holding;
 static Shortcut HoldBinding{get{return registered.Values.FirstOrDefault(s=>s.Action=="holdMic");}}
 static bool TalkArmed{get{return cfg.HoldMode==1&&!cfg.Paused&&HoldBinding!=null;}}
 static string HoldName(int mode){
  return mode==1?T("Bas-konuş","Push-to-talk"):mode==2?T("Bas-sustur","Push-to-mute"):T("Kapalı","Off");
 }
 static void SetHoldMode(int mode){
  ReleaseHold();cfg.HoldMode=mode;
  var binding=cfg.Hotkeys.Find(s=>s.Action=="holdMic");
  var id=registered.FirstOrDefault(x=>x.Value.Action=="holdMic").Key;
  if(mode==0)ReleaseShortcut(id);
  else if(binding!=null&&id==0)RegisterShortcut(binding);
  PollHoldAndButton();
 }
 static bool IsHeld(Shortcut key){
  return GetAsyncKeyState(key.VirtualKey)<0&&
   ((key.Modifiers&1)==0||GetAsyncKeyState(18)<0)&&
   ((key.Modifiers&2)==0||GetAsyncKeyState(17)<0)&&
   ((key.Modifiers&4)==0||GetAsyncKeyState(16)<0);
 }
 static void PressHold(){
  var binding=HoldBinding;
  if(LockMute||binding==null||cfg.HoldMode==0||cfg.Paused||holding!=null||!testing&&!IsHeld(binding))return;
  try{
   bool talk=cfg.HoldMode==1;
   var state=testing?micState:Master.Input(cfg.MicId);
   if(state==null)return;
   bool changed=state.Muted==talk;
   var item=new HeldInput{Binding=binding,Path=state.Path,Restore=talk||state.Muted};
   lock(holdLock){
    holding=item;
    if(testing)state.Muted=!talk;
    else{
     // Read only the assigned chord. Release on a worker even if a modal
     // dialog or a slow device scan temporarily blocks the window thread.
     item.Watch=new Timer(WatchHold,item,15,15);
     state=Master.Input(item.Path,desired:!talk);
    }
    micState=state;
   }
   HoldChanged();if(changed)MicFeedback(!talk);
  }catch{ReleaseHold();NotifyKey(T("Mikrofon kontrol edilemiyor.","Microphone unavailable."));}
 }
 static void WatchHold(object value){
  var held=(HeldInput)value;
  if(holding==held&&!IsHeld(held.Binding))ReleaseHold(held);
 }
 static void ReleaseHold(HeldInput expected=null){
  bool failed=false,restoredMute=false,notify=false;
  lock(holdLock){
   var h=holding;
   if(h==null||expected!=null&&expected!=h)return;
   if(h.Watch!=null)h.Watch.Dispose();
   restoredMute=h.Restore;notify=micState!=null&&micState.Muted!=restoredMute;
   try{
    if(testing){if(micState!=null&&micState.Path==h.Path)micState.Muted=h.Restore;}
    else Master.Input(h.Path,desired:h.Restore);
   }catch{failed=true;}
   holding=null;
  }
  if(!testing&&!exiting&&!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
   if(exiting)return;
   if(failed)NotifyKey(T("Mikrofon durumunu kontrol et.","Check the microphone mute state."));
   if(!failed&&notify)MicFeedback(restoredMute);
   PollMic(true);
   if(panel!=null)panel.Update();
  }));
 }
 static void HoldChanged(){
  if(micState!=null&&micState.Muted)StopPreview();
  SyncFeeds();
  if(micTab)DrawMic();
  if(panel!=null)panel.Update();
 }
 static void PollHoldAndButton(){
  bool floating=cfg.LeftAction==MiniAction.Microphone||cfg.RightAction==MiniAction.Microphone;
  if(!floating&&!TalkArmed&&holding==null)return;
  var previous=micState;
  try{
   var state=testing?micState:Master.Input(cfg.MicId);
   if(state==null)return;
   var h=holding;
   if(h!=null&&state.Path!=h.Path)ReleaseHold(h);
   if(TalkArmed&&holding==null&&!state.Muted){
    if(testing)state.Muted=true;
    else state=Master.Input(state.Path,desired:true);
   }
   micState=state;
  }catch{ReleaseHold();micState=null;}
  if(floating&&panel!=null&&((previous==null)!=(micState==null)||previous!=null&&micState!=null&&previous.Muted!=micState.Muted))panel.Update();
 }
}
