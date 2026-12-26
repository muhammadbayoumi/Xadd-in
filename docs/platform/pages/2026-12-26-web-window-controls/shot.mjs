// Draws every control of the web window on one page, in the four looks and in a Windows contrast theme, in a hidden Edge.
// usage: node shot.mjs <a folder for the pictures>, from this folder of the repository
import { spawn } from 'node:child_process';
import { runInNewContext } from 'node:vm';
import { mkdtempSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
const out = process.argv[2], root = join(import.meta.dirname, '..', '..', '..', '..'), frame = join(import.meta.dirname, '..', '2026-12-26-web-window-frame');
const sources = join(root, 'platform', 'mbi.window.web', 'app', 'src'), read = (file) => readFileSync(file, 'utf8');
const line = (name) => read(join(frame, 'index.html')).split('\n').find((each) => each.startsWith(`const ${name}=`)).slice(name.length + 7).trim().replace(/;$/, '');
const PACKS = JSON.parse(line('PACKS')), ICONS = JSON.parse(line('ICONS'));
// A contrast theme gives each role one of Windows' own colours: the list is PackVariables.cs's.
const role = (name) => '--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase();
const contrast = [...read(join(root, 'platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs')).matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)].map(([, name, value]) => `${role(name)}:${value}`).join(';');
// The colours no pack has, typed here until the window sends them (#2107).
const sent = (look) => look === 'contrast' ? '--window-tip:Canvas;--window-tip-words:CanvasText;--window-tip-quiet:CanvasText;--window-tip-edge:CanvasText;--window-stop-hover:HighlightText'
  : `--window-shadow:rgb(0 0 0 / .16);--window-tip:#0b0b0b;--window-tip-words:#fff;--window-tip-quiet:#b4b4b4;${look.endsWith('dark') ? '--window-tip-edge:rgb(255 255 255 / .16);' : ''}--window-stop-hover:${look === 'clay.dark' ? '#ef8c88' : 'var(--color-destructive-600)'}`;
const icon = (name) => `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONS[name]}</svg>`;

const states = [['at rest', ''], ['pointer', 'data-over'], ['keyboard', 'data-ring'], ['open', 'aria-expanded="true"'], ['off', 'aria-disabled="true"']];
const kinds = [['', 'Check again'], ['main', 'Calculate'], ['quiet', 'Close'], ['add', `${icon('plus')}Add pile`], ['plain', 'Save'], ['icon', icon('panel-right')]];
const buttons = `<table><tr><th></th>${states.map(([name]) => `<th>${name}</th>`).join('')}</tr>${kinds.map(([kind, words]) =>
  `<tr><th>${kind || 'page'}</th>${states.map(([, state]) => `<td><button class="button" data-kind="${kind}" ${state}>${words}</button></td>`).join('')}</tr>`).join('')}
  <tr><th>split</th>${states.map(([, state]) => `<td><span class="button-split"><button class="button" data-kind="plain" ${state === 'aria-disabled="true"' ? state : ''}>Export PDF</button><button class="button" data-kind="plain" ${state}>${icon('chevron-down')}</button></span></td>`).join('')}</tr></table>`;
const row = (words, { picture = '', key = '', value = '', more = '' } = {}) => `<button role="menuitem" ${more}>${picture ? icon(picture) : ''}<span>${words}</span>${key ? `<kbd>${key}</kbd>` : ''}${value ? `<small>${value}</small>` : ''}</button>`;
const menus = `<div class="menu"><div class="menu-words">Sample user · Premium</div>${row('Settings', { picture: 'settings', key: 'Ctrl+,', more: 'data-over' })}${row('Language', { picture: 'globe' })}${row('Issues', { picture: 'circle-help', value: '7' })}<hr>${row('Log out', { picture: 'log-out' })}</div>
  <div class="menu" data-keys><div class="menu-words">Move to</div><button role="menuitemradio" aria-checked="false">${icon('check')}<span>Left</span></button><button role="menuitemradio" aria-checked="true" data-over>${icon('check')}<span>Right</span></button><hr>${row('Expand', { key: 'Ctrl+Shift+\\' })}</div>
  <div class="menu">${row('Rename', { key: 'R' })}${row('Pin', { more: 'aria-disabled="true"' })}<hr>${row('Delete', { key: 'Backspace', more: 'data-kind="danger"' })}</div>
  <div class="menu">${row('Rename', { key: 'R' })}${row('Pin', { more: 'aria-disabled="true"' })}<hr>${row('Delete', { key: 'Backspace', more: 'data-kind="danger" data-over' })}</div>`;
const tips = `<div class="tip"><span>Side pane</span></div><div class="tip"><span>Side pane</span><span class="tip-key">Ctrl+B</span></div><div class="tip"><span>Export PDF</span><span class="tip-reason">Nothing is calculated yet.</span></div>`;

