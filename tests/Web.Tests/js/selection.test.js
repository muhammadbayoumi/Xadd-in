import { test, equal, until, click, hold, mouse, press } from './run.js';
import { openPage } from './page.js';
import { tableOf, changed } from './tables.js';

// The cursor and the selection of a table, by real keys and a real pointer. Five columns, and a card of ten rows.
const roles = { card: 'rgb(2, 2, 2)', border: 'rgb(4, 4, 4)', foreground: 'rgb(5, 5, 5)', 'muted-foreground': 'rgb(6, 6, 6)', 'destructive-600': 'rgb(8, 8, 8)', 'warning-600': 'rgb(9, 9, 9)',
  tertiary: 'rgb(11, 11, 11)', ring: 'rgb(12, 12, 12)', 'brand-link': 'rgb(13, 13, 13)' };

async function openTable({ count = 100, theme = 'clay.light', width = 800, message = tableOf(count, 5) } = {}) {
  const page = await openPage(width, 34 * 11 + 2 + 28 + 26);
  page.say({ t: 'theme', v: 1, id: theme, dark: false, contrast: theme === 'contrast', values: Object.fromEntries(Object.entries(roles).map(([role, colour]) => ['--color-' + role, colour])) });
  page.say(message);
  const grid = () => page.document.querySelector('[role="grid"]'), card = () => page.document.querySelector('.table-card');
  const all = (selector) => [...grid().querySelectorAll(selector)], place = (element) => element.getBoundingClientRect(), style = (element) => page.getComputedStyle(element);
  // The current cell as "row/column", 0 being the new-row line, and every selected cell so.
  const name = (cell) => `${cell.parentElement.dataset.row ?? 0}/${cell.dataset.at}`;
  const at = () => all('[data-cursor]').map(name).join(), picked = () => all('[data-picked]').map(name);
  const cell = (row, column) => grid().querySelector(row === 0 ? `.table-new [data-at="${column}"]` : `tr[data-row="${row}"] [data-at="${column}"]`);
  // Whole: under the header, over the lower edge, and beside the first column that stays.
  const whole = () => {
    const now = place(all('[data-cursor]')[0]), view = place(card()), head = place(grid().querySelector('th')), first = place(all('th')[0]).right, column = Number(all('[data-cursor]')[0].dataset.at);
    return now.top >= head.bottom - 0.5 && now.bottom <= view.top + 1 + card().clientHeight + 0.5 && (column === 0 || now.left >= first - 0.5) && now.right <= view.left + 1 + card().clientWidth + 0.5;
  };
  const selects = () => page.sent.filter(({ t }) => t === 'select').map(({ row, column }) => `${row}/${column}`);
  const frame = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  grid().focus();
  return { page, grid, card, all, place, style, at, picked, cell, whole, selects, frame };
}

test('The arrows move the cell and keep it in view', async () => {
  const { at, whole, all, style, cell, grid } = await openTable();
  equal([at(), all('[data-current]').length], ['1/0', 1]);
  await press('ArrowDown', { times: 12 });
  equal([at(), whole(), all('[data-current]').length, grid().getAttribute('aria-activedescendant') === cell(13, 0).id], ['13/0', true, 1, true]);
  equal([style(cell(13, 0)).boxShadow.startsWith(roles['brand-link']), style(cell(13, 0)).outlineColor, style(cell(13, 2)).backgroundImage.includes(roles.tertiary)], [true, roles.ring, true]);
  await press('ArrowUp', { times: 11 });
  equal([at(), whole()], ['2/0', true]);
});

test('Sideways a cell is never under the first column', async () => {
  const { at, whole, card } = await openTable({ message: tableOf(100, 14), width: 600 });
  for (let step = 0; step < 13; step++) { await press('ArrowRight'); equal([step, whole()], [step, true]); }
  equal([at(), card().scrollLeft > 0], ['1/13', true]);
  await press('ArrowRight');
  for (let step = 0; step < 12; step++) { await press('ArrowLeft'); equal([step, whole()], [step, true]); }
  equal(at(), '1/1');
});

