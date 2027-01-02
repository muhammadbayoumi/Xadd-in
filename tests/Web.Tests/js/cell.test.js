import { test, equal, until, press, type, insert, click, browser, compose, setClipboard, hold, mouse } from './run.js';
import { openPage } from './page.js';
import { ducts, sizes, tableOf, changed } from './tables.js';

const keys = async (...names) => { for (const name of names) await press(name); };
const pause = () => new Promise((resolve) => setTimeout(resolve, 400));
// The drafts of a cell in which 42 was typed. A slow computer can take the page's 300 ms between the two keys: the 4 is then kept
// alone first, as it should be.
const drafts = (sent) => sent('draft').filter(({ text }) => text !== '4');
const draft = { row: 1, at: 2, text: '42' };
const length = (text, row = 1) => ({ row, at: 2, text });
const refused = { state: 'refused', reason: 'Enter a number.', held: '4200' };
const answer = (edit, cells, fields) => changed({ t: 'answer', id: 'ducts', edit, cells, ...fields });

async function start(message = ducts, focus = true, look = 'clay.light') {
  const page = await openPage(800, 400), doc = page.document;
  const get = (selector) => doc.querySelector(selector);
  const button = doc.createElement('button');
  button.textContent = 'After';
  doc.body.append(button);
  if (focus === 'button') button.focus();
  page.say({ t: 'theme', v: 1, id: look, dark: look.endsWith('.dark'), contrast: look === 'contrast',
    values: { '--color-ring': 'CanvasText', '--color-border': 'CanvasText', '--color-card': 'Canvas', '--color-field': 'Canvas' } });
  page.say(message);
  const grid = () => get('.table-grid'), cell = (row = 1, at = 2) => get('[data-row="' + row + '"] [data-at="' + at + '"]');
  const box = () => get('.table-card input')?.offsetHeight ? get('.table-card input') : null;
  const here = () => [Number(get('[data-cursor]').parentElement.dataset.row ?? 0), Number(get('[data-cursor]').dataset.at)];
  // A slow computer can take over 300 ms between two typed letters, and then a draft of the first alone is right.
  const sent = (name = 'typed') => page.sent.filter(({ t, text }) => t === name && !(t === 'draft' && ['2', '4', '7'].includes(text)));
  if (focus === true) await click(cell());
  return { page, doc, get, grid, cell, box, button, here, sent };
}

test('The second key keeps its open box while scrolling', async () => {
  const { grid, get, cell, page, box } = await start(tableOf(4, 16, { head: { keys: [0, 1] } }), false);
  grid().focus();
  await press('ArrowRight');
  const card = get('.table-card'), target = cell(1, 1).getBoundingClientRect();
  card.scrollLeft = 10000;
  await press('F2');
  for (const left of [10000, 120]) {
    card.scrollLeft = left;
    card.dispatchEvent(new page.Event('scroll'));
    const rect = get('.table-editor').getBoundingClientRect();
    equal([!!box(), rect.left, rect.right, card.scrollLeft > 0], [true, target.left + 3, target.right - 3, true]);
    equal(get('.table-editor').contains(page.document.elementFromPoint(rect.right - 8, rect.top + 10)), true);
  }
});

test('The new row shows its open box beside two keys', async () => {
  for (const numbered of [false, true]) for (const at of [0, 1]) {
    const { get, page, box } = await start(tableOf(2, 10, { head: { keys: [0, 1], numbered } }), false);
    await click(get(`.table-new [data-at="${at}"]`));
    await press('7');
    const rect = get('.table-editor').getBoundingClientRect(), seen = page.document.elementFromPoint(rect.left + 8, rect.top + 10);
    equal([numbered, at, box().value, get('.table-editor').contains(seen)], [numbered, at, '7', true]);
  }
});

test('A first letter and undo on an Arabic keyboard', async () => {
  const { box } = await start();
  await type('س12');
  equal(box()?.value, 'س12');
  await press('Ctrl+z');
  equal([box().value, box().selectionStart, box().selectionEnd], ['4200', 0, 4]);
});

