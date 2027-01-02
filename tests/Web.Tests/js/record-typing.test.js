import { click, equal, press, setClipboard, test, type } from './run.js';
import { openPage } from './page.js';
import { editing, inputs, searchable } from './record.data.js';
import { changed } from './tables.js';

async function start(table = inputs) {
  const page = await openPage(960, 640);
  page.say(editing);
  page.say(table);
  const get = selector => page.document.querySelector('.record ' + selector);
  const sent = t => page.sent.filter(m => m.t === t);
  const answer = (edit, ...cells) => page.say({ t: 'answer', v: 1, id: inputs.id, edit, cells });
  const cover = get('input'), length = get('[aria-label="Length"]');
  equal(!!cover, true);
  return { page, cover, length, sent, get, answer };
}

test('Record Tab takes changed text once', async () => {
  const { cover, sent } = await start();
  equal([cover.value, cover.inputMode, cover.closest('label').offsetHeight >= 35], ['50', 'decimal', true]);
  await click(cover);
  cover.select();
  await type('60');
  await press('Tab');
  equal(sent('draft').some(m => m.open && m.text === '60'), true);
  equal(sent('typed').map(m => [m.row, m.column, m.text, m.edit]), [[7, 'C0', '60', 10]]);
  cover.focus();
  await press('Tab');
  equal(sent('typed').length, 1);
});

test('Record takes the first of pasted lines', async () => {
  const { cover, get, sent } = await start();
  await click(cover);
  cover.select();
  await setClipboard({ 'text/plain': '1\r\n234\r\n' });
  await press('Ctrl+v');
  equal(cover.value, '1');
  await press('Enter');
  equal(sent('typed').map(m => m.text), ['1']);
  const notes = get('textarea');
  await click(notes);
  notes.select();
  await press('Ctrl+v');
  equal(notes.value, '1\n234\n');
});

test('Record number opens with no separator', async () => {
  const { page, cover, length, sent } = await start();
  // The record opens with the keyboard in its first field.
  equal(page.document.activeElement === cover, true);
  length.focus();
  page.say(changed({ id: inputs.id, cells: [{ row: 7, at: 0, text: '12,000', open: '12000' }] }));
  equal(cover.value, '12,000');
  await click(cover);
  equal(cover.value, '12000');
  await press('Tab');
  equal([cover.value, sent('typed')], ['12,000', []]);
  await press('Shift+Tab');
  await type('9000');
  await press('Enter');
  equal(sent('typed').map(m => m.text), ['9000']);
});

test('Record Escape and clearing a cell', async () => {
  const { cover, sent } = await start();
  cover.select();
  await type('7');
  await press('Escape');
  equal([cover.value, sent('draft').at(-1).open, sent('typed')], ['50', false, []]);
  cover.select();
  await press('Backspace');
  await press('Enter');
  equal(sent('clear').map(m => [m.rows, m.columns, m.edit]), [['7', '2:C0', 10]]);
  equal(sent('draft').at(-1).open, false);
});

test('Record text waits for its answer or a table', async () => {
  const { page, cover, sent } = await start();
  cover.select();
  await type('60');
  await press('Enter');
  equal(cover.value, '60');
  page.say({ ...inputs, last: 10, rows: [{ ...inputs.rows[0], texts: ['60.0', '', '', '', '', 'mm'], more: [] }] });
  equal([cover.value, sent('typed').length], ['60.0', 1]);
});

test('Another topic takes the text of this one', async () => {
  const { page, cover, sent } = await start();
  page.say(searchable);
  cover.select();
  await type('60');
  page.say({ t: 'topic', v: 1, page: inputs.page, topic: 'b' });
  equal(sent('typed').map(m => [m.column, m.text]), [['C0', '60']]);
});

