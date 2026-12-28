import { browser, click, equal, mouse, press, test, type, until } from './run.js';
import { openPage } from './page.js';
import { full } from './frame.data.js';
import { pane } from './pane.data.js';
import { settings } from './settings.data.js';
import { ducts, sizes, tableOf } from './tables.js';
import { say as draw, SHEET } from './drawing.js';

const grid = '[role=grid]', current = '.side [aria-current=page]', first = '.top-side button', tab = '.pane [role=tab][aria-selected=true]';
const words = { t: 'words', v: 1, text: 'Done' };
const loading = { ...full, page: { ...full.page, state: 'loading' } };
const question = { ...full, page: { ...full.page, main: { ...full.page.main, confirm: { title: 'Continue?', text: null, label: 'Continue' } } } };

// atStart: the window opens with "Side pane at start" on, so the pane is open when the first frame comes.
async function open(width = 1100, height = 640, tables = true, id = 'clay.light', atStart = false) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(width, height), doc = page.document;
  const get = selector => doc.querySelector(selector), all = selector => [...doc.querySelectorAll(selector)];
  const active = () => doc.activeElement;
  const check = selector => equal(active().matches(selector) ? selector : active().outerHTML.slice(0, 120), selector);
  // Under 600 logical pixels an open side pane has the page's room by itself: the window says it is expanded, as wide as the
  // window, with no edge to drag.
  const alone = atStart && width < 600;
  const widths = (side = width === 1100 ? 260 : 0, right = width === 1100 ? 332 : alone ? width : 0, left = false, expanded = alone) =>
    page.say({ t: 'widths', v: 1, sidebar: { width: side, over: width < 1100, edge: side && width === 1100 ? { least: 216, most: 420 } : null },
      pane: { width: right, expanded, left, edge: right && !expanded ? { least: 332, most: 460 } : null } });
  page.say({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: id === 'contrast',
    values: { '--color-ring': 'rgb(23, 81, 195)', '--drawing-focus': 'rgb(23, 81, 195)', '--color-border': 'rgb(4, 4, 4)' } });
  widths();
  page.say(full);
  if (tables) { page.say(ducts); page.say(sizes); }
  page.say(pane);
  draw(page, 'Plan', SHEET);
  await new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  return { page, doc, get, all, active, check, widths };
}

function withShortcut(on) {
  return { ...full, page: { ...full.page, more: [{ ...full.page.more[0], key: 'Ctrl+Enter', on }] } };
}

async function confirmBeforePress(on) {
  const { page, get } = await open();
  page.say(withShortcut(on));
  get(grid).focus();
  await type('102');
  page.sent.length = 0;
  await press('Ctrl+Enter');
  equal(page.sent.slice(-2).map(m => [m.t, m.text ?? m.button]), [['typed', '102'], ['press', 2]]);
  equal(get('.table-editor input:focus'), null);
}

test('Ctrl+Enter types before a disabled action', () => confirmBeforePress(false));
test('Ctrl+Enter types before an enabled action', () => confirmBeforePress(true));

test('Held Ctrl+Enter presses once and keeps the row', async () => {
  const { page, get } = await open();
  page.say(withShortcut(true));
  get(grid).focus();
  await press('Ctrl+Enter', { times: 3 });
  equal(page.sent.filter(m => m.t === 'press').map(m => m.button), [2]);
  equal(get('[data-cursor]').parentElement.dataset.row, '1');
});

test('Other frame keys leave an open cell alone', async () => {
  const { page, get } = await open();
  page.say({ ...full, sidebar: { ...full.sidebar, key: 'Ctrl+B' }, back: { ...full.back, key: 'Alt+ArrowLeft', on: true } });
  get(grid).focus();
  await type('77');
  await press('Ctrl+B');
  await press('Alt+ArrowLeft');
  equal(page.sent.filter(m => ['typed', 'press'].includes(m.t)).map(m => m.button), [5, 3]);
  equal(get('.table-editor input:focus').value, '77');
});

