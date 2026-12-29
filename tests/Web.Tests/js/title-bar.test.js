import { test, equal, until, browser, press, click, mouse } from './run.js';
import { openPage, expectFailures } from './page.js';
import { made } from './top-row.test.js';
import { settings } from './settings.data.js';
import { resize } from './drawing.js';

// The six roles from the drawn frame, in the order below.
const roles = ['background', 'foreground', 'tertiary-foreground', 'accent', 'destructive', 'destructive-foreground'];
const looks = {
  'clay.light': ['#faf9f5', '#141413', '#73726c', '#1f1e1d0d', '#7f2c28', '#ffffff'],
  'clay.dark': ['#262624', '#faf9f5', '#9c9a92', '#faf9f50f', '#ee8884', '#141413'],
  'supabase.light': ['#fdfdfd', '#030303', '#696969', '#0303030a', '#ab413e', '#fff9f8'],
  'supabase.dark': ['#131413', '#edefee', '#989a99', '#edefee0d', '#fa8880', '#090504'],
  'mbi.light': ['#ffffff', '#202020', '#707070', '#0000000d', '#7f2c28', '#ffffff'],
  'mbi.dark': ['#191919', '#f2f2f2', '#a1a1a1', '#ffffff13', '#ee8884', '#141413'],
  contrast: ['Canvas', 'CanvasText', 'GrayText', 'Highlight', 'Highlight', 'HighlightText'],
};
const names = ['minimize', 'maximize', 'close'];
async function open() {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(1100, 640), doc = page.document;
  const get = selector => doc.querySelector(selector), all = selector => [...doc.querySelectorAll(selector)];
  const theme = id => page.say({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: id === 'contrast',
    values: { '--window-dim': '#00000066', ...Object.fromEntries(roles.map((role, i) => ['--color-' + role, looks[id][i]])) } });
  const widths = (width, right = 0, over = false) => page.say({ t: 'widths', v: 1, sidebar: { width, over, edge: null },
    pane: { width: right, left: false, expanded: false, edge: null } });
  const caption = (over = '', held = false, active = true, maximized = false) => page.say({ t: 'caption', v: 1, over, held, active, maximized });
  theme('clay.light');
  widths(320);
  page.say(made());
  return { page, doc, get, all, theme, widths, caption };
}

test('Only the first caption makes room at the edge', async () => {
  const { get, all, caption } = await open();
  const end = () => get('.top-row > button').getBoundingClientRect().right;
  equal([all('.caps').length, end()], [0, 1092]);
  caption();
  equal(end(), 950);
  equal(all('.top-row + .caps > span').map(each => {
    const { x, y, width, height } = each.getBoundingClientRect();
    return [x, y, width, height === 44 || height === 45];
  }), [962, 1008, 1054].map(x => [x, 0, 46, true]));
});

test('The signs belong to the window alone', async () => {
  const { doc, get, caption } = await open();
  caption();
  equal(get('.caps').ariaHidden, 'true');
  get('.top-row > button').focus();
  await press('Tab');
  equal(doc.activeElement.closest('.top') === null, true);
});

test('Only maximize changes its sign for restore', async () => {
  const { all, caption } = await open();
  const paths = () => all('.caps path').map(path => path.getAttribute('d'));
  caption();
  const [first, middle, last] = paths();
  equal(paths(), ['M0 5.5h10', 'M.5.5h9v9h-9z', 'M0 0l10 10M10 0L0 10']);
  caption('', false, true, true);
  equal(paths(), [first, 'M.5 2.5h7v7h-7zM2.5 2.5v-2h7v7h-2', last]);
  equal(paths()[1] !== middle, true);
});

test('Controls and an overlay stop dragging', async () => {
  const { page, all, widths, caption } = await open();
  caption();
  const regions = selector => [...new Set(all(selector).map(each => page.getComputedStyle(each).getPropertyValue('app-region')))];
  equal(regions('.top, .top-title, .top-drag, .caps'), ['drag']);
  equal(regions('.top button, .top .button-split'), ['no-drag']);
  widths(280, 0, true);
  equal(regions('.top, .top *').includes('drag'), false);
  widths(0);
  equal(regions('.top'), ['drag']);
});

// While any tooltip is open WebView2 takes the drag regions away, so the title hears the pointer that comes from a button.
test('The title opens no tooltip once it drags', async () => {
  const { get, all, caption } = await open();
  const over = async selector => {
    const { x, y } = get(selector).getBoundingClientRect();
    await mouse('mouseMoved', x + 9, y + 9);
  };
  await over('.top-title');
  await until(() => get('.tip')?.textContent === 'Level 3 ducts / Ducts');
  caption();
  await over('.top-side button');
  await until(() => get('.tip > span')?.textContent === 'Collapse navigation');
  equal(get('.tip-key').textContent, 'Ctrl+B');
  await over('.top-title');
  await until(() => !get('.tip'));
  equal(all('.tip').length, 0);
});

