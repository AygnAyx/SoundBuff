from pathlib import Path
import tempfile,os,sys,json,time
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
out=root/'artifacts'
with sync_playwright() as pw, tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    mic=True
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
    ctx.grant_permissions([])
    activate(page)
    page.wait_for_timeout(700)
    click('#expand')
    click('#record')
    click('[data-step=microphone]')
    with ctx.expect_page(timeout=5000) as opened:
        click('#micAccess')
    check=opened.value
    check.set_default_timeout(4000)
    check.click('#allow')
    check.locator('#settings').wait_for()
    check.locator('#allow:enabled').wait_for()
    check.locator('#result').filter(has_text='engelliyor').wait_for()
    assert 'engelliyor' in check.inner_text('#result'),check.inner_text('#result')
    print('PASS denied mic, recovery available')
    ctx.grant_permissions(['microphone'])
    check.reload()
    check.locator('#device option:nth-child(2)').wait_for(state='attached')
    check.select_option('#device',index=1)
    check.click('#allow')
    check.locator('#result').filter(has_text='hazır').wait_for()
    assert check.evaluate("async()=> (await chrome.storage.local.get('options')).options.micId") == check.input_value('#device')
    print('PASS selected mic test and saved input')
    check.click('#back')
    page.wait_for_timeout(300)
    activate(page)
    page.wait_for_timeout(850)
    assert popup("document.querySelector('#mic').checked && document.querySelector('#choices input').checked && !document.querySelector('#microphone').hidden")
    assert not model()['recording']
    click('#record')
    page.wait_for_timeout(900)
    rec=model()['recording']
    assert rec and rec['mic'] and len(rec['ids'])==1 and rec['bytes']>1000,rec
    click('#record')
    print('PASS resume selected tab after permission, capture with mic')
    print('device list',popup("chrome.runtime.sendMessage({to:'worker',op:'devices'})"))
    if not tabs():sys.exit(3)
    click('nav [data-view=tabs]')
    click('.tabOutput')
    click('.outputChoice:nth-of-type(3)')
    assert tabs()[0]['output']
    inputval('#tabList .channel input',80)
    assert sw.evaluate("async()=> (await chrome.storage.local.get('site:music.test'))['site:music.test'].sink")==''
    click('nav [data-view=home]')
    click('#current [title="Site ayarları"]')
    devices=popup("Array.from(document.querySelector('#dialogBody select').options).map(x=>x.value)")
    assert len(devices)>1
    inputval('#dialogBody select',devices[1])
    assert tabs()[0]['p']['sink']==devices[1] and not tabs()[0]['warning']
    first=tabs()[0]['id']
    assert tabs()[0]['output']==devices[1]
    second=ctx.new_page()
    second.goto('https://music.test/sample')
    second.click('button')
    activate(second)
    page.wait_for_timeout(600)
    click('#expand')
    click('nav [data-view=tabs]')
    click('.groupRows .channel:first-child .tabOutput')
    click('.outputChoice:nth-of-type(3)')
    assignments={s['id']:s['output'] for s in tabs()}
    assert len(assignments)==2 and assignments[first]==devices[1] and devices[2] in assignments.values()
    popup('screenshot SoundBuff-Aygitlar')
    click('.groupRows .channel:first-child .tabOutput')
    popup('screenshot SoundBuff-Cikis-Secimi')
    click('.outputChoice:first-of-type')
    assert {s['id']:s['output'] for s in tabs()}[first]==devices[1]
    assert '' in [s['output'] for s in tabs()]
    assert sw.evaluate("async()=> (await chrome.storage.local.get('site:music.test'))['site:music.test'].sink")==devices[1]
    print('PASS two independent outputs, default fallback')
    ctx.close()