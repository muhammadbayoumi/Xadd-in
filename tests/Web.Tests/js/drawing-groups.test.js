import { equal, press, test, until } from './run.js';
import { openPage } from './page.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';

const names = ['Plan', 'Elevation', 'Sections', 'Head and toe'];
const parts = names.map((caption, i) => ({
  caption, groupId: String(i), groupTitle: caption, height: 600, hidden: '', secondColumn: i >= 2,
  svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 178 114">
    <path fill="none" stroke="currentColor" d="M20 20H158V94H20Z M30 30L148 ${40 + i * 15}"/>
    <text x="40" y="80" font-size="6">${caption}</text></svg>`,
}));
const words = { ...parts[0], groupId: '4', secondColumn: true, groupTitle: 'Other', words: 'No detail', height: 120, svg: '' };
const size = (page, width) => page.say({ t: 'widths', v: 1,
  sidebar: { width: 0, over: false, edge: null }, pane: { width, expanded: width >= 700, left: false, edge: null } });
const draw = (page, items) => page.say({ t: 'drawing', v: 1, room: 'side', parts: items });
const buttons = page => [...page.document.querySelectorAll('[aria-label="Go to"] [role=radio]')];
const chosen = page => buttons(page).find(b => b.ariaChecked === 'true')?.value;
const stack = page => page.document.querySelector('.drawings');
const frames = page => new Promise(done => page.requestAnimationFrame(() => page.requestAnimationFrame(done)));
const other = { ...frame, open: { ...frame.open, page: 'fittings' } };
const place = page => [stack(page).scrollTop, chosen(page)];
async function open(items = parts, firstGroup = '0') {
  const page = await openPage(1100, 640);
  size(page, 332);
  page.say(frame);
  page.say({ ...pane, views: [], firstGroup });
  draw(page, items);
  return page;
}

test('Five jumps including a short explanation', async () => {
  const page = await open([...parts, words], '1');
  size(page, 640);
  await until(() => !buttons(page)[0].parentElement.inert);
  equal(stack(page).scrollTop, 600);
  equal(buttons(page).length, 5);
  for (const [i, button] of buttons(page).entries()) {
    button.focus();
    button.click();
    equal(stack(page).scrollTop, i * 600);
    equal(chosen(page), String(i));
    equal(page.document.activeElement === button, true);
  }
  equal(stack(page).querySelector('.pane-none').offsetHeight, 120);
  stack(page).scrollTop = 640;
  await until(() => chosen(page) === '1');
  buttons(page)[1].click();
  equal(stack(page).scrollTop, 600);
});

test('Four buttons at 332 and a list at 280', async () => {
  const page = await open();
  equal(buttons(page).map(b => b.textContent), names);
  const list = page.document.querySelector('.dropdown[aria-label="Go to"]');
  equal(list.hidden, true);
  size(page, 280);
  await until(() => !list.hidden);
  const options = async () => {
    list.click();
    await until(() => page.document.querySelectorAll('.drawing-jumps [role=option]').length === 4);
    await frames(page);
    return [...page.document.querySelectorAll('.drawing-jumps [role=option]')];
  };
  const items = await options();
  equal(items.map(item => [item.textContent, page.getComputedStyle(item, '::before').content]), names.map(name => [name, 'none']));
  items[2].click();
  equal(stack(page).scrollTop, 1200);
  await until(() => chosen(page) === '2');
  // The one in sight goes to its top again.
  stack(page).scrollTop = 1240;
  await frames(page);
  (await options())[2].click();
  equal(stack(page).scrollTop, 1200);
});

test('Each page opens at its own first group', async () => {
  for (const next of [other, { ...frame, open: { ...frame.open, project: 'project-2' } }]) {
    const page = await open(parts, '1');
    equal(place(page), [600, '1']);
    page.say(next);
    page.say({ ...pane, views: [], firstGroup: '2' });
    draw(page, parts);
    equal(place(page), [1200, '2']);
  }
});

test('A page with fewer groups leaves the place', async () => {
  const page = await open();
  stack(page).scrollTop = 1270;
  await until(() => chosen(page) === '2');
  page.say(other);
  draw(page, parts.slice(0, 2));
  page.say(frame);
  draw(page, parts);
  equal(place(page), [1270, '2']);
});

test('A pick that opens a page stays in place', async () => {
  const picked = parts.map(p => ({ ...p, svg: p.svg.replace('<path', '<path data-entity="row:1"').replace('fill="none"', 'fill="currentColor"') }));
  const page = await open(picked);
  const visit = (next, items = picked) => {
    page.say(next);
    draw(page, items);
  };
  visit(other);
  stack(page).scrollTop = 1800;
  await until(() => chosen(page) === '3');
  visit(frame);
  equal(place(page), [0, '0']);
  stack(page).scrollTop = 40;
  await frames(page);
  const shape = stack(page).querySelector('path[data-entity]'), box = shape.getBoundingClientRect();
  const press = type => shape.dispatchEvent(new page.PointerEvent(type, { bubbles: true, button: 0, buttons: type === 'pointerdown' ? 1 : 0,
    pointerId: 1, isPrimary: true, clientX: box.left + box.width / 2, clientY: box.top + box.height / 2 }));
  press('pointerdown');
  press('pointerup');
  equal(page.sent.at(-1).t, 'picked');
  visit(other);
  equal(place(page), [40, '0']);
  // Another press, and the page keeps its own place again.
  jumpTo(page, 2);
  visit(frame);
  equal(place(page), [40, '0']);
  visit(other);
  equal(place(page), [1200, '2']);
});
const jumpTo = (page, i) => {
  const button = buttons(page)[i];
  button.dispatchEvent(new page.PointerEvent('pointerdown', { bubbles: true }));
  button.click();
};

test('Another tab and a closed pane keep the place', async () => {
  const page = await open();
  stack(page).scrollTop = 1270;
  await until(() => chosen(page) === '2');
  page.say({ ...frame, tab: 'issues' });
  await frames(page);
  page.say(frame);
  await until(() => stack(page).scrollTop === 1270);
  size(page, 0);
  await frames(page);
  size(page, 332);
  await until(() => stack(page).scrollTop === 1270);
  equal(chosen(page), '2');
});

test('A new width keeps the group where the paper grows', async () => {
  const page = await open(parts.map(p => ({ ...p, ratio: '178 / 114', height: 0 })));
  size(page, 320);
  await frames(page);
  buttons(page)[2].click();
  const before = stack(page).scrollTop;
  size(page, 640);
  const part = stack(page).querySelector('[data-group="2"]');
  await until(() => stack(page).scrollTop > before &&
    Math.abs(part.getBoundingClientRect().top - stack(page).getBoundingClientRect().top) < 1);
});

test('A refresh leaves both columns', async () => {
  const short = [parts[0], { ...parts[1], height: 200 }, parts[2], parts[3]];
  const page = await open(short);
  size(page, 900);
  const left = stack(page).querySelector('.drawing-left'), right = stack(page).querySelector('.drawing-column');
  await until(() => left.clientWidth > 0);
  buttons(page)[1].click();
  buttons(page)[2].click();
  equal([left.scrollTop, right.scrollTop], [600, 0]);
  draw(page, short.map(p => ({ ...p, svg: p.svg.replace('30L148', '31L148') })));
  equal([left.scrollTop, right.scrollTop], [600, 0]);
  // The user's own scroll of a column is followed.
  right.scrollTop = 600;
  await until(() => chosen(page) === '3');
  left.scrollTop = 20;
  await until(() => chosen(page) === '0');
  size(page, 332);
  await until(() => stack(page).scrollTop === 20);
});

test('Two drawings of one name stay two', async () => {
  const twin = { ...parts[2], svg: parts[2].svg.replace('>Sections<', '>Other<') };
  const page = await open([...parts, twin]);
  draw(page, [parts[0], ...parts.slice(1), { ...twin, svg: twin.svg.replace('>Other<', '>Changed<') }]);
  equal([...stack(page).querySelectorAll('svg text')].map(text => text.textContent), [...names, 'Changed']);
});

test('The last third and the end follow the scroll', async () => {
  const page = await open([...parts, words]);
  stack(page).scrollTop = 598 - Math.floor(stack(page).clientHeight / 3);
  await frames(page);
  equal(chosen(page), '0');
  stack(page).scrollTop = 601 - Math.floor(stack(page).clientHeight / 3);
  await until(() => chosen(page) === '1');
  stack(page).scrollTop = stack(page).scrollHeight;
  await until(() => chosen(page) === '4');
});

test('A page keeps its offset and falls back one group', async () => {
  const page = await open();
  stack(page).scrollTop = 1270;
  await until(() => chosen(page) === '2');
  page.say({ ...frame, open: { ...frame.open, page: 'fittings' } });
  draw(page, parts);
  equal(stack(page).scrollTop, 0);
  page.say(frame);
  draw(page, parts);
  equal(stack(page).scrollTop, 1270);
  draw(page, parts.filter(p => p.groupId !== '2'));
  equal(stack(page).scrollTop, 600);
});

test('Each column scrolls and the last jump survives', async () => {
  const page = await open(parts, '1');
  size(page, 900);
  const left = stack(page).querySelector('.drawing-left'), right = stack(page).querySelector('.drawing-column');
  await until(() => left.scrollTop === 600);
  buttons(page)[3].click();
  equal([left.scrollTop, right.scrollTop], [600, 600]);
  size(page, 332);
  await until(() => stack(page).scrollTop === 1800);
});

test('Choice keeps zoom and Fit keeps the place', async () => {
  const page = await open();
  const box = stack(page).querySelector('.drawing');
  const view = () => box.querySelector('svg').getAttribute('viewBox');
  const fit = view();
  box.dispatchEvent(new page.WheelEvent('wheel', { ctrlKey: true, deltaY: -100, wheelDeltaY: 120, cancelable: true }));
  const zoom = view();
  equal(zoom !== fit, true);
  stack(page).scrollTop = 670;
  await until(() => chosen(page) === '1');
  page.say({ ...pane, views: [], choice: { label: 'Row', items: [{ text: 'B' }], chosen: 'B', line: [] } });
  draw(page, [parts[0], { ...parts[1], caption: 'Changed' }, ...parts.slice(2)]);
  equal([box.isConnected, view(), stack(page).scrollTop], [true, zoom, 670]);
  page.document.querySelector('.pane-tools > button').click();
  equal([view(), stack(page).scrollTop], [fit, 670]);
});

test('Paper grows at its own aspect ratio', async () => {
  const page = await open([{ ...parts[0], ratio: '178 / 114', height: 0 }, parts[1]]);
  const box = stack(page).querySelector('.drawing-part');
  for (const width of [320, 640]) {
    size(page, width);
    // Its name stands under the paper, and the focus shows.
    equal(Math.abs(box.clientHeight - 16 - box.clientWidth * 114 / 178) < 1, true);
    const name = box.querySelector('.drawing-name'), svg = box.querySelector('svg').getBoundingClientRect();
    equal(name.getBoundingClientRect().top >= svg.top + box.clientWidth * 114 / 178 - 1, true);
  }
});

test('Paper and type scale together across the pane', async () => {
  const svg = parts[0].svg.replace('<text', '<g data-anchor="40 80"><text').replace('</text>', '</text></g>');
  const page = await open([{ ...parts[0], svg, ratio: '178 / 114', height: 0 }, parts[1]]);
  const box = stack(page).querySelector('.drawing-part');
  for (const width of [320, 640]) {
    size(page, width);
    await frames(page);
    for (const node of box.querySelectorAll('path, text')) {
      equal(Math.abs(node.getScreenCTM().a * 178 - box.clientWidth) < 2, true);
    }
  }
});

test('Two parts share one keyboard stop and tip', async () => {
  const name = 'A very long name for one group of drawings';
  const page = await open([{ ...parts[0], groupTitle: name }, { ...parts[0], caption: 'Another', groupTitle: name }, parts[1]]);
  const [one, two] = buttons(page);
  // tip.js shows the whole of a button's words that are cut.
  equal([buttons(page).length, one.textContent, one.scrollWidth > one.clientWidth], [2, name, true]);
  one.focus();
  await press('ArrowRight');
  equal([stack(page).scrollTop, page.document.activeElement === two], [1200, true]);
  stack(page).scrollTop = 1240;
  await press('Enter');
  equal(stack(page).scrollTop, 1200);
});
