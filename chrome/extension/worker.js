import {playback} from './playback.js';
import {bindFullscreen} from './fullscreen.js';
import {site, siteGroup, groupLimit, defaults, options, saved, change, normalize, profileFrom, combined, anchor} from './model.js';

import {icon,forgetIcon} from './icon.js';
let queue = Promise.resolve();
function run(fn){
  const job=queue.then(fn);
  queue=job.catch(()=>{});
  return job;
}
const audioPage=chrome.runtime.getURL('engine.html');
async function hasEngine(){
  return !!(await chrome.runtime.getContexts({documentUrls:[audioPage]})).length;
}
async function engine(op,params={}){
  if(!await hasEngine()){
    if(op==='state')return {sessions:{}, recording:null};
    if(!['start','devices','record'].includes(op)) return;
    await chrome.offscreen.createDocument({url:'engine.html',reasons:['USER_MEDIA','BLOBS'],justification:'Sekme sesini işlemek ve kullanıcı başlatırsa yerel kayıt oluşturmak.'});
  }
  const r=await chrome.runtime.sendMessage({to:'engine',op,...params});
  if(!r||r.error)throw Error(r?.error||'Ses motoru yanıt vermedi.');
  return r.value;
}
bindFullscreen(run, async id => !!(await engine('state')).sessions[id]);


