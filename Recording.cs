using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

// Stereo PCM, 48 kHz, 16 bits. Keep a private temporary stream until the
// user chooses a file. Windows removes the temporary file on handle close.
internal sealed class WaveTake:IDisposable {
 const int Rate=48000,Align=4;
 readonly long MaxFrames;
 readonly FileStream file;
 readonly byte[] silence=new byte[Rate/10*Align];
 byte[] bytes=new byte[Rate/10*Align];
 long frames;
 internal long Frames{get{return Interlocked.Read(ref frames);}}
 internal long FileBytes{get{return 44L+Frames*Align;}}
 internal bool Full{get{return Frames>=MaxFrames;}}
 internal WaveTake(long limit=UInt32.MaxValue){
  MaxFrames=Math.Max(1,(Math.Min((long)UInt32.MaxValue,limit)-44)/Align);
  file=new FileStream(Path.Combine(Path.GetTempPath(),Path.GetRandomFileName()),FileMode.CreateNew,
   FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose|FileOptions.SequentialScan);
  file.Position=44;
 }
 internal void Pad(long until){
  until=Math.Min(until,MaxFrames);
  while(until>Frames){
   int n=(int)Math.Min(silence.Length/Align,until-Frames);
   file.Write(silence,0,n*Align);Interlocked.Add(ref frames,n);
  }
 }
 internal void Append(short[] packet,int samples){
  int n=(int)Math.Min(samples/2,MaxFrames-Frames);
  if(bytes.Length<n*Align)bytes=new byte[n*Align];
  Buffer.BlockCopy(packet,0,bytes,0,n*Align);
  file.Write(bytes,0,n*Align);Interlocked.Add(ref frames,n);
 }
 internal void Finish(){
  uint size=checked((uint)(Frames*Align));
  file.SetLength(44L+size);file.Position=0;
  using(var header=new BinaryWriter(file,System.Text.Encoding.ASCII,true)){
   header.Write(0x46464952);header.Write(size+36u);header.Write(0x45564157); // RIFF ... WAVE
   header.Write(0x20746d66);header.Write(16);header.Write((short)1);header.Write((short)2);
   header.Write(Rate);header.Write(Rate*Align);header.Write((short)Align);header.Write((short)16);
   header.Write(0x61746164);header.Write(size);
  }
  file.Flush();
 }
 internal void Save(string path,bool overwrite){
  string temp=Path.Combine(Path.GetDirectoryName(path),Path.GetRandomFileName());
  bool created=false;
  try{
   using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    created=true;file.Position=0;
    if(String.Equals(Path.GetExtension(path),".mp3",StringComparison.OrdinalIgnoreCase))Mp3Export.Convert(file,output);
    else file.CopyTo(output);
    output.Flush(true);
   }
   if(overwrite&&File.Exists(path))File.Replace(temp,path,null);
   else File.Move(temp,path);
   created=false;
  }finally{if(created)try{File.Delete(temp);}catch(IOException){}}
 }
 public void Dispose(){file.Dispose();}
}

