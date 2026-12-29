import { click, equal, press, test, type, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './topics.data.js';
import { searchable, inputs, literal } from './record.data.js';

async function start(data = searchable, height = 640, table = inputs) {
  const page = await openPage(1100, height);
  page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null },
    pane: { width: 0, left: false, expanded: false, edge: null } });
  for (const message of [frame, data, table]) page.say(message);
  const get = selector => page.document.querySelector(selector);
  const find = () => get('input[aria-label="Find a setting"]');
  const names = () => [...page.document.querySelectorAll('th[scope=row]')].map(th => th.textContent);
  const search = async text => { find().select(); await type(text); };
  const changed = () => get('.record header [aria-pressed]');
  return { page, get, find, names, search, changed, active: () => page.document.activeElement };
}

test('Find words across names, topics and choices', async () => {
  const { search, names, get, page } = await start();
  await search('air');
  equal(names(), ['Air density', 'Air gap']);
  equal(get('.record h2').textContent, 'Search results');
  equal([...page.document.querySelectorAll('.topics .fade')].map(x => x.textContent), ['Loads', 'Spacing']);
  equal(get('.topics [aria-current]'), null);
  await search('AIR den');
  equal(names(), ['Air density']);
  await search('loads');
  equal(names(), ['Air density', 'Joint']);
  await search('tie');
  equal(names(), ['Joint']);
  await search('50');
  equal(names(), []);
  equal(page.sent.filter(m => m.t === 'topic'), []);
});

test('Find a choice by line metadata', async () => {
  const { search, get } = await start();
  await search('warm rate flow H7');
  equal(get('.topics .fade')?.textContent, 'Heating');
});

test('Slash and Enter move to the first result', async () => {
  const { get, find, active, page } = await start();
  get('.topic-back').focus();
  await press('/');
  equal(active() === find(), true);
  await type('gap');
  await press('Enter');
  equal([find().value, get('.record h2').textContent, active().ariaLabel], ['', 'Spacing', 'Air gap']);
  await press('/');
  equal(active().value, '/');
  find().focus();
  await press('Enter');
  equal([active() === find(), get('.record h2').textContent], [true, 'Spacing']);
  equal(page.sent.filter(m => m.t === 'topic').map(m => m.topic), ['b']);
});

test('Pages keep the filters and Escape restores', async () => {
  const { get, find, search, changed, active, names } = await start();
  await click(changed());
  await search('air');
  await click(get('.topic-back'));
  await click(get('.navigation [aria-current=page]'));
  equal([find().value, names(), changed().ariaPressed], ['air', ['Air density', 'Air gap'], 'true']);
  await click(get('.topic-back'));
  await press('/');
  equal(active() === find(), true);
  await press('Escape');
  equal([find().value, changed().ariaPressed, get('.record h2').textContent], ['', 'false', 'Loads']);
});

test('Choosing a matching topic ends both filters', async () => {
  const { get, search, changed, find } = await start();
  await click(changed());
  await search('gap');
  await click(get('.topics button'));
  equal([find().value, changed().ariaPressed, get('.record h2').textContent], ['', 'false', 'Spacing']);
});

test('Changed groups overrides and clears both cells', async () => {
  const table = structuredClone(inputs);
  table.rows[0].texts[5] = 'cm';
  const { get, page, changed, names, active } = await start(searchable, 640, table);
  await click(changed());
  equal([get('.record h2').textContent, changed().textContent], ['Project changes', 'Show all']);
  equal(names(), ['Air density', 'Air gap']);
  equal([...page.document.querySelectorAll('tbody th[colspan]')].map(x => x.textContent), ['Loads', 'Spacing']);
  equal(get('[aria-label="Project override"]').offsetWidth, 7);
  await click(get('.record-blank button'));
  equal(page.sent.filter(m => m.t === 'clear').map(m => [m.rows, m.columns]), [['7', '2:C02:C5']]);
  equal(active().ariaLabel, 'Air density');
  equal(get('.record .dropdown').textContent, 'mm');
  const update = structuredClone(searchable);
  update.topics[0].rows[0].own = false;
  page.say(update);
  equal(names(), ['Air density', 'Air gap']);
  await press('Tab');
  await press('Tab');
  equal(names(), ['Air gap']);
});

