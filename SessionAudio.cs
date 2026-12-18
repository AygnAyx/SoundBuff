using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionManager {
 void GetControl();void GetVolume();
 void GetSessionEnumerator(out SessionList sessions);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionList {
 void GetCount(out int count);
 void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object control);
}
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionControl {
 void GetState(out int state);
 void GetDisplayName();void SetDisplayName();void GetIcon();void SetIcon();
 void GetGrouping();void SetGrouping();void Register();void Unregister();
 void GetIdentifier([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void GetInstance([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void GetProcessId(out uint pid);
 [PreserveSig]int IsSystemSoundsSession();
}
[ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface SessionVolume {
 void SetMasterVolume(float value,ref Guid context);
 void GetMasterVolume(out float value);
 void SetMute([MarshalAs(UnmanagedType.Bool)]bool muted,ref Guid context);
 void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
}

public class AppLevel {
 public string Output,Key,Name;
 public int Level;
 public bool? Muted;
}
public class SoundSession {
 public string Output,Key,Name,Path,Instance;
 public int Level;
 public uint Pid;
 public bool Copied,Pending,SourceSilent,Playing,Muted,Failed;
 internal float Raw;
 internal IAudioMeterInformation Meter;
 internal Action<float> Write;
 internal Action<bool> Silence;
}

public sealed class SessionAudio {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
 static extern int GetApplicationUserModelId(IntPtr process,ref uint size,StringBuilder value);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
 static extern bool QueryFullProcessImageName(IntPtr process,int flags,StringBuilder path,ref int size);
 [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(int rights,bool inherit,uint pid);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 // Process loopback includes descendants. Select each active tree only once.
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct ProcessEntry {
  public uint Size,Usage,Id;
  public UIntPtr Heap;
  public uint Module,Threads,Parent;
  public int Priority;
  public uint Flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string File;
 }
 [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint process);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32First(IntPtr snapshot,ref ProcessEntry entry);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32Next(IntPtr snapshot,ref ProcessEntry entry);
 internal static HashSet<uint> AudioRoots(List<SoundSession> list){
  var roots=new HashSet<uint>(list.ConvertAll(s=>s.Pid));
  if(roots.Count<2)return roots;
  var handle=CreateToolhelp32Snapshot(2,0);
  if(handle==new IntPtr(-1))return roots;
  var parents=new Dictionary<uint,uint>();
  try{
   var entry=new ProcessEntry{Size=(uint)Marshal.SizeOf(typeof(ProcessEntry))};
   if(Process32First(handle,ref entry))do{parents[entry.Id]=entry.Parent;}while(Process32Next(handle,ref entry));
  }finally{CloseHandle(handle);}
  foreach(var item in list){
   uint id=item.Pid;
   for(int depth=0;depth<64&&parents.TryGetValue(id,out id)&&id!=0;depth++){
    if(id==item.Pid)break;
    if(roots.Contains(id)){roots.Remove(item.Pid);break;}
   }
  }
  return roots;
 }
 readonly Dictionary<string,string> titles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 string Product(string path){
  string title;
  if(titles.TryGetValue(path,out title))return title;
  if(titles.Count>256)titles.Clear();
  title=Path.GetFileNameWithoutExtension(path);
  if(path.Length>2&&path[1]==':'){
   try{
    var info=FileVersionInfo.GetVersionInfo(path);
    string product=info.ProductName;
    if(String.IsNullOrWhiteSpace(product)||product.IndexOf("Windows",StringComparison.OrdinalIgnoreCase)>=0)product=info.FileDescription;
    if(!String.IsNullOrWhiteSpace(product)&&product.Length<80)title=product.Trim();
   }catch{}
  }
  return titles[path]=title;
 }
 static readonly uint ownPid=(uint)Process.GetCurrentProcess().Id;
 internal static bool Matches(uint pid,string key){
  if(pid==0||pid==ownPid)return false;
  var item=new SoundSession();
  IdentifyProcess(item,pid);
  return !String.IsNullOrEmpty(item.Key)&&item.Key==key;
 }
 internal void Identify(SoundSession item,SessionControl control){
  if(control.IsSystemSoundsSession()==0){item.Key="system";item.Name="Windows";return;}
  uint pid;control.GetProcessId(out pid);
  if(pid==ownPid||pid==0)return;
  IdentifyProcess(item,pid);
  if(item.Key!=null)item.Name=Product(item.Path);
 }
 internal static void IdentifyProcess(SoundSession item,uint pid){
  item.Pid=pid;
  IntPtr h=OpenProcess(0x1000,false,pid);
  if(h==IntPtr.Zero)return;
  try{
   var text=new StringBuilder(2048);int cap=text.Capacity;
   if(!QueryFullProcessImageName(h,0,text,ref cap))return;
   item.Path=text.ToString();
   item.Key="exe:"+item.Path.ToLowerInvariant();
   uint length=512;var app=new StringBuilder((int)length);
   if(GetApplicationUserModelId(h,ref length,app)==0&&app.Length>0)item.Key="app:"+app.ToString().ToLowerInvariant();
  }finally{CloseHandle(h);}
 }
 sealed class State{
  internal AppLevel Rule;
  internal int SavedLevel;
  internal float Raw;
  internal double Wanted;
 }
 readonly Dictionary<string,State> applied=new Dictionary<string,State>();
 readonly List<SoundSession> metered=new List<SoundSession>();
 internal void ReleaseMeters(){
  foreach(var s in metered){Release(s.Meter);s.Meter=null;}
  metered.Clear();
 }
 public void Reset(){ReleaseMeters();applied.Clear();}

 // Only the general control adjusts APO. A session can attenuate the output,
 // never raise it. Keep the unclipped preference when the general level drops.
 internal void Balance(SoundSession item,List<AppLevel> levels,bool shared,int general,int beforeRaise=0){
  var rule=levels.Find(x=>x.Key==item.Key&&x.Output==(shared?"*":item.Output));
  item.Failed=false;
  item.Level=(int)Math.Round(item.Raw*general);
  if(rule==null){applied.Remove(item.Instance);return;}
  State prev;
  bool known=applied.TryGetValue(item.Instance,out prev)&&prev.Rule==rule;
  double wanted=known&&prev.SavedLevel==rule.Level?prev.Wanted:Math.Max(0,Math.Min(1000,rule.Level));
  if(known&&general>0&&Math.Abs(item.Raw-prev.Raw)>.00001)wanted=item.Raw*general;
  try{
   if(!known&&rule.Muted==true&&!item.Muted){item.Silence(true);item.Muted=true;}
   if(general>0){
    // While preparing a master increase, do not attenuate a session at the old ceiling.
    bool follows=beforeRaise>0&&wanted==beforeRaise&&item.Raw>=.99999f;
    float scalar=follows?1:(float)Math.Min(1,wanted/general);
    if(Math.Abs(scalar-item.Raw)>.000001){item.Write(scalar);item.Raw=scalar;}
   }
   if(!known&&rule.Muted==false&&item.Muted){item.Silence(false);item.Muted=false;}
   applied[item.Instance]=new State{Rule=rule,SavedLevel=rule.Level,Wanted=wanted,Raw=item.Raw};
  }catch{item.Failed=true;applied.Remove(item.Instance);}
  item.Level=(int)Math.Round(item.Raw*general);
 }
 internal List<SoundSession> Read(string[] outputs,List<AppLevel> rules,bool shared,List<string> errors,Func<string,int> getGeneral,
  Dictionary<string,int> rising,bool monitor=false){
  if(monitor)ReleaseMeters();
  var result=new List<SoundSession>();
  foreach(string output in outputs){
   Devices devices=null;Device device=null;object obj=null;SessionList list=null;
   try{
    int general=getGeneral(output),beforeRaise;
    rising.TryGetValue(output,out beforeRaise);
    devices=(Devices)new Enumerator();devices.GetDevice("{0.0.0.00000000}."+output,out device);
    Guid iid=typeof(SessionManager).GUID;
    device.Activate(ref iid,23,IntPtr.Zero,out obj);
    ((SessionManager)obj).GetSessionEnumerator(out list);
    int count;list.GetCount(out count);
    for(int i=0;i<count;i++){
     object raw=null;
     try{
      list.GetSession(i,out raw);
      var control=(SessionControl)raw;var volume=(SessionVolume)raw;
      int state;control.GetState(out state);if(state==2)continue;
      var item=new SoundSession{Output=output,Playing=state==1};
      Identify(item,control);if(String.IsNullOrEmpty(item.Key))continue;
      control.GetInstance(out item.Instance);
      item.Instance=output+"/"+item.Instance;
      volume.GetMasterVolume(out item.Raw);volume.GetMute(out item.Muted);
      item.Write=n=>{Guid ctx=Guid.Empty;volume.SetMasterVolume(n,ref ctx);};
      item.Silence=on=>{Guid ctx=Guid.Empty;volume.SetMute(on,ref ctx);};
      Balance(item,rules,shared,general,beforeRaise);
      item.Write=null;item.Silence=null;
      result.Add(item);
      // The session and its meter share a COM wrapper. Transfer ownership
      // to the meter list until the next enumeration or the mixer closes.
      if(monitor&&item.Playing){
       item.Meter=raw as IAudioMeterInformation;
       if(item.Meter!=null){metered.Add(item);raw=null;}
      }
     }catch(COMException){}catch(InvalidCastException){}
     finally{Release(raw);}
    }
   }catch(Exception){errors.Add(output);}
   finally{Release(list);Release(obj);Release(device);Release(devices);}
  }
  var live=new HashSet<string>(result.ConvertAll(s=>s.Instance));
  foreach(var key in new List<string>(applied.Keys))if(!live.Contains(key))applied.Remove(key);
  return result;
 }
 static void Release(object value){if(value!=null)Marshal.ReleaseComObject(value);}
}
