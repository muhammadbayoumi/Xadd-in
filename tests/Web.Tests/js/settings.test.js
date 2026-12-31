import { test, equal, until, click, mouse, press, type, browser } from './run.js';
import { openPage, expectFailures } from './page.js';
import { frame, record } from './topics.data.js';
import { full } from './frame.data.js';
import { settings } from './settings.data.js';
import { ducts } from './tables.js';

// The card of Settings in the built page. The test stands in for the window: it says what the window sends, changed by the test.
const copy = (value) => structuredClone(value);
// As a window sends it: Settings first in the account's menu, with its key.
const sample = copy(full), asks = sample.account.menu[0].buttons[0];
asks.key = 'Ctrl+,';

async function openSettings(width = 1100, height = 640, { over = false, card = true } = {}) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(width, height);
  const get = (selector) => page.document.querySelector(selector), all = (selector) => [...page.document.querySelectorAll(selector)];
  const theme = (id, values = {}) => page.say({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: id === 'contrast', values });
  theme('clay.light', { '--color-border': 'rgb(4, 4, 4)', '--window-dim': 'rgb(9, 9, 9)' });
  page.say({ t: 'widths', v: 1, sidebar: { width: 260, over, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  page.say(copy(sample));
  // The message with some of its rows' fields changed, by their ids.
  const say = (open, values = {}) => {
    const next = { ...copy(settings), open };
    for (const { rows } of next.sections) for (const row of rows) Object.assign(row, values[row.id]);
    page.say(next);
  };
  const active = () => page.document.activeElement;
  const box = (what) => { const { x, y, width: w, height: h } = (typeof what === 'string' ? get(what) : what).getBoundingClientRect(); return [x, y, w, h].map(Math.round); };
  const find = (label) => all('button').find((each) => each.checkVisibility() && (each.getAttribute('aria-label') ?? each.textContent) === label);
  const sent = () => page.sent.splice(0).filter(({ t }) => t !== 'ready');
  const rows = () => all('.settings-row').map((row) => [...row.querySelectorAll('.settings-words > div, .settings-row > .button, .settings-row > .settings-value')].map((each) => each.textContent));
  const account = () => get('.nav-foot');
  if (card) {
    account().focus();
    say(true);
  }
  page.sent.length = 0;
  return { page, get, all, theme, say, active, box, find, sent, rows, account };
}

const at = (x, y, more) => mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1, ...more });
const up = (x, y) => mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
const pressAt = async (x, y) => { await at(x, y); await up(x, y); };
const setting = (id, value) => ({ t: 'setting', v: 1, id, value });

test('A press asks the window, and opens nothing itself', async () => {
  const { get, sent, account } = await openSettings(1100, 640, { card: false });
  await click(account());
  // The sample has a page of that name too.
  await click(get('.menu:popover-open [role=menuitem]'));
  equal([sent(), get('.settings')], [[{ t: 'press', v: 1, button: asks.press, confirmed: false }], null]);
});

test('It opens on its first section, over the window', async () => {
  const { page, get, all, box, active, rows } = await openSettings();
  const card = get('.settings');
  equal([card.matches(':modal'), page.document.getElementById(card.getAttribute('aria-labelledby')).textContent, box(card)], [true, 'Settings', [38, 54, 1024, 531]]);
  equal(all('.settings .nav-row').map((each) => [each.textContent, each.getAttribute('aria-current'), each.querySelectorAll('svg > *').length > 0]),
    [['Appearance', 'page', true], ['Window', null, true], ['About', null, true]]);
  equal([active().textContent, get('.settings h3').textContent], ['Appearance', 'Appearance']);
  // Written last, for Tab, and drawn first.
  equal([box('.settings > header'), box('.settings-sections'), box('.settings-rows')], [[39, 55, 1022, 44], [39, 99, 220, 485], [259, 99, 802, 485]]);
  equal(rows(), [['Look', 'The colours of the window.', 'Clay'], ['Theme', 'The same as Office, until you choose.'], ['Bar beside the open page', 'Marks the open page in the sidebar.'],
    ['Main bars in the drawing', 'On the screen. The PDF and CAD files keep theirs.', 'Standard'],
    ['Spiral in the drawing', 'Standard'], ['Rings in the drawing', 'Standard'], ['Selected zone in the drawing', 'Theme colour']]);
  const group = get('.settings [role=radiogroup]');
  equal(page.document.getElementById(group.getAttribute('aria-labelledby')).textContent, 'Theme');
  equal([...group.children].map(item => [item.ariaLabel, item.ariaChecked, item.tabIndex, !!item.querySelector('svg > *')]),
    [['Same as Office', 'true', 0, true], ['Light', 'false', -1, true], ['Dark', 'false', -1, true]]);
});

