using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Enumerator{}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices{void Skip();void GetDefaultAudioEndpoint(int flow,int role,out Device d);void GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out Device d);}
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device{void Activate(ref Guid id,int context,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object m);void Skip2();void GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);void GetState(out uint state);}
public class AudioCheck{
 public static string Name="Çıkış bulunamadı";
 public static string Status(){
  Devices list=null;Device d=null;Name="Çıkış bulunamadı";
  try{
   list=(Devices)new Enumerator();list.GetDefaultAudioEndpoint(0,1,out d);
   string id;d.GetId(out id);
   using(var dev=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\"+id.Substring(id.LastIndexOf('{'))))
   using(var props=dev.OpenSubKey("Properties"))
   using(var fx=dev.OpenSubKey("FxProperties")){
    Name=(string)props.GetValue("{a45c254e-df1c-4efd-8020-67d146a850e0},2","Varsayılan çıkış");
    if(fx!=null){
     if(Convert.ToInt32(fx.GetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5",0))==1)return "Ses geliştirmeleri kapalı";
     foreach(string key in fx.GetValueNames()){
      object v=fx.GetValue(key);
      string s=v is string[]?string.Join(",",(string[])v):Convert.ToString(v);
      if(System.Text.RegularExpressions.Regex.IsMatch(s,"EACD2258-FCAC-4FF4-B36D-419E924A6D79|EC1CC9CE-FAED-4822-828A-82A81A6F018F",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "APO kayıtlı";
     }
    }
    return "APO bağlı değil";
   }
  }catch{return "Çıkış doğrulanamadı";}
  finally{if(d!=null)Marshal.ReleaseComObject(d);if(list!=null)Marshal.ReleaseComObject(list);}
 }
}

[ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface EndpointVolume{
 void Register(IntPtr cb);void Unregister(IntPtr cb);void Count(out uint count);
 void SetDb(float db,ref Guid context);void SetScalar(float scalar,ref Guid context);
 void GetDb(out float db);void GetScalar(out float scalar);
 void SetChannelDb(uint ch,float db,ref Guid context);void SetChannelScalar(uint ch,float scalar,ref Guid context);
 void GetChannelDb(uint ch,out float db);void GetChannelScalar(uint ch,out float scalar);
 void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute,ref Guid context);
 void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
}
public class Master{
 public static bool Muted;
 public static string Id;
 public static int Read(){return Access(-1,null);}
 public static int Inspect(string output){return Access(-1,null,null,output);}
 internal static bool OutputMuted(string output){
  return WithEndpoint(null,output,delegate(EndpointVolume ep,string id){
   bool muted;ep.GetMute(out muted);return muted;
  });
 }
 public static int Access(int target,string expected,bool? mute=null,string output=null){
  return WithEndpoint(expected,output,delegate(EndpointVolume ep,string id){
   Guid ctx=Guid.Empty;
   if(target>=0&&target<=100)ep.SetScalar(target/100f,ref ctx);
   if(mute.HasValue)ep.SetMute(mute.Value,ref ctx);
   float x; ep.GetScalar(out x);if(output==null){ep.GetMute(out Muted);Id=id;}
   return (int)Math.Round(100*x);
  });
 }
 internal static float[] Channels(string expected,int channel=-1,int level=0){
  if(String.IsNullOrEmpty(expected)||channel< -1||channel>1||level<0||level>100)
   throw new ArgumentException("Invalid channel request");
  return WithEndpoint(expected,null,delegate(EndpointVolume ep,string id){
   uint count;ep.Count(out count);
   if(count<2)return null;
   if(channel>=0){
    Guid ctx=Guid.Empty;
    ep.SetChannelScalar((uint)channel,level/100f,ref ctx);
   }
   float left,right;
   ep.GetChannelScalar(0,out left);ep.GetChannelScalar(1,out right);
   return new[]{left*100,right*100};
  });
 }
 internal static MicState Input(string id,int level=-1,bool toggle=false,bool? desired=null){
  if(!String.IsNullOrEmpty(id)&&!id.StartsWith("{0.0.1.00000000}."))throw new ArgumentException();
  return WithEndpoint<MicState>(null,String.IsNullOrEmpty(id)?null:id,delegate(EndpointVolume ep,string actual){
   var result=new MicState{Path=actual};
   Guid context=Guid.Empty;
   if(level>=0&&level<=100)ep.SetScalar(level/100f,ref context);
   ep.GetMute(out result.Muted);
   if(toggle||desired.HasValue&&desired.Value!=result.Muted){
    bool before=result.Muted;
    ep.SetMute(!before,ref context);ep.GetMute(out result.Muted);
    if(result.Muted==before)throw new InvalidOperationException();
   }
   float x;ep.GetScalar(out x);result.Level=(int)Math.Round(100*x);
   return result;
  },1);
 }
 static T WithEndpoint<T>(string expected,string output,Func<EndpointVolume,string,T> action,int flow=0){
  Devices list=null;Device d=null;object obj=null;
  try{
   list=(Devices)new Enumerator();
   if(output==null)list.GetDefaultAudioEndpoint(flow,1,out d);else list.GetDevice(output,out d);
   string id;d.GetId(out id);
   if(expected!=null&&expected!=id)throw new InvalidOperationException("Audio device changed");
   Guid iid=typeof(EndpointVolume).GUID;
   d.Activate(ref iid,23,IntPtr.Zero,out obj);
   return action((EndpointVolume)obj,id);
  }finally{
   if(obj!=null)Marshal.ReleaseComObject(obj);
   if(d!=null)Marshal.ReleaseComObject(d);
   if(list!=null)Marshal.ReleaseComObject(list);
  }
 }
}