const prefs=async()=>normalize((await chrome.storage.local.get('options')).options);
const managed = async()=> (await engine('state')).sessions;
function profile(t,o,local){
  const data=o.remember&&!t.incognito?local['site:'+site(t.url)]:null;
  return data?profileFrom(data):{...defaults,level:o.initial};
}
async function mark(t,state,o){
  const s=state.sessions[t.id],rec=state.recording;
  await icon(t.id,s?.p||defaults,s?o:{...o,master:100,muted:false},!!t.mutedInfo?.muted,!!rec?.ids.includes(t.id));
}
async function refresh(all=false){
  const state=await engine('state'),o=await prefs();
  await icon(null,defaults,{...o,master:100,muted:false});
  const tabs=await chrome.tabs.query({});
  await Promise.all(tabs.filter(t=>all||state.sessions[t.id]||t.active).map(t=>mark(t,state,o)));
  await publish(state,o,tabs);
}
async function configure(opts){
  await chrome.storage.local.set({options:opts});
  await engine('config',{opts});
  await refresh(true);
}
async function currentTab(id,expected){
  const tab=await chrome.tabs.get(id);
  const host=site(tab.url);
  if(!host||host!==expected)throw Error('Sekme değişti. SoundBuff’ı ilgili web sayfasında tekrar aç.');
  return tab;
}
async function setTab(id,host,patch,save=true,remote=false){
  const tab=await currentTab(id,host);
  const existing=(await managed())[id];
  if(existing && existing.host!==host)throw Error('Sayfa değişti. Yeniden aç.');
  if(remote&&!existing)throw Error('Önce sekmede SoundBuff’ı etkinleştir.');
  const opts=await prefs(),key='site:'+host;
  const local=await chrome.storage.local.get(key);
  const prev=existing?.p||profile(tab,opts,local);
  if(!opts.active && 'level' in patch)patch.level=Math.min(100,patch.level);
  patch=anchor(patch,opts);
  const p=normalize({...prev,...patch},defaults);
  if(existing)await engine('update',{id,p});
  else{
    const streamId=await chrome.tabCapture.getMediaStreamId({targetTabId:id}).catch(()=>{
      throw Error('Ses izni için bu sekmeye geçip SoundBuff simgesine tıkla.');
    });
    await engine('start',{id,host,p,streamId,incognito:tab.incognito,opts});
    try{await currentTab(id,host);}catch(e){await engine('stop',{id});throw e;}
    // A captured tab can play and stop while the popup (and its meter) is closed.
    await rememberSound(id,host);
  }
  const result=(await managed())[id];
  if(!result)throw Error('Sekme sesine erişim sonlandı.');
  if(save && opts.remember && !tab.incognito && Object.keys(patch).some(k=>k in saved(p))){
    const changes=Object.fromEntries(Object.entries(patch).filter(([k])=>k in saved(p)));
    if('cap' in changes && p.level!==prev.level)changes.level=p.level;
    // A temporary output selected in the tab list must not leak into a new site profile.
    const next=change(profile(tab,opts,local),changes);
    await chrome.storage.local.set({[key]:saved(next)});
  }
  await refresh();
  return result;
}
async function setGroupLevel({ids,group,level}){
  const [state,opts,tabs]=await Promise.all([managed(),prefs(),chrome.tabs.query({})]);
  const requested=new Set(ids);
  const members=tabs.filter(t=>requested.has(t.id)&&state[t.id]?.host===site(t.url)&&siteGroup(site(t.url))===group)
                    .map(t=>state[t.id]);
  if(!members.length||members.length!==requested.size||members.some(t=>t.incognito!==members[0].incognito))throw Error('Bağlı sekmeler değişti. Tekrar dene.');
  if(!opts.master)throw Error('Önce genel sesi aç.');
  if(!Number.isInteger(level)||level<0||level>groupLimit(members,opts))throw Error('Ortak ses sınırını kontrol et.');
  const patch=anchor({level},opts);
  await engine('groupLevel',{ids:[...requested],patch});
  if(opts.remember){
    const keys=[...new Set(members.filter(t=>!t.incognito).map(t=>'site:'+t.host))];
    if(keys.length){
      const local=await chrome.storage.local.get(keys);
      const changes=Object.fromEntries(keys.map(k=>[k,saved(change(profileFrom(local[k]),patch))]));
      await chrome.storage.local.set(changes);
    }
  }
  await refresh();
}
async function stop(id){
  await engine('stop',{id});
  await refresh(true);
}
async function view(m){
  const [local,state,tabs,pins]=await Promise.all([chrome.storage.local.get(null),engine('state'),chrome.tabs.query({}),chrome.storage.session.get(['pins','heard'])]);
  const opts=normalize(local.options);
  const incognito=tabs.find(t=>t.id===m.id)?.incognito??false;
  if(connected&&port&&!incognito&&m.id!=null)port.postMessage({tabs:[],watch:true});
  const sessions=Object.fromEntries(Object.entries(state.sessions).filter(([,s])=>s.incognito===incognito));
  return {opts,...state,sessions,connected:connected&&!incognito,windowsKnown:!!local.windowsKnown,windowsApps:incognito?[]:windowsApps,tabs:tabs.filter(t=>t.incognito===incognito&&site(t.url)).map(t=>({
    id:t.id,windowId:t.windowId,host:site(t.url),title:t.title,url:t.url,audible:t.audible,incognito:t.incognito,
    heard:pins.heard?.[t.id]===site(t.url),dismissed:pins.heard?.[t.id]===false,
    muted:t.mutedInfo?.muted,pinned:!!pins.pins?.includes(t.id),
    p:state.sessions[t.id]?.p||profile(t,opts,local)
  }))};
}
async function rememberSound(id,host){
  const heard=(await chrome.storage.session.get('heard')).heard||{};
  if(heard[id]===host)return;
  // false means the user explicitly removed a silent, still-connected tab.
  if(host!==null)heard[id]=host;else delete heard[id];
  await chrome.storage.session.set({heard});
}
async function pin(id,on){
  await chrome.tabs.get(id);
  const ids=new Set((await chrome.storage.session.get('pins')).pins||[]);
  if(on)ids.add(id);else {ids.delete(id);await rememberSound(id,false);}
  await chrome.storage.session.set({pins:[...ids]});
}
function domain(host){
  let value=String(host||'').trim();
  if(!value.includes('://'))value='https://'+value;
  const result=site(value);
  if(!result||result.length>253)throw Error('Geçerli bir site adresi gir.');
  return result;
}
async function updateSite(host,patch){
  host=domain(host);
  const key='site:'+host, data=await chrome.storage.local.get(key);
  patch=anchor(patch,await prefs());
  const p=profileFrom({...profileFrom(data[key]),...patch});
  await chrome.storage.local.set({[key]:saved(p)});
  const sessions=await managed();
  for(const s of Object.values(sessions)){
    if(!s.incognito&&s.host===host){
      await engine('update',{id:s.id,p:normalize({...s.p,...patch},defaults)});
    }
  }
  await refresh();
}
async function backup(){
  const data=await chrome.storage.local.get(null);
  const sites=Object.entries(data).filter(([k])=>k.startsWith('site:')).map(([k,p])=>[k.slice(5),saved(profileFrom(p))]);
  const opts=normalize(data.options);
  delete opts.windowsLink;
  delete opts.micId;
  return {format:'soundbuff-1',options:opts,sites};
}
async function restore(data){
  if((await engine('state')).recording)throw Error('Önce kaydı bitir.');
  if(data?.format!=='soundbuff-1'||!Array.isArray(data.sites)||data.sites.length>5000||!data.options||typeof data.options!=='object')
    throw Error('Geçerli bir SoundBuff yedeği seç.');
  const opts=normalize({...data.options,windowsLink:(await prefs()).windowsLink});
  const values={options:opts,windowsKnown:!!(await chrome.storage.local.get('windowsKnown')).windowsKnown};
  for(const [host,v] of data.sites)values['site:'+domain(host)]=saved(profileFrom(v));
  const old=Object.keys(await chrome.storage.local.get(null));
  await chrome.storage.local.set(values);
  await chrome.storage.local.remove(old.filter(k=>!Object.hasOwn(values,k)));
  await chrome.storage.session.remove(['pins','heard']);
  await engine('config',{opts});
  for(const s of Object.values(await managed())){
    const p=profile({url:'https://'+s.host,incognito:s.incognito},opts,values);
    await engine('update',{id:s.id,p:{...p,mute:s.p.mute},restore:true});
  }
  await refresh(true);
}
async function handle(m){
  switch(m.op){
    case 'view':return view(m);
    case 'windows':{
      if(!(await prefs()).windowsLink)return;
      if(!connected){await link(true);return;}
      port.postMessage({tabs:[],open:true});return;
    }
    case 'groupLevel':return setGroupLevel(m);
    case 'set':return setTab(m.id,m.host,m.patch,m.save);
    case 'heard':{
      const ids=new Set(m.ids);
      for(const t of await chrome.tabs.query({}))if(ids.has(t.id)&&site(t.url))await rememberSound(t.id,site(t.url));
      return;
    }
    case 'pin':return pin(m.id,m.on);
    case 'devices':return engine('devices');
    case 'list':return (await backup()).sites.sort(([a],[b])=>a.localeCompare(b));
    case 'forget':return chrome.storage.local.remove('site:'+domain(m.host));
    case 'site':return updateSite(m.host,m.patch);
    case 'export':return backup();
    case 'import':return restore(m.data);
    case 'reset':return restore({format:'soundbuff-1',options,sites:[]});
    case 'settings':{
      const opts=normalize({...await prefs(),...m.patch});
      if(!opts.active&&'master' in m.patch)opts.master=Math.min(100,opts.master);
      if('windowsLink' in m.patch&&!opts.windowsLink)await link(false);
      await configure(opts);
      if(m.patch.windowsLink)await link(true);
      return opts;
    }
    case 'ended':return refresh(true);
    case 'refresh':return refresh();
    case 'record':{
      if(!m.ids.length&&!m.mic)throw Error('En az bir kaynak seç.');
      const state=await engine('state');
      if(!m.ids.every(id=>state.sessions[id]))throw Error('Kaynak artık aktif değil.');
      const v=await engine('record',{ids:m.ids,mic:m.mic,raw:m.raw,micId:m.micId||''});
      await refresh();return v;
    }
    case 'pause':case 'finish':{
      const v=await engine(m.op);await refresh();return v;
    }
  }
}
chrome.runtime.onMessage.addListener((m,s,reply)=>{
  if(m.to!=='worker'||s.id!==chrome.runtime.id)return;
  run(()=>handle(m)).then(value=>reply({value}),e=>reply({error:e.message}));
  return true;
});

