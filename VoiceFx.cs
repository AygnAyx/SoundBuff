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
 double mix,heldL,heldR;
 // Two crossfaded read heads shift pitch without changing the stream length.
 const int Grain=1920,Buffer=2048;
 double ReadDelay(double delay,int channel){
  int n=(int)delay;
  int a=(cursor-n+Buffer)%Buffer;
  int b=(a+Buffer-1)%Buffer;
  return echo[2*a+channel]*(1-(delay-n))+echo[2*b+channel]*(delay-n);
 }
 void Shift(ref double l,ref double r){
  echo[cursor*2]=l;echo[cursor*2+1]=r;
  double other=phase<.5?phase+.5:phase-.5;
  double weight=.5-.5*Math.Cos(2*Math.PI*phase);
  double a=2+Grain*phase,b=2+Grain*other;
  l=weight*ReadDelay(a,0)+(1-weight)*ReadDelay(b,0);
  r=weight*ReadDelay(a,1)+(1-weight)*ReadDelay(b,1);
  phase+=(mode==5?-.50:.33)/Grain;
  if(phase<0)phase++;else if(phase>=1)phase--;
  cursor=(cursor+1)%Buffer;
 }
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
  mix=Math.Min(100,Math.Max(0,opt.EffectMix))/100.0;
  if(mode!=opt.Effect){
   mode=opt.Effect;phase=lowL=lowR=highL=highR=0;cursor=0;
   echo=mode==3?new double[2*8640]:mode==5||mode==6?new double[2*Buffer]:mode==8?new double[2*7200]:null;
  }
  if(limitDb!=opt.Ceiling){
   limitDb=opt.Ceiling;
   cap=Math.Floor(32767*Math.Pow(10,limitDb/20.0));reduction=1;
  }
  Enabled=mode!=0||bandCount!=0||limitDb<0;
 }
 internal void Process(ref double l,ref double r){
  if(bandCount>0)foreach(var band in bands)if(band!=null)band.Filter(ref l,ref r);
  double dryL=l,dryR=r;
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
   case 5:case 6:
    Shift(ref l,ref r);break;
   case 7:
    // Hold each quantized sample for eight frames (6 kHz).
    if(cursor==0){heldL=Math.Round(l/256)*256;heldR=Math.Round(r/256)*256;}
    cursor=(cursor+1)%8;l=heldL;r=heldR;break;
   case 8:
    // Three reflections with opposite-channel feedback.
    int p=(cursor+2*(7200-2111))%echo.Length,q=(cursor+2*(7200-3989))%echo.Length;
    double a=.35*echo[p]+.3*echo[q]+.35*echo[cursor];
    double b=.35*echo[p+1]+.3*echo[q+1]+.35*echo[cursor+1];
    echo[cursor]=.42*l+.58*b;echo[cursor+1]=.42*r+.58*a;
    cursor=(cursor+2)%echo.Length;
    l=.42*l+.58*a;r=.42*r+.58*b;break;
  }
  l=dryL*(1-mix)+l*mix;r=dryR*(1-mix)+r*mix;
  if(limitDb<0){
   double peak=Math.Max(Math.Abs(l),Math.Abs(r));
   double target=peak>cap?cap/peak:1;
   reduction=target<reduction?target:reduction+(target-reduction)*.00017;
   l*=reduction;r*=reduction;
  }
 }
}