test('Settings fits the full and snapped frames', async () => {
  // The snapped window measures 960 by 516 including the Windows edges.
  for (const [width, height, bounds] of [[1920, 1032, [448, 116, 1024, 800]], [958, 515, [16, 44, 926, 427]]]) {
    const { page, box, get, all, active } = await openSettings(width, height);
    equal(box('.settings'), bounds);
    equal(page.getComputedStyle(get('.settings h2')).fontSize, '15px');
    const [x, y] = bounds, pane = get('.settings-rows');
    // Overlay scrollbars can leave the same width even without a gutter.
    equal(page.getComputedStyle(pane).scrollbarGutter, 'stable');
    equal(box('.settings-sections').slice(0, 3), [x + 1, y + 45, 220]);
    equal(box(active()), [x + 17, y + 61, 187, 32]);
    equal([box('.settings-sections svg').slice(2), box('.settings-sections .fade')[0]], [[20, 20], x + 57]);
    equal([box(pane)[2], box('.settings-row')[0], box('.settings-row')[2]], [bounds[2] - 222, x + 237, pane.clientWidth - 32]);
    equal([box('.settings > header button').slice(2), box('.settings > header svg').slice(2)], [[28, 28], [24, 24]]);
    const last = all('.settings-row').at(-1), header = box('.settings > header');
    last.scrollIntoView({ block: 'nearest' });
    equal([last.getBoundingClientRect().bottom <= pane.getBoundingClientRect().bottom, box('.settings > header')], [true, header]);
  }
});

test('Rows fit their text and switches line up', async () => {
  for (const [width, height] of [[1920, 1032], [958, 515]]) {
    const { page, get, all, box, say } = await openSettings(width, height);
    equal(all('.settings-row').map(row => box(row)[3]), [69, 69, 69, 69, 53, 53, 53]);
    const toggle = get('.settings .switch'), track = page.getComputedStyle(toggle, '::before');
    equal([track.width, track.height, box(toggle).slice(2)], ['36px', '20px', [56, 28]]);
    const knob = page.getComputedStyle(toggle, '::after');
    equal([knob.width, knob.height, knob.marginInlineStart, knob.marginInlineEnd], ['16px', '16px', '2px', '2px']);
    const right = toggle.getBoundingClientRect().right - parseFloat(page.getComputedStyle(toggle).paddingRight);
    equal(right, get('.settings .choice').getBoundingClientRect().right);
    say(false, { look: { help: 'Long help '.repeat(40) } });
    const first = get('.settings-row'), help = get('.settings-help');
    equal([box(first)[3] > 69, help.getBoundingClientRect().bottom < first.getBoundingClientRect().bottom], [true, true]);
  }
});

test('Row edges stay put across long and short sections', async () => {
  const { get, box, find } = await openSettings(958, 515);
  const overflows = () => {
    const pane = get('.settings-rows');
    return pane.scrollHeight > pane.clientHeight;
  };
  const width = () => box('.settings-row')[2];
  const before = width();
  equal(overflows(), true);
  await click(find('About'));
  equal([overflows(), width()], [false, before]);
});

