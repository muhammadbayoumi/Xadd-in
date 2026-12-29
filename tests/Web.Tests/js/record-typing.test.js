import { click, equal, press, test, type } from './run.js';
import { openPage } from './page.js';
import { editing, inputs } from './record.data.js';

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
