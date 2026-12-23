import {micMessage} from '../extension/microphone.js';
import test from 'node:test';
import assert from 'node:assert/strict';
import {siteGroup,groupLimit,anchor,tone,profileFrom,combined,options,normalize,gain,percent,position,defaults,change,saved,site} from '../extension/model.js';
test('Windows ölçeği',()=>{
  assert.equal(position(100),100);
  assert.equal(gain(100),1);
  assert.equal(gain(500),10);
  for(let n=0;n<=500;n++)assert.equal(percent(position(n)),n);
});
test('Üst sınır ve sessiz durum',()=>{
  const p=change(defaults,{level:250,mute:true});
  assert.equal(change(p,{cap:150}).level,150);
  assert.equal(change(p,{level:-1}).level,0);
  assert.equal(saved(p).mute,undefined);
  assert.equal(defaults.level,100);
});
test('Profiller sayfa adresi yerine alan adını saklar',()=>{
  assert.equal(site('https://MUSIC.test/video?v=123'),'music.test');
  assert.equal(site('chrome://extensions'),'');
  assert.equal(site('invalid'),'');
});
test('Aktif başlangıç, bağımsız kazanç ve sınırlar',()=>{
  assert.equal(options.active,true);
  assert.equal(options.protect,false);
  const high={...options,master:500,protect:true,effect:'Radyo'};
  const p={...defaults,level:400};
  assert.equal(combined(p,high).boost,10);
  assert.equal(combined({...p,cap:150},high).boost,gain(150));
  assert.equal(combined({...p,level:50},{...options,master:50}).boost,.25);
  const bypass=combined(p,{...high,active:false});
  assert.equal(bypass.boost,1);
  assert.equal(bypass.effect,'Kapalı');
  assert.deepEqual(bypass.compression,[0,1]);
  assert.equal(combined({...p,mute:true},high).muted,true);
});
test('Site grubu alan adını ve en düşük sekme sınırını kullanır',()=>{
  for(const host of ['www.youtube.com','m.youtube.com','music.youtube.com']){
    assert.equal(siteGroup(host),'youtube.com');
  }
  assert.equal(siteGroup('www.example.org'),'example.org');
  assert.notEqual(siteGroup('youtube.com.example.org'),'youtube.com');
  assert.notEqual(siteGroup('news.example.org'),siteGroup('music.example.org'));
  const members=[{p:{cap:500}},{p:{cap:150}}];
  assert.equal(groupLimit(members,options),150);
  assert.equal(groupLimit(members,{...options,active:false}),100);
});
test('Simge renk aralıkları',()=>{
  assert.equal(tone(0),tone(50));
  assert.notEqual(tone(50),tone(51));
  assert.equal(tone(100),tone(51));
  assert.equal(tone(101),tone(300));
  assert.notEqual(tone(100),tone(101));
  assert.notEqual(tone(300),tone(301));
  assert.equal(tone(301),tone(500));
});
test('İçe aktarılmış ayarlar ve eski profil',()=>{
  assert.equal(normalize({master:800,active:'yes'}).master,500);
  assert.equal(profileFrom({effect:'Yankı',level:180}).localFx,true);
  assert.equal(profileFrom({level:420,cap:100}).level,100);
  assert.deepEqual(profileFrom({eq:[-500]}).eq,defaults.eq);
});

test('Bağlı sekmenin seviyesi genel sesle orantılı ve geri alınabilir',()=>{
  const p=change(defaults,anchor({level:80},{...options,master:200}));
  for(const [master,expected] of [[200,80],[100,40],[0,0],[1,0],[450,180],[200,80]]){
    const state=combined(p,{...options,master});
    assert.equal(state.level,expected);
    assert.equal(state.boost,gain(expected));
  }
  assert.equal(combined({...p,cap:120},{...options,master:500}).level,120);
  assert.equal(combined(profileFrom(saved(p)),{...options,master:200}).level,80);
  assert.equal(combined(p,{...options,master:100,muted:true}).muted,true);
});
test('Mikrofon engeli, kopuk aygıt ve kullanım hataları ayrılır',()=>{
  assert.match(micMessage({name:'NotAllowedError'},'denied'),/Chrome/);
  assert.match(micMessage({name:'NotAllowedError',message:'Permission denied by system'},'denied'),/Windows/);
  assert.match(micMessage({name:'NotFoundError'}),/bulunamadı/);
  assert.match(micMessage({name:'NotReadableError'}),/açılamadı/);
  assert.match(micMessage({name:'OverconstrainedError'}),/bağlı değil/);
});