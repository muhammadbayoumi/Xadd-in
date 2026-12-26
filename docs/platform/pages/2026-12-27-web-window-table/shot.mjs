// Draws the page's table in the four looks and a Windows contrast theme, at two sizes, beside concept v26's own, and times it.
// usage: node shot.mjs [msedge.exe]
// The page is built from its sources into a folder of the computer's temp, and served from this computer alone. Colours are
// Oxygen's packs as the drawn frame holds them. The piles are made up.
import { execFileSync, spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { dirname, extname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url)), repository = join(here, '..', '..', '..', '..');
const app = join(repository, 'platform', 'mbi.window.web', 'app'), built = mkdtempSync(join(tmpdir(), 'web-table-'));
execFileSync(process.execPath, [join(app, 'build.mjs'), built]);
const types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css' };
const server = createServer((asked, answer) => {
  const name = asked.url === '/' ? 'index.html' : asked.url.slice(1);
  if (!['index.html', 'main.js', 'main.css'].includes(name)) return answer.writeHead(404).end();
  answer.writeHead(200, { 'content-type': types[extname(name)] }).end(readFileSync(join(built, name)));
});
await new Promise((ready) => server.listen(0, '127.0.0.1', ready));

const line = readFileSync(join(repository, 'docs', 'platform', 'pages', '2026-12-26-web-window-frame', 'index.html'), 'utf8').split('\n').find((text) => text.startsWith('const PACKS='));
const packs = JSON.parse(line.slice('const PACKS='.length).trim().replace(/;$/, ''));
const values = (css) => Object.fromEntries(css.split(';').filter(Boolean).map((each) => [each.slice(0, each.indexOf(':')), each.slice(each.indexOf(':') + 1)]));
const roles = [...readFileSync(join(repository, 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs'), 'utf8').matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)]
  .map(([, role, name]) => ['--color-' + role.replace(/(?<!^)([A-Z])|(?<=[a-z])(\d)/g, '-$1$2').toLowerCase(), name]);
// "Night sky" of Windows 11, hc2.theme.
const night = { Canvas: '#000000', CanvasText: '#ffffff', GrayText: '#a6a6a6', Highlight: '#d6b4fd', HighlightText: '#2b2b2b', LinkText: '#8080ff' };
const looks = [['clay.light', packs['clay.light']], ['clay.dark', packs['clay.dark']], ['supabase.light', packs['mint.light']], ['supabase.dark', packs['mint.dark']], ['contrast', null]]
  .map(([id, css]) => ({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: css === null, values: css ? values(css) : Object.fromEntries(roles.map(([role, name]) => [role, night[name]])) }));

const columns = [['Pile', 'left'], ['Type', 'left'], ['Pile cap', 'left'], ['Easting', 'right', 'm'], ['Northing', 'right', 'm'], ['Cut-off', 'right', 'm'], ['Toe', 'right', 'm'], ['Length', 'right', 'm', 'derived']]
  .map(([name, side, unit, kind = 'typed']) => ({ name, title: unit ? `${name} (${unit})` : name, side, kind, ...(kind === 'derived' && { says: 'Cut-off less toe.' }) }));
const text = (number) => number.toFixed(3);
const rows = Array.from({ length: 13 }, (_, index) => ({ id: index + 1, texts: [`P-${String(index + 1).padStart(2, '0')}`, index % 3 ? 'T1' : 'T2', `PC-0${1 + (index >> 2)}`, text(512340.12 + index * 2.4), text(2731180.6 + (index % 4) * 2.4), '98.450', text(73.45 - (index % 3)), text(25 + (index % 3))] }));
Object.assign(rows[2], { more: [{ at: 5, state: 'waiting' }] });
Object.assign(rows[4], { texts: rows[4].texts.with(5, '98,45x'), more: [{ at: 5, side: 'left', state: 'refused', reason: "Cut-off needs a number, not the text '98,45x'.", held: '98.45' }] });
Object.assign(rows[6], { more: [{ at: 1, mark: 'warning', note: 'Warning: T2 has no spiral.' }] });
Object.assign(rows[8], { texts: rows[8].texts.with(2, 'PC-01'), more: [{ at: 2, open: '', kind: 'inherited', says: 'The type\'s cap.' }] });
const piles = { t: 'table', v: 1, page: 'piles', tables: ['piles'], id: 'piles', last: 0, head: { caption: 'Piles', add: 'Add pile', newRow: 'New pile', empty: 'No piles yet.', numbered: true, columns }, rows };

function webview() {
  const port = new EventTarget();
  port.postMessage = () => {};
  window.chrome = { webview: port };
  window.say = (message) => port.dispatchEvent(new MessageEvent('message', { data: message }));
}

const edge = spawn(process.argv[2] ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--remote-debugging-port=0', '--no-first-run', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'web-table-edge-')), 'about:blank']);
try {
  const address = await new Promise((found) => edge.stderr.on('data', (data) => { const at = /ws:\S+/.exec(data); if (at) found(at[0]); }));
  const socket = new WebSocket(address);
  await new Promise((ready) => { socket.onopen = ready; });
  const asked = new Map();
  let id = 0, sessionId;
  socket.onmessage = ({ data }) => { const said = JSON.parse(data), wait = asked.get(said.id); if (wait) said.error ? wait[1](new Error(said.error.message)) : wait[0](said.result); };
  const send = (method, params = {}) => new Promise((...wait) => { asked.set(++id, wait); socket.send(JSON.stringify({ id, method, params, sessionId })); });
  const run = async (expression) => {
    const { result, exceptionDetails } = await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
    return result.value;
  };
  const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
  ({ sessionId } = await send('Target.attachToTarget', { targetId, flatten: true }));
  await send('Page.enable');
  const later = (time) => new Promise((done) => setTimeout(done, time));
  const shot = async (width, height, clip) => 'data:image/png;base64,' + (await send('Page.captureScreenshot', { format: 'png', ...(clip && { clip: { ...clip, scale: 1 } }) })).data;
  const size = (width, height) => send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1.25, mobile: false });

  // Concept v26 first: its Piles page as it opens, before the page's own script is put in.
  await size(1400, 900);
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: 'light' }] });
  await send('Page.navigate', { url: pathToFileURL(join(repository, 'docs', 'rebarx', 'pages', '2026-12-16-piles-module-concept-v26', 'v26.html')).href });
  await later(1200);
  const v26 = await run(`(() => { const show = [...document.querySelectorAll('button, a, [role=treeitem], .it')].find((each) => /^\\s*Piles/.test(each.textContent)); show?.click(); return new Promise((done) => setTimeout(() => {
    const table = [...document.querySelectorAll('.tbl')].find((each) => each.offsetWidth > 300 && /Easting|X/.test(each.textContent)); if (!table) return done(null); table.scrollIntoView({ block: 'center' }); const { x, y, width, height } = table.getBoundingClientRect(); done({ x, y, width, height: Math.min(height, 420) }); }, 500)); })()`);
  const concept = v26 && await shot(0, 0, v26);

  await send('Page.addScriptToEvaluateOnNewDocument', { source: `(${webview})()` });
  const open = async (width, height, theme) => {
    await size(width, height);
    await send('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/` });
    for (let tries = 0; !await run('typeof say === "function" && !!document.getElementById("words")'); tries++) { if (tries > 100) throw new Error('The page did not come.'); await later(20); }
    await run(`say(${JSON.stringify(theme)})`);
  };
  const pictures = [];
  for (const theme of looks) {
    for (const [width, height] of [[1100, 640], [600, 400]]) {
      await open(width, height, theme);
      await run(`say(${JSON.stringify(piles)}); ${width === 600 ? "document.querySelector('.table-card').scrollLeft = 160;" : ''}`);
      await later(150);
      pictures.push([`${theme.id}, ${width} × ${height}`, width, await shot()]);
    }
  }

  // How long a big table takes: from the message to the page being laid out, and an answer that marks 2,000 cells.
  await open(1100, 640, looks[0]);
  const time = await run(`(async () => {
    const wide = Array.from({ length: 12 }, (_, at) => ({ name: 'C' + at, title: 'Column ' + at, side: at ? 'right' : 'left', kind: 'typed' }));
    const table = (turn) => ({ t: 'table', v: 1, page: 'big', tables: ['big'], id: 'big', last: 0, head: { caption: 'Big', newRow: 'New', empty: 'None', columns: wide },
      rows: Array.from({ length: 1000 }, (_, row) => ({ id: row + 1, texts: wide.map((_, at) => at ? (row * 7.31 + at + turn / 10).toFixed(3) : 'P-' + row + '-' + turn) })) });
    const took = async (what) => { await new Promise(requestAnimationFrame); const start = performance.now(); what(); document.body.offsetHeight; return performance.now() - start; };
    const whole = [], marks = [];
    for (let turn = 0; turn < 12; turn++) whole.push(await took(() => say(table(turn))));
    for (let turn = 0; turn < 12; turn++) { const cells = Array.from({ length: 2000 }, (_, index) => ({ row: 1 + index % 1000, at: 1 + (index >> 9) % 11, text: (index + turn).toFixed(2), mark: 'warning', note: 'Warning: made up.' })); marks.push(await took(() => say({ t: 'rows', v: 1, id: 'big', cells }))); }
    const middle = (times) => { const sorted = times.slice(2).sort((a, b) => a - b); return sorted[sorted.length >> 1].toFixed(1) + ' ms (worst ' + sorted.at(-1).toFixed(1) + ')'; };
    return 'whole table of 1,000 rows and 12 columns: ' + middle(whole) + '; 2,000 marked cells: ' + middle(marks);
  })()`);
  console.log(time);

  // All pictures on one sheet.
  const sheet = `<!doctype html><meta charset="utf-8"><style>body{margin:16px;background:#cfd6d4;font:14px "Segoe UI"}figure{margin:0 0 18px;display:inline-block;vertical-align:top;margin-right:16px}figcaption{margin-bottom:4px;font-weight:600}img{display:block}</style>
    ${concept ? `<figure><figcaption>Concept v26, its Piles page, Clay light</figcaption><img src="${concept}" style="width:${v26.width}px"></figure><br>` : ''}
    ${pictures.map(([name, width, data]) => `<figure><figcaption>${name}</figcaption><img src="${data}" style="width:${width}px"></figure>`).join('')}`;
  const file = join(built, 'sheet.html');
  writeFileSync(file, sheet);
  await size(1760, 900);
  await send('Page.navigate', { url: pathToFileURL(file).href });
  await later(500);
  await size(1760, await run('document.documentElement.scrollHeight'));
  writeFileSync(join(here, 'table.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  // Two looks close to, for the signs, the edges and the lines.
  console.log(concept ? 'v26 found' : 'v26 not found');
} finally {
  edge.kill();
  server.close();
}
