// Rust Server - Electron main process
const { app, BrowserWindow, ipcMain, dialog, shell, Tray, Menu, Notification, screen, nativeImage } = require('electron');
const path = require('path'), core = require('./backend/core');
let win, tray, quitting = false, lastFrac = 0;
// ---------- app updates from GitHub Releases (free hosting for a free app) ----------
const REPO = 'MrLocke-Dev/rust-server', fs = require('fs'), os = require('os'), cp = require('child_process');
let upd = null;   // { version, notes, url, size, file }
const newer = (a, b) => { const x = a.replace(/^v/, '').split('.').map(Number), y = b.replace(/^v/, '').split('.').map(Number); for (let i = 0; i < 3; i++) { if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) > (y[i] || 0); } return false; };
async function checkUpdate(manual) {
  try {
    const r = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, { headers: { 'User-Agent': 'RustServer', Accept: 'application/vnd.github+json' } });
    if (!r.ok) throw new Error(r.status === 404 ? 'No releases yet' : 'GitHub said ' + r.status);
    const j = await r.json(), a = (j.assets || []).find(x => /^RustServer.*\.exe$/i.test(x.name));
    if (!a || !newer(j.tag_name, app.getVersion())) { upd = null; return { available: false, current: app.getVersion(), latest: j.tag_name }; }
    upd = { version: j.tag_name.replace(/^v/, ''), notes: (j.body || '').slice(0, 600), url: a.browser_download_url, size: a.size, file: null };
    send({ type: 'update', update: upd, current: app.getVersion() });
    if (core.S['settings.auto_update_app'] !== false && !manual) downloadUpdate().catch(() => {});
    return { available: true, current: app.getVersion(), update: upd };
  } catch (e) { if (manual) throw e; return { available: false, current: app.getVersion() }; }
}
async function downloadUpdate() {
  if (!upd) throw new Error('No update to download');
  if (upd.file && fs.existsSync(upd.file)) return upd.file;
  const file = path.join(os.tmpdir(), `RustServer-${upd.version}.exe`), res = await fetch(upd.url, { redirect: 'follow', headers: { 'User-Agent': 'RustServer' } });
  if (!res.ok) throw new Error('Download failed (' + res.status + ')');
  const out = fs.createWriteStream(file + '.part'), rd = res.body.getReader(); let got = 0;
  for (;;) { const { done, value } = await rd.read(); if (done) break; got += value.length; if (!out.write(Buffer.from(value))) await new Promise(r => out.once('drain', r)); send({ type: 'updateProgress', pct: Math.round(got / (upd.size || 1) * 100) }); }
  await new Promise(r => out.end(r));
  if (upd.size && fs.statSync(file + '.part').size !== upd.size) throw new Error('Download was incomplete');
  fs.renameSync(file + '.part', file); upd.file = file; send({ type: 'updateReady', update: upd });
  return file;
}
async function installUpdate() {
  const file = await downloadUpdate();
  core.rememberRunning();            // servers that were running start again after the update
  await core.stopAll();
  cp.spawn(file, ['/S'], { detached: true, stdio: 'ignore' }).unref();   // silent install over this one; it opens the app again when done
  quitting = true; app.quit();
}
if (!app.requestSingleInstanceLock()) app.quit();
app.on('second-instance', () => { if (win) { win.show(); win.focus(); } });
app.setAppUserModelId('com.bottleoflean.rustserver');

