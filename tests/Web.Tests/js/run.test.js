import { test, equal, until, open, browser, press, mouse, click } from './run.js';

// The message an action failed with, or null when it did not.
async function refusal(action) {
  try {
    await action();
    return null;
  } catch (error) {
    return error.message;
  }
}

// small.html at 300 by 200, with the focus on its input.
async function small() {
  const page = await open('small.html', 300, 200);
  page.document.getElementById('first').focus();
  return page;
}

test('Equal compares by JSON', async () => {
  equal([1, { a: 'b' }], [1, { a: 'b' }]);
  const message = await refusal(() => equal(1, '1'));
  if (message !== 'got 1, expected "1"') throw new Error(`Got: ${message}`);
});

test('Equal refuses what JSON cannot tell apart', async () => {
  for (const value of [document.body, [document.body], { a: new Set([1]) }, Promise.resolve(1), () => 1]) {
    const message = await refusal(() => equal(value, value));
    if (!message?.startsWith('equal cannot compare [object ')) throw new Error(`Got: ${message}`);
  }
  // An object of the page's frame has the frame's own Object, and is as plain as one of the test's.
  const page = await open('small.html');
  equal(page.JSON.parse('{"a":[1]}'), { a: [1] });
});

test('Until waits, and says what never came', async () => {
  let there = true;
  setTimeout(() => { there = false; }, 100);
  await until(() => !there);
  equal(there, false);
  there = true;
  const message = await refusal(() => until(() => !there, 50));
  if (message !== 'Never true: () => !there') throw new Error(`Got: ${message}`);
  // An async condition is asked for its answer, and not taken for true because a promise itself is true.
  const promised = await refusal(() => until(async () => false, 50));
  if (promised !== 'Never true: async () => false') throw new Error(`Got: ${promised}`);
});

test('A page takes its size and the place of the last', async () => {
  await small();
  const page = await small();
  equal([page.innerWidth, page.innerHeight], [300, 200]);
  equal(page.seen, []);
  equal(document.body.children.length, 1);
  const place = page.frameElement.getBoundingClientRect();
  equal([place.x, place.y, place.width, place.height], [0, 0, 300, 200]);
  equal([innerWidth, innerHeight, devicePixelRatio], [1200, 900, 1]);
});

test('A key press types, moves the focus and presses', async () => {
  const page = await small();
  for (const keyPress of ['a', '+', 'Tab', 'Enter']) await press(keyPress);
  equal([page.document.getElementById('first').value, page.document.activeElement.id], ['a+', 'second']);
  equal(page.seen, [
    ['keydown', true, 'a', false, false],
    ['keydown', true, '+', false, false],
    ['keydown', true, 'Tab', false, false],
    ['keydown', true, 'Enter', false, false],
    ['click', true, 'second', false, false],
  ]);
});

test('A sign is typed, and is not taken for another key', async () => {
  const page = await small();
  const input = page.document.getElementById('first');
  input.value = 'ab';
  input.setSelectionRange(1, 1);
  for (const sign of ['.', '(', '%']) await press(sign);
  equal(input.value, 'a.(%b');
});

test('Half a sign is refused, and Edge goes on', async () => {
  const half = await refusal(() => press('\ud83d'));
  if (half === null) throw new Error('Half a surrogate pair went through as a key.');
  const after = await refusal(() => press('a'));
  if (after !== null) throw new Error(`Edge did not go on after it: ${after}`);
});

test('A key that is not in the table is refused', async () => {
  const page = await small();
  const space = await refusal(() => press('Space'));
  const control = await refusal(() => press('Control+a'));
  if (space !== 'No such key: Space' || control !== 'No such key: Control+a') throw new Error(`Got: ${space} / ${control}`);
  equal(page.seen, []);
});

test('Shift and Ctrl are held with a key', async () => {
  const page = await small();
  for (const keyPress of ['Tab', 'Shift+Tab', 'Ctrl+b', 'Ctrl++']) await press(keyPress);
  equal([page.document.getElementById('first').value, page.document.activeElement.id], ['', 'first']);
  equal(page.seen, [
    ['keydown', true, 'Tab', false, false],
    ['keydown', true, 'Shift', true, false],
    ['keydown', true, 'Tab', true, false],
    ['keydown', true, 'Control', false, true],
    ['keydown', true, 'b', false, true],
    ['keydown', true, 'Control', false, true],
    ['keydown', true, '+', false, true],
  ]);
});

test('A click and the wheel land where they are sent', async () => {
  const page = await small();
  const button = page.document.getElementById('second');
  await click(button);
  const place = button.getBoundingClientRect();
  await mouse('mouseWheel', place.x + place.width / 2, place.y + place.height / 2, { deltaX: 0, deltaY: 100 });
  // Edge answers a wheel command before the page has seen it.
  await until(() => page.seen.length === 2);
  equal(page.seen, [['click', true, 'second', false, false], ['wheel', true, 'second', false, false]]);
});

test('A command that Edge refuses fails', async () => {
  equal(await refusal(() => browser('Runtime.evaluate', { expression: '1 + 1' })), null);
  const message = await refusal(() => browser('Input.nothing'));
  if (message === null || !message.includes('Input.nothing')) throw new Error(`Got: ${message}`);
});

test('Only the files of the tests are reached', async () => {
  // Keep the mode: without it the browser itself refuses to show another site's answer, with the same words.
  const outside = await refusal(() => fetch('https://example.com/', { mode: 'no-cors' }));
  if (outside !== 'Failed to fetch') throw new Error(`Got: ${outside}`);
  equal((await fetch('nothing.js')).status, 404);
});
