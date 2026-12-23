from pathlib import Path
import tempfile,os,sys,json,time
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
out=root/'artifacts'
with sync_playwright() as pw, tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    mic='--mic' in sys.argv
    extra=['--use-fake-device-for-media-stream'] if mic or '--outputs' in sys.argv else []
    ctx=pw.chromium.launch_persistent_context(profile,channel='chromium',headless=True,no_viewport=True,ignore_default_args=['--mute-audio'],accept_downloads=True,
        args=extra+['--window-size=850,540','--enable-unsafe-extension-debugging',f'--disable-extensions-except={ext}',f'--load-extension={ext}','--autoplay-policy=no-user-gesture-required','--disable-audio-output','--disable-background-timer-throttling'])
    sw=ctx.service_workers[0] if ctx.service_workers else ctx.wait_for_event("serviceworker")
    base=sw.url.rsplit('/',1)[0]+'/'
    print(base)
    if '--outputs' in sys.argv:
        ctx.grant_permissions(['microphone'])  # Disposable profile using synthetic inputs only.
    ctx.on("console",lambda msg:print('console',msg.type,msg.text[:200]) if msg.type in ['warning','error'] else None)
    ctx.on("weberror",lambda e:print('ERROR',e.error))
    page=ctx.pages[0]
    ctx.route('https://*.test/**',lambda route:route.fulfill(content_type='text/html',body="""<title>SoundBuff test</title>
    <button>Play</button><script>document.querySelector('button').onclick=()=>{
      const c=new AudioContext(),o=c.createOscillator(),g=c.createGain();
      g.gain.value=.03;o.connect(g).connect(c.destination);o.start();window.c=c;window.o=o;
    };</script>"""))
    page.goto('https://www.youtube.com/watch?v=aqz-KE-bpKQ',wait_until='domcontentloaded',timeout=18000)
    print("title",page.title(),page.url)
    page.wait_for_timeout(2500)
    print(page.locator('body').inner_text()[:260])
    if not page.locator('.ytp-fullscreen-button').count():sys.exit(2)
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
                res=call('Page.captureScreenshot',format='png',captureBeyondViewport=not script.endswith('Ayarlar'))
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
    activate(page)
    inputval('#level',120)
    page.wait_for_timeout(750)
    print('tabs',tabs())
    assert tabs() and tabs()[0]['p']['level']==100
    def capture_layout(filename):
        print(filename,popup("[document.body.className,innerWidth,innerHeight,document.body.scrollWidth,document.body.scrollHeight]"),max(meter()))
        popup('screenshot '+filename)
    if '--group' in sys.argv:
        popup('setTimeout(()=>window.close(),5);true')
        page.wait_for_timeout(450)
        other=ctx.new_page()
        other.goto('https://www.youtube.com/watch?v=R6MlUcmOul8',wait_until='domcontentloaded',timeout=20000)
        other.wait_for_timeout(3000)
        print('second tab',other.title())
        if '--partial' in sys.argv:
            activate(page)
            page.wait_for_timeout(800)
            click('#expand')
            click('nav [data-view=tabs]')
            assert len(tabs())==1
            assert popup("document.querySelectorAll('.siteGroup .channel').length")==2
            inputval('.shared input',85)
            assert tabs()[0]['p']['level']==85
            assert popup("document.querySelector('.shared .row').textContent.includes('1/2 bağlı')")
            capture_layout('SoundBuff-Site-Baglanti')
            popup('setTimeout(()=>window.close(),5);true')
            page.wait_for_timeout(400)
        activate(other)
        page.wait_for_timeout(800)
        if '--partial' in sys.argv:
            assert all(s['p']['level']==85 for s in tabs()) and len(tabs())==2
            print('PASS partial group, saved volume on connection')
            ctx.close()
            sys.exit(0)
        click('#expand')
        click('nav [data-view=tabs]')
        assert len(tabs())==2
        assert popup("document.querySelectorAll('.siteGroup .channel').length")==2
        inputval('.siteGroup .channel:first-child input',65)
        capture_layout('SoundBuff-Site-Grubu')
        inputval('.shared input',100)
        assert all(s['p']['level']==100 for s in tabs())
        capture_layout('SoundBuff-Ortak-Ses')
        def playing(tab):
            return tab.evaluate("Array.from(document.querySelectorAll('video')).some(m=>!m.paused && !m.ended)")
        print('media',popup("Array.from(document.querySelectorAll('.playback'),b=>[b.dataset.state,b.title])"),playing(page),playing(other))
        assert playing(page)
        background='.siteGroup .channel:last-child .playback'
        click(background)
        page.wait_for_timeout(650)
        assert not playing(page)
        assert popup("document.querySelector('.siteGroup .channel:last-child .playback').dataset.state")=='paused'
        page.wait_for_timeout(3200)
        capture_layout('SoundBuff-Duraklat')
        click(background)
        other.wait_for_timeout(900)
        assert playing(page)
        print("PASS play/pause in background YouTube tab")
        if '--outputs' in sys.argv:
            for row,num in [('first',2),('last',3)]:
                click('.siteGroup .channel:'+row+'-child .tabOutput')
                click('.outputChoice:nth-of-type('+str(num)+')')
            assert len({s['output'] for s in tabs() if s['output']})==2
            capture_layout('SoundBuff-YouTube-Cikislar')
            click('.siteGroup .channel:first-child .tabOutput')
            capture_layout('SoundBuff-YouTube-Aygit')
        ctx.close()
        sys.exit(0)
    capture_layout('SoundBuff-Kompakt')
    click('#expand')
    capture_layout('SoundBuff-Genis')
    click('#record')
    capture_layout('SoundBuff-Kayit-Sekmeler')
    click('[data-step=microphone]')
    capture_layout('SoundBuff-Mikrofon')
    click('[data-step=format]')
    capture_layout('SoundBuff-Kayit-Tercih')
    click('#raw')
    capture_layout('SoundBuff-Kayit-Orijinal')
    click('#rawProcessed')
    click('#cancel')
    click('#mixToggle')
    capture_layout('SoundBuff-Mixer')
    click('nav [data-view=tabs]')
    capture_layout('SoundBuff-Tabs')
    inputval('#tabList .channel input',100)
    click('nav [data-view=prefs]')
    capture_layout('SoundBuff-Ayarlar')
    for key,file in [('appearance','Gorunum'),('generalPrefs','Genel'),('protection','Koruma'),('recordPrefs','Kayit'),('sitePrefs','Siteler'),('backupPrefs','Uygulama')]:
        click('[data-category='+key+']')
        if key=='sitePrefs' and popup("!!document.querySelector('.saved .link')"):
            click('.saved .link')
        capture_layout('SoundBuff-Ayarlar-'+file)
        click('#prefBack')
    click('#shrink')
    click('#record')
    capture_layout('SoundBuff-Record')
    click('[data-step=format]')
    click('#raw')
    capture_layout('SoundBuff-Kompakt-Isleme')
    click('#cancel')
    assert popup("document.body.classList.contains('compact')")
    popup('setTimeout(()=>window.close(),5);true')
    page.wait_for_timeout(600)
    page.locator('.ytp-fullscreen-button').first.click(timeout=5000,force=True)
    page.wait_for_timeout(1300)
    assert sw.evaluate('async()=>(await chrome.windows.getLastFocused()).state')=='fullscreen'
    print('entered',page.evaluate('document.fullscreenElement?.id'),sw.evaluate('async()=>(await chrome.windows.getLastFocused()).state'))
    page.keyboard.press('f')
    page.wait_for_timeout(1200)
    print('exit',page.evaluate('!!document.fullscreenElement'),sw.evaluate('async()=>(await chrome.windows.getLastFocused()).state'))
    ctx.close()