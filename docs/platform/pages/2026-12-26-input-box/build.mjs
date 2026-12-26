// Builds index.html, the input box's states in the four looks and in two Windows contrast themes, and pictures.png of it.
// usage: node build.mjs [msedge.exe]
// The boxes are drawn by the control's own two style files. Three things are changed in the text of those files, for this page only:
// :root becomes each panel, a state of the pointer or the focus can be put on by a class, and Windows' colour names become the
// colours of the two themes as Windows ships them. The run fails when a contrast is under its floor.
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

const control = read(...src, 'controls', 'input.css').replace(/:hover/g, ':is(:hover, .is-hover)').replace(/:focus-within/g, ':is(:focus-within, .is-focus)');
const looks = read(...src, 'looks', 'input.css').replace(/:root/g, '.panel');
const contrast = looks.match(/\.panel\[data-theme="contrast"\] {[^}]*}/)[0];
const panels = [['clay.light', 'Clay فاتح', 'clay.light'], ['clay.dark', 'Clay داكن', 'clay.dark'], ['mint.light', 'Mint فاتح', 'supabase.light'], ['mint.dark', 'Mint داكن', 'supabase.dark'],
  ['night', 'تباين عالٍ: Night sky', 'contrast'], ['desert', 'تباين عالٍ: Desert', 'contrast']];
const colours = (id) => packs[id] ?? Object.entries(roles).map(([role, name]) => `${role}:${themes[id][name]}`).join(';');

const sign = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="10"/><path d="M12 8v4M12 16h.01"/></svg>';
let next = 0;
const field = ({ words, name = 'Easting', value = '', hold = '', unit = 'm', number = true, state = '', on = '', reason = '', quiet = false }) => {
  const id = 'f' + next++;
  return `<div class="row"><span class="says">${words}</span><span class="field"><label for="${id}">${name}</label><label class="input ${on}" ${quiet ? 'data-kind="quiet"' : ''}><input id="${id}" type="text" ${number ? 'inputmode="decimal"' : 'dir="auto"'} value="${value}" placeholder="${hold}" ${reason ? `aria-invalid="true" aria-describedby="${id}-wrong"` : ''} ${state}>${unit ? `<span class="input-unit">${unit}</span>` : ''}</label><span class="input-message" id="${id}-wrong">${reason && sign + reason}</span></span></div>`;
};
const off = 'readonly aria-disabled="true" aria-description="Choose a pile type first."';
const rows = () => [
  field({ words: 'عادي', value: '512,343.80' }),
  field({ words: 'فاضي', name: 'Pile cap', hold: 'None', unit: '', number: false }),
  field({ words: 'المؤشر عليه', value: '512,343.80', on: 'is-hover' }),
  field({ words: 'بتكتب فيه', value: '512,343.80', on: 'is-focus' }),
  field({ words: 'بالملي', name: 'Diameter', value: '1,200', unit: 'mm' }),
  field({ words: 'قيمة غلط', value: '512,34x', reason: "Easting needs a number, not the text '512,34x'." }),
  field({ words: 'للقراءة بس', value: '512,343.80', state: 'readonly' }),
  field({ words: 'مقفول، والسبب بيتقري', name: 'Cage length', value: '25.00', unit: 'm', state: off }),
  field({ words: 'اسم عربي', name: 'Client', value: 'شركة المقاولات', unit: '', number: false }),
  field({ words: 'اسم أطول من الخانة', name: 'Client', value: 'A name that is longer than its box', unit: '', number: false }),
  field({ words: 'زي Claude: للبحث والإعدادات', name: 'Search', hold: 'Search', unit: '', number: false, quiet: true }),
  field({ words: 'نفسها والمؤشر عليها', name: 'Search', hold: 'Search', unit: '', number: false, quiet: true, on: 'is-hover' }),
  field({ words: 'نفسها وفيها كلام', name: 'Search', value: 'Pile cap', unit: '', number: false, quiet: true }),
  field({ words: 'نفسها وبتكتب فيها', name: 'Search', value: 'Pile cap', unit: '', number: false, quiet: true, on: 'is-focus' }),
  field({ words: 'نفسها وقيمتها غلط', name: 'Font size', value: '13x', unit: 'px', quiet: true, reason: "Font size needs a number, not the text '13x'." }),
  field({ words: 'نفسها للقراءة بس', name: 'Font size', value: '13', unit: 'px', quiet: true, state: 'readonly' }),
  field({ words: 'نفسها مقفولة', name: 'Font size', value: '13', unit: 'px', quiet: true, state: off }),
].join('');

