// Compare the drawn frame and the three pages from TwoProductsTests in headless Edge.
import { steps } from '../../../../tests/Web.Tests/js/products.data.js';
// usage: node shot.mjs <the folder of a built page> <the picture>
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const [, , page, out] = process.argv, frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame'), temp = mkdtempSync(join(tmpdir(), 'two-products-'));
const read = (file) => readFileSync(file, 'utf8'), lines = read(join(frame, 'index.html')).split('\n');
const constant = (name) => JSON.parse(lines.find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, ''));
const PACKS = constant('PACKS');
// A contrast theme gives each role one of Windows' own colours: the list is PackVariables.cs's.
const role = (name) => '--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase();
const contrast = { '--window-side': 'Canvas', '--window-tip': 'Canvas', '--window-tip-words': 'CanvasText',
  '--drawing-paper': 'Canvas', '--drawing-ink': 'CanvasText', '--drawing-structure': 'CanvasText', '--drawing-concrete-area': 'Canvas' };
for (const [, name, value] of read(join(import.meta.dirname, '..', '..', '..', '..', 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs')).matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)) contrast[role(name)] = value;

const edge = spawn(join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'), ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + join(temp, 'edge'), 'about:blank']);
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


const looks = [...Object.keys(PACKS).filter(name => /^(clay|mint)\./.test(name)), 'contrast'];
const pictures = new Map(looks.map(look => [look, []]));
const capture = async (look, label, width = 1100, height = 640) => {
  await run('document.fonts.ready.then(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(() => done(true)))))');
  pictures.get(look).push(`<section><p>${look} · ${label} · ${width} × ${height}</p><img src="${await shoot(width, height)}"></section>`);
};
const data = lines.filter((each) => /^const (PACKS|ICONS|DATA|VIEW|DRAWINGS)=/.test(each)).join('\n'), base = read(join(frame, 'page.js')).split('\n').find((each) => each.startsWith('const BASE'));
writeFileSync(join(temp, 'drawn.html'), `<!doctype html><meta charset="utf-8"><style>${read(join(frame, 'frame.css'))} body { margin: 0; }</style><body></body><script>${data}\n${read(join(frame, 'frame.js'))}\n${base}\n</script>`);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'drawn.html')).href });
await until("document.readyState === 'complete' && typeof frame === 'function'");

await size(1100, 640);
for (const look of looks) {
  const [family, theme] = look === 'contrast' ? ['clay', 'dark'] : look.split('.');
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'forced-colors', value: look === 'contrast' ? 'active' : 'none' }] });
  await run(`{ const s = { ...BASE, still: true, look: '${family}', theme: '${theme}' };
    document.body.innerHTML = frame(s); finish(document.body.firstElementChild, s); }`);
  await capture(look, 'Drawn frame');
}
// The built page.
await send('Fetch.enable', { patterns: [{ urlPattern: 'https://two-products.invalid/*' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = (data) => port.dispatchEvent(new MessageEvent('message', { data })); }` });
for (const look of looks) {
  const own = look === 'contrast', values = own ? contrast : Object.fromEntries(PACKS[look].split(';').filter(Boolean).map((each) => { const at = each.indexOf(':'); return [each.slice(0, at), each.slice(at + 1)]; }));
  if (!own) {
    // muted at .4 of its own share, as PackVariables gives it.
    const muted = values['--color-muted'], share = Math.round(parseInt(muted.slice(7) || 'ff', 16) * .4).toString(16).padStart(2, '0');
    Object.assign(values, { '--window-side': muted.slice(0, 7) + share, '--window-shadow': '#00000029' });
  }
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'forced-colors', value: own ? 'active' : 'none' }, { name: 'prefers-color-scheme', value: own ? 'dark' : 'light' }] });

  await size(1100, 640);
  await send('Page.navigate', { url: 'https://two-products.invalid/index.html?look=' + look });
  await until(`location.search === '?look=${look}' && document.querySelector('.frame') !== null`);
  const say = messages => run(`${JSON.stringify(messages)}.forEach(say)`);
  await say([{ t: 'theme', v: 1, id: look.replace('mint', 'supabase'), dark: own || look.endsWith('dark'), contrast: own, values }, ...steps.ducts]);
  await capture(look, 'Ducts');
  await say(steps.pumps);
  await say(steps.fittings);
  await capture(look, 'Fittings');
  await say([...steps.pumps, ...steps.checked]);
  await capture(look, 'Pumps');
  await size(600, 400);
  // WindowRegionsTests: this width hides the sidebar and leaves 280 pixels for the pane.
  await say([{ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 280, left: false, expanded: false, edge: null } }]);
  await capture(look, 'Pumps', 600, 400);
}
await send('Fetch.disable');
await send('Emulation.setEmulatedMedia', { features: [] });
const rows = looks.map(look => pictures.get(look).join(''));
writeFileSync(join(temp, 'sheet.html'), `<!doctype html><meta charset="utf-8"><style>
body { margin: 16px; width: max-content; display: grid; grid-template-columns: repeat(5, auto); gap: 18px;
  font: 600 17px Segoe UI; background: #333; color: white }
p { margin: 0 0 8px } img { display: block }
</style>${rows.join('')}`);
await size(5200, 3600);
await send('Page.navigate', { url: pathToFileURL(join(temp, 'sheet.html')).href });
await until("document.readyState === 'complete' && document.images.length > 0 && [...document.images].every((each) => each.complete)");
const [width, height] = JSON.parse(await run('JSON.stringify([document.body.offsetWidth + 32, document.body.offsetHeight + 32])'));
writeFileSync(out, Buffer.from((await shoot(width, height)).split(',')[1], 'base64'));
edge.kill();
process.exit(0);
