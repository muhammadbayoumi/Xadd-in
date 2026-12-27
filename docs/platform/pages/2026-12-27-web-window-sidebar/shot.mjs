// Draws the sidebar of the built page beside the drawn frame's, in the four looks, in a hidden Edge, as one picture.
// usage: node shot.mjs <the folder of a built page> <the picture>
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const [, , page, out] = process.argv, frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame'), temp = mkdtempSync(join(tmpdir(), 'sidebar-'));
const read = (file) => readFileSync(file, 'utf8'), lines = read(join(frame, 'index.html')).split('\n');
const constant = (name) => JSON.parse(lines.find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, ''));
const PACKS = constant('PACKS'), ICONS = constant('ICONS'), bars = constant('DATA').bars.length;
const mark = [...ICONS.rebarx.matchAll(/<(\w+) ([^>]*?)\/?>/g)].map(([, tag, fields]) => ({ tag, fields: Object.fromEntries([...fields.matchAll(/([\w-]+)="([^"]*)"/g)].map(([, name, value]) => [name, value])) }));

// The frame message for the drawn sample.
let press = 0;
const button = (label, glyph = null, more = {}) => ({ id: label, press: ++press, label, glyph, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, from: 0, ...more });
const pageRow = (id, title, section, count = null) => ({ id, title, section, count });
const project = (title, at) => ({ id: `project-${at}`, title, mark, elements: [{ group: 'main', id: 'piles', title: 'Piles', pages: [pageRow('types', 'Pile types', 'Input', '3'), pageRow('cage', 'Cage', 'Input'),
  pageRow('piles', 'Piles', 'Input', '10'), pageRow('caps', 'Pile caps', 'Input', '1'), pageRow('schedule', 'Bar schedule', 'Output', String(bars)), pageRow('settings', 'Settings', null)] }],
  menu: [{ buttons: [button('Save', 'arrow-down-to-line'), button('Save as…', 'copy')] }, { buttons: [button('Close project', 'x')] }] });
const message = { t: 'frame', v: 1, open: { project: 'project-2', page: 'types', tab: null }, projects: ['Bridge piers', 'Ramp', 'Tower A'].map(project),
  page: { state: 'content', main: null, more: [], export: null, banners: [], start: null }, tabs: [], status: [], back: button('Back', 'chevron-left'), forward: button('Forward', 'chevron-right'),
  top: [button('New', 'plus'), button('Projects', 'archive')], sidebar: button('Collapse navigation', 'panel-left'), sidePane: button('Side pane', 'panel-right'),
  account: { name: 'Sample user', plan: 'Premium', letter: 'S', menu: [{ buttons: [button('Settings', 'settings'), button('Language', 'globe'), button('Help', 'circle-help'), button('Send feedback', 'message-circle')] }, { buttons: [button('Log out', 'log-out')] }] } };

const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + join(temp, 'edge'), 'about:blank']);
const socket = new WebSocket(await new Promise((resolve) => edge.stderr.on('data', (data) => { const found = /ws:\S+/.exec(data); if (found) resolve(found[0]); })));
await new Promise((resolve) => { socket.onopen = resolve; });
let id = 0, session;
const waiting = {}, kinds = { html: 'text/html', js: 'text/javascript', css: 'text/css' };
const send = (method, params = {}) => new Promise((resolve, reject) => { waiting[++id] = [resolve, reject]; socket.send(JSON.stringify({ id, method, params, sessionId: session })); });
socket.onmessage = ({ data }) => {
  const answer = JSON.parse(data);
  if (answer.id) (answer.error ? waiting[answer.id][1](new Error(JSON.stringify(answer.error))) : waiting[answer.id][0](answer.result));
  // The page is given its own files, as the window gives them, so its policy holds.
  if (answer.method === 'Fetch.requestPaused') {
    const file = new URL(answer.params.request.url).pathname.slice(1);
    send('Fetch.fulfillRequest', { requestId: answer.params.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: kinds[file.split('.').pop()] ?? 'text/plain' }], body: Buffer.from(read(join(page, file))).toString('base64') });
  }
};
const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Page.enable');
const run = async (expression) => {
  const { result, exceptionDetails } = await send('Runtime.evaluate', { expression, awaitPromise: true });
  if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
  return result.value;
};
const until = async (expression) => { for (let left = 200; !(await run(expression)); left--) { if (left === 0) throw new Error('Never: ' + expression); await new Promise((resolve) => setTimeout(resolve, 20)); } };
const size = (width, height) => send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
const shoot = async (width, height) => 'data:image/png;base64,' + (await send('Page.captureScreenshot', { format: 'png', clip: { x: 0, y: 0, width, height, scale: 1 } })).data;
await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });

