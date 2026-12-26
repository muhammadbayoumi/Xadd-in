// Run with Node from the repository root. One page in a private headless Edge profile.
// The sample markup, Oxygen packs and styles come from the same files as the tests and the frame.
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { fileURLToPath, pathToFileURL } from 'node:url';

const read = path => readFileSync(path, 'utf8');
const folder = mkdtempSync(join(tmpdir(), 'small-controls-'));
const source = 'platform/mbi.window.web/app/src/';
const frame = read('docs/platform/pages/2026-12-26-web-window-frame/index.html');
const packs = JSON.parse(frame.match(/^const PACKS=(.*?);?\r?$/m)[1]);
const fixture = read('tests/Web.Tests/js/small-controls.html');
const css = [...fixture.matchAll(/href="\/source\/(.+?)"/g)].map(m => read(source + m[1])).join('\n');
const states = ['Rest', 'Hover', 'Pressed', 'Focus', 'Inactive'];
const icons = fixture.match(/<div class="choice"[^>]+aria-label="Theme">[\s\S]*?<\/div>/)[0];
const words = fixture.match(/<div class="choice"[^>]+aria-label="Width">[\s\S]*?<\/div>/)[0];
const tabs = fixture.match(/<div class="tabs"[\s\S]*?<\/div>/)[0].replace(/<button[^>]*>More<\/button>/, '');
const rows = [
  ['Switch', '<button role="switch" class="switch" aria-checked="true">Motion</button>'],
  ['Switch off', '<button role="switch" class="switch" aria-checked="false">Motion</button>'],
  ['Check box', '<button role="checkbox" class="checkbox" aria-checked="true">Labels</button>'],
  ['Unchecked', '<button role="checkbox" class="checkbox" aria-checked="false">Labels</button>'],
  ['Mixed', '<button role="checkbox" class="checkbox" aria-checked="mixed">Labels</button>'],
  ['Theme', icons], ['Width', words], ['Tabs', tabs],
  ['Count', '<button class="button" data-kind="plain">Issues <span class="count-badge">99+</span></button>'],
];
const width = 788, height = 498;
function card(look) {
  const [family, mode] = look.split('.');
  const name = family === 'mint' ? 'Mint' : 'Clay';
  const title = mode === 'light' ? 'Light' : 'Dark';
  return `<!doctype html><html lang="en" data-theme="${look.replace('mint', 'supabase')}" style="${packs[look]}; color-scheme:${mode}">
    <meta charset="utf-8"><style>${css}
    * { transition:none!important }
    body { margin:0; padding:18px 22px; background:var(--color-background); color:var(--color-foreground); font:14px/20px "Segoe UI",sans-serif }
    header { display:flex; align-items:center; gap:10px; margin-bottom:12px; font-weight:600; font-size:18px; line-height:26px }
    header::before { content:""; width:10px; height:10px; background:var(--color-brand-default); border-radius:50% }
    header span { font-size:14px; color:var(--color-muted-foreground); font-weight:400 }
    table { width:100%; table-layout:fixed; border-collapse:collapse; text-align:center }
    th,td { padding:0; height:42px; border-block-start:1px solid var(--color-border) }
    th { font-weight:400; text-align:left; width:96px }
    thead td,thead th { font-size:12px; color:var(--color-muted-foreground); font-weight:600; height:26px; border:0 }
    </style><header>${name} <span>${title}</span></header><table>
    <thead><tr><th>Control</th>${states.map(s => '<td>' + s + '</td>').join('')}</tr></thead>
    ${rows.map(([label, markup]) => '<tr><th>' + label + '</th>' + states.map(state => {
      const html = markup.replace(/ (id|aria-controls)="[^"]*"/g, '');
      return '<td data-state="' + state + '">' + (state === 'Inactive' ? html.replaceAll('<button', '<button aria-disabled="true"') : html) + '</td>';
    }).join('') + '</tr>').join('')}</table></html>`;
}

const looks = ['clay.light', 'clay.dark', 'mint.light', 'mint.dark'];
for (const look of looks) writeFileSync(join(folder, look + '.html'), card(look));
const page = join(folder, 'controls.html');
writeFileSync(page, '<!doctype html><style>body{display:grid;grid-template-columns:1fr 1fr;margin:0}iframe{display:block;border:none}</style>' +
  looks.map(look => `<iframe src="${look}.html" width="${width}" height="${height}"></iframe>`).join(''));
const edge = spawn(join(process.env['ProgramFiles(x86)'], 'Microsoft/Edge/Application/msedge.exe'),
  ['--headless=new', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + join(folder, 'profile'), 'about:blank'],
  { windowsHide: true });
const address = await new Promise(resolve => edge.stderr.on('data', data => {
  const found = /ws:\S+/.exec(data);
  if (found) resolve(found[0]);
}));
const ws = new WebSocket(address);
await new Promise(resolve => ws.onopen = resolve);
const waiting = new Map();
let index = 0, sessionId;
ws.onmessage = ({ data }) => {
  const { id, error, result } = JSON.parse(data);
  if (!waiting.has(id)) return;
  const { resolve, reject } = waiting.get(id);
  waiting.delete(id);
  if (error) reject(new Error(error.message));
  else resolve(result);
};
function send(method, params = {}) {
  return new Promise((resolve, reject) => {
    waiting.set(++index, { resolve, reject });
    ws.send(JSON.stringify({ sessionId, id: index, method, params }));
  });
}
try {
  const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
  ({ sessionId } = await send('Target.attachToTarget', { targetId, flatten: true }));
  for (const name of ['Page', 'DOM', 'CSS']) await send(name + '.enable');
  await send('Emulation.setDeviceMetricsOverride', { width: width * 2, height: height * 2, deviceScaleFactor: 1, mobile: false });
  const loaded = new Promise(resolve => ws.addEventListener('message', e => {
    if (JSON.parse(e.data).method === 'Page.loadEventFired') resolve();
  }));
  await send('Page.navigate', { url: pathToFileURL(page).href });
  await loaded;
  const { root } = await send('DOM.getDocument', { depth: -1, pierce: true });
  const docs = root.children.find(n => n.nodeName === 'HTML').children.find(n => n.nodeName === 'BODY').children;
  if (docs.length !== looks.length) throw new Error('Missing a look');
  for (const doc of docs) {
    for (const [state, forcedPseudoClasses] of Object.entries({ Hover: ['hover'], Pressed: ['hover', 'active'], Focus: ['focus', 'focus-visible'] })) {
      const selector = `td[data-state="${state}"] button:not([aria-checked="false"][role="radio"],[aria-selected="false"])`;
      const { nodeIds } = await send('DOM.querySelectorAll', { nodeId: doc.contentDocument.nodeId, selector });
      if (nodeIds.length !== rows.length) throw new Error('Missing a state: ' + state);
      for (const nodeId of nodeIds) await send('CSS.forcePseudoState', { nodeId, forcedPseudoClasses });
    }
  }
  const image = await send('Page.captureScreenshot', { format: 'png' });
  writeFileSync(fileURLToPath(new URL('./small-controls.png', import.meta.url)), Buffer.from(image.data, 'base64'));
} finally {
  await send('Browser.close').catch(() => edge.kill());
  ws.close();
}
