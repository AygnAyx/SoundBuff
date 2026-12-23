using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyProduct("SoundBuff")]
[assembly: AssemblyTitle("SoundBuff")]

partial class Ses {
 static readonly Version appVersion=typeof(Ses).Assembly.GetName().Version;
 static string VersionLabel(Version value){
  return "v"+value.ToString(value.Revision>0?4:3);
 }

 // Read the shortcut itself so removals outside SoundBuff are reflected in Settings.
 static string StartupLink{
  get{return Path.Combine(testing?dir:Environment.GetFolderPath(Environment.SpecialFolder.Startup),"SoundBuff.lnk");}
 }
 static bool StartupState(bool? enable=null){
  var path=StartupLink;
  bool exists=File.Exists(path);
  if(!exists&&enable!=true)return false;
  string exe=typeof(Ses).Assembly.Location;
  dynamic shell=null,link=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   link=shell.CreateShortcut(path);
   if(exists&&!String.Equals((string)link.TargetPath,exe,StringComparison.OrdinalIgnoreCase))
    throw new IOException(T("Başlangıçta aynı adlı başka bir kısayol var.","Another startup shortcut uses this name."));
   if(enable==true){
    link.TargetPath=exe;link.WorkingDirectory=Path.GetDirectoryName(exe);
    link.Arguments="--startup";link.IconLocation=exe+",0";link.Save();
   }else if(enable==false)File.Delete(path);
   return File.Exists(path);
  }finally{
   if(link!=null)Marshal.FinalReleaseComObject((object)link);
   if(shell!=null)Marshal.FinalReleaseComObject((object)shell);
  }
 }
 static CheckBox startWithWindows;
 static void ReadStartup(){
  try{
   startWithWindows.IsChecked=StartupState();
   startWithWindows.IsEnabled=true;
   startWithWindows.ToolTip=T("Oturum açtığında SoundBuff sistem tepsisinde başlar.","Start SoundBuff in the system tray when you sign in.");
  }catch(Exception e){
   startWithWindows.IsEnabled=false;startWithWindows.ToolTip=e.Message;
  }
 }
 static void AppOptions(){
  startWithWindows=new CheckBox();
  ReadStartup();
  startWithWindows.Click+=delegate{
   try{
    bool desired=startWithWindows.IsChecked==true;
    if(StartupState(desired)!=desired)throw new IOException(T("Başlangıç ayarı kaydedilemedi.","Startup setting could not be saved."));
   }catch(Exception e){
    ReadStartup();
    if(testing)throw;
    MessageBox.Show(w,e.Message,"SoundBuff");
   }
  };
  Row(T("Windows ile başlat","Start with Windows"),startWithWindows);
  ChromeOption();
  TransferOptions();
  DrawUpdates();
  PreferredRow();
 }

 const string ReleaseRepo="AygnAyx/SoundBuff-Releases";
 static readonly Feed releases=UpdateFeed("https://github.com/"+ReleaseRepo);
 enum UpdateStatus { Ready,Checking,Current,Available,Busy,Offline,Invalid }
 static UpdateStatus updateStatus;
 static Version latestVersion;
 static void DrawUpdates(){
  var title=Txt("updatesTitle");
  var button=Btn("checkUpdates");
  string label=T("Güncellemeler","Updates"),action=T("Denetle","Check now");
  string help=T("GitHub’daki son kararlı sürümü denetle.","Check the latest stable release on GitHub.");
  string color="ink";
  bool retry=false;
  switch(updateStatus){
   case UpdateStatus.Checking:
    action=T("Denetleniyor…","Checking…");break;
   case UpdateStatus.Current:
    label=T("Güncel","Up to date");color="accent";break;
   case UpdateStatus.Available:
    label=T("Yeni sürüm","New version");color="accent";
    action=T("Sürümü aç ↗","View release ↗");
    help=T("İndirmek için GitHub sürüm sayfasını aç.","Open the GitHub release page to download.");
    break;
   case UpdateStatus.Busy:
    label=T("Denetim sınırına ulaşıldı","Rate limit reached");
    help=T("GitHub’ın istek sınırına ulaşıldı. Biraz sonra tekrar dene.","GitHub rate limit reached. Try again later.");
    retry=true;break;
   case UpdateStatus.Invalid:
    label=T("Sürüm bilgisi alınamadı","Release unavailable");
    help=T("Kararlı sürüm henüz yayımlanmamış olabilir.","A stable release may not be published yet.");
    retry=true;break;
   case UpdateStatus.Offline:
    label=T("GitHub’a bağlanılamadı","Cannot reach GitHub");
    help=T("İnternet bağlantını kontrol edip yeniden dene.","Check your connection and try again.");
    retry=true;break;
  }
  if(retry){action=T("Tekrar dene","Retry");color="warn";}
  title.Text=label;
  title.Foreground=BrushOf(color);
  var version=updateStatus==UpdateStatus.Available?latestVersion:appVersion;
  title.Inlines.Add(new System.Windows.Documents.Run("   "+VersionLabel(version)){Foreground=BrushOf("sub"),FontSize=12,FontWeight=FontWeights.Normal});
  title.ToolTip=T("Kurulu sürüm ","Installed version ")+VersionLabel(appVersion)+"\n"+help;
  button.Content=action;button.IsEnabled=updateStatus!=UpdateStatus.Checking;
  Tip("checkUpdates",help);
 }
 static async Task CheckUpdates(Func<Task<Version>> read=null){
  if(updateStatus==UpdateStatus.Checking)return;
  if(updateStatus==UpdateStatus.Available){
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(releases.Release.AbsoluteUri){UseShellExecute=true});}
   catch(System.ComponentModel.Win32Exception){MessageBox.Show(w,releases.Release.AbsoluteUri,"SoundBuff");}
   return;
  }
  updateStatus=UpdateStatus.Checking;DrawUpdates();
  try{
   latestVersion=await (read==null?ReadLatestRelease():read());
   updateStatus=latestVersion>appVersion?UpdateStatus.Available:UpdateStatus.Current;
  }catch(ReleaseRateLimit){updateStatus=UpdateStatus.Busy;}
   catch(InvalidDataException){updateStatus=UpdateStatus.Invalid;}
   catch(SerializationException){updateStatus=UpdateStatus.Invalid;}
   catch(FileNotFoundException){updateStatus=UpdateStatus.Invalid;}
   catch(HttpRequestException){updateStatus=UpdateStatus.Offline;}
   catch(OperationCanceledException){updateStatus=UpdateStatus.Offline;}
   catch(IOException){updateStatus=UpdateStatus.Offline;}
  if(!exiting)DrawUpdates();
 }
 static async Task<Version> ReadLatestRelease(){
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){
   Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024}){
   return await FetchRelease(releases,client).ConfigureAwait(false);
  }
 }

 [DataContract] sealed class FeedData {
  [DataMember(Name="tag_name")] public string Tag{get;set;}
  [DataMember(Name="version")] public string Number{get;set;}
  [DataMember(Name="url")] public string Link{get;set;}
  [DataMember(Name="draft")] public bool Draft{get;set;}
  [DataMember(Name="prerelease")] public bool Preview{get;set;}
 }
 sealed class Feed {
  internal Uri Endpoint,Release;
  internal bool Github;
 }
 static Uri SecureAddress(string text){
  Uri url;
  if(String.IsNullOrWhiteSpace(text)||text.Length>2048||!Uri.TryCreate(text,UriKind.Absolute,out url)||
     url.Scheme!=Uri.UriSchemeHttps||!String.IsNullOrEmpty(url.UserInfo)||String.IsNullOrEmpty(url.Host))return null;
  return url;
 }
 static Feed UpdateFeed(string input){
  string value=(input??"").Trim();
  if(value.StartsWith("github.com/",StringComparison.OrdinalIgnoreCase))value="https://"+value;
  var url=SecureAddress(value);
  if(url==null)return null;
  bool api=url.Host=="api.github.com";
  if(!api&&url.Host!="github.com"&&url.Host!="www.github.com")return new Feed{Endpoint=url};
  string pattern=api?@"^/repos/([\w.-]+)/([\w.-]+)/releases/latest/?$":
    @"^/([\w.-]+)/([\w.-]+?)(?:\.git)?(?:/releases(?:/latest|/tag/[^/]+)?)?/?$";
  var match=Regex.Match(url.AbsolutePath,pattern,RegexOptions.IgnoreCase);
  if(!match.Success||!url.IsDefaultPort)return null;
  string repo=match.Groups[1].Value+"/"+match.Groups[2].Value;
  return new Feed{Github=true,Endpoint=new Uri("https://api.github.com/repos/"+repo+"/releases/latest"),
    Release=new Uri("https://github.com/"+repo+"/releases/latest")};
 }
 static Version ParseRelease(Feed feed,string body){
  string value=body.Trim().TrimStart('\uFEFF');
  if(value.StartsWith("{",StringComparison.Ordinal)){
   FeedData info;
   using(var data=new MemoryStream(Encoding.UTF8.GetBytes(value)))
    info=(FeedData)new DataContractJsonSerializer(typeof(FeedData)).ReadObject(data);
   if(info==null||info.Draft||info.Preview)throw new InvalidDataException();
   value=info.Tag??info.Number;
   if(!feed.Github)feed.Release=SecureAddress(info.Link);
  }
  Version result;
  var m=Regex.Match((value??"").Trim(),@"^[vV]?(\d+\.\d+(?:\.\d+){0,2})(?:\+[0-9a-zA-Z.-]+)?$");
  if(!m.Success||!Version.TryParse(m.Groups[1].Value,out result))throw new InvalidDataException();
  return new Version(result.Major,result.Minor,Math.Max(0,result.Build),Math.Max(0,result.Revision));
 }
 sealed class ReleaseRateLimit:Exception {}
 static async Task<Version> FetchRelease(Feed feed,HttpClient client){
  using(var request=new HttpRequestMessage(HttpMethod.Get,feed.Endpoint)){
   request.Headers.UserAgent.ParseAdd("SoundBuff/"+appVersion.ToString(3));
   if(feed.Github)request.Headers.Accept.ParseAdd("application/vnd.github+json");
   using(var response=await client.SendAsync(request).ConfigureAwait(false)){
    if(response.StatusCode==HttpStatusCode.NotFound)throw new FileNotFoundException();
    if((int)response.StatusCode==429||response.StatusCode==HttpStatusCode.Forbidden&&
       response.Headers.Contains("X-RateLimit-Remaining")&&
       String.Join("",response.Headers.GetValues("X-RateLimit-Remaining"))=="0")throw new ReleaseRateLimit();
    response.EnsureSuccessStatusCode();
    return ParseRelease(feed,await response.Content.ReadAsStringAsync().ConfigureAwait(false));
   }
  }
 }
}
