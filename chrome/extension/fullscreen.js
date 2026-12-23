// Captured players can enter fullscreen inside a tab while the window stays normal.
// Only restore windows that SoundBuff changed, never a pre-existing F11 session.
const key = windowId => 'playerFullscreen:' + windowId;
const getWindow = id => chrome.windows.get(id).catch(() => null);
async function owner(windowId) {
  const k = key(windowId);
  return (await chrome.storage.session.get(k))[k];
}

async function leave(windowId, tabId) {
  const old = await owner(windowId);
  if (!old || old.tabId !== tabId) return;
  const win = await getWindow(windowId);
  if (win?.state === 'fullscreen') {
    await chrome.windows.update(windowId, {state:old.state});
  }
  await chrome.storage.session.remove(key(windowId));
}

async function syncPlayer(info, isManaged) {
  const {tabId, status, fullscreen} = info;
  const tab = await chrome.tabs.get(tabId).catch(() => null);
  if (!tab) return;
  const {windowId} = tab;
  if (!fullscreen || status !== 'active') return leave(windowId, tabId);
  if (!tab.active || !await isManaged(tabId)) return;
  const win = await getWindow(windowId);
  if (!win?.focused || win.type !== 'normal' || !['normal','maximized'].includes(win.state)) return;

  // Recheck after queued audio operations and rapid fullscreen toggles.
  const captures = await chrome.tabCapture.getCapturedTabs();
  if (!captures.some(c => c.tabId === tabId && c.status === 'active' && c.fullscreen)) return;
  const [current] = await chrome.tabs.query({active:true, windowId});
  if (current?.id !== tabId) return;
  await chrome.storage.session.set({[key(windowId)]:{tabId, state:win.state}});
  try {
    await chrome.windows.update(windowId, {state:'fullscreen'});
  } catch (error) {
    await chrome.storage.session.remove(key(windowId));
    throw error;
  }
}

export function bindFullscreen(run, isManaged) {
  const enqueue = job => run(job).catch(e => console.warn('SoundBuff fullscreen', e.message));
  chrome.tabCapture.onStatusChanged.addListener(info => enqueue(() => syncPlayer(info, isManaged)));
  chrome.tabs.onActivated.addListener(({tabId,windowId}) => enqueue(async () => {
    const old = await owner(windowId);
    if (old && old.tabId !== tabId) await leave(windowId, old.tabId);
  }));
  chrome.tabs.onRemoved.addListener((id, info) => {
    if (!info.isWindowClosing) enqueue(() => leave(info.windowId, id));
  });
  chrome.tabs.onDetached.addListener((id, info) => enqueue(() => leave(info.oldWindowId, id)));
  chrome.windows.onRemoved.addListener(id => enqueue(() => chrome.storage.session.remove(key(id))));
  chrome.windows.onBoundsChanged.addListener(win => {
    if (win.state === 'fullscreen') return;
    enqueue(async () => {
      // If the user left fullscreen independently, keep their window choice.
      if (await owner(win.id) && (await getWindow(win.id))?.state !== 'fullscreen') {
        await chrome.storage.session.remove(key(win.id));
      }
    });
  });
}