test('Settings colours change only inside the card', async () => {
  const { page, get, all, theme } = await openSettings();
  const style = (selector, part) => page.getComputedStyle(get(selector), part);
  const paint = () => [
    style('.settings').backgroundColor, style('.settings h2').color, style('.settings-sections').backgroundColor,
    style('.settings [aria-current=page]').backgroundColor, style('.settings').borderTopColor,
    style('.settings-row').borderBottomColor, style('.settings > header').borderBottomColor,
    style('.settings-sections').borderInlineEndColor, style('.settings', '::backdrop').backgroundColor,
  ];
  const colour = n => `rgb(${n}, ${n}, ${n})`;
  const base = { '--color-background': colour(10), '--color-foreground': colour(11), '--color-tertiary': colour(12),
    '--color-border': colour(13), '--window-dim': colour(14), '--color-muted': colour(15) };
  const keys = ['background', 'words', 'side', 'current', 'edge', 'header', 'divider', 'dim', 'choice'];
  const card = Object.fromEntries(keys.map((name, i) => ['--window-settings-' + name, colour(i + 1)]));
  theme('mbi.dark', { ...base, ...card });
  equal(paint(), [1, 2, 3, 4, 5, 5, 6, 7, 8].map(colour));
  const labels = all('.settings-sections .nav-row .fade');
  equal(labels.map(label => page.getComputedStyle(label).color), Array(settings.sections.length).fill(colour(2)));
  equal(style('.sidebar [aria-current=page]').backgroundColor, colour(12));
  // The same control outside Settings keeps the normal dark track and selection.
  const outside = get('.settings .choice').cloneNode(true);
  page.document.body.append(outside);
  const selectedButton = outside.querySelector('[aria-checked=true]');
  equal([page.getComputedStyle(outside).backgroundColor, page.getComputedStyle(selectedButton).backgroundColor],
    [colour(15), colour(12)]);
  outside.remove();
  theme('contrast', { '--window-settings-current': 'Highlight', '--window-settings-dim': 'transparent' });
  const probe = page.document.createElement('i');
  probe.style.cssText = 'background: Highlight; color: HighlightText';
  page.document.body.append(probe);
  const selected = style('.settings [aria-current=page]'), system = page.getComputedStyle(probe);
  equal([selected.backgroundColor, selected.color, style('.settings', '::backdrop').backgroundColor],
    [system.backgroundColor, system.color, 'rgba(0, 0, 0, 0)']);
  probe.remove();
  for (const id of ['mbi.light', 'clay.dark', 'supabase.light']) {
    theme(id, base);
    equal(paint(), [10, 11, 10, 12, 13, 13, 13, 13, 14].map(colour));
  }
});

test('The switch marks open pages and sections live', async () => {
  const { page, get, sent, theme } = await openSettings();
  const toggle = get('.settings [role=switch]');
  equal(toggle.ariaChecked, 'false');
  await click(toggle);
  equal(sent(), [setting('page-bar', 'true')]);
  const marks = () => ['.sidebar', '.settings'].map(place =>
    page.getComputedStyle(get(place + ' .nav-row[aria-current=page]'), '::before'));
  equal(marks().map(m => m.content), ['none', 'none']);
  page.say({ t: 'pageBar', v: 1, shown: true });
  for (const [id, colour] of [['clay.light', 'rgb(1, 2, 3)'], ['supabase.dark', 'rgb(4, 5, 6)']]) {
    theme(id, { '--color-brand-link': colour });
    equal(marks().map(m => [m.content, m.backgroundColor]), [['""', colour], ['""', colour]]);
  }
  page.say(frame);
  page.say(record);
  equal(get('.sidebar nav').ariaLabel, 'Settings topics');
  equal(marks()[0].content, '""');
  page.say({ t: 'pageBar', v: 1, shown: false });
  equal(marks().map(m => m.content), ['none', 'none']);
});

test('A section shows its rows and keeps the focus', async () => {
  const { page, get, all, find, active, rows } = await openSettings();
  await click(find('Window'));
  equal([rows().length, active().textContent, get('.settings-rows').getAttribute('role')], [4, 'Window', 'group']);
  // Each control is named by its row and described by its help.
  const said = (each, name) => page.document.getElementById(each.getAttribute(name)).textContent;
  const reset = find('Reset window settings');
  equal(reset.getAttribute('aria-labelledby').split(' ').map((id) => page.document.getElementById(id).textContent), ['Reset', 'Reset window settings']);
  equal(all('.settings-row > :is([role=combobox], [role=switch])').map((each) => [said(each, 'aria-labelledby'), said(each, 'aria-describedby')]), [
    ['Side pane', 'The side of the page it stands on.'], ['Sidebar at start', 'Shows the sidebar when the window opens.'], ['Side pane at start', 'Opens the side pane when the window opens.']]);
  await click(find('About'));
  equal([rows(), active().textContent], [[['Sample product', 'Version 1.2.3']], 'About']);
});

