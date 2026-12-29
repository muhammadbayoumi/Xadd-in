import { test, equal, click, mouse, press, browser, until } from './run.js';
import { openPage } from './page.js';
import { say as draw, drag, resize, SHEET, box } from './drawing.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';
import { ducts } from './tables.js';

// The regions of the built page. The test stands in for the window: it says each message of the widths itself.
const edges = { sidebar: { least: 216, most: 420 }, pane: { least: 332, most: 460 } };
const widths = (sidebar = {}, pane = {}) => ({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: edges.sidebar, ...sidebar },
  pane: { width: 332, left: false, expanded: false, edge: edges.pane, ...pane } });
const none = { width: 0, edge: null };

async function openRegions(width = 1100, height = 640) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(width, height);
  // Without its colour a border is none at all, and a width counts the border.
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: { '--color-border': 'rgb(4, 4, 4)' } });
  const get = (selector) => page.document.querySelector(selector);
  // x and width of the sidebar, the page and the pane; null for one with no box.
  const seen = () => ['.side', '.page', '.pane'].map((name) => {
    const at = get(name).getBoundingClientRect();
    return at.width === 0 ? null : [at.x, at.width];
  });
  const say = (sidebar, pane) => page.say(widths(sidebar, pane));
  const drags = () => page.sent.filter((each) => each.t === 'drag').map(({ edge, state, width: to }) => (to === undefined ? [edge, state] : [edge, state, to]));
  const edge = (name) => get(name === 'pane' ? '.pane > .edge' : '.side > .edge');
  // A button for the keyboard in a region, before what it holds.
  const button = (name) => {
    const made = Object.assign(page.document.createElement('button'), { id: 'in-' + name, textContent: name });
    get('.' + name).prepend(made);
    return made;
  };
  return { page, get, seen, say, drags, edge, button };
}

test('The sidebar lies over a pane on top and the page', async () => {
  const { page, get, say } = await openRegions();
  page.say(frame);
  for (const dock of ['top', 'bottom']) {
    say({ over: true, edge: null }, { dock, width: 1100, height: 250, edge: null });
    equal(['.side', '.over-press'].map(name => { const { y, height } = get(name).getBoundingClientRect(); return [y, height]; }), [[45, 595], [45, 595]]);
  }
});

test('With no widths the page has the window alone', async () => {
  const { page, get, seen } = await openRegions();
  equal(seen(), [null, [0, 1100], null]);
  page.say({ t: 'words', v: 1, text: 'Words' });
  const at = get('#words').getBoundingClientRect();
  equal([Math.round(at.x + at.width / 2), Math.round(at.y + at.height / 2), get('main').className], [550, 320, 'page']);
});

test('Resize tips explain the keys and stay clear', async () => {
  const { get, say, edge } = await openRegions();
  say();
  for (const name of ['sidebar', 'pane']) {
    const handle = edge(name), bounds = handle.getBoundingClientRect();
    handle.focus();
    await until(() => get('.tip')?.textContent === handle.getAttribute('aria-description'));
    const tip = get('.tip').getBoundingClientRect();
    equal(tip.height > 0 && (tip.right <= bounds.left || tip.left >= bounds.right), true);
    // The edge moves away from it.
    await press('ArrowRight');
    say(...(name === 'sidebar' ? [{ width: 336 }] : [{}, { width: 316 }]));
    await until(() => !get('.tip'));
    say();
  }
});

test('The regions stand at the widths they are given', async () => {
  const { page, get, seen, say } = await openRegions();
  say();
  equal(seen(), [[0, 320], [320, 448], [768, 332]]);
  equal(['.side', '.page', '.pane'].map((name) => get(name).getBoundingClientRect().height), [640, 640, 640]);
  // The window grows, and no message has come yet.
  await resize(page, 1200, 640);
  equal(seen(), [[0, 320], [320, 548], [868, 332]]);
  await resize(page, 1100, 640);
  say({}, { left: true });
  equal(seen(), [[0, 320], [652, 448], [320, 332]]);
  for (const left of [false, true]) {
    say({}, { width: 780, left, expanded: true, edge: null });
    equal(seen(), [[0, 320], null, [320, 780]]);
  }
});

