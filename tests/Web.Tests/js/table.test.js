import { say as draw, SHEET } from './drawing.js';
import { frame } from './frame.data.js';
import { test, equal, until, browser, press, click, mouse, type } from './run.js';
import { openPage } from './page.js';
import { ducts, sizes, tableOf, changed } from './tables.js';
import { steps } from './products.data.js';
import { pane } from './pane.data.js';

// The built page with a table on it. Every colour is made up, so a colour that is seen here came from the role it is named for.
const roles = { background: 'rgb(1, 1, 1)', card: 'rgb(2, 2, 2)', muted: 'rgb(3, 3, 3)', border: 'rgb(4, 4, 4)', foreground: 'rgb(5, 5, 5)', 'muted-foreground': 'rgb(6, 6, 6)', tertiary: 'rgb(12, 12, 12)',
  'tertiary-foreground': 'rgb(7, 7, 7)', 'destructive-600': 'rgb(8, 8, 8)', 'warning-600': 'rgb(9, 9, 9)', 'warning-300': 'rgb(10, 10, 10)', 'brand-link': 'rgb(11, 11, 11)' };

async function openTables(messages, { width = 800, height = 600, theme = 'clay.light', dark = false } = {}) {
  const page = await openPage(width, height);
  page.say({ t: 'theme', v: 1, id: theme, dark, contrast: theme === 'contrast', values: Object.fromEntries(Object.entries(roles).map(([role, colour]) => ['--color-' + role, colour])) });
  for (const message of [messages].flat()) page.say(message);
  const all = (selector, within = page.document) => [...within.querySelectorAll(selector)];
  const grids = () => all('[role="grid"]');
  const grid = grids()[0], card = grid?.parentElement;
  const head = () => all('th:not(.table-action)', grids()[0]);
  // The rows of data that are in the page now, by their ids.
  const rows = () => all('tr[data-row]', grids()[0]);
  const row = (id) => grids()[0].querySelector(`tr[data-row="${id}"]`);
  // The last line, with the star and the words of a new row.
  const newRow = (each = grids()[0]) => each.querySelector('.table-new');
  const cell = (id, at) => all('td[data-at]', row(id))[at];
  const texts = (id) => all('td[data-at]', row(id)).map((each) => each.textContent);
  const style = (element, layer) => page.getComputedStyle(element, layer);
  const place = (element) => element.getBoundingClientRect();
  // The whole view is covered by rows that stand one under the other, with 8 more above and below where there are any.
  const covered = () => {
    const ids = rows().map((each) => each.getAttribute('aria-rowindex')).map(Number), view = place(grids()[0].parentElement), now = grids()[0].parentElement;
    const first = Math.floor(now.scrollTop / 34), last = Math.ceil((now.scrollTop + now.clientHeight - 34) / 34), count = Number(grids()[0].getAttribute('aria-rowcount')) - 2;
    return [ids.every((each, index) => index === 0 || each === ids[index - 1] + 1), ids[0] - 2 === Math.max(0, first - 8), ids.at(-1) - 1 === Math.min(count, last + 8), view.height > 0];
  };
  // Scrolls as the user does. The page hears of it with its next picture; a test that must not wait says so itself.
  const scroll = (top, left = 0) => { card.scrollTop = top; card.scrollLeft = left; card.dispatchEvent(new page.Event('scroll')); };
  const sign = (element) => element.querySelector('svg')?.getAttribute('data-sign') ?? null;
  return { page, all, grids, grid, card, head, rows, row, newRow, cell, texts, style, place, scroll, sign, covered };
}

test('The value key matches cells and precedes Add', async () => {
  const message = tableOf(2, 3, { head: { caption: '', kinds: true, add: 'Add pile type', columns: [{}, {}, { kind: 'derived' }] },
    rows: { 2: { more: [{ at: 1, kind: 'inherited' }] } } });
  const { page, all, grid, cell, style, place } = await openTables(message, { width: 1600 });
  const [key] = all('.table-caption .table-kinds'), [add] = all('.table-caption .button');
  equal(key?.textContent, 'Typed · Inherited ↓ · Derived');
  equal([key.nextElementSibling === add, !!(key.compareDocumentPosition(grid) & Node.DOCUMENT_POSITION_FOLLOWING),
    place(key).left === place(key.parentElement).left, place(key).right + place(add).height <= place(add).left], [true, true, true, true]);
  equal(style(key).fontSize, '14px');
  const look = e => [style(e).color, style(e).fontStyle, style(e).fontWeight];
  equal([...key.children].map(look), [0, 1, 2].map(at => look(cell(2, at))));
  equal([key, ...key.children].every(e => e.tabIndex < 0 && !e.hasAttribute('role')), true);
  await painted(page);
  page.sent.length = 0;
  await click(key);
  equal(page.sent, []);
  page.say({ ...message, head: { ...message.head, kinds: false } });
  equal(all('.table-kinds').length, 0);
});

test('The value key yields to Add beside Drawing', async () => {
  const message = tableOf(2, 3, { head: { caption: '', kinds: true, add: 'Add pile type' } });
  for (const width of [1100, 600]) {
    const widths = { t: 'widths', v: 1, sidebar: { width: width === 600 ? 0 : 320, over: false, edge: null },
      pane: { width: width === 600 ? 280 : 332, expanded: false, left: false, edge: null } };
    const { page, all, place } = await openTables([widths, frame, { ...message, page: frame.open.page }, pane], { width });
    draw(page, 'P1', SHEET);
    await painted(page);
    const [key] = all('.table-kinds'), [add] = all('.table-caption .button');
    equal(key?.hidden, width === 600);
    const button = place(add);
    equal([add.textContent, button.right <= place(add.parentElement).right, add.scrollWidth <= add.clientWidth], ['Add pile type', true, true]);
    page.say({ ...widths, pane: { ...widths.pane, width: 0 } });
    await painted(page);
    equal([place(key).width > 0, place(add).width, place(add).height], [true, button.width, button.height]);
  }
});

const headingMessages = page => page.sent.filter(m => ['typed', 'select', 'open'].includes(m.t));

test('Heading help keeps the row and grid focus', async () => {
  const { page, grid, head, cell, scroll, card } = await openTables(tableOf(80, 4, { head: { about: 'guide' } }));
  await click(cell(3, 1));
  await until(() => page.sent.some(m => m.here && m.row === 3));
  scroll(900);
  page.sent.length = 0;
  await click(head()[2]);
  equal(headingMessages(page), [
    { t: 'select', v: 1, page: 'made', table: 'made', row: 3, column: 'C2', here: true },
    { t: 'open', v: 1, project: '', page: '', tab: 'guide' },
  ]);
  equal([card.scrollTop <= 68, page.document.activeElement === grid, cell(3, 2).hasAttribute('data-cursor')], [true, true, true]);
  await click(head()[2]);
  equal(page.sent.filter(m => m.t === 'select').length, 1);
  await press('ArrowRight');
  equal(cell(3, 3).hasAttribute('data-cursor'), true);
});

test('Heading help takes text before a refusal', async () => {
  const { page, grid, head, cell } = await openTables(tableOf(2, 3, { head: { about: 'guide' } }));
  grid.focus();
  await press('ArrowRight');
  await type('abc');
  page.sent.length = 0;
  await click(head()[2]);
  equal(headingMessages(page).map(m => m.t), ['typed', 'select', 'open']);
  const typed = headingMessages(page)[0];
  equal(typed.text, 'abc');
  const refusal = { state: 'refused', reason: 'A number.', held: '1.25' };
  page.say(changed({ t: 'answer', edit: typed.edit, ...refusal, cells: [{ row: 1, at: 1, text: 'abc', ...refusal }] }));
  equal([cell(1, 1).textContent, cell(1, 1).dataset.state, cell(1, 2).hasAttribute('data-cursor')], ['abc', 'refused', true]);
});

test('Heading help uses the shown project and tab', async () => {
  const messages = steps.ducts.map(m => m.t === 'table' ? { ...m, head: { ...m.head, about: 'issues' } } : m);
  const { page, head } = await openTables(messages, { width: 1100 });
  await click(head()[1]);
  equal(page.sent.filter(m => m.t === 'open'), [{ t: 'open', v: 1, project: 'project-1', page: '', tab: 'issues' }]);
});

test('Heading help on an empty table uses the new line', async () => {
  const { page, head, newRow } = await openTables(tableOf(0, 3, { head: { about: 'guide' } }));
  await until(() => page.sent.some(m => m.t === 'select'));
  page.sent.length = 0;
  await click(head()[1]);
  const messages = headingMessages(page);
  equal(messages.map(m => m.t), ['select', 'open']);
  equal([messages[0].row < 0, messages[0].column, messages[0].here], [true, 'C1', true]);
  equal(newRow().querySelector('[data-cursor]').dataset.at, '1');
});

test('Heading help with and without read-only rows', async () => {
  for (const count of [0, 1]) {
    const { page, head } = await openTables(tableOf(count, 3, { head: { about: 'guide', readOnly: 'Busy', newRow: undefined, add: undefined } }));
    await until(() => page.sent.some(m => m.t === 'select'));
    page.sent.length = 0;
    await click(head()[1]);
    equal(headingMessages(page).map(m => m.t), count ? ['select', 'open'] : ['open']);
  }
});

test('Heading help keeps names, tips and blank heads', async () => {
  for (const about of [undefined, 'guide']) {
    const { page, head, grid, style } = await openTables(tableOf(2, 3, { head: { about, numbered: true, deletes: true,
      columns: [{ mark: 'error', note: 'Fault', tip: 'Tip' }, { tip: 'Tip' }] } }));
    const [mark, first, second, third] = head();
    equal([first.textContent, first.tabIndex, first.dataset.tip, second.dataset.tip, third.dataset.tip], ['Name', -1, 'Fault', 'Tip', undefined]);
    equal(style(first).cursor === 'help', !!about);
    await until(() => page.sent.some(m => m.t === 'select'));
    page.sent.length = 0;
    if (!about) await click(second);
    await click(mark);
    await click(grid.querySelector('th.table-action'));
    first.dispatchEvent(new page.MouseEvent('mousedown', { bubbles: true, button: 2 }));
    equal(headingMessages(page), []);
    if (about) {
      const down = new page.MouseEvent('mousedown', { bubbles: true, cancelable: true });
      first.querySelector('svg').dispatchEvent(down);
      page.dispatchEvent(new page.MouseEvent('mousemove', { clientX: 500, clientY: 200 }));
      page.dispatchEvent(new page.MouseEvent('mouseup', { clientX: 500, clientY: 200 }));
      equal([down.defaultPrevented, page.getSelection().toString(), grid.querySelector('[data-cursor]').dataset.at], [true, '', '0']);
    }
  }
});

test('Leading keys stay together up to half the card', async () => {
  const message = tableOf(40, 14, { head: { keys: [0, 1, 3], numbered: true } });
  const { card, cell, head, place, style, scroll } = await openTables(message, { width: 600 });
  const edge = place(cell(1, 1)).right, width = edge - place(head()[0]).left;
  scroll(680, 10000);
  const stays = () => place(cell(21, 1)).right === edge;
  equal([stays(), place(head()[2]).right, place(cell(21, 3)).right < edge], [true, edge, true]);
  equal([0, 1].map(at => style(cell(21, at), '::after').backgroundColor), ['rgba(0, 0, 0, 0)', roles.border]);
  card.style.width = '260px';
  await until(() => !stays());
  equal([width > 130, place(cell(21, 0)).left], [true, place(head()[0]).right]);
  card.style.width = '500px';
  await until(stays);
});

test('A number under the second key has the mark', async () => {
  const { cell, place, scroll } = await openTables(tableOf(4, 14, { head: { keys: [0, 1] } }), { width: 600 });
  scroll(0, place(cell(1, 2)).width - 12);
  equal([place(cell(1, 2)).left < place(cell(1, 1)).right, cell(1, 2).dataset.cut, cell(1, 1).dataset.cut], [true, 'left', undefined]);
});

