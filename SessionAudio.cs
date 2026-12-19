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
 // A ceiling without an endpoint volume. This cannot match a Windows device ID.
 internal const string LimitOnly="@limit";
 public string Output,Key,Name;
 public int Level;
 [System.ComponentModel.DefaultValue(1000)] public int Limit=1000;
 [System.ComponentModel.DefaultValue(false)] public bool Passive;
 [System.ComponentModel.DefaultValue(false)] public bool Linked;
 public bool? Muted;
 internal int Cap{get{return Math.Max(0,Math.Min(1000,Limit));}}
 internal int Target{get{return Math.Max(0,Math.Min(Cap,Level));}}
 // Level and mute belong to an output. The ceiling follows the app, even
 // when older preferences contain a different limit on each endpoint.
 internal static int Ceiling(List<AppLevel> levels,string key){
  int cap=1000;
  foreach(var r in levels)if(r.Limit<cap&&r.Key==key&&!r.Passive)cap=r.Cap;
  return cap;
 }
}
public class SoundSession {
 public string Output,Key,Name,Path,Instance;
 public int Level;
 public uint Pid;
 public bool Copied,Pending,SourceSilent,Playing,Muted,Failed;
 internal float Raw;
 internal IAudioMeterInformation Meter;
 internal Action<float> Write;
 internal Func<float> ReadLevel;
 internal Func<bool> ReadMute;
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
  internal int Cap,RetryDelay;
  internal DateTime RetryAfter;
  internal float Raw;
  internal bool External,Failed;
 }
 readonly HashSet<string> releaseOnce=new HashSet<string>();
 internal void ReleaseOnce(IEnumerable<SoundSession> sessions,string key){
  releaseOnce.Clear();
  foreach(var s in sessions)if(s.Key==key&&!s.Copied&&!String.IsNullOrEmpty(s.Instance))releaseOnce.Add(s.Instance);
 }
 internal void EndRelease(){releaseOnce.Clear();}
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
  int cap=AppLevel.Ceiling(levels,item.Key);
  if(rule==null&&cap==1000||rule!=null&&rule.Passive){
   applied.Remove(item.Instance);
   // Normalize the current sessions once. Never raise the endpoint itself or
   // undo mute, and leave subsequent changes to the app and Windows.
   if(releaseOnce.Remove(item.Instance)&&general>0){
    float unity=Math.Min(1,100f/general);
    try{
     if(Math.Abs(unity-item.Raw)>.000001){
      item.Write(unity);item.Raw=item.ReadLevel==null?unity:item.ReadLevel();
      item.Failed=Math.Abs(item.Raw-unity)>.001;
     }
    }catch{item.Failed=true;}
    item.Level=(int)Math.Round(item.Raw*general);
   }
   return;
  }
  // On a new endpoint only attenuate if needed. Never import another
  // device's volume or mute, or raise a quieter Windows session.
  double wanted=rule==null?Math.Min(cap,item.Raw*general):Math.Min(cap,rule.Target);
  bool? mute=rule==null?(bool?)null:rule.Muted;
  State prev;
  bool known=applied.TryGetValue(item.Instance,out prev)&&prev.Rule==rule&&prev.Cap==cap;
  bool exceeds=general>cap&&item.Raw*general>cap+.01;
  if(known&&prev.Failed){
   // A refused write must not be retried on every poll. A new user
   // edit replaces the rule. A delayed Windows acknowledgement also clears it.
   item.Failed=general>0&&Math.Abs(item.Raw-Math.Min(1,wanted/general))>.001||
    mute.HasValue&&mute.Value!=item.Muted;
   // A transient failure on a newly moved stream must not leave a
   // volume above its ceiling. Retry only attenuation, with backoff.
   if(item.Failed&&(!exceeds||DateTime.UtcNow<prev.RetryAfter))return;
   item.Failed=false;
   prev.Raw=item.Raw;prev.Failed=false;
  }
  // An external volume edit belongs to this session. Preserve its ratio as
  // the output changes. Editing the app slider replaces the rule in PutLevel.
  bool external=known&&(prev.External||Math.Abs(item.Raw-prev.Raw)>.00001);
  // External mixer edits still belong to the app, subject to an explicit ceiling.
  try{
   if(!known&&mute==true&&!item.Muted){item.Silence(true);item.Muted=item.ReadMute==null||item.ReadMute();item.Failed=!item.Muted;}
   if(general>0&&(!external||exceeds)){
    // While preparing a master increase, do not attenuate a session at the old ceiling.
    bool follows=beforeRaise>0&&wanted==beforeRaise&&item.Raw>=.99999f;
    float scalar=(float)Math.Min(1,(external||follows?cap:wanted)/general);
    if(Math.Abs(scalar-item.Raw)>.000001){
     item.Write(scalar);
     item.Raw=item.ReadLevel==null?scalar:item.ReadLevel();
     item.Failed|=Math.Abs(item.Raw-scalar)>.001;
    }
   }
   if(!known&&mute==false&&item.Muted){item.Silence(false);item.Muted=item.ReadMute!=null&&item.ReadMute();item.Failed|=item.Muted;}
  }catch{item.Failed=true;}
  int delay=item.Failed?(known?Math.Min(5000,Math.Max(400,prev.RetryDelay*2)):400):0;
  applied[item.Instance]=new State{Rule=rule,Cap=cap,External=external,Raw=item.Raw,Failed=item.Failed,
   RetryDelay=delay,RetryAfter=delay==0?DateTime.MinValue:DateTime.UtcNow.AddMilliseconds(delay)};
  item.Level=(int)Math.Round(item.Raw*general);
 }
 internal List<SoundSession> Read(string[] outputs,List<AppLevel> rules,bool shared,List<string> errors,Func<string,int> getGeneral,
  Dictionary<string,int> rising,bool monitor=false,Action<string> audible=null){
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
      item.ReadLevel=delegate{float value;volume.GetMasterVolume(out value);return value;};
      item.ReadMute=delegate{bool value;volume.GetMute(out value);return value;};
      item.Write=n=>{Guid ctx=Guid.Empty;volume.SetMasterVolume(n,ref ctx);};
      item.Silence=on=>{Guid ctx=Guid.Empty;volume.SetMute(on,ref ctx);};
      Balance(item,rules,shared,general,beforeRaise);
      item.Write=null;item.Silence=null;item.ReadLevel=null;item.ReadMute=null;
      result.Add(item);
      if(audible!=null&&item.Playing&&!item.Muted){
       try{
        var meter=raw as IAudioMeterInformation;
        if(meter!=null){float peak;meter.GetPeakValue(out peak);if(peak>.001f)audible(item.Key);}
       }catch(COMException){}
      }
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
