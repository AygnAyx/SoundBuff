using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Ses {
 sealed class MixIssue {
  internal string Key,Output,Name,Reason,Detail,Summary;
  internal bool Seen;
  internal int Limit;
 }
 // Store device IDs, not RowId (the latter changes with the default output).
 static string Slot(string output,string key){return output+"|"+key;}
 static readonly Dictionary<string,MixIssue> issues=new Dictionary<string,MixIssue>();
 static readonly DispatcherTimer toastTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
 static MixIssue visibleIssue;
 static bool NoticeInUse(string id){
  var toast=UI<Border>(id);
  return toast.IsMouseOver||toast.IsKeyboardFocusWithin;
 }
 static void SetNoticeText(Border toast,string title,string detail){
  AutomationProperties.SetName(toast,title+" · "+detail);
  toast.ToolTip=new TextBlock{Text=detail,MaxWidth=290,TextWrapping=TextWrapping.Wrap};
 }
 static void BindFeedback(){
  toastTimer.Tick+=delegate{if(!NoticeInUse("mixToast"))NextIssue();};
  Btn("mixDismiss").Click+=delegate{NextIssue();};
  Btn("showIssue").Click+=delegate{OpenIssue();};
  UI<StackPanel>("mainVolume").IsVisibleChanged+=delegate{ShowFeedback();};
  w.StateChanged+=delegate{ShowFeedback();};
 }
 static void HideToast(){
  toastTimer.Stop();visibleIssue=null;
  UI<Border>("mixToast").Visibility=Visibility.Collapsed;
 }
 static void NextIssue(){HideToast();ShowFeedback();}
 static SoundSession IssueSession(MixIssue issue){
  return lastSessions.Where(s=>s.Key==issue.Key&&(issue.Output!=null?s.Output==issue.Output:!s.Copied))
   .OrderByDescending(s=>s.Playing).FirstOrDefault();
 }
 static void OpenIssue(){
  var issue=visibleIssue;
  if(issue==null)return;
  var session=IssueSession(issue);
  if(session==null){Btn("showIssue").Visibility=Visibility.Collapsed;return;}
  closedSections.Remove(session.Output);
  ShowApps(true);
  AppRow row;
  if(appRows.TryGetValue(RowId(session.Output,session.Key),out row)){
   w.UpdateLayout();row.root.BringIntoView();
   if(row.assign.IsVisible&&row.assign.IsEnabled)row.assign.Focus();
   else if(row.bar.IsEnabled)row.bar.Focus();
   Notice(issue.Name+" · "+issue.Reason);
   Txt("limitHint").ToolTip=issue.Detail;
  }
 }
 static void ShowFeedback(){
  if(cfg.Paused||w.WindowState==WindowState.Minimized||!UI<StackPanel>("mainVolume").IsVisible||UI<Border>("recordToast").IsVisible){
   if(visibleIssue!=null)HideToast();
   return;
  }
  if(visibleIssue!=null){
   if(issues.ContainsValue(visibleIssue))return;
   HideToast();
  }
  var next=issues.Values.LastOrDefault(i=>!i.Seen);
  if(next==null)return;
  next.Seen=true;visibleIssue=next;
  var toast=UI<Border>("mixToast");
  var show=Btn("showIssue");
  show.Content=T("Göster","Show");
  show.Visibility=next.Key!=null&&IssueSession(next)!=null?Visibility.Visible:Visibility.Collapsed;
  Tip("showIssue",T("Uygulamayı göster · ","Show application · ")+next.Name);
  Tip("mixDismiss",T("Bildirimi kapat","Dismiss notification"));
  string title=next.Reason+" · "+next.Name;
  Txt("mixToastTitle").Text=title;
  Txt("mixToastDetail").Text=next.Summary??next.Detail;
  SetNoticeText(toast,title,next.Detail);
  toast.Visibility=Visibility.Visible;
  toastTimer.Start();
 }
 static void Report(string id,string key,string output,string name,string reason,string detail,string summary=null){
  MixIssue prior;
  if(issues.TryGetValue(id,out prior)&&prior.Reason==reason&&prior.Detail==detail&&prior.Output==output)return;
  issues[id]=new MixIssue{Key=key,Output=output,Name=name,Reason=reason,Detail=detail,Summary=summary};
 }
 static string OutputName(string id){
  var ep=outputs.Find(e=>e.Id==id);
  return ep==null?T("Ses çıkışı","Audio output"):CompactDeviceName(ep);
 }
 static void OutputError(string id,string reason){
  Report("device:"+id,null,id,OutputName(id),T("Ses ayarı uygulanamadı","Volume change failed"),
   reason+"\n"+T("Windows sesini ve aygıtın yükseltme kurulumunu kontrol et.","Check Windows volume and the device’s boost setup."),
   T("Windows sesini ve aygıt kurulumunu kontrol et.","Check Windows volume and device setup."));
  ShowFeedback();
 }
 static string LimitReason(int cap,int app,string output,List<Endpoint> group=null){
  if(cap>=1000)return null;
  string value=P(cap);
  if(cap==app)return T("Uygulama ses sınırı ","App volume is capped at ")+value+".";
  if(group==null){
   var ep=outputs.Find(e=>e.Online&&e.Id==output);
   if(ep==null&&output!=ActiveKey)return T("Ses çıkışı bağlı değil.","The output is offline.");
   int maximum=ep==null?MaxLevel:OutputCap(ep);
   if(cap<maximum)return T("Bu çıkışın genel sesi ","Output volume is ")+value+
    T(". Önce genel sesi yükselt.",". Raise the output volume first.");
   if(!(ep==null?ActiveBoost:OutputBoost(ep)))return T("Bu aygıtta yükseltme etkin değil. En fazla ","Boost is off for this output. Maximum ")+value+".";
  }else if(!group.Any(OutputBoost))return T("Çıkışlarda yükseltme etkin değil. En fazla ","Boost is off for all outputs. Maximum ")+value+".";
  if(cap==cfg.Limit)return T("Genel ses sınırı ","Global volume limit is ")+value+".";
  return (group!=null&&group.Count>1?T("Aygıt sınırlarına göre en fazla ","Maximum across outputs is "):
   T("Aygıtın ses sınırı ","Device volume is capped at "))+value+".";
 }
 static void SetLimitIssue(string key,string output,string title,int requested,int limit,int app){
  string id="cap:"+Slot(output,key);
  if(requested<=limit){issues.Remove(id);return;}
  Report(id,key,output,title,T("Ses sınırına ulaşıldı","Output limit reached"),LimitReason(limit,app,output));
  issues[id].Limit=limit;
 }
 internal sealed partial class AppRow {
  internal readonly Border dot=new Border{Visibility=Visibility.Collapsed};
  bool dotTheme;
  void AddBadge(Border badge,Color color,bool top){
   badge.Width=badge.Height=18;
   badge.Background=Brushes.Transparent;
   badge.HorizontalAlignment=HorizontalAlignment.Left;
   badge.VerticalAlignment=VerticalAlignment.Center;
   int offset=compact?17:26;
   badge.Margin=new Thickness(compact?16:23,top?0:offset,0,top?offset:0);
   var mark=new Border{Width=12,Height=12,CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(1.5),
    Background=new SolidColorBrush(color)};
   mark.SetResourceReference(Border.BorderBrushProperty,"card");badge.Child=mark;
   ToolTipService.SetInitialShowDelay(badge,160);ToolTipService.SetShowDuration(badge,20000);
   root.Children.Add(badge);
  }
  void UpdateDot(SoundSession session){
   string text=null;
   if(session!=null&&!cfg.Paused)foreach(var i in issues.Values){
    if(i.Key!=null&&i.Key!=key||i.Output!=null&&i.Output!=output||i.Output==null&&session.Copied)continue;
    text+=(text==null?"":"\n\n")+i.Reason+"\n"+i.Detail;
   }
   dot.Visibility=text==null?Visibility.Collapsed:Visibility.Visible;
   if((string)dot.Tag==text&&dotTheme==cfg.Light)return;
   dotTheme=cfg.Light;
   dot.Tag=text;AutomationProperties.SetName(dot,text??"");
   dot.ToolTip=text==null?null:new ToolTip{Content=new TextBlock{Text=text,MaxWidth=285,TextWrapping=TextWrapping.Wrap,
    Foreground=BrushOf("ink"),FontSize=13},Background=BrushOf("bg"),BorderBrush=BrushOf("line"),Padding=new Thickness(12)};
  }
 }

 // A meter may sit upstream of an APO. Equal peaks mean "unverified",
 // never proof of bypass. Do not change gain, play a tone or capture PCM.
 sealed class GainCheck {
  internal string Instance;
  internal int Limit,Attempts,Equal,Usable;
  internal bool Done{get{return Attempts>=14||Inconclusive;}}
  internal bool Inconclusive{get{return Equal>=5&&Equal*5>=Usable*4;}}
  internal void Sample(float source,float endpoint,float raw=1){
   if(source<.005f||source>.80f||endpoint<.001f||endpoint>.94f)return;
   Usable++;
   // Windows drivers may meter on either side of the session fader.
   double ratio=endpoint/source;
   if(Math.Abs(ratio-1)<.04||Math.Abs(ratio-raw)<.04)Equal++;
  }
 }
 static readonly Dictionary<string,GainCheck> gainChecks=new Dictionary<string,GainCheck>();
 static void CheckGain(SoundSession s,int limit){
  GainCheck check;
  if(!gainChecks.TryGetValue(s.Output,out check)||check.Instance!=s.Instance||check.Limit!=limit){
   gainChecks[s.Output]=new GainCheck{Instance=s.Instance,Limit=limit};return;
  }
  if(check.Done)return;
  check.Attempts++;
  if(s.Meter==null)return;
  IAudioMeterInformation endpoint=null;
  try{
   endpoint=testing?s.Meter:LevelMeter.Connect("{0.0.0.00000000}."+s.Output);
   float a,b;s.Meter.GetPeakValue(out a);endpoint.GetPeakValue(out b);
   check.Sample(a,b,s.Raw);
  }catch(COMException){}catch(InvalidCastException){}
  finally{if(!testing&&endpoint!=null)Marshal.ReleaseComObject(endpoint);}
  if(check.Inconclusive)
   Report("gain:"+s.Output,s.Key,s.Output,s.Name,T("Yükseltme doğrulanamadı","Boost unverified"),
    T("Ölçüm yükseltmeden önce alınmış olabilir. Uygulamanın ses çıkışını kontrol et.",
     "The meter may be before the boost. Check the app’s output setting."),
    T("Uygulamanın ses çıkışını kontrol et.","Check the app’s output device."));
 }
 static void InspectMix(List<SoundSession> sessions,Dictionary<string,int> limits){
  bool gainChanged=false;
  VerifyMove(sessions);
  foreach(var pair in issues.ToArray()){
   var issue=pair.Value;
   if(issue.Output==null){
    if(!moves.ContainsKey(issue.Key)&&!sessions.Any(s=>s.Key==issue.Key))issues.Remove(pair.Key);
    continue;
   }
   if(pair.Key.StartsWith("session:")){
    if(!sessions.Any(s=>s.Failed&&s.Output==issue.Output&&s.Key==issue.Key))issues.Remove(pair.Key);
   }else if(pair.Key.StartsWith("cap:")){
    int limit;
    int app=AppCap(issue.Key);
    if(!sessions.Any(s=>s.Output==issue.Output&&s.Key==issue.Key)||limits.TryGetValue(issue.Output,out limit)&&
     issue.Limit!=Math.Min(limit,app))issues.Remove(pair.Key);
    else issue.Detail=LimitReason(issue.Limit,app,issue.Output);
   }
  }
  foreach(var s in sessions.Where(x=>x.Failed))
   Report("session:"+Slot(s.Output,s.Key),s.Key,s.Output,s.Name,
    s.Copied?T("Kopya başlatılamadı","Copy failed"):T("Ses ayarı uygulanamadı","Volume change failed"),
    s.Copied?T("Kaynak ve hedef aygıtı kontrol et.","Check the source and destination devices."):
    T("Windows istenen ayarı doğrulamadı. Uygulamanın kendi ses ayarını kontrol et.","Windows did not confirm the change. Check the app’s own volume control."),
    s.Copied?T("Kaynak ve hedef aygıtı kontrol et.","Check the source and destination."):
     T("Uygulamanın ses düzeyini kontrol et.","Check the app’s volume setting."));
  var eligible=new HashSet<string>();
  foreach(var group in sessions.Where(x=>x.Playing&&!x.Muted).GroupBy(x=>x.Output)){
   var s=group.First();int limit;
   if(group.Skip(1).Any()||IsAppPassive(s.Key)||s.Copied||s.Failed||s.Level<125||s.Raw<=0||OutputSilent(s.Output)||
    !limits.TryGetValue(s.Output,out limit)||limit<125||cfg.Paused||!cfg.Integrated)continue;
   eligible.Add(s.Output);
   GainCheck old;
   bool warned=issues.ContainsKey("gain:"+s.Output);
   if(gainChecks.TryGetValue(s.Output,out old)&&(old.Instance!=s.Instance||old.Limit!=limit))issues.Remove("gain:"+s.Output);
   CheckGain(s,limit);
   gainChanged|=warned!=issues.ContainsKey("gain:"+s.Output);
  }
  foreach(var id in gainChecks.Keys.Where(id=>!eligible.Contains(id)).ToArray()){
   gainChecks.Remove(id);gainChanged|=issues.Remove("gain:"+id);
  }
  if(gainChanged){
   if(!dragging)Preview(Level);
   UpdateVolumeLabels();
  }
  ShowFeedback();
 }
}