test('Fittings keeps the number and new fitting words', async () => {
  const { head } = steps.fittings.find(each => each.t === 'table');
  const message = tableOf(3, 10, { head, name: () => 'D-01', text: (row, at) => at === 1 ? String(row) : at === 2 ? 'Bend' : String(at * row) });
  for (const theme of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark', 'contrast']) {
    const { page, grid, cell, head, place, newRow, scroll, style } = await openTables(message, { width: 600, theme, dark: theme.endsWith('.dark') });
    grid.focus();
    await press('ArrowRight');
    await press('F2');
    equal(!!grid.parentElement.querySelector('input')?.offsetHeight, false);
    await press('Shift+ArrowDown');
    const edge = place(cell(1, 0)).right;
    for (const left of [0, 10000]) {
      scroll(0, left);
      const words = newRow().querySelector('b'), box = place(words);
      equal([place(head()[1]).left, place(cell(1, 1)).left, place(cell(2, 1)).left], [edge, edge, edge]);
      equal([box.right > edge, page.document.elementFromPoint(box.right - 2, box.top + 5) === words], [true, true]);
      equal([1, 2, 3].map(row => style(cell(row, 1)).backgroundColor), [theme === 'contrast' ? roles.tertiary : roles.card, roles.card, roles.card]);
    }
  }
});

test('A table shows its titles, rows and new-row line', async () => {
  const { page, head, rows, texts, cell, style, grid, newRow, place, card } = await openTables([{ ...ducts, head: { ...ducts.head, deletes: true, keys: [0] } }, sizes]);
  equal(head().map((each) => each.textContent), ['Mark', 'Size', 'Length (mm)', 'Volume (m\u00b3)']);
  equal([rows().length, texts(1), texts(2)], [2, ['D-01', 'A', '4200', '0.756'], ['D-02', '', '3100', '']]);
  equal([style(cell(1, 3)).fontStyle, style(cell(1, 2)).fontStyle, style(cell(1, 3)).color, style(cell(1, 2)).color], ['italic', 'normal', roles['muted-foreground'], roles.foreground]);
  const last = newRow();
  equal([last.textContent.replace(/\s+/g, ' ').trim(), style(last.querySelector('td')).color], ['* New duct', roles['tertiary-foreground']]);
  // As high as its rows, and as wide as the page less 14 at each side.
  equal([place(card).height, place(card).left, page.innerWidth - place(card).right], [34 * 4 + 2, 14, 14]);
  equal([grid.getAttribute('aria-label'), grid.getAttribute('aria-rowcount'), rows()[1].getAttribute('aria-rowindex')], ['Ducts', '4', '3']);
  equal(['aria-readonly', 'aria-description', 'data-tip'].map((name) => cell(1, 3).getAttribute(name)), ['true', "The size's area by the length.", "The size's area by the length."]);
  equal(['aria-readonly', 'aria-description', 'data-tip'].map((name) => cell(1, 2).getAttribute(name)), [null, null, null]);
});

test('Two tables stand in order, and words take over', async () => {
  const { page, grids, newRow, place } = await openTables([sizes, ducts]);
  equal(grids().map((each) => each.getAttribute('aria-label')), ['Ducts', 'Duct sizes']);
  const [first, second] = grids().map((each) => place(each.parentElement.parentElement));
  equal(Math.round(second.top - first.bottom), 14);
  // A table with no row says so under its new-row line.
  equal([newRow(grids()[1]), newRow(grids()[1]).nextElementSibling].map((each) => [each.textContent.trim(), each.offsetHeight]), [['* New size', 34], ['No sizes yet.', 34]]);
  equal(newRow(grids()[0]).nextElementSibling.offsetHeight, 0);
  page.say({ t: 'words', v: 1, text: 'Open a project.' });
  equal([grids().length, page.document.getElementById('words').textContent], [0, 'Open a project.']);
  // A change of a table that is not on the page is nobody's.
  page.say({ t: 'rows', v: 1, id: 'ducts', cells: [{ row: 1, at: 2, text: '9' }] });
  equal([grids().length, page.sent.length], [0, 1]);
  for (const each of [ducts, sizes]) page.say(each);
  equal([grids().length, page.document.getElementById('words').textContent], [2, '']);
});

test('Another page takes the place of the tables', async () => {
  const { page, grids } = await openTables([ducts, sizes]);
  page.say(tableOf(3));
  equal(grids().map((each) => each.getAttribute('aria-label')), ['Made up']);
  draw(page, 'Plan', '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0H10V10H0Z"/></svg>');
  equal([grids().length, page.document.querySelectorAll('.drawing svg').length], [0, 1]);
  page.say(tableOf(3));
  equal([grids().length, page.document.querySelector('.drawing').hidden], [1, true]);
});

test('Only the rows in view are in the page', async () => {
  const { page, grid, card, rows, row, scroll, place, head, covered } = await openTables(tableOf(1000), { height: 500 });
  equal(grid.getAttribute('aria-rowcount'), '1002');
  const start = place(head()[0]).bottom;
  for (const top of [0, 17000, 1e6]) {
    scroll(top);
    if (rows().length > 32) throw new Error(`${rows().length} rows are in the page.`);
    // Every row stands at its number times 34, whatever stands above it.
    const wrong = rows().filter((each) => Math.abs(place(each).top + card.scrollTop - start - (Number(each.dataset.row) - 1) * 34) > 0.5);
    equal([top, wrong.length, place(rows()[0]).height], [top, 0, 34]);
    // No gap is in view, at the top or at the bottom.
    const [first, last] = [rows()[0], rows().at(-1)].map(place);
    equal([top, first.top <= start, last.bottom >= place(card).bottom - 36], [top, true, true]);
    equal([top, covered()], [top, [true, true, true, true]]);
  }
  equal([row(1000) !== null, card.scrollHeight - card.scrollTop - card.clientHeight < 1], [true, true]);
  // Nine rows of ten go while the last ones are in view: what is left is there at once, with no scroll that tells of it.
  page.say(changed({ order: Array.from({ length: 100 }, (_, index) => index + 1) }));
  equal([row(100) !== null, covered(), card.scrollHeight - card.scrollTop - card.clientHeight < 1], [true, [true, true, true, true], true]);
});

test('The header and the first column stay', async () => {
  const { page, head, cell, scroll, place, card, style } = await openTables(tableOf(500, 14), { width: 600, height: 400 });
  const at = () => [place(head()[0]).top, place(head()[0]).left, place(head()[5]).top].map(Math.round);
  const before = at(), left = Math.round(place(cell(1, 0)).left);
  equal(style(cell(1, 0), '::after').backgroundColor, 'rgba(0, 0, 0, 0)');
  scroll(5000, 300);
  equal([at(), Math.round(place(cell(150, 0)).left), Math.round(place(head()[1]).left) < before[1]], [before, left, true]);
  equal(style(cell(150, 0), '::after').backgroundColor, roles.border);
  // What scrolls goes under it, and under the header.
  const name = place(cell(150, 0));
  equal(page.document.elementFromPoint(name.left + 20, name.top + 10).closest('td').dataset.at, '0');
  equal(page.document.elementFromPoint(place(card).left + 200, place(card).top + 10).closest('th') !== null, true);
});

test('A changed cell changes alone', async () => {
  const { page, rows, texts, cell, scroll, style } = await openTables(tableOf(200), { height: 400 });
  const before = rows(), other = cell(3, 1);
  page.say(changed({ cells: [{ row: 3, at: 2, text: '7.50', open: '7.5', state: 'waiting' }, { row: 180, at: 1, text: 'far' }] }));
  equal([rows().every((each, index) => each === before[index]), cell(3, 1) === other, texts(3)[2]], [true, true, '7.50']);
  equal([style(cell(3, 2), '::before').backgroundColor, style(cell(3, 2), '::before').opacity, style(cell(3, 2)).color], [roles['warning-300'], '0.75', roles.foreground]);
  scroll(179 * 34);
  equal(texts(180)[1], 'far');
  scroll(0);
  // It comes whole: with no state it is written.
  page.say(changed({ cells: [{ row: 3, at: 2, text: '7.50', open: '7.5' }] }));
  equal(style(cell(3, 2), '::before').content, 'none');
});

test('Rows that come and go leave the view where it is', async () => {
  const { page, grid, rows, row, newRow, scroll, place, texts } = await openTables(tableOf(200), { height: 400 });
  scroll(49 * 34 + 10);
  const top = place(row(50)).top, element = row(50);
  const order = Array.from({ length: 200 }, (_, index) => index + 1);
  const cells = [201, 202].flatMap((id) => [0, 1, 2, 3].map((at) => ({ row: id, at, text: `${id}/${at}` })));
  page.say(changed({ order: [201, 202, ...order], cells }));
  equal([Math.round(place(row(50)).top - top), row(50) === element, grid.getAttribute('aria-rowcount')], [0, true, '204']);
  // The row in view goes: the one after it is there.
  page.say(changed({ order: [201, 202, ...order.filter((id) => id !== 50)] }));
  equal([row(50), Math.round(place(row(51)).top - top)], [null, 0]);
  scroll(0);
  equal([rows()[0].dataset.row, texts(201)], ['201', ['201/0', '201/1', '201/2', '201/3']]);
  // A row that comes back brings its cells with it.
  page.say(changed({ order: [50, ...order.filter((id) => id !== 50)], cells: [0, 1, 2, 3].map((at) => ({ row: 50, at, text: `again ${at}` })) }));
  scroll(0);
  equal(texts(50), ['again 0', 'again 1', 'again 2', 'again 3']);
  page.say(changed({ order: [] }));
  const none = newRow().nextElementSibling;
  equal([rows().length, none.textContent, none.offsetHeight, none.getAttribute('aria-rowindex'), grid.getAttribute('aria-rowcount')], [0, 'None yet.', 34, '3', '3']);
  page.say(changed({ order: [50], cells: [0, 1, 2, 3].map((at) => ({ row: 50, at, text: 'x' })) }));
  equal([none.offsetHeight, grid.getAttribute('aria-rowcount')], [0, '3']);
});

test('A row that goes takes its fault along', async () => {
  const { page, row, sign, cell } = await openTables(tableOf(20));
  // The first row goes, and in the same answer another one gets a sign, which makes a column wider.
  page.say(changed({ order: Array.from({ length: 19 }, (_, index) => index + 2), marks: [{ row: 2, mark: 'error', note: 'Error.' }] }));
  equal([row(1), sign(cell(2, 0))], [null, 'error']);
  page.say(changed({ order: [3] }));
  // It comes back whole, and with no mark it has none.
  page.say(changed({ order: [3, 2], cells: [0, 1, 2, 3].map((at) => ({ row: 2, at, text: `${at}` })) }));
  equal([sign(cell(2, 0)), row(2).dataset.fault], [null, undefined]);
});

test('A name too long is cut in the middle', async () => {
  const name = 'P-0123456789-the-long-name-of-one-row-that-does-not-fit-0123456789-017A';
  const { page, cell, place, card } = await openTables(tableOf(3, 8, { name: (row) => (row === 2 ? name : `N-${row}`) }), { width: 600 });
  const text = cell(2, 0).textContent, [start, end] = text.split('\u2026');
  equal([name.startsWith(start), name.endsWith(end), end.length, start.length > 2], [true, true, 6, true]);
  equal([cell(2, 0).getAttribute('data-tip'), cell(2, 0).getAttribute('aria-description')], [name, name]);
  equal(Math.round(place(cell(2, 0)).width), Math.round(card.clientWidth * 0.3));
  equal([cell(1, 0).textContent, cell(1, 0).getAttribute('data-tip')], ['N-1', null]);
  // A title of that column too, since it never scrolls into view.
  const title = 'A title that is much too long for the first column', long = await openTables(tableOf(3, 8, { head: { columns: [{ title }] } }), { width: 600 });
  const [first] = long.head();
  equal([first.textContent.includes('\u2026'), title.endsWith(first.textContent.split('\u2026')[1]), first.getAttribute('data-tip'), Math.round(long.place(first).width)], [true, true, title, Math.round(long.card.clientWidth * 0.3)]);
});

