using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

partial class Ses {
 static AppEditor appEditor;
 static Popup routePopup;
 static Border AppBadge(string key,string name){
  var row=appRows.Values.FirstOrDefault(x=>x.AppKey==key);
  var image=row==null?null:row.BadgeImage;
  var badge=new Border{Width=34,Height=34,Background=BrushOf("chip"),CornerRadius=new CornerRadius(9),Margin=new Thickness(0,0,9,0)};
  if(image!=null)badge.Child=AppIconImage(image,23);
  else badge.Child=new TextBlock{UseLayoutRounding=false,Text=String.IsNullOrEmpty(name)?"♪":System.Globalization.StringInfo.GetNextTextElement(name).ToUpperInvariant(),
   FontSize=15,FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  return badge;
 }
 static void CloseAppDetail(){
  if(routePopup!=null)routePopup.IsOpen=false;
  if(appEditor!=null)appEditor.CloseList();
  appEditor=null;
  UI<ScrollViewer>("appDetailScroll").Content=null;
  UI<Border>("appDetail").Visibility=Visibility.Collapsed;
  UI<Grid>("appVolume").Visibility=appsTab?Visibility.Visible:Visibility.Collapsed;
 }
 static void ShowAppDetail(FrameworkElement content){
  var scroll=UI<ScrollViewer>("appDetailScroll");
  scroll.Content=content;scroll.ScrollToTop();
  UI<Grid>("appVolume").Visibility=Visibility.Collapsed;
  UI<Border>("appDetail").Visibility=Visibility.Visible;
 }
 static void OpenRoutePicker(Button anchor,string key,string name,string from){
  if(routePopup!=null)routePopup.IsOpen=false;
  var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,HorizontalOffset=-280,VerticalOffset=5,AllowsTransparency=true,StaysOpen=false};
  popup.Child=BuildRoutePicker(key,name,from,delegate{popup.IsOpen=false;});
  popup.Closed+=delegate{if(routePopup==popup)routePopup=null;};
  popup.PreviewKeyDown+=(sender,e)=>{if(e.Key==System.Windows.Input.Key.Escape){popup.IsOpen=false;e.Handled=true;}};
  routePopup=popup;popup.IsOpen=true;
 }
 static void OpenAdvanced(string key,string name,string output){
  var primary=lastSessions.Where(x=>x.Key==key&&!x.Copied).OrderByDescending(x=>x.Playing).ThenByDescending(x=>x.Output==output).FirstOrDefault();
  appEditor=new AppEditor(key,name,primary==null?output:primary.Output);
  ShowAppDetail(appEditor.Root);
  PollMic(true);appEditor.Refresh();
 }
 static Border BuildRoutePicker(string key,string name,string from,Action close){
  var active=lastSessions.Where(s=>s.Key==key&&!s.Copied).OrderByDescending(s=>s.Playing).ToList();
  var original=active.FirstOrDefault(s=>s.Output==from&&s.Playing)??active.FirstOrDefault();
  var source=original!=null?original.Output:from;
  var rule=RouteFor(key);
  var devices=MixOutputs();
  bool supported=ProcessAudio.Supported;
  var root=new StackPanel();
  var label=new TextBlock{Text=name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(4,0,2,3)};
  var heading=new DockPanel{Margin=new Thickness(0,0,0,6)};
  var advanced=new Button{Name="appAdvanced",Content=T("Gelişmiş ayarlar","Advanced settings"),Height=30,FontSize=12,
   Padding=new Thickness(10,0,10,0),Foreground=BrushOf("accent"),Background=BrushOf("tint")};
  DockPanel.SetDock(advanced,Dock.Right);heading.Children.Add(advanced);
  heading.Children.Add(AppBadge(key,name));
  label.VerticalAlignment=VerticalAlignment.Center;label.ToolTip=name;
  heading.Children.Add(label);root.Children.Add(heading);
  root.Children.Add(new TextBlock{Text=T("Taşı yalnızca seçilen çıkışı kullanır. Kopyala mevcut sesi koruyup bir çıkış ekler.","Move uses only the selected output. Copy adds another output."),
   FontSize=12,Foreground=BrushOf("sub"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,0,3,9)});
  var list=new StackPanel();
  root.Children.Add(new ScrollViewer{Content=list,MaxHeight=204,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  foreach(var ep in devices){
   string id=ep.Id;
   bool current=id==source;
   bool copy=rule!=null&&rule.Copies.Contains(id)&&!current;
   var item=new Grid{Height=48,Margin=new Thickness(0,1,0,1)};
   var title=new TextBlock{Text=CompactDeviceName(ep),TextTrimming=TextTrimming.CharacterEllipsis,
    FontWeight=FontWeights.SemiBold,Foreground=BrushOf(current?"accent":"ink"),FontSize=13,ToolTip=DisplayName(ep)};
   var caption=new StackPanel{Margin=new Thickness(4,0,143,0),VerticalAlignment=VerticalAlignment.Center};
   caption.Children.Add(title);
   if(current||copy)caption.Children.Add(new TextBlock{Text=current?T("Ana çıkış","Primary"):T("Kopya","Copy"),FontSize=11,Foreground=BrushOf("sub")});
   item.Children.Add(caption);
   var move=new Button{Content=T("Taşı","Move"),Width=58,Height=32,Padding=new Thickness(0),FontSize=12,Margin=new Thickness(0,0,79,0),HorizontalAlignment=HorizontalAlignment.Right};
   var extra=new Button{Content=copy?T("Kaldır","Remove"):T("Kopyala","Copy"),Width=74,Height=32,Padding=new Thickness(0),FontSize=12,HorizontalAlignment=HorizontalAlignment.Right};
   Pick(extra,copy);
   move.IsEnabled=!current||rule!=null;
   if(current&&rule!=null)move.ToolTip=T("Yalnız bu çıkışı kullan","Use only this output");
   extra.IsEnabled=!current&&(supported||copy);
   AutomationProperties.SetName(move,move.Content+" · "+title.Text);
   AutomationProperties.SetName(extra,extra.Content+" · "+title.Text);
   move.Click+=delegate{close();Assign(key,name,source,id,false);};
   extra.Click+=delegate{close();Assign(key,name,source,id,true);};
   item.Children.Add(move);item.Children.Add(extra);list.Children.Add(item);
  }
  if(!supported||devices.Count<2)root.Children.Add(new TextBlock{FontSize=12,Margin=new Thickness(4),TextWrapping=TextWrapping.Wrap,Foreground=BrushOf("warn"),
   Text=supported?T("Kopyalamak için ikinci bir çıkış bağlayın.","Connect a second output to copy."):
    T("Kopyalama için Windows 20348 veya üzeri gerekir.","Copy requires Windows build 20348 or newer.")});
  if(rule!=null){
   var remove=new Button{Content=T("Tüm kopyaları durdur","Stop all copies"),Margin=new Thickness(0,6,0,0),Height=34,Padding=new Thickness(0)};
   remove.Click+=delegate{close();Assign(key,name,source,"",true);};root.Children.Add(remove);
  }
  var reset=new Button{Content=T("Sistem varsayılanına dön","Follow system default"),Margin=new Thickness(0,6,0,0),Height=34,Padding=new Thickness(0)};
  reset.Click+=delegate{close();Assign(key,name,source,"",false);};
  root.Children.Add(reset);
  if(IsAppPassive(key)){
   foreach(UIElement control in root.Children)if(control!=heading)control.IsEnabled=false;
   ((TextBlock)root.Children[1]).Text=T("Pasif · Denetimi Gelişmiş ayarlar’dan açabilirsin.","Paused · Resume control in Advanced settings.");
  }
  var card=new Border{Child=root,Width=352,Padding=new Thickness(12),CornerRadius=new CornerRadius(16),
   Background=BrushOf("bg"),BorderBrush=BrushOf("line"),BorderThickness=new Thickness(1)};
  foreach(System.Collections.DictionaryEntry entry in w.Resources)card.Resources[entry.Key]=entry.Value;
  System.Windows.Documents.TextElement.SetForeground(card,BrushOf("ink"));
  System.Windows.Documents.TextElement.SetFontFamily(card,new FontFamily("Segoe UI"));
  advanced.Click+=delegate{
   close();OpenAdvanced(key,name,source);
  };
  return card;
 }
}