const pictures = {}, looks = Object.keys(PACKS).filter((each) => /^(clay|mint)\./.test(each)), tall = 640;
// The drawn frame.
const data = lines.filter((each) => /^const (PACKS|ICONS|DATA|VIEW|DRAWINGS)=/.test(each)).join('\n'), base = read(join(frame, 'page.js')).split('\n').find((each) => each.startsWith('const BASE'));
writeFileSync(join(temp, 'drawn.html'), `<!doctype html><meta charset="utf-8"><style>${read(join(frame, 'frame.css'))} body { margin: 0; }</style><body></body><script>${data}\n${read(join(frame, 'frame.js'))}\n${base}</script>`);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'drawn.html')).href });
await until("document.readyState === 'complete' && typeof frame === 'function'");
for (const look of looks) {
  for (const [name, more, width, height, cut] of [['drawn', {}, 1100, tall, 330], ['drawn, account', { menu: 'account' }, 1100, tall, 330]]) {
    await size(width, height);
    await run(`{ const s = { ...BASE, still: true, w: ${width}, h: ${height}, look: '${look.split('.')[0]}', theme: '${look.split('.')[1]}', ...${JSON.stringify(more)} }; document.body.innerHTML = frame(s); finish(document.body.firstElementChild, s); }`);
    pictures[`${look} ${name}`] = await shoot(cut, height);
  }
}
// The built page.
await send('Fetch.enable', { patterns: [{ urlPattern: 'https://sidebar.invalid/*' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = (data) => port.dispatchEvent(new MessageEvent('message', { data })); }` });
for (const look of looks) {
  const values = Object.fromEntries(PACKS[look].split(';').filter(Boolean).map((each) => { const at = each.indexOf(':'); return [each.slice(0, at), each.slice(at + 1)]; }));
  // muted at .4 of its own share, as PackVariables gives it.
  const muted = values['--color-muted'], share = Math.round(parseInt(muted.slice(7) || 'ff', 16) * .4).toString(16).padStart(2, '0');
  Object.assign(values, { '--window-side': muted.slice(0, 7) + share, '--window-shadow': '#00000029' });
  for (const [name, width, height, opens, cut] of [['built', 1100, tall, null, 330], ['built, account', 1100, tall, '.nav-foot', 330], ['built, project', 1100, tall, '[data-project="project-2"] .button', 560], ['built, small', 600, 400, '.nav-foot', 600]]) {
    await size(width, height);
    await send('Page.navigate', { url: 'about:blank' });
    await send('Page.navigate', { url: 'https://sidebar.invalid/index.html' });
    await until("location.host === 'sidebar.invalid' && document.querySelector('.frame') !== null");
    const small = width === 600;
    for (const each of [{ t: 'theme', v: 1, id: look.replace('mint', 'supabase'), dark: look.endsWith('dark'), contrast: false, values },
      { t: 'widths', v: 1, sidebar: { width: 320, over: small, edge: small ? null : { least: 216, most: 420 } }, pane: { width: 0, left: false, expanded: false, edge: null } }, message]) await run(`say(${JSON.stringify(each)})`);
    if (opens) { await run(`document.querySelector(${JSON.stringify(opens)}).click()`); await until("document.querySelector('.menu:popover-open') !== null"); }
    await run('document.fonts.ready.then(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))))');
    pictures[`${look} ${name}`] = await shoot(cut, height);
  }
}
await send('Fetch.disable');
const names = ['drawn', 'built', 'drawn, account', 'built, account', 'built, project', 'built, small'];
writeFileSync(join(temp, 'sheet.html'), `<!doctype html><meta charset="utf-8"><style>body { margin: 16px; font: 13px Segoe UI; background: #777; color: #fff; width: max-content } div { display: flex; gap: 12px; margin-bottom: 16px; align-items: start } p { margin: 0 0 4px } img { display: block }</style>${looks.map((look) => `<div>${names.map((name) => `<section><p>${look} · ${name}</p><img src="${pictures[`${look} ${name}`]}"></section>`).join('')}</div>`).join('')}`);
await size(2700, 2800);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'sheet.html')).href });
await until("document.readyState === 'complete' && document.images.length > 0 && [...document.images].every((each) => each.complete)");
const [width, height] = JSON.parse(await run('JSON.stringify([document.body.offsetWidth + 32, document.body.offsetHeight + 32])'));
writeFileSync(out, Buffer.from((await shoot(width, height)).split(',')[1], 'base64'));
edge.kill();
process.exit(0);
