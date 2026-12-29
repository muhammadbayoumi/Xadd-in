import { test, equal, until, click, hold, mouse, press } from './run.js';
import { openPage } from './page.js';
import { tableOf, changed } from './tables.js';

// The cursor and the selection of a table, by real keys and a real pointer. Five columns, and a card of ten rows.
const roles = { card: 'rgb(2, 2, 2)', border: 'rgb(4, 4, 4)', foreground: 'rgb(5, 5, 5)', 'muted-foreground': 'rgb(6, 6, 6)', 'destructive-600': 'rgb(8, 8, 8)', 'warning-600': 'rgb(9, 9, 9)',
  tertiary: 'rgb(11, 11, 11)', accent: 'rgb(14, 14, 14)', ring: 'rgb(12, 12, 12)', 'brand-link': 'rgb(13, 13, 13)', 'tertiary-foreground': 'rgb(7, 7, 7)' };

const dress = (page, theme) => page.say({ t: 'theme', v: 1, id: theme, dark: false, contrast: theme === 'contrast', values: Object.fromEntries(Object.entries(roles).map(([role, colour]) => ['--color-' + role, colour])) });

async function openTable({ count = 100, theme = 'clay.light', width = 800, message = tableOf(count, 5) } = {}) {
  const page = await openPage(width, 34 * 11 + 2 + 28 + 26);
  dress(page, theme);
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
  if (!message.cursor) grid().focus();
  return { page, grid, card, all, place, style, at, picked, cell, whole, selects, frame };
}

