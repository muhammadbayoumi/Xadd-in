import { test, equal, until, press, click, clipboardText, setClipboard, mouse } from './run.js';
import { openPage, expectFailures } from './page.js';
import { ducts, sizes, tableOf, changed } from './tables.js';
import { full } from './frame.data.js';
import { settings } from './settings.data.js';

async function start(data = ducts) {
  const page = await openPage(1100, 640);
  page.say(data);
  if (data.id === 'ducts') page.say(sizes);
  page.document.querySelector('table').focus();
  return page;
}

const edits = page => page.sent.filter(m => m.edit);
const put = text => setClipboard({ 'text/plain': text });

test('Shift+Insert pastes at the cursor', async () => {
  const page = await start();
  await put('D-03');
  const texts = [];
  page.document.addEventListener('paste', e => texts.push(e.clipboardData.getData('text/plain')));
  await press('Shift+Insert');
  equal(texts, ['D-03']);
  equal(edits(page).map(m => m.t), ['paste']);
});

const keys = async (...names) => { for (const name of names) await press(name); };
const get = (p, selector) => p.document.querySelector(selector);
const current = p => get(p, '[data-cursor]').textContent;
const words = p => get(p, '.table-words').textContent;
const details = p => edits(p).map(m => [m.t, m.edit, m.rows, m.columns ?? '']);
const copied = ['Mark', 'Length', 'Size'];
const data = fields => ({ ...ducts, head: { ...ducts.head, copied, deletes: true, keys: [0], ...fields } });
const answer = (edit, fields) => changed({ t: 'answer', id: 'ducts', edit, ...fields });
const step = (edit, fields) => ({ t: 'answer', v: 1, page: 'ducts', edit, ...fields });
const go = (row, column = 'Mark') => ({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row, column });

test('Copy opens numbers on both layouts and Insert', async () => {
  const page = await start();
  page.say(changed({ id: 'ducts', cells: [{ row: 1, at: 2, text: '4,200', open: '4200' }] }));
  await keys('ArrowRight', 'ArrowRight');
  equal(current(page), '4,200');
  for (const [key, as] of [['Ctrl+c'], ['Ctrl+c', 'ؤ'], ['Ctrl+Insert']]) {
    await put('old');
    await press(key, { as });
    equal(await clipboardText(), '4200\r\n');
  }
  equal(edits(page), []);
});

test('A blank that shows a value copies its plain number', async () => {
  const page = await start();
  page.say(changed({ id: 'ducts', cells: [{ row: 1, at: 2, text: '1,200', open: '', copy: '1200', kind: 'inherited' }] }));
  await keys('ArrowRight', 'ArrowRight', 'Ctrl+c');
  equal([current(page), await clipboardText()], ['1,200 ↓', '1200\r\n']);
});

test('Whole rows use sheet order and omit Volume', async () => {
  await start(data());
  await keys('Shift+ ', 'Ctrl+c');
  equal(await clipboardText(), 'D-01\t4200\tA\r\n');
});

test('Whole rows keep extra fields in sheet order', async () => {
  const p = await start(data({ copied: ['', 'Mark', 'Length', '', 'Size'], extra: { 1: ['x\t"y"\r\nz', '7'] } }));
  await keys('Shift+ ', 'Ctrl+c');
  equal(await clipboardText(), '"x\t""y""\r\nz"\tD-01\t4200\t7\tA\r\n');
  equal(edits(p), []);
  await keys('Ctrl+v', 'Ctrl+End', 'ArrowDown', 'Home', 'Ctrl+v');
  equal(details(p), [['paste', 1, '1', '0:4:Mark6:Length0:4:Size'], ['paste', 2, '-1', '0:4:Mark6:Length0:4:Size']]);
  await keys('ArrowUp', 'Shift+ ', 'Ctrl+c');
  equal(await clipboardText(), '\tD-02\t3100\t\t\r\n');
});

test('Copied rows know their columns on a page made anew', async () => {
  const mine = data({ copied: ['Mark', '', 'Length', 'Size'], extra: { 1: ['Checked'] } });
  const p = await start(mine);
  await keys('Shift+ ', 'Ctrl+c');
  p.say(tableOf(3));
  p.say(mine);
  get(p, 'table').focus();
  await keys('ArrowDown', 'Ctrl+v');
  // Also after a column of the sheet has gone: the text still has the columns it was copied with.
  p.say(data());
  await press('Ctrl+v');
  equal(details(p), [['paste', 1, '2', '4:Mark0:6:Length4:Size'], ['paste', 2, '2', '4:Mark0:6:Length4:Size']]);
});

