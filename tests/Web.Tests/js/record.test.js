import { equal, test, press, click } from './run.js';
import { openPage } from './page.js';
import { settings, literal, form, values } from './record.data.js';
import { frame } from './topics.data.js';
import { ducts } from './tables.js';

async function start(height = 640, table = values) {
  const page = await openPage(960, height);
  page.say(form);
  page.say(table);
  const get = selector => page.document.querySelector(selector);
  const go = column => page.say({ t: 'go', v: 1, page: form.page, table: form.id, row: 7, column });
  return { page, get, go, active: () => page.document.activeElement };
}

test('Record draws only the open topic as text', async () => {
  const { get, active } = await start();
  equal(get('.record h2').textContent, literal);
  equal([...get('.record').querySelectorAll('th[scope=col]')].map(h => h.textContent), ['Setting', 'Project value', 'If blank']);
  const rows = [...get('.record').querySelectorAll('th[scope=row]')];
  equal(rows.map(h => h.textContent), ['Field 0', literal, 'Fixed']);
  equal(rows[0].closest('tr') === active(), true);
  equal(rows[0].nextElementSibling.textContent, '0 mm');
  equal(rows[1].nextElementSibling.textContent, literal);
  equal(rows[2].nextElementSibling.textContent, 'On');
  equal(get('.record td:last-child').textContent.endsWith('Off'), true);
  equal(get('.record-note svg').parentElement.textContent, literal);
  equal(!!get('.record img, [role=grid]'), false);
});

test('Record presses and arrows tell Help', async () => {
  const { page, get, active } = await start(640, { ...values, cursor: { row: 7, column: 'C1' } });
  equal(active().querySelector('th').textContent, literal);
  page.sent.length = 0;
  await click(get('.record tbody th'));
  await press('ArrowDown');
  equal(page.sent.filter(m => m.t === 'select').map(m => [m.row, m.column, m.here]), [[7, 'C0', true], [7, 'C1', true]]);
  equal(active().querySelector('th').textContent, literal);
});

test('A fixed row tells Help its own id', async () => {
  const { page } = await start();
  await click([...page.document.querySelectorAll('.record th[scope=row]')][2]);
  equal(page.sent.filter(m => m.t === 'select').at(-1).column, 'fixed');
});

test('Help follows the row that a topic opens on', async () => {
  const { page, go } = await start();
  const told = () => page.sent.splice(0).filter(m => ['topic', 'select'].includes(m.t)).map(m => [m.topic ?? m.column, m.here]);
  equal(told(), [['C0', false]]);
  page.say({ t: 'topic', v: 1, page: form.page, topic: 'b' });
  equal(told(), [['C2', false]]);
  page.say({ ...form, undo: true });
  equal(told(), []);
  go('C1');
  equal(told(), [['a', undefined], ['C1', true]]);
  page.say({ ...values, cursor: { row: 7, column: 'C1' } });
  equal(told(), []);
});

test('The row with the keyboard has the ring', async () => {
  const { page, active } = await start();
  await press('ArrowDown');
  active().style.setProperty('--color-ring', 'rgb(1, 2, 3)');
  const { outlineColor, outlineStyle, outlineWidth, outlineOffset } = page.getComputedStyle(active());
  equal([outlineColor, outlineStyle, outlineWidth, outlineOffset], ['rgb(1, 2, 3)', 'solid', '2px', '-2px']);
});

test('Record pins its heads after another page', async () => {
  const page = await openPage(960, 640);
  const pinned = () => page.document.querySelector('.record').matches('[data-pinned]');
  for (const message of [frame, form, values]) page.say(message);
  equal(pinned(), true);
  page.say({ ...frame, open: { ...frame.open, page: 'ducts' } });
  for (const message of [frame, form, values]) page.say(message);
  equal(pinned(), true);
});

