import { click, equal, press, test } from './run.js';
import { openPage } from './page.js';
import { editing, inputs, literal } from './record.data.js';
import { frame } from './topics.data.js';

async function start(faultsTab) {
  const page = await openPage(1100, 640);
  page.say(frame);
  page.say({ ...editing, faultsTab });
  page.say(inputs);
  const answer = cells => page.say({ t: 'answer', v: 1, id: inputs.id, edit: 9, cells });
  answer([{ row: 7, at: 0, text: '50', mark: 'warning', note: literal },
    { row: 7, at: 5, text: 'mm', mark: 'error', note: 'Check the unit.' }]);
  page.sent.length = 0;
  return { page, answer, get: selector => page.document.querySelector(selector) };
}

test('A fault selects its column before opening its tab', async () => {
  const { page, answer, get } = await start('checks');
  const buttons = [...page.document.querySelectorAll('.record-note button')];
  equal(buttons.map(button => button.textContent), [literal, 'Check the unit.']);
  equal(get('.record-note img'), null);
  const route = () => page.sent.splice(0).filter(m => m.t === 'select' || m.t === 'open')
    .map(m => m.t === 'select' ? [m.t, m.table, m.row, m.column] : [m.t, m.project, m.page, m.tab]);
  await click(buttons[1]);
  equal(page.sent.find(m => m.t === 'select').fault, true);
  equal(route(), [['select', inputs.id, 7, 'C5'], ['open', frame.open.project, '', 'checks']]);
  buttons[0].focus();
  await press('Enter');
  equal(route(), [['select', inputs.id, 7, 'C0'], ['open', frame.open.project, '', 'checks']]);
  page.say({ t: 'go', v: 1, page: editing.page, table: inputs.id, row: 7, column: 'C5' });
  equal(page.document.activeElement === get('.record-value .dropdown'), true);
  answer([{ row: 7, at: 0, text: '50' }, { row: 7, at: 5, text: 'mm' }]);
  equal(get('.record-note'), null);
});

test('A record without a faults tab keeps plain notes', async () => {
  const { page, get } = await start();
  equal(get('.record-note button'), null);
  equal(get('.record-note').textContent, literal);
  await click(get('.record-note td'));
  equal(page.sent.some(m => m.t === 'open'), false);
});

test('A refused edit stays with the field', async () => {
  const { page, answer, get } = await start('checks');
  const reason = 'The value was not saved. The unit is missing. Choose a unit.';
  answer([{ row: 7, at: 5, text: 'mm', state: 'refused', reason }]);
  const cell = [...page.document.querySelectorAll('.record-note td')].find(td => td.textContent === reason);
  equal(cell.querySelector('button'), null);
  await click(cell);
  equal(page.document.activeElement === get('.record-value .dropdown'), true);
  equal(page.sent.some(m => m.t === 'open'), false);
});
