import {tone,combined} from './model.js';

export function draw(size,color,mute,recording){
  const ctx=new OffscreenCanvas(size,size).getContext('2d');
  ctx.scale(size/64,size/64);
  ctx.lineCap=ctx.lineJoin='round';
  ctx.fillStyle=color;ctx.beginPath();ctx.roundRect(0,0,64,64,19);ctx.fill();
  ctx.lineWidth=6;ctx.strokeStyle='#112d2b';
  ctx.stroke(new Path2D('M10 30V36M21 30V44M32 12V51M21 22L32 11L43 22M43 30V44M54 30V36'));
  if(mute){
    ctx.lineWidth=9;ctx.strokeStyle='#f02d42';
    ctx.stroke(new Path2D('M5 59L59 5'));
  }
  if(recording){ctx.beginPath();ctx.arc(54,54,9,0,Math.PI*2);ctx.fillStyle='#ed3148';ctx.fill();ctx.lineWidth=3;ctx.strokeStyle='white';ctx.stroke();}
  return ctx.getImageData(0,0,size,size);
}
const cache=new Map();
export async function icon(tabId,p,o,muted=false,rec=false){
  const {level,muted:quiet}=combined(p,o);
  const mute=quiet||muted;
  const color=mute?'#fff':!o.active?'#9da3ad':tone(level);
  const sig=[color,mute,rec].join(':');
  if(cache.get(tabId)===sig)return;
  const imageData={};
  for(const size of [16,24,32,48])imageData[size]=draw(size,color,mute,rec);
  const target=tabId==null?{}:{tabId};
  try{
    // Chrome can report a stale tab through lastError even when awaiting setIcon.
    // Consume it inside the callback and never cache a failed update.
    await new Promise((resolve,reject)=>{
      chrome.action.setIcon({...target,imageData},()=>{
        const error=chrome.runtime.lastError;
        if(error)reject(new Error(error.message));
        else resolve();
      });
    });
    cache.set(tabId,sig);
  }catch(error){
    cache.delete(tabId);
    if(tabId==null||!/No tab with id|Invalid tab ID/i.test(error.message))throw error;
  }
}
export function forgetIcon(id){cache.delete(id);}
