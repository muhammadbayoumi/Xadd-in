import { test, equal, until, click, mouse, press, hold, compose, browser } from './run.js';
import { openPage, expectFailures } from './page.js';
import { drag, resize } from './drawing.js';
import { full } from './frame.data.js';

// The top row of the built page, the shortcuts and the sidebar over the page. The test stands in for the window: it says the
// widths and the frames, the sample's with a project's menu, an export and a main action made up.
const button = (press, label, more = {}) => ({ id: `b${press}`, press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const read = 'Read from the model';

export function made(main = null) {
  const frame = structuredClone(full), [project] = frame.projects;
  project.menu = [{ buttons: [button(21, 'Open in Excel', { from: 1000 }), button(7, 'Save', { from: 760, key: 'Ctrl+S' }), button(22, 'Save as…', { from: 0 })] },
    { buttons: [button(8, 'Close project', { from: 0 })] }];
  frame.page.export = { ...button(23, 'Export PDF'), others: [button(24, 'This sheet'), button(25, 'Export CAD')] };
  frame.page.main = main === null ? null : button(1, main);
  return frame;
}

async function openTop(frame = made(), width = 1100, side = 320, pane = 0, over = false) {
  await browser('Emulation.setEmulatedMedia', { features: [{ name: 'prefers-reduced-motion', value: 'reduce' }] });
  const page = await openPage(width, 640);
  const get = (selector) => page.document.querySelector(selector), all = (selector) => [...page.document.querySelectorAll(selector)];
  page.say({ t: 'theme', v: 1, id: 'clay.light', dark: false, contrast: false, values: { '--color-border': 'rgb(4, 4, 4)', '--window-side': 'rgb(9, 9, 9)' } });
  const widths = (to, right = 0, lies = false) => page.say({ t: 'widths', v: 1, sidebar: { width: to, over: lies, edge: null }, pane: { width: right, left: false, expanded: false, edge: null } });
  // Each is sent whole and new, so what a test changes after it changes nothing that is drawn.
  const say = (next) => page.say(structuredClone(next));
  widths(side, pane, over);
  say(frame);
  page.sent.length = 0;
  const box = (what) => (typeof what === 'string' ? get(what) : what).getBoundingClientRect();
  const name = (each) => each.getAttribute('aria-label') ?? each.textContent;
  const inRow = () => all('.top-row button').filter((each) => each.closest('.menu') === null && each.checkVisibility());
  const find = (label) => all('.top button').find((each) => each.closest('.menu') === null && name(each) === label);
  // Nothing stands past the row's end, and the pane's button is 8 from the window's.
  const seen = () => {
    const row = inRow(), end = Math.max(...row.map((each) => box(each).right));
    equal([end, box('.top-title').width >= 60], [page.innerWidth - 8, true]);
    return row.map(name).filter((each) => each !== 'More for this page' && each !== 'Side pane' && each !== 'Export options');
  };
  const rows = (menu = '.top-more .menu') => [...get(menu).children].map((each) => (each.tagName === 'HR' ? '-' : each.querySelector('span').textContent));
  const presses = () => page.sent.splice(0).map(({ t, button: number }) => (t === 'press' ? number : t));
  const active = () => name(page.document.activeElement);
  const cell = () => { const at = Object.assign(page.document.createElement('input'), { id: 'cell', value: '12' }); get('.page-body').append(at); at.focus(); return at; };
  return { page, get, all, widths, say, box, inRow, find, seen, rows, presses, active, cell };
}

test('With no frame there is no row and no line', async () => {
  const page = await openPage(1100, 640);
  equal([page.document.querySelector('.top'), page.document.querySelector('.status')], [null, null]);
  equal(page.document.querySelector('.page').getBoundingClientRect().height, 640);
});

test('Window tabs switch, show the page and return', async () => {
  const frame = made();
  frame.pinned = frame.tabs;
  const { page, get, all, say, box } = await openTop(frame, 1400);
  const tabs = () => all('.title-strip [role=tab]');
  const sent = () => page.sent.splice(0).map(({ t, project, tab, action }) => [t, project, tab, action]);
  const pin = (tab, action) => [['pin', frame.open.project, tab, action]];
  equal(tabs().map(item => [item.textContent, item.ariaSelected, item.tabIndex]), [['Drawing', 'true', 0], ['Issues', 'false', -1]]);
  equal([box('.title-tab').height, box('.top-drag').width >= 24, get('.title-overflow')], [28, true, null]);
  await click(tabs()[1]);
  equal(sent(), pin('issues', 'show'));
  frame.open.tab = 'issues';
  say(frame);
  await press('ArrowRight');
  equal([sent(), page.document.activeElement === tabs()[0]], [pin('drawing', 'show'), true]);
  frame.open.tab = 'drawing';
  say(frame);
  await press('Delete');
  equal(sent(), pin('drawing', 'return'));
  await click(get('.title-home'));
  equal(sent(), pin('', 'page'));
  frame.open.tab = null;
  say(frame);
  equal([get('.title-home').ariaPressed, tabs()[0].tabIndex], ['true', 0]);
  await click(get('.title-return'));
  equal(sent(), pin('drawing', 'return'));
  frame.pinned = [];
  say(frame);
  equal([get('.title-tabs'), get('.title-home'), get('.top-title').textContent], [null, null, 'Level 3 ducts / Ducts']);
});

test('Window tabs have their keys and their names', async () => {
  const frame = made();
  frame.pinned = [...frame.tabs, { id: 'facts', title: 'Properties' }];
  frame.open.tab = 'issues';
  const { page, get, all, say, find } = await openTop(frame, 1400, 320, 332);
  const tabs = all('.title-strip [role=tab]');
  const sent = () => page.sent.splice(0).map(({ tab, action }) => [tab, action]);
  equal(get('.title-strip').ariaLabel, 'Title bar tabs');
  equal(all('.title-return').map(each => each.ariaLabel), ['Drawing', 'Issues', 'Properties'].map(name => `Return ${name} to side pane`));
  equal([tabs[0].ariaDescription, tabs[0].getAttribute('aria-keyshortcuts')], ['Delete returns this tab to the side pane', 'Delete']);
  equal([get('.title-home').ariaLabel, find('Side pane').ariaPressed], ['Level 3 ducts / Ducts', 'false']);
  tabs[1].focus();
  for (const [key, to] of [['Home', 0], ['End', 2], ['ArrowLeft', 1], ['Home', 0], ['ArrowLeft', 2], ['ArrowRight', 0]]) {
    await press(key);
    equal([key, sent(), page.document.activeElement === tabs[to]], [key, [[frame.pinned[to].id, 'show']], true]);
  }
  for (const key of ['Ctrl+End', 'Shift+End', 'Alt+End', 'Ctrl+Delete', 'Shift+Delete']) await press(key);
  equal([sent(), page.document.activeElement === tabs[0]], [[], true]);
  await press('Delete', { times: 3 });
  equal(sent(), [['drawing', 'return']]);
  // The tab that had the focus is gone: the open one has it, or the page's own button.
  frame.pinned = frame.pinned.slice(1);
  say(frame);
  equal(page.document.activeElement.textContent, 'Issues');
  frame.pinned = frame.pinned.slice(1);
  frame.open.tab = null;
  say(frame);
  equal([page.document.activeElement === get('.title-home'), find('Side pane').ariaPressed], [true, 'true']);
});

test('Window tabs stay reachable on a narrow screen', async () => {
  const frame = made();
  frame.pinned = Array.from({ length: 8 }, (_, index) => ({ id: 'p' + index, title: 'رسم '.repeat(10) + index }));
  frame.open.tab = 'p7';
  const { page, get, all, box } = await openTop(frame, 600, 0);
  page.say({ t: 'caption', v: 1, over: '', held: '', active: true, maximized: false });
  await until(() => !!get('.title-overflow') && box('.title-tab[data-current]').right <= box('.title-strip').right + 1);
  equal([box('.top-drag').width >= 24, box('.caps').right, get('.title-strip .cut').dir], [true, 600, 'auto']);
  equal(['.title-overflow', '.title-overflow + .menu'].map(each => get(each).ariaLabel), Array(2).fill('All title bar tabs'));
  await click(get('.title-overflow'));
  const choices = all('.title-tabs :popover-open [role=menuitemradio]');
  equal([choices.length, choices[7].ariaChecked], [8, 'true']);
  await click(choices[0]);
  equal(page.sent.map(({ t, tab, action }) => [t, tab, action]), [['pin', 'p0', 'show']]);
});

test('A title tab can be dragged outside the window', async () => {
  const frame = made();
  frame.pinned = frame.tabs;
  const { page, get, box } = await openTop(frame, 900, 0);
  const { x, y, width, height } = box('.title-tab [role=tab]');
  await drag([[x + width / 2, y + height / 2], [840, 90], [950, 140]]);
  equal(page.sent.map(({ t, project, tab }) => [t, project, tab]), [['detach', frame.open.project, 'drawing']]);
  equal([get('.top[data-tab-target]'), get('.tab-ghost')], [null, null]);
});

test('The two parts stand over the sidebar and the page', async () => {
  const { page, get, widths, box, find } = await openTop(made(read));
  const first = () => { const at = box('.top-side'); return [at.x, at.y, at.right, at.height]; };
  equal([first(), box('.side').right, box('.side').y, box('.page').y], [[0, 0, 320, 45], 320, 45, 45]);
  const style = (name) => { const { borderRightWidth, borderBottomWidth, backgroundColor } = page.getComputedStyle(get(name)); return [borderRightWidth, borderBottomWidth, backgroundColor]; };
  equal([style('.top-side'), style('.top-page')], [['1px', '0px', 'rgb(9, 9, 9)'], ['0px', '0px', 'rgba(0, 0, 0, 0)']]);
  // Where the lines stood is a pixel of room, so nothing moved with them.
  const middle = (part) => { const at = part.getBoundingClientRect(); return at.top + at.height / 2; };
  equal([middle(get('.top-side button')), middle(get('.top-page').firstElementChild)], [23, 22]);
  equal(get('.frame').firstElementChild.className, 'top');
  equal([find(read), find('Save'), find('Collapse navigation'), get('.button-split')].map((each) => box(each).height), [26, 28, 28, 28]);
  const [side, back, forward] = ['Collapse navigation', 'Back', 'Forward'].map((each) => box(find(each)));
  equal([side.x, back.x - side.right, forward.x - back.right], [13, 4, 4]);
  equal(['Collapse navigation', 'Back', 'Forward', 'Side pane'].map((label) => find(label).getAttribute('aria-keyshortcuts')),
    ['Control+B', 'Alt+ArrowLeft', 'Alt+ArrowRight', 'Control+\\']);
  equal(['Back', 'Forward'].map((label) => find(label).dataset.key), ['Alt+←', 'Alt+→']);
  widths(0);
  equal([box('.page').x, box('.top-side').x, box('.top-side').right < 110, box('.top-page').x, style('.top-side')], [0, 0, true, box('.top-side').right, ['0px', '0px', 'rgba(0, 0, 0, 0)']]);
  // Over the page the sidebar has no part of the row.
  widths(320, 0, true);
  equal([box('.page').x, box('.top-side').right < 110, box('.side').y], [0, true, 45]);
  // The row has the window's width, and the pane starts under it.
  widths(320, 332);
  equal([box('.top').width, box('.pane').y, box(find('Side pane')).right], [1100, 45, 1092]);
});

test('The title keeps both names at every width', async () => {
  const { page, get, say, box, widths } = await openTop();
  const title = () => get('.top-title').innerText.replace(/\s+/g, ' ');
  equal([get('.top-title').tagName, title(), get('.top-title').dataset.tip], ['H1', 'Level 3 ducts / Ducts', 'Level 3 ducts / Ducts']);
  const frame = made(), name = 'A long name '.repeat(7).slice(0, 80);
  const [own, slash, open] = ['.top-project', '.top-between', '.top-between + .cut'];
  const cut = (part) => get(part).scrollWidth > get(part).clientWidth;
  for (const width of [760, 759, 600, 1100]) {
    widths(width === 600 ? 0 : 320);
    await resize(page, width, 640);
    equal([width, title(), cut(own), cut(open), get('.status').innerText.includes('Level 3 ducts')],
      [width, 'Level 3 ducts / Ducts', false, false, false]);
  }
  frame.projects[0].title = 'برج 2';
  for (const words of ['Ducts', 'مجاري 3']) {
    frame.projects[0].elements[0].pages[0].title = words;
    say(frame);
    equal([page.getComputedStyle(get(own)).direction, box(own).right <= box(slash).left, box(slash).right <= box(open).left], ['rtl', true, true]);
    equal(page.getComputedStyle(get(open)).direction, words === 'Ducts' ? 'ltr' : 'rtl');
  }
  Object.assign(frame.projects[0], { title: name });
  frame.projects[0].elements[0].pages[0].title = 'Ducts of this level';
  say(frame);
  await resize(page, 900, 640);
  equal([cut(own), cut(open), get('.top-title').dataset.tip], [true, false, `${name} / Ducts of this level`]);
});

test('More shows both long names while the title drags', async () => {
  const frame = made(read), project = 'Northern interchange, ramp C, west approach and retaining walls';
  const title = 'مراجعة القطاعات الإنشائية وحساب كميات حديد التسليح';
  frame.projects[0].title = project;
  frame.projects[0].elements[0].pages[0].title = title;
  const { page, get, all, box, say } = await openTop(frame, 600, 0);
  page.say({ t: 'caption', v: 1, over: '', held: false, active: true, maximized: false });
  equal(all('.top-title .cut').map(part => part.clientWidth >= 48 && part.scrollWidth > part.clientWidth), [true, true]);
  equal([get('.top-title').dataset.tip, page.getComputedStyle(get('.top-title')).getPropertyValue('app-region')], [undefined, 'drag']);
  const more = get('.top-more > button'), at = box(more);
  await mouse('mouseMoved', at.x + 8, at.y + 8);
  await until(() => get('.tip')?.textContent === `More for this page\n${project} / ${title}`);
  await press('Escape');
  say(made());
  equal([more.dataset.tip, more.ariaLabel], [undefined, 'More for this page']);
});

test('A window that narrows folds buttons into the menu', async () => {
  const { page, seen, rows, get, say } = await openTop();
  const sizes = { 1100: ['Open in Excel', 'Save', 'Export PDF'], 1000: ['Open in Excel', 'Save', 'Export PDF'], 999: ['Save', 'Export PDF'], 760: ['Save', 'Export PDF'], 759: ['Export PDF'] };
  const menus = { 1000: ['Save as…', 'Add fitting', '-', 'Close project'], 999: ['Open in Excel', 'Save as…', 'Add fitting', '-', 'Close project'],
    759: ['Open in Excel', 'Save', 'Save as…', 'Add fitting', '-', 'Close project'] };
  for (const width of [1100, 1000, 999, 760, 759, 1100]) {
    await resize(page, width, 640);
    equal(seen(), sizes[width]);
    if (menus[width]) equal(rows(), menus[width]);
  }
  const frame = made();
  Object.assign(frame.projects[0], { menu: [] });
  frame.page.more = [];
  say(frame);
  equal([get('.top-more').checkVisibility(), seen()], [false, ['Export PDF']]);
  // One that has no room in the row brings the button back.
  frame.projects[0].menu = [{ buttons: [button(21, 'Open in Excel', { from: 1000 })] }];
  say(frame);
  equal(get('.top-more').checkVisibility(), false);
  await resize(page, 999, 640);
  equal([get('.top-more').checkVisibility(), rows(), seen()], [true, ['Open in Excel'], ['Export PDF']]);
});

test('Excel and Save are icons with names and keys', async () => {
  const frame = made();
  const [excel, save] = frame.projects[0].menu[0].buttons;
  excel.glyph = 'excel';
  save.glyph = 'save';
  const { page, find, get, box, presses, rows, say } = await openTop(frame);
  for (const button of [excel, save]) {
    const item = find(button.label);
    equal([item.ariaLabel, item.textContent, !!item.querySelector('svg > *'), box(item).width], [button.label, '', true, 28]);
    const { x, y } = box(item);
    await mouse('mouseMoved', x + 14, y + 14);
    await until(() => get('.tip')?.textContent === button.label + (button.key ?? ''));
    await click(item);
    equal(presses(), [button.press]);
  }
  equal(find('Save').getAttribute('aria-keyshortcuts'), 'Control+S');
  await press('Ctrl+s');
  equal(presses(), [save.press]);
  Object.assign(save, { on: false, why: 'No changes.' });
  // A name this window has no drawing for, as from a program that is newer than it.
  excel.glyph = 'unknown';
  say(frame);
  await click(find('Save'));
  equal([find('Save').getAttribute('aria-description'), presses()], ['No changes.', []]);
  equal([find('Open in Excel').textContent, find('Open in Excel').querySelector('svg')], ['Open in Excel', null]);
  await resize(page, 759, 640);
  equal(rows().slice(0, 3), ['Open in Excel', 'Save', 'Save as…']);
});

test('A row with no room folds more, in its order', async () => {
  const { page, widths, say, seen, rows } = await openTop();
  const project = ['Open in Excel', 'Save'], both = [...project, 'Export PDF'];
  const table = [
    [1040, 320, 332, both, [...project, read, 'Export PDF']],
    [1040, 420, 0, both, ['Save', read, 'Export PDF']],
    [760, 344, 0, ['Export PDF'], [read]],
    [740, 350, 0, ['Export PDF'], []],
    [740, 420, 0, [], []],
    [600, 0, 280, ['Export PDF'], [read]],
  ];
  for (const [width, side, pane, none, main] of table) {
    await resize(page, width, 640);
    widths(side, pane);
    for (const [frame, wanted] of [[made(), none], [made('Run'), null], [made(read), main]]) {
      say(frame);
      const row = seen();
      if (wanted) equal([width, row], [width, wanted]);
      const names = [...(frame.page.main ? [frame.page.main.label] : []), 'Export PDF'].filter((each) => !row.includes(each)).flatMap((each) => (each === 'Export PDF' ? [each, 'This sheet', 'Export CAD'] : [each]));
      equal(rows(), [...names, ...project.filter((each) => !row.includes(each)), 'Save as…', 'Add fitting', '-', 'Close project']);
    }
  }
  // The sidebar alone gets wider: no message about the row comes.
  await resize(page, 1100, 640);
  widths(320);
  equal(seen(), [...project, read, 'Export PDF']);
  widths(420, 332);
  equal(seen(), ['Save', read, 'Export PDF']);
  await resize(page, 780, 640);
  equal(seen().length < 4, true);
  await resize(page, 1100, 640);
  equal(seen(), ['Save', read, 'Export PDF']);
});

test('A button that folds gives its focus to the menu', async () => {
  const { page, find, active, get, say, cell } = await openTop(made(), 760);
  find('Save').focus();
  await resize(page, 759, 640);
  equal([active(), get('.menu:popover-open')], ['More for this page', null]);
  await resize(page, 760, 640);
  equal(active(), 'More for this page');
  // Taken away, and with nothing for the menu to hold.
  find('Save').focus();
  const frame = made();
  frame.projects[0].menu = [];
  frame.page.more = [];
  say(frame);
  equal(active(), 'Collapse navigation');
  // A focus that has left the row stays where it is.
  say(made());
  find('Save').focus();
  const at = cell();
  await resize(page, 759, 640);
  equal(page.document.activeElement === at, true);
});

test('A folded export lists the full command once', async () => {
  const frame = made();
  const label = 'Export North foundation pile 123456789';
  frame.page.export.others.unshift(button(26, label));
  const { say, rows } = await openTop(frame, 740, 420);
  for (const caption of [label, 'Export North founda…']) {
    frame.page.export.label = caption;
    say(frame);
    equal(rows().filter(text => text.startsWith('Export')), [label, 'Export CAD']);
  }
});

test('Export options turn off with the last command', async () => {
  const frame = made();
  frame.page.export.on = false;
  const { find, say } = await openTop(frame);
  equal(find('Export options').ariaDisabled, null);
  frame.page.export.others.forEach(button => { button.on = false; });
  say(frame);
  equal(find('Export options').ariaDisabled, 'true');
});

test('A menu whose button folds gives the focus on', async () => {
  const { find, active, say, page } = await openTop(made(), 760, 300);
  await click(find('Export options'));
  await press('ArrowDown');
  equal(page.document.activeElement.textContent, 'This sheet');
  say(made('A main action with a very long name, far longer than most'));
  equal([find('Export PDF').checkVisibility(), active()], [false, 'More for this page']);
  // Its menu is closed: it holds no key back, and does not come back with its button.
  say(made());
  equal([find('Export options').checkVisibility(), page.document.querySelector('.menu:popover-open')], [true, null]);
  page.sent.length = 0;
  await press('Ctrl+s');
  equal(page.sent.map(({ t }) => t), ['press']);
});

test('An open menu keeps its place and focus', async () => {
  const { page, get, say, find, rows } = await openTop(made(), 759);
  find('More for this page').focus();
  await press('Enter');
  await press('ArrowDown');
  const held = page.document.activeElement, frame = made();
  equal(held.querySelector('span').textContent, 'Save');
  frame.page.more = [];
  say(frame);
  equal([page.document.activeElement === held, get('.menu:popover-open') !== null, rows()], [true, true, ['Open in Excel', 'Save', 'Save as…', '-', 'Close project']]);
  // Its row goes. The menu keeps the focus, and the button never has it: a screen reader would say so.
  let heard = 0;
  find('More for this page').addEventListener('focus', () => { heard++; });
  frame.projects[0].menu[0].buttons.splice(1, 1);
  say(frame);
  await new Promise((resolve) => setTimeout(resolve, 0));
  equal([page.document.activeElement === get('.menu:popover-open'), heard], [true, 0]);
});

test('The project menu of the sidebar holds all its rows', async () => {
  const { page, rows, get } = await openTop();
  const menu = '.side [data-project] .menu';
  equal(rows(menu), ['Open in Excel', 'Save', 'Save as…', '-', 'Close project']);
  const save = [...get(menu).querySelectorAll('[role="menuitem"]')][1];
  equal([save.querySelector('kbd').textContent, save.querySelector('kbd').ariaHidden, save.getAttribute('aria-keyshortcuts')], ['Ctrl+S', 'true', 'Control+S']);
  await resize(page, 759, 640);
  equal(rows(menu).length, 5);
});

test('Each button sends its own number once', async () => {
  const { page, get, say, find, presses, widths, box, inRow } = await openTop(made(read));
  const frame = made(read);
  Object.assign(frame.back, { on: true, why: null });
  Object.assign(frame.projects[0].menu[0].buttons[1], { on: false, why: 'Nothing to save.' });
  say(frame);
  equal(inRow().map((each) => each.getAttribute('aria-label') ?? each.textContent), ['More for this page', 'Open in Excel', 'Save', read, 'Export PDF', 'Export options', 'Side pane']);
  for (const [label, number] of [['Collapse navigation', 5], ['Back', 3], ['Open in Excel', 21], [read, 1], ['Export PDF', 23], ['Side pane', 6]]) {
    await click(find(label));
    equal([label, presses()], [label, [number]]);
  }
  for (const [label, why] of [['Forward', 'No page after this one'], ['Save', 'Nothing to save.']]) {
    await click(find(label));
    equal([presses(), find(label).ariaDisabled, find(label).getAttribute('aria-description')], [[], 'true', why]);
  }
  await click(find('Export options'));
  const menu = get('.menu:popover-open');
  equal([[...menu.querySelectorAll('span')].map((each) => each.textContent), Math.round(box(menu).right - box('.button-split').right)], [['This sheet', 'Export CAD'], -1]);
  await click(menu.lastElementChild);
  equal([presses(), get('.menu:popover-open')], [[25], null]);
  await click(find('More for this page'));
  await click([...get('.top-more .menu').children].find((each) => each.textContent === 'Add fitting'));
  equal(presses(), [2]);
  equal(find('Side pane').ariaPressed, 'false');
  widths(320, 332);
  equal(find('Side pane').ariaPressed, 'true');
  // With no other ways the export is one button, and a page with neither has nothing there.
  frame.page.export.others = [];
  say(frame);
  equal([get('.button-split'), find('Export options') === undefined, box(find('Export PDF')).height], [null, true, 28]);
  Object.assign(frame.page, { export: null, main: null });
  Object.assign(frame, { sidePane: null });
  say(frame);
  equal(inRow().map((each) => each.getAttribute('aria-label') ?? each.textContent), ['More for this page', 'Open in Excel', 'Save']);
  equal(page.sent.length, 0);
});

test('A shortcut presses its button, on any keyboard', async () => {
  const { page, say, presses, cell, find } = await openTop();
  const frame = made(), taken = [];
  page.addEventListener('keydown', (event) => { if (event.key !== 'Control') taken.push(event.defaultPrevented); });
  frame.account.menu[0].buttons[0].key = 'Ctrl+,';
  frame.page.more[0].key = 'Ctrl+1';
  frame.status[0].action = button(31, 'Calculate', { key: 'Ctrl+Shift+E' });
  frame.projects.unshift({ ...structuredClone(frame.projects[0]), id: 'other', menu: [{ buttons: [button(77, 'Save', { from: 760, key: 'Ctrl+S' })] }] });
  say(frame);
  for (const inBox of [false, true]) {
    if (inBox) cell();
    for (const [keys, as, wanted] of [['Ctrl+s', undefined, 7], ['Ctrl+s', 'س', 7], ['Ctrl+n', undefined, 9], ['Ctrl+n', 'ى', 9], ['Ctrl+1', '&', 2], ['Ctrl+Shift+e', undefined, 31]]) {
      await press(keys, { as });
      equal([keys, as ?? '', presses()], [keys, as ?? '', [wanted]]);
    }
  }
  // A letter that is typed counts and not its place: the key marked S on another layout.
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 2, key: 's', code: 'KeyO', windowsVirtualKeyCode: 83 });
  equal(presses(), [7]);
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 2, key: 'o', code: 'KeyS', windowsVirtualKeyCode: 79 });
  equal(presses(), []);
  // press() gives a sign no place, and each layout has another sign there.
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 2, key: 'و', code: 'Comma', windowsVirtualKeyCode: 188 });
  equal([presses(), taken.at(-1)], [[11], true]);
  await browser('Input.dispatchKeyEvent', { type: 'rawKeyDown', modifiers: 6, key: 's', code: 'KeyS', windowsVirtualKeyCode: 83 });
  equal(presses(), []);
  taken.length = 0;
  for (const keys of ['Ctrl+Shift+s', 'Ctrl+Alt+s', 's', 'Alt+s', 'Ctrl+e']) await press(keys);
  equal([presses(), taken.includes(true)], [[], false]);
  find('Back').focus();
  taken.length = 0;
  await press('Ctrl+s', { times: 3 });
  equal([presses(), taken], [[7], [true, true, true]]);
});

