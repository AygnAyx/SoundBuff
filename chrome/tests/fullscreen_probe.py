from pathlib import Path
import tempfile,os,sys,json,time
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
out=root/'artifacts'
with sync_playwright() as pw, tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    mic='--mic' in sys.argv
    extra=['--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream'] if mic else []
    ctx=pw.chromium.launch_persistent_context(profile,channel='chromium',headless=True,no_viewport=True,ignore_default_args=['--mute-audio'],accept_downloads=True,
        args=extra+['--window-size=850,540','--enable-unsafe-extension-debugging',f'--disable-extensions-except={ext}',f'--load-extension={ext}','--autoplay-policy=no-user-gesture-required','--disable-audio-output','--disable-background-timer-throttling'])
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
    def info(label):
        page.wait_for_timeout(600)
        print(label,page.evaluate("[!!document.fullscreenElement,window.innerWidth,outerWidth,screen.width]"),sw.evaluate("async()=>[(await chrome.windows.getLastFocused()).state,await chrome.tabCapture.getCapturedTabs(),events]"))
    sw.evaluate("()=>{globalThis.events=[];chrome.tabCapture.onStatusChanged.addListener(o=>events.push(o))}")
    def enter():page.evaluate("document.body.requestFullscreen()")
    enter()
    info('original')
    page.evaluate("document.exitFullscreen()")
    page.wait_for_timeout(450)
    activate(page)
    inputval('#level',120)
    print('active',tabs())
    popup('setTimeout(()=>window.close(),5);true')
    page.wait_for_timeout(500)
    enter()
    info('capture')
    print(sw.evaluate("async()=>await chrome.windows.update((await chrome.windows.getLastFocused()).id,{state:'fullscreen'})"))
    info('window')
    page.keyboard.press('Escape')
    info('escape')
    if page.evaluate('!!document.fullscreenElement'):page.evaluate("document.exitFullscreen()")
    info('exit')
    ctx.close()