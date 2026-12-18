using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

partial class Ses {
 const int OutputRowHeight=36;
 static string CompactDeviceName(Endpoint output){
  if((output.Name=="Hoparlör"||output.Name=="Speakers")&&!String.IsNullOrEmpty(output.Driver))
   return output.Driver;
  return DisplayName(output);
 }
 static string OutputsLabel(){return T("Ses çıkışları","Audio outputs");}

 // Both compact pickers use the same filtered, recent-first list as the main view.
 static void FillOutputs(StackPanel list,Action dismiss){
  list.Children.Clear();
  foreach(var entry in outputs.Where(x=>x.Online)){
   string id=entry.Id;
   bool current=id==ActiveKey;
   string name=CompactDeviceName(entry);
   var face=new Grid();
   var mark=Glyph(current?"\uE73E":OutputGlyph(entry));
   mark.HorizontalAlignment=HorizontalAlignment.Left;mark.FontSize=16;
   var crop=new Grid{Margin=new Thickness(25,0,0,0),VerticalAlignment=VerticalAlignment.Center};
   var label=new TextBlock{Text=name,FontSize=13,FontWeight=current?FontWeights.SemiBold:FontWeights.Medium,
    TextTrimming=TextTrimming.CharacterEllipsis};
   crop.Children.Add(label);face.Children.Add(mark);face.Children.Add(crop);
   var row=QuickButton(face,delegate{
    dismiss();
    if(busy||exiting)return;
    // Resolve the captured ID again: the list may have changed while the menu was open.
    if(!testing)Refresh(false);
    Discover();
    var target=outputs.Find(x=>x.Id==id&&x.Online);
    if(target!=null&&id!=ActiveKey)SwitchOutput(target);
   },false);
   // Let the label take the available width on the first layout and when a scrollbar appears.
   row.HorizontalContentAlignment=HorizontalAlignment.Stretch;row.Padding=new Thickness(8,0,8,0);
   row.Height=OutputRowHeight-2;row.Margin=new Thickness(0,1,0,1);row.Tag=id;
   if(current){row.Foreground=BrushOf("accent");row.Background=BrushOf("tint");}
   AutomationProperties.SetName(row,name+(current?T(" · Kullanımda"," · In use"):""));
   Marquee(row,crop,label);list.Children.Add(row);
  }
  if(list.Children.Count==0)list.Children.Add(new TextBlock{
   Text=T("Bağlı çıkış yok","No connected outputs"),FontSize=12,Foreground=BrushOf("sub"),
   TextAlignment=TextAlignment.Center,Height=OutputRowHeight,Padding=new Thickness(0,8,0,0)});
 }

 static StackPanel quickMain,quickOutputs,quickList;
 static Button quickBack;
 static Action BuildQuickOutputs(){
  quickOutputs=new StackPanel{Visibility=Visibility.Collapsed};
  quickBack=QuickRow("\uE72B",OutputsLabel(),delegate{
   quickOutputs.Visibility=Visibility.Collapsed;
   quickMain.Visibility=Visibility.Visible;
  },false);
  quickList=new StackPanel();
  var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Height=4*OutputRowHeight,Content=quickList,Focusable=false};
  quickOutputs.Children.Add(quickBack);quickOutputs.Children.Add(QuickLine());quickOutputs.Children.Add(scroll);
  return delegate{
   if(!testing)Refresh(false);
   Discover();FillOutputs(quickList,CloseQuick);scroll.ScrollToTop();
   quickMain.Visibility=Visibility.Collapsed;quickOutputs.Visibility=Visibility.Visible;
  };
 }
 static void RefreshOutputMenus(){
  if(menuOpen&&quickOutputs!=null&&quickOutputs.IsVisible)FillOutputs(quickList,CloseQuick);
  if(panel!=null)panel.RefreshOutputs();
 }
}
