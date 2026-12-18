"""Exercise the built audio processor in memory, without any playback."""
import ctypes as c, math, struct, wave, pathlib
from ctypes import c_int as I, c_void_p as P, c_float as F
path=pathlib.Path(__file__).resolve().parent
lib=c.CDLL(str(path/'SesArtiDynamics.dll'))
lib.VSTPluginMain.restype=P
lib.VSTPluginMain.argtypes=[P]
dispatch=c.CFUNCTYPE(c.c_ssize_t,P,I,I,c.c_ssize_t,P,F)
set_param=c.CFUNCTYPE(None,P,I,F)
get_param=c.CFUNCTYPE(F,P,I)
process=c.CFUNCTYPE(None,P,P,P,I)
def check(mode,rate):
    e=lib.VSTPluginMain(None)
    addr=lambda offset:P.from_address(e+offset).value
    call=dispatch(addr(8))
    assert I.from_address(e).value==0x56737450
    call(e,0,0,0,None,0)
    call(e,10,0,0,None,rate)
    call(e,11,0,256,None,0)
    set_param(addr(24))(e,0,mode/4)
    assert get_param(addr(32))(e,0)==mode/4
    name=c.create_string_buffer(8)
    call(e,8,0,0,name,0)
    assert name.value==b'Mode'
    call(e,12,0,1,None,0)
    render=process(addr(120))
    def audio(amplitude,n):
        a=(F*n)(*([amplitude]*n))
        b=(F*n)(*([-amplitude/2]*n))
        buffers=(P*2)(c.addressof(a),c.addressof(b))
        render(e,buffers,buffers,n)
        assert all(math.isfinite(v) for v in a)
        assert all(abs(a[k]+2*b[k])<1e-6 for k in range(n))
        return a
    quiet=audio(0.01,128)[0]
    ceiling=[.891251,.501188,.707946,.891251,.891251][mode]
    peak=audio(10,1)[0]
    assert abs(peak-ceiling)<1e-5
    assert abs(quiet/.01-[1.41254,1.99526,1.6788,1.1885,1][mode])<.001
    for n in range(6):
        assert max(audio(1,128))<=ceiling+.00001
    assert audio(.01,rate*2)[-1]>.99*quiet
    assert audio(float('nan'),1)[0]==0
    set_param(addr(24))(e,1,1)
    call(e,12,0,1,None,0)
    assert abs(audio(.001,1)[0]-quiet)<1e-5
    assert abs(audio(1,1)[0]-ceiling)<1e-5
    if mode==4:
        for gain,limit in [(0,0),(3,-1),(5.5,-8.5),(12,-24)]:
            set_param(addr(24))(e,2,10**(gain/20)/4)
            set_param(addr(24))(e,3,10**(limit/20))
            call(e,12,0,1,None,0)
            assert abs(audio(.0001,1)[0]-.001*10**(gain/20))<1e-7
            assert abs(audio(1,1)[0]-10**(limit/20))<1e-5
            assert max(audio(1,200))<=10**(limit/20)+.00001
    call(e,12,0,0,None,0);call(e,1,0,0,None,0)
    if rate==48000:print(mode, 'quiet lift %+.1f dB, peak %.1f dBFS'%(20*math.log10(quiet/.01),20*math.log10(peak)))
for mode in range(5):
    for rate in (44100,48000,96000):check(mode,rate)
with wave.open(str(path/'probe.wav'),'wb') as w:
    w.setparams((2,2,48000,0,'NONE','not compressed'))
    w.writeframes(b''.join(struct.pack('<hh',v,-v//2) for v in [32]*4800+[32760]*4800+[32]*4800))
