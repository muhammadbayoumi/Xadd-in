import { test, equal, until, click, mouse, press, browser } from './run.js';
import { openPage, expectFailures } from './page.js';
import { full } from './frame.data.js';

// The sidebar of the built page. The test stands in for the window: it says the widths and the frames, the sample's changed.
const copy = () => structuredClone(full);
const pageRow = (id, more = {}) => ({ id, title: id, section: null, count: null, ...more });
const drawn = (page) => new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));

async function openSidebar(frame = full, width = 320) {
  const page = await openPage(1100, 640);
  const get = (selector) => page.document.querySelector(selector);
  const all = (selector) => [...page.document.querySelectorAll(selector)];
  page.say({ t: 'theme', v: 1, id: 'clay.light', dark: false, contrast: false, values: { '--color-border': 'rgb(4, 4, 4)' } });
  const wide = (to) => page.say({ t: 'widths', v: 1, sidebar: { width: to, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  wide(width);
  page.say(frame);
  page.sent.length = 0;
  const words = (row) => row.querySelector('.fade').textContent;
  const row = (title) => all('.nav-row').find((each) => words(each) === title);
  const rows = () => all('.nav-row').map(words);
  const said = (name) => page.sent.filter((each) => each.t === name);
  const cell = () => { const made = Object.assign(page.document.createElement('input'), { id: 'cell', value: '12' }); get('.page').append(made); made.focus(); return made; };
  const active = () => page.document.activeElement;
  return { page, get, all, wide, row, rows, words, said, cell, active };
}

test('The tree has its rows, its mark and its counts', async () => {
  const { page, all, rows, row, get } = await openSidebar();
  equal(rows(), ['New', 'Open', 'Level 3 ducts', 'Ducts', 'Ducts', 'Fittings', 'Pressure loss', 'Settings', 'Start']);
  equal(all('[aria-current="page"]').map((each) => each.textContent), ['Ducts2']);
  equal([row('Level 3 ducts').querySelector('svg').innerHTML.includes('M2 6h14'), get('.navigation').getAttribute('aria-label')], [true, 'Pages']);
  const frame = copy();
  frame.projects[0].elements[0].pages = [pageRow('ducts', { section: 'Input', count: '1,005' }), pageRow('b', { section: 'Input' }), pageRow('c', { section: 'Output' }), pageRow('d')];
  page.say(frame);
  equal(all('.nav-heading').map((each) => each.textContent), ['Input', 'Output']);
  equal([all('.nav-gap').length, all('.nav-count').map((each) => each.textContent)], [2, ['1,005']]);
  equal(all('.navigation [role="group"]').map((each) => each.getAttribute('aria-label')), ['Level 3 ducts', 'Ducts', 'Input', 'Output']);
});

test('A project mark has all its shapes', async () => {
  const { row } = await openSidebar();
  const mark = row('Level 3 ducts').querySelector('svg');
  equal([...mark.children].map((part) => part.localName), ['path', 'circle']);
  equal(['cx', 'cy', 'r'].map((key) => mark.lastElementChild.getAttribute(key)), ['5', '6', '2']);
});

test('Pages stand inside their element', async () => {
  const { row } = await openSidebar();
  const part = row('Ducts'), child = row('Fittings');
  equal([part.dataset.level, child.dataset.level], ['2', '3']);
  const left = (button) => button.querySelector('.fade').getBoundingClientRect().left;
  equal(left(child) > left(part), true);
});

test('The chevron turns when a project folds', async () => {
  const { row, get } = await openSidebar();
  const project = row('Level 3 ducts'), shape = () => project.querySelector('.nav-chevron').innerHTML;
  const down = get('.nav-foot svg').innerHTML;
  equal(shape(), down);
  await click(project);
  equal(shape() !== down, true);
  await click(project);
  equal(shape(), down);
});

test('The project menu ends at the end of its button', async () => {
  const { row, get, active } = await openSidebar();
  row('Level 3 ducts').focus();
  await press('Tab');
  const button = active();
  await press('Enter');
  const menu = get('.menu:popover-open');
  await until(() => menu.getAnimations().length === 0);
  equal(menu.getBoundingClientRect().right, button.getBoundingClientRect().right);
});

test('Menu items stay out of the Tab order', async () => {
  const { get, all } = await openSidebar();
  await click(get('.nav-foot'));
  const items = all('.menu:popover-open [role="menuitem"]');
  equal(items.length > 0 && items.every((item) => item.tabIndex === -1), true);
});

test('Headings and initials are not announced twice', async () => {
  const frame = copy();
  frame.projects[0].elements[0].pages[0].section = 'Input';
  const { get } = await openSidebar(frame);
  const heading = get('.nav-heading');
  equal([heading.parentElement.ariaLabel, heading.ariaHidden, get('.nav-letter').ariaHidden], ['Input', 'true', 'true']);
});

test('An Arabic account name reads right to left', async () => {
  const frame = copy();
  frame.account.name = 'مكتب 3';
  const { page, get } = await openSidebar(frame);
  await click(get('.nav-foot'));
  const title = get('.menu:popover-open .menu-words');
  equal([title.dir, page.getComputedStyle(title).direction], ['auto', 'rtl']);
});

test('An account without a plan shows its name alone', async () => {
  const frame = copy();
  frame.account.plan = null;
  const { get } = await openSidebar(frame);
  const foot = get('.nav-foot');
  await click(foot);
  equal([foot.querySelector('.fade').textContent, get('.menu:popover-open .menu-words'), get('.menu:popover-open').getAttribute('aria-describedby')],
    ['Sample user', null, null]);
});

test('With no open page the first row takes lost focus', async () => {
  const { page, row, active } = await openSidebar();
  row('Level 3 ducts').focus();
  page.say({ ...copy(), projects: [], open: null, page: null });
  equal(active() === row('New'), true);
});

test('No early sidebar or gap above a lone project', async () => {
  const page = await openPage(1100, 640);
  const get = (selector) => page.document.querySelector(selector);
  page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null }, pane: { width: 0, left: false, expanded: false, edge: null } });
  equal(get('.navigation'), null);
  page.say({ ...copy(), top: [] });
  equal(get('.navigation').firstElementChild.hasAttribute('data-project'), true);
});

