export const bands = [32,64,125,250,500,1000,2000,4000,8000,16000];
export const presets = {
  'Düz': bands.map(()=>0),
  'Müzik':[3,3,1,0,-1,0,1,2,2,1],
  'Konuşma':[-6,-5,-3,-1,0,2,4,3,0,-2],
  'Sinema':[4,3,1,0,-1,1,2,2,1,1],
  'Bas':[5,6,4,2,0,0,0,0,0,0],
  'Gece':[-5,-3,-2,0,1,2,2,0,-2,-4]
};
export const defaults = {level:100, basis:100, cap:500, mute:false, eq:presets['Düz'], effect:'Kapalı', localFx:false, sink:'', pan:0};
export const effects=['Kapalı','Derin bas','Radyo','Yankı'];
export const modes={'Dengeli':[-9,16],'Gece':[-16,12],'Hafif':[-4,8]};
export const options = {remember:true,initial:100,windowsLink:true,active:true,master:100,muted:false,
  protect:false,mode:'Dengeli',eq:presets['Düz'],effect:'Kapalı',pan:0,instant:false,mic:false,raw:false,
  micId:'',step:5,layout:'compact',lastExpanded:false};
export const clamp=(v,a,b)=>Math.min(b,Math.max(a,v));
export const gain=level=> level<=100 ? level/100 : 1+(level-100)*9/400;
export const db=level=>level===0?'−∞ dB':(level>100?'+':'')+(20*Math.log10(gain(level))).toFixed(1).replace('.',',')+' dB';
export const position=level=>level<=100?level:100+(level-100)/4;
export const percent=pos=>Math.round(pos<=100?pos:100+4*(pos-100));
export function site(url){
  try{let u=new URL(url); if(/^https?:$/.test(u.protocol))return u.hostname;}catch{}
  return '';
}
// Group display only. Profiles and output choices stay keyed by the original host.
export function siteGroup(host){
  if(['youtube.com','www.youtube.com','m.youtube.com','music.youtube.com'].includes(host))return 'youtube.com';
  return host.replace(/^www\./,'');
}
export function groupLimit(members,opts){
  return Math.min(opts.active?500:100,...members.map(t=>t.p.cap));
}
export function change(prev,patch){
  let next={...prev,...patch};
  next.cap=clamp(next.cap,1,500);
  next.level=clamp(next.level,0,next.cap);
  return next;
}
export function saved(p){
  const {level,basis,cap,eq,effect,localFx,sink,pan}=p;
  return {level,basis,cap,eq,effect,localFx,sink,pan};
}

export function normalize(source,base=options){
  const out={...base};
  if(!source||typeof source!=='object')return out;
  for(const key of Object.keys(base)){
    let v=source[key];
    if(typeof v!==typeof base[key])continue;
    if(key==='eq'){
      if(!Array.isArray(v)||v.length!==10||!v.every(Number.isFinite))continue;
      v=v.map(x=>clamp(Math.round(x),-12,12));
    }else if(typeof v==='number'){
      if(!Number.isFinite(v))continue;
      const [a,b]=({basis:[1,500],pan:[-100,100],step:[1,25],cap:[1,500],initial:[0,100]})[key]||[0,500];
      v=clamp(Math.round(v),a,b);
    }else if(typeof v==='string'){
      const valid={mode:Object.keys(modes),effect:effects,layout:['compact','expanded','last']}[key];
      if(v.length>300||valid&&!valid.includes(v))continue;
    }
    out[key]=v;
  }
  if('level' in out)out.level=Math.min(out.level,out.cap);
  return out;
}
export function profileFrom(data){
  const p=normalize(data,defaults);
  if(data&&data.localFx===undefined)p.localFx=p.effect!=='Kapalı'||!!p.pan||p.eq.some(Boolean);
  return p;
}
export function masterLevel(o){return Math.min(o.master,o.active?500:100);}
export function anchor(patch,o){
  return 'level' in patch?{...patch,basis:masterLevel(o)||100}:patch;
}
// Keep the last manual setting as the reference. Never compound rounding or a cap.
export function combined(p,o){
  const master=masterLevel(o);
  const level=Math.min(o.active?500:100,p.cap,Math.round(p.level*master/(p.basis||100)));
  const boost=gain(level);
  const fx=o.active?(p.localFx?p:o):defaults;
  return {level,master,boost,muted:p.mute||o.muted,eq:fx.eq,effect:fx.effect,pan:fx.pan,
    compression:o.active&&o.protect?modes[o.mode]:[0,1]};
}
export function tone(n){
  return n<=50?'#c4faeb':n<=100?'#80e9cc':n<=300?'#ffcd48':'#ff555f';
}