// Use the drawing's own rows and scoped styles for the reference column.
const project = 'Sample project';
const drawnRows = runInNewContext(read(join(frame, 'frame.js')) + '\nrows(state)', {
  ICONS, DATA: { bars: Array(12) }, state: { projects: [project], project, open: [project], shutPiles: [], page: 'types' }
});
const foot = (state = '', name = 'Sample user') => `<button class="nav-foot" aria-haspopup="menu" ${state}>
  <span class="nav-letter">S</span><span class="fade">${name} <span class="nav-muted">· Premium</span></span>${icon('chevron-down')}</button>`;
const fold = (title, state = '', open = false, more = '') => `<div class="nav-fold" ${state}>
  <button class="nav-row" aria-expanded="${open}" ${state}>${icon('rebarx')}<span class="fade" dir="auto">${title}</span>${icon(open ? 'chevron-down' : 'chevron-right').replace('<svg', '<svg class="nav-chevron"')}</button>
  <button class="button" data-kind="icon" aria-label="More" aria-haspopup="menu" ${more}>${icon('ellipsis')}</button></div>`;
const leaf = (name, count = '', state = '') => `<button class="nav-row" data-level="3" ${state}><span class="fade">${name}</span>${count ? `<span class="nav-count">${count}</span>` : ''}</button>`;
const gap = '<div class="nav-gap"></div>';
const builtRows = `<nav class="navigation" aria-label="Pages">
  <button class="nav-row">${icon('plus')}New</button><button class="nav-row">${icon('archive')}Projects</button>${gap}
  ${fold(project, '', true)}<div class="nav-fold"><button class="nav-row" data-level="2" aria-expanded="true">Piles${icon('chevron-down').replace('<svg', '<svg class="nav-chevron"')}</button></div>
  <div class="nav-heading">Input</div>${leaf('Pile types', 3, 'aria-current="page"')}${leaf('Cage')}${leaf('Piles', 10)}${leaf('Pile caps', 1)}
  <div class="nav-heading">Output</div>${leaf('Bar schedule', 12)}${gap}${leaf('Settings')}</nav>${foot()}`;
const longTitle = 'Sample project with a title that continues beyond the sidebar edge';
const examples = `<nav class="navigation" aria-label="Examples">
  ${fold('Folded')}${fold('Pointer', 'data-over')}${fold('Keyboard', 'data-ring')}${fold('More actions', '', false, 'data-ring')}
  ${fold('Open menu', '', false, 'aria-expanded="true"')}${gap}
  ${fold(longTitle)}${fold(longTitle, 'data-over')}${fold('عنوان طويل للغاية لمشروع تجريبي لا يتسع له سطر واحد في القائمة الجانبية')}
  ${gap}${leaf('Pointer', 12, 'data-over')}${leaf('Current', 12, 'aria-current="page" data-ring')}${leaf('Unavailable', '', 'aria-disabled="true" aria-description="Not available yet"')}</nav>
  ${foot('aria-expanded="true"', 'Sample account with a very long display name')}`;
const navigation = (look) => `<style>
  @scope (.reference) { ${read(join(frame, 'frame.css'))} }
  .comparison { display:flex; gap:16px; padding:14px 20px; width:max-content }
  .column { width:var(--side-w) }
  .sample { display:flex; flex-direction:column; box-sizing:border-box; height:480px }
  .sample:not(.side) { border-right:1px solid var(--color-border); background:color-mix(in srgb, var(--color-muted) 40%, transparent) }
  .sample nav { flex:1; min-height:0 }
  .feet { height:40px; justify-content:center }
  /* The alternative from issue 1124, for comparison only. */
  .inset .nav-foot { margin:0 8px; width:calc(100% - 16px); padding:0 6px; height:28px; border:0; border-radius:var(--button-corner) }
  .inset .nav-letter { background:var(--button-main); color:var(--button-main-words); border:0 }
</style>${[216, 320, 420].map(width => `<section class="comparison" style="--side-w:${width}px">
  <div class="column"><h2>${look} · ${width} px · Drawing</h2><div class="reference"><div class="win" data-look="${look.split('.')[0]}" style="display:block"><div class="side sample">${drawnRows}</div></div></div>
  <h2>Account · 40 px</h2><div class="sample feet">${foot('data-over')}</div></div>
  <div class="column"><h2>Navigation</h2><div class="sample">${builtRows}</div>
  <h2>Account · 28 px</h2><div class="sample feet inset">${foot('data-over')}</div></div>
  <div class="column"><h2>Interaction and overflow</h2><div class="sample">${examples}</div></div>
</section>`).join('')}`;

