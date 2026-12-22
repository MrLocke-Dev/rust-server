// ---------- Rust Server: the real app (talks to the backend through window.api) ----------
const API = window.api, call = (n, ...a) => API.call(n, ...a).catch(e => { const m = String(e.message || e).replace(/^Error invoking remote method 'rs': (Error: )?/, ''); toast(m); throw e; });
let ST = { installed: false, servers: [] }, LINES = {}, PROG = {};
const now = () => new Date().toTimeString().slice(0, 8);
const gb = b => b >= 1073741824 ? (b / 1073741824).toFixed(2) + ' GB' : b >= 1048576 ? (b / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(b / 1024)) + ' KB';
const ddmon = t => { const d = new Date(t); return String(d.getDate()).padStart(2, '0') + ' ' + d.toLocaleString('en-GB', { month: 'short' }).toUpperCase(); };
const ago = t => { const s = (Date.now() - t) / 1000; return s < 3600 ? Math.max(1, Math.floor(s / 60)) + 'm' : s < 86400 ? Math.floor(s / 3600) + 'h' : Math.floor(s / 86400) + 'd'; };
const cur0 = () => cur.split('.')[0];
function syncSV() {
  SV.length = 0; ST.servers.forEach(s => SV.push(s));
  if (sel >= SV.length) sel = Math.max(0, SV.length - 1);
}
const SRV = () => SV[sel];
let saveT; const saveS = () => { clearTimeout(saveT); saveT = setTimeout(() => call('setSettings', Object.assign({}, S)), 400); };
document.addEventListener('click', () => setTimeout(saveS, 0));
document.addEventListener('input', () => setTimeout(saveS, 0));

// ---------- events from the backend ----------
let rT;
API.on(m => {
  if (m.type === 'state') {
    const before = JSON.stringify(ST.servers.map(s => [s.id, s.status, s.name, s.pl, s.fw]));
    ST = m.state; syncSV();
    const after = JSON.stringify(ST.servers.map(s => [s.id, s.status, s.name, s.pl, s.fw]));
    if (document.querySelector('.mdl')) return;
    if (before !== after && !cur.startsWith('setup') && !cur.startsWith('settings')) { clearTimeout(rT); rT = setTimeout(render, 60); }
    else if (cur === 'home') { clearTimeout(rT); rT = setTimeout(render, 60); }
  }
  else if (m.type === 'log') { if (LINES[m.id]) { LINES[m.id].push(...m.lines); if (LINES[m.id].length > 1500) LINES[m.id].splice(0, LINES[m.id].length - 1500); }   // only once the full history is loaded
    if (cur === 'console' && SRV() && SRV().id === m.id && window._conAdd) window._conAdd(m.lines); }
  else if (m.type === 'pluginError') { const sv = (D.servers || []).find(x => x.id === m.id); toast((sv ? sv.name + ': ' : '') + m.plugin + ' has an error. See CONSOLE > ERRORS.'); if (cur === 'plugins' && SRV() && SRV().id === m.id) { clearTimeout(rT); rT = setTimeout(render, 300); } }
  else if (m.type === 'install') { if (window._instLine) window._instLine(m.text, m.pct); }
  else if (m.type === 'progress') { PROG[m.id] = m; if (window._prog) window._prog(m); }
  else if (m.type === 'close') closeAsk();
  else if (m.type === 'update') { window._upd = m.update; if (!document.querySelector('.mdl') && !cur.startsWith('setup') && S['settings.auto_update_app'] === false) updateAsk(m.update); }
  else if (m.type === 'updateReady') { window._upd = m.update; if (!document.querySelector('.mdl') && !cur.startsWith('setup')) updateAsk(m.update, true); }
  else if (m.type === 'updateProgress' && window._prog && window._updDl) window._prog({ text: 'Downloading update...', pct: m.pct });
});
function closeAsk() {
  if (cur.startsWith('setup')) return call('quit', false);
  modal('Close Rust Server?', `${SV.filter(s => s.status !== 'STOPPED').length} server(s) running.`, [
    { label: 'Minimise to tray', kind: 'good', fn: () => call('hide') },
    { label: 'Stop servers and close', kind: 'danger', fn: () => confirmDo('Save and stop every server, then close the app?', () => { toast('Stopping servers...'); call('quit', true); }) }],
    { kicker: 'CLOSE', sections: [['TIP', S['settings.minimise_to_tray'] === false ? '' : 'Servers keep running while the app is in the system tray (bottom right of the taskbar).']] });
}

