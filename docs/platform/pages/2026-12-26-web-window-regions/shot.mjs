// Draws the window's regions, from the built page, in the four looks and at the drawn frame's sizes, in a hidden Edge.
// usage: node shot.mjs <a folder for the pictures>, from this folder of the repository, after the page is built
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const out = process.argv[2], root = join(import.meta.dirname, '..', '..', '..', '..'), frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame');
const read = (file) => readFileSync(file, 'utf8'), built = (file) => read(join(root, 'platform', 'mbi.window.web', 'page', file));
const PACKS = JSON.parse(read(join(frame, 'index.html')).split('\n').find((each) => each.startsWith('const PACKS=')).slice(12).trim().replace(/;$/, ''));
const side = { width: 320, over: false, edge: { least: 216, most: 420 } }, pane = { width: 332, left: false, expanded: false, edge: { least: 332, most: 460 } };
const none = { width: 0, edge: null };
// What the drawn frame is given for the same states. A page of it holds a frame as this one's is, filled with its sample.
const drawn = [{}, { left: true }, { expanded: true }, {}, {}, { pane: null, sideOver: true }];
// The widths are the ones WindowRegions gives at each size.
const states = [
  ['1100, pane open', 1100, 640, {}, {}],
  ['1100, pane on the left', 1100, 640, {}, { left: true }],
  ['1100, pane expanded', 1100, 640, {}, { width: 780, expanded: true, edge: null }],
  ['900, pane open', 900, 640, { width: 248, edge: { least: 216, most: 248 } }, { edge: null }],
  ['600, pane open', 600, 400, none, { width: 280, edge: null }],
  ['600, sidebar over the page', 600, 400, { over: true, edge: null }, none],
];
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'regions-')), 'about:blank']);
const address = await new Promise((resolve) => edge.stderr.on('data', (data) => { const found = /ws:\S+/.exec(data); if (found) resolve(found[0]); }));
const socket = new WebSocket(address);
await new Promise((resolve) => { socket.onopen = resolve; });
let id = 0, session;
const waiting = {}, kinds = { html: 'text/html', js: 'text/javascript', css: 'text/css' };
const send = (method, params = {}) => new Promise((resolve, reject) => { waiting[++id] = [resolve, reject]; socket.send(JSON.stringify({ id, method, params, sessionId: session })); });
socket.onmessage = ({ data }) => {
  const answer = JSON.parse(data);
  if (answer.id) (answer.error ? waiting[answer.id][1](new Error(JSON.stringify(answer.error))) : waiting[answer.id][0](answer.result));
  // The page is given its own three files, as the window gives them, so its policy holds.
  if (answer.method === 'Fetch.requestPaused') {
    const file = new URL(answer.params.request.url).pathname.slice(1);
    send('Fetch.fulfillRequest', { requestId: answer.params.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: kinds[file.split('.').pop()] ?? 'text/plain' }], body: Buffer.from(built(file)).toString('base64') });
  }
};
const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Page.enable');
await send('Fetch.enable');
await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = (data) => port.dispatchEvent(new MessageEvent('message', { data })); }` });
const say = async (message) => { const { exceptionDetails } = await send('Runtime.evaluate', { expression: `say(${JSON.stringify(message)})` }); if (exceptionDetails) throw new Error(exceptionDetails.exception.description); };
for (const look of Object.keys(PACKS)) {
  const values = Object.fromEntries(PACKS[look].split(';').filter(Boolean).map((each) => { const at = each.indexOf(':'); return [each.slice(0, at), each.slice(at + 1)]; }));
  // muted at .4 of its own share, as PackVariables gives it.
  const muted = values['--color-muted'], share = Math.round(parseInt(muted.slice(7) || 'ff', 16) * .4).toString(16).padStart(2, '0');
  Object.assign(values, { '--window-side': muted.slice(0, 7) + share, '--window-shadow': '#00000029' });
  for (const [name, width, height, sidebar, right] of states) {
    await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
    await send('Page.navigate', { url: 'https://regions.invalid/index.html' });
    // Until the page has drawn itself: React puts the frame there at the end of its script.
    for (let left = 100; ; left--) {
      const { result } = await send('Runtime.evaluate', { expression: "location.host === 'regions.invalid' && document.querySelector('.frame') !== null" });
      if (result.value) break;
      if (left === 0) throw new Error('The page never came.');
      await new Promise((resolve) => setTimeout(resolve, 30));
    }
    await say({ t: 'theme', v: 1, id: look.replace('mint', 'supabase'), dark: look.endsWith('dark'), contrast: false, values });
    await say({ t: 'words', v: 1, text: name });
    await say({ t: 'widths', v: 1, sidebar: { ...side, ...sidebar }, pane: { ...pane, ...right } });
    writeFileSync(join(out, `${look} ${states.findIndex((each) => each[0] === name)}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  }
}
// The drawn frame at the same sizes, in Clay light and Mint dark.
await send('Fetch.disable');
const data = read(join(frame, 'index.html')).split('\n').filter((each) => /^const (PACKS|ICONS|DATA|VIEW|DRAWINGS)=/.test(each)).join('\n');
const base = read(join(frame, 'page.js')).split('\n').find((each) => each.startsWith('const BASE'));
writeFileSync(join(out, 'drawn.html'), `<!doctype html><meta charset="utf-8"><style>${read(join(frame, 'frame.css'))} body { margin: 0; }</style><body></body><script>${data}\n${read(join(frame, 'frame.js'))}\n${base}</script>`);
await send('Page.navigate', { url: pathToFileURL(join(out, 'drawn.html')).href });
await new Promise((resolve) => setTimeout(resolve, 800));
for (const look of ['clay.light', 'mint.dark']) {
  for (const [at, [, width, height]] of states.entries()) {
    await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
    const state = { still: true, w: width, h: height, look: look.split('.')[0], theme: look.split('.')[1], pane: 'drawing', ...drawn[at] };
    const { exceptionDetails } = await send('Runtime.evaluate', { expression: `{ const s = { ...BASE, ...${JSON.stringify(state)} }; document.body.innerHTML = frame(s); finish(document.body.firstElementChild, s);}` });
    if (exceptionDetails) throw new Error(exceptionDetails.exception.description);
    writeFileSync(join(out, `drawn ${look} ${at}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  }
}
edge.kill();
process.exit(0);