test('Two letters from one key', async () => {
  const { box } = await start();
  await browser('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Unidentified', code: 'KeyB', text: 'لا' });
  equal(box()?.value, 'لا');
});

test('Two rows without an answer', async () => {
  const { sent, cell, here, grid, doc } = await start();
  await keys('2', '5', 'Enter');
  equal([here(), cell().textContent, doc.activeElement === grid()], [[2, 2], '25', true]);
  await keys('3', '0', 'Enter');
  equal([cell().textContent, cell(2).textContent], ['25', '30']);
  equal(sent().map(({ edit, page, table, row, column, text, back }) => [edit, page, table, row, column, text, back]),
    [[1, 'ducts', 'ducts', 1, 'Length', '25', false], [2, 'ducts', 'ducts', 2, 'Length', '30', false]]);
});

test('F2 and a second click do not type', async () => {
  const { cell, box, sent, page, get } = await start();
  equal(box(), null);
  await press('F2');
  equal([box().selectionStart, box().inputMode, box().maxLength, box().getAttribute('aria-label')], [4, 'decimal', 32767, 'Length (mm), D-01']);
  await keys('Enter', 'ArrowUp');
  await click(cell());
  equal([box().selectionStart, box().selectionEnd], [0, 4]);
  await keys('Tab', 'F2', 'Escape');
  page.say(answer(1, [{ ...length('x'), ...refused }], refused));
  await click(cell());
  await press('F2');
  equal(box().getAttribute('aria-invalid'), 'true');
  await pause();
  await keys('Enter', 'ArrowUp');
  await click(cell());
  await press('Tab');
  equal([sent(), sent('draft'), cell().textContent, cell().dataset.state], [[], [], 'x', 'refused']);
  await press('Shift+Tab');
  equal(get('.table-words').textContent, refused.reason);
});

test('Typing back the old text counts', async () => {
  const { sent } = await start();
  await keys('F2', 'x', 'Backspace', 'Enter');
  equal(sent().map(({ text }) => text), ['4200']);
});

test('Caret keys and the edges of the box', async () => {
  const { box, here, sent } = await start();
  await keys('F2', 'ArrowLeft', 'F2', 'F4');
  equal(box().selectionStart, 3);
  await keys('Home', 'ArrowRight', 'Shift+ArrowRight');
  equal([box().selectionStart, box().selectionEnd], [1, 2]);
  await keys('End', 'ArrowRight');
  equal([here(), box()], [[1, 3], null]);
  await keys('F2', 'x', 'ArrowLeft', 'F2', 'Home', 'ArrowLeft');
  equal([here(), box()], [[1, 1], null]);
  await keys('F2', 'Ctrl+a', 'Ctrl+End');
  equal(here(), [2, 3]);
  await keys('ArrowLeft', 'F2', 'Ctrl+a', 'Home');
  equal([here(), sent()], [[2, 0], []]);
});

test('Open and closed vertical keys', async () => {
  const { here, sent, box } = await start();
  await keys('1', 'Ctrl+Enter');
  equal(here(), [1, 2]);
  await keys('F2', 'Shift+Enter', 'F2', 'Alt+ArrowUp');
  equal(here(), [1, 2]);
  await keys('F2', 'Ctrl+ArrowDown', 'F2', 'Shift+ArrowUp');
  equal(here(), [1, 2]);
  await keys('F2', 'PageDown', 'F2', 'PageUp', ' ', 'PageDown', 'PageUp', 'Shift+ ');
  equal([here(), box().value], [[1, 2], '  ']);
  await keys('Escape', 'Shift+Enter', 'Enter', 'F2');
  equal([here(), box()?.value, sent().length], [[0, 2], '', 1]);
});

test('Delete and undo in the box', async () => {
  const { box } = await start();
  await keys('F2', 'Ctrl+0');
  equal(box().value, '');
  await press('Ctrl+z');
  equal(box().value, '4200');
  await keys('Ctrl+a', 'Delete', 'a', ' ', 'b', 'Ctrl+Backspace');
  equal(box().value, 'a ');
  await keys('Ctrl+a', 'Ctrl+c', 'Ctrl+x', 'Ctrl+v');
  equal(box().value, 'a ');
});

