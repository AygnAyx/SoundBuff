using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

public sealed class AppDestination {
 public string Key,Name,Device,DeviceName;
 // Remember the last process set only for this SoundBuff run.
 internal string Observed;
}
public sealed class AppRoute {
 public string Key,Name;
 public List<string> Copies=new List<string>();
}

// Windows owns the persisted per-app endpoint. Never replace the system default.
// Only use the two known AudioPolicyConfig ABIs. Unsupported builds fail closed.
internal static class AppOutputPolicy {
 [DllImport("combase.dll",CharSet=CharSet.Unicode)]
 static extern int WindowsCreateString(string str,int length,out IntPtr result);
 [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr str);
 [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr str,out int length);
 [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr id,ref Guid iid,out IntPtr factory);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 delegate int SetEndpoint(IntPtr self,uint pid,int flow,int role,IntPtr device);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 delegate int GetEndpoint(IntPtr self,uint pid,int flow,int role,out IntPtr device);
 static IntPtr StringHandle(string text){
  if(String.IsNullOrEmpty(text))return IntPtr.Zero;
  IntPtr value;Marshal.ThrowExceptionForHR(WindowsCreateString(text,text.Length,out value));return value;
 }
 static IntPtr Open(){
  IntPtr name=StringHandle("Windows.Media.Internal.AudioPolicyConfig");
  try{
   foreach(string id in new[]{"ab3d4648-e242-459f-b02f-541c70306324","2a59116d-6c4f-45e0-a74f-707e3fef9258"}){
    Guid iid=new Guid(id);IntPtr ptr;
    if(RoGetActivationFactory(name,ref iid,out ptr)>=0&&ptr!=IntPtr.Zero)return ptr;
   }
   throw new NotSupportedException("AudioPolicyConfig");
  }finally{WindowsDeleteString(name);}
 }
 static string Read(IntPtr ptr,GetEndpoint get,uint pid,int role){
  IntPtr value;int hr=get(ptr,pid,0,role,out value);
  if(hr==unchecked((int)0x80070490))return "";
  Marshal.ThrowExceptionForHR(hr);
  if(value==IntPtr.Zero)return "";
  try{int n;IntPtr s=WindowsGetStringRawBuffer(value,out n);return Marshal.PtrToStringUni(s,n);}
  finally{WindowsDeleteString(value);}
 }
 internal static string DevicePath(string id){
  return String.IsNullOrEmpty(id)?"":@"\\?\SWD#MMDEVAPI#{0.0.0.00000000}."+Guid.Parse(id).ToString("B")+"#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
 }
 internal static string Current(uint pid){
  var p=Open();
  try{return Read(p,(GetEndpoint)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(p),26*IntPtr.Size),typeof(GetEndpoint)),pid,1);}
  finally{Marshal.Release(p);}
 }
 internal static void Move(IEnumerable<uint> processes,string id){
  var ids=processes.Distinct().ToArray();
  if(ids.Length==0||ids.Contains(0u))throw new InvalidOperationException();
  string path=DevicePath(id);
  IntPtr p=Open(),dest=IntPtr.Zero;
  try{
   dest=StringHandle(path);
   // IInspectable (6) followed by 19 policy methods and Set/GetPersistedDefaultAudioEndpoint.
   var vt=Marshal.ReadIntPtr(p);
   var set=(SetEndpoint)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,25*IntPtr.Size),typeof(SetEndpoint));
   var get=(GetEndpoint)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,26*IntPtr.Size),typeof(GetEndpoint));
   int[] roles={1,0,2};
   var previous=ids.Select(pid=>roles.Select(role=>Read(p,get,pid,role)).ToArray()).ToArray();
   var rollback=new Stack<Action>();
   try{
    for(int i=0;i<ids.Length;i++)for(int j=0;j<roles.Length;j++){
     uint pid=ids[i];int role=roles[j];string old=previous[i][j];
     Marshal.ThrowExceptionForHR(set(p,pid,0,role,dest));
     rollback.Push(delegate{
      IntPtr handle=StringHandle(old);
      try{set(p,pid,0,role,handle);}finally{WindowsDeleteString(handle);}
     });
    }
    foreach(uint pid in ids)
     if(!String.Equals(Read(p,get,pid,1),path,StringComparison.OrdinalIgnoreCase))
      throw new InvalidOperationException("Output assignment was not accepted.");
   }catch{while(rollback.Count>0)try{rollback.Pop()();}catch{} throw;}
  }finally{if(dest!=IntPtr.Zero)WindowsDeleteString(dest);Marshal.Release(p);}
 }
}
