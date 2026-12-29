import { click, equal, press, test, type } from './run.js';
import { openPage } from './page.js';
import { frame } from './topics.data.js';
import { inputs, searchable, editing, locked, unread, choices } from './record.data.js';

async function start(width = 600, data = searchable, table = inputs) {
  const page = await openPage(width, 400);
  const get = selector => page.document.querySelector(selector);
  const all = selector => [...page.document.querySelectorAll(selector)];
  const size = (width, over = false, pane = 0) => page.say({ t: 'widths', v: 1,
    sidebar: { width, over, edge: null }, pane: { width: pane, expanded: false, left: false, edge: null } });
  size(width >= 1100 ? 320 : 0);
  for (const message of [frame, data, table]) page.say(message);
  return { page, get, all, size, find: () => get('.topic-row input'), list: () => get('.topic-row .dropdown') };
}

test('Back and overlay topic selection', async () => {
  const { get, all, size, page } = await start();
  const back = get('.topic-row button');
  equal([back.ariaLabel, back.dataset.tip, back.offsetWidth, back.offsetHeight], ['Back to RebarX', 'Back to RebarX', 32, 32]);
  await click(back);
  equal([get('.sidebar nav').ariaLabel, get('.topic-row').textContent], ['Pages', 'Settings']);
  await click(get('.topic-row button'));
  size(320, true);
  await click(all('.topics button')[1]);
  equal(page.sent.filter(m => m.t === 'press').map(m => m.button), [frame.sidebar.press, frame.sidebar.press]);
  size(0);
  equal(get('.record h2').textContent, 'Spacing');
});

test('Middle width changes while typing', async () => {
  const { get, page, size } = await start(1400);
  equal(get('.topic-row'), null);
  const field = get('.record input');
  field.select();
  await type('123');
  size(0);
  equal(get('.topic-row').offsetHeight, 45);
  for (const width of [1100, 600, 1100]) {
    page.frameElement.style.width = width + 'px';
    size(width === 600 ? 0 : 320);
    equal([page.document.activeElement === field, field.value], [true, '123']);
  }
  size(0, false, 730);
  const row = get('.topic-row'), style = page.getComputedStyle(row);
  equal([style.columnGap, style.paddingLeft, row.scrollWidth <= row.clientWidth], ['4px', '6px', true]);
});

test('Search and Changed share matching topics', async () => {
  const { find, list, get, all, size, page } = await start();
  await click(get('.record header [aria-pressed]'));
  equal(list().textContent, 'Matching topics');
  await press('/');
  equal(page.document.activeElement === find(), true);
  await type('air');
  size(320);
  equal(get('.sidebar input').value, 'air');
  size(0);
  await click(list());
  equal(all('[role=option]').map(o => [o.textContent.includes(' · 1'), o.ariaSelected]), [[true, 'false'], [true, 'false']]);
  await press('Escape');
  find().focus();
  await type('x');
  equal(list().textContent, 'No results');
  await click(get('.empty button'));
  equal([find().value, list().textContent], ['', 'Loads · 1']);
});

test('Grouped topics open at the top', async () => {
  const data = structuredClone(choices);
  data.topics[0].fault = 'warning';
  const { get, list, all } = await start(440, data);
  get('.record').scrollTop = 90;
  await click(list());
  const first = all('[role=option]')[0];
  equal(['Group', 'Loads · 1', '⚠'].every(text => first.textContent.includes(text)), true);
  await click(first);
  equal([get('.record h2').textContent, get('.record').scrollTop], ['Loads', 0]);
});

test('Short windows leave room for the pinned drawing', async () => {
  for (const width of [600, 1100]) {
    const { get } = await start(width);
    const row = get('.record tbody tr').getBoundingClientRect();
    equal([get('.record header').offsetHeight, row.height, row.bottom + 98 <= get('.record').getBoundingClientRect().bottom], [34, 44, true]);
  }
});

test('Locked values keep units and keyboard navigation', async () => {
  const { get, all, page } = await start(600, editing, locked);
  equal(get('.record-lock').textContent, locked.head.readOnly);
  equal(get('tbody :is(input, textarea, button), [aria-label=Undo]'), null);
  equal(all('tbody td:first-of-type').map(td => td.textContent), ['50 mm', 'On', '9 mm', 'On', 'Tie', 'Notes']);
  get('tr[aria-current=true]').focus();
  await press('ArrowDown');
  equal(page.document.activeElement.querySelector('th').textContent, 'Fixed');
  page.say(inputs);
  equal(!!get('tbody input'), true);
});

