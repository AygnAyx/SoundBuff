using System;
using System.IO;
using System.IO.Pipes;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

partial class Ses {
 const string ChromeRegistry=@"Software\Google\Chrome\NativeMessagingHosts\com.soundbuff.tabs";
 const string ChromeOrigin="chrome-extension://"+ChromeExtensionId+"/";
 static string BridgeFolder{get{return Path.Combine(Path.GetDirectoryName(prefs),"Chrome");}}
 static string BridgeManifest{get{return Path.Combine(BridgeFolder,"com.soundbuff.tabs.json");}}
 static void RegisterChrome(bool enable){
  using(var key=Registry.CurrentUser.OpenSubKey(ChromeRegistry)){
   string prior=key==null?null:key.GetValue("") as string;
   if(!String.IsNullOrEmpty(prior)&&!String.Equals(prior,BridgeManifest,StringComparison.OrdinalIgnoreCase)){
    if(!enable)return;
    throw new IOException(T("Başka bir SoundBuff bağlantısı kayıtlı.","Another SoundBuff bridge is registered."));
   }
   if(!enable&&prior==null)return;
  }
  if(!enable){Registry.CurrentUser.DeleteSubKey(ChromeRegistry,false);return;}
  Directory.CreateDirectory(BridgeFolder);
  var asm=typeof(Ses).Assembly;
  string host=Path.Combine(BridgeFolder,"SoundBuffBridge."+asm.GetName().Version+".exe");
  using(var input=asm.GetManifestResourceStream("SoundBuffBridge.exe"))
  using(var bytes=new MemoryStream()){
   input.CopyTo(bytes);
   if(!File.Exists(host)||!bytes.ToArray().SequenceEqual(File.ReadAllBytes(host)))File.WriteAllBytes(host,bytes.ToArray());
  }
  string manifest=new JavaScriptSerializer().Serialize(new {name="com.soundbuff.tabs",description="SoundBuff",path=host,type="stdio",allowed_origins=new[]{ChromeOrigin}});
  File.WriteAllText(BridgeManifest,manifest,new UTF8Encoding(false));
  using(var key=Registry.CurrentUser.CreateSubKey(ChromeRegistry))key.SetValue("",BridgeManifest);
 }
 static string chromeError;
 public class ChromeItem {public int id,level,cap;public string host,title;public bool mute,unlinked,direct,audible,recording;}
 public class ChromeState {public ChromeItem[] tabs;public int master;public bool muted{get;set;} public bool active{get;set;} public bool open{get;set;} public bool watch{get;set;}}
 static ChromeState browser;
 static bool ChromeConnected{get{return browser!=null&&cfg.ChromeEnabled;}}
 static bool ChromeExpanded=true;
 static DateTime watchUntil,nextTabPoll;
 static bool WatchingApps{get{return ChromeConnected&&DateTime.UtcNow<watchUntil;}}
 static string lastShare,chromeSignature;
 static NamedPipeServerStream chromePipe;
 static BlockingCollection<string> chromeSend;
 static int chromeGeneration;
 static readonly object chromeLock=new object();
 static void StartChrome(){
  if(testing||!cfg.ChromeEnabled)return;
  chromeError=null;
  try{
   RegisterChrome(true);
   ListenChrome();
  }catch(Exception ex){chromeError=ex.Message;}
  ChromeStatus();
 }
 static void ListenChrome(){
  int generation=Interlocked.Increment(ref chromeGeneration);
  new Thread(delegate(){ServeChrome(generation);}){IsBackground=true}.Start();
 }
 static void StopChrome(bool unregister){
  Interlocked.Increment(ref chromeGeneration);
  lock(chromeLock){if(chromePipe!=null)chromePipe.Dispose();chromePipe=null;}
  chromeSend=null;browser=null;chromeError=null;
  if(unregister){
   PaintChrome();
   try{RegisterChrome(false);}catch(Exception ex){chromeError=ex.Message;}
  }
 }
 static void ServeChrome(int generation){
  var sid=WindowsIdentity.GetCurrent().User;
  var acl=new PipeSecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.AddAccessRule(new PipeAccessRule(sid,PipeAccessRights.FullControl,AccessControlType.Allow));
  while(generation==Thread.VolatileRead(ref chromeGeneration)){
   var messages=new BlockingCollection<string>(128);
   try{
    using(var pipe=new NamedPipeServerStream((testing?"SoundBuff.TestTabs2.":"SoundBuff.Tabs2.")+sid.Value,PipeDirection.InOut,1,
     PipeTransmissionMode.Byte,PipeOptions.Asynchronous,8192,8192,acl)){
     lock(chromeLock){if(generation!=chromeGeneration)return;chromePipe=pipe;}
     pipe.WaitForConnection();
     var reader=new StreamReader(pipe,Encoding.UTF8);
     new Thread(delegate(){
      try{
       var writer=new StreamWriter(pipe,new UTF8Encoding(false)){AutoFlush=true};
       foreach(string json in messages.GetConsumingEnumerable())writer.WriteLine(json);
      }catch(IOException){pipe.Dispose();}catch(ObjectDisposedException){}
     }){IsBackground=true}.Start();
     for(;;){
      string line=reader.ReadLine();
      if(line==null||line.Length>1048576)break;
      var state=ParseChrome(line);
      if(state==null)continue;
      w.Dispatcher.Invoke(new Action(delegate{
       if(generation!=chromeGeneration||exiting)return;
       if(state.watch){
        if(!WatchingApps)lastShare=null;
        watchUntil=DateTime.UtcNow.AddSeconds(4);return;
       }
       if(state.open){if(ChromeConnected){Open();Page(false);ShowApps(true);}return;}
       if(chromeSend!=messages)lastShare=null;
       browser=state;chromeSend=messages;chromeKnown=true;
       PaintChrome();ChromeStatus();
      }));
     }
    }
   }catch(Exception){Thread.Sleep(400);}
   finally{
    messages.CompleteAdding();
    if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(delegate{
     if(chromeSend==messages){chromeSend=null;browser=null;PaintChrome();ChromeStatus();}
    }));
   }
  }
 }
 static ChromeState ParseChrome(string json){
  if(!json.StartsWith("{\"tabs\":[",StringComparison.Ordinal))return null;
  var state=new JavaScriptSerializer{RecursionLimit=8}.Deserialize<ChromeState>(json);
  if(state==null||state.tabs==null||state.master<0||state.master>(state.active?500:100))return null;
  state.tabs=state.tabs.Where(t=>t!=null&&t.id>0&&!String.IsNullOrWhiteSpace(t.host)&&t.host.Length<=255&&
    t.cap>=1&&t.cap<=(t.unlinked?100:state.active?500:100)&&t.level>=0&&t.level<=t.cap).Take(128).ToArray();
  return state;
 }
 static void ChromeCommand(object command){
  if(chromeSend==null)return;
  try{chromeSend.TryAdd(new JavaScriptSerializer().Serialize(command));}catch(InvalidOperationException){}
 }
 static bool IsChrome(SoundSession s){
  return s!=null&&!s.Copied&&((s.Path??"").EndsWith(@"\chrome.exe",StringComparison.OrdinalIgnoreCase)||
   (s.Key??"").EndsWith(@"\chrome.exe",StringComparison.OrdinalIgnoreCase)||String.Equals(s.Path,"chrome.exe",StringComparison.OrdinalIgnoreCase));
 }
 static bool LinkedChrome(SoundSession s){
  return ChromeConnected&&browser.tabs.Any(t=>!t.unlinked)&&IsChrome(s)&&!IsAppPassive(s.Key);
 }
 static string WindowsSnapshot(IEnumerable<SoundSession> sessions){
  var apps=sessions.Where(s=>s.Playing&&!s.Failed&&!s.Copied&&!IsChrome(s)&&s.Key!="system"&&!String.IsNullOrWhiteSpace(s.Name))
   .GroupBy(s=>s.Key).Select(g=>g.OrderByDescending(s=>s.Level).First()).OrderBy(s=>s.Name).Take(128)
   .Select(s=>new {name=s.Name.Substring(0,Math.Min(s.Name.Length,120)),level=DisplayVolume(Math.Max(0,s.Level)),muted=s.Muted||s.SourceSilent});
  return new JavaScriptSerializer().Serialize(new {apps=apps.ToArray()});
 }
 static void ShareWindows(List<SoundSession> sessions){
  if(!WatchingApps)return;
  var json=WindowsSnapshot(sessions);
  if(json!=lastShare&&chromeSend!=null)try{if(chromeSend.TryAdd(json))lastShare=json;}catch(InvalidOperationException){}
 }
 static void SendMaster(int level,bool? mute){
  if(!ChromeConnected||cfg.Paused)return;
  ChromeCommand(new {master=Math.Min(browser.active?500:100,Math.Max(0,level)),muted=mute??browser.muted});
 }
 static void PollChromeTabs(){
  if(!ChromeConnected||DateTime.UtcNow<nextTabPoll)return;
  nextTabPoll=DateTime.UtcNow.AddSeconds(2);ChromeCommand(new{watchTabs=true});
 }
 static void PaintChrome(){
  var panel=UI<StackPanel>("chromeRows");
  if(ChromeConnected&&panel.IsMouseCaptureWithin)return;
  string signature=ChromeConnected?new JavaScriptSerializer().Serialize(new{browser,ChromeExpanded,cfg.Paused,cfg.Light,cfg.English}):"";
  if(signature==chromeSignature)return;
  chromeSignature=signature;panel.Children.Clear();
  if(!ChromeConnected)return;
  var contents=new StackPanel();
  panel.Children.Add(new Border{CornerRadius=new CornerRadius(15),Background=BrushOf("card"),Padding=new Thickness(12,9,12,5),Margin=new Thickness(0,0,0,10),Child=contents});
  var title=new Grid();
  title.Children.Add(new TextBlock{Text="Google Chrome",FontWeight=FontWeights.SemiBold,FontSize=14,VerticalAlignment=VerticalAlignment.Center,Foreground=BrushOf("accent")});
  title.Children.Add(new TextBlock{Text=browser.tabs.Count(t=>t.audible)+T(" sesli · "," audible · ")+browser.tabs.Length+T(" sekme"," tabs")+(ChromeExpanded?"   ⌃":"   ⌄"),HorizontalAlignment=HorizontalAlignment.Right,Foreground=BrushOf("sub"),VerticalAlignment=VerticalAlignment.Center});
  var header=new Button{Content=title,Height=31,Background=BrushOf("tint"),HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(10,0,10,0)};
  header.Click+=delegate{ChromeExpanded=!ChromeExpanded;PaintChrome();};contents.Children.Add(header);
  AddChromeSlider(contents,new ChromeItem{title=T("Chrome genel sesi","Chrome volume"),level=browser.master,cap=browser.active?500:100,mute=browser.muted});
  if(!ChromeExpanded)return;
  if(browser.tabs.Length==0)contents.Children.Add(new TextBlock{Text=T("Sesini ayarlamak için sekmede SoundBuff’ı aç.","Open SoundBuff on a tab to control its audio."),Foreground=BrushOf("sub"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6,0,0,9)});
  foreach(var t in browser.tabs.OrderByDescending(t=>t.audible).ThenBy(t=>t.unlinked))AddChromeSlider(contents,t);
 }
 static void AddChromeSlider(StackPanel panel,ChromeItem t){
  bool main=t.id==0;
  var grid=new Grid{Margin=new Thickness(main?5:19,5,3,3),IsEnabled=!cfg.Paused};
  grid.ColumnDefinitions.Add(new ColumnDefinition());
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(53)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(38)});
  var channel=new StackPanel();
  var name=String.IsNullOrWhiteSpace(t.title)?t.host:t.title;
  var caption=(t.audible?"♪  ":"")+(t.recording?"●  ":"")+name;
  string status=t.unlinked?(t.direct?T("Oynatıcı sesi","Player volume"):T("Ses algılandı · Bağlanmamış","Audio detected · Not linked")):T("Bağlı sekme","Linked tab");
  channel.Children.Add(new TextBlock{Text=caption,FontSize=main?13:12,Foreground=BrushOf(t.recording?"warn":t.audible?"accent":"ink"),TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=main?name:name+"\n"+t.host+" · "+status});
  var slider=new Slider{Height=24,Minimum=0,Maximum=200,Value=t.level<=100?t.level:100+(t.level-100)/4.0,
    Template=(ControlTemplate)w.FindResource("appSlider"),
    IsMoveToPointEnabled=true,Cursor=Cursors.Hand,SmallChange=1,IsEnabled=main||t.direct||!t.unlinked&&browser.master>0};
  if(t.unlinked)slider.Maximum=100;
  slider.ToolTip=main?name:status;
  System.Windows.Automation.AutomationProperties.SetName(slider,name);
  channel.Children.Add(slider);
  var percent=new TextBlock{Text=t.unlinked&&!t.direct?"—":PercentText(t.level),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var mute=new Button{Content=t.mute?"\uE74F":"\uE767",FontFamily=new FontFamily("Segoe MDL2 Assets"),Height=32,FontSize=15,ToolTip=t.mute?T("Sesi aç","Unmute"):T("Sessize al","Mute"),Foreground=BrushOf(t.mute?"accent":"ink")};
  Grid.SetColumn(percent,1);Grid.SetColumn(mute,2);
  grid.Children.Add(channel);grid.Children.Add(percent);grid.Children.Add(mute);panel.Children.Add(grid);
  Func<int> level=()=>Math.Min(t.cap,(int)Math.Round(slider.Value<=100?slider.Value:100+4*(slider.Value-100)));
  Action paint=delegate{int n=level();percent.Text=t.unlinked&&!t.direct?"—":PercentText(n);percent.Foreground=t.unlinked&&!t.direct?BrushOf("sub"):new SolidColorBrush(ReadingColor(n<=100?n:BoostRaw(n)));PaintLevelPalette(slider,n<=100?n:BoostRaw(n));};
  paint();slider.SizeChanged+=delegate{paint();};slider.ValueChanged+=delegate{paint();};
  Action commit=delegate{
   int next=level();
   if(slider.IsEnabled&&next!=t.level&&ConfirmLevel(next>100?BoostRaw(next):next,next>t.level)){
    if(main)SendMaster(next,null);else ChromeCommand(new{id=t.id,host=t.host,level=next});
   }
   chromeSignature=null;
  };
  slider.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{commit();}),true);
  slider.KeyUp+=delegate{commit();};
  slider.PreviewMouseWheel+=(sender,e)=>{if(!slider.IsEnabled)return;e.Handled=true;int n=Math.Max(0,Math.Min(t.cap,level()+Math.Sign(e.Delta)*cfg.Step));slider.Value=n<=100?n:100+(n-100)/4.0;commit();};
  slider.LostMouseCapture+=delegate{
   w.Dispatcher.BeginInvoke(new Action(PaintChrome),System.Windows.Threading.DispatcherPriority.Background);
  };
  mute.Click+=delegate{
   if(t.mute&&t.level>100&&!ConfirmLevel(BoostRaw(t.level),true))return;
   if(main)SendMaster(t.level,!t.mute);else ChromeCommand(new{id=t.id,host=t.host,mute=!t.mute});
  };
 }
 static void CheckChrome(){
  var state=ParseChrome("{\"tabs\":[{\"id\":5,\"host\":\"example.org\",\"cap\":500,\"level\":200},{\"id\":-1}],\"active\":true,\"master\":150}");
  Assert(state.tabs.Length==1&&state.master==150,"Chrome snapshot");
  Assert(ParseChrome("{\"tabs\":[],\"master\":501}")==null,"Chrome maximum");
  var json=WindowsSnapshot(new[]{new SoundSession{Playing=true,Key="exe:chrome",Path=@"C:\App\Chrome.exe",Name="Chrome"},
   new SoundSession{Playing=true,Key="exe:test",Name="Music",Level=550},new SoundSession{Playing=false,Name="Other"}});
  Assert(json.Contains("Music")&&json.Contains("300")&&!json.Contains("Other")&&!json.Contains("Chrome")&&!json.Contains("exe:"),"Chrome privacy");
 }
}