test('A shortcut reaches a banner action', async () => {
  const frame = made();
  frame.page.banners = [{ id: 'retry', kind: 'info', text: 'Try again', close: null, actions: [button(71, 'Retry', { key: 'Ctrl+Shift+R' })] }];
  const { presses } = await openTop(frame);
  await press('Ctrl+Shift+r');
  equal(presses(), [71]);
});

test('Back, Forward and both sides answer their keys', async () => {
  const frame = made();
  const keys = ['Ctrl+b', 'Ctrl+f', 'Ctrl+l', 'Ctrl+r'];
  [frame.back, frame.forward, frame.sidebar, frame.sidePane].forEach((item, i) => Object.assign(item, { on: true, why: null, key: keys[i] }));
  const { presses } = await openTop(frame);
  for (const key of keys) await press(key);
  equal(presses(), [3, 4, 5, 6]);
});

test('Ctrl+F5 does not run the action of F5', async () => {
  const frame = made('Run');
  frame.page.main.key = 'F5';
  const { page, presses } = await openTop(frame);
  // Dispatch in the page so that an unclaimed key cannot reload the browser.
  const f5 = (ctrlKey) => page.document.body.dispatchEvent(new page.KeyboardEvent('keydown',
    { key: 'F5', code: 'F5', ctrlKey, bubbles: true, cancelable: true }));
  equal([f5(true), presses()], [true, []]);
  equal([f5(false), presses()], [false, [1]]);
});