test('A choice is sent, and shown when answered', async () => {
  const { page, get, all, theme, say, find, sent, active } = await openSettings();
  const look = find('Clay');
  look.focus();
  for (const key of ['ArrowDown', 'ArrowDown', 'Enter']) await press(key);
  equal([sent(), look.textContent, active() === look], [[setting('look', 'mint')], 'Clay', true]);
  theme('supabase.light', { '--color-background': 'rgb(1, 2, 3)' });
  say(false, { look: { value: 'mint' } });
  equal([look.textContent, look.isConnected, active() === look, page.getComputedStyle(get('.settings')).backgroundColor], ['Mint', true, true, 'rgb(1, 2, 3)']);
  // What stands already is no choice.
  await click(look);
  await click(all('.settings [role=option]').find((each) => each.checkVisibility() && each.textContent === 'Mint'));
  equal(sent(), []);
});

test('A colour stands as a patch before its name', async () => {
  const { page, get, all, theme, say, find, sent } = await openSettings();
  const values = { '--standard-ring': 'rgb(1, 2, 3)', '--choice-ochre': 'rgb(2, 3, 4)', '--choice-teal': 'rgb(3, 4, 5)', '--choice-magenta': 'rgb(4, 5, 6)' };
  theme('clay.light', values);
  const ring = all('.settings .dropdown')[3], patch = (each) => { const one = each.querySelector('.colour-patch'); return one && page.getComputedStyle(one).backgroundColor; };
  const open = () => all('.settings [role=option]').filter((each) => each.checkVisibility());
  equal([patch(ring), patch(find('Clay'))], ['rgb(1, 2, 3)', null]);
  await click(ring);
  equal(open().map((each) => [each.textContent, patch(each)]), [['Standard', 'rgb(1, 2, 3)'], ['Ochre', 'rgb(2, 3, 4)'], ['Teal', 'rgb(3, 4, 5)'], ['Magenta', 'rgb(4, 5, 6)']]);
  // The gap to the words is the list's 8, and the whole list is on the window.
  const [first] = open(), side = (what) => first.querySelector(what).getBoundingClientRect(), list = first.closest('.list').getBoundingClientRect();
  equal([side('span').left - side('i').right, list.top >= 8, list.bottom <= 632], [8, true, true]);
  // Office can change between light and dark under an open list.
  theme('clay.dark', { ...values, '--choice-teal': 'rgb(7, 8, 9)' });
  equal(patch(open()[2]), 'rgb(7, 8, 9)');
  theme('clay.light', values);
  await click(open()[2]);
  equal(sent(), [setting('ring-colour', 'teal')]);
  say(false, { 'ring-colour': { value: 'teal' } });
  equal([ring.textContent, patch(ring)], ['Teal', 'rgb(3, 4, 5)']);
  // Windows' colours are the drawing's in a contrast theme, so no patch shows another. With the note the card scrolls.
  theme('contrast', values);
  equal(all('.colour-patch').every((each) => !each.checkVisibility()), true);
  ring.scrollIntoView({ block: 'nearest' });
  await click(ring);
  const box = open()[0].closest('.list').getBoundingClientRect();
  equal([open().length, box.top >= 8, box.bottom <= 632], [4, true, true]);
});

test('A switch waits, and a button sends no value', async () => {
  const { get, say, find, sent } = await openSettings();
  await click(find('Window'));
  const at = get('[role=switch]');
  await click(at);
  await press(' ');
  equal([sent(), at.ariaChecked], [[setting('sidebar-at-start', 'false'), setting('sidebar-at-start', 'false')], 'true']);
  say(false, { 'sidebar-at-start': { value: 'false' } });
  equal(at.ariaChecked, 'false');
  await click(at);
  equal(sent(), [setting('sidebar-at-start', 'true')]);
  await click(find('Reset window settings'));
  equal(sent(), [setting('reset', '')]);
});

test('Escape closes the open list, and then the card', async () => {
  const { get, all, find, active, account } = await openSettings();
  const lists = () => all('.settings .list').filter((each) => each.checkVisibility()).length;
  await click(find('Clay'));
  equal(lists(), 1);
  await press('Escape');
  equal([lists(), get('.settings')?.open], [0, true]);
  await press('Escape');
  await until(() => get('.settings') === null);
  equal(active() === account(), true);
});

