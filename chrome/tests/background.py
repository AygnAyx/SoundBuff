"""Verify native player control in an inactive tab without granting tabCapture for it."""
from pathlib import Path
import base64
import io
import json
import math
import shutil
import struct
import tempfile
import wave
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[1]
buffer = io.BytesIO()
with wave.open(buffer, 'wb') as wav:
    wav.setnchannels(1)
    wav.setsampwidth(2)
    wav.setframerate(8000)
    wav.writeframes(b''.join(struct.pack('<h', int(200 * math.sin(2 * math.pi * 400 * i / 8000))) for i in range(8000)))
sound = base64.b64encode(buffer.getvalue()).decode('ascii')
html = f"""<title>Background test</title><audio loop src="data:audio/wav;base64,{sound}"></audio>
<button onclick="document.querySelector('audio').play()">Play</button>"""

with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as tmp, sync_playwright() as pw:
    ext = Path(tmp) / 'extension'
    shutil.copytree(root / 'extension', ext)
    manifest = json.loads((ext / 'manifest.json').read_text('utf-8'))
    # Simulate the user accepting the optional host permission in a temporary test copy.
    manifest['host_permissions'] = manifest.pop('optional_host_permissions')
    (ext / 'manifest.json').write_text(json.dumps(manifest), encoding='utf-8')
    ctx = pw.chromium.launch_persistent_context(str(Path(tmp) / 'profile'), channel='chromium',
        headless=True, no_viewport=True, ignore_default_args=['--mute-audio'],
        args=['--window-size=1040,840', '--enable-unsafe-extension-debugging',
            f'--disable-extensions-except={ext}', f'--load-extension={ext}',
            '--autoplay-policy=no-user-gesture-required', '--disable-audio-output'])
    sw = ctx.service_workers[0] if ctx.service_workers else ctx.wait_for_event('serviceworker')
    base = sw.url.rsplit('/', 1)[0] + '/'
    ctx.route('https://*.test/**', lambda route: route.fulfill(content_type='text/html', body=html))
    background = ctx.pages[0]
    background.goto('https://background.test/media')
    background.click('button')
    active = ctx.new_page()
    active.goto('https://active.test/media')
    active.click('button')
    active.bring_to_front()
    browser = ctx.browser.new_browser_cdp_session()
    target = next(t['targetId'] for t in browser.send('Target.getTargets',{'filter':[{'type':'tab'}]})['targetInfos']
                  if t['type'] == 'tab' and t['url'] == active.url)
    browser.send('Extensions.triggerAction', {'id': base.split('/')[2], 'targetId': target})
    active.wait_for_timeout(500)

    def popup(expression):
        target = next(t for t in browser.send('Target.getTargets')['targetInfos'] if t['url'] == base+'popup.html')
        sid = browser.send('Target.attachToTarget', {'targetId': target['targetId'], 'flatten': False})['sessionId']
        replies = []
        def listen(event):
            if event['sessionId'] == sid:
                replies.append(json.loads(event['message']))
        browser.on('Target.receivedMessageFromTarget', listen)
        try:
            browser.send('Target.sendMessageToTarget', {'sessionId': sid, 'message': json.dumps({
                'id': 7, 'method': 'Runtime.evaluate', 'params': {
                    'expression': expression, 'returnByValue': True, 'awaitPromise': True}})})
            for _ in range(100):
                if replies:
                    result = replies[0]['result']
                    assert 'exceptionDetails' not in result, result
                    return result['result'].get('value')
                active.wait_for_timeout(30)
            raise AssertionError('popup timeout')
        finally:
            browser.remove_listener('Target.receivedMessageFromTarget', listen)
            browser.send('Target.detachFromTarget', {'sessionId': sid})

    popup("document.querySelector('#expand').click()")
    popup("document.querySelector('nav [data-view=tabs]').click()")
    # The inactive tab must not become selected or captured.
    row = "Array.from(document.querySelectorAll('#tabList .channel')).find(e=>e.querySelector('.tabtitle').title.includes('Background test')&&e.querySelector('.tabOutput').textContent.includes('Oynatıcı sesi'))"
    for _ in range(30):
        if popup(f"!!({row})"): break
        active.wait_for_timeout(200)
    assert popup(f"!!({row})"), popup('document.body.innerText')
    assert popup(f"({row}).querySelector('input').disabled") is False
    popup(f"(()=>{{const slider=({row}).querySelector('input');slider.value=35;slider.dispatchEvent(new Event('input'));}})()")
    active.wait_for_timeout(600)
    assert abs(background.evaluate("document.querySelector('audio').volume") - .35) < .001
    assert active.evaluate("document.querySelector('audio').volume") == 1
    popup(f"({row}).querySelector('.playback').click()")
    active.wait_for_timeout(400)
    assert background.evaluate("document.querySelector('audio').paused")
    assert not active.evaluate("document.querySelector('audio').paused")
    popup(f"({row}).querySelector('.playback').click()")
    active.wait_for_timeout(400)
    assert not background.evaluate("document.querySelector('audio').paused")
    assert sw.evaluate("async()=> (await chrome.tabs.query({active:true,currentWindow:true}))[0].url") == active.url
    state = sw.evaluate("async()=> (await chrome.runtime.sendMessage({to:'engine',op:'state'})).value.sessions")
    assert len(state) == 1 and next(iter(state.values()))['host'] == 'active.test', state
    assert popup(f"({row}).querySelector('.ticks [data-n=\"500\"]').disabled")
    popup("chrome.runtime.sendMessage({to:'worker',op:'settings',patch:{windowsLink:false}})")
    sw.evaluate("""async()=> {
      const t=(await chrome.tabs.query({})).find(t=>t.url?.includes('background.test'));
      const {heard={}}=await chrome.storage.session.get('heard');
      heard[t.id]='background.test';
      await chrome.storage.session.set({heard});
      self.sent=[];
      chrome.runtime.connectNative=()=>({postMessage:m=>sent.push(m),disconnect:()=>{},
        onMessage:{addListener:fn=>{self.receive=fn;setTimeout(()=>fn({ready:true}),20)}},
        onDisconnect:{addListener:()=>{}}});
    }""")
    popup("chrome.runtime.sendMessage({to:'worker',op:'settings',patch:{windowsLink:true}})")
    active.wait_for_timeout(500)
    native = sw.evaluate("sent.filter(m=>m.tabs?.some(t=>t.host==='background.test')).at(-1).tabs.find(t=>t.host==='background.test')")
    assert native['direct'] and native['unlinked'] and native['level']==35,native
    sw.evaluate("t=>receive({id:t.id,host:t.host,level:60})",native)
    active.wait_for_timeout(500)
    assert abs(background.evaluate("document.querySelector('audio').volume")-.60)<.001
    assert sw.evaluate("sent.filter(m=>m.tabs?.some(t=>t.host==='background.test')).at(-1).tabs.find(t=>t.host==='background.test').level")==60
    print('PASS inactive tab volume, pause/resume, Windows direct control and snapshot')
    ctx.close()
