from pathlib import Path
import tempfile,os,sys,json,time
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
out=root/'artifacts'
with sync_playwright() as pw, tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    mic='--mic' in sys.argv
    extra=['--use-fake-device-for-media-stream'] if mic else []
    ctx=pw.chromium.launch_persistent_context(profile,channel='chromium',headless=True,no_viewport=True,ignore_default_args=['--mute-audio'],accept_downloads=True,
        args=extra+['--window-size=1040,840','--enable-unsafe-extension-debugging',f'--disable-extensions-except={ext}',f'--load-extension={ext}','--autoplay-policy=no-user-gesture-required','--disable-audio-output','--disable-background-timer-throttling'])
    sw=ctx.service_workers[0] if ctx.service_workers else ctx.wait_for_event("serviceworker")
    base=sw.url.rsplit('/',1)[0]+'/'
    print(base)
    ctx.on("console",lambda msg:print('console',msg.type,msg.text[:200]) if msg.type in ['warning','error'] else None)
    ctx.on("weberror",lambda e:print('ERROR',e.error))
    page=ctx.pages[0]
    ctx.route('https://*.test/**',lambda route:route.fulfill(content_type='text/html',body="""<title>SoundBuff test</title>
    <button>Play</button><script>document.querySelector('button').onclick=()=>{
      const c=new AudioContext(),o=c.createOscillator(),g=c.createGain();
      g.gain.value=.03;o.connect(g).connect(c.destination);o.start();window.c=c;window.o=o;
    };</script>"""))
    page.goto('https://music.test/a')
    page.click("button")
    page.wait_for_timeout(250)
    def state():
        return sw.evaluate("async()=>await chrome.runtime.sendMessage({to:'engine',op:'state'}).catch(()=>null)")
    def targets():
        return sw.evaluate("async()=>await chrome.runtime.getContexts({})")


    browser=ctx.browser.new_browser_cdp_session()
    def activate(p):
        p.bring_to_front()
        target=next(t['targetId'] for t in browser.send('Target.getTargets',{'filter':[{'type':'tab'}]})['targetInfos'] if t['type']=='tab' and t['url']==p.url)
        browser.send('Extensions.triggerAction',{'id':base.split('/')[2],'targetId':target})
        p.wait_for_timeout(450)
    def remote(url,script):
        matches=[t for t in browser.send('Target.getTargets')['targetInfos'] if t['url']==base+url]
        if not matches:raise Exception('missing: '+url)
        sid=browser.send('Target.attachToTarget',dict(targetId=matches[-1]['targetId'],flatten=False))['sessionId']
        replies=[]
        def listen(e):
            if e['sessionId']==sid:replies.append(json.loads(e['message']))
        browser.on('Target.receivedMessageFromTarget',listen)
        def call(method,**params):
            browser.send('Target.sendMessageToTarget',{'sessionId':sid,'message':json.dumps(dict(id=7,method=method,params=params))})
            for _ in range(80):
                for m in replies:
                    if m.get('id')==7:
                        if 'error' in m:raise Exception(m['error'])
                        return m['result']
                page.wait_for_timeout(40)
            raise Exception('timeout')
        try:
            if script.startswith('screenshot '):
                import base64
                res=call('Page.captureScreenshot',format='png',captureBeyondViewport=True)
                (out/(script.split()[1]+'.png')).write_bytes(base64.b64decode(res['data']))
                return
            result=call('Runtime.evaluate',expression=script,returnByValue=True,awaitPromise=True)
            if 'exceptionDetails' in result:raise Exception(result)
            return result['result'].get('value')
        finally:
            browser.remove_listener('Target.receivedMessageFromTarget',listen)
            browser.send('Target.detachFromTarget',dict(sessionId=sid))
    def popup(s):return remote('popup.html',s)
    def click(s):
        popup("document.querySelector("+json.dumps(s)+").click()")
        page.wait_for_timeout(450)
    def inputval(selector,v):
        popup("(()=>{let c=document.querySelector("+json.dumps(selector)+");c.value="+json.dumps(str(v))+";c.dispatchEvent(new Event(c.tagName==='SELECT'?'change':'input'))})()")
        page.wait_for_timeout(350)
    def model():return state()['value']
    def tabs():return list(model()['sessions'].values())
    def meter():
        return sw.evaluate("async id=>(await chrome.runtime.sendMessage({to:'engine',op:'meter',id})).value.meter",tabs()[0]['id'])
    if mic:ctx.grant_permissions(['microphone'])
    activate(page)
    def config():
        return sw.evaluate("async()=> (await chrome.storage.local.get('options')).options")
    def check_size(compact):
        dims=popup("[document.body.classList.contains('compact'),innerWidth,innerHeight,document.body.scrollWidth]")
        print("dimensions",dims)
        assert dims[0]==compact and dims[3]==(310 if compact else 404)
    def reopen():
        popup('setTimeout(()=>window.close(),5);true')
        page.wait_for_timeout(250)
        activate(page)
    if mic:
        page.wait_for_timeout(750)
        click('#record')
        assert not model()['recording']
        if popup("!!document.querySelector('#choices input')"):click('#choices input')
        click('[data-step=microphone]')
        click('#mic')
        click('#record')
        page.wait_for_timeout(1200)
        r=model()['recording']
        print('mic',r,popup("document.querySelector('#toast').textContent"))
        assert r and r['mic'] and not r['ids'] and r['bytes']>1000
        click('#record')
        assert not model()['recording']
        ctx.close()
        sys.exit(0)
    for attempt in range(50):
        info=state()
        if info and info.get('value',{}).get('sessions'):break
        page.wait_for_timeout(100)
    assert info and tabs() and tabs()[0]['p']['level']==100,popup("document.body.innerText")
    assert not popup("document.querySelector('#protect').checked")
    inputval('#level',120)
    assert config()['master']==180 and tabs()[0]['p']['level']==100
    assert max(meter())>.1
    assert popup("document.querySelector('#current input').getAttribute('aria-valuetext')")=='%180'
    print("PASS auto connect, protection off, proportional master")
    if '--windows' in sys.argv:
        # A running SoundBuff may have already opened its real native messaging port.
        # Close that connection in the temporary browser before installing the test companion.
        popup("chrome.runtime.sendMessage({to:'worker',op:'settings',patch:{windowsLink:false}})")
        sw.evaluate("async()=>{const {options}=await chrome.storage.local.get('options');await chrome.storage.local.set({options:{...options,windowsLink:true}});await chrome.storage.local.remove('windowsKnown')}")
        sw.evaluate("""() => {
          self.sent=[];
          chrome.runtime.connectNative=name=>{
            if(name!=='com.soundbuff.tabs')throw Error('host');
            return {
              postMessage:msg=>sent.push(msg),disconnect:()=>{},
              onMessage:{addListener:fn=>{self.receive=fn;setTimeout(()=>fn({ready:true}),20)}},
              onDisconnect:{addListener:fn=>self.disconnected=fn}
            };
          }
        }""")
        click('#expand')
        click('#windowsButton')
        assert popup("!document.querySelector('#connections').hidden")
        popup('screenshot SoundBuff-Windows-Setup')
        click('#windowsAction')
        page.wait_for_timeout(1400)
        first=sw.evaluate("sent.filter(m=>m.master!==undefined).at(-1)")
        assert first['master']==180 and first['tabs'][0]['level']==180 and 'url' not in first['tabs'][0], first
        assert first['tabs'][0]['audible']
        sw.evaluate("receive({master:80,muted:false})")
        page.wait_for_timeout(500)
        assert config()['master']==80 and sw.evaluate("sent.filter(m=>m.master!==undefined).at(-1).tabs[0].level")==80
        sw.evaluate("receive({...sent.filter(m=>m.master!==undefined).at(-1).tabs[0],level:60})")
        sw.evaluate("receive({apps:[{name:'VLC media player',level:75},{name:'Music',level:90,muted:true}]})")
        page.wait_for_timeout(1400)
        assert sw.evaluate("sent.filter(m=>m.master!==undefined).at(-1).tabs[0].level")==60
        assert sw.evaluate("sent.some(m=>m.watch)")
        click('nav [data-view=tabs]')
        assert popup("document.querySelector('.windowsApps').innerText.includes('%75')")
        popup('screenshot SoundBuff-Windows-Apps')
        click('nav [data-view=prefs]')
        popup('screenshot SoundBuff-Settings-Menu')
        click('[data-category=connections]')
        popup('screenshot SoundBuff-Windows-Link')
        click('nav [data-view=tabs]')
        click('#windowsButton')
        assert not config()['windowsLink'] and popup("document.querySelector('.windowsApps').hidden")
        click('#windowsButton')
        page.wait_for_timeout(1250)
        assert config()['windowsLink'] and popup("document.querySelector('#windowsButton').classList.contains('linked')")
        sw.evaluate("disconnected()")
        page.wait_for_timeout(1400)
        assert popup("document.querySelector('.windowsApps').hidden")
        click('#androidButton')
        assert popup("document.querySelector('#androidCard').classList.contains('highlighted')")
        print('PASS bidirectional master, tab commands, app list, opt-out, reconnect, disconnect')
        ctx.close()
        sys.exit(0)
    if '--retain' in sys.argv:
        def dismiss():
            popup('setTimeout(()=>window.close(),5);true')
            page.wait_for_timeout(300)
        def row_count():
            return popup("document.querySelectorAll('#tabList .channel').length")
        dismiss()
        page.evaluate("window.c.suspend()")
        second=ctx.new_page()
        second.goto('https://stream.test/other')
        second.click('button')
        second.wait_for_timeout(1100)
        second.evaluate('window.c.suspend()')
        second.wait_for_timeout(3500)
        third=ctx.new_page()
        third.goto('https://active.test/main')
        first_id=tabs()[0]['id']
        sw.evaluate('async id=>chrome.windows.create({tabId:id,focused:false})',first_id)
        third.wait_for_timeout(400)
        activate(third)
        click('#expand')
        click('nav [data-view=tabs]')
        print('retained',popup("document.querySelector('#tabList').innerText"))
        assert row_count()==3
        assert popup("document.querySelector('#count').hidden")
        dismiss()
        activate(third)
        click('#expand')
        click('nav [data-view=tabs]')
        assert row_count()==3
        click('#allTabs')
        click('.pickTab[title="Listeden çıkar"]')
        assert row_count()==2
        second.close()
        page.close()
        page=third
        third.wait_for_timeout(2500)
        assert popup("document.querySelectorAll('#tabList .channel').length")==1
        print('PASS quiet captured and unconnected tabs across windows, reopen, remove and close')
        ctx.close()
        sys.exit(0)
    if '--recordmode' in sys.argv:
        import base64
        browser.send('Browser.setDownloadBehavior',{'behavior':'allow','downloadPath':str(Path(profile)/'files')})
        click('#topPrefs')
        click('[data-category=recordPrefs]')
        click('#withRaw')
        assert config()['raw']
        click('#shrink')
        peaks=[]
        for raw in [True,False]:
            click('#record')
            click('[data-step=format]')
            assert popup("document.querySelector('#raw').checked")
            if not raw:click('#rawProcessed')
            assert popup("document.querySelector('#raw').checked")==raw
            assert popup("document.querySelector('#format').scrollHeight<=document.querySelector('#format').clientHeight")
            click('#record')
            page.wait_for_timeout(1400)
            assert model()['recording']['raw']==raw
            click('#record')
            page.wait_for_timeout(650)
            f=max((Path(profile)/'files').glob('*.webm'),key=lambda f:f.stat().st_mtime)
            data=base64.b64encode(f.read_bytes()).decode('utf8')
            peaks.append(page.evaluate("""async data=>{
              const a=Uint8Array.from(atob(data),x=>x.charCodeAt(0));
              const decoded=await window.c.decodeAudioData(a.buffer);
              const buf=decoded.getChannelData(0);
              return Math.sqrt(buf.reduce((s,x)=>s+x*x,0)/buf.length);
            }""",data))
        print('RMS original / processed',peaks)
        assert peaks[0]>.001 and peaks[1]>2*peaks[0] and config()['raw']
        print('PASS recording path, persistent default and one-time override')
        ctx.close()
        sys.exit(0)
    if '--fullscreen' in sys.argv:
        popup('setTimeout(()=>window.close(), 5); true')
        page.wait_for_timeout(300)
        page.evaluate("""()=>{
          const player=document.createElement('div');
          player.id='player';
          player.innerHTML='<video></video><button id="toggle">Fullscreen</button>';
          document.body.appendChild(player);
          document.querySelector('#toggle').onclick=()=>{
            if(document.fullscreenElement) document.exitFullscreen();
            else player.requestFullscreen();
          };
        }""")
        def window_state():
            return sw.evaluate("async()=>(await chrome.windows.getLastFocused()).state")
        def set_state(value):
            sw.evaluate("async state=>chrome.windows.update((await chrome.windows.getLastFocused()).id,{state})",value)
            page.wait_for_timeout(350)
        def check_window(expected):
            page.wait_for_timeout(350)
            for _ in range(20):
                if window_state()==expected:return
                page.wait_for_timeout(75)
            raise AssertionError((expected,window_state()))
        for mode in ['normal','maximized','fullscreen']:
            if window_state()!=mode:set_state(mode)
            check_window(mode)
            page.click('#toggle',timeout=3000)
            check_window('fullscreen')
            assert page.evaluate("document.fullscreenElement?.id==='player'")
            assert tabs()[0]['p']['level']==100 and max(meter())>0.1
            page.click('#toggle',timeout=3000)
            check_window(mode)
            print('PASS fullscreen with capture / restore',mode)
        set_state('normal')
        page.click('#toggle')
        check_window('fullscreen')
        second=ctx.new_page()
        second.bring_to_front()
        check_window('normal')
        print('PASS switching tabs restores window')
        ctx.close()
        sys.exit(0)
    check_size(True)
    click('#expand')
    check_size(False)
    assert popup("document.querySelectorAll('.platforms button:disabled').length")==0
    assert popup("!document.querySelector('#windowsButton').disabled")
    assert popup("document.querySelector('#shrink').offsetWidth === document.querySelector('nav').offsetWidth")
    assert popup("document.querySelector('header #power').offsetWidth>0")
    if '--layout' in sys.argv:
        reopen()
        check_size(True)
        click('#topPrefs')
        click('[data-category=appearance]')
        click('[name=layout][value=expanded]')
        click('#shrink')
        reopen()
        check_size(False)
        click('nav [data-view=prefs]')
        click('[data-category=appearance]')
        click('[name=layout][value=last]')
        click('#shrink')
        reopen()
        check_size(True)
        click('#record')
        assert not model()['recording']
        check_size(True)
        click('#record')
        assert model()['recording']
        click('#pause')
        assert model()['recording']['paused']
        click('#power')
        assert not config()['active'] and model()['recording']['paused']
        click('#power')
        click('#expand')
        check_size(False)
        click('#pause')
        assert not model()['recording']['paused']
        click('#record')
        click('nav [data-view=prefs]')
        click('[data-category=recordPrefs]')
        click('#instant')
        click('#shrink')
        click('#record')
        assert model()['recording']
        click('#record')
        print('PASS opening choices, recording UI, direct record')
        ctx.close()
        sys.exit(0)
    inputval('#current input',80)
    inputval('#level',90)
    assert popup("document.querySelector('#current input').getAttribute('aria-valuetext')")=='%40'
    inputval('#level',120)
    assert popup("document.querySelector('#current input').getAttribute('aria-valuetext')")=='%80'
    click('#power')
    assert not config()['active']
    assert popup("document.querySelector('#value').textContent")=='%100'
    popup('screenshot SoundBuff-Pasif')
    reopen()
    assert popup("document.body.classList.contains('passive')")
    assert popup("document.querySelector('#master .ticks button:last-child').disabled")
    click('#power')
    assert config()['active']
    click('#expand')
    click('#protect')
    assert config()['protect']
    click('#openGuard')
    inputval('#mode','Gece')
    assert config()['mode']=='Gece'
    click('nav [data-view=home]')
    click('#mixToggle')
    def check_panel():
        size=popup("((el)=>[innerHeight,el.clientHeight,el.scrollHeight,el.scrollTop])(document.querySelector('#home'))")
        print('panel',size)
        assert size[2]<=size[1]+1 and size[3]==0
    check_panel()
    click('#mixer .steps button:nth-child(2)')
    check_panel()
    click('#mixer .steps button:nth-child(3)')
    check_panel()
    click('#mixer .steps button:first-child')
    inputval('#mixer select','Müzik')
    assert config()['eq'][0]==3
    click('#mixToggle')
    inputval('#current input',120)
    assert tabs()[0]['p']['level']==180
    click('#current [title="Site ayarları"]')
    inputval('#dialog select:nth-of-type(1)','')
    inputval('#dialogBody label:nth-of-type(2) select',150)
    popup('screenshot SoundBuff-Site')
    assert tabs()[0]['p']['level']==150
    click('#dialogBody input[type=checkbox]')
    inputval('#dialogBody .bands input',-3)
    assert tabs()[0]['p']['localFx'] and tabs()[0]['p']['eq'][0]==-3
    click('#close')
    print("PASS passive persists, protection, global and site EQ, cap")
    page2=ctx.new_page()
    page2.goto("https://music.test/b")
    page2.click("button")
    activate(page2)
    assert len(tabs())==2 and tabs()[1]['p']['level']==150
    inputval('#current input',80)
    assert sorted(t['p']['level'] for t in tabs())==[80,150]
    click('#expand')
    expanded_height=popup('innerHeight')
    click('nav [data-view=tabs]')
    assert popup('innerHeight')==expanded_height
    page.wait_for_timeout(900)
    popup('screenshot mixer')
    print('tabs count',popup("document.querySelector('#count').textContent"))
    assert popup("document.querySelectorAll('#tabList .channel').length")==2
    assert popup("document.querySelectorAll('#tabList .channel output').length")==0
    assert popup("document.querySelector('.groupCount').textContent")=='2 sekme'
    assert popup("document.querySelector('.groupValue').textContent")=='%80 – %150'
    click('.groupHead')
    assert popup("document.querySelector('.groupRows').hidden")
    click('.shared .ticks [data-n=\"100\"]')
    assert [s['p']['level'] for s in tabs()]==[100,100]
    click('.groupHead')
    inputval('.groupRows .channel:first-child input',60)
    assert [s['p']['level'] for s in tabs()]==[100,60]
    assert popup("document.querySelector('.groupValue').textContent")=='%60 – %100'
    inputval('.shared input',170)
    assert all(s['p']['level']==150 and s['p']['eq'][0]==-3 for s in tabs())
    print('PASS site group, independent level, common cap and preserved EQ')
    page.evaluate('window.c.suspend()')
    page.wait_for_timeout(3500)
    assert popup("document.querySelectorAll('#tabList .channel').length")==2
    page.evaluate('window.c.resume()')
    print("PASS quiet tab retained and popup height stable")
    click('#allTabs')
    assert popup("document.querySelectorAll('.pickTab').length")==2
    click('#close')
    click('nav [data-view=home]')
    click('#record')
    assert not model()['recording']
    click('#choices input:not(:checked)')
    check_panel()
    for step in ('microphone','format','choose'):
        click('[data-step='+step+']')
        check_panel()
        assert popup('innerHeight')==expanded_height
    popup('screenshot recording')
    download=[]
    browser.on('Browser.downloadWillBegin',lambda e:download.append(e))
    browser.send('Browser.setDownloadBehavior',{'behavior':'allow','downloadPath':str(Path(profile)/"files"),'eventsEnabled':True})
    click('#record')
    page.wait_for_timeout(1200)
    print('record',model()['recording'])
    assert len(model()['recording']['ids'])==2
    click('#pause')
    assert model()['recording']['paused']
    click('#pause')
    assert not model()['recording']['paused']
    click('#record')
    page.wait_for_timeout(900)
    print('download',len(download),model()['notice'])
    assert model()['recording']==None
    paths=list((Path(profile)/'files').glob('*.webm'))
    print("downloaded",[(p.name,p.stat().st_size) for p in paths])
    assert paths and paths[0].stat().st_size>1000
    import base64
    data=base64.b64encode(paths[0].read_bytes()).decode('utf8')
    peak=page.evaluate("""async data=>{
      const a=Uint8Array.from(atob(data),c=>c.charCodeAt(0));
      const decoded=await window.c.decodeAudioData(a.buffer);
      return decoded.getChannelData(0).reduce((v,x)=>Math.max(Math.abs(x),v),0);
    }""",data)
    assert peak>.001
    print('PASS record / pause / resume / download / decoded peak',peak)
    page2.goto("https://else.test/")
    page.wait_for_timeout(400)
    assert len(tabs())==1
    page.close()
    page2.wait_for_timeout(300)
    assert not tabs()
    print('PASS site navigation and cleanup')
    ctx.close()