test('Arabic arrows leave at the visual edge', async () => {
  const { box, here } = await start();
  await type('شركة');
  await keys('Ctrl+Enter', 'F2', 'ArrowRight');
  equal(box().selectionStart, 3);
  await keys('ArrowLeft', 'ArrowLeft');
  equal(here(), [1, 1]);
});

test('Tab skips Volume and leaves after the last', async () => {
  const { doc, button, here, cell } = await start();
  await keys('F2', 'Tab');
  equal(here(), [2, 0]);
  await keys('F2', 'Shift+Tab');
  equal(here(), [1, 2]);
  await click(cell(2));
  await press('Tab');
  equal(here(), [0, 0]);
  await keys('Tab', 'Tab', 'Tab');
  equal(doc.activeElement === button, true);
});

test('Newest edit wins over rows and older answers', async () => {
  const { page, cell } = await start();
  await keys('1', '1', 'Ctrl+Enter', '1', '2', 'Ctrl+Enter');
  page.say(answer(1, [length('11'), length('other', 2)]));
  equal([cell().textContent, cell(2).textContent], ['12', 'other']);
  page.say(changed({ id: 'ducts', cells: [length('old')] }));
  equal(cell().textContent, '12');
  page.say({ ...ducts, last: 1 });
  equal(cell().textContent, '12');
  page.say(answer(2, [{ ...length('12.0'), state: 'waiting' }], { state: 'waiting' }));
  equal(cell().textContent, '12.0');
  await keys('3', 'Ctrl+Enter');
  page.say({ ...ducts, last: 3 });
  equal(cell().textContent, '4200');
});

test('Different cells take answers independently', async () => {
  const { page, cell } = await start({ ...ducts, last: 3 });
  await keys('1', 'Enter', '2', 'Ctrl+Enter');
  page.say(answer(5, [length('second', 2), length('old')]));
  equal(cell().textContent, '1');
  page.say(answer(4, [length('first')]));
  equal([cell().textContent, cell(2).textContent], ['first', 'second']);
});

test('Refusal arrives below the open box', async () => {
  const { page, box, sent, cell, get } = await start();
  await keys('x', 'Ctrl+Enter', '7');
  page.say(answer(1, [{ ...length('x'), ...refused }], refused));
  equal([box().value, box().selectionStart, get('.table [role=status]').textContent], ['7', 1, refused.reason]);
  await press('Escape');
  equal([cell().textContent, sent().map(({ edit, text, back }) => [edit, text, back])], ['4200', [[1, 'x', false], [2, '', true]]]);
});

test('Refusal in another row leaves the caret alone', async () => {
  const { page, cell, box } = await start();
  await keys('x', 'Enter', '7');
  page.say(answer(1, [{ ...length('x'), ...refused }], refused));
  equal([!!cell().querySelector('svg'), box().value, box().selectionStart], [true, '7', 1]);
});

test('A late draft cannot replace newer typing', async () => {
  const { page, doc, box, sent } = await start();
  await type('42');
  const input = box();
  await pause();
  await press('1');
  const head = structuredClone(ducts.head);
  head.columns[1].list = ['A', 'C'];
  page.say({ ...ducts, head, draft });
  equal([box() === input, doc.activeElement === input, box().value, box().selectionStart], [true, true, '421', 3]);
  await pause();
  await press('Enter');
  equal([drafts(sent).map(({ text }) => text), sent().map(({ text }) => text)], [['42', '421'], ['421']]);
});

test('A late draft cannot reopen after Escape', async () => {
  const { page, box, sent, cell } = await start();
  await type('42');
  await pause();
  await press('Escape');
  page.say({ ...ducts, draft });
  equal([box(), cell().textContent, drafts(sent).map(({ open, row, column, text }) => [open, row, column, text])],
    [null, '4200', [[true, 1, 'Length', '42'], [false, 0, '', '']]]);
});