function updateAsk(u, ready) {
  const running = SV.filter(s => s.status !== 'STOPPED').length;
  modal('Update to v' + u.version, (u.notes ? u.notes.replace(/[#*`]/g, '').trim() + '\n\n' : '') + (running ? `${running} server(s) are running. They are saved, stopped, and started again after the update.` : 'Rust Server closes, updates and opens again by itself.'),
    [{ label: ready ? 'Update now' : 'Download & update', kind: 'good', fn: () => { window._updDl = 1; progressModal('Updating Rust Server'); window._prog({ text: ready ? 'Installing...' : 'Downloading update...', pct: ready ? 100 : 0 }); call('installUpdate').catch(() => closeModal()); } },
     { label: 'Later', kind: 'quiet', fn: () => toast('You can update any time from SETTINGS > UPDATES') }], { kicker: 'APP UPDATE', cancel: 'Close' });
}

// ---------- server tabs (sub bar) ----------
function subInit(n) {
  const k = v => (40 + (v - 64) * 1840 / 1792) / 1920 * 100;
  const tpl = n['@SM.Sub.MAIN 2X'], add = n['@SM.Sub.+ ADD SERVER'];
  ['MAIN 2X', 'VANILLA', 'CREATIVE'].forEach(l => n['@SM.Sub.' + l] && n['@SM.Sub.' + l].remove());
  SV.slice(0, 6).forEach((s, i) => {
    const r = tpl.cloneNode(true); add.parentNode.insertBefore(r, add); r.style.left = k(64 + i * 188) + '%';
    const t = dtx(r)[0], c = [...r.children].find(x => !x.classList.contains('tx')), ct = c && dtx(c)[0];
    t.textContent = s.name; if (ct) ct.textContent = s.status === 'RUNNING' ? s.pl : s.status === 'STOPPED' ? 'OFF' : '...';
    const on = i === sel;
    r.style.background = rgba(on ? COL.GREEN : COL.SUBBG); t.style.color = rgba(on ? COL.BRIGHT : COL.TEXT);
    if (c) { c.style.background = on ? 'rgba(0,0,0,.25)' : 'transparent'; ct.style.color = rgba(on ? COL.GREENTX : COL.MUTED); }
    r.onclick = () => { sel = i; render(); }; r.classList.add('btn');
  });
  add.style.left = k(64 + Math.min(SV.length, 6) * 188) + '%'; add.onclick = addServer; add.classList.add('btn');
  if (SV.length >= 6) add.style.display = 'none';
}
function addServer() {
  modal('Add a server', 'Downloads the Rust dedicated server with SteamCMD into its own folder (about 9 GB), then sets it up.', [{ label: 'Install', kind: 'good', fn: () => {} }], { kicker: 'NEW SERVER', input: '', placeholder: 'Server name, e.g. EU WEEKLY', cycles: [{ label: 'MAP', values: ['PROCEDURAL 3500', 'PROCEDURAL 4000', 'PROCEDURAL 4500', 'CRAGGY ISLAND', 'BARREN', 'HAPIS ISLAND'] },
    { label: 'MAX PLAYERS', values: ['50', '100', '150', '200', '10'] }, { label: 'FRAMEWORK', values: ['OXIDE (UMOD)', 'CARBON', 'VANILLA'] }, { label: 'BᴏᴛᴛʟᴇOꜰLᴇᴀɴ PLUGINS', values: ['YES', 'NO'] }] });
  // the modal hands the typed name to the button; the cycles are read from the pop-up itself
  const box = document.querySelector('.mdlbox'), inp = box.querySelector('input'), btn = [...box.querySelectorAll('[data-act]')].pop();
  const vals = () => Object.fromEntries([...box.querySelectorAll('div[style*="height:60px"]')].map(r => [r.firstChild.textContent, r.querySelector('div span:not(.cyc)').textContent]));
  if (btn) btn.onclick = () => { window._nm = inp.value; const v = vals(); closeModal(); btn._fn(v); };
  btn._fn = v => modalFn(v);
  const modalFn = v => {
    const nm = (window._nm || '').trim() || 'SERVER ' + (SV.length + 1), m = v.MAP.split(' ');
    const o = { name: nm, map: v.MAP.startsWith('PROCEDURAL') ? 'Procedural Map' : v.MAP === 'CRAGGY ISLAND' ? 'Craggy Island' : v.MAP === 'BARREN' ? 'Barren' : 'Hapis Island',
      size: v.MAP.startsWith('PROCEDURAL') ? m[1] : '0', max: v['MAX PLAYERS'], framework: v.FRAMEWORK.split(' ')[0], plugins: v['BᴏᴛᴛʟᴇOꜰLᴇᴀɴ PLUGINS'] === 'YES' };
    progressModal('Installing ' + nm.toUpperCase());
    call('addServer', o).then(id => { closeModal(); toast(nm.toUpperCase() + ' installed. Press START to run it.'); const i = ST.servers.findIndex(s => s.id === id); if (i >= 0) sel = i; render(); }).catch(() => closeModal());
  };
}
function progressModal(title) {
  modal(title, 'Starting...', [], { kicker: 'PLEASE WAIT', info: [['PROGRESS', '0%']], cancel: 'Hide' });
  const box = document.querySelector('.mdlbox'), sub = box.querySelector('div[style*="margin-top:10px"]'), val = box.querySelector('div[style*="font:700 19px"]');
  const bar = document.createElement('div'); bar.style.cssText = `height:8px;background:${rgba(COL.CHK)};margin-top:22px;position:relative`;
  const fill = document.createElement('div'); fill.style.cssText = `position:absolute;left:0;top:0;bottom:0;width:0;background:${accTone(1, .95)};transition:width .3s`; bar.appendChild(fill);
  sub.parentNode.appendChild(bar);
  window._prog = m => { if (!document.body.contains(box)) return; if (m.text) sub.textContent = m.text; if (m.pct >= 0) { fill.style.width = m.pct + '%'; if (val) val.textContent = m.pct + '%'; } };
}


function joinInfo(s, ips) {
  const p = s.port, lan = (ips && ips.lan) || '', pub = (ips && ips.pub) || '';
  const cmds = [['THIS PC', 'client.connect localhost:' + p], ['SAME WI-FI / HOUSE', lan ? 'client.connect ' + lan + ':' + p : 'Your PC has no network address right now'],
    ['FRIENDS ONLINE', pub ? 'client.connect ' + pub + ':' + p : 'client.connect YOUR-PUBLIC-IP:' + p]];
  modal('Join ' + s.name, `Open Rust, press F1 to open the console, type the line below and press Enter. ${s.status === 'RUNNING' || s.run ? '' : s.name + ' is not running yet, so start it first.'}`, cmds.filter(c => !/no network|YOUR-PUBLIC/.test(c[1])).map(c => ({ label: 'Copy ' + c[0].toLowerCase(), fn: () => { navigator.clipboard.writeText(c[1]); toast('Copied: ' + c[1]); } })),
    { kicker: 'HOW TO JOIN', grid: true, sections: cmds.map(c => [c[0], c[1]]).concat([['FOR FRIENDS', `Forward UDP port ${p} on your router to this PC. It also shows in Rust's Community server list as "${s.hostname || s.name}".`]]) });
}

// ---------- start / stop ----------
function power(i) {
  const s = SV[i]; if (!s) return;
  if (s.status === 'RUNNING') confirmDo(`Stop ${s.name}? ${s.pl} player${s.pl === 1 ? '' : 's'} will be disconnected. The server is saved first.`, () => { toast('Stopping ' + s.name + '...'); call('stop', s.id); });
  else if (s.status === 'STOPPED') { toast(S['settings.update_on_start'] === false ? 'Starting ' + s.name + '...' : 'Updating ' + s.name + ', then starting...'); call('start', s.id); }
  else toast(s.name + ' is busy (' + s.status.toLowerCase() + ')');
}

// ---------- HOME ----------
function homeInit(n) {
  const s = SRV();
  if (!s) { // no servers yet
    n['@SM.HeroName'].textContent = 'NO SERVERS'; n['@SM.HeroDesc'].textContent = 'Add your first server to get started.\nSteamCMD downloads the Rust dedicated server for you.';
    const pw = allBtns(n).find(b => b._cmd === 'rs.power'); dtx(pw)[0].textContent = 'ADD SERVER'; pw.style.background = rgba(COL.GREEN); pw.onclick = addServer;
    Object.keys(n).filter(k => k.startsWith('@SM.QAr.')).forEach(k => n[k].style.display = 'none'); n['@SM.HeroBadge'].style.display = 'none';
    Object.values(n).forEach(d => { if (d.classList && d.classList.contains('tx') && d.textContent === 'QUICK ACTIONS') d.style.display = 'none'; }); }
  const busy = s && !['RUNNING', 'STOPPED'].includes(s.status);
  allBtns(n).forEach(b => {
    const c = b._cmd || '', row = b.parentElement, pills = [...row.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'));
    if (!s && !c.startsWith('rs.card')) return;
    if (c === 'rs.qa server_running' || c === 'rs.qa auto_restart') {
      const on = c.endsWith('running') ? s.status !== 'STOPPED' : s.autoRestart, im = b.querySelector('img');
      b.style.background = rgba(on ? COL.GREEN : '0.80 0.25 0.16 0.95'); if (im) im.src = on ? TICK_SRC : XMARK_SRC;
      const lab = c.endsWith('running') ? (busy ? s.status : on ? 'ON' : 'OFF') : on ? 'ON' : 'OFF';
      const x = c.endsWith('running') ? setPill(pills[0], s.name, 16, 487) : setPill(pills[0], 'DAILY ' + ['06:00', '04:00', '12:00', '18:00'][S['settings.restart_time'] || 0], 16, 487);
      setPill(pills[1], lab, x, 487);
      pills[1].style.background = rgba(on ? COL.GREEN : COL.PILL); dtx(pills[1])[0].style.color = rgba(on ? COL.GREENTX : COL.PILLTX);
      b.onclick = () => busy ? toast(s.name + ' is ' + s.status.toLowerCase() + '. Please wait.') : power(sel);
      if (c.endsWith('running') && busy) { b.style.background = rgba('0.25 0.29 0.34 1'); if (im) im.style.opacity = .35; }
      if (c.endsWith('restart')) b.onclick = () => { toast('Auto restart ' + (s.autoRestart ? 'off' : 'on') + ' for ' + s.name); call('setAuto', s.id); };
    }
    else if (c === 'rs.qgo join_this_server') { setPill(pills[1], 'client.connect localhost:' + s.port, 16 + 14 + 14 + 6, 487); b.onclick = () => call('ips').then(ips => joinInfo(s, ips)).catch(() => joinInfo(s, {})); }
    else if (c === 'rs.qgo update_server') { setPill(pills[1], S['settings.update_on_start'] === false ? 'MANUAL' : 'ON START', 16 + 14 + 8 * 7 + 6, 487);
      b.onclick = () => { if (s.status !== 'STOPPED') return toast('Stop ' + s.name + ' first, or just restart it: it updates on start'); toast('Updating ' + s.name + '...'); call('start', s.id).then(() => call('stop', s.id)); }; }
    else if (c === 'rs.qgo plugins') { const x = setPill(pills[0], s.fw, 16, 487); setPill(pills[1], s.fw === 'VANILLA' ? 'NO PLUGINS' : s.plugins + ' PLUGINS', x, 487); b.onclick = () => go('plugins'); }
    else if (c === 'rs.qgo open_server_folder') { setPill(pills[0], s.dir.length > 34 ? '...' + s.dir.slice(-31).toUpperCase() : s.dir.toUpperCase(), 16, 487); b.onclick = () => call('openDir', s.id); }
    else if (c === 'rs.qgo wipe_server') { setPill(pills[0], s.nextWipe ? 'NEXT: ' + new Date(s.nextWipe).toLocaleString('en-GB', { weekday: 'short', hour: '2-digit', minute: '2-digit' }).toUpperCase() : 'NOT SCHEDULED', 16, 487); b.onclick = () => go('wipes'); }
    else if (c.startsWith('rs.card ')) {
      const i = +c.slice(8), card = b.parentElement, sv = SV[i];
      if (i > SV.length) { card.style.display = 'none'; return; }
      const t = dtx(card)[0];
      if (!sv) { t.textContent = 'Add a new server'; let x = setPill(pills[0], 'STEAMCMD', 16, 414); setPill(pills[1], 'ABOUT 9 GB', x, 414); dtx(b)[0].textContent = '+'; b.onclick = addServer; card.style.opacity = .85; return; }
      t.textContent = sv.name + '  ·  ' + sv.map + (sv.size ? ' ' + sv.size : '');
      let x = setPill(pills[0], sv.status, 16, 414); setPill(pills[1], sv.status === 'RUNNING' ? `${sv.pl} / ${sv.max} PLAYERS` : sv.fw, x, 414);
      if (i === sel) { card.dataset.acc = '1'; card.style.boxShadow = 'inset 3px 0 0 rgba(255,255,255,.75)'; }
      b.onclick = () => { sel = i; render(); };
    }
  });
  { const shown = Math.min(SV.length + 1, 4), dy = (4 - shown) * 62 / 1080 * 100;
    [n['@SM.MyServers']].concat([0, 1, 2, 3].map(i => n['@SM.Card.' + i])).forEach(e => { if (e) e.style.bottom = (parseFloat(e.style.bottom) - dy) + '%'; }); }
  if (!s) return;
  n['@SM.HeroName'].textContent = s.name;
  const badge = n['@SM.HeroBadge'], bt = dtx(badge)[0], on = s.status === 'RUNNING';
  badge.style.background = rgba(on ? COL.GREEN : busy ? COL.WARN : COL.DRED); bt.textContent = on ? 'ONLINE' : busy ? s.status : 'OFFLINE'; bt.style.color = rgba(on ? COL.GREENTX : busy ? COL.WARNTX : COL.REDTX);
  if (busy) { badge.style.width = ((14 + s.status.length * 8) / 1920 * 100) + '%'; badge.style.left = ((1860 - 14 - s.status.length * 8 - 40) / 1920 * 100) + '%'; }
  const p = PROG[s.id];
  n['@SM.HeroDesc'].textContent = `${s.map}${s.size ? ' ' + s.size : ''}  ·  seed ${s.seed || '-'}  ·  port ${s.port}  ·  ${s.fw === 'VANILLA' ? 'Vanilla' : s.fw === 'OXIDE' ? 'Oxide' : 'Carbon'}\n` +
    (on ? `${s.pl} players online, running at ${s.fps} FPS, up ${s.up}.` : s.status === 'UPDATING' ? (p && p.text ? p.text : 'Updating with SteamCMD...') : s.status === 'STARTING' ? 'Starting up. This takes a few minutes the first time.' : s.status === 'STOPPING' ? 'Saving and stopping...' : 'Stopped. Press START to bring it back up.');
  const date = Object.values(n).find(d => d.classList && d.classList.contains('tx') && /^\d{1,2} [A-Z]+ \d{4}$/.test(d.textContent));
  if (date) date.textContent += '  ' + new Date().toTimeString().slice(0, 5);
  const pw = allBtns(n).find(b => b._cmd === 'rs.power');
  if (pw) { const run = s.status === 'RUNNING', wait = busy;   // STOP only shows once the server has fully loaded
    dtx(pw)[0].textContent = wait ? s.status + '...' : run ? 'STOP' : 'START';
    pw.style.background = rgba(wait ? '0.25 0.29 0.34 1' : run ? '0.80 0.25 0.16 0.95' : COL.GREEN); if (!run) pw.dataset.acc = '';
    pw.style.cursor = wait ? 'default' : ''; pw.onclick = () => wait ? toast(s.name + ' is ' + s.status.toLowerCase() + '. Please wait.') : power(sel); }
  window._prog = m => { if (cur === 'home' && SRV() && m.id === SRV().id && SRV().status === 'UPDATING' && m.text) n['@SM.HeroDesc'].textContent = n['@SM.HeroDesc'].textContent.split('\n')[0] + '\n' + m.text; };
}

// ---------- list pages: rows come from the backend, drawn with the page's first row as a template ----------
const FMAP = {
  players: { ONLINE: r => r.status === 'ONLINE', ADMINS: r => r.admin, BANNED: r => r.status === 'BANNED' },
  plugins: { ENABLED: r => r.status === 'ENABLED', DISABLED: r => r.status === 'DISABLED', ERRORS: r => r.status === 'ERROR' },
  config: { SERVER: r => /hostname|description|maxplayers|headerimage|url|^name$|framework/.test(r.key), NETWORK: r => /port/.test(r.key), WORLD: r => /level|worldsize|seed/.test(r.key),
    PERFORMANCE: r => /saveinterval|tickrate/.test(r.key), GAMEPLAY: r => /pve|decay/.test(r.key) },
  wipes: { SCHEDULED: r => r.status === 'SCHEDULED', DONE: r => r.status === 'DONE', 'MAP WIPES': r => r.type === 'MAP', 'FULL WIPES': r => r.type === 'FULL' },
  backups: { AUTOMATIC: r => r.tags[0] === 'AUTOMATIC', MANUAL: r => r.tags[0] === 'MANUAL', 'BEFORE WIPE': r => r.tags[0] === 'BEFORE WIPE' },
  console: { CHAT: r => r.status === 'CHAT', WARNINGS: r => r.status === 'WARNING', ERRORS: r => r.status === 'ERROR', PLUGINS: r => r.status === 'PLUGIN' },
};
const OPT_DEF = { console: ['AUTO SCROLL', 'SHOW TIMES', 'SHOW RCON COMMANDS'], players: ['SHOW STEAM IDS', 'SHOW BANNED'], plugins: ['SHOW AUTHOR'], wipes: ['BACKUP BEFORE WIPE', 'WARN PLAYERS IN CHAT'], backups: ['INCLUDE PLUGINS'], config: [] };
const optOn = (page, l) => S['opt.' + page + '.' + l] === undefined ? OPT_DEF[page].includes(l) : S['opt.' + page + '.' + l];
const STC = { ONLINE: [COL.GREEN, COL.GREENTX], ENABLED: [COL.GREEN, COL.GREENTX], CHANGED: [COL.GREEN, COL.GREENTX], DONE: [COL.GREEN, COL.GREENTX], READY: [COL.GREEN, COL.GREENTX],
  SCHEDULED: [COL.WARN, COL.WARNTX], WARNING: [COL.WARN, COL.WARNTX], BANNED: [COL.DRED, COL.REDTX], ERROR: [COL.DRED, COL.REDTX], RCON: [COL.GREEN, COL.GREENTX], CHAT: ['0.25 0.29 0.34 1', COL.TEXT] };
async function pageData(page, s) {
  if (page === 'console') { if (!LINES[s.id]) LINES[s.id] = (await call('lines', s.id)).slice(); return LINES[s.id].map(l => ({ name: l[1], status: l[2], time: l[0] })); }
  if (page === 'players') return (await call('players', s.id)).map(p => ({ name: p.name, p, admin: p.admin, status: p.status, tags: [p.admin ? 'ADMIN' : 'PLAYER'].concat(p.status === 'BANNED' && p.reason ? [p.reason.toUpperCase().slice(0, 24)] : []), sub: p.id,
    c3: p.ping !== undefined ? p.ping + ' ms' : '-', c4: p.secs !== undefined ? Math.floor(p.secs / 3600) + 'h ' + String(Math.floor(p.secs % 3600 / 60)).padStart(2, '0') + 'm' : '-' }));
  if (page === 'plugins') return (await call('plugins', s.id)).map(p => ({ name: p.name, f: p, status: p.status, tags: [p.version || '?', p.author || '?'], c3: ddmon(p.modified), c4: gb(p.size) }));
  if (page === 'config') { const c = await call('getConfig', s.id); window._cfg = c;
    const rows = [{ key: 'name', name: 'app.servername', v: c.name, d: '-' }, { key: 'framework', name: 'app.framework', v: c.framework, d: 'OXIDE' }]
      .concat(c.order.map(k => ({ key: k, name: (k.includes('.') ? k : 'server.' + k), v: c.cfg[k], d: c.defaults[k] })));
    return rows.map(r => ({ key: r.key, name: r.name, full: r.v, def: r.d, status: r.key === 'seed' || r.key === 'name' ? 'DEFAULT' : String(r.v) === String(r.d) ? 'DEFAULT' : 'CHANGED',
      c3: !r.v && r.v !== 0 ? '-' : String(r.v).length < 17 ? String(r.v) : String(r.v).slice(0, 15) + '…', c4: !r.d ? '-' : String(r.d).length < 10 ? String(r.d) : String(r.d).slice(0, 8) + '…', tags: [] })); }
  if (page === 'wipes') { const out = [];
    if (s.nextWipe) out.push({ name: (s.wipe.repeat === 'WEEKLY' ? 'Weekly' : s.wipe.repeat === 'EVERY 2 WEEKS' ? 'Fortnightly' : 'Monthly') + (s.wipe.type === 'MAP ONLY' ? ' map wipe' : ' full wipe'), sched: true,
      type: s.wipe.type === 'MAP ONLY' ? 'MAP' : 'FULL', tags: s.wipe.type === 'MAP ONLY' ? ['MAP'] : ['MAP', 'BLUEPRINTS'], status: 'SCHEDULED', c3: new Date(s.nextWipe).toLocaleString('en-GB', { weekday: 'short', day: '2-digit', hour: '2-digit', minute: '2-digit' }).toUpperCase(), c4: String(s.size || '-') });
    (await call('getWipes', s.id)).forEach(w => out.push({ name: w.type === 'FULL' ? 'Full wipe' : 'Map wipe', type: w.type, tags: w.type === 'FULL' ? ['MAP', 'BLUEPRINTS'] : ['MAP', 'SEED ' + w.seed], status: 'DONE', c3: ddmon(w.when) + ' ' + new Date(w.when).toTimeString().slice(0, 5), c4: String(w.size || '-'), w }));
    return out; }
  if (page === 'backups') return (await call('backups', s.id)).map(b => ({ name: new Date(b.when).toLocaleString('en-GB', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }), b, status: 'READY',
    tags: [b.type, b.plugins ? 'SAVES + PLUGINS' : 'SAVES'], c3: gb(b.size), c4: ago(b.when) }));
  return [];
}
async function listInit(n) {
  const page = cur, s = SRV(), m = META[page], F = D.filters[page] || (D.filters[page] = new Set());
  const inner = n['SM.List'], tpl = n['@SM.LRow.0'], step = page === 'console' ? 46 : m.rh, rh = step - 2;
  const tplKids = [...tpl.children], stIdx = page === 'console' ? -1 : tplKids.indexOf(n['@SM.LStat.0']);
  Object.keys(n).filter(k => k.startsWith('@SM.LRow.')).forEach(k => n[k].remove());
  // side panel
  Object.keys(n).filter(k => k.startsWith('@SM.Filt.')).forEach(k => {
    const lbl = k.slice(9), box = n['@SM.FiltBox.' + lbl]; setCheck(box, F.has(lbl)); const cnt = dtx(n[k])[1]; if (cnt) cnt.textContent = '';
    n[k].onclick = () => { F.has(lbl) ? F.delete(lbl) : F.add(lbl); setCheck(box, F.has(lbl)); layout(); };
  });
  Object.keys(n).filter(k => k.startsWith('@SM.Opt.')).forEach(k => {
    const lbl = k.slice(8), box = n[k]; setCheck(box, optOn(page, lbl));
    const flip = () => { S['opt.' + page + '.' + lbl] = !optOn(page, lbl); setCheck(box, optOn(page, lbl)); layout(); saveS(); };
    box.onclick = flip; box.classList.add('btn');
    const lab = Object.values(n).find(d => d.classList && d.classList.contains('tx') && d.textContent === lbl && d.parentElement === box.parentElement);
    if (lab) { lab.style.pointerEvents = 'auto'; lab.style.cursor = 'pointer'; lab.onclick = flip; }
  });
  const si = n['@SM.LSearch'] && n['@SM.LSearch'].querySelector('input');
  if (si) { si.value = D.q[page] || ''; si.oninput = () => { D.q[page] = si.value; layout(); };
    const x = dtx(n['@SM.LSearch'])[0]; if (x) { x.style.pointerEvents = 'auto'; x.style.cursor = 'pointer'; x.onclick = () => { si.value = ''; D.q[page] = ''; layout(); }; } }
  const sv = n['@SM.List'], th = n['@SM.Thumb'];
  const msg = document.createElement('div'); sv.appendChild(msg);
  msg.style.cssText = `position:absolute;left:0;right:0;top:40px;text-align:center;font:400 20px 'Roboto Condensed';color:${rgba(COL.MUTED)};pointer-events:none;white-space:pre-line`;
  let rows = [];
  const fill = r => {
    if (page === 'console') { r.el = conRow(r, tpl); inner.appendChild(r.el); return; }
    const el = tpl.cloneNode(true); inner.appendChild(el); r.el = el; el.dataset.row = '1';
    const kids = [...el.children], tx = dtx(el);
    tx[0].textContent = r.name;
    tx[tx.length - 2].textContent = r.c3; tx[tx.length - 1].textContent = r.c4;
    const st = kids[stIdx], c = STC[r.status] || [COL.PILL, COL.PILLTX]; dtx(st)[0].textContent = r.status; st.style.background = rgba(c[0]); dtx(st)[0].style.color = rgba(c[1]);
    st.style.width = (Math.max(76, 14 + r.status.length * 7) / 1416 * 100) + '%';
    const panels = kids.filter((x, i) => i !== stIdx && !x.classList.contains('tx') && !x.classList.contains('btn'));
    const dot = page === 'players' ? panels.shift() : null;
    if (dot) dot.style.background = rgba(r.status === 'ONLINE' ? '0.45 0.75 0.25 1' : '0.80 0.25 0.16 0.95');
    let x = dot ? 84 : 40; panels.forEach((p, i) => { if (r.tags && r.tags[i]) { p.style.display = ''; x = setPill(p, r.tags[i], x, 1416); } else p.style.display = 'none'; });
    if (page === 'players' && tx.length > 3) { tx[1].textContent = r.sub; tx[1].style.left = ((x + 4) / 1416 * 100) + '%'; }
    const g = kids.find(k => k.classList.contains('btn')); if (g) g.onclick = () => gearOf(page, r);
  };
  function layout() {
    const q = (D.q[page] || '').trim().toUpperCase();
    const vis = rows.filter(r => {
      if (page === 'players' && !optOn(page, 'SHOW BANNED') && r.status === 'BANNED' && !F.has('BANNED')) return false;
      if (page === 'console' && !optOn(page, 'SHOW RCON COMMANDS') && r.status === 'RCON') return false;
      if (page === 'config' && optOn(page, 'CHANGED ONLY') && r.status !== 'CHANGED') return false;
      if (q && !(r.name + ' ' + (r.sub || '')).toUpperCase().includes(q)) return false;
      if (F.size && !(page === 'console' && F.has('ALL OUTPUT')) && ![...F].some(f => FMAP[page][f] && FMAP[page][f](r))) return false;
      return true;
    });
    if (page === 'console') rows.forEach(r => { const t = r.el.firstChild; if (t) t.style.visibility = optOn(page, 'SHOW TIMES') ? '' : 'hidden'; });
    if (page === 'players') rows.forEach(r => { const t = dtx(r.el)[1]; if (t) t.style.visibility = optOn(page, 'SHOW STEAM IDS') ? '' : 'hidden'; });
    if (page === 'plugins') rows.forEach(r => { const p = [...r.el.children].filter((x, i) => !x.classList.contains('tx') && !x.classList.contains('btn'))[1]; if (p) p.style.visibility = optOn(page, 'SHOW AUTHOR') ? '' : 'hidden'; });
    const wasEnd = sv.scrollHeight - sv.scrollTop - sv.clientHeight < 90;   // console: only follow new lines if you were already at the bottom
    let H;
    if (page === 'console') {   // console lines flow and wrap, so long errors never overlap and text can be selected across lines
      rows.forEach(r => r.el.style.display = 'none'); vis.forEach(r => r.el.style.display = 'flex');
      inner.style.height = 'auto'; H = Math.max(inner.offsetHeight, 1);
    } else {
      H = Math.max(vis.length * step, 1);
      inner.style.height = H + 'px';
      rows.forEach(r => r.el.style.display = 'none');
      vis.forEach((r, k) => Object.assign(r.el.style, { display: '', bottom: ((H - k * step - rh) / H * 100) + '%', height: (rh / H * 100) + '%' }));
    }
    const visH = sv.clientHeight || 760, thH = Math.min(870, Math.round(visH / H * 870));
    Object.assign(th.style, { height: (thH / 1080 * 100) + '%', bottom: ((1080 - 170 - thH) / 1080 * 100) + '%' });
    sv.onscroll = () => { const f = sv.scrollTop / (sv.scrollHeight - sv.clientHeight || 1); th.style.bottom = (1080 - (170 + f * (870 - thH) + thH)) / 1080 * 100 + '%'; };
    requestAnimationFrame(() => sv.onscroll && sv.onscroll());   // keep the scroll bar where the list really is (scrolling by code doesn't always fire a scroll event)
    if (page === 'console' && optOn(page, 'AUTO SCROLL') && (wasEnd || !layout.done) && !String(getSelection()).trim()) { sv.scrollTop = 1e7; setTimeout(() => { sv.scrollTop = 1e7; sv.onscroll && sv.onscroll(); }, 120); }
    layout.done = true;
    // filter counts
    Object.keys(n).filter(k => k.startsWith('@SM.Filt.')).forEach(k => { const lbl = k.slice(9), cnt = dtx(n[k])[1]; if (cnt) cnt.textContent = lbl === 'ALL OUTPUT' ? rows.length : FMAP[page][lbl] ? rows.filter(FMAP[page][lbl]).length : ''; });
    const off = s && page === 'players' && s.status !== 'RUNNING';
    msg.textContent = !s ? 'No servers yet. Press + ADD SERVER.' : off && !vis.length ? `${s.name} is ${s.status.toLowerCase()}.\nStart it from HOME to see who's on.` : vis.length ? '' : (F.size || q) ? 'Nothing matches these filters.' :
      { players: 'Nobody is on ' + s.name + ' yet.', plugins: s.fw === 'VANILLA' ? s.name + ' is vanilla, so it has no plugins.\nPick Oxide or Carbon in CONFIG > app.framework.' : 'No plugins yet. Press ADD PLUGIN.', console: 'Nothing here yet. Start the server to see its output.', wipes: 'No wipes yet. Press SCHEDULE to set one up.', backups: 'No backups yet. Press BACKUP NOW.' }[page] || '';
  }
  allBtns(n).forEach(b => {
    const c = b._cmd || '';
    if (c === 'rs.b1') b.onclick = () => side1(page, s, F);
    else if (c === 'rs.b2') b.onclick = () => side2(page, s);
    else if (c === 'rs.gold') b.onclick = () => gold(page, s);
  });
  if (page === 'console') { consoleInit(n, s); conFade(sv, inner); }
  if (!s) return layout();
  const data = await pageData(page, s).catch(() => []);
  if (cur !== page) return;
  rows = data; rows.forEach(fill); layout();
  if (page === 'console') window._conAdd = lines => { lines.forEach(l => { const r = { name: l[1], status: l[2], time: l[0] }; rows.push(r); fill(r); }); if (rows.length > 1500) rows.splice(0, rows.length - 1500).forEach(r => r.el.remove()); layout(); };
}
function conLine(el, l) {
  const [t, m] = dtx(el); t.textContent = l[0]; m.textContent = l[1]; m.style.color = rgba(l[2] === 'ERROR' ? '0.95 0.55 0.45 1' : l[2] === 'WARNING' ? '0.98 0.85 0.55 1' : l[2] === 'RCON' ? COL.GREENTX : COL.TEXT);
  const p = [...el.children].find(x => !x.classList.contains('tx')); if (p) { setPill(p, l[2], 1284, 1416); const c = STC[l[2]] || [COL.PILL, COL.PILLTX]; p.style.background = rgba(c[0]); dtx(p)[0].style.color = rgba(c[1]); }
}
function consoleInit(n, s) {
  const inp = n['@SM.CmdInput'] && n['@SM.CmdInput'].querySelector('input');
  const send = () => { const v = (inp.value || '').trim(); if (!v || !s) return;
    if (s.status !== 'RUNNING') return toast(s.name + ' is not running');
    inp.value = ''; call('command', s.id, v).catch(() => {}); };
  if (inp) inp.onkeydown = e => { if (e.key === 'Enter') send(); };
  const sb = btnText(n, 'SEND'); if (sb) sb.onclick = send;
}
function side1(page, s, F) {
  if (page === 'console') { if (s) { LINES[s.id] = []; } return render(); }
  if (!s) return;
  if (page === 'plugins') return call('pluginAction', s.id, 'folder', '').catch(() => {});
  if (page === 'config') return call('openCfg', s.id);
  if (page === 'backups') return call('openBackups', s.id);
  if (page === 'wipes') { const w = s.wipe || {};
    return modal('Wipe schedule', 'When ' + s.name + ' wipes on its own. Players are not warned for scheduled wipes, so put the time in your server description.', [{ label: 'Save', kind: 'good', fn: v => call('setWipe', s.id, { repeat: v.REPEAT, day: v.DAY, time: v.TIME, type: v.TYPE }).then(nx => { toast(nx ? 'Next wipe ' + new Date(nx).toLocaleString('en-GB', { weekday: 'long', hour: '2-digit', minute: '2-digit' }) : 'Wipe schedule off'); render(); }) }],
      { kicker: 'WIPES', cycles: [{ label: 'REPEAT', values: rot(['WEEKLY', 'EVERY 2 WEEKS', 'MONTHLY (FIRST THURSDAY)', 'OFF'], w.repeat === 'MONTHLY' ? 'MONTHLY (FIRST THURSDAY)' : w.repeat) }, { label: 'DAY', values: rot(['THU', 'FRI', 'SAT', 'SUN', 'MON', 'TUE', 'WED'], w.day) },
        { label: 'TIME', values: rot(['19:00', '18:00', '20:00', '21:00', '14:00', '12:00', '00:00'], w.time) }, { label: 'TYPE', values: rot(['MAP ONLY', 'MAP + BLUEPRINTS'], w.type) }] }); }
  F.clear(); D.q[page] = ''; render();
}
const rot = (a, v) => { const i = a.indexOf(v); return i > 0 ? a.slice(i).concat(a.slice(0, i)) : a; };
function side2(page, s) {
  if (page === 'plugins' && s) return call('pluginAction', s.id, 'reloadall', '').then(() => toast('Reloaded all plugins'));
  if (page === 'backups' && s) return call('openBackups', s.id);
  if (page === 'console' && s) { delete LINES[s.id]; }
  render(); toast('Refreshed');
}
function gold(page, s) {
  if (!s) return addServer();
  if (page === 'console') { const t = (LINES[s.id] || []).map(l => l.join('  ')).join('\r\n'); const a = document.createElement('a'); a.href = URL.createObjectURL(new Blob([t], { type: 'text/plain' })); a.download = s.id + '_console.log'; a.click(); return; }
  if (page === 'players') return modal('Broadcast to all', `Sends a chat message to everyone on ${s.name}.`, [{ label: 'Send', kind: 'good', fn: v => v && call('playerAction', s.id, 'say', {}, v).then(() => toast('Sent')) }], { kicker: 'MESSAGE', input: '', placeholder: 'Server restarting in 10 minutes' });
  if (page === 'plugins') return call('addPlugins', s.id).then(k => { if (k) { toast(`Added ${k} plugin${k > 1 ? 's' : ''}`); render(); } });
  if (page === 'config') return confirmDo(`Restart ${s.name} so the new settings are used?`, () => { toast('Restarting ' + s.name); call(s.status === 'STOPPED' ? 'start' : 'restart', s.id); });
  if (page === 'wipes') return modal('Wipe ' + s.name, 'Deletes the map and saves (and blueprints if you pick it). ' + (optOn('wipes', 'BACKUP BEFORE WIPE') ? 'A backup is made first. ' : '') + (s.status === 'RUNNING' && optOn('wipes', 'WARN PLAYERS IN CHAT') ? 'Players get 5 minutes warning in chat.' : ''),
    [{ label: 'Wipe now', kind: 'danger', fn: v => confirmDo('Wipe ' + s.name + '? This cannot be undone (except from a backup).', () => { toast('Wiping ' + s.name + '...'); call('wipe', s.id, { type: v.TYPE, newSeed: v['NEW SEED'] === 'YES' }).then(() => { toast(s.name + ' wiped'); render(); }); }) }],
    { kicker: 'WIPE', cycles: [{ label: 'TYPE', values: ['MAP ONLY', 'MAP + BLUEPRINTS'] }, { label: 'NEW SEED', values: optOn('wipes', 'NEW SEED EACH WIPE') ? ['YES', 'NO'] : ['NO', 'YES'] }] });
  if (page === 'backups') { progressModal('Backing up ' + s.name); window._prog({ text: 'Copying the server files...', pct: 30 });
    return call('makeBackup', s.id).then(b => { closeModal(); toast('Backup made: ' + gb(b.size)); render(); }).catch(() => closeModal()); }
}
function gearOf(page, r) {
  const s = SRV();
  if (page === 'players') {
    const p = r.p, ban = r.status === 'BANNED';
    return modal(r.name, '', [
      { label: 'Copy Steam ID', fn: () => { navigator.clipboard.writeText(p.id); toast('Steam ID copied'); } },
      { label: 'Copy name', fn: () => { navigator.clipboard.writeText(r.name); toast('Name copied'); } },
      { label: 'Steam profile', fn: () => window.open('https://steamcommunity.com/profiles/' + p.id) },
      { label: p.admin ? 'Remove admin' : 'Make admin', fn: () => confirmDo((p.admin ? 'Remove admin from ' : 'Make ') + r.name + (p.admin ? '?' : ' an admin (ownerid)?'), () => call('playerAction', s.id, p.admin ? 'unadmin' : 'admin', p).then(() => { toast('Done'); render(); })) },
      { label: 'Kick', kind: 'danger', fn: () => modal('Kick ' + r.name, 'They can join again straight away.', [{ label: 'Kick', kind: 'danger', fn: v => call('playerAction', s.id, 'kick', p, v).then(() => { toast(r.name + ' kicked'); render(); }) }], { kicker: 'KICK', input: '', placeholder: 'Reason' }) },
      { label: ban ? 'Unban' : 'Ban', kind: 'danger', fn: () => ban ? confirmDo('Unban ' + r.name + '?', () => call('playerAction', s.id, 'unban', p).then(() => { toast(r.name + ' unbanned'); render(); }))
        : modal('Ban ' + r.name, 'Bans their Steam account from ' + s.name + '.', [{ label: 'Ban', kind: 'danger', fn: v => call('playerAction', s.id, 'ban', p, v).then(() => { toast(r.name + ' banned'); render(); }) }], { kicker: 'BAN', input: '', placeholder: 'Reason' }) }],
      { kicker: 'PLAYER ON ' + s.name, grid: true, info: [['STATUS', r.status], ['PING', r.c3], ['CONNECTED', r.c4], ['STEAM ID', p.id]] });
  }
  if (page === 'plugins') {
    const f = r.f, live = s.status === 'RUNNING';
    const acts = [{ label: 'Reload', fn: () => call('pluginAction', s.id, 'reload', f.file).then(() => toast(live ? 'Reloaded ' + r.name : 'Loads next time the server starts')) },
      { label: r.status === 'DISABLED' ? 'Enable' : 'Disable', fn: () => call('pluginAction', s.id, r.status === 'DISABLED' ? 'enable' : 'disable', f.file).then(() => { toast(r.name + (r.status === 'DISABLED' ? ' enabled' : ' disabled')); render(); }) },
      { label: 'Open config', fn: () => call('pluginAction', s.id, 'config', f.file).catch(() => {}) },
      { label: 'Open folder', fn: () => call('pluginAction', s.id, 'folder', f.file).catch(() => {}) },
      { label: r.status === 'ERROR' ? 'Show errors' : 'Copy file name', fn: () => { if (r.status === 'ERROR') { D.filters.console = new Set(['ERRORS']); go('console'); } else { navigator.clipboard.writeText(f.file); toast('Copied ' + f.file); } } },
      { label: 'Delete', kind: 'danger', fn: () => confirmDo('Move ' + f.file + ' to the Recycle Bin?', () => call('pluginAction', s.id, 'delete', f.file).then(() => { toast(r.name + ' deleted'); render(); })) }];
    return modal(r.name, 'by ' + (f.author || 'unknown') + '  ·  ' + f.file, acts, { kicker: 'PLUGIN', grid: true, info: [['VERSION', f.version || '-'], ['STATUS', r.status], ['MODIFIED', r.c3], ['SIZE', r.c4]] });
  }
  if (page === 'config') {
    if (r.key === 'framework') return modal('Framework', 'Oxide (uMod) or Carbon run plugins. Vanilla runs none. The server must be stopped to change it.', [{ label: 'Save', kind: 'good', fn: v => { toast('Installing ' + v.FRAMEWORK + '...'); call('setConfig', s.id, 'framework', v.FRAMEWORK).then(() => { toast('Framework is now ' + v.FRAMEWORK); render(); }); } }],
      { kicker: 'APP', cycles: [{ label: 'FRAMEWORK', values: rot(['OXIDE', 'CARBON', 'VANILLA'], r.full) }] });
    const hints = { pve: 'true or false', 'decay.scale': '0 = no decay, 1 = normal', worldsize: '1000 to 6000. Only for Procedural Map', level: 'Procedural Map, Barren, Craggy Island, Hapis Island', port: 'RCON uses this +1 and the query port +2', seed: 'Any number up to 2147483647' };
    return modal(r.name, (hints[r.key] ? hints[r.key] + '. ' : '') + 'Default: ' + (r.def || '-') + '. Used next time the server starts.', [{ label: 'Save', kind: 'good', fn: v => call('setConfig', s.id, r.key, v).then(() => { toast(r.name + ' saved'); render(); }) }], { kicker: 'SETTING', input: r.full || '' });
  }
  if (page === 'wipes') {
    if (r.sched) return modal(r.name, r.c3 + '  ·  ' + s.name, [{ label: 'Change', fn: () => side1('wipes', s, new Set()) }, { label: 'Backups', fn: () => go('backups') }, { label: 'Wipe now', kind: 'danger', fn: () => gold('wipes', s) },
      { label: 'Turn off', kind: 'danger', fn: () => call('setWipe', s.id, { repeat: 'OFF' }).then(() => { toast('Wipe schedule off'); render(); }) }], { kicker: 'SCHEDULED WIPE', grid: true });
    return modal(r.name, 'Done ' + r.c3 + '.', [{ label: 'Backups', fn: () => go('backups') }], { kicker: 'PAST WIPE', grid: true, info: [['DATE', r.c3], ['MAP SIZE', r.c4], ['SEED', r.w.seed]] });
  }
  if (page === 'backups') return modal('Backup ' + r.name, r.tags.join('  ·  '), [
    { label: 'Open folder', fn: () => call('openBackups', s.id) },
    { label: 'Copy name', fn: () => { navigator.clipboard.writeText(r.b.name); toast('Copied'); } },
    { label: 'Restore', kind: 'danger', fn: () => confirmDo(`Restore ${s.name} to ${r.name}? ${s.status !== 'STOPPED' ? 'The server is stopped, the backup copied back and the server started again.' : ''}`, () => { progressModal('Restoring ' + s.name); call('restoreBackup', s.id, r.b.name).then(() => { closeModal(); toast(s.name + ' restored'); }).catch(() => closeModal()); }) },
    { label: 'Delete', kind: 'danger', fn: () => confirmDo('Delete this backup?', () => call('deleteBackup', s.id, r.b.name).then(() => { toast('Backup deleted'); render(); })) }], { kicker: 'BACKUP', grid: true, info: [['SIZE', r.c3], ['AGE', r.c4], ['TYPE', r.tags[0]]] });
}

// ---------- settings ----------
function settingsInit(n) {
  const m = META[cur], T = n['@SM.InfoT'], Dd = n['@SM.InfoD'];
  Object.keys(n).filter(k => k.startsWith('@SM.Row.')).forEach(k => {
    const el = n[k], lbl = dtx(el)[0].textContent;
    el.addEventListener('click', () => { if (T) T.textContent = lbl; if (Dd) Dd.textContent = m.desc[lbl] || ''; });
  });
  const ss = n['@SM.SSearch']; if (ss) { const [ph] = dtx(ss); const inp = document.createElement('input'); inp.placeholder = 'Search settings...';
    inp.style.cssText = "width:100%;height:100%;background:transparent;border:0;outline:0;color:rgba(222,219,214,1);font:400 16px 'Roboto Condensed';pointer-events:auto";
    ph.textContent = ''; ph.appendChild(inp); ph.style.pointerEvents = 'auto';
    inp.oninput = () => { const q = inp.value.trim().toUpperCase(); Object.keys(n).filter(k => k.startsWith('@SM.Row.')).forEach(k => n[k].style.opacity = !q || k.slice(8).includes(q) ? 1 : .25); }; }
  allBtns(n).forEach(b => b.addEventListener('click', () => setTimeout(() => { applyBg(n); applyLook(n); }, 0)));
  document.querySelectorAll('#ui input').forEach(i => { if (/^#/.test(i.value)) i.addEventListener('input', () => applyLook(n)); });
  const chk = allBtns(n).find(b => (b._cmd || '').startsWith('sm.run settings.check_for_app_update'));
  if (chk) { const lab = dtx(chk)[0]; chk.onclick = () => { lab.textContent = 'CHECKING...';
    call('checkUpdate').then(r => { if (r.available) updateAsk(r.update, false); else toast('Rust Server v' + r.current + ' is up to date'); }).catch(() => {}).finally(() => lab.textContent = 'CHECK NOW'); };
    API.call('version').then(v => { const row = n['@SM.Row.CHECK FOR APP UPDATE']; if (row) dtx(row)[0].textContent = 'CHECK FOR APP UPDATE  ·  YOU HAVE v' + v; }); }
}

// ---------- RustServer.exe setup (first run) ----------
const SK = { root: 'setup.rust_server_folder', servers: 'setup.servers_folder' };
function setupInit(n) {
  const step = META[cur].step;
  const inputs = [...document.querySelectorAll('#ui input')];
  if (step === 3) {
    const [ri, si] = inputs; ri.value = S[SK.root] || 'C:\\RustServer'; si.value = S[SK.servers] || ri.value + '\\servers';
    ri.oninput = () => { S[SK.root] = ri.value; if (!S._srvSet) { si.value = ri.value.replace(/\\$/, '') + '\\servers'; S[SK.servers] = si.value; } space(); };
    si.oninput = () => { S[SK.servers] = si.value; S._srvSet = 1; };
    allBtns(n).filter(b => b._cmd === 'rs.browse').forEach((b, i) => b.onclick = () => call('pickFolder', (i ? si : ri).value).then(p => { if (!p) return; (i ? si : ri).value = p; (i ? si : ri).oninput(); }));
    const space = () => call('checks', ri.value).then(c => { const row = n['@SM.Row.SPACE NEEDED']; if (!row) return; dtx(row)[1].textContent = `About 9.4 GB  ·  ${c.free} GB free on ${c.drive}`; const ok = c.free >= 12; chk(n, 'SPACE NEEDED', ok ? 'PASSED' : 'LOW SPACE', ok); });
    S[SK.root] = ri.value; S[SK.servers] = si.value; space();
  }
  if (step === 1) call('checks').then(c => {
    const set = (l, v, ok, txt) => { const row = n['@SM.Row.' + l]; if (row) dtx(row)[1].textContent = v; chk(n, l, txt || (ok ? 'PASSED' : 'CHECK'), ok); };
    set('OPERATING SYSTEM', c.os, c.osOk, c.osOk ? 'PASSED' : 'NEEDS 64-BIT');
    set('MEMORY', c.mem + ' GB  ·  needs 12 GB', c.mem >= 12, c.mem >= 12 ? 'PASSED' : c.mem >= 8 ? 'LOW' : 'TOO LOW');
    set('FREE SPACE ON C:', c.free + ' GB  ·  needs 20 GB', c.free >= 20, c.free >= 20 ? 'PASSED' : 'LOW SPACE');
    set('INTERNET', c.net ? 'Connected' : 'Not connected', c.net, c.net ? 'PASSED' : 'OFFLINE');
    set('VISUAL C++ RUNTIME', c.vc ? 'Already on this PC' : 'Comes with the Rust server', true, c.vc ? 'INSTALLED' : 'DOWNLOAD');
    set('STEAMCMD', c.steamcmd ? 'Already downloaded' : 'Downloaded during setup', true, c.steamcmd ? 'INSTALLED' : 'DOWNLOAD');
    window._netOk = c.net;
  });
  allBtns(n).forEach(b => {
    const c = b._cmd || '';
    if (c === 'rs.next') b.onclick = () => {
      if (step === 1 && window._netOk === false) return toast('Rust Server needs the internet to download the Rust server');
      if (step === 2 && S['setup.i_accept_the_licence'] === 1) return toast('Set I ACCEPT THE LICENCE to YES to carry on');
      if (step === 5) return window._instErr ? go('setup5') : toast('Still installing...');
      if (step === 6) { if (S['setup.open_rust_server_now'] === false) return call('quit', false); return go('home'); }
      go('setup' + (step + 1));
    };
    else if (c === 'rs.back') b.onclick = () => { if (step > 1 && step !== 5) go('setup' + (step - 1)); };
    else if (c === 'rs.cancel') b.onclick = () => modal('Cancel setup?', step >= 5 ? 'Setup stops. Anything already downloaded stays in the folder you picked.' : 'Nothing has been installed yet.', [{ label: 'Cancel setup', kind: 'danger', fn: () => call('quit', false) }], { kicker: 'RUSTSERVER.EXE', cancel: 'Keep going' });
  });
  if (step === 5) runInstall(n);
  if (step === 6) { const r = window._instRes || {};
    const set = (l, v, t) => { const row = n['@SM.Row.' + l]; if (row) { dtx(row)[1].textContent = v; chk(n, l, t, t !== 'SKIPPED'); } };
    set('RUST SERVER APP', S[SK.root] || 'C:\\RustServer', 'INSTALLED');
    set('RUST DEDICATED SERVER', S['setup.rust_dedicated_server'] === false ? 'Not installed' : 'Server MAIN', S['setup.rust_dedicated_server'] === false ? 'SKIPPED' : 'INSTALLED');
    const fwn = ['Oxide (uMod)', 'Carbon', 'None (vanilla)'][S['setup.modding_framework'] || 0]; const row = n['@SM.Row.OXIDE (UMOD)']; if (row) dtx(row)[0].textContent = 'FRAMEWORK';
    set('OXIDE (UMOD)', fwn, (S['setup.modding_framework'] || 0) === 2 ? 'SKIPPED' : 'INSTALLED');
    set('BᴏᴛᴛʟᴇOꜰLᴇᴀɴ PLUGINS', (r.plugins || 0) + ' plugins', r.plugins ? 'INSTALLED' : 'SKIPPED');
    set('FIREWALL RULES', r.fw || 'Not added', r.fw ? 'DONE' : 'SKIPPED'); }
}
function chk(n, label, txt, ok) {
  const b = n['@SM.Check.' + label]; if (!b) return; const t = dtx(b)[0]; t.textContent = txt;
  const c = ok ? (txt === 'DOWNLOAD' ? [COL.WARN, COL.WARNTX] : [COL.GREEN, COL.GREENTX]) : txt === 'SKIPPED' ? [COL.PILL, COL.PILLTX] : [COL.DRED, COL.REDTX];
  b.style.background = rgba(c[0]); t.style.color = rgba(c[1]);
}
function runInstall(n) {
  const box = n['SM.SetupLog'], T = n['@SM.ProgT'], P = n['@SM.ProgP'], fill = n['@SM.ProgFill'];
  const gold = allBtns(n).find(b => b._cmd === 'rs.next');
  window._instErr = false;
  let last = '';
  window._instLine = (t, p) => {
    if (cur !== 'setup5') return;
    if (p !== undefined && p >= 0) { P.textContent = p + '%'; fill.style.width = p + '%'; fill.style.transition = 'width .35s'; }
    T.textContent = t.length > 70 ? t.slice(0, 68) + '…' : t;
    const pre = x => x.split('  ·  ')[0]; if (t.includes('  ·  ') && last.includes('  ·  ') && pre(t) === pre(last)) { box.lastChild.children[1].textContent = t; box.lastChild.children[2].textContent = p + '%'; return; }
    last = t;
    const r = document.createElement('div'); const k = box.children.length;
    r.style.cssText = `position:relative;height:44px;margin-bottom:2px;display:flex;align-items:center;gap:16px;padding:0 16px;background:rgba(0,0,0,${k % 2 ? .33 : .28});font:400 16px 'Roboto Condensed';color:${rgba(COL.TEXT)}`;
    const pill = p === 100 ? ['DONE', COL.GREEN, COL.GREENTX] : p < 0 ? ['ERROR', COL.DRED, COL.REDTX] : [(p === undefined ? '' : p + '%'), COL.PILL, COL.PILLTX];
    r.innerHTML = `<span style="color:${rgba(COL.MUTED)};width:70px;flex:none">${now()}</span><span style="flex:1;white-space:nowrap;overflow:hidden;text-overflow:ellipsis"></span><span style="font:700 11px 'Roboto Condensed';padding:2px 8px;background:${rgba(pill[1])};color:${rgba(pill[2])}${pill[0] ? '' : ';display:none'}">${pill[0]}</span>`;
    r.children[1].textContent = t;
    box.appendChild(r); box.style.height = 'auto'; box.parentElement.scrollTop = 1e7;
    if (box.children.length > 300) box.firstChild.remove();
  };
  const o = { root: S[SK.root] || 'C:\\RustServer', serversFolder: S[SK.servers] || 'C:\\RustServer\\servers', rust: S['setup.rust_dedicated_server'] !== false,
    framework: ['OXIDE', 'CARBON', 'VANILLA'][S['setup.modding_framework'] || 0], plugins: S[Object.keys(S).find(k => /^setup\..*plugins$/.test(k))] !== false,
    firewall: S['setup.firewall_rules'] !== false, map: S['setup.first_server_map'] || 0, desktop: S['setup.desktop_shortcut'] !== false, startMenu: S['setup.start_menu_shortcut'] !== false, startWithWindows: S['setup.start_with_windows'] === true };
  call('install', o).then(async r => { window._instRes = r; try { Object.assign(S, await API.call('settings')); ST = await API.call('state'); syncSV(); } catch {} setTimeout(() => { if (cur === 'setup5') go('setup6'); }, 900); })
    .catch(e => { window._instErr = true; window._instLine('Setup stopped: ' + String(e.message || e).replace(/^.*?Error: /, ''), -1); dtx(gold)[0].textContent = 'TRY AGAIN'; });
}

// ---------- shared ----------
function hudSync() {}
search = () => {};
function demo(n) {
  closeModal(); window._conAdd = null;
  const m = META[cur] || {};
  if (window.APP) { const drag = document.createElement('div'); drag.style.cssText = 'position:absolute;left:0;top:0;right:0;height:6.48%;-webkit-app-region:drag;z-index:0'; document.getElementById('ui').prepend(drag);
    document.querySelectorAll('#ui .btn, #ui input').forEach(b => b.style.webkitAppRegion = 'no-drag'); }
  applyBg(n); topRunning(n);
  if (n['@SM.Sub.MAIN 2X']) subInit(n);
  if (m.kind === 'home') homeInit(n);
  else if (m.kind === 'settings') settingsInit(n);
  else if (m.kind === 'setup') setupInit(n);
  else if (m.rows || m.lines) listInit(n);
  applyLook(n);
  document.querySelectorAll('#ui .btn, #ui input').forEach(b => b.style.webkitAppRegion = 'no-drag');
  allBtns(n).forEach(b => { if (b._cmd === 'rs.min') b.onclick = () => call('minimize'); });
  allBtns(n).forEach(b => { if (b._cmd === 'rs.close') b.onclick = closeAsk; });
  const help = btnText(n, '?');
  if (help) help.onclick = () => modal('Rust Server', 'by BᴏᴛᴛʟᴇOꜰLᴇᴀɴ. Runs Rust dedicated servers on this PC. The server tabs under the top bar pick which server a page shows.', [], { kicker: 'HELP', scroll: true, sections: [
    ['HOME', 'Start or stop the picked server. With UPDATE ON START it is updated with SteamCMD first, every time. MY SERVERS (bottom left) switches server.'],
    ['CONSOLE', 'The live server output. Type commands at the bottom; they are sent over RCON (local only).'],
    ['PLAYERS', 'Who is on. Use the gear to kick, ban or make someone an admin.'],
    ['PLUGINS', 'Oxide or Carbon plugins: add .cs files, reload, enable, disable, open config.'],
    ['CONFIG', 'Server settings passed to the server when it starts. Changes are used after a restart.'],
    ['WIPES & BACKUPS', 'Wipe now or on a schedule. Backups are copies of the save folder (and plugins).'],
    ['SETTINGS', 'The green gear (top right): theme colour, window size, updates, restarts, backups and notifications.']] });
}
(async () => {
  try { const saved = await API.call('settings'); Object.assign(S, saved); } catch {}
  ST = await API.call('state'); syncSV();
  cur = ST.installed ? 'home' : 'setup1';
  render();
})();