test('A name that grows too long is cut as well', async () => {
  const name = 'P-0123456789-the-long-name-of-one-row-that-does-not-fit-0123456789-017A';
  // The first column has just its share before, so no width changes as the name comes.
  const { page, cell, head, place, card } = await openTables(tableOf(3, 3, { head: { columns: [{ title: 'x'.repeat(23) }, { title: 'y'.repeat(29) }, { title: 'y'.repeat(29) }] } }), { width: 600 });
  page.say(changed({ cells: [{ row: 2, at: 0, text: name }] }));
  equal([cell(2, 0).textContent.includes('\u2026'), cell(2, 0).getAttribute('data-tip'), place(head()[0]).width <= card.clientWidth * 0.3 + 1], [true, name, true]);
  const wide = await openTables(tableOf(3, 8, { name: (row) => (row === 2 ? name : `N-${row}`) }), { width: 600 });
  const { page: again, cell: at } = wide;
  // With room for all of it, it is whole.
  again.frameElement.style.width = '1200px';
  await until(() => at(2, 0).textContent === name);
  equal(at(2, 0).getAttribute('data-tip'), null);
});

test('A column fits its widest text, wherever it is', async () => {
  const wide = 'the widest text of its column', { page, cell, scroll, card, place, head } = await openTables(tableOf(1000, 9, { text: (row, at) => (row === 900 && at === 2 ? wide : '1') }), { width: 600, height: 400 });
  const width = place(head()[2]).width;
  scroll(899 * 34);
  const box = cell(900, 2).firstElementChild;
  equal([box.textContent, box.scrollWidth <= box.clientWidth, place(cell(900, 2)).width === width], [wide, true, true]);
  // Numbers are added up and not measured, and fit all the same.
  page.say(changed({ cells: [{ row: 899, at: 4, text: '-1,234,567.8901' }] }));
  const number = cell(899, 4).firstElementChild;
  equal([number.scrollWidth <= number.clientWidth, place(cell(899, 4)).width - 16 - page.Math.round(number.clientWidth) < 2, place(head()[4]).width > 100], [true, true, true]);
  // A column grows with what is typed, and does not shrink again until the table comes anew.
  page.say(changed({ cells: [{ row: 899, at: 3, text: wide + wide }] }));
  const grown = place(head()[3]).width;
  page.say(changed({ cells: [{ row: 899, at: 3, text: '1' }] }));
  equal([grown > width, place(head()[3]).width, card.scrollTop], [true, grown, 899 * 34]);
  // Room that is left is shared: the columns fill the card.
  const few = await openTables(tableOf(3, 3));
  const widths = few.head().map((each) => few.place(each).width);
  equal(Math.round(widths.reduce((sum, each) => sum + each, 0)), few.card.clientWidth);
  // In proportion: a column that needs three times as much gets three times as much.
  const uneven = await openTables(tableOf(1, 2, { name: () => 'm'.repeat(10), text: () => 'm'.repeat(30) }));
  const [narrow, broad] = uneven.head().map((each) => uneven.place(each).width), letters = (count) => { const pen = uneven.page.document.createElement('canvas').getContext('2d'); pen.font = '13px "Segoe UI"'; return Math.ceil(pen.measureText('m'.repeat(count)).width) + 17; };
  equal(Math.abs(broad / narrow - letters(30) / letters(10)) < 0.02, true);
});

test('A fault has one sign, and says why', async () => {
  const { page, cell, sign, style, row, place } = await openTables(tableOf(5));
  const said = () => [sign(cell(2, 1)), cell(2, 1).getAttribute('data-tip'), cell(2, 1).getAttribute('aria-description'), cell(2, 1).getAttribute('aria-invalid')];
  const right = () => { const range = page.document.createRange(); range.selectNodeContents(cell(3, 1).firstElementChild); return Math.round(range.getBoundingClientRect().right); };
  page.say(changed({ cells: [{ row: 2, at: 1, text: '5', mark: 'warning', note: 'Warning: too short.\nWarning: too thin.' }] }));
  equal([said(), style(cell(2, 1).querySelector('svg')).color], [['warning', 'Warning: too short.\nWarning: too thin.', 'Warning: too short.\nWarning: too thin.', null], roles['warning-600']]);
  equal([style(cell(2, 2)).color, style(cell(3, 2)).color], [roles['warning-600'], roles.foreground]);
  equal([place(cell(2, 1).querySelector('svg')).left - place(cell(2, 1)).left, place(cell(2, 1).querySelector('svg')).width], [7, 16]);
  // Each fault has its own shape: a triangle's path, and a circle with two lines.
  equal([...cell(2, 1).querySelector('svg').children].map((each) => each.localName).includes('circle'), false);
  equal(cell(2, 1).querySelector('svg').children.length > 1, true);
  const numbers = right();
  // Refused: the reason alone, and the error's sign.
  page.say(changed({ cells: [{ row: 2, at: 1, text: 'x', side: 'left', state: 'refused', reason: 'It needs a number.', held: '5', mark: 'warning', note: 'Warning: too short.' }] }));
  equal([said(), cell(2, 1).querySelectorAll('svg').length, style(cell(2, 1).querySelector('svg')).color, style(cell(2, 1)).textAlign], [['error', 'It needs a number.', 'It needs a number.', 'true'], 1, roles['destructive-600'], 'left']);
  equal(cell(2, 1).querySelectorAll('svg circle').length, 1);
  equal([style(cell(2, 0)).boxShadow.startsWith(roles['destructive-600']), style(cell(2, 2)).color], [true, roles['destructive-600']]);
  // What waits in the first cell leaves the edge and the strip after it as they are.
  page.say(changed({ cells: [{ row: 2, at: 0, text: 'N', state: 'waiting' }] }));
  equal([style(cell(2, 0), '::before').left, style(cell(3, 0), '::before').content], ['4px', 'none']);
  page.say(changed({ cells: [{ row: 2, at: 1, text: '6' }] }));
  equal([said(), style(cell(2, 0)).boxShadow, style(cell(2, 2)).color, right() === numbers, row(2).dataset.fault], [[null, null, null, null], 'none', roles.foreground, true, undefined]);
});

test('A row with a fault has its sign in the first cell', async () => {
  const { page, cell, sign, row } = await openTables(tableOf(4, 4, { rows: { 2: { mark: 'error', note: 'Error: no length.', more: [{ at: 0, mark: 'warning', note: 'Warning: named twice.' }] } } }));
  equal([0, 1, 2, 3].map((at) => sign(cell(2, at))), ['error', null, null, null]);
  equal([0, 1].map((at) => cell(2, at).getAttribute('aria-invalid')), ['true', null]);
  equal([cell(2, 0).getAttribute('data-tip'), row(2).dataset.fault], ['Error: no length.\nWarning: named twice.', 'error']);
  // The row's mark goes, and its cell's stays.
  page.say(changed({ marks: [{ row: 2 }] }));
  equal([sign(cell(2, 0)), cell(2, 0).getAttribute('data-tip'), row(2).dataset.fault], ['warning', 'Warning: named twice.', 'warning']);
  page.say(changed({ marks: [{ row: 3, mark: 'warning', note: 'Warning: far.' }], cells: [{ row: 3, at: 0, text: 'x', state: 'refused', reason: 'There is one.', held: 'N-0003' }] }));
  equal([sign(cell(3, 0)), cell(3, 0).getAttribute('data-tip'), row(3).dataset.fault], ['error', 'There is one.', 'error']);
});

test('A sign has room of its own', async () => {
  const { page, head, place, cell, rows, style } = await openTables(tableOf(4, 14), { width: 600 });
  const before = place(head()[2]).width;
  page.say(changed({ cells: [{ row: 3, at: 2, text: '6.25', mark: 'error', note: 'Error.' }] }));
  // The title has room for the number and the sign before it, and the numbers stay in line.
  equal([place(head()[2]).width - before, [1, 3].map((id) => [style(cell(id, 2)).paddingLeft, style(cell(id, 2)).paddingRight])], [0, [['26px', '6px'], ['26px', '6px']]]);
  // A table that takes no row has no line under its last one.
  const fixed = await openTables(tableOf(3, 3, { head: { newRow: undefined } }));
  equal([1, 2, 3].map((id) => fixed.style(fixed.cell(id, 0)).borderBottomWidth), ['1px', '1px', '0px']);
  equal(rows().length, 4);
});

test('A header has its own sign and words', async () => {
  const { head, sign } = await openTables(tableOf(2, 3, { head: { columns: [{}, { mark: 'error', note: 'Error: twice.', tip: 'What it is.' }, { tip: 'What it is.' }] } }));
  equal(head().map(sign), [null, 'error', null]);
  equal(head().map((each) => [each.getAttribute('data-tip'), each.getAttribute('aria-description')]), [[null, null], ['Error: twice.', 'Error: twice.'], ['What it is.', 'What it is.']]);
});

test('Only a numbered table has a column at the left', async () => {
  const plain = await openTables(tableOf(3));
  equal([plain.head().length, plain.newRow().textContent.trim()], [4, '* New one']);
  const { head, newRow, place, card, cell, scroll } = await openTables(tableOf(300, 12, { head: { numbered: true } }), { width: 600 });
  equal([head().length, place(head()[0]).width, head()[0].textContent], [13, 34, '']);
  const [star, words] = newRow().querySelectorAll('td');
  equal([star.textContent, words.textContent.trim(), place(cell(1, 0)).left - place(card).left - 1], ['*', 'New one', 34]);
  scroll(0, 200);
  equal([place(head()[0]).left - place(card).left - 1, place(cell(1, 0)).left - place(card).left - 1], [0, 34]);
});

test('A table that is not there says why, alone', async () => {
  const { page, all } = await openTables({ ...tableOf(0, 3, { head: { none: 'The table is not here.' } }) });
  const table = page.document.querySelector('.table');
  equal([table.textContent, all('th', table).length], ['Made upThe table is not here.', 0]);
  equal(table.querySelector('.table-card').clientHeight, table.querySelector('.table-none').offsetHeight);
});

test('Inherited values are italic with an arrow', async () => {
  const { page, cell, style } = await openTables(tableOf(3, 3, { head: { columns: [{}, { says: 'The usual.' }] }, rows: { 2: { more: [{ at: 1, open: '', kind: 'inherited' }] } } }));
  equal([cell(2, 1).textContent, style(cell(2, 1)).fontStyle, style(cell(2, 1)).color, cell(2, 1).getAttribute('data-tip')], ['2.25 \u2193', 'italic', roles['tertiary-foreground'], 'The usual.']);
  // Typed over, it is a value like any other, also where the column has words for the others.
  page.say(changed({ cells: [{ row: 2, at: 1, text: '9' }] }));
  equal([cell(2, 1).textContent, style(cell(2, 1)).fontStyle, cell(2, 1).getAttribute('data-tip')], ['9', 'normal', null]);
});

test('Every text is text', async () => {
  const evil = '<img src=x onerror="window.ran = 1">';
  const { page, head, cell, grid } = await openTables(tableOf(2, 2, { name: () => evil, head: { caption: evil, newRow: evil, columns: [{ title: evil }] }, rows: { 1: { mark: 'error', note: evil } } }), { width: 1200 });
  equal([page.document.images.length, page.ran === undefined, head()[0].textContent, cell(1, 0).textContent, cell(1, 0).getAttribute('data-tip')], [0, true, evil, evil, evil]);
  equal(grid.getAttribute('aria-label'), evil);
  // With no words over it the grid has its first column's name.
  const bare = await openTables(tableOf(1, 2, { head: { caption: '' } }));
  equal(bare.grid.getAttribute('aria-label'), 'Name');
});

