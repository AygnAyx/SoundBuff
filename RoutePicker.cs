using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;

partial class Ses {
 static Popup routePopup;
 static void OpenRoutePicker(Button anchor,string key,string name,string from){
  if(routePopup!=null)routePopup.IsOpen=false;
  var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Bottom,HorizontalOffset=-300,VerticalOffset=5,AllowsTransparency=true,StaysOpen=false};
  var face=BuildRoutePicker(key,name,from,delegate{popup.IsOpen=false;});
  popup.Child=face;
  popup.Closed+=delegate{if(routePopup==popup)routePopup=null;};
  popup.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){popup.IsOpen=false;e.Handled=true;}};
  routePopup=popup;popup.IsOpen=true;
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
  root.Children.Add(label);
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
  var card=new Border{Child=root,Width=352,Padding=new Thickness(12),CornerRadius=new CornerRadius(16),
   Background=BrushOf("bg"),BorderBrush=BrushOf("line"),BorderThickness=new Thickness(1)};
  foreach(System.Collections.DictionaryEntry entry in w.Resources)card.Resources[entry.Key]=entry.Value;
  System.Windows.Documents.TextElement.SetForeground(card,BrushOf("ink"));
  System.Windows.Documents.TextElement.SetFontFamily(card,new FontFamily("Segoe UI"));
  return card;
 }
}
