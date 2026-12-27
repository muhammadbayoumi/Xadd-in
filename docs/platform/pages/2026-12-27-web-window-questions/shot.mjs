// Draws the page's card, banners, start page, loading lines and the line of a question that closed by itself, beside the drawn frame's,
// in the four looks and in a contrast theme, in a hidden Edge, as one picture. It prints where the parts of the two stand.
// usage: node shot.mjs <the folder of a built page> <the picture>
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const [, , page, out] = process.argv, frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame'), temp = mkdtempSync(join(tmpdir(), 'questions-'));
const read = (file) => readFileSync(file, 'utf8'), lines = read(join(frame, 'index.html')).split('\n');
const constant = (name) => JSON.parse(lines.find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, ''));
const PACKS = constant('PACKS');
// A contrast theme gives each role one of Windows' own colours: the list is PackVariables.cs's.
const role = (name) => '--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase();
const contrast = { '--window-dim': 'transparent', '--window-side': 'Canvas', '--window-tip': 'Canvas', '--window-tip-words': 'CanvasText' };
for (const [, name, value] of read(join(import.meta.dirname, '..', '..', '..', '..', 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs')).matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)) contrast[role(name)] = value;

// The frame message, with the drawn sample's words where it has them.
let press = 0;
const button = (label, more = {}) => ({ id: label, press: ++press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const banner = (kind, text, ...actions) => ({ id: kind, kind, text, actions, close: kind === 'stop' ? null : ++press });
const base = { state: 'content', main: null, more: [], export: null, banners: [], start: null };
const message = (page) => ({ t: 'frame', v: 1, open: { project: 'project-1', page: 'ducts', tab: null },
  projects: [{ id: 'project-1', title: 'Tower A', mark: [], elements: [{ group: 'ductx', id: 'duct', title: 'Ducts', pages: [{ id: 'ducts', title: 'Ducts', section: null, count: null }] }], menu: [] }],
  page: { ...base, ...page }, tabs: [], status: [], back: button('Back', { glyph: 'chevron-left', on: false, why: 'No page before this one' }), forward: button('Forward', { glyph: 'chevron-right', on: false, why: 'No page after this one' }),
  top: [], account: null, sidebar: button('Expand navigation', { glyph: 'panel-left' }), sidePane: null });
const start = { title: 'Start or open a project', text: 'Each project is saved as one .xlsx file. Anything else you add to that file is not kept.', notice: null,
  actions: [button('New project', { emphasis: 'primary' })], choice: { id: 'open', label: 'Open', glyph: null, emphasis: 'secondary', items: [button('Tower A')] } };
const save = button('Close', { confirm: { title: 'Save changes to Tower A?', text: 'Your changes are lost if you close it without saving.', label: 'Save' } });
const zone = button('Delete zone', { emphasis: 'destructive', confirm: { title: 'Delete the zone?', text: null, label: 'Delete zone' } });
// Each part: its name, the drawn frame's states, the frames of the built page, the button pressed after the first, and what to wait for.
const parts = [
  ['card', [{ dialog: 'close' }], [message({ start: { ...start, choice: null, actions: [save] } })], 'Close', '.card'],
  ['card with no message', [], [message({ start: { ...start, choice: null, actions: [zone] } })], 'Delete zone', '.card'],
  ['banners', [{ banner: 'stop' }, { banner: 'warn' }], [message({ banners: [banner('info', 'Tower A.xlsx was saved.'), banner('warning', 'The bar schedule does not hold your last changes.', button('Calculate')),
    banner('stop', 'Tower A.xlsx is open in Excel, so it cannot be saved. Close it in Excel, then save again.', button('Save again'))] })], null, '.banner'],
  ['start page', [{ page: 'start' }], [message({ start })], null, '.empty'],
  ['loading', [{ loading: true }], [message({ state: 'loading' })], null, '.loading'],
  ['a question that closed by itself', [], [message({ start: { ...start, choice: null, actions: [zone] } }), message({})], 'Delete zone', '.banner'],
];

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

const pictures = {}, places = {}, looks = [...Object.keys(PACKS).filter((each) => /^(clay|mint)\./.test(each)), 'contrast'], width = 680, tall = 480;
await size(width, tall);
const data = lines.filter((each) => /^const (PACKS|ICONS|DATA|VIEW|DRAWINGS)=/.test(each)).join('\n'), first = read(join(frame, 'page.js')).split('\n').find((each) => each.startsWith('const BASE'));
writeFileSync(join(temp, 'drawn.html'), `<!doctype html><meta charset="utf-8"><style>${read(join(frame, 'frame.css'))} body { margin: 0; } .caps, [data-id="activity"] { display: none !important; }</style><body></body><script>${data}\n${read(join(frame, 'frame.js'))}\n${first}</script>`);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'drawn.html')).href });
await until("document.readyState === 'complete' && typeof frame === 'function'");
// The name, the left, the top, the width and the height of each part inside the page.
const where = `JSON.stringify([...document.querySelectorAll('.card, .card h2, .card button, .banner, .banner > svg, .banner button, .empty h2, .empty p, .empty button, .loading, .grid:has(.bones)')].filter((each) => each.checkVisibility() && !each.closest('[role="menu"]')).map((each) => { const at = each.getBoundingClientRect(); return [each.matches('button, h2, p') ? (each.getAttribute('aria-label') ?? each.textContent).trim().slice(0, 24) : each.matches('.loading, .grid') ? 'lines' : each.getAttribute('class')?.split(' ')[0] ?? 'sign', ...[at.x, at.y, at.width, at.height].map((value) => Math.round(value * 10) / 10)]; }))`;
for (const look of looks.slice(0, -1)) for (const [name, drawn] of parts) for (const [at, change] of drawn.entries()) {
  await run(`{ const s = { ...BASE, still: true, pane: null, w: ${width}, h: ${tall}, look: '${look.split('.')[0]}', theme: '${look.split('.')[1]}', ...${JSON.stringify(change)} }; document.body.innerHTML = frame(s); finish(document.body.firstElementChild, s); }`);
  pictures[`${look} ${name} drawn ${at}`] = await shoot(width, tall);
  places[`${look} ${name} drawn ${at}`] = await run(where);
}
// The built page.
await send('Fetch.enable', { patterns: [{ urlPattern: 'https://questions.invalid/*' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = (data) => port.dispatchEvent(new MessageEvent('message', { data })); }` });
for (const look of looks) {
  const own = look === 'contrast', values = own ? contrast : Object.fromEntries(PACKS[look].split(';').filter(Boolean).map((each) => { const at = each.indexOf(':'); return [each.slice(0, at), each.slice(at + 1)]; }));
  // As PackVariables gives it.
  if (!own) values['--window-dim'] = '#00000066';
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'forced-colors', value: own ? 'active' : 'none' }, { name: 'prefers-color-scheme', value: own ? 'dark' : 'light' }] });
  for (const [name, , frames, pressed, wanted] of parts) {
    await send('Page.navigate', { url: 'about:blank' });
    await send('Page.navigate', { url: 'https://questions.invalid/index.html' });
    await until("location.host === 'questions.invalid' && document.querySelector('.frame') !== null");
    const say = (each) => run(`say(${JSON.stringify(each)})`);
    await say({ t: 'theme', v: 1, id: look.replace('mint', 'supabase'), dark: own || look.endsWith('dark'), contrast: own, values });
    await say(frames[0]);
    if (pressed) await run(`[...document.querySelectorAll('.empty button')].find((each) => each.textContent === '${pressed}').click()`);
    for (const each of frames.slice(1)) await say(each);
    await until(`document.querySelector('${wanted}') !== null`);
    await run('document.fonts.ready.then(() => new Promise((done) => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))))');
    pictures[`${look} ${name} built 0`] = await shoot(width, tall);
    places[`${look} ${name} built 0`] = await run(where);
  }
}
await send('Fetch.disable');
await send('Emulation.setEmulatedMedia', { features: [{ name: 'forced-colors', value: 'none' }] });
for (const look of ['clay.light', 'mint.dark']) for (const [name, drawn] of parts) {
  console.log(`${look} ${name}`);
  for (const which of [...drawn.map((_, at) => `drawn ${at}`), 'built 0']) console.log(`  ${which} ${places[`${look} ${name} ${which}`]}`);
}
const tile = (look, name, which) => (pictures[`${look} ${name} ${which}`] ? `<section><p>${look} · ${name} · ${which.split(' ')[0]}</p><img src="${pictures[`${look} ${name} ${which}`]}"></section>` : '');
writeFileSync(join(temp, 'sheet.html'), `<!doctype html><meta charset="utf-8"><style>body { margin: 16px; font: 13px Segoe UI; background: #777; color: #fff; width: max-content } .look { display: grid; grid-template-columns: repeat(6, ${width / 2}px); gap: 12px; margin-bottom: 28px; align-items: start } .column { display: grid; gap: 8px } p { margin: 0 0 3px } img { display: block; width: ${width / 2}px }</style>
  ${looks.map((look) => `<div class="look">${parts.map(([name, drawn]) => `<div class="column">${tile(look, name, 'built 0')}${drawn.map((_, at) => tile(look, name, `drawn ${at}`)).join('')}</div>`).join('')}</div>`).join('')}`);
await send('Emulation.setDeviceMetricsOverride', { width: 2200, height: 3800, deviceScaleFactor: 2, mobile: false });
await send('Page.navigate', { url: pathToFileURL(join(temp, 'sheet.html')).href });
await until("document.readyState === 'complete' && document.images.length > 0 && [...document.images].every((each) => each.complete)");
const [wide, high] = JSON.parse(await run('JSON.stringify([document.body.offsetWidth + 32, document.body.offsetHeight + 32])'));
writeFileSync(out, Buffer.from((await shoot(wide, high)).split(',')[1], 'base64'));
edge.kill();
process.exit(0);
