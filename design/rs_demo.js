// ---------- Rust Server (desktop app) demo behaviour ----------
// Built on the Server Manager preview renderer, so it looks the same. Nothing here touches a real server.
const COL = { GREEN: '0.42 0.56 0.16 1', GREENTX: '0.80 0.92 0.50 1', MUTED: '0.60 0.62 0.64 1', BRIGHT: '0.95 0.95 0.95 1',
  TEXT: '0.87 0.86 0.84 1', CHK: '0.35 0.37 0.39 1', SUBBG: '0.17 0.19 0.21 0.95', PILL: '0.28 0.32 0.36 1', PILLTX: '0.70 0.72 0.74 1',
  DRED: '0.60 0.19 0.13 0.92', REDTX: '0.95 0.85 0.82 1', WARN: '0.55 0.40 0.10 1', WARNTX: '0.98 0.85 0.55 1' };
const D = { filters: {}, opts: {}, q: {}, extra: [], auto: [true, false, true], plugins: {}, conf: {}, players: {} };
const dtx = el => [...el.children].filter(x => x.classList.contains('tx'));
const allBtns = nodes => Object.keys(nodes).filter(k => k[0] === '@').map(k => nodes[k]).filter(d => d.classList.contains('btn'));
const btnText = (nodes, t) => allBtns(nodes).find(d => d.innerText.trim() === t);
const dangerOn = () => S['settings.confirm_dangerous_actions'] !== false;
function go(page) { closeModal(); cur = page; render(); hudSync(); }
const SV = [
  { name: 'MAIN 2X', map: 'Procedural Map', size: 4500, seed: 12345, port: 28015, run: true, pl: 12, max: 100, fps: 60, up: '3h 12m', fw: 'OXIDE' },
  { name: 'VANILLA', map: 'Procedural Map', size: 3500, seed: 88213, port: 28025, run: false, pl: 0, max: 200, fps: 0, up: '-', fw: 'VANILLA' },
  { name: 'CREATIVE', map: 'Craggy Island', size: 0, seed: 0, port: 28035, run: true, pl: 3, max: 50, fps: 120, up: '1d 2h', fw: 'CARBON' }];
let sel = 0;

/*MODAL*/

