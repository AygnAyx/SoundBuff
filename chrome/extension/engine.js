import {openMic,micMessage,micPermission} from './microphone.js';
import {bands,combined,options} from './model.js';

const sessions=new Map();
let rec=null,notice='',config=options;
const notify=(op,id)=>chrome.runtime.sendMessage({to:'worker',op,id}).catch(()=>{});
const set=(param,value,c)=>param.setTargetAtTime(value,c.currentTime,0.012);
const devices=async()=> (await navigator.mediaDevices.enumerateDevices())
  .filter(d=>d.kind==='audiooutput'&&d.deviceId&&!['default','communications'].includes(d.deviceId))
  .map((d,i)=>({id:d.deviceId,name:d.label||'Çıkış '+(i+1)}));

async function route(s,sink){
  if(!sink&& !s.ctx.sinkId)return;
  if(!s.ctx.setSinkId)throw Error('Bu tarayıcı çıkış seçimini desteklemiyor.');
  await s.ctx.setSinkId(sink);
}
async function update(s,p,restoring=false){
  if(s.p?.sink!==p.sink||s.warning){
    try{await route(s,p.sink);s.warning='';}
    catch{
      if(!restoring)throw Error('Aygıta bağlanılamadı. Önceki çıkış korunuyor.');
      await route(s,'');
      s.warning='Kayıtlı çıkış kullanılamıyor. Varsayılan çıkış etkin.';
    }
  }
  processAudio(s,p);
}
function processAudio(s,p){
  const c=s.ctx;
  const {eq,effect,boost,compression,pan,muted}=combined(p,config);
  s.filters.forEach((f,i)=>set(f.gain,eq[i],c));
  set(s.bass.gain,effect==='Derin bas'?7:0,c);
  set(s.radio.gain,effect==='Radyo'?1:0,c);
  set(s.dry.gain,effect==='Radyo'?0:1,c);
  set(s.echo.gain,effect==='Yankı'?0.36:0,c);
  set(s.boost.gain,boost,c);
  set(s.pan.pan,pan/100,c);
  const [threshold,ratio]=compression;
  set(s.comp.ratio,ratio,c);
  set(s.comp.threshold,threshold,c);
  set(s.direct.gain,ratio===1?1:0,c);
  set(s.guarded.gain,ratio===1?0:1,c);
  set(s.listen.gain,muted?0:1,c);
  s.p=p;
}
async function start({id,host,streamId,p,incognito,opts}){
  config=opts;
  let stream,c;
  try{
    stream=await navigator.mediaDevices.getUserMedia({audio:{mandatory:{chromeMediaSource:'tab',chromeMediaSourceId:streamId}},video:false});
    c=new AudioContext({latencyHint:'interactive'});
    const source=c.createMediaStreamSource(stream);
    const filters=bands.map(hz=>new BiquadFilterNode(c,{type:'peaking',frequency:hz,Q:1.25}));
    const bass=new BiquadFilterNode(c,{type:'lowshelf',frequency:170});
    const radioLow=new BiquadFilterNode(c,{type:'highpass',frequency:360});
    const radioHigh=new BiquadFilterNode(c,{type:'lowpass',frequency:3400});
    const radio=new GainNode(c,{gain:0}), dry=c.createGain();
    const pan=c.createStereoPanner();
    const delay=new DelayNode(c,{delayTime:0.22}), echo=new GainNode(c,{gain:0});
    const boost=c.createGain(),listen=c.createGain(),mix=c.createGain();
    const comp=new DynamicsCompressorNode(c,{knee:4,attack:0.003,release:0.2});
    const analyser=new AnalyserNode(c,{fftSize:1024,smoothingTimeConstant:0.65});
    const clean=c.createMediaStreamDestination(),processed=c.createMediaStreamDestination();
    const signal=new AnalyserNode(c,{fftSize:512});
    source.connect(signal).connect(clean);
    filters.reduce((node,f)=>node.connect(f),source).connect(bass).connect(radioLow).connect(radioHigh);
    bass.connect(delay).connect(echo).connect(mix);
    bass.connect(dry).connect(mix);
    radioHigh.connect(radio).connect(mix);
    const direct=new GainNode(c,{gain:config.active&&config.protect?0:1});
    const guarded=new GainNode(c,{gain:1-direct.gain.value});
    mix.connect(boost).connect(pan);
    pan.connect(comp).connect(guarded).connect(analyser);
    pan.connect(direct).connect(analyser);
    analyser.connect(processed);
    boost.gain.value=0;
    listen.gain.value=0;
    const s={id,host,incognito,ctx:c,stream,direct,guarded,signal,filters,bass,dry,radio,echo,boost,comp,pan,listen,analyser,clean,processed,warning:''};
    await update(s,p,true);
    analyser.connect(listen).connect(c.destination);
    await c.resume();
    if(stream.getAudioTracks()[0].readyState!=='live')throw Error('Akış kapandı.');
    sessions.set(id,s);
    stream.getAudioTracks()[0].onended=()=>{if(sessions.get(id)===s)stop(id).then(()=>notify('ended',id));};
  }catch(e){
    stream?.getTracks().forEach(t=>t.stop());
    await c?.close();
    throw Error('Sekme sesi açılamadı. Başka bir kayıt kullanıyor olabilir. '+e.message);
  }
}
async function stop(id){
  const s=sessions.get(id);
  if(!s)return;
  sessions.delete(id);
  if(rec?.ids.includes(id)){
    rec.ids=rec.ids.filter(n=>n!==id);
    if(!rec.ids.length&&!rec.mic)await finish('Son sekme kapandı.');
  }
  [s.stream,s.clean.stream,s.processed.stream].forEach(x=>x.getTracks().forEach(t=>t.stop()));
  await s.ctx.close();
}
navigator.mediaDevices.ondevicechange=async()=>{
  const list=await devices();
  for(const s of sessions.values()){
    if(!s.p.sink)continue;
    if(!list.some(d=>d.id===s.p.sink)){
      await route(s,'').catch(()=>{});
      s.warning='Çıkış bağlantısı kesildi. Varsayılan çıkışa geçildi.';
    }else if(s.warning)await update(s,s.p,true);
  }
  notify('refresh');
};
function meter(id){
  const s=sessions.get(id);
  if(!s)return [];
  const a=s.analyser, data=new Uint8Array(a.frequencyBinCount);
  a.getByteFrequencyData(data);
  return Array.from({length:14},(_,i)=>{
    const from=Math.floor(Math.pow(1.55,i))-1;
    return Math.max(...data.subarray(from,Math.ceil(Math.pow(1.55,i+1))))/255;
  });
}
function signalActive(s){
  const buf=new Float32Array(512),now=performance.now();
  s.signal.getFloatTimeDomainData(buf);
  if(buf.some(v=>Math.abs(v)>.0001))s.lastSound=now;
  return now-s.lastSound<1500;
}
function info(){
  if(!rec)return null;
  const r=rec;
  return {ids:r.ids,raw:r.raw,mic:!!r.mic,paused:r.writer.state==='paused',bytes:r.bytes,
    ms:r.time+(r.since===null?0:performance.now()-r.since),silent:r.silent};
}
async function record({ids,mic,raw,micId}){
  if(rec)throw Error('Zaten kayıt yapılıyor.');
  let ctx,input;
  try{
    if(mic)input=await openMic(micId);
    ctx=new AudioContext();
    const out=ctx.createMediaStreamDestination(), meter=ctx.createAnalyser();
    meter.connect(out);
    const sources=ids.map(id=>sessions.get(id)[raw?'clean':'processed'].stream);
    if(input)sources.push(input);
    const nodes=sources.map(s=>ctx.createMediaStreamSource(s));
    nodes.forEach(n=>n.connect(meter));
    await ctx.resume();
    const writer=new MediaRecorder(out.stream,{mimeType:'audio/webm;codecs=opus',audioBitsPerSecond:192000});
    const r={ids,raw:!!raw,mic:input,writer,ctx,nodes,chunks:[],bytes:0,time:0,since:performance.now(),silent:false,last:performance.now()};
    const buf=new Float32Array(meter.fftSize);
    writer.ondataavailable=({data})=>{
      if(!data.size)return;
      r.chunks.push(data);r.bytes+=data.size;
      if(r.bytes>=256*1024*1024&&writer.state!=='inactive')finish('256 MB sınırına ulaşıldı.');
    };
    writer.onstop=()=>{
      clearInterval(r.timer);
      input?.getTracks().forEach(t=>t.stop());
      ctx.close();
      if(r.bytes){
        const url=URL.createObjectURL(new Blob(r.chunks,{type:'audio/webm'}));
        const a=document.createElement('a');
        a.download='SoundBuff-'+new Date().toISOString().slice(0,19).replaceAll(':','-')+'.webm';
        a.href=url;a.click();
        setTimeout(()=>URL.revokeObjectURL(url),60000);
        notice=(r.reason||'')+' Kayıt indirmeye gönderildi.';
      }else notice='Kayıt verisi alınamadı.';
      rec=null;
      r.done?.();
      notify('refresh');
    };
    writer.onerror=()=>{r.reason='Kayıt kesildi.';};
    writer.start(1000);
    r.timer=setInterval(()=>{
      meter.getFloatTimeDomainData(buf);
      if(writer.state!=='recording'||buf.some(x=>Math.abs(x)>0.001))r.last=performance.now();
      r.silent=performance.now()-r.last>15000;
    },250);
    if(input)input.getAudioTracks()[0].onended=()=>{
      r.mic=null;
      if(!r.ids.length)finish('Mikrofon bağlantısı kesildi.');
    };
    rec=r;notice='';
  }catch(e){
    input?.getTracks().forEach(t=>t.stop());await ctx?.close();
    throw Error(mic&&!input?micMessage(e,await micPermission()):e.message);
  }
}
async function finish(reason=''){
  if(!rec||rec.writer.state==='inactive')return;
  rec.reason=reason;
  return new Promise(resolve=>{rec.done=resolve;rec.writer.stop();});
}
function pause(){
  if(!rec)return;
  if(rec.writer.state==='paused'){rec.writer.resume();rec.since=performance.now();}
  else{rec.writer.pause();rec.time+=performance.now()-rec.since;rec.since=null;}
}
async function handle(m){
  switch(m.op){
    case 'config':
      config=m.opts;
      for(const s of sessions.values())processAudio(s,s.p);
      return;
    case 'start':return start(m);
    case 'groupLevel':{
      const members=m.ids.map(id=>sessions.get(id));
      if(members.some(s=>!s))throw Error('Sekme bağlantısı kesildi.');
      // Apply the shared level in one pass, keeping each tab's routing, effects and mute.
      for(const s of members)processAudio(s,{...s.p,...m.patch});
      return;
    }
    case 'update':return update(sessions.get(m.id),m.p,m.restore);
    case 'stop':return stop(m.id);
    case 'devices':return devices();
    case 'record':return record(m);
    case 'pause':return pause();
    case 'finish':return finish();
    case 'meter':{
      const audible=[...sessions.values()].filter(signalActive).map(s=>s.id);
      return {meter:meter(m.id),audible,recording:info(),notice};
    }
    case 'state':return {
      sessions:Object.fromEntries([...sessions].map(([id,s])=>[id,{id,host:s.host,p:s.p,incognito:s.incognito,warning:s.warning,output:s.ctx.sinkId||'',audible:signalActive(s)}])),
      recording:info(),notice
    };
  }
}
chrome.runtime.onMessage.addListener((m,s,reply)=>{
  if(m.to!=='engine'||s.id!==chrome.runtime.id)return;
  handle(m).then(value=>reply({value}),e=>reply({error:e.message}));
  return true;
});
