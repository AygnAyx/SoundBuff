import {playback} from './playback.js';
import {micPermission,inputs} from './microphone.js';
import {siteGroup,groupLimit,bands,presets,position,percent,clamp,db,tone,combined,anchor,change,modes,effects} from './model.js';
const $=id=>document.getElementById(id);

const icons={
 link:'M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7L12 5 M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7L12 19',
 headphones:'M3 15v-3a9 9 0 0 1 18 0v3 M3 14a2 2 0 0 1 2-2h2v8H5a2 2 0 0 1-2-2z M21 14a2 2 0 0 0-2-2h-2v8h2a2 2 0 0 0 2-2z',
 screen:'M3 4h18v13H3z M12 17v3 M8 20h8',
 check:'M4 12l5 5L20 6',
 close:'M6 6l12 12M6 18L18 6',pause:'M8 5v14M16 5v14',stop:'M5 5h14v14H5z',play:'M6 4l13 8-13 8z',
 muted:'M3 9h4l5-4v14l-5-4H3z M16 9l6 6m0-6-6 6',
 shield:'M12 2l9 4v5q0 7-9 11Q3 18 3 11V6z M8 11l3 3 5-5',
 external:'M10 4H4v16h16v-6 M14 3h7v7 M21 3L10 14',
 expand:'M4 10V4h6M4 4l6.5 6.5M20 14v6h-6M20 20l-6.5-6.5',
 collapse:'M10 4v6H4M10 10L3 3M14 20v-6h6M14 14l7 7',
 back:'M20 12H4m7-7-7 7 7 7',
 power:'M12 2v9 M7 5.5a9 9 0 1 0 10 0',
 globe:'M3 12h18 M3 12a9 9 0 1 0 18 0 9 9 0 1 0-18 0 M12 3q-8 9 0 18 8-9 0-18',
 small:'M4 6h16v12H4z M4 10h16',
 wide:'M3 3h18v18H3z M3 8h18 M10 8v13',
 history:'M3 5v5h5 M3 10a9 9 0 1 1 2 8 M12 7v5l3 2',
 speaker:'M3 9h4l5-4v14l-5-4H3z M16 8q4 4 0 8 M19 5q7 7 0 14',
 tabs:'M7 8h14v12H7z M3 16V4h14',
 mic:'M9 5a3 3 0 0 1 6 0v7a3 3 0 0 1-6 0z M5 11v1a7 7 0 0 0 14 0v-1 M12 19v3',
 eq:'M4 3v8m0 5v5M12 3v2m0 5v11M20 3v10m0 5v3M2 11h4v5H2z M10 5h4v5h-4z M18 13h4v5h-4z',
 gear:'M10 2h4l.8 2.6 2 .9 2.4-1.1 2.2 3.3-1.6 2.2.2 2.4 2 1.7-1.5 3.6-2.8-.1-1.8 1.5-.2 2.5h-6L9 19l-2-1.2-2.5.4-2-3.6L4 12.5V10L2.4 8l2-3.3 2.8.9 2-1z M8.5 12a3.5 3.5 0 1 0 7 0 3.5 3.5 0 1 0-7 0',
 record:'M3 12a9 9 0 1 0 18 0 9 9 0 1 0-18 0 M9 12a3 3 0 1 0 6 0 3 3 0 1 0-6 0',
 reset:'M4 4v6h6 M4 10a8.5 8.5 0 1 1 1.5 8',
 plus:'M3 12h18M12 3v18',minus:'M3 12h18',arrow:'M9 5l7 7-7 7'
};

function glyph(name){const i=el('i');i.dataset.icon=name;svg(i);return i;}
function svg(i){
  const key=i.dataset.icon;
  const path=Object.hasOwn(icons,key)?icons[key]:icons.globe;
  i.innerHTML='<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="'+path+'"/></svg>';
}
document.querySelectorAll('i[data-icon]').forEach(svg);
function el(tag,txt='',cls=''){
  const e=document.createElement(tag);e.textContent=txt;e.className=cls;return e;
}

function btn(name,label,action,show=false){
  const b=el('button','','ico');
  b.title=label;b.setAttribute('aria-label',label);b.append(glyph(name));
  if(show)b.append(label);b.onclick=action;return b;
}
function fill(b,name,label){b.replaceChildren(glyph(name),label);}
function choices(select,values,current){
  for(const v of values)select.add(Array.isArray(v)?new Option(v[1],v[0]):new Option(v,v));
  if(current!==undefined)select.value=current;
  return select;
}
function row(text,element){
  const node=el('label',text);
  node.append(element);return node;
}
let deadline;
function warn(reason){
  const msg=reason?.message||String(reason);
  if($('dialog').open){$('dialogMessage').textContent=msg;return;}
  clearTimeout(deadline);$('toast').hidden=false;$('toast').textContent=msg;
  deadline=setTimeout(()=>$('toast').hidden=true,5000);
}
window.onunhandledrejection=e=>warn(e.reason);
async function ask(op,data={}){
  const r=await chrome.runtime.sendMessage({to:'worker',op,...data});
  if(r.error)throw Error(r.error);
  return r.value;
}
const [sourceTab]=await chrome.tabs.query({currentWindow:true,active:true});
const id=sourceTab?.id;
async function focusTab(t){
  const dest=await chrome.tabs.update(t.id,{active:true});
  if(dest.windowId!==sourceTab?.windowId)await chrome.windows.update(dest.windowId,{focused:true});
}
let data,tab,o,view='home',compact,recording,planning=false,selected=new Set(),sounds=new Set(),busy=0,editCount=0;
let master,currentBar,watchKey='',micOK=false;
const backgroundOrigins=['http://*/*','https://*/*'];
let backgroundGranted=false,backgroundChecking=false;
async function refreshBackgroundPermission(){
  backgroundGranted=await chrome.permissions.contains({origins:backgroundOrigins});
  $('backgroundAccess').hidden=backgroundGranted;
  $('backgroundPermission').checked=backgroundGranted;
}
async function changeBackgroundPermission(enable){
  if(backgroundChecking)return;
  backgroundChecking=true;
  try{
    if(enable){
      if(!await chrome.permissions.request({origins:backgroundOrigins}))warn('Arka plan denetimi için site erişimi gerekli.');
    }else await chrome.permissions.remove({origins:backgroundOrigins});
    await refreshBackgroundPermission();
    if(view==='tabs')drawList(true);
  }catch(e){warn(e);}
  finally{backgroundChecking=false;$('backgroundPermission').checked=backgroundGranted;}
}
$('backgroundAccess').onclick=()=>changeBackgroundPermission(true);
$('backgroundPermission').onchange=e=>changeBackgroundPermission(e.target.checked);
chrome.permissions.onAdded.addListener(()=>refreshBackgroundPermission().then(()=>{if(data&&view==='tabs')drawList(true);}));
chrome.permissions.onRemoved.addListener(()=>refreshBackgroundPermission().then(()=>{if(data&&view==='tabs')drawList(true);}));