test('Left and a drag stop beside and on the second key', async () => {
  const { card, cell, at, place, frame } = await openTable({ width: 600, message: tableOf(4, 10, { head: { keys: [0, 1] } }) });
  const edge = place(cell(1, 1)).right;
  await press('End');
  for (let i = 9; i > 2; i--) await press('ArrowLeft');
  equal([at(), place(cell(1, 2)).left], ['1/2', edge]);
  await press('End');
  await frame();
  const from = place(cell(1, 9)), x = edge - 10, y = from.top + 12;
  await mouse('mousePressed', from.left + 10, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', x, y, { button: 'left', buttons: 1 });
  await until(() => at() !== '1/9');
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  equal([at(), card().scrollLeft > 0], ['1/1', true]);
});

test('Only a new table restores and reveals the cursor', async () => {
  const message = { ...tableOf(100), cursor: { row: 96, column: 'C2' } };
  const { page, grid, at, whole, frame } = await openTable({ message });
  await frame();
  equal([at(), whole(), page.document.activeElement === grid()], ['96/2', true, false]);
  page.say({ ...message, cursor: { row: 1, column: 'C0' } });
  equal(at(), '96/2');
  page.say({ t: 'go', v: 1, page: 'made', table: 'made', row: 3, column: 'C1' });
  equal(at(), '3/1');
});

test('A table shown again stays where it is scrolled', async () => {
  const message = { ...tableOf(100), cursor: { row: 96, column: 'C2' } };
  const { page, card, at, frame } = await openTable({ message });
  await frame();
  card().scrollTop = 0;
  await frame();
  page.say(message);
  await frame();
  equal([card().scrollTop, at()], [0, '']);
});

test('Each stay reports the same cell once', async () => {
  const { page, grid, frame } = await openTable();
  grid().blur();
  await frame();
  const go = { t: 'go', v: 1, page: 'made', table: 'made', row: 1, column: 'C0', stay: true };
  page.say(go);
  page.say(go);
  await frame();
  equal(page.sent.filter(m => m.t === 'select' && m.went).map(m => [m.row, m.here]), [[1, false], [1, false]]);
});

test('Only the last waiting stay reports a move', async () => {
  const { page, at, frame } = await openTable();
  await press('F2');
  const go = row => page.say({ t: 'go', v: 1, page: 'made', table: 'made', row, column: 'C2', edit: row, stay: true });
  const moves = () => page.sent.filter(m => m.t === 'select' && m.went).map(m => m.row);
  go(2);
  go(3);
  await frame();
  equal([at(), moves()], ['1/0', []]);
  await press('Escape');
  await frame();
  equal([at(), moves()], ['3/2', [3]]);
});

test('An undo waits for an untouched F2 cell', async () => {
  const { page, at, cell } = await openTable();
  await click(cell(1, 2));
  await press('F2');
  page.say({ t: 'go', v: 1, page: 'made', table: 'made', row: 3, column: 'C2', edit: 1 });
  equal([!!page.document.querySelector('.table-editor:not([hidden])'), at()], [true, '1/2']);
  await press('Escape');
  equal(at(), '3/2');
});

test('A removed row restores focus and keeps the cursor', async () => {
  const { page, grid, at, cell } = await openTable();
  await click(cell(3, 2));
  grid().blur();
  page.say({ t: 'go', v: 1, page: 'made', table: 'made', row: 0, column: '', edit: 1 });
  equal([page.document.activeElement === grid(), at()], [true, '3/2']);
});

test('The arrows move the cell and keep it in view', async () => {
  const { at, whole, all, style, cell, grid } = await openTable();
  equal([at(), all('[data-current]').length, grid().getAttribute('aria-multiselectable')], ['1/0', 1, 'true']);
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
  equal(seen, ['1/4', '1/0', '1/4', '100/4', '100/0', '1/0', '10/0', '19/0', '10/0', '100/4', '100/4', '0/4', '0/4', '0/4', '1/0']);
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

// Two whole steps would leave mbi's ring in light under 3:1.
test('A selected cell in the current row', async () => {
  for (const [theme, step] of [['clay.light', 'tertiary'], ['clay.dark', 'tertiary'], ['supabase.light', 'tertiary'], ['mbi.dark', 'tertiary'], ['mbi.light', 'accent']]) {
    const { cell, style } = await openTable({ theme });
    for (const key of ['ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowRight']) await press(key);
    const layers = (row) => style(cell(row, 0)).backgroundImage.match(/rgb\([^)]*\)/g).filter((_, at) => at % 2 === 0);
    equal([theme, layers(3), layers(2)], [theme, [roles[step], roles.tertiary], [roles.tertiary]]);
  }
});

test('Whole rows, all of it, and a column of rows', async () => {
  const { at, picked, all } = await openTable({ count: 6 });
  await press('ArrowDown');
  await press('Shift+ ');
  equal([at(), picked()], ['2/0', [0, 1, 2, 3, 4].map((column) => `2/${column}`)]);
  await press('ArrowDown');
  await press('Ctrl+a');
  equal([picked().length, picked().some((each) => each.startsWith('0/')), all('tr[aria-selected]').length], [30, false, 6]);
  // No range takes the new-row line in.
  await press('Ctrl+End');
  await press('Shift+ArrowDown');
  equal([at(), picked()], ['6/4', []]);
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
  // One row left is no range. Its cell is where the next one begins, since the first is gone.
  page.say(changed({ order: [8, 5, 1, 2, 6, 7] }));
  equal([at(), picked()], ['5/0', []]);
  await press('Shift+ArrowDown');
  equal([at(), picked()], ['1/0', ['5/0', '1/0']]);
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

test('A column that is gone gives the first', async () => {
  const { page, at } = await openTable();
  await press('ArrowDown');
  await press('End');
  page.say(tableOf(100, 4));
  equal(at(), '2/0');
});

test('The window hears where the cursor is, once a frame', async () => {
  const { page, selects, frame } = await openTable();
  await frame();
  equal([selects(), page.sent.find(({ t }) => t === 'select')], [['1/C0', '1/C0'], { t: 'select', v: 1, page: 'made', table: 'made', row: 1, column: 'C0', here: false }]);
  // How many it hears between two pictures: never two.
  let before = selects().length, most = 0;
  const count = () => { most = Math.max(most, selects().length - before); before = selects().length; page.requestAnimationFrame(count); };
  page.requestAnimationFrame(count);
  await press('ArrowDown', { times: 10 });
  await frame();
  equal([selects().at(-1), most], ['11/C0', 1]);
  // Ten keys before one picture: the last place alone.
  const heard = selects().length;
  for (let each = 0; each < 10; each++) page.document.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key: 'ArrowUp', bubbles: true, cancelable: true }));
  await frame();
  equal(selects().slice(heard), ['1/C0']);
  await press('Ctrl+End');
  await press('ArrowDown');
  await frame();
  equal(selects().at(-1), '-1/C4');
  // The same place again is not news.
  const told = selects().length;
  page.say(changed({ cells: [{ row: 100, at: 1, text: '9' }] }));
  await frame();
  equal(selects().length, told);
  // The grid had the focus, so that of the next page has it (keyboard.ts).
  page.say({ ...tableOf(5, 5), page: 'second' });
  await frame();
  equal(page.sent.filter(({ t }) => t === 'select').at(-1), { t: 'select', v: 1, page: 'second', table: 'made', row: 1, column: 'C0', here: true });
  page.say({ ...tableOf(0, 0, { head: { newRow: undefined } }), page: 'other' });
  await frame();
  equal(page.sent.filter(({ t }) => t === 'select').at(-1), { t: 'select', v: 1, page: 'other', table: 'made', row: 0, column: '', here: true });
});

test('Keys that are not the table are left alone', async () => {
  const { page, at } = await openTable({ count: 1 });
  const stopped = [];
  page.addEventListener('keydown', (event) => { if (event.key !== 'Alt') stopped.push(event.defaultPrevented); });
  for (const key of ['Alt+ArrowLeft', 'Delete', 'Escape', 'Backspace', 'End', 'ArrowDown', 'Tab']) await press(key);
  equal([stopped, at(), page.document.activeElement.closest('.table')], [[false, true, false, false, true, true, false], '0/4', null]);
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

test('A row of a fault stays readable on the shade', async () => {
  const rows = { 1: { mark: 'error', note: 'A', more: [{ at: 1, open: '', kind: 'inherited' }, { at: 2, kind: 'derived' }] }, 2: { more: [{ at: 1, open: '', kind: 'inherited' }, { at: 2, kind: 'derived' }] } };
  const { cell, style } = await openTable({ message: tableOf(3, 4, { rows }) });
  const colours = (row) => [0, 1, 2, 3].map((column) => style(cell(row, column)).color);
  equal([colours(1), colours(2)], [Array(4).fill(roles.foreground), [roles.foreground, roles['tertiary-foreground'], roles['muted-foreground'], roles.foreground]]);
  await press('ArrowDown');
  equal([colours(1), colours(2)], [Array(4).fill(roles['destructive-600']), [roles.foreground, roles['muted-foreground'], roles['muted-foreground'], roles.foreground]]);
  // In a range every word is the foreground's, but for the current cell's.
  await press('Ctrl+a');
  equal([colours(1), colours(2)], [Array(4).fill(roles.foreground), Array(4).fill(roles.foreground)]);
});

test('The sign of a warning on the shade, in Mint light', async () => {
  for (const [theme, wanted] of [['supabase.light', roles.foreground], ['clay.light', roles['warning-600']]]) {
    const { grid, style } = await openTable({ theme, message: tableOf(2, 3, { rows: { 1: { more: [{ at: 1, mark: 'warning', note: 'A' }] } } }) });
    equal([theme, style(grid().querySelector('[data-sign="warning"]')).color], [theme, wanted]);
  }
});

test('The ring goes round the first column too', async () => {
  // Without numbers the first column has the fault's edge and the current row's bar beside it.
  const { cell, style } = await openTable({ message: tableOf(4, 3, { rows: { 3: { mark: 'error', note: 'A' } } }) });
  for (const key of ['Ctrl+End', 'ArrowLeft', 'Shift+ArrowUp', 'Shift+ArrowUp', 'Shift+ArrowLeft']) await press(key);
  // The sides that the ring has there, the edge under it, and the ring's colour on the line between two rows.
  const ring = { top: '0px 2px', left: '2px 0px', bottom: '0px -2px', right: '-2px 0px' };
  const seen = (row, column) => { const { boxShadow, borderImageSource } = style(cell(row, column)); return [Object.keys(ring).filter((side) => boxShadow.includes(`${roles.ring} ${ring[side]} `)).join(), borderImageSource.split(roles.ring).length - 1]; };
  equal([2, 3, 4].map((row) => [seen(row, 0), seen(row, 1)]), [[['top,left', 1], ['top,right', 1]], [['left', 1], ['right', 1]], [['left,bottom', 1], ['bottom,right', 1]]]);
  equal([style(cell(3, 0)).boxShadow.includes(roles['destructive-600']), style(cell(2, 0)).boxShadow.includes(roles['brand-link'])], [true, true]);
});

test('Of several tables, the one with the keys is shaded', async () => {
  const page = await openPage(800, 300), made = tableOf(12, 3);
  dress(page, 'clay.light');
  for (const id of ['a', 'b']) page.say({ ...made, tables: ['a', 'b'], id, head: { ...made.head, caption: id } });
  const [first, second] = page.document.querySelectorAll('[role="grid"]');
  const looks = () => [first, second].map((grid) => { const cell = grid.querySelector('[data-cursor]'), { backgroundImage, outlineStyle } = page.getComputedStyle(cell); return [backgroundImage !== 'none', outlineStyle]; });
  equal(looks(), [[false, 'none'], [false, 'none']]);
  second.focus({ preventScroll: true });
  equal(looks(), [[false, 'none'], [true, 'solid']]);
  // Each is as high as its rows, and the page scrolls to the row.
  await press('Ctrl+End');
  const whole = () => { const { top, bottom } = second.querySelector('[data-cursor]').getBoundingClientRect(); return [top >= 0, bottom <= 300]; };
  equal(whole(), [true, true]);
  await press('Ctrl+Home');
  equal(whole(), [true, true]);
});

test('One table keeps its shade without the keys', async () => {
  const { page, cell, style } = await openTable();
  page.document.activeElement.blur();
  equal([style(cell(1, 0)).backgroundImage !== 'none', style(cell(1, 0)).outlineStyle], [true, 'none']);
});

test('The words of a new row give way to the ring', async () => {
  const { page, style } = await openTable({ count: 1, message: tableOf(1, 3, { name: () => 'A', head: { newRow: 'A new row with words that run on over the next cell' } }) });
  const words = page.document.querySelector('.table-new b'), seen = [style(words).visibility];
  for (const key of ['ArrowDown', 'ArrowRight', 'ArrowUp']) { await press(key); seen.push(style(words).visibility); }
  equal(seen, ['visible', 'hidden', 'hidden', 'visible']);
});

test('A cut name is said whole, and many lines scroll', async () => {
  const long = 'A long name '.repeat(20).trim();
  const { page } = await openTable({ message: tableOf(2, 5, { name: (row) => (row === 1 ? long : 'B') }) });
  const words = page.document.querySelector('.table-words');
  equal([words.textContent, words.scrollHeight > words.clientHeight], [long, false]);
  page.say(changed({ cells: [{ row: 1, at: 0, text: 'x', state: 'refused', reason: 'One line.\n'.repeat(12), held: 'N' }] }));
  equal([words.offsetHeight, words.scrollHeight > words.clientHeight], [120, true]);
});

test('Two tables of one title name each its own cell', async () => {
  const page = await openPage(800, 600), made = tableOf(3, 3);
  for (const id of ['a', 'b']) page.say({ ...made, tables: ['a', 'b'], id, head: { ...made.head, caption: '\u062e\u0648\u0627\u0632\u064a\u0642' } });
  equal([...page.document.querySelectorAll('[role="grid"]')].map((grid) => grid.contains(page.document.getElementById(grid.getAttribute('aria-activedescendant')))), [true, true]);
});

test('A click on the new-row line stays there', async () => {
  const { at, picked, page, frame, selects } = await openTable({ count: 4 });
  await click(page.document.querySelector('.table-new [data-at="1"]'));
  await frame();
  equal([at(), picked(), selects().at(-1)], ['0/1', [], '-1/C1']);
});

test('The rows left of a range stay selected', async () => {
  const { page, at, picked } = await openTable({ count: 6 });
  for (const key of ['ArrowDown', 'ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowDown']) await press(key);
  page.say(changed({ order: [1, 2, 3, 4, 6] }));
  equal([at(), picked()], ['6/0', ['3/0', '4/0']]);
});

test('A row that came between is not taken later', async () => {
  const { page, at, picked } = await openTable({ count: 6 });
  for (const key of ['ArrowDown', 'ArrowDown', 'Shift+ArrowDown', 'Shift+ArrowDown']) await press(key);
  page.say(changed({ order: [1, 2, 3, 20, 4, 5, 6], cells: [0, 1, 2, 3, 4].map((column) => ({ row: 20, at: column, text: 'new' })) }));
  await press('Shift+ArrowRight');
  equal([at(), picked()], ['5/1', ['3/0', '3/1', '4/0', '4/1', '5/0', '5/1']]);
  await press('Shift+ArrowDown');
  equal([at(), picked().filter((each) => each.endsWith('/0'))], ['6/1', ['3/0', '4/0', '5/0', '6/0']]);
});

test('The words under the table never hide the cell', async () => {
  const refused = (row) => changed({ cells: [{ row, at: 0, text: 'x', state: 'refused', reason: 'No.', held: 'N' }] });
  const { page, at, whole, card } = await openTable();
  page.say(refused(12));
  const high = card().clientHeight;
  await press('ArrowDown', { times: 11 });
  equal([at(), card().clientHeight < high, whole()], ['12/0', true, true]);
  // Also where the words come to a cell that is in view at the lower edge.
  await press('ArrowDown', { times: 9 });
  equal(whole(), true);
  page.say(refused(21));
  equal([at(), page.document.querySelector('.table-words').textContent, whole()], ['21/0', 'No.', true]);
});

test('All of it, on an Arabic keyboard', async () => {
  const { picked } = await openTable({ count: 3 });
  await press('Ctrl+a', { as: '\u0634' });
  equal(picked().length, 15);
});

test('The range lies over the shade of its row', async () => {
  const { cell, style } = await openTable();
  for (const key of ['Shift+ArrowDown', 'Shift+ArrowRight']) await press(key);
  equal([cell(1, 0), cell(2, 0), cell(2, 1), cell(2, 2)].map((each) => style(each).backgroundImage.split('linear-gradient').length - 1), [1, 2, 1, 1]);
});

test('The new-row words come back without the keys', async () => {
  const { page, style } = await openTable({ count: 1 });
  await press('ArrowDown');
  const words = page.document.querySelector('.table-new b'), ringed = style(words).visibility;
  await press('Tab');
  equal([ringed, style(words).visibility], ['hidden', 'visible']);
});

test('The words follow the width of the name', async () => {
  const name = 'A name of some length that fits a wide window';
  const { page } = await openTable({ width: 1400, message: tableOf(2, 5, { name: () => name }) }), words = page.document.querySelector('.table-words');
  equal(words.textContent, '');
  page.frameElement.style.width = '500px';
  await until(() => words.textContent === name);
  page.frameElement.style.width = '1400px';
  await until(() => words.textContent === '' && words.offsetHeight === 0);
});

import { type } from './run.js';
import { box, near, say } from './drawing.js';
import { frame as windowFrame } from './frame.data.js';
import { pane } from './pane.data.js';

async function plan(message = tableOf(100)) {
  const page = await openPage(1100, 640);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 332, expanded: false, left: false, edge: null } });
  page.say(windowFrame);
  const scrolls = [];
  page.document.addEventListener('scroll', ({ target }) => {
    if (target.classList?.contains('table-card')) scrolls.push(target.scrollLeft);
  }, true);
  page.say(message);
  page.say(pane);
  say(page, 'Plan', `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" data-most="200">
    <path data-entity="A" d="M9 49h2v2h-2Z"/><path data-entity="A" d="M10 50h1v1h-1Z"/>
    <text data-entity="A" font-size="1" x="10" y="50">A</text>
    <path data-entity="B" d="M89 49h2v2h-2Z"/></svg>`);
  const get = selector => page.document.querySelector(selector);
  const mark = (...entities) => page.say({ t: 'marked', v: 1, entities });
  const go = row => page.say({ t: 'go', v: 1, page: tableOf(1).page, table: 'made', row, column: 'C2', stay: true });
  return { page, get, mark, go, scrolls };
}