chrome.tabs.onRemoved.addListener(id=>run(async()=>{
  forgetIcon(id);
  await chrome.storage.session.remove(['draft:'+id,'micReady:'+id]);
  await rememberSound(id,null);
  const pins=(await chrome.storage.session.get('pins')).pins||[];
  if(pins.includes(id))await chrome.storage.session.set({pins:pins.filter(n=>n!==id)});
  if((await managed())[id])await stop(id);else if(connected)await refresh();
}));
chrome.tabs.onUpdated.addListener((id,changes,tab)=>{
  if('audible' in changes||changes.url)run(async()=>{
    const host=site(tab.url);
    if(host&&(tab.audible||('audible' in changes&&!changes.url)))await rememberSound(id,host);
    else if(changes.url&&(await chrome.storage.session.get('heard')).heard?.[id]!==host)await rememberSound(id,null);
  });
  if(connected&&!tab.incognito&&('audible' in changes||changes.title||changes.mutedInfo||changes.url))run(async()=>{
    await publish(await engine('state'),await prefs(),await chrome.tabs.query({}));
  });
  if(!changes.url&&!changes.mutedInfo&&changes.status!=='complete')return;
  run(async()=>{
    const state=await engine('state'),s=state.sessions[id];
    forgetIcon(id);
    if(s&&site(tab.url)!==s.host)await stop(id);
    else await mark(tab,state,await prefs());
  });
});
// Native messaging stays local. Never publish URLs, private tabs or audio buffers.
let port, connected=false, windowsApps=[];
const retryAlarm='soundbuff-windows';
async function publish({sessions,recording},opts,tabs){
  if(!connected||!port||!opts.windowsLink)return;
  const channel=port;
  const visible=new Map(tabs.filter(t=>!t.incognito).map(t=>[t.id,t]));
  const channels=Object.values(sessions).filter(s=>!s.incognito&&visible.has(s.id)&&site(visible.get(s.id).url)===s.host)
    .slice(0,128).map(({id,host,p,audible})=>({
      id,host,title:(visible.get(id).title||host).slice(0,160),level:combined(p,opts).level,
      cap:opts.active?p.cap:Math.min(100,p.cap),mute:p.mute||!!visible.get(id).mutedInfo?.muted,
      audible:!!audible||!!visible.get(id).audible,recording:!!recording?.ids.includes(id)
    }));
  const heard=(await chrome.storage.session.get('heard')).heard||{};
  const permission=await chrome.permissions.contains({origins:['http://*/*','https://*/*']});
  const extra=[...visible.values()].filter(t=>site(t.url)&&!sessions[t.id]&&(t.audible||heard[t.id]===site(t.url)))
    .sort((a,b)=>Number(b.audible)-Number(a.audible)).slice(0,128-channels.length);
  const native=await Promise.all(extra.map(async t=>{
    const host=site(t.url);
    const player=permission?await playback({...t,host}):null;
    const direct=!!player&&['playing','paused'].includes(player.state);
    return {id:t.id,host,title:(t.title||host).slice(0,160),level:direct?player.level:0,cap:100,
      mute:!!t.mutedInfo?.muted||!!player?.muted,audible:!!t.audible,unlinked:true,direct};
  }));
  if(port===channel&&connected)channel.postMessage({tabs:[...channels,...native],master:Math.min(opts.master,opts.active?500:100),muted:opts.muted,active:opts.active});
}
function clearLink(){
  if(port)port.disconnect();
  port=null;connected=false;windowsApps=[];
}
async function retryWindows(){
  if(!port&&(await prefs()).windowsLink)chrome.alarms.create(retryAlarm,{delayInMinutes:1});
}
chrome.permissions.onAdded.addListener(()=>run(refresh));
chrome.permissions.onRemoved.addListener(()=>run(refresh));
chrome.alarms.onAlarm.addListener(a=>{
  if(a.name===retryAlarm)run(async()=>link((await prefs()).windowsLink));
});
async function link(enable){
  if(!enable){clearLink();await chrome.alarms.clear(retryAlarm);return;}
  if(port||(await chrome.runtime.getPlatformInfo()).os!=='win')return;
  let channel;
  try{channel=chrome.runtime.connectNative('com.soundbuff.tabs');}
  catch{await retryWindows();return;}
  port=channel;
  channel.onDisconnect.addListener(()=>{
    void chrome.runtime.lastError;
    if(port===channel){port=null;connected=false;windowsApps=[];run(retryWindows);}
  });
  channel.onMessage.addListener(msg=>run(async()=>{
    if(channel!==port||!msg)return;
    if(typeof msg.ready==='boolean'){
      connected=msg.ready;
      if(connected){await chrome.alarms.clear(retryAlarm);await chrome.storage.local.set({windowsKnown:true});await refresh();}
      else windowsApps=[];
      return;
    }
    if(!connected)return;
    if(Array.isArray(msg.apps)){
      windowsApps=msg.apps.filter(a=>a&&typeof a.name==='string'&&Number.isInteger(a.level)&&a.level>=0&&a.level<=500)
        .slice(0,128).map(a=>({name:a.name.slice(0,120),level:a.level,muted:!!a.muted}));
      return;
    }
    const opts=await prefs();
    if(!opts.windowsLink)return;
    if(Number.isInteger(msg.master)&&msg.master>=0&&msg.master<=(opts.active?500:100)&&typeof msg.muted==='boolean'){
      if(msg.master!==opts.master||msg.muted!==opts.muted)await configure({...opts,master:msg.master,muted:msg.muted});
      return;
    }
    if(msg.watchTabs){await refresh();return;}
    if(!Number.isInteger(msg.id))return;
    const s=(await managed())[msg.id];
    if(!s){
      const tab=await currentTab(msg.id,msg.host);
      if(tab.incognito)return;
      if(typeof msg.mute==='boolean'){await chrome.tabs.update(tab.id,{muted:msg.mute});if(!msg.mute&&await chrome.permissions.contains({origins:['http://*/*','https://*/*']}))await playback({...tab,host:msg.host},'unmute');}
      else if(Number.isInteger(msg.level)&&msg.level>=0&&msg.level<=100&&await chrome.permissions.contains({origins:['http://*/*','https://*/*']})){
        await playback({...tab,host:msg.host},'volume',msg.level);
      }
      await refresh();return;
    }
    if(s.incognito||s.host!==msg.host)return;
    if(opts.master&&Number.isInteger(msg.level)&&msg.level>=0&&msg.level<=500)
      await setTab(s.id,s.host,{level:msg.level},false,true);
    else if(typeof msg.mute==='boolean'){
      const tab=await currentTab(s.id,s.host);
      if(!msg.mute&&tab.mutedInfo?.muted)await chrome.tabs.update(s.id,{muted:false});
      await setTab(s.id,s.host,{mute:msg.mute},false,true);
    }
  }));
}
run(async()=>{
  const local=await chrome.storage.local.get(['options','popupLayout','popupExpanded']);
  if(local.popupLayout){
    await chrome.storage.local.set({options:normalize({...local.options,layout:local.popupLayout,lastExpanded:local.popupExpanded})});
    await chrome.storage.local.remove(['popupLayout','popupExpanded']);
  }
  await link((await prefs()).windowsLink);
  await refresh(true);
});
