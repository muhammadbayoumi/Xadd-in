import { test, equal, until, browser, click, hold, mouse, press, type } from './run.js';
import { openPage } from './page.js';
import { ducts, sizes, tableOf, changed } from './tables.js';

const pause = () => new Promise(resolve => setTimeout(resolve, 400));
const keys = async (...names) => { for (const key of names) await press(key); };
const added = { id: -1, texts: ['D-03', 'A', '30', ''] };
const answer = (edit, fields = {}) => changed({ t: 'answer', id: 'ducts', edit, ...fields });

async function start(message = ducts) {
  const page = await openPage(800, 560), doc = page.document;
  page.say(message);
  page.say(sizes);
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const get = selector => doc.querySelector(selector);
  const line = (at = 0) => get('.table-new [data-at="' + at + '"]');
  // A slow computer can take over 300 ms between two typed letters, and then a draft of the first alone is right.
  const sent = (name = 'typed') => page.sent.filter(({ t, text }) => t === name && !(t === 'draft' && ['2', '4', '7'].includes(text)));
  const rows = () => [...doc.querySelectorAll('tr[data-row]')].map(row => Number(row.dataset.row));
  const box = () => get('.table-editor:not([hidden]) input');
  const go = (row, column = 'Mark', pageId = 'ducts') => page.say({ t: 'go', v: 1, page: pageId, table: 'ducts', row, column });
  return { page, doc, get, line, sent, rows, box, go };
}

test('Enter shows a row before its answer', async () => {
  const { page, line, get, rows } = await start();
  await click(line());
  await type('D-03');
  await press('Enter');
  equal(page.sent.filter(m => m.row === -1 && m.t !== 'draft').map(m => [m.t, m.here ?? m.text]), [['select', true], ['typed', 'D-03']]);
  equal([rows(), get('[data-row="-1"] span').textContent, line().hasAttribute('data-cursor')], [[1, 2, -1], 'D-03', true]);
});

test('Three values go to the same row at once', async () => {
  const { page, line, sent, rows } = await start();
  await click(line());
  await type('D-03');
  await keys('Tab', 'A', 'Tab', '3', '0', 'Enter');
  equal(sent().map(m => [m.row, m.text]), [[-1, 'D-03'], [-1, 'A'], [-1, '30']]);
  for (const edit of [1, 2, 3]) page.say(answer(edit, { order: [1, 2, -1] }));
  equal(rows(), [1, 2, -1]);
});

test('A read keeps local rows until first shown', async () => {
  const { page, line, rows, sent } = await start();
  await click(line());
  await keys('a', 'Enter', 'b', 'Enter');
  page.say(changed({ id: 'ducts', order: [2, 1] }));
  equal(rows(), [2, 1, -1, -3]);
  page.say(ducts);
  equal(rows(), [1, 2, -1, -3]);
  page.say(answer(1, { order: [1, -1, 2] }));
  equal(rows(), [1, -1, 2, -3]);
  page.say(answer(2, { order: [1, -3, -1, 2] }));
  equal(rows(), [1, -3, -1, 2]);
  await click(page.document.querySelector('[data-row="-1"] [data-at="2"]'));
  await press('7');
  page.say(changed({ id: 'ducts', order: [1, 2, -3] }));
  equal([rows(), sent().at(-1).text], [[1, 2, -3], '7']);
});

test('An answer and a table leave the caret alone', async () => {
  const { page, line, doc, box } = await start();
  await click(line());
  await keys('D', 'Tab', 'A', 'Tab', '4', '2', 'ArrowLeft');
  const input = box();
  page.say(answer(1, { order: [1, 2, -1] }));
  page.say({ ...ducts, last: 1, rows: [...ducts.rows, added] });
  equal([box() === input, doc.activeElement === input, input?.value, input?.selectionStart], [true, true, '42', 1]);
});

test('Blank and refused first texts are explained', async () => {
  const { page, line, rows, get } = await start();
  await click(line());
  await keys(' ', 'Enter');
  page.say(answer(1));
  equal([rows(), get('.table-words').textContent.trim()], [[1, 2], 'The first value was blank, so no row was added.']);
  await keys('x', 'Enter');
  page.say(answer(2, { state: 'refused', reason: 'Unavailable.' }));
  equal([rows(), get('.table-words').textContent.includes('x'), get('.table-words').textContent.includes('Unavailable.')], [[1, 2], true, true]);
});

test('An empty box closes even a sent draft', async () => {
  const { doc, line, sent } = await start();
  await click(line());
  await keys('F2', 'Enter', 'F2');
  for (const [what, text] of [['insertText', 'x'], ['delete', '']]) doc.execCommand(what, false, text);
  await keys('Enter', 'x');
  await pause();
  await keys('Backspace', 'Enter');
  equal([sent(), sent('draft').map(m => [m.open, m.text])], [[], [[true, 'x'], [false, '']]]);
});

test('Restart reserves the line of the draft', async () => {
  const { box, sent, line } = await start({ ...ducts, lowest: -1, draft: { row: -1, at: 0, text: 'P' } });
  equal([box()?.value, line().hasAttribute('data-cursor'), sent('select').find(m => m.table === 'sizes')?.row], ['P', true, -2]);
  await press('Enter');
  equal(sent()[0].row, -1);
});

test('The last draft goes ahead of a new page', async () => {
  const { page, get, sent } = await start();
  await click(get('[data-at="2"]'));
  await type('42');
  await pause();
  await press('1');
  page.say(tableOf(2));
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  equal([sent(), sent('draft').map(m => m.text)], [[], ['42', '421']]);
  equal(page.sent.findIndex(m => m.text === '421') < page.sent.findIndex(m => m.page === 'made'), true);
});

test('The empty line offers a list', async () => {
  const { line, get, box } = await start();
  await click(line(1));
  equal(!!line(1).querySelector('button'), true);
  await press('F4');
  equal([box()?.value, !!get('[role=listbox]')], ['', true]);
});

test('Add takes typing before the session moves', async () => {
  const { page, get, doc, box } = await start();
  await click(get('[data-at="2"]'));
  await type('42');
  await click(get('[data-kind=add]'));
  equal(page.sent.filter(m => ['typed', 'add'].includes(m.t)).map(m => m.text ?? m.t), ['42', 'add']);
  const [{ row, edit }] = page.sent.filter(m => m.t === 'add');
  page.say(answer(edit, { order: [1, 2, row] }));
  equal([!!get(`[data-row="${row}"] [data-cursor][data-at="0"]`), doc.activeElement === get('table')], [true, true]);
  await type('D-04');
  equal(box()?.value, 'D-04');
});

test('Go waits and yields to a click', async () => {
  const { get, go, box, line } = await start();
  await click(get('[data-at="2"]'));
  await type('42');
  go(2);
  go(0);
  equal(box()?.value, '42');
  await press('Enter');
  equal(line().hasAttribute('data-cursor'), true);
  await press('P');
  go(2);
  await click(get('[data-row="1"] [data-at="1"]'));
  go(2, 'Mark', 'other');
  equal(!!get('[data-row="1"] [data-cursor][data-at="1"]'), true);
});

test('Add off keeps the latest creation draft', async () => {
  const { page, line, get, box, sent } = await start();
  await click(line());
  await type('42');
  await pause();
  await press('1');
  page.say({ ...ducts, head: { ...ducts.head, addOff: 'Locked.', newRow: undefined } });
  const add = get('[data-kind=add]');
  equal([add?.ariaDisabled, add?.ariaDescription, box(), get('.table:first-child .table-new')], ['true', 'Locked.', null, null]);
  equal([sent(), sent('draft').map(m => m.text), get('.table-words').textContent], [[], ['42', '421'], '421\nLocked.']);
  page.say({ ...ducts, lowest: -1, draft: { row: -1, at: 0, text: '421' } });
  equal(box()?.value, '421');
});

test('Read only explains keys and second presses', async () => {
  const { get, box } = await start({ ...ducts, head: { ...ducts.head, readOnly: 'Locked.' } });
  const cell = get('[data-at="1"]');
  await click(cell);
  for (const key of ['x', 'F2', 'F4', '']) {
    if (key) await press(key);
    else await click(cell);
    equal([box(), get('.table-words').textContent], [null, 'Locked.']);
  }
});