test('Cells include Volume even across the entire row', async () => {
  const p = await start(data());
  await keys('End', 'Shift+ArrowLeft', 'Shift+ArrowDown', 'Ctrl+c');
  equal(await clipboardText(), '4200\t0.756\r\n3100\t\r\n');
  const rect = at => get(p, '[data-row="1"] [data-at="' + at + '"]').getBoundingClientRect();
  const a = rect(0), b = rect(3);
  await mouse('mousePressed', a.x + 10, a.y + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', b.x + 10, b.y + 10, { buttons: 1 });
  await mouse('mouseReleased', b.x + 10, b.y + 10, { button: 'left', clickCount: 1 });
  await press('Ctrl+c');
  equal(await clipboardText(), 'D-01\tA\t4200\t0.756\r\n');
});

test('Quoted fields and only plain text', async () => {
  const p = await start(tableOf(1, 5, { rows: { 1: { texts: ['a\tb', 'a"b', 'a\r\nb', '', '<b>'] } } }));
  await keys('Shift+End', 'Ctrl+c');
  equal(await clipboardText(), '"a\tb"\t"a""b"\t"a\r\nb"\t\t<b>\r\n');
  let types;
  p.document.addEventListener('paste', e => { types = [...e.clipboardData.types]; });
  await press('Ctrl+v');
  equal(types, ['text/plain']);
});

test('Copy includes offscreen rows and skips new line', async () => {
  await start(tableOf(1000, 1, { head: { copied: ['C0'] } }));
  await keys('Ctrl+a', 'Ctrl+c');
  const text = await clipboardText();
  equal([text.split('\r\n').length, text.endsWith('N-1000\r\n')], [1001, true]);
  await keys('Ctrl+End', 'ArrowDown', 'Ctrl+c');
  equal(await clipboardText(), text);
});

test('Paste sends ordered cells without changing them', async () => {
  const p = await start();
  await put('25');
  await keys('ArrowDown', 'Ctrl+v', 'Shift+ArrowUp', 'Shift+ArrowRight', 'Ctrl+v');
  equal(details(p), [['paste', 1, '2', '4:Mark'], ['paste', 2, '1,2', '4:Mark4:Size']]);
  equal([current(p), get(p, '[data-row="2"] span').textContent], ['A', 'D-02']);
});

test('Paste remembers only matching whole rows', async () => {
  const p = await start(data());
  await keys('Shift+ ', 'Ctrl+c', 'Ctrl+v', 'Ctrl+End', 'ArrowDown', 'Home', 'Ctrl+v');
  equal(!!get(p, '[data-row="-1"]'), false);
  await put('D-04\t4200\tA\r\n');
  await press('Ctrl+v');
  equal(details(p), [['paste', 1, '1', '4:Mark6:Length4:Size'], ['paste', 2, '-1', '4:Mark6:Length4:Size'],
    ['paste', 3, '-3', '4:Mark']]);
});

test('Copying cells forgets even identical row text', async () => {
  const p = await start(data({ copied: ['Mark'] }));
  await keys('Shift+ ', 'Ctrl+c', 'Home', 'Ctrl+c', 'Shift+ArrowRight', 'Ctrl+v');
  equal(details(p), [['paste', 1, '1', '4:Mark4:Size']]);
});

test('Other tables and later columns paste by place', async () => {
  const p = await start(data());
  await keys('Shift+ ', 'Ctrl+c', 'ArrowRight', 'Ctrl+v');
  p.document.querySelectorAll('table')[1].focus();
  await press('Ctrl+v');
  equal(edits(p).map(m => [m.table, m.columns]), [['ducts', '4:Size'], ['sizes', '4:Size']]);
});

test('Escaped column text counts toward the limit', async () => {
  const p = await start(tableOf(1, 1, { head: { columns: [{ name: '"'.repeat(50000) }] } }));
  await press('Delete');
  equal([edits(p), words(p)], [[], 'Choose fewer rows: 10,000 at most at once.']);
});

test('Pasted row arrives once with the old id', async () => {
  const p = await start();
  await put('D-03');
  await keys('Ctrl+End', 'ArrowDown', 'Home', 'Ctrl+v');
  equal(details(p), [['paste', 1, '-1', '4:Mark']]);
  p.say(answer(1, { order: [1, 2, -1], cells: [{ row: -1, at: 0, text: 'D-03' }] }));
  equal([p.document.querySelectorAll('[data-row="-1"]').length, !!get(p, '.table-new [data-cursor]')], [1, true]);
  await press('Ctrl+v');
  equal(edits(p)[1].rows, '-3');
});

test('Too many rows or too much serialized text', async () => {
  await put('1');
  for (const count of [10001, 10000]) {
    const message = tableOf(count, 1, { head: { deletes: true, keys: [0] } });
    if (count === 10000) message.rows.forEach(row => row.id += 100000000);
    const p = await start(message);
    await press('Ctrl+a');
    for (const key of ['Ctrl+v', 'Ctrl+d', 'Delete']) {
      await press(key);
      equal([words(p), !!get(p, '[data-picked]'), edits(p)], ['Choose fewer rows: 10,000 at most at once.', true, []]);
    }
    await keys('Home', 'Delete');
    equal(edits(p)[0].edit, 1);
  }
});

test('Typing and pasting never wait for one another', async () => {
  const p = await start();
  await put('5');
  await keys('2', '5', 'Enter', 'Ctrl+v', '7', 'Enter', 'ArrowUp', 'Ctrl+c');
  equal(edits(p).map(m => [m.t, m.edit]), [['typed', 1], ['paste', 2], ['typed', 3]]);
  equal(await clipboardText(), '7\r\n');
  p.say(answer(2, { cells: [{ row: 2, at: 0, text: '5' }] }));
  equal(current(p), '7');
  p.say(answer(3, { cells: [{ row: 2, at: 0, text: '07' }] }));
  equal(current(p), '07');
});

test('Fill skips the line and consumes Ctrl+D in a box', async () => {
  const p = await start(), prevented = [];
  p.addEventListener('keydown', e => { if (e.keyCode === 68) prevented.push(e.defaultPrevented); });
  await press('ArrowDown');
  await press('Ctrl+d', { as: 'ي' });
  await keys('ArrowDown', 'Ctrl+d', 'Delete', 'Ctrl+0', 'F2', 'Ctrl+d');
  equal([details(p), prevented], [[['fill', 1, '2', '4:Mark']], [true, true, true]]);
});

test('Delete and both zero keys have distinct scopes', async () => {
  const p = await start(data()), stopped = [];
  p.addEventListener('keydown', e => { if (e.key === 'Delete') stopped.push(e.defaultPrevented); });
  await keys('Shift+ArrowRight', 'Shift+ArrowDown', 'Delete', 'Ctrl+0', 'Ctrl+Numpad0', 'Shift+ ', 'Delete');
  equal(stopped, [true, true]);
  equal(details(p), [['clear', 1, '1,2', '4:Mark4:Size'], ['clear', 2, '2', '4:Size'], ['clear', 3, '2', '4:Size'],
    ['delete', 4, '1,2', '']]);
});

test('Column lengths preserve separators and Unicode', async () => {
  const name = 'a,b\n\u001f😀';
  const p = await start(tableOf(1, 2, { head: { columns: [{ name }] } }));
  await keys('Shift+End', 'Delete');
  equal(details(p), [['clear', 1, '1', '7:' + name + '2:C1']]);
});

test('A refusal with and without a cell', async () => {
  const p = await start(), reason = 'Duplicate mark.';
  await put('D-01');
  await keys('ArrowDown', 'Ctrl+v');
  p.say(answer(1, { state: 'refused', reason, cells: [{ row: 2, at: 0, text: 'D-02', state: 'refused', reason }] }));
  equal([current(p), words(p), !!get(p, '[data-cursor] [data-sign="error"]'), get(p, '.table-status').textContent],
    ['D-02', reason, true, reason]);
  await keys('F2', 'Escape', 'Escape', 'Delete');
  equal(edits(p).map(m => m.t), ['paste', 'clear']);
  p.say(answer(2, { state: 'refused', reason: 'Unavailable.' }));
  equal(words(p), 'Unavailable.');
  await press('ArrowUp');
  equal(words(p), '');
});

test('A restored refusal still has its held text', async () => {
  const p = await start(), reason = 'Enter a number.';
  const cells = [{ row: 1, at: 2, text: 'x', held: '4200', state: 'refused', reason }];
  await put('bad');
  await keys('ArrowRight', 'ArrowRight', 'x', 'Enter', 'ArrowUp');
  p.say(answer(1, { state: 'refused', reason, cells }));
  await press('Ctrl+v');
  p.say(answer(2, { state: 'refused', reason, cells }));
  equal([current(p), words(p)], ['x', reason]);
  await keys('F2', 'Escape');
  equal([current(p), edits(p).map(m => m.back || m.t)], ['4200', ['typed', 'paste', true]]);
});

test('Undo and redo follow page focus and layout', async () => {
  const p = await start({ ...ducts, last: 9 });
  await press('Ctrl+z');
  get(p, '.table button').focus();
  await keys('Ctrl+z', 'Ctrl+y', 'Ctrl+Shift+z');
  await press('Ctrl+z', { as: 'ئ' });
  equal(edits(p).map(m => [m.t, m.edit, m.page]), ['undo', 'undo', 'redo', 'redo', 'undo'].map((t, i) => [t, 10 + i, 'ducts']));
});

test('Undo and redo without tables address the open page', async () => {
  const p = await openPage(800, 560);
  await keys('Ctrl+z', 'Ctrl+y');
  equal(edits(p).map(m => [m.t, m.page]), [['undo', ''], ['redo', '']]);
  p.say(step(1, { says: 'No rows left.' }));
  equal(p.document.body.textContent.includes('No rows left.'), true);
});

test('No undo in boxes or menus', async () => {
  const p = await openPage(800, 560);
  p.say(data());
  get(p, 'table').focus();
  await keys('F2', 'Ctrl+z', 'Escape', 'ArrowRight', 'F4', 'Ctrl+z', 'Escape');
  if (get(p, '.table-editor:not([hidden])')) await press('Escape');
  await keys('ContextMenu', 'Ctrl+z');
  equal([!!get(p, '[role="menu"]:popover-open'), edits(p)], [true, []]);
});

test('An independent text box keeps its own undo', async () => {
  const p = await start(), input = p.document.createElement('input');
  p.document.body.append(input);
  input.focus();
  await keys('x', 'Ctrl+z');
  equal([input.value, edits(p)], ['', []]);
});

test('Undo words follow focus and the current page', async () => {
  const p = await start(), second = p.document.querySelectorAll('table')[1];
  second.focus();
  await press('Ctrl+z');
  p.say(step(1, { says: 'Edit undone.' }));
  const note = second.closest('.table').querySelector('.table-words');
  equal([words(p), note.textContent, !!note.querySelector('svg')], ['', 'Edit undone.', false]);
  await press('Ctrl+y');
  p.say(step(2, { state: 'refused', says: 'Cannot redo.' }));
  equal([note.textContent, !!note.querySelector('[data-sign="error"]')], ['Cannot redo.', true]);
  await press('Ctrl+z');
  p.say(step(3, { state: 'waiting', says: 'Busy.' }));
  p.say(step(3, {}));
  p.say(step(4, { page: 'other', says: 'Elsewhere.' }));
  equal(note.textContent, '');
  get(p, '.table button').focus();
  p.say(step(5, { says: 'Done.' }));
  equal([words(p), get(p, '.table-status').textContent], ['Done.', 'Done.']);
});

test('Undo restores text and goes to the old cell', async () => {
  const p = await start(tableOf(1000));
  await press('Ctrl+z');
  p.say(changed({ cells: [{ row: 900, at: 2, text: 'Old' }] }));
  p.say(step(1, { page: 'made' }));
  p.say({ ...go(900, 'C2'), table: 'made', page: 'made' });
  const rect = get(p, '[data-cursor]').getBoundingClientRect();
  equal([edits(p).map(m => m.t), current(p), rect.top > 0 && rect.bottom <= p.innerHeight], [['undo'], 'Old', true]);
});

test('Without tables an undo names the project shown', async () => {
  const p = await openPage(1100, 640);
  p.say(structuredClone(full));
  await press('Ctrl+z');
  equal(edits(p).map(m => [m.t, m.page, m.project]), [['undo', '', full.open.project]]);
});

test('A page loaded again counts on without a table', async () => {
  const p = await openPage(1100, 640);
  p.say(structuredClone(full));
  p.say(step(7, { page: '' }));
  await press('Ctrl+z');
  equal([edits(p).map(m => m.edit), !!get(p, '.banner')], [[8], false]);
});

test('Without tables a box keeps its own undo', async () => {
  const p = await openPage(800, 560), input = p.document.createElement('input');
  p.document.body.append(input);
  input.focus();
  await keys('x', 'Ctrl+z');
  equal([input.value, edits(p)], ['', []]);
});

const widths = { t: 'widths', v: 1, sidebar: { width: 260, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } };

test('Without tables a menu keeps Ctrl+Z', async () => {
  const p = await openPage(1100, 640);
  p.say(widths);
  p.say(structuredClone(full));
  const button = get(p, '.nav-foot');
  button.focus();
  await click(button);
  equal(!!get(p, '[role="menu"]:popover-open'), true);
  await press('Ctrl+z');
  equal([!!get(p, '[role="menu"]:popover-open'), edits(p)], [true, []]);
});

test('No undo under Settings or a question', async () => {
  const asks = structuredClone(full);
  Object.assign(asks.page.main, { on: true, why: null, confirm: { title: 'Go?', text: null, label: 'Go' } });
  for (const tables of [true, false]) {
    const p = await openPage(1100, 640), open = () => p.document.querySelectorAll('dialog[open]').length;
    p.say(widths);
    p.say(asks);
    if (tables) p.say(ducts);
    p.say({ ...settings, open: true });
    equal([tables, open()], [tables, 1]);
    await keys('Ctrl+z', 'Ctrl+y', 'Escape');
    equal([tables, open()], [tables, 0]);
    await click([...p.document.querySelectorAll('button')].find(each => each.textContent === asks.page.main.label));
    equal([tables, open()], [tables, 1]);
    await keys('Ctrl+z', 'Ctrl+y', 'Escape');
    equal([tables, open(), edits(p)], [tables, 0, []]);
    await press('Ctrl+z');
    equal([tables, edits(p).map(m => m.t)], [tables, ['undo']]);
  }
});

const typed = p => p.sent.filter(m => m.t === 'typed').map(m => [m.page, m.table, m.row, m.column, m.text]);
const box = p => get(p, '.table-editor:not([hidden]) input')?.value;
const place = p => { const cell = get(p, '[data-cursor]'); return [cell.closest('.table').querySelector('.table-caption').firstChild.data, cell.parentElement.dataset.row, cell.dataset.at]; };

// The user goes on typing at once, and the answer to the undo, which took a row out, comes after each of the keys in turn.
async function rowGone(table) {
  const p = await start({ ...ducts, rows: [...ducts.rows, { id: 3, texts: ['D-03', '', '', ''] }] }), names = ['P', '1', 'Tab', 'B', 'Tab', '9', 'Enter'];
  p.say({ ...sizes, rows: [1, 2, 3].map(id => ({ id, texts: ['S' + id, '600'] })) });
  for (let at = 1; at <= names.length; at++) {
    await click(get(p, '[data-row="2"] [data-at="2"]'));
    await click(get(p, '[data-row="1"] [data-at="0"]'));
    p.sent.length = 0;
    await press('Ctrl+z');
    const { edit } = edits(p)[0];
    await keys(...names.slice(0, at));
    p.say(changed({ id: table, order: [1, 2] }));
    p.say(step(edit));
    p.say({ ...go(0, ''), table, edit });
    await keys(...names.slice(at));
    equal([at, typed(p)], [at, [['ducts', 'ducts', 1, 'Mark', 'P1'], ['ducts', 'ducts', 1, 'Size', 'B'], ['ducts', 'ducts', 1, 'Length', '9']]]);
  }
}

test('An undo that takes a row out swallows no key', () => rowGone('ducts'));

test('Nor does one with its row in another table', () => rowGone('sizes'));

test('An undo with no cell gives its table the keyboard', async () => {
  const p = await openPage(600, 400), second = () => p.document.querySelectorAll('table')[1];
  p.say({ ...ducts, rows: Array.from({ length: 12 }, (_, at) => ({ id: at + 1, texts: ['D-' + at, '', '', ''] })) });
  p.say(sizes);
  get(p, 'table').focus();
  p.say({ ...go(0, ''), table: 'sizes', edit: 1 });
  const cell = second().querySelector('[data-cursor]').getBoundingClientRect(), view = get(p, '.tables').getBoundingClientRect();
  equal([p.document.activeElement === second(), cell.top >= view.top, cell.bottom <= view.bottom], [true, true, true]);
});

test('An undo from before Add leaves the keyboard there', async () => {
  const p = await start();
  await press('Ctrl+z');
  await click(get(p, '[data-kind=add]'));
  p.say(answer(2, { order: [1, 2, edits(p)[1].row] }));
  p.say({ ...go(0, ''), table: 'sizes', edit: 1 });
  equal(p.document.activeElement === get(p, 'table'), true);
  // Nor is its cell gone to where the undo opened another page.
  p.say(tableOf(50));
  p.say({ ...go(40, 'C2'), table: 'made', page: 'made', edit: 1 });
  equal(place(p), ['Made up', '1', '0']);
});

test('An undo lands on the page that it opens', async () => {
  const p = await start();
  await press('Ctrl+z');
  p.say(tableOf(50));
  p.say(step(1, { page: 'made', says: 'Back without formulas.' }));
  p.say({ ...go(40, 'C2'), table: 'made', page: 'made', edit: 1 });
  equal([p.document.querySelectorAll('table').length, place(p), p.document.activeElement.tagName, words(p)], [1, ['Made up', '40', '2'], 'TABLE', 'Back without formulas.']);
  await press('Ctrl+y');
  equal([edits(p).at(-1).t, edits(p).at(-1).page], ['redo', 'made']);
});

test('The page of an undo waits for the open cell', async () => {
  const p = await start(), shown = () => [get(p, '.side [aria-current=page]').textContent, p.document.querySelectorAll('table').length, box(p)];
  p.say(widths);
  p.say({ ...structuredClone(full), open: { ...full.open, page: 'ducts' } });
  get(p, 'table').focus();
  const [before] = shown();
  await keys('Ctrl+z', '5');
  p.say({ ...structuredClone(full), open: { ...full.open, page: 'fittings' } });
  p.say(tableOf(50));
  p.say(step(1, { page: 'made', says: 'Back without formulas.' }));
  p.say({ ...go(40, 'C2'), table: 'made', page: 'made', edit: 1 });
  // The look and a card that was asked for do not wait, nor the title bar.
  p.say({ t: 'theme', v: 1, id: 'contrast', dark: false, contrast: true, values: {} });
  p.say({ t: 'caption', v: 1, over: '', held: false, active: false, maximized: true });
  p.say({ ...widths, sidebar: { ...widths.sidebar, width: 300 } });
  equal([p.document.documentElement.dataset.theme, get(p, '.side').offsetWidth, ...shown()], ['contrast', 300, before, 2, '5']);
  await keys('0', '0');
  equal(shown(), [before, 2, '500']);
  await press('Enter');
  equal(typed(p), [['ducts', 'ducts', 1, 'Mark', '500']]);
  await until(() => p.document.querySelectorAll('table').length === 1);
  equal([shown()[0] === before, place(p), p.document.activeElement.tagName, words(p)], [false, ['Made up', '40', '2'], 'TABLE', 'Back without formulas.']);
  await keys('7', 'Enter');
  equal(typed(p).at(-1), ['made', 'made', 40, 'C2', '7']);
});

test('It waits for the next cell of a quick hand too', async () => {
  const p = await start(), later = [];
  await keys('Ctrl+z', '5');
  p.say(tableOf(50));
  // The next key comes before the next picture.
  p.requestAnimationFrame = done => later.push(done);
  const picture = () => { for (const done of later.splice(0)) done(); };
  await keys('Tab', 'B');
  picture();
  equal([p.document.querySelectorAll('table').length, box(p)], [2, 'B']);
  await press('Tab');
  picture();
  equal([p.document.querySelectorAll('table').length, typed(p).map(each => each[4])], [1, ['5', 'B']]);
});

test('Its page waits for a card over the cell too', async () => {
  const p = await start();
  await keys('Ctrl+z', '5');
  p.say(tableOf(50));
  // The card takes the keyboard, so the cell takes its text.
  p.say({ ...settings, open: true });
  equal([p.document.querySelectorAll('dialog[open]').length, typed(p)], [1, [['ducts', 'ducts', 1, 'Mark', '5']]]);
  await until(() => p.document.querySelectorAll('table').length === 1);
});

test('Its choice and a row that goes wait for the cell', async () => {
  const p = await start(tableOf(5)), rows = () => [...p.document.querySelectorAll('tr[data-row]')].map(row => Number(row.dataset.row));
  const other = { ...tableOf(2), rows: [11, 12].map(id => ({ id, texts: ['M' + id, '1', '2', '3'] })) };
  for (const [message, left] of [[changed({ order: [1, 2, 4, 5] }), [1, 2, 4, 5]], [other, [11, 12]]]) {
    await click(get(p, '[data-row="1"] [data-at="0"]'));
    p.say(tableOf(5));
    await click(get(p, '[data-row="3"] [data-at="1"]'));
    p.sent.length = 0;
    await keys('Ctrl+z', '5');
    p.say(message);
    p.say(step(edits(p)[0].edit, { page: 'made' }));
    equal([rows(), box(p)], [[1, 2, 3, 4, 5], '5']);
    await keys('0', '0', 'Enter');
    equal(typed(p), [['made', 'made', 3, 'C1', '500']]);
    await until(() => rows().length === left.length);
    equal(rows(), left);
  }
});

test('A new row says which choice it was begun in', async () => {
  const p = await start(tableOf(3)), onLine = () => get(p, '.table-new [data-cursor]')?.dataset.at;
  // The cursor stands on the new-row line as the undo makes another choice, and then a cell of it is open.
  for (const [lowest, ...text] of [[-1000], [-2000, '5', 'Enter']]) {
    p.say(tableOf(3));
    await click(get(p, '[data-row="1"] [data-at="1"]'));
    await click(get(p, '.table-new [data-at="1"]'));
    p.sent.length = 0;
    await keys('Ctrl+z', ...text.slice(0, 1));
    p.say({ ...full, page: { ...full.page, choice: { label: 'Of', chosen: String(lowest), items: [], line: [] } } });
    p.say({ ...tableOf(2), lowest });
    p.say(step(edits(p)[0].edit, { page: 'made' }));
    await keys(...text.slice(1));
    await until(() => get(p, '[data-row="3"]') === null);
    equal([lowest, onLine()], [lowest, '1']);
    await keys('6', 'Enter');
    const rows = p.sent.filter(m => m.t === 'typed').map(m => [m.text, m.row > lowest]);
    equal(rows, [...(text.length ? [['5', true]] : []), ['6', false]]);
  }
});

test('A new-row cell left empty takes a new id too', async () => {
  // The user's own choice, which comes under a cell of the line that is open and is then left with nothing in it.
  const p = await start(tableOf(3));
  await click(get(p, '.table-new [data-at="1"]'));
  await press('5');
  p.say({ ...tableOf(2), lowest: -1000 });
  equal(box(p), '5');
  await press('Escape');
  equal(get(p, '.table-new [data-cursor]').dataset.at, '1');
  await keys('6', 'Enter');
  equal(typed(p).map(([, , row, , text]) => [row < -1000, text]), [[true, '6']]);
});

test('A value shows at once under an open cell', async () => {
  const p = await start();
  await click(get(p, '[data-row="2"] [data-at="0"]'));
  await keys('Ctrl+z', '5');
  p.say(changed({ id: 'ducts', cells: [{ row: 1, at: 2, text: '77' }] }));
  p.say(step(1, { says: 'Back without formulas.' }));
  equal([get(p, '[data-row="1"] [data-at="2"]').textContent, words(p), box(p)], ['77', 'Back without formulas.', '5']);
});

test('An undo with no answer holds no later page back', async () => {
  const p = await start();
  await press('Ctrl+z');
  await keys('5', 'Enter');
  p.say(answer(2));
  await press('6');
  p.say(tableOf(50));
  equal([p.document.querySelectorAll('table').length, box(p)], [1, undefined]);
});

test('A row that a late read takes out waits too', async () => {
  const p = await start(tableOf(5)), rows = () => [...p.document.querySelectorAll('tr[data-row]')].map(row => Number(row.dataset.row));
  await press('Ctrl+z');
  p.say(step(1, { page: 'made', says: 'The change is saved.', goes: true }));
  await click(get(p, '[data-row="3"] [data-at="1"]'));
  await keys('F2', '5');
  p.say(changed({ order: [1, 2, 4, 5] }));
  p.say(step(1, { page: 'made' }));
  equal([rows(), box(p)], [[1, 2, 3, 4, 5], '3.255']);
  await press('Enter');
  equal(typed(p), [['made', 'made', 3, 'C1', '3.255']]);
  await until(() => rows().length === 4);
  // The read is done, so a row that goes by itself takes its cell with it, as before.
  await click(get(p, '[data-row="2"] [data-at="1"]'));
  await press('F2');
  p.say(changed({ order: [1, 4, 5] }));
  equal([rows(), box(p)], [[1, 4, 5], undefined]);
});

test('A late read holds back no page that the user opens', async () => {
  const p = await start();
  await press('Ctrl+z');
  p.say(step(1, { says: 'The change is saved.', goes: true }));
  await press('5');
  p.say(tableOf(50));
  equal([p.document.querySelectorAll('table').length, box(p)], [1, undefined]);
});

test('A lost answer holds nothing of the same page back', async () => {
  const p = await start(), said = () => get(p, '.page').textContent.includes('Checked');
  p.say(widths);
  p.say(structuredClone(full));
  get(p, 'table').focus();
  await keys('Ctrl+z', '5');
  const next = structuredClone(full);
  next.status = [{ id: 'checks', text: 'Checked', tone: 'neutral', opensPage: null, opensTab: null, action: null }];
  p.say(next);
  p.say(changed({ id: 'ducts', cells: [{ row: 2, at: 2, text: '77' }] }));
  equal([said(), get(p, '[data-row="2"] [data-at="2"]').textContent, box(p)], [true, '77', '5']);
  // Another choice changes what the cell stands in, so it waits.
  const items = ['One', 'Two'].map(text => ({ text, error: null })), choices = () => p.document.querySelectorAll('.page [role=radio]').length;
  p.say({ ...next, page: { ...next.page, choice: { label: 'Of', chosen: 'Two', items, line: [] } } });
  equal(choices(), 0);
  await press('Escape');
  await until(() => choices() === 2);
});

test('No undo of one project holds back another one', async () => {
  // Its last answer never comes where another project is open, nor any answer to a step that is dropped as that one opens.
  for (const first of [{ goes: true }, null]) {
    const p = await start(tableOf(5)), rows = () => [...p.document.querySelectorAll('tr[data-row]')].map(row => Number(row.dataset.row));
    p.say(structuredClone(full));
    get(p, 'table').focus();
    await press('Ctrl+z');
    if (first) p.say(step(1, { page: 'made', says: 'The change is saved.', ...first }));
    p.say({ ...structuredClone(full), open: { ...full.open, project: 'another' } });
    p.say({ ...tableOf(5), page: 'other' });
    await click(get(p, '[data-row="3"] [data-at="1"]'));
    await press('F2');
    p.say(changed({ order: [1, 2, 4, 5] }));
    equal([!!first, rows(), box(p)], [!!first, [1, 2, 4, 5], undefined]);
    // Nor once the first one is back.
    p.say(structuredClone(full));
    p.say(tableOf(5));
    await click(get(p, '[data-row="3"] [data-at="1"]'));
    await press('F2');
    p.say(changed({ order: [1, 2, 4, 5] }));
    equal([!!first, rows(), box(p)], [!!first, [1, 2, 4, 5], undefined]);
  }
});

test('One that waited and fails keeps no other back', async () => {
  const p = await start();
  expectFailures(p);
  await keys('Ctrl+z', '5');
  for (const message of [{ t: 'frame', v: 1, open: { project: 'one', page: 'two' } }, { t: 'nothing', v: 1 }, tableOf(50)]) p.say(message);
  equal(box(p), '5');
  await press('Escape');
  await until(() => p.document.querySelectorAll('table').length === 1);
  const failed = p.sent.filter(m => m.t === 'failed').map(m => m.text.includes("'nothing'"));
  equal([failed[0], failed.at(-1)], [false, true]);
});

test('Read only permits copy and undo', async () => {
  const p = await start(data({ readOnly: 'Locked.' }));
  await press('Ctrl+c');
  equal(await clipboardText(), 'D-01\r\n');
  for (const key of ['Ctrl+v', 'Ctrl+d', 'Delete', 'Ctrl+0']) {
    await press(key);
    equal(words(p), 'Locked.');
  }
  await press('Ctrl+z');
  equal(edits(p).map(m => m.t), ['undo']);
});

test('A held key pastes and fills once', async () => {
  const p = await start(data());
  await put('D-03\r\n');
  await click(get(p, '.table-new [data-at="0"]'));
  for (const key of ['Ctrl+v', 'Shift+Insert']) await press(key, { times: 5 });
  equal(details(p).map(([name, , rows]) => [name, rows]), [['paste', '-1'], ['paste', '-3']]);
  await click(get(p, '[data-row="2"] [data-at="2"]'));
  for (const key of ['Ctrl+d', 'Ctrl+0', 'Delete']) await press(key, { times: 5 });
  equal(details(p).slice(2).map(([name, , rows]) => [name, rows]), [['fill', '2'], ['clear', '2'], ['clear', '2']]);
  // Undo goes on while its key is held, as in Excel.
  await press('Ctrl+z', { times: 3 });
  equal(details(p).slice(5).map(([name]) => name), ['undo', 'undo', 'undo']);
});