test('The same table again keeps its place', async () => {
  const { page, scroll, card, rows, texts } = await openTables(tableOf(500, 14), { width: 600, height: 400 });
  scroll(3400, 120);
  page.say(tableOf(500, 14, { text: (row, at) => `${row}x${at}` }));
  equal([card.isConnected, card.scrollTop, card.scrollLeft, texts(101)[1]], [true, 3400, 120, '101x1']);
  equal(rows().some((each) => each.dataset.row === '101'), true);
});

test('Each look has its header, corner and faults', async () => {
  const grounds = {};
  for (const [theme, dark] of [['clay.light', false], ['clay.dark', true], ['supabase.light', false], ['supabase.dark', true]]) {
    const { head, card, cell, style, place } = await openTables(tableOf(3, 3, { rows: { 2: { mark: 'warning', note: 'Warning.' } } }), { theme, dark });
    grounds[theme] = [style(head()[0]).backgroundImage.includes(dark ? roles.background : roles.muted), style(head()[0]).backgroundColor, style(card).borderTopLeftRadius, style(cell(2, 1)).color];
    equal([place(head()[0]).height, style(head()[0]).fontSize, style(head()[0]).color, style(cell(1, 0)).fontSize, style(cell(1, 0)).paddingLeft], [34, '12px', roles['muted-foreground'], '13px', '8px']);
  }
  equal(grounds, { 'clay.light': [true, roles.card, '12px', roles['warning-600']], 'clay.dark': [true, roles.card, '12px', roles['warning-600']],
    'supabase.light': [true, roles.card, '8px', roles.foreground], 'supabase.dark': [true, roles.card, '8px', roles['warning-600']] });
});

test('A contrast theme has lines and frames', async () => {
  const { cell, style, card, sign } = await openTables(tableOf(3, 3, { rows: { 2: { mark: 'error', note: 'Error.', more: [{ at: 1, state: 'waiting' }] } } }), { theme: 'contrast' });
  equal([style(card).borderTopLeftRadius, style(cell(1, 1)).borderRightWidth, style(cell(1, 1)).borderBottomWidth], ['0px', '1px', '1px']);
  const frame = style(cell(2, 1), '::before');
  equal([frame.backgroundColor, frame.borderTopWidth, frame.top, frame.opacity], ['rgba(0, 0, 0, 0)', '2px', '2px', '1']);
  equal([sign(cell(2, 0)), style(cell(2, 0)).boxShadow, style(cell(2, 0).querySelector('svg')).color], ['error', 'none', roles.foreground]);
});

test('A new size of the window leaves no error', async () => {
  // Wide enough at 1100 and at 600 both, so that the columns of before bring a scrollbar only until they are fitted.
  const long = tableOf(500, 5), short = tableOf(4, 5), made = { ...short, tables: ['a', 'b'] };
  for (const messages of [[long], [short], [{ ...made, id: 'a' }, { ...made, id: 'b' }], [tableOf(6, 5, { name: () => 'A name of some length that fits a wide window only' })]]) {
    const { page, grids } = await openTables(messages, { width: 1100, height: 640 }), seen = [];
    page.addEventListener('error', (event) => { seen.push(event.message); event.preventDefault(); });
    const picture = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
    for (const [width, height] of [[600, 400], [1100, 640], [600, 180], [1100, 640], [420, 400], [1100, 640]]) {
      page.frameElement.style.width = `${width}px`;
      page.frameElement.style.height = `${height}px`;
      await picture();
      await picture();
      // The columns fill the card, and at 420, where they have no room, go on beside it.
      const over = grids().map((grid) => grid.offsetWidth - grid.parentElement.clientWidth);
      equal([width, height, seen, over.map((each) => (width === 420 ? each >= 0 : each === 0))], [width, height, [], over.map(() => true)]);
    }
  }
});

// After the next picture is painted: a listener of sizes has been told by then, also of the size it found first.
const painted = (page) => new Promise((resolve) => page.requestAnimationFrame(() => {
  const { port1, port2 } = new page.MessageChannel();
  port1.onmessage = () => { port1.close(); resolve(); };
  port2.postMessage(null);
}));

test('No picture shows the columns of the size before', async () => {
  const { page, grid, card } = await openTables(tableOf(500, 5), { width: 1100, height: 640 }), seen = [];
  await painted(page);
  // It is told right after the table is, before anything is painted.
  new page.ResizeObserver(() => seen.push(grid.offsetWidth - card.clientWidth)).observe(page.document.querySelector('.tables'));
  await until(() => seen.length === 1);
  for (const width of [600, 1000, 500]) {
    page.frameElement.style.width = `${width}px`;
    const before = seen.length;
    await until(() => seen.length > before);
  }
  equal(seen, [0, 0, 0, 0]);
});

test('Two notices leave a heading and a whole row', async () => {
  for (const [width, height] of [[1100, 640], [600, 400]]) {
    const frame = structuredClone(steps.ducts.find(each => each.t === 'frame'));
    frame.page.banners = ['Copy', 'Rows are old'].map((text, id) => ({ id: text, text, kind: id ? 'warning' : 'info', actions: [], close: null }));
    const made = tableOf(20, 14, { head: { above: [{ title: 'Results', lines: ['Summary'] }], lines: ['First line', 'Second line'] } });
    made.page = steps.ducts.find(each => each.t === 'table').page;
    const { page, card, place, head, row, scroll, newRow } = await openTables([frame, made], { width, height });
    await painted(page);
    await painted(page);
    const pane = card.closest('.tables');
    equal(page.document.querySelectorAll('.banner').length, 2);
    equal(place(row(1)).top, place(head()[0]).bottom);
    equal(pane.scrollHeight > pane.clientHeight, width === 600);
    if (width === 600) {
      equal(card.scrollWidth > card.clientWidth, true);
      equal(card.clientHeight, 68);
      pane.scrollTop = 0;
      await painted(page);
      const wheel = () => mouse('mouseWheel', place(card).left + 20, place(card).top + 10, { deltaX: 0, deltaY: 34 });
      await wheel();
      await until(() => card.scrollTop > 0);
      equal(pane.scrollTop, 0);
      scroll(card.scrollHeight);
      await painted(page);
      await wheel();
      await until(() => pane.scrollTop > 0);
    } else {
      const style = page.getComputedStyle(pane);
      equal(card.parentElement.clientHeight, pane.clientHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom));
    }
    scroll(card.scrollHeight);
    equal(place(newRow()).bottom, place(card).top + card.clientTop + card.clientHeight);
  }
});

test('Go and keys show the whole cell on a short page', async () => {
  const tables = ['a', 'b', 'c'];
  const results = tableOf(11, 12, { head: { add: undefined, newRow: undefined, readOnly: 'Calculated' }, rows: { 11: { total: true } } });
  const { page, grids, place } = await openTables(tables.map(id => ({ ...results, id, tables })), { width: 600, height: 180 });
  await painted(page);
  const pane = grids()[0].closest('.tables');
  page.say({ t: 'go', v: 1, page: 'made', table: 'c', row: 10, column: 'C1' });
  for (const id of [10, 11]) {
    if (id === 11) { pane.scrollTop = 0; await press('ArrowDown'); }
    const cell = grids()[2].querySelector('[data-cursor]');
    equal(place(cell).top >= place(grids()[2].querySelector('th')).bottom, true);
    equal([cell.parentElement.dataset.row, place(cell).top >= place(pane).top, place(cell).bottom <= place(pane).bottom], [String(id), true, true]);
  }
});

async function secondTable() {
  const tables = ['a', 'b'], made = tableOf(12);
  const { page, grids, place } = await openTables(tables.map(id => ({ ...made, id, tables })), { width: 1100, height: 640 });
  await painted(page);
  const pane = grids()[1].closest('.tables');
  page.say({ t: 'go', v: 1, page: 'made', table: 'b', row: 10, column: 'C1' });
  const current = () => grids()[1].querySelector('[data-cursor]');
  const below = () => place(current()).bottom - place(pane).bottom;
  equal([current().parentElement.dataset.row, below()], ['10', 0]);
  const lower = async () => {
    page.frameElement.style.height = '400px';
    await painted(page);
    await painted(page);
  };
  return { page, pane, below, lower };
}

test('A lower page follows the second table just enough', async () => {
  const { page, pane, below, lower } = await secondTable();
  await press('7');
  await press('8');
  await press('ArrowLeft');
  const input = page.document.activeElement;
  await lower();
  equal(below(), 0);
  equal([page.document.activeElement === input, input.value, input.selectionStart, input.selectionEnd], [true, '78', 1, 1]);
  await press('9');
  equal(input.value, '798');
  const top = pane.scrollTop;
  page.frameElement.style.height = '410px';
  await painted(page);
  equal([below() <= 0, pane.scrollTop], [true, top]);
});

test('A lower page leaves a row scrolled away alone', async () => {
  const { page, pane, below, lower } = await secondTable();
  pane.scrollTop -= 70;
  await painted(page);
  const top = pane.scrollTop;
  equal(below(), 70);
  await lower();
  equal([pane.scrollTop, below() > 0], [top, true]);
  pane.scrollTop += below();
  await painted(page);
  page.frameElement.style.height = '330px';
  await painted(page);
  equal(below() <= 0, true);
});

// The browser scrolls by itself when the cards above get lower or higher, and that is not the user.
test('A row keeps its place among several tables', async () => {
  for (const [counts, from, to] of [[[12, 12], 300, 640], [[60, 12, 12], 300, 640], [[60, 12, 12], 1000, 420]]) {
    const tables = counts.map((_, at) => 'abc'[at]);
    const { page, grids, place } = await openTables(counts.map((count, at) => ({ ...tableOf(count), id: tables[at], tables })), { width: 1100, height: from });
    await painted(page);
    page.say({ t: 'go', v: 1, page: 'made', table: tables.at(-1), row: 12, column: 'C1' });
    await painted(page);
    page.frameElement.style.height = `${to}px`;
    await painted(page);
    await painted(page);
    const cell = place(grids().at(-1).querySelector('[data-cursor]')), pane = place(grids()[0].closest('.tables'));
    equal([from, cell.top >= pane.top, cell.bottom <= pane.bottom], [from, true, true]);
  }
});

test('A row keeps its place while the edge is dragged', async () => {
  const tables = ['a', 'b'];
  const { page, grids, place } = await openTables([3, 12].map((count, at) => ({ ...tableOf(count), id: tables[at], tables })), { width: 1100, height: 610 });
  await painted(page);
  page.say({ t: 'go', v: 1, page: 'made', table: 'b', row: 12, column: 'C1' });
  const pane = grids()[0].closest('.tables');
  for (let height = 609; height > 580; height--) {
    page.frameElement.style.height = `${height}px`;
    await painted(page);
    equal([height, place(grids()[1].querySelector('[data-cursor]')).bottom <= place(pane).bottom], [height, true]);
  }
});

// Every card hears the page scroll. The one with the cursor says what the user sees of its row.
test('A new size heeds what the user scrolled last', async () => {
  const tables = ['a', 'b', 'c'];
  const { page, grids, place } = await openTables([12, 60, 12].map((count, at) => ({ ...tableOf(count), id: tables[at], tables })), { width: 1100, height: 300 });
  await painted(page);
  const pane = grids()[0].closest('.tables'), card = grids()[1].parentElement;
  const go = (table, row) => page.say({ t: 'go', v: 1, page: 'made', table, row, column: 'C1' });
  const scroll = async (box, by) => {
    box.scrollTop += by;
    await painted(page);
  };
  const to = async (height) => {
    page.frameElement.style.height = `${height}px`;
    await painted(page);
    await painted(page);
  };
  const inSight = (at) => {
    const cell = place(grids()[at].querySelector('[data-cursor]')), view = place(pane);
    return cell.top >= view.top && cell.bottom <= view.bottom;
  };
  go('b', 30);
  await scroll(pane, 5);
  await to(340);
  equal(inSight(1), true);
  // The card alone is scrolled away and back, and the page between.
  await scroll(card, -500);
  await scroll(pane, 3);
  await scroll(card, 500);
  await to(380);
  equal(inSight(1), true);
  // Scrolled away downwards.
  go('a', 1);
  equal(inSight(0), true);
  await scroll(pane, 300);
  await to(420);
  equal(inSight(0), false);
});

