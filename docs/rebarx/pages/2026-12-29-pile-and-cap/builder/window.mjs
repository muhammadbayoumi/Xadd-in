// Copied from ../../2026-12-29-input-grouping/builder/window.mjs (muhammadbayoumi/Xadd-in#2980), which was not on main yet.
// The committed page of the web window (platform/mbi.window.web/page) in headless Edge, fed with a made-up project.
// The arrangements differ only in the messages sent; the page itself is not changed.
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { tmpdir } from 'node:os';
import { dirname, extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

export const here = dirname(fileURLToPath(import.meta.url));
export const repository = join(here, '..', '..', '..', '..', '..');
const js = (name) => import('file:///' + join(repository, 'tests', 'Web.Tests', 'js', name).replaceAll('\\', '/'));
const { full } = await js('frame.data.js');

// Colours: the packs that the page of the drawing colours keeps for each look.
const colours = readFileSync(join(repository, 'docs', 'rebarx', 'pages', '2026-12-29-drawing-colours', 'index.html'), 'utf8');
const line = colours.split('\n').find((text) => text.startsWith('const DATA = '));
const DATA = JSON.parse(line.slice('const DATA = '.length).trim().replace(/;$/, ''));
export const theme = (id) => ({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: false, values: { ...DATA.looks[id].page, ...Object.fromEntries(Object.entries(DATA.looks[id].options.today).map(([role, [value]]) => ['--drawing-' + role, value])) } });
const svgs = [...colours.matchAll(/<svg [^>]*data-most[\s\S]*?<\/svg>/g)].map((found) => found[0].replaceAll('\\"', '"'));
export const elevation = svgs[0];

// The made-up project.
const three = (number) => number.toFixed(3);
export function project(count) {
  const types = [['P1', 1200, 18000, 20], ['P2', 900, 14000, 16], ['P3', 600, 10000, 10]];
  const piles = Array.from({ length: count }, (_, i) => {
    const type = types[i % 5 < 3 ? 0 : i % 5 - 2], cut = -2.5;
    return { name: 'P-' + String(i + 1).padStart(3, '0'), type: type[0], cap: 'PC' + (1 + Math.floor(i / 25) % 12), x: 340.2 + 3.6 * (i % 25), y: 118.45 + 3.6 * Math.floor(i / 25), cut, toe: cut - type[2] / 1000 };
  });
  const caps = Array.from({ length: Math.min(12, Math.ceil(count / 25)) }, (_, i) => ['PC' + (i + 1), String(1500 + 100 * (i % 3))]);
  return { types, piles, caps };
}
const column = (name, unit, side = 'right', kind = 'typed', more = {}) => ({ name, title: unit ? `${name} (${unit})` : name, side, kind, ...more });
const head = (caption, add, columns) => ({ deletes: true, keys: [0], copied: [], ...(caption && { caption }), add: 'Add ' + add, newRow: 'New ' + add, empty: `No ${add}s yet.`, columns });
const table = (id, headOf, rows) => ({ id, head: headOf, rows: rows.map((texts, index) => ({ id: index + 1, ...(Array.isArray(texts) ? { texts } : texts) })) });
export function tablesOf({ types, piles, caps }) {
  const many = (name) => piles.filter((pile) => pile.type === name).length;
  return {
    PileTypes: (caption) => table('PileTypes', head(caption && 'Pile types', 'pile type', [column('Type', '', 'left'), column('Diameter', 'mm'), column('Cover', 'mm'), column('Cage length', 'mm'), column('Pile count', ''), column('Bottom cover', 'mm')]),
      types.map(([name, diameter, cage]) => ({ texts: [name, String(diameter), '75', String(cage), String(many(name)), '75'], more: [2, 4, 5].map((at) => ({ at, open: '', kind: 'inherited', says: at === 4 ? 'Counted from Piles' : 'From Settings' })) }))),
    Piles: (caption) => table('Piles', head(caption && 'Piles', 'pile', [column('Pile', '', 'left'), column('Type', '', 'left', 'typed', { list: types.map((type) => type[0]) }), column('Easting', 'm'), column('Northing', 'm'), column('Cut-off', 'm'), column('Toe', 'm'), column('Cap', '', 'left', 'typed', { list: caps.map((cap) => cap[0]) })]),
      piles.map((pile) => [pile.name, pile.type, three(pile.x), three(pile.y), pile.cut.toFixed(2), pile.toe.toFixed(2), pile.cap])),
    PileCaps: (caption) => table('PileCaps', head(caption && 'Pile caps', 'pile cap', [column('Cap', '', 'left'), column('Thickness', 'mm')]), caps),
    Longitudinal: (caption) => table('LongitudinalZones', head(caption && 'Longitudinal', 'zone', [column('No.', '', 'left'), column('Length', 'mm'), column('From–to', 'mm', 'right', 'derived'), column('Count', ''), column('Bar', 'mm')]), [['1', '10000', '0–10000', '20', '25'], ['2', '8000', '10000–18000', '10', '25']]),
    Spiral: (caption) => table('SpiralZones', head(caption && 'Spiral', 'zone', [column('No.', '', 'left'), column('Length', 'mm'), column('From–to', 'mm', 'right', 'derived'), column('Bar', 'mm'), column('Pitch', 'mm')]), [['1', '3000', '0–3000', '12', '100'], ['2', '15000', '3000–18000', '12', '150']]),
    Rings: (caption) => table('RingZones', head(caption && 'Rings', 'zone', [column('No.', '', 'left'), column('Length', 'mm'), column('From–to', 'mm', 'right', 'derived'), column('Bar', 'mm'), column('Spacing', 'mm')]), [['1', '18000', '0–18000', '20', '2000']]),
  };
}

// The plan, as SceneSvg.cs writes one.
export function plan(piles, chosen) {
  const px = 25.4 / 96, n = (value) => String(Math.round(value * 1000) / 1000), ink = 'var(--drawing-annotation,var(--drawing-ink))';
  const left = Math.min(...piles.map((p) => p.x)) - 5, high = Math.max(...piles.map((p) => p.y)) + 5;
  const width = Math.max(...piles.map((p) => p.x)) + 5 - left, height = high - Math.min(...piles.map((p) => p.y)) + 5;
  const ring = (x, y, r, more) => `<path d="M${n(x - r)} ${n(y)}a${r} ${r} 0 1 0 ${2 * r} 0a${r} ${r} 0 1 0 ${-2 * r} 0Z" ${more}/>`;
  const few = piles.length <= 30;
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${n(width)} ${n(height)}" data-most="20000" data-at="0 0" fill="none" font-family="Segoe UI">` +
    `<path stroke="${ink}" stroke-width="0.25" stroke-dasharray="1.6 1.1" d="M0 0V${n(height)}H${n(width)}"/>` +
    piles.map((p) => { const x = p.x - left, y = high - p.y, on = p.name === chosen; return ring(x, y, few ? 1.1 : 0.9, `stroke="${on ? 'var(--drawing-selection)' : ink}" stroke-width="${on ? 0.7 : 0.25}"`) + ring(x, y, 0.2, `fill="${ink}"`); }).join('') + '</svg>';
}

// ---- The arrangements: what stands in the sidebar, and which tables a page holds.
const cage = ['Longitudinal', 'Spiral', 'Rings'];
const output = [['schedule', 'Bar schedule', 'Output', null], ['drawing', 'Drawing', 'Output', null], ['settings', 'Settings', null, null]];
// today; one: one table at a time, moved between by the arrows; a and b: the tables under each other, caps before and after piles.
export const arrangements = {
  one: { rows: () => [['geometry', 'Geometry', 'Input', null], ['cage', 'Reinforcement', 'Input', null], ...output], pages: { geometry: ['PileTypes', 'Piles', 'PileCaps'], cage } },
  today: { rows: (n) => [['types', 'Pile types', 'Input', n.types], ['cage', 'Cage', 'Input', null], ['piles', 'Piles', 'Input', n.piles], ['caps', 'Pile caps', 'Input', n.caps], ...output], pages: { types: ['PileTypes'], cage, piles: ['Piles'], caps: ['PileCaps'] } },
  a: { rows: () => [['geometry', 'Geometry', 'Input', null], ['cage', 'Reinforcement', 'Input', null], ...output], pages: { geometry: ['PileTypes', 'PileCaps', 'Piles'], cage } },
  b: { rows: () => [['geometry', 'Geometry', 'Input', null], ['cage', 'Reinforcement', 'Input', null], ...output], pages: { geometry: ['PileTypes', 'Piles', 'PileCaps'], cage } },
};

// The product's mark, from LucideIcons.cs.
const mark = ['M2 6.5h14.6', 'M2 10.5h11.6', 'M6.5 2v12.4', 'M11 2v10.6', 'M3 16Q5.4 13.8 7.6 14.8Q9 12 11.6 12.6Q12 9.4 14.4 9Q14.6 6 17.2 5.8Q17 4 18 3H21V21H3Z'].map((d) => ({ tag: 'path', fields: { d } }));
export function messages(of, page, data, { sidebar, pane, look = 'clay.light', drawing, shown, issue }) {
  // shown: the one table in sight, where the page shows one at a time. issue: the table that has a warning.
  const arrangement = arrangements[of], all = arrangement.pages[page], tables = shown ? [shown] : all, made = tablesOf(data);
  const button = (id, press, label, glyph) => ({ id, press, label, glyph, emphasis: 'secondary', on: true, why: null, confirm: null, key: null });
  const counts = { types: String(data.types.length), piles: String(data.piles.length), caps: String(data.caps.length) };
  const frame = structuredClone(full);
  const home = frame.projects[0];
  Object.assign(home, { title: 'Tower A', mark, elements: [{ group: 'rebarx', id: 'piles', title: 'Piles', pages: arrangement.rows(counts).map(([id, title, section, count]) => ({ id, title, section, count })) }] });
  const tabs = [['drawing', 'Drawing'], ['properties', 'Properties'], ['help', 'Help'], ['issues', 'Issues']].map(([id, title]) => ({ id, title }));
  const names = { PileTypes: 'Pile types ' + counts.types, Piles: 'Piles ' + counts.piles, PileCaps: 'Pile caps ' + counts.caps };
  const choice = shown && all !== cage ? { label: 'Table', chosen: names[shown], items: all.map((id) => ({ text: names[id], error: id === issue ? 'This table has an issue' : null })), line: [] } : all === cage ? { label: 'Pile type', chosen: 'P1', items: data.types.map(([text]) => ({ text, error: null })), line: [['P1', 'typed'], ['Ø1200', 'typed'], ['cage 18000 mm', 'typed']].map(([value, kind]) => ({ words: '', value, kind, says: null })) } : null;
  Object.assign(frame, { open: { project: home.id, page, tab: 'drawing' }, tabs, status: [] });
  // A page was open before this one, so the window's own Back is lit, as it is most of the time.
  if (shown) Object.assign(frame.back, { on: true, why: null });
  Object.assign(frame.page, { main: null, more: [], export: null, banners: [], start: null, choice });
  const several = tables.length > 1;
  const isPlan = drawing === 'plan';
  return [theme(look), { t: 'widths', v: 1, sidebar: { width: sidebar, over: false, edge: null }, pane: { width: pane, left: false, expanded: false, edge: null } }, frame,
    ...tables.map((id) => { const each = made[id](several); return { t: 'table', v: 1, page, tables: tables.map((name) => made[name](several).id), last: 0, lowest: -1000, ...each }; }),
    ...(pane ? [{ t: 'pane', v: 1, room: 'side', tab: 'drawing', choice: isPlan ? null : { label: 'Pile type', chosen: 'P1', items: data.types.map(([text]) => ({ text, error: null })), line: [] }, views: [], view: '', notes: [], none: null },
      { t: 'drawing', v: 1, room: 'side', parts: [{ caption: isPlan ? 'Plan' : 'P1', svg: isPlan ? plan(data.piles, 'P-001') : elevation, height: isPlan ? 300 : 470, hidden: '' }] }] : [])];
}

// What the page does not have yet: the arrows before the row of tables, the counts in the sidebar's colour, and the mark in the sidebar.
// Every sign is a copy of one the page draws now. style: 'names' (arrows and every name) or 'title' (arrows and the open name).
export function arrows({ style, names, at, issue }) {
  const row = document.querySelector('.choice-items'), host = document.createElement('div');
  const sign = (from, tip, off) => { const made = document.querySelector(`button[aria-label="${from}"]`).cloneNode(true); made.setAttribute('aria-label', tip); made.removeAttribute('aria-disabled'); if (off) made.setAttribute('aria-disabled', 'true'); return made; };
  host.style.cssText = 'display:flex;flex:none';
  host.append(sign('Back', at ? 'Previous table: ' + names[at - 1] : 'Previous table', !at), sign('Forward', at < names.length - 1 ? 'Next table: ' + names[at + 1] : 'Next table', at === names.length - 1));
  const own = document.querySelector('.choice-label')?.textContent === 'Table' ? row : (() => { const made = document.createElement('div'); made.className = 'choice-items'; made.style.marginTop = '8px'; row.parentElement.append(made); return made; })();
  own.querySelector('.choice-label')?.remove();
  const count = (button) => { for (const words of [...button.childNodes, ...(button.querySelector('span')?.childNodes ?? [])]) if (words.nodeType === 3) { const found = / (\d+)$/.exec(words.data); if (found) { words.data = words.data.slice(0, found.index); const said = document.createElement('span'); said.className = 'nav-count'; said.style.margin = '0 0 0 6px'; said.textContent = found[1]; words.after(said); } } };
  own.prepend(host);
  if (own !== row) {
    const made = document.createElement('div'); made.className = 'choice'; made.setAttribute('role', 'radiogroup');
    names.forEach((name, each) => { const button = document.createElement('button'); button.className = 'button'; button.setAttribute('role', 'radio'); button.ariaChecked = String(each === at); button.textContent = name; made.append(button); });
    const whole = document.createElement('div'); whole.className = 'pane-choice'; whole.append(made); own.append(whole);
  }
  const warning = own.querySelector('[role=radio] svg');
  if (issue && warning) { const mark = warning.cloneNode(true); mark.style.cssText = `flex:none;margin-inline-start:auto;width:16px;height:16px;color:${getComputedStyle(warning).color}`; document.querySelector('.nav-row[aria-current]').append(mark); }
  if (style === 'title') {
    const chosen = own.querySelector('[role=radio][aria-checked=true]'), title = document.createElement('div');
    title.style.cssText = 'display:flex;align-items:baseline;font-weight:600'; title.textContent = chosen.textContent.trim(); count(title);
    const place = document.createElement('span'); place.className = 'choice-label'; place.style.cssText = 'margin-inline-start:12px;font-weight:400'; place.textContent = `${at + 1} of ${names.length}`; title.append(place);
    own.querySelector('.pane-choice').remove(); host.after(title);
    if (issue && warning) { warning.style.cssText = 'flex:none;width:16px;height:16px;margin-inline-start:-2px'; own.append(warning); }
  } else own.querySelectorAll('[role=radio], .dropdown').forEach(count);
}

function webview() {
  const port = new EventTarget();
  window.sent = [];
  port.postMessage = (message) => { window.sent.push(message); };
  window.chrome = { webview: port };
  window.say = (message) => port.dispatchEvent(new MessageEvent('message', { data: message }));
}

/** Opens Edge with no window, gives `work` the browser, and closes it. */
export async function browser(work) {
  const built = join(repository, 'platform', 'mbi.window.web', 'page'), types = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css' };
  const server = createServer((asked, answer) => {
    const name = asked.url === '/' ? 'index.html' : asked.url.slice(1);
    if (!['index.html', 'main.js', 'main.css'].includes(name)) return answer.writeHead(404).end();
    answer.writeHead(200, { 'content-type': types[extname(name)] }).end(readFileSync(join(built, name)));
  });
  await new Promise((ready) => server.listen(0, '127.0.0.1', ready));
  const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--remote-debugging-port=0', '--no-first-run', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'input-grouping-')), 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
  let socket;
  try {
    const address = await new Promise((found) => edge.stderr.on('data', (data) => { const at = /ws:\S+/.exec(data); if (at) found(at[0]); }));
    socket = new WebSocket(address);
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
    const size = (width, height, scale = 1.25) => send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: scale, mobile: false });
    const script = (await send('Page.addScriptToEvaluateOnNewDocument', { source: `(${webview})()` })).identifier;
    const open = async (width, height, said) => {
      await size(width, height);
      await send('Page.navigate', { url: `http://127.0.0.1:${server.address().port}/` });
      for (let tries = 0; !await run('typeof say === "function" && !!document.getElementById("words")'); tries++) { if (tries > 100) throw new Error('The page did not come.'); await later(20); }
      const time = await run(`(() => { const start = performance.now(); for (const message of ${JSON.stringify(said)}) say(message); document.body.offsetHeight; return performance.now() - start; })()`);
      await later(200);
      return time;
    };
    const shot = async () => (await send('Page.captureScreenshot', { format: 'png' })).data;
    const codes = { Tab: 9, ArrowDown: 40, ArrowUp: 38, F6: 117, End: 35, Home: 36, PageDown: 34 };
    const key = async (name, modifiers = 0) => { for (const type of ['rawKeyDown', 'keyUp']) await send('Input.dispatchKeyEvent', { type, key: name, code: name, windowsVirtualKeyCode: codes[name], modifiers }); };
    const wheel = (x, y, deltaY) => send('Input.dispatchMouseEvent', { type: 'mouseWheel', x, y, deltaX: 0, deltaY });
    const click = async (x, y) => { for (const type of ['mousePressed', 'mouseReleased']) await send('Input.dispatchMouseEvent', { type, x, y, button: 'left', clickCount: 1 }); };
    return await work({ send, run, open, shot, key, wheel, click, later, size, script });
  } finally { socket?.send(JSON.stringify({ id: 1e9, method: 'Browser.close' })); await new Promise((done) => { edge.once('exit', done); setTimeout(done, 3000); }); socket?.close(); edge.kill(); edge.stderr.destroy(); server.closeAllConnections(); server.close(); }
}