test('A restored far column scrolls into view once', async () => {
  const { page, get, scrolls } = await plan({ ...tableOf(100, 20), cursor: { row: 1, column: 'C17' } });
  const card = get('.table-card'), cell = get('[data-cursor]'), left = card.scrollLeft;
  const visible = () => {
    const rect = cell.getBoundingClientRect();
    return rect.left >= get('th').getBoundingClientRect().right &&
      rect.right <= card.getBoundingClientRect().left + card.clientLeft + card.clientWidth &&
      !cell.hasAttribute('data-cut');
  };
  equal([cell.dataset.at, left > 0, visible()], ['17', true, true]);
  await new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve))));
  equal([scrolls, card.scrollLeft, visible()], [[left], left, true]);
});

test('Linked piles pan silently at the same zoom', async () => {
  const { page, get, mark } = await plan();
  const svg = get('.drawing svg'), view = () => svg.getAttribute('viewBox');
  const fit = view();
  mark('A');
  equal([get('.ink')?.children.length, view()], [3, fit]);
  mark('A', 'B');
  equal(get('.ink').children.length, 4);
  box(page).focus();
  await press('=', { times: 13 });
  const zoom = view();
  mark('B');
  equal([view() !== zoom, view().split(' ').slice(2)], [true, zoom.split(' ').slice(2)]);
  near(box(page).getBoundingClientRect().right - get('[data-entity="B"]').getBoundingClientRect().right, 16);
  const moved = view();
  mark('B');
  equal([view(), page.sent.filter(m => m.t === 'picked')], [moved, []]);
});

