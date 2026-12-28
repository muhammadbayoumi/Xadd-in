import { test, equal, until, press, click, mouse, compose, setClipboard } from './run.js';
import { openPage } from './page.js';
import { ducts, tableOf, changed } from './tables.js';
import { resize } from './drawing.js';

const keys = async (...names) => { for (const name of names) await press(name); };
const many = Array.from({ length: 100 }, (_, i) => String(i + 1));
const long = () => tableOf(100, 4, { head: { columns: [{}, { list: many }] }, text: (row) => String(row) });
const hover = async (option) => {
  const rect = option.getBoundingClientRect();
  await mouse('mouseMoved', rect.left + 20, rect.top + 10);
};

async function start(message = ducts, row = 1) {
  const page = await openPage(800, 500), doc = page.document;
  const get = (selector) => doc.querySelector(selector);
  const cell = (at = 1) => get('[data-row="' + row + '"] [data-at="' + at + '"]');
  page.say(message);
  if (!message.draft) await click(cell());
  const box = get('.table-editor input');
  const option = (n) => doc.querySelectorAll('[role=option]')[n];
  const current = () => get('.list:popover-open [data-current]')?.textContent;
  const checked = () => get('.list [aria-selected=true]')?.textContent;
  const open = () => box.getAttribute('aria-expanded') === 'true';
  const sent = () => page.sent.filter(({ t }) => t === 'typed').map(({ text }) => text);
  const here = () => [get('[data-cursor]').parentElement.dataset.row, get('[data-cursor]').dataset.at];
  return { page, doc, get, cell, box, option, current, checked, open, sent, here };
}

test('Opening a list keeps widths and numbers', async () => {
  const { doc, get, box } = await start(tableOf(2, 4, { head: { deletes: true, columns: [{}, { list: ['25'] }] }, text: () => '25' }));
  const card = get('.table-card');
  const sizes = () => [card.clientWidth, ...[...doc.querySelectorAll('th')].map(th => th.offsetWidth)];
  const before = sizes();
  let focused;
  box.addEventListener('focus', () => { focused = sizes(); }, { once: true });
  await press('F4');
  equal([box.value, box.getAttribute('aria-expanded')], ['25', 'true']);
  equal(focused, before);
  equal(sizes(), before);
  equal([...doc.querySelectorAll('td[data-cut]')].map(td => td.textContent), []);
  equal(box.scrollWidth <= box.clientWidth, true);
});

test('Only the current Size has an arrow', async () => {
  const { page, doc, get, cell } = await start();
  const arrow = () => get('.dropdown-chevron');
  const left = () => cell().firstChild.getBoundingClientRect().left;
  for (const mark of ['error', undefined]) {
    page.say(changed({ id: 'ducts', cells: [{ row: 1, at: 1, text: 'A', mark }] }));
    const sign = cell().querySelector('svg[data-sign]');
    equal([!!sign, doc.querySelectorAll('.dropdown-chevron').length, arrow().offsetWidth], [!!mark, 1, 28]);
    if (sign) equal(sign.getBoundingClientRect().right <= arrow().getBoundingClientRect().left, true);
    const before = left();
    await press('ArrowRight');
    equal([arrow(), Math.abs(before - left()) <= 1], [null, true]);
    await press('ArrowLeft');
  }
});

test('Three ways in and a second chevron press', async () => {
  const { get, box, open, current, checked } = await start();
  const arrow = () => click(get('.dropdown-chevron'));
  for (const key of ['F4', 'Alt+ArrowDown', null]) {
    if (key) await press(key);
    else await arrow();
    equal([box.value, box.selectionStart, box.selectionEnd, current(), checked()], ['A', 0, 1, 'A', 'A']);
    await arrow();
    equal([open(), box.offsetHeight > 0], [false, true]);
    await press('Escape');
  }
});

