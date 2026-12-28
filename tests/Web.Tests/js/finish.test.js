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