test('Top and bottom panes resize vertically', async () => {
  const { page, get, seen, say, edge } = await openRegions();
  page.say(frame);
  const rect = name => get(name).getBoundingClientRect();
  const rows = () => ['.side', '.page', '.pane'].map(name => [rect(name).y, rect(name).height]);
  const sent = () => page.sent.filter(m => m.t === 'drag').map(m => [m.edge, m.state, m.height]);
  for (const dock of ['top', 'bottom']) {
    const top = dock === 'top';
    const pane = { dock, width: 780, height: 250, edge: { least: 160, most: 435 } };
    say({}, pane);
    equal(seen(), [[0, 320], [320, 780], [320, 780]]);
    equal(rows(), top ? [[45, 595], [295, 345], [45, 250]] : [[45, 595], [45, 345], [390, 250]]);
    const handle = edge('pane'), y = top ? 295 : 390;
    equal([handle.getAttribute('aria-orientation'), handle.getAttribute('aria-valuenow'), handle.ariaLabel], ['horizontal', '250', 'Side pane height']);
    page.sent.length = 0;
    await drag([[600, y], [640, y + (top ? 20 : -20)]]);
    equal(sent(), [['pane-height', 'moving', 270], ['pane-height', 'done', 270]]);
    page.sent.length = 0;
    handle.focus();
    await press('ArrowRight');
    await press(top ? 'ArrowDown' : 'ArrowUp');
    equal(sent(), [['pane-height', 'moving', 266], ['pane-height', 'done', 266]]);
    say({}, { ...pane, expanded: true, edge: null });
    equal([rect('.page').height, rect('.pane').height, rect('.pane').width], [0, 595, 780]);
    say({}, { ...pane, ...none });
    equal([rect('.page').height, rect('.pane').height], [595, 0]);
  }
});

test('In a small window the sidebar lies over the page', async () => {
  const { page, get, seen, say } = await openRegions(600, 400);
  say(none, { width: 280, edge: null });
  equal(seen(), [null, [0, 320], [320, 280]]);
  say({ over: true, edge: null }, none);
  equal(seen(), [[0, 320], [0, 600], null]);
  equal(page.document.elementFromPoint(100, 100).className, 'side');
});

test('A change of width leaves the page as it was', async () => {
  const { page, get, say } = await openRegions();
  say({}, none);
  const inside = page.document.createElement('div');
  inside.innerHTML = '<input id="cell"><div id="long"><p></p></div>';
  // By script: the page's own policy takes no style that is written in the markup.
  inside.querySelector('#long').style.cssText = 'height: 100px; overflow: auto';
  inside.querySelector('p').style.height = '2000px';
  get('.page').append(inside);
  get('#long').scrollTop = 500;
  get('#cell').focus();
  let changes = 0;
  new page.MutationObserver((list) => { changes += list.length; }).observe(get('.page'), { subtree: true, childList: true, attributes: true });
  for (const pane of [{}, { left: true }, { left: true, width: 400 }]) {
    say({}, pane);
    await new Promise((resolve) => setTimeout(resolve, 0));
    equal([page.document.activeElement.id, get('#long').scrollTop, changes], ['cell', 500, 0]);
  }
  say({}, { width: 780, expanded: true, edge: null });
  // Drawn hidden, and not only told so.
  await new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  equal(get('.page').getBoundingClientRect().width, 0);
  say();
  await new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  equal(get('#long').scrollTop, 500);
});

test('A drawing keeps its zoom when the pane opens', async () => {
  const { page, say } = await openRegions();
  say({}, none);
  draw(page, 'P1', SHEET);
  const scale = () => Math.round(box(page).querySelector('svg').getScreenCTM().a * 1000);
  const whole = scale();
  (box(page).querySelector('[tabindex]') ?? box(page)).focus();
  await press('+');
  await press('+');
  const zoomed = scale();
  say();
  await new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  equal([zoomed > whole, scale()], [true, zoomed]);
});

