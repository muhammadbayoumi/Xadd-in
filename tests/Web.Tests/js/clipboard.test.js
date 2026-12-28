import { test, equal, press, click, clipboardText, setClipboard, mouse } from './run.js';
import { openPage } from './page.js';
import { ducts, sizes, tableOf, changed } from './tables.js';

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
