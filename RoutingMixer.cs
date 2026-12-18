using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;

partial class Ses {
 static readonly Dictionary<string,ProcessAudio> bridges=new Dictionary<string,ProcessAudio>();
 static readonly Dictionary<string,DateTime> retries=new Dictionary<string,DateTime>();
 static readonly Dictionary<string,DeviceSection> sections=new Dictionary<string,DeviceSection>();
 static readonly HashSet<string> closedSections=new HashSet<string>();
 static HashSet<string> mixErrors=new HashSet<string>();
 static readonly HashSet<string> silentOutputs=new HashSet<string>();
 static bool OutputSilent(string id){return id==ActiveKey?Master.Muted:silentOutputs.Contains(id);}
 static List<Endpoint> MixOutputs(){
  var list=outputs.Where(x=>x.Online).OrderByDescending(x=>x.Id==ActiveKey).ToList();
  if(testing&&!list.Any(e=>e.Id==ActiveKey))list.Insert(0,new Endpoint{Id=ActiveKey,Name="Speakers",Online=true});
  return list;
 }
 static string RowId(string output,string key){return output==ActiveKey?key:output+"|"+key;}
 static string ScopeFor(string id){return cfg.ShareApps?"*":id;}
 static void StopCopies(){
  foreach(var b in bridges.Values)b.Dispose();
  bridges.Clear();retries.Clear();
 }
 static AppRoute RouteFor(string key){return cfg.AppRoutes.Find(r=>r.Key==key);}
 static void AppendCopies(List<SoundSession> sessions){
  var wanted=new HashSet<string>();
  var online=MixOutputs();
  foreach(var rule in cfg.AppRoutes){
   var sources=sessions.Where(s=>s.Key==rule.Key&&!s.Copied&&s.Pid!=0).ToList();
   var playing=sources.Where(s=>s.Playing).GroupBy(s=>s.Pid).Select(g=>g.First()).ToList();
   if(sources.Count==0)continue;
   if(!testing&&playing.Count>1){
    var roots=SessionAudio.AudioRoots(playing);
    playing.RemoveAll(s=>!roots.Contains(s.Pid));
   }
   foreach(string id in rule.Copies.Distinct()){
    if(!online.Any(e=>e.Id==id)||mixErrors.Contains(id)||sources.Any(s=>s.Output==id&&s.Playing))continue;
    var source=playing.FirstOrDefault()??sources[0];
    if(playing.Count==0&&source.Output==id)continue;
    var pref=cfg.AppLevels.Find(p=>p.Output==ScopeFor(id)&&p.Key==rule.Key);
    int cap=MixLimit(id);
    int level=pref==null?cap:Math.Min(cap,pref.Level);
    bool muted=pref!=null&&pref.Muted==true;
    var copy=new SoundSession{Key=source.Key,Path=source.Path,Name=source.Name,Level=level,Output=id,
     Instance="copy/"+id+"/"+source.Key,Muted=muted,Copied=true,Playing=playing.Count!=0};
    copy.SourceSilent=playing.Count!=0&&playing.All(s=>s.Muted||OutputSilent(s.Output));
    sessions.Add(copy);
    foreach(var original in playing){
     string slot=original.Pid+"/"+id+"/"+rule.Key;
     if(!wanted.Add(slot)||testing)continue;
     ProcessAudio bridge;
     float scalar=original.Muted||muted||OutputSilent(original.Output)||cap<=0?0:level/(float)cap;
     if(bridges.TryGetValue(slot,out bridge)&&bridge.Failed){
      DateTime retry;
      if(!retries.TryGetValue(slot,out retry))retries[slot]=DateTime.UtcNow.AddSeconds(6);
      else if(DateTime.UtcNow>=retry){bridge.Dispose();bridges.Remove(slot);retries.Remove(slot);bridge=null;}
     }
     if(bridge==null)bridges[slot]=bridge=new ProcessAudio(original.Pid,id,rule.Key,scalar);
     bridge.Gain=scalar;
     copy.Failed|=bridge.Failed;copy.Pending|=!bridge.Ready;
    }
   }
  }
  foreach(string slot in bridges.Keys.Except(wanted).ToArray()){
   bridges[slot].Dispose();bridges.Remove(slot);retries.Remove(slot);
  }
 }
 static bool SetCopies(string key,string name,IEnumerable<string> ids){
  var next=new AppRoute{Key=key,Name=name,Copies=ids.Distinct().ToList()};
  var old=RouteFor(key);
  if(old!=null)cfg.AppRoutes.Remove(old);
  if(next.Copies.Count!=0)cfg.AppRoutes.Add(next);
  if(!TryPersist()){
   cfg.AppRoutes.Remove(next);
   if(old!=null)cfg.AppRoutes.Add(old);
   return false;
  }
  return true;
 }
 static string routeNotice;
 static DateTime noticeUntil;
 static void Notice(string message){
  routeNotice=message;noticeUntil=DateTime.UtcNow.AddSeconds(5);
  Txt("limitHint").Text=message;Txt("limitHint").ToolTip=message;
 }
 static void Assign(string key,string name,string source,string destination,bool copy){
  if(cfg.Paused||key=="system")return;
  if(!String.IsNullOrEmpty(destination)&&!MixOutputs().Any(e=>e.Id==destination)){
   Notice(T("Aygıt bağlantısı kesildi.","Device disconnected."));return;
  }
  try{
   var route=RouteFor(key);
   var targets=route==null?new List<string>():route.Copies.ToList();
   if(!testing&&cfg.Warn&&destination!=""&&(!copy||!targets.Contains(destination))&&MixLimit(destination)>200){
    if(MessageBox.Show(w,name+" · "+P(MixLimit(destination))+"\n"+T("Yüksek sesli çıkışa devam edilsin mi?","Continue with this loud output?"),
     "SoundBuff",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   }
   if(copy){
    if(destination=="")targets.Clear();
    else if(!targets.Remove(destination)&&destination!=source)targets.Add(destination);
    if(!SetCopies(key,name,targets))return;
    Notice(targets.Count==0?T("Kopyalama kapatıldı.","Mirroring stopped."):
     T("Ek çıkış sayısı · ","Additional outputs · ")+targets.Count);
   }else{
    if(!testing){
     var processes=lastSessions.Where(s=>s.Key==key&&!s.Copied&&s.Pid>0)
      .Select(s=>s.Pid).Distinct().Where(pid=>SessionAudio.Matches(pid,key)).ToArray();
     if(processes.Length==0){Notice(T("Uygulamayı açıp ses oynatın.","Play audio in the app first."));return;}
     AppOutputPolicy.Move(processes,destination);
    }
    if(route!=null&&!SetCopies(key,name,new string[0]))return;
    Notice(T("Çıkış atandı. Gerekirse uygulamayı yeniden açın.","Output assigned. Reopen the app if needed."));
   }
   if(destination!="")closedSections.Remove(destination);
   PollMixer();
  }catch(Exception ex){
   Notice(T("Atama yapılamadı. Windows ses ayarlarını kontrol edin.","Could not assign. Check Windows sound settings."));
   Txt("limitHint").ToolTip=ex.Message;
  }
 }
 sealed class DeviceSection {
  internal readonly StackPanel rows=new StackPanel();
  internal readonly Button header=new Button{Height=38,Margin=new Thickness(0,0,7,0),Padding=new Thickness(10,0,11,0),HorizontalContentAlignment=HorizontalAlignment.Stretch};
  internal readonly StackPanel body=new StackPanel();
  readonly TextBlock label=new TextBlock{FontSize=13,Margin=new Thickness(25,0,76,0),TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
  readonly TextBlock count=new TextBlock{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,22,0),FontSize=12,VerticalAlignment=VerticalAlignment.Center};
  readonly TextBlock arrow=Glyph("");
  readonly TextBlock mark=Glyph("");
  readonly TextBlock empty=new TextBlock{Margin=new Thickness(0,10,7,6),TextAlignment=TextAlignment.Center,FontSize=12};
  readonly string id;
  internal DeviceSection(string output){
   id=output;
   mark.HorizontalAlignment=HorizontalAlignment.Left;mark.FontSize=16;
   arrow.HorizontalAlignment=HorizontalAlignment.Right;arrow.FontSize=11;
   var face=new Grid();
   face.Children.Add(mark);face.Children.Add(label);face.Children.Add(count);face.Children.Add(arrow);
   header.Content=face;header.Click+=delegate{
    if(!closedSections.Remove(id))closedSections.Add(id);
    Expand();
   };
   body.Children.Add(header);body.Children.Add(rows);rows.Children.Add(empty);
   empty.SetResourceReference(TextBlock.ForegroundProperty,"sub");
  }
  void Expand(){
   bool open=!closedSections.Contains(id);
   arrow.Text=open?"\uE70D":"\uE76C";
   rows.Visibility=open?Visibility.Visible:Visibility.Collapsed;
  }
  internal void Update(Endpoint e,int size,int index,bool error){
   body.Margin=new Thickness(0,index==0?4:9,0,4);
   label.Text=CompactDeviceName(e);header.ToolTip=DisplayName(e);
   count.Text=(id==ActiveKey?T("Genel","Main")+" · ":"")+size;
   mark.Text=OutputGlyph(e);
   Pick(header,id==ActiveKey);Expand();
   empty.Text=error?T("Çıkış okunamadı. Yeniden deneniyor.","Could not read output. Retrying."):T("Etkin uygulama yok","No active apps");
   empty.Visibility=size==0?Visibility.Visible:Visibility.Collapsed;
   AutomationProperties.SetName(header,label.Text+" · "+count.Text);
  }
 }
 static void PlaceAt(StackPanel host,FrameworkElement item,int index){
  if(item.Parent==host&&host.Children.IndexOf(item)==index)return;
  var parent=item.Parent as Panel;if(parent!=null)parent.Children.Remove(item);
  host.Children.Insert(index,item);
 }
 static void RenderMix(List<SoundSession> sessions,bool failed){
  if(routeNotice!=null&&DateTime.UtcNow>=noticeUntil){routeNotice=null;generalRow.UpdateGeneral();}
  var host=UI<StackPanel>("appRows");
  var live=UI<StackPanel>("liveRows");
  var past=UI<StackPanel>("historyRows");
  var devices=MixOutputs();
  var used=new HashSet<string>();
  var active=new HashSet<string>(sessions.Where(s=>s.Playing&&!s.Copied&&s.Key!="system").Select(s=>s.Key));
  var shown=new HashSet<string>();
  foreach(string removed in sections.Keys.Where(k=>!devices.Any(e=>e.Id==k)).ToArray()){
   live.Children.Remove(sections[removed].body);sections.Remove(removed);
  }
  int total=0;
  for(int i=0;i<devices.Count;i++){
   var ep=devices[i];
   DeviceSection group;
   if(!sections.TryGetValue(ep.Id,out group))sections[ep.Id]=group=new DeviceSection(ep.Id);
   PlaceAt(live,group.body,i);
   var rows=sessions.Where(s=>s.Output==ep.Id&&(s.Playing||s.Copied||!active.Contains(s.Key)))
    .GroupBy(s=>s.Key).Select(g=>g.OrderByDescending(s=>s.Playing).ThenByDescending(s=>s.Copied).First())
    .OrderBy(s=>s.Key=="system"?2:s.Playing?0:1).ThenBy(s=>s.Name).ToList();
   group.Update(ep,rows.Count,i,mixErrors.Contains(ep.Id));
   int index=0;
   foreach(var s in rows){
    string key=RowId(ep.Id,s.Key);
    shown.Add(s.Key);used.Add(key);
    AppRow row;
    if(!appRows.TryGetValue(key,out row))appRows[key]=row=new AppRow(s.Key);
    PlaceAt(group.rows,row.root,index);
    row.separator.Visibility=index++==0?Visibility.Collapsed:Visibility.Visible;
    row.Update(s,cfg.AppLevels.Find(r=>r.Key==s.Key&&r.Output==ScopeFor(ep.Id)));
    total++;
   }
  }
  int oldCount=0;
  foreach(var r in cfg.AppLevels.Where(r=>r.Output==MixScope&&!shown.Contains(r.Key)).Reverse()){
   if(!used.Add(r.Key))continue;
   AppRow row;
   if(!appRows.TryGetValue(r.Key,out row))appRows[r.Key]=row=new AppRow(r.Key);
   PlaceAt(past,row.root,oldCount);
   row.separator.Visibility=oldCount++==0?Visibility.Collapsed:Visibility.Visible;
   row.Update(null,r);
  }
  foreach(var key in appRows.Keys.Except(used).ToArray()){
   var item=appRows[key].root;var parent=item.Parent as Panel;
   if(parent!=null)parent.Children.Remove(item);appRows.Remove(key);
  }
  ShowHistory(oldCount);
  UI<Grid>("historyHeading").Visibility=oldCount>0?Visibility.Visible:Visibility.Collapsed;
  var empty=Txt("appEmpty");
  empty.Text=devices.Count==0?T("Ses çıkışı bulunamadı.","No audio output."):
   failed?T("Uygulamalar okunamadı. Yeniden deneniyor.","Could not read sessions. Retrying."):
   total==0&&oldCount==0?T("Uygulama listesi için ses oynatın.","Play audio to see apps."):"";
  empty.Visibility=empty.Text==""?Visibility.Collapsed:Visibility.Visible;
  host.IsEnabled=!cfg.Paused&&devices.Count>0;
  host.Opacity=host.IsEnabled?1:.5;
 }
}