test('Focus reports entry and departure once', async () => {
  const { doc, get, sent } = await start();
  for (const grid of doc.querySelectorAll('table')) grid.focus();
  get('[data-kind=add]')?.focus();
  equal(sent('select').map(m => [m.table, m.here]), [['ducts', false], ['sizes', false], ['ducts', true], ['ducts', false], ['sizes', true], ['sizes', false]]);
});

test('An older refusal leaves the newer Length', async () => {
  const { line, page, get, sent } = await start();
  await click(line(2));
  await keys('x', 'Enter', 'ArrowUp', '3', '0', 'Enter');
  page.say(answer(1, { order: [1, 2, -1], state: 'refused', reason: 'Enter a number.',
    cells: [{ row: -1, at: 2, text: 'x', state: 'refused', reason: 'Enter a number.' }] }));
  equal([sent().map(m => m.row), get('[data-row="-1"] [data-at="2"]').textContent], [[-1, -1], '30']);
});

test('A changed box alone keeps an absent row', async () => {
  const { line, page, rows, box, get } = await start();
  await click(line());
  await keys('x', 'Tab', 'A');
  page.say(answer(1, { state: 'refused', reason: 'Unavailable.' }));
  page.say({ ...ducts, last: 1 });
  equal([rows(), box()?.value], [[1, 2, -1], 'A']);
  await press('Escape');
  equal([rows(), get('.table-words').textContent], [[1, 2], 'x\nUnavailable.']);
});

test('A whole table acknowledges blank first text', async () => {
  const { line, page, rows, get } = await start();
  await click(line());
  await keys(' ', 'Enter');
  page.say({ ...ducts, last: 1 });
  equal([rows(), get('.table-words').textContent.trim()], [[1, 2], 'The first value was blank, so no row was added.']);
});

test('A single picture still sends select first', async () => {
  const { page, get, sent } = await start();
  await click(get('[data-row="2"] [data-at="0"]'));
  page.addEventListener('keydown', event => {
    if (event.key !== 'ArrowDown') return;
    const key = key => page.document.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key, bubbles: true }));
    key('F2');
    const input = get('.table-editor input');
    input.value = 'D-03';
    input.dispatchEvent(new page.InputEvent('input', { inputType: 'insertText' }));
    key('Enter');
  });
  await press('ArrowDown');
  equal(page.sent.slice(0, page.sent.indexOf(sent()[0]) + 1).slice(-2).map(m => [m.t, m.row]), [['select', -1], ['typed', -1]]);
});

test('Go closes an untouched list and checks the cell', async () => {
  const { line, get, go, box, sent } = await start();
  await click(line(1));
  await press('F4');
  go(2, 'Length');
  go(99);
  go(1, 'Missing');
  equal([box(), !!get('.list:popover-open'), !!get('[data-row="2"] [data-cursor][data-at="2"]'), sent()], [null, false, true, []]);
});

// Add, then the keys of a pile, with the window's answer held until so many of them have come (#2565).
// The made-up table in the place of Ducts, whose page has Duct sizes too.
const wide = (count, columns) => ({ ...tableOf(count, columns), page: 'ducts', tables: ['ducts', 'sizes'], id: 'ducts' });
const pile = [...'P-01', 'Tab', ...'P1', 'Tab', ...'10', 'Tab', ...'20', 'Tab', ...'-2', 'Tab', ...'-9', 'Tab', 'Tab', ...'PC1', 'Enter'];

async function heldKeys(from, to) {
  const typed = [['C0', 'P-01'], ['C1', 'P1'], ['C2', '10'], ['C3', '20'], ['C4', '-2'], ['C5', '-9'], ['C7', 'PC1']];
  for (let held = from; held <= to; held++) {
    const { page, sent, rows, get } = await start(wide(2, 8));
    await click(get('[data-kind=add]'));
    const [{ row, edit }] = sent('add');
    equal([held, rows(), get('[data-cursor]').dataset.at, page.document.activeElement === get('.table-grid')], [held, [1, 2, row], '0', true]);
    await keys(...pile.slice(0, held));
    const say = (message) => page.say(changed({ t: 'answer', id: 'ducts', edit: message.edit, order: [1, 2, row], ...(message.t === 'add' && { cells: [{ row, at: 6, text: '0.50' }] }) }));
    let told = 0;
    const answerAll = () => { for (const each of page.sent.filter(({ t }) => t === 'add' || t === 'typed').slice(told)) { told++; say(each); } };
    answerAll();
    await keys(...pile.slice(held));
    answerAll();
    equal([held, sent().map((each) => [each.row === row, each.column, each.text]).map(([own, column, text]) => (own ? [column, text] : 'another row'))], [held, typed]);
    equal([held, edit < sent()[0].edit, rows(), get(`[data-row="${row}"] [data-at="6"]`).textContent], [held, true, [1, 2, row], '0.50']);
  }
}

test('Keys before the answer: 0 to 5 of 25', () => heldKeys(0, 5));

test('Keys before the answer: 6 to 12 of 25', () => heldKeys(6, 12));

test('Keys before the answer: 13 to 19 of 25', () => heldKeys(13, 19));

test('Keys before the answer: 20 to 25 of 25', () => heldKeys(20, 25));

test('Keys typed before undo or a paste answers stay', async () => {
  const { get, sent, go, page } = await start();
  await click(get('[data-row="1"] [data-at="2"]'));
  await press('Ctrl+z');
  await press('4');
  // The answer would send the cursor to what changed. It waits for the open cell, and a value typed there keeps the cursor (#2602).
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 2, column: 'Mark', edit: sent('undo')[0].edit });
  await keys('2', 'Enter');
  equal([sent('undo').length, sent().map(({ row, column, text }) => [row, column, text]), !!get('[data-row="2"] [data-cursor][data-at="2"]')], [1, [[1, 'Length', '42']], true]);
  // A paste on the new-row line leaves the cursor on a line of its own.
  await click(get('.table-new [data-at="0"]'));
  await press('Ctrl+v');
  await keys('b', 'Enter');
  const pasted = Number(sent('paste')[0].rows);
  page.say(answer(sent('paste')[0].edit, { order: [1, 2, pasted], cells: [0, 1, 2, 3].map((at) => ({ row: pasted, at, text: 'p' })) }));
  equal([pasted < 0, sent().at(-1).text, sent().at(-1).row < pasted], [true, 'b', true]);
});

// Ctrl+Z or Ctrl+Y with an answer that is late, and what the user does before it comes (#2602).
async function late(key, before, after) {
  const { get, sent, page } = await start(), name = key === 'Ctrl+z' ? 'undo' : 'redo';
  await click(get('[data-row="1"] [data-at="0"]'));
  await press(key);
  await keys(...before);
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 2, column: 'Length', edit: sent(name)[0].edit });
  await keys(...after);
  const cursor = get('[data-cursor]');
  return [sent().map(({ row, column, text }) => [row, column, text]), [cursor.parentElement.dataset.row, cursor.dataset.at]];
}

test('A late undo leaves who typed a value since', async () => {
  for (const key of ['Ctrl+z', 'Ctrl+y']) {
    const typed = [[1, 'Mark', '5'], [1, 'Size', 'B']];
    // The answer comes while the first cell is open, right after it was left, and in the second one.
    equal([key, 1, ...(await late(key, ['5'], ['Tab', 'B', 'Tab']))], [key, 1, typed, ['1', '2']]);
    equal([key, 2, ...(await late(key, ['5', 'Tab'], ['B', 'Tab']))], [key, 2, typed, ['1', '2']]);
    equal([key, 3, ...(await late(key, ['5', 'Tab', 'B'], ['Tab']))], [key, 3, typed, ['1', '2']]);
  }
});