test('Project and status text use their own direction', async () => {
  const frame = made();
  frame.projects[0].title = 'مشروع 3';
  frame.status[0].text = 'تحديث 5';
  const { all } = await openTop(frame);
  equal(all('.top-project, .status .cut').map((label) => [label.textContent, label.dir]), [['مشروع 3', 'auto'], ['تحديث 5', 'auto']]);
});

test('A shortcut waits while something else has the keys', async () => {
  const { page, get, say, find, presses, cell } = await openTop();
  const taken = [];
  page.addEventListener('keydown', (event) => { if (event.key !== 'Control') taken.push(event.defaultPrevented); });
  await click(find('More for this page'));
  await press('Ctrl+s');
  equal([presses(), taken.at(-1), get('.menu:popover-open') !== null], [[], true, true]);
  await press('Escape');
  const card = page.document.createElement('dialog');
  get('.page-body').append(card);
  card.showModal();
  await press('Ctrl+s');
  equal([presses(), taken.at(-1)], [[], true]);
  card.close();
  const at = cell();
  at.dispatchEvent(new page.KeyboardEvent('keydown', { key: 's', code: 'KeyS', ctrlKey: true, bubbles: true, isComposing: true }));
  equal(presses(), []);
  await compose(['س']);
  await press('Ctrl+s');
  equal(presses(), [7]);
  const frame = made();
  Object.assign(frame.projects[0].menu[0].buttons[1], { on: false, why: 'Nothing to save.' });
  say(frame);
  await press('Ctrl+s');
  equal([presses(), taken.at(-1)], [[], true]);
});

