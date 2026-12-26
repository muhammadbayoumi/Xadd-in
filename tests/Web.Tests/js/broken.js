import { test, equal, until, press, hold, type } from './run.js';

// Tests that must fail. The name of the file does not end in .test.js, so PageTests does not list them.
test('It passes', () => equal(1, 1));
test('It fails', () => equal(1, 2));
test('It fails later', async () => {
  await null;
  throw new Error('Later');
});
test('It throws a text', () => {
  throw 'Only text';
});
test('It throws nothing', () => {
  throw undefined;
});
test('It waits for ever', () => new Promise(() => {}));
test('It never stops', () => {
  for (;;) ;
});
// A check that fails where no promise carries it: only the event Runtime.exceptionThrown tells of it.
test('It fails in a listener', () => {
  document.body.addEventListener('click', () => equal(1, 2));
  document.body.click();
});
test('It passes not', () => equal(1, 3));
test('It awaits nothing', () => {
  (async () => equal(1, 2))();
});
test('It throws half a sign', () => {
  document.body.addEventListener('click', () => { throw new Error('Half \ud83d'); });
  document.body.click();
});
test('It waits for its listener', () => new Promise((resolve) => {
  document.body.addEventListener('click', () => { equal(1, 2); resolve(); });
  document.body.click();
}));
test('It does not await until', async () => {
  until(() => false);
});
test('It does not await a key', async () => {
  press('a');
});
test('It does not await a text', async () => {
  type('ab');
});
test('It does not await a held key', async () => {
  hold('Shift', () => press('a'));
});
test('It does not await a hold that waits', async () => {
  hold('Shift', () => new Promise(() => {}));
  // Edge has answered the hold's own key by then, so only the hold itself is left to be seen.
  await press('a');
});
test('It awaits until too late', () => {
  // The helper waits first, so its until starts only after the runner's first look.
  (async () => { await new Promise((resolve) => setTimeout(resolve, 1)); await until(() => false); })();
});
