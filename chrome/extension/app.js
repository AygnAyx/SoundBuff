import {draw} from './icon.js';
import {tone} from './model.js';
for(const [level,label] of [[40,'%0–50'],[100,'%51–100'],[250,'%101–300'],[450,'%301–500'],[-1,'Pasif'],[-2,'Sessiz']]){
  const item=document.createElement('div'),canvas=document.createElement('canvas');
  canvas.width=canvas.height=64;
  const color=level===-2?'#fff':level===-1?'#9da3ad':tone(level);
  canvas.getContext('2d').putImageData(draw(64,color,level===-2,false),0,0);
  item.append(canvas,label);document.getElementById('legend').append(item);
}
const $=key=>document.getElementById(key),dialog=document.querySelector('dialog');
async function ask(op,data){
  const r=await chrome.runtime.sendMessage({to:'worker',op,data});
  if(r.error)throw Error(r.error);
  return r.value;
}
async function refresh(){
  $('version').textContent='Chrome · v'+chrome.runtime.getManifest().version;
  $('amount').textContent=(await ask('list')).length+' kayıtlı site';
}
window.onunhandledrejection=e=>$('result').textContent=e.reason.message;
$('backup').onclick=async()=>{
  const data=await ask('export');
  const a=document.createElement('a');
  a.href=URL.createObjectURL(new Blob([JSON.stringify(data,null,2)],{type:'application/json'}));
  a.download='SoundBuff-'+new Date().toISOString().slice(0,10)+'.json';
  a.click();setTimeout(()=>URL.revokeObjectURL(a.href),30000);
  $('result').textContent='Yedek indirmeye gönderildi.';
};
$('no').onclick=()=>dialog.close();
function confirmAction(title,op,data){
  $('question').textContent=title;
  $('yes').onclick=async()=>{
    dialog.close();await ask(op,data);await refresh();
    $('result').textContent=op==='reset'?'Ayarlar sıfırlandı.':'Yedek yüklendi.';
  };
  dialog.showModal();
}
$('reset').onclick=()=>confirmAction('Tüm ayarlar ve kayıtlı siteler sıfırlansın mı?','reset');
$('import').onclick=()=>$('file').click();
$('file').onchange=async()=>{
  const file=$('file').files[0];if(!file)return;
  $('file').value='';
  if(file.size>4000000)throw Error('Yedek en fazla 4 MB olabilir.');
  let data;try{data=JSON.parse(await file.text());}catch{throw Error('Yedek okunamadı.');}
  if(data?.format!=='soundbuff-1'||!Array.isArray(data.sites))throw Error('Geçerli bir SoundBuff yedeği seç.');
  confirmAction('Mevcut ayarlar değiştirilsin ve '+data.sites.length+' site yüklensin mi?','import',data);
};
window.onfocus=refresh;
await refresh();