test('A press asks, and the mark waits for the answer', async () => {
  const { page, get, all, row, said, active } = await openSidebar();
  await click(row('Fittings'));
  equal([said('open'), all('[aria-current="page"]').map((each) => each.textContent)], [[{ t: 'open', v: 1, project: 'project-1', page: 'fittings', tab: '' }], ['Ducts2']]);
  await click(row('New'));
  equal(said('press'), [{ t: 'press', v: 1, button: 9, confirmed: false }]);
  const frame = copy();
  Object.assign(frame.top[0], { on: false, why: 'Not now.' });
  frame.projects[0].menu[1].buttons[0].confirm = { title: 'Close?', text: null, label: 'Close' };
  page.say(frame);
  await click(row('New'));
  row('New').focus();
  await press('Enter');
  row('Level 3 ducts').focus();
  await press('Tab');
  await press('Enter');
  await press('End');
  await press('Enter');
  // The row asks first: its card is open, and nothing has gone.
  equal([said('press').length, get('.card h2').textContent, active().textContent], [1, 'Close?', 'Cancel']);
  await press('Escape');
  equal([said('press').length, get('.card'), active().getAttribute('aria-label')], [1, null, 'More for Level 3 ducts']);
});

test('What the user folds stays until another page opens', async () => {
  const { page, rows, row, said } = await openSidebar();
  await click(row('Level 3 ducts'));
  equal([rows(), row('Level 3 ducts').ariaExpanded, page.sent], [['New', 'Open', 'Level 3 ducts'], 'false', []]);
  const frame = copy();
  frame.projects[0].elements[0].pages[0].count = '3';
  const second = structuredClone(frame.projects[0]);
  Object.assign(second, { id: 'project-2', title: 'Second' });
  frame.projects.push(second);
  page.say(structuredClone(frame));
  equal(rows(), ['New', 'Open', 'Level 3 ducts', 'Second']);
  frame.open = { project: 'project-2', page: 'fittings', tab: null };
  page.say(structuredClone(frame));
  equal([rows().length, row('Second').ariaExpanded, row('Fittings').ariaCurrent, said('open')], [10, 'true', 'page', []]);
  await click(row('Ducts'));
  equal(rows().length, 5);
  frame.open.page = 'losses';
  page.say(structuredClone(frame));
  equal([rows().length, row('Pressure loss').ariaCurrent], [10, 'page']);
});

