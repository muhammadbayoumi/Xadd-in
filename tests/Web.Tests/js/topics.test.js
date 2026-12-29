import { test, equal, click, press } from './run.js';
import { openPage } from './page.js';
import { frame, record } from './topics.data.js';
import { ducts } from './tables.js';

async function start(data = record, width = 320, model = frame) {
  const page = await openPage(1100, 640);
  const get = selector => page.document.querySelector(selector);
  const all = selector => [...page.document.querySelectorAll(selector)];
  const current = () => get('.sidebar [aria-current=page]');
  const active = () => page.document.activeElement;
  page.say({ t: 'widths', v: 1, sidebar: { width, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  page.say(model);
  page.say(data);
  page.sent.length = 0;
  return { page, get, all, current, active, back: () => get('.sidebar > button:first-child') };
}

test('Topics replace pages above the account', async () => {
  const { get, all, current, back } = await start();
  equal(get('.sidebar nav').ariaLabel, 'Settings topics');
  equal(back().textContent, 'Back to RebarX');
  equal([...back().querySelectorAll('path')].map(p => p.getAttribute('d')), ['m12 19-7-7 7-7', 'M19 12H5']);
  equal(all('.nav-heading').map(h => h.textContent), ['Materials', 'Detailing']);
  equal(current().textContent, 'Concrete');
  equal(!!current().querySelector('svg circle'), true);
  equal(get('.nav-foot').getBoundingClientRect().bottom, 640);
  equal(get('.top-title').textContent.endsWith('Settings'), true);
});

test('Narrow rows keep counts and faults', async () => {
  const { get, all } = await start(record, 216);
  equal(all('.nav-count').map(c => [c.dataset.tip, c.ariaLabel]), [1, 2].map(n => Array(2).fill(n + ' project override' + (n === 1 ? '' : 's'))));
  const issue = get('[aria-label="Has issues"] svg'), words = all('nav .nav-row .fade')[2];
  equal([words.scrollWidth > words.clientWidth, issue.getBoundingClientRect().width, issue.getBoundingClientRect().right < 216], [true, 15, true]);
});

test('Levels keep the table and return focus silently', async () => {
  const { page, get, active, current, back } = await start();
  page.say({ ...ducts, page: record.page, id: record.id, tables: [record.id] });
  const grid = get('[role=grid]');
  await click(back());
  equal([active() === current(), !!current().querySelector('.nav-chevron')], [true, true]);
  page.say({ ...record, undo: true });
  page.say(frame);
  equal(get('.sidebar nav').ariaLabel, 'Pages');
  await click(current());
  equal([active() === current(), current().textContent, !!grid && get('[role=grid]') === grid], [true, 'Concrete', true]);
  equal(page.sent.filter(m => ['topic', 'open'].includes(m.t)), []);
});

test('Topic keys and history share the current row', async () => {
  const { page, get, active, current, back } = await start();
  current().focus();
  for (const [key, title] of [['End', 'Minimum reinforcement spacing'], ['ArrowUp', 'Steel'], ['Home', 'Concrete'], ['s', 'Steel']]) {
    await press(key);
    equal(active().querySelector('.fade').textContent, title);
  }
  await press('Enter');
  equal(active() === current(), true);
  equal(get('.top-title').textContent.endsWith('Settings'), true);
  await click(back());
  page.say({ t: 'topic', v: 1, page: record.page, topic: 'a' });
  equal(current().textContent, 'Concrete');
  equal(page.sent.filter(m => m.t === 'topic').map(m => [m.page, m.table, m.topic]), [[record.page, record.id, 'b']]);
});

test('Only the matching page has topics', async () => {
  const { page, get, all, current, back, active } = await start();
  await click(back());
  await click(all('.nav-row[data-level="3"]')[0]);
  equal(page.sent.filter(m => m.t === 'open').map(m => m.page), ['ducts']);
  page.say({ ...frame, open: { ...frame.open, page: 'ducts' } });
  equal(get('.sidebar nav').ariaLabel, 'Pages');
  page.say(frame);
  equal(get('.sidebar nav').ariaLabel, 'Pages');
  page.say(record);
  equal(current().textContent, 'Concrete');
  current().focus();
  page.say({ ...frame, projects: [], open: null });
  equal([get('.sidebar nav').ariaLabel, active().matches('.nav-row')], ['Pages', true]);
});

test('Topic scroll leaves room and text stays text', async () => {
  const title = '<img src=x onerror=alert(1)>';
  const topics = Array.from({ length: 40 }, (_, i) => ({ ...record.topics[0], group: title, title, id: String(i) }));
  const { get, current } = await start({ ...record, opening: '38', topics });
  equal([get('.nav-heading').textContent, current().textContent, !!get('.sidebar img')], [title, title, false]);
  const nav = get('.sidebar nav').getBoundingClientRect(), row = current().getBoundingClientRect();
  equal(row.top >= nav.top + 12 && row.bottom <= nav.bottom - 12, true);
  const last = get('.sidebar nav').lastElementChild.querySelector('button');
  last.click();
  equal(current().getBoundingClientRect().bottom <= nav.bottom - 12, true);
});

test('Pages keep their scroll and folds', async () => {
  const model = structuredClone(frame);
  const project = model.projects[0];
  const other = { ...structuredClone(project), id: 'other', title: 'Other' };
  model.projects.unshift(other);
  for (let i = 0; i < 30; i++) project.elements[0].pages.push({ id: String(i), title: String(i), count: null, section: null });
  const { get, current, back } = await start(record, 320, model);
  await click(back());
  await click(get('[data-project=other] .nav-row'));
  get('.navigation').scrollTop = 100;
  await click(current());
  await click(back());
  equal([get('.navigation').scrollTop, get('[data-project=other] .nav-row').ariaExpanded], [100, 'true']);
});

test('A folded sidebar keeps the scroll of the pages', async () => {
  const model = structuredClone(frame);
  for (let i = 0; i < 40; i++) model.projects[0].elements[0].pages.push({ id: String(i), title: String(i), count: null, section: null });
  const { page, get, current, back } = await start(record, 320, model);
  const fold = width => page.say({ t: 'widths', v: 1, sidebar: { width, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  await click(back());
  get('.navigation').scrollTop = 60;
  await new Promise(done => page.requestAnimationFrame(() => page.requestAnimationFrame(done)));
  fold(0);
  page.say({ t: 'topic', v: 1, page: record.page, topic: 'b' });
  fold(320);
  equal(current().textContent, 'Steel1');
  await click(back());
  equal(get('.navigation').scrollTop, 60);
  await click(current());
  fold(0);
  page.sent.length = 0;
  back().click();
  equal(page.sent.map(m => [m.t, m.button]), [['press', model.sidebar.press]]);
  fold(320);
  equal([get('.sidebar nav').ariaLabel, get('.navigation').scrollTop], ['Pages', 60]);
});

test('Back keeps an open cell and its draft', async () => {
  const { page, get, back, current } = await start();
  page.say({ ...ducts, page: record.page, id: record.id, tables: [record.id] });
  await click(get('tr[data-row] td[data-at]'));
  await press('F2');
  const input = get('.table-editor input');
  equal(input === page.document.activeElement, true);
  await press('x');
  const draft = input.value;
  await click(back());
  equal([input.parentElement.hidden, input.value], [false, draft]);
  await click(current());
  equal([input.parentElement.hidden, input.value], [false, draft]);
  equal(page.sent.filter(m => m.t === 'typed'), []);
});
