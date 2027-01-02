import { click, equal, press, test, type, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './topics.data.js';
import { choices, inputs, literal } from './record.data.js';

async function start(width = 1100, data = choices) {
  const page = await openPage(width, width === 1100 ? 640 : 400);
  page.say({ t: 'widths', v: 1, sidebar: { width: width === 1100 ? 320 : 0, over: false, edge: null },
    pane: { width: 0, left: false, expanded: false, edge: null } });
  for (const message of [frame, data, inputs]) page.say(message);
  const get = selector => page.document.querySelector('.record ' + selector);
  const texts = selector => [...page.document.querySelectorAll('.record ' + selector)].map(x => x.textContent);
  const answer = (edit, reason) => page.say({ t: 'answer', v: 1, id: inputs.id, edit, cells: [],
    state: reason ? 'refused' : undefined, reason });
  const search = async text => { page.document.querySelector('.record-find input').select(); await type(text); };
  return { page, get, texts, search, answer, sent: () => page.sent.filter(m => m.t === 'switch') };
}

test('Choices show words, metadata and a locked line', async () => {
  const { texts, get } = await start();
  equal(texts('thead th'), ['Warning', 'Show', 'Recommended']);
  equal(texts('th[colspan]'), ['First', 'Second']);
  equal(texts('th[scope=row]')[0].includes('A-01 · Info'), true);
  equal(texts('th[scope=row]')[2].split(literal).length, 3);
  equal(get('img'), null);
  equal(texts('[role=checkbox]'), ['On']);
  equal(texts('.record-value .dropdown'), ['Medium']);
  const lock = get('tbody svg rect').closest('tr');
  equal([lock.querySelector('button'), lock.querySelector('td').textContent], [null, 'Always on']);
  equal(lock.querySelector('.record-blank').textContent, '');
  equal(texts('.record-blank button'), ['Reset']);
});

test('A box switches now and a refusal restores it', async () => {
  const { get, sent, answer } = await start();
  const box = get('[role=checkbox]');
  await click(box);
  const { t, v, page, table, topic, line, option, edit } = sent()[0];
  equal([t, v, page, table, topic, line, option, edit], ['switch', 1, inputs.page, inputs.id, 'b', 'A-01', 1, 10]);
  equal([box.ariaChecked, box.textContent], ['false', 'Off']);
  const reason = 'The option cannot change. The project is locked. Unlock the project.';
  answer(10, reason);
  equal([box.ariaChecked, box.textContent, get('.record-note').textContent], ['true', 'On', reason]);
  await click(box);
  equal(get('.record-note'), null);
});

test('List and reset keep the latest choice', async () => {
  const { get, sent, answer } = await start();
  const list = get('.record-value .dropdown');
  // The option that stands is not sent again.
  await click(list);
  await press('Enter');
  await click(list);
  await press('End');
  await press('Enter');
  equal(list.textContent, 'High');
  await click(get('.record-blank button'));
  equal(sent().map(m => [m.line, m.option, m.edit]), [['A-02', 2, 10], ['A-02', 0, 11]]);
  answer(10);
  equal([list.textContent, !!get('.record-dot')], ['Low', true]);
  answer(11);
  equal([list.textContent, get('.record-dot')], ['Low', null]);
});

test('Group picker limits rows and restores all', async () => {
  const { get, texts } = await start();
  const picker = get('.dropdown');
  equal(picker.textContent, 'All groups');
  for (const [key, count] of [['End', 1], ['Home', 3]]) {
    await click(picker);
    await press(key);
    await press('Enter');
    equal(texts('th[scope=row]').length, count);
  }
});

test('Search draws an editable choice under its topic', async () => {
  const { search, get, texts, sent } = await start();
  await search('A-01 exceeds');
  equal(texts('th[colspan]'), ['Warnings']);
  equal(get('.dropdown'), null);
  await click(get('[role=checkbox]'));
  equal(sent()[0].line, 'A-01');
});

test('Mixed results share heads and keep controls', async () => {
  const { search, get, texts } = await start();
  await search('air');
  equal(texts('thead th'), ['Setting', 'Project value', 'If blank / Recommended']);
  equal(texts('th[colspan]'), ['Loads', 'Warnings']);
  equal(!!get('[role=checkbox]'), true);
  await search(' ');
  await click(get('header [aria-pressed]'));
  equal(texts('th[colspan]'), ['Loads', 'Warnings']);
  equal(texts('.record-blank button'), ['Clear', 'Reset']);
  equal(texts('.dropdown'), ['mm', 'Medium']);
});

test('Long choices scroll under headings and fit', async () => {
  const data = structuredClone(choices), lines = data.topics[1].choices;
  lines.items = Array.from({ length: 60 }, (_, i) => ({ ...lines.items[i % 3], id: String(i) }));
  for (const width of [1100, 600, 440]) {
    const { get, texts } = await start(width, data);
    const pane = get('header').parentElement;
    equal(texts('th[scope=row]').length, 60);
    equal(pane.scrollWidth, pane.clientWidth);
    equal(get('.record-blank strong').textContent, 'Recommended · ');
    pane.scrollTop = 600;
    equal(pane.scrollTop, 600);
    if (width === 1100) equal(get('thead').getBoundingClientRect().top, get('header').getBoundingClientRect().bottom);
    if (width === 440) equal(get('.record-blank').offsetLeft, get('.record-value').offsetLeft);
  }
});

test('A narrow topic starts at the top and shows faults', async () => {
  const data = structuredClone(choices);
  data.topics[1].choices.items[0].words = 'A longer sentence about the rate and the limit. '.repeat(3);
  const { get, page } = await start(440, data);
  const pane = get('header').parentElement;
  equal(pane.scrollTop, 0);
  const box = get('[role=checkbox]');
  await click(box);
  const reason = 'The option cannot change. The project is locked. Unlock the project.';
  page.say({ t: 'answer', v: 1, id: inputs.id, edit: 10, cells: [{ row: 7, at: 1, text: '', state: 'refused', reason }] });
  equal(box.textContent, 'On');
  equal(get('.record-note').textContent, reason);
  equal(get('.record-note').getBoundingClientRect().bottom <= pane.getBoundingClientRect().bottom + 1, true);
});

test('A Reset under a line that goes is not lost', async () => {
  const data = structuredClone(choices), [first, second] = data.topics[1].choices.items;
  first.chosen = 1;
  const { page, get, texts, sent, answer } = await start(1100, data);
  await click(get('header [aria-pressed]'));
  const names = () => texts('.choice th').map(text => text.slice(0, 5));
  equal(names(), ['Air f', 'Speed']);
  await click(get('.choice .record-blank button'));
  answer(10);
  first.chosen = 0;
  page.say(data);
  equal(names(), ['Air f', 'Speed']);
  equal(texts('.choice .record-blank button').length, 1);
  await click(get('.choice .record-blank button'));
  equal(sent().map(m => [m.line, m.option]), [['A-01', 0], ['A-02', second.usual]]);
  await until(() => names().length === 1);
  equal(names(), ['Speed']);
});

test('A choice that waits can still be refused', async () => {
  const { page, get, answer } = await start();
  const box = get('[role=checkbox]'), value = get('.record-value');
  await click(box);
  page.say({ t: 'answer', v: 1, id: inputs.id, edit: 10, state: 'waiting', cells: [] });
  page.say({ ...inputs, last: 10 });
  equal([box.textContent, value.dataset.state], ['Off', 'waiting']);
  const reason = 'The change could not be saved.';
  answer(10, reason);
  equal([box.textContent, value.dataset.state, get('.record-note').textContent], ['On', undefined, reason]);
  await click(box);
  page.say({ t: 'answer', v: 1, id: inputs.id, edit: 11, state: 'waiting', cells: [] });
  answer(11);
  equal([box.textContent, value.dataset.state, get('.record-note')], ['Off', undefined, null]);
});

test('A choice fault returns without a prior edit', async () => {
  const data = structuredClone(choices);
  data.topics[1].choices.column = 'Shown';
  const { page, get } = await start(1100, data);
  page.say({ t: 'topic', v: 1, page: inputs.page, topic: 'a' });
  page.say({ t: 'go', v: 1, page: inputs.page, table: inputs.id, row: 7, column: 'Shown' });
  equal(get('h2').textContent, 'Warnings');
  equal(page.document.activeElement.getAttribute('aria-label'), 'Air flow');
  equal(page.sent.filter(m => m.t === 'select').at(-1).column, 'Shown');
});

test('Undo of a choice goes to its line', async () => {
  const data = structuredClone(choices), items = data.topics[1].choices.items;
  data.topics[1].choices.column = 'Shown';
  const go = { t: 'go', v: 1, page: inputs.page, table: inputs.id, row: 7, column: 'Shown', line: 'A-02', edit: 10 };
  const back = chosen => { items[1].chosen = chosen; return structuredClone(data); };
  const { page, get, sent } = await start(1100, back(2));
  const active = () => page.document.activeElement.getAttribute('aria-label');
  // From another topic, and from a group that does not hold the line.
  page.say({ t: 'topic', v: 1, page: inputs.page, topic: 'a' });
  page.say(go);
  equal([get('h2').textContent, active()], ['Warnings', 'Speed']);
  await click(get('.dropdown'));
  await press('End');
  await press('Enter');
  equal(get('.record-value .dropdown'), null);
  page.say(back(0));
  page.say({ ...go, edit: 11 });
  equal([get('.record-value .dropdown').textContent, active()], ['Low', 'Speed']);
  // Who has chosen since the undo has gone on.
  await click(get('[role=checkbox]'));
  equal(sent().length, 1);
  page.say(back(1));
  page.say({ ...go, edit: sent()[0].edit - 1 });
  equal(active(), 'Air flow');
});

test('Rows named choice are no button track', async () => {
  const { page, get } = await start();
  const theme = id => page.say({ t: 'theme', v: 1, id, dark: false, contrast: id === 'contrast',
    values: { '--color-tertiary': 'rgb(1, 1, 1)', '--color-ring': 'rgb(9, 9, 9)' } });
  const row = get('tr.choice'), style = page.getComputedStyle(row);
  theme('clay.light');
  equal([style.display, style.backgroundColor, style.borderRadius], ['grid', 'rgba(0, 0, 0, 0)', '0px']);
  theme('contrast');
  await press('Tab');
  row.focus();
  equal([row.matches(':focus-visible'), style.outlineWidth, style.outlineColor], [true, '2px', 'rgb(9, 9, 9)']);
});