test('Ctrl+B and the toggle recall the last work area', async () => {
  const { page, get, say } = await openRegions();
  say();
  page.say(frame);
  page.say(ducts);
  page.say(pane);
  draw(page, 'Plan', SHEET);
  const toggle = get('.top-side > button'), work = get('[role=grid]');
  page.sent.length = 0;
  work.focus();
  await press('Ctrl+B');
  get('.pane .drawing').focus();
  await press('Ctrl+B');
  await click(toggle);
  work.focus();
  await click(toggle);
  equal(page.sent.filter(m => m.t === 'press').map(m => [m.button, m.paneActive ?? false]),
    [false, true, true, false].map(active => [frame.sidebar.press, active]));
});

test('Another page keeps the pane only where the user is', async () => {
  const { page, get, say } = await openRegions();
  say();
  page.say(frame);
  page.say(ducts);
  page.say(pane);
  draw(page, 'Plan', SHEET);
  const asked = async () => {
    page.sent.length = 0;
    await press('Ctrl+B');
    return page.sent.filter(m => m.t === 'press').map(m => m.paneActive ?? false);
  };
  const turn = to => page.say({ ...frame, open: { ...frame.open, page: to } });
  get('.pane .drawing').focus();
  turn('another');
  equal([!!page.document.activeElement.closest('.pane'), await asked()], [true, [true]]);
  get('.top-side > button').focus();
  turn('a third');
  equal(await asked(), [false]);
});

test('A press says which side is in use, an edge not', async () => {
  const { page, get, say, edge } = await openRegions();
  say();
  page.say(frame);
  page.say(ducts);
  page.say(pane);
  draw(page, 'Plan', SHEET);
  const after = async (element) => {
    element?.dispatchEvent(new page.PointerEvent('pointerdown', { bubbles: true, button: 2 }));
    page.sent.length = 0;
    await press('Ctrl+B');
    return page.sent.filter(m => m.t === 'press').map(m => m.paneActive ?? false)[0];
  };
  // Until then the page may still put the focus in its table.
  get('[role=grid]').focus();
  const seen = [];
  for (const element of [get('.pane .drawing'), get('[role=grid]'), edge('pane'), get('.pane .drawing'), edge('sidebar')]) seen.push(await after(element));
  equal(seen, [true, false, false, true, true]);
  say({}, none);
  say();
  equal(await after(null), false);
});

test('A dragged edge asks, and does not move by itself', async () => {
  const { seen, say, drags, page } = await openRegions();
  say();
  await drag([[320, 300], [350, 300], [280, 300]]);
  equal([drags(), seen()[0]], [[['sidebar', 'moving', 350], ['sidebar', 'moving', 280], ['sidebar', 'done', 280]], [0, 320]]);
  page.sent.length = 0;
  await drag([[768, 300], [700, 300]]);
  equal(drags(), [['pane', 'moving', 400], ['pane', 'done', 400]]);
  page.sent.length = 0;
  say({}, { left: true });
  await drag([[652, 300], [700, 300]]);
  equal(drags(), [['pane', 'moving', 380], ['pane', 'done', 380]]);
});

