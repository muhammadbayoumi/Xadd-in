// Builds index.html, the drop-down list's states in the four looks and in two Windows contrast themes, and pictures.png of it.
// usage: node build.mjs [msedge.exe]
// The controls are the page's own files, scripts and styles. Three things are changed in the text of the styles, for this page only:
// :root becomes each panel, a state of the pointer or the focus can be put on by a class, and Windows' colour names become the
// colours of the two themes as Windows ships them. Only one list can be open at a time, so each open one is opened for real,
// what it drew is copied, and it is closed. The run fails when a contrast is under its floor, or a screen reader is told another thing.
import { spawn } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url)), repository = join(here, '..', '..', '..', '..');
const read = (...parts) => readFileSync(join(repository, ...parts), 'utf8');
const src = ['platform', 'mbi.window.web', 'app', 'src'];

// The four looks' colours, as the drawn frame got them from Oxygen's packs at v0.1.4.
const line = read('docs', 'platform', 'pages', '2026-12-26-web-window-frame', 'index.html').split('\n').find((text) => text.startsWith('const PACKS='));
const packs = JSON.parse(line.slice('const PACKS='.length).trim().replace(/;$/, ''));
// A contrast theme's: which of Windows' colours each role takes, and those colours in "Night sky" and "Desert" of Windows 11
// (hc2.theme and hcwhite.theme, C:\Windows\Resources\Ease of Access Themes).
const roles = Object.fromEntries([...read('platform', 'mbi.platform', 'DesignSystem', 'PackVariables.cs').matchAll(/\[nameof\(ThemeColors\.(\w+)\)\] = "(\w+)"/g)]
  .map(([, role, name]) => ['--color-' + role.replace(/(?<!^)([A-Z])|(?<=[a-z])(\d)/g, '-$1$2').toLowerCase(), name]));
const themes = {
  night: { Canvas: '#000000', CanvasText: '#ffffff', GrayText: '#a6a6a6', Highlight: '#d6b4fd', HighlightText: '#2b2b2b', LinkText: '#8080ff' },
  desert: { Canvas: '#fffaef', CanvasText: '#3d3d3d', GrayText: '#676767', Highlight: '#903909', HighlightText: '#fff5e3', LinkText: '#1c5e75' },
};
const named = (text, theme) => text.replace(/\b(CanvasText|Canvas|GrayText|HighlightText|Highlight|LinkText)\b/g, (name) => theme[name]);

const states = (text) => text.replace(/:hover/g, ':is(:hover, .is-hover)').replace(/:focus-within/g, ':is(:focus-within, .is-focus)').replace(/:focus-visible/g, ':is(:focus-visible, .is-focus)');
const controls = ['button', 'input', 'list', 'dropdown'].map((name) => states(read(...src, 'controls', name + '.css'))).join('\n');
const looks = [read(...src, 'looks.css'), ...['input', 'list'].map((name) => read(...src, 'looks', name + '.css'))].join('\n').replace(/:root/g, '.panel');
const contrastRule = /\.panel\[data-theme="contrast"\] {[^}]*}/g;
const contrast = looks.match(contrastRule).join('\n');
// The controls' scripts as one, since a page opened from a file cannot load modules.
const script = ['place', 'held', 'list', 'dropdown'].map((name) => read(...src, 'controls', name + '.js').replace(/^import .*$/gm, '').replace(/^export /gm, '')).join('\n');
const start = () => {
  const words = { search: 'Search', none: 'No matches', left: (count) => count + ' left' };
  for (const row of document.querySelectorAll('.row')) {
    const { id, texts, value, open, type, box, up } = JSON.parse(row.dataset.form), form = document.getElementById(id), popup = document.getElementById(id + '-list');
    if (popup.parentElement.querySelector('.is-hover, .is-focus')) continue;
    let list;
    if (box) list = putListOnBox(form, form.nextElementSibling, popup, { read: () => texts, pick: (text) => { form.value = text; } });
    else {
      const state = { texts, value };
      putDropDownOn(form, popup, { read: () => state, words, choose: (text) => { state.value = text; form.firstElementChild.textContent = text; } });
    }
    if (!open) continue;
    row.scrollIntoView({ block: 'start' });
    form.focus();
    if (box) list.show();
    else form.dispatchEvent(new KeyboardEvent('keydown', { key: 'F4', bubbles: true }));
    const search = popup.querySelector('input');
    if (type) {
      search.value = type;
      search.dispatchEvent(new Event('input'));
    }
    const drawn = popup.cloneNode(true);
    drawn.removeAttribute('popover');
    drawn.removeAttribute('id');
    drawn.inert = true;
    drawn.classList.add('drawn');
    drawn.style.cssText = '';
    if (search && type) drawn.querySelector('input').setAttribute('value', type);
    if (search && !search.closest('[hidden]')) drawn.querySelector('.input').classList.add('is-focus');
    for (const each of drawn.querySelectorAll('[id]')) each.removeAttribute('id');
    if (up) popup.parentElement.prepend(drawn);
    else popup.after(drawn);
    form.blur();
    search?.blur();
    document.activeElement?.blur?.();
  }
  scrollTo(0, 0);
};
const panels = [['clay.light', 'Clay فاتح', 'clay.light'], ['clay.dark', 'Clay داكن', 'clay.dark'], ['mint.light', 'Mint فاتح', 'supabase.light'], ['mint.dark', 'Mint داكن', 'supabase.dark'],
  ['night', 'تباين عالٍ: Night sky', 'contrast'], ['desert', 'تباين عالٍ: Desert', 'contrast']];
