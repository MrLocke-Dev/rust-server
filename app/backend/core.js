// Rust Server - backend: SteamCMD, Rust dedicated server processes, Oxide/Carbon, RCON, backups, wipes.
// Everything here uses things that exist in vanilla Rust / Steam: SteamCMD app 258550, the server's own
// command line convars, -logfile, and WebRCON (+rcon.web 1).
const fs = require('fs'), fsp = fs.promises, path = require('path'), os = require('os'), cp = require('child_process');
const WebSocket = require('ws'), AdmZip = require('adm-zip');

const URLS = {
  steamcmd: 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip',
  OXIDE: 'https://github.com/OxideMod/Oxide.Rust/releases/latest/download/Oxide.Rust.zip',
  CARBON: 'https://github.com/CarbonCommunity/Carbon/releases/download/production_build/Carbon.Windows.Release.zip',
};
const CFG_DEFAULTS = { hostname: 'My Rust Server', description: 'Hosted with Rust Server', maxplayers: '50', port: '28015', level: 'Procedural Map',
  worldsize: '3500', seed: '', saveinterval: '600', tickrate: '30', pve: 'false', 'decay.scale': '1', headerimage: '', url: '' };
const CFG_ORDER = ['hostname', 'description', 'maxplayers', 'port', 'level', 'worldsize', 'seed', 'saveinterval', 'tickrate', 'pve', 'decay.scale', 'headerimage', 'url'];

let DATA, emit = () => {}, notify = () => {};
const S = {}, servers = [], rt = {};
const P = () => ({ root: S['setup.root'] || 'C:\\RustServer' });
const steamcmdExe = () => path.join(P().root, 'steamcmd', 'steamcmd.exe');
const serversDir = () => S['settings.servers_folder'] || path.join(P().root, 'servers');
const slug = s => s.toLowerCase().replace(/[^a-z0-9]+/g, '_').replace(/^_|_$/g, '') || 'server';
const sleep = ms => new Promise(r => setTimeout(r, ms));
const val = (k, def) => S[k] === undefined ? def : S[k];
const slide = (k, lo, hi, def) => S[k] === undefined ? def : Math.round(lo + (hi - lo) * S[k]);

// ---------------------------------------------------------------- storage
function load(dir) {
  DATA = dir; fs.mkdirSync(dir, { recursive: true });
  try { Object.assign(S, JSON.parse(fs.readFileSync(path.join(dir, 'settings.json'), 'utf8'))); } catch {}
  try { servers.push(...JSON.parse(fs.readFileSync(path.join(dir, 'servers.json'), 'utf8'))); } catch {}
  servers.forEach(s => rt[s.id] = newRt());
}
function newRt() { return { status: 'STOPPED', info: null, lines: [], logPos: 0, proc: null, ws: null, pend: {}, idn: 1, want: false, errors: new Set() }; }
function save() {
  fs.writeFileSync(path.join(DATA, 'settings.json'), JSON.stringify(S, null, 1));
  fs.writeFileSync(path.join(DATA, 'servers.json'), JSON.stringify(servers, null, 1));
}
function setSettings(obj) { const keep = ['setup.installed', 'setup.root']; for (const k of keep) if (obj[k] === undefined) delete obj[k]; Object.assign(S, obj); save(); return true; }
const byId = id => { const s = servers.find(x => x.id === id); if (!s) throw new Error('No such server'); return s; };
const idDir = s => path.join(s.dir, 'server', s.id);
const cfgDir = s => path.join(idDir(s), 'cfg');
const fwDir = s => s.framework === 'CARBON' ? path.join(s.dir, 'carbon') : path.join(s.dir, 'oxide');
const pluginsDir = s => path.join(fwDir(s), 'plugins');

// ---------------------------------------------------------------- state for the UI
function state() {
  return {
    installed: !!S['setup.installed'],
    servers: servers.map(s => {
      const r = rt[s.id], i = r.info || {};
      return { id: s.id, name: s.name, hostname: s.cfg.hostname, fw: s.framework, map: s.cfg.level, size: +s.cfg.worldsize, seed: s.cfg.seed, port: +s.cfg.port,
        run: r.status === 'RUNNING', status: r.status, pl: i.Players || 0, max: i.MaxPlayers || +s.cfg.maxplayers, fps: i.Framerate || 0,
        up: i.Uptime ? fmtUp(i.Uptime) : '-', autoRestart: s.autoRestart !== false, wipe: s.wipe || { repeat: 'OFF' }, nextWipe: nextWipe(s),
        plugins: s.framework === 'VANILLA' ? 0 : countPlugins(s), dir: s.dir };
    })
  };
}
const fmtUp = sec => { const h = Math.floor(sec / 3600), m = Math.floor(sec % 3600 / 60); return h >= 24 ? Math.floor(h / 24) + 'd ' + (h % 24) + 'h' : h + 'h ' + m + 'm'; };
function countPlugins(s) { try { return fs.readdirSync(pluginsDir(s)).filter(f => f.endsWith('.cs')).length; } catch { return 0; } }
const push = () => emit({ type: 'state', state: state() });

