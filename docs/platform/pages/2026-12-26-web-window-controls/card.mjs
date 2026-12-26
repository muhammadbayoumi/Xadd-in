// Draws the card that asks beside the drawn frame's, in the four looks and in a contrast theme, in a hidden Edge. It prints where
// the two differ, and the contrast of the words.
// usage: node card.mjs <a folder for the pictures>, from this folder of the repository
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const out = process.argv[2], root = join(import.meta.dirname, '..', '..', '..', '..'), frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame');
const read = (file) => readFileSync(file, 'utf8'), source = (file) => read(join(root, 'platform', 'mbi.window.web', 'app', 'src', file));
const PACKS = JSON.parse(read(join(frame, 'index.html')).split('\n').find((each) => each.startsWith('const PACKS=')).slice(12).trim().replace(/;$/, ''));
const role = (name) => '--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase();
const contrast = [...read(join(root, 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs')).matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)].map(([, name, value]) => `${role(name)}:${value}`).join(';');
const card = (id, title, message, answers) => `<dialog open class="card" id="${id}" role="alertdialog"><h2 dir="auto">${title}</h2><div class="card-message" dir="auto">${message}</div><div class="card-answers">${answers.map(([words, kind]) => `<button class="button" data-kind="${kind}">${words}</button>`).join('')}</div></dialog>`;
const drawn = (look) => `<div id="drawn"><div class="win" data-look="${look.split('.')[0]}" data-mode="${look.split('.')[1]}"><div class="card"><h2>Save changes to Tower A?</h2><p>Your changes are lost if you close it without saving.</p><div class="ends"><button class="btn quiet">Cancel</button><button class="btn">Don't save</button><button class="btn main">Save</button></div></div></div></div>`;
const page = (look) => `<!doctype html><html data-theme="${look.replace('mint', 'supabase')}" style="forced-color-adjust:none;${look === 'contrast' ? contrast : PACKS[look]};color-scheme:${look.endsWith('dark') ? 'dark' : 'light'}"><meta charset="utf-8">
<style>${source('looks.css')} ${source('looks/card.css')} ${source('controls/button.css')}</style><style>@scope (#built) { ${source('controls/card.css')} }</style>${look === 'contrast' ? '' : `<style>@scope (#drawn) { ${read(join(frame, 'frame.css'))} }</style>`}
<style>*{transition:none!important;animation:none!important} html,body{margin:0;background:var(--color-background);color:var(--color-foreground);font:14px/20px "Segoe UI"} .stage{position:relative;display:grid;grid-template-columns:repeat(2,1fr);gap:18px 0;justify-items:center;padding:14px;background:linear-gradient(rgb(0 0 0 / .4),rgb(0 0 0 / .4)) var(--color-background)}
.stage>#built{display:contents} .card[open]{position:static!important;margin:0!important} .win{display:block!important;width:440px!important;overflow:visible!important;height:auto!important;border:0!important;background:none!important} b{color:#fff}</style>
<div class="stage"><b>${look === 'contrast' ? 'A Windows contrast theme' : look + ', drawn'}</b><b>Built</b>${look === 'contrast' ? '<span></span>' : drawn(look)}<div id="built">
${card('save', 'Save changes to Tower A?', 'Your changes are lost if you close it without saving.', [['Cancel', 'quiet'], ["Don't save", ''], ['Save', 'main']])}
${card('delete', 'Delete pile type P1?', '24 piles use it. They stay, with no type.', [['Cancel', 'quiet'], ['Delete', 'danger']])}
${card('arabic', 'حفظ التغييرات في Tower A؟', 'لو قفلت من غير حفظ، التغييرات هتضيع.', [['Cancel', 'quiet'], ["Don't save", ''], ['Save', 'main']])}</div></div>`;
const measure = `(() => { const ink = document.createElement('canvas').getContext('2d', { willReadFrequently: true }), over = (colour, ground) => { ink.fillStyle = 'rgb(' + ground + ')'; ink.fillRect(0, 0, 1, 1); ink.fillStyle = colour; ink.fillRect(0, 0, 1, 1); return [...ink.getImageData(0, 0, 1, 1).data].slice(0, 3); };
  const light = (c) => { const f = c.map((v) => (v /= 255) <= .04045 ? v / 12.92 : ((v + .055) / 1.055) ** 2.4); return .2126 * f[0] + .7152 * f[1] + .0722 * f[2]; };
  const words = [];
  for (const card of document.querySelectorAll('#save, #delete')) { const base = over(getComputedStyle(document.documentElement).getPropertyValue('--color-background') || 'white', [255, 255, 255]), ground = over(getComputedStyle(card).backgroundColor, base);
    for (const part of card.querySelectorAll('h2, .card-message, button')) { const seen = getComputedStyle(part), fill = part.dataset.kind === 'main' ? getComputedStyle(part, '::before').backgroundColor : seen.backgroundColor, on = over(fill, ground), a = light(over(seen.color, on)), b = light(on);
      words.push(part.textContent.slice(0, 12) + ' ' + ((Math.max(a, b) + .05) / (Math.min(a, b) + .05)).toFixed(2)); } }
  const old = document.querySelector('#drawn .card'), now = document.getElementById('save'), see = (card) => { const at = card.getBoundingClientRect(); return [card, ...card.querySelectorAll('h2, p, .card-message, button')].flatMap((part) => { const box = part.getBoundingClientRect(), look = getComputedStyle(part); return part === card ? ['card ' + [box.width, box.height, look.backgroundColor, look.borderTopLeftRadius]]
    : [part.textContent.slice(0, 10) + ' ' + (part.matches('button') ? [Math.round(box.left - at.left), Math.round(box.top - at.top), Math.round(box.width), box.height] : (() => { const range = document.createRange(); range.selectNodeContents(part); const text = range.getBoundingClientRect(); return [Math.round(text.left - at.left), Math.round(text.top - at.top), look.color, look.fontSize]; })())]; }); };
  const a = old ? see(old) : [], b = see(now); return JSON.stringify({ differs: a.filter((each, at) => each !== b[at]).map((each) => each + ' -> ' + b[a.indexOf(each)]), words }); })()`;
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'card-')), 'about:blank']);
const address = await new Promise((resolve) => edge.stderr.on('data', (data) => { const found = /ws:\S+/.exec(data); if (found) resolve(found[0]); }));
const socket = new WebSocket(address);
await new Promise((resolve) => { socket.onopen = resolve; });
let id = 0, session;
const waiting = {};
socket.onmessage = ({ data }) => { const answer = JSON.parse(data); if (answer.id) (answer.error ? waiting[answer.id][1](new Error(JSON.stringify(answer.error))) : waiting[answer.id][0](answer.result)); };
const send = (method, params = {}) => new Promise((resolve, reject) => { waiting[++id] = [resolve, reject]; socket.send(JSON.stringify({ id, method, params, sessionId: session })); });
const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true }));
await send('Page.enable');
await send('Emulation.setDeviceMetricsOverride', { width: 940, height: 420, deviceScaleFactor: 2, mobile: false });
for (const look of [...Object.keys(PACKS), 'contrast']) {
  const file = join(out, `card-${look}.html`);
  writeFileSync(file, page(look));
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'forced-colors', value: look === 'contrast' ? 'active' : 'none' }, { name: 'prefers-color-scheme', value: look === 'contrast' ? 'dark' : 'light' }] });
  await send('Page.navigate', { url: pathToFileURL(file).href });
  await new Promise((resolve) => setTimeout(resolve, 700));
  const { result, exceptionDetails } = await send('Runtime.evaluate', { expression: measure, returnByValue: true });
  console.log(look, exceptionDetails ? exceptionDetails.exception.description : JSON.parse(result.value));
  writeFileSync(join(out, `card-${look}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
}
edge.kill();
process.exit(0);