test('A key of a row is heard in its open menu alone', async () => {
  const { find, say, presses, get } = await openTop();
  const frame = made();
  frame.page.more[0].key = 'R';
  say(frame);
  const row = [...get('.top-more .menu').children].find((each) => each.textContent.startsWith('Add fitting'));
  equal([row.getAttribute('aria-keyshortcuts'), row.querySelector('kbd').textContent], ['R', 'R']);
  await press('r');
  equal(presses(), []);
  await click(find('More for this page'));
  await press('r');
  equal([presses(), get('.menu:popover-open')], [[2], null]);
});

test('The sidebar over the page closes by Escape, once', async () => {
  const { page, get, widths, presses, active } = await openTop(made(), 600, 320, 0, true);
  get('.side .nav-row').focus();
  await press('Escape');
  await press('Escape');
  equal(presses(), [5]);
  widths(0);
  equal([active(), page.document.activeElement.closest('.top-side') !== null], ['Collapse navigation', true]);
  await press('Escape');
  equal(presses(), []);
  // Opened again it asks again.
  widths(320, 0, true);
  await press('Escape');
  equal(presses(), [5]);
  // Beside the page it stays.
  widths(320);
  await press('Escape');
  equal(presses(), []);
});

test('A key on another button closes the sidebar too', async () => {
  const { find, widths, presses } = await openTop(made(), 600, 320, 0, true);
  find('Export PDF').focus();
  await press('Enter');
  equal(presses().sort(), [23, 5]);
  widths(0);
  // The sidebar's own button asks by itself, and nothing asks again before the answer.
  widths(320, 0, true);
  find('Collapse navigation').focus();
  await press('Enter');
  await press('Escape');
  equal(presses(), [5]);
});

