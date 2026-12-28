// Run with Node from a clone that includes the approved Layout A study.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import { createRequire } from 'node:module';
import { resolve, join } from 'node:path';
import { icons } from '../../../../platform/mbi.window.web/app/icons.mjs';

const here = import.meta.dirname;
const root = resolve(here, '../../../..');
const app = join(root, 'platform/mbi.window.web/app');
const { build } = createRequire(join(app, 'package.json'))('esbuild');
const out = join(here, 'view');
const read = (path) => fs.readFileSync(path, 'utf8').replace(/\r/g, '');

// Use the immutable page from #2669, including its examples, never the current project tables (#2738).
const revision = '658985fd556bebe7ae4692a30e53b136490b2ec8';
const folder = 'docs/rebarx/pages/2026-12-28-settings-layout-a';
const from = (name) =>
  execFileSync('git', ['show', revision + ':' + folder + '/' + name], { cwd: root, encoding: 'utf8' }).replace(
    /\r/g,
    '',
  );
fs.mkdirSync(out, { recursive: true });
const original = from('index.html');
const study = original
  .split('<body>')[1]
  .split('</body>')[0]
  .replace('<main>', '<section id="editor" aria-label="Settings">')
  .replace('</main>', '</section>');

// Keep an unmodified local copy for the before/after screenshots.
const before = join(out, 'before');
fs.mkdirSync(before, { recursive: true });
const sources = new Map();
for (const name of [
  'index.html',
  'data.js',
  'figures.js',
  'warnings.js',
  'settings.js',
  'settings.css',
  'oxygen.css',
]) {
  const content = name === 'index.html' ? original : from(name);
  sources.set(name, content);
  fs.writeFileSync(join(before, name), content);
}
const baseline = (name) => sources.get(name);

// Read the same mark and theme roles that the window draws.
const shape = read(join(root, 'platform/mbi.platform/Window/LucideIcons.cs'))
  .split('{ "rebarx", new[] { ')[1]
  .split(' }')[0];