test('A press outside closes it, and a drag does not', async () => {
  const { get, say, find, sent } = await openSettings();
  await at(600, 300);
  await mouse('mouseMoved', 10, 600, { button: 'left', buttons: 1 });
  await up(10, 600);
  equal(get('.settings').open, true);
  for (const close of [async () => { await click(find('Clay')); await pressAt(10, 600); }, () => pressAt(10, 600), () => pressAt(500, 20), () => click(find('Close'))]) {
    await close();
    await until(() => get('.settings') === null);
    say(true);
  }
  equal([get('.settings').open, sent()], [true, []]);
});

test('A half-typed text is there again after the card', async () => {
  const { page, get, say, active } = await openSettings(1100, 640, { card: false });
  const cell = Object.assign(page.document.createElement('input'), { value: '12' });
  get('.page-body').append(cell);
  cell.focus();
  // On an Arabic keyboard, where press() has no place for a sign.
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 2, key: 'و', code: 'Comma', windowsVirtualKeyCode: 188 });
  equal(page.sent.splice(0), [{ t: 'press', v: 1, button: asks.press, confirmed: false }]);
  say(true);
  await press('Escape');
  await until(() => get('.settings') === null);
  equal([active() === cell, cell.value], [true, '12']);
});

test('A typed cell keeps its text, its table the focus', async () => {
  const { page, get, say, active } = await openSettings(1100, 640, { card: false });
  page.say(copy(ducts));
  await click(get('[data-row="1"] [data-at="2"]'));
  await type('42');
  page.sent.length = 0;
  say(true);
  // Once, as when the cell is left in any other way.
  equal(page.sent.filter(({ t }) => t === 'typed').map(({ row, column, text }) => [row, column, text]), [[1, 'Length', '42']]);
  await press('Escape');
  await until(() => get('.settings') === null);
  equal([active() === get('.table-grid'), page.sent.filter(({ t }) => t === 'typed').length], [true, 1]);
});

test('With its opener gone the page has the focus', async () => {
  const { page, get, active } = await openSettings();
  page.say({ ...copy(sample), account: null });
  await press('Escape');
  await until(() => get('.settings') === null);
  equal(active() === get('.page-room'), true);
});

test('A press in it leaves the sidebar over the page', async () => {
  const { get, find, sent, active, account } = await openSettings(600, 400, { over: true });
  await click(find('Window'));
  await click(get('.settings h3'));
  await press('Escape');
  await until(() => get('.settings') === null);
  equal([sent(), active() === account()], [[], true]);
});

const twice = async (x, y) => {
  for (const clickCount of [1, 2]) {
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', x, y, { button: 'left', clickCount });
  }
};
const middle = (element) => { const { x, y, width, height } = element.getBoundingClientRect(); return [x + width / 2, y + height / 2]; };

test('A double click in a list presses no row behind it', async () => {
  const { all, say, find, sent } = await openSettings();
  say(false, { 'pane-side': { value: 'left' } });
  await click(find('Window'));
  await click(find('Left'));
  // The list's row stands over the switch of the next one.
  const row = all('.settings [role=option]').find((each) => each.checkVisibility() && each.textContent === 'Right'), under = all('[role=switch]')[0];
  const [, y] = middle(row), at = under.getBoundingClientRect();
  equal(at.top <= y && y <= at.bottom, true);
  await twice(at.x + at.width / 2, y);
  equal(sent(), [setting('pane-side', 'right')]);
});

test('A double click outside presses nothing behind it', async () => {
  const { page, get, say, find, sent, active, account } = await openSettings(1100, 640, { card: false });
  const next = copy(sample);
  next.page.main = { ...next.page.main, on: true, why: null };
  page.say(next);
  account().focus();
  say(true);
  page.sent.length = 0;
  await twice(...middle(find(next.page.main.label)));
  await until(() => get('.settings') === null);
  equal([sent(), active() === account()], [[], true]);
  say(true);
  await twice(...middle(find('Close')));
  await until(() => get('.settings') === null);
  equal([sent(), active() === account()], [[], true]);
});