test('A press never ends on another project', async () => {
  const { page, find, say, presses, box } = await openTop(made(read));
  const next = made(read);
  next.projects[0].id = next.open.project = 'project-2';
  next.page.main.press = 41;
  next.page.export.press = 42;
  next.status = [{ id: 'state', text: 'Calculate', tone: 'neutral', opensPage: null, opensTab: null, action: button(43, 'Calculate') }];
  const first = made(read);
  first.status = [{ ...next.status[0], action: button(33, 'Calculate') }];
  for (const target of [() => find(read), () => find('Export PDF'), () => page.document.querySelector('button.status-item')]) {
    say(first);
    const at = box(target()), x = at.x + at.width / 2, y = at.y + at.height / 2;
    await mouse('mouseMoved', x, y);
    await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
    say(next);
    await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
    equal(presses(), []);
  }
});

test('Dragging the sidebar edge closes an open menu', async () => {
  const { page, get, find, box, cell } = await openTop(made(read), 1000, 300);
  page.say({ t: 'widths', v: 1, sidebar: { width: 300, over: false, edge: { least: 216, most: 420 } }, pane: { width: 0, left: false, expanded: false, edge: null } });
  await click(find('Export options'));
  equal(get('.menu:popover-open') !== null, true);
  const x = box('.side > .edge').left + 4;
  await drag([[x, 300], [x + 40, 300]]);
  equal(get('.menu:popover-open'), null);
  // And the focus stays in a cell.
  const box2 = cell();
  await drag([[x, 300], [x + 40, 300]]);
  equal(page.document.activeElement === box2, true);
});