test('A new frame keeps the focus and the place', async () => {
  const { page, get, row, words, active } = await openSidebar();
  const frame = copy(), pages = frame.projects[0].elements[0].pages = Array.from({ length: 40 }, (_, at) => pageRow(`p${at}`));
  frame.open.page = 'p0';
  page.say(structuredClone(frame));
  const held = row('p20');
  held.focus();
  get('.navigation').scrollTop = 400;
  await drawn(page);
  const top = held.getBoundingClientRect().top;
  pages.unshift(pageRow('new'));
  page.say(structuredClone(frame));
  await drawn(page);
  equal([active() === held, words(held), Math.round(held.getBoundingClientRect().top - top)], [true, 'p20', 0]);
});

test('When the row with the focus goes the next takes it', async () => {
  const { page, row, words, cell, active } = await openSidebar();
  const frame = copy(), second = structuredClone(frame.projects[0]);
  frame.projects.push(Object.assign(second, { id: 'project-2', title: 'Second' }));
  page.say(structuredClone(frame));
  await click(row('Second'));
  const pages = second.elements[0].pages, last = () => [...page.document.querySelectorAll('.nav-row')].filter((each) => words(each) === 'Start').at(-1);
  last().focus();
  pages.pop();
  page.say(structuredClone(frame));
  equal(words(active()), 'Second');
  frame.projects.pop();
  page.say(structuredClone(frame));
  equal([words(active()), active().ariaCurrent], ['Ducts', 'page']);
  // Never from another part of the window, also when the row that goes had it before.
  last().focus();
  const box = cell();
  frame.projects[0].elements[0].pages.pop();
  page.say(structuredClone(frame));
  equal(active() === box, true);
});

test('An open menu stays with its row, and goes with it', async () => {
  const { page, get, row, words, active, said } = await openSidebar();
  const frame = copy(), second = structuredClone(frame.projects[0]);
  frame.projects.push(Object.assign(second, { id: 'project-2', title: 'Second' }));
  page.say(structuredClone(frame));
  row('Second').focus();
  await press('Tab');
  await press('Enter');
  const menu = () => get('.menu:popover-open');
  equal([menu().getAttribute('aria-label'), active().querySelector('span').textContent, menu().querySelectorAll('hr').length], ['More for Second', 'Save', 1]);
  await press('Escape');
  equal([menu(), active().getAttribute('aria-label')], [null, 'More for Second']);
  await press('Enter');
  const save = active();
  frame.projects[0].elements[0].pages[0].count = '9';
  page.say(structuredClone(frame));
  equal([menu() !== null, active() === save], [true, true]);
  // A row over the current one comes and goes: the current one is the same.
  second.menu[0].buttons.unshift({ ...second.menu[0].buttons[0], press: 70, label: 'Save as' });
  page.say(structuredClone(frame));
  second.menu[0].buttons.shift();
  page.say(structuredClone(frame));
  await drawn(page);
  equal([active() === save, save.isConnected], [true, true]);
  frame.projects.pop();
  page.say(structuredClone(frame));
  await until(() => menu() === null);
  equal([words(active()), active().ariaCurrent, said('press')], ['Ducts', 'page', []]);
  frame.projects[0].menu = [];
  page.say(structuredClone(frame));
  equal(get('.nav-fold .button'), null);
});

test('The account opens its menu over its button', async () => {
  const { page, get } = await openSidebar();
  const foot = get('.nav-foot');
  // At the bottom, under a list that does not fill the window.
  const bar = get('.account').getBoundingClientRect();
  equal(page.getComputedStyle(get('.account')).borderTopWidth, '0px');
  equal([bar.bottom, bar.height, get('.navigation').getBoundingClientRect().bottom], [640, 45, bar.top]);
  equal([foot.offsetHeight, foot.getBoundingClientRect().left, foot.getBoundingClientRect().bottom], [28, 8, 632]);
  equal([foot.querySelector('.fade').textContent, foot.querySelector('.nav-letter').textContent], ['Sample user · Premium', 'S']);
  await click(foot);
  const menu = get('.menu:popover-open'), at = menu.getBoundingClientRect(), under = foot.getBoundingClientRect();
  await until(() => menu.getAnimations().length === 0);
  equal([menu.offsetWidth, at.left - under.left, menu.firstElementChild.textContent, page.document.getElementById(menu.getAttribute('aria-describedby')).textContent],
    [272, 0, 'Sample user', 'Sample user']);
  equal(under.top - menu.getBoundingClientRect().bottom, 6);
  await press('Escape');
  equal(page.document.activeElement === foot, true);
  page.say({ ...copy(), account: null });
  equal(get('.nav-foot'), null);
});