test('A late undo still leads who typed no value', async () => {
  for (const key of ['Ctrl+z', 'Ctrl+y']) {
    equal([key, ...(await late(key, [], []))], [key, [], ['2', '2']]);
    equal([key, ...(await late(key, ['F2'], ['Escape']))], [key, [], ['2', '2']]);
    equal([key, ...(await late(key, ['5'], ['Escape']))], [key, [], ['2', '2']]);
  }
});

// Two tables, the upper one with a text open on its new-row line: the press takes it, and the lower table goes down by its row (#2595).
async function above(lower = sizes) {
  const page = await openPage(800, 560), doc = page.document;
  page.say(ducts);
  page.say(lower);
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const [upper, under] = doc.querySelectorAll('.table'), sent = (name) => page.sent.filter(({ t }) => t === name);
  await click(upper.querySelector('.table-new [data-at="0"]'));
  await keys('P', '9');
  return { page, doc, upper, under, sent };
}

test('A press on the lower Add outlives a new row above', async () => {
  const { doc, upper, under, sent } = await above(), add = under.querySelector('[data-kind=add]'), before = add.getBoundingClientRect().top;
  await click(add);
  equal([sent('typed').map(({ table, text }) => [table, text]), sent('add').map(({ table }) => table), Math.round(add.getBoundingClientRect().top - before)], [[['ducts', 'P9']], ['sizes'], 34]);
  await keys('Z', 'Tab', '9', 'Enter');
  const { row } = sent('add')[0];
  equal(sent('typed').slice(1).map((each) => [each.table, each.row === row, each.column, each.text]), [['sizes', true, 'Size', 'Z'], ['sizes', true, 'Width', '9']]);
  equal([upper.contains(doc.activeElement), sent('add').length], [false, 1]);
});

test('A press on a lower bin outlives a new row above', async () => {
  const { under, sent } = await above({ ...sizes, head: { ...sizes.head, deletes: true, keys: [0] }, rows: [{ id: 1, texts: ['A', '600'] }, { id: 2, texts: ['B', '400'] }] });
  await click(under.querySelector('[data-row="2"] .table-action button'));
  equal(sent('delete').map(({ table, rows }) => [table, rows]), [['sizes', '2']]);
});

test('A press on a lower cell outlives a new row above', async () => {
  const { under, sent } = await above({ ...sizes, rows: [{ id: 1, texts: ['A', '600'] }, { id: 2, texts: ['B', '400'] }] });
  await click(under.querySelector('[data-row="2"] [data-at="1"]'));
  equal([sent('typed').length, under.querySelectorAll('[aria-selected="true"]').length, !!under.querySelector('[data-row="2"] [data-cursor][data-at="1"]')], [1, 1, true]);
});

test('A press that leaves the lower Add adds nothing', async () => {
  const { under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect();
  await mouse('mousePressed', left + 10, top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', left - 200, top + 10, { button: 'left', buttons: 1 });
  await mouse('mouseReleased', left - 200, top + 10, { button: 'left', clickCount: 1 });
  equal([sent('typed').length, sent('add').length], [1, 0]);
});

test('A press on a lower arrow outlives a new row above', async () => {
  const [size, width] = sizes.head.columns, head = { ...sizes.head, columns: [{ ...size, list: ['A', 'B'] }, width] };
  const { doc, under, sent } = await above({ ...sizes, head, rows: [{ id: 1, texts: ['A', '600'] }] });
  await click(under.querySelector('.dropdown-chevron'));
  equal([sent('typed').length, !!doc.querySelector('.list:popover-open')], [1, true]);
  await keys('ArrowDown', 'Enter');
  equal(sent('typed').map(({ table, column, text }) => [table, column, text]), [['ducts', 'Mark', 'P9'], ['sizes', 'Size', 'B']]);
});

test('A lower Add takes the left button and while shown', async () => {
  for (const button of ['right', 'left']) {
    const { page, under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect(), { add, ...head } = sizes.head;
    await mouse('mousePressed', left + 10, top + 10, { button, clickCount: 1 });
    if (button === 'left') page.say({ ...sizes, head });
    await mouse('mouseReleased', left + 10, top + 10, { button, clickCount: 1 });
    equal([button, sent('typed').length, sent('add').length], [button, 1, 0]);
  }
});

test('A late undo leaves who typed in the other table', async () => {
  for (const before of [['7'], ['7', 'Enter']]) {
    const page = await openPage(800, 560), doc = page.document, typed = () => page.sent.filter(({ t }) => t === 'typed');
    page.say(ducts);
    page.say({ ...sizes, rows: [{ id: 1, texts: ['A', '600'] }, { id: 2, texts: ['B', '400'] }] });
    await new Promise(resolve => page.requestAnimationFrame(resolve));
    const [upper, under] = doc.querySelectorAll('.table');
    await click(upper.querySelector('[data-row="1"] [data-at="0"]'));
    await press('Ctrl+z');
    await click(under.querySelector('[data-row="1"] [data-at="1"]'));
    await keys(...before);
    page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 2, column: 'Length', edit: page.sent.find(({ t }) => t === 'undo').edit });
    await keys(...(before.length === 1 ? ['Enter'] : []), '8', 'Enter');
    equal([before.length, typed().map(({ table, row, column, text }) => [table, row, column, text])], [before.length, [['sizes', 1, 'Width', '7'], ['sizes', 2, 'Width', '8']]]);
  }
});

test('An undo with no cell leaves an open cell its key', async () => {
  const { get, sent, page } = await start();
  await click(get('[data-row="1"] [data-at="0"]'));
  await keys('Ctrl+z', 'F2');
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 0, column: '', edit: sent('undo')[0].edit });
  await keys('Tab', 'B', 'Enter');
  equal(sent().map(({ row, column, text }) => [row, column, text]), [[1, 'Size', 'B']]);
});

test('A shaky press on a lower cell stays on it', async () => {
  const { under, sent } = await above({ ...sizes, rows: [{ id: 1, texts: ['A', '600'] }, { id: 2, texts: ['B', '400'] }] });
  const { left, top } = under.querySelector('[data-row="2"] [data-at="1"]').getBoundingClientRect();
  await mouse('mousePressed', left + 20, top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', left + 28, top + 16, { button: 'left', buttons: 1 });
  await mouse('mouseReleased', left + 28, top + 16, { button: 'left', clickCount: 1 });
  await keys('7', 'Enter');
  equal([under.querySelectorAll('[aria-selected="true"]').length, sent('typed').slice(1).map(({ row, column, text }) => [row, column, text])], [1, [[2, 'Width', '7']]]);
});

test('A drag from a half-hidden row takes more rows', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(200));
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const card = doc.querySelector('.table-card'), end = card.getBoundingClientRect().top + card.clientTop + card.clientHeight;
  const tops = () => [...doc.querySelectorAll('[data-row] [data-at="1"]')].map(cell => cell.getBoundingClientRect());
  const drawn = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  card.scrollTop = 680;
  await drawn();
  const cut = tops().find(({ top, bottom }) => top < end && bottom >= end);
  card.scrollTop += cut.top + 14 - end;
  await drawn();
  const { left, top, bottom } = tops().find(each => each.top < end && each.bottom >= end);
  equal([Math.round(end - top), bottom > end + 12], [14, true]);
  await mouse('mousePressed', left + 20, end - 4, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', left + 20, end + 8, { button: 'left', buttons: 1 });
  await until(() => doc.querySelectorAll('[aria-selected="true"]').length > 2);
  await mouse('mouseReleased', left + 20, end + 8, { button: 'left', clickCount: 1 });
});