test('A press on the title gives the focus on too', async () => {
  const { page, get, box, widths, presses, active } = await openTop(made(), 700, 320, 0, true);
  for (const what of ['.top-title', '.top-drag']) {
    widths(320, 0, true);
    get('.side .nav-row').focus();
    const at = box(what);
    await mouse('mousePressed', at.left + 8, at.top + at.height / 2, { button: 'left', buttons: 1, clickCount: 1 });
    await mouse('mouseReleased', at.left + 8, at.top + at.height / 2, { button: 'left', clickCount: 1 });
    equal(presses(), [5]);
    widths(0);
    equal([active(), page.document.activeElement.closest('.top-side') !== null], ['Collapse navigation', true]);
  }
});

test('Tab goes from the row to the sidebar over the page', async () => {
  const { page, find } = await openTop(made(), 700, 320, 0, true);
  find('Side pane').focus();
  await press('Tab');
  equal(page.document.activeElement.closest('.side') !== null, true);
});

test('The main action has a tooltip for its key alone', async () => {
  const { get, find, say, box } = await openTop(made('Run'));
  const rest = async () => {
    const at = box(find('Run'));
    await mouse('mouseMoved', 700, 400);
    await mouse('mouseMoved', at.left + 8, at.top + 8);
    await new Promise((resolve) => setTimeout(resolve, 400));
  };
  await rest();
  equal(get('.tip'), null);
  const frame = made('Run');
  frame.page.main.key = 'F5';
  say(frame);
  await rest();
  equal(get('.tip').textContent, 'RunF5');
});