test('The keys of the edges and the pages', async () => {
  const { at, whole } = await openTable();
  const seen = [];
  for (const key of ['End', 'Home', 'Ctrl+ArrowRight', 'Ctrl+ArrowDown', 'Ctrl+ArrowLeft', 'Ctrl+ArrowUp', 'PageDown', 'PageDown', 'PageUp', 'Ctrl+End', 'PageDown', 'ArrowDown', 'ArrowDown', 'PageDown', 'Ctrl+Home']) {
    await press(key);
    seen.push(at());
    equal([key, whole()], [key, true]);
  }
  equal(seen, ['1/4', '1/0', '1/4', '100/4', '100/0', '1/0', '11/0', '21/0', '11/0', '100/4', '100/4', '0/4', '0/4', '0/4', '1/0']);
});

test('Shift selects a range, and a move ends it', async () => {
  const { at, picked, all, cell, style } = await openTable();
  for (const key of ['ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowRight']) await press(key);
  equal([at(), picked()], ['4/1', ['2/0', '2/1', '3/0', '3/1', '4/0', '4/1']]);
  // One ring round all of them: each cell has the sides that it stands at.
  equal(all('[data-picked]').map((each) => each.dataset.sides ?? ''), ['tl', 'tr', 'l', 'r', 'bl', 'br']);
  equal([style(cell(2, 0)).backgroundImage.includes(roles.tertiary), style(cell(3, 1)).color], [true, roles.foreground]);
  await press('ArrowDown');
  equal([at(), picked()], ['5/1', []]);
});

test('Whole rows, all of it, and a column of rows', async () => {
  const { at, picked, all } = await openTable({ count: 6 });
  await press('ArrowDown');
  await press('Shift+ ');
  equal([at(), picked()], ['2/0', [0, 1, 2, 3, 4].map((column) => `2/${column}`)]);
  await press('Ctrl+a');
  equal([picked().length, picked().some((each) => each.startsWith('0/')), all('tr[aria-selected]').length], [30, false, 6]);
});