test('Navigation changes only the highlight', async () => {
  const { box, current, checked, page, here, cell } = await start();
  await keys('F4', 'ArrowDown', 'Ctrl+ArrowDown', 'Shift+ArrowDown', 'ArrowLeft');
  equal([box.value, box.selectionStart, current(), checked()], ['A', 0, 'B', 'A']);
  await keys('ArrowUp', 'ArrowUp', 'ArrowUp');
  equal(current(), 'A');
  await keys('ArrowDown', 'Enter');
  equal([here(), cell().textContent], [['2', '1'], 'B']);
  equal(page.sent.filter(({ t }) => t === 'typed').map(({ row, column, text, back, edit }) => [row, column, text, back, edit]), [[1, 'Size', 'B', false, 1]]);
});

test('Blank Size starts at neither end', async () => {
  const { current, open } = await start(ducts, 2);
  for (const key of ['ArrowDown', 'ArrowUp']) {
    await press('F4');
    equal([open(), current()], [true, undefined]);
    await press(key);
    equal(current(), key === 'ArrowDown' ? 'A' : 'B');
    await press('Escape');
  }
});

test('Opening alone keeps the original spelling', async () => {
  const message = structuredClone(ducts);
  message.rows[0].texts[1] = 'b';
  const { current, box, option, sent, here } = await start(message);
  for (const close of [[], ['F4']]) {
    await press('F4');
    equal([current(), box.value], ['B', 'b']);
    await keys(...close, 'Enter');
    equal([here(), sent()], [['2', '1'], []]);
    await press('ArrowUp');
  }
  await press('F4');
  await click(option(1));
  equal(sent(), ['B']);
});

test('Hover cannot replace typing', async () => {
  const { option, sent, current } = await start();
  await keys('F4', 'C');
  await hover(option(1));
  equal(current(), 'B');
  await press('Enter');
  equal(sent(), ['C']);
});

test('Escape forgets movement', async () => {
  const { option, sent } = await start();
  await keys('F4', 'C', 'ArrowDown', 'Escape', 'F4');
  await hover(option(1));
  await press('Enter');
  equal(sent(), ['C']);
});

test('A restored draft counts as typing', async () => {
  const { option, sent } = await start({ ...ducts, draft: { row: 1, at: 1, text: 'C' } });
  await press('F4');
  await hover(option(1));
  await press('Enter');
  equal(sent(), ['C']);
});

test('Arrows and pages allow a choice after typing', async () => {
  for (const key of ['ArrowDown', 'PageDown', 'pointer']) {
    const { option, sent } = await start();
    await keys('F4', 'C', key === 'pointer' ? 'ArrowDown' : key);
    if (key === 'pointer') await hover(option(1));
    await press('Enter');
    equal(sent(), [key === 'ArrowDown' ? 'A' : 'B']);
  }
});

test('A press takes just the row and focuses the grid', async () => {
  for (const typed of [['C'], []]) {
    const { option, sent, doc, box, here } = await start();
    await keys('F4', ...typed);
    await click(option(1));
    equal([sent(), here(), box.offsetHeight, doc.activeElement.tagName], [['B'], ['1', '1'], 0, 'TABLE']);
  }
});

test('Replacement updates the rows and their actions', async () => {
  const { page, option, current, sent, doc, box } = await start();
  await press('F4');
  const next = structuredClone(ducts);
  next.head.columns[1].list = ['A', 'C'];
  page.say(next);
  equal([current(), option(1).textContent, doc.activeElement === box, box.value], ['A', 'C', true, 'A']);
  await click(option(1));
  equal(sent(), ['C']);
});