test('A locked project says Blank and keeps lines', async () => {
  const table = { ...locked, rows: [{ id: 7, texts: ['50', '', 'FALSE', '', 'First\nSecond', ''] }] };
  const { all } = await start(600, editing, table);
  const values = all('tbody td:first-of-type');
  // An empty unit cell means the first unit, which the record names.
  equal(values.map(td => td.textContent), ['50 mm', 'On', 'Blank', 'Off', 'Blank', 'First\nSecond']);
  equal(values.at(-1).offsetHeight, 2 * values[0].offsetHeight);
});

test('A setting with one value says it', async () => {
  const row = { ...editing.topics[0].rows[2], control: 'words', value: '2400' };
  const { get } = await start(600, { ...editing, topics: [{ ...editing.topics[0], rows: [row] }] });
  equal(get('tbody td').textContent, '2400 mm');
});

test('The lock stands at the edge of its heading', async () => {
  for (const width of [600, 1100]) {
    const { get } = await start(width, editing, locked);
    const [lock, heading] = ['.record-lock', '.record h2'].map(part => get(part).getBoundingClientRect().left);
    equal(lock, heading);
  }
});

test('Back to the pages takes the keyboard with it', async () => {
  const { get, size, page } = await start();
  get('.topic-row button').focus();
  await press('Enter');
  size(320, true);
  equal(page.document.activeElement === get('.side nav [aria-current=page]'), true);
  size(0);
  // Opened by its own button, the sidebar leaves the focus there.
  size(320, true);
  equal(page.document.activeElement === get('.top-side > button'), true);
});

test('Enter in the sidebar over the page finds a row', async () => {
  const { get, size, page } = await start();
  const chosen = () => page.sent.filter(m => m.t === 'select').length, before = chosen();
  size(320, true);
  get('.side .record-find input').focus();
  await type('gap');
  await press('Enter');
  size(0);
  equal([get('.record h2').textContent, page.document.activeElement.ariaLabel, chosen() - before], ['Spacing', 'Air gap', 1]);
  size(320, true);
  get('.side .record-find input').focus();
  size(0);
  equal(page.document.activeElement === get('.top-side > button'), true);
});

test('Locked choices have filters without Reset or Clear', async () => {
  const { get, all, find } = await start(600, choices, locked);
  equal(all('.choice .record-value').map(td => td.textContent), ['On', 'Medium', 'Always on']);
  equal(all('.choice').map(row => row.tabIndex), [0, -1, -1]);
  await click(get('.record header [aria-pressed]'));
  equal(all('th[scope=row]').length, 2);
  equal(get('tbody :is(input, button)'), null);
  find().focus();
  await type('speed');
  equal(all('th[scope=row]').length, 1);
});

test('Unread keeps the topic for recovery', async () => {
  const { page, get } = await start();
  page.say({ t: 'topic', v: 1, page: inputs.page, topic: 'b' });
  page.say(unread);
  equal([get('.empty')?.textContent, get('.sidebar nav').ariaLabel], [unread.head.none, 'Pages']);
  equal(get('.topics, .topic-row, .record'), null);
  page.say(inputs);
  equal([get('.record h2').textContent, !!get('.topics')], ['Spacing', true]);
});

test('A short narrow view fits the first warning', async () => {
  const data = structuredClone(choices), warnings = data.topics[1].choices;
  warnings.note = 'Errors, table checks and export omissions always show. These choices only affect what you see.';
  warnings.items[0] = { ...warnings.items[2], title: 'Unusable value', id: 'V-01',
    words: 'A value is missing, outside its range or does not fit the others. A default may be used.' };
  const { get } = await start(440, data);
  equal(get('.record').scrollTop, 0);
  equal(get('.choice').getBoundingClientRect().bottom <= get('.record').getBoundingClientRect().bottom, true);
});

test('A locked search result is reachable by Tab', async () => {
  const { get, find } = await start(600, searchable, locked);
  find().focus();
  await type('gap');
  equal(get('tbody tr[aria-current]').tabIndex, 0);
});