test('A double press on the lower Add adds one row', async () => {
  const { under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect();
  for (const clickCount of [1, 2]) {
    await mouse('mousePressed', left + 10, top + 10, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', left + 10, top + 10, { button: 'left', clickCount });
  }
  await keys('Z', 'Enter');
  equal([sent('add').length, sent('typed').map(({ table, text }) => [table, text])], [1, [['ducts', 'P9'], ['sizes', 'Z']]]);
});

test('A lower Add covered since the press adds nothing', async () => {
  const { doc, under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect();
  await mouse('mousePressed', left + 10, top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  const cover = doc.body.appendChild(doc.createElement('div'));
  cover.style.cssText = 'position: fixed; inset: 0; z-index: 9999;';
  await mouse('mouseReleased', left + 10, top + 10, { button: 'left', clickCount: 1 });
  equal([sent('typed').length, sent('add').length], [1, 0]);
});

test('A press that the wheel moves deletes nothing', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(200, 4, { head: { deletes: true, keys: [0] } }));
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const bin = doc.querySelector('[data-row="10"] .table-action button'), { left, top } = bin.getBoundingClientRect(), x = left + 8, y = top + 8;
  await mouse('mouseMoved', x, y);
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseWheel', x, y, { button: 'left', buttons: 1, deltaX: 0, deltaY: 102 });
  await until(() => bin.getBoundingClientRect().top <= top - 68);
  equal(bin.isConnected, true);
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  equal(page.sent.filter(({ t }) => t === 'delete'), []);
});

test('A double press on a lower cell stays on it', async () => {
  const { under, sent } = await above({ ...sizes, rows: [{ id: 1, texts: ['A', '600'] }, { id: 2, texts: ['B', '400'] }] });
  const { left, top } = under.querySelector('[data-row="2"] [data-at="1"]').getBoundingClientRect();
  // At its edge the hand can let go just outside the cell.
  for (const [clickCount, end] of [[1, top - 1], [2, top + 1]]) {
    await mouse('mousePressed', left + 20, top + 1, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', left + 20, end, { button: 'left', clickCount });
  }
  await keys('7', 'Enter');
  equal(sent('typed').slice(1).map(({ row, column, text }) => [row, column, text]), [[2, 'Width', '7']]);
});

test('A press on the lower Add outlives Shift', async () => {
  const { under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect();
  await mouse('mousePressed', left + 10, top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await hold('Shift', async () => {});
  await mouse('mouseReleased', left + 10, top + 10, { button: 'left', clickCount: 1 });
  equal(sent('add').length, 1);
});

test('Page Down cancels a press on the lower Add', async () => {
  const { under, sent } = await above(), { left, top } = under.querySelector('[data-kind=add]').getBoundingClientRect();
  await mouse('mousePressed', left + 10, top + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await press('PageDown');
  await mouse('mouseReleased', left + 10, top + 10, { button: 'left', clickCount: 1 });
  equal(sent('add').length, 0);
});

test('The wheel grows a block under a still press', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(200, 4));
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const card = doc.querySelector('.table-card'), picked = () => [...doc.querySelectorAll('td[data-picked]')].map(cell => Number(cell.parentElement.dataset.row));
  const { left, top } = doc.querySelector('[data-row="7"] [data-at="1"]').getBoundingClientRect(), x = left + 20, y = top + 17;
  await mouse('mouseMoved', x, y);
  await mouse('mouseWheel', x, y, { deltaX: 0, deltaY: 204 });
  await until(() => card.scrollTop === 204);
  equal(picked(), []);
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseWheel', x, y, { button: 'left', buttons: 1, deltaX: 0, deltaY: 102 });
  await until(() => card.scrollTop === 306);
  await until(() => picked().length === 4);
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  equal(picked(), [13, 14, 15, 16]);

  // Let go outside the window on a second drag. The view must stop following the pointer.
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseWheel', x, y, { button: 'left', buttons: 1, deltaX: 0, deltaY: 102 });
  await until(() => picked().length === 4);
  await mouse('mouseMoved', x, 580, { button: 'left', buttons: 1 });
  await until(() => card.scrollTop > 408);
  await mouse('mouseReleased', x, 580, { button: 'left', clickCount: 1 });
  const end = card.scrollTop;
  await new Promise(resolve => setTimeout(resolve, 150));
  equal(card.scrollTop, end);
});

test('A wheel that ends before the press starts no block', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(200, 4));
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  const card = doc.querySelector('.table-card'), { left, top } = doc.querySelector('[data-row="7"] [data-at="1"]').getBoundingClientRect(), x = left + 20, y = top + 17;
  await mouse('mouseMoved', x, y);
  // The view still glides from the last turn of the wheel when the button goes down.
  card.scrollTo({ top: 340, behavior: 'smooth' });
  await until(() => card.scrollTop > 0);
  let pressed;
  doc.addEventListener('mousedown', ({ target }) => { pressed = Number(target.closest('tr').dataset.row); }, { capture: true, once: true });
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await until(() => card.scrollTop === 340 || doc.querySelectorAll('td[data-picked]').length > 1);
  await new Promise(resolve => setTimeout(resolve, 150));
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  await keys('7', 'Enter');
  equal([doc.querySelectorAll('td[data-picked]').length, page.sent.filter(({ t }) => t === 'typed').map(({ row }) => row)], [0, [pressed]]);
});

test('A drag from a cell cut on any side takes more', async () => {
  for (const [side, dx, dy] of [['left', -20, 0], ['right', 20, 0], ['top', 0, -14]]) {
    const page = await openPage(800, 560), doc = page.document, drawn = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
    page.say(tableOf(200, 30, { head: { deletes: true } }));
    await drawn();
    const card = doc.querySelector('.table-card'), cursor = () => doc.querySelector('td[data-cursor]');
    const cell = (row, at) => doc.querySelector(`[data-row="${row}"] [data-at="${at}"]`).getBoundingClientRect(), bin = () => doc.querySelector('[data-row] .table-action').getBoundingClientRect();
    if (side === 'left') card.scrollLeft = cell(8, 4).right - cell(8, 0).right - 16;
    if (side === 'right') card.scrollLeft = cell(8, 14).left + 16 - bin().left;
    if (side === 'top') card.scrollTop = 34 * 7 + 20;
    await drawn();
    // Pressed in the 14 to 16 px in sight, and dragged past their edge by less than what is hidden there.
    const { left, right, top, bottom } = cell(8, side === 'left' ? 4 : side === 'right' ? 14 : 1);
    const x = side === 'left' ? right - 10 : side === 'right' ? left + 10 : left + 20, y = side === 'top' ? bottom - 6 : top + 17;
    equal([side, doc.elementFromPoint(x, y).closest('td').dataset.at], [side, side === 'left' ? '4' : side === 'right' ? '14' : '1']);
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
    await mouse('mouseMoved', x + dx, y + dy, { button: 'left', buttons: 1 });
    await until(() => side === 'top' ? Number(cursor().parentElement.dataset.row) < 8 : side === 'left' ? cursor().dataset.at === '0' : Number(cursor().dataset.at) > 14);
    await mouse('mouseReleased', x + dx, y + dy, { button: 'left', clickCount: 1 });
  }
});

test('A drag from under the head takes more rows', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(200));
  const drawn = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  await drawn();
  const card = doc.querySelector('.table-card'), under = () => doc.querySelector('.table-grid th').getBoundingClientRect().bottom;
  card.scrollTop = 34 * 20 + 20;
  await drawn();
  const cell = [...doc.querySelectorAll('[data-row] [data-at="1"]')].map(each => each.getBoundingClientRect()).find(({ top, bottom }) => top < under() && bottom > under());
  equal(Math.round(cell.bottom - under()), 14);
  const x = cell.left + 20, y = under() + 4;
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', x, y - 12, { button: 'left', buttons: 1 });
  await until(() => doc.querySelectorAll('[aria-selected="true"]').length > 2);
  await mouse('mouseReleased', x, y - 12, { button: 'left', clickCount: 1 });
});

test('A drag from under the first column takes more', async () => {
  const page = await openPage(800, 560), doc = page.document;
  page.say(tableOf(20, 20));
  const drawn = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  await drawn();
  const card = doc.querySelector('.table-card'), place = at => doc.querySelector(`[data-row="3"] [data-at="${at}"]`).getBoundingClientRect();
  card.scrollLeft = place(1).left - place(0).right + 30;
  await drawn();
  equal(Math.round(place(0).right - place(1).left), 30);
  const x = place(0).right + 6, y = place(1).top + 10;
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', x - 14, y, { button: 'left', buttons: 1 });
  await until(() => doc.querySelectorAll('[data-picked]').length === 2);
  await mouse('mouseReleased', x - 14, y, { button: 'left', clickCount: 1 });
});