function size(f) {   // same idea as the Server Manager's MENU SIZE: a share of the screen, 16:9
  if (!win || Math.abs(f - lastFrac) < 0.001) return; lastFrac = f;
  const wa = screen.getDisplayMatching(win.getBounds()).workArea;
  let w = Math.round(wa.width * f), h = Math.round(w * 9 / 16);
  if (h > wa.height * f) { h = Math.round(wa.height * f); w = Math.round(h * 16 / 9); }
  win.setBounds({ x: wa.x + Math.round((wa.width - w) / 2), y: wa.y + Math.round((wa.height - h) / 2), width: w, height: h });
}
function create() {
  const wa = screen.getPrimaryDisplay().workArea, w = Math.round(wa.width * 0.8);
  win = new BrowserWindow({ width: w, height: Math.round(w * 9 / 16), frame: false, backgroundColor: '#141414', show: false, icon: path.join(__dirname, 'icon.png'),
    webPreferences: { preload: path.join(__dirname, 'preload.js'), contextIsolation: true, nodeIntegration: false } });
  win.setAspectRatio(16 / 9); win.setMenuBarVisibility(false);
  win.loadFile(path.join(__dirname, 'ui', 'index.html'));
  win.once('ready-to-show', () => { if (!process.argv.includes('--hidden')) win.show(); });
  win.on('close', e => { if (!quitting) { e.preventDefault(); win.webContents.send('rs-event', { type: 'close' }); } });
  win.webContents.setWindowOpenHandler(({ url }) => { if (/^https:/.test(url)) shell.openExternal(url); return { action: 'deny' }; });
  win.webContents.on('will-navigate', e => e.preventDefault());
}
const send = m => win && !win.isDestroyed() && win.webContents.send('rs-event', m);
function makeTray() {
  tray = new Tray(nativeImage.createFromPath(path.join(__dirname, 'icon.png')).resize({ width: 16, height: 16 }));
  tray.setToolTip('Rust Server');
  tray.setContextMenu(Menu.buildFromTemplate([{ label: 'Open Rust Server', click: () => { win.show(); win.focus(); } }, { type: 'separator' },
    { label: 'Stop servers and quit', click: () => quit(true) }]));
  tray.on('click', () => { win.show(); win.focus(); });
}
async function quit(stop) {
  core.rememberRunning();
  if (stop) await core.stopAll();
  quitting = true; app.quit();
}
const H = {
  state: () => core.state(), settings: () => core.S, setSettings: o => { core.setSettings(o); app.setLoginItemSettings({ openAtLogin: o['settings.start_with_windows'] === true, args: ['--hidden'] }); return true; },
  checks: r => core.checks(r), install: async o => {
    const res = await core.install(o);
    const exe = process.execPath;
    try { if (o.desktop) shell.writeShortcutLink(path.join(app.getPath('desktop'), 'Rust Server.lnk'), { target: exe });
      if (o.startMenu) shell.writeShortcutLink(path.join(app.getPath('appData'), 'Microsoft', 'Windows', 'Start Menu', 'Programs', 'Rust Server.lnk'), { target: exe }); } catch {}
    app.setLoginItemSettings({ openAtLogin: !!o.startWithWindows, args: ['--hidden'] });
    return res;
  },
  pickFolder: async def => { const r = await dialog.showOpenDialog(win, { defaultPath: def, properties: ['openDirectory', 'createDirectory'] }); return r.canceled ? null : r.filePaths[0]; },
  pickPlugins: async () => { const r = await dialog.showOpenDialog(win, { filters: [{ name: 'Plugins', extensions: ['cs'] }], properties: ['openFile', 'multiSelections'] }); return r.canceled ? [] : r.filePaths; },
  open: async p => { const e = await shell.openPath(p); if (e) throw new Error(e); return true; },
  openDir: id => shell.openPath(core.dirOf(id)), openCfg: id => shell.openPath(core.cfgDir(id)), openBackups: id => { require('fs').mkdirSync(core.backupsDirOf(id), { recursive: true }); return shell.openPath(core.backupsDirOf(id)); },
  trash: p => p && shell.trashItem(p),
  addServer: o => core.addServer(o), removeServer: async id => { const d = await core.removeServer(id); return d; },
  start: id => core.start(id), stop: id => core.stop(id), restart: id => core.stop(id, true), command: (id, c) => core.command(id, c), lines: id => core.lines(id),
  players: id => core.players(id), playerAction: (id, a, p, x) => core.playerAction(id, a, p, x),
  plugins: id => core.plugins(id), pluginAction: async (id, a, f) => { const r = await core.pluginAction(id, a, f);
    if (a === 'delete') { if (r) await shell.trashItem(r); return true; }
    if (a === 'config' || a === 'folder') { const e = await shell.openPath(r); if (e) throw new Error(a === 'config' ? 'This plugin has no config file yet' : e); return true; }
    return r; },
  addPlugins: async id => { const f = await H.pickPlugins(); return f.length ? core.addPlugins(id, f) : 0; },
  getConfig: id => core.getConfig(id), setConfig: (id, k, v) => core.setConfig(id, k, v),
  backups: id => core.backups(id), makeBackup: id => core.makeBackup(id), restoreBackup: (id, n) => core.restoreBackup(id, n), deleteBackup: (id, n) => core.deleteBackup(id, n),
  ips: () => core.ips(),
  getWipes: id => core.getWipes(id), setAuto: id => core.setAuto(id),
  wipe: (id, o) => core.wipe(id, o), setWipe: (id, w) => core.setWipe(id, w), firewall: id => core.firewall(id),
  version: () => app.getVersion(), checkUpdate: () => checkUpdate(true), downloadUpdate: () => downloadUpdate(), installUpdate: () => installUpdate(),
  hide: () => win.hide(), minimize: () => win.minimize(), quit: stop => quit(stop),
};
ipcMain.handle('rs', async (e, name, args) => { if (!H[name]) throw new Error('Unknown call ' + name); return H[name](...args); });
ipcMain.on('rs-size', (e, f) => size(f));
app.whenReady().then(() => {
  core.init(path.join(app.getPath('userData'), 'data'), send, (t, b) => { try { new Notification({ title: t, body: b, icon: path.join(__dirname, 'icon.png') }).show(); } catch {} });
  create(); makeTray();
  setTimeout(() => checkUpdate(false), 15000); setInterval(() => checkUpdate(false), 6 * 3600000);
});
app.on('before-quit', () => { quitting = true; });
app.on('window-all-closed', () => {});