test('A second click is stopped as the card closes', async () => {
  const { page, get, active, account } = await openSettings(1100, 640, { card: true });
  // The browser says 'close' a little later: on a slow computer the second click comes before that.
  get('.settings').close();
  equal(get('.settings') !== null, true);
  const second = new page.MouseEvent('mousedown', { detail: 2, bubbles: true, cancelable: true });
  account().dispatchEvent(second);
  equal(second.defaultPrevented, true);
  await until(() => get('.settings') === null);
  equal(active() === account(), true);
});

test('Shift+Tab stays inside after a press on its words', async () => {
  const { page, get, active } = await openSettings();
  await click(get('.settings-help'));
  equal(active() === get('.settings'), true);
  await press('Shift+Tab');
  equal(active().getAttribute('aria-label'), 'Close');
  await click(get('.settings-help'));
  await press('Tab');
  equal(get('.settings').contains(page.document.activeElement), true);
});

test('A held Escape closes no sidebar behind it', async () => {
  const { get, sent } = await openSettings(600, 400, { over: true });
  await press('Escape', { times: 4 });
  await until(() => get('.settings') === null);
  equal(sent(), []);
});

test('Tab goes round inside the card', async () => {
  const { active } = await openSettings();
  const name = () => active().getAttribute('aria-label') ?? active().textContent;
  const round = ['Appearance', 'Window', 'About', 'Clay', 'Same as Office', '', 'Standard', 'Standard', 'Standard', 'Theme colour', 'Close'];
  for (const next of [...round.slice(1), round[0]]) {
    await press('Tab');
    equal(name(), next);
  }
  for (const next of [...round].reverse()) {
    await press('Shift+Tab');
    equal(name(), next);
  }
});

test('An answer after it was closed opens nothing', async () => {
  const { get, say } = await openSettings();
  // At once, and once it has left the page.
  get('.settings').close();
  say(false);
  equal(get('.settings[open]'), null);
  await until(() => get('.settings') === null);
  say(false);
  equal(get('.settings'), null);
  // Opened again before the browser has said that it closed.
  say(true);
  get('.settings').close();
  say(true);
  await new Promise((resolve) => setTimeout(resolve, 50));
  equal(get('.settings').matches(':modal'), true);
});

test('It does not open over a question', async () => {
  const { page, all, say, find } = await openSettings(1100, 640, { card: false });
  const next = copy(sample);
  next.page.main = { ...next.page.main, on: true, why: null, confirm: { title: 'Go?', text: null, label: 'Go' } };
  page.say(next);
  await click(find(next.page.main.label));
  say(true);
  equal(all('dialog[open]').map((each) => each.className), ['card']);
});

test('Settings that fail take nothing else away', async () => {
  const { page, get, say } = await openSettings(1100, 640, { card: false });
  expectFailures(page);
  const cell = Object.assign(page.document.createElement('input'), { value: '12' });
  get('.page-body').append(cell);
  cell.focus();
  const bad = copy(settings);
  bad.sections[0].title = { no: 'text' };
  page.say(bad);
  await until(() => page.sent.some(({ t }) => t === 'failed'));
  equal([page.sent.filter(({ t }) => t === 'failed').length, get('.settings'), page.document.activeElement === cell, cell.value], [1, null, true, '12']);
  say(true);
  equal(get('.settings').open, true);
});

test('A contrast theme shows the note', async () => {
  const { get, theme, find } = await openSettings();
  const seen = () => get('.settings-note').checkVisibility();
  equal([seen(), get('.settings-note').getAttribute('role')], [false, 'status']);
  theme('contrast');
  equal([seen(), find('Clay').ariaDisabled, find('Same as Office').ariaDisabled], [true, null, null]);
  theme('clay.dark');
  equal(seen(), false);
});

test('All sections fit at the narrowest width', async () => {
  const { get, all, active } = await openSettings(320, 256);
  const bar = get('.settings-sections');
  equal(bar.scrollWidth, bar.clientWidth);
  for (const button of all('.settings-sections button')) {
    equal(active() === button, true);
    equal(button.lastElementChild.scrollWidth <= button.lastElementChild.clientWidth, true);
    await press('Tab');
  }
});

