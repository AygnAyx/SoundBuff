// Chrome runs this function in an isolated world on the requested tab.
// Inspect the main player only. No page data or media URL leaves the tab.
async function player(host,action){
  if(location.hostname!==host)return 'changed';
  const candidates=[];
  function collect(doc){
    for(const m of doc.querySelectorAll('audio,video')){
      if(m.error||!(m.currentSrc||m.srcObject||m.src||m.querySelector('source')))continue;
      const playing=!m.paused&&!m.ended;
      const score=(playing?32:0)+(!m.muted&&m.volume>0?16:0)+(m.currentTime>0?8:0)
        +(m.readyState>=2?4:0)+(m.getClientRects().length?2:0)+(m===doc.pictureInPictureElement?1:0);
      candidates.push({m,score});
    }
    for(const frame of doc.querySelectorAll('iframe')){
      if(frame.contentDocument)collect(frame.contentDocument);
    }
  }
  collect(document);
  const media=candidates.sort((a,b)=>b.score-a.score)[0]?.m;
  if(!media)return 'none';
  if(action==='pause')media.pause();
  if(action==='play'){
    try{
      await Promise.race([media.play(),new Promise(resolve=>setTimeout(resolve,1500))]);
    }catch{return 'blocked';}
    if(media.paused)return 'blocked';
  }
  return media.paused||media.ended?'paused':'playing';
}

export async function playback(tab,action='status'){
  try{
    const [frame]=await chrome.scripting.executeScript({
      target:{tabId:tab.id},func:player,args:[tab.host,action]
    });
    return frame?.result||'none';
  }catch{return 'denied';}
}
