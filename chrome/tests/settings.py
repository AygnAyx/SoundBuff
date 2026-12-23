from pathlib import Path
import tempfile, json
from playwright.sync_api import sync_playwright
root=Path(__file__).resolve().parents[1]
ext=root/'extension'
out=root/'artifacts'
with sync_playwright() as pw, tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as profile:
    def launch():
        c=pw.chromium.launch_persistent_context(profile, channel='chromium', headless=True,
            args=[f'--disable-extensions-except={ext}',f'--load-extension={ext}','--disable-audio-output'])
        sw=c.service_workers[0] if c.service_workers else c.wait_for_event("serviceworker")
        p=c.pages[0]
        p.goto(sw.url.rsplit('/',1)[0]+'/app.html')
        p.set_default_timeout(5000)
        return c,p
    def ask(op,**payload):
        r=page.evaluate("async m=>await chrome.runtime.sendMessage(m)",dict(to='worker',op=op,**payload))
        assert not r.get('error'),r
        return r.get('value')
    ctx,page=launch()
    ask('site',host='https://music.test/a',patch=dict(level=170))
    ask('settings',patch=dict(active=False,master=80,windowsLink=False))
    page.reload()
    page.wait_for_selector('#amount:has-text("1 kayıtlı")')
    page.screenshot(path=out/'SoundBuff-Uygulama.png',full_page=True)
    with page.expect_download() as export:
        page.click('#backup')
    dest=Path(profile)/'backup.json'
    export.value.save_as(dest)
    data=json.loads(dest.read_text(encoding='utf8'))
    assert data['sites'][0][1]['level']==170 and 'windowsLink' not in data['options']
    page.click('#reset')
    page.click('#yes')
    page.wait_for_selector('#amount:has-text("0 kayıtlı")')
    assert ask('view')['opts']['active'] and not ask('view')['opts']['protect']
    page.set_input_files('#file',dest)
    page.click('#yes')
    page.wait_for_selector('#amount:has-text("1 kayıtlı")')
    ctx.close()
    ctx,page=launch()
    prefs=ask('view')['opts']
    assert not prefs['windowsLink']
    assert prefs['active']==False and prefs['master']==80 and ask('list')[0][1]['level']==170
    print('PASS backup download, reset, import, persisted passive state across restart')
    ctx.close()