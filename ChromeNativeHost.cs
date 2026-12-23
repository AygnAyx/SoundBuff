using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Text;
using System.Security.Principal;

// Chrome owns this process. Only a bounded tab snapshot travels from the browser to the Windows UI.
class NativeHost {
 const string Origin = "chrome-extension://hgolalmofnempnkkdkmhelgimeabokfo/";
 static readonly object Sync=new object();
 static Stream output;
 static bool testing;
 static StreamWriter toApp;
 static void Send(string msg){
  var bytes=Encoding.UTF8.GetBytes(msg);
  lock(Sync){
   output.Write(BitConverter.GetBytes(bytes.Length),0,4);
   output.Write(bytes,0,bytes.Length);output.Flush();
  }
 }
 static void Connect(){
  try{
    using(var pipe=new NamedPipeClientStream(".",(testing?"SoundBuff.TestTabs2.":"SoundBuff.Tabs2.")+WindowsIdentity.GetCurrent().User.Value,
      PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification)){
     pipe.Connect(2500);
     var reader=new StreamReader(pipe,Encoding.UTF8);
     lock(Sync){
      toApp=new StreamWriter(pipe,new UTF8Encoding(false)){AutoFlush=true};
     }
     Send("{\"ready\":true}");
     for(;;){
      string command=reader.ReadLine();
      if(command==null||command.Length>131072)break;
      Send(command);
     }
    }
   }catch(TimeoutException){}catch(IOException){}catch(UnauthorizedAccessException){}
   lock(Sync){if(toApp!=null){toApp=null;Send("{\"ready\":false}");}}
   Environment.Exit(0);
 }
 public static void Main(string[] args){
  if(args.Length==0||args[0]!=Origin)return;
  testing=args.Length==2&&args[1]=="--test";
  output=Console.OpenStandardOutput();
  new Thread(delegate(){try{Connect();}catch(IOException){Environment.Exit(0);}}){IsBackground=true}.Start();
  using(var input=new BinaryReader(Console.OpenStandardInput())){
   try{
    for(;;){
     int n=input.ReadInt32();
     if(n<2||n>1048576)return;
     var bytes=input.ReadBytes(n);
     if(bytes.Length!=n)return;
     var json=Encoding.UTF8.GetString(bytes);
     if(!json.StartsWith("{\"tabs\":[",StringComparison.Ordinal)||json.Contains("\n")||json.Contains("\r"))return;
     lock(Sync){
      if(toApp!=null)try{toApp.WriteLine(json);}catch(IOException){}catch(ObjectDisposedException){}
     }
    }
   }catch(IOException){}
  }
 }
}