test('Record Enter and multiline Ctrl+Enter', async () => {
  const { page, cover, length, get, sent } = await start();
  cover.focus();
  await press('Enter');
  equal([page.document.activeElement === length, length.value], [true, '']);
  const notes = get('textarea');
  equal(notes.rows, 3);
  notes.focus();
  await type('a');
  await press('Enter');
  await type('b');
  await press('Ctrl+Enter');
  equal([sent('typed').map(m => m.text), page.document.activeElement === notes], [['a\nb'], true]);
});

test('Record mixed box takes each press at once', async () => {
  const { get, sent } = await start();
  const box = get('[role=checkbox]');
  equal([box.getAttribute('aria-checked'), box.textContent], ['mixed', 'Blank']);
  await click(box);
  await click(box);
  equal(sent('typed').map(m => m.text), ['TRUE', 'FALSE']);
});

test('Record lists take choices, blanks and units', async () => {
  const { get, sent } = await start();
  const joint = get('button[aria-label="Joint"]');
  await click(joint);
  await press('ArrowDown');
  await press('Enter');
  await click(joint);
  await press('Home');
  await press('Enter');
  await click(get('.dropdown'));
  await press('End');
  await press('Enter');
  equal(sent('typed').map(m => [m.column, m.text]), [['C3', 'Lap'], ['C5', 'cm']]);
  equal(sent('clear').map(m => m.columns), ['2:C3']);
});

test('Record refusal and Escape to restore', async () => {
  const { page, cover, sent, answer } = await start();
  cover.select();
  await type('-3');
  await press('Tab');
  const reason = 'Cover cannot be −3 mm. Cover must be positive. Enter a larger value.';
  answer(10, { row: 7, at: 0, text: '-3', state: 'refused', held: '50', reason });
  const descriptions = cover.getAttribute('aria-describedby').split(' ').map(id => page.document.getElementById(id).textContent);
  equal([cover.value, cover.getAttribute('aria-invalid'), descriptions], ['-3', 'true', ['If blank · 75 mm', reason]]);
  cover.focus();
  await press('Escape');
  equal([cover.value, sent('typed').at(-1).back, cover.matches('[aria-invalid=true]')], ['50', true, false]);
});

test('Record finish takes a restored draft', async () => {
  const { page, cover } = await start({ ...inputs, draft: { row: 7, at: 0, text: '72' } });
  equal(cover.value, '72');
  page.say({ t: 'finish', v: 1, turn: 5 });
  equal(page.sent.slice(-2).map(m => [m.t, m.text ?? m.turn]), [['typed', '72'], ['finished', 5]]);
});

test('Record selection survives refresh and answers', async () => {
  const { cover, length, page, get, answer } = await start();
  const unit = get('.dropdown');
  for (const value of ['6', '7']) {
    cover.select();
    await type(value);
    await press('Enter');
  }
  await type('123');
  length.setSelectionRange(1, 2);
  page.frameElement.style.width = '600px';
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 216, left: false, expanded: true, edge: null } });
  await new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 216, left: false, expanded: false, edge: null } });
  equal(page.sent.filter(m => m.t === 'typed').length, 2);
  page.say(editing);
  page.say(inputs);
  answer(10, { row: 7, at: 0, text: '6' }, { row: 7, at: 1, text: '9' });
  equal([cover.value, length.value, length.selectionStart, length.selectionEnd], ['7', '123', 1, 2]);
  equal([page.document.activeElement === length, get('.dropdown') === unit], [true, true]);
  answer(11, { row: 7, at: 0, text: '7.0' });
  equal([cover.value, length.value, length.selectionStart], ['7.0', '123', 1]);
});

test('Record undo and redo respect drafts', async () => {
  const { cover, sent } = await start();
  cover.focus();
  await press('Ctrl+z');
  await press('Ctrl+y');
  await type('2');
  await press('Ctrl+z');
  equal([sent('undo').map(m => m.page), sent('redo').length], [[editing.page], 1]);
});