test('A small window has the sections in one line', async () => {
  const { get, all, find, box } = await openSettings(600, 400);
  equal(box('.settings'), [16, 16, 568, 368]);
  await click(find('Window'));
  equal(new Set(all('.settings .nav-row').map((each) => box(each)[1])).size, 1);
  const header = box('.settings > header'), last = () => all('.settings-row').at(-1).getBoundingClientRect(), card = get('.settings').getBoundingClientRect();
  await mouse('mouseWheel', 300, 300, { deltaX: 0, deltaY: 2000 });
  await until(() => last().bottom <= card.bottom);
  equal(box('.settings > header'), header);
});

test('Only the rows scroll, and a new section starts', async () => {
  const { page, get, find, box } = await openSettings();
  const long = copy(settings);
  long.sections[0].rows = Array.from({ length: 12 }, (_, index) => ({ ...long.sections[0].rows[0], id: `row${index}` }));
  long.sections[1].rows = [...long.sections[0].rows];
  page.say({ ...long, open: false });
  const rows = get('.settings-rows'), still = [box('.settings > header'), box('.settings-sections')];
  await mouse('mouseWheel', 700, 400, { deltaX: 0, deltaY: 300 });
  await until(() => rows.scrollTop > 0);
  equal([box('.settings > header'), box('.settings-sections')], still);
  await click(find('Window'));
  equal(get('.settings-rows').scrollTop, 0);
});

test('Words are shown as they are, and none runs', async () => {
  const { page, get, all, find } = await openSettings();
  const bad = '<img src=x onerror="window.ran = true">', next = copy(settings);
  next.sections[0].title = bad;
  next.sections[0].rows[0].title = bad;
  next.sections[0].rows[0].choices[0].text = bad;
  next.sections[2].rows[0].title = bad;
  page.say({ ...next, open: false });
  equal([get('.settings h3').textContent, all('.settings-row > .button')[0].textContent], [bad, bad]);
  await click(find('About'));
  equal([get('.settings-words').textContent, all('.settings img').length, page.ran === undefined], [bad, 0, true]);
});

test('The dark layer covers the whole window', async () => {
  const { page, get, all } = await openSettings();
  const layer = page.getComputedStyle(get('.settings'), '::backdrop');
  equal([layer.top, layer.height, layer.backgroundColor], ['0px', '640px', 'rgb(9, 9, 9)']);
  // It comes with the question card's movement, and with none where motion is reduced.
  const moves = () => page.getComputedStyle(get('.settings')).animationName;
  equal([moves(), all('.settings').length], ['none', 1]);
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'no-preference' }] });
  equal(moves(), 'card-grow');
});

test('An open list keeps the choices it opened with', async () => {
  const { page, all, find, sent } = await openSettings();
  await click(find('Clay'));
  const next = copy(settings);
  next.sections[0].rows[0].choices.reverse();
  page.say({ ...next, open: false });
  const list = all('.settings [role=listbox]').find((each) => each.checkVisibility());
  equal(list.getAttribute('aria-label'), 'Look');
  await click([...list.children].find((each) => each.textContent === 'Mint'));
  equal(sent(), [setting('look', 'mint')]);
});

test('Long words take more lines and stay in their row', async () => {
  const { page, get, find } = await openSettings(600, 400);
  const next = copy(settings), long = 'Put every one of the settings of this window back to what they were when it was installed '.repeat(2).trim();
  next.sections[1].rows[3].choices[0].text = long;
  page.say({ ...next, open: false });
  await click(find('Window'));
  const button = find(long), row = button.parentElement.getBoundingClientRect(), at = button.getBoundingClientRect(), words = button.firstElementChild.getBoundingClientRect();
  equal([at.left >= row.left, at.right <= row.right, words.right <= at.right, words.bottom <= at.bottom, at.height > 40, get('.settings-rows').scrollWidth <= get('.settings-rows').clientWidth], [true, true, true, true, true, true]);
});

