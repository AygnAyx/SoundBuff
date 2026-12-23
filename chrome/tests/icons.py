from pathlib import Path
import tempfile
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
with sync_playwright() as pw,tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    c=pw.chromium.launch_persistent_context(profile,channel='chromium',headless=True,args=[f'--load-extension={ext}',f'--disable-extensions-except={ext}','--disable-audio-output'])
    sw=c.service_workers[0] if c.service_workers else c.wait_for_event('serviceworker')
    page=c.pages[0]
    errors=[]
    c.on('console',lambda msg:errors.append(msg.text) if msg.type=='error' else None)
    c.on('weberror',lambda e:errors.append(str(e.error)))
    base=sw.url.rsplit('/',1)[0]+'/'
    page.goto(base+'app.html')
    page.wait_for_timeout(300)
    page.locator('#legend canvas').first.wait_for(timeout=5000)
    page.locator('#legend').screenshot(path=root/'artifacts'/'SoundBuff-Simgeler.png')
    assert page.evaluate("""()=>Array.from(document.querySelectorAll('#legend canvas')).every(c=>{
      const ctx=c.getContext('2d');
      const pixel=(x,y)=>ctx.getImageData(x,y,1,1).data.join(',');
      return pixel(32,1)===pixel(32,6);
    })""")
    print('closed tab',page.evaluate("""async()=>{
        const t=await chrome.tabs.create({active:false,url:'about:blank'});
        await chrome.tabs.remove(t.id);
        const {icon}=await import('./icon.js');
        const {defaults,options}=await import('./model.js');
        await icon(t.id,defaults,options);
        return t.id;
    }"""))
    page.wait_for_timeout(350)
    print('rapid close')
    for _ in range(12):
        page.evaluate("""async()=>{
          const t=await chrome.tabs.create({active:false,url:'about:blank'});
          await chrome.tabs.remove(t.id);
        }""")
    page.wait_for_timeout(1300)
    page.add_init_script("""document.addEventListener('readystatechange',()=>{
        if(document.readyState==='interactive'){
          const i=document.createElement('i');
          i.dataset.icon='missing-test-icon';
          document.body.append(i);
        }
    })""")
    page.goto(base+'popup.html')
    page.wait_for_selector('i[data-icon="missing-test-icon"] path',state='attached',timeout=5000)
    page.wait_for_timeout(500)
    assert page.evaluate("""()=>Array.from(document.querySelectorAll('svg path')).every(p=>/^M/.test(p.getAttribute('d')))""")
    assert not errors,errors
    print('PASS no rim, missing SVG fallback, closed tab and rapid tab cleanup')
    c.close()