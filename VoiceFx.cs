using System;

// Per-stream 48 kHz stereo filters. The peak ceiling follows all effects
// so that EQ and delayed audio cannot create an unprotected transient.
internal sealed class VoiceFx {
 internal bool Enabled;
 static readonly int[] Frequencies={63,160,400,1000,2500,6300,16000};
 sealed class Band {
  readonly double b0,b1,b2,a1,a2;
  double l1,l2,r1,r2;
  internal Band(double hz,int db){
   double w=2*Math.PI*hz/48000.0,A=Math.Pow(10,db/40.0),alpha=Math.Sin(w)/2.2;
   double a0=1+alpha/A;
   b0=(1+alpha*A)/a0;b1=a1=-2*Math.Cos(w)/a0;
   b2=(1-alpha*A)/a0;a2=(1-alpha/A)/a0;
  }
  internal void Filter(ref double l,ref double r){
   double left=b0*l+l1,right=b0*r+r1;
   l1=b1*l-a1*left+l2;l2=b2*l-a2*left;
   r1=b1*r-a1*right+r2;r2=b2*r-a2*right;
   l=left;r=right;
  }
 }
 readonly Band[] bands=new Band[Frequencies.Length];
 readonly int[] gains=new int[Frequencies.Length];
 double[] echo;
 int cursor,mode,limitDb,bandCount;
 double phase,cap,reduction=1,lowL,lowR,highL,highR;
 internal void Configure(VoiceOptions opt){
  bandCount=0;
  for(int i=0;i<gains.Length;i++){
   int db=opt.Bands!=null&&i<opt.Bands.Length?opt.Bands[i]:0;
   if(db!=gains[i]){
    gains[i]=db;bands[i]=db==0?null:new Band(Frequencies[i],db);
   }
   if(db!=0)bandCount++;
  }
  if(mode!=opt.Effect){
   mode=opt.Effect;phase=lowL=lowR=highL=highR=0;cursor=0;
   echo=mode==3?new double[2*8640]:null;
  }
  if(limitDb!=opt.Ceiling){
   limitDb=opt.Ceiling;
   cap=Math.Floor(32767*Math.Pow(10,limitDb/20.0));reduction=1;
  }
  Enabled=mode!=0||bandCount!=0||limitDb<0;
 }
 internal void Process(ref double l,ref double r){
  if(bandCount>0)foreach(var band in bands)if(band!=null)band.Filter(ref l,ref r);
  switch(mode){
   case 1:
    lowL+=.043*(l-lowL);lowR+=.043*(r-lowR);
    highL+=.36*(l-lowL-highL);highR+=.36*(r-lowR-highR);
    l=highL;r=highR;break;
   case 2:case 4:
    double f=mode==2?Math.Sin(phase):.7+.3*Math.Sin(phase);
    phase+=2*Math.PI*(mode==2?75:5)/48000;
    if(phase>=2*Math.PI)phase-=2*Math.PI;
    l*=f;r*=f;break;
   case 3:
    double dl=echo[cursor],dr=echo[cursor+1];
    echo[cursor]=l+.24*dl;echo[cursor+1]=r+.24*dr;
    cursor+=2;if(cursor==echo.Length)cursor=0;
    l=.72*l+.21*dl;r=.72*r+.21*dr;break;
  }
  if(limitDb<0){
   double peak=Math.Max(Math.Abs(l),Math.Abs(r));
   double target=peak>cap?cap/peak:1;
   reduction=target<reduction?target:reduction+(target-reduction)*.00017;
   l*=reduction;r*=reduction;
  }
 }
}