const getTab=n=>data.tabs.find(t=>t.id===n);
const audible=t=>!!t.audible||!!data.sessions[t.id]&&sounds.has(t.id);
const heard=new Map();
const present=t=>t.id===id||audible(t)||t.pinned||t.heard||heard.get(t.id)===t.host||
  (!t.dismissed&&data.sessions[t.id]?.host===t.host);
function retainAudible(){
  const ids=[];
  for(const t of data.tabs){
    if(audible(t)&&heard.get(t.id)!==t.host){
      heard.set(t.id,t.host);ids.push(t.id);
    }
  }
  if(ids.length)ask('heard',{ids}).catch(warn);
}
const name=t=>siteGroup(t.host)==='youtube.com'?'YouTube':siteGroup(t.host);
function logo(t){
  const img=el('img','','favicon');
  const src=new URL(chrome.runtime.getURL('/_favicon/'));
  src.searchParams.set('pageUrl',t.url);src.searchParams.set('size','32');
  img.onerror=()=>img.replaceWith(glyph('globe'));img.src=src.href;img.alt='';return img;
}
function dialog(title,...children){
  $('dialogTitle').textContent=title;$('dialogMessage').textContent='';
  $('dialogBody').replaceChildren(...children);if(!$('dialog').open)$('dialog').showModal();
}
$('close').onclick=()=>$('dialog').close();
$('dialog').onclick=e=>{
  const box=$('dialog').getBoundingClientRect();
  if(e.target===$('dialog')&&(e.clientX<box.left||e.clientX>box.right||e.clientY<box.top||e.clientY>box.bottom))$('dialog').close();
};
async function load(){
  const rev=editCount;
  const next=await ask('view',{id});
  if(rev!==editCount||busy)return;
  data=next;o=data.opts;tab=getTab(id);recording=data.recording;
}
async function commit(action){
  busy++;editCount++;
  try{return await action();}
  catch(e){warn(e);return null;}
  finally{
    if(!--busy){await load();paint();}
  }
}
function setting(patch){
  Object.assign(o,patch);paint();
  return commit(()=>ask('settings',{patch}));
}
function setTab(t,patch,save=true){
  if('level' in patch&&!o.master){warn('Önce genel sesi %0’ın üzerine çıkar.');paint();return;}
  t.p=change(t.p,anchor(patch,o));
  paint();
  return commit(()=>ask('set',{id:t.id,host:t.host,patch,save}));
}
function layout(small,save=true){
  compact=small;document.body.classList.toggle('compact',compact);
  if(small)closeMixer();
  if(save)setting({lastExpanded:!small});
}
function volume(label,send,primary=false){
  const node=el('div','','volume'),track=el('div','','track'),bar=el('input'),tip=el('span','','tip'),marks=el('div','','ticks'),block=el('div','','block');
  Object.assign(bar,{type:'range',min:0,max:200,step:.25});
  bar.setAttribute('aria-label',label);tip.hidden=true;
  if(primary)bar.id='level';
  track.append(bar,block,tip);node.append(track,marks);
  let max=500;
  const apply=n=>{if(!bar.disabled){n=clamp(n,0,max);draw(n,max);send(n);}};
  for(const n of [0,50,100,300,500]){
    const tag=el('button','%'+n);tag.onclick=()=>apply(n);tag.dataset.n=n;marks.append(tag);
  }
  bar.oninput=()=>apply(percent(+bar.value));
  bar.onwheel=e=>{if(!bar.disabled){e.preventDefault();apply(percent(+bar.value)-Math.sign(e.deltaY)*o.step);}};
  bar.onpointermove=e=>{
    const rect=bar.getBoundingClientRect(),x=clamp(e.clientX-rect.left,8,rect.width-8);
    tip.textContent='%'+percent((x-8)/(rect.width-16)*200);
    tip.style.left=clamp(x,23,rect.width-23)+'px';tip.hidden=false;
  };
  bar.onpointerleave=bar.onblur=()=>tip.hidden=true;
  function draw(n,limit=500,disabled=false){
    max=limit;n=Math.min(max,n);
    const x=position(n)/2,col=tone(n);
    bar.value=position(n);bar.disabled=disabled;bar.setAttribute('aria-valuetext','%'+n);
    const gradient='#fff 0%,#80e9cc '+Math.min(x,50)+'%,'+(x>50?'#ffdb47 50%,'+col+' '+x+'%,':'');
    bar.style.setProperty('--tone',col);
    bar.style.setProperty('--fill','linear-gradient(90deg,'+gradient+'#43516a '+x+'%)');
    block.hidden=max===500;block.style.width=(100-position(max)/2)+'%';
    for(const b of marks.children){b.disabled=disabled||+b.dataset.n>max;b.classList.toggle('selected',+b.dataset.n===n);}
  }
  return {node,draw};
}
let outputNames=new Map();
async function listOutputs(){
  const items=await ask('devices');
  outputNames=new Map(items.map(d=>[d.id,d.name]));
  return items;
}
async function outputPicker(t){
  const box=el('div','','outputPicker');
  const info=el('div','','outputTitle'),text=el('span',t.title||name(t),'name');
  text.title=text.textContent;
  info.append(logo(t),text);
  box.append(info,el('p','Yalnızca bu sekmenin ses çıkışı değişir.'));
  dialog('Ses çıkışı',box);
  const devices=await listOutputs();
  if(!box.isConnected||!$('dialog').open)return;
  const active=data.sessions[t.id]?.output||'';
  for(const item of [{id:'',name:'Sistem varsayılanı'},...devices]){
    const b=el('button','','outputChoice');
    b.append(glyph(item.id?'headphones':'screen'),el('span',item.name));
    b.setAttribute('aria-pressed',String(item.id===active));
    if(item.id===active)b.append(glyph('check'));
    b.onclick=async()=>{
      if(!data.sessions[t.id])return warn('Sekme bağlantısı kesildi.');
      for(const option of box.querySelectorAll('button'))option.disabled=true;
      const result=await setTab(getTab(t.id),{sink:item.id},false);
      if(result&&result.output===item.id){
        if(box.isConnected)$('dialog').close();
      }else{
        for(const option of box.querySelectorAll('button'))option.disabled=false;
        if(result)warn('Ses çıkışı değiştirilemedi.');
      }
    };
    box.append(b);
  }
  if(!devices.length){
    const access=el('button','Çıkış aygıtlarını göster','link');
    access.onclick=()=>permission('outputs');
    box.append(access);
  }
  if(data.sessions[t.id]?.warning)$('dialogMessage').textContent=data.sessions[t.id].warning;
}
function mediaButton(t,onStatus){
  const button=btn('play','Oynatıcı aranıyor');
  button.classList.add('playback');
  let pending=false,state='',last=0;
  button.disabled=true;
  const titles={playing:'Duraklat',paused:'Oynat',none:'Desteklenen oynatıcı bulunamadı',
    denied:'Bu sekmede SoundBuff’ı aç',changed:'Sekme değişti'};
  async function sync(action){
    if(pending)return;
    pending=true;
    const result=await playback(t,action);
    let next=result.state;
    onStatus(result);
    if(action)ask('refresh').catch(warn);
    if(next==='blocked'){
      warn('Oynatma engellendi. Videoyu veya sesi sekmede başlat.');
      next='paused';
    }else if(action&&next!=='playing'&&next!=='paused')warn(titles[next]);
    if(next!==state){
      button.replaceChildren(glyph(next==='playing'?'pause':'play'));
      button.title=titles[next];
      button.setAttribute('aria-label',button.title+' · '+t.title);
      button.disabled=!['playing','paused'].includes(next);
      button.dataset.state=state=next;
    }
    pending=false;
    last=Date.now();
  }
  button.onclick=()=>sync(state==='playing'?'pause':'play');
  button.refresh=()=>{
    if(Date.now()-last<2000||!button.isConnected||!button.getClientRects().length)return;
    const r=button.getBoundingClientRect(),list=$('tabList').getBoundingClientRect();
    if(r.top<list.bottom&&r.bottom>list.top)sync();
  };
  return button;
}
function makeRow(t,mini=false,grouped=false){
  const box=el(mini?'div':'section','','channel'),head=el('div','','channelHead');
  const desc=el('div','','desc'),title=el('button',mini?name(t):t.title||name(t),'tabtitle');
  title.title=t.title;title.onclick=()=>focusTab(t);
  desc.append(title);
  let output,deviceName;
  if(!mini){
    output=el('button','','tabOutput');
    deviceName=el('span','','name');
    output.append(glyph('headphones'),deviceName,glyph('arrow'));
    output.onclick=()=>outputPicker(getTab(t.id));
    desc.append(output);
    box.classList.toggle('currentTab',t.id===id);
  }
  const mute=btn('speaker','Sessize al',async()=>{
    const current=getTab(t.id);
    if(!current)return;
    if(current.muted){await chrome.tabs.update(t.id,{muted:false});await load();paint();return;}
    if(!data.sessions[t.id]&&(t.id!==id||canDirect())){
      if(canDirect()&&direct.muted){direct=await playback(current,'unmute');draw();return;}
      await chrome.tabs.update(t.id,{muted:true});await load();paint();return;
    }
    await setTab(current,{mute:!current.p.mute});
  });
  const gear=btn('gear','Site ayarları',()=>siteDialog(getTab(t.id)));
  if(!grouped)head.append(logo(t));
  let direct=null,directBusy=false,directPending=null;
  const canDirect=()=>backgroundGranted&&!data.sessions[t.id]&&direct&&['playing','paused'].includes(direct.state);
  const play=mini?null:mediaButton(t,result=>{if(!directBusy){direct=result;draw();}});
  if(grouped)head.append(play);
  head.append(desc);
  if(!grouped&&play)head.append(play);
  head.append(gear,mute);box.append(head);
  async function directVolume(level){
    directPending=level;
    if(directBusy)return;
    directBusy=true;
    try{
      while(directPending!==null){
        const desired=directPending;directPending=null;
        const current=getTab(t.id);
        if(!current||!canDirect())break;
        const result=await playback(current,'volume',desired);
        if(!['playing','paused'].includes(result.state)||result.level!==desired){
          direct=result;warn('Oynatıcı ses düzeyini değiştirmedi.');break;
        }
        direct=result;
      }
    }finally{directBusy=false;directPending=null;draw();ask('refresh').catch(warn);}
  }
  const vol=volume('Sekme sesi · '+(grouped?t.title:name(t)),n=>{
    if(canDirect())directVolume(n);
    else if(data.sessions[t.id]||t.id===id)setTab(getTab(t.id),{level:n,mute:false});
  });
  box.append(vol.node);
  const help=el('button','','link tabHelp');
  help.onclick=()=>focusTab(t);
  box.append(help);
  function draw(){
    const now=getTab(t.id);if(!now)return;
    const p=now.p,limit=o.active?p.cap:Math.min(100,p.cap);
    const ready=!!data.sessions[t.id],native=canDirect(),n=native?direct.level:combined(p,o).level;
    const quiet=now.muted||(native?direct.muted:p.mute);
    title.textContent=mini?name(now):now.title||name(now);
    if(grouped&&siteGroup(now.host)==='youtube.com')title.textContent=title.textContent.replace(/ - YouTube$/,'');
    if(!mini){
      const sink=data.sessions[t.id]?.output;
      const label=!ready?(native?'Oynatıcı sesi · %0–100':'Bağlı değil'):sink?outputNames.get(sink)||'Özel ses çıkışı':'Sistem varsayılanı';
      deviceName.textContent=label;
      output.disabled=!ready;
      output.title=ready?'Ses çıkışını değiştir · '+label:native?'Doğrudan oynatıcı sesi. Çıkış ve yükseltme için bu sekmede SoundBuff’ı aç.':'Önce sekmede SoundBuff’ı aç';
      output.setAttribute('aria-label',output.title);
      output.classList.toggle('assigned',!!sink);
      title.classList.toggle('playing',audible(now)&&!quiet);
    }
    title.title=(now.title||name(now))+' · '+(ready?'Sekme sesi':native?'Oynatıcı sesi':'Hedef')+' %'+n;
    mute.replaceChildren(glyph(quiet?'muted':'speaker'));mute.classList.toggle('quiet',quiet);
    mute.title=quiet?'Sesi aç':'Sessize al';mute.setAttribute('aria-label',mute.title);
    if(!directBusy)vol.draw(n,native?100:limit,!ready&&!native&&t.id!==id);
    help.hidden=ready||native;
    help.textContent=t.id===id?'Ses izni için eklentiyi yeniden aç':backgroundGranted?'Tam ses denetimi için sekmede SoundBuff’ı aç ›':'Bağlamak için sekmeye geç ve SoundBuff’ı aç ›';
  }
  draw();box.draw=draw;return box;
}
const collapsedSites=new Set();
function siteCard(group,items){
  const card=el('section','','siteGroup'),top=el('button','','groupHead'),rows=el('div','','groupRows');
  const host=name(items[0]),count=el('span',items.length+' sekme','groupCount');
  top.append(logo(items[0]),el('b',host,'name'),count,glyph('arrow'));
  function expand(open){
    top.setAttribute('aria-expanded',String(open));
    top.title=open?'Sekmeleri daralt':'Sekmeleri genişlet';
    rows.hidden=!open;
    if(open)requestAnimationFrame(refreshPlayback);
    if(open)collapsedSites.delete(group);else collapsedSites.add(group);
  }
  top.onclick=()=>expand(rows.hidden);
  expand(!collapsedSites.has(group));
  const shared=el('div','','shared'),caption=el('div','','row');
  const label=el('span'),value=el('span','','groupValue');
  caption.append(label,value);
  const members=()=>items.map(t=>getTab(t.id)).filter(t=>t&&data.sessions[t.id]);
  const vol=volume(host+' · Ortak ses',level=>{
    const linked=members();
    if(!o.master){warn('Önce genel sesi aç.');card.draw();return;}
    if(!linked.length)return;
    const patch=anchor({level},o);
    for(const t of linked)t.p=change(t.p,patch);
    paint();
    commit(()=>ask('groupLevel',{group,ids:linked.map(t=>t.id),level}));
  });
  shared.append(caption,vol.node);
  rows.append(...items.map(t=>makeRow(t,false,true)));
  card.append(top,shared,rows);
  card.draw=()=>{
    const linked=members(),levels=linked.map(t=>combined(t.p,o).level);
    const limit=groupLimit(linked,o),lo=Math.min(...levels),hi=Math.max(...levels);
    const partial=linked.length!==items.length;
    label.textContent='Ortak ses'+(partial?' · '+linked.length+'/'+items.length+' bağlı':'');
    label.title='Bağlı sekmeleri aynı seviyeye getirir.'+(limit<500?' Ortak üst sınır %'+limit+'.':'');
    value.textContent=!linked.length?'Bağlantı gerekli':lo===hi?'%'+lo:'%'+lo+' – %'+hi;
    value.title=lo===hi?'Ortak seviye':'Sekmeler farklı seviyelerde';
    value.style.color=linked.length&&lo===hi?tone(lo):'';
    vol.draw(linked.length?lo:0,limit,!linked.length);
    if(linked.length&&hi!==lo){
      vol.node.querySelector('input').setAttribute('aria-valuetext','Farklı seviyeler, '+value.textContent);
      vol.node.querySelector('.selected')?.classList.remove('selected');
    }
    for(const row of rows.children)row.draw();
  };
  return card;
}
function refreshPlayback(){
  if(view!=='tabs'||$('dialog').open||document.hidden)return;
  for(const b of $('tabList').querySelectorAll('.playback'))b.refresh();
}
$('tabList').addEventListener('scroll',refreshPlayback,{passive:true});
function windowsPanel(){
  const box=el('section','','windowsApps');
  let last;
  box.draw=()=>{
    const key=JSON.stringify([data.connected,data.windowsApps]);
    if(key===last)return;
    last=key;
    box.hidden=!data.connected;
    box.replaceChildren(el('b','Windows uygulamaları'));
    if(box.hidden)return;
    if(!data.windowsApps.length)box.append(el('small','Başka bir uygulamadan ses gelmiyor.'));
    for(const app of data.windowsApps){
      const entry=el('div','','row');
      entry.append(glyph(app.muted?'muted':'speaker'),el('span',app.name),el('b',app.muted?'Sessiz':'%'+app.level));
      box.append(entry);
    }
  };
  return box;
}
function drawList(force=false){
  const items=data.tabs.filter(present).sort((a,b)=>(b.id===id)-(a.id===id));
  const key=JSON.stringify(items.map(t=>[t.id,t.host,t.title]));
  if(force||watchKey!==key){
    const groups=new Map();
    for(const t of items){
      const group=siteGroup(t.host);
      if(!groups.has(group))groups.set(group,[]);
      groups.get(group).push(t);
    }
    watchKey=key;
    $('tabList').replaceChildren(...Array.from(groups,([group,rows])=>rows.length===1?makeRow(rows[0]):siteCard(group,rows)),windowsPanel());
  }
  for(const card of $('tabList').children)card.draw();
  refreshPlayback();
  const playing=items.filter(audible).length;
  $('listNote').textContent=items.length+' sekme · '+(playing?playing+' sesli':'Sessiz');
  $('listNote').classList.toggle('quiet',!playing);
}
function buildCurrent(){
  currentBar=tab?makeRow(tab,true):null;
  $('current').replaceChildren(currentBar||el('small','Ses kontrolü için bir web sekmesi aç.'));
}
$('allTabs').onclick=async()=>{
  await load();
  const list=el('div','','allList');
  for(const t of data.tabs){
    const b=el('button','','pickTab');b.append(logo(t),el('span',t.title||name(t),'name'),glyph(present(t)?'minus':'plus'));
    const listed=present(t);b.title=listed?'Listeden çıkar':'Listeye ekle';
    if(t.id===id||audible(t)){b.disabled=true;b.lastChild.replaceWith(el('small',t.id===id?'Seçili':'Ses var'));}
    b.onclick=async()=>{
      if(listed)heard.delete(t.id);
      await ask('pin',{id:t.id,on:!listed});$('dialog').close();await load();drawList(true);
      if(!listed&&!data.sessions[t.id]&&!backgroundGranted){
        try{
          await ask('set',{id:t.id,host:t.host,patch:{},save:false});await load();drawList(true);
        }catch{warn('Eklendi. Ses erişimi için o sekmede SoundBuff’ı aç.');}
      }
    };
    list.append(b);
  }
  dialog('Tüm sekmeler',list);
};
function mixer(node,state,save){
  node.replaceChildren();
  let eq=state.eq.slice();
  const preset=choices(el('select'),[...Object.keys(presets),'Özel']);
  preset.lastElementChild.disabled=true;
  const grid=el('div','','bands');
  const sliders=bands.map((hz,i)=>{
    const label=el('label'),value=el('output'),ctrl=el('input');
    Object.assign(ctrl,{type:'range',min:-12,max:12,step:1,title:hz+' Hz'});
    ctrl.oninput=()=>{eq[i]=+ctrl.value;display();save({eq:eq.slice()});};
    label.append(value,ctrl,el('span',hz<1000?hz:hz/1000+'k'));grid.append(label);
    return {value,ctrl};
  });
  function display(){
    preset.value=Object.keys(presets).find(k=>presets[k].every((v,i)=>v===eq[i]))||'Özel';
    sliders.forEach(({ctrl,value},i)=>{ctrl.value=eq[i];value.textContent=(eq[i]>0?'+':'')+eq[i];});
  }
  preset.onchange=()=>{eq=presets[preset.value].slice();display();save({eq:eq.slice()});};
  const effect=choices(el('select'),effects,state.effect);
  effect.onchange=()=>save({effect:effect.value});
  const pan=el('input'),balance=el('output');
  Object.assign(pan,{type:'range',min:-100,max:100,value:state.pan});
  pan.setAttribute('aria-label','Kanal dengesi');
  const showPan=()=>balance.textContent=+pan.value===0?'Orta':(pan.value<0?'Sol ':'Sağ ')+'%'+Math.abs(+pan.value);
  pan.oninput=()=>{showPan();save({pan:+pan.value});};
  const center=el('button','Ortala','link');center.onclick=()=>{pan.value=0;pan.oninput();};
  const head=el('div','','row');head.append(el('b','Ses dengesi'),balance,center);
  const nav=el('div','','steps');
  const panels=[['Ekolayzer',row('Profil',preset),grid],['Efektler',row('Ses efekti',effect),el('p','Efekt seçimi anında uygulanır.')],['Denge',head,pan]];
  const pages=panels.map(([name,...parts],index)=>{
    const page=el('div','','stepBody'),button=el('button',name);
    page.append(...parts);nav.append(button);
    button.onclick=()=>pages.forEach((p,i)=>{
      p.hidden=i!==index;
      nav.children[i].classList.toggle('active',i===index);
      nav.children[i].setAttribute('aria-pressed',String(i===index));
    });
    return page;
  });
  node.append(nav,...pages);nav.firstChild.click();display();showPan();
}
function closeMixer(){
  $('mixer').hidden=true;
  $('home').classList.remove('mixing');
  $('mixToggle').setAttribute('aria-expanded','false');
}
$('mixToggle').onclick=()=>{
  if(!$('mixer').hidden)return closeMixer();
  $('mixer').hidden=false;
  $('home').classList.add('mixing');
  $('mixToggle').setAttribute('aria-expanded','true');
  mixer($('mixer'),o,setting);
};
async function permission(purpose='outputs'){
  if(purpose==='record'){
    await chrome.storage.session.set({['draft:'+id]:{ids:[...selected],compact,raw:$('raw').checked,host:tab?.host,time:Date.now()}});
  }
  const url=new URL(chrome.runtime.getURL('permission.html'));
  url.searchParams.set('purpose',purpose);url.searchParams.set('tab',id);
  await chrome.tabs.create({url:url.href});
}
async function siteDialog(t){
  const box=el('div','','siteDetail'),scope=el('p',name(t)+' · Değişiklikler bu sekmeye uygulanır.');
  const limit=choices(el('select'),[25,50,75,100,125,150,175,200,250,300,350,400,450,500].map(n=>[n,'%'+n]),t.p.cap);
  const sink=choices(el('select'),[['','Sistem varsayılanı']]);
  const access=el('button','Aygıtları göster','link');access.onclick=()=>permission('outputs');
  const local=el('input');local.type='checkbox';local.checked=t.p.localFx;
  const controls=el('div');
  const update=patch=>setTab(getTab(t.id),patch);
  limit.onchange=()=>update({cap:+limit.value});
  sink.onchange=async()=>{
    const before=getTab(t.id).p.sink;
    if(!await update({sink:sink.value}))sink.value=before;
  };
  function show(){
    controls.hidden=!local.checked;
    if(local.checked)mixer(controls,getTab(t.id).p,update);
  }
  local.onchange=()=>{update({localFx:local.checked});show();};
  box.append(scope,row('Ses çıkışı',sink),access,row('Site ses sınırı',limit),row('Özel ekolayzer ve efekt',local),controls);
  if(!data.sessions[t.id]){
    scope.textContent='Bağlantı için bu sekmede SoundBuff’ı aç.';
    const go=el('button','Sekmeye git','wide');go.onclick=()=>focusTab(t);
    limit.disabled=sink.disabled=local.disabled=true;box.append(go);
  }else show();
  dialog('Site ayarları',box);
  const devices=await listOutputs();
  choices(sink,devices.map(d=>[d.id,d.name]),t.p.sink);
  if(sink.selectedIndex<0)sink.value='';
  access.hidden=devices.length>0;
  if(data.sessions[t.id]?.warning)$('dialogMessage').textContent=data.sessions[t.id].warning;
}
const categories=[
 ['appearance','small','Görünüm','Açılış ve pencere boyutu'],
 ['generalPrefs','speaker','Genel','Başlangıç seviyesi ve ses adımı'],
 ['connections','link','Bağlantılar','Windows ve Android'],
 ['protection','shield','Ani ses koruması','Koruma modu ve hassasiyeti'],
 ['recordPrefs','record','Kayıt','Mikrofon, tek tık ve orijinal ses'],
 ['sitePrefs','globe','Kayıtlı siteler','Site ekle ve ses seviyelerini yönet'],
 ['backupPrefs','external','Uygulama','Yedekleme ve sıfırlama']
];
function prefPage(key){
  for(const card of document.querySelectorAll('#connections .highlighted'))card.classList.remove('highlighted');
  $('prefMenu').hidden=!!key;
  $('prefBack').hidden=!key;
  for(const [k,,label] of categories){
    $(k).hidden=k!==key;
    if(k===key)$('prefBack').querySelector('span').textContent=label;
  }
  $('prefs').scrollTop=0;
  if(key==='sitePrefs')savedSites();
}
for(const [key,icon,label,subtitle] of categories){
  const b=el('button','','prefItem'),desc=el('span');
  desc.append(el('b',label),el('small',subtitle));b.append(glyph(icon),desc,glyph('arrow'));
  b.dataset.category=key;b.onclick=()=>prefPage(key);$('prefMenu').append(b);
}
$('prefBack').onclick=()=>prefPage();
function soundOptions(container,rawId,onChange){
  const root=$(container);
  for(const [raw,name,description] of [
    [false,'İşlenmiş ses','Ses yükseltme ve efektler kayda yansır.'],
    [true,'Orijinal ses','Ses, yükseltme ve efektler olmadan kaydedilir.']
  ]){
    const label=el('label'),input=el('input'),heading=el('span');
    input.type='radio';input.name=container;input.id=raw?rawId:rawId+'Processed';
    input.onchange=()=>{if(input.checked)onChange(raw);};
    heading.append(input,el('b',name));
    label.append(heading,el('small',description));root.append(label);
  }
}
function selectSound(rawId,raw){
  $(raw?rawId:rawId+'Processed').checked=true;
}
soundOptions('defaultSound','withRaw',raw=>setting({raw}));
soundOptions('recordSound','raw',recap);
function drawSettings(){
  selectSound('withRaw',o.raw);
  for(const r of document.querySelectorAll('[name=layout]'))r.checked=r.value===o.layout;
  for(const [key,k] of Object.entries(toggles))$(key).checked=o[k];
  for(const k of ['initial','step','mode'])$(k).value=o[k];
  $('guide').textContent=({Dengeli:'Ani yükselişleri −9 dB eşiğinden itibaren yumuşatır.',Gece:'Düşük eşik ile yüksek sesleri daha fazla kısar.',Hafif:'−4 dB üzerindeki seslere daha az müdahale eder.'})[o.mode];
}
const toggles={windowsLink:'windowsLink',remember:'remember',guardOn:'protect',instant:'instant',withMic:'mic'};
for(const [key,k] of Object.entries(toggles))$(key).onchange=async e=>{
  const val=e.target.checked;
  if(key==='withMic'&&val&&!micOK){e.target.checked=false;permission('default');return;}
  await setting({[k]:val});drawSettings();
};
choices($('initial'),[25,50,75,100].map(n=>[n,'%'+n]));
choices($('step'),[1,2,5,10,20,25].map(n=>[n,'%'+n]));
choices($('mode'),Object.keys(modes));
for(const key of ['initial','step','mode'])$(key).onchange=()=>setting({[key]:key==='mode'?$(key).value:+$(key).value});
for(const r of document.querySelectorAll('[name=layout]'))r.onchange=()=>setting({layout:r.value});
async function savedSites(){
  const list=await ask('list');
  $('saved').replaceChildren();
  if(!list.length)$('saved').append(el('p','Henüz kayıtlı site yok.'));
  for(const [host,p] of list){
    const item=el('div','','saved'),line=el('div','','row'),level=el('button','%'+combined(p,o).level,'link');
    const forget=btn('close','Siteyi unut',async()=>{await ask('forget',{host});await savedSites();});
    const v=volume(host,n=>{
      if(!o.master){warn('Önce genel sesi aç.');v.draw(0);return;}
      p.level=Math.min(o.active?p.cap:Math.min(p.cap,100),n);
      level.textContent='%'+p.level;
      commit(()=>ask('site',{host,patch:{level:p.level}}));
    });
    v.draw(combined(p,o).level,o.active?p.cap:Math.min(p.cap,100));v.node.hidden=true;
    level.onpointerenter=()=>v.node.hidden=false;
    level.onclick=()=>v.node.hidden=false;
    level.onfocus=()=>v.node.hidden=false;
    item.onpointerleave=()=>{if(!item.contains(document.activeElement))v.node.hidden=true;};
    item.onfocusout=event=>{if(!item.contains(event.relatedTarget)&&!item.matches(':hover'))v.node.hidden=true;};
    line.append(el('b',host,'name'),level,forget);item.append(line,v.node);$('saved').append(item);
  }
}
$('addSite').onclick=()=>{
  const host=el('input'),save=el('button','Ekle','accent wide');
  host.placeholder='örnek.com';host.type='text';host.maxLength=400;
  save.onclick=async()=>{await ask('site',{host:host.value,patch:{}});$('dialog').close();await savedSites();};
  host.onkeydown=e=>{if(e.key==='Enter')save.click();};
  dialog('Site ekle',host,save);host.focus();
};
$('appPage').onclick=()=>chrome.runtime.openOptionsPage();
$('reset').onclick=()=>{
  const go=el('button','Evet, sıfırla','wide stop');
  go.onclick=async()=>{
    await ask('reset');$('dialog').close();await load();buildCurrent();$('mixer').hidden=true;
    $('mixToggle').setAttribute('aria-expanded','false');layout(true,false);navigate('home');
    warn('Ayarlar sıfırlandı.');
  };
  dialog('Ayarları sıfırla',el('p','Kayıtlı siteler ve tercihler silinecek. İndirilen ses dosyaları korunur.'),go);
};
$('openGuard').onclick=async()=>{
  await navigate('prefs');prefPage('protection');
  $('mode').focus({preventScroll:true});
};
$('protect').onchange=e=>setting({protect:e.target.checked});
let recordingStep='choose';
function recordStep(step){
  recordingStep=step;
  for(const b of $('recordSteps').children){
    const active=b.dataset.step===step;
    b.classList.toggle('active',active);b.setAttribute('aria-pressed',String(active));
    $(b.dataset.step).hidden=!active;
  }
  recap();
}
function recap(){
  const mode=$('raw').checked?'Orijinal ses':'İşlenmiş ses';
  $('chosen').textContent=selected.size+' sekme · Mikrofon '+($('mic').checked?'açık':'kapalı')+(selected.size?' · '+mode:'');
  for(const option of $('recordSound').querySelectorAll('input'))option.disabled=!selected.size;
  $('recordInfo').textContent=selected.size?'WebM · 192 kb/sn · En fazla 256 MB':'Bu seçim yalnızca sekme sesini etkiler.';
}
for(const b of $('recordSteps').children)b.onclick=()=>recordStep(b.dataset.step);
async function refreshInputs(){
  micOK=await micPermission()==='granted';
  const devices=micOK?await inputs().catch(()=>[]):[];
  const current=$('micInput').value||o.micId;
  $('micInput').replaceChildren(new Option('Sistem varsayılanı',''));
  choices($('micInput'),devices.map((d,i)=>[d.deviceId,d.label||'Mikrofon '+(i+1)]),current);
  const lost=!!current&&$('micInput').selectedIndex<0;
  if(lost)$('micInput').value='';
  $('inputRow').hidden=!micOK;
  $('micNote').textContent=lost&&micOK?'Seçili giriş bulunamadı. Sistem varsayılanı seçildi.':micOK?'Yalnızca kayıt sırasında kullanılır.':'Sekme sesini mikrofon izni vermeden kaydedebilirsin.';
  $('micAccess').textContent=micOK?'Mikrofonu denetle ›':'Mikrofon izni ver ›';
}
function recordingPanel(){
  const r=recording,armed=planning||!!r;
  $('plan').hidden=!armed;
  $('home').classList.toggle('preparing',armed);
  if(armed){
    closeMixer();
    for(const n of selected)if(!data.sessions[n])selected.delete(n);
  }
  $('hero').classList.toggle('recording',!!r);
  $('hero').classList.toggle('armed',armed);
  $('recordBanner').hidden=!r||view==='home';
  $('power').classList.toggle('on',o.active);
  $('power').setAttribute('aria-pressed',String(o.active));
  fill($('power'),'power',o.active?'Aktif':'Pasif');
  $('power').title=o.active?'Pasife al · Yükseltme ve efektler kapanır':'Etkinleştir · Kayıtlı seviyeler geri gelir';
  $('pause').hidden=!r;
  if(r){
    fill($('pause'),r.paused?'play':'pause',r.paused?'Sürdür':'Duraklat');
    $('pause').setAttribute('aria-pressed',String(r.paused));
  }
  $('record').classList.toggle('stop',!!r);
  fill($('record'),r?'stop':'record',r?'Bitir':planning?'Kaydı başlat':'Kayıt');
  if(armed){
    $('planTitle').textContent=r?(r.ids.length?(r.raw?'Orijinal ses kaydı':'İşlenmiş ses kaydı'):'Mikrofon kaydı'):'Kayıt ayarları';
    $('recordSteps').hidden=$('recFoot').hidden=!!r;
    recordStep(r?'choose':recordingStep);
    $('cancel').hidden=!!r;
    $('choices').replaceChildren();

    if(!r){
      for(const t of data.tabs.filter(t=>data.sessions[t.id]).sort((a,b)=>(b.id===id)-(a.id===id))){
        const c=el('input');c.type='checkbox';c.checked=selected.has(t.id);c.value=t.id;
        c.onchange=()=>{if(c.checked)selected.add(t.id);else selected.delete(t.id);recap();};
        const line=el('label'),txt=el('span',t.title||name(t),'name');
        txt.title=t.title;line.append(logo(t),txt,c);$('choices').append(line);
      }
      if(!$('choices').childElementCount)$('choices').append(el('p','Bağlı sekme yok. Sekmede SoundBuff’ı aç veya Mikrofon adımına geç.'));
    }else{
      const names=r.ids.map(n=>data.sessions[n]?.host||'Sekme');
      if(r.mic)names.push('Mikrofon');
      $('choices').append(el('p',names.join(' + '),'names'));
    }
    clock();
  }
}
function clock(){
  const r=recording;
  const time=new Date(r?.ms||0).toISOString().slice(11,19);
  $('value').textContent=time;
  $('db').textContent=r?(r.paused?'Duraklatıldı · ':'')+(r.bytes/1048576).toFixed(2)+' MB':'Kayıt hazır';
  if(r){
    $('recordBanner').textContent=(r.paused?'Ⅱ  ':'●  ')+time+' · Kayda dön';
    if(r.silent)$('db').textContent='15 saniyedir ses yok';
  }
}
$('micAccess').onclick=()=>permission('record');
$('mic').onchange=()=>{
  if($('mic').checked&&!micOK){$('mic').checked=false;permission('record');}
  recap();
};
$('micInput').onchange=()=>setting({micId:$('micInput').value});
$('cancel').onclick=()=>{planning=false;paint();};
$('record').onclick=async()=>{
  $('record').disabled=true;
  try{
    if(recording){
      await ask('finish');planning=false;await load();paint();
      warn(data.notice||'Kayıt tamamlandı.');return;
    }
    if(!planning){
      planning=true;
      recordingStep='choose';
      await refreshInputs();
      selected=new Set(tab&&data.sessions[id]?[id]:[]);
      $('mic').checked=o.mic;selectSound('raw',o.raw);
      paint();
      if(!o.instant)return;
    }
    if($('mic').checked&&!micOK){recordStep('microphone');return warn('Mikrofon izni ver veya mikrofonu kapat.');}
    if(!selected.size&&!$('mic').checked)return warn('Bir sekme veya mikrofon seç.');
    try{
      await ask('record',{ids:[...selected],mic:$('mic').checked,micId:$('micInput').value,raw:$('raw').checked});
    }catch(e){
      if($('mic').checked){await refreshInputs();recordStep('microphone');}
      throw e;
    }
    planning=false;await load();paint();
  }finally{$('record').disabled=false;}
};
$('power').onclick=()=>setting({active:!o.active});
$('pause').onclick=async()=>{
  if(recording){await ask('pause');await load();paint();}
};
$('recordBanner').onclick=()=>navigate('home');
$('mute').onclick=()=>setting({muted:!o.muted});
function setMaster(n){setting({master:clamp(n,0,o.active?500:100),muted:false});}
$('minus').onclick=()=>setMaster(Math.min(o.master,o.active?500:100)-o.step);
$('plus').onclick=()=>setMaster(o.master+o.step);
for(let i=0;i<14;i++)$('bars').appendChild(el('div')).append(el('em'));
master=volume('Genel Chrome sesi',setMaster,true);$('master').append(master.node);
function updateCount(){
  retainAudible();
  const n=data.tabs.filter(audible).length;
  $('count').textContent=n;$('count').hidden=!n;$('count').title=n+' sekmeden ses geliyor';
}
for(const key of ['windows','android']){
  const icon=$(key+'Button').querySelector('svg').cloneNode(true);
  $(key+'Card').querySelector('.platformTitle').prepend(icon);
}
function drawWindows(){
  const button=$('windowsButton');
  const known=data.connected||data.windowsKnown;
  const status=data.connected?'Bağlı':!o.windowsLink?'Kapalı':'Bağlantı bekleniyor';
  button.classList.toggle('linked',!!data.connected);
  button.title='Windows · '+status+' · '+(known?(o.windowsLink?'Bağlantıyı kapat':'Bağlantıyı aç'):'Bağlantı ayarları');
  button.setAttribute('aria-label',button.title);
  button.setAttribute('aria-pressed',String(!!data.connected));
  $('windowsStatus').textContent=status;
  $('windowsCard').classList.toggle('linked',!!data.connected);
  $('windowsInfo').textContent=data.connected?'Chrome genel sesi eşitleniyor. Bağlı sekmelerin sesini Windows karıştırıcısından da ayarlayabilirsin.':
    o.windowsLink?'Windows’ta SoundBuff’ı aç. Ayarlar → Bağlantılar altında Chrome bağlantısını etkinleştir.':
    'Otomatik bağlantı kapalı. Windows’a bağlanmak için anahtarı aç.';
  $('windowsAction').textContent=data.connected?'Windows karıştırıcısını aç':'Yeniden dene';
  $('windowsAction').disabled=!o.windowsLink;
  $('windowsDownload').hidden=!!data.connected;
}
async function showConnections(platform){
  await navigate('prefs');prefPage('connections');
  for(const key of ['windows','android'])$(key+'Card').classList.toggle('highlighted',key===platform);
}
$('androidButton').onclick=()=>showConnections('android');
$('windowsButton').onclick=async()=>{
  await load();
  if(!data.connected&&!data.windowsKnown)return showConnections('windows');
  await setting({windowsLink:!o.windowsLink});
  warn(o.windowsLink?'Windows bağlantısı açıldı.':'Windows bağlantısı kapatıldı.');
};
$('windowsDownload').onclick=()=>chrome.tabs.create({url:'https://github.com/AygnAyx/SoundBuff-Releases/releases/latest/download/SoundBuff.exe'});
$('windowsAction').onclick=async()=>{
  const opening=data.connected;
  try{
    await ask('windows');
    if(!opening)setTimeout(async()=>{await load();paint();if(!data.connected)warn('Windows bağlantısı bekleniyor.');},1500);
  }catch(e){warn(e);}
};
function paint(){
  if(!o)return;
  drawWindows();
  document.body.classList.toggle('passive',!o.active);
  const n=Math.min(o.master,o.active?500:100);
  const total=Object.keys(data.sessions).length;
  $('scope').textContent=total+' sekme';
  $('scope').title='Genel ses yalnızca SoundBuff’a bağlanan sekmeleri etkiler.';
  $('value').style.color=planning||recording?'':o.muted?'#b1c0d5':tone(n);
  $('value').textContent='%'+(o.muted?0:n);
  $('db').textContent=o.muted?'Sessiz':db(n);
  master.draw(n,o.active?500:100);
  $('minus').disabled=n===0;$('plus').disabled=n===(o.active?500:100);
  fill($('mute'),o.muted?'muted':'speaker',o.muted?'Sesi aç':compact?'Sessiz':'Sessize al');
  $('protect').checked=o.protect;$('protect').disabled=!o.active;
  $('guardName').textContent=o.mode+(!o.active||!o.protect?' · Kapalı':'');
  $('mixLabel').textContent=!o.active?'Pasif':o.effect!=='Kapalı'?o.effect:Object.keys(presets).find(k=>presets[k].every((v,i)=>v===o.eq[i]))||'Özel';
  $('mixToggle').disabled=!o.active;
  if(!o.active)closeMixer();
  const issues=tab&&data.sessions[id]?.warning|| (tab?.muted?'Bu sekme Chrome’da sessiz.':'');
  $('hint').classList.toggle('warning',!!issues);
  $('hint').textContent=issues||(!o.active?'Pasif · Ses en fazla %100. Efektler kapalı.':'Genel ses yalnızca bağlı sekmeleri etkiler.');
  currentBar?.draw();updateCount();recordingPanel();
  if(view==='tabs')drawList();
  if(view==='prefs')drawSettings();
}
async function navigate(next){
  if(next!=='home'&&compact)layout(false);
  view=next;
  document.querySelectorAll('main').forEach(v=>v.hidden=v.id!==next);
  document.querySelectorAll('[data-view]').forEach(b=>b.classList.toggle('active',b.dataset.view===next));
  window.scrollTo(0,0);
  await load();paint();
  if(next==='prefs')prefPage();
  if(next==='tabs'){
    if(Object.values(data.sessions).some(s=>s.output))await listOutputs().catch(warn);
    drawList();
  }
}
for(const b of document.querySelectorAll('[data-view]'))b.onclick=()=>navigate(b.dataset.view);
$('expand').onclick=()=>{layout(false);paint();};
$('shrink').onclick=()=>{layout(true);navigate('home');};
await load();
await refreshBackgroundPermission();
layout(o.layout==='last'?!o.lastExpanded:o.layout!=='expanded',false);
buildCurrent();paint();
micOK=(await micPermission())==='granted';
if(tab&&!data.sessions[id]){
  try{await ask('set',{id,host:tab.host,patch:{},save:false});}
  catch(e){warn(e);}
  await load();paint();
}
async function resumeDraft(){
  const key='draft:'+id,ready='micReady:'+id;
  const state=await chrome.storage.session.get([key,ready]);
  const draft=state[key];
  if(!draft)return;
  await chrome.storage.session.remove([key,ready]);
  if(recording||draft.host!==tab?.host||Date.now()-draft.time>600000)return;
  await refreshInputs();
  layout(draft.compact,false);
  planning=true;recordingStep='microphone';
  selected=new Set(draft.ids.filter(n=>data.sessions[n]));
  $('mic').checked=micOK&&state[ready]>=draft.time;
  selectSound('raw',draft.raw);
  paint();
}
await resumeDraft();
let ticks=0,reading=false;
setInterval(async()=>{
  if(reading||document.hidden)return;
  reading=true;
  try{
    if(recording||Object.keys(data.sessions).length){
      const r=await chrome.runtime.sendMessage({to:'engine',op:'meter',id}).catch(()=>null);
      if(r?.value){
        const {meter,recording:rec,audible:ids,notice}=r.value;
        sounds=new Set(ids);updateCount();
        if(!!recording!==!!rec||rec&&recording?.paused!==rec.paused){
          recording=rec;paint();if(!rec&&notice)warn(notice);
        }else if(rec){recording=rec;clock();}
        if(view==='home')document.querySelectorAll('#bars em').forEach((bar,i)=>bar.style.height=(100-100*(meter[i]||0))+'%');
      }
    }
    if(++ticks%10===0&&!busy&&!$('dialog').open){
      await load();
      if(!busy){
        updateCount();if(view==='tabs')drawList();
        if(!planning&&!recording&&!document.querySelector('input:active'))paint();
      }
    }
  }finally{reading=false;}
},120);
