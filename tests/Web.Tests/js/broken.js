import { test, equal } from './run.js';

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