// ---------------------------------------------------------------- downloads / processes
async function download(url, file, onPct) {
  const res = await fetch(url, { redirect: 'follow' });
  if (!res.ok) throw new Error(`Download failed (${res.status}): ${url}`);
  const total = +res.headers.get('content-length') || 0; let got = 0;
  await fsp.mkdir(path.dirname(file), { recursive: true });
  const out = fs.createWriteStream(file);
  const rd = res.body.getReader();
  for (;;) { const { done, value } = await rd.read(); if (done) break; got += value.length; if (!out.write(Buffer.from(value))) await new Promise(r => out.once('drain', r)); if (total && onPct) onPct(got / total); }
  await new Promise((ok, bad) => out.end(e => e ? bad(e) : ok()));
}
function run(exe, args, opt, onLine) {
  return new Promise((ok, bad) => {
    const p = cp.spawn(exe, args, Object.assign({ windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'] }, opt));
    let buf = '';
    const feed = d => { buf += d.toString(); const parts = buf.split(/\r?\n|\r/); buf = parts.pop(); parts.forEach(l => l.trim() && onLine && onLine(l.trim())); };
    p.stdout && p.stdout.on('data', feed); p.stderr && p.stderr.on('data', feed);
    p.on('error', bad); p.on('close', code => { if (buf.trim() && onLine) onLine(buf.trim()); ok(code); });
  });
}
async function ensureSteamCmd(log) {
  if (fs.existsSync(steamcmdExe())) return;
  const z = path.join(P().root, 'downloads', 'steamcmd.zip');
  log('Downloading SteamCMD', 0); await download(URLS.steamcmd, z);
  await unzip(z, path.dirname(steamcmdExe()));
  log('Updating SteamCMD (first run, can take a few minutes)', 0);
  const t0 = Date.now(), hb = setInterval(() => log('Updating SteamCMD (first run)  ·  ' + Math.round((Date.now() - t0) / 1000) + 's'), 5000);
  try { await run(steamcmdExe(), ['+quit'], { cwd: path.dirname(steamcmdExe()) }, l => log(l)); } finally { clearInterval(hb); }
}
// SteamCMD: download / update the Rust dedicated server (app 258550) into the server's folder
async function steamUpdate(s, log, onPct) {
  await ensureSteamCmd(log);
  const args = ['+force_install_dir', s.dir, '+login', 'anonymous', '+app_update', '258550'];
  if (val('settings.validate_files', false)) args.push('validate');
  args.push('+quit');
  const EXPECT = 9.6 * 1073741824, t0 = Date.now();
  let lastSize = -1, lastT = Date.now(), speed = 0;
  let busy = false;
  const watch = setInterval(async () => {
    if (busy) return; busy = true;
    const sz = await dirSize(s.dir); busy = false; const dt = (Date.now() - lastT) / 1000;
    if (lastSize >= 0 && dt > 0) speed = speed ? speed * 0.6 + Math.max(0, sz - lastSize) / dt * 0.4 : Math.max(0, sz - lastSize) / dt;
    lastSize = sz; lastT = Date.now();
    const el = Math.round((Date.now() - t0) / 1000);
    onPct && onPct(Math.min(0.99, sz / EXPECT), `${(sz / 1073741824).toFixed(1)} / ~9.6 GB  ·  ${(speed / 1048576).toFixed(1)} MB/s  ·  ${Math.floor(el / 60)}m ${el % 60}s`);
  }, 3000);
  try {
  for (let tryN = 1; tryN <= 3; tryN++) {
    let ok = false;
    const code = await run(steamcmdExe(), args, { cwd: path.dirname(steamcmdExe()) }, l => {
      const m = l.match(/Update state \(0x\w+\) (\w+), progress: ([\d.]+) \((\d+) \/ (\d+)\)/);
      if (m) return;
      if (/Success! App '258550'/.test(l)) ok = true;
      log(l);
    });
    if (ok || (code === 0 && fs.existsSync(path.join(s.dir, 'RustDedicated.exe')))) return;
    log(`SteamCMD stopped (code ${code}), trying again (${tryN} / 3)`);
  }
  } finally { clearInterval(watch); }
  throw new Error('SteamCMD could not download the Rust server. Check your internet connection and free space.');
}
async function installFramework(s, log) {
  if (s.framework === 'VANILLA') return;
  const z = path.join(P().root, 'downloads', s.framework.toLowerCase() + '.zip');
  log('Downloading ' + (s.framework === 'OXIDE' ? 'Oxide (uMod)' : 'Carbon'));
  await download(URLS[s.framework], z);
  log('Installing ' + (s.framework === 'OXIDE' ? 'Oxide (uMod)' : 'Carbon'));
  await unzip(z, s.dir);
  fs.mkdirSync(pluginsDir(s), { recursive: true });
}
function copyBundledPlugins(s) {
  const src = path.join(__dirname, 'plugins'); let n = 0;
  if (s.framework === 'VANILLA' || !fs.existsSync(src)) return 0;
  fs.mkdirSync(pluginsDir(s), { recursive: true });
  for (const f of fs.readdirSync(src)) if (f.endsWith('.cs')) { fs.copyFileSync(path.join(src, f), path.join(pluginsDir(s), f)); n++; }
  return n;
}
// Windows Firewall: game port and query port (UDP). RCON stays local only, so it is never opened.
async function firewall(s) {
  const ps = path.join(os.tmpdir(), 'rustserver_fw.ps1'), g = +s.cfg.port, q = g + 2, nm = 'Rust Server - ' + s.name;
  fs.writeFileSync(ps, `netsh advfirewall firewall delete rule name="${nm}"\nnetsh advfirewall firewall add rule name="${nm}" dir=in action=allow protocol=UDP localport=${g},${q}\n`);
  await run('powershell.exe', ['-NoProfile', '-Command', `Start-Process powershell -Verb RunAs -WindowStyle Hidden -Wait -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File','${ps}'`], {});
  return `UDP ${g} + ${q}`;
}

// ---------------------------------------------------------------- setup (first run)
async function checks(root) {
  root = root || P().root;
  const drive = path.parse(path.resolve(root)).root;
  let free = 0; try { const st = await fsp.statfs(drive); free = st.bavail * st.bsize; } catch {}
  let net = false; try { const r = await fetch('https://github.com', { method: 'HEAD' }); net = r.ok || r.status < 500; } catch {}
  const rel = os.release().split('.'), win11 = +rel[2] >= 22000;
  return { os: (process.platform === 'win32' ? (win11 ? 'Windows 11' : 'Windows 10') : os.type()) + ' ' + (os.arch() === 'x64' ? '64-bit' : os.arch()),
    osOk: process.platform === 'win32' && os.arch() === 'x64', mem: Math.round(os.totalmem() / 1073741824), free: Math.round(free / 1073741824), drive,
    net, vc: fs.existsSync(path.join(process.env.SystemRoot || 'C:\\Windows', 'System32', 'vcruntime140.dll')), steamcmd: fs.existsSync(steamcmdExe()) };
}
async function install(o) {
  // o: { root, serversFolder, rust, framework, plugins, firewall, map, desktop, startMenu, startWithWindows }
  const log = (t, pct) => emit({ type: 'install', text: t, pct });
  S['setup.root'] = o.root; S['settings.servers_folder'] = o.serversFolder; save();
  fs.mkdirSync(o.root, { recursive: true }); fs.mkdirSync(o.serversFolder, { recursive: true });
  log('Created ' + o.root, 3);
  await ensureSteamCmd(t => log(t, 10)); log('SteamCMD ready', 15);
  const result = { framework: o.framework, plugins: 0, fw: '', build: '' };
  if (o.rust) {
    const map = [['Procedural Map', '3500'], ['Procedural Map', '4500'], ['Craggy Island', '0'], ['Barren', '3500']][o.map || 0];
    const s = newServer('MAIN', o.framework, { level: map[0], worldsize: map[1] });
    await steamUpdate(s, t => log(t), (f, t) => log('Downloading Rust dedicated server  ·  ' + t, Math.round(15 + f * 60)));
    log('Rust dedicated server installed', 76);
    await installFramework(s, t => log(t, 82));
    if (o.plugins) { result.plugins = copyBundledPlugins(s); log(`Added ${result.plugins} BᴏᴛᴛʟᴇOꜰLᴇᴀɴ plugins`, 88); }
    if (o.firewall) { try { log('Adding firewall rules (Windows will ask to allow it)', 90); result.fw = await firewall(s); } catch (e) { log('Firewall rules skipped: ' + e.message, 90); } }
    log('Writing server settings', 94);
  }
  S['setup.installed'] = true; S['settings.start_with_windows'] = !!o.startWithWindows; save();
  log('Done', 100); push();
  return result;
}
function newServer(name, framework, cfg) {
  let id = slug(name), k = 2; while (servers.some(s => s.id === id)) id = slug(name) + '_' + k++;
  const usedPorts = servers.map(s => +s.cfg.port); let port = 28015; while (usedPorts.includes(port)) port += 10;
  const s = { id, name: name.toUpperCase().slice(0, 14), framework, dir: path.join(serversDir(), id), autoRestart: true, wipe: { repeat: 'OFF', day: 'THU', time: '19:00', type: 'MAP ONLY' }, wipeLog: [],
    rconPass: require('crypto').randomBytes(18).toString('base64url'),
    cfg: Object.assign({}, CFG_DEFAULTS, { seed: String(Math.floor(Math.random() * 2147483647)), port: String(port) }, cfg || {}) };
  if (s.cfg.level !== 'Procedural Map') s.cfg.worldsize = '0';
  servers.push(s); rt[s.id] = newRt(); fs.mkdirSync(s.dir, { recursive: true }); save();
  return s;
}
async function addServer(o) {
  const map = { 'Procedural Map': null }[o.map];
  const s = newServer(o.name, o.framework, { level: o.map, worldsize: o.size, maxplayers: o.max });
  const prog = (t, pct) => emit({ type: 'progress', id: s.id, text: t, pct });
  try {
    await steamUpdate(s, t => prog(t), (f, t) => prog('Downloading Rust dedicated server  ·  ' + t, Math.round(f * 80)));
    await installFramework(s, t => prog(t, 85));
    if (o.plugins) copyBundledPlugins(s);
    if (val('settings.open_firewall_ports', true)) { prog('Adding firewall rules', 92); try { await firewall(s); } catch {} }
    prog('Done', 100);
  } catch (e) { prog('Failed: ' + e.message, -1); throw e; }
  push(); return s.id;
}
async function removeServer(id) {
  const s = byId(id); if (rt[id].status !== 'STOPPED') throw new Error('Stop the server first');
  servers.splice(servers.indexOf(s), 1); delete rt[id]; save(); push(); return s.dir;
}

// ---------------------------------------------------------------- run / stop
function addLines(s, arr) {
  const r = rt[s.id]; r.lines.push(...arr); if (r.lines.length > 1500) r.lines.splice(0, r.lines.length - 1500);
  emit({ type: 'log', id: s.id, lines: arr });
}
const tnow = () => new Date().toTimeString().slice(0, 8);
function kindOf(l) {
  if (/\[(TEAM )?CHAT\]|^\[CHAT/i.test(l)) return 'CHAT';
  if (/exception|error|failed (?:to )?(?:compil|load|call|initiali)|unable to (?:load|compile)/i.test(l)) return 'ERROR';
  if (/warn/i.test(l)) return 'WARNING';
  if (/^\[(Oxide|Carbon)\]|Loaded plugin|Unloaded plugin/i.test(l)) return 'PLUGIN';
  return 'SERVER';
}
// which plugin a log line blames, for Oxide and Carbon errors (compile, load, hook, timer...)
function pluginOf(l) {
  const m = l.match(/Error while compiling:?\s+'?([A-Za-z0-9_]+)/i) || l.match(/Failed (?:compiling|to compile)\s+'?([A-Za-z0-9_]+)/i)
    || l.match(/(?:in|on|from) plugin '([A-Za-z0-9_ ]+?)(?: v[\d.]+)?'/i) || l.match(/Failed to (?:initiali[sz]e|load|unload) plugin '?([A-Za-z0-9_]+)/i)
    || l.match(/(?:Unable to|Failed to) (?:load|compile)\W+([A-Za-z0-9_]+)/i) || l.match(/\(([A-Za-z0-9_]+) v[\d.]+\)/);
  return m ? m[1].replace(/\.cs$/, '').replace(/\s+/g, '') : null;
}
const sysLine = (s, t, k = 'SERVER') => addLines(s, [[tnow(), t, k]]);
async function start(id) {
  const s = byId(id), r = rt[id];
  if (r.status !== 'STOPPED') return;
  r.want = true;
  if (val('settings.update_on_start', true)) {
    r.status = 'UPDATING'; push(); sysLine(s, 'Updating before start (SteamCMD app_update 258550)');
    try {
      await steamUpdate(s, t => sysLine(s, t), (f, t) => { r.updPct = f; emit({ type: 'progress', id, text: 'Updating  ·  ' + t, pct: Math.round(f * 100) }); });
      sysLine(s, 'Rust server is up to date');
      if (s.framework !== 'VANILLA' && val('settings.update_framework', true)) { await installFramework(s, t => sysLine(s, t)); sysLine(s, (s.framework === 'OXIDE' ? 'Oxide' : 'Carbon') + ' is up to date'); }
    } catch (e) { sysLine(s, 'Update failed: ' + e.message + ' (starting anyway)', 'ERROR'); }
    emit({ type: 'progress', id, text: '', pct: 100 });
  }
  if (!fs.existsSync(path.join(s.dir, 'RustDedicated.exe'))) { r.status = 'STOPPED'; r.want = false; push(); throw new Error('RustDedicated.exe is missing. Turn on UPDATE ON START (SETTINGS > UPDATES) or reinstall the server.'); }
  const port = +s.cfg.port, logFile = path.join(P().root, 'logs', s.id + '.log');
  fs.mkdirSync(path.dirname(logFile), { recursive: true }); try { fs.writeFileSync(logFile, ''); } catch {}
  const args = ['-batchmode', '-nographics', '-logfile', logFile, '+server.identity', s.id, '+server.ip', '0.0.0.0', '+server.port', String(port), '+server.queryport', String(port + 2),
    '+rcon.web', '1', '+rcon.ip', '127.0.0.1', '+rcon.port', String(port + 1), '+rcon.password', s.rconPass, '+app.port', String(28082 + servers.indexOf(s))];
  for (const k of CFG_ORDER) {
    if (k === 'port') continue;
    const v = s.cfg[k]; if (v === '' || v === undefined) continue;
    if (k === 'worldsize' && s.cfg.level !== 'Procedural Map') continue;
    args.push(k.includes('.') ? '+' + k : '+server.' + k, String(v));
  }
  r.status = 'STARTING'; r.info = null; r.logPos = 0; r.errors.clear(); push();
  sysLine(s, 'Starting RustDedicated.exe');
  const p = cp.spawn(path.join(s.dir, 'RustDedicated.exe'), args, { cwd: s.dir, windowsHide: true, stdio: 'ignore' });
  r.proc = p; r.started = Date.now();
  p.on('exit', code => {
    r.proc = null; closeRcon(s); const was = r.status; r.status = 'STOPPED'; r.info = null; push();
    sysLine(s, `Server closed (code ${code})`);
    if (r.want && was !== 'STOPPING' && val('settings.restart_if_crashed', true)) {
      sysLine(s, 'The server closed on its own. Starting it again in 10 seconds.', 'WARNING'); notify(s.name + ' crashed', 'Starting it again.');
      setTimeout(() => start(id).catch(() => {}), 10000);
    } else if (was === 'STOPPING' && r.restartAfter) { r.restartAfter = false; setTimeout(() => start(id).catch(() => {}), 2000); }
  });
  p.on('error', e => sysLine(s, 'Could not start: ' + e.message, 'ERROR'));
  tail(s, logFile);
}
function tail(s, file) {
  const r = rt[s.id]; clearInterval(r.tailT);
  r.tailT = setInterval(() => {
    if (!r.proc && r.status === 'STOPPED') { clearInterval(r.tailT); }
    let st; try { st = fs.statSync(file); } catch { return; }
    if (st.size < r.logPos) r.logPos = 0;
    if (st.size === r.logPos) return;
    const fd = fs.openSync(file, 'r'), len = Math.min(st.size - r.logPos, 1 << 20), b = Buffer.alloc(len);
    fs.readSync(fd, b, 0, len, r.logPos); fs.closeSync(fd);
    const txt = b.toString('utf8'), cut = txt.lastIndexOf('\n'); if (cut < 0) return;
    r.logPos += Buffer.byteLength(txt.slice(0, cut + 1));
    const out = [];
    for (let l of txt.slice(0, cut).split(/\r?\n/)) {
      l = l.trim(); if (!l || /^\(Filename:|^UnityEngine\.|^\s*at /.test(l)) continue;
      out.push([tnow(), l, kindOf(l)]);
      if (/Server startup complete/i.test(l)) { r.status = 'RUNNING'; push(); connectRcon(s); notify(s.name + ' is running', 'Players can join on port ' + s.cfg.port); hook('started', s); }
      if (out[out.length - 1][2] === 'ERROR') {   // plugin errors: mark the plugin, tell the user (once a minute per plugin)
        const pn = pluginOf(l);
        if (pn) {
          r.errors.add(pn); const et = r.errT || (r.errT = {});
          if (!et[pn] || Date.now() - et[pn] > 60000) { et[pn] = Date.now(); notify(s.name + ': ' + pn + ' has an error', l.slice(0, 220)); emit({ type: 'pluginError', id: s.id, plugin: pn, text: l }); }
        }
      }
    }
    if (out.length) addLines(s, out.slice(-400));
  }, 700);
}
async function stop(id, restart) {
  const s = byId(id), r = rt[id]; r.want = !!restart; r.restartAfter = !!restart;
  if (!r.proc) { r.status = 'STOPPED'; push(); return; }
  r.status = 'STOPPING'; push(); sysLine(s, restart ? 'Restarting: saving and closing' : 'Stopping: saving and closing');
  try { await rcon(id, 'server.save', 30000); } catch {}
  try { await rcon(id, 'quit', 3000); } catch {}
  for (let i = 0; i < 90 && r.proc; i++) await sleep(1000);
  if (r.proc) { sysLine(s, 'Server did not close, ending it', 'WARNING'); try { r.proc.kill(); } catch {} }
  hook('stopped', s);
}
const stopAll = () => Promise.all(servers.filter(s => rt[s.id].proc).map(s => stop(s.id)));

// ---------------------------------------------------------------- WebRCON
function connectRcon(s) {
  const r = rt[s.id]; if (r.ws || !r.proc) return;
  const ws = new WebSocket(`ws://127.0.0.1:${+s.cfg.port + 1}/${s.rconPass}`);
  r.ws = ws;
  ws.on('message', d => { let m; try { m = JSON.parse(d.toString()); } catch { return; }
    const cb = r.pend[m.Identifier]; if (cb) { delete r.pend[m.Identifier]; cb(m.Message); } });
  ws.on('close', () => { r.ws = null; if (r.proc && r.status === 'RUNNING') setTimeout(() => connectRcon(s), 3000); });
  ws.on('error', () => {});
}
function closeRcon(s) { const r = rt[s.id]; if (r && r.ws) { try { r.ws.close(); } catch {} r.ws = null; } }
function rcon(id, cmd, timeout = 8000) {
  const r = rt[id];
  return new Promise((ok, bad) => {
    if (!r || !r.ws || r.ws.readyState !== 1) return bad(new Error('The server is not running'));
    const n = r.idn++ % 100000 + 1000; const t = setTimeout(() => { delete r.pend[n]; bad(new Error('No answer from the server')); }, timeout);
    r.pend[n] = m => { clearTimeout(t); ok(m); };
    r.ws.send(JSON.stringify({ Identifier: n, Message: cmd, Name: 'RustServer' }));
  });
}
async function command(id, cmd) {
  const s = byId(id); sysLine(s, '> ' + cmd, 'RCON');
  const res = await rcon(id, cmd); if (res && res.trim()) addLines(s, res.trim().split(/\r?\n/).slice(0, 200).map(l => [tnow(), l, 'SERVER']));
  return res;
}
async function poll() {
  for (const s of servers) { const r = rt[s.id]; if (r.status !== 'RUNNING') continue;
    try { r.info = JSON.parse(await rcon(s.id, 'serverinfo', 4000)); } catch {} }
  push();
}

// ---------------------------------------------------------------- players
function readCfgList(s, file, word) {
  try { return fs.readFileSync(path.join(cfgDir(s), file), 'utf8').split(/\r?\n/).map(l => l.match(new RegExp('^' + word + '\\s+(\\d+)\\s+"([^"]*)"(?:\\s+"([^"]*)")?'))).filter(Boolean).map(m => ({ id: m[1], name: m[2], reason: m[3] || '' })); } catch { return []; }
}
async function players(id) {
  const s = byId(id); let list = [];
  try { list = JSON.parse(await rcon(id, 'playerlist')); } catch {}
  const admins = new Set(readCfgList(s, 'users.cfg', 'ownerid').map(a => a.id));
  const out = list.map(p => ({ id: p.SteamID, name: p.DisplayName, ping: p.Ping, secs: p.ConnectedSeconds, status: 'ONLINE', admin: admins.has(p.SteamID) }));
  for (const b of readCfgList(s, 'bans.cfg', 'banid')) if (!out.some(p => p.id === b.id)) out.push({ id: b.id, name: b.name || b.id, status: 'BANNED', reason: b.reason, admin: admins.has(b.id) });
  return out;
}
async function playerAction(id, act, p, extra) {
  const q = x => '"' + String(x || '').replace(/"/g, "'") + '"';
  const cmds = { kick: `kick ${p.id} ${q(extra || 'Kicked')}`, ban: `banid ${p.id} ${q(p.name)} ${q(extra || 'Banned')}`, unban: `unban ${p.id}`,
    admin: `ownerid ${p.id} ${q(p.name)} ${q('Rust Server app')}`, unadmin: `removeowner ${p.id}`, say: `say ${q(extra)}` };
  const res = await command(id, cmds[act]);
  if (['ban', 'unban', 'admin', 'unadmin'].includes(act)) await rcon(id, 'server.writecfg').catch(() => {});
  return res;
}

// ---------------------------------------------------------------- plugins
function plugins(id) {
  const s = byId(id); if (s.framework === 'VANILLA') return [];
  const dir = pluginsDir(s), dis = path.join(dir, 'disabled'), out = [];
  const read = (d, status) => { let fl = []; try { fl = fs.readdirSync(d).filter(f => f.endsWith('.cs')); } catch {}
    for (const f of fl) { const fp = path.join(d, f), st = fs.statSync(fp), head = fs.readFileSync(fp, 'utf8').slice(0, 6000);
      const m = head.match(/\[Info\(\s*"([^"]*)"\s*,\s*"([^"]*)"\s*,\s*"([^"]*)"/), base = f.slice(0, -3);
      out.push({ file: f, name: m ? m[1] : base, author: m ? m[2] : '', version: m ? m[3] : '', status: status === 'ENABLED' && rt[id].errors.has(base) ? 'ERROR' : status,
        modified: st.mtime.toISOString(), size: st.size }); } };
  read(dir, 'ENABLED'); read(dis, 'DISABLED');
  return out.sort((a, b) => a.name.localeCompare(b.name));
}
async function pluginAction(id, act, file) {
  const s = byId(id), dir = pluginsDir(s), dis = path.join(dir, 'disabled'), base = file.replace(/\.cs$/, '');
  const live = rt[id].status === 'RUNNING', rl = s.framework === 'CARBON' ? 'c.reload' : 'oxide.reload', ul = s.framework === 'CARBON' ? 'c.unload' : 'oxide.unload';
  if (act === 'reload') return live ? command(id, `${rl} ${base}`) : 'Loads next time the server starts';
  if (act === 'reloadall') return live ? command(id, `${rl} *`) : '';
  if (act === 'disable') { fs.mkdirSync(dis, { recursive: true }); fs.renameSync(path.join(dir, file), path.join(dis, file)); if (live) await command(id, `${ul} ${base}`).catch(() => {}); return; }
  if (act === 'enable') { fs.renameSync(path.join(dis, file), path.join(dir, file)); return; }
  if (act === 'delete') { const p = [path.join(dir, file), path.join(dis, file)].find(fs.existsSync); return p; }
  if (act === 'config') return path.join(fwDir(s), s.framework === 'CARBON' ? 'configs' : 'config', base + '.json');
  if (act === 'folder') { fs.mkdirSync(dir, { recursive: true }); return dir; }
}
function addPlugins(id, files) {
  const s = byId(id); if (s.framework === 'VANILLA') throw new Error('This server is vanilla. Pick Oxide or Carbon in CONFIG to use plugins.');
  fs.mkdirSync(pluginsDir(s), { recursive: true });
  for (const f of files) fs.copyFileSync(f, path.join(pluginsDir(s), path.basename(f)));
  return files.length;
}

// ---------------------------------------------------------------- config
function getConfig(id) { const s = byId(id); return { cfg: s.cfg, defaults: CFG_DEFAULTS, order: CFG_ORDER, framework: s.framework, name: s.name }; }
async function setConfig(id, key, value) {
  const s = byId(id);
  if (key === 'name') s.name = String(value).toUpperCase().slice(0, 14);
  else if (key === 'framework') {
    if (rt[id].status !== 'STOPPED') throw new Error('Stop the server first');
    s.framework = value; save(); await installFramework(s, t => sysLine(s, t));
  } else s.cfg[key] = String(value);
  save(); push(); return true;
}

// ---------------------------------------------------------------- backups
const backupsDir = s => path.join(P().root, 'backups', s.id);
async function dirSize(d) { let n = 0, ents = []; try { ents = await fsp.readdir(d, { withFileTypes: true }); } catch { return 0; }
  for (const e of ents) { const p = path.join(d, e.name); try { n += e.isDirectory() ? await dirSize(p) : (await fsp.stat(p)).size; } catch {} }
  await new Promise(r => setImmediate(r)); return n; }
const unzip = (z, to) => new Promise((ok, bad) => new AdmZip(z).extractAllToAsync(to, true, false, e => e ? bad(e) : ok()));
function backups(id) {
  const s = byId(id), d = backupsDir(s); let l = []; try { l = fs.readdirSync(d); } catch {}
  return l.map(n => { try { return Object.assign({ name: n }, JSON.parse(fs.readFileSync(path.join(d, n, 'backup.json'), 'utf8'))); } catch { return null; } }).filter(Boolean).sort((a, b) => b.when - a.when);
}
async function makeBackup(id, type = 'MANUAL') {
  const s = byId(id), r = rt[id];
  if (r.status === 'RUNNING') { try { await rcon(id, 'server.save', 60000); } catch {} }
  const stamp = new Date().toISOString().slice(0, 16).replace('T', '_').replace(':', '-'), out = path.join(backupsDir(s), stamp + '_' + type.toLowerCase().replace(/ /g, '_'));
  fs.mkdirSync(out, { recursive: true });
  if (fs.existsSync(idDir(s))) await fsp.cp(idDir(s), path.join(out, 'server'), { recursive: true });
  const plug = val('opt.backups.INCLUDE PLUGINS', true) && s.framework !== 'VANILLA' && fs.existsSync(fwDir(s));
  if (plug) await fsp.cp(fwDir(s), path.join(out, path.basename(fwDir(s))), { recursive: true, filter: f => !/[\\/]logs([\\/]|$)/i.test(f) });
  const meta = { when: Date.now(), type, plugins: plug, size: await dirSize(out) };
  fs.writeFileSync(path.join(out, 'backup.json'), JSON.stringify(meta));
  const keep = slide('settings.backups_kept', 1, 30, 10), all = backups(id);
  for (const b of all.slice(keep)) await fsp.rm(path.join(backupsDir(s), b.name), { recursive: true, force: true });
  sysLine(s, 'Backup made (' + (meta.size / 1073741824).toFixed(2) + ' GB)');
  return meta;
}
async function restoreBackup(id, name) {
  const s = byId(id), was = rt[id].status !== 'STOPPED', src = path.join(backupsDir(s), name);
  if (was) await stop(id);
  await fsp.rm(idDir(s), { recursive: true, force: true });
  if (fs.existsSync(path.join(src, 'server'))) await fsp.cp(path.join(src, 'server'), idDir(s), { recursive: true });
  const pf = path.join(src, path.basename(fwDir(s))); if (fs.existsSync(pf)) await fsp.cp(pf, fwDir(s), { recursive: true });
  sysLine(s, 'Restored backup ' + name);
  if (was) await start(id);
}
function deleteBackup(id, name) { return fsp.rm(path.join(backupsDir(byId(id)), name), { recursive: true, force: true }); }

// ---------------------------------------------------------------- wipes
async function wipe(id, o = {}) {
  const s = byId(id), was = rt[id].status !== 'STOPPED', bp = o.type === 'MAP + BLUEPRINTS';
  if (was && o.warn !== false && val('opt.wipes.WARN PLAYERS IN CHAT', true)) {
    for (const m of [5, 1]) { await rcon(id, `say "Server wiping in ${m} minute${m > 1 ? 's' : ''}"`).catch(() => {}); await sleep(m === 5 ? 240000 : 60000); }
  }
  if (val('opt.wipes.BACKUP BEFORE WIPE', true) || val('settings.backup_before_wipe', true)) await makeBackup(id, 'BEFORE WIPE');
  if (was) await stop(id);
  let n = 0;
  try { for (const f of fs.readdirSync(idDir(s))) if (/\.(map|sav)(\.\d+)?$|\.sav\.\d+$/i.test(f) || (bp && /^player\.blueprints\.\d+\.db/i.test(f))) { fs.rmSync(path.join(idDir(s), f), { force: true }); n++; } } catch {}
  if (o.newSeed ?? val('opt.wipes.NEW SEED EACH WIPE', false)) s.cfg.seed = String(Math.floor(Math.random() * 2147483647));
  s.wipeLog = [{ when: Date.now(), type: bp ? 'FULL' : 'MAP', seed: s.cfg.seed, size: s.cfg.worldsize }].concat(s.wipeLog || []).slice(0, 50);
  save(); sysLine(s, `Wiped: ${n} files removed${bp ? ' (blueprints too)' : ''}. Seed ${s.cfg.seed}.`); notify(s.name + ' wiped', 'Seed ' + s.cfg.seed); hook('wiped', s);
  if (was) await start(id);
  push();
}
const DAYS = ['SUN', 'MON', 'TUE', 'WED', 'THU', 'FRI', 'SAT'];
function nextWipe(s) {
  const w = s.wipe || {}; if (!w.repeat || w.repeat === 'OFF') return null;
  const [h, m] = (w.time || '19:00').split(':').map(Number), now = new Date();
  for (let i = 0; i < 70; i++) {
    const d = new Date(now.getFullYear(), now.getMonth(), now.getDate() + i, h, m);
    if (d <= now || DAYS[d.getDay()] !== w.day) continue;
    if (w.repeat.startsWith('MONTHLY') && d.getDate() > 7) continue;
    if (w.repeat === 'EVERY 2 WEEKS' && w.last && d - w.last < 13 * 86400000) continue;
    return d.getTime();
  }
  return null;
}
function setWipe(id, w) { const s = byId(id); s.wipe = Object.assign(s.wipe || {}, w); save(); push(); return nextWipe(s); }

// ---------------------------------------------------------------- schedule: daily restarts, wipes, auto backups
const done = {};
async function tick() {
  const now = new Date(), hm = now.toTimeString().slice(0, 5), day = now.toDateString();
  const rTime = ['06:00', '04:00', '12:00', '18:00'][S['settings.restart_time'] || 0], warn = slide('settings.restart_warning', 1, 15, 5);
  for (const s of servers) {
    const r = rt[s.id];
    // daily restart (with a chat warning first)
    if (val('settings.daily_restart', true) && s.autoRestart !== false && r.status === 'RUNNING') {
      const [h, m] = rTime.split(':').map(Number), at = new Date(now.getFullYear(), now.getMonth(), now.getDate(), h, m), mins = Math.round((at - now) / 60000);
      if (mins === warn && done['w' + s.id] !== day) { done['w' + s.id] = day; rcon(s.id, `say "Server restarting in ${warn} minute${warn > 1 ? 's' : ''}"`).catch(() => {}); }
      if (hm === rTime && done['r' + s.id] !== day) { done['r' + s.id] = day; stop(s.id, true); }
    }
    // scheduled wipe
    const nw = nextWipe(s);
    if (s.wipe && s.wipe.repeat !== 'OFF' && hm === s.wipe.time && DAYS[now.getDay()] === s.wipe.day && done['x' + s.id] !== day) {
      const ok = !s.wipe.repeat.startsWith('MONTHLY') || now.getDate() <= 7;
      const ok2 = s.wipe.repeat !== 'EVERY 2 WEEKS' || !s.wipe.last || Date.now() - s.wipe.last > 13 * 86400000;
      if (ok && ok2) { done['x' + s.id] = day; s.wipe.last = Date.now(); save(); wipe(s.id, { type: s.wipe.type, warn: false }).catch(() => {}); }
    }
    // automatic backups
    if (val('settings.auto_backup', true) && r.status === 'RUNNING') {
      const every = [24, 12, 6][S['settings.backup_every'] || 0] * 3600000, last = (backups(s.id).find(b => b.type === 'AUTOMATIC') || {}).when || 0;
      if (Date.now() - last > every && !r.backingUp) { r.backingUp = true; makeBackup(s.id, 'AUTOMATIC').catch(() => {}).finally(() => r.backingUp = false); }
    }
  }
}
async function hook(ev, s) {
  const url = (S['settings.discord_webhook'] || '').trim(); if (!/^https:\/\/(discord|discordapp)\.com\/api\/webhooks\//.test(url)) return;
  const txt = { started: `🟢 **${s.name}** is online`, stopped: `🔴 **${s.name}** stopped`, wiped: `🧹 **${s.name}** has wiped (seed ${s.cfg.seed})` }[ev];
  try { await fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ content: txt }) }); } catch {}
}
function init(dir, emitFn, notifyFn) {
  load(dir); emit = emitFn; notify = (t, b) => val('settings.desktop_notifications', true) && notifyFn(t, b);
  setInterval(poll, 5000); setInterval(() => tick().catch(() => {}), 30000);
  if (val('settings.start_servers_on_launch', true)) servers.filter(s => s.wasRunning).forEach(s => start(s.id).catch(() => {}));
}
function rememberRunning() { servers.forEach(s => s.wasRunning = rt[s.id].status !== 'STOPPED'); save(); }

async function ips() {
  let lan = '';
  for (const list of Object.values(os.networkInterfaces())) for (const a of list || []) if (a.family === 'IPv4' && !a.internal && !lan && /^(192\.168|10\.|172\.(1[6-9]|2\d|3[01]))/.test(a.address)) lan = a.address;
  let pub = ''; try { const c = new AbortController(); setTimeout(() => c.abort(), 4000); pub = (await (await fetch('https://api.ipify.org', { signal: c.signal })).text()).trim(); if (!/^[\d.]+$/.test(pub)) pub = ''; } catch {}
  return { lan, pub };
}
module.exports = { ips, _newServer: newServer, init, state, S, setSettings, checks, install, addServer, removeServer, start, stop, stopAll, command, players, playerAction,
  plugins, pluginAction, addPlugins, getConfig, setConfig, backups, makeBackup, restoreBackup, deleteBackup, wipe, setWipe,
  lines: id => rt[id] ? rt[id].lines : [], getWipes: id => byId(id).wipeLog || [], setAuto: id => { const s = byId(id); s.autoRestart = s.autoRestart === false; save(); push(); return s.autoRestart; }, dirOf: id => byId(id).dir, cfgDir: id => cfgDir(byId(id)), backupsDirOf: id => backupsDir(byId(id)), rememberRunning, firewall: id => firewall(byId(id)) };