test('Lists can change, disappear and arrive mid-edit', async () => {
  const { page, box, current, open, get, doc } = await start();
  await keys('F4', 'ArrowDown');
  const next = structuredClone(ducts);
  next.head.columns[1].list = ['A', 'C'];
  page.say(next);
  equal([open(), current()], [true, undefined]);
  delete next.head.columns[1].list;
  page.say(next);
  equal([get('.dropdown-chevron'), box.getAttribute('role'), doc.activeElement === box], [null, null, true]);
  await keys('Tab', '4', '2', 'ArrowLeft');
  next.head.columns[2].list = ['42'];
  page.say(next);
  equal([!!get('.dropdown-chevron'), open(), box.value, box.selectionStart, doc.activeElement === box], [true, false, '42', 1, true]);
  await press('F4');
  equal([current(), box.selectionStart], ['42', 1]);
});

test('Escape and outside presses discard navigation', async () => {
  const { box, open, cell, sent, here } = await start();
  await keys('F4', 'ArrowDown', 'Escape');
  equal([box.value, open()], ['A', false]);
  await press('Escape');
  equal(box.offsetHeight, 0);
  await keys('F4', 'ArrowDown');
  await click(cell(2));
  equal([sent(), here()], [[], ['1', '2']]);
  await keys('ArrowLeft', 'F4', 'C', 'Escape', 'Enter');
  equal(sent(), ['C']);
});

test('F4 and Alt Up picks can be undone', async () => {
  const { box, open, current, checked } = await start();
  for (const close of ['F4', 'Alt+ArrowUp']) {
    await keys('F4', 'ArrowDown', close);
    equal([open(), box.value, box.selectionStart, box.selectionEnd], [false, 'B', 1, 1]);
    await keys('F4', 'ArrowUp', 'Ctrl+z');
    equal([box.value, current(), checked()], ['A', 'A', 'A']);
    await press('Escape');
  }
});

test('Text changes clear navigation and set the check', async () => {
  const { current, checked, sent, option } = await start();
  await keys('b', 'F4');
  equal([current(), checked()], ['B', 'B']);
  await keys('ArrowUp', 'Ctrl+0');
  equal([current(), checked()], [undefined, undefined]);
  await setClipboard({ 'text/plain': 'C' });
  await keys('ArrowDown', 'Ctrl+v', 'x', 'ArrowDown', 'Ctrl+z');
  await hover(option(1));
  await press('Enter');
  equal(sent(), ['C']);
});

test('Tab and modified Enter use the cell movement', async () => {
  const { sent, here, open } = await start();
  await keys('F4', 'ArrowDown', 'Tab');
  equal([sent(), here()], [['B'], ['1', '2']]);
  await keys('ArrowLeft', 'F4', 'C', 'Alt+ArrowDown');
  equal(open(), true);
  await press('Shift+Enter');
  equal([sent(), here()], [['B', 'C'], ['2', '1']]);
  await keys('F4', 'ArrowDown', 'Ctrl+Enter');
  equal([sent(), here()], [['B', 'C', 'A'], ['2', '1']]);
});

test('Plain and calculated cells have no list', async () => {
  const message = structuredClone(ducts);
  message.head.columns[2].list = [];
  message.head.columns[3].list = ['A'];
  const { page, box, here, get } = await start(message);
  let prevented;
  page.addEventListener('keydown', (event) => { if (event.key === 'ArrowDown') prevented = event.defaultPrevented; });
  await keys('ArrowRight', 'F4', 'Alt+ArrowDown');
  equal([prevented, box.offsetHeight, get('.dropdown-chevron')], [false, 0, null]);
  await keys('F2', 'Alt+ArrowDown', 'ArrowRight', 'F4');
  equal([here(), box.offsetHeight, get('.dropdown-chevron')], [['2', '3'], 0, null]);
});

test('Eight choices per page, above at the bottom', async () => {
  const { current, get, option } = await start(long());
  await keys('F4', 'PageDown', 'PageDown');
  const rows = get('.list-rows');
  equal([current(), rows.clientHeight, option(16).offsetTop + 28 <= rows.scrollTop + rows.clientHeight], ['17', 224, true]);
  await keys('Escape', 'Escape', 'Ctrl+End', 'ArrowLeft', 'ArrowLeft', 'F4');
  equal(get('.list:popover-open').dataset.side, 'over');
});