test('Theme buttons follow the saved selection', async () => {
  const { get, all, find, sent, say, active } = await openSettings();
  const selected = () => get('.settings [role=radio][aria-checked=true]').value;
  await click(find('Same as Office'));
  equal(sent(), []);
  await click(find('Dark'));
  equal([sent(), selected(), active().value], [[setting('theme', 'dark')], 'system', 'dark']);
  say(false, { theme: { value: 'dark' } });
  equal([selected(), active().value, get('.settings .list:popover-open')], ['dark', 'dark', null]);
  await press(' ');
  equal(sent(), []);
  for (const [key, value] of [['ArrowRight', 'system'], ['ArrowDown', 'light'], ['End', 'dark'], ['ArrowLeft', 'light'], ['Home', 'system']]) {
    await press(key);
    equal([sent(), active().value], [[setting('theme', value)], value]);
    say(false, { theme: { value } });
    equal([selected(), active().tabIndex], [value, 0]);
  }
  await press('Tab');
  equal(active() === get('.settings [role=switch]'), true);
  await press('Tab');
  equal(active() === all('.settings .dropdown')[1], true);
});

test('A way back to the saved theme is sent', async () => {
  const { find, sent, active } = await openSettings();
  await click(find('Dark'));
  await click(find('Same as Office'));
  equal([sent(), active().value], [[setting('theme', 'dark'), setting('theme', 'system')], 'system']);
  await press('ArrowRight');
  await press('ArrowLeft');
  equal(sent(), [setting('theme', 'light'), setting('theme', 'system')]);
  await press(' ');
  equal(sent(), []);
});

test('Missing icons fall back to the text list', async () => {
  const { page, get, find, sent } = await openSettings();
  const next = copy(settings);
  next.sections[0].rows[1].choices[0].glyph = 'unknown';
  page.say({ ...next, open: false });
  equal(get('.settings [role=radiogroup]'), null);
  await click(find('Same as Office'));
  await press('ArrowDown');
  await press('Enter');
  equal(sent(), [setting('theme', 'light')]);
});

test('A choice is one track with a plate as high', async () => {
  const { page, get, all, theme, box } = await openSettings();
  const values = { '--color-tertiary': 'rgb(1, 1, 1)', '--color-secondary': 'rgb(2, 2, 2)', '--color-muted': 'rgb(3, 3, 3)', '--color-border': 'rgb(4, 4, 4)' };
  const [x, y, width, height] = box('.choice'), buttons = all('.choice > button');
  equal([width, height, buttons.map(box)], [80, 28, [[x, y, 28, 28], [x + 28, y, 24, 28], [x + 52, y, 28, 28]]]);
  equal(all('.choice svg').map((each) => box(each).slice(2)), [[20, 20], [20, 20], [20, 20]]);
  const look = (each) => { const { backgroundColor, borderColor, boxShadow } = page.getComputedStyle(each); return [backgroundColor, borderColor, boxShadow]; };
  const clear = 'rgba(0, 0, 0, 0)', chosen = get('.choice > [aria-checked="true"]'), other = get('.choice > [aria-checked="false"]');
  values['--window-settings-edge'] = 'rgb(6, 6, 6)';
  values['--window-settings-choice'] = 'rgb(7, 7, 7)';
  for (const [id, track, plate] of [['mbi.dark', 6, 7], ['mbi.light', 1, 2], ['clay.light', 1, 2], ['supabase.light', 1, 2], ['clay.dark', 3, 1], ['supabase.dark', 3, 1]]) {
    theme(id, values);
    await until(() => look(chosen)[0] === `rgb(${plate}, ${plate}, ${plate})`);
    equal([look(get('.choice'))[0], look(chosen).slice(1), look(other)], [`rgb(${track}, ${track}, ${track})`, ['rgb(4, 4, 4)', 'none'], [clear, clear, 'none']]);
  }
  // The pointer changes the others, and not the chosen one.
  theme('clay.light', { ...values, '--color-accent': 'rgb(5, 5, 5)' });
  const over = (each) => { const r = each.getBoundingClientRect(); return mouse('mouseMoved', r.x + 9, r.y + 9); };
  await over(other);
  await until(() => look(other)[0] === 'rgb(5, 5, 5)');
  await over(chosen);
  await until(() => look(other)[0] === clear);
  equal(look(chosen)[0], 'rgb(2, 2, 2)');
  // Windows' own pair marks the choice there, and the track has an edge.
  theme('contrast', { ...values, '--color-foreground': 'CanvasText' });
  await until(() => look(chosen)[0] === 'rgb(1, 1, 1)');
  equal([look(get('.choice'))[0], page.getComputedStyle(get('.choice')).outlineColor, look(other)[0]], ['rgb(3, 3, 3)', 'rgb(4, 4, 4)', clear]);
});
