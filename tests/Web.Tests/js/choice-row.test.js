import { click, equal, press, test, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';
import { tableOf } from './tables.js';

const fault = 'Duct D-02 has no size.';
const run = (words, value = '', kind = 'typed', says = null) => ({ words, value, kind, says });
const choice = { label: 'Duct', chosen: 'D-01',
  items: ['D-01', 'D-02', 'D-03'].map(text => ({ text, error: text === 'D-02' ? fault : null })),
  line: [run('D-01'), run('size ', 'A'), run('', '4200 mm'), run('', '2 fittings', 'derived', 'Count')] };

async function open() {
  const page = await openPage(1100, 640);
  const show = (row, state = 'content') => page.say({ ...frame, open: { ...frame.open, page: 'fittings' },
    page: { ...frame.page, choice: row, state } });
  show(choice);
  const find = selector => page.document.querySelector('.page ' + selector);
  const items = () => [...page.document.querySelectorAll('.page [role=radio]')];
  return { page, show, find, items };
}

test('A choice value wraps with its unit', async () => {
  const { find } = await open();
  const line = find('.choice-line'), value = line.querySelectorAll('[data-kind]')[1];
  const range = line.ownerDocument.createRange();
  range.selectNodeContents(value);
  line.style.width = (value.getBoundingClientRect().right - line.getBoundingClientRect().left - 10) + 'px';
  equal([value.textContent, range.getClientRects().length], ['4200 mm', 1]);
});

test('A choice line gains an edge only on scroll', async () => {
  const { page, find } = await open();
  for (const id of ['one', 'two']) page.say({ ...tableOf(100), page: 'fittings', tables: ['one', 'two'], id });
  const tables = find('.tables');
  for (const token of ['--color-card', '--color-border']) find('.page-body').style.setProperty(token, 'currentColor');
  const shadow = () => page.getComputedStyle(find('.choice-row')).boxShadow;
  const heading = page.getComputedStyle(find('th')).boxShadow;
  equal(heading !== 'none', true);
  equal(shadow(), 'none');
  tables.scrollTop = 50;
  await until(() => tables.scrollTop > 0);
  await until(() => shadow() === heading);
  tables.scrollTop = 0;
  await until(() => shadow() === 'none');
});

test('A choice line stays over what scrolls', async () => {
  const { page, find } = await open();
  for (const id of ['one', 'two']) page.say({ ...tableOf(100), page: 'fittings', tables: ['one', 'two'], id });
  const row = find('.choice-row'), tables = find('.tables'), key = find('td[data-at="0"]');
  // The edge itself takes no point. So the row reaches a little over the tables, and what lies on top there is asked for.
  row.style.marginBottom = '-4px';
  const { left } = key.getBoundingClientRect(), y = row.getBoundingClientRect().bottom - 2;
  // A heading passes under the edge first, then the rows with their key.
  const top = find('th').getBoundingClientRect().bottom - tables.getBoundingClientRect().top;
  for (const down of [top - 10, top + 100]) {
    tables.scrollTop = down;
    await until(() => tables.hasAttribute('data-scrolled'));
    equal([down, ...[left + 10, left + 200].map(x => row.contains(page.document.elementFromPoint(x, y)))], [down, true, true]);
  }
});

test('Ducts show one fault and four parts', async () => {
  const { page, find, items } = await open();
  equal(items().map(item => item.textContent), ['D-01', 'D-02', 'D-03']);
  equal(items().map(item => !!item.querySelector('svg')), [false, true, false]);
  equal([items()[1].dataset.tip, items()[1].ariaDescription], [fault, fault]);
  equal(find('[role=radiogroup]').ariaLabel, 'Duct');
  const line = find('.choice-line');
  equal(line.textContent, 'D-01 · size A · 4200 mm · 2 fittings');
  equal([...line.querySelectorAll('[data-kind]')].map(el => page.getComputedStyle(el).fontStyle), ['normal', 'normal', 'italic']);
  equal([line.lastElementChild.dataset.tip, line.lastElementChild.ariaDescription], ['Count', 'Count']);
});

test('Contrast uses the CanvasText sent by the window', async () => {
  const { page, show } = await open();
  const ink = 'rgb(246, 247, 248)';
  page.say({ t: 'theme', v: 1, id: 'contrast', contrast: true, dark: false, values: {
    '--color-foreground': ink, '--color-muted-foreground': ink, '--color-tertiary-foreground': ink } });
  show({ ...choice, line: [...choice.line, run('', 'A', 'inherited')] });
  const parts = page.document.querySelectorAll('.choice-label, .choice-line, .choice-line [data-kind]');
  equal([...parts].map(el => page.getComputedStyle(el).color), Array(6).fill(ink));
});

test('Only a frame moves the mark and arrows wrap', async () => {
  const { page, show, items } = await open();
  const before = items();
  equal(before.length, 3);
  for (const [from, to] of [[0, 1], [1, 2], [2, 0]]) {
    if (from === 0) await click(before[to]);
    else await press('ArrowRight');
    const chosen = before[to].value;
    equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, page: 'fittings', tab: '', what: 'choice', value: chosen });
    equal(before.map(item => item.ariaChecked), before.map((_, i) => String(i === from)));
    show({ ...choice, chosen });
    equal(page.document.activeElement === before[to], true);
    equal(before[to].ariaChecked, 'true');
  }
  const count = page.sent.length;
  await click(before[0]);
  equal(page.sent.length, count);
  show({ ...choice, line: [run('Changed')] });
  equal(before.every((item, i) => items()[i] === item), true);
});