test('The two scrollbars leave typing alone', async () => {
  const { get, open, box, sent } = await start(long());
  await keys('F4', 'C');
  for (const selector of ['.list-rows', '.table-card']) {
    const rect = get(selector).getBoundingClientRect(), x = rect.right - 6, y = rect.bottom - 30;
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
    await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
    equal([open(), box.value, sent()], [selector === '.list-rows', 'C', []]);
  }
});

test('Scroll, order and resize close only the list', async () => {
  const { page, get, box, open } = await start(long(), 2);
  await press('C');
  // Keep the first visible row fixed so the reorder itself has to close the list, without a second scroll.
  for (const move of [() => { get('.table-card').scrollTop = 5; },
    () => page.say(changed({ order: [1, 3, 2, ...long().rows.slice(3).map(({ id }) => id)] })), () => resize(page, 700, 450)]) {
    await press('F4');
    equal(open(), true);
    await move();
    await until(() => !open());
    equal([box.value, page.document.activeElement === box], ['C', true]);
  }
});

test('Composition moves only at the end', async () => {
  const { page, box, current, open, sent } = await start();
  await press('F4');
  box.addEventListener('compositionupdate', () => {
    equal(current(), 'A');
    box.dispatchEvent(new page.KeyboardEvent('keydown', { bubbles: true, key: 'Enter', isComposing: true }));
  });
  await compose(['k', 'か']);
  equal([open(), current(), box.value, sent()], [true, undefined, 'か', []]);
});

test('Literal choices, direction and accessible names', async () => {
  const next = structuredClone(ducts), markup = '<img src=x onerror=alert(1)>';
  next.head.columns[1].list = [markup, 'أ-1'];
  const { get, option, box } = await start(next);
  await keys('F4', 'ArrowDown');
  equal([box.getAttribute('role'), get('[role=listbox]').getAttribute('aria-label'), option(0).textContent, get('.list img')],
    ['combobox', box.getAttribute('aria-label'), markup, null]);
  await press('ArrowDown');
  equal([box.getAttribute('aria-activedescendant'), option(1).firstChild.matches(':dir(rtl)')], [option(1).id, true]);
  await press('F4');
  equal(box.matches(':dir(rtl)'), true);
  await keys('Tab', 'F2');
  equal([box.getAttribute('role'), box.hasAttribute('aria-controls')], [null, false]);
});

test('The arrow and keyboard ring in each look', async () => {
  for (const id of ['clay.light', 'clay.dark', 'supabase.light', 'supabase.dark', 'contrast']) {
    const { page, get, box, cell } = await start();
    page.say({ t: 'theme', v: 1, id, dark: id.endsWith('.dark'), contrast: id === 'contrast',
      values: { '--color-ring': 'CanvasText', '--color-border': 'CanvasText', '--color-accent': 'Highlight' } });
    const style = (element) => page.getComputedStyle(element);
    const arrow = get('.dropdown-chevron');
    equal([arrow.tabIndex, arrow.getAttribute('aria-hidden'), arrow.offsetWidth, style(cell()).paddingRight], [-1, 'true', 28, '31px']);
    await press('F4');
    const row = get('.list [data-current]');
    equal([arrow.offsetWidth, arrow.offsetHeight, style(row).outlineWidth, style(row).outlineOffset],
      [28, 28, '2px', id === 'contrast' ? '-4px' : '-2px']);
    equal(box.getBoundingClientRect().right <= arrow.getBoundingClientRect().left, true);
  }
});

test('A new fault keeps the list at the open box', async () => {
  const { page, box, get, current } = await start();
  await keys('F4', 'ArrowDown');
  page.say(changed({ id: 'ducts', cells: [{ row: 1, at: 1, text: 'A', mark: 'error' }] }));
  const popup = get('.list:popover-open'), anchor = box.parentElement.getBoundingClientRect();
  equal([popup.offsetLeft, popup.offsetWidth, current()], [anchor.left, anchor.width, 'B']);
});