test('Held Ctrl+Enter in an open cell acts once', async () => {
  const { page, get } = await open();
  page.say(withShortcut(true));
  get(grid).focus();
  await type('102');
  page.sent.length = 0;
  await press('Ctrl+Enter', { times: 3 });
  equal(page.sent.filter(m => ['typed', 'press'].includes(m.t)).map(m => m.t), ['typed', 'press']);
});

test('Ctrl+Enter takes the choice marked in the list', async () => {
  const { page, get } = await open();
  page.say(withShortcut(true));
  await click(get('[data-row="1"] [data-at="1"]'));
  await press('F4');
  await press('ArrowDown');
  equal(get('.list:popover-open [data-current]').textContent, 'B');
  page.sent.length = 0;
  await press('Ctrl+Enter');
  equal(page.sent.filter(m => ['typed', 'press'].includes(m.t)).map(m => [m.t, m.text ?? m.button]), [['typed', 'B'], ['press', 2]]);
});

test('An open menu keeps Ctrl+Enter from the page', async () => {
  const { page, get } = await open();
  page.say(withShortcut(true));
  get('.nav-foot').focus();
  await press('ArrowDown');
  await until(() => get('.menu:popover-open'));
  await press('Ctrl+Enter');
  equal(page.sent.filter(m => m.t === 'press'), []);
});

test('Ctrl+Enter of the number pad acts too', async () => {
  const { page, get } = await open();
  page.say(withShortcut(true));
  get(grid).focus();
  page.sent.length = 0;
  get(grid).dispatchEvent(new page.KeyboardEvent('keydown', { key: 'Enter', code: 'NumpadEnter', keyCode: 13, ctrlKey: true, bubbles: true, cancelable: true }));
  equal(page.sent.filter(m => m.t === 'press').map(m => m.button), [2]);
});

async function rowPress() {
  const { page, get } = await open();
  page.say(withShortcut(true));
  get(grid).focus();
  await type('102');
  await press('Ctrl+Enter');
  equal(page.sent.at(-1).rowKey, true);
  await type('9');
  equal(get('.table-editor input:focus'), null);
  return { page, get };
}

test('Ctrl+Enter holds keys until the cursor moves', async () => {
  const { page, get } = await rowPress();
  page.say({ t: 'answer', v: 1, page: 'ducts', id: 'ducts', edit: 1, cells: [] });
  await type('8');
  equal(get('.table-editor input:focus'), null);
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 2, column: 'Length' });
  await type('7');
  equal(get('.table-editor input:focus').value, '7');
  equal(get('[data-cursor]').parentElement.dataset.row, '2');
});

test('A refused Ctrl+Enter leaves the cell usable', async () => {
  const { page, get } = await rowPress();
  page.say({ t: 'answer', v: 1, page: 'ducts', id: 'ducts', edit: 1, state: 'refused', cells: [
    { row: 1, at: 0, state: 'refused', text: '102', held: 'D-01', reason: 'Already used.' },
  ] });
  await type('7');
  equal(get('.table-editor input:focus').value, '7');
  equal(get('[data-row="1"] [data-at="0"]').hasAttribute('data-cursor'), true);
});

test('The cell recovers if Ctrl+Enter gets no reply', async () => {
  const { get } = await rowPress();
  await new Promise(resolve => setTimeout(resolve, 1100));
  await type('7');
  equal(get('.table-editor input:focus').value, '7');
  equal(get('[data-row="1"] [data-at="0"]').hasAttribute('data-cursor'), true);
});

test('The first frame waits for the table', async () => {
  const { page, check, get } = await open(1100, 640, false);
  check('.page-room');
  page.say(ducts);
  await Promise.resolve();
  check(grid);
  await press('ArrowDown');
  equal(get('[data-cursor]').parentElement.dataset.row, '2');
});

test('F6 goes both ways in the order on screen', async () => {
  const { get, widths, check } = await open();
  get(grid).focus();
  for (const key of ['F6', 'Shift+F6']) {
    for (const stop of key === 'F6' ? ['.pane *', first, current, grid] : [current, first, '.pane *', grid]) {
      await press(key);
      check(stop);
    }
  }
  widths(260, 332, true);
  get(first).focus();
  for (const stop of [current, '.pane *', grid]) { await press('F6'); check(stop); }
});

