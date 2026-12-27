import { test, equal } from './run.js';
import { openPage } from './page.js';
import { tableOf } from './tables.js';
import { bestTimes, keyTimes, round } from './speed.js';

// No key takes over 50 ms from the key to the painted cell: the owner's condition for this page. A slow result is a slow page,
// not a slow computer: the limit is not raised and no round is added.
const limit = 50;

async function openLong(count) {
  const page = await openPage(1100, 640);
  const rows = Object.fromEntries(Array.from({ length: count / 10 }, (_, index) => [10 * (index + 1), { mark: 'error', note: 'This row has a fault.' }]));
  page.say(tableOf(count, 12, { rows, text: (row, at) => `${row * 1234 + at}.${row}25` }));
  page.document.querySelector('[role="grid"]').focus();
  return page;
}

async function measure(count) {
  const page = await openLong(count), { best } = await bestTimes(page);
  equal([page.document.querySelector('[data-cursor]').parentElement.dataset.row !== '1', best.length], [true, 20]);
  equal(best.flatMap((time, at) => (time > limit ? [`${round[at]} took ${Math.round(time)} ms`] : [])), []);
}

test('500 rows: no key takes over 50 ms', () => measure(500));

test('1,000 rows: no key takes over 50 ms', () => measure(1000));

test('The measure finds a slow key', async () => {
  const page = await openLong(500);
  page.addEventListener('keydown', () => {
    const end = page.performance.now() + 55;
    while (page.performance.now() < end);
  });
  equal((await keyTimes(page, round.slice(0, 3))).map((time) => time > limit), [true, true, true]);
});