test('A press says nothing, a double one puts it back', async () => {
  const { say, drags } = await openRegions();
  say();
  await drag([[320, 300]]);
  await drag([[320, 300], [320, 310], [320, 340]]);  // up and down asks for the same width
  await drag([[320, 300], [350, 300]], 'right');
  equal(drags(), []);
  for (const clickCount of [1, 2]) {
    await mouse('mousePressed', 320, 300, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', 320, 300, { button: 'left', clickCount });
  }
  equal(drags(), [['sidebar', 'restored']]);
});

test('One pointer drags at a time', async () => {
  const { page, say, drags, edge } = await openRegions();
  say();
  // A pen and a mouse, as the page hears them. Edge's own commands have one pointer, so its capture is stood in for.
  const handle = edge('sidebar');
  handle.setPointerCapture = () => {};
  const hears = (type, pointerId, clientX) => handle.dispatchEvent(new page.PointerEvent(type, { bubbles: true, cancelable: true, pointerId, clientX, button: 0 }));
  hears('pointerdown', 7, 320);
  hears('pointermove', 7, 350);
  hears('pointerdown', 1, 320);
  hears('pointermove', 1, 400);
  hears('lostpointercapture', 1, 400);
  hears('lostpointercapture', 7, 350);
  equal(drags(), [['sidebar', 'moving', 350], ['sidebar', 'done', 350]]);
});

test('A drag leaves the focus and selects nothing', async () => {
  const { page, get, say } = await openRegions();
  say();
  page.say({ t: 'words', v: 1, text: 'Words that could be selected' });
  get('.page').append(Object.assign(page.document.createElement('input'), { id: 'cell' }));
  get('#cell').focus();
  await drag([[320, 300], [600, 320]]);
  equal([page.document.activeElement.id, String(page.getSelection())], ['cell', '']);
});

test('The arrow keys move an edge, and save once', async () => {
  const { page, say, drags, edge } = await openRegions();
  const after = async (key) => { page.sent.length = 0; await press(key); return drags(); };
  say();
  edge('pane').focus();
  equal(await after('ArrowLeft'), [['pane', 'moving', 348], ['pane', 'done', 348]]);
  equal(await after('ArrowRight'), [['pane', 'moving', 316], ['pane', 'done', 316]]);
  for (const key of ['Ctrl+ArrowLeft', 'Alt+ArrowLeft', 'Shift+ArrowLeft', 'ArrowUp']) equal([key, await after(key)], [key, []]);
  say({}, { left: true });
  equal(await after('ArrowRight'), [['pane', 'moving', 348], ['pane', 'done', 348]]);
  // Held: the window answers each move, and hears one end.
  page.sent.length = 0;
  const key = { key: 'ArrowRight', windowsVirtualKeyCode: 39 };
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...key });
  say({}, { left: true, width: 348 });
  // Another key that goes down and up meanwhile ends nothing.
  await press('x');
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...key, autoRepeat: true });
  await browser('Input.dispatchKeyEvent', { type: 'keyUp', ...key });
  equal(drags(), [['pane', 'moving', 348], ['pane', 'moving', 364], ['pane', 'done', 364]]);
});

test('A handle hidden while it is held still ends', async () => {
  const { page, say, drags } = await openRegions();
  say();
  const held = { button: 'left', buttons: 1 };
  await mouse('mouseMoved', 320, 300);
  await mouse('mousePressed', 320, 300, { ...held, clickCount: 1 });
  await mouse('mouseMoved', 340, 300, held);
  say({ edge: null });
  await new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  await mouse('mouseMoved', 341, 300, held);
  await mouse('mouseReleased', 341, 300, { button: 'left', clickCount: 1 });
  equal(drags().filter(([, state]) => state === 'done').length, 1);
});

test('A handle says its name and how far it goes', async () => {
  const { page, say, edge, button } = await openRegions();
  say();
  const says = (name) => ['aria-label', 'aria-valuemin', 'aria-valuemax', 'aria-valuenow', 'role'].map((each) => edge(name).getAttribute(each));
  equal([says('sidebar'), says('pane')], [['Navigation width', '216', '420', '320', 'separator'], ['Side pane width', '332', '460', '332', 'separator']]);
  const at = edge('sidebar').getBoundingClientRect();
  equal([at.x, at.width, edge('pane').getBoundingClientRect().x], [315, 8, 765]);
  for (const name of ['side', 'page']) button(name);
  say({ edge: null }, none);
  page.document.getElementById('in-side').focus();
  await press('Tab');
  equal([page.document.activeElement.id, edge('sidebar').getBoundingClientRect().width], ['in-page', 0]);
});