test('A status or line refresh keeps the duct search', async () => {
  const page = await openPage(600, 400);
  const items = Array.from({ length: 30 }, (_, i) => ({ text: 'D-' + String(i + 1).padStart(2, '0'), error: null }));
  const show = (text, line = choice.line, name = 'fittings') => page.say(structuredClone({
    ...frame, open: { ...frame.open, page: name }, status: [{ ...frame.status[0], text }],
    page: { ...frame.page, choice: { ...choice, items, line } },
  }));
  show('Checking');
  const drop = page.document.querySelector('.page .dropdown');
  await until(() => drop.checkVisibility());
  await click(drop);
  const box = page.document.querySelector('.page .list-search input');
  await press('2');
  const search = () => equal([drop.ariaExpanded, box.value, page.document.activeElement === box], ['true', '2', true]);
  search();
  show('Checked');
  search();
  show('Checked', [run('Changed')]);
  search();
  show('Checked', [run('Changed')], 'losses');
  search();
  const option = [...page.document.querySelectorAll('.page [role=option]')].find(el => el.textContent === 'D-12');
  await click(option);
  equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, page: 'losses', tab: '', what: 'choice', value: 'D-12' });
  equal(page.document.activeElement === drop, true);
});

test('Twenty ducts use one dropdown', async () => {
  const { page, show, find } = await open();
  page.say({ t: 'widths', v: 1, sidebar: { width: 220, over: false, edge: null },
    pane: { width: 332, left: false, expanded: false, edge: null } });
  show({ ...choice, items: Array.from({ length: 20 }, (_, i) => ({ text: 'D-' + String(i + 1).padStart(2, '0'), error: null })) });
  const drop = find('.dropdown');
  await until(() => drop.checkVisibility());
  equal(find('[role=radiogroup]').inert, true);
  equal(drop.parentElement.offsetHeight, drop.offsetHeight);
});

test('Row or list by the width leaves no error', async () => {
  const { page } = await open(), seen = [];
  page.addEventListener('error', event => { seen.push(event.message); event.preventDefault(); });
  const picture = () => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
  const widths = (width, expanded) => page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null },
    pane: { width, left: false, expanded, edge: null } });
  // RebarX's four, which have no room beside each other in the narrow pane.
  const titles = ['Elevation and sections', 'Sheet 2', 'Sheet 3', 'Sheet 4'];
  widths(332, false);
  page.say({ ...pane, view: '0', views: titles.map((title, i) => ({ id: String(i), title })) });
  const drop = page.document.querySelector('.pane [aria-label=View].dropdown');
  await until(() => drop.checkVisibility());
  for (const wide of [true, false, true, false]) {
    widths(wide ? 780 : 332, wide);
    await picture();
    await picture();
    equal([wide, drop.checkVisibility(), seen], [wide, !wide, []]);
  }
});

test('The row stays above scrolling tables or goes', async () => {
  const { page, show, find } = await open();
  page.say({ ...tableOf(100), page: 'fittings' });
  const top = el => el.getBoundingClientRect().top;
  const start = top(page.document.querySelector('.page'));
  const group = find('[role=radiogroup]');
  equal(top(group) - start, 14);
  const card = find('[role=grid]').parentElement;
  card.scrollTop = card.scrollHeight;
  await until(() => card.scrollTop > 0);
  equal(top(group) - start, 14);
  for (const state of ['content', 'empty', 'loading']) {
    show(state === 'content' ? null : choice, state);
    equal([find('.choice-row'), top(find('.page-body'))], [null, start]);
  }
});

test('Both lines describe inherited values as text', async () => {
  const { page, show, items } = await open();
  const text = '<img src=x onerror=window.ran=true>';
  const row = { ...choice, chosen: text, items: [{ text, error: null }], line: [run('', text, 'inherited', 'Source')] };
  show(row);
  page.say({ ...pane, choice: row });
  equal(items()[0].textContent, text);
  for (const region of ['.page', '.pane']) {
    const value = page.document.querySelector(region + ' .choice-line [data-kind]');
    equal([value.textContent, value.dataset.tip, value.ariaDescription, page.getComputedStyle(value).fontStyle],
      [text + ' ↓', 'Source', 'Source', 'italic']);
  }
  equal([page.document.querySelector('img'), !!page.ran], [null, false]);
});
