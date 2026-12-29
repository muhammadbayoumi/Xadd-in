import { test, equal, press, click, mouse, until } from './run.js';
import { openPage } from './page.js';
import { full } from './frame.data.js';

const names = ['Tower A (Zone 1)', 'Tower A (Zone 2)', 'Ramp'];
const file = 'a'.repeat(175) + '.xlsx';
const open = { ...full.top[1], label: 'Open…', key: 'Ctrl+O' };
const add = { ...full.top[0], label: 'New project', press: 13 };
const notice = 'Each project is saved as one .xlsx file. Anything else you add to that file is not kept.';

function projects(titles = names) {
  const frame = structuredClone(full);
  frame.top[1] = { ...frame.top[1], label: 'Projects', current: true, press: 14 };
  const rows = titles.map((title, at) => ({
    id: String(at), show: 20 + at, cells: [title, 'Sample', at === 2 ? file : '', 'Not saved yet'],
    close: { ...full.projects[0].menu[1].buttons[0], press: 30 + at },
  }));
  frame.projects = rows.map(({ id, cells }) => ({ ...full.projects[0], id, title: cells[0] }));
  frame.page = { ...frame.page, title: 'Projects', main: null, more: [],
    projects: rows.length ? { open, add, headers: ['Project', 'Product', 'File', 'State'], rows } : null,
    start: rows.length ? null : { title: 'Start or open a project', text: null, notice, choice: null,
      actions: [open, { ...add, emphasis: 'primary', key: null }] } };
  return { ...frame, open: { project: '', page: 'projects', tab: null }, sidePane: null, tabs: [], status: [] };
}

async function show(frame = projects(), width = 1100) {
  const page = await openPage(width, width === 600 ? 400 : 640);
  const get = selector => page.document.querySelector(selector);
  const all = selector => [...page.document.querySelectorAll(selector)];
  const say = next => page.say(structuredClone(next));
  say({ t: 'widths', v: 1, sidebar: { width: width === 600 ? 0 : 320, over: false, edge: { least: 200, most: 400 } },
    pane: { width: 0, left: false, expanded: false, edge: null } });
  say(frame);
  page.sent.length = 0;
  const presses = () => page.sent.splice(0).map(message => message.t === 'press' ? message.button : message.t);
  const current = () => get('tr[data-current] td').textContent;
  return { page, get, all, say, presses, current, active: () => page.document.activeElement };
}

function spreadsheet(titles) {
  const frame = projects(titles);
  const button = { ...open, menu: 40 };
  if (frame.page.projects) frame.page.projects.open = button;
  else frame.page.start.actions[0] = button;
  return frame;
}

const lines = (number, ...labels) => ({ number, buttons: labels.map((label, i) =>
  ({ ...open, label, key: null, press: number * 100 + i })) });
const trigger = '.empty [data-key="Ctrl+O"], .top-row [data-key="Ctrl+O"]';
const menu = '.menu:popover-open';

test('Both buttons ask and Ctrl+O opens a file', async () => {
  for (const frame of [spreadsheet([]), spreadsheet()]) {
    const { get, say, presses, active } = await show(frame);
    const button = get(trigger);
    equal([button.ariaHasPopup, button.ariaExpanded], ['menu', 'false']);
    await press('Ctrl+o');
    equal(presses(), [10]);
    await click(button);
    equal([presses(), get(menu)], [[40], null]);
    say({ ...frame, openLines: lines(1, 'Project file…', 'Tower A.xlsx') });
    equal([button.ariaExpanded, active() === get(menu)], ['true', true]);
    await click(button);
    equal([button.ariaExpanded, get(menu), presses()], ['false', null, []]);
  }
});

test('Open focuses a row only on a new answer', async () => {
  const frame = spreadsheet([]);
  frame.openLines = lines(1, 'Old');
  const { get, say, presses, active } = await show(frame);
  const button = get(trigger);
  button.focus();
  for (const key of ['Enter', ' ', 'ArrowDown', 'ArrowUp']) {
    await press(key);
    say(frame);
    equal([presses(), get(menu)], [[40], null]);
    frame.openLines = lines(frame.openLines.number + 1, 'Off', 'First', 'Last', 'Off');
    for (const i of [0, 3]) frame.openLines.buttons[i].on = false;
    say(frame);
    equal(active().textContent, key === 'ArrowUp' ? 'Last' : 'First');
    await press('Escape');
    say(frame);
    equal([get(menu), active() === button], [null, true]);
  }
});

test('Open retries and renews the same menu', async () => {
  const frame = spreadsheet(), { get, say, presses } = await show(frame);
  await click(get(trigger));
  await click(get(trigger));
  equal(presses(), [40, 40]);
  say({ ...frame, openLines: lines(1, 'First') });
  const box = get(menu);
  equal(box.textContent, 'First');
  say({ ...frame, openLines: lines(2, 'Next') });
  equal([box === get(menu), box.textContent], [true, 'Next']);
  await click(box.querySelector('button'));
  equal(presses(), [200]);
});