test('A press outside the sidebar closes it alone', async () => {
  const { page, get, widths, presses, active, cell, find } = await openTop(made(), 600, 320, 0, true);
  const box = cell();
  box.style.cssText = 'position: absolute; left: 400px; top: 100px; width: 100px';
  const heard = [];
  for (const type of ['mousedown', 'click', 'focus']) box.addEventListener(type, () => heard.push(type));
  get('.side .nav-row').focus();
  for (let time = 0; time < 2; time++) await click(box);
  equal([presses(), heard, page.document.activeElement.closest('.side') !== null], [[5], [], true]);
  widths(0);
  equal([active(), get('.over-press')], ['Collapse navigation', null]);
  await click(box);
  equal([presses(), page.document.activeElement === box], [[], true]);
  widths(320, 0, true);
  // The status line lies under the layer too, and a press inside the sidebar is no press outside it.
  equal(page.document.elementFromPoint(500, 620).className, 'over-press');
  await click(get('.side .nav-row'));
  equal(presses(), [9]);
  // Another button of the row closes it and does its own work. The sidebar's own closes it by its press alone.
  await click(find('Export PDF'));
  equal(presses(), [5, 23]);
  widths(320, 0, true);
  await click(find('Collapse navigation'));
  equal(presses(), [5]);
});