test('A press under a row that goes is not lost', async () => {
  // The press under it is on a button, and then on a field, which takes the focus and marks its row at once.
  for (const under of ['.record-blank button', '[aria-label=Joint]']) {
    const data = structuredClone(searchable);
    data.topics[0].rows[1].own = true;
    const { get, page, changed, names } = await start(data);
    await click(changed());
    await click(get('.record-blank button'));
    data.topics[0].rows[0].own = false;
    page.say(data);
    page.say({ t: 'answer', v: 1, id: inputs.id, edit: 10, cells: [{ row: 7, at: 0, text: '', mark: 'warning', note: 'Low.' }] });
    await click(get('.record-note td'));
    await new Promise(resolve => page.setTimeout(resolve, 50));
    equal(names(), ['Air density', 'Joint', 'Air gap']);
    await click(get('.record ' + under));
    equal([page.sent.filter(m => m.t === 'clear').length, !!get('[role=option]')], under.startsWith('.') ? [2, false] : [1, true]);
    await until(() => names().length === 2);
    equal(names(), ['Joint', 'Air gap']);
  }
});

test('A cleared unit is blank until its answer', async () => {
  const table = structuredClone(inputs);
  table.rows[0].texts[5] = 'cm';
  const answer = { t: 'answer', v: 1, id: inputs.id, edit: 10, state: 'refused', reason: 'No.', cells: [] };
  for (const message of [answer, { ...table, last: 10 }]) {
    const { get, page } = await start(searchable, 640, table);
    const unit = get('.record .dropdown');
    await click(get('.record-blank button'));
    equal(unit.textContent, 'mm');
    page.say(message);
    equal(unit.textContent, 'cm');
  }
  const { get } = await start(searchable, 640, table);
  const unit = get('.record .dropdown');
  await click(get('.record-blank button'));
  await click(unit);
  await press('End');
  await press('Enter');
  equal(unit.textContent, 'cm');
});

test('F6 enters a record at its marked or first row', async () => {
  const { get, search, active } = await start();
  await search('gap');
  await press('F6');
  equal(active().ariaLabel, 'Air gap');
});

test('Empty search displays literal text and resets', async () => {
  const { get, search, changed, find, active } = await start();
  await click(get('.record [aria-label=Joint]'));
  await press('Escape');
  await click(changed());
  await search(literal);
  await press('Enter');
  equal(active() === find(), true);
  equal(get('.topics').textContent, 'No matching topics');
  equal(get('.record img'), null);
  equal(get('.empty').textContent, 'No matching settingsShowing changed values.No results for “' + literal + '”.Show all settings');
  await click(get('.empty button'));
  equal([find().value, changed().ariaPressed, get('.record h2').textContent], ['', 'false', 'Loads']);
  equal(active().ariaLabel, 'Joint');
});

test('Changed with no overrides explains the filter', async () => {
  const data = structuredClone(searchable);
  for (const topic of data.topics) for (const row of topic.rows ?? []) row.own = false;
  const { get, changed } = await start(data);
  await click(changed());
  equal(get('.empty').textContent, 'No matching settingsShowing changed values.Show all settings');
});

test('Record heading history follows the record', async () => {
  const { get, page } = await start();
  const undo = get('.record [aria-label=Undo]'), redo = get('.record [aria-label=Redo]');
  equal([undo.disabled, redo.disabled, undo.offsetWidth, redo.offsetHeight], [false, true, 28, 28]);
  await click(undo);
  page.say({ ...searchable, redo: true });
  await click(redo);
  equal(page.sent.filter(m => ['undo', 'redo'].includes(m.t)).map(m => [m.t, m.page]), [['undo', inputs.page], ['redo', inputs.page]]);
});

test('A move enters the field and waiting is marked', async () => {
  const { page, active, get } = await start();
  page.sent.length = 0;
  page.say({ t: 'go', v: 1, page: inputs.page, table: inputs.id, row: 7, column: 'C3' });
  equal(active().ariaLabel, 'Joint');
  equal(page.sent.filter(m => m.t === 'select').map(m => m.column), ['C3']);
  await press('Shift+Tab');
  equal(active().ariaLabel, 'Air density unit');
  page.say({ t: 'rows', v: 1, id: inputs.id, cells: [{ row: 7, at: 0, text: '9', state: 'waiting' }] });
  equal(!!get('.record [data-state=waiting]'), true);
});

test('An arrow moves from one field into the next', async () => {
  const { active, get } = await start();
  get('.record input').focus();
  await press('ArrowDown');
  equal(active().ariaLabel, 'Joint');
});

test('Scrolled results keep the heads that fit', async () => {
  const data = structuredClone(searchable);
  data.topics[0].rows = Array.from({ length: 20 }, (_, i) => ({
    id: String(i), name: 'Air ' + i, control: 'words', own: true,
  }));
  for (const height of [640, 320]) {
    const { get, search } = await start(data, height);
    await search('air');
    const pane = get('.record');
    pane.scrollTop = 600;
    const header = get('.record header').getBoundingClientRect();
    equal(header.top === pane.getBoundingClientRect().top, height === 640);
    equal(get('.record thead').getBoundingClientRect().top,
      height === 640 ? header.bottom : pane.getBoundingClientRect().top);
  }
});