const mark = [...shape.matchAll(/"path (.*?)"/g)].map(([, d]) => ({ tag: 'path', fields: { d } }));
const oxygen = read(join(root, 'platform/mbi.platform/DesignSystem/Generated/OxygenTokens.g.cs'));
let packs = {};
for (let id of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
  const part = oxygen
    .split('"' + id + '"')[1]
    .split('new ThemeColors(')[1]
    .split(')')[0];
  let css = {};
  for (const [, name, argb] of part.matchAll(/(\w+): 0x(\w{8})/g)) {
    const hex = '#' + argb.slice(2) + argb.slice(0, 2);
    css['--color-' + name.replace(/(?<!^)([A-Z]|(?<!\d)\d)/g, '-$1').toLowerCase()] = hex;
    if (!['accent', 'corner', 'sidebar', 'side', 'pane', 'line', 'soft', 'edge', 'sub'].includes(name))
      css['--' + name] = hex;
  }
  let m = css['--muted'];
  Object.assign(css, {
    '--window-side':
      m.slice(0, 7) +
      Math.round(parseInt(m.slice(7), 16) * 0.4)
        .toString(16)
        .padStart(2, '0'),
    '--window-shadow': '#00000029',
    '--window-dim': '#00000066',
    '--window-tab-shadow': '#00000014',
    '--window-tip': '#0b0b0b',
    '--window-tip-words': '#ffffff',
    '--window-tip-quiet': '#b4b4b4',
    '--window-tip-edge': id.endsWith('.dark') ? '#ffffff29' : 'transparent',
  });
  packs[id] = css;
}
// Reuse the editor and its sample data. The frame owns panes, navigation and modal focus.
const settings = baseline('settings.js')
  .replace(
    'const params = new URLSearchParams(location.search);',
    "const params = new URLSearchParams(location.search); if(!params.has('topic')) params.set('topic','joints');",
  )
  .replace("const overlay = matchMedia('(max-width:1040px)');", "const overlay = matchMedia('(max-width:651px)');")
  .replace(
    /function setPane\(open\) \{[\s\S]+?function drawIndex\(\)/,
    "function setPane(open){if(started && open!==!!dims[1]) resizeFrame('pane');} function closePane(){ setPane(false); } function drawIndex()",
  )
  .replace('drawDetails(problems,shown,offLine);', 'drawDetails(problems,shown,offLine); if(started) sync();')
  .replaceAll("document.querySelector('main')", "$('editor')")
  .replace(
    "if(overlay.matches && !target.closest('aside,#mobileRef,#paneToggle,#status,.warning')) setPane(false);",
    "if(target.closest('#root .navigation,dialog')) return;",
  )
  .replace(
    '  if(e.isComposing || e.altKey) return;',
    "  if(e.isComposing || e.altKey || document.querySelector('dialog[open]')) return;",
  )
  .replace(
    /  if\(overlay\.matches && !document.body.classList.contains\('no-pane'\) && e.key==='Tab'\) \{[\s\S]*?  if\(e.key==='Escape'\) \{/,
    "  if(e.key==='Escape') {",
  )
  .replace('if(overlay.matches) setPane(false);', "if(started && dims[3]) resizeFrame(innerWidth<652?'pane':'expand');")
  .replace("overlay.addEventListener('change',()=>setPane(!overlay.matches));", '')
  .replace('setPane(!overlay.matches);', '');
const entry = read(join(here, 'review.tsx')).replace(
  '/*PREVIEW*/',
  ['data.js', 'warnings.js', 'figures.js']
    .map(baseline)
    .join('\n')
    .replaceAll('class="drawing"', 'class="setting-drawing"') +
    '\n' +
    settings,
);
// Slot a flat page index into the existing React Sidebar at bundle time only.
// Keep the web sidebar's keyboard, scrolling, account menu and resize controls.
const reviewIndex = {
  name: 'review-index',
  setup({ onLoad }) {
    onLoad({ filter: /[\\/]frame[\\/]Sidebar\.tsx$/ }, ({ path }) => {
      const src = read(path),
        anchor = '  const key = keyOf(project.id), shown';
      if (!src.includes(anchor)) throw Error('Check the project slot in Sidebar.tsx');
      return {
        loader: 'tsx',
        contents: src.replace(anchor, '  if(project.indexView) return project.indexView({project, open});\n' + anchor),
      };
    });
  },
};
await build({
  stdin: { contents: entry, loader: 'tsx', resolveDir: app },
  plugins: [reviewIndex, icons],
  bundle: true,
  format: 'iife',
  target: 'es2022',
  jsx: 'automatic',
  minify: true,
  outfile: out + '/main.js',
  define: {
    'process.env.NODE_ENV': '"production"',
    'window.chrome.webview': 'reviewPort',
    themePacks: JSON.stringify(packs),
    projectMark: JSON.stringify(mark),
  },
  banner: { js: 'var reviewPort=new EventTarget();' },
  write: true,
});
const css = baseline('settings.css').replaceAll('.drawing', '.setting-drawing');
const cut = css.indexOf('* { box-sizing:');
if (cut < 0) throw Error('Check the stylesheet scope in the pinned study');
fs.writeFileSync(
  out + '/review.css',
  css.slice(0, cut) + '\n@scope (.rx) {\n' + css.slice(cut) + '\n}\n' + read(join(here, 'review.css')),
);
const page =
  '<!doctype html><html lang="en" data-theme="clay.light"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta http-equiv="Content-Security-Policy" content="default-src \'none\'; script-src \'self\'; style-src \'self\' \'unsafe-inline\'; img-src \'self\' data:; connect-src \'none\'"><title>RebarX Settings · Window review</title><link rel="icon" href="data:,"><link rel="stylesheet" href="main.css"><link rel="stylesheet" href="review.css"></head><body><div id="guide" hidden></div><div id="root"></div><div id="parking" hidden>' +
  study +
  '</div><script defer src="main.js"></script></body></html>';
fs.writeFileSync(out + '/index.html', page);
console.log('Preview prepared', Object.keys(packs).length, 'packs', mark.length, 'mark paths.');
