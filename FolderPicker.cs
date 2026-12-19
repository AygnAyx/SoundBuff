using System;
using System.IO;
using System.Runtime.InteropServices;

// Use the Windows common item dialog in folder mode, with the same navigation
// pane, address bar and folder controls as the recording save dialog.
internal static class FolderPicker {
 const uint PickFolders=0x20,ForceFileSystem=0x40,PathMustExist=0x800,NoChangeDir=8;
 const int Cancelled=unchecked((int)0x800704C7);
 [ComImport,Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
 class FileOpenDialog{}
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Item{
  void BindToHandler();void GetParent();
  void GetDisplayName(uint type,out IntPtr value);
 }
 [ComImport,Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Dialog{
  [PreserveSig]int Show(IntPtr owner);
  void SetFileTypes();void SetFileTypeIndex();void GetFileTypeIndex();void Advise();void Unadvise();
  void SetOptions(uint options);void GetOptions(out uint options);
  void SetDefaultFolder();void SetFolder(Item folder);void GetFolder();void GetCurrentSelection();
  void SetFileName();void GetFileName();
  void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
  void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string value);
  void SetFileNameLabel();void GetResult(out Item result);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out Item item);
 internal static string Select(IntPtr owner,string path,string title,string button,bool checkOnly=false){
  var dialog=(Dialog)new FileOpenDialog();
  Item initial=null,selected=null;
  IntPtr value=IntPtr.Zero;
  try{
   uint flags;dialog.GetOptions(out flags);
   dialog.SetOptions(flags|PickFolders|ForceFileSystem|PathMustExist|NoChangeDir);
   dialog.SetTitle(title);dialog.SetOkButtonLabel(button);
   Guid iid=typeof(Item).GUID;
   if(Directory.Exists(path)&&SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out initial)>=0)
    dialog.SetFolder(initial);
   if(checkOnly){
    dialog.GetOptions(out flags);
    if(initial==null||(flags&PickFolders)==0)throw new InvalidOperationException("Folder picker initialization");
    return null;
   }
   int result=dialog.Show(owner);
   if(result==Cancelled)return null;
   Marshal.ThrowExceptionForHR(result);
   dialog.GetResult(out selected);
   selected.GetDisplayName(0x80058000,out value); // SIGDN_FILESYSPATH
   return Marshal.PtrToStringUni(value);
  }finally{
   if(value!=IntPtr.Zero)Marshal.FreeCoTaskMem(value);
   if(selected!=null)Marshal.ReleaseComObject(selected);
   if(initial!=null)Marshal.ReleaseComObject(initial);
   Marshal.ReleaseComObject(dialog);
  }
 }
}