test('A round trip remembers the second table', async () => {
  const { all, active, check } = await open();
  const second = all(grid)[1];
  second.focus();
  await press('F6', { times: 3 });
  check('.pane *');
  const held = active();
  await press('Ctrl+F6');
  equal(active() === held, true);
  for (let i = 0; i < 3; i++) await press('F6');
  equal(active() === second, true);
});

// Two tables of one page, both longer than the page is high.
const longTable = (id, columns) => ({ ...tableOf(40, columns), page: 'ducts', tables: ['ducts', 'sizes'], id });

async function typing(columns = 4, at = 1) {
  const frame = await open(1100, 640, false), { page, get, all } = frame;
  page.say(longTable('ducts', columns));
  page.say(longTable('sizes', columns));
  const cell = (row, column = at) => all('.table')[1].querySelector(`[data-row="${row}"] [data-at="${column}"]`);
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'sizes', row: 12, column: 'C' + at });
  await type('77');
  equal(frame.active().matches('.table-editor input'), true);
  const typed = () => page.sent.filter(({ t }) => t === 'typed').map(({ table, row, column, text }) => [table, row, column, text]);
  const places = () => [get('.tables').scrollTop, ...all('.table-card').map(card => card.scrollLeft)];
  return { ...frame, cell, typed, places };
}

async function clickAnotherRow(columns, at) {
  const { all, active, cell, typed, places } = await typing(columns, at);
  const before = places();
  equal([before[0] > 0, before[2] > 0], [true, columns === 12]);
  await click(cell(9));
  equal(active() === all(grid)[1], true);
  equal(all('[data-cursor]').map(each => each.parentElement.dataset.row), ['1', '9']);
  equal([places(), typed()], [before, [['sizes', 12, 'C' + at, '77']]]);
}

test('A click ends typing on its own row', () => clickAnotherRow(4, 1));
test('The same in a table scrolled sideways', () => clickAnotherRow(12, 10));

test('A click on a button ends typing and stays there', async () => {
  const { get, active, typed, places } = await typing();
  const before = places();
  await click(get(first));
  equal(active() === get(first), true);
  equal([places(), typed()], [before, [['sizes', 12, 'C1', '77']]]);
});