test('A late start answer cannot open over the list', async () => {
  const { get, say, presses } = await show(spreadsheet([]));
  await click(get(trigger));
  equal(presses(), [40]);
  say(spreadsheet());
  say({ ...spreadsheet(), openLines: lines(1, 'Late') });
  equal(get(menu), null);
});

test('Workbook names are cut with a whole tooltip', async () => {
  const frame = spreadsheet(), { get, say } = await show(frame, 600);
  await click(get(trigger));
  const name = '<img src=x onerror=alert(1)>';
  say({ ...frame, openLines: lines(1, file, name) });
  const cut = get(menu + ' button span');
  equal([cut.scrollWidth > cut.clientWidth, get('img'), get(menu).textContent], [true, null, file + name]);
  const { x, y } = cut.getBoundingClientRect();
  await mouse('mouseMoved', x + 4, y + 4);
  await until(() => get('.tip')?.textContent === file);
});

test('Start shows the notice and both actions', async () => {
  for (const width of [600, 1100]) {
    const { page, get, all } = await show(projects([]), width);
    equal([page.document.title, get('.empty h2').textContent, get('.empty p').textContent], ['Projects', 'Start or open a project', notice]);
    equal(all('.empty button').map(b => b.textContent), ['Open…', 'New project']);
    equal(!!get('.empty [data-kind=main] svg'), true);
    const room = get('.empty');
    equal([page.getComputedStyle(get('.empty h2')).fontSize, room.scrollWidth, room.scrollHeight],
      ['18px', room.clientWidth, room.clientHeight]);
  }
});

test('Open and New surround a single grid stop', async () => {
  const { get, all, active, presses } = await show();
  equal(all('.top-row button').filter(b => b.checkVisibility()).map(b => b.textContent), ['Open…']);
  await click(get('.top-row [data-kind=plain]'));
  equal(presses(), [10]);
  get('.nav-foot').focus();
  await press('Tab');
  equal(active().matches('.edge'), true);
  await press('Tab');
  equal(active().textContent, 'New project');
  equal(!!active().querySelector('svg'), true);
  await press('Tab');
  equal(active() === get('[role=grid][aria-label="Projects"]'), true);
  equal(all('tbody button').map(b => b.tabIndex), [-1, -1, -1]);
  equal(get('.page-body').hidden, true);
});

test('Four columns fit and the file tooltip is whole', async () => {
  for (const width of [1100, 600]) {
    const { get, all } = await show(projects(), width);
    equal(all('th').map(cell => cell.textContent), ['Project', 'Product', 'File', 'State']);
    equal(all('tbody tr').map(row => [row.cells.length, row.offsetHeight]), [[4, 34], [4, 34], [4, 34]]);
    for (const box of all('.page, .table-card, tbody td:first-child span')) equal(box.scrollWidth <= box.clientWidth, true);
    const cut = get('tbody tr:last-child td:nth-child(3) span');
    equal(cut.scrollWidth > cut.clientWidth, true);
    const { x, y } = cut.getBoundingClientRect();
    await mouse('mouseMoved', x + 4, y + 4);
    await until(() => get('.tip')?.textContent === file);
  }
});

test('Row keys open once and keep the place on close', async () => {
  const frame = projects(), { get, say, presses, current, active } = await show(frame);
  get('[role=grid]').focus();
  equal(current(), names[0]);
  await press('End');
  equal(current(), names[2]);
  await press('ArrowUp');
  equal(current(), names[1]);
  await press('Home');
  await press('ArrowDown');
  await press('Enter', { times: 3 });
  equal(presses(), [21]);
  await press('Delete', { times: 3 });
  equal(presses(), [31]);
  frame.page.projects.rows.splice(1, 1);
  say(frame);
  equal(current(), names[2]);
  frame.page.projects.rows.pop();
  say(frame);
  equal([current(), active() === get('[role=grid]')], [names[0], true]);
  say(projects([]));
  equal(active().textContent, 'New project');
});

test('Close names its project and never opens it', async () => {
  const { get, presses, active } = await show();
  const close = get('tbody tr:last-child button');
  equal([close.ariaLabel, close.ariaDescription, close.offsetWidth], ['Close project', names[2], 28]);
  await click(close);
  equal([presses(), active() === get('[role=grid]')], [[32], true]);
  await click(get('tbody td'));
  equal(presses(), [20]);
});

test('Projects and project pages take their own keys', async () => {
  const { page, say, presses } = await show();
  const taken = [];
  page.document.addEventListener('keydown', e => { if (e.key !== 'Control') taken.push(e.defaultPrevented); });
  await press('Ctrl+n');
  await press('Ctrl+o');
  equal([presses(), taken.splice(0)], [[13, 10], [true, true]]);
  await press('Ctrl+s');
  equal(presses(), []);
  taken.length = 0;
  say({ ...full, keys: [open] });
  for (const key of ['n', 'o', 's']) await press('Ctrl+' + key);
  equal([presses(), taken], [[9, 10, 7], [true, true, true]]);
});

