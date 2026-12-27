// Draws the cursor and the selection of the page's table in the four looks and a Windows contrast theme, by real keys.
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
// A hidden Edge has no contrast theme on, so the one system colour the page names itself is put in by hand.
const server = createServer((asked, answer) => {
  const name = asked.url === '/' ? 'index.html' : asked.url.slice(1);
  if (!['index.html', 'main.js', 'main.css'].includes(name)) return answer.writeHead(404).end();
  answer.writeHead(200, { 'content-type': types[extname(name)] }).end(name === 'main.css' ? readFileSync(join(built, name), 'utf8').replace(/\bhighlighttext\b/gi, night.HighlightText) : readFileSync(join(built, name)));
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

  await send('Page.addScriptToEvaluateOnNewDocument', { source: `(${webview})()` });
  const open = async (width, height, theme) => {
    await size(width, height);
    await send('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/` });
    for (let tries = 0; !await run('typeof say === "function" && !!document.getElementById("words")'); tries++) { if (tries > 100) throw new Error('The page did not come.'); await later(20); }
    await run(`say(${JSON.stringify(theme)})`);
  };
  const keys = { Down: ['ArrowDown', 40], Right: ['ArrowRight', 39] };
  const press = async (name, shift) => { const [key, code] = keys[name]; for (const type of ['rawKeyDown', 'keyUp']) await send('Input.dispatchKeyEvent', { type, key, code: key, windowsVirtualKeyCode: code, modifiers: shift ? 8 : 0 }); };
  // A refused cell with its reason under the table, a warning's row, a range over a fault and an inherited value, and the new-row line.
  const states = [['a refused value', [['Down', 4], ['Right', 5]]], ['a warning', [['Down', 6], ['Right', 1]]], ['a range', [['Down', 4], ['Right', 2], ['Down', 4, true], ['Right', 3, true]]], ['the new-row line', [['Down', 13]]]];
  const pictures = [];
  for (const theme of looks) {
    for (const [state, moves] of states) {
      await open(840, 560, theme);
      await run(`say(${JSON.stringify(piles)}); document.querySelector('[role="grid"]').focus();`);
      for (const [key, count, shift] of moves) for (let each = 0; each < count; each++) await press(key, shift);
      await later(150);
      pictures.push([`${theme.id}: ${state}`, 840, await shot()]);
    }
  }

  // All pictures on one sheet.
  const sheet = `<!doctype html><meta charset="utf-8"><style>body{margin:16px;background:#cfd6d4;font:14px "Segoe UI"}figure{margin:0 0 18px;display:inline-block;vertical-align:top;margin-right:16px}figcaption{margin-bottom:4px;font-weight:600}img{display:block}</style>
    ${pictures.map(([name, width, data]) => `<figure><figcaption>${name}</figcaption><img src="${data}" style="width:${width}px"></figure>`).join('')}`;
  const file = join(built, 'sheet.html');
  writeFileSync(file, sheet);
  await size(1760, 900);
  await send('Page.navigate', { url: pathToFileURL(file).href });
  await later(500);
  await size(1760, await run('document.documentElement.scrollHeight'));
  writeFileSync(join(here, 'cursor.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
} finally {
  edge.kill();
  server.close();
}
