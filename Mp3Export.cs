using System;
using System.IO;
using System.Threading;
using Windows.Media.Transcoding;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

// Windows' local MP3 encoder. No network, external executable or audio playback.
internal static class Mp3Export {
 // The .NET Framework facade and the OS WinMetadata expose the same WinRT
 // interface via different assemblies. Resolve the stream adapter at runtime.
 static IRandomAccessStream Wrap(Stream s){
  return (IRandomAccessStream)typeof(WindowsRuntimeStreamExtensions)
   .GetMethod("AsRandomAccessStream").Invoke(null,new object[]{s});
 }
 // The Windows encoder can omit the final 4 MPEG frames. Supply one
 // extra block of zeros on read, without changing the original WAV.
 sealed class PaddedWave:Stream{
  readonly Stream source;
  readonly byte[] header=new byte[44];
  readonly long length;
  internal PaddedWave(Stream wav){
   source=wav;
   length=checked(wav.Length+4*1152*4);
   wav.Position=0;
   int read=0;
   while(read<header.Length){
    int n=wav.Read(header,read,header.Length-read);
    if(n==0)throw new EndOfStreamException();
    read+=n;
   }
   BitConverter.GetBytes(checked((uint)(length-8))).CopyTo(header,4);
   BitConverter.GetBytes(checked((uint)(length-44))).CopyTo(header,40);
  }
  public override long Length{get{return length;}}
  public override long Position{get;set;}
  public override bool CanRead{get{return true;}}
  public override bool CanWrite{get{return false;}}
  public override bool CanSeek{get{return true;}}
  public override void Flush(){}
  public override void Write(byte[] b,int start,int n){throw new NotSupportedException();}
  public override void SetLength(long n){throw new NotSupportedException();}
  public override long Seek(long p,SeekOrigin o){
   long pos=checked(p+(o==SeekOrigin.Begin?0:o==SeekOrigin.End?length:Position));
   if(pos<0)throw new IOException();
   return Position=pos;
  }
  public override int Read(byte[] b,int start,int n){
   if(Position>=length)return 0;
   int total=(int)Math.Min(n,length-Position),left=total;
   if(Position<header.Length){
    int count=(int)Math.Min(left,header.Length-Position);
    Array.Copy(header,Position,b,start,count);
    start+=count;left-=count;Position+=count;
   }
   if(left>0&&Position<source.Length){
    if(source.Position!=Position)source.Position=Position;
    while(left>0&&Position<source.Length){
     int count=source.Read(b,start,left);
     if(count==0)throw new EndOfStreamException();
     start+=count;left-=count;Position+=count;
    }
   }
   if(left>0){Array.Clear(b,start,left);Position+=left;}
   return total;
  }
 }
 sealed class BorrowedStream:Stream{
  readonly Stream inner;
  internal BorrowedStream(Stream stream){inner=stream;}
  public override long Length{get{return inner.Length;}}
  public override long Position{get{return inner.Position;}set{inner.Position=value;}}
  public override bool CanRead{get{return inner.CanRead;}}
  public override bool CanWrite{get{return inner.CanWrite;}}
  public override bool CanSeek{get{return inner.CanSeek;}}
  public override void Flush(){inner.Flush();}
  public override void Write(byte[] b,int start,int n){inner.Write(b,start,n);}
  public override int Read(byte[] b,int start,int n){return inner.Read(b,start,n);}
  public override long Seek(long p,SeekOrigin o){return inner.Seek(p,o);}
  public override void SetLength(long n){inner.SetLength(n);}
 }
 internal static void Convert(Stream wav,Stream destination){
  var profile=MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High);
  profile.Audio.Bitrate=192000;
  using(var input=Wrap(new PaddedWave(wav)))
  using(var output=Wrap(new BorrowedStream(destination))){
   var job=new MediaTranscoder().PrepareStreamTranscodeAsync(input,output,profile);
   while((int)job.Status==0)Thread.Sleep(20);
   var ready=job.GetResults();
   if(!ready.CanTranscode)throw new NotSupportedException(ready.FailureReason.ToString());
   var run=ready.TranscodeAsync();
   while((int)run.Status==0)Thread.Sleep(35);
   run.GetResults();
   if(destination.Length<(wav.Length-44)/8)throw new InvalidDataException("MP3");
  }
 }
}