test('The pointer selects as the keys do', async () => {
  const { at, picked, cell, place, card, page } = await openTable();
  await click(cell(5, 2));
  equal([at(), picked(), page.document.activeElement.getAttribute('role')], ['5/2', [], 'grid']);
  await hold('Shift', () => click(cell(3, 2)));
  equal([at(), picked()], ['3/2', ['3/2', '4/2', '5/2']]);
  // A drag goes on past the lower edge, and the view follows it.
  const from = place(cell(2, 1)), view = place(card());
  await mouse('mousePressed', from.left + 20, from.top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', from.left + 20, view.bottom + 20, { button: 'left', buttons: 1 });
  await until(() => card().scrollTop > 100);
  await mouse('mouseReleased', from.left + 20, view.bottom + 20, { button: 'left', clickCount: 1 });
  const end = at();
  equal([picked().at(-1) === end, Number(end.split('/')[0]) > 11, end.endsWith('/1')], [true, true, true]);
  await new Promise((resolve) => setTimeout(resolve, 150));
  equal(at(), end);
});

test('A numbered table selects rows at its left', async () => {
  const { at, picked, all } = await openTable({ message: tableOf(8, 3, { head: { numbered: true } }) });
  const lefts = all('tr[data-row] .table-left');
  await click(lefts[3]);
  equal([at(), picked()], ['4/0', ['4/0', '4/1', '4/2']]);
  await hold('Shift', () => click(lefts[5]));
  equal([picked().length, all('.table-left[data-cursor]').length], [9, 0]);
});

test('The selection stays on its rows', async () => {
  const { page, at, picked } = await openTable({ count: 8 });
  for (const key of ['ArrowDown', 'ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowDown']) await press(key);
  equal(picked(), ['3/0', '4/0', '5/0']);
  page.say(changed({ order: [1, 2, 3, 20, 4, 5, 6, 7, 8], cells: [0, 1, 2, 3, 4].map((column) => ({ row: 20, at: column, text: 'new' })) }));
  equal([at(), picked()], ['5/0', ['3/0', '4/0', '5/0']]);
  page.say(changed({ order: [8, 5, 1, 2, 6, 7, 4] }));
  equal([at(), picked()], ['5/0', ['5/0', '4/0']]);
});

test('A row that goes hands the cursor to the nearest', async () => {
  for (const [orders, wanted] of [[[[1, 3, 4], [1, 4], []], ['3/1', '4/1', '0/1']], [[[1, 9, 3, 4]], ['9/1']], [[[1]], ['1/1']]]) {
    const { page, at } = await openTable({ count: 4 });
    for (const key of ['ArrowDown', 'ArrowRight']) await press(key);
    const seen = orders.map((order) => { page.say(changed({ order, cells: order.includes(9) ? [0, 1, 2, 3, 4].map((column) => ({ row: 9, at: column, text: 'z' })) : [] })); return at(); });
    equal(seen, wanted);
  }
});

test('A read never brings the cursor into view', async () => {
  const { page, grid, card, at, whole } = await openTable();
  await press('Ctrl+End');
  card().scrollTop = 0;
  await until(() => !grid().hasAttribute('aria-activedescendant'));
  page.say(changed({ cells: [{ row: 100, at: 1, text: 'far' }] }));
  equal([card().scrollTop, at()], [0, '']);
  await press('ArrowUp');
  equal([at(), whole()], ['99/4', true]);
});

test('A table takes no focus, and keeps its own', async () => {
  const { page, at } = await openTable();
  const button = page.document.createElement('button');
  page.document.body.append(button);
  await press('ArrowDown');
  page.say(tableOf(100, 5));
  equal([at(), page.document.activeElement.getAttribute('role')], ['2/0', 'grid']);
  button.focus();
  page.say(tableOf(100, 5));
  page.say(tableOf(100, 4));
  equal([page.document.activeElement === button, at()], [true, '2/0']);
});

test('The window hears where the cursor is, once a frame', async () => {
  const { page, selects, frame } = await openTable();
  await frame();
  equal([selects(), page.sent.find(({ t }) => t === 'select')], [['1/C0'], { t: 'select', v: 1, page: 'made', table: 'made', row: 1, column: 'C0' }]);
  let frames = 0;
  const count = () => { frames += 1; page.requestAnimationFrame(count); };
  page.requestAnimationFrame(count);
  await press('ArrowDown', { times: 10 });
  await frame();
  equal([selects().at(-1), selects().length - 1 <= frames], ['11/C0', true]);
  await press('Ctrl+End');
  await press('ArrowDown');
  await frame();
  equal(selects().at(-1), '0/C4');
  page.say({ ...tableOf(0, 0, { head: { newRow: undefined } }), page: 'other' });
  await frame();
  equal(page.sent.filter(({ t }) => t === 'select').at(-1), { t: 'select', v: 1, page: 'other', table: 'made', row: 0, column: '' });
});

test('Keys that are not the table are left alone', async () => {
  const { page, at } = await openTable();
  const stopped = [];
  page.addEventListener('keydown', (event) => { if (event.key !== 'Alt') stopped.push(event.defaultPrevented); });
  for (const key of ['Alt+ArrowLeft', 'x', 'Enter', 'F2', 'Delete', 'Escape', 'ArrowDown', 'Tab']) await press(key);
  equal([stopped, at()], [[false, false, false, false, false, false, true, false], '2/0']);
});

test('The words of a fault stand under the table', async () => {
  const { page, style } = await openTable({ count: 4 });
  page.say(changed({ cells: [{ row: 1, at: 0, text: 'x', state: 'refused', reason: 'There is <b>one</b>.', held: 'N' }] }));
  const words = page.document.querySelector('.table-words');
  equal([words.textContent, words.offsetHeight, words.getAttribute('aria-hidden'), style(words).marginTop], ['There is <b>one</b>.', 20, 'true', '8px']);
  await press('ArrowDown');
  equal([words.textContent, words.offsetHeight], ['', 0]);
});

test('A contrast theme fills the range and rings one', async () => {
  const { cell, style, page } = await openTable({ theme: 'contrast' });
  await press('Shift+ArrowDown');
  const probe = page.document.createElement('i');
  probe.style.color = 'HighlightText';
  page.document.body.append(probe);
  equal([style(cell(1, 0)).backgroundColor, style(cell(1, 0)).color, style(cell(1, 0)).boxShadow], [roles.tertiary, style(probe).color, 'none']);
  equal([style(cell(2, 0)).backgroundColor, style(cell(2, 0)).backgroundImage, style(cell(2, 0)).outlineStyle, style(cell(2, 0)).boxShadow], [roles.card, 'none', 'solid', 'none']);
});