test('A press on an open drawing shows its row after it', async () => {
  const [widths, frame, first] = steps.ducts, tables = first.tables;
  const { page, grids, place } = await openTables([widths, frame, ...tables.map(id => ({ ...tableOf(60, 14), id, page: first.page, tables }))], { width: 1100, height: 640 });
  await painted(page);
  const pane = grids()[0].closest('.tables');
  for (const [at, row, column] of [[0, 40, 13], [1, 50, 12], [0, 2, 1]]) {
    page.say({ ...widths, pane: { ...widths.pane, width: 780, expanded: true, edge: null } });
    await painted(page);
    equal(pane.clientHeight, 0);
    page.say({ t: 'go', v: 1, page: first.page, table: tables[at], row, column: `C${column}`, stay: true });
    await painted(page);
    page.say(widths);
    await painted(page);
    await painted(page);
    const card = grids()[at].parentElement, cell = card.querySelector('[data-cursor]');
    equal([cell?.parentElement.dataset.row, cell?.dataset.at], [String(row), String(column)]);
    const { top, bottom, left, right } = place(cell), view = place(card), room = place(pane);
    equal([top >= place(card.querySelector('th')).bottom, bottom <= view.top + card.clientTop + card.clientHeight, top >= room.top, bottom <= room.bottom,
      left >= place(cell.parentElement.children[0]).right, right <= view.left + card.clientLeft + card.clientWidth], Array(6).fill(true));
  }
  // It was owed once. A row that the user leaves later stays away.
  const card = grids()[0].parentElement;
  card.scrollTop = 900;
  await painted(page);
  page.frameElement.style.height = '600px';
  await painted(page);
  await painted(page);
  equal(card.scrollTop, 900);
});

test('Banners and a side pane keep the edit in sight', async () => {
  const [widths, frame, first] = steps.ducts;
  const tables = first.tables.map(id => ({ ...tableOf(6, 8), id, page: first.page, tables: first.tables }));
  const closed = { ...widths, pane: { ...widths.pane, width: 0 } };
  const { page, grids, place } = await openTables([closed, frame, ...tables], { width: 1100, height: 640 });
  await painted(page);
  page.say({ t: 'go', v: 1, page: first.page, table: tables[1].id, row: 6, column: 'C7' });
  await press('7');
  await press('8');
  await press('ArrowLeft');
  const input = page.document.activeElement, card = grids()[1].parentElement, pane = card.closest('.tables');
  const banner = { id: 'copy', text: 'Copy', kind: 'info', actions: [], close: null };
  const height = pane.clientHeight, width = card.clientWidth;
  for (const message of [{ ...frame, page: { ...frame.page, banners: [banner] } }, widths, frame]) {
    page.say(message);
    await painted(page);
    await painted(page);
    if (message.t === 'widths') equal(card.clientWidth < width, true);
    else equal(pane.clientHeight < height, message !== frame);
    equal([page.document.activeElement === input, input.value, input.selectionStart, input.selectionEnd], [true, '78', 1, 1]);
    equal([place(input).top >= place(pane).top, place(input).bottom <= place(pane).bottom,
      place(input).right <= place(card).left + card.clientLeft + card.clientWidth], [true, true, true]);
  }
  await press('9');
  equal(input.value, '798');
});

test('A go while hidden keeps the last visible height', async () => {
  const { page, card, row, place, head } = await openTables(tableOf(500), { width: 1100, height: 640 });
  const go = { t: 'go', v: 1, page: 'made', table: 'made', row: 300, column: 'C1' };
  page.say(go);
  page.document.body.style.display = 'none';
  await painted(page);
  page.say(go);
  page.frameElement.style.height = '320px';
  await painted(page);
  page.document.body.style.display = '';
  await painted(page);
  await painted(page);
  equal(!!row(300), true);
  equal([place(row(300)).top >= place(head()[0]).bottom, place(row(300)).bottom <= place(card).top + card.clientTop + card.clientHeight], [true, true]);
});

test('A wide text cell shows its beginning', async () => {
  const columns = [{}, { title: 'Long title '.repeat(20), side: 'left' }];
  const { grid, place, cell } = await openTables(tableOf(3, 4, { head: { columns }, text: () => 'Words' }), { width: 600, height: 400 });
  grid.focus();
  await press('ArrowRight');
  equal(place(cell(1, 1)).left, place(cell(1, 0)).right);
});

test('A wide number column shows the value while typing', async () => {
  const columns = [{}, { title: 'Long title '.repeat(20) }];
  const { page, grid, place, cell, card } = await openTables(tableOf(3, 4, { head: { columns } }), { width: 600, height: 400 });
  grid.focus();
  await press('ArrowRight');
  const edge = place(card).left + card.clientLeft + card.clientWidth;
  equal([place(cell(1, 1)).width > card.clientWidth, place(cell(1, 1)).right - edge, cell(1, 1).dataset.cut], [true, 0, undefined]);
  await press('7');
  await press('8');
  const input = page.document.activeElement;
  equal([input.value, place(input).right <= edge, place(input).right > place(cell(1, 0)).right, grid.parentElement.querySelector('.table-editor').dataset.cut], ['78', true, true, undefined]);
});

test('New row words fit across both keys', async () => {
  const head = { keys: [0, 1], newRow: 'New item here' };
  const { newRow, place, cell } = await openTables(tableOf(3, 12, { head }), { width: 600 });
  const end = place(newRow().querySelector('b')).right;
  equal([end > place(cell(1, 0)).right, end < place(cell(1, 1)).right, newRow().hasAttribute('data-long')], [true, true, false]);
});