const colours = (id) => packs[id] ?? Object.entries(roles).map(([role, name]) => `${role}:${themes[id][name]}`).join(';');

const chevron = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>';
const types = ['Bored', 'Auger', 'Barrette'], caps = ['PC-01 (4 piles)', 'PC-02 (6 piles)', 'PC-03 (2 piles)', 'قاعدة السلم', ...Array.from({ length: 11 }, (_, index) => `PC-${String(index + 4).padStart(2, '0')} (4 piles)`)];
let next = 0;
// Each row says what it is, the texts, the value, and what is done to it before the picture: `open`, and then what is typed.
const row = ({ words, name = 'Pile type', texts = types, value = '', kind = '', on = '', state = '', open = false, type = '', box = false, up = false }) => {
  const id = 'd' + next++, said = `<span class="says">${words}</span>`, list = `<div class="list" id="${id}-list" aria-label="${name}"></div>`;
  const form = box
    ? `<label for="${id}">${name}</label><label class="input dropdown-box ${on}"><input id="${id}" type="text" dir="auto" value="${value}"><button class="dropdown-chevron" tabindex="-1" aria-hidden="true">${chevron}</button></label>`
    : `<span class="label" id="${id}-name">${name}</span><button class="button dropdown ${on}" id="${id}" ${kind && `data-kind="${kind}"`} aria-labelledby="${id}-name" ${state}><span dir="auto">${value}</span>${chevron}</button>`;
  return `<div class="row" data-form='${JSON.stringify({ id, texts, value, open, type, box, up })}'>${said}<span class="field ${kind}">${form}${list}</span></div>`;
};
const off = 'aria-disabled="true" aria-description="Add a pile first."';
const rows = () => [
  row({ words: 'مقفولة', value: 'Bored' }),
  row({ words: 'المؤشر عليها', value: 'Bored', on: 'is-hover' }),
  row({ words: 'عليها لوحة المفاتيح', value: 'Bored', on: 'is-focus' }),
  row({ words: 'زي Claude: لصف في الإعدادات', name: 'Theme', texts: ['System', 'Light', 'Dark'], value: 'System', kind: 'plain' }),
  row({ words: 'زي Claude: لخانات الإدخال', value: 'Bored', kind: 'quiet' }),
  row({ words: 'مش متاحة، والسبب بيتقري', value: 'Bored', state: off }),
  row({ words: 'للقراءة بس', value: 'Bored', state: 'aria-readonly="true"' }),
  row({ words: 'قيمة مش في القايمة', value: 'Driven', state: 'aria-invalid="true"' }),
  row({ words: 'مفتوحة، وعلامة الصح على المختار', value: 'Auger', open: true }),
  row({ words: 'قايمة طويلة: بحث فوقها وآخر صف بيبهت', name: 'Pile cap', texts: caps, value: 'PC-02 (6 piles)', open: true }),
  row({ words: 'بحث عن 0', name: 'Pile cap', texts: caps, value: 'PC-02 (6 piles)', open: true, type: 'C-0' }),
  row({ words: 'مفيش نتيجة (جملة جديدة)', name: 'Pile cap', texts: caps, value: 'PC-02 (6 piles)', open: true, type: 'zz' }),
  row({ words: 'مفيش مكان تحتها: بتفتح لفوق', value: 'Bored', open: true, up: true }),
  row({ words: 'خانة في جدول: بتكتب أو تختار', value: 'Bored', box: true }),
  row({ words: 'نفسها مفتوحة، والكلام بيفضل زي ما اتكتب', value: 'Aug', box: true, open: true }),
].join('');