test('Two presses on Add make two rows with their keys', async () => {
  const { sent, rows, get, page } = await start();
  for (const mark of ['a', 'b']) {
    await click(get('[data-kind=add]'));
    await keys(mark, 'Enter');
  }
  const [first, second] = sent('add');
  equal([sent().map(({ row, text }) => [row, text]), rows(), first.edit < sent()[0].edit], [[[first.row, 'a'], [second.row, 'b']], [1, 2, first.row, second.row], true]);
  // A whole table that has both takes them over.
  page.say({ ...ducts, last: sent()[1].edit, lowest: second.row, rows: [...ducts.rows, { id: first.row, texts: ['a', '', '', ''] }, { id: second.row, texts: ['b', '', '', ''] }] });
  equal(rows(), [1, 2, first.row, second.row]);
});

test('A refused Add says why and keeps the typed text', async () => {
  const { sent, rows, get, page } = await start();
  const words = () => get('.table-words').textContent, add = async () => { await click(get('[data-kind=add]')); return sent('add').at(-1); };
  const empty = await add();
  page.say(answer(empty.edit, { state: 'refused', reason: 'Locked.' }));
  equal([rows(), words()], [[1, 2], 'Locked.']);
  const { edit } = await add();
  await keys('D', '9', 'Enter');
  page.say(answer(edit, { state: 'refused', reason: 'Locked.' }));
  equal(rows().length, 3);
  page.say(answer(sent().at(-1).edit, { state: 'refused', reason: 'Locked.' }));
  equal([rows(), words().includes('D9'), words().includes('Locked.')], [[1, 2], true, true]);
  // Taken with nothing typed, it is no blank first value.
  const taken = await add();
  page.say(answer(taken.edit, { order: [1, 2, taken.row] }));
  equal([rows(), words()], [[1, 2, taken.row], 'New, not saved yet']);
  // Where Add goes off meanwhile, the window tells the whole table and its reason.
  for (const text of ['', 'D7']) {
    page.say({ ...ducts, last: 90 });
    const off = await add();
    await keys(...text, ...(text ? ['Enter'] : []));
    page.say({ ...ducts, last: 100 + off.edit, head: { ...ducts.head, addOff: 'The project is read-only.' } });
    equal([text, rows(), words().includes(text), words().includes('The project is read-only.'), words().includes('blank')], [text, [1, 2], true, true, false]);
  }
});

test('A late undo does not take the cursor off Add', async () => {
  const { get, sent, go, page } = await start();
  await click(get('[data-row="1"] [data-at="2"]'));
  await press('Ctrl+z');
  await click(get('[data-kind=add]'));
  await press('D');
  // The answer to undo comes first, and its go was sent before the window heard of Add.
  go(2, 'Length');
  await keys('7', 'Tab', 'A', 'Enter');
  const [{ row, edit }] = sent('add');
  equal(sent().map((each) => [each.row === row, each.column, each.text]), [[true, 'Mark', 'D7'], [true, 'Size', 'A']]);
  // Once Add is answered, a go is newer than it.
  page.say(answer(edit, { order: [1, 2, row] }));
  go(2, 'Length');
  equal(!!get('[data-row="2"] [data-cursor][data-at="2"]'), true);
  // But the undo that was pressed before it can also be answered after it, where Excel is long in reading.
  await click(get(`[data-row="${row}"] [data-at="2"]`));
  await press('5');
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 1, column: 'Mark', edit: edit - 1 });
  await keys('0', 'Enter');
  equal([sent().at(-1).row === row, sent().at(-1).text, !!get('[data-row="1"] [data-cursor]')], [true, '50', false]);
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 1, column: 'Mark', edit: 99 });
  equal(!!get('[data-row="1"] [data-cursor]'), true);
});

test('A go waits for Add in any table', async () => {
  const { doc, sent, go } = await start();
  await click([...doc.querySelectorAll('[data-kind=add]')].at(-1));
  const [{ row, table }] = sent('add');
  // A place in the other table, asked for before the press.
  go(2);
  await keys('Z', 'Enter');
  equal([table, sent().map((each) => [each.table, each.row === row, each.text])], ['sizes', [['sizes', true, 'Z']]]);
});

test('An undo before the last of two Adds is old', async () => {
  const { page, get, sent } = await start();
  const add = async (...before) => {
    await click(get('[data-kind=add]'));
    const { row, edit } = sent('add').at(-1);
    page.say(answer(edit, { order: [1, 2, ...before, row] }));
    return row;
  };
  const first = await add();
  await press('Ctrl+z');
  const second = await add(first);
  // Excel was long in reading: the undo's place comes after the answer to the second Add.
  page.say({ t: 'go', v: 1, page: 'ducts', table: 'ducts', row: 1, column: 'Mark', edit: sent('undo')[0].edit });
  await keys('Z', 'Enter');
  equal(sent().map(({ row, text }) => [row === second, text]), [[true, 'Z']]);
});

test('Each refused row of Add keeps its text in sight', async () => {
  for (const whole of [false, true]) {
    const { get, sent, page, rows } = await start();
    for (const mark of ['a', 'b']) {
      await click(get('[data-kind=add]'));
      await keys(mark, '9', 'Enter');
    }
    const all = page.sent.filter(({ t }) => t === 'add' || t === 'typed');
    if (whole) page.say({ ...ducts, last: all.at(-1).edit, head: { ...ducts.head, addOff: 'Locked.' } });
    else for (const { edit } of all) page.say(answer(edit, { state: 'refused', reason: 'Locked.' }));
    const words = get('.table-words').textContent;
    equal([whole, rows(), words.includes('a9'), words.includes('b9'), words.includes('Locked.')], [whole, [1, 2], true, true, true]);
    await press('ArrowUp');
    equal([whole, get('.table-words').textContent.includes('a9')], [whole, false]);
    // What was dismissed does not come back with the next one.
    if (whole) page.say({ ...ducts, last: all.at(-1).edit });
    await click(get('[data-kind=add]'));
    page.say(answer(sent('add')[2].edit, { state: 'refused', reason: 'Busy.' }));
    equal([whole, get('.table-words').textContent], [whole, 'Busy.']);
  }
});

test('A refused text outlives keys in the next new row', async () => {
  const { get, sent, page, box } = await start(), words = () => get('.table-words').textContent;
  await click(get('[data-kind=add]'));
  await keys('a', '9', 'Enter');
  await click(get('[data-kind=add]'));
  await keys('b', '9');
  // The user is typing as the refusals come.
  for (const { edit } of page.sent.filter(({ t }) => t === 'add' || t === 'typed')) page.say(answer(edit, { state: 'refused', reason: 'Locked.' }));
  equal([words().includes('a9'), box().value], [true, 'b9']);
  await press('0');
  equal([words().includes('a9'), box().value], [true, 'b90']);
  await press('Enter');
  page.say(answer(sent().at(-1).edit, { state: 'refused', reason: 'Locked.' }));
  equal([words().includes('a9'), words().includes('b90')], [true, true]);
  await press('ArrowUp');
  equal(words().includes('a9'), false);
});

test('Words of an empty new row are no blank value', async () => {
  const { get, sent, page, rows } = await start();
  await click(get('[data-kind=add]'));
  // A table that lost the row without a word of why.
  page.say({ ...ducts, last: sent('add')[0].edit });
  equal([rows(), get('.table-words').textContent.includes('blank')], [[1, 2], false]);
});

test('A table before the answer leaves the new row as is', async () => {
  const { get, sent, page } = await start({ ...ducts, head: { ...ducts.head, deletes: true, keys: [0] } });
  for (let each = 0; each < 2; each++) await click(get('[data-kind=add]'));
  const [first, second] = sent('add'), row = () => get(`[data-row="${second.row}"]`);
  page.say({ ...ducts, head: { ...ducts.head, deletes: true, keys: [0] } });
  equal([row().dataset.state, row().getAttribute('aria-description')], ['new', 'New, not saved yet']);
  // The answer to the first leaves a press on the bin of the second alone.
  const { left, top } = row().querySelector('.table-action button').getBoundingClientRect(), at = [left + 8, top + 8];
  await mouse('mousePressed', ...at, { button: 'left', buttons: 1, clickCount: 1 });
  page.say(answer(first.edit, { order: [1, 2, first.row] }));
  await mouse('mouseReleased', ...at, { button: 'left', clickCount: 1 });
  equal(sent('delete').map((each) => each.rows), [String(second.row)]);
});

