// Takes the pictures of the first screen: the window's own built page, sent the messages of states.mjs, in headless Edge.
// usage, from the repository's root, with Node 22 or later: node docs/stationx/pages/2027-01-02-first-screen/shot.mjs
// packs.json holds each look's variables, as PackVariables.Of gives them.
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { states } from './states.mjs';

const built = join(import.meta.dirname, '../../../../platform/mbi.window.web/page'), packs = JSON.parse(readFileSync(join(import.meta.dirname, 'packs.json'), 'utf8').replace(/^\uFEFF/, ''));
const edge = spawn(join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'), ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'first-screen-')), 'about:blank']);
const socket = new WebSocket(await new Promise(resolve => edge.stderr.on('data', data => { const found = /ws:\S+/.exec(data); if (found) resolve(found[0]); })));
await new Promise(resolve => { socket.onopen = resolve; });
let id = 0, session;
const waiting = {}, kinds = { html: 'text/html', js: 'text/javascript', css: 'text/css' };
const send = (method, params = {}) => new Promise((resolve, reject) => { waiting[++id] = [resolve, reject]; socket.send(JSON.stringify({ id, method, params, sessionId: session })); });
socket.onmessage = ({ data }) => {
  const answer = JSON.parse(data);
  if (answer.id) (answer.error ? waiting[answer.id][1](new Error(JSON.stringify(answer.error))) : waiting[answer.id][0](answer.result));
  if (answer.method === 'Runtime.exceptionThrown') console.error(answer.params.exceptionDetails.exception?.description);
  if (answer.method === 'Fetch.requestPaused') {
    const file = new URL(answer.params.request.url).pathname.slice(1);
    send('Fetch.fulfillRequest', { requestId: answer.params.requestId, responseCode: 200, responseHeaders: [{ name: 'Content-Type', value: kinds[file.split('.').pop()] ?? 'text/plain' }], body: readFileSync(join(built, file)).toString('base64') });
  }
};
const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Page.enable'); await send('Runtime.enable');
const run = async expression => {
  const { result, exceptionDetails } = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
  if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
  return result.value;
};
await send('Fetch.enable', { patterns: [{ urlPattern: 'https://first-screen.invalid/*' }] });
await send('Page.addScriptToEvaluateOnNewDocument', { source: `{ const port = new EventTarget(); port.postMessage = () => {}; window.chrome = { webview: port }; window.say = data => port.dispatchEvent(new MessageEvent('message', { data })); }` });
await send('Emulation.setDeviceMetricsOverride', { width: 1280, height: 720, deviceScaleFactor: 1.5, mobile: false });
for (const look of ['light', 'dark']) for (const [name, messages] of Object.entries(states)) {
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'prefers-color-scheme', value: look }] });
  await send('Page.navigate', { url: `https://first-screen.invalid/index.html?${name}-${look}` });
  for (let left = 300; !(await run(`location.search === '?${name}-${look}' && document.querySelector('.frame') !== null`)); left--) { if (!left) throw new Error('The page never came: ' + name); await new Promise(r => setTimeout(r, 20)); }
  await run(`${JSON.stringify([{ t: 'theme', v: 1, id: 'clay.' + look, dark: look === 'dark', contrast: false, values: packs['clay.' + look] }, ...messages])}.forEach(say)`);
  await run('document.fonts.ready.then(() => new Promise(done => setTimeout(() => done(true), 400)))');
  const cut = await run(`[...document.querySelectorAll('th,td,button,p,h1,h2')].filter(e => e.offsetWidth && e.scrollWidth > e.clientWidth + 1).map(e => e.tagName + ':' + e.textContent.slice(0, 40))`);
  console.log(name, look, cut.length ? 'cut: ' + cut.join(' | ') : 'nothing cut');
  writeFileSync(join(import.meta.dirname, 'shots', `${name}-${look}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
}
socket.close(); edge.kill();