const html = `<!doctype html>
<html lang="ar" dir="rtl">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>خانة الإدخال</title>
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
.field { direction: ltr; display: block; font: 14px/20px "Segoe UI", sans-serif; min-height: 54px; }
.field > label:first-child { display: block; margin-bottom: 4px; font-size: 13px; }
.field > .input { display: flex; }
@media (max-width: 420px) { .row { grid-template-columns: 1fr; gap: 0; } }
${control}
${looks.replace(contrast, '')}
${Object.keys(themes).map((id) => named(contrast, themes[id]).replace('.panel[data-theme="contrast"]', '#' + id)).join('\n')}
${panels.map(([id]) => `#${id.replace('.', '-')} { ${colours(id)}; color-scheme: ${/dark|night/.test(id) ? 'dark' : 'light'}; }`).join('\n')}
</style>
<main>
<h1>خانة الإدخال</h1>
<p>كل حالات الخانة في الشكلين، فاتح وداكن، وفي نمطين من التباين العالي في Windows. الخانات شغالة: اضغط واكتب فيها. خانة البحث والإعدادات أرضيتها أفتح من الحد المطلوب لتباين الحواف (3 إلى 1) وهي ساكنة، زي نافذة Claude، والحافة الواضحة بتظهر مع المؤشر والكتابة.</p>
<div class="panels">${panels.map(([id, title, look]) => `<section><h2>${title}</h2><div class="panel" id="${id.replace('.', '-')}" data-theme="${look}">${rows()}</div></section>`).join('')}</div>
</main>
</html>
`;
writeFileSync(join(here, 'index.html'), html);

// In the page: what each thing drawn has under it, and the contrast between the two.
const measure = () => {
  const canvas = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true });
  const over = (colours) => { canvas.clearRect(0, 0, 1, 1); for (const colour of colours) { canvas.fillStyle = colour; canvas.fillRect(0, 0, 1, 1); } return [...canvas.getImageData(0, 0, 1, 1).data].slice(0, 3); };
  const light = (parts) => parts.map((part) => part / 255).map((part) => part <= .04045 ? part / 12.92 : ((part + .055) / 1.055) ** 2.4).reduce((sum, part, at) => sum + part * [.2126, .7152, .0722][at], 0);
  const ratio = (colour, ground) => { const [a, b] = [light(over([...ground, colour])), light(over(ground))].sort((x, y) => y - x); return (a + .05) / (b + .05); };
  // A line that is let through is painted over the box's own ground, and seen against what is round the box.
  const edgeRatio = (colour, ground, round) => { const [a, b] = [light(over([...ground, colour])), light(over(round))].sort((x, y) => y - x); return (a + .05) / (b + .05); };
  const seen = [];
  for (const panel of document.querySelectorAll('.panel')) {
    const under = [getComputedStyle(panel).backgroundColor];
    for (const row of panel.querySelectorAll('.row')) {
      const box = row.querySelector('.input'), input = box.querySelector('input'), unit = box.querySelector('.input-unit'), message = row.querySelector('.input-message');
      const style = getComputedStyle(box), ground = [...under, style.backgroundColor], put = (what, seenAs, floor) => seen.push([panel.id, row.firstChild.textContent, what, seenAs, floor]), add = (what, colour, on, floor) => put(what, ratio(colour, on), floor);
      // The quiet kind at rest is a ground alone, and in Mint a thin line round it: not held to the floor.
      const open = box.dataset.kind === 'quiet' && !box.matches('.is-hover, .is-focus, :has([aria-invalid])') && !panel.matches('[data-theme="contrast"]');
      const isOff = input.getAttribute('aria-disabled') === 'true';
      add('words', input.value ? getComputedStyle(input).color : getComputedStyle(input, '::placeholder').color, ground, isOff ? 0 : 4.5);
      if (unit) add('unit', getComputedStyle(unit).color, ground, isOff ? 0 : 4.5);
      // The edge of a box to be read is a line, and not what tells the box: its text does.
      put('edge', edgeRatio(style.borderTopColor, ground, under), isOff || input.readOnly || open ? 0 : 3);
      add('edge on the box', style.borderTopColor, ground, isOff || input.readOnly || open ? 0 : 3);
      if (style.outlineStyle !== 'none') add('ring', style.outlineColor, under, 3);
      if (message.textContent) add('message', getComputedStyle(message).color, under, 4.5);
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
  // What a screen reader is told, from Edge's own tree: the unit with the name, and the reason of what is wrong or off.
  await send('DOM.enable');
  await send('Accessibility.enable');
  const told = (await send('Accessibility.getFullAXTree')).nodes.filter((node) => node.role?.value === 'textbox')
    .map((node) => { const has = (name) => node.properties.find((each) => each.name === name)?.value.value; return [node.name.value, node.description?.value ?? '', has('invalid') ?? 'false', has('readonly') ?? false, node.properties.some((each) => each.name === 'disabled') ].join(' | '); });
  for (const text of ["Easting m |  | false | false | false", "Diameter mm |  | false | false | false", "Easting m | Easting needs a number, not the text '512,34x'. | true | false | false",
    "Easting m |  | false | true | false", "Cage length m | Choose a pile type first. | false | false | true"]) {
    const count = told.filter((each) => each === text).length;
    if (count === 0 || count % panels.length > 0) throw new Error(`A screen reader is not told "${text}" in every panel, but: ${[...new Set(told)].join(' // ')}`);
  }
  const low = seen.filter(([, , , ratio, floor]) => ratio < floor);
  const least = {};
  for (const [panel, , what, ratio, floor] of seen) if (floor) (least[panel] ??= {})[what] = Math.min(least[panel][what] ?? Infinity, Math.floor(ratio * 100) / 100);
  console.table(least);
  if (low.length) throw new Error('Under its floor: ' + JSON.stringify(low));
} finally {
  browser.kill();
}