test('Tab goes the way the regions stand', async () => {
  const { page, say, button } = await openRegions();
  for (const name of ['side', 'page', 'pane']) button(name);
  for (const [left, order] of [[false, ['in-side', 'in-page', 'in-pane']], [true, ['in-side', 'in-pane', 'in-page']]]) {
    say({ edge: null }, { left, edge: null });
    page.document.getElementById('in-side').focus();
    const seen = ['in-side'];
    for (let at = 0; at < 2; at++) {
      await press('Tab');
      seen.push(page.document.activeElement.id);
    }
    equal([left, seen], [left, order]);
  }
});

test('Tab reaches a sidebar over the page first', async () => {
  const { page, say, button } = await openRegions(600, 400);
  for (const name of ['side', 'page', 'pane']) button(name);
  for (const left of [false, true]) {
    say({ over: true, edge: null }, { width: 280, left, edge: null });
    page.document.getElementById('in-side').focus();
    await press('Tab');
    equal(page.document.activeElement.closest('.page, .pane') === null, true);
  }
});

test('A key move ends when its handle goes', async () => {
  const { page, say, drags, edge } = await openRegions();
  const key = { key: 'ArrowRight', windowsVirtualKeyCode: 39 };
  for (const end of [() => say({ edge: null }), () => edge('sidebar').blur()]) {
    say();
    page.sent.length = 0;
    edge('sidebar').focus();
    await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', ...key });
    end();
    equal(drags(), [['sidebar', 'moving', 336], ['sidebar', 'done', 336]]);
    await browser('Input.dispatchKeyEvent', { type: 'keyUp', ...key });
    equal(drags().length, 2);
  }
});

test('The page stays the same behind an expanded pane', async () => {
  const { page, get, say } = await openRegions();
  page.say({ t: 'words', v: 1, text: 'Words' });
  say();
  const words = get('#words');
  const line = (side) => page.getComputedStyle(get('.pane'))[side];
  equal([line('borderLeftWidth'), line('borderRightWidth')], ['1px', '0px']);
  say({}, { left: true });
  equal([line('borderLeftWidth'), line('borderRightWidth')], ['0px', '1px']);
  say({}, { width: 780, expanded: true, edge: null });
  equal([line('borderLeftWidth'), line('borderRightWidth')], ['0px', '0px']);
  say();
  equal([get('#words') === words, words.textContent], [true, 'Words']);
});

test('What is wide in the page pushes no region', async () => {
  const { page, get, seen, say } = await openRegions();
  const wide = page.document.createElement('div');
  wide.style.width = '3000px';
  get('.page').append(wide);
  say();
  equal(seen(), [[0, 320], [320, 448], [768, 332]]);
});

test('The sidebar has the colours it is sent', async () => {
  const { page, get, say, edge } = await openRegions();
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: { '--window-side': 'rgb(1, 1, 1)', '--color-background': 'rgb(2, 2, 2)',
    '--window-shadow': 'rgb(3, 3, 3)', '--color-border': 'rgb(4, 4, 4)', '--color-ring': 'rgb(5, 5, 5)' } });
  say();
  const side = page.getComputedStyle(get('.side'));
  equal([side.backgroundColor, side.boxShadow, side.borderRightColor], ['rgb(1, 1, 1)', 'none', 'rgb(4, 4, 4)']);
  edge('pane').focus();
  await press('ArrowLeft');
  equal(page.getComputedStyle(edge('pane')).backgroundImage.includes('rgb(5, 5, 5) 3px, rgb(5, 5, 5) 5px'), true);
  say({ over: true, edge: null }, none);
  equal([side.backgroundImage, side.backgroundColor, side.boxShadow], ['linear-gradient(rgb(1, 1, 1), rgb(1, 1, 1))', 'rgb(2, 2, 2)', 'rgb(3, 3, 3) 0px 8px 24px 0px']);
});