test('A row of Add is not copied before its answer', async () => {
  const { get, sent, page, doc } = await start();
  await click(get('[data-kind=add]'));
  const [{ row, edit }] = sent('add'), copied = () => {
    const data = new page.DataTransfer(), event = new page.ClipboardEvent('copy', { clipboardData: data, bubbles: true, cancelable: true });
    get('.table-grid').dispatchEvent(event);
    return [event.defaultPrevented, data.getData('text/plain')];
  };
  equal([get(`[data-row="${row}"]`).dataset.state, get(`[data-row="${row}"]`).getAttribute('aria-description')], ['new', 'New, not saved yet']);
  equal([copied(), get('.table-words').textContent, get('.table-status').textContent], [[true, ''], 'The new row is still being added. Copy it again in a moment.', 'The new row is still being added. Copy it again in a moment.']);
  page.say(answer(edit, { order: [1, 2, row], cells: [{ row, at: 0, text: 'D-09' }] }));
  equal([copied()[1].trim(), doc.activeElement === get('.table-grid')], ['D-09', true]);
});

test('A press on a bin outlives the answer to Add', async () => {
  const { page, get, sent } = await start({ ...ducts, head: { ...ducts.head, deletes: true, keys: [0] } });
  await click(get('[data-kind=add]'));
  const [{ row, edit }] = sent('add'), { left, top } = get(`[data-row="${row}"] .table-action button`).getBoundingClientRect(), at = [left + 8, top + 8];
  await mouse('mousePressed', ...at, { button: 'left', buttons: 1, clickCount: 1 });
  page.say(answer(edit, { order: [1, 2, row] }));
  await mouse('mouseReleased', ...at, { button: 'left', clickCount: 1 });
  equal(sent('delete').map((each) => each.rows), [String(row)]);
});

test('The row of Add is in view in a long table', async () => {
  const { get, sent } = await start(wide(500, 14));
  get('.table-card').scrollLeft = 300;
  await click(get('[data-kind=add]'));
  const row = get(`[data-row="${sent('add')[0].row}"] [data-at="0"]`), at = row.getBoundingClientRect(), view = get('.table-card').getBoundingClientRect();
  equal([row.hasAttribute('data-cursor'), at.top > view.top, at.bottom <= view.bottom], [true, true, true]);
});

test('Add works without a caption and by keyboard', async () => {
  const { page, get, sent } = await start({ ...ducts, head: { ...ducts.head, caption: undefined } });
  const add = get('[data-kind=add]');
  equal([add.textContent, add.offsetWidth > 0], ['Add duct', true]);
  // The press takes the keyboard to the new row.
  for (const key of ['Enter', ' ']) {
    add.focus();
    await press(key);
  }
  equal(sent('add').map(m => m.table), ['ducts', 'ducts']);
  page.say({ ...ducts, head: { ...ducts.head, add: undefined } });
  equal(get('.table-caption').textContent, 'Ducts');
});

test('The line returns ready for more typing', async () => {
  const { line, page, box, sent, get } = await start();
  await click(line());
  await press('P');
  page.say({ ...ducts, head: { ...ducts.head, newRow: undefined, addOff: 'Locked.' } });
  await click(get('[data-kind=add]'));
  equal([sent('add'), sent('draft').map(m => m.text)], [[], ['P']]);
  get('table').focus();
  await press('ArrowDown');
  equal(!!get('[data-row="2"] [data-cursor]'), true);
  page.say({ ...ducts, lowest: -1, draft: { row: -1, at: 0, text: 'P' } });
  await press('Q');
  equal(box()?.value, 'PQ');
});

test('Go resolves zero after creating the row', async () => {
  const { line, go, sent } = await start();
  await click(line());
  await press('D');
  go(0, 'Length');
  await press('Tab');
  equal(line(2).hasAttribute('data-cursor'), true);
  await keys('1', 'Enter');
  equal(sent().map(m => [m.row, m.column]), [[-1, 'Mark'], [-3, 'Length']]);
});

test('An answer can still be due for an older edit', async () => {
  const { line, page, rows } = await start();
  await click(line());
  await keys('x', 'Ctrl+Enter', 'y', 'Enter');
  page.say(answer(2, { state: 'refused', reason: 'Unavailable.' }));
  equal(rows(), [1, 2, -1]);
  page.say(answer(1));
  equal(rows(), [1, 2]);
});

test('A move waits for a composition in another table', async () => {
  const { doc, get, page } = await start();
  await click(get('[data-at="0"]'));
  await press('F2');
  const input = doc.activeElement;
  input.dispatchEvent(new page.CompositionEvent('compositionstart'));
  page.say({ t: 'go', v: 1, table: 'sizes', page: 'ducts', row: 0, column: 'Width' });
  equal(doc.activeElement === input, true);
  input.dispatchEvent(new page.CompositionEvent('compositionend'));
  await press('Enter');
  equal(doc.activeElement === doc.querySelectorAll('table')[1], true);
});

test('A restored draft respects the lowest id', async () => {
  const { sent, box } = await start({ ...ducts, lowest: -8, draft: { row: -3, at: 0, text: 'P' } });
  equal([box()?.value, sent('select').find(m => m.table === 'sizes').row], ['P', -9]);
  await keys('Enter', 'D', 'Enter');
  equal(sent().map(m => m.row), [-3, -10]);
});

test('Returning line cannot overwrite another edit', async () => {
  const { line, page, box, get, sent } = await start();
  await click(line());
  await press('P');
  page.say({ ...ducts, head: { ...ducts.head, newRow: undefined, addOff: 'Locked.' } });
  await click(get('[data-row="1"] [data-at="2"]'));
  await type('42');
  page.say({ ...ducts, lowest: -1, draft: { row: -1, at: 0, text: 'P' } });
  equal(box()?.value, '42');
  await press('Enter');
  equal(sent().map(m => [m.row, m.text]), [[1, '42']]);
  equal(box()?.value, 'P');
});

test('Hiding the line completes a deferred go', async () => {
  const { line, page, get, go } = await start();
  await click(line());
  await press('P');
  go(1, 'Length');
  page.say({ ...ducts, head: { ...ducts.head, newRow: undefined, addOff: 'Locked.' } });
  equal(!!get('[data-row="1"] [data-cursor][data-at="2"]'), true);
});

const deleting = { state: 'deleting', says: 'Being deleted.' };
const removable = (head = {}, rows = ducts.rows) => ({ ...ducts, rows,
  head: { ...ducts.head, keys: [0], deletes: true, deleting: 'Already deleting.', ...head } });
const markRows = marks => changed({ id: 'ducts', marks });
const bin = id => '[data-row="' + id + '"] button[data-kind=icon]';
const item = '.menu:popover-open [role=menuitem]';
const cellAt = (id, at = 0) => '[data-row="' + id + '"] [data-at="' + at + '"]';
const targets = sent => sent('delete').map(m => m.rows);
async function right(element) {
  const { x, y } = element.getBoundingClientRect();
  await mouse('mousePressed', x + 10, y + 10, { button: 'right', buttons: 2, clickCount: 1 });
  await mouse('mouseReleased', x + 10, y + 10, { button: 'right', clickCount: 1 });
}

test('Whole rows delete together in display order', async () => {
  const { page, get, sent, rows, doc } = await start(removable());
  get('table').focus();
  await keys('Shift+ ', 'Delete', 'Ctrl+a', 'Delete');
  equal([targets(sent), rows()], [['1', '1,2'], [1, 2]]);
  equal(sent('delete')[1], { t: 'delete', v: 1, page: 'ducts', table: 'ducts', edit: 2, rows: '1,2' });
  page.say(answer(1, { order: [2] }));
  equal([rows(), !!get('[data-row="2"][data-current]'), doc.activeElement === get('table')], [[2], true, true]);
});