test('The list opens at a cell that was scrolled away', async () => {
  const { page, get, open, current, sent } = await start(long());
  const card = get('.table-card'), picture = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  const away = async (top) => { card.scrollTop = top; await picture(); await picture(); };
  const whole = () => { const box = get('.table-editor').getBoundingClientRect(); return box.top >= get('th').getBoundingClientRect().bottom && box.bottom <= card.getBoundingClientRect().bottom; };
  for (const cell of ['closed', 'open']) {
    if (cell === 'open') await press('F2');
    await away(1500);
    await press('F4');
    await until(open);
    await picture();
    await picture();
    equal([cell, open(), current(), whole()], [cell, true, '1', true]);
    await keys('Escape', 'Escape');
  }
  // Half under the header, by the arrow itself.
  await press('ArrowDown', { times: 3 });
  await away(34 * 3 + 12);
  const { left, bottom } = get('.dropdown-chevron').getBoundingClientRect();
  await mouse('mousePressed', left + 14, bottom - 6, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', left + 14, bottom - 6, { button: 'left', clickCount: 1 });
  await until(open);
  await picture();
  await picture();
  equal([open(), current(), whole(), sent()], [true, '4', true, []]);
});

test('A scroll from before the list leaves it open', async () => {
  const { page, get, open } = await start(long(), 5);
  const card = get('.table-card'), picture = () => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  let told = 0;
  card.addEventListener('scroll', () => { told++; });
  // Both in one turn, as on a slow computer: the browser tells of the scroll with the next picture, when the list is open. The cell
  // stays in view.
  card.scrollTop = 34;
  page.document.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key: 'F4', bubbles: true, cancelable: true }));
  equal([open(), told], [true, 0]);
  await picture();
  equal([open(), told], [true, 1]);
  // One that comes after it still closes it.
  card.scrollTop = 40;
  await picture();
  equal([open(), told], [false, 2]);
});

test('Alt+F4 is left to Windows', async () => {
  const { page, open } = await start(), stopped = [];
  page.addEventListener('keydown', (event) => { if (event.key === 'F4') stopped.push([event.defaultPrevented, open()]); });
  await press('Alt+F4');
  await press('F2');
  await press('Alt+F4');
  await press('F4');
  await press('Alt+F4');
  equal(stopped, [[false, false], [false, false], [true, true], [false, true]]);
});

test('A narrow table keeps the room of the arrow', async () => {
  const page = await openPage(420, 400), list = ['Longer than its title'], long = 'A name that is much too long for the first column of this table';
  page.say(tableOf(3, 6, { name: () => long, text: () => list[0], head: { columns: [{ list }, { list, side: 'left' }] } }));
  // The text ends before the arrow, which is 28 wide and 3 in. The first column cuts its name for it.
  for (const at of [0, 1]) {
    const cell = page.document.querySelector(`[data-row="2"] [data-at="${at}"]`), text = page.document.createRange();
    text.selectNodeContents(cell.firstElementChild);
    equal([at, text.getBoundingClientRect().right <= cell.getBoundingClientRect().right - 31 + 1, cell.textContent === long], [at, true, false]);
  }
});

test('A scroll that is told late leaves the list open', async () => {
  const { page, get, doc, open } = await start(long());
  const picture = () => new Promise((resolve) => page.requestAnimationFrame(resolve));
  // Both before one picture, as on a slow computer: the browser tells of the first one's scroll after the second.
  for (const key of ['PageDown', 'PageDown', 'F4']) doc.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
  equal(get('.table-card').scrollTop > 0, true);
  for (let each = 0; each < 3; each++) await picture();
  equal(open(), true);
});
