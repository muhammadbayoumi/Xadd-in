// Draws the top row and the status line of the built page beside the drawn frame's, in the four looks and in a contrast theme, in a
// hidden Edge, as one picture. It prints where a part of the two stands in another place.
// usage: node shot.mjs <the folder of a built page> <the picture>
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const [, , page, out] = process.argv, frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame'), temp = mkdtempSync(join(tmpdir(), 'top-row-'));
const read = (file) => readFileSync(file, 'utf8'), lines = read(join(frame, 'index.html')).split('\n');
const constant = (name) => JSON.parse(lines.find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, ''));
const PACKS = constant('PACKS');
// A contrast theme gives each role one of Windows' own colours: the list is PackVariables.cs's.
const role = (name) => '--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase();
const contrast = { '--window-side': 'Canvas', '--window-tip': 'Canvas', '--window-tip-words': 'CanvasText' };
for (const [, name, value] of read(join(import.meta.dirname, '..', '..', '..', '..', 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs')).matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)) contrast[role(name)] = value;

// The frame message with the drawn sample's buttons and items, and DuctX's names. The project's menu and the export are made up.
let press = 0;
const button = (label, glyph = null, more = {}) => ({ id: label, press: ++press, label, glyph, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const item = (id, text, tone, more = {}) => ({ id, text, tone, opensPage: null, opensTab: null, action: null, ...more });
const page1 = { state: 'content', main: null, more: [button('Recognize again', 'rotate-cw')], export: { ...button('Export PDF'), others: [button('Export PDF'), button('Export CAD')] }, banners: [], start: null };
const message = (main) => ({ t: 'frame', v: 1, open: { project: 'project-1', page: 'ducts', tab: 'drawing' },
  projects: [{ id: 'project-1', title: 'Level 3 ducts', mark: [], elements: [{ group: 'ductx', id: 'duct', title: 'Ducts', pages: [{ id: 'ducts', title: 'Ducts', section: null, count: null }] }],
    menu: [{ buttons: [button('Open in Excel', 'external-link', { from: 1000 }), button('Save', 'arrow-down-to-line', { from: 760, key: 'Ctrl+S' }), button('Save as…', 'copy', { from: 0 })] }, { buttons: [button('Close project', 'x', { from: 0 })] }] }],
  page: { ...page1, main: main ? button('Read from the model') : null }, tabs: [{ id: 'drawing', title: 'Drawing' }, { id: 'issues', title: 'Issues' }],
  status: [item('unsaved', 'Unsaved changes', 'warning'), item('calculate', 'Calculate · inputs changed', 'neutral', { action: button('Calculate') }), item('issues', 'No errors or warnings', 'success', { opensTab: 'issues' })],
  back: button('Back', 'chevron-left', { on: false, why: 'No page before this one' }), forward: button('Forward', 'chevron-right', { on: false, why: 'No page after this one' }),
  top: [], account: null, sidebar: button('Collapse navigation', 'panel-left'), sidePane: button('Side pane', 'panel-right') });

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

const pictures = {}, places = {}, looks = [...Object.keys(PACKS).filter((each) => /^(clay|mint)\./.test(each)), 'contrast'], tall = 400;
// The drawn frame, without the buttons that come later: Activity and the window's own three. The pane's button is then 8 from the end.
const data = lines.filter((each) => /^const (PACKS|ICONS|DATA|VIEW|DRAWINGS)=/.test(each)).join('\n'), base = read(join(frame, 'page.js')).split('\n').find((each) => each.startsWith('const BASE'));
writeFileSync(join(temp, 'drawn.html'), `<!doctype html><meta charset="utf-8"><style>${read(join(frame, 'frame.css'))} body { margin: 0; } .caps, [data-id="activity"] { display: none !important; } .page-head { padding-right: 8px; }</style><body></body><script>${data}\n${read(join(frame, 'frame.js'))}\n${base}\nTITLES.types = 'Ducts';</script>`);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'drawn.html')).href });
await until("document.readyState === 'complete' && typeof frame === 'function'");
const shots = [['1100', 1100], ['900', 900], ['600', 600], ['1000', 1000], ['760', 760], ['760, menu', 760]], widths = {};
// Where the parts stand: the name of each button and of the title, its left, its width and its height.
const where = `JSON.stringify([...document.querySelectorAll('h1, .top button, .nav-head button, .page-head button, .status button, .status-item, .status svg')].filter((each) => each.checkVisibility() && each.closest('[role="menu"]') === null).map((each) => { const at = each.getBoundingClientRect(); return [each.tagName === 'H1' ? 'title' : each.tagName === 'svg' ? 'sign' : (each.dataset.tip ?? each.getAttribute('aria-label') ?? each.textContent).split('\\n')[0].trim(), at.x, at.y, at.width, at.height].map((value) => (typeof value === 'number' ? Math.round(value * 10) / 10 : value)); }))`;
for (const look of looks.slice(0, -1)) {
  for (const [name, width] of shots) {
    await size(width, tall);
    widths[name] = JSON.parse(await run(`{ const s = { ...BASE, still: true, project: 'Level 3 ducts', projects: ['Level 3 ducts'], open: [], w: ${width}, h: ${tall}, look: '${look.split('.')[0]}', theme: '${look.split('.')[1]}', menu: '${name.endsWith('menu') ? 'title' : ''}' };
      document.body.innerHTML = frame(s); finish(document.body.firstElementChild, s); JSON.stringify(shares(s)); }`));
    pictures[`${look} ${name} drawn`] = await shoot(width, tall);
    places[`${look} ${name} drawn`] = JSON.parse(await run(where));
  }
}
// The built page.
await send('Fetch.enable', { patterns: [{ urlPattern: 'https://top-row.invalid/*' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = (data) => port.dispatchEvent(new MessageEvent('message', { data })); }` });
for (const look of looks) {
  const own = look === 'contrast', values = own ? contrast : Object.fromEntries(PACKS[look].split(';').filter(Boolean).map((each) => { const at = each.indexOf(':'); return [each.slice(0, at), each.slice(at + 1)]; }));
  if (!own) {
    // muted at .4 of its own share, as PackVariables gives it.
    const muted = values['--color-muted'], share = Math.round(parseInt(muted.slice(7) || 'ff', 16) * .4).toString(16).padStart(2, '0');
    Object.assign(values, { '--window-side': muted.slice(0, 7) + share, '--window-shadow': '#00000029' });
  }
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'forced-colors', value: own ? 'active' : 'none' }, { name: 'prefers-color-scheme', value: own ? 'dark' : 'light' }] });
  for (const [name, width, main] of [...shots, ['1100, main', 1100, true], ['1000, main', 1000, true]]) {
    await size(width, tall);
    await send('Page.navigate', { url: 'about:blank' });
    await send('Page.navigate', { url: 'https://top-row.invalid/index.html' });
    await until("location.host === 'top-row.invalid' && document.querySelector('.frame') !== null");
    const { side, sideShown, pane } = widths[name] ?? widths[String(width)];
    for (const each of [{ t: 'theme', v: 1, id: look.replace('mint', 'supabase'), dark: own || look.endsWith('dark'), contrast: own, values },
      { t: 'widths', v: 1, sidebar: { width: sideShown ? side : 0, over: false, edge: null }, pane: { width: pane, left: false, expanded: false, edge: null } }, message(main)]) await run(`say(${JSON.stringify(each)})`);
    if (name.endsWith('menu')) { await run(`document.querySelector('.top-more > button').click()`); await until("document.querySelector('.menu:popover-open') !== null"); }
    await run('document.fonts.ready.then(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))))');
    pictures[`${look} ${name} built`] = await shoot(width, tall);
    places[`${look} ${name} built`] = JSON.parse(await run(where));
  }
}
await send('Fetch.disable');
await send('Emulation.setEmulatedMedia', { features: [{ name: 'forced-colors', value: 'none' }] });
for (const [name] of shots) for (const look of ['clay.light', 'mint.dark']) {
  const [drawn, built] = ['drawn', 'built'].map((which) => places[`${look} ${name} ${which}`]);
  console.log(`${look} ${name}\n  drawn ${JSON.stringify(drawn)}\n  built ${JSON.stringify(built)}`);
}
// Of each picture the row, with the first of what is under it, and the status line; of an open menu the whole.
const strip = (look, name, which) => {
  const picture = pictures[`${look} ${name} ${which}`];
  if (!picture) return '';
  const width = parseInt(name, 10), part = (top, high) => `<div class="part" style="width:${width}px;height:${high}px"><img style="top:${-top}px" src="${picture}"></div>`;
  return `<section><p>${look} · ${name} · ${which}</p>${name.endsWith('menu') ? part(0, 250) : part(0, 56) + part(tall - 48, 48)}</section>`;
};
const names = [['1100', '1000', '900', '1100, main', '1000, main'], ['600', '760', '760, menu']];
writeFileSync(join(temp, 'sheet.html'), `<!doctype html><meta charset="utf-8"><style>body { margin: 16px; font: 13px Segoe UI; background: #777; color: #fff; width: max-content } .look { display: flex; gap: 16px; margin-bottom: 28px; align-items: start } .column { display: grid; gap: 10px } p { margin: 0 0 3px } .part { position: relative; overflow: hidden; margin-bottom: 2px } img { position: absolute; left: 0 }</style>
  ${looks.map((look) => `<div class="look">${names.map((column) => `<div class="column">${column.map((name) => strip(look, name, 'drawn') + strip(look, name, 'built')).join('')}</div>`).join('')}</div>`).join('')}`);
await size(2000, 5600);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'sheet.html')).href });
await until("document.readyState === 'complete' && document.images.length > 0 && [...document.images].every((each) => each.complete)");
const [width, height] = JSON.parse(await run('JSON.stringify([document.body.offsetWidth + 32, document.body.offsetHeight + 32])'));
writeFileSync(out, Buffer.from((await shoot(width, height)).split(',')[1], 'base64'));
edge.kill();
process.exit(0);
