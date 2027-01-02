import { test, equal, press, clipboardText, setClipboard, until } from './run.js';
import { openPage } from './page.js';
import { results } from './results.data.js';
import { tableOf } from './tables.js';

async function show(data = results, width = 1100, height = 640, theme = 'clay.light') {
  const page = await openPage(width, height);
  page.say({ t: 'theme', v: 1, id: theme, dark: false, contrast: theme === 'contrast',
    values: { '--color-muted': 'gray', '--color-muted-foreground': 'navy', '--color-border': 'black', '--color-foreground': 'purple', '--color-tertiary': 'teal' } });
  for (const message of [data].flat()) page.say(message);
  const all = selector => [...page.document.querySelectorAll(selector)];
  const get = selector => page.document.querySelector(selector);
  return { page, all, get, grid: get('[role=grid]'), card: get('.table-card'), style: node => page.getComputedStyle(node) };
}

test('Summary precedes the caption and units', async () => {
  const { all, get, grid, style } = await show();
  equal(all('.table-caption, li, th, td[data-at]').map(e => e.textContent),
    ['Summary', 'Ducts with a loss: 1 of 2.', 'Pressure loss', 'Losses in Pa.', 'Mark', 'Loss', 'D-01', '14.0', 'Total', '14.0']);
  equal(all('[data-kind=add], .table-new, .table-action').length, 0);
  equal([grid.getAttribute('aria-label'), grid.getAttribute('aria-readonly')], ['Pressure loss', 'true']);
  equal(get('#' + grid.getAttribute('aria-describedby')).textContent, 'Losses in Pa.');
  equal([style(get('li')).fontSize, style(get('li')).color], ['12.5px', style(get('th')).color]);
  equal(all('ul').map(list => list.tabIndex), [-1, -1]);
});

// The clipboard is a stand-in of the test's own, which keeps each text and lets the test answer.
async function withCopy() {
  const copy = { label: 'Copy', name: 'Copy Pressure loss', done: 'Copied', refused: 'Not copied.' };
  const shown = await show({ ...results, head: { ...results.head, copy } });
  const texts = [], answers = [];
  const writeText = text => { texts.push(text); return new Promise((done, refuse) => answers.push({ done, refuse })); };
  Object.defineProperty(shown.page.navigator, 'clipboard', { configurable: true, value: { writeText } });
  const button = shown.get('.table-caption button');
  const reads = () => [button.textContent, button.ariaLabel];
  const answer = async how => { answers.shift()[how](); await new Promise(done => setTimeout(done)); };
  const refused = () => shown.all('.banner').filter(banner => banner.textContent.includes('Not copied.')).length;
  return { ...shown, texts, button, reads, answer, refused };
}

test('Copy takes the whole table and says so', async () => {
  const { page, all, get, texts, button, reads, answer } = await withCopy();
  equal([all('.table-caption button').length, reads()], [1, ['Copy', 'Copy Pressure loss']]);
  button.focus();
  page.sent.length = 0;
  await press('Enter');
  equal([texts, reads()], [['D-01\t14\r\nTotal\t14\r\n'], ['Copy', 'Copy Pressure loss']]);
  await answer('done');
  equal([reads(), get('.table-status').textContent, page.document.activeElement === button], [['Copied', 'Copied'], 'Copied', true]);
  await until(() => button.textContent === 'Copy');
  equal([reads(), page.sent.filter(m => m.t !== 'select')], [['Copy', 'Copy Pressure loss'], []]);
});

test('A refused copy never reads as copied', async () => {
  const { button, reads, answer, refused } = await withCopy();
  button.click();
  await answer('done');
  button.click();
  await answer('refuse');
  equal([reads(), refused()], [['Copy', 'Copy Pressure loss'], 1]);
});

test('A copy refused after its page says nothing', async () => {
  const { page, button, answer, refused } = await withCopy();
  button.click();
  page.say({ t: 'words', v: 1, text: 'Another page' });
  await answer('refuse');
  equal(refused(), 0);
});

test('Totals keep their weight in contrast', async () => {
  for (const theme of ['clay.light', 'contrast']) {
    const { get, style } = await show(results, 1100, 640, theme);
    const total = style(get('[data-row="2"] td')), row = style(get('[data-row="1"] td'));
    equal(total.fontWeight, '600');
    if (theme === 'contrast') equal(total.borderRight, row.borderRight);
    else equal([total.backgroundImage, total.color], [style(get('th')).backgroundImage, row.color]);
  }
});

test('Results refuse edits and copy open numbers', async () => {
  const { page, grid, get } = await show();
  grid.focus();
  page.sent.length = 0;
  await setClipboard({ 'text/plain': '7' });
  for (const key of ['7', 'F2', 'Delete', 'Ctrl+v', 'Ctrl+d']) {
    await press(key);
    equal([key, !!get('input')?.offsetHeight, get('.table-words').textContent, get('.table-status[role=status]').textContent],
      [key, false, results.head.readOnly, results.head.readOnly]);
  }
  get('td[data-at]').dispatchEvent(new page.MouseEvent('contextmenu', { bubbles: true, button: 2 }));
  equal(!!get('[role=menu]')?.offsetHeight, false);
  await press('Ctrl+a');
  await press('Ctrl+c');
  equal(await clipboardText(), 'D-01\t14\r\nTotal\t14\r\n');
  await press('Ctrl+End');
  await press('Shift+ ');
  await press('Ctrl+c');
  equal(await clipboardText(), 'Total\t14\r\n');
  equal(page.sent.filter(m => m.t !== 'select'), []);
});

