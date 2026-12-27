import { equal, test, until } from './run.js';
import { openPage } from './page.js';
import { drag, near, wheel } from './drawing.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';

const paper = (size = '60 40', most = 20000, at = '0 -40') =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${size}" data-most="${most}" data-at="${at}">
    <path d="M25 15h10v10H25Z" data-entity="a:1"/></svg>`;
const part = (caption, height = 0, svg = paper()) => ({ caption, height, svg, hidden: '' });
const draw = (page, ...parts) => page.say({ t: 'drawing', v: 1, parts });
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
  equal(page.sent.filter(m => m.t === 'picked').map(m => m.entity), ['a:1']);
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
