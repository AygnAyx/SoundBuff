// Build against SpeexDSP 1.2.1. See SpeexDSP-LICENSE.txt.
#include <stdlib.h>
#include "speex/speex_echo.h"
#include "speex/speex_preprocess.h"

typedef struct {
 SpeexPreprocessState *pre;
 SpeexEchoState *echo;
} Voice;

__declspec(dllexport) void voice_free(Voice *v) {
 if (!v) return;
 if (v->pre) speex_preprocess_state_destroy(v->pre);
 if (v->echo) speex_echo_state_destroy(v->echo);
 free(v);
}

__declspec(dllexport) Voice *voice_create(int suppression, int agc, int echo) {
 int rate=48000, denoise=suppression<0, max_gain=12, target=9500;
 Voice *v=calloc(1,sizeof(*v));
 if (!v) return NULL;
 v->pre=speex_preprocess_state_init(480,rate);
 if (!v->pre) goto fail;
 speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_DENOISE,&denoise);
 if (denoise) speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_NOISE_SUPPRESS,&suppression);
 speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_AGC,&agc);
 speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_AGC_MAX_GAIN,&max_gain);
 speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_AGC_TARGET,&target);
 if (echo) {
  v->echo=speex_echo_state_init(480,9600);
  if (!v->echo) goto fail;
  speex_echo_ctl(v->echo,SPEEX_ECHO_SET_SAMPLING_RATE,&rate);
  speex_preprocess_ctl(v->pre,SPEEX_PREPROCESS_SET_ECHO_STATE,v->echo);
 }
 return v;
fail:
 voice_free(v);
 return NULL;
}

__declspec(dllexport) void voice_process(Voice *v,short *mic,short *reference,short *out) {
 if (v->echo) speex_echo_cancellation(v->echo,mic,reference,out);
 else for (int i=0;i<480;i++) out[i]=mic[i];
 speex_preprocess_run(v->pre,out);
}