const html = `<!doctype html>
<html lang="ar" dir="rtl">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>القايمة المنسدلة</title>
<style>
:root { color-scheme: light dark; --bg: light-dark(#dfe5e3, #15191a); --ink: light-dark(#14201d, #e9efec); --soft: light-dark(#43524d, #a9b7b2); }
body { margin: 0; padding: 24px 16px 48px; background: var(--bg); color: var(--ink); font: 16px/1.7 "Segoe UI", system-ui, sans-serif; }
main { max-width: 1320px; margin: auto; }
h1 { margin: 0; font-size: 28px; line-height: 1.3; }
p { max-width: 72ch; margin: 4px 0 20px; color: var(--soft); }
.panels { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 400px), 1fr)); gap: 20px; }
h2 { margin: 0 0 6px; font-size: 16px; }
.panel { padding: 18px; border-radius: 10px; background: var(--color-background); color: var(--color-foreground); }
.row { display: grid; grid-template-columns: 1fr 210px; gap: 14px; align-items: end; margin-bottom: 14px; }
.says { font-size: 13px; line-height: 30px; color: var(--color-muted-foreground); }
.row { align-items: start; } .says { margin-top: 24px; }
.field { direction: ltr; display: block; font: 14px/20px "Segoe UI", sans-serif; min-height: 54px; }
.field > label:first-child, .label { display: block; margin-bottom: 4px; font-size: 13px; }
.field > .input { display: flex; } .field > .button { width: 100%; } .field.plain { display: flex; align-items: center; justify-content: space-between; } .field.plain .button { width: auto; } .panel { --window-shadow: #00000029; } .panel[data-theme="contrast"] { --window-shadow: transparent; }
.list.drawn { display: flex !important; position: static; width: 100%; max-width: none; animation: none; } .field { font-size: 14px; }
.field.plain { min-height: 0; margin-top: 21px; }
@media (max-width: 420px) { .row { grid-template-columns: 1fr; gap: 0; } }
${controls}
${looks.replace(contrastRule, '')}
${Object.keys(themes).map((id) => named(contrast, themes[id]).replaceAll('.panel[data-theme="contrast"]', '#' + id)).join('\n')}
${panels.map(([id]) => `#${id.replace('.', '-')} { ${colours(id)}; color-scheme: ${/dark|night/.test(id) ? 'dark' : 'light'}; }`).join('\n')}
</style>
<main>
<h1>القايمة المنسدلة</h1>
<p>كل حالات القايمة في الشكلين، فاتح وداكن، وفي نمطين من التباين العالي في Windows. القوايم شغالة: افتحها بالمؤشر أو بـ F4 والأسهم، واكتب عشان تدور.</p>
<div class="panels">${panels.map(([id, title, look]) => `<section><h2>${title}</h2><div class="panel" id="${id.replace('.', '-')}" data-theme="${look}">${rows()}</div></section>`).join('')}</div>
</main>
<script type="module">
${script}
(${start})();
</script>
</html>
`;
writeFileSync(join(here, 'index.html'), html);

// In the page: what each thing drawn has under it, and the contrast between the two.
const measure = () => {
  const canvas = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true });
  const over = (colours) => { canvas.clearRect(0, 0, 1, 1); for (const colour of colours) { canvas.fillStyle = colour; canvas.fillRect(0, 0, 1, 1); } return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3); };
  const light = (parts) => parts.map((part) => part / 255).map((part) => part <= .04045 ? part / 12.92 : ((part + .055) / 1.055) ** 2.4).reduce((sum, part, at) => sum + part * [.2126, .7152, .0722][at], 0);
  // The first is painted over its own ground, and seen against the second.
  const ratio = (colour, ground, round = ground) => { const [a, b] = [light(over([...ground, colour])), light(over(round))].sort((x, y) => y - x); return (a + .05) / (b + .05); };
  const seen = [];
  for (const panel of document.querySelectorAll('.panel')) {
    const under = [getComputedStyle(panel).backgroundColor];
    for (const row of panel.querySelectorAll('.row')) {
      const add = (what, value, floor) => seen.push([panel.id, row.firstChild.textContent, what, value, floor]);
      const form = row.querySelector('.dropdown, .dropdown-box'), style = getComputedStyle(form), isOff = form.getAttribute('aria-disabled') === 'true';
      // The pointer's fill is a layer over the plate.
      const layer = /rgba?\([^)]*\)/.exec(style.backgroundImage)?.[0], ground = [...under, style.backgroundColor, ...(layer ? [layer] : [])];
      if (!isOff) {
        add('value', ratio(getComputedStyle(form.querySelector('span, input')).color, ground), 4.5);
        add('chevron', ratio(getComputedStyle(form.querySelector('svg')).color, ground), 3);
        // A filled or a plain button has no edge at rest, as Claude's, and one to be read has the page's line.
        if (!form.dataset.kind && form.getAttribute('aria-readonly') !== 'true') add('edge', ratio(style.borderTopColor, ground, under), 3);
      }
      if (style.outlineStyle !== 'none') add('ring', ratio(style.outlineColor, under), 3);
      const list = row.querySelector('.drawn');
      if (!list) continue;
      const box = [...under, getComputedStyle(list).backgroundColor];
      for (const each of list.querySelectorAll('.list-rows > :not([hidden])')) {
        const drawn = getComputedStyle(each), isCurrent = each.hasAttribute('data-current'), on = isCurrent ? [...box, drawn.backgroundColor] : box;
        add(isCurrent ? 'current row' : 'row', ratio(drawn.color, on), 4.5);
        if (isCurrent) add('its ring', ratio(drawn.outlineColor, on), 3);
        if (each.getAttribute('aria-selected') === 'true') add('check', ratio(getComputedStyle(each, '::after').borderRightColor, on), 3);
      }
      const note = list.querySelector('[data-none]');
      if (note) add('no matches', ratio(getComputedStyle(note).color, box), 4.5);
    }
  }
  return JSON.stringify({ seen, wide: document.documentElement.scrollWidth, high: document.documentElement.scrollHeight });
};

const edge = process.argv[2] ?? 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
if (!existsSync(edge)) throw new Error('Microsoft Edge is not at ' + edge);
const browser = spawn(edge, ['--headless=new', '--remote-debugging-port=0', '--no-first-run', '--user-data-dir=' + mkdtempSync(join(tmpdir(), 'input-page-')), 'about:blank']);
try {
  const address = await new Promise((found) => browser.stderr.on('data', (text) => { const at = /ws:\S+/.exec(text); if (at) found(at[0]); }));
  const socket = new WebSocket(address);
  await new Promise((opened) => { socket.onopen = opened; });
  const asked = new Map();
  let id = 0, sessionId;
  socket.onmessage = ({ data }) => { const answer = JSON.parse(data); const wait = asked.get(answer.id); if (wait) answer.error ? wait[1](new Error(answer.error.message)) : wait[0](answer.result); };
  const send = (method, params = {}) => new Promise((...wait) => { asked.set(++id, wait); socket.send(JSON.stringify({ id, method, params, sessionId })); });
  const { targetId } = await send('Target.createTarget', { url: 'about:blank' });
  ({ sessionId } = await send('Target.attachToTarget', { targetId, flatten: true }));
  await send('Page.enable');
  await send('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-color-scheme', value: 'light' }] });
  const show = async (width, height) => {
    await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1.5, mobile: false });
    await send('Page.navigate', { url: pathToFileURL(join(here, 'index.html')).href });
    await new Promise((later) => setTimeout(later, 600));
    return JSON.parse((await send('Runtime.evaluate', { expression: `(${measure})()`, returnByValue: true })).result.value);
  };
  const narrow = await show(390, 800);
  if (narrow.wide > 390) throw new Error('At 390 wide the page is ' + narrow.wide + ' wide.');
  const { seen, high } = await show(1352, 900);
  await send('Emulation.setDeviceMetricsOverride', { width: 1352, height: high, deviceScaleFactor: 1.5, mobile: false });
  writeFileSync(join(here, 'pictures.png'), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64'));
  // What a screen reader is told, from Edge's own tree: closed, open, and in the search box.
  await send('DOM.enable');
  await send('Accessibility.enable');
  const tell = async () => (await send('Accessibility.getFullAXTree')).nodes.filter((node) => !node.ignored && /^(combobox|listbox|option|ComboBox\w*|ListBox\w*|status)$/i.test(node.role?.value ?? ''))
    .map((node) => { const has = (name) => node.properties?.find((each) => each.name === name)?.value.value; return [node.role.value, node.name?.value ?? '', node.value?.value ?? '', node.description?.value ?? '', ...['expanded', 'selected', 'disabled', 'readonly', 'invalid'].filter((name) => has(name) && has(name) !== 'false')].join(' | '); });
  const press = async (id, letters = []) => {
    await send('Runtime.evaluate', { expression: `document.getElementById('${id}').scrollIntoView({ block: 'center' }), document.getElementById('${id}').focus()` });
    await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'F4', code: 'F4', windowsVirtualKeyCode: 115 });
    await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'F4', code: 'F4', windowsVirtualKeyCode: 115 });
    if (letters.length) await send('Input.insertText', { text: letters.join('') });
    await new Promise((later) => setTimeout(later, 300));
    return tell();
  };
  const closed = await tell(), short = await press('d8'), long = await press('d9', ['C-0']);
  const heard = { closed, short, long };
  const wanted = {
    closed: ['Pile type | Bored', 'Pile type | Bored | Add a pile first. | disabled', 'Pile type | Driven |  | invalid', 'Pile cap | PC-02 (6 piles)'],
    short: ['Pile type | Auger |  | expanded', 'listbox | Pile type', 'option | Auger |  |  | selected', 'option | Bored'],
    long: ['Pile cap | C-0 |  | expanded', 'status', 'option | PC-02 (6 piles) |  |  | selected', 'option | PC-01 (4 piles)'],
  };
  const missing = Object.entries(wanted).flatMap(([when, texts]) => texts.filter((text) => !heard[when].some((each) => each.toLowerCase().includes(text.toLowerCase()))).map((text) => `${when}: ${text}`));
  if (missing.length) throw new Error('A screen reader is not told: ' + missing.join('; ') + '\n' + Object.entries(heard).map(([when, all]) => when + ': ' + [...new Set(all)].join(' // ')).join('\n'));
  const low = seen.filter(([, , , ratio, floor]) => ratio < floor);
  const least = {};
  for (const [panel, , what, ratio, floor] of seen) if (floor) (least[panel] ??= {})[what] = Math.min(least[panel][what] ?? Infinity, Math.floor(ratio * 100) / 100);
  console.table(least);
  if (low.length) throw new Error('Under its floor: ' + JSON.stringify(low));
} finally {
  browser.kill();
}
