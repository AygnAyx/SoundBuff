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
   if(IsAppPassive(rule.Key))continue;
   var sources=sessions.Where(s=>s.Key==rule.Key&&!s.Copied&&s.Pid!=0).ToList();
   var playing=sources.Where(s=>s.Playing).GroupBy(s=>s.Pid).Select(g=>g.First()).ToList();
   if(sources.Count==0)continue;
   if(!testing&&playing.Count>1){
    var roots=SessionAudio.AudioRoots(playing);
    playing.RemoveAll(s=>!roots.Contains(s.Pid));
   }
   var tone=cfg.CopyProfiles.Find(p=>p.Key==rule.Key);
   var effects=tone==null?null:tone.Options();
   foreach(string id in rule.Copies.Distinct()){
    if(!online.Any(e=>e.Id==id)||mixErrors.Contains(id)||sources.Any(s=>s.Output==id&&s.Playing))continue;
    var source=playing.FirstOrDefault()??sources[0];
    if(playing.Count==0&&source.Output==id)continue;
    var pref=cfg.AppLevels.Find(p=>p.Output==ScopeFor(id)&&p.Key==rule.Key);
    int cap=MixLimit(id);
    int maximum=Math.Min(cap,AppCap(rule.Key));
    int level=pref==null?maximum:Math.Min(maximum,pref.Target);
    bool muted=pref!=null&&pref.Muted==true;
    var copy=new SoundSession{Key=source.Key,Path=source.Path,Name=source.Name,Level=level,Output=id,
     Instance="copy/"+id+"/"+source.Key,Muted=muted,Copied=true,Playing=playing.Count!=0};
    copy.SourceSilent=playing.Count!=0&&playing.All(s=>s.Muted||s.Level<=0||OutputSilent(s.Output));
    sessions.Add(copy);
    foreach(var original in playing){
     string slot=original.Pid+"/"+id+"/"+rule.Key;
     if(!wanted.Add(slot)||testing)continue;
     ProcessAudio bridge;
     float scalar=original.Muted||original.Level<=0||muted||OutputSilent(original.Output)||cap<=0?0:level/(float)cap;
     if(bridges.TryGetValue(slot,out bridge)&&bridge.Failed){
      DateTime retry;
      if(!retries.TryGetValue(slot,out retry))retries[slot]=DateTime.UtcNow.AddSeconds(6);
      else if(DateTime.UtcNow>=retry){bridge.Dispose();bridges.Remove(slot);retries.Remove(slot);bridge=null;}
     }
     if(bridge==null)bridges[slot]=bridge=new ProcessAudio(original.Pid,id,rule.Key,scalar,effects);
     bridge.Effects=effects;bridge.Gain=scalar;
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
 static string DestinationTarget(AppDestination preference){
  return outputs.Any(e=>e.Online&&e.Id==preference.Device)?preference.Device:"";
 }
 static bool ChooseAppDestination(string key,string name,string device){
  if(cfg.Paused||key=="system"||IsAppPassive(key))return false;
  if(!testing&&cfg.Warn&&MixLimit(device==""?ActiveKey:device)>200&&
   MessageBox.Show(w,name+" · "+P(MixLimit(device==""?ActiveKey:device))+"\n"+
    T("Yüksek sesli çıkışa devam edilsin mi?","Continue with this loud output?"),"SoundBuff",
    MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
  var previous=cfg.AppDestinations.Find(x=>x.Key==key);
  var choice=new AppDestination{Key=key,Name=name,Device=device,DeviceName=device==""?"":OutputName(device)};
  if(previous!=null)cfg.AppDestinations.Remove(previous);
  cfg.AppDestinations.Add(choice);
  if(!TryPersist()){
   cfg.AppDestinations.Remove(choice);if(previous!=null)cfg.AppDestinations.Add(previous);return false;
  }
  issues.Remove("move:"+key);moves.Remove(key);
  if(testing)FollowAppDestinations(lastSessions);
  else PollMixer(allApps:true);
  return true;
 }
 // Re-evaluate only for new processes and connection changes. Do not keep
 // writing a policy when an application overrides the Windows output.
 static void FollowAppDestinations(List<SoundSession> sessions){
  foreach(var pref in cfg.AppDestinations){
   if(String.IsNullOrEmpty(pref.Key)||pref.Key=="system"||IsAppPassive(pref.Key))continue;
   var group=sessions.Where(s=>!s.Copied&&s.Key==pref.Key&&s.Pid>0).ToList();
   if(group.Count==0){if(mixErrors.Count==0)pref.Observed=null;continue;}
   string target=DestinationTarget(pref);
   var ids=group.Select(s=>s.Pid).Distinct().OrderBy(id=>id).ToArray();
   bool playing=group.Any(s=>s.Playing);
   string fingerprint=target+"|"+String.Join(",",ids);
   if(pref.Observed==fingerprint||!playing&&pref.Observed==fingerprint+"|idle")continue;
   try{
    if(!testing){
     var valid=ids.Where(pid=>SessionAudio.Matches(pid,pref.Key)).ToArray();
     if(valid.Length!=ids.Length)continue;
     var path=AppOutputPolicy.DevicePath(target);
     var changes=valid.Where(pid=>!String.Equals(AppOutputPolicy.Current(pid),path,StringComparison.OrdinalIgnoreCase)).ToArray();
     if(changes.Length!=0)AppOutputPolicy.Move(changes,target);
    }
    pref.Observed=playing?fingerprint:fingerprint+"|idle";
    issues.Remove("move:"+pref.Key);
    moves.Remove(pref.Key);
    if(playing&&!OnRequestedOutput(sessions,pref.Key,target==""?ActiveKey:target))
     moves[pref.Key]=new MoveCheck{Target=target,Name=pref.Name,Deadline=DateTime.UtcNow.AddSeconds(3)};
   }catch(Exception){
    pref.Observed=fingerprint;
    MoveError(pref.Key,pref.Name,T("Windows uygulamanın çıkış tercihini kabul etmedi. Aygıtı yeniden seç.","Windows rejected the app output. Select the device again."));
   }
  }
 }
 sealed class MoveCheck {
  internal string Target,Name;
  internal DateTime Deadline;
  internal int Hits;
 }
 static readonly Dictionary<string,MoveCheck> moves=new Dictionary<string,MoveCheck>();
 static void MoveError(string key,string name,string detail){
  moves.Remove(key);
  Report("move:"+key,key,null,name,T("Taşıma uygulanamadı","Move failed"),detail);
  Notice(detail);ShowFeedback();
 }
 static bool OnRequestedOutput(IEnumerable<SoundSession> sessions,string key,string target){
  var live=sessions.Where(s=>s.Key==key&&s.Playing&&!s.Copied).ToList();
  return live.Count>0&&live.All(s=>s.Output==target);
 }
 static void VerifyMove(List<SoundSession> sessions){
  foreach(var pair in moves.ToArray()){
   string key=pair.Key,id="move:"+key;
   var move=pair.Value;
   string target=move.Target==""?ActiveKey:move.Target;
   if(mixErrors.Count==0&&OnRequestedOutput(sessions,key,target)){
    if(++move.Hits<2)continue;
    moves.Remove(key);issues.Remove(id);
    if(sessions.Any(s=>s.Playing&&!s.Copied&&s.Key==key&&s.Level>AppCap(key)))
     Notice(move.Name+" · "+T("Taşındı. Ses sınırı uygulanamadı, tekrar denenecek.","Moved. Volume limit failed, retrying."));
    else if(sessions.Any(s=>s.Playing&&!s.Copied&&s.Key==key&&(s.Muted||s.Level==0||OutputSilent(s.Output))))
     Notice(move.Name+" · "+T("Taşındı. Hedefte ses kapalı veya %0.","Moved. Destination is muted or at 0%."));
    else Notice(move.Name+" · "+T("Ses seçilen çıkışa taşındı.","Audio moved to the selected output."));
    continue;
   }
   move.Hits=0;
   if(DateTime.UtcNow<move.Deadline)continue;
   var source=sessions.Find(s=>s.Key==key&&s.Playing&&!s.Copied&&s.Output!=target);
   string reason=source==null?T("Taşıma doğrulanamadı","Move unverified"):T("Ses taşınmadı","Audio did not move");
   string detail=source==null?(mixErrors.Count>0?T("Ses çıkışı okunamadı. Tekrar denenecek.","Cannot read the output. Retrying."):
    T("Oynatma başlayınca çıkış kontrol edilecek.","The output will be checked once playback starts.")):
    T("Ses hâlâ ","Audio is still on ")+OutputName(source.Output)+T(" çıkışında. Hedef ",". Target ")+OutputName(target)+
    T(". Uygulamanın çıkış seçimini kontrol et veya oynatmayı yeniden başlat.",". Check the app’s output selection or restart playback.");
   if(!issues.ContainsKey(id))Notice(move.Name+" · "+reason);
   Report(id,key,null,move.Name,reason,detail,source!=null?
    T("Oynatmayı yeniden başlatmayı dene.","Try restarting playback."):detail);
  }
 }
 static string routeNotice;
 static DateTime noticeUntil;
 static void Notice(string message){
  routeNotice=message;noticeUntil=DateTime.UtcNow.AddSeconds(5);
  Txt("limitHint").Text=message;Txt("limitHint").ToolTip=message;
 }
 static void Assign(string key,string name,string source,string destination,bool copy){
  if(cfg.Paused||key=="system"||IsAppPassive(key))return;
  if(!String.IsNullOrEmpty(destination)&&!MixOutputs().Any(e=>e.Id==destination)){
   string message=T("Aygıt bağlantısı kesildi.","Device disconnected.");
   if(copy)Notice(message);else MoveError(key,name,message);return;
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
    var primary=cfg.AppLevels.Find(p=>p.Key==key&&p.Output==ScopeFor(source)&&p.Linked);
    AppLevel inherited=null;
    if(primary!=null&&targets.Contains(destination)&&!cfg.AppLevels.Any(p=>p.Key==key&&p.Output==ScopeFor(destination))){
     inherited=new AppLevel{Key=key,Name=name,Output=ScopeFor(destination),Level=primary.Level,Limit=primary.Cap,
      Passive=primary.Passive,Muted=primary.Muted,Linked=true};
     cfg.AppLevels.Add(inherited);
    }
    if(!SetCopies(key,name,targets)){if(inherited!=null)cfg.AppLevels.Remove(inherited);return;}
    Notice(targets.Count==0?T("Kopyalama kapatıldı.","Mirroring stopped."):
     T("Ek çıkış sayısı · ","Additional outputs · ")+targets.Count);
   }else{
    if(!testing){
     PollMixer(allApps:true);
     var available=lastSessions.Where(s=>s.Key==key&&!s.Copied&&s.Pid>0&&SessionAudio.Matches(s.Pid,key)).ToList();
     var processes=available.Where(s=>s.Playing||!available.Any(x=>x.Playing))
      .Select(s=>s.Pid).Distinct().ToArray();
     if(processes.Length==0){MoveError(key,name,T("Uygulamayı açıp ses oynatın.","Play audio in the app first."));return;}
     AppOutputPolicy.Move(processes,destination);
    }
    if(destination==""&&cfg.AppDestinations.RemoveAll(x=>x.Key==key)>0)Persist();
    if(route!=null&&!SetCopies(key,name,new string[0])){
     MoveError(key,name,T("Kopyalar kapatılamadı. Çıkışları kontrol et.","Copies could not be stopped. Check the outputs."));return;
    }
    issues.Remove("move:"+key);
    moves[key]=new MoveCheck{Target=destination,Name=name,Deadline=DateTime.UtcNow.AddSeconds(3)};
    Notice(T("Ses çıkışı kontrol ediliyor…","Checking audio output…"));
   }
   if(destination!="")closedSections.Remove(destination);
   PollMixer();
  }catch(Exception ex){
   string message=T("Atama yapılamadı. Windows ses ayarlarını kontrol edin.","Could not assign. Check Windows sound settings.");
   if(copy)Notice(message);else MoveError(key,name,message);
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
  internal readonly DeviceVolumeControl volume;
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
   volume=new DeviceVolumeControl(id);
   body.Children.Add(header);body.Children.Add(volume.root);body.Children.Add(rows);rows.Children.Add(empty);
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
   Pick(header,id==ActiveKey);volume.Update();Expand();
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
  if(routeNotice!=null&&DateTime.UtcNow>=noticeUntil)routeNotice=null;
  var host=UI<StackPanel>("appRows");
  var live=UI<StackPanel>("liveRows");
  var past=UI<StackPanel>("historyRows");
  var devices=MixOutputs();
  generalRow.UpdateHint(devices.Count>1);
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
    .GroupBy(s=>s.Key).Select(g=>g.OrderByDescending(s=>s.Playing).ThenByDescending(s=>s.Failed).ThenByDescending(s=>s.Copied).First())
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