test('Linked piles keep a refused edit and move focus', async () => {
  const { page, get, mark, go } = await plan();
  const cell = () => get('[data-row="1"] [data-at="2"]');
  await click(cell());
  await type('abc');
  mark('A');
  await click(get('[data-entity="B"]'));
  equal([get('.ink')?.children.length, page.sent.filter(m => m.t === 'typed' || m.t === 'picked').map(m => m.text ?? m.entity)], [1, ['abc', 'B']]);
  go(2);
  const refused = { state: 'refused', reason: 'Enter a number.', held: '2.25' };
  page.say(changed({ t: 'answer', edit: page.sent.find(m => m.t === 'typed').edit, ...refused,
    cells: [{ row: 1, at: 2, text: 'abc', ...refused }] }));
  equal([cell().textContent, cell().dataset.state, cell().dataset.tip.includes(refused.reason)], ['abc', 'refused', true]);
  go(98);
  equal([get('tr[aria-selected]')?.dataset.row, get('[data-cursor]').dataset.at, page.document.activeElement === box(page)], ['98', '2', true]);
  await press('Enter');
  equal(page.document.activeElement === get('[role="grid"]'), true);
});

test('Linked piles go to an already marked name', async () => {
  const { page, get, mark, go } = await plan();
  mark('B');
  await click(get('[data-entity="B"]'));
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.entity), ['B']);
  go(1);
  box(page).dispatchEvent(new page.MouseEvent('dblclick', { bubbles: true }));
  equal(page.document.activeElement === get('[role="grid"]'), true);
});