test('The row folds before it touches the signs', async () => {
  const { page, get, widths, caption } = await open();
  caption();
  for (const [width, side, pane] of [[1000, 320, 332], [760, 420], [740, 420], [600, 0], [600, 280]]) {
    widths(side, pane, width === 600 && side > 0);
    await resize(page, width, 640);
    for (const main of [null, 'Read from the model']) {
      page.say(made(main));
      const row = get('.top-row');
      equal([width, side, main, row.scrollWidth <= row.clientWidth, get('.top-title').offsetWidth >= (width === 740 ? 56 : 60),
        get('.top-row > button').getBoundingClientRect().right], [width, side, main, true, true, width - 150]);
    }
  }
});

test('Frames and widths keep the same caption and state', async () => {
  const { page, get, widths, caption } = await open();
  caption('close', true, false, true);
  const caps = get('.caps'), before = caps.outerHTML;
  page.say(made('Read'));
  widths(280, 332);
  widths(0);
  equal([get('.caps') === caps, caps.outerHTML], [true, before]);
});

test('A card darkens all three places', async () => {
  const { page, get, caption } = await open();
  caption();
  equal(get('.caps').children.length, 3);
  const frame = made('Run');
  frame.page.main.confirm = { title: 'Run?', label: 'Run', text: null };
  page.say(frame);
  const pixels = async () => {
    const { data } = await browser('Page.captureScreenshot', { clip: { x: 962, y: 6, width: 138, height: 1, scale: 1 } });
    const picture = new Image(), context = document.createElement('canvas').getContext('2d');
    picture.src = 'data:image/png;base64,' + data;
    await picture.decode();
    context.drawImage(picture, 0, 0);
    return [5, 51, 97].map(x => context.getImageData(x, 0, 1, 1).data[0]);
  };
  const before = await pixels();
  await click(get('.top-main button'));
  equal(get('.card').open, true);
  equal((await pixels()).map((red, i) => red < before[i]), [true, true, true]);
});

test('Settings closes before a failed update removes it', async () => {
  const { page, get } = await open();
  expectFailures(page);
  page.say(structuredClone(settings));
  const dialog = get('dialog.settings'), bad = structuredClone(settings);
  bad.open = false;
  bad.sections[0].title = {};
  page.say(bad);
  equal([dialog.isConnected, dialog.open], [false, false]);
});

// Paint the translucent accent over the page before measuring the contrast.
test('Sign colours, press and contrast in every look', async () => {
  const { page, doc, all, caption, theme } = await open();
  const context = doc.createElement('canvas').getContext('2d'), probe = doc.createElement('span');
  doc.body.append(probe);
  const colour = value => { probe.style.color = value; return page.getComputedStyle(probe).color; };
  const light = (...layers) => {
    for (const layer of layers) { context.fillStyle = layer; context.fillRect(0, 0, 1, 1); }
    return context.getImageData(0, 0, 1, 1).data.slice(0, 3).reduce((sum, byte, i) => {
      const v = byte / 255;
      return sum + [0.2126, 0.7152, 0.0722][i] * (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
    }, 0.05);
  };
  for (const id of Object.keys(looks)) {
    theme(id);
    const contrast = id === 'contrast', [base, ink, quiet, accent, danger, onDanger] = looks[id].map(colour);
    for (const active of [true, false]) for (const held of [false, true]) for (const over of ['', ...names]) {
      caption(over, held, active);
      const caps = all('.caps > span');
      equal(caps.length, 3);
      caps.forEach((cap, i) => {
        const hot = names[i] === over, close = over === 'close';
        const ground = hot ? (close ? danger : accent) : contrast ? base : 'rgba(0, 0, 0, 0)';
        const sign = hot ? (close || contrast ? onDanger : ink) : active || contrast ? ink : quiet;
        const bg = page.getComputedStyle(cap).backgroundColor, stroke = page.getComputedStyle(cap.querySelector('path')).stroke;
        equal([id, over, bg, stroke], [id, over, ground, sign]);
        const style = page.getComputedStyle(cap);
        equal((contrast ? style.outlineStyle : style.boxShadow) !== 'none', held && hot);
        const ratio = light(base, bg) / light(stroke);
        equal(Math.max(ratio, 1 / ratio) >= 3, true);
      });
    }
  }
});