test('Projects stays folded and names remain text', async () => {
  const name = '<img src=x onerror=alert(1)>';
  const frame = projects([name]), { get, all, say } = await show(frame);
  const marked = () => all('.navigation [aria-current=page]').map(row => row.textContent);
  equal([marked(), get('[aria-expanded=true]'), get('tbody td').textContent], [['Projects'], null, name]);
  equal([get('.nav-fold .fade').textContent, get('img')], [name, null]);
  const { x, y } = get('tbody td').getBoundingClientRect();
  await mouse('mouseMoved', x + 10, y + 10);
  await until(() => get('.tip')?.textContent === name);
  equal(get('img'), null);
  say({ ...full, projects: frame.projects, open: { ...full.open, project: '0' } });
  equal([marked(), get('.top-project').textContent, get('img')], [['Ducts2'], name, null]);
});

const without = (at) => {
  const frame = projects();
  frame.projects.splice(at, 1);
  frame.page.projects.rows.splice(at, 1);
  return frame;
};

test('What is pressed again reaches nothing else', async () => {
  const { page, get, say, presses } = await show();
  const { x, y } = get('tbody button').getBoundingClientRect(), at = [x + 14, y + 14];
  await mouse('mouseMoved', ...at);
  for (const clickCount of [1, 2]) {
    await mouse('mousePressed', ...at, { button: 'left', buttons: 1, clickCount });
    await mouse('mouseReleased', ...at, { button: 'left', clickCount });
    say(without(0));
  }
  equal(presses(), [30]);
  say(projects());
  get('[role=grid]').focus();
  await press('Home');
  const start = { ...full, page: { ...full.page, start: projects([]).page.start } };
  page.document.addEventListener('keydown', () => say(start), { once: true });
  await press('Enter', { times: 3 });
  equal(presses(), [20]);
});

test('Another project that goes leaves the current one', async () => {
  const { get, say, current } = await show();
  get('[role=grid]').focus();
  await press('ArrowDown');
  say(without(0));
  equal(current(), names[1]);
});

test('The current row is ringed while it has the keys', async () => {
  const { page, get } = await show();
  const ring = () => page.getComputedStyle(get('tr[data-current]'), '::after').content;
  get('.nav-foot').focus();
  equal(ring(), 'none');
  get('[role=grid]').focus();
  equal(ring(), '""');
});

test('A long list keeps the current row in sight', async () => {
  const { page, get, presses, current } = await show(projects(Array.from({ length: 40 }, (_, at) => `Project ${at}`)), 600);
  const box = selector => get(selector).getBoundingClientRect();
  get('[role=grid]').focus();
  for (const key of ['End', 'Home']) {
    await press(key);
    const row = get('tr[data-current]');
    equal([get('[role=grid]').getAttribute('aria-activedescendant') === row.id, row.ariaSelected], [true, 'true']);
    equal(box('tr[data-current]').top >= box('thead').bottom && box('tr[data-current]').bottom <= box('.table-card').bottom, true);
    equal(box('thead').top, box('.table-card').top + get('.table-card').clientTop);
  }
  await press('Ctrl+Delete');
  get('[role=grid]').dispatchEvent(new page.KeyboardEvent('keydown', { key: 'Enter', bubbles: true, isComposing: true }));
  equal([presses(), current()], [[], 'Project 0']);
});

test('A late answer leaves alone a user who has gone on', async () => {
  const card = { title: 'Save?', text: null, answers: [{ answer: 'cancel', press: 900, label: 'Cancel' }] };
  for (const [key, ask] of [['Escape'], ['Tab'], ['F6'], [null, card]]) {
    const frame = { ...spreadsheet(), ...(ask && { ask }) }, { get, say, active } = await show(spreadsheet());
    await click(get(trigger));
    if (key) await press(key);
    say(frame);
    const at = active();
    say({ ...frame, openLines: lines(1, 'Late') });
    equal([key, get(menu) === null, active() === at], [key, true, true]);
  }
});

test('A held key asks for the workbooks once', async () => {
  for (const key of ['Enter', ' ', 'ArrowDown', 'ArrowUp']) {
    const { get, presses } = await show(spreadsheet());
    get(trigger).focus();
    await press(key, { times: 5 });
    equal([key, presses()], [key, [40]]);
  }
});

test('A later answer does not open a closed menu', async () => {
  const frame = spreadsheet(), { get, say } = await show(frame);
  await click(get(trigger));
  await click(get(trigger));
  say({ ...frame, openLines: lines(1, 'First') });
  await press('Escape');
  say({ ...frame, openLines: lines(2, 'Next') });
  equal(get(menu), null);
});

test('Open has an arrow only where it opens a menu', async () => {
  for (const [frame, arrow] of [[spreadsheet(), true], [projects(), false]]) {
    const { get } = await show(frame), button = get(trigger), mark = button.querySelector('span + svg');
    equal([!!mark, button.ariaHasPopup], [arrow, arrow ? 'menu' : null]);
    if (!arrow) continue;
    const words = button.querySelector('span').getBoundingClientRect(), box = mark.getBoundingClientRect(), all = button.getBoundingClientRect();
    equal([box.width === box.height && box.width >= 12, box.left >= words.right, box.right <= all.right, mark.ariaHidden], [true, true, true, 'true']);
  }
});
