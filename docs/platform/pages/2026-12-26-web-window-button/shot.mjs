import { spawn } from 'node:child_process'; import { readFileSync, writeFileSync, mkdtempSync } from 'node:fs'; import { tmpdir } from 'node:os'; import { join } from 'node:path'; import { pathToFileURL } from 'node:url';
// Draws the frame's buttons beside the built ones in the four looks, in a hidden Edge.
// usage: node shot.mjs <a folder that holds frame.css, looks.css and button.css> <the drawn frame's index.html>
const here = process.argv[2], page = process.argv[3], rd = f => readFileSync(join(here, f), 'utf8');
const src = readFileSync(page, 'utf8'), line = src.split('\n').find(l => l.startsWith('const PACKS=')); const PACKS = JSON.parse(line.slice(12).trim().replace(/;$/, ''));
const back = '<svg class="i" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="m15 18-6-6 6-6"/></svg>';
const rows = [['page', '', 'Check again', 'btn'], ['main', 'main', 'Calculate', 'btn main'], ['quiet', 'quiet', 'Close', 'btn quiet'], ['add', 'add', 'Add pile', 'btn add'], ['icon', 'icon', back, 'ib'], ['plain', 'plain', 'Export', 'tb']];
const states = ['rest', 'hover', 'off'];
const cell = (cls, k, w, st, who) => `<td><button id="${who}-${k}-${st}" class="${cls}" ${who === 'mine' ? `data-kind="${k === 'page' ? '' : k}"` : ''} ${st === 'off' ? 'aria-disabled="true"' : ''} ${k === 'icon' ? 'aria-label="Back"' : ''}>${w}</button></td>`;
const down = back.replace('m15 18-6-6 6-6', 'm6 9 6 6 6-6');
const split = who => `<tr>${states.map(s => `<td><span id="${who}-split-${s}" class="${who === 'mine' ? 'button-split' : 'split'}" style="display:inline-flex;margin:0"><button id="${who}-half1-${s}" ${who === 'mine' ? 'class="button" data-kind="plain"' : ''}>Export PDF</button><button id="${who}-half2-${s}" ${who === 'mine' ? 'class="button" data-kind="plain"' : ''} ${s === 'off' ? 'aria-expanded="true"' : ''}>${down}</button></span></td>`).join('')}</tr>`;
const doc = look => { const [l, m] = look.split('.'); return `<!doctype html><html data-theme="${look.replace('mint', 'supabase')}" style="${PACKS[look]};color-scheme:${m}"><meta charset="utf-8"><style>${rd('frame.css')}</style><style>${rd('looks.css')}${rd('button.css')}
*,*::before,*::after{transition:none!important} html,body{margin:0;background:var(--color-background);color:var(--color-foreground);font:14px/20px "Segoe UI"} .win{display:block;width:auto;height:auto;border:0;padding:0;box-shadow:none;border-radius:0} td{padding:6px 10px} .btn.add{margin-left:0!important} h4{margin:8px 10px 0}</style>
<h4>${look}</h4><table><tr><td><b>Drawn</b>${''}<div class="win" data-look="${l}" data-mode="${m}"><table>${rows.map(([k, , w, c]) => `<tr>${states.map(s => cell(c, k, w, s, 'drawn')).join('')}</tr>`).join('')}${split('drawn')}</table></div></td><td><b>Built</b><div><table>${rows.map(([k, , w]) => `<tr>${states.map(s => cell('button', k, w, s, 'mine')).join('')}</tr>`).join('')}${split('mine')}</table></div></td></tr></table>`; };
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'b23-')), 'about:blank']);
const url = await new Promise(r => edge.stderr.on('data', d => { const m = /ws:\S+/.exec(d); if (m) r(m[0]); })); const ws = new WebSocket(url); await new Promise(r => ws.onopen = r); let id = 0, session; const wait = {};
ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) m.error ? wait[m.id][1](new Error(JSON.stringify(m.error))) : wait[m.id][0](m.result); };
const send = (method, params = {}) => new Promise((a, b) => { wait[++id] = [a, b]; ws.send(JSON.stringify({ id, method, params, sessionId: session })); });
const { targetId } = await send('Target.createTarget', { url: 'about:blank' }); ({ sessionId: session } = await send('Target.attachToTarget', { targetId, flatten: true })); for (const d of ['Page', 'DOM', 'CSS', 'Runtime']) await send(d + '.enable');
await send('Emulation.setDeviceMetricsOverride', { width: 1000, height: 380, deviceScaleFactor: 2, mobile: false });
const boxes = {};
for (const look of Object.keys(PACKS)) { const f = join(here, look + '.html'); writeFileSync(f, doc(look)); await send('Page.navigate', { url: pathToFileURL(f).href }); await new Promise(r => setTimeout(r, 700));
  const { root } = await send('DOM.getDocument'); const { nodeIds } = await send('DOM.querySelectorAll', { nodeId: root.nodeId, selector: 'button[id$=hover]:not([id*=half2]),button[id$=off]:not([id*=half])' }); for (const nodeId of nodeIds) await send('CSS.forcePseudoState', { nodeId, forcedPseudoClasses: ['hover'] });
  boxes[look] = JSON.parse((await send('Runtime.evaluate', { expression: `JSON.stringify([...document.querySelectorAll('button')].map(b=>{const r=b.getBoundingClientRect();return [b.id,r.x,r.y,r.width,r.height]}))`, returnByValue: true })).result.value);
  writeFileSync(join(here, look + '.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64')); }
writeFileSync(join(here, 'boxes.json'), JSON.stringify(boxes)); edge.kill(); process.exit(0);