const many = count => tableOf(count, 2, { head: { ...results.head, add: undefined, newRow: undefined } });

test('Forty lines scroll and leave rows visible', async () => {
  const data = many(40);
  data.head.above = [{ title: 'Summary', lines: Array.from({ length: 40 }, (_, i) => String(i)) }];
  for (const [width, height, lines, rows] of [[1100, 640, 5, 6], [600, 400, 2, 2]]) {
    const { get, card, page } = await show(data, width, height);
    const list = get('ul');
    equal([list.clientHeight, list.tabIndex, list.scrollHeight > list.clientHeight], [lines * get('li').offsetHeight, 0, true]);
    equal(card.clientHeight >= 34 * (1 + rows), true);
    list.focus();
    await press('Tab');
    equal(page.document.activeElement === get('table'), true);
    page.frameElement.style.height = '520px';
    await until(() => list.clientHeight === 5 * get('li').offsetHeight);
  }
});

test('Tab leaves results until they become writable', async () => {
  const tables = ['one', 'two', 'three'], data = tables.map(id => ({ ...results, id, tables }));
  const { page, all, get } = await show(data, 600, 400);
  const grids = all('table');
  equal(get('.tables').scrollHeight > get('.tables').clientHeight, true);
  grids[0].focus();
  for (const [key, index] of [['Tab', 1], ['Tab', 2], ['Shift+Tab', 1]]) {
    await press(key);
    equal(page.document.activeElement === grids[index], true);
  }
  equal(new Set(grids.map(grid => grid.getAttribute('aria-describedby'))).size, 3);
  page.say({ ...data[1], head: { ...results.head, readOnly: undefined, above: undefined, lines: undefined } });
  await press('Tab');
  const grid = all('table')[1];
  equal([grid.hasAttribute('aria-readonly'), grid.hasAttribute('aria-describedby'), grid.querySelector('[data-cursor]').dataset.at], [false, false, '1']);
});

test('Ctrl+End and refresh keep the total in view', async () => {
  const data = many(601);
  data.rows.at(-1).total = true;
  const { grid, all, get, page, card } = await show(data);
  equal([all('[data-row]').length < 40, get('[data-row="601"]')], [true, null]);
  grid.focus();
  await press('Ctrl+End');
  const top = card.scrollTop;
  equal([top > 0, get('[data-cursor]').closest('tr').dataset.row], [true, '601']);
  data.rows.at(-1).texts[1] = '123456789.0';
  page.say(data);
  equal([card.scrollTop, get('[data-cursor]').textContent], [top, '123456789.0']);
});

test('Two keys stay pinned and wide totals fit', async () => {
  const data = tableOf(2, 12, { head: { keys: [0, 1], readOnly: results.head.readOnly, add: undefined, newRow: undefined },
    text: row => row === 2 ? '123456789.0' : '1', rows: { 2: { total: true } } });
  const { all, card, grid, get, style, page } = await show(data, 600, 400);
  const keys = () => all('[data-row="2"] .table-key').map(e => e.getBoundingClientRect().left);
  const before = keys();
  grid.focus();
  await press('Ctrl+End');
  equal([before.length, keys(), card.scrollLeft > 0], [2, before, true]);
  equal(style(get('[data-cursor]')).fontWeight, '600');
  equal(all('td > span').every(span => span.scrollWidth <= span.clientWidth), true);
  const column = get('[data-row="2"] [data-at="2"]');
  card.scrollLeft = column.offsetWidth / 2;
  card.dispatchEvent(new page.Event('scroll'));
  equal([column.dataset.cut, style(column.firstElementChild).clipPath], ['left', 'inset(50%)']);
});

test('Result titles lines and cells are plain text', async () => {
  const text = '<img src=x onerror=alert(1)>';
  const { get } = await show({ ...results, head: { ...results.head, above: [{ title: text, lines: [text] }] }, rows: [{ id: 1, texts: ['A', text] }] });
  equal([get('img'), get('.table-caption').textContent, get('li').textContent, get('td[data-at="1"]').textContent], [null, text, text, text]);
});

test('A refresh keeps the place and focus of the lines', async () => {
  const data = many(5);
  data.head.above = [{ title: 'Summary', lines: Array.from({ length: 40 }, (_, i) => String(i)) }];
  const { get, page } = await show(data);
  get('ul').focus();
  get('ul').scrollTop = 120;
  page.say({ ...data, head: { ...data.head, above: [{ title: 'Summary', lines: data.head.above[0].lines.map(text => text + '!') }] } });
  await new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  equal([get('ul').scrollTop, page.document.activeElement === get('ul'), get('li').textContent], [120, true, '0!']);
});

test('A chosen total looks chosen', async () => {
  const { grid, get, style } = await show();
  grid.focus();
  const look = () => ['1', '2'].map(row => { const { backgroundColor, backgroundImage } = style(get(`[data-row="${row}"] [data-at="1"]`)); return backgroundColor + backgroundImage; });
  const before = look();
  await press('Ctrl+a');
  const after = look();
  equal(before.map((each, i) => each !== after[i]), [true, true]);
});
