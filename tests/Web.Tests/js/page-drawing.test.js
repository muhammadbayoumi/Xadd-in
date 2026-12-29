import { equal, press, test, until } from './run.js';
import { openPage } from './page.js';
import { drag, near } from './drawing.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';
import { tableOf } from './tables.js';

const choice = { label: 'Type', chosen: 'P1', items: ['P1', 'P2'].map(text => ({ text, error: null })), line: [] };
const body = { ...pane, room: 'page', tab: '', choice, view: 'sheet' };
const sheet = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 841 594"><path data-entity="A" d="M400 280h41v34h-41Z"/></svg>';
const draw = (page, room = 'page', svg = sheet, caption = 'A1') =>
  page.say({ t: 'drawing', v: 1, room, parts: [{ svg, caption, hidden: '', height: 0 }] });

async function open(width = 1100, height = 640, side = 0) {
  const page = await openPage(width, height);
  page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width: side, expanded: false, left: false, edge: null } });
  page.say(frame);
  if (side) { page.say(pane); draw(page, 'side'); }
  return { page, get: selector => page.document.querySelector(selector) };
}

test('Only the sheet keeps light colours in a dark look', async () => {
  const { page, get } = await open(1100, 640, 332);
  page.say(body);
  draw(page);
  const values = {};
  const roles = ['bar', 'bar-1', 'bar-2', 'bar-3', 'bar-4', 'ring', 'spiral', 'concrete', 'concrete-area', 'lap', 'alignment'];
  for (const role of roles) {
    values['--drawing-' + role] = 'dark';
    values['--sheet-' + role] = 'light';
  }
  page.say({ t: 'theme', v: 1, id: 'clay.dark', dark: true, contrast: false, values });
  const value = (room, role) => page.getComputedStyle(get(room + ' .drawing svg')).getPropertyValue('--drawing-' + role).trim();
  for (const role of roles) equal([value('main', role), value('.pane', role)], ['light', 'dark']);
  page.say({ t: 'theme', v: 1, id: 'contrast', dark: false, contrast: true, values: { '--drawing-ring': 'CanvasText' } });
  equal(value('main', 'ring'), 'CanvasText');
});

test('A1 fits whole and centred without scrolling', async () => {
  const { page, get } = await open();
  page.say(body);
  draw(page);
  const room = get('main .drawings'), box = room.getBoundingClientRect();
  const paper = room.querySelector('svg > path:first-child').getBoundingClientRect();
  near(paper.width / paper.height, 841 / 594);
  near(paper.left + paper.right, box.left + box.right);
  near(paper.top + paper.bottom, box.top + box.bottom);
  equal([paper.height > 400, paper.height <= box.height, room.scrollHeight, room.scrollWidth],
    [true, true, room.clientHeight, room.clientWidth]);
});

test('Keys and redraw keep the place until type changes', async () => {
  const { page, get } = await open();
  page.say(body);
  draw(page);
  const view = () => get('main .drawing svg').getAttribute('viewBox'), fit = view();
  get('.top button[aria-label="Side pane"]').focus();
  await press('F6');
  equal(page.document.activeElement === get('main .drawing'), true);
  await press('+');
  const zoom = view();
  await press('Ctrl+ArrowRight');
  const moved = view();
  equal([zoom !== fit, moved !== zoom], [true, true]);
  draw(page, 'page', sheet.replace('400', '410'));
  equal(view(), moved);
  await press('Home');
  equal(view(), fit);
  await press('+');
  page.say({ ...body, choice: { ...choice, chosen: 'P2' } });
  equal(view(), fit);
  get('main .drawing').focus();
  await press('+');
  page.say({ ...body, choice: { ...choice, chosen: 'P2' }, view: 'plan' });
  equal(view(), fit);
});

test('The two Fits and marks are independent', async () => {
  const { page, get } = await open(1100, 640, 332);
  page.say(body);
  draw(page);
  const view = room => get(room + ' .drawing svg').getAttribute('viewBox');
  const before = view('main'), side = view('.pane');
  for (const room of ['main', '.pane']) {
    get(room + ' .drawing').focus();
    await press('+');
  }
  const zoom = view('.pane');
  equal([view('main') !== before, side !== zoom], [true, true]);
  get('main .pane-tools > button').click();
  equal([view('main'), view('.pane')], [before, zoom]);
  page.say({ t: 'marked', v: 1, room: 'page', entities: ['A'] });
  equal([!!get('main .ink'), !!get('.pane .ink')], [true, false]);
});

test('A pick on the page names its project and page', async () => {
  const { page, get } = await open();
  page.say(body);
  draw(page);
  const { x, y } = new DOMPoint(420, 297).matrixTransform(get('main .drawing svg').getScreenCTM());
  await drag([[x, y]]);
  const { project, page: at } = frame.open;
  equal(page.sent.at(-1), { t: 'picked', v: 1, room: 'page', project, page: at, tab: '', entity: 'A' });
});