test('A drag leaves a cell half under the second key', async () => {
  const { page, cell, place, scroll } = await openTables(tableOf(3, 12, { head: { keys: [0, 1] } }), { width: 600 });
  scroll(0, place(cell(1, 2)).width / 2);
  const edge = place(cell(1, 1)).right, y = place(cell(1, 2)).top + 12;
  await mouse('mousePressed', edge + 8, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', edge - 8, y, { button: 'left', buttons: 1 });
  await painted(page);
  await mouse('mouseReleased', edge - 8, y, { button: 'left', clickCount: 1 });
  equal(cell(1, 1).hasAttribute('data-cursor'), true);
});

test('A smaller card keeps row one below the heading', async () => {
  const { page, card, cell, head, place } = await openTables(tableOf(30, 6, { name: () => 'A long name for the first column' }), { width: 1100, height: 640 });
  await painted(page);
  // Cutting the name puts its words below the table before the surrounding layout gives it room again.
  card.parentElement.style.width = '260px';
  for (const low of ['125px', '110px']) {
    card.parentElement.style.height = low;
    await painted(page);
    await painted(page);
    equal(card.clientHeight, 68);
    card.parentElement.style.height = '230px';
    await painted(page);
    await painted(page);
    equal([card.clientHeight > 68, place(cell(1, 0)).top - place(head()[0]).bottom], [true, 0]);
  }
});

test('A smaller card scrolls only to the cell edges', async () => {
  const { page, card, grid, cell, covered, place, scroll } = await openTables(tableOf(500, 14), { width: 1100, height: 640 });
  await painted(page);
  const current = cell(10, 6);
  await click(current);
  await painted(page);
  card.style.height = '220px';
  card.style.width = '400px';
  await painted(page);
  await painted(page);
  const edge = () => [place(current).bottom - place(card).top - card.clientTop - card.clientHeight,
    place(current).right - place(card).left - card.clientLeft - card.clientWidth];
  equal(edge(), [0, 0]);
  equal([page.document.activeElement === grid, current.hasAttribute('data-cursor'), ...covered()], Array(6).fill(true));
  scroll(3400, 480);
  card.style.height = '180px';
  card.style.width = '350px';
  await painted(page);
  await painted(page);
  equal([card.scrollTop, card.scrollLeft, ...covered()], [3400, 480, true, true, true, true]);
});

test('A smaller card before its first size keeps its row', async () => {
  const { page, card, cell, head, place } = await openTables({ ...tableOf(500, 14), cursor: { row: 40, column: 'C9' } }, { width: 1100, height: 640 });
  page.frameElement.style.height = '320px';
  page.frameElement.style.width = '700px';
  await painted(page);
  await painted(page);
  const { top, bottom, right } = place(cell(40, 9));
  equal([top >= place(head()[0]).bottom, bottom - place(card).top - card.clientTop - card.clientHeight,
    right <= place(card).left + card.clientLeft + card.clientWidth], [true, 0, true]);
});

test('A hidden card is back with its row in sight', async () => {
  const { page, card, cell, head, place, scroll } = await openTables(tableOf(500, 5), { width: 1100, height: 640 });
  scroll(6800);
  const current = cell(212, 2);
  await click(current);
  await painted(page);
  for (const [display, height] of [['none', 640], ['none', 320], ['', 320]]) {
    page.document.body.style.display = display;
    page.frameElement.style.height = `${height}px`;
    await painted(page);
    await painted(page);
  }
  equal([place(current).top >= place(head()[0]).bottom, place(current).bottom - place(card).top - card.clientTop - card.clientHeight], [true, 0]);
});

test('A smaller card keeps the editor and its caret', async () => {
  const { page, card, cell, place, scroll } = await openTables(tableOf(500, 14), { width: 1100, height: 640 });
  await click(cell(10, 6));
  await press('7');
  await press('8');
  await press('ArrowLeft');
  const input = page.document.activeElement;
  equal([input.value, input.selectionStart], ['78', 1]);
  page.frameElement.style.height = '320px';
  page.frameElement.style.width = '500px';
  await painted(page);
  await painted(page);
  equal([page.document.activeElement === input, input.value, input.selectionStart, input.selectionEnd], [true, '78', 1, 1]);
  equal([place(input).bottom <= place(card).top + card.clientTop + card.clientHeight,
    place(input).right <= place(card).left + card.clientLeft + card.clientWidth], [true, true]);
  // The user can look at other rows in the middle of a value, and the size of the window does not take them back.
  scroll(3400);
  page.frameElement.style.height = '300px';
  await painted(page);
  await painted(page);
  equal([card.scrollTop, page.document.activeElement === input, input.value], [3400, true, '78']);
});

test('A higher window shows more rows', async () => {
  const { page, covered } = await openTables(tableOf(500, 5), { width: 1100, height: 300 });
  await painted(page);
  page.frameElement.style.height = '1100px';
  await painted(page);
  await painted(page);
  equal(covered(), [true, true, true, true]);
});

test('A table that is gone says nothing more', async () => {
  const { page } = await openTables(tableOf(3));
  page.say({ t: 'words', v: 1, text: 'Open a project.' });
  await painted(page);
  await painted(page);
  equal(page.sent.filter(({ t }) => t === 'select'), []);
});

// How wide the table's bars are: the one down the side and the one across the bottom. Its two borders are no part of them.
const bars = (card) => [card.offsetWidth - card.clientWidth - 2, card.offsetHeight - card.clientHeight - 2];

test('Cells give up a little room before a bar comes', async () => {
  const choice = { list: ['A', 'B'] };
  try {
    for (const deviceScaleFactor of [1, 1.25]) {
      await browser('Emulation.setDeviceMetricsOverride', { width: 1400, height: 800, deviceScaleFactor, mobile: false });
      const { page, card, all, cell, newRow, row, style } = await openTables(tableOf(14, 9, { head: { deletes: true, numbered: true, keys: [0], columns: [{ mark: 'warning', note: 'Twice.' }, choice, {}, {}, {}, {}, {}, choice] } }), { width: 500, height: 400 });
      const to = async (room) => { page.frameElement.style.width = `${room + 28 + card.offsetWidth - card.clientWidth}px`; await painted(page); await painted(page); await painted(page); };
      await painted(page);
      await painted(page);
      // Where they scroll, the cells have given up their room already.
      const needs = card.scrollWidth + 36, sides = () => [cell(1, 2), cell(1, 1), all('th')[1], newRow().querySelector('.table-first')].map((each) => [style(each).paddingLeft, style(each).paddingRight]);
      const full = [['8px', '8px'], ['8px', '31px'], ['8px', '28px'], ['8px', '8px']], less = [['6px', '6px'], ['6px', '29px'], ['6px', '26px'], ['6px', '6px']];
      for (const [room, bar, wanted] of [[needs, false, full], [needs - 1, false, less], [needs - 36, false, less], [needs - 37, true, less], [needs, false, full]]) {
        await to(room);
        equal([room, card.clientWidth, bars(card)[1] > 0, sides()], [room, room, bar, wanted]);
        // No word is cut by it.
        if (!bar) equal(all('span', row(1)).filter((each) => each.scrollWidth > each.clientWidth).length, 0);
      }
    }
  } finally {
    await browser('Emulation.clearDeviceMetricsOverride');
  }
});

test('Text stays in line where cells give up room', async () => {
  const { page, card, all, cell, head, place } = await openTables(tableOf(14, 9, { head: { deletes: true, keys: [0], columns: [{ mark: 'warning', note: 'Twice.' }] } }), { width: 500, height: 400 });
  const to = async (room) => { page.frameElement.style.width = `${room + 28 + card.offsetWidth - card.clientWidth}px`; await painted(page); await painted(page); await painted(page); };
  await painted(page);
  await painted(page);
  const needs = card.scrollWidth + 36, steps = [];
  let before;
  for (let room = needs + 4; room >= needs - 36; room--) {
    await to(room);
    const now = head().map((each) => place(each).left);
    if (before) steps.push(Math.max(...now.map((left, at) => Math.abs(left - before[at]))));
    before = now;
  }
  // The window's edge moves pixel by pixel, and no column further, also where the cells begin to give up room.
  equal([steps.length, Math.max(...steps) <= 1], [40, true]);
  for (const [tight, room] of [[true, needs - 1], [false, needs + 4]]) {
    await to(room);
    equal(card.hasAttribute('data-tight'), tight);
    for (const [at, side] of [[0, 'left'], [2, 'right']]) {
      const words = place(cell(2, at).querySelector('span'))[side], title = place(head()[at].querySelector('span'))[side];
      await click(cell(2, at));
      await press('F2');
      const input = page.document.querySelector('.table-editor > input');
      await until(() => page.document.activeElement === input);
      equal([tight, at, title - words, Math.abs(place(input)[side] - words) < 0.5], [tight, at, 0, true]);
      await press('Escape');
    }
  }
});

test('A longer name takes room at unchanged widths', async () => {
  const m = (count) => 'm'.repeat(count);
  const { page, card, cell, head, place, style } = await openTables(tableOf(1, 2, { name: () => m(5), text: () => m(25) }), { width: 300 });
  await painted(page);
  await painted(page);
  // The two columns have given up 4 each.
  page.frameElement.style.width = `${card.scrollWidth + 8 + 28 + 2}px`;
  for (let i = 0; i < 3; i++) await painted(page);
  const widths = () => head().map((each) => place(each).width), before = widths();
  equal([card.hasAttribute('data-tight'), bars(card)], [false, [0, 0]]);
  // About 3 px more. The room is shared out again, and each column gets what it had: only the cells' sides can give the 3 px.
  page.say(changed({ cells: [{ row: 1, at: 0, text: m(5) + '.' }] }));
  equal([widths(), style(cell(1, 0)).paddingLeft], [before, '6px']);
  const words = cell(1, 0).querySelector('span');
  equal(words.scrollWidth <= words.clientWidth, true);
});

test('A table has the thin bars of the lists', async () => {
  const { page, card, style } = await openTables(tableOf(60, 12), { width: 500, height: 400 });
  equal([style(card).scrollbarWidth, style(page.document.querySelector('.tables')).scrollbarWidth, bars(card).map((each) => each > 0 && each < 15)], ['thin', 'thin', [true, true]]);
});

test('The columns fit when a scrollbar comes with rows', async () => {
  const { page, grid, card } = await openTables(tableOf(3, 4), { height: 300 }), wide = grid.offsetWidth, seen = [];
  page.addEventListener('error', (event) => { seen.push(event.message); event.preventDefault(); });
  await painted(page);
  await painted(page);
  const order = Array.from({ length: 40 }, (_, index) => index + 1);
  page.say(changed({ order, cells: order.slice(3).flatMap((row) => [0, 1, 2, 3].map((at) => ({ row, at, text: '1' }))) }));
  // The scrollbar is told of with one picture, and followed with the next.
  await painted(page);
  await painted(page);
  equal([grid.offsetWidth < wide, card.scrollWidth === card.clientWidth, seen], [true, true, []]);
});

// The Piles table as RebarX has it, beside the sidebar and the pane where the window has them.
// As wide in square brackets, a unit is no unit to the table: so the columns do not stand closer (issue 2543).
async function openPiles(count, width, height, theme, closer = width === 1100) {
  const titles = ['Pile', 'Type', 'Easting (m)', 'Northing (m)', 'Cut-off (m)', 'Toe (m)', 'Working platform (m)', 'On key plan', 'Cap'].map(title => closer ? title : title.replace('(m)', '[m]')), words = [0, 1, 7];
  const values = ['', 'P1', '512340.200', '2731118.450', '-12.75', '-120.50', '0.50', 'Yes', 'C-10'];
  const lists = { 1: ['P1', 'P2'], 7: ['Yes', 'No'], 8: ['C-10'] };
  const piles = await openTables(tableOf(count, 9, { name: (row) => `A-${row}`, text: (row, at) => (row === 3 && at === 4 ? '' : values[at]),
    rows: { 2: { more: [{ at: 4, mark: 'warning', note: 'Too high.' }] } },
    head: { numbered: true, deletes: true, keys: [0], newRow: 'New pile with a long name', columns: titles.map((title, at) => ({ title, side: words.includes(at) ? 'left' : 'right', ...(lists[at] && { list: lists[at] }) })) } }), { width, height, theme, dark: theme.endsWith('.dark') });
  if (width === 1100) piles.page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null }, pane: { width: 332, expanded: false, left: false, edge: null } });
  await painted(piles.page);
  await painted(piles.page);
  const { card, grid, cell, rows, place, page, style } = piles, bin = () => place(rows()[0].querySelector('.table-action'));
  // The values that are not whole between the first column and the trash, as the browser drew them, against what the table does with them.
  const wrong = () => {
    const left = place(cell(1, 0)).right, right = bin().left, found = [];
    for (const each of rows().flatMap((row) => [...row.querySelectorAll('td[data-at]')].slice(1))) {
      const range = page.document.createRange(), text = each.textContent, sign = each.querySelector('svg[data-sign]'), icon = sign && style(sign).visibility !== 'hidden' ? sign : null;
      // A sign is there whole or not at all, also beside a cell with no number.
      if (icon && place(icon).right > left + 0.8 && place(icon).left < right - 0.8 && (place(icon).left < left - 0.8 || place(icon).right > right + 0.8)) found.push(`the sign of ${text} is cut`);
      if (!text) { if (each.dataset.cut) found.push('a mark on nothing'); continue; }
      range.selectNodeContents(each.firstElementChild);
      const box = range.getBoundingClientRect(), short = Math.max(left - box.left, box.right - right), seen = place(each).right > left + 1 && place(each).left < right - 1;
      const mark = style(each, '::after'), marked = each.dataset.cut !== undefined && style(each.firstElementChild).clipPath === 'inset(50%)' && mark.content.startsWith('"\u2026"');
      if (seen && /\d/.test(text) && short > 0.8 && !marked) found.push(`${text} is cut by ${short}`);
      if (short < -0.8 && each.dataset.cut) found.push(`${text} is whole and has a mark`);
      if (!marked) continue;
      // The mark lies in what is in sight of its cell, clear of a sign, and shows wherever there is room for it.
      const cellAt = place(each), from = cellAt.left + parseFloat(mark.left), to = from + parseFloat(mark.width), shows = !mark.clipPath.startsWith('inset(0') || parseFloat(mark.width) >= 8.8;
      const room = Math.min(right, cellAt.right) - Math.max(left, cellAt.left);
      if (shows && (from < left - 0.8 || to > right + 0.8 || (icon && place(icon).left < right && place(icon).right > left && to > place(icon).left && from < place(icon).right))) found.push(`the mark of ${text} lies at ${from} to ${to}`);
      if (mark.overflow !== 'clip' || mark.opacity !== '1' || (room >= 10) !== shows && Math.abs(room - 9.5) > 0.8) found.push(`the mark of ${text} is not seen in ${room}`);
      if (shows && to - from < 8.7) found.push(`the mark of ${text} is cut in ${room}`);
    }
    return found;
  };
  return { ...piles, bin, wrong, most: () => card.scrollWidth - card.clientWidth };
}

const covers = [[1100, 640], [600, 400]].flatMap((size) => [4, 500].flatMap((count) => ['clay.light', 'supabase.dark', 'contrast'].map((theme) => [...size, count, theme])));

test('No number is cut to another one', async () => {
  for (const [width, height, count, theme] of covers) {
    const { card, wrong, scroll, most, cell } = await openPiles(count, width, height, theme), at = [width, count, theme];
    equal([at, most() > 0], [at, true]);
    let marks = 0;
    for (let left = 0; left <= most(); left += 9) {
      scroll(0, left);
      equal([at, card.scrollLeft, wrong()], [at, card.scrollLeft, []]);
      marks += [1, 2, 3, 4, 5, 6].filter((each) => cell(1, each).dataset.cut).length;
    }
    equal([at, marks > 0], [at, true]);
    // Pixel by pixel where values begin and end to be cut, and in jumps back.
    for (let left = 60; left < 160; left++) {
      scroll(0, left);
      equal([at, left, wrong()], [at, left, []]);
    }
    for (const left of [most(), 170, 120, 40, 0]) {
      scroll(0, left);
      equal([at, 'back', left, wrong()], [at, 'back', left, []]);
    }
  }
});

test('The trash has a line while a column is under it', async () => {
  for (const [width, height, count, theme] of covers) {
    const { cell, rows, scroll, most, bin, place, style, head } = await openPiles(count, width, height, theme), at = [width, count, theme];
    const line = (row) => style(row.querySelector('.table-action'), '::after').backgroundColor, first = () => style(cell(1, 0), '::after').backgroundColor;
    equal([at, line(rows()[0]), line(head()[0].parentElement), first()], [at, roles.border, roles.border, 'rgba(0, 0, 0, 0)']);
    equal(style(rows()[2].querySelector('.table-action')).backgroundColor, roles.card);
    // Lines of two headers that lie over each other do not add up.
    equal([at, style(head()[0]).boxShadow.includes(roles.card)], [at, true]);
    scroll(0, most());
    equal([at, line(rows()[0]), first()], [at, 'rgba(0, 0, 0, 0)', roles.border]);
    // The last column stands whole beside it.
    const last = place(cell(1, 8));
    equal([at, Math.abs(last.right - bin().left) < 1, last.left >= place(cell(1, 0)).right - 1, cell(1, 8).dataset.cut], [at, true, true, undefined]);
  }
});

