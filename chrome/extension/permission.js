import {openMic,micPermission,inputs,micMessage} from './microphone.js';
const $=id=>document.getElementById(id);
const query=new URLSearchParams(location.search);
const purpose=query.get('purpose');
const source=Number(query.get('tab'));
if(purpose==='outputs'){
  $('heading').textContent='Ses çıkışlarına erişim';
  $('why').textContent='Chrome, çıkış aygıtlarının tamamını listelemek için mikrofon izni isteyebilir. Denemede açılan mikrofon hemen kapatılır. Ses kaydedilmez.';
}
async function render(){
  const selected=$('device').value;
  const list=await inputs().catch(()=>[]);
  $('device').replaceChildren(new Option('Sistem varsayılanı',''));
  list.forEach((d,i)=>$('device').add(new Option(d.label||'Mikrofon '+(i+1),d.deviceId)));
  if(list.some(d=>d.deviceId===selected))$('device').value=selected;
  const state=await micPermission();
  $('settings').hidden=state!=='denied';
  $('allow').textContent=state==='granted'?'Mikrofonu denetle':'İzin ver ve denetle';
  if(state==='denied')$('result').textContent=micMessage({name:'NotAllowedError',message:''},state);
}
$('allow').onclick=async()=>{
  $('allow').disabled=true;
  $('result').textContent='Mikrofon denetleniyor…';
  let stream;
  try{
    stream=await openMic($('device').value);
    const label=stream.getAudioTracks()[0]?.label;
    stream.getTracks().forEach(t=>t.stop());
    await render();
    if(purpose!=='outputs'){
      const patch={micId:$('device').value};
      if(purpose==='default')patch.mic=true;
      const reply=await chrome.runtime.sendMessage({to:'worker',op:'settings',patch});
      if(reply?.error){$('result').textContent=reply.error;return;}
    }
    if(purpose==='record'&&source)await chrome.storage.session.set({['micReady:'+source]:Date.now()});
    $('result').textContent=(label||'Mikrofon')+' hazır. Sekmeye dönüp SoundBuff’ı aç.';
    $('settings').hidden=true;
  }catch(error){
    await render();
    const state=await micPermission();
    $('result').textContent=micMessage(error,state);
    $('settings').hidden=state!=='denied'&&error.name!=='NotAllowedError';
    $('allow').textContent='Yeniden dene';
  }finally{
    stream?.getTracks().forEach(t=>t.stop());
    $('allow').disabled=false;
  }
};
$('settings').onclick=()=>chrome.tabs.create({url:'chrome://settings/content/microphone'});
$('back').onclick=async()=>{
  if(source)await chrome.tabs.update(source,{active:true}).catch(()=>{});
  window.close();
};
navigator.mediaDevices?.addEventListener('devicechange',render);
window.addEventListener('focus',()=>{if(!$('allow').disabled)render();});
await render();