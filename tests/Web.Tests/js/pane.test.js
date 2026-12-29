import { click, equal, mouse, press, test, until } from './run.js';
import { openPage } from './page.js';
import { drag, near, wheel } from './drawing.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';

const paper = (size = '60 40', most = 20000, at = '0 -40') =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${size}" data-most="${most}" data-at="${at}">
    <path d="M25 15h10v10H25Z" data-entity="a:1"/></svg>`;
const part = (caption, height = 0, svg = paper()) => ({ caption, height, svg, hidden: '' });
const draw = (page, ...parts) => page.say({ t: 'drawing', v: 1, room: 'side', parts });
const drawings = page => [...page.document.querySelectorAll('.drawing > svg')];
const widths = (page, width, expanded = false, left = false) => page.say({ t: 'widths', v: 1,
  sidebar: { width: expanded ? 1100 - width : 0, over: false, edge: null },
  pane: { width, expanded, left, edge: null } });

async function open() {
  const page = await openPage(1100, 640);
  page.turned = [];
  page.addEventListener('wheel', event => page.turned.push(event.defaultPrevented));
  widths(page, 332);
  page.say(frame);
  page.say(pane);
  return page;
}

test('Only the named drawing gets the range', async () => {
  const page = await open();
  draw(page, { ...part('One', 600), groupId: 'a', groupTitle: 'One' },
    { ...part('Two', 600), groupId: 'b', groupTitle: 'Two', main: true });
  page.say({ t: 'marked', v: 1, room: 'side', entities: [], band: { x: '1', y: '1', width: '2', height: '2' } });
  equal(drawings(page).map(svg => !!svg.querySelector('.band')), [false, true]);
  equal(page.document.querySelector('.drawings').scrollTop, 0);
});

test('Page messages leave the side drawing alone', async () => {
  const page = await open();
  draw(page, part('One'));
  const before = drawings(page)[0];
  page.say({ ...pane, room: 'page', none: 'Empty' });
  page.say({ t: 'drawing', v: 1, room: 'page', parts: [] });
  equal(drawings(page)[0] === before, true);
});

test('A new paper keeps the scene point and scale', async () => {
  const page = await open();
  const show = (...args) => draw(page, part('One', 0, paper(...args)));
  const matrix = () => drawings(page)[0].getScreenCTM();
  const point = (x, y) => new DOMPoint(x, y).matrixTransform(matrix());
  show();
  const fit = matrix().a;
  const { x, y } = point(45, 10);
  await wheel(page, 3, Math.round(x), Math.round(y));
  const before = point(45, 10), scale = matrix().a;
  near(scale, fit * 1.2 ** 3);
  show('108 72', 11111.111);
  near(matrix().a, scale / 1.8);
  near(point(81, 18).x, before.x);
  near(point(81, 18).y, before.y);
  show('70 40', 20000, '-10 -40');
  near(matrix().a, scale);
  near(point(55, 10).x, before.x);
  near(point(55, 10).y, before.y);
  page.say({ ...pane, view: 'sheet' });
  show();
  near(matrix().a, fit);
});

test('A wheel scrolls parts and Ctrl zooms one', async () => {
  const page = await open();
  draw(page, part('One', 450), part('Two', 450));
  const boxes = () => drawings(page).map(svg => svg.getAttribute('viewBox'));
  const before = boxes();
  const top = () => drawings(page)[0].getBoundingClientRect().top;
  const y = top();
  await wheel(page, -1, 930, 300);
  equal(boxes(), before);
  await until(() => top() < y);
  await wheel(page, 1, 930, 300, { modifiers: 2 });
  equal([boxes()[0] !== before[0], boxes()[1] === before[1]], [true, true]);
});

test('One pick marks both parts and posts once', async () => {
  const page = await open();
  draw(page, part('One', 200), part('Two'));
  const { x, y } = new DOMPoint(30, 20).matrixTransform(drawings(page)[0].getScreenCTM());
  await drag([[x, y]]);
  equal(drawings(page).map(svg => svg.querySelectorAll('.ink path').length), [1, 1]);
  equal(page.sent.filter(m => m.t === 'picked').map(m => [m.room, m.entity]), [['side', 'a:1']]);
});

test('A pick names the place its drawing came for', async () => {
  const page = await open();
  draw(page, part('One'));
  const { x, y } = new DOMPoint(30, 20).matrixTransform(drawings(page)[0].getScreenCTM());
  page.say({ ...frame, open: { ...frame.open, project: 'project-2' } });
  await drag([[x, y]]);
  // The next drawing has a shape of the same name, which is not picked yet.
  draw(page, part('One'));
  await drag([[x, y]]);
  equal(page.sent.filter(m => m.t === 'picked').map(m => [m.project, m.page, m.tab, m.entity]),
    [['project-1', '', 'drawing', 'a:1'], ['project-2', '', 'drawing', 'a:1']]);
});

test('A press begun before another drawing picks nothing', async () => {
  const page = await open();
  draw(page, part('One'));
  const { x, y } = new DOMPoint(30, 20).matrixTransform(drawings(page)[0].getScreenCTM());
  await mouse('mousePressed', x, y, { button: 'left', buttons: 1, clickCount: 1 });
  page.say({ ...frame, open: { ...frame.open, project: 'project-2' } });
  draw(page, part('One'));
  await mouse('mouseReleased', x, y, { button: 'left', clickCount: 1 });
  equal(page.sent.filter(m => m.t === 'picked'), []);
  await drag([[x, y]]);
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.project), ['project-2']);
});

test('A blank press clears a pick in another part', async () => {
  const page = await open();
  draw(page, part('One', 200), part('Two', 200, paper().replace('a:1', 'a:2')));
  const [first, second] = drawings(page);
  const { x, y } = new DOMPoint(30, 20).matrixTransform(first.getScreenCTM());
  await drag([[x, y]]);
  equal(first.querySelectorAll('.ink').length, 1);
  const { left, top } = second.getBoundingClientRect();
  await drag([[left + 8, top + 8]]);
  equal(first.querySelectorAll('.ink').length, 0);
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.entity), ['a:1', '']);
});

test('Only an expanded 700 px pane splits the parts', async () => {
  const page = await open();
  draw(page, part('One', 200), part('Two', 150), part('Three', 150));
  for (const width of [332, 690, 700, 710, 780]) {
    widths(page, width, width !== 332);
    const [a, b, c] = drawings(page).map(svg => svg.getBoundingClientRect());
    equal([b.left > a.left, b.left === c.left, c.top > b.top], [width >= 700, true, true]);
  }
  widths(page, 780); // Dragged as wide, it still leaves the page beside it.
  const [a, b] = drawings(page).map(svg => svg.getBoundingClientRect());
  equal([b.left, b.top > a.top], [a.left, true]);
});

test('Notes keep drawings and the page keeps its words', async () => {
  const page = await open();
  page.say({ t: 'words', v: 1, text: 'Page' });
  draw(page, part('One'));
  const before = drawings(page)[0];
  const notes = Array.from({ length: 5 }, (_, i) => ({ text: String(i), go: false }));
  page.say({ ...pane, notes });
  equal(page.document.querySelector('#words').textContent, 'Page');
  equal(drawings(page)[0] === before, true);
  const list = page.document.querySelector('.pane-notes');
  equal(list.scrollHeight > list.clientHeight, true);
  page.say({ ...pane, none: 'Nothing here' });
  equal([page.document.querySelector('.drawing'), page.document.querySelector('.pane').textContent.includes('Nothing here')], [null, true]);
});

test('Fit restores every part and turns off', async () => {
  const page = await open();
  draw(page, part('One', 220), part('Two'));
  const fit = [...page.document.querySelectorAll('.pane button')].find(b => b.textContent === 'Fit');
  const boxes = () => drawings(page).map(svg => svg.getAttribute('viewBox'));
  const before = boxes();
  equal(fit.ariaDisabled, 'true');
  await wheel(page, 1, 930, 170, { modifiers: 2 });
  await until(() => fit.ariaDisabled !== 'true');
  fit.click();
  equal(boxes(), before);
  await until(() => fit.ariaDisabled === 'true');
});

test('A zero height takes the space left in either order', async () => {
  const page = await open();
  for (const heights of [[200, 0], [0, 200]]) {
    draw(page, ...heights.map((height, i) => part(String(i), height)));
    const sizes = drawings(page).map(svg => svg.getBoundingClientRect().height);
    equal(sizes[heights.indexOf(200)], 200);
    equal(sizes[0] + sizes[1], page.document.querySelector('.drawings').clientHeight);
  }
});

test('Changing a caption opens the whole set fitted', async () => {
  const page = await open();
  draw(page, part('One', 220), part('Two'));
  const scale = () => drawings(page)[0].getScreenCTM().a;
  const before = scale();
  await wheel(page, 1, 930, 170, { modifiers: 2 });
  near(scale(), before * 1.2);
  draw(page, part('One', 220), part('Three'));
  near(scale(), before);
});

const move = ['Left', 'Right', 'Expand', 'Top', 'Bottom'].map((label, i) => ({ ...frame.sidePane, label, press: 80 + i,
  key: i === 2 ? 'Ctrl+Shift+\\' : null }));
const choice = { label: 'Size', chosen: 'A', line: [], items: [{ text: 'A', error: null }, { text: 'B', error: 'Missing' }] };
const arrow = el => el.dispatchEvent(new el.ownerDocument.defaultView.KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));

test('Another tab hides the drawing and keeps its place', async () => {
  const page = await open();
  draw(page, part('One'));
  await wheel(page, 3, 930, 400);
  const seen = () => drawings(page).map(svg => svg.checkVisibility() && svg.getAttribute('viewBox'));
  const before = seen();
  page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
  equal(seen(), [false]);
  page.say(frame);
  equal(seen(), before);
});

test('A choice the window did not take is marked back', async () => {
  const page = await open();
  page.say({ ...pane, choice });
  const [a, b] = page.document.querySelectorAll('.pane [role=radio]');
  equal(a.getBoundingClientRect().height, 28);
  const marks = () => [a, b].map(item => [item.ariaChecked, item.tabIndex]);
  b.click();
  equal(marks(), [['false', -1], ['true', 0]]);
  page.say({ ...pane, choice, notes: [{ text: 'B cannot be drawn', go: false }] });
  equal(marks(), [['true', 0], ['false', -1]]);
});

test('Drawings that stand together show their names', async () => {
  const page = await open();
  const names = () => [...page.document.querySelectorAll('.drawing-name')].map(name => name.checkVisibility() && name.textContent);
  draw(page, part('Section A', 200), part('Section B', 200));
  equal(names(), ['Section A', 'Section B']);
  draw(page, part('Plan'));
  equal(names(), []);
});

test('Tabs wrap and send the open project', async () => {
  const page = await open();
  const tabs = page.document.querySelectorAll('.pane [role=tab]');
  equal(tabs.length, 2);
  equal(tabs[0].ariaSelected, 'true');
  arrow(tabs[0]);
  equal(page.document.activeElement === tabs[1], true);
  equal(page.sent.at(-1), { t: 'open', v: 1, project: 'project-1', page: '', tab: 'issues' });
});

test('Choices views and links name their values', async () => {
  const page = await open();
  page.say({ ...pane, choice, notes: [{ text: 'Go', go: true }] });
  const [a, b, plan] = page.document.querySelectorAll('.pane [role=radio]');
  a.click();
  plan.click();
  equal(b.dataset.tip, 'Missing');
  arrow(a);
  arrow(plan);
  page.document.querySelector('.pane-notes button').click();
  equal(page.sent.filter(m => m.t === 'choose').map(m => [m.project, m.tab, m.what, m.value]),
    ['B', 'sheet', 'Go'].map((v, i) => ['project-1', 'drawing', ['choice', 'view', 'note'][i], v]));
});

test('Crowded choices use a list even without drawings', async () => {
  const page = await open();
  const items = Array.from({ length: 8 }, (_, i) => ({ text: 'Size ' + i, error: i === 1 ? 'Missing' : null }));
  page.say({ ...pane, choice: { ...choice, items, chosen: 'Size 0' }, none: 'No drawing' });
  const drop = page.document.querySelector('.pane .dropdown');
  await until(() => drop.checkVisibility());
  drop.click();
  const option = page.document.querySelectorAll('.pane [role=option]')[1];
  await until(() => option.dataset.tip === 'Missing');
  option.click();
  equal(page.sent.at(-1).value, 'Size 1');
  const sent = page.sent.length;
  drop.click();
  await until(() => page.document.querySelector('.pane [role=option]')?.checkVisibility());
  page.document.querySelector('.pane [role=option]').click(); // The one that is chosen.
  equal(page.sent.length, sent);
  drop.focus();
  widths(page, 780, true);
  await until(() => !drop.checkVisibility());
  equal(page.document.activeElement.textContent, 'Size 0');
});

test('Choice text is never markup', async () => {
  const page = await open();
  const text = '<img src=x onerror=alert(1)>';
  page.say({ ...pane, choice: { ...choice, items: [{ text, error: null }], chosen: text } });
  equal(page.document.querySelector('.pane [role=radio]').textContent, text);
  equal(page.document.querySelector('.pane img'), null);
});

test('Move checks the current side and expansion', async () => {
  const page = await open();
  page.say({ ...frame, move });
  const menu = page.document.querySelector('.pane .menu');
  const checks = () => [...menu.querySelectorAll('[aria-checked]')].map(b => b.ariaChecked);
  page.document.querySelector('.pane button[aria-label=Move]').click();
  equal(menu.querySelector('.menu-words').textContent, 'Move to');
  equal(menu.querySelector('[role=group]').ariaLabel, 'Move to');
  equal(menu.querySelector('kbd').textContent, move[2].key);
  equal(checks(), ['false', 'true', 'false', 'false', 'false']);
  menu.querySelector('button').click();
  equal(page.sent.at(-1).button, 80);
  page.say({ ...frame, move: move.map((side, i) => i === 3 ? { ...side, on: false, why: 'No room' } : side) });
  const top = page.document.querySelectorAll('.pane-docks button')[2];
  equal([top.ariaDisabled, top.ariaDescription], ['true', 'No room']);
  page.say({ ...frame, move });
  widths(page, 780, true, true);
  equal(checks(), ['true', 'false', 'false', 'false', 'true']);
  for (const dock of ['top', 'bottom']) {
    page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
      pane: { width: 1100, height: 230, dock, expanded: false, left: false, edge: null } });
    equal(checks(), ['false', 'false', String(dock === 'top'), String(dock === 'bottom'), 'false']);
  }
});

test('The four dock icons share a row, focus and keys', async () => {
  const page = await open();
  page.say({ ...frame, move });
  const button = page.document.querySelector('.pane button[aria-label=Move]');
  button.focus();
  await press('Enter');
  const menu = page.document.querySelector('.pane-move');
  const docks = [...menu.querySelectorAll('[role=menuitemradio]')];
  equal(docks.map(d => d.textContent), ['Left', 'Right', 'Top', 'Bottom']);
  equal(docks.every(d => d.offsetTop === docks[0].offsetTop && d.offsetWidth === 28 &&
    d.querySelector('svg').childElementCount > 0 && page.getComputedStyle(d.querySelector('svg')).visibility === 'visible'), true);
  const at = () => docks.indexOf(page.document.activeElement);
  equal(at(), 0);
  await press('ArrowLeft');
  equal(at(), 3);
  await press('ArrowRight');
  equal(at(), 0);
  await press('ArrowRight');
  await press('ArrowRight');
  await press('Enter');
  equal([page.sent.at(-1).button, button.ariaExpanded, page.document.activeElement === button], [83, 'false', true]);
  button.click();
  docks[3].click();
  equal(page.sent.at(-1).button, 84);
});

test('Move to new window uses the active project and tab', async () => {
  const page = await open();
  page.say({ ...frame, move, open: { ...frame.open, tab: 'issues' } });
  const button = page.document.querySelector('.pane button[aria-label=Move]');
  button.focus();
  await press('ArrowUp');
  equal(page.document.activeElement.textContent, 'Move to new window');
  await press('Enter');
  const { t, project, tab } = page.sent.at(-1);
  equal([t, project, tab, button.ariaExpanded], ['detach', frame.open.project, 'issues', 'false']);
});

test('Move to title bar takes the focus with it', async () => {
  const page = await open();
  page.say({ ...frame, move, open: { ...frame.open, tab: 'issues' } });
  page.document.querySelector('.pane button[aria-label=Move]').focus();
  await press('ArrowUp');
  await press('ArrowUp');
  equal(page.document.activeElement.textContent, 'Move to title bar');
  await press('Enter');
  const { t, project, tab, action } = page.sent.at(-1);
  equal([t, project, tab, action], ['pin', frame.open.project, 'issues', 'show']);
  const pinned = [frame.tabs.find(t => t.id === 'issues')];
  page.say({ ...frame, open: { ...frame.open, tab: 'issues' }, pinned });
  equal(page.document.activeElement.closest('[role=tab]')?.textContent, pinned[0].title);
});

test('Backslash expands and returns the page focus', async () => {
  const page = await open();
  page.say({ ...frame, move });
  const box = page.document.createElement('input');
  page.document.querySelector('main').prepend(box);
  box.focus();
  for (const expanded of [true, false]) {
    page.document.activeElement.dispatchEvent(new page.KeyboardEvent('keydown', {
      code: 'Backslash', key: 'ذ', ctrlKey: true, shiftKey: true, bubbles: true }));
    equal(page.sent.pop().button, 82);
    widths(page, expanded ? 780 : 332, expanded);
    equal(page.document.activeElement === (expanded ? page.document.querySelector('.pane [aria-selected=true]') : box), true);
  }
});

async function searchAfterNote(what) {
  const page = await open();
  const items = Array.from({ length: 12 }, (_, i) => ({ text: 'Size ' + (i + 1), error: null }));
  const views = items.map(({ text }, i) => ({ id: 'v' + i, title: text }));
  const message = { ...pane, choice: { ...choice, items, chosen: 'Size 1' }, views, view: 'v0' };
  page.say(message);
  const label = what === 'choice' ? 'Size' : 'View';
  const drop = page.document.querySelector(`.pane .dropdown[aria-label="${label}"]`);
  await until(() => drop.checkVisibility());
  await click(drop);
  const host = drop.parentElement, box = host.querySelector('.list-search input');
  const options = () => [...host.querySelectorAll('[role=option]')];
  equal(options().length, 12);
  await press('1');
  page.say(structuredClone({ ...message, notes: [{ text: 'Checked', go: false }] }));
  equal([drop.ariaExpanded, box.value, page.document.activeElement === box], ['true', '1', true]);
  equal(options().filter(item => !item.hidden).map(item => item.textContent), ['Size 1', 'Size 10', 'Size 11', 'Size 12']);
  await click(options()[11]);
  const value = what === 'choice' ? 'Size 12' : 'v11';
  equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, tab: pane.tab, what, value });

  page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
  page.say(structuredClone({ ...message, tab: 'issues' }));
  await click(drop);
  await press('1');
  await click(options()[11]);
  equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, tab: 'issues', what, value });
}

test('A new note keeps the pane choice search', async () => searchAfterNote('choice'));
test('A new note keeps the pane view search', async () => searchAfterNote('view'));

test('A status refresh leaves an open choice list alone', async () => {
  const page = await open();
  const items = Array.from({ length: 8 }, (_, i) => ({ text: 'Size ' + i, error: null }));
  page.say({ ...pane, choice: { ...choice, items, chosen: 'Size 0' } });
  const button = page.document.querySelector('.pane .dropdown');
  button.click();
  equal(button.ariaExpanded, 'true');
  page.say({ ...frame, status: [] });
  equal(button.ariaExpanded, 'true');
});

// What the page holds is drawn hidden, and the browser then takes the focus from it.
const drawn = page => new Promise(resolve => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
const tabs = page => [...page.document.querySelectorAll('.pane [role=tab]')];
function centre(tab) {
  const { left, top, width, height } = tab.getBoundingClientRect();
  return [left + width / 2, top + height / 2];
}
const tabActions = page => page.sent.filter(m => ['open', 'pin', 'detach'].includes(m.t)).map(m => [m.t, m.project, m.tab, m.action ?? '']);

test('Drop on title pins an inactive tab directly', async () => {
  const page = await open();
  const title = page.document.querySelector('.top-drag');
  await drag([centre(tabs(page)[1]), [centre(title)[0], 20]]);
  equal(tabActions(page), [['pin', frame.open.project, 'issues', 'show']]);
  equal(page.document.querySelector('.tab-ghost, [data-tab-target], [data-dragging]'), null);
});

test('Drop outside detaches only the dragged tab', async () => {
  const page = await open();
  await drag([centre(tabs(page)[0]), [1050, 350], [page.innerWidth + 12, 350]]);
  equal(tabActions(page), [['detach', frame.open.project, 'drawing', '']]);
});

test('A drop past any side of the window detaches', async () => {
  const page = await open();
  for (const to of [[-12, 350], [300, -12], [300, page.innerHeight + 12]]) {
    page.sent.length = 0;
    await drag([centre(tabs(page)[0]), [600, 300], to]);
    equal(tabActions(page), [['detach', frame.open.project, 'drawing', '']]);
  }
});

// Drags a tab over the title, lets something happen, and gives what the release then does.
async function interrupted(page, happen) {
  const tab = tabs(page)[1], start = centre(tab), title = [centre(page.document.querySelector('.top-drag'))[0], 20];
  page.sent.length = 0;
  await mouse('mouseMoved', ...start);
  await mouse('mousePressed', ...start, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', start[0], start[1] + 9, { button: 'left', buttons: 1 });
  await until(() => !!page.document.querySelector('.tab-ghost'));
  await mouse('mouseMoved', ...title, { button: 'left', buttons: 1 });
  await until(() => page.document.querySelector('.top').dataset.tabTarget === 'over');
  await happen(tab);
  const going = !!page.document.querySelector('.tab-ghost');
  await mouse('mouseReleased', ...title, { button: 'left', clickCount: 1 });
  equal(page.document.querySelector('.tab-ghost, [data-tab-target], [data-dragging]'), null);
  return [going, tabActions(page)];
}

test('An interrupted tab drag drops nothing', async () => {
  const page = await open();
  const project = frame.projects[0].id;
  for (const [name, happen] of Object.entries({
    // The browser says so with the pointer's next move.
    pointer: tab => { tab.releasePointerCapture(1); return mouse('mouseMoved', 600, 300, { button: 'left', buttons: 1 }); },
    focus: () => page.dispatchEvent(new page.Event('blur')),
    hidden: () => widths(page, 0),
    // The product takes the tab away. A tab that is no longer in the page hears of no lost pointer.
    gone: () => { page.say({ ...frame, tabs: frame.tabs.filter(each => each.id !== 'issues') }); },
    project: () => page.say(JSON.parse(JSON.stringify(frame).replaceAll(project, 'project-2'))),
  })) {
    equal([name, ...await interrupted(page, async tab => { await happen(tab); await drawn(page); })], [name, false, []]);
    widths(page, 332);
    page.say(frame);
  }
});

test('Only its own pointer and Escape end a tab drag', async () => {
  const page = await open();
  const keys = [];
  page.document.addEventListener('keydown', event => keys.push(event.key));
  const pinned = [true, [['pin', frame.open.project, 'issues', 'show']]];
  equal(await interrupted(page, () => press('a')), pinned);
  const other = (tab, type) => tab.dispatchEvent(new page.PointerEvent(type, { bubbles: true, pointerId: 9, isPrimary: false, button: 0, clientX: 600, clientY: 20 }));
  equal(await interrupted(page, tab => { other(tab, 'pointerup'); other(tab, 'pointercancel'); }), pinned);
  equal(await interrupted(page, () => press('Escape')), [false, []]);
  equal(keys, ['a']);
  other(tabs(page)[1], 'pointerdown');
  await drag([centre(tabs(page)[1]), [600, 200], [600, 20]], 'right');
  equal([page.document.querySelector('.tab-ghost'), tabActions(page)], [null, []]);
});

test('A tab dropped on a title button does nothing', async () => {
  const page = await open();
  const button = [...page.document.querySelectorAll('.top button')].find(each => each.checkVisibility());
  await drag([centre(tabs(page)[1]), [600, 200], centre(button)]);
  equal([tabActions(page), page.document.querySelector('.tab-ghost')], [[], null]);
});

test('A cancelled or missed drop leaves clicks alone', async () => {
  const page = await open();
  const other = tabs(page)[1], start = centre(other);
  await drag([start, [300, 200]]);
  await mouse('mousePressed', ...start, { button: 'left', buttons: 1, clickCount: 1 });
  await mouse('mouseMoved', 300, 20, { button: 'left', buttons: 1 });
  await until(() => !!page.document.querySelector('.tab-ghost'));
  await press('Escape');
  equal(page.document.querySelector('.tab-ghost, [data-tab-target], [data-dragging]'), null);
  await mouse('mouseReleased', 300, 20, { button: 'left', clickCount: 1 });
  equal(tabActions(page), []);
  await drag([start, [start[0] + 2, start[1]]]);
  equal(tabActions(page), [['open', frame.open.project, 'issues', '']]);
});

test('A window with one tab is named after it', async () => {
  const page = await openPage(600, 640);
  page.say({ t: 'standalone', v: 1, project: 'project-1', tab: 'drawing', title: 'Drawing' });
  equal([page.document.title, page.document.querySelector('.top'), tabs(page).length], ['Drawing', null, 0]);
});

test('A full tab has its content and no duplicate strip', async () => {
  const page = await open();
  draw(page, part('One'));
  const before = drawings(page)[0];
  for (const more of [{ pinned: [frame.tabs[0]] }, { standalone: true }]) {
    page.say({ ...frame, move, ...more });
    equal([tabs(page).length, drawings(page)[0] === before, before.checkVisibility()], [0, true, true]);
  }
});

const input = page => {
  const box = page.document.createElement('input');
  page.document.querySelector('.page-body').append(box);
  box.focus();
  return box;
};

test('A tab is marked by the window alone', async () => {
  const page = await open();
  const marks = () => tabs(page).map(tab => [tab.ariaSelected, tab.tabIndex]);
  const first = [['true', 0], ['false', -1]];
  await click(tabs(page)[1]);
  equal(marks(), first);
  page.say({ ...frame, status: [] }); // Refused: the frame that comes next has the same tab open.
  equal(marks(), first);
  arrow(tabs(page)[0]);
  equal(marks(), first);
  page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
  equal(marks(), [['false', -1], ['true', 0]]);
});

test('A tab pressed back before the answer is asked', async () => {
  const page = await open();
  const asked = () => page.sent.filter(m => m.t === 'open').map(m => m.tab);
  await click(tabs(page)[0]);
  equal(asked(), []);
  await click(tabs(page)[1]);
  await click(tabs(page)[0]);
  equal(asked(), ['issues', 'drawing']);
});

test('A tab that hides the focus takes it', async () => {
  const page = await open();
  page.say({ ...pane, notes: [{ text: 'Go', go: true }] });
  page.document.querySelector('.pane-notes button').focus();
  page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
  await drawn(page);
  equal(page.document.activeElement === tabs(page)[1], true);
  const box = input(page);
  page.say(frame);
  equal(page.document.activeElement === box, true);
});

test('Restoring takes no focus from the other parts', async () => {
  const page = await open();
  for (const selector of ['.side .nav-row', '.top button[aria-label="Side pane"]']) {
    input(page);
    widths(page, 780, true);
    await drawn(page);
    const pressed = page.document.querySelector(selector);
    pressed.focus();
    page.say({ t: 'widths', v: 1, sidebar: { width: 320, over: false, edge: null }, pane: { width: 332, expanded: false, left: false, edge: null } });
    equal([selector, page.document.activeElement === pressed], [selector, true]);
  }
});

test('The edge that expanding hides gives its focus on', async () => {
  const page = await open();
  const beside = () => page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: 332, expanded: false, left: false, edge: { least: 332, most: 460 } } });
  beside();
  const edge = page.document.querySelector('.pane > .edge');
  edge.focus();
  widths(page, 780, true);
  await drawn(page);
  equal(page.document.activeElement === tabs(page)[0], true);
  beside();
  equal(page.document.activeElement === edge, true);
});

test('Tabs with long titles keep Move and their keys', async () => {
  const page = await open();
  const title = 'A title that is longer than the pane has room for';
  widths(page, 280);
  page.say({ ...frame, move, tabs: ['drawing', 'issues', 'notes'].map(id => ({ id, title })) });
  const row = page.document.querySelector('.pane-tabs').getBoundingClientRect();
  const end = page.document.querySelector('.pane button[aria-label=Move]').getBoundingClientRect().right;
  equal([row.height, end <= row.right, tabs(page).every(tab => tab.clientWidth > 40)], [45, true, true]);
  equal([...page.document.querySelector('.pane .menu[aria-label=Move]').children].map(row => row.tagName), ['DIV', 'DIV', 'HR', 'BUTTON', 'HR', 'BUTTON', 'BUTTON']);
  tabs(page)[0].focus();
  await until(() => page.document.querySelector('.tip')?.textContent === title);
  const at = async key => { await press(key); return tabs(page).indexOf(page.document.activeElement); };
  equal([await at('End'), await at('ArrowRight'), await at('Ctrl+ArrowRight'), await at('ArrowRight'), await at('Home')], [2, 0, 0, 1, 0]);
});

test('Details preserves the zoom in Drawing', async () => {
  const page = await open();
  draw(page, part('One'));
  const view = () => drawings(page)[0].getAttribute('viewBox');
  const fit = view();
  await wheel(page, 3, 930, 400);
  const zoom = view();
  equal(zoom !== fit, true);
  page.say({ ...frame, tabs: [...frame.tabs, { id: 'details', title: 'Details' }], open: { ...frame.open, tab: 'details' } });
  page.say({ t: 'facts', v: 1, project: frame.open.project, tab: 'details', title: 'Dimensions',
    words: false, none: 'Choose a row', sections: [] });
  equal(drawings(page)[0].checkVisibility(), false);
  page.say(frame);
  equal([drawings(page)[0].checkVisibility(), view()], [true, zoom]);
});

test('Five tabs tighten and widen with the row', async () => {
  const page = await open();
  const padding = () => tabs(page).map(tab => page.getComputedStyle(tab).paddingLeft);
  page.say({ ...frame, move });
  equal(padding(), ['10px', '10px']);
  page.say({ ...frame, move, tabs: ['Drawing', 'Plan', 'Details', 'Help', 'Issues'].map(title => ({ title, id: title.toLowerCase() })) });
  equal(padding(), Array(5).fill('6px'));
  equal(tabs(page).every(({ firstChild: name }) => name.scrollWidth <= name.clientWidth), true);
  widths(page, 280);
  await drawn(page);
  const row = page.document.querySelector('.pane-tabs'), button = row.querySelector('button[aria-label=Move]');
  equal([tabs(page).every(tab => tab.offsetWidth >= 40), button.offsetWidth, row.scrollWidth], [true, 28, row.clientWidth]);
  equal(tabs(page).every(({ firstChild: name }) => name.scrollWidth <= name.clientWidth), true);
  equal([row.querySelector('.pane-all'), row.querySelector('.tabs').scrollWidth <= row.querySelector('.tabs').clientWidth], [null, true]);
  widths(page, 460);
  await drawn(page);
  equal(padding(), Array(5).fill('10px'));
});

test('Crowded tabs list every name beside Move', async () => {
  const page = await open();
  const names = ['Drawing', 'Plan', 'Details', 'Help', 'Issues', 'Dimensions', 'Quantities', 'Summary'];
  const send = tab => page.say({ ...frame, move, open: { ...frame.open, tab },
    tabs: names.map(title => ({ title, id: title.toLowerCase() })) });
  const get = q => page.document.querySelector('.pane-tabs ' + q);
  const active = () => get('[role=tab][aria-selected=true]');
  const visible = () => {
    const box = active().getBoundingClientRect(), strip = get('.tabs').getBoundingClientRect();
    return box.left >= strip.left - 1 && box.right <= strip.right + 1;
  };
  widths(page, 280);
  send('quantities');
  equal([visible(), get('button[aria-label=Move]').offsetWidth], [true, 28]);
  const drop = get('button[aria-label="All tabs"]');
  drop.focus();
  await press('ArrowDown');
  const menu = get('.menu:popover-open');
  equal([...menu.querySelectorAll('[role=menuitemradio]')].map(b => b.textContent), names);
  equal(menu.querySelector('[aria-checked=true]').textContent, 'Quantities');
  await press('End');
  await press('Enter');
  equal(page.sent.at(-1), { t: 'open', v: 1, project: frame.open.project, page: '', tab: 'summary' });
  equal([drop.ariaExpanded, active().textContent], ['false', 'Quantities']);
  send('summary');
  equal([visible(), active().textContent], [true, 'Summary']);
  await click(drop);
  // Not over the page: the window gives the open tab the focus there by itself.
  widths(page, 780);
  await drawn(page);
  equal([get('.pane-all'), get('.menu:popover-open'), page.document.activeElement === active()], [null, null, true]);
  equal(tabs(page).every(({ firstChild: name }) => name.scrollWidth <= name.clientWidth), true);
});

test('Quick arrows in crowded tabs are not pulled back', async () => {
  const page = await open(), names = ['Drawing', 'Plan', 'Details', 'Help', 'Issues', 'Dimensions', 'Quantities', 'Summary'];
  const send = tab => page.say({ ...frame, move, open: { ...frame.open, tab }, tabs: names.map(title => ({ title, id: title.toLowerCase() })) });
  widths(page, 280);
  send('drawing');
  tabs(page)[0].focus();
  await press('ArrowRight');
  await press('ArrowRight');
  // The window's answer to the first press comes after the second.
  send('plan');
  equal(page.document.activeElement.textContent, 'Details');
  send('details');
  equal(page.document.activeElement.textContent, 'Details');
  // The window can open another tab by itself, and then the focus is not left on a tab out of sight.
  send('help');
  equal(page.document.activeElement.textContent, 'Help');
});

test('Move stays closed when its pane comes back', async () => {
  const page = await open();
  page.say({ ...frame, move });
  const isOpen = () => page.document.querySelector('.pane .menu:popover-open') !== null;
  for (const back of [() => {}, () => { page.say({ ...frame, open: { ...frame.open, tab: null } }); page.say({ ...frame, move }); }]) {
    page.document.querySelector('.pane button[aria-label=Move]').click();
    equal(isOpen(), true);
    widths(page, 0);
    back();
    widths(page, 332);
    equal(isOpen(), false);
  }
});

test('Fit returns from later parts to the first', async () => {
  const page = await open();
  draw(page, part('First', 400), part('Next', 240), part('Last', 240));
  const room = page.document.querySelector('.pane .drawings');
  drawings(page)[0].parentElement.focus();
  await press('+');
  room.scrollTop = room.scrollHeight;
  equal(room.scrollTop > 0, true);
  page.document.querySelector('.pane-tools > button').click();
  equal(room.scrollTop, 0);
});

test('A range brings only the first part into sight', async () => {
  const page = await open();
  draw(page, part('First', 400), part('Next', 600));
  const room = page.document.querySelector('.pane .drawings');
  room.scrollTop = room.scrollHeight;
  const [first, next] = drawings(page);
  const band = { x: '25', y: '15', width: '10', height: '10' };
  page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'], band });
  const check = () => {
    const rect = first.querySelector('.band').getBoundingClientRect();
    const line = first.querySelector('path').getBoundingClientRect();
    for (const side of ['top', 'bottom', 'left', 'right']) near(rect[side], line[side]);
    equal(rect.top >= room.getBoundingClientRect().top && rect.bottom <= room.getBoundingClientRect().bottom, true);
  };
  check();
  equal([next.querySelectorAll('.band').length, next.querySelectorAll('.ink').length], [0, 1]);
  widths(page, 600, true);
  first.parentElement.focus();
  await press('+');
  await press('Home');
  check();
  page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'] });
  equal([first.querySelectorAll('.band').length, first.querySelectorAll('.ink').length], [0, 1]);
});

test('A range taller than the pane leaves its top shown', async () => {
  const page = await open();
  draw(page, part('First', 2000, paper('60 400')), part('Next', 2000));
  const room = page.document.querySelector('.pane .drawings');
  const say = () => page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'], band: { x: '0', y: '0', width: '60', height: '400' } });
  say();
  equal(drawings(page)[0].querySelector('.band').getBoundingClientRect().height > room.clientHeight, true);
  equal(room.scrollTop, 0);
  room.scrollTop = room.scrollHeight;
  say();
  equal(drawings(page)[0].querySelector('.band').getBoundingClientRect().bottom > room.getBoundingClientRect().top, true);
});

test('A range mostly in sight leaves the drawing still', async () => {
  const page = await open();
  draw(page, part('First', 2000, paper('60 400')));
  const room = page.document.querySelector('.pane .drawings');
  const top = room.getBoundingClientRect().top;
  const scale = drawings(page)[0].getBoundingClientRect().height / 400;
  const height = room.clientHeight / scale / 2;
  const say = share => {
    room.scrollTop = 0;
    const y = room.clientHeight / scale - height * share;
    page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'], band: { x: '0', y: String(y), width: '60', height: String(height) } });
    return room.scrollTop;
  };
  equal(say(0.8), 0);
  equal(say(0.2) > 0, true);
  const rect = drawings(page)[0].querySelector('.band').getBoundingClientRect();
  equal(rect.top >= top && rect.bottom <= room.getBoundingClientRect().bottom, true);
});

test('A new last label stands over the range', async () => {
  const page = await open();
  const at = words => paper().replace('<path', '<path fill-opacity="0.2" d="M0 0h60v40H0Z"/><path')
    .replace('</svg>', `<g data-anchor="30 20"><text x="30" y="20" font-size="3" textLength="4">${words}</text></g></svg>`);
  draw(page, part('One', 0, at('Old')));
  page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'], band: { x: '20', y: '10', width: '20', height: '20' } });
  const svg = drawings(page)[0];
  draw(page, part('One', 0, at('New')));
  equal(drawings(page)[0] === svg, true);
  const label = svg.querySelector('text');
  equal([label.textContent, svg.querySelectorAll('.band').length], ['New', 1]);
  equal(svg.lastElementChild === label.parentElement, true);
});

test('A blank press asks for a range with no shapes', async () => {
  const page = await open();
  draw(page, part('One'));
  page.say({ t: 'marked', v: 1, room: 'side', entities: [], band: { x: '25', y: '15', width: '10', height: '10' } });
  const { x, y } = new DOMPoint(5, 5).matrixTransform(drawings(page)[0].getScreenCTM());
  await drag([[x, y]]);
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.entity), ['']);
});

test('A highlighted stroke stays behind fixed labels', async () => {
  const page = await open();
  const label = '<g data-anchor="30 15"><text x="30" y="15" font-size="3" textLength="2">A</text></g>';
  draw(page, part('First', 300, paper().replace('</svg>', label + '</svg>')), part('Next', 240));
  for (const width of [332, 600, 780]) {
    widths(page, width, width !== 332);
    page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'] });
    const svg = drawings(page)[0];
    equal(svg.querySelector('.ink').compareDocumentPosition(svg.querySelector('text')) & Node.DOCUMENT_POSITION_FOLLOWING,
      Node.DOCUMENT_POSITION_FOLLOWING);
  }
});

test('A single expanded drawing keeps its own height', async () => {
  const page = await open();
  widths(page, 780, true);
  draw(page, part('Elevation', 480));
  equal(drawings(page)[0].clientHeight, 480);
  draw(page, part('Plan'));
  equal(drawings(page)[0].clientHeight, page.document.querySelector('.pane .drawings').clientHeight);
});

test('A cut and a bar pick in offscreen sections', async () => {
  const page = await open();
  widths(page, 780, true);
  const letter = '<text data-entity="type:P1" x="10" y="12" font-size="3">D</text>';
  const svg = paper().replace('</svg>', letter + '</svg>');
  draw(page, part('Elevation', 400, svg), part('A', 600), part('D', 240, svg));
  const [elevation, , last] = drawings(page);
  equal(last.getBoundingClientRect().top > page.innerHeight, true);
  const cut = elevation.querySelector('text').getBoundingClientRect();
  await drag([[cut.x + cut.width / 2, cut.y + cut.height / 2]]);
  equal(last.querySelectorAll('.ink text').length, 1);
  const { x, y } = new DOMPoint(30, 20).matrixTransform(elevation.getScreenCTM());
  await drag([[x, y]]);
  equal(last.querySelectorAll('.ink path').length, 1);
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.entity), ['type:P1', 'a:1']);
});

test('Scrolling alone makes Fit available', async () => {
  const page = await open();
  draw(page, part('First', 400), part('Next', 240));
  const room = page.document.querySelector('.pane .drawings');
  const fit = page.document.querySelector('.pane-tools > button');
  room.scrollTop = room.scrollHeight;
  await until(() => fit.ariaDisabled !== 'true');
  fit.click();
  equal(room.scrollTop, 0);
  await until(() => fit.ariaDisabled === 'true');
  room.scrollTop = 100;
  widths(page, 0);
  widths(page, 332);
  equal([room.scrollTop, fit.ariaDisabled !== 'true'], [100, true]);
});

test('Fit resets the stack and both expanded columns', async () => {
  const page = await open();
  draw(page, part('First', 900), part('Next', 450), part('Last', 450));
  const room = page.document.querySelector('.pane .drawings');
  const column = room.querySelector('.drawing-column');
  const fit = page.document.querySelector('.pane-tools > button');
  for (const width of [600, 780]) {
    widths(page, width, true);
    await drawn(page);
    const sections = width === 600 ? room : column;
    sections.scrollTop = 100;
    equal(sections.scrollTop, 100);
    await until(() => fit.ariaDisabled !== 'true');
    page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
    page.say(frame);
    widths(page, 0);
    widths(page, width, true);
    equal([sections.scrollTop, fit.ariaDisabled !== 'true'], [100, true]);
    widths(page, 332);
    equal(column.clientWidth, 0);
    widths(page, width, true);
    equal([sections.scrollTop, fit.ariaDisabled !== 'true'], [100, true]);
    fit.click();
    equal(sections.scrollTop, 0);
    await until(() => fit.ariaDisabled === 'true');
  }
  const left = drawings(page)[0].closest('.drawing-part').parentElement;
  const top = column.getBoundingClientRect().top;
  left.scrollTop = left.scrollHeight;
  equal(left.scrollTop > 0, true);
  equal(column.getBoundingClientRect().top, top);
  await until(() => fit.ariaDisabled !== 'true');
  column.scrollTop = 100;
  fit.click();
  equal([left.scrollTop, column.scrollTop], [0, 0]);
});

test('The section being read stays in either column', async () => {
  const page = await open();
  const show = (height, name = 'Elevation') => draw(page, part(name, height), ...['A', 'B', 'C', 'D'].map(caption => part(caption, 400)));
  show(400);
  let room = page.document.querySelector('.pane .drawings');
  const column = room.querySelector('.drawing-column');
  const fit = page.document.querySelector('.pane-tools > button');
  const to = async (width, expanded) => {
    widths(page, width, expanded);
    // In the window the browser says that the stack moved before it says the new size; in this one, after it.
    room.dispatchEvent(new page.Event('scroll'));
    await drawn(page);
    await drawn(page);
  };
  const top = at => Math.round(room.querySelectorAll('.drawing-part')[at].getBoundingClientRect().top - room.getBoundingClientRect().top);
  room.scrollTop = 1210; // Ten pixels into section C.
  await drawn(page);
  equal(top(3), -10);
  await to(780, true);
  equal([top(0), top(3)], [0, -10]);
  await to(332);
  equal(top(3), -10);
  // What the user scrolls to beside the elevation counts from then on, also while the pane is closed.
  await to(780, true);
  column.scrollTop = 405;
  await drawn(page);
  await to(0);
  await to(600, true);
  equal(top(2), -5);
  await to(780, true);
  column.scrollTop = 0;
  await drawn(page);
  await to(332);
  equal([top(0), fit.ariaDisabled], [0, 'true']);
  room.scrollTop = 100;
  await drawn(page);
  await to(780, true);
  equal([top(0), top(1), fit.ariaDisabled], [0, 0, 'true']);
  await to(332);
  equal([top(0), fit.ariaDisabled !== 'true'], [-100, true]);
  // The place counts from the sections, whatever height the elevation gets.
  room.scrollTop = 0;
  await drawn(page);
  show(600);
  await to(780, true);
  await to(332);
  equal(top(0), 0);
  room.scrollTop = 1010;
  await drawn(page);
  show(400);
  await drawn(page);
  const seen = top(2);
  await to(780, true);
  equal([seen, top(2)], [-10, -10]);
  // Another pile's drawings, and the same ones after words in their place, are other boxes.
  for (const next of [() => show(400, 'Other'), () => { page.say({ ...pane, none: 'Empty' }); page.say(pane); }]) {
    await to(332);
    next();
    room = page.document.querySelector('.pane .drawings');
    equal(room.scrollTop, 0);
    room.scrollTop = 1210;
    await drawn(page);
    await to(780, true);
    equal(top(3), -10);
  }
});

test('Another tab keeps the place in a stack', async () => {
  const page = await open();
  draw(page, part('First', 400), part('Next', 240));
  const room = page.document.querySelector('.pane .drawings');
  const fit = page.document.querySelector('.pane-tools > button');
  room.scrollTop = 100;
  page.say({ ...frame, open: { ...frame.open, tab: 'issues' } });
  page.say(frame);
  equal([room.scrollTop, fit.ariaDisabled !== 'true'], [100, true]);
});
