// Draws the frame's four menus beside the built ones, in the four looks, in a hidden Edge, and compares their rows.
// usage: node shot.mjs <a folder for the pictures>, from this folder of the repository
import { spawn } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const out = process.argv[2], root = join(import.meta.dirname, '..', '..', '..', '..'), frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame');
const read = (file) => readFileSync(file, 'utf8'), source = (file) => read(join(root, 'platform', 'mbi.window.web', 'app', 'src', file));
const line = (name) => read(join(frame, 'index.html')).split('\n').find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, '');
const PACKS = JSON.parse(line('PACKS')), ICONS = JSON.parse(line('ICONS'));
const icon = (name) => `<svg class="i" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONS[name]}</svg>`;
// [icon, words, shortcut, more]; a string is words and 0 a divider. The second row of each is the current one.
const menus = {
  account: ['Sample user · Premium', ['settings', 'Settings', 'Ctrl+,'], ['globe', 'Language'], ['circle-help', 'Help'], ['message-circle', 'Send feedback'], 0, ['log-out', 'Log out']],
  page: [['copy', 'Save as…'], ['rotate-cw', 'Recognize again'], 0, ['x', 'Close project']],
  export: [['', 'Export PDF'], ['', 'Export CAD']],
  move: ['Move to', ['', 'Left', '', 'false'], ['check', 'Right', '', 'true'], 0, ['', 'Expand', 'Ctrl+Shift+\\', 'false']],
};
const row = (who, menu, [picture, words, key, checked], at) => {
  const now = at === 1, id = `id="${who}-${menu}-${at}"`, short = key ? `<kbd>${key}</kbd>` : '';
  if (who === 'drawn') return `<button ${id} role="menuitem" ${now ? 'class="on"' : ''}>${picture ? icon(picture) : menu === 'export' ? '' : '<span style="width:27px"></span>'}<span>${words}</span>${short}</button>`;
  return `<button ${id} role="${checked ? 'menuitemradio' : 'menuitem'}" ${checked ? `aria-checked="${checked}"` : ''} ${now ? 'data-now' : ''}>${checked ? icon('check') : picture ? icon(picture) : ''}<span>${words}</span>${short}</button>`;
};
const menu = (who, name) => `<td><div class="menu">${menus[name].reduce(([html, at], each) => each === 0 ? [html + '<hr>', at]
  : typeof each === 'string' ? [html + `<div class="${who === 'drawn' ? 'say' : 'menu-words'}">${each}</div>`, at] : [html + row(who, name, each, at), at + 1], ['', 0])[0]}</div></td>`;
// The menus stand still and shown here: they are measured and drawn, not opened. A current row is drawn as the focus draws it.
const built = source('controls/menu.css').replace('.menu:not(:popover-open)', '.none').replaceAll(':focus', '[data-now]');
const page = (look) => {
  const [name, mode] = look.split('.');
  const window = `--window-shadow:rgb(0 0 0 / .16);--window-stop-hover:${look === 'clay.dark' ? '#ef8c88' : 'var(--color-destructive-600)'}`;
  const all = (who) => Object.keys(menus).map((each) => menu(who, each)).join('');
  return `<!doctype html><html data-theme="${look.replace('mint', 'supabase')}" style="${PACKS[look]};${window};color-scheme:${mode}"><meta charset="utf-8">
<style>@scope (#drawn) { ${read(join(frame, 'frame.css'))} }</style><style>@scope (#built) { ${built} } ${source('looks.css')} ${source('looks/menu.css')}</style>
<style>html,body{margin:0;background:var(--color-background);color:var(--color-foreground);font:14px/20px "Segoe UI"} .win{display:block!important;border:0!important;background:none!important}
.menu{position:static!important;animation:none!important;width:max-content!important;min-width:200px!important} td{vertical-align:top;padding:6px 8px} b{margin-left:10px}</style>
<b>${look} · drawn</b><div id="drawn"><div class="win" data-look="${name}" data-mode="${mode}"><table><tr>${all('drawn')}</tr></table></div></div><b>built</b><div id="built"><table><tr>${all('built')}</tr></table></div>`;
};
const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'menu-')), 'about:blank']);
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
await send('Emulation.setDeviceMetricsOverride', { width: 1000, height: 480, deviceScaleFactor: 2, mobile: false });
const measure = `JSON.stringify([...document.querySelectorAll('#drawn button')].flatMap((one) => { const two = document.getElementById(one.id.replace('drawn', 'built'));
  const see = (row) => { const box = row.getBoundingClientRect(), menu = row.closest('.menu').getBoundingClientRect(), words = [...row.querySelectorAll('span')].at(-1), key = row.querySelector('kbd'), svg = [...row.querySelectorAll('svg')].find((each) => getComputedStyle(each).visibility === 'visible');
    const at = (each) => each ? Math.round(each.getBoundingClientRect().left - menu.left) : null, look = getComputedStyle(row), round = getComputedStyle(row.closest('.menu'));
    return { x: Math.round(box.left - menu.left), y: Math.round(box.top - menu.top), high: box.height, wide: Math.round(box.width), words: at(words), svg: at(svg), key: at(key), fill: look.backgroundColor, colour: look.color, grey: key && getComputedStyle(key).color, corner: look.borderTopLeftRadius, box: round.borderTopLeftRadius, ground: round.backgroundColor, shadow: round.boxShadow }; };
  const a = see(one), b = see(two); return Object.keys(a).filter((each) => a[each] !== b[each]).map((each) => one.id.slice(6) + ' ' + each + ': ' + a[each] + ' -> ' + b[each]); }))`;
for (const look of Object.keys(PACKS)) {
  const file = join(out, look + '.html');
  writeFileSync(file, page(look));
  await send('Page.navigate', { url: pathToFileURL(file).href });
  await new Promise((resolve) => setTimeout(resolve, 700));
  console.log(look, JSON.parse((await send('Runtime.evaluate', { expression: measure, returnByValue: true })).result.value));
  writeFileSync(join(out, look + '.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
}
edge.kill();
process.exit(0);