partial class Ses {
 static AudioTake take;
 static bool savingTake,quitAfterTake;
 static readonly DispatcherTimer takeTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
 static bool RecordingMic{get{return take!=null&&take.Mic;}}
 static void BindRecording(){
  Btn("outputPause").Click+=delegate{PauseRecording();};
  Btn("recordDismiss").Click+=delegate{ClearRecordingNotice();};
  noticeTimer.Tick+=delegate{if(!NoticeInUse("recordToast"))ClearRecordingNotice();};
  foreach(bool mic in new[]{false,true}){
   var button=Btn(mic?"micRecord":"outputRecord");
   var parent=(FrameworkElement)button.Parent;
   parent.PreviewMouseLeftButtonDown+=(sender,e)=>{
    if(button.IsEnabled||take!=null||savingTake)return;
    Point pt=e.GetPosition(button);
    if(pt.X>=0&&pt.Y>=0&&pt.X<=button.ActualWidth&&pt.Y<=button.ActualHeight){
     e.Handled=true;ToggleRecording(mic);
    }
   };
  }
  Btn("outputRecord").Click+=delegate{ToggleRecording(false);};
  Btn("micRecord").Click+=delegate{ToggleRecording(true);};
  Btn("recordStop").Click+=delegate{StopRecording();};
  takeTimer.Tick+=delegate{PollRecording();};
  DrawRecording();
 }
 static void DrawRecording(){
  bool live=take!=null;
  foreach(bool mic in new[]{false,true}){
   string id=mic?"micRecord":"outputRecord";
   bool active=live&&take.Mic==mic;
   // Let the level display keep updating underneath the clock.
   Txt(mic?"micValue":"value").Visibility=active?Visibility.Hidden:Visibility.Visible;
   Txt(mic?"micElapsed":"outputElapsed").Visibility=active?Visibility.Visible:Visibility.Collapsed;
   Txt(mic?"micHint":"hint").Visibility=active?Visibility.Hidden:Visibility.Visible;
   Txt(mic?"micSize":"outputSize").Visibility=active?Visibility.Visible:Visibility.Collapsed;
   var button=Btn(id);
   button.IsEnabled=!savingTake&&(live?active&&!take.Stopping:!cfg.Paused&&!sessionLocked&&
    (mic?CanRecordMic:CanRecordOutput));
   Txt(id+"Label").Text=active?T("Kaydı bitir","Stop recording"):T("Kayıt","Record");
   var icon=UI<Border>(id+"Icon");
   icon.CornerRadius=new CornerRadius(active?2:6);
   button.Background=BrushOf(active?"minusFill":"chip");
   button.Foreground=BrushOf(active?"minusInk":"ink");
   Tip(id,active?T("Kaydı durdur ve farklı kaydet","Stop and save recording"):mic?
    T("Kayıt için mikrofon seç","Choose a recording microphone"):T("Kayıt için ses kaynağı seç","Choose recording sources"));
  }
  RecordingLayout();
  Btn("micDevice").IsEnabled=!RecordingMic;
  if(RecordingMic)take.Silent=PanelInputSilent;
  UpdateIndicator();
  UI<Border>("recordHeader").Visibility=live?Visibility.Visible:Visibility.Collapsed;
  Txt("brandName").Visibility=live?Visibility.Collapsed:Visibility.Visible;
  UI<StackPanel>("platformButtons").Visibility=Txt("brandName").Visibility;
  if(live){
   Btn("recordStop").IsEnabled=!take.Stopping;
   Tip("recordStop",T("Kaydı bitir ve kaydet","Stop and save recording"));
   DrawClock(take.Timer.Elapsed);
  }
 }
 static string RecordingSize(long bytes){
  const long kb=1024,mb=kb*1024,gb=mb*1024;
  var culture=cfg.English?inv:System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
  if(bytes<kb)return bytes+" B";
  if(bytes<mb)return (bytes/(double)kb).ToString("0.0",culture)+" KB";
  if(bytes<gb)return (bytes/(double)mb).ToString("0.0",culture)+" MB";
  return (bytes/(double)gb).ToString("0.00",culture)+" GB";
 }
 static string RecordingKinds(AudioTake recording,bool compact=false){
  bool output=false,mic=false,app=false;
  foreach(var source in recording.Sources){
   if(source.Mic)mic=true;
   else if(source.Pid!=0)app=true;
   else output=true;
  }
  if(!output&&!mic&&!app){
   mic=recording.Mic;app=recording.AppOnly;output=!mic&&!app;
  }
  if(output&&mic&&app)return compact?T("Ses + Mik. + Uyg.","Out + Mic + App"):T("Çıkış + Mik. + Uyg.","Output + Mic + App");
  if(output&&mic)return compact?T("Çıkış + Mik.","Out + Mic"):T("Çıkış + Mikrofon","Output + Mic");
  if(output&&app)return compact?T("Çıkış + Uyg.","Out + App"):T("Çıkış + Uygulama","Output + App");
  if(mic&&app)return compact?T("Mik. + Uyg.","Mic + App"):T("Mikrofon + Uygulama","Mic + App");
  return mic?T("Mikrofon","Microphone"):app?T("Uygulama","App"):T("Ses çıkışı","Output");
 }
 static void DrawRecordingHeader(){
  var clock=Txt("recordClock");
  clock.Text=RecordingKinds(take)+"  "+take.ElapsedText;
  clock.ToolTip=take.Caption;
  clock.Foreground=BrushOf(take.Paused?"warn":"ink");
 }
 static void DrawClock(TimeSpan t){
  var data=take.Data;
  ShowRecordingProgress(t,data==null?0:data.FileBytes);
 }
 static void ShowRecordingProgress(TimeSpan t,long bytes){
  string elapsed=t.ToString(t.TotalHours>=1?@"h\:mm\:ss":@"mm\:ss",inv);
  string size=RecordingSize(bytes);
  bool changed=take.ElapsedText!=elapsed||take.SizeText!=size;
  take.ElapsedText=elapsed;take.SizeText=size;
  string duration=take.LimitSeconds>0?T("   ·   Süre sınırı ","   ·   Time limit ")+DurationLabel(take.LimitSeconds/60):"";
  Txt(take.Mic?"micSize":"outputSize").Text=(take.Paused?T("Duraklatıldı · ","Paused · "):take.Mp3?T("Geçici WAV · ","Temporary WAV · "):T("Kayıt boyutu · ","File size · "))+size+" / "+SizeLabel((int)(take.MaxBytes/1048576))+duration;
  if(changed&&panel!=null)panel.UpdateRecordingReadout();
  Txt(take.Mic?"micElapsed":"outputElapsed").Text=elapsed;
  DrawRecordingHeader();
  if(changed)UpdateIndicator();
 }
 static string TrayCaption(){
  return take==null?"SoundBuff   "+VolumeSummary():"SoundBuff · "+T("Kayıt","Recording")+" · "+Txt("recordClock").Text;
 }
 static void ToggleRecording(bool mic){
  if(take!=null){
   if(take.Mic==mic)StopRecording();
   else RecordingNotice(T("Önce süren kaydı bitir.","Finish the active recording first."));
   return;
  }
  if(savingTake||sessionLocked||exiting)return;
  if(cfg.Paused){RecordingNotice(T("SoundBuff pasif.","SoundBuff is paused."));return;}
  if(!testing){if(mic)PollMic(true);else Refresh(false);}
  if(mic&&!CanRecordMic){
   RecordingNotice(micBlocked?T("Mikrofon kaydı başlamadı. Windows erişimini aç.","Recording failed. Allow microphone access."):
    !HasRecordingInput?T("Kayıt için etkin bir mikrofon seç.","Select an active microphone to record."):T("Kayıt için mikrofonun sesini aç.","Unmute the microphone to record."));
   return;
  }
  if(!mic&&!CanRecordOutput){
   RecordingNotice(T("Kayıt için ses çıkışını aç ve sesi yükselt.","Enable the output and turn up the volume to record."));return;
  }
  OpenRecordingPlan(mic?1:0);
 }
 static void RefreshRecordingControls(){
  DrawRecording();
  if(panel!=null)panel.UpdateRecording();
 }
 static void StopRecording(){
  if(take==null)return;
  take.Stopping=true;RefreshRecordingControls();
 }
 static void PollRecording(){
  if(take==null||exiting)return;
  if(!take.Done){
   if(!take.Stopping&&(sessionLocked||cfg.Paused||take.Mic&&(take.Input==null||micBlocked||!inputs.Any(i=>i.Online&&CapturePrefix+i.Id==take.Device)))){
    if(take.Mic&&!sessionLocked&&!cfg.Paused)RecordingNotice(T("Mikrofon bağlantısı veya izni değişti. Kayıt durdu.","Mic connection or permission changed. Recording stopped."));
    StopRecording();
   }
   if(take.Mic)take.Silent=PanelInputSilent;
   if(!take.Stopping)RefreshSources();
   TakeSource failed;
   while(take.Errors.TryDequeue(out failed)){
    RecordingNotice(failed.Name+T(" kayda alınamadı."," could not be recorded."));
    if(!take.Sources.Any(s=>s.Id==failed.Id))continue;
    if(failed.Mic&&take.Mic){StopRecording();break;}
    if(failed.Mic)recordInputs.Remove(failed.Device);
    else if(failed.Pid!=0)recordApps.Remove(failed.App);else recordDevices.Remove(failed.Device);
    RefreshSources(true);
   }
   if(!take.Paused){
    if(take.MicQuiet&&!take.MicWarned)
     RecordingNotice(T("Giriş aygıtını ve ses düzeyini kontrol et.","Check the input and microphone level."),
      heading:T("15 saniyedir mikrofon sesi alınmıyor","No microphone signal for 15 seconds"));
    else if(take.Quiet&&!take.Warned)
     RecordingNotice(T("Kayıt kaynaklarını kontrol et.","Check the recording sources."),
      heading:T("15 saniyedir ses alınmıyor","No signal for 15 seconds"));
    take.Warned=take.Quiet;take.MicWarned=take.MicQuiet;
   }
   DrawClock(take.Timer.Elapsed);
   if(tray!=null&&tray.Text!=TrayCaption())tray.Text=TrayCaption();
   return;
  }
  if(sessionLocked)return;
  takeTimer.Stop();
  var finished=take;take=null;sourceOwner=null;savingTake=true;
  UI<Grid>("micSources").Children.Clear();UI<Grid>("outputSources").Children.Clear();
  windowApps.Clear();recordingIcons.Clear();recordApps.Clear();recordDevices.Clear();recordInputs.Clear();
  RefreshRecordingControls();if(micTab)DrawMic();
  if(tray!=null)tray.Text=TrayCaption();
  SaveRecording(finished);
 }
 static SaveFileDialog RecordingDialog(bool mic,bool mp3=false,string folder=null,bool appOnly=false){
  string wav=T("WAV ses dosyası (*.wav)|*.wav","WAV audio (*.wav)|*.wav");
  string compressed=T("MP3 ses dosyası (*.mp3)|*.mp3","MP3 audio (*.mp3)|*.mp3");
  string ext=mp3?".mp3":".wav";
  return new SaveFileDialog{
   Title=T("Farklı Kaydet","Save As"),DefaultExt=ext,AddExtension=true,
   Filter=wav+"|"+compressed,FilterIndex=mp3?2:1,
   InitialDirectory=Directory.Exists(folder)?folder:"",
   FileName="SoundBuff - "+(mic?T("Mikrofon","Microphone"):appOnly?T("Uygulama","App"):T("Genel","Output"))+" - "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+ext,
   OverwritePrompt=true,CheckPathExists=true,RestoreDirectory=true};
 }
 static string UniqueRecordingPath(string folder,string name){
  string path=Path.Combine(folder,name);
  for(int i=2;File.Exists(path);i++)path=Path.Combine(folder,Path.GetFileNameWithoutExtension(name)+" ("+i+")"+Path.GetExtension(name));
  return path;
 }
 static async void SaveRecording(AudioTake finished){
  try{
   using(var data=finished.Data){
    if(data==null||data.Frames==0||!finished.Opened){
     RecordingNotice(finished.Mic?T("Mikrofon kaydı yapılamadı. Giriş ve izinleri kontrol et.","Microphone recording failed. Check device and permissions."):
      T("Ses alınamadı. Çıkış aygıtını kontrol et.","No audio received. Check the output."));
     return;
    }
    string cause=finished.LowDisk?T("Diskte yer azaldı. ","Low disk space. "):
     finished.TimeLimitHit?T("Kayıt süresi sınırına ulaşıldı. ","Time limit reached. "):data.Full?T("Kayıt boyutu sınırına ulaşıldı. ","Size limit reached. "):
     finished.Error!=null?T("Kayıt kesildi. ","Recording interrupted. "):"";
    if(cause!="")RecordingNotice(cause+T("Alınan bölüm kaydedilecek.","The captured part will be saved."));
    var dialog=RecordingDialog(finished.Mic,finished.Mp3,finished.Folder,finished.AppOnly);
    bool automatic=finished.Auto;
    while(!exiting){
     string target;
     if(automatic&&Directory.Exists(finished.Folder))target=UniqueRecordingPath(finished.Folder,dialog.FileName);
     else{
      automatic=false;
      if(!w.IsVisible||w.WindowState==WindowState.Minimized)Open();
      if(dialog.ShowDialog(w)!=true){
       if(MessageBox.Show(w,T("Kaydı kaydetmeden silmek istiyor musun?","Discard this recording?"),"SoundBuff",
        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)break;
       continue;
      }
      string ext=dialog.FilterIndex==2?".mp3":".wav";
      target=Path.ChangeExtension(dialog.FileName,ext);
      if(!String.Equals(target,dialog.FileName,StringComparison.OrdinalIgnoreCase)&&File.Exists(target)&&
       MessageBox.Show(w,target+"\n"+T("Üzerine yazılsın mı?","Replace this file?"),"SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)continue;
     }
     try{
      bool overwrite=!automatic&&File.Exists(target);
      if(target.EndsWith(".mp3",StringComparison.OrdinalIgnoreCase))RecordingNotice(T("MP3 hazırlanıyor…","Encoding MP3…"),NoticeKind.Info);
      await System.Threading.Tasks.Task.Run(()=>data.Save(target,overwrite));
      RecordingNotice(cause+Path.GetFileName(target),cause==""?NoticeKind.Saved:NoticeKind.Partial);
      break;
     }catch(Exception e){
      automatic=false;
      if(!w.IsVisible||w.WindowState==WindowState.Minimized)Open();
      MessageBox.Show(w,T("Kayıt kaydedilemedi. WAV veya başka bir konum seç.","Could not save. Choose WAV or another location.")+"\n"+e.Message,"SoundBuff");
      dialog=RecordingDialog(finished.Mic,false,finished.Folder,finished.AppOnly);
     }
    }
   }
  }catch(Exception e){RecordingNotice(e.Message);}
  finally{
   savingTake=false;RefreshRecordingControls();
   if(quitAfterTake){quitAfterTake=false;Quit();}
  }
 }
}