test('The replacement cursor is not selected', async () => {
  const { page, get, sent } = await start(removable({ columns: [ducts.head.columns[0]] },
    [{ id: 1, texts: ['A'] }, { id: 2, texts: ['B'] }]));
  get('table').focus();
  await keys('Delete', 'Ctrl+a');
  page.say(changed({ id: 'ducts', order: [3, 2], cells: [{ row: 3, at: 0, text: 'C' }] }));
  await keys('Delete', 'ArrowDown', 'Delete');
  equal(targets(sent), ['2']);
});

test('All cells by drag are still cells', async () => {
  const { get, sent } = await start(removable({ numbered: true }));
  const first = get(cellAt(1)).getBoundingClientRect(), last = get(cellAt(1, 3)).getBoundingClientRect();
  await mouse('mousePressed', first.x + 10, first.y + 10, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', last.x + 10, last.y + 10, { buttons: 1 });
  await mouse('mouseReleased', last.x + 10, last.y + 10, { button: 'left', clickCount: 1 });
  equal(!!get(cellAt(1, 3) + '[data-picked]'), true);
  await keys('Delete', 'Home', 'Shift+ArrowRight', 'Delete');
  await click(get('[data-row="2"] .table-left'));
  await press('Delete');
  equal(targets(sent), ['2']);
});

test('The bin deletes only its own row', async () => {
  const { get, sent, line, doc } = await start(removable());
  get('table').focus();
  await press('Ctrl+a');
  const button = get(bin(2));
  equal([button?.tabIndex, button?.offsetWidth, button?.offsetHeight, button?.ariaLabel], [-1, 28, 28, 'Delete row D-02']);
  await click(button);
  equal([targets(sent), doc.activeElement === get('table'), !!get('.table-new [data-kind=icon]')], [['2'], true, false]);
  await click(line());
  await keys('D', 'Enter');
  await click(get(bin(-1)));
  equal(targets(sent), ['2', '-1']);
});

test('A redraw cancels a bin press', async () => {
  const { page, get, sent } = await start(removable());
  const { x, y } = get(bin(1)).getBoundingClientRect();
  await mouse('mousePressed', x + 10, y + 10, { button: 'left', buttons: 1, clickCount: 1 });
  page.say(changed({ id: 'ducts', order: [1, 2] }));
  await mouse('mouseReleased', x + 10, y + 10, { button: 'left', clickCount: 1 });
  equal(targets(sent), []);
});

test('Full key names are text and bins stay fixed', async () => {
  const evil = '<img src=x onerror=alert(1)>';
  const { get, doc, page } = await start(removable({ keys: [0, 1] },
    ['A', 'B'].map((size, i) => ({ id: i + 1, texts: [evil, size, '1'.repeat(150), ''] }))));
  const left = () => get(bin(1)).getBoundingClientRect().left;
  const before = left();
  get('.table-card').scrollLeft = 300;
  equal([left(), doc.images.length, get(bin(1)).ariaLabel.includes(evil), get(bin(1)).ariaLabel !== get(bin(2)).ariaLabel], [before, 0, true, true]);
  equal(page.getComputedStyle(get(bin(2))).opacity, '0');
  await mouse('mouseMoved', before + 10, get(bin(2)).getBoundingClientRect().top + 10);
  await until(() => page.getComputedStyle(get(bin(2))).opacity === '1');
});

test('The menu skips rows already being deleted', async () => {
  const { get, page, doc, sent } = await start(removable({}, [...ducts.rows, { ...added, id: 3 }]));
  get('table').focus();
  await press('Ctrl+a');
  page.say(markRows([{ row: 2, ...deleting }]));
  await press('Delete');
  await right(get(cellAt(2)));
  equal([get(item + ' span')?.textContent, get(item)?.dataset.kind, get(item + ' kbd')?.textContent], ['Delete 2 rows', 'danger', 'Delete']);
  page.say(markRows([{ row: 3, ...deleting }]));
  await click(get(item));
  equal([targets(sent), doc.activeElement === get('table')], [['1,3', '1'], true]);
});

test('The menu remembers ids through a cursor move', async () => {
  const { get, sent, go } = await start(removable());
  await right(get(cellAt(2)));
  equal(!!get('[data-current][data-row="2"]'), true);
  go(1);
  await click(get(item));
  equal(targets(sent), ['2']);
  for (const key of ['Shift+F10', 'ContextMenu']) {
    await press(key);
    equal(get(item + ' span')?.textContent, 'Delete row');
    await press('Escape');
  }
});

test('An open menu never retargets a removed row', async () => {
  const { get, sent, page } = await start(removable());
  await right(get(cellAt(1)));
  page.say(changed({ id: 'ducts', order: [2] }));
  await click(get(item));
  equal(targets(sent), []);
});

test('Delete off explains all three actions', async () => {
  const { get, sent } = await start(removable({ deleteOff: 'Locked.' }));
  get('table').focus();
  await keys('Shift+ ', 'Delete');
  equal(get('.table-words').textContent, 'Locked.');
  await click(get(bin(1)));
  await press('Shift+F10');
  for (const selector of [bin(1), item]) equal([get(selector).ariaDisabled, get(selector).ariaDescription], ['true', 'Locked.']);
  equal(targets(sent), []);
});

test('Only the open box keeps its own context menu', async () => {
  const { page, line, get, box, sent } = await start(removable());
  const stopped = [];
  page.addEventListener('contextmenu', e => stopped.push(e.defaultPrevented));
  await right(get('th'));
  await right(line());
  await click(get(cellAt(1, 2)));
  await type('42');
  await right(box());
  equal([stopped, !!get(item), box()?.value, sent()], [[true, true, false], false, '42', []]);
});

test('Row words follow cell words and clear on read', async () => {
  const { get, page, box } = await start(removable());
  page.say(markRows([{ row: 1, state: 'new', reason: 'Duplicate.', says: 'Unsaved.' }, { row: 2, state: 'adding', says: 'Waiting.' }]));
  equal([get('[data-row="1"]').ariaDescription, !!get(cellAt(1) + ' [data-sign=error]'), get('.table-words').textContent],
    ['Duplicate.\nUnsaved.', true, 'Duplicate.\nUnsaved.']);
  equal(page.getComputedStyle(get(cellAt(2)), '::before').opacity, '0.75');
  page.say(markRows([{ row: 1 }, { row: 2, ...deleting }]));
  await click(get(cellAt(2, 1)));
  await keys('F2', 'F4', 'x', 'Shift+ ', 'Delete');
  equal([box(), get('.table-words').textContent, get(bin(2)).ariaDescription], [null, 'Already deleting.', 'Already deleting.']);
  equal(page.getComputedStyle(get(cellAt(2))).textDecorationLine, 'line-through');
  equal(!!get(cellAt(1) + ' [data-sign]'), false);
});

test('Deletion takes open text for explicit refusal', async () => {
  const { get, page, sent, box } = await start(removable());
  await click(get(cellAt(1, 1)));
  await keys('4', '2', 'F4');
  page.say(markRows([{ row: 1, ...deleting }]));
  equal([box()?.value, !!get('.list:popover-open'), sent().map(m => m.text)], [undefined, false, ['42']]);
  page.say(answer(1, { state: 'refused', reason: 'Gone.' }));
  equal(get('.table-words').textContent.includes('Gone.'), true);
});

test('Problems expand and announce only additions', async () => {
  const problems = ['One', 'Two', 'Three', 'Four', 'Five'];
  const { get, page, doc } = await start(removable({ problems }));
  equal([doc.querySelectorAll('[role=list] [data-sign=error]').length, get('[role=list] button')?.textContent], [3, 'and 2 more']);
  await click(get('[role=list] button'));
  equal(doc.querySelectorAll('[role=list] [data-sign=error]').length, 5);
  const update = removable({ problems: [...problems, 'Six'] });
  page.say(update);
  equal(get('.table-status').textContent, 'Six');
  const changes = new page.MutationObserver(() => {});
  changes.observe(get('.table-status'), { childList: true });
  page.say(update);
  equal(changes.takeRecords().length, 0);
});

test('Three rows from a menu are one edit', async () => {
  const { get, sent, page, doc } = await start(removable({}, [...ducts.rows, { ...added, id: 3 }]));
  get('table').focus();
  await keys('Ctrl+a', 'Shift+F10');
  equal(get(item + ' span').textContent, 'Delete 3 rows');
  page.say(changed({ id: 'ducts', order: [3, 1, 2] }));
  await press('Enter');
  equal([targets(sent), doc.activeElement === get('table')], [['3,1,2'], true]);
});

test('Row states in four looks and contrast', async () => {
  const rows = [{ ...ducts.rows[0], state: 'new', says: 'Unsaved.', reason: 'Duplicate.' },
    { ...ducts.rows[1], ...deleting }, { ...added, id: 3, state: 'adding', says: 'Waiting.' }];
  const { page, get } = await start(removable({}, rows));
  for (const id of ['supabase.light', 'supabase.dark', 'clay.light', 'clay.dark', 'contrast']) {
    const contrast = id === 'contrast';
    page.say({ t: 'theme', v: 1, id, contrast, dark: id.endsWith('.dark'),
      values: { '--color-foreground': 'CanvasText', '--color-muted-foreground': 'GrayText', '--color-warning-300': 'Highlight' } });
    const style = (row, pseudo) => page.getComputedStyle(get(cellAt(row)), pseudo);
    equal([id, style(2).textDecorationLine, get(bin(2)).ariaDisabled], [id, 'line-through', 'true']);
    for (const row of [1, 3]) {
      const waiting = style(row, '::before');
      equal(contrast ? waiting.borderTopWidth : waiting.opacity, contrast ? '2px' : '0.75');
    }
  }
});

test('A full table closes a deleting editor too', async () => {
  const { get, page, sent, box } = await start(removable());
  await click(get(cellAt(1, 2)));
  await type('42');
  page.say(removable({}, [{ ...ducts.rows[0], ...deleting }, ducts.rows[1]]));
  equal([!!box(), sent().map(m => [m.row, m.text])], [false, [[1, '42']]]);
});

test('Disabled bin names its row and reason once', async () => {
  const { get } = await start(removable({ deleteOff: 'Locked.' }));
  const rect = get(bin(1)).getBoundingClientRect();
  await mouse('mouseMoved', rect.x + 10, rect.y + 10);
  await until(() => get('.tip:popover-open'));
  equal(get('.tip:popover-open').textContent, 'Delete row D-01Locked.');
});

test('The refusal sign precedes the first value', async () => {
  const { get } = await start(removable({}, [{ ...added, state: 'new', reason: 'Duplicate.' }]));
  const cell = get(cellAt(-1));
  const edge = cell.querySelector('[data-sign=error]').getBoundingClientRect().right;
  equal(edge <= cell.querySelector('span').getBoundingClientRect().left, true);
  await click(cell);
  await press('F2');
  equal(edge <= get('.table-editor').getBoundingClientRect().left, true);
});

test('A refresh leaves Add under the finger', async () => {
  const { page, doc, get, sent, box } = await start();
  const add = () => get('[data-kind=add]'), { left, top } = add().getBoundingClientRect(), at = [left + 10, top + 10];
  await click(get('[data-row="1"] [data-at="2"]'));
  await type('42');
  // The press takes the text of the open cell, and the answer to it can bring the whole table before the release.
  await mouse('mousePressed', ...at, { button: 'left', buttons: 1, clickCount: 1 });
  equal([sent().length, box()], [1, null]);
  page.say({ ...ducts, last: 1 });
  await mouse('mouseReleased', ...at, { button: 'left', clickCount: 1 });
  equal(sent('add').length, 1);
  add().focus();
  page.say({ ...ducts, last: 1, head: { ...ducts.head, addOff: 'Excel is busy.' } });
  equal([doc.activeElement === add(), add().getAttribute('aria-disabled'), add().getAttribute('aria-description')], [true, 'true', 'Excel is busy.']);
  await press('Enter');
  page.say({ ...ducts, last: 1 });
  equal([doc.activeElement === add(), add().getAttribute('aria-disabled'), sent('add').length], [true, null, 1]);
});

test('A press outside the table ends a waiting go', async () => {
  const { doc, get, sent, go } = await start();
  const button = doc.createElement('button');
  button.textContent = 'After';
  doc.body.append(button);
  button.style.cssText = 'position: fixed; right: 0; bottom: 0; z-index: 9';
  await click(get('[data-row="1"] [data-at="2"]'));
  await type('42');
  go(2);
  await click(button);
  const cursor = get('[data-cursor]');
  equal([sent().length, cursor.parentElement.dataset.row, cursor.dataset.at, doc.activeElement === button], [1, '1', '2', true]);
});

test('Another program takes the keys without a word', async () => {
  const { page, get, sent } = await start();
  await click(get('[data-row="1"] [data-at="2"]'));
  await until(() => sent('select').at(-1).column === 'Length' && sent('select').at(-1).here);
  const before = sent('select').length;
  await browser('Target.createTarget', { url: 'about:blank' });
  await until(() => !page.document.hasFocus(), 15000);
  await pause();
  equal([before > 0, sent('select').slice(before)], [true, []]);
});

test('A double click deletes one row', async () => {
  const { page, get, sent } = await start(removable({}, [...ducts.rows, { id: 3, texts: ['D-03', '', '1', ''] }]));
  const { x, y } = get(bin(1)).getBoundingClientRect(), at = [x + 10, y + 10];
  const press = async (clickCount) => {
    await mouse('mousePressed', ...at, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', ...at, { button: 'left', clickCount });
  };
  await press(1);
  // The answer comes between the two, and the next row stands under the pointer.
  page.say(answer(1, { order: [2, 3] }));
  await press(2);
  await press(3);
  equal(targets(sent), ['1']);
  // A click of its own deletes the next one.
  await press(1);
  equal(targets(sent), ['1', '2']);
});

test('The bin works though a cell is open', async () => {
  const { page, get, sent } = await start(removable());
  await click(get(cellAt(1, 2)));
  await type('42');
  const { x, y } = get(bin(2)).getBoundingClientRect();
  await mouse('mousePressed', x + 10, y + 10, { button: 'left', buttons: 1, clickCount: 1 });
  equal(sent().length, 1);
  // The answer to the text that the press took. No row has moved.
  page.say(answer(1, { cells: [{ row: 1, at: 2, text: '42' }] }));
  await mouse('mouseReleased', x + 10, y + 10, { button: 'left', clickCount: 1 });
  equal(targets(sent), ['2']);
});

test('A held Delete key deletes once', async () => {
  const { get, sent } = await start(removable());
  get('table').focus();
  await press('Shift+ ');
  await press('Delete', { times: 4 });
  equal(targets(sent), ['1']);
});

test('The menu stays at a row that was out of view', async () => {
  const { page, get, doc, sent } = await start({ ...tableOf(100, 3, { head: { deletes: true } }), page: 'ducts', tables: ['ducts', 'sizes'], id: 'ducts' });
  const card = get('.table-card'), picture = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  get('table').focus();
  card.scrollTop = 1500;
  await picture();
  await press('Shift+F10');
  await picture();
  equal([!!get(item), card.scrollTop], [true, 0]);
  await press('Escape');
  // Before the browser has told of the key's own scroll.
  for (const [key, shiftKey] of [['PageDown', false], ['PageDown', false], ['F10', true]]) doc.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', { key, shiftKey, bubbles: true, cancelable: true }));
  const row = get('[data-cursor]').parentElement.dataset.row;
  await picture();
  await click(get(item));
  equal([row !== '1', sent('delete').map(m => m.rows)], [true, [row]]);
  // A scroll that comes after it closes it, as before.
  await press('Shift+F10');
  equal(!!get(item), true);
  card.scrollTop += 40;
  await picture();
  equal(!!get(item), false);
});
