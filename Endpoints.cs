using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
[ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]class PolicyClient{}
[ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Policy {
 void GetMixFormat([MarshalAs(UnmanagedType.LPWStr)]string id,out IntPtr format);
 void GetDeviceFormat();void ResetDeviceFormat();void SetDeviceFormat();void GetProcessingPeriod();
 void SetProcessingPeriod();void GetShareMode();void SetShareMode();void GetPropertyValue();void SetPropertyValue();
 void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
}
public class Endpoint {
 public string Id,Name,Driver;
 public bool Online,Attached,Disabled,Known;
 public string PathId{get{return "{0.0.0.00000000}."+Id;}}
 public static string Default(int role){
  Devices list=null;Device d=null;
  try{list=(Devices)new Enumerator();list.GetDefaultAudioEndpoint(0,role,out d);
   string id;d.GetId(out id);return id;}
  catch{return "";}
  finally{if(d!=null)Marshal.ReleaseComObject(d);if(list!=null)Marshal.ReleaseComObject(list);}
 }
 public static bool Supported(){
  object client=new PolicyClient();
  try{return client is Policy;}finally{Marshal.ReleaseComObject(client);}
 }
 public void Switch(bool communications){
  if(!Online)throw new InvalidOperationException();
  int count=communications?3:2;
  var before=Enumerable.Range(0,count).Select(Default).ToArray();
  var client=(Policy)new PolicyClient();
  try{
   for(int role=0;role<count;role++)if(!String.Equals(before[role],PathId,StringComparison.OrdinalIgnoreCase))client.SetDefaultEndpoint(PathId,role);
  }catch{
   for(int i=0;i<count;i++)if(!String.IsNullOrEmpty(before[i]))try{client.SetDefaultEndpoint(before[i],i);}catch{}
   throw;
  }finally{Marshal.ReleaseComObject(client);}
 }
 // Some driver entries retain an active registry flag even when Windows
 // has no usable capture endpoint. Confirm the state with Core Audio.
 static bool LiveInput(string id){
  Devices list=null;Device device=null;
  try{
   list=(Devices)new Enumerator();list.GetDevice("{0.0.1.00000000}."+id,out device);
   uint state;device.GetState(out state);return state==1;
  }catch(COMException){return false;}
  finally{ProcessAudio.Release(device);ProcessAudio.Release(list);}
 }
 public static List<Endpoint> Scan(bool capture=false){
  List<Endpoint> result=new List<Endpoint>();
  using(var root=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\"+(capture?"Capture":"Render"))){
   foreach(string key in root.GetSubKeyNames()){
    try{
     var e=new Endpoint{Id=Guid.Parse(key).ToString("B")};
     using(var entry=root.OpenSubKey(key)){
      int state=(int)entry.GetValue("DeviceState",0)&15;
      e.Online=state==1;e.Known=state==8||entry.GetValue("Level:0")!=null||entry.GetValue("Level:1")!=null;
      using(var p=entry.OpenSubKey("Properties")){
       e.Name=(string)p.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2","");
       e.Driver=(string)p.GetValue("{b3f8fa53-0004-438e-9003-51a46e139bfc},6","");
      }
      if(String.IsNullOrEmpty(e.Name))continue;
      if(capture){if(e.Online&&LiveInput(e.Id))result.Add(e);continue;}
      using(var fx=entry.OpenSubKey("FxProperties")){
       if(fx!=null){
        e.Disabled=Convert.ToInt32(fx.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5",0))==1;
        foreach(string name in fx.GetValueNames()){
         if(!name.StartsWith("{d04e05a6-",StringComparison.OrdinalIgnoreCase))continue;
         object v=fx.GetValue(name);
         string s=v is string[]?string.Join(",",(string[])v):Convert.ToString(v);
         if(System.Text.RegularExpressions.Regex.IsMatch(s,"EACD2258-FCAC-4FF4-B36D-419E924A6D79|EC1CC9CE-FAED-4822-828A-82A81A6F018F",System.Text.RegularExpressions.RegexOptions.IgnoreCase)){e.Attached=true;break;}
        }
       }
      }
     }
     result.Add(e);
    }catch{}
   }
  }
  return result;
 }
}
