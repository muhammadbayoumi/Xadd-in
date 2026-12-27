import { test, equal, until, browser, click, mouse, press, type } from './run.js';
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
  const { page, get, doc, go, box } = await start();
  await click(get('[data-at="2"]'));
  await type('42');
  await click(get('[data-kind=add]'));
  equal(page.sent.filter(m => ['typed', 'add'].includes(m.t)).map(m => m.text ?? m.t), ['42', 'add']);
  page.say(changed({ id: 'ducts', order: [1, 2, 3], cells: [{ row: 3, at: 0, text: '' }] }));
  go(3);
  equal([!!get('[data-row="3"] [data-cursor][data-at="0"]'), doc.activeElement === get('table')], [true, true]);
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

test('Add works without a caption and by keyboard', async () => {
  const { page, get, sent } = await start({ ...ducts, head: { ...ducts.head, caption: undefined } });
  const add = get('[data-kind=add]');
  equal([add.textContent, add.offsetWidth > 0], ['Add duct', true]);
  add.focus();
  await keys('Enter', ' ');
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
