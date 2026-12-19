using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public class OutputProfile{
 public string Id,Name,Driver;
 public int Limit=1000,Eq;
 [System.ComponentModel.DefaultValue(0)] public int Effect;
 public int[] Bands;
 public double Gain;
 public long LastUsedUtc;
 public int LastLevel=-1;
 public bool Enhance,Removed;
 public bool Guard;
 public int GuardMode;
 public double QuietGain=3,PeakLimit=-3;
}
partial class Ses{
 const string Header="# Ses Arti - outputs v1";
 const string PauseMarker="# Ses Arti - paused";
 const string Link="Include: SesArti.txt";
 static string MainFile{get{return Path.Combine(dir,"config.txt");}}
 static string ManagedFile{get{return Path.Combine(dir,"SesArti.txt");}}
 static bool managed;
 static string disk;
 static string ActiveKey{get{
  if(testing)return testId;
  Guid id;return !String.IsNullOrEmpty(deviceId)&&Guid.TryParse(deviceId.Substring(deviceId.LastIndexOf('{')),out id)?id.ToString("B"):"";
 }}
 static string testId="{11111111-1111-1111-1111-111111111111}";
 static OutputProfile For(string id){
  var p=cfg.Profiles.FirstOrDefault(q=>q.Id==id);
  if(p==null){p=new OutputProfile{Id=id};cfg.Profiles.Add(p);}
  return p;
 }
 static OutputProfile ActiveProfile{get{return For(ActiveKey);}}
 static string Number(double d){return d.ToString("0.0##",inv);}
 // Only retry Windows sharing/lock violations. Keep the wait bounded on the UI thread.
 static TResult WithFileRetry<TResult>(string path,Func<TResult> action){
  for(int attempt=0;;attempt++){
   try{return action();}
   catch(IOException ex){
    if(ex.HResult!=unchecked((int)0x80070020)&&ex.HResult!=unchecked((int)0x80070021))throw;
    if(attempt>=4)throw new IOException(Path.GetFileName(path)+" · "+
     T("Dosya kullanımda. Tekrar deneyin.","File in use. Try again."),ex);
    System.Threading.Thread.Sleep(6<<attempt);
   }
  }
 }
 static string ReadAudioFile(string path){
  return WithFileRetry(path,()=>File.ReadAllText(path));
 }
 static void Atomic(string path,string value,string before){
  WithFileRetry(path,delegate{ReplaceChecked(path,value,before);return true;});
 }
 static void ReplaceChecked(string path,string value,string before){
  string temp=path+"."+Guid.NewGuid()+".tmp";
  try{
   File.WriteAllText(temp,value,new UTF8Encoding(false));
   if(before==null)File.Move(temp,path);
   else{
    if(File.ReadAllText(path)!=before)throw new IOException(T("Dosya başka bir uygulamada değişti.","File changed in another application."));
    File.Replace(temp,path,null);
   }
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static bool HasLink(string main){
  return main.Trim().Split('\n').Last().Trim().Equals(Link,StringComparison.OrdinalIgnoreCase);
 }
 static OutputProfile Effective(OutputProfile p){return cfg.SharedSettings?cfg.CommonProfile:p;}
 static int DeviceCap(OutputProfile p){return Math.Min(cfg.Limit,Effective(p).Limit);}
 static string BuildFilters(){
  var sb=new StringBuilder();sb.AppendLine(Header);
  string plugin=null;
  foreach(var p in cfg.Profiles.OrderBy(x=>x.Id)){
   Guid guid;if(!Guid.TryParse(p.Id,out guid))continue;
   sb.AppendLine("Device: "+guid.ToString("B"));
   sb.AppendLine("Channel: all");
   var rule=Effective(p);
   double gain=Math.Min(p.Gain,Gain(DeviceCap(p)));
   // In protected mode, apply the requested gain inside the processor. If APO
   // cannot load it, the output falls back to unity rather than unbounded boost.
   sb.AppendLine("Preamp: "+Number(rule.Guard?0:gain)+" dB");
   if(rule.Guard)sb.AppendLine("# SesArtiBoost: "+Number(gain)+" dB");
   if(rule.Enhance&&rule.Eq==1){
    sb.AppendLine("Filter: ON LS Fc 240 Hz Gain -4 dB");
    sb.AppendLine("Filter: ON HS Fc 7500 Hz Gain -2 dB");
   }else if(rule.Enhance&&rule.Eq==2)sb.AppendLine("Filter: ON LS Fc 150 Hz Gain -6 dB");
   else if(rule.Enhance&&rule.Eq==3)sb.AppendLine("Filter: ON HS Fc 4500 Hz Gain -4 dB");
   if(rule.Enhance){AppendEqualizer(sb,rule);AppendOutputEffect(sb,rule.Effect);}
   if(rule.Guard){
    if(plugin==null)plugin=EnsureDynamics();
    double boost=Math.Max(0,Math.Min(1,(Math.Pow(10,gain/20)-1)/9));
    string parameters=" Mode "+(Math.Min(4,ModeIndex(rule))*.25).ToString(inv)+" Boost "+boost.ToString("0.######",inv);
    if(ModeIndex(rule)==ManualMode){
     parameters+=" Lift "+(Math.Pow(10,QuietDb(rule)/20)/4).ToString("0.######",inv);
     parameters+=" Peak "+Math.Pow(10,PeakDb(rule)/20).ToString("0.######",inv);
    }
    sb.AppendLine("VSTPlugin: Library \""+plugin+"\""+parameters);
   }
  }
  if(!cfg.Paused)return sb.ToString();
  // Keep the full profile on disk, but leave APO no active commands.
  string commands=sb.ToString().Substring(Header.Length+Environment.NewLine.Length);
  return Header+"\r\n"+PauseMarker+"\r\n"+Regex.Replace(commands,@"(?m)^(?=\S)","# ");
 }
 static void ReloadFilters(string file){
  if(!file.StartsWith(Header,StringComparison.Ordinal))throw new IOException("SesArti.txt");
  bool paused=file.StartsWith(Header+"\r\n"+PauseMarker,StringComparison.Ordinal);
  string commands=paused?Regex.Replace(file,@"(?m)^# ",""):file;
  foreach(var p in cfg.Profiles)p.Gain=0;
  foreach(Match m in Regex.Matches(commands,@"Device: (\{?[0-9a-fA-F-]+\}?)\s+Channel: all\s+Preamp: ([0-9.]+) dB(?:\s+# SesArtiBoost: ([0-9.]+) dB)?(?:\s+# SesArtiBase: ([0-9.]+) dB)?")){
   double d=double.Parse(m.Groups[m.Groups[4].Success?4:m.Groups[3].Success?3:2].Value,inv);
   if(d<0||d>20)throw new IOException("SesArti.txt");
   For(Guid.Parse(m.Groups[1].Value).ToString("B")).Gain=d;
  }
  cfg.Paused=paused;disk=file;
 }
 static string ReadProfile(){
  string main=ReadAudioFile(MainFile);
  if(HasLink(main)){
   string text=ReadAudioFile(ManagedFile);
   if(!managed||disk!=text){
    ReloadFilters(text);
    if(text.Contains("# SesArtiBase: ")){managed=true;StoreFilters();}
   }
   managed=true;
   return "Device: all\r\nChannel: all\r\nPreamp: "+Number(cfg.Paused?0:ActiveProfile.Gain)+" dB\r\n";
  }
  managed=false;
  if(!main.Trim().Equals("Include: peace.txt",StringComparison.OrdinalIgnoreCase))throw new IOException("config.txt");
  string s=ReadAudioFile(profile);if(!pattern.IsMatch(s))throw new IOException("peace.txt");
  return s;
 }
 static void EnableProfiles(){
  if(!File.Exists(MainFile))throw new IOException(T("Equalizer APO kurulumunu tamamlayın.","Complete Equalizer APO setup."));
  string main=ReadAudioFile(MainFile);
  if(HasLink(main)){ReadProfile();return;}
  if(!testing&&Process.GetProcessesByName("Peace").Length>0)throw new IOException(T("Önce Peace uygulamasını kapatın.","Close Peace first."));
  if(managed||cfg.SetupDone&&File.Exists(ManagedFile))throw new IOException(T("APO yapılandırması başka bir uygulama tarafından değiştirilmiş. config.txt dosyası korunuyor.","Another app changed the APO configuration. config.txt was preserved."));
  bool simple=false;
  if(main.Trim().Equals("Include: peace.txt",StringComparison.OrdinalIgnoreCase)){
   var m=pattern.Match(ReadAudioFile(profile));
   if(m.Success){
    simple=true;double initial=double.Parse(m.Groups[1].Value,inv);
    if(initial<0||initial>20)throw new IOException("Peace gain");
    if(linked&&!String.IsNullOrEmpty(ActiveKey))ActiveProfile.Gain=initial;
   }
  }
  if(!simple&&main.Trim().Length>0&&!testing){
   if(System.Windows.MessageBox.Show(w,T("Mevcut ekolayzır ayarları korunacak. SoundBuff filtreleri bu ayarların ardından uygulanacak. Devam edilsin mi?","Existing filters will remain. Add SoundBuff after them?"),"SoundBuff",System.Windows.MessageBoxButton.YesNo)!=System.Windows.MessageBoxResult.Yes)throw new OperationCanceledException();
  }
  var backup=MainFile+".SesArti-"+DateTime.Now.ToString("yyyyMMddHHmmssfff")+".bak";
  File.Copy(MainFile,backup);
  string prior=File.Exists(ManagedFile)?ReadAudioFile(ManagedFile):null;
  if(prior!=null&&!prior.StartsWith(Header))throw new IOException("SesArti.txt");
  string next=BuildFilters();Atomic(ManagedFile,next,prior);
  Atomic(MainFile,(simple?"":main+"\r\n")+Link+"\r\n",main);
  disk=next;managed=true;Persist();
 }
 static void StoreFilters(){
  if(!managed||!HasLink(ReadAudioFile(MainFile)))throw new IOException(T("Aygıt kurulumunu tamamlayın.","Complete device setup."));
  string next=BuildFilters();
  if(disk!=next){Atomic(ManagedFile,next,disk);disk=next;}
 }
 static void WriteGain(double d){
  if(!managed)EnableProfiles();
  if(String.IsNullOrEmpty(ActiveKey))throw new IOException(T("Ses çıkışı bulunamadı.","No audio output."));
  if(ReadProfile()!=original&&Math.Abs(ActiveProfile.Gain-current)>.0001)throw new IOException("Profile changed");
  var p=ActiveProfile;double old=p.Gain;
  try{p.Gain=d;StoreFilters();}catch{p.Gain=old;throw;}
 }
}