test('Hidden by anything, the sidebar gives its focus on', async () => {
  const { page, all, say, widths, presses, active } = await openTop(made(), 600, 320, 0, true);
  const row = all('.nav-row').find((each) => each.textContent === 'Fittings');
  await click(row);
  equal([presses(), page.document.activeElement === row], [['open'], true]);
  const frame = made();
  frame.open.page = 'fittings';
  widths(0);
  say(frame);
  equal(active(), 'Collapse navigation');
  // A narrower window takes a sidebar that stood beside the page.
  widths(320);
  all('.nav-row')[0].focus();
  widths(0);
  equal(active(), 'Collapse navigation');
});

test('Escape in a menu or a tooltip is not the sidebar', async () => {
  const { get, presses, active, page } = await openTop(made(), 600, 320, 0, true);
  get('.nav-foot').focus();
  await press('Enter');
  equal(get('.menu:popover-open') !== null, true);
  await press('Escape');
  equal([get('.menu:popover-open'), presses(), page.document.activeElement.className], [null, [], 'nav-foot']);
  // By the keyboard, so that its tooltip comes.
  await press('Tab');
  await hold('Shift', () => press('Tab'));
  get('.top-side > button').focus();
  await until(() => get('.tip') !== null);
  equal(active(), 'Collapse navigation');
  await press('Escape');
  equal([get('.tip'), presses()], [null, []]);
  await press('Escape');
  equal(presses(), [5]);
});

test('An Escape that something else took closes nothing', async () => {
  const { page, get, say, presses } = await openTop(made(), 600, 320, 0, true);
  const card = page.document.createElement('dialog');
  get('.page-body').append(card);
  card.showModal();
  await press('Escape');
  equal([presses(), card.open], [[], false]);
  const at = page.document.createElement('input'), take = (event) => event.preventDefault();
  get('.top').append(at);
  at.focus();
  at.addEventListener('keydown', take);
  await press('Escape');
  at.removeEventListener('keydown', take);
  at.dispatchEvent(new page.KeyboardEvent('keydown', { key: 'Escape', bubbles: true, isComposing: true }));
  equal(presses(), []);
  const frame = made();
  Object.assign(frame.sidebar, { on: false, why: 'Not now.' });
  say(frame);
  await press('Escape');
  equal(presses(), []);
  say(made());
  await press('Escape');
  equal(presses(), [5]);
});

test('A frame that fails takes one part away', async () => {
  const { page, get, say, cell, all } = await openTop();
  expectFailures(page);
  const box = cell(), bad = made();
  box.setSelectionRange(1, 1);
  bad.status[0].text = { a: 1 };
  say(bad);
  const whole = () => [get('#cell') === box, page.document.activeElement === box, box.value, box.selectionStart];
  equal([page.sent.filter(({ t }) => t === 'failed').length, get('.status'), all('.top').length, whole()], [1, null, 1, [true, true, '12', 1]]);
  say(made());
  equal([get('.status').textContent.includes('Calculate'), page.sent.length], [true, 1]);
  bad.status[0].text = 'Calculate';
  bad.page.export.label = { a: 1 };
  say(bad);
  equal([page.sent.length, get('.top'), get('.status') !== null, get('.nav-row') !== null, whole()], [2, null, true, true, [true, true, '12', 1]]);
  say(made());
  equal([get('.top') !== null, whole()], [true, [true, true, '12', 1]]);
});

test('A name in the row is text', async () => {
  const { page, get, say, all } = await openTop(made(), 759);
  const frame = made('x'), bad = '<img src=x onerror="window.ran = 1">';
  frame.projects[0].title = frame.page.main.label = frame.page.more[0].label = frame.back.label = frame.status[0].text = bad;
  frame.projects[0].elements[0].pages[0].title = bad;
  say(frame);
  await mouse('mouseMoved', 5, 300);
  await new Promise((resolve) => setTimeout(resolve, 100));
  equal([all('img').length, page.ran === undefined, get('.top-between + .cut').textContent], [0, true, bad]);
});
