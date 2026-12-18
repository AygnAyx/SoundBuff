using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Ses {
 // React to availability edges, not to every scan. Manual output changes stay put.
 sealed class OutputPriority {
  string observedPreference,previousActive;
  bool wasOnline,hadOutputs;
  internal string Pending{get;private set;}
  internal void Cancel(){Pending=null;}
  internal void Reset(){
   observedPreference=previousActive=Pending=null;
   wasOnline=hadOutputs=false;
  }
  internal void Observe(List<Endpoint> all,string current,Preferences settings){
   string preferred=settings.PreferredOutput;
   if(settings.Paused||!settings.SetupDone||String.IsNullOrEmpty(preferred)){Reset();return;}
   var online=new HashSet<string>(all.Where(e=>e.Online).Select(e=>e.Id));
   bool connected=online.Contains(preferred);
   bool lost=previousActive!=null&&!online.Contains(previousActive);
   bool choose=observedPreference!=preferred||connected&&!wasOnline||lost||!hadOutputs;
   // Windows can briefly expose no current endpoint during a USB disconnect.
   if((previousActive!=null&&previousActive!=current&&!lost)||!online.Contains(Pending)||Pending==current)Cancel();
   if(choose){
    string candidate=connected?preferred:settings.Profiles
     .Where(p=>!p.Removed&&p.LastUsedUtc>0&&online.Contains(p.Id))
     .OrderByDescending(p=>p.LastUsedUtc).Select(p=>p.Id).FirstOrDefault();
    Pending=candidate==current?null:candidate;
   }
   previousActive=online.Contains(current)?current:null;
   observedPreference=preferred;wasOnline=connected;hadOutputs=online.Count>0;
  }
 }
 static readonly OutputPriority priority=new OutputPriority();
 static bool priorityQueued;
 static void ObservePriority(List<Endpoint> all,string active){
  priority.Observe(all,active,cfg);
  if(priority.Pending==null||priorityQueued||testing)return;
  // Never switch endpoints in the middle of Refresh/Discover or a slider drag.
  priorityQueued=true;
  w.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
   priorityQueued=false;
   ApplyPriority();
  }));
 }
 static void ApplyPriority(){
  if(busy||dragging||exiting||applyingSwitch||priority.Pending==null)return;
  string id=priority.Pending;
  priority.Cancel();
  if(cfg.Paused||!cfg.SetupDone||String.IsNullOrEmpty(cfg.PreferredOutput))return;
  var target=outputs.Find(x=>x.Online&&x.Id==id);
  if(target==null||id==ActiveKey)return;
  if(!testing){
   string live=Endpoint.Default(1);
   if(String.Equals(live,target.PathId,StringComparison.OrdinalIgnoreCase))return;
   if(Selected!=null&&Selected.Online&&!String.IsNullOrEmpty(live)&&!String.Equals(live,deviceId,StringComparison.OrdinalIgnoreCase))return;
  }
  SwitchOutput(target);
 }
 static void SetPreferred(string id){
  if(id!=""&&!outputs.Any(e=>e.Id==id))return;
  string before=cfg.PreferredOutput;
  cfg.PreferredOutput=id;
  if(!TryPersist()){cfg.PreferredOutput=before;return;}
  priority.Reset();
  if(testing)ObservePriority(outputs,ActiveKey);
  else{Refresh(false);Discover();}
  PaintPreferred();
 }

 static string NoPreference{get{return T("Öncelik yok","No preference");}}
 static Button preferredButton;
 static TextBlock preferredLabel,preferredState;
 static void PreferredRow(){
  preferredButton=new Button{Width=208,Height=32,Padding=new Thickness(9,0,9,0)};
  var grid=new Grid{Width=190};
  var clip=new Grid{Margin=new Thickness(1,0,21,0),VerticalAlignment=VerticalAlignment.Center};
  preferredLabel=new TextBlock{FontSize=12.5,TextTrimming=TextTrimming.CharacterEllipsis};
  clip.Children.Add(preferredLabel);grid.Children.Add(clip);
  var arrow=ChoiceGlyph("M1,1 L5,5 L9,1",10,6);
  arrow.HorizontalAlignment=HorizontalAlignment.Right;grid.Children.Add(arrow);
  preferredButton.Content=grid;
  Marquee(preferredButton,clip,preferredLabel);
  preferredButton.Click+=delegate{Discover();DevicePicker(true);};
  Row(T("Öncelikli çıkış","Preferred output"),preferredButton);
  preferredState=new TextBlock{FontSize=12,Foreground=BrushOf("sub"),Margin=new Thickness(0,0,0,6),
   TextTrimming=TextTrimming.CharacterEllipsis};
  UI<StackPanel>("rows").Children.Add(preferredState);
  PaintPreferred();
 }
 static void PaintPreferred(){
  if(preferredButton==null||section!=Section.App)return;
  var selected=outputs.Find(e=>e.Id==cfg.PreferredOutput);
  string current=Selected!=null&&Selected.Online?CompactDeviceName(Selected):T("Bağlı çıkış yok","No connected output");
  string label=selected==null?NoPreference:CompactDeviceName(selected);
  preferredLabel.Text=label;
  string state=selected!=null&&!selected.Online?T("Varsayılan bağlı değil  ·  ","Default disconnected  ·  "):"";
  preferredState.Text=state+(Selected!=null&&Selected.Online?T(current+" kullanımda","Using "+current):current);
  preferredState.ToolTip=preferredState.Text;
  AutomationProperties.SetName(preferredButton,T("Öncelikli çıkış","Preferred output")+" · "+label+" · "+preferredState.Text);
 }
}