// ---------- theme (same colours as the plugins) ----------
const THEMES = [[170, 71, 53], [93, 114, 56], [41, 112, 204], [204, 107, 31], [204, 161, 38], [122, 77, 184], [191, 77, 128], [33, 143, 135], [107, 112, 120]];
function accRGB() {
  const i = S['settings.theme_colour'] || 0;
  if (i === 9) { const h = (S['settings.custom_colour'] || '#AA4735').replace('#', ''); if (/^[0-9a-f]{6}$/i.test(h)) return [0, 2, 4].map(k => parseInt(h.substr(k, 2), 16)); }
  return THEMES[i] || THEMES[0];
}
function accTone(k, a) { const c = accRGB(); return `rgba(${Math.round(c[0] * k)}, ${Math.round(c[1] * k)}, ${Math.round(c[2] * k)}, ${a})`; }
function setCheck(box, on) {
  box.style.background = rgba(on ? COL.GREEN : COL.CHK);
  const imgs = box.querySelectorAll('img');
  if (on && !imgs.length) { const t = document.createElement('img'); t.src = TICK_SRC; t.style.cssText = 'position:absolute;left:12%;top:12%;width:76%;height:76%;pointer-events:none'; box.appendChild(t); }
  if (!on) imgs.forEach(i => i.remove());
}
function applyWin() {
  const ui = document.getElementById('ui'), setup = cur.startsWith('setup');
  const f = S['settings.window_size'] === undefined ? 1 / 3 : S['settings.window_size'];
  const sc = window.APP ? 1 : setup ? 0.72 : 0.7 + 0.3 * f;   // same default size as the Server Manager (80%)
  if (window.APP && window.api) window.api.size(setup ? 0.72 : 0.7 + 0.3 * f);
  ui.style.position = 'absolute'; ui.style.inset = '0'; ui.style.transformOrigin = 'center'; ui.style.transform = sc < 0.999 ? `scale(${sc})` : ''; window.WIN_SCALE = sc; setTimeout(() => window.fontFix && fontFix(), 0);
  ui.style.boxShadow = sc < 0.999 ? '0 30px 90px rgba(0,0,0,.65), 0 0 0 1px rgba(255,255,255,.06)' : '';
  ui.style.overflow = 'hidden';
  if (window.APP) { document.documentElement.style.setProperty('--acc', accRGB().join(',')); return; }
  let d = document.getElementById('winDim');
  if (!d) { d = document.createElement('div'); d.id = 'winDim'; d.style.cssText = 'position:absolute;inset:0;background:rgba(0,0,0,.45);pointer-events:none'; ui.parentNode.insertBefore(d, ui); }
  document.documentElement.style.setProperty('--acc', accRGB().join(','));
}
function applyBg(n) { const bg = n['@SM.Bg']; if (bg) bg.style.display = S['settings.background_image'] === false ? 'none' : ''; }
function applyLook(n) {
  applyWin();
  const ui = document.getElementById('ui');
  if (n['@SM.Backing']) n['@SM.Backing'].style.background = 'linear-gradient(to bottom, rgba(40,43,44,.92), rgba(20,20,20,.92))';
  if (n['@SM.Dark'] && cur === 'home' && !document.getElementById('homeFade')) {
    const f = document.createElement('div'); f.id = 'homeFade';
    f.style.cssText = 'position:absolute;inset:0;pointer-events:none;background:linear-gradient(to bottom, transparent 55%, rgba(0,0,0,.44) 77.5%, rgba(0,0,0,.88) 100%), linear-gradient(to right, rgba(0,0,0,.45) 0%, rgba(0,0,0,.22) 12.5%, transparent 25%)';
    n['@SM.Dark'].after(f);
  }
  ui.querySelectorAll('.el').forEach(d => {
    if (!d.dataset.acc) {
      const b = d.style.background;
      if (/^rgba?\(204, 6[34](\.75)?, 4[0-3](\.\d+)?/.test(b)) d.dataset.acc = '1';
      else if (/^rgba?\(153, 48(\.45)?, 33(\.15)?/.test(b)) d.dataset.acc = 'd';
      else if (/^rgba\(71(\.\d+)?, 2[23](\.\d+)?, 1[78](\.\d+)?, 0\.4\)/.test(b)) d.dataset.acc = 's';
    }
    if (d.dataset.acc) d.style.background = d.dataset.acc === '1' ? accTone(1, .95) : d.dataset.acc === 'd' ? accTone(.75, .92) : accTone(.35, .4);
    if (d.dataset.acc === 's' && d.offsetHeight > 300) d.style.background = `linear-gradient(to bottom, rgb(26,25,23) 30%, ${accTone(.265, 1)} 100%)`;
  });
  ui.querySelectorAll('.el').forEach(d => {
    const b = d.style.background;
    if (/^rgb\(15, 15, 16\)/.test(b) && d.offsetWidth > 1000) d.style.background = 'linear-gradient(to bottom, rgb(11,11,11), rgb(15,15,16))';
    else if (/^rgba\(51, 51, 5[34](\.\d+)?, 0\.8\)/.test(b) || (d.dataset.acc === 'd' && d.offsetHeight < 80 && d.offsetWidth > 300))
      d.style.backgroundImage = 'linear-gradient(to right, rgba(255,255,255,.07), rgba(255,255,255,0))';
  });
  if (n['@SM.TopBar']) n['@SM.TopBar'].style.background = 'linear-gradient(to bottom, rgba(26,28,28,.97), rgba(21,21,21,.97))';
  if (n['@SM.Logo']) n['@SM.Logo'].style.background = `linear-gradient(to bottom, ${accTone(1, 0)}, ${accTone(1, .4)}), rgba(0,0,0,.15)`;
  const page = cur.split('.')[0];
  allBtns(n).forEach(d => {
    const r = d.getBoundingClientRect(), ur = ui.getBoundingClientRect(); if (r.top - ur.top > ur.height * 0.06) return;   // top-bar buttons only
    if (d._nav === 'sm.tab settings') { if (page === 'settings') d.style.background = `linear-gradient(to bottom, ${accTone(.35, 1)}, ${accTone(.52, 1)})`; }
    else if (d._nav === 'sm.tab ' + page || (page.startsWith('setup') && d.innerText.trim() === 'SETUP')) d.style.background = `linear-gradient(to bottom, ${accTone(1, 0)}, ${accTone(1, .7)})`;
    else if (d.innerText.trim() === 'X') d.style.background = `linear-gradient(to bottom, ${accTone(.35, 1)}, ${accTone(.52, 1)})`;
  });
  ui.querySelectorAll('.el').forEach(d => { if (d.onclick && !d.classList.contains('btn') && !(d.dataset.row !== undefined)) d.classList.add('btn'); });
}
const sizeTxt = (el, px) => { el.style.fontSize = px + 'px'; };
function setPill(p, t, x, pw) {   // pill inside a row/card: width from its text, like the plugin
  const w = Math.round(14 + t.length * 7 * (window._k || 1)); p.style.left = (x / pw * 100) + '%'; p.style.width = (w / pw * 100) + '%'; dtx(p)[0].textContent = t; return x + w + 6;
}
function topRunning(n) {
  const t = n['@SM.Running']; if (!t) return;
  t.innerHTML = `<span style="font-size:12px;margin-right:4px"><span style="color:#f2f2f2">RUNNING</span></span>  ${SV.filter(s => s.run).length} / ${SV.length}`;
}

// ---------- text size: the window is smaller than 1920x1080, so text is drawn bigger to stay readable (same as the Server Manager in game) ----------
function textK() { let s = window.WIN_SCALE || 1; if (window.APP) { const m = (document.getElementById('stage').style.transform || '').match(/scale\(([\d.]+)\)/); s = m ? +m[1] : 1; } return Math.min(1.25, Math.max(1, 1 / s)); }
function fontFix() {
  const k = textK(); window._k = k;
  document.querySelectorAll('#ui .tx').forEach(t => { if (!t.dataset.fs) t.dataset.fs = parseFloat(t.style.fontSize) || parseFloat(getComputedStyle(t).fontSize); t.style.fontSize = (t.dataset.fs * k) + 'px'; });
  // never let the bigger text spill out of its box: step it back down until it fits (never below its normal size)
  document.querySelectorAll('#ui .tx').forEach(t => { if (!t.offsetParent || k <= 1) return; let f = t.dataset.fs * k;
    while (f > t.dataset.fs && (t.scrollWidth > t.clientWidth + 1 || t.scrollHeight > t.clientHeight + 2)) { f -= 1; t.style.fontSize = f + 'px'; } });
  document.querySelectorAll('#ui input').forEach(i => { if (!i.dataset.fs) i.dataset.fs = parseFloat(i.style.fontSize) || 16; i.style.fontSize = (i.dataset.fs * k) + 'px'; });
  document.querySelectorAll('.mdlbox').forEach(b => b.style.zoom = k);   // pop-ups: same share of the window as the plugins' pop-ups in game
}
new MutationObserver(() => { if (fontFix.q) return; fontFix.q = requestAnimationFrame(() => { fontFix.q = 0; fontFix(); }); }).observe(document.getElementById('ui'), { childList: true, subtree: true });
addEventListener('resize', () => setTimeout(fontFix, 50));

const conPill = st => (typeof STC !== 'undefined' && STC[st]) || (st === 'RCON' ? [COL.GREEN, COL.GREENTX] : st === 'ERROR' ? [COL.DRED, COL.REDTX] : st === 'WARNING' ? [COL.WARN, COL.WARNTX] : st === 'CHAT' ? ['0.25 0.29 0.34 1', COL.PILLTX] : [COL.PILL, COL.PILLTX]);
// one console line: time, text (wraps, selectable), type pill. Right-click copies the selection, or the line if nothing is selected.
function conRow(r, tpl) {
  const el = document.createElement('div'); el.dataset.row = '1';
  el.style.cssText = `position:relative;display:flex;align-items:flex-start;min-height:44px;margin-bottom:2px;background:${tpl.style.background || 'rgb(26,31,32)'};pointer-events:auto`;
  const t = document.createElement('div'); t.textContent = r.time;
  t.style.cssText = `flex:none;width:118px;padding:11px 0 0 40px;box-sizing:content-box;font:400 18.75px/23px 'Roboto Condensed';color:${rgba(COL.MUTED)};user-select:text;cursor:text`;
  const m = document.createElement('div'); m.textContent = r.name;
  m.style.cssText = `flex:1;min-width:0;padding:11px 16px 10px 0;font:400 20px/23px 'Roboto Condensed';white-space:pre-wrap;word-break:break-word;user-select:text;cursor:text;color:${rgba(r.status === 'ERROR' ? '0.95 0.55 0.45 1' : r.status === 'WARNING' ? '0.98 0.85 0.55 1' : r.status === 'RCON' ? COL.GREENTX : COL.TEXT)}`;
  const pw = document.createElement('div'); pw.style.cssText = 'flex:none;width:132px;padding-top:13px;display:flex;justify-content:flex-start';
  const p = document.createElement('div'); p.textContent = r.status; const c = conPill(r.status);
  p.style.cssText = `font:700 13.75px/18px 'Roboto Condensed';padding:0 7px;background:${rgba(c[0])};color:${rgba(c[1])};user-select:none`;
  pw.appendChild(p); el.append(t, m, pw);
  el.oncontextmenu = e => { e.preventDefault(); const sel = String(getSelection()).trim(), txt = sel || r.time + '  ' + r.name;
    navigator.clipboard.writeText(txt).then(() => toast(sel ? 'Copied the selected text' : 'Copied the line')).catch(() => {}); };
  return el;
}
// newest lines are at the bottom, so the list fades out at the TOP (under the TIME / OUTPUT header) instead of the bottom
// auto scroll follows new lines while you're at the bottom; scroll up to read and it stops until you scroll back down
let conSelAt = 0;
document.addEventListener('selectionchange', () => { if (String(getSelection()).trim()) conSelAt = Date.now(); });
function conSelecting(sv) {   // only a fresh selection inside the console holds the list still (an old one left behind doesn't)
  const sel = getSelection(); if (!sel || !String(sel).trim() || Date.now() - conSelAt > 8000) return false;
  return sv.contains(sel.anchorNode);
}
function conFade(sv, inner) {
  sv._fade = sv._fade || true;   // stops the shared bottom fade being added
  if (!sv._stickOn) { sv._stickOn = true; sv._stick = true; sv.addEventListener('scroll', () => { sv._stick = sv.scrollHeight - sv.scrollTop - sv.clientHeight < 90; }); }
  if (sv._topFade) return;
  const f = document.createElement('div');
  f.style.cssText = 'position:sticky;top:0;height:72px;margin-bottom:-72px;z-index:2;pointer-events:none;background:linear-gradient(to top,rgba(21,21,21,0),rgba(21,21,21,1))';
  sv.insertBefore(f, sv.firstChild); sv._topFade = f;
  inner.style.paddingTop = '56px'; inner.style.paddingBottom = '6px'; inner.style.boxSizing = 'border-box';
}
// Ctrl+C / Ctrl+A in the console: copy what's selected; select all the visible output
document.addEventListener('keydown', e => {
  if (!(e.ctrlKey || e.metaKey) || cur !== 'console' || /INPUT|TEXTAREA/.test((document.activeElement || {}).tagName)) return;
  if (e.key === 'c') { const sel = String(getSelection()); if (sel.trim()) { e.preventDefault(); navigator.clipboard.writeText(sel).then(() => toast('Copied')).catch(() => {}); } }
  if (e.key === 'a') { const l = document.querySelector('#ui .sv [data-row]'); if (l) { e.preventDefault(); const rg = document.createRange(); rg.selectNodeContents(l.parentElement); const s = getSelection(); s.removeAllRanges(); s.addRange(rg); } }
});
// ---------- server tabs (sub bar) ----------
function subInit(n) {
  SV.forEach((s, i) => {
    const r = n['@SM.Sub.' + ['MAIN 2X', 'VANILLA', 'CREATIVE'][i]] || n['@SM.Sub.' + s.name]; if (!r) return;
    const t = dtx(r)[0], c = [...r.children].find(x => !x.classList.contains('tx')), ct = c && dtx(c)[0];
    t.textContent = s.name; if (ct) ct.textContent = s.run ? s.pl : 'OFF';
    const on = i === sel;
    r.style.background = rgba(on ? COL.GREEN : COL.SUBBG); t.style.color = rgba(on ? COL.BRIGHT : COL.TEXT);
    if (c) { c.style.background = on ? 'rgba(0,0,0,.25)' : 'transparent'; ct.style.color = rgba(on ? COL.GREENTX : COL.MUTED); }
    r.onclick = () => { sel = i; render(); toast(s.name + ' selected'); };
  });
  // servers added in the demo take the 4th tab; the ADD tab moves along
  const add = n['@SM.Sub.+ ADD SERVER'];
  if (add) {
    if (SV.length > 3) {
      const x = 64 + 3 * 188; const k = v => (40 + (v - 64) * 1840 / 1792) / 1920 * 100;
      const extra = add.cloneNode(true); add.parentNode.appendChild(extra);
      extra.style.left = k(x) + '%'; extra.style.background = rgba(sel === 3 ? COL.GREEN : COL.SUBBG);
      dtx(extra)[0].textContent = SV[3].name; dtx(extra)[0].style.color = rgba(sel === 3 ? COL.BRIGHT : COL.TEXT);
      extra.onclick = () => { sel = 3; render(); };
      add.style.left = k(x + 188) + '%';
    }
    add.onclick = addServer;
  }
}
function addServer() {
  if (SV.length >= 4) return toast('This demo shows up to 4 servers');
  modal('Add a server', 'Downloads the Rust dedicated server with SteamCMD into its own folder, then sets it up.', [{ label: 'Install', kind: 'good', fn: v => {
    const nm = v.NAME;
    const s = { name: nm, map: v.MAP, size: v.MAP === 'Procedural Map' ? +v['WORLD SIZE'] : 0, seed: 50000 + SV.length, port: 28045, run: false, pl: 0, max: +v['MAX PLAYERS'], fps: 0, up: '-', fw: v.FRAMEWORK.split(' ')[0] };
    progressModal('Installing ' + nm, ['Downloading SteamCMD', 'Downloading Rust dedicated server (app 258550)', 'Validating files', 'Installing ' + v.FRAMEWORK, 'Writing server.cfg', 'Adding firewall rules'], () => { SV.push(s); sel = SV.length - 1; render(); toast(nm + ' installed. Press START to run it.'); });
  } }], { kicker: 'NEW SERVER', cycles: [{ label: 'NAME', values: ['EU WEEKLY', 'UK 3X', 'MONTHLY', 'TEST SERVER'] }, { label: 'MAP', values: ['Procedural Map', 'Barren', 'Craggy Island', 'Hapis Island'] },
    { label: 'WORLD SIZE', values: ['3500', '4000', '4500', '3000'] }, { label: 'MAX PLAYERS', values: ['100', '50', '150', '200'] },
    { label: 'FRAMEWORK', values: ['OXIDE (UMOD)', 'CARBON', 'VANILLA'] }] });
}
function progressModal(title, steps, done) {
  modal(title, steps[0] + '...', [], { kicker: 'PLEASE WAIT', info: [['PROGRESS', '0%'], ['STEP', '1 / ' + steps.length]], cancel: 'Hide' });
  const box = document.querySelector('.mdlbox'), sub = box.querySelector('div[style*="margin-top:10px"]'), vals = box.querySelectorAll('div[style*="font:700 19px"]');
  const bar = document.createElement('div'); bar.style.cssText = `height:8px;background:${rgba(COL.CHK)};margin-top:22px;position:relative`;
  const fill = document.createElement('div'); fill.style.cssText = `position:absolute;left:0;top:0;bottom:0;width:0;background:${accTone(1, .95)};transition:width .3s`; bar.appendChild(fill);
  sub.parentNode.appendChild(bar);
  let i = 0; const t = setInterval(() => {
    i++; const p = Math.round(i / steps.length * 100); fill.style.width = p + '%'; if (vals[0]) vals[0].textContent = p + '%';
    if (i >= steps.length) { clearInterval(t); setTimeout(() => { closeModal(); done(); }, 400); return; }
    sub.textContent = steps[i] + '...'; if (vals[1]) vals[1].textContent = (i + 1) + ' / ' + steps.length;
  }, 700);
}


function joinInfo(s, ips) {
  const p = s.port, lan = (ips && ips.lan) || '', pub = (ips && ips.pub) || '';
  const cmds = [['THIS PC', 'client.connect localhost:' + p], ['SAME WI-FI / HOUSE', lan ? 'client.connect ' + lan + ':' + p : 'Your PC has no network address right now'],
    ['FRIENDS ONLINE', pub ? 'client.connect ' + pub + ':' + p : 'client.connect YOUR-PUBLIC-IP:' + p]];
  modal('Join ' + s.name, `Open Rust, press F1 to open the console, type the line below and press Enter. ${s.status === 'RUNNING' || s.run ? '' : s.name + ' is not running yet, so start it first.'}`, cmds.filter(c => !/no network|YOUR-PUBLIC/.test(c[1])).map(c => ({ label: 'Copy ' + c[0].toLowerCase(), fn: () => { navigator.clipboard.writeText(c[1]); toast('Copied: ' + c[1]); } })),
    { kicker: 'HOW TO JOIN', grid: true, sections: cmds.map(c => [c[0], c[1]]).concat([['FOR FRIENDS', `Forward UDP port ${p} on your router to this PC. It also shows in Rust's Community server list as "${s.hostname || s.name}".`]]) });
}

// ---------- start / stop ----------
function power(i, after) {
  const s = SV[i];
  if (s.run) confirmDo(`Stop ${s.name}? ${s.pl} player${s.pl === 1 ? '' : 's'} will be disconnected. The server is saved first.`, () => {
    s.run = false; s.pl = 0; s.fps = 0; s.up = '-'; D.extra.push([now(), 'server.save … Saving complete', 'SERVER'], [now(), 'Server stopped by Rust Server app', 'SERVER']);
    render(); toast(s.name + ' stopped');
  });
  else {
    if (S['settings.update_on_start'] !== false) { D.extra.push([now(), 'Updating ' + s.name + ' before start (SteamCMD app_update 258550)', 'SERVER'], [now(), 'Success! App 258550 fully installed.', 'SERVER']); toast('Updating ' + s.name + ', then starting...'); }
    else toast('Starting ' + s.name + '...');
    s.busy = S['settings.update_on_start'] !== false ? 'UPDATING' : 'STARTING'; render();
    setTimeout(() => { s.busy = 'STARTING'; render(); }, 1500);
    setTimeout(() => { s.busy = null; s.run = true; s.fps = 60; s.up = '0m'; D.extra.push([now(), 'Server startup complete', 'SERVER']); render(); toast(s.name + ' is running'); }, 3500);
  }
}
const now = () => new Date().toTimeString().slice(0, 8);

// ---------- HOME ----------
function homeInit(n) {
  const s = SV[sel];
  // quick actions
  allBtns(n).forEach(b => {
    const c = b._cmd || '';
    if (c === 'rs.qa server_running' || c === 'rs.qa auto_restart') {
      const on = c.endsWith('running') ? s.run : D.auto[sel], im = b.querySelector('img'), row = b.parentElement;
      const pills = [...row.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'));
      b.style.background = rgba(on ? COL.GREEN : '0.80 0.25 0.16 0.95'); if (im) im.src = on ? TICK_SRC : XMARK_SRC;
      if (c.endsWith('running')) { let x = setPill(pills[0], s.name, 16, 487); setPill(pills[1], on ? 'ON' : 'OFF', x, 487); }
      else setPill(pills[1], on ? 'ON' : 'OFF', 16 + 14 + 'DAILY 06:00'.length * 7 + 6, 487);
      pills[1].style.background = rgba(on ? COL.GREEN : COL.PILL); dtx(pills[1])[0].style.color = rgba(on ? COL.GREENTX : COL.PILLTX);
      b.onclick = () => { if (c.endsWith('running')) { if (s.busy) return toast(s.name + ' is ' + s.busy.toLowerCase() + '. Please wait.'); power(sel); } else { D.auto[sel] = !D.auto[sel]; render(); toast('Auto restart ' + (D.auto[sel] ? 'on' : 'off') + ' for ' + s.name); } };
      if (c.endsWith('running') && s.busy) { b.style.background = rgba('0.25 0.29 0.34 1'); if (im) im.style.opacity = .35; }
    }
    if (c === 'rs.qgo open_server_folder' || c === 'rs.qgo plugins') { const pills = [...b.parentElement.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'));
      if (c.endsWith('folder')) setPill(pills[0], 'C:\\RUSTSERVER\\' + s.name.replace(/ /g, '_'), 16, 487);
      else { const x = setPill(pills[0], s.fw, 16, 487); setPill(pills[1], s.fw === 'VANILLA' ? 'NO PLUGINS' : sel === 0 ? '9 LOADED' : '3 LOADED', x, 487); } }
    if (c === 'rs.qa x') {}
    else if (c === 'rs.qgo join_this_server') { setPill([...b.parentElement.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'))[1], 'client.connect localhost:' + s.port, 16 + 14 + 14 + 6, 487); b.onclick = () => joinInfo(s, { lan: '192.168.1.20', pub: '' }); }
    else if (c === 'rs.qgo update_server') { const pl = [...b.parentElement.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn')); setPill(pl[1], S['settings.update_on_start'] === false ? 'MANUAL' : 'ON START', 16 + 14 + 8 * 7 + 6, 487);
      b.onclick = () => progressModal('Updating ' + s.name, ['Checking Steam for a new build', 'Already on the latest build (19385210)'], () => toast(s.name + ' is up to date')); }
    else if (c === 'rs.qgo plugins') b.onclick = () => go('plugins');
    else if (c === 'rs.qgo open_server_folder') b.onclick = () => toast('Opens C:\\RustServer\\servers\\' + s.name.replace(/ /g, '_') + ' in File Explorer');
    else if (c === 'rs.qgo wipe_server') b.onclick = () => go('wipes');
    else if (c.startsWith('rs.card ')) {
      const i = +c.slice(8), card = b.parentElement, sv = SV[i];
      if (i > SV.length) { card.style.display = 'none'; return; }
      const pills = [...card.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'));
      const t = dtx(card)[0];
      if (!sv) { t.textContent = 'Add a new server'; let x = setPill(pills[0], 'STEAMCMD', 16, 414); setPill(pills[1], 'ABOUT 9 GB', x, 414); b.textContent = ''; b.appendChild(Object.assign(document.createElement('div'), { className: 'tx', textContent: '+' }));
        Object.assign(b.lastChild.style, { position: 'absolute', inset: 0, alignItems: 'center', justifyContent: 'center', fontSize: '22px', color: rgba(COL.REDTX), fontWeight: 700 }); b.onclick = addServer; card.style.opacity = .85; return; }
      t.textContent = sv.name + '  ·  ' + sv.map + (sv.size ? ' ' + sv.size : '');
      let x = setPill(pills[0], sv.run ? 'RUNNING' : 'STOPPED', 16, 414); setPill(pills[1], sv.run ? `${sv.pl} / ${sv.max} PLAYERS` : sv.fw, x, 414);
      if (i === sel) { card.dataset.acc = '1'; card.style.boxShadow = 'inset 3px 0 0 rgba(255,255,255,.75)'; }
      b.onclick = () => { sel = i; render(); };
    }
  });
  { const shown = Math.min(SV.length + 1, 4), dy = (4 - shown) * 62 / 1080 * 100;
    [n['@SM.MyServers']].concat([0, 1, 2, 3].map(i => n['@SM.Card.' + i])).forEach(e => { if (e) e.style.bottom = (parseFloat(e.style.bottom) - dy) + '%'; }); }
  // hero
  const nm = n['@SM.HeroName']; nm.textContent = s.name;
  const badge = n['@SM.HeroBadge'], bt = dtx(badge)[0];
  badge.style.background = rgba(s.run ? COL.GREEN : COL.DRED); bt.textContent = s.run ? 'ONLINE' : 'OFFLINE'; bt.style.color = rgba(s.run ? COL.GREENTX : COL.REDTX);
  n['@SM.HeroDesc'].textContent = `${s.map}${s.size ? ' ' + s.size : ''}  ·  seed ${s.seed || '-'}  ·  port ${s.port}  ·  ${s.fw === 'VANILLA' ? 'Vanilla' : s.fw === 'OXIDE' ? 'Oxide' : 'Carbon'}\n` +
    (s.run ? `${s.pl} players online, running at ${s.fps} FPS, up ${s.up}.` : 'Stopped. Press START to bring it back up.');
  const date = Object.values(n).find(d => d.classList && d.classList.contains('tx') && /^\d{1,2} [A-Z]+ \d{4}$/.test(d.textContent));
  if (date) date.textContent += '  ' + new Date().toTimeString().slice(0, 5);
  const pw = allBtns(n).find(b => b._cmd === 'rs.power');
  if (pw) { const wait = s.busy;   // STOP only shows once the server has fully loaded
    dtx(pw)[0].textContent = wait ? wait + '...' : s.run ? 'STOP' : 'START'; pw.style.background = rgba(wait ? '0.25 0.29 0.34 1' : s.run ? '0.80 0.25 0.16 0.95' : COL.GREEN); if (!s.run) pw.dataset.acc = '';
    pw.onclick = () => wait ? toast(s.name + ' is ' + wait.toLowerCase() + '. Please wait.') : power(sel);
    if (wait) { badge.style.background = rgba(COL.WARN); bt.textContent = wait; bt.style.color = rgba(COL.WARNTX); badge.style.width = ((14 + wait.length * 8) / 1920 * 100) + '%'; badge.style.left = ((1860 - 14 - wait.length * 8 - 40) / 1920 * 100) + '%';
      n['@SM.HeroDesc'].textContent = n['@SM.HeroDesc'].textContent.split('\n')[0] + '\n' + (wait === 'UPDATING' ? 'Updating with SteamCMD before it starts...' : 'Starting up. This takes a few minutes the first time.'); } }
}

// ---------- list pages ----------
const FMAP = {
  players: { ONLINE: r => r.status === 'ONLINE' || r.status === 'AFK', ADMINS: r => r.tags.includes('ADMIN'), 'NEW PLAYERS': r => r.tags.includes('NEW'), BANNED: r => r.status === 'BANNED' },
  plugins: { ENABLED: r => r.status === 'ENABLED', DISABLED: r => r.status === 'DISABLED', ERRORS: r => r.status === 'ERROR' },
  config: { SERVER: r => /hostname|description|maxplayers|headerimage|url/.test(r.name), NETWORK: r => /port/.test(r.name), WORLD: r => /level|worldsize|seed/.test(r.name),
    PERFORMANCE: r => /saveinterval|tickrate|fps/.test(r.name), GAMEPLAY: r => /pve|decay/.test(r.name) },
  wipes: { SCHEDULED: r => r.status === 'SCHEDULED', DONE: r => r.status === 'DONE', 'MAP WIPES': r => /map/i.test(r.name), 'FULL WIPES': r => /full/i.test(r.name) },
  backups: { AUTOMATIC: r => r.tags[0] === 'AUTOMATIC', MANUAL: r => r.tags[0] === 'MANUAL', 'BEFORE WIPE': r => r.tags[0] === 'BEFORE WIPE' },
  console: { CHAT: r => r.status === 'CHAT', WARNINGS: r => r.status === 'WARNING', ERRORS: r => r.status === 'ERROR', PLUGINS: r => r.status === 'PLUGIN' },
};
const OPT_ON = { console: ['AUTO SCROLL', 'SHOW TIMES'], players: ['SHOW STEAM IDS'], plugins: ['SHOW AUTHOR'], wipes: ['BACKUP BEFORE WIPE', 'WARN PLAYERS IN CHAT'], backups: ['INCLUDE PLUGINS'], config: [] };
function listInit(n) {
  const page = cur, m = META[page], F = D.filters[page] || (D.filters[page] = new Set()), O = D.opts[page] || (D.opts[page] = new Set(OPT_ON[page]));
  const inner = n['SM.List'], s = SV[sel];
  let rows;
  if (page === 'console') {
    const base = n['@SM.LRow.0']; rows = [];
    const add = l => { const r = { time: l[0], name: l[1], status: l[2], tags: [] }; r.el = conRow(r, base); inner.appendChild(r.el); rows.push(r); };
    if (!D.cleared) m.lines.forEach(add);
    D.extra.forEach(add);
    m.lines.forEach((l, i) => { const el = n['@SM.LRow.' + i]; if (el) el.remove(); });
  } else rows = m.rows.map((r, i) => Object.assign({}, r, (D[page] || {})[i] || {}, { i, el: n['@SM.LRow.' + i] }));
  rows.forEach(r => r.el.dataset.row = '1');
  // filters + options in the side panel
  Object.keys(n).filter(k => k.startsWith('@SM.Filt.')).forEach(k => {
    const lbl = k.slice(9), box = n['@SM.FiltBox.' + lbl]; setCheck(box, F.has(lbl));
    n[k].onclick = () => { F.has(lbl) ? F.delete(lbl) : F.add(lbl); setCheck(box, F.has(lbl)); layout(); };
  });
  Object.keys(n).filter(k => k.startsWith('@SM.Opt.')).forEach(k => {
    const lbl = k.slice(8), box = n[k]; setCheck(box, O.has(lbl));
    const flip = () => { O.has(lbl) ? O.delete(lbl) : O.add(lbl); setCheck(box, O.has(lbl)); layout(); toast(lbl.charAt(0) + lbl.slice(1).toLowerCase() + (O.has(lbl) ? ' on' : ' off')); };
    box.onclick = flip; box.classList.add('btn');
    const lab = Object.values(n).find(d => d.classList && d.classList.contains('tx') && d.textContent === lbl && d.parentElement === box.parentElement);
    if (lab) { lab.style.pointerEvents = 'auto'; lab.style.cursor = 'pointer'; lab.onclick = flip; }
  });
  // search box
  const si = n['@SM.LSearch'] && n['@SM.LSearch'].querySelector('input');
  if (si) { si.value = D.q[page] || ''; si.oninput = () => { D.q[page] = si.value; layout(); };
    const x = dtx(n['@SM.LSearch'])[0]; if (x) { x.style.pointerEvents = 'auto'; x.style.cursor = 'pointer'; x.onclick = () => { si.value = ''; D.q[page] = ''; layout(); }; } }
  // per-row data that changed in the demo
  if (page !== 'console') rows.forEach(r => paintRow(page, r, O, n));
  let msg = null;
  function layout() {
    const q = (D.q[page] || '').trim().toUpperCase();
    const off = !s.run && (page === 'players');
    const vis = rows.filter(r => {
      if (off) return false;
      if (page === 'players' && sel !== 0 && r.i >= s.pl) return false;
      if (page === 'players' && !O.has('SHOW BANNED') && r.status === 'BANNED' && !F.has('BANNED')) return false;
      if (page === 'config' && O.has('CHANGED ONLY') && r.status !== 'CHANGED') return false;
      if (q && !r.name.toUpperCase().includes(q)) return false;
      if (F.size && !(page === 'console' && F.has('ALL OUTPUT')) && ![...F].some(f => FMAP[page][f] && FMAP[page][f](r))) return false;
      return true;
    });
    if (page === 'console') rows.forEach(r => { const t = r.el.firstChild; if (t) t.style.visibility = O.has('SHOW TIMES') ? '' : 'hidden'; });
    if (page === 'players') rows.forEach(r => { const t = dtx(r.el)[1]; if (t && /^\d{17}$/.test(t.textContent)) t.style.visibility = O.has('SHOW STEAM IDS') ? '' : 'hidden'; });
    if (page === 'plugins') rows.forEach(r => { const p = [...r.el.children].filter(x => !x.classList.contains('tx') && !x.classList.contains('btn'))[1]; if (p) p.style.visibility = O.has('SHOW AUTHOR') ? '' : 'hidden'; });
    const step = m.rh, rh = step - 2; let H;
    if (page === 'console') { rows.forEach(r => r.el.style.display = 'none'); vis.forEach(r => r.el.style.display = 'flex'); inner.style.height = 'auto'; H = Math.max(inner.offsetHeight, 1); }
    else {
      H = Math.max(vis.length * step, 1);
      inner.style.height = H + 'px';
      rows.forEach(r => r.el.style.display = 'none');
      vis.forEach((r, k) => Object.assign(r.el.style, { display: '', bottom: ((H - k * step - rh) / H * 100) + '%', height: (rh / H * 100) + '%' }));
    }
    const sv = n['@SM.List'], th = n['@SM.Thumb'], visH = sv.clientHeight || (page === 'console' ? 762 : 818);
    const thH = Math.min(870, Math.round(visH / H * 870));
    Object.assign(th.style, { height: (thH / 1080 * 100) + '%', bottom: ((1080 - 170 - thH) / 1080 * 100) + '%' });
    sv.onscroll = () => { const f = sv.scrollTop / (sv.scrollHeight - sv.clientHeight || 1); th.style.bottom = (1080 - (170 + f * (870 - thH) + thH)) / 1080 * 100 + '%'; };
    requestAnimationFrame(() => sv.onscroll && sv.onscroll());   // keep the scroll bar where the list really is (scrolling by code doesn't always fire a scroll event)
    if (page === 'console' && O.has('AUTO SCROLL') && sv._stick !== false && !conSelecting(sv)) { sv.scrollTop = 1e6; setTimeout(() => { sv.scrollTop = 1e6; sv.onscroll && sv.onscroll(); }, 120); }
    if (!msg) { msg = document.createElement('div'); sv.appendChild(msg); msg.style.cssText = `position:absolute;left:0;right:0;top:40px;text-align:center;font:400 20px 'Roboto Condensed';color:${rgba(COL.MUTED)};pointer-events:none;white-space:pre-line`; }
    msg.textContent = off ? `${s.name} is stopped.\nStart it from HOME to see who's on.` : vis.length ? '' : (F.size || q) ? 'Nothing matches these filters.' : page === 'players' ? 'Nobody is on ' + s.name + ' yet.' : 'Nothing here yet.';
  }
  layout();
  // side buttons
  allBtns(n).forEach(b => {
    const c = b._cmd || '';
    if (c === 'rs.b1') b.onclick = () => {
      if (page === 'console') { D.cleared = true; D.extra = []; render(); return toast('Log cleared'); }
      if (page === 'plugins') { F.clear(); render(); return toast('Filters cleared'); }
      if (page === 'config') return toast('Opens the server cfg folder in File Explorer');
      if (page === 'wipes') return modal('Wipe schedule', 'When ' + s.name + ' wipes on its own.', [{ label: 'Save', kind: 'good', fn: v => toast('Wipes: ' + v.REPEAT.toLowerCase() + ' ' + v.DAY + ' ' + v.TIME) }], { kicker: 'WIPES', cycles: [{ label: 'REPEAT', values: ['WEEKLY', 'EVERY 2 WEEKS', 'MONTHLY (FIRST THURSDAY)', 'OFF'] }, { label: 'DAY', values: ['THU', 'FRI', 'SAT', 'SUN', 'MON', 'TUE', 'WED'] }, { label: 'TIME', values: ['19:00', '18:00', '20:00', '14:00'] }, { label: 'TYPE', values: ['MAP ONLY', 'MAP + BLUEPRINTS'] }] });
      if (page === 'backups') return toast('Opens C:\\RustServer\\backups in File Explorer');
      F.clear(); D.q[page] = ''; render(); toast('Filters cleared');
    };
    else if (c === 'rs.b2') b.onclick = () => toast(page === 'plugins' ? 'Reloaded 9 plugins on ' + s.name : page === 'config' ? 'Reloaded server.cfg' : page === 'backups' ? 'Opens C:\\RustServer\\backups in File Explorer' : 'Refreshed');
    else if (c === 'rs.gold') b.onclick = () => gold(page);
    else if (c.startsWith('rs.gear ')) b.onclick = () => gearOf(page, rows[+c.slice(8)]);
  });
  if (page === 'console') { consoleInit(n); conFade(n['@SM.List'], inner); }
}
function paintRow(page, r, O, n) {
  const st = n['@SM.LStat.' + r.i];
  if (!st) return;
  const C = { ONLINE: [COL.GREEN, COL.GREENTX], ENABLED: [COL.GREEN, COL.GREENTX], CHANGED: [COL.GREEN, COL.GREENTX], DONE: [COL.GREEN, COL.GREENTX], READY: [COL.GREEN, COL.GREENTX],
    AFK: [COL.WARN, COL.WARNTX], UPDATE: [COL.WARN, COL.WARNTX], SCHEDULED: [COL.WARN, COL.WARNTX], BANNED: [COL.DRED, COL.REDTX], ERROR: [COL.DRED, COL.REDTX], DISABLED: [COL.PILL, COL.PILLTX], DEFAULT: [COL.PILL, COL.PILLTX], CANCELLED: [COL.PILL, COL.PILLTX] }[r.status] || [COL.PILL, COL.PILLTX];
  const t = dtx(st)[0]; t.textContent = r.status; st.style.background = rgba(C[0]); t.style.color = rgba(C[1]);
  const w = Math.max(76, 14 + r.status.length * 7); st.style.width = (w / 1416 * 100) + '%';
  if (r.c3 !== undefined) { const tx = dtx(r.el); const c3 = tx[tx.length - 2]; if (c3 && page === 'config') c3.textContent = r.c3; }
}
function conLine(el, l) {
  const [t, m] = dtx(el); t.textContent = l[0]; m.textContent = l[1]; m.style.color = rgba(l[2] === 'ERROR' ? '0.95 0.55 0.45 1' : l[2] === 'RCON' ? COL.GREENTX : COL.TEXT);
  const p = [...el.children].find(x => !x.classList.contains('tx')); if (p) { setPill(p, l[2], 1284, 1416); p.style.background = rgba(l[2] === 'RCON' ? COL.GREEN : l[2] === 'ERROR' ? COL.DRED : l[2] === 'CHAT' ? '0.25 0.29 0.34 1' : COL.PILL); dtx(p)[0].style.color = rgba(l[2] === 'RCON' ? COL.GREENTX : COL.PILLTX); }
}
function consoleInit(n) {
  const inp = n['@SM.CmdInput'] && n['@SM.CmdInput'].querySelector('input');
  const send = () => {
    const v = (inp.value || '').trim(); if (!v) return;
    const s = SV[sel];
    if (!s.run) { toast(s.name + ' is stopped. Start it first.'); return; }
    const reply = /^say /i.test(v) ? '[SERVER] ' + v.slice(4) : /^status/i.test(v) ? `hostname: ${s.name}  players: ${s.pl} (${s.max} max)  fps: ${s.fps}` : /^server\.save/i.test(v) ? 'Saving complete' : /^oxide\.reload|^o\.reload|^c\.reload/i.test(v) ? 'Reloaded plugin ' + (v.split(' ')[1] || '') : 'Command sent over RCON';
    D.extra.push([now(), '> ' + v, 'RCON'], [now(), reply, 'SERVER']); inp.value = ''; render();
    setTimeout(() => { const i = document.querySelector('#ui input:not([placeholder^="Search"])'); if (i && cur === 'console') i.focus(); }, 30);
  };
  if (inp) { inp.onkeydown = e => { if (e.key === 'Enter') send(); }; }
  const sb = btnText(n, 'SEND'); if (sb) sb.onclick = send;
}
function gold(page) {
  const s = SV[sel];
  if (page === 'console') return toast('Saved to C:\\RustServer\\logs\\' + s.name.replace(/ /g, '_') + '.log');
  if (page === 'players') return modal('Broadcast to all', `Sends a message to everyone on ${s.name} through RCON.`, [{ label: 'Send', kind: 'good', fn: v => { D.extra.push([now(), '> say ' + v, 'RCON']); toast('Sent to ' + s.pl + ' players'); } }], { kicker: 'MESSAGE', input: '', placeholder: 'Server restarting in 10 minutes' });
  if (page === 'plugins') return modal('Add plugin', 'Pick a .cs file, or paste a uMod / Codefling link. It is copied into ' + (s.fw === 'CARBON' ? 'carbon\\plugins' : 'oxide\\plugins') + ' and loads straight away.', [{ label: 'Browse', kind: 'quiet', fn: () => toast('Opens a Windows file picker') }, { label: 'Add', kind: 'good', fn: v => toast('Added ' + (v || 'plugin') + ' to ' + s.name) }], { kicker: 'PLUGINS', input: '', placeholder: 'https://umod.org/plugins/...' });
  if (page === 'config') return confirmDo(`Save server.cfg and restart ${s.name}? Players get a ${Math.round(1 + 14 * (S['settings.restart_warning'] ?? 4 / 14))} minute warning first.`, () => toast('Saved. ' + s.name + ' restarts after the warning.'));
  if (page === 'wipes') return modal('Wipe ' + s.name, 'A backup is made first. Players are warned in chat before the server goes down.', [{ label: 'Wipe now', kind: 'danger', fn: v => progressModal('Wiping ' + s.name, ['Making a backup', 'Warning players', 'Stopping server', 'Deleting map and saves' + (v.TYPE !== 'MAP ONLY' ? ' and blueprints' : ''), 'Starting with seed ' + (v['NEW SEED'] === 'YES' ? Math.floor(Math.random() * 99999) : s.seed)], () => toast(s.name + ' wiped')) }],
    { kicker: 'WIPE', cycles: [{ label: 'TYPE', values: ['MAP ONLY', 'MAP + BLUEPRINTS'] }, { label: 'NEW SEED', values: ['YES', 'NO'] }, { label: 'WARNING', values: ['5 MINUTES', '1 MINUTE', '15 MINUTES'] }] });
  if (page === 'backups') return progressModal('Backing up ' + s.name, ['Saving the server', 'Copying map and saves', 'Copying plugins and configs', 'Zipping'], () => toast('Backup made: 1.43 GB'));
}
function gearOf(page, r) {
  const s = SV[sel], set = (k, v) => { (D[page] || (D[page] = {}))[r.i] = Object.assign((D[page] || {})[r.i] || {}, { [k]: v }); render(); };
  if (page === 'players') {
    const P = META.players.rows[r.i];
    return modal(r.name, '', [
      { label: 'Copy Steam ID', fn: () => { navigator.clipboard && navigator.clipboard.writeText('7656119800000000' + (r.i + 1)).catch(() => {}); toast('Steam ID copied'); } },
      { label: 'Copy name', fn: () => toast('Name copied') },
      { label: 'Steam profile', fn: () => toast('Opens their Steam profile') },
            { label: 'Make admin', fn: () => confirmDo('Make ' + r.name + ' an admin (ownerid)?', () => toast(r.name + ' is now an admin')) },
      { label: 'Kick', kind: 'danger', fn: () => confirmDo('Kick ' + r.name + '?', () => { D.extra.push([now(), '> kick "' + r.name + '"', 'RCON']); toast(r.name + ' kicked'); }) },
      { label: r.status === 'BANNED' ? 'Unban' : 'Ban', kind: 'danger', fn: () => confirmDo((r.status === 'BANNED' ? 'Unban ' : 'Ban ') + r.name + '?', () => { set('status', r.status === 'BANNED' ? 'ONLINE' : 'BANNED'); toast(r.name + (r.status === 'BANNED' ? ' unbanned' : ' banned')); }) }],
      { kicker: 'PLAYER ON ' + s.name, grid: true, info: [['STATUS', r.status], ['PING', r.c3], ['CONNECTED', r.c4], ['STEAM ID', '7656119800000000' + (r.i + 1)]] });
  }
  if (page === 'plugins') {
    const acts = [{ label: 'Reload', fn: () => toast('Reloaded ' + r.name) },
      { label: r.status === 'DISABLED' ? 'Enable' : 'Disable', fn: () => { set('status', r.status === 'DISABLED' ? 'ENABLED' : 'DISABLED'); toast(r.name + (r.status === 'DISABLED' ? ' enabled' : ' disabled')); } },
      { label: 'Open config', fn: () => toast('Opens ' + r.name.replace(/ /g, '') + '.json in Notepad') },
      { label: 'Open folder', fn: () => toast('Opens the plugins folder') },
      { label: r.status === 'ERROR' ? 'Show errors' : 'Copy file name', fn: () => { if (r.status === 'ERROR') { D.filters.console = new Set(['ERRORS']); go('console'); } else toast('Copied ' + r.name.replace(/ /g, '') + '.cs'); } },
      { label: 'Delete', kind: 'danger', fn: () => confirmDo('Move ' + r.name.replace(/ /g, '') + '.cs to the Recycle Bin?', () => toast(r.name + ' deleted')) }];
    return modal(r.name, 'by ' + r.tags[1], acts, { kicker: 'PLUGIN', grid: true, info: [['VERSION', r.tags[0]], ['STATUS', r.status], ['MODIFIED', r.c3], ['SIZE', r.c4]] });
  }
  if (page === 'config') {
    const full = (D.config && D.config[r.i] && D.config[r.i].full) || META.config.full[r.name];
    return modal(r.name, 'Default: ' + r.c4 + '. Changes are saved to server.cfg and used after the next restart.', [{ label: 'Save', kind: 'good', fn: v => { const sh = v.length < 17 ? v : v.slice(0, 15) + '…';
      (D.config || (D.config = {}))[r.i] = { c3: sh, full: v, status: v === r.c4 ? 'DEFAULT' : 'CHANGED' }; render(); toast(r.name + ' saved'); } }], { kicker: 'SERVER.CFG', input: full });
  }
  if (page === 'wipes') {
    if (r.status === 'SCHEDULED') return modal(r.name, r.c3 + '  ·  map size ' + r.c4, [{ label: 'Change', fn: () => modal('Change time', r.name, [{ label: 'Save', kind: 'good', fn: v => { set('c3', v.DAY + ' ' + v.TIME); toast('Moved to ' + v.DAY + ' ' + v.TIME); } }], { kicker: 'WIPE', cycles: [{ label: 'DAY', values: ['THU', 'FRI', 'SAT', 'SUN'] }, { label: 'TIME', values: ['19:00', '18:00', '20:00', '14:00'] }] }) },
      { label: 'Backups', fn: () => go('backups') }, { label: 'Wipe now', kind: 'danger', fn: () => gold('wipes') },
      { label: 'Turn off', kind: 'danger', fn: () => { set('status', 'CANCELLED'); toast('Wipe schedule off'); } }], { kicker: 'SCHEDULED WIPE', grid: true });
    return modal(r.name, 'Done ' + r.c3 + '. A backup was made just before.', [{ label: 'View log', fn: () => go('console') }, { label: 'Restore backup', kind: 'danger', fn: () => go('backups') }], { kicker: 'PAST WIPE', grid: true, info: [['DATE', r.c3], ['MAP SIZE', r.c4], ['SEED', (r.tags[1] || '').replace('SEED ', '')]] });
  }
  if (page === 'backups') return modal('Backup ' + r.name, r.tags.join('  ·  '), [
    { label: 'Open folder', fn: () => toast('Opens the backup in File Explorer') },
    { label: 'Copy name', fn: () => toast('Copied') },
    { label: 'Restore', kind: 'danger', fn: () => confirmDo(`Restore ${s.name} to ${r.name}? The server is stopped, the backup copied back and the server started again.`, () => progressModal('Restoring', ['Stopping server', 'Copying files back', 'Starting server'], () => toast(s.name + ' restored to ' + r.name))) },
    { label: 'Delete', kind: 'danger', fn: () => confirmDo('Delete this backup?', () => toast('Backup deleted')) }], { kicker: 'BACKUP', grid: true, info: [['SIZE', r.c3], ['AGE', r.c4], ['TYPE', r.tags[0]]] });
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
  allBtns(n).forEach(b => b.addEventListener('click', () => setTimeout(() => { applyBg(n); applyLook(n); hudSync(); }, 0)));
  const cc = Object.values(n).find(d => d.tagName === 'INPUT'); document.querySelectorAll('#ui input').forEach(i => { if (/^#/.test(i.value)) i.addEventListener('input', () => applyLook(n)); });
}

// ---------- RustServer.exe setup ----------
function setupInit(n) {
  const step = META[cur].step;
  allBtns(n).forEach(b => {
    const c = b._cmd || '';
    if (c === 'rs.next') b.onclick = () => {
      if (step === 2 && S['setup.i_accept_the_licence'] === 1) return toast('Set I ACCEPT THE LICENCE to YES to carry on');
      if (step === 5) return toast('Still installing...');
      if (step === 6) { go('home'); return toast(S['setup.open_rust_server_now'] === false ? 'Setup closed. Open Rust Server from the desktop shortcut.' : 'Welcome to Rust Server'); }
      go('setup' + (step + 1));
    };
    else if (c === 'rs.back') b.onclick = () => { if (step > 1 && step !== 5) go('setup' + (step - 1)); };
    else if (c === 'rs.cancel') b.onclick = () => modal('Cancel setup?', step >= 5 ? 'Anything already downloaded is removed.' : 'Nothing has been installed yet.', [{ label: 'Cancel setup', kind: 'danger', fn: () => { go('setup1'); toast('Setup cancelled'); } }], { kicker: 'RUSTSERVER.EXE', cancel: 'Keep going' });
    else if (c === 'rs.browse') b.onclick = () => toast('Opens a Windows folder picker');
  });
  if (step === 5) runInstall(n);
}
function runInstall(n) {
  const fw = ['Oxide (uMod)', 'Carbon', 'none'][S['setup.modding_framework'] || 0];
  const L = [['Creating C:\\RustServer', 3], ['Copying Rust Server app', 8], ['Downloading SteamCMD', 14], ['Updating SteamCMD', 20],
    ['Downloading Rust dedicated server (app 258550)', 30], ['Downloading Rust dedicated server  ·  3.1 / 9.2 GB', 45], ['Downloading Rust dedicated server  ·  6.4 / 9.2 GB', 60],
    ['Downloading Rust dedicated server  ·  9.2 / 9.2 GB', 72], ['Validating files', 78]];
  if (fw !== 'none') L.push(['Installing ' + fw, 84]);
  if (S[Object.keys(S).find(k => /^setup\..*plugins$/.test(k))] !== false) L.push(['Adding 6 BᴏᴛᴛʟᴇOꜰLᴇᴀɴ plugins', 88]);
  if (S['setup.firewall_rules'] !== false) L.push(['Adding firewall rules for UDP 28015 + 28017', 92]);
  L.push(['Writing server.cfg for ' + ['Procedural Map 3500', 'Procedural Map 4500', 'Craggy Island', 'Barren'][S['setup.first_server_map'] || 0], 96], ['Creating shortcuts', 99], ['Done', 100]);
  const box = n['SM.SetupLog'], T = n['@SM.ProgT'], P = n['@SM.ProgP'], fill = n['@SM.ProgFill'];
  let i = 0;
  clearInterval(window._inst);
  window._inst = setInterval(() => {
    if (cur !== 'setup5') return clearInterval(window._inst);
    const [t, p] = L[i];
    T.textContent = t; P.textContent = p + '%'; fill.style.width = p + '%'; fill.style.transition = 'width .35s';
    const r = document.createElement('div'); const k = box.children.length;
    r.style.cssText = `position:relative;height:44px;margin-bottom:2px;display:flex;align-items:center;gap:16px;padding:0 16px;background:rgba(0,0,0,${k % 2 ? .33 : .28});font:400 16px 'Roboto Condensed';color:${rgba(COL.TEXT)}`;
    r.innerHTML = `<span style="color:${rgba(COL.MUTED)};width:70px">${now()}</span><span style="flex:1">${t}</span><span style="font:700 11px 'Roboto Condensed';padding:2px 8px;background:${rgba(p === 100 ? COL.GREEN : COL.PILL)};color:${rgba(p === 100 ? COL.GREENTX : COL.PILLTX)}">${p === 100 ? 'DONE' : p + '%'}</span>`;
    box.appendChild(r); box.style.height = 'auto'; box.parentElement.scrollTop = 1e6;
    if (++i >= L.length) { clearInterval(window._inst); setTimeout(() => { if (cur === 'setup5') go('setup6'); }, 900); }
  }, 520);
}

// ---------- shared ----------
function hudSync() { document.querySelectorAll('#hud .hb').forEach(b => b.classList.toggle('on', (b.dataset.go === 'setup1') === cur.startsWith('setup'))); }
document.querySelectorAll('#hud .hb').forEach(b => b.onclick = () => { if (b.dataset.go === 'setup1') Object.keys(S).filter(k => k.startsWith('setup.')).forEach(k => delete S[k]); go(b.dataset.go); });
search = () => {};
function demo(n) {
  closeModal();
  document.getElementById('homeFade') && document.getElementById('homeFade').remove();
  const m = META[cur] || {};
  applyBg(n); topRunning(n);
  if (n['@SM.Sub.MAIN 2X']) subInit(n);
  if (m.kind === 'home') homeInit(n);
  else if (m.kind === 'settings') settingsInit(n);
  else if (m.kind === 'setup') setupInit(n);
  else if (m.rows || m.lines) listInit(n);
  applyLook(n);
  allBtns(n).forEach(b => { if (b._cmd === 'rs.min') b.onclick = () => toast('Minimises Rust Server to the taskbar'); });
  allBtns(n).forEach(b => { if (b._cmd === 'rs.close') b.onclick = () => modal('Close Rust Server?', `${SV.filter(s => s.run).length} server(s) are running.`, [
    { label: 'Minimise to tray', kind: 'good', fn: () => toast('Rust Server keeps running in the system tray') },
    { label: 'Stop servers and close', kind: 'danger', fn: () => confirmDo('Save and stop every server, then close the app?', () => { SV.forEach(s => { s.run = false; s.pl = 0; }); go('home'); toast('All servers stopped'); }) }], { kicker: 'CLOSE' }); });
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
render(); hudSync();
