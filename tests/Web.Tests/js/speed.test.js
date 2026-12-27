import { test, equal } from './run.js';
import { openPage } from './page.js';
import { tableOf } from './tables.js';
import { change, draw, piles, plan, shown } from './plan.js';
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

test('Editing with and without 40 answers under 50 ms', async () => {
  const keys = ['2', '5', 'Enter', 'F2', 'ArrowLeft', 'Escape', '7', 'Tab'];
  for (const count of [500, 1000]) {
    const page = await openLong(count);
    for (const busy of [false, true]) {
      let step = 0;
      if (busy) page.addEventListener('keydown', () => {
        if (++step % 2 === 0) page.say({ t: 'answer', v: 1, id: 'made', edit: step / 2,
          cells: Array.from({ length: 40 }, (_, i) => ({ row: 1 + i % 10, at: 8 + Math.floor(i / 10), text: String(step + i) })) });
      });
      const rounds = [];
      for (let n = 0; n < 3; n++) rounds.push(await keyTimes(page, keys));
      equal(page.sent.filter(({ t }) => t === 'typed').length, busy ? 12 : 6);
      equal(keys.filter((_, i) => Math.min(...rounds.map((times) => times[i])) >= limit), []);
    }
  }
});

test('The measure finds a slow key', async () => {
  const page = await openLong(500);
  page.addEventListener('keydown', () => {
    const end = page.performance.now() + 55;
    while (page.performance.now() < end);
  });
  equal((await keyTimes(page, round.slice(0, 3))).map((time) => time > limit), [true, true, true]);
});

test('500 and 1000 rows with 200 choices under 50 ms', async () => {
  const keys = ['F4', 'ArrowDown', 'ArrowDown', 'Enter'];
  const list = Array.from({ length: 200 }, (_, i) => String(i));
  for (const count of [500, 1000]) {
    const page = await openPage(1100, 640), rounds = [];
    page.say(tableOf(count, 12, { head: { columns: [{ list }] } }));
    page.document.querySelector('[role="grid"]').focus();
    for (let n = 0; n < 3; n++) rounds.push(await keyTimes(page, keys));
    equal(page.sent.filter(({ t }) => t === 'typed').map(({ text }) => text), ['1', '1', '1']);
    equal(keys.filter((_, i) => Math.min(...rounds.map((times) => times[i])) >= limit), []);
  }
});

test('D and Enter on the new line under 50 ms', async () => {
  for (const count of [500, 1000]) {
    const page = await openLong(count), rounds = [], keys = ['D', 'Enter'];
    await keyTimes(page, ['Ctrl+End', 'ArrowDown', 'Home']);
    for (let n = 0; n < 3; n++) rounds.push(await keyTimes(page, keys));
    equal(page.sent.filter(({ t }) => t === 'typed').map(({ row }) => row), [-1, -2, -3]);
    equal(keys.filter((_, i) => Math.min(...rounds.map(times => times[i])) >= limit), []);
  }
});

test('Deleting whole rows under 50 ms', async () => {
  for (const count of [500, 1000]) {
    const page = await openPage(1100, 640), rounds = [];
    page.say(tableOf(count, 12, { head: { deletes: true, keys: [0] } }));
    page.document.querySelector('table').focus();
    for (let n = 0; n < 3; n++) rounds.push(await keyTimes(page, ['Shift+ ', 'Delete']));
    equal(page.sent.filter(m => m.t === 'delete').map(m => m.rows), ['1', '1', '1']);
    equal([0, 1].every(i => Math.min(...rounds.map(times => times[i])) < limit), true);
  }
});

test('Copy and paste answer for 1000 rows under 50 ms', async () => {
  const page = await openPage(1100, 640), rounds = [];
  const copied = Array.from({ length: 12 }, (_, i) => 'C' + i);
  page.say(tableOf(1000, 12, { head: { copied } }));
  page.document.querySelector('table').focus();
  for (let n = 0; n < 3; n++) {
    const cells = Array.from({ length: 1000 }, (_, i) => ({ row: i + 1, at: 0, text: 'Row ' + (i + n) }));
    page.addEventListener('paste', () => page.say({ t: 'answer', v: 1, id: 'made', edit: n + 1, cells }), { once: true });
    rounds.push(await keyTimes(page, ['Ctrl+a', 'Ctrl+c', 'Ctrl+v']));
  }
  equal(page.sent.filter(m => m.t === 'paste').map(m => m.edit), [1, 2, 3]);
  equal(page.document.querySelector('[data-cursor]').textContent, 'Row 2');
  const best = [0, 1, 2].map(i => Math.min(...rounds.map(times => times[i])));
  equal(best.filter(ms => ms >= limit), []);
});

// Beside another drawing of the same size, which is read and put in all at once: so no limit in milliseconds, and a slow computer
// changes nothing. PilesPageTests.cs times the keys in the real window.
test('A moved pile takes a part of a new plan', async () => {
  const all = piles(500), page = await shown(plan(all)), layout = () => page.document.querySelector('.drawing svg').getBBox();
  const plans = Array.from({ length: 7 }, (_, i) => plan(change(all, 'P-213', { x: 140 + i })));
  const time = (caption) => plans.map((moved, i) => {
    layout();
    const start = page.performance.now();
    draw(page, moved, caption(i));
    layout();
    return page.performance.now() - start;
  }).sort((a, b) => a - b)[3];
  const anew = time((i) => 'Plan ' + i), again = time(() => 'Plan 6');
  if (again > anew / 3) throw new Error(`A moved pile took ${again.toFixed(1)} ms, and a new plan ${anew.toFixed(1)} ms.`);
});