test('A click on empty ground ends typing in place', async () => {
  const { page, get, check, typed, places } = await typing();
  const before = places(), { right, bottom } = get('.status').getBoundingClientRect();
  equal(page.document.elementFromPoint(right - 4, bottom - 4) === get('.status'), true);
  await mouse('mousePressed', right - 4, bottom - 4, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', right - 4, bottom - 4, { button: 'left', clickCount: 1 });
  check('body');
  equal([places(), typed()], [before, [['sizes', 12, 'C1', '77']]]);
});

test('F6 comes back to the table that was typed in', async () => {
  const { all, active, typed } = await typing();
  await press('F6');
  await press('Shift+F6');
  equal(active() === all(grid)[1], true);
  equal(typed(), [['sizes', 12, 'C1', '77']]);
});

test('F6 is always taken, but not with Alt or Windows', async () => {
  const { page, get, active, check } = await open();
  const send = fields => active().dispatchEvent(new page.KeyboardEvent('keydown', { key: 'F6', bubbles: true, cancelable: true, ...fields }));
  get(grid).focus();
  for (const held of ['altKey', 'metaKey']) {
    equal(send({ [held]: true }), true);
    check(grid);
  }
  equal(send({ repeat: true }), false);
  check(grid);
  get('.nav-foot').focus();
  await press('ArrowDown');
  await until(() => get('.menu:popover-open'));
  equal(send({}), false);
  check('.menu button');
});

test('An empty page comes before its status line', async () => {
  const { page, get, check } = await open(1100, 640, false);
  page.say({ ...full, status: [{ ...full.status[0], opensTab: 'issues' }] });
  get(current).focus();
  await press('F6');
  check('.page-room');
  await press('Tab');
  check('.status-item');
});

test('Popups and dialogs keep F6', async () => {
  const { page, get, active } = await open();
  const stays = async selector => {
    await until(() => get(selector)?.checkVisibility());
    const held = active();
    await press('F6');
    equal(active() === held && get(selector)?.checkVisibility(), true);
    await press('Escape');
  };
  get('.nav-foot').focus();
  await press('ArrowDown');
  await stays('.menu:popover-open');
  page.say({ ...pane, views: Array.from({ length: 10 }, (_, i) => ({ id: String(i), title: 'View ' + i })), view: '0' });
  await until(() => get('.pane .dropdown')?.checkVisibility());
  get('.pane .dropdown').focus();
  await press('Enter');
  await stays('.list:popover-open');
  page.say(question);
  get('.top-main button').click();
  await stays('dialog[open]');
  page.say(settings);
  await stays('.settings[open]');
});

test('Closing the drawing returns to the pane button', async () => {
  const { get, check, widths } = await open();
  get('.pane .drawing').focus();
  check('.drawing');
  widths(260, 0);
  await Promise.resolve();
  check('.top [aria-label="Side pane"]');
});

test('A lost pane stop falls back to the tab or top', async () => {
  const { page, get, check, widths } = await open();
  page.say({ ...full, sidePane: null });
  const drawing = get('.pane .drawing');
  drawing.focus();
  drawing.hidden = true;
  await Promise.resolve();
  check('.pane [role=tab]');
  widths(260, 0);
  await Promise.resolve();
  check(first);
});

test('Under 600 a pane open at start has the focus', async () => {
  // As "Side pane at start" has the window: the pane is open when the first frame comes.
  const { check } = await open(599, 640, true, 'clay.light', true);
  check(tab);
});

test('A frame by itself takes no focus in the pane', async () => {
  // A press on an empty place of the pane, to scroll it by the arrows: on the tabs they would open another tab.
  const { page, get, check } = await open(599, 640, true, 'clay.light', true);
  get(tab).blur();
  check('body');
  page.say({ ...full, status: [{ ...full.status[0], text: 'Checked' }] });
  check('body');
});

// Enter on a status item that opens a tab, at 599 wide. between: what passes between the window's two answers, the widths that
// open the pane over the page and the frame that draws its tabs. held: what has the focus when the frame comes.
async function fromStatus(between, held) {
  const frame = await open(599, 640, false), { page, get, check, widths } = frame;
  // As the window has it while the pane is closed: no tab is open, so the pane draws no tabs.
  const issues = [{ ...full.status[0], opensTab: 'issues' }];
  page.say({ ...full, open: { ...full.open, tab: null }, status: issues });
  get('button.status-item').focus();
  await press('Enter');
  equal(page.sent.at(-1), { t: 'open', v: 1, project: 'project-1', page: '', tab: 'issues' });
  widths(0, 599, false, true);
  await between(page);
  check(held);
  page.say({ ...full, open: { ...full.open, tab: 'issues' }, status: issues });
  return frame;
}

test('Under 600 a status item gives the pane the focus', async () => {
  // The frame comes in the window's next turn: the page is hidden, and the browser has not drawn yet.
  const { check } = await fromStatus(() => Promise.resolve(), 'button.status-item');
  check(tab);
});

test('The same when the frame comes after a drawing', async () => {
  // Drawn away, the item no longer has the focus: the browser leaves it on the document.
  const drawn = page => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  const { check } = await fromStatus(drawn, 'body');
  check(tab);
});

test('At 1100 a pane at start leaves focus on the page', async () => {
  const { check } = await open(1100, 640, true, 'clay.light', true);
  check(grid);
});

test('Under 600 the pane button keeps the focus', async () => {
  const { page, get, check, widths } = await open(599, 640, false);
  get('.top [aria-label="Side pane"]').focus();
  await press('Enter');
  equal(page.sent.at(-1), { t: 'press', v: 1, button: full.sidePane.press, confirmed: false });
  widths(0, 599, false, true);
  await Promise.resolve();
  page.say(full);
  check('.top [aria-label="Side pane"]');
});

test('From nowhere F6 skips handles and empty regions', async () => {
  const { page, get, check } = await open();
  get(grid).blur();
  await press('Shift+F6');
  check('.pane [role=tab]');
  get('.pane [role=tab]').blur();
  await press('F6');
  check(first);
  page.say({ ...full, projects: [], top: [], account: null, open: null });
  await press('F6');
  check(grid);
});

test('Focus follows a replacement and waits on words', async () => {
  const { page, get, check } = await open();
  get(grid).focus();
  page.say(tableOf(3));
  await Promise.resolve();
  check(grid);
  page.say(words);
  await Promise.resolve();
  check('.page-room');
  page.say(ducts);
  await Promise.resolve();
  check(grid);
});

test('Loading gives back the same input', async () => {
  const { page, doc, get, check, active } = await open();
  const box = doc.createElement('input');
  get('.page-body').append(box);
  box.focus();
  page.say(loading);
  await until(() => get('.loading')?.checkVisibility());
  check('.page-room');
  page.say(full);
  await Promise.resolve();
  equal(active() === box, true);
});

test('A page that was loading gives its table the keys', async () => {
  const { page, get, check } = await open();
  const other = { ...loading, open: { ...full.open, page: 'fittings' } };
  get(grid).focus();
  page.say(other);
  await until(() => get('.loading')?.checkVisibility());
  check('.page-room');
  page.say({ ...other, page: full.page });
  page.say({ ...tableOf(3), page: 'fittings' });
  await Promise.resolve();
  check(grid);
  await press('ArrowDown');
  equal(get('[data-cursor]').parentElement.dataset.row, '2');
});

test('After a start page the table has the keys', async () => {
  const { page, get, check } = await open();
  const other = { ...full, open: { ...full.open, page: 'fittings' } };
  get(grid).focus();
  page.say({ ...other, page: { ...full.page, start: { title: 'Start', text: null, notice: null, actions: [], choice: null } } });
  await Promise.resolve();
  check('.page-room');
  page.say(other);
  page.say({ ...tableOf(3), page: 'fittings' });
  await Promise.resolve();
  check(grid);
});

test('Loading under a banner gives the table back', async () => {
  const { page, all, active, check } = await open();
  const banners = [{ id: 'one', kind: 'warning', text: 'Look', actions: [], close: 90 }];
  page.say({ ...full, page: { ...full.page, banners } });
  const second = all(grid)[1];
  second.focus();
  page.say({ ...loading, page: { ...loading.page, banners } });
  await Promise.resolve();
  check('.page-room');
  page.say({ ...full, page: { ...full.page, banners } });
  await Promise.resolve();
  equal(active() === second, true);
});

const half = { ...longTable('sizes', 4), draft: { row: 2, at: 1, text: '42' } };

test('A half-typed cell of the second table has the keys', async () => {
  const { page, check, active } = await open(1100, 640, false);
  page.say(ducts);
  await Promise.resolve();
  check(grid);
  page.say(half);
  await Promise.resolve();
  check('.table-editor input');
  await type('1');
  equal(active().value, '421');
});

test('A half-typed cell takes no keys from the user', async () => {
  for (const act of [() => press('ArrowDown'), get => click(get('[data-row="2"] [data-at="0"]'))]) {
    const { page, get, active } = await open(1100, 640, false);
    page.say(ducts);
    await Promise.resolve();
    await act(get);
    page.say(half);
    await Promise.resolve();
    equal(active() === get(grid), true);
  }
});

test('A sidebar edge that goes gives the row the focus', async () => {
  const { page, get, check } = await open();
  get('.side > .edge').focus();
  check('.edge');
  page.say({ t: 'widths', v: 1, sidebar: { width: 260, over: false, edge: null }, pane: { width: 332, expanded: false, left: false, edge: null } });
  await Promise.resolve();
  check(current);
});

test('A button and a click on empty ground keep focus', async () => {
  const { page, get, check } = await open();
  get(first).focus();
  page.say(tableOf(3));
  await Promise.resolve();
  check(first);
  get(grid).focus();
  await mouse('mousePressed', 400, 570, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', 400, 570, { button: 'left', clickCount: 1 });
  check('body');
  page.say(ducts);
  await Promise.resolve();
  check('body');
});

test('Sidebar arrows move and fold without opening', async () => {
  const { get, page, active } = await open();
  get(current).nextElementSibling.focus();
  page.sent.length = 0;
  for (const [key, title, expanded] of [['Down', 'Pressure loss', null], ['Left', 'Ducts', 'true'], ['Left', 'Ducts', 'false'],
    ['Left', 'Level 3 ducts', 'true'], ['Right', 'Ducts', 'false'], ['Right', 'Ducts', 'true']]) {
    await press('Arrow' + key);
    equal([active().textContent, active().ariaExpanded], [title, expanded]);
  }
  equal(page.sent, []);
});

test('Sidebar ends and letters on two layouts', async () => {
  const { get, page, active } = await open();
  get('.side .nav-row').focus();
  for (const [key, title] of [['ArrowUp', 'New'], ['End', 'Start'], ['ArrowDown', 'Start'], ['Home', 'New'], ['p', 'Pressure loss']]) {
    await press(key);
    equal(active().textContent, title);
  }
  let taken;
  page.addEventListener('keydown', event => { taken = event.defaultPrevented; });
  await press('Alt+ArrowLeft');
  equal(taken, false);
  page.say({ ...full, projects: [{ ...full.projects[0], title: 'برج' }] });
  await press('f', { as: 'ب' });
  equal(active().textContent, 'برج');
});

test('Only the sidebar and top remain above the page', async () => {
  const { get, check, widths, active } = await open(600, 400);
  get(grid).focus();
  widths(320);
  await Promise.resolve();
  check(current);
  await press('F6');
  check(first);
  await press('F6');
  check(current);
  get('.nav-foot').focus();
  await press('Tab');
  equal(active().closest('.page, .pane') === null, true);
  get(current).focus();
  widths();
  check(first);
});

test('Edge names the window, regions and stops', async () => {
  const { page } = await open();
  const { frameTree } = await browser('Page.getFrameTree');
  const { nodes } = await browser('Accessibility.getFullAXTree', { frameId: frameTree.childFrames[0].frame.id });
  const role = node => node.role.value, name = node => node.name?.value;
  const has = (node, key, value) => node.properties?.some(p => p.name === key && p.value.value === value);
  equal(name(nodes[0]), 'Level 3 ducts / Ducts');
  equal(nodes.filter(node => role(node) === 'heading' && has(node, 'level', 1)).length, 1);
  const regions = nodes.filter(node => ['banner', 'main', 'complementary'].includes(role(node)));
  equal(regions.map(node => [role(node), name(node)]), [['banner', ''], ['complementary', 'Navigation'], ['main', ''], ['complementary', 'Side pane']]);
  for (const region of regions) {
    const seen = new Set();
    function visit(node, tree) {
      if (has(node, 'focusable', true)) {
        const key = role(node) + ' ' + name(node);
        if (!name(node) || (!tree && seen.has(key))) throw new Error('Unnamed or repeated: ' + key);
        seen.add(key);
      }
      for (const id of node.childIds) visit(nodes.find(each => each.nodeId === id), tree || role(node) === 'navigation');
    }
    visit(region, false);
    equal(seen.size > 0, true);
  }
  page.say({ ...full, open: null, page: null });
  equal(page.document.title, 'Window');
});

test('Only the changed status item speaks', async () => {
  const { page, doc, widths } = await open();
  const observer = new MutationObserver(() => {});
  observer.observe(doc.body, { subtree: true, childList: true, characterData: true, attributes: true });
  const changes = () => observer.takeRecords().map(({ target }) => target.nodeType === 1 ? target : target.parentElement)
    .filter(node => node?.closest('[role=status], [role=alert], [aria-live]'));
  page.say(structuredClone(full));
  equal(changes().length, 0);
  widths(280);
  equal(changes().length, 0);
  page.say({ ...full, status: [{ ...full.status[0], text: 'Updated' }] });
  const changed = changes();
  equal(changed.length > 0 && changed.every(node => node.closest('.status-item')?.textContent === 'Updated'), true);
});

// A real Tab at each step, including the first. Leaving the iframe ends the round.
async function walk({ get, active }, see) {
  get(first).focus();
  await press('Tab');
  await press('Shift+Tab');
  const seen = new Set();
  while (active().tagName !== 'BODY' && !seen.has(active())) {
    seen.add(active());
    const stop = active();
    await see(stop);
    // Tab visits the writable cells before leaving the grid.
    do { await press('Tab'); } while (stop.matches(grid) && active() === stop);
  }
  equal([...seen].filter(node => node.matches(grid)).length, 2);
  return seen;
}

async function ring(stop) {
  const target = stop.matches(grid) ? stop.querySelector('[data-cursor]') : stop;
  // Contrast uses HighlightText on a selected row. Mark its outline too, keeping its width and offset.
  if (target.ownerDocument.documentElement.dataset.theme === 'contrast') target.style.outlineColor = 'var(--color-ring)';
  const rect = target.getBoundingClientRect(), edge = stop.matches('.edge');
  const x = Math.max(0, Math.floor(rect.x) - 4), y = Math.max(0, Math.floor(rect.y) - 4);
  const width = Math.ceil(rect.right) + 4 - x, height = Math.ceil(rect.bottom) + 4 - y;
  const { data } = await browser('Page.captureScreenshot', { clip: { x, y, width, height, scale: 1 } });
  const picture = new Image();
  picture.src = 'data:image/png;base64,' + data;
  await picture.decode();
  const canvas = Object.assign(document.createElement('canvas'), { width, height }), context = canvas.getContext('2d');
  context.drawImage(picture, 0, 0);
  const pixels = context.getImageData(0, 0, width, height).data;
  // Count each position along a side once, even on a two-pixel line. Include antialiased corners.
  const sides = [new Set(), new Set(), new Set(), new Set()];
  for (let i = 0; i < pixels.length; i += 4) {
    if (pixels[i + 2] - pixels[i] < 40 || pixels[i + 1] <= pixels[i]) continue;
    const a = i / 4 % width, b = Math.floor(i / 4 / width);
    if (edge || a < 12) sides[0].add(b);
    if (a >= width - 12) sides[1].add(b);
    if (b < 12) sides[2].add(a);
    if (b >= height - 12) sides[3].add(a);
  }
  const length = edge ? sides[0].size : sides.reduce((sum, side) => sum + side.size, 0);
  const inset = Math.min(0, parseFloat(getComputedStyle(target).outlineOffset));
  const round = edge ? rect.height : 2 * (rect.width + rect.height + 4 * inset);
  if (length < round * .9) throw new Error(`${length} of ${round}: ${target.outerHTML.slice(0, 120)}`);
}

async function rings(id) {
  const frame = await open(1100, 640, true, id);
  const seen = await walk(frame, ring);
  equal([...seen].some(node => node.matches('.pane-choice [role=radio]')), true);
  frame.doc.documentElement.style.setProperty('--menu-on-accent', 'var(--color-ring)');
  frame.get('.nav-foot').focus();
  await press('ArrowDown');
  frame.check('.menu button');
  await ring(frame.active());
}

test('Clay light rings every stop', () => rings('clay.light'));
test('Clay dark rings every stop', () => rings('clay.dark'));
test('Supabase light rings every stop', () => rings('supabase.light'));
test('Supabase dark rings every stop', () => rings('supabase.dark'));
test('Contrast rings every stop', () => rings('contrast'));

test('Reduced motion leaves only the scroll fade', async () => {
  const { page, get, doc, widths } = await open(600, 400);
  const still = () => equal(doc.getAnimations().map(a => a.animationName).filter(name => name !== 'fade-edge'), []);
  widths(320);
  still();
  get('.nav-foot').focus();
  await press('ArrowDown');
  still();
  await press('Escape');
  widths();
  page.say(question);
  get('.top-main button').click();
  still();
  await press('Escape');
  page.say(settings);
  still();
  await press('Escape');
  page.say(loading);
  await until(() => get('.loading')?.checkVisibility());
  still();
});

test('Tab, the page menu and Settings at 320 by 256', async () => {
  const frame = await open(320, 256), { page, get, all, active } = frame;
  const inside = stop => {
    const r = stop.getBoundingClientRect();
    if (r.left < 0 || r.top < 0 || r.right > 320 || r.bottom > 256) throw new Error(stop.outerHTML.slice(0, 120));
  };
  await walk(frame, inside);
  const more = Array.from({ length: 16 }, (_, i) => ({ ...full.page.more[0], id: 'item' + i, press: 50 + i, label: 'Item ' + i }));
  page.say({ ...full, page: { ...full.page, more } });
  get('.top-more button').focus();
  await press('ArrowDown');
  await press('End');
  equal(active() === all('.menu:popover-open button').at(-1), true);
  inside(active());
  await press('Escape');
  page.say(settings);
  for (const section of all('.settings-sections button')) {
    section.focus();
    await press('Enter');
    const rows = all('.settings-row button');
    for (let i = 0; i < all('.settings button').length && rows.length; i++) {
      await press('Tab');
      if (active() === rows[0]) { inside(active()); rows.shift(); }
    }
    equal(rows.length, 0);
  }
});

// As the page is loaded again: its frame, then its tables one by one, and the window kept a cell of the second.
const lines = { rows: Array.from({ length: 60 }, (_, i) => ({ id: i + 1, texts: [`S${i + 1}`, '200'] })), cursor: { row: 30, column: 'Width' } };

test('A page loaded again gives the kept cell the keys', async () => {
  const { page, all, active, get } = await open(1100, 640, false);
  page.say(ducts); await Promise.resolve();
  page.say({ ...sizes, ...lines }); await Promise.resolve();
  equal(active() === all(grid)[1], true);
  await press('ArrowDown');
  equal(all('[data-cursor]').map(cell => `${cell.parentElement.dataset.row} ${cell.dataset.at}`), ['1 0', '31 1']);
});

test('A key pressed before the kept table keeps the keys', async () => {
  const { page, all, active } = await open(1100, 640, false);
  page.say(ducts); await Promise.resolve();
  await press('ArrowDown');
  page.say({ ...sizes, ...lines }); await Promise.resolve();
  equal(active() === all(grid)[0], true);
  equal(all('[data-cursor]')[0].parentElement.dataset.row, '2');
});

test('A page loaded again keeps a half-typed cell open', async () => {
  const { page, get, active } = await open(1100, 640, false);
  page.say({ ...ducts, draft: { row: 2, at: 2, text: '42' } }); await Promise.resolve();
  page.say({ ...sizes, ...lines }); await Promise.resolve();
  get('.page').toggleAttribute('data-expanded'); await Promise.resolve();
  equal([active().matches('.table-editor *'), active().value], [true, '42']);
  equal(page.sent.filter(({ t }) => t === 'typed').length, 0);
});

test('A kept table does not call the keys back', async () => {
  const { page, all, active, get } = await open(1100, 640, false);
  page.say(ducts); await Promise.resolve();
  page.say({ ...sizes, ...lines }); await Promise.resolve();
  // A key of the user, then the button that has the keys goes: the page gives them to its first table, and they stay there.
  await press('ArrowDown');
  all('[data-kind=add]')[0].focus();
  const { add, ...head } = ducts.head;
  page.say({ ...ducts, head }); await Promise.resolve();
  equal(all(grid).indexOf(active()), 0);
  get('.page').toggleAttribute('data-expanded'); await Promise.resolve();
  equal(all(grid).indexOf(active()), 0);
});
