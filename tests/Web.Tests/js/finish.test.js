import { equal, press, test, type } from './run.js';
import { openPage } from './page.js';
import { full } from './frame.data.js';
import { ducts, sizes } from './tables.js';

async function open() {
  const page = await openPage(1100, 640);
  page.say(full);
  page.say(ducts);
  page.say(sizes);
  await new Promise(resolve => page.requestAnimationFrame(resolve));
  page.document.querySelector('[role=grid]').focus();
  return page;
}

const finish = (page, turn) => page.say({ t: 'finish', v: 1, turn });
const replies = page => page.sent.filter(m => m.t === 'typed' || m.t === 'finished').map(m => m.text ?? m.turn);

test('A draft opens with the row that comes back', async () => {
  const page = await openPage(1100, 640);
  page.say(full);
  const [first, second] = ducts.rows;
  page.say({ ...ducts, rows: [second] });
  page.say({ ...ducts, draft: { row: 1, at: 2, text: '5000' }, rows: [first, second] });
  equal(page.document.querySelector('.table-card input')?.value, '5000');
  finish(page, 1);
  equal(replies(page), ['5000', 1]);
});

test('Finish takes a draft restored in the same turn', async () => {
  const page = await openPage(1100, 640);
  page.say(full);
  page.say({ ...ducts, draft: { row: 1, at: 2, text: '5000' } });
  page.say(sizes);
  finish(page, 7);
  equal(replies(page), ['5000', 7]);
});

test('Finish releases what the cell held back', async () => {
  const page = await open();
  await press('Ctrl+z');
  await press('F2');
  await type('9');
  page.say({ t: 'words', v: 1, text: 'Done' });
  equal(page.document.querySelector('#words').textContent, '');
  finish(page, 19);
  await new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  equal(page.document.querySelector('#words').textContent, 'Done');
  equal(replies(page).at(-1), 19);
});

test('Finish takes both open cells before replying', async () => {
  const page = await openPage(1100, 640);
  page.say(full);
  page.document.querySelector('.top-side button').focus();
  page.say({ ...ducts, draft: { row: 1, at: 2, text: '5000' } });
  page.say({ ...sizes, rows: [{ id: 1, texts: ['A', '200'] }], draft: { row: 1, at: 1, text: '300' } });
  equal(page.document.querySelectorAll('.table-editor:not([hidden])').length, 2);
  finish(page, 8);
  equal(replies(page), ['5000', '300', 8]);
  equal(page.document.querySelectorAll('.table-editor:not([hidden])').length, 0);
});

test('Finish replies with or without an untouched editor', async () => {
  const page = await open();
  finish(page, 4);
  await press('F2');
  equal(page.document.activeElement.matches('.table-editor *'), true);
  finish(page, 5);
  equal(replies(page), [4, 5]);
  equal(page.document.activeElement.matches('[role=grid]'), true);
});

test('Finish takes text before replying and reopens', async () => {
  const page = await open();
  await press('ArrowRight');
  await press('ArrowRight');
  await type('5000');
  finish(page, 12);
  equal(replies(page), ['5000', 12]);
  await type('6');
  finish(page, 13);
  equal(replies(page), ['5000', 12, '6', 13]);
});

test('Finish takes composing text past a held undo', async () => {
  const page = await open();
  await press('Ctrl+z');
  equal(page.sent.some(m => m.t === 'undo'), true);
  await press('F2');
  const box = page.document.activeElement;
  box.dispatchEvent(new page.CompositionEvent('compositionstart', { bubbles: true }));
  box.value = 'طول';
  box.dispatchEvent(new page.InputEvent('input', { bubbles: true, isComposing: true }));
  page.say({ t: 'words', v: 1, text: 'Done' });
  finish(page, 19);
  equal(replies(page), ['طول', 19]);
});

test('Finish takes the box and closes the list', async () => {
  const page = await open();
  for (const key of ['ArrowRight', 'F4', 'C', 'ArrowDown']) await press(key);
  equal(!!page.document.querySelector('.list:popover-open'), true);
  finish(page, 20);
  equal(replies(page), ['C', 20]);
  equal(!!page.document.querySelector('.list:popover-open'), false);
});
