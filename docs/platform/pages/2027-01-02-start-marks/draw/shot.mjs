// Takes the pictures of the first screen: the window's own built page, sent the messages of states.mjs, in headless Edge.
// usage, from the repository's root, with Node 22 or later: node docs/stationx/pages/2027-01-02-first-screen/shot.mjs
// packs.json holds each look's variables, as PackVariables.Of gives them.
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { shots } from './states.mjs';

const built = join(import.meta.dirname, process.env.MOCK_PAGE), packs = JSON.parse(readFileSync(join(import.meta.dirname, 'packs.json'), 'utf8').replace(/^\uFEFF/, ''));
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

for (const [name, look, messages, width = 820, height = 520] of shots.filter(([n]) => new RegExp(process.env.ONLY ?? '').test(n))) {
  const dark = look.endsWith('dark');
  await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1.5, mobile: false });
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }, { name: 'prefers-color-scheme', value: dark ? 'dark' : 'light' }] });
  await send('Page.navigate', { url: `https://first-screen.invalid/index.html?${name}` });
  for (let left = 300; !(await run(`location.search === '?${name}' && document.querySelector('.frame') !== null`)); left--) { if (!left) throw new Error('The page never came: ' + name); await new Promise(r => setTimeout(r, 20)); }
  await run(`${JSON.stringify([{ t: 'theme', v: 1, id: look, dark, contrast: false, values: packs[look] }, ...messages])}.forEach(say)`);
  await run(`(document.querySelector('.start-box input') ?? document.querySelector('.empty [data-kind=main]'))?.focus()`);
  await run('document.fonts.ready.then(() => new Promise(done => setTimeout(() => done(true), 250)))');
  const report = await run(`(() => { const e = document.querySelector('.empty'), cut = [...document.querySelectorAll('button,p,h1,h2,h3,small,.fade')].filter(x => x.offsetWidth && x.scrollWidth > x.clientWidth + 1).map(x => x.textContent.slice(0, 40)); return [e ? 'scroll ' + (e.scrollHeight - e.clientHeight) : 'NO START', cut.length ? 'cut: ' + cut.join(' | ') : ''].join(' '); })()`);
  const more = await run(`(() => {
    const rgb = c => { const x = new OffscreenCanvas(1, 1).getContext('2d'); x.fillStyle = c; x.fillRect(0, 0, 1, 1); const d = x.getImageData(0, 0, 1, 1).data; return [d[0], d[1], d[2], d[3] / 255]; };
    const lum = c => { const [r, g, b] = c.map(v => { v /= 255; return v <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4; }); return .2126 * r + .7152 * g + .0722 * b; };
    const ground = e => { for (; e; e = e.parentElement) { const c = rgb(getComputedStyle(e).backgroundColor); if (c[3] === 1) return c; } return [255, 255, 255, 1]; };
    let low = [99, ''];
    for (const e of document.querySelectorAll('.empty *')) { if (e.closest('[data-kind=main]') || ![...e.childNodes].some(n => n.nodeType === 3 && n.textContent.trim()) || !e.offsetWidth) continue;
      const a = lum(rgb(getComputedStyle(e).color).slice(0, 3)), b = lum(ground(e).slice(0, 3)), r = (Math.max(a, b) + .05) / (Math.min(a, b) + .05); if (r < low[0]) low = [r, e.textContent.slice(0, 25)]; }
    return 'name at ' + Math.round(document.querySelector('.empty h2')?.getBoundingClientRect().top ?? 0) + ', lowest contrast ' + low[0].toFixed(2) + ' (' + low[1] + '), focus ' + (document.activeElement.textContent || document.activeElement.placeholder);
  })()`);
  console.log(name, report, '|', more);
  writeFileSync(join(import.meta.dirname, 'shots', `${name}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
}
socket.close(); edge.kill(); process.exit(0);