test('The account fits a narrow sidebar and long name', async () => {
  const frame = copy();
  frame.account.name = 'مكتب التصميم '.repeat(15);
  const { page, get, wide } = await openSidebar(frame, 240);
  const foot = get('.nav-foot');
  await click(foot);
  const menu = get('.menu:popover-open');
  await until(() => menu.getAnimations().length === 0);
  equal([menu.offsetWidth, menu.offsetWidth === foot.offsetWidth, menu.scrollWidth === menu.clientWidth], [223, true, true]);
  equal([get('.menu:popover-open .menu-words').dir, get('.nav-foot .fade').dir], ['auto', 'auto']);
  wide(400);
  await until(() => menu.offsetWidth === 272);
  equal([menu.getBoundingClientRect().left, page.document.activeElement === foot || menu.contains(page.document.activeElement)], [8, true]);
});

test('The account takes the colours of its look', async () => {
  const frame = copy();
  Object.assign(frame.account.menu[0].buttons[0], { glyph: 'settings', key: 'Ctrl+,' });
  const { page, get } = await openSidebar(frame);
  const popover = 'rgb(44, 44, 44)', edge = 'rgb(61, 61, 61)', main = 'rgb(117, 178, 255)', on = 'rgb(0, 0, 0)', lit = 'rgb(47, 47, 47)';
  page.say({ t: 'theme', v: 1, id: 'mbi.dark', dark: true, contrast: false, values: {
    '--color-popover': popover, '--color-border': edge, '--color-primary': main, '--color-primary-foreground': on,
    '--color-accent': lit, '--window-shadow': 'rgba(0, 0, 0, .16)',
  } });
  const style = selector => page.getComputedStyle(get(selector));
  await click(get('.nav-foot'));
  const menu = '.account .menu:popover-open';
  equal([style(menu).backgroundColor, style(menu).borderTopColor, style(menu).borderRadius], [popover, edge, '14px']);
  equal([style('.nav-letter').backgroundColor, style('.nav-letter').color, style('.nav-foot').backgroundColor, style('.nav-foot').borderRadius], [main, on, lit, '8px']);
  equal([style(menu + ' button svg').width, style(menu + ' .menu-words').fontWeight], ['18px', '600']);
  equal([style(menu + ' kbd').fontSize, style(menu + ' kbd').fontWeight], ['13px', '600']);
});

test('Parts with the same ids stand apart', async () => {
  const { page, all, row, words, active } = await openSidebar();
  const frame = copy(), [project] = frame.projects, [duct] = project.elements;
  project.elements = [['ductx', 'duct', 'A'], ['other', 'duct', 'B'], ['ductx', 'x', 'C']].map(([group, id, title]) => ({ ...duct, group, id, title }));
  frame.projects.push({ ...project, id: 'project-2', title: 'Second' });
  frame.open.page = 'losses';
  project.elements[1] = { ...project.elements[1], pages: [pageRow('b')] };
  project.elements[2] = { ...project.elements[2], pages: [pageRow('c')] };
  page.say(structuredClone(frame));
  await click(row('Second'));
  equal(all('[aria-current="page"]').length, 1);
  const parts = () => all('[data-level="2"]').map((each) => words(each) + each.ariaExpanded);
  await click(row('A'));
  equal(parts(), ['Afalse', 'Btrue', 'Ctrue', 'Atrue', 'Btrue', 'Ctrue']);
  // What stands over the row with the focus goes, and the row is the same one.
  for (const [title, take] of [['C', () => project.elements.shift()], ['Open', () => frame.top.shift()], ['Second', () => { frame.open = null; frame.projects.shift(); }]]) {
    const held = row(title);
    held.focus();
    take();
    page.say(structuredClone(frame));
    equal([active() === held, words(held)], [true, title]);
  }
});

