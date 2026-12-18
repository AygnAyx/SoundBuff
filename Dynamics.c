// Ses Arti stereo dynamics for Equalizer APO. 64-bit Windows VST2 ABI.
// No allocation, locking, file access or host calls in the audio callback.
#include <stdint.h>
#include <stdlib.h>
#include <string.h>
#include <stddef.h>
#include <float.h>

typedef struct Effect Effect;
typedef intptr_t (*Dispatch)(Effect*,int,int,intptr_t,void*,float);
typedef void (*Process)(Effect*,float**,float**,int);
struct Effect {
    int magic;
    Dispatch dispatch;
    Process add;
    void (*set)(Effect*,int,float);
    float (*get)(Effect*,int);
    int programs,params,inputs,outputs,flags;
    intptr_t reserved[2];
    int latency,quality[2];
    float ratio;
    void *object,*user;
    int id,version;
    Process replace;
    void *doubles;
    char future[56];
};
_Static_assert(sizeof(Effect)==192 && offsetof(Effect,replace)==120,"x64 ABI required");
typedef struct {
    Effect effect;
    int mode,boost,lift,peak;
    float rate,gain;
} Unit;
typedef struct {float lift,knee,slope,ceiling,release;} Preset;
// Low-level gain, post-lift threshold, inverse ratio, sample peak cap, recovery (s).
static const Preset modes[]={
    {1.4125375f, .281838f, .333333f, .8912509f, .200f}, // Balanced
    {1.9952623f, .125893f, .166667f, .5011872f, .360f}, // Night
    {1.6788040f, .199526f, .250000f, .7079458f, .150f}, // Speech
    {1.1885022f, .446684f, .625000f, .8912509f, .270f}, // Music
    {1.0000000f, 1.00000f, 1.00000f, .8912509f, .090f}  // Limiter only
};
static const char *names[]={"Balance","Night","Speech","Music","Limit"};
static void set(Effect *e,int i,float value){
    if(i==0 && value>=0 && value<=1)
        __atomic_store_n(&((Unit*)e)->mode,(int)(value*4+.5f),__ATOMIC_RELAXED);
    if(i>=1 && i<=3 && value>=0 && value<=1){
        Unit *u=(Unit*)e;
        int *dest=i==1?&u->boost:i==2?&u->lift:&u->peak;
        __atomic_store_n(dest,(int)(value*1000000+.5f),__ATOMIC_RELAXED);
    }
}
static int indexOf(Effect *e){return __atomic_load_n(&((Unit*)e)->mode,__ATOMIC_RELAXED);}
static float get(Effect *e,int i){
    if(i>=1 && i<=3){
        Unit *u=(Unit*)e;
        int *src=i==1?&u->boost:i==2?&u->lift:&u->peak;
        return __atomic_load_n(src,__ATOMIC_RELAXED)*.000001f;
    }
    return i==0?indexOf(e)*.25f:0;
}
static float clean(float x){return x>=-FLT_MAX && x<=FLT_MAX?x:0;}
static void render(Effect *e,float **in,float **out,int frames,int add){
    Unit *u=(Unit*)e;
    if(!out || frames<=0)return;
    Preset m=modes[indexOf(e)];
    // Lift=0 retains the five original presets. Manual lift is linear gain / 4.
    // Taper the extra gain above the knee until it reaches unity at the cap.
    float lift=4*get(e,2);
    if(lift>=1){
        float cap=get(e,3);
        m.lift=lift;
        m.ceiling=cap<.0630957f?.0630957f:cap;
        m.knee=.20f*m.ceiling;
        m.slope=.80f/(lift-.20f);
        m.release=.2f;
    }
    m.lift*=1+9*get(e,1);
    float g=u->gain,rel=1.0f/(m.release*u->rate);
    for(int i=0;i<frames;i++){
        float a=in&&in[0]?clean(in[0][i]):0;
        float b=in&&in[1]?clean(in[1][i]):0;
        float x=__builtin_fabsf(a), y=__builtin_fabsf(b);
        float peak=x>y?x:y;
        // Both channels use the larger peak to preserve the stereo image.
        float goal=m.lift;
        if(peak>m.knee/m.lift)
            goal=m.lift*m.slope+(1-m.slope)*(m.knee/peak);
        if(peak*goal>m.ceiling)goal=m.ceiling/peak;
        // Instant attenuation (including the first transient), smooth recovery.
        if(g<0||g>=goal)g=goal;else g+=(goal-g)*rel;
        if(out[0])out[0][i]=(add?out[0][i]:0)+a*g;
        if(out[1])out[1][i]=(add?out[1][i]:0)+b*g;
    }
    u->gain=g;
}
static void process(Effect* e,float** in,float** out,int n){render(e,in,out,n,0);}
static void accumulate(Effect* e,float** in,float** out,int n){render(e,in,out,n,1);}
static intptr_t label(void *p,const char *s){
    if(!p)return 0;
    memcpy(p,s,strlen(s)+1);return 1;
}
static intptr_t dispatch(Effect* e,int op,int i,intptr_t v,void *ptr,float opt){
    Unit *u=(Unit*)e;
    switch(op){
        case 0:return 1;
        case 1:free(u);return 1;
        case 5:return label(ptr,"Ses Arti");
        case 6:return label(ptr,"");
        case 7:return label(ptr,i==0?names[indexOf(e)]:"");
        case 8:return label(ptr,i==0?"Mode":i==1?"Boost":i==2?"Lift":"Peak");
        case 10:if(opt>=8000&&opt<=768000)u->rate=opt;return 1;
        case 11:return 1;
        case 12:u->gain=-1;return 1;
        case 26:return i>=0&&i<4;
        case 35:return 1;
        case 45:case 48:return label(ptr,"Ses Arti Dynamics");
        case 47:return label(ptr,"Ses Arti");
        case 49:return 1000;
        case 58:return 2400;
        default:return 0;
    }
}
__declspec(dllexport) Effect *VSTPluginMain(Dispatch host){
    (void)host;
    Unit *u=(Unit*)calloc(1,sizeof(Unit));
    if(!u)return NULL;
    u->rate=48000;u->gain=-1;u->peak=1000000;
    Effect *e=&u->effect;
    e->magic=0x56737450;e->id=0x53414431;e->version=1000;
    e->programs=1;e->params=4;e->inputs=e->outputs=2;e->flags=16;
    e->object=u;e->dispatch=dispatch;e->set=set;e->get=get;
    e->replace=process;e->add=accumulate;e->ratio=1;
    return e;
}