// The frame's own tooltips, laid under the built ones to be measured against them, and not drawn.
const drawnTips = (look) => `<style>@scope (#drawn) { ${read(join(frame, 'frame.css'))} }</style><div id="drawn" style="visibility:hidden;height:0;overflow:hidden"><div class="win" data-look="${look.split('.')[0]}" data-mode="${look.split('.')[1]}" style="display:block"><div class="set">
<div class="tip">Side pane</div><div class="tip">Side pane<span>Ctrl+B</span></div><div class="tip">Export PDF\nNothing is calculated yet.</div></div></div></div>`;
const compare = `JSON.stringify([...document.querySelectorAll('#drawn .tip')].map((drawn, at) => { const built = document.querySelectorAll('#built .tip')[at];
  const see = (tip) => { const box = tip.getBoundingClientRect(), look = getComputedStyle(tip); return [Math.round(box.width * 10) / 10, box.height, look.backgroundColor, look.color, look.boxShadow.replace('rgba(0, 0, 0, 0) 0px 0px 0px 1px', 'none'), look.borderTopLeftRadius]; };
  return JSON.stringify(see(drawn)) === JSON.stringify(see(built)) ? 'same' : see(drawn) + ' -> ' + see(built); }))`;

// The states are drawn from attributes, so that all of them can stand side by side.
const css = (file) => read(join(sources, file)).replaceAll(':focus-visible', '[data-ring]').replaceAll(':hover', '[data-over]').replaceAll(':focus', '[data-over]').replaceAll(':not(:popover-open)', '.none');
const styles = ['controls', 'looks'].flatMap((folder) => readdirSync(join(sources, folder)).filter((file) => file.endsWith('.css')).map((file) => css(`${folder}/${file}`))).concat(css('looks.css')).join('\n');
const page = (look) => `<!doctype html><html data-theme="${look.replace('mint', 'supabase')}" style="forced-color-adjust:none;${look === 'contrast' ? contrast : PACKS[look]};${sent(look)};color-scheme:${look.endsWith('dark') ? 'dark' : 'light'}"><meta charset="utf-8"><style>${styles}</style>
<style>*{transition:none!important} *:not(.fade),*::before,*::after{animation:none!important;transition:none!important} html,body{margin:0;background:var(--color-background);color:var(--color-foreground);font:14px/20px "Segoe UI"} body{padding:14px 20px}
h1{margin:0 0 6px;font-size:16px} h2{margin:14px 0 6px;font-size:14px} th{padding:4px 12px 4px 0;color:var(--color-muted-foreground);font:12px/16px "Segoe UI";text-align:start} td{padding:5px 14px 5px 0}
.set{display:flex;gap:16px;align-items:flex-start} .menu,.tip{position:static!important;flex:none} .menu{min-width:200px}</style>
<h1>${{ 'clay.light': 'Clay, light', 'clay.dark': 'Clay, dark', 'mint.light': 'Mint, light', 'mint.dark': 'Mint, dark', contrast: 'A Windows contrast theme' }[look]}</h1>
<h2>Buttons</h2>${buttons}<h2>Menus</h2><div class="set">${menus}</div><h2>Tooltips</h2><div class="set" id="built">${tips}</div>${look === 'contrast' ? '' : drawnTips(look)}
<div style="position:absolute;top:700px;left:0">${navigation(look)}</div>`;

const edge = spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'controls-')), 'about:blank']);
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
await send('Emulation.setDeviceMetricsOverride', { width: 940, height: 700, deviceScaleFactor: 2, mobile: false });
for (const look of [...Object.keys(PACKS), 'contrast']) {
  const file = join(out, `controls-${look}.html`);
  writeFileSync(file, page(look));
  // Edge draws its own contrast colours for one of Windows' dark contrast themes.
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'forced-colors', value: look === 'contrast' ? 'active' : 'none' }, { name: 'prefers-color-scheme', value: look === 'contrast' ? 'dark' : 'light' }] });
  await send('Page.navigate', { url: pathToFileURL(file).href });
  await new Promise((resolve) => setTimeout(resolve, 700));
  if (look !== 'contrast') console.log(look, 'tooltips against the drawn ones:', (await send('Runtime.evaluate', { expression: compare, returnByValue: true })).result.value);
  writeFileSync(join(out, `controls-${look}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  const clips = await send('Runtime.evaluate', { expression: `[...document.querySelectorAll('.comparison')].map(section => {
    const { x, y, width, height } = section.getBoundingClientRect();
    return { x, y, width, height, scale: 0.5, side: section.firstElementChild.offsetWidth };
  })`, returnByValue: true });
  for (const { side, ...clip } of clips.result.value) {
    const picture = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: true, clip });
    writeFileSync(join(out, `navigation-${look}-${side}.png`), Buffer.from(picture.data, 'base64'));
  }
}
edge.kill();
process.exit(0);
