using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Ses {
 static bool restartAfterImport;
 static void TransferOptions(){
  var buttons=new StackPanel{Orientation=Orientation.Horizontal};
  var read=new Button{Content=T("İçe aktar","Import"),Width=98,Height=30};
  var write=new Button{Content=T("Dışa aktar","Export"),Width=98,Height=30,Margin=new Thickness(6,0,0,0)};
  read.Click+=delegate{TransferSettings(true);};
  write.Click+=delegate{TransferSettings(false);};
  buttons.Children.Add(read);buttons.Children.Add(write);
  Row(T("Ayar yedeği","Settings backup"),new ContentControl{Content=buttons});
 }
 static bool ValidProfile(OutputProfile p){
  return p!=null&&p.Limit>=100&&p.Limit<=1000&&p.Gain>=0&&p.Gain<=20&&
   p.QuietGain>=0&&p.QuietGain<=30&&p.PeakLimit>=-60&&p.PeakLimit<=0&&
   p.LastLevel>=-1&&p.LastLevel<=1000&&(p.Bands==null||p.Bands.All(b=>b>=-12&&b<=12));
 }
 static Preferences ReadBackup(string path){
  var options=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=4194304};
  if(new FileInfo(path).Length>16777216)throw new InvalidDataException();
  var doc=new XmlDocument{XmlResolver=null};
  using(var reader=XmlReader.Create(path,options))doc.Load(reader);
  if(doc.SelectSingleNode("/Preferences/Limit")==null||doc.SelectSingleNode("/Preferences/Step")==null||
     doc.SelectSingleNode("/Preferences/Opacity")==null)throw new InvalidDataException();
  foreach(XmlNode leaf in doc.SelectNodes("//*[not(*)]"))
   if(leaf.InnerText.Length>4096||leaf.InnerText.IndexOfAny(new[]{'\n','\r'})>=0)throw new InvalidDataException();
  Preferences p;
  using(var r=new XmlNodeReader(doc))p=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(r);
  Guid profileId;
  if(p==null||p.Limit<100||p.Limit>1000||p.Step<1||p.Step>100||p.Opacity<10||p.Opacity>90||
    !(Math.Abs(p.X)<100000&&Math.Abs(p.Y)<100000)||p.RecordingLimitMB<32||p.RecordingLimitMB>4095||
    p.RecordingMinutes<0||p.RecordingMinutes>360||p.CommonLevel< -1||p.CommonLevel>1000||
    !ValidProfile(p.CommonProfile)||p.Profiles.Any(x=>!ValidProfile(x)||!Guid.TryParse(x.Id,out profileId))||
    p.Profiles.Select(x=>x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=p.Profiles.Count||
    p.CardOpacity<0||p.CardOpacity>100||p.IconOpacity<0||p.IconOpacity>100||p.IndicatorMode<0||p.IndicatorMode>2||
    p.MeterSpeed<0||p.MeterSpeed>2||p.MeterThickness<1||p.MeterThickness>3||p.MeterOpacity<0||p.MeterOpacity>100||
    p.AppLevels.Concat(p.MicLevels).Any(x=>x==null||String.IsNullOrEmpty(x.Key)||x.Level<0||x.Level>1000||x.Limit<0||x.Limit>1000)||
    p.AppRoutes.Any(x=>x==null||String.IsNullOrEmpty(x.Key)||x.Copies==null||x.Copies.Any(String.IsNullOrEmpty))||
    p.AppDestinations.Any(x=>x==null||String.IsNullOrEmpty(x.Key))||
    p.CopyProfiles.Any(x=>x==null||String.IsNullOrEmpty(x.Key))||
    p.Hotkeys.Any(x=>x==null||String.IsNullOrEmpty(x.Action)||x.VirtualKey<0||x.VirtualKey>255))
   throw new InvalidDataException();
  // Keep local authorizations, hardware installation and update source on this PC.
  p.SetupDone=cfg.SetupDone;p.ChromeEnabled=cfg.ChromeEnabled;p.UpdateSource=cfg.UpdateSource;
  p.VirtualMic=cfg.VirtualMic;p.BoostInput=cfg.BoostInput;
  return p;
 }
 static void WriteBackup(string path,Preferences settings,string previous){
  string temp=path+"."+Guid.NewGuid()+".tmp";
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    new XmlSerializer(typeof(Preferences)).Serialize(file,settings);
   ReadBackup(temp);
   if(File.Exists(path))File.Replace(temp,path,previous);else File.Move(temp,path);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static void CommitBackup(Preferences next){
  // Keep the XML and SoundBuff's managed APO file in step. StoreFilters
  // refuses stale writes if another tool has edited the managed file.
  string previous=prefs+".before-import.bak";
  WriteBackup(prefs,next,previous);
  if(!managed)return;
  var old=cfg;
  try{cfg=next;StoreFilters();}
  catch{
   File.Replace(previous,prefs,null);
   throw;
  }finally{cfg=old;}
 }
 static void TransferSettings(bool import){
  try{
   FileDialog dlg=import?(FileDialog)new OpenFileDialog{CheckFileExists=true}:
    new SaveFileDialog{FileName="SoundBuff-"+DateTime.Now.ToString("yyyy-MM-dd")+".xml",OverwritePrompt=true};
   dlg.Filter=import?"SoundBuff (*.xml, *.bak)|*.xml;*.bak":"SoundBuff (*.xml)|*.xml";dlg.DefaultExt=".xml";
   dlg.Title=import?T("Ayarları içe aktar","Import settings"):T("Ayarları dışa aktar","Export settings");
   if(dlg.ShowDialog(w)!=true)return;
   if(!import){
    if(String.Equals(dlg.FileName,prefs,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
    WriteBackup(dlg.FileName,cfg,null);return;
   }
   var next=ReadBackup(dlg.FileName);
   if(MessageBox.Show(w,T("Ses düzeyleri, yönlendirmeler ve kısayollar değişebilir. Ses yükselebilir. Mevcut ayarlar yedeklenecek ve SoundBuff yeniden başlayacak. Devam edilsin mi?",
     "Levels, routing and shortcuts may change. Volume may increase. SoundBuff will back up current settings and restart. Continue?"),
     "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(take!=null||savingTake||busy){MessageBox.Show(w,T("İşlem veya kayıt bitince tekrar dene.","Try again after processing or recording ends."),"SoundBuff");return;}
   if(!TryPersist())return;
   CommitBackup(next);
   restartAfterImport=true;Quit();
  }catch(Exception e){
   MessageBox.Show(w,(import?T("Ayarlar yüklenemedi. Geçerli bir SoundBuff XML dosyası seç.","Cannot import. Choose a valid SoundBuff XML file."):
    T("Ayarlar dışa aktarılamadı.","Cannot export settings."))+"\n"+e.Message,"SoundBuff");
  }
 }
 static void CheckProfileImport(){
  var originalPrefs=File.ReadAllBytes(prefs);
  string oldDisk=disk;
  try{
   var sample=new Preferences{Step=19};
   sample.Profiles.Add(new OutputProfile{Id=testId,Gain=3.5});
   CommitBackup(sample);
   Assert(File.ReadAllText(ManagedFile).Contains("Preamp: 3.5 dB")&&ReadBackup(prefs).Step==19,"profile import");
   File.WriteAllText(ManagedFile,"changed");
   sample.Step=17;sample.Profiles[0].Gain=6;
   try{CommitBackup(sample);throw new Exception("stale profile accepted");}catch(IOException){}
   Assert(ReadBackup(prefs).Step==19&&File.ReadAllText(ManagedFile)=="changed","profile import rollback");
  }finally{
   File.WriteAllBytes(prefs,originalPrefs);File.WriteAllText(ManagedFile,oldDisk);disk=oldDisk;
  }
 }
 static void CheckTransfers(){
  var path=Path.Combine(dir,"transfer.xml");
  var sample=new Preferences{Step=11,Light=true,ChromeEnabled=!cfg.ChromeEnabled,UpdateSource="test"};
  WriteBackup(path,sample,null);
  var read=ReadBackup(path);
  if(read.Step!=11||!read.Light||read.ChromeEnabled!=cfg.ChromeEnabled||read.UpdateSource!=cfg.UpdateSource)throw new Exception("Import");
  sample.Step=12;WriteBackup(path,sample,path+".previous");
  if(ReadBackup(path+".previous").Step!=11||ReadBackup(path).Step!=12)throw new Exception("Backup");
  sample.Step=0;
  try{WriteBackup(path,sample,null);throw new Exception("Invalid step");}catch(InvalidDataException){}
  if(ReadBackup(path).Step!=12)throw new Exception("Atomic import");
  File.WriteAllText(path,"<!DOCTYPE Preferences><Preferences/>");
  try{ReadBackup(path);throw new Exception("DTD");}catch(XmlException){}
 }
}