test('The cursor on a cut number shows it whole', async () => {
  const { page, cell, grid, wrong, scroll } = await openPiles(4, 600, 400, 'clay.light');
  grid.focus();
  for (let at = 1; at < 9; at++) {
    await press('ArrowRight');
    equal([at, cell(1, at).hasAttribute('data-cursor'), cell(1, at).dataset.cut, wrong()], [at, true, undefined, []]);
  }
  // A new value is measured where the table stands.
  scroll(0, 0);
  const under = [2, 3, 4, 5, 6].find((at) => cell(1, at).dataset.cut);
  page.say(changed({ cells: [{ row: 1, at: under, text: '-7' }, { row: 3, at: under, text: '' }] }));
  equal([wrong(), cell(3, under).dataset.cut], [[], undefined]);
});

test('An open box shows no part of its number', async () => {
  const { page, cell, card, grid, wrong, scroll, style, place, bin } = await openPiles(4, 600, 400, 'clay.light');
  // Narrow enough that the column can be scrolled under the first one.
  page.frameElement.style.width = '450px';
  await painted(page);
  await painted(page);
  grid.focus();
  for (let at = 0; at < 4; at++) await press('ArrowRight');
  await press('F2');
  const box = card.querySelector('.table-editor'), input = box.querySelector('input'), hidden = () => style(input).color === 'rgba(0, 0, 0, 0)';
  equal([input.value, hidden(), style(box, '::after').content], ['-12.75', false, 'none']);
  // Under the first column, then under the trash.
  for (const left of [place(cell(1, 4)).right - place(cell(1, 0)).right - 34, 0]) {
    scroll(0, left);
    if (!left) page.frameElement.style.width = `${450 - (bin().left - place(cell(1, 4)).right) - 30}px`;
    await painted(page);
    await painted(page);
    scroll(0, left);
    const mark = style(box, '::after'), from = place(box).left + parseFloat(mark.left);
    equal([left > 0, hidden(), mark.content.startsWith('"\u2026"'), from >= place(cell(1, 0)).right, from + parseFloat(mark.width) <= bin().left + 0.8, parseFloat(mark.width) >= 10, input.value], [left > 0, true, true, true, true, true, '-12.75']);
    // At the trash it ends as far from the edge as a value from its cell's.
    if (!left) equal(Math.round(bin().left - from - parseFloat(mark.width)), 6);
  }
  // The next key brings the box into view, and its text with it.
  input.select();
  await press('9');
  equal([hidden(), input.value, page.document.activeElement === input], [false, '9', true]);
  // Taken by a press elsewhere, its new value is measured at once: a short one can be whole where the old one was cut.
  const edge = place(cell(1, 4)).right - place(cell(1, 0)).right;
  scroll(0, card.scrollLeft + edge - 30);
  page.document.dispatchEvent(new page.MouseEvent('mousedown', { bubbles: true }));
  equal([cell(1, 4).textContent, cell(1, 4).dataset.cut, wrong()], ['9', undefined, []]);
});

test('An open box shows a number that is whole', async () => {
  // Only the first pixels of its column are away, then the number's first ones too. The mark keeps off the list's arrow.
  const list = await openTables(tableOf(3, 14, { text: () => 'P1', head: { columns: [{}, { title: 'A long title of its own', side: 'left', list: ['P1'] }] } }), { width: 600 });
  list.grid.focus();
  await press('ArrowRight');
  await press('F2');
  const label = list.page.document.querySelector('.table-editor'), clear = () => list.style(label.querySelector('input')).color !== 'rgba(0, 0, 0, 0)';
  list.scroll(0, 4);
  equal([clear(), label.dataset.cut], [true, undefined]);
  list.scroll(0, list.place(list.cell(1, 1)).width - 60);
  const mark = list.style(label, '::after'), from = list.place(label).left + parseFloat(mark.left), to = from + parseFloat(mark.width);
  equal([clear(), to - from >= 10, from >= list.place(list.cell(1, 0)).right, to <= list.place(label.querySelector('.dropdown-chevron')).left + 2], [false, true, true, true]);
  await press('Escape');
  const { page, cell, card, grid, scroll, style, place } = await openPiles(4, 600, 400, 'clay.light');
  const box = () => card.querySelector('.table-editor'), hidden = () => style(box().querySelector('input')).color === 'rgba(0, 0, 0, 0)';
  grid.focus();
  await press('ArrowRight');
  await press('F2');
  await press('Escape');
  // Text that comes with no key, as from the mouse's menu, is measured as it comes.
  for (let at = 1; at < 3; at++) await press('ArrowRight');
  await press('F2');
  const input = box().querySelector('input');
  input.select();
  page.document.execCommand('insertText', false, '7');
  scroll(0, place(cell(1, 3)).right - place(cell(1, 0)).right - 40);
  equal([input.value, hidden()], ['7', false]);
  input.select();
  page.document.execCommand('insertText', false, '-2731118.450');
  equal([input.value, hidden()], ['-2731118.450', true]);
  await press('Escape');
  // A title wider than the view changes nothing for the number under it. Words are read as they are.
  const wide = 'A title that is so long that no view of this table can ever hold the whole of it, wherever it is scrolled to by its reader';
  for (const [text, cut] of [['-12.75', 'left'], ['none', undefined]]) {
    page.say(tableOf(3, 14, { text: () => text, head: { columns: [{}, { title: wide }] } }));
    page.document.querySelector('.table-grid').focus();
    await press('Ctrl+Home');
    await press('ArrowRight');
    await press('F2');
    const at = page.document.querySelector('.table-card'), under = page.document.querySelector('[data-cursor]');
    at.scrollLeft = under.offsetWidth - (text === 'none' ? 20 : 30);
    at.dispatchEvent(new page.Event('scroll'));
    const label = at.querySelector('.table-editor');
    equal([text, label.hidden, label.dataset.cut], [text, false, cut]);
    await press('Escape');
  }
});

test('The current bar starts at the table edge', async () => {
  for (const theme of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark', 'contrast']) for (const numbered of [true, false]) {
    const { grid, card, cell, row, page, style, place, scroll } = await openTables(tableOf(4, 12, { head: { numbered }, rows: { 2: { mark: 'warning', note: 'Warning.' }, 3: { mark: 'error', note: 'Error.' } } }), { width: 600, theme, dark: theme.endsWith('.dark') });
    grid.focus();
    await press('ArrowDown', { times: 3 });
    const at = [theme, numbered], shadow = (id) => style(cell(id, 0)).boxShadow, plain = theme === 'contrast';
    const bars = () => [...row(4).cells].filter(td => style(td).boxShadow.includes(roles['brand-link'])).map(td => place(td).left - place(card).left - card.clientLeft);
    equal([at, bars()], [at, plain ? [] : [0]]);
    equal(style(row(4).firstElementChild).backgroundImage, style(cell(4, 0)).backgroundImage);
    scroll(0, 200);
    equal([at, card.scrollLeft > 0, bars()], [at, true, plain ? [] : [0]]);
    // Faults still belong to the first data cell, inside any column for selecting rows.
    equal([at, shadow(1), shadow(2).startsWith(roles['warning-600']), shadow(3).startsWith(roles['destructive-600'])], [at, 'none', !plain, !plain]);
    if (numbered) equal([at, [2, 3].map((id) => style(row(id).firstElementChild).boxShadow)], [at, ['none', 'none']]);
    // What waits there leaves the edge as it is.
    page.say(changed({ cells: [{ row: 2, at: 0, text: 'N', state: 'waiting' }] }));
    equal([at, style(cell(2, 0), '::before').left], [at, plain ? '2px' : '4px']);
    if (plain) continue;
    // The cursor's ring and a range's lie over 2 pixels, and the edge goes on inside them.
    const wide = (id) => / (\d)px 0px 0px 0px inset/.exec(shadow(id).slice(roles['warning-600'].length))[1];
    equal([at, wide(2), wide(3)], [at, '2', '2']);
    await press('ArrowUp');
    equal([at, wide(2), wide(3)], [at, '2', '4']);
    await press('ArrowUp');
    equal([at, wide(2), wide(3), style(cell(2, 0), '::before').left], [at, '4', '2', '6px']);
    await press('Shift+ArrowDown');
    equal([at, [2, 3].every((id) => shadow(id).includes(roles[id === 2 ? 'warning-600' : 'destructive-600'] + ' 4px 0px'))], [at, true]);
  }
});

test('Add has a plus, plain words and room under it', async () => {
  for (const [width, height] of [[1100, 640], [600, 400]]) for (const theme of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) for (const caption of ['Ducts', undefined]) {
    const { page, card, style, place, cell } = await openTables({ ...ducts, head: { ...ducts.head, caption, deletes: true } }, { width, height, theme, dark: theme.endsWith('.dark') });
    const add = page.document.querySelector('[data-kind="add"]'), icon = add.querySelector('svg'), at = [width, theme, caption];
    equal([at, add.textContent, style(add).fontWeight, icon.querySelectorAll('path').length, place(icon).width, Math.round(place(card).top - place(add).bottom)], [at, 'Add duct', '400', 2, 16, 9]);
    equal([at, icon === add.firstElementChild, style(add.parentElement).fontWeight], [at, true, '600']);
    // A second message leaves one plus and the button of before.
    page.say({ ...ducts, head: { ...ducts.head, caption, add: 'Add another' } });
    equal([at, add.isConnected, add.textContent, add.querySelectorAll('svg').length], [at, true, 'Add another', 1]);
  }
});

test('The bin has the quiet colour', async () => {
  for (const theme of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark']) {
    const { row, style, page } = await openTables({ ...ducts, head: { ...ducts.head, deletes: true, keys: [0] } }, { theme, dark: theme.endsWith('.dark') });
    equal([theme, style(row(1).querySelector('.table-action .button')).color], [theme, roles['muted-foreground']]);
  }
});

test('Long words of an empty table wrap in view', async () => {
  const empty = "No piles yet. Add one, or leave the table empty: the schedule then uses each type's typed count.";
  for (const [width, columns] of [[600, 14], [320, 14], [320, 3], [1100, 3]]) {
    const { page, card, scroll, newRow, place } = await openTables(tableOf(0, columns, { head: { empty, deletes: true } }), { width, height: 400 });
    const words = newRow().nextElementSibling.querySelector('div'), at = [width, columns];
    for (const left of [0, 200]) {
      scroll(0, left);
      const range = page.document.createRange();
      range.selectNodeContents(words);
      const box = range.getBoundingClientRect(), view = place(card);
      equal([at, left, box.left >= view.left, box.right <= view.left + 1 + card.clientWidth, box.bottom <= view.top + 1 + card.clientHeight], [at, left, true, true, true]);
    }
    equal([at, words.offsetHeight > 34], [at, width === 320]);
    // The same table in a narrower window, scrolled as it is.
    page.frameElement.style.width = '300px';
    await painted(page);
    await painted(page);
    const now = page.document.createRange();
    now.selectNodeContents(words);
    const box = now.getBoundingClientRect(), view = place(card);
    equal([at, 'narrower', box.left >= view.left, box.right <= view.left + 1 + card.clientWidth], [at, 'narrower', true, true]);
  }
});

test('Cut-off is whole at 1100 beside the plan', async () => {
  for (const count of [4, 500]) for (const theme of ['clay.light', 'supabase.dark', 'contrast']) {
    const { cell, bin, place, wrong } = await openPiles(count, 1100, 640, theme), at = [count, theme];
    equal([at, cell(1, 4).dataset.cut, cell(2, 4).dataset.cut, place(cell(1, 4)).right <= bin().left + 0.5, wrong()], [at, undefined, undefined, true, []]);
  }
});

