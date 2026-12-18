using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Windows Settings' audio accessibility handler changes the live mix without restarting AudioSrv.
internal static class MonoAudio {
 const string Setting="SystemSettings_Accessibility_IsAudioMonoMixStateEnabled";
 [ComImport, Guid("40C037CC-D8BF-489E-8697-D66BAA3221BF"),InterfaceType(ComInterfaceType.InterfaceIsIInspectable)]
 interface ISettingItem {
  void Id(out IntPtr id);
  void Kind(out int type);
  void Policy([MarshalAs(UnmanagedType.U1)]out bool policy);
  void Enabled([MarshalAs(UnmanagedType.U1)]out bool enabled);
  void Applicable([MarshalAs(UnmanagedType.U1)]out bool applies);
  void Description(out IntPtr text);
  void Updating([MarshalAs(UnmanagedType.U1)]out bool pending);
  void GetValue([MarshalAs(UnmanagedType.HString)]string name,[MarshalAs(UnmanagedType.IInspectable)]out object value);
  void SetValue([MarshalAs(UnmanagedType.HString)]string name,[MarshalAs(UnmanagedType.IInspectable)]object value);
 }
 [DllImport("SettingsHandlers_Accessibility.dll",ExactSpelling=true,PreserveSig=false)]
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 static extern void GetSetting([MarshalAs(UnmanagedType.HString)]string key,out ISettingItem item,IntPtr reserved);
 internal static bool Read(){
  return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Multimedia\Audio","AccessibilityMonoMixState",0))==1;
 }
 internal static bool Access(bool? desired){
  ISettingItem item;
  GetSetting(Setting,out item,IntPtr.Zero);
  if(item==null)throw new NotSupportedException();
  try {
   int kind;item.Kind(out kind);
   if(kind!=3)throw new NotSupportedException("Kind "+kind);
   object current;item.GetValue("Value",out current);
   if(!(current is bool))throw new NotSupportedException("Type "+current);
   if(desired.HasValue && desired.Value!=(bool)current){
    bool enabled;item.Enabled(out enabled);
    if(!enabled)throw new NotSupportedException();
    item.SetValue("Value",desired.Value);
    item.GetValue("Value",out current);
   }
   return (bool)current;
  } finally { Marshal.ReleaseComObject(item); }
 }
}