test('Leaving a sheet keeps the plan linked to cells', async () => {
  const { page, get } = await open(1100, 640, 332);
  page.say(tableOf(3));
  get('.table-grid').focus();
  page.say(body);
  draw(page);
  await until(() => page.document.activeElement === get('main .drawing'));
  page.say({ ...body, choice: null, views: [], view: '' });
  equal(get('main .drawing'), null);
  page.say(tableOf(3));
  await until(() => page.document.activeElement === get('.table-grid'));
  page.say({ t: 'marked', v: 1, room: 'side', entities: ['A'] });
  equal(!!get('.pane .ink'), true);
  get('.pane .drawing').focus();
  page.say({ t: 'go', v: 1, page: 'made', table: 'made', row: 2, column: 'C2', stay: true });
  get('.pane .drawing').dispatchEvent(new page.MouseEvent('dblclick', { bubbles: true }));
  equal(page.document.activeElement === get('.table-grid'), true);
});

test('Twenty types fold and notes scroll after two', async () => {
  const { page, get } = await open(600, 400);
  const items = Array.from({ length: 20 }, (_, i) => ({ text: 'P' + (i + 1), error: null }));
  page.say({ ...body, choice: { ...choice, items }, notes: items.map(({ text }) => ({ text, go: true })) });
  draw(page);
  const list = get('main .pane-notes');
  await until(() => get('main .choice-row .dropdown').checkVisibility());
  equal(list.clientHeight, 2 * list.firstChild.offsetHeight);
  equal([list.scrollHeight > list.clientHeight, get('main .drawing').clientHeight >= 200], [true, true]);
});

test('The reason in the middle takes click and keys', async () => {
  const { page, get } = await open(1100, 640, 300);
  const text = 'A reason', notes = [{ text, go: true }, { text: 'Count', go: true }];
  page.say({ ...body, none: text, notes });
  page.say({ ...pane, none: text, notes });
  equal(get('main .pane-notes').innerText, 'Count');
  equal(get('.pane .pane-notes button').textContent, text);
  const link = get('main .pane-none button');
  equal([link.textContent, link.tabIndex], [text, 0]);
  const box = link.getBoundingClientRect(), area = get('main .drawing-body').getBoundingClientRect();
  near(box.left + box.right, area.left + area.right);
  equal(box.top > area.top + area.height / 3 && box.bottom < area.bottom - area.height / 3, true);
  link.focus();
  for (const key of [null, 'Enter', ' ']) {
    const count = page.sent.length;
    if (key) await press(key);
    else link.click();
    equal(page.sent.slice(count), [{ t: 'choose', v: 1, project: frame.open.project, page: frame.open.page, tab: '', what: 'note', value: text }]);
  }
});

test('No sheet keeps the labelled choices and waits', async () => {
  const { page, get } = await open();
  page.say({ ...body, none: 'No sheet available' });
  equal(get('main .pane-none').textContent, 'No sheet available');
  equal(get('main .choice-label').textContent, 'Type');
  const next = get('main [value=P2]');
  next.click();
  equal(next.ariaChecked, 'false');
  equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, page: frame.open.page, tab: '', what: 'choice', value: 'P2' });
});

test('Sheet captions choices and links are text', async () => {
  const { page, get } = await open();
  const text = '<img src=x onerror=alert(1)>';
  page.say({ ...body, choice: { ...choice, chosen: text, items: [{ text, error: null }] }, notes: [{ text, go: true }] });
  draw(page, 'page', sheet, text);
  const link = get('main .pane-notes button');
  equal([get('main .drawing').ariaLabel, get('main [role=radio]').textContent, link.textContent, get('main img')], [text, text, text, null]);
  link.click();
  equal(page.sent.at(-1), { t: 'choose', v: 1, project: frame.open.project, page: frame.open.page, tab: '', what: 'note', value: text });
});

test('Notes and links wrap and scroll by key', async () => {
  const { page, get } = await open(600, 400, 300);
  const notes = [false, true, false].map(go => ({ text: 'A long explanation ' + 'W'.repeat(70), go }));
  page.say({ ...body, notes });
  page.say({ ...pane, notes });
  draw(page);
  for (const room of ['main', '.pane']) {
    const list = get(room + ' .pane-notes');
    for (const line of list.children) {
      equal(line.scrollWidth <= line.clientWidth && line.clientHeight >= line.scrollHeight, true);
    }
    list.focus();
    equal(page.document.activeElement === list, true);
    await press('End');
    await until(() => list.scrollTop + list.clientHeight >= list.scrollHeight - 1);
    list.querySelector('button').focus();
    await press('Enter');
    equal(page.sent.at(-1).what, 'note');
  }
  equal(get('main .drawing').clientHeight >= 200, true);
});