test('Restart and one counter across tables', async () => {
  const { doc, box, page, sent } = await start({ ...ducts, last: 7, draft }, false);
  equal([box().value, box().selectionStart, doc.activeElement === box()], ['42', 2, true]);
  await press('Enter');
  page.say({ ...sizes, rows: [{ id: 1, texts: ['A', '20'] }] });
  doc.querySelectorAll('.table-grid')[1].focus();
  await keys('b', 'Enter');
  equal(sent().map(({ edit, table }) => [edit, table]), [[8, 'ducts'], [9, 'sizes']]);
});

test('Restoring leaves another control its focus', async () => {
  const { doc, button, box } = await start({ ...ducts, draft }, 'button');
  equal([box()?.value, doc.activeElement === button], ['42', true]);
});

test('Removed row sends its text and tells why', async () => {
  const { page, get, box, sent } = await start();
  await type('42');
  page.say(changed({ id: 'ducts', order: [2] }));
  equal([box(), sent().map(({ row, text }) => [row, text])], [null, [[1, '42']]]);
  page.say(answer(1, [], refused));
  equal(get('.table-words').textContent, refused.reason);
  await press('ArrowLeft');
  equal(get('.table-words').textContent, '');
});

test('A read-only project keeps its own value', async () => {
  const { page, get, cell } = await start();
  await keys('7', 'Enter');
  page.say(answer(1, [length('4200')], refused));
  equal([cell().textContent, !!cell().querySelector('svg'), get('.table-words').textContent], ['4200', false, refused.reason]);
  await press('ArrowLeft');
  equal(get('.table-words').textContent, '');
});

test('Scroll away and reorder while typing', async () => {
  const message = tableOf(100), { page, cell, box, get } = await start(message);
  await press('4');
  const input = box();
  page.say(changed({ order: message.rows.map(({ id }) => id).reverse() }));
  const card = get('.table-card');
  card.scrollTop = 0;
  await until(() => !cell());
  await press('2');
  await until(() => cell() && card.scrollTop > 0);
  equal([input === box(), input.value, Math.round(input.parentElement.getBoundingClientRect().top - cell().getBoundingClientRect().top)], [true, '42', 3]);
});

test('Focus in another window or on another control', async () => {
  const { page, sent, cell, box, button } = await start();
  await press('1');
  // The click's own select goes with the next picture.
  await until(() => sent('select').at(-1).column === 'Length' && sent('select').at(-1).here);
  const before = sent('select').length;
  await browser('Target.createTarget', { url: 'about:blank' });
  await until(() => !page.document.hasFocus());
  equal([box()?.value, sent().length], ['1', 0]);
  equal(sent('select').length, before);
  await browser('Page.bringToFront');
  await until(() => page.document.hasFocus());
  window.focus();
  await until(() => !page.document.hasFocus());
  equal([box()?.value, sent().length], ['1', 0]);
  page.focus();
  await click(cell(2));
  await press('2');
  await click(button);
  equal(sent().map(({ text }) => text), ['1', '2']);
});

test('Enter during composition belongs to the IME', async () => {
  const { box, page, sent } = await start();
  await press('F2');
  box().select();
  box().addEventListener('compositionupdate', () => {
    box().dispatchEvent(new page.KeyboardEvent('keydown', { bubbles: true, key: 'Enter', isComposing: true }));
  });
  await compose(['k', 'か']);
  equal([box().value, sent().length], ['か', 0]);
  await press('Enter');
  equal(sent()[0].text, 'か');
});

test('Line breaks, paste and literal markup', async () => {
  const { page, sent, cell } = await start();
  page.say(changed({ id: 'ducts', cells: [length('a\r\nb')] }));
  await keys('F2', 'x', 'Ctrl+Enter', 'F2', 'Ctrl+a');
  await setClipboard({ 'text/plain': 'P1\r\n' });
  await keys('Ctrl+v', 'Ctrl+Enter', 'F2', 'Ctrl+a');
  await insert('<img src=x onerror=bad()>');
  await press('Enter');
  equal([sent().map(({ text }) => text), cell().querySelector('img'), cell().textContent],
    [['a\r\nbx', 'P1', '<img src=x onerror=bad()>'], null, '<img src=x onerror=bad()>']);
});