test('Record keeps a refusal supplied on the answer', async () => {
  const { page, cover, get } = await start();
  cover.select();
  await type('0');
  await press('Enter');
  const reason = 'Cover cannot be 0 mm. Cover must be positive. Enter a larger value.';
  page.say({ t: 'answer', v: 1, id: inputs.id, edit: 10, state: 'refused', reason, cells: [] });
  equal([cover.value, get('.record-note')?.textContent], ['0', reason]);
  cover.focus();
  await press('Escape');
  equal(cover.value, '50');
});

test('Record Enter selects the text of the next field', async () => {
  const { page, cover, length } = await start({ ...inputs, rows: [{ ...inputs.rows[0], texts: ['50.0', '9', '', '', '', 'mm'] }] });
  cover.focus();
  await press('Enter');
  await type('4');
  equal([page.document.activeElement === length, length.value], [true, '4']);
  equal(['autocomplete', 'spellcheck', 'maxlength'].map(name => length.getAttribute(name)), ['off', 'false', '32767']);
});

test('Record undo leaves the keyboard with who types on', async () => {
  const { page, cover, length, sent } = await start();
  const go = edit => page.say({ t: 'go', v: 1, page: editing.page, table: editing.id, row: 7, column: 'C0', edit });
  const active = () => page.document.activeElement;
  length.focus();
  await press('Ctrl+z');
  await type('9');
  go(10);
  equal([active() === length, length.value, sent('typed')], [true, '9', []]);
  await press('Enter');
  const next = active();
  go(10);
  equal([sent('typed').map(m => m.edit), active() === next], [[11], true]);
  go(12);
  equal(active() === cover, true);
});

test('Record keeps half a text when the window is left', async () => {
  const { page, cover, sent } = await start();
  cover.select();
  await type('6');
  cover.dispatchEvent(new page.FocusEvent('focusout', { bubbles: true }));
  equal([cover.value, sent('typed')], ['6', []]);
  await type('0');
  await press('Tab');
  equal(sent('typed').map(m => m.text), ['60']);
});

test('Record box fills only when it is on', async () => {
  const { page, get, answer } = await start();
  const box = get('[role=checkbox]');
  box.style.setProperty('--button-main', 'rgb(1, 2, 3)');
  const said = () => [box.getAttribute('aria-checked'), box.textContent,
    page.getComputedStyle(box, '::before').backgroundColor === 'rgb(1, 2, 3)'];
  const states = [said()];
  for (const text of ['TRUE', 'FALSE', 'maybe']) {
    answer(9, { row: 7, at: 2, text });
    states.push(said());
  }
  equal(states, [['mixed', 'Blank', false], ['true', 'On', true], ['false', 'Off', false], ['mixed', 'maybe', false]]);
});

test('Record unit in use, its faults and a move to it', async () => {
  const { page, cover, length, get, sent, answer } = await start();
  const unit = get('.dropdown'), said = element => element.getAttribute('aria-describedby').split(' ')
    .map(id => page.document.getElementById(id).textContent);
  equal([length.value, length.closest('td').textContent], ['', 'mm']);
  answer(9, { row: 7, at: 0, text: '50', mark: 'warning', note: 'Low.' }, { row: 7, at: 5, text: '', mark: 'error', note: 'No unit.' },
    { row: 8, at: 0, text: '1' });
  equal([cover.value, unit.textContent, said(cover), said(unit)],
    ['50', 'mm', ['If blank · 75 mm', 'Low.'], ['If blank · 75 mm', 'No unit.']]);
  equal([...page.document.querySelectorAll('.record-note td')].map(td => td.dataset.tone), ['warning', 'error']);
  await click(unit);
  equal([...page.document.querySelectorAll('[role=option]')].map(option => option.textContent), ['mm', 'cm']);
  await press('Enter');
  equal([sent('typed'), sent('clear')], [[], []]);
  page.say({ t: 'go', v: 1, page: editing.page, table: editing.id, row: 7, column: 'C5' });
  equal(sent('select').at(-1).column, 'C5');
});