test('A row that is off says why, and sends nothing', async () => {
  const { page, get, all, row, said, active } = await openSidebar();
  const frame = copy(), [save] = frame.projects[0].menu[0].buttons;
  Object.assign(frame.top[0], { on: false, why: 'Not now.' });
  Object.assign(save, { on: false, why: 'Nothing to save.', glyph: 'x' });
  frame.projects[0].menu = [{ buttons: [] }, { buttons: [save, { ...save, press: 71, label: 'Remove', on: true, why: null, glyph: null, emphasis: 'destructive' }] }];
  frame.projects[0].title = 'برج 3';
  page.say(frame);
  equal([row('New').getAttribute('aria-description'), row('New').querySelector('svg') !== null], ['Not now.', true]);
  equal(page.getComputedStyle(row('برج 3').querySelector('.fade')).direction, 'rtl');
  row('برج 3').focus();
  await press('Tab');
  await press('Enter');
  const items = all('.menu:popover-open [role="menuitem"]');
  equal(items.map((each) => [each.querySelector('span').textContent, each.getAttribute('aria-description'), each.getAttribute('aria-disabled'), each.dataset.kind ?? null, each.querySelector('svg') !== null]),
    [['Save', 'Nothing to save.', 'true', null, true], ['Remove', null, null, 'danger', false]]);
  equal(get('.menu:popover-open hr'), null);
  await press('Home');
  equal(active() === items[0], true);
  await press('Enter');
  equal(said('press'), []);
});

test('A row that goes while the window is away', async () => {
  const { page, row, words, active } = await openSidebar();
  row('Start').focus();
  // Another tab in front takes the keyboard, as another window does.
  await browser('Target.createTarget', { url: 'about:blank' });
  await until(() => !page.document.hasFocus());
  const frame = copy();
  frame.projects[0].elements[0].pages.pop();
  page.say(frame);
  await browser('Page.bringToFront');
  await until(() => page.document.hasFocus());
  equal(words(active()), 'Level 3 ducts');
});

test('A menu that loses a row stays, with the focus', async () => {
  const { page, get, active } = await openSidebar();
  const frame = copy();
  frame.projects[0].elements[0].pages = Array.from({ length: 40 }, (_, at) => pageRow(`p${at}`));
  frame.open.page = 'p35';
  page.say(structuredClone(frame));
  get('.navigation').scrollTop = 0;
  await drawn(page);
  get('.nav-foot').focus();
  await press('Enter');
  equal(active().textContent, 'Settings');
  frame.account.menu.shift();
  page.say(structuredClone(frame));
  await drawn(page);
  // The open page's row is far down: a focus on it would move the list, and that closes a menu.
  equal([get('.menu:popover-open') === active(), get('.navigation').scrollTop], [true, 0]);
});

test('The open page is brought into view, once', async () => {
  const { page, get, wide, row } = await openSidebar();
  wide(0);
  const frame = copy();
  frame.projects[0].elements[0].pages = Array.from({ length: 40 }, (_, at) => pageRow(`p${at}`));
  frame.open.page = 'p35';
  page.say(structuredClone(frame));
  wide(320);
  const list = get('.navigation'), box = list.getBoundingClientRect(), at = row('p35').getBoundingClientRect();
  // Scrolling to the centre would also show the row, but would move the list farther than needed.
  equal([at.top >= box.top, Math.abs(at.bottom - box.bottom) <= 1, list.scrollTop > 0], [true, true, true]);
  list.scrollTop = 0;
  page.say(structuredClone(frame));
  wide(300);
  equal(list.scrollTop, 0);
});

test('A frame that fails leaves the page alone', async () => {
  const { page, get, rows, row, cell, active, wide } = await openSidebar();
  expectFailures(page);
  await click(row('Ducts'));
  const before = rows(), box = cell(), bad = copy();
  bad.projects[0].elements[0].title = { a: 1 };
  page.say(bad);
  equal([page.sent.filter((each) => each.t === 'failed').length, get('.nav-row'), get('#cell') === box, box.value, active() === box], [1, null, true, '12', true]);
  wide(300);
  equal([rows(), page.sent.filter((each) => each.t === 'failed').length], [before, 1]);
});

test('A title is text, and shows whole in a tooltip', async () => {
  const { page, get, row } = await openSidebar();
  const frame = copy(), title = '<img src=x onerror="window.ran = 1"> ' + 'a long title '.repeat(6);
  frame.projects[0].title = title;
  page.say(frame);
  equal([row(title) !== undefined, get('.navigation img'), page.ran === undefined], [true, null, true]);
  for (const open of ['true', 'false']) {
    equal(row(title).ariaExpanded, open);
    await mouse('mouseMoved', 700, 400);
    const at = row(title).getBoundingClientRect();
    await mouse('mouseMoved', at.left + 60, at.top + 16);
    await until(() => get('.tip') !== null);
    equal(get('.tip').textContent, title.trim());
    if (open === 'true') await click(row(title));
  }
});