test('Lines pasted in an open box give its first line', async () => {
  const { page, box, sent } = await start();
  for (const [text, shown] of [['1\r\n234\r\n', '1'], ['1\t234\r\n', '1\t234'], ['"a ""b""\nc"\r\n', 'a "b"'], ['\r\n5', '']]) {
    await keys('F2', 'Ctrl+a');
    await setClipboard({ 'text/plain': text });
    await press('Ctrl+v');
    equal(box().value, shown);
    await press('Ctrl+z');
    equal(box().value, '4200');
    await press('Escape');
  }
  equal([page.sent.some(({ t }) => t === 'paste'), sent().length], [false, 0]);
});

test('Dragging or returning focus is no second click', async () => {
  const { cell, box, button } = await start();
  button.focus();
  await click(cell());
  equal(box(), null);
  for (const key of ['Ctrl', 'Shift']) {
    await hold(key, () => click(cell()));
    equal(box(), null);
  }
  const { x, y } = cell().getBoundingClientRect();
  await mouse('mousePressed', x + 20, y + 14, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', x + 70, y + 14, { button: 'left', buttons: 1 });
  await mouse('mouseReleased', x + 70, y + 14, { button: 'left', clickCount: 1 });
  equal(!!box(), false);
});

test('The scrollbar leaves the box open', async () => {
  const { box, get, sent } = await start(tableOf(100));
  await type('42');
  const card = get('.table-card'), rect = card.getBoundingClientRect(), x = rect.right - 6, y = rect.bottom - 30;
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  await until(() => card.scrollTop > 0);
  equal([box()?.value, sent().length], ['42', 0]);
});

// Each trial starts on D-01's Length. Set up the cursor locally, then send the key under test through Edge.
async function navigation(state) {
  const { page, grid, here, box, sent } = await start();
  const dirty = state === 'typed', first = state === 'start', all = state === 'selected', end = state === 'end' || dirty;
  const reset = (key, ctrlKey = false) => (box() ?? grid()).dispatchEvent(new page.KeyboardEvent('keydown', { key, ctrlKey, bubbles: true }));
  const same = [1, 2], down = [2, 2], left = [1, 1], right = [1, 3];
  for (const [key, target] of [
    ['Enter', down], ['Shift+Enter', down], ['Ctrl+Enter', same], ['Tab', [2, 0]], ['Shift+Tab', left], ['Escape', same],
    ['ArrowUp', same], ['ArrowDown', down], ['Shift+ArrowDown', down], ['Ctrl+ArrowDown', down], ['Alt+ArrowUp', same], ['Alt+ArrowDown', down],
    ['ArrowLeft', first && left], ['Ctrl+ArrowLeft', first && [1, 0]], ['Shift+ArrowLeft', first && left],
    ['ArrowRight', end && right], ['Ctrl+ArrowRight', end && right], ['Shift+ArrowRight', end && right],
    ['Home', all && [1, 0]], ['Ctrl+Home', all && [1, 0]], ['Shift+Home', all && [1, 0]],
    ['End', all && right], ['Ctrl+End', all && [2, 3]], ['Shift+End', all && right],
    ['PageDown', !dirty && down], ['PageUp', !dirty && same], ['F2', false], ['F4', false],
  ]) {
    if (box()) reset('Escape');
    reset('Home', true);
    reset('ArrowRight');
    reset('ArrowRight');
    if (dirty) await press('7');
    else {
      reset('F2');
      if (all) box().select();
      if (state === 'middle') box().setSelectionRange(2, 2);
      if (first) box().setSelectionRange(0, 0);
    }
    const before = sent().length;
    await press(key);
    const taken = dirty && target && key !== 'Escape';
    equal([key, here(), !!box(), sent().slice(before).map(({ text }) => text)], [key, target || same, !target, taken ? ['7'] : []]);
    if (!target) equal([key, box().value], [key, dirty ? '7' : '4200']);
  }
}

test('Navigation after typing', () => navigation('typed'));
test('Navigation after F2', () => navigation('end'));
test('Navigation in the middle', () => navigation('middle'));
test('Navigation at the start', () => navigation('start'));
test('Navigation with all selected', () => navigation('selected'));

test('Plain text and selection stay below a refresh', async () => {
  const { page, box, cell, doc, sent } = await start();
  await press('F2');
  const input = box();
  input.setSelectionRange(1, 3);
  const message = structuredClone(ducts);
  message.rows[0].texts[2] = '200';
  message.head.columns[1].list = ['A', 'C'];
  message.rows.reverse();
  page.say(message);
  equal([input === box(), doc.activeElement === input, input.value, input.selectionStart, input.selectionEnd], [true, true, '4200', 1, 3]);
  await press('Ctrl+Enter');
  equal([sent(), cell().textContent], [[], '200']);
});

test('An IME waits through a table and a late draft', async () => {
  const { page, box, sent } = await start();
  await press('F2');
  box().select();
  await browser('Input.imeSetComposition', { text: 'k', selectionStart: 1, selectionEnd: 1 });
  page.say({ ...ducts, draft });
  await pause();
  equal([sent('draft'), box().value], [[], 'k']);
  await compose(['か']);
  await pause();
  await press('Enter');
  equal([sent('draft').map(({ text }) => text), sent()[0].text], [['か'], 'か']);
});

test('Pending text survives a missing row', async () => {
  const { page, cell } = await start();
  await keys('9', 'Ctrl+Enter');
  page.say(changed({ id: 'ducts', order: [2] }));
  page.say(ducts);
  equal(cell().textContent, '9');
});

test('Tab back into a restored draft keeps typing', async () => {
  const { doc, box, sent } = await start({ ...ducts, draft }, 'button');
  await press('Shift+Tab');
  equal(doc.activeElement === box(), true);
  await keys('1', 'Enter');
  equal(sent()[0].text, '421');
});

test('Fallback and error open with their own text', async () => {
  const { page, box, sent } = await start();
  page.say(changed({ id: 'ducts', cells: [{ ...length('23'), open: '', kind: 'inherited' }] }));
  await press('F2');
  equal(box().value, '');
  await press('Escape');
  page.say(changed({ id: 'ducts', cells: [{ ...length('bad'), mark: 'error' }] }));
  await press('F2');
  equal(box().getAttribute('aria-invalid'), 'true');
  await press('x');
  equal([box().getAttribute('aria-invalid'), sent().length], [null, 0]);
});

test('No second edge in a contrast theme', async () => {
  const { page, box } = await start(ducts, true, 'contrast');
  page.say(answer(1, [{ ...length('x'), ...refused }], refused));
  await press('F2');
  equal(page.getComputedStyle(box().parentElement).boxShadow, 'none');
});

test('Draft changes and cancellation are sent once', async () => {
  const { doc, sent } = await start();
  await type('42');
  await pause();
  // In one turn: between two real keys a busy computer can leave the 300 ms after which a draft is right.
  for (const [what, text] of [['insertText', '1'], ['delete', '']]) doc.execCommand(what, false, text);
  await pause();
  await press('1');
  await pause();
  await press('Escape');
  equal(drafts(sent).map(({ open, text }) => [open, text]), [[true, '42'], [true, '421'], [false, '']]);
});

test('Tab leaves a last open cell in both directions', async () => {
  const { grid, doc, button, sent } = await start({ ...ducts, head: { ...ducts.head, newRow: undefined } });
  const before = doc.querySelector('[data-kind=add]');
  await keys('ArrowDown', '1', 'Tab');
  equal(doc.activeElement === button, true);
  grid().focus();
  await keys('Ctrl+Home', '2', 'Shift+Tab');
  equal([doc.activeElement === before, sent().length], [true, 2]);
});

test('The box keeps the text in place in five looks', async () => {
  for (const look of ['supabase.light', 'supabase.dark', 'clay.light', 'clay.dark', 'contrast']) {
    const { page, cell, box } = await start(ducts, true, look);
    for (const [text, side] of [['4200', 'right'], ['شركة', 'left'], ['TRUE', 'middle']]) {
      page.say(changed({ id: 'ducts', cells: [{ ...length(text), side, mark: 'error' }] }));
      const span = cell().firstElementChild, before = span.getBoundingClientRect();
      await press('F2');
      const input = box(), after = input.getBoundingClientRect();
      equal([look, page.getComputedStyle(input).textAlign, input.parentElement.offsetHeight, page.getComputedStyle(cell()).outlineStyle],
        [look, side === 'middle' ? 'center' : side, 28, 'solid']);
      equal(['left', 'right', 'top', 'bottom'].filter((edge) => Math.abs(before[edge] - after[edge]) > 1), []);
      await press('Escape');
    }
  }
});

test('A click opens though the hand moves a little', async () => {
  const { cell, box } = await start();
  const press = async (row, by) => {
    const { left, top } = cell(row).getBoundingClientRect(), x = left + 30, y = top + 12;
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
    await mouse('mouseMoved', x + by, y + 1, { button: 'left', buttons: 1 });
    await mouse('mouseReleased', x + by, y + 1, { button: 'left', clickCount: 1 });
  };
  await press(1, 3);
  equal(box()?.value, '4200');
  await keys('Escape');
  // As far as a drag, and a click that makes the cell current.
  await press(1, 9);
  equal(box(), null);
  await press(2, 3);
  equal(box(), null);
});

test('The next key shows a cell that was scrolled away', async () => {
  const { page, get, doc } = await start(tableOf(100, 14), false);
  const card = get('.table-card'), grid = get('.table-grid');
  for (const [down, right, top, left] of [[30, 1, 0, 0], [5, 1, 3000, 0], [3, 3, 0, 2000], [3, 12, 0, 0]]) {
    grid.focus();
    await press('Ctrl+Home');
    await press('ArrowDown', { times: down });
    await press('ArrowRight', { times: right });
    await press('F2');
    card.scrollTop = top;
    card.scrollLeft = left;
    await pause();
    await press('9');
    const box = get('.table-editor').getBoundingClientRect(), view = card.getBoundingClientRect(), head = get('.table-grid th').getBoundingClientRect();
    equal([down, right, box.top >= head.bottom, box.bottom <= view.top + 1 + card.clientHeight, box.left >= head.right, box.right <= view.left + 1 + card.clientWidth, doc.activeElement.value.at(-1)],
      [down, right, true, true, true, true, '9']);
    await press('Escape');
  }
  equal(page.sent.filter(({ t }) => t === 'typed'), []);
});

test('Space where nothing is typed does nothing', async () => {
  const { page, get, box } = await start(tableOf(100, 5, { head: { columns: [{}, { kind: 'derived' }] } }), false), stopped = [];
  get('.table-grid').focus();
  await press('ArrowRight');
  // The browser scrolls by a space that nobody stops, and only some time later.
  page.addEventListener('keydown', (event) => stopped.push(event.defaultPrevented));
  await press(' ');
  equal([stopped, box()], [[true], null]);
});

test('Undo of another cell is no change of this one', async () => {
  const { sent } = await start();
  await keys('2', '5', 'Enter', 'F2', 'Ctrl+z');
  await pause();
  await press('Enter');
  equal([sent().map(({ row, text }) => [row, text]), sent('draft')], [[[1, '25']], []]);
});

test('A draft goes when its page does', async () => {
  const { page, sent } = await start();
  await keys('7', '7');
  page.say({ t: 'words', v: 1, text: 'Open a project.' });
  equal([sent(), sent('draft').map(({ row, text, open }) => [row, text, open])], [[], [[1, '77', true]]]);
});

test('A typed text goes when the focus is moved', async () => {
  const { button, sent, doc, box } = await start();
  await keys('7', '7');
  button.focus();
  equal([sent().map(({ text }) => text), box(), doc.activeElement === button], [['77'], null, true]);
});

test('No draft of a half-made character', async () => {
  const { sent, box } = await start();
  await press('F2');
  await browser('Input.imeSetComposition', { text: 'k', selectionStart: 1, selectionEnd: 1 });
  await pause();
  equal([box().value, sent('draft')], ['4200k', []]);
  await insert('\u304b');
  await pause();
  equal(sent('draft').map(({ text }) => text), ['4200\u304b']);
});