test('Record go clears pinned heads and updates in place', async () => {
  const { page, go, get, active } = await start();
  go('C23');
  const pane = get('.record'), row = active(), top = pane.scrollTop;
  equal(top > 0 && row.getBoundingClientRect().bottom <= pane.getBoundingClientRect().bottom, true);
  equal(get('h2').textContent, 'b');
  for (const t of ['rows', 'answer']) {
    page.say({ t, v: 1, id: form.id, edit: 1, cells: [{ row: 7, at: 23, text: t }] });
    equal([row.querySelector('td').textContent, row === active(), pane.scrollTop], [t, true, top]);
  }
  go('C6');
  equal(active().getBoundingClientRect().top >= get('.record thead').getBoundingClientRect().bottom, true);
  const header = get('.record header').getBoundingClientRect();
  equal(header.top, pane.getBoundingClientRect().top);
  equal(get('.record thead').getBoundingClientRect().top, header.bottom);
  equal(page.sent.filter(m => m.t === 'topic').map(m => m.topic), ['b']);
  page.say({ t: 'topic', v: 1, page: form.page, topic: 'a' });
  equal(pane.scrollTop, 0);
});

test('Record adapts to workspace width and height', async () => {
  const { get, go } = await start(320);
  const pane = get('.record'), row = get('.record tbody tr');
  for (const [width, heads] of [[750, 3], [430, 2], [290, 0]]) {
    pane.style.width = width + 'px';
    equal([...get('.record thead').querySelectorAll('th')].filter(h => h.offsetWidth).length, heads);
    equal(row.scrollWidth <= row.clientWidth, true);
    if (heads < 3) equal(row.innerText.includes('If blank · Off'), true);
  }
  pane.style.width = '750px';
  go('C23');
  equal(get('.record h2').getBoundingClientRect().bottom <= pane.getBoundingClientRect().top, true);
});

test('A table can replace a record and return', async () => {
  const { page, get } = await start();
  page.say({ ...ducts, id: form.id, tables: [form.id] });
  equal([!!get('[role=grid]'), !!get('.record')], [true, false]);
  page.say({ t: 'rows', v: 1, id: form.id, cells: [{ row: 1, at: 0, text: 'Changed' }] });
  equal(get('td[data-at]').textContent, 'Changed');
  page.say(form);
  page.say(values);
  equal([!!get('[role=grid]'), !!get('.record')], [false, true]);
});

test('Record refresh keeps focus and replaces a mark', async () => {
  const { page, active, get, go } = await start();
  go('C1');
  const held = active();
  page.say({ ...form, undo: true });
  const change = { t: 'rows', v: 1, id: form.id };
  const cell = { row: 7, at: 1, text: 'FALSE' };
  page.say({ ...change, cells: [{ ...cell, mark: 'warning', note: 'Check this value.' }] });
  const sign = get('.record-note svg');
  equal(sign.parentElement.textContent, 'Check this value.');
  get('.record').style.setProperty('--color-warning', 'rgb(1, 2, 3)');
  equal(page.getComputedStyle(sign).color, 'rgb(1, 2, 3)');
  page.say({ ...change, cells: [cell] });
  equal([held === active(), held.querySelector('td').textContent, !!get('.record-note svg')], [true, 'Off', false]);
});

test('Topic history is silent and leaves the table open', async () => {
  const page = await openPage(800, 400);
  page.say(settings);
  page.say({ ...ducts, page: settings.page, id: settings.id, tables: [settings.id] });
  const table = page.document.querySelector('[role=grid]');
  equal(!!table, true);
  const topic = { t: 'topic', v: 1, page: settings.page, topic: 'b' };
  page.say(topic);
  page.say({ ...settings, undo: true });
  page.say({ ...topic, page: 'another' });
  page.say({ ...topic, topic: 'missing' });
  page.say({ ...settings, topics: settings.topics.slice(0, 1) });
  equal(page.document.querySelector('[role=grid]') === table, true);
  equal(page.sent.filter(m => m.t === 'topic' || m.t === 'failed'), []);
});
