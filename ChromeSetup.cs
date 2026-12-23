using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Ses {
 const string ChromeExtensionId="hgolalmofnempnkkdkmhelgimeabokfo";
 const string ExtensionVersion="0.4.0";
 const string ExtensionUrl="https://github.com/"+ReleaseRepo+"/releases/download/v1.3.0/SoundBuff-Chrome-"+ExtensionVersion+".zip";
 const string ExtensionHash="EA7CA2475BDD140A3F132BFD96DBCD867891366D491F51745A03926AEC92CE12";
 static bool chromeKnown,androidFocus,preparingExtension;
 static string setupMessage;
 static Button connectionRow;
 // Offline hint for a previously used extension. Never read browser preferences or site data.
 static bool HasChromeExtension(){
  if(testing)return chromeKnown;
  try{
   var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Google\Chrome\User Data");
   if(!Directory.Exists(root))return false;
   return Directory.EnumerateDirectories(root).Where(d=>Path.GetFileName(d)=="Default"||Path.GetFileName(d).StartsWith("Profile ",StringComparison.Ordinal))
    .Any(d=>Directory.Exists(Path.Combine(d,"Extensions",ChromeExtensionId))||
     Directory.Exists(Path.Combine(d,"Local Extension Settings",ChromeExtensionId)));
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static void BindConnections(){
  chromeKnown=HasChromeExtension();
  Btn("chromeLink").Click+=delegate{
   if(ChromeConnected||chromeKnown||HasChromeExtension()){chromeKnown=true;SetChrome(!cfg.ChromeEnabled);}
   else OpenConnections(false);
  };
  Btn("androidLink").Click+=delegate{OpenConnections(true);};
  Btn("connectionBack").Click+=delegate{ConnectionBack();};
  UI<CheckBox>("chromeCheck").Click+=delegate{SetChrome(UI<CheckBox>("chromeCheck").IsChecked==true);};
  Btn("chromeInstall").Click+=async delegate{await PrepareExtension();};
  ChromeStatus();
 }
 static void ChromeOption(){
  connectionRow=new Button{Width=150,Height=30,Padding=new Thickness(5,0,5,0)};
  connectionRow.Click+=delegate{OpenConnections(false);};
  Row(T("Bağlantılar","Connections"),connectionRow);ChromeStatus();
 }
 static void SetChrome(bool enabled){
  cfg.ChromeEnabled=enabled;
  if(!testing){
   if(enabled)StartChrome();else StopChrome(true);
   Persist();
  }
  ChromeStatus();
  if(chromeError!=null&&!testing)MessageBox.Show(w,chromeError,"SoundBuff");
 }
 static void OpenConnections(bool android){
  androidFocus=android;
  section=Section.Connections;Page(true);
 }
 static void ConnectionBack(){section=Section.App;Page(true);}
 static void ChromeStatus(){
  if(w==null)return;
  bool on=ChromeConnected,known=on||chromeKnown;
  var button=Btn("chromeLink");
  string status=chromeError!=null?T("Bağlantı hatası","Connection error"):
   !cfg.ChromeEnabled?T("Kapalı","Off"):on?T("Bağlı","Connected"):known?T("Bekleniyor","Waiting"):T("Bağlı değil","Not connected");
  string action=known?(cfg.ChromeEnabled?T("Bağlantıyı kapat","Disconnect"):T("Bağlantıyı aç","Enable connection")):T("Kurulum ve bağlantı","Setup and connection");
  button.Foreground=BrushOf(on?"accent":known&&cfg.ChromeEnabled?"ink":"sub");
  button.Background=on?BrushOf("tint"):Brushes.Transparent;
  Tip("chromeLink","Chrome · "+status+" · "+action);
  Tip("androidLink",T("Android · Bağlantılar","Android · Connections"));
  if(connectionRow!=null)connectionRow.Content=on?T("Chrome bağlı  ›","Chrome connected  ›"):"Chrome · Android  ›";
  if(section!=Section.Connections)return;
  UI<Border>("chromeCard").BorderBrush=androidFocus?Brushes.Transparent:BrushOf("line");
  UI<Border>("androidCard").BorderBrush=androidFocus?BrushOf("line"):Brushes.Transparent;
  Btn("connectionBack").Content=T("‹   Bağlantılar","‹   Connections");
  Txt("chromeState").Text=status;Txt("chromeState").Foreground=BrushOf(on?"accent":"sub");
  Txt("chromeAuto").Text=T("Otomatik bağlan","Connect automatically");
  var check=UI<CheckBox>("chromeCheck");check.IsChecked=cfg.ChromeEnabled;
  check.ToolTip=Txt("chromeAuto").Text;
  System.Windows.Automation.AutomationProperties.SetName(check,Txt("chromeAuto").Text);
  Txt("chromeInfo").Text=chromeError??(on?
   T("Chrome genel sesi eşitleniyor. Sekme seslerini Uygulamalar bölümünden ayarlayabilirsin.","Chrome volume is synced. Adjust individual tabs under Applications."):
   !cfg.ChromeEnabled?T("Bağlanmak için otomatik bağlantıyı aç.","Enable automatic connection to connect."):
   known?T("Chrome’u açıp uzantıda Ayarlar → Bağlantılar bölümünü kontrol et. Bağlanmak bir dakika sürebilir.","Open Chrome and check Settings → Connections in the extension. Connecting can take a minute."):
   T("SoundBuff uzantısını hazırla. Kurulumu Chrome’da klasörü seçerek tamamla.","Prepare the SoundBuff extension, then select its folder in Chrome to finish."));
  var install=Btn("chromeInstall");
  install.Visibility=on?Visibility.Collapsed:Visibility.Visible;
  install.IsEnabled=!preparingExtension;
  install.Content=preparingExtension?T("İndiriliyor…","Downloading…"):T("Uzantıyı indir ve kurulumu hazırla","Download and prepare extension");
  Txt("chromeHelp").Visibility=on||String.IsNullOrEmpty(setupMessage)?Visibility.Collapsed:Visibility.Visible;
  Txt("chromeHelp").Text=setupMessage??"";
  Txt("androidState").Text=T("Hazırlanıyor","Coming soon");
  Txt("androidInfo").Text=T("Android uygulaması henüz kullanıma sunulmadı. Hazır olduğunda telefonunu buradan bağlayabilirsin.","The Android app is in development. You’ll be able to pair your phone here.");
  Txt("connectionPrivacy").Text=T("Sekme ve uygulama adları ile ses düzeyleri yalnızca bu bilgisayarda paylaşılır. Gizli sekmeler paylaşılmaz.","Tab and app names and levels stay on this PC. Private tabs are excluded.");
 }
 static string PrepareArchive(byte[] bytes,string parent){
  using(var sha=SHA256.Create()){
   string digest=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
   if(digest!=ExtensionHash)throw new InvalidDataException("SHA-256");
  }
  Directory.CreateDirectory(parent);
  string stage=Path.Combine(parent,"stage-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(stage);
  try{
   using(var archive=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read)){
    if(archive.GetEntry("manifest.json")==null)throw new InvalidDataException();
    foreach(var item in archive.Entries){
     if(item.Name!=item.FullName||item.Name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||item.Name=="."||item.Name==".."||item.Length>1048576)
      throw new InvalidDataException();
     using(var input=item.Open())
     using(var file=new FileStream(Path.Combine(stage,item.Name),FileMode.CreateNew,FileAccess.Write))input.CopyTo(file);
    }
   }
   string path=Path.Combine(parent,"SoundBuff-Chrome-"+ExtensionVersion);
   if(Directory.Exists(path)){
    // Never overwrite a directory that Chrome may be using.
    var files=Directory.GetFiles(stage);
    if(files.Length==Directory.GetFiles(path).Length&&files.All(f=>{
     string file=Path.Combine(path,Path.GetFileName(f));
     return File.Exists(file)&&File.ReadAllBytes(f).SequenceEqual(File.ReadAllBytes(file));
    }))return path;
    path+="-"+Guid.NewGuid().ToString("N").Substring(0,8);
   }
   Directory.Move(stage,path);return path;
  }finally{
   if(Directory.Exists(stage)){
    foreach(string file in Directory.GetFiles(stage))File.Delete(file);
    Directory.Delete(stage);
   }
  }
 }
 static async Task PrepareExtension(){
  if(preparingExtension||testing)return;
  preparingExtension=true;setupMessage=null;ChromeStatus();
  try{
   string root=Path.Combine(BridgeFolder,"Extensions");
   string folder;
   using(var client=new HttpClient{Timeout=TimeSpan.FromSeconds(35),MaxResponseContentBufferSize=2097152}){
    client.DefaultRequestHeaders.UserAgent.ParseAdd("SoundBuff/"+appVersion.ToString(3));
    byte[] bytes=await client.GetByteArrayAsync(ExtensionUrl);
    folder=await Task.Run(()=>PrepareArchive(bytes,root));
   }
   if(exiting)return;
   setupMessage=T("Chrome’da chrome://extensions sayfasını aç. Geliştirici modu → Paketlenmemiş öğe yükle ile seçili klasörü yükle. Daha önce yüklediysen aynı uzantıyı iki kez ekleme.",
    "Open chrome://extensions. Turn on Developer mode, then use Load unpacked to select the highlighted folder. Avoid loading the same extension twice.")+"\n"+folder;
   Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+folder+"\""){UseShellExecute=true});
  }catch(InvalidDataException){setupMessage=T("Paket doğrulanamadı. Kurulum durduruldu.","Package verification failed. Setup stopped.");}
   catch(Exception e){setupMessage=T("Uzantı hazırlanamadı. ","Could not prepare extension. ")+e.Message;}
  finally{preparingExtension=false;if(!exiting)ChromeStatus();}
 }
 static void TestConnections(){
  Assert(Btn("androidLink").TranslatePoint(new Point(Btn("androidLink").ActualWidth,0),Btn("settings")).X<0,"platforms fit");
  chromeKnown=false;Btn("chromeLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(section==Section.Connections&&Btn("chromeInstall").Visibility==Visibility.Visible,"Chrome setup");
  Shot("connections");
  Btn("androidLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(androidFocus&&section==Section.Connections,"Android page");
  ConnectionBack();chromeKnown=true;
  bool before=cfg.ChromeEnabled;
  Btn("chromeLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.ChromeEnabled!=before&&section==Section.App,"Chrome toggle in place");
  Btn("chromeLink").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  Assert(cfg.ChromeEnabled==before,"Chrome toggle restored");
  chromeKnown=false;ChromeStatus();
  try{PrepareArchive(new byte[]{1,2},dir);throw new Exception("Invalid download accepted");}catch(InvalidDataException){}
 }
}