test('Toe and its heading are whole beside the plan', async () => {
  for (const count of [4, 500]) for (const theme of ['clay.light', 'supabase.dark', 'contrast']) {
    const { page, card, cell, head, bin, place, wrong } = await openPiles(count, 1100, 640, theme), at = [count, theme];
    equal([at, cell(1, 5).dataset.cut, cell(2, 5).dataset.cut, place(cell(1, 5)).right <= bin().left + 0.5, card.dataset.tight, wrong()], [at, undefined, undefined, true, 'more', []]);
    equal([at, bin().width >= 24], [at, true]);
    for (const each of head().filter(each => each.textContent).slice(0, 6)) {
      const range = page.document.createRange();
      range.selectNodeContents(each.firstElementChild);
      const words = range.getBoundingClientRect(), box = place(each);
      equal([at, each.textContent, words.left >= box.left, words.right <= box.right + 0.5, words.top >= box.top, words.bottom <= box.bottom], [at, each.textContent, true, true, true, true]);
    }
  }
});

test('A closer number that is cut has its mark', async () => {
  const { page, card, cell, bin, place, wrong } = await openPiles(4, 1100, 640, 'clay.light'), seen = [];
  // Narrower by a pixel at a time, for as long as the columns stand closer: Toe, then Cut-off, goes under the bin.
  for (let width = 1100; width >= 1010; width--) {
    page.frameElement.style.width = `${width}px`;
    await painted(page);
    await painted(page);
    if (card.dataset.tight !== 'more') continue;
    const cut = [4, 5].filter(at => cell(2, at).dataset.cut && place(cell(2, at)).left < bin().left);
    if (cut.length) seen.push(width);
    equal([width, wrong()], [width, []]);
  }
  equal(seen.length > 3, true);
});

test('Pile count is whole beside the drawing', async () => {
  const titles = ['Type', 'Diameter (mm)', 'Cover (mm)', 'Cage length (mm)', 'Pile count', 'Mass per pile (kg)', 'Mass (kg)', 'Checks', 'Bottom cover (mm)'];
  const values = ['', '1,200', '75', '18,000', '24', '1,724.7', '41,392.8', '3 warnings', '75'];
  const { page, card, cell, head, rows, place } = await openTables(tableOf(3, 9, { name: (row) => `P${row}`, text: (row, at) => values[at], rows: { 1: { more: [{ at: 3, mark: 'warning', note: 'Too long.' }] } },
    head: { deletes: true, keys: [0], columns: titles.map((title, at) => ({ title, side: at === 0 || at === 7 ? 'left' : 'right' })) } }), { width: 1100, height: 640 });
  page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null }, pane: { width: 332, expanded: false, left: false, edge: null } });
  await painted(page);
  await painted(page);
  const bin = place(rows()[0].querySelector('.table-action')).left;
  equal([card.dataset.tight, [1, 2, 3, 4].map(at => [cell(1, at).textContent, cell(1, at).dataset.cut, place(cell(1, at)).right <= bin + 0.5])],
    ['more', ['1,200', '75', '18,000', '24'].map(text => [text, undefined, true])]);
  for (const each of head().filter(each => each.textContent)) equal([each.textContent, each.firstElementChild.scrollHeight <= 34], [each.textContent, true]);
});

test('Columns stand closer only for one more', async () => {
  // At 600 by 400 with no pane the same table has room for as many either way, or for more: the card says which it took.
  for (const width of [1600, 600]) {
    const { card, cell, bin, place } = await openPiles(4, width, 400, 'clay.light', true);
    const seen = [0, 1, 2, 3, 4, 5, 6, 7, 8].filter(at => place(cell(1, at)).right <= bin().left + 0.5).length;
    equal([width, card.dataset.tight === 'more', seen >= (width === 1600 ? 9 : 6)], [width, width === 600 && card.dataset.tight === 'more', true]);
  }
});

test('The mark keeps off a sign in a narrow strip', async () => {
  const { page, cell, bin, place, wrong } = await openPiles(4, 600, 400, 'clay.light'), start = 600 - (bin().left - place(cell(2, 4)).left);
  for (let seen = 46; seen >= 4; seen -= 3) {
    page.frameElement.style.width = `${start + seen}px`;
    await painted(page);
    await painted(page);
    equal([seen, Math.round(bin().left - place(cell(2, 4)).left), cell(2, 4).dataset.cut, wrong()], [seen, seen, 'right', []]);
  }
});

test('A number wider than the view has the mark too', async () => {
  const long = '-1234567890.125'.repeat(4), { page, cell, scroll, card, place, grid } = await openTables(tableOf(3, 4, { text: (row) => (row === 1 ? long : `${'words that go on '.repeat(6)}12`) }), { width: 420 });
  for (const left of [0, 120, 260]) {
    scroll(0, left);
    equal([left, cell(1, 1).dataset.cut !== undefined, cell(2, 1).dataset.cut], [left, true, undefined]);
  }
  equal(place(cell(1, 1)).width > card.clientWidth, true);
  // No scroll shows it whole, so it stands under the table while the cursor is on it, and its box shows what is typed.
  scroll(0, 0);
  const words = () => page.document.querySelector('.table-words').textContent;
  grid.focus();
  await press('ArrowRight');
  equal([words(), cell(1, 1).dataset.cut !== undefined], [long, true]);
  await press('F2');
  equal([page.document.querySelector('.table-editor').dataset.cut, page.document.activeElement.value], [undefined, long]);
  await press('Escape');
  await press('ArrowDown');
  equal(words(), '');
  // Another table's value has an arrow behind it, and a very small one an exponent.
  for (const [text, kind] of [[long, 'inherited'], ['-1.5E-300'.padEnd(80, '0'), 'typed']]) {
    page.say(changed({ cells: [{ row: 1, at: 1, text, kind }] }));
    scroll(0, 120);
    equal([kind, cell(1, 1).dataset.cut !== undefined], [kind, true]);
  }
});

test('The first title pays for no arrow of its list', async () => {
  const name = 'A name that is much too long for the first column of this table', pen = document.createElement('canvas').getContext('2d');
  // As wide as fits the column, 0.3 of the card, by less than an arrow's room.
  pen.font = '600 12px "Segoe UI"';
  let title = 'A title';
  while (pen.measureText(title + 'm').width < Math.floor(570 * 0.3) - 12 - 4) title += 'm';
  const { page, head, cell, place } = await openTables(tableOf(3, 14, { name: () => name, head: { columns: [{ title, list: [name] }] } }), { width: 600 });
  const range = page.document.createRange();
  range.selectNodeContents(head()[0].firstElementChild);
  equal([cell(1, 0).textContent.includes('\u2026'), head()[0].textContent], [true, title]);
  equal(range.getBoundingClientRect().right <= place(head()[0]).right - 6 + 0.5, true);
  // One that is longer than its column is cut, with what it is.
  const long = await openTables(tableOf(3, 14, { name: () => name, head: { columns: [{ title: name, list: [name] }] } }), { width: 600 });
  equal([long.head()[0].textContent.includes('\u2026'), long.head()[0].dataset.tip], [true, name]);
});

test('An empty list has room to type in', async () => {
  for (const theme of ['clay.light', 'contrast']) {
    const { page, grid } = await openTables(tableOf(0, 14, { head: { columns: [{}, { title: 'T', side: 'left', list: ['P1', 'P2'] }] } }), { width: 600, theme });
    grid.focus();
    await press('ArrowRight');
    await press('F2');
    equal([theme, page.document.activeElement.offsetWidth >= 20], [theme, true]);
  }
});

test('A sign stands before a number and its box', async () => {
  const wide = 'A title of some width', { page, cell, head, place, card } = await openTables(tableOf(3, 14, { rows: { 2: { more: [{ at: 1, mark: 'warning', note: 'Warning.' }] } }, head: { columns: [{}, { title: wide }] } }), { width: 600 });
  const words = (each) => { const range = page.document.createRange(); range.selectNodeContents(each.firstElementChild); return range.getBoundingClientRect(); };
  const icon = place(cell(2, 1).querySelector('svg')), one = words(cell(2, 1)), other = words(cell(3, 1));
  equal([Math.round(icon.left - place(cell(2, 1)).left), icon.right + 4 <= one.left, Math.abs(one.right - other.right) < 0.5, Math.abs(words(head()[1]).right - one.right) < 0.5], [7, true, true, true]);
  // The title is wide enough for both, so the sign takes no room of its own.
  equal(place(head()[1]).width - Math.ceil(words(head()[1]).width) <= 18, true);
  // Where the number is the wider one, the column has room for both.
  const long = '-1234567890.125';
  page.say(changed({ cells: [{ row: 2, at: 1, text: long.repeat(2), mark: 'warning', note: 'Warning.' }] }));
  equal(place(cell(2, 1).querySelector('svg')).right + 3.5 <= words(cell(2, 1)).left, true);
  await click(cell(2, 1));
  await press('F2');
  const box = place(page.document.querySelector('.table-editor'));
  equal([box.left >= place(cell(2, 1).querySelector('svg')).right, Math.abs(box.right + 3 - place(cell(2, 1)).right) < 0.5, card.contains(page.document.activeElement)], [true, true, true]);
  await press('Escape');
  // A text that was refused stands at the left, and its sign at the right.
  page.say(changed({ cells: [{ row: 2, at: 1, text: 'x', side: 'left', state: 'refused', reason: 'It needs a number.' }] }));
  equal([place(cell(2, 1)).right - place(cell(2, 1).querySelector('svg')).right, words(cell(2, 1)).left - place(cell(2, 1)).left], [8, 6]);
});

test('A list takes room for its arrow beside its text', async () => {
  const width = async (title, text, list, more = []) => {
    const { head, cell, page, place } = await openTables(tableOf(2, 14, { text: () => text, rows: { 1: { more } }, head: { columns: [{}, { title, side: 'left', list }] } }), { width: 600 });
    await click(cell(1, 1));
    const range = page.document.createRange(), arrow = place(page.document.querySelector('.dropdown-chevron') ?? cell(1, 1));
    range.selectNodeContents(cell(1, 1).firstElementChild);
    return [place(head()[1]).width, !list || range.getBoundingClientRect().right <= arrow.left + 0.5, place(cell(1, 1)).right];
  };
  const title = 'A title of some width', [plain] = await width(title, 'P1');
  equal((await width(title, 'P1', ['P1', 'P2'])).slice(0, 2), [plain, true]);
  const [short, clear] = await width('T', 'P1 and more', ['P1 and more']), [bare] = await width('T', 'P1 and more');
  equal([short - bare, clear], [23, true]);
  const [signed, free] = await width('T', 'P1 and more', ['P1 and more'], [{ at: 1, mark: 'warning', note: 'Warning.' }]);
  equal([signed - bare, free], [43, true]);
});

test('A narrower table takes the place of a scrolled one', async () => {
  const { page, scroll, rows, head } = await openTables(tableOf(4, 14), { width: 600 });
  scroll(0, 300);
  page.say(tableOf(4, 1));
  equal([head().length, rows().length], [1, 4]);
});

test('No line runs through the words of the new row', async () => {
  const { newRow, scroll, style, cell } = await openPiles(4, 600, 400, 'clay.light');
  scroll(0, 60);
  equal([style(newRow().querySelector('.table-first'), '::after').backgroundColor, style(cell(1, 0), '::after').backgroundColor], ['rgba(0, 0, 0, 0)', roles.border]);
  const short = await openTables({ ...tableOf(4, 14), head: { ...tableOf(4, 14).head, newRow: 'x' } }, { width: 600 });
  short.scroll(0, 60);
  equal(short.style(short.newRow().querySelector('.table-first'), '::after').backgroundColor, roles.border);
});

test('New row words select the first typed column', async () => {
  const { head } = steps.fittings.find(each => each.t === 'table');
  const { grid, newRow } = await openTables(tableOf(3, 10, { head }));
  await click(newRow().querySelector('b'));
  equal(grid.querySelector('[data-cursor]')?.dataset.at, '2');
});
