import { expectFailures } from './page.js';
import { box, drag, near, say, shown, wheel } from './drawing.js';
import { equal, press, test } from './run.js';

// 2 px a millimetre: the millimetre (x, y) is at the pixel (2x + 16, 2y + 116).
const at = (x, y) => [2 * x + 16, 2 * y + 116];
const line = (entity, d, more = '') => `<path data-entity="${entity}" stroke="var(--drawing-a)" stroke-width="0.5" d="${d}" ${more}/>`;
const PARTS = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 200" fill="none">'
  + '<clipPath id="c1"><path d="M0 0H400V150H0Z"/></clipPath><g clip-path="url(#c1)">'
  + '<path data-entity="a:wash" fill="var(--drawing-a)" fill-opacity="0.35" d="M20 20H120V120H20Z"/>'
  + line('a:1', 'M50 30V110') + line('a:2', 'M56 30V110') + '</g>'
  + line('a:1', 'M200 30H300')
  + line('a:dash', 'M200 60H300', 'stroke-dasharray="10 10" stroke-linecap="butt"')
  + '<path data-entity="a:cover" fill="var(--drawing-a)" fill-opacity="0.35" d="M190 50H310V70H190Z"/>'
  + '<path stroke="var(--drawing-a)" stroke-width="0.5" d="M200 90H300"/>'
  + line('a:thick', 'M200 180H280').replace('0.5', '8')
  + line('a:slant', 'M20 150L120 190')
  + line('a:under', 'M200 105H300') + line('a:over', 'M200 105H300')
  + '<path data-entity="a:dot" fill="var(--drawing-a)" d="M350 30H360V40H350Z"/>'
  + '<path data-entity="a:&quot;text&quot;" fill="var(--drawing-paper)" d="M199 119H241V131H199Z"/>'
  + '<text data-entity="a:&quot;text&quot;" fill="var(--drawing-a)" x="200" y="130" font-size="10" textLength="40">Name</text>'
  + '<text data-entity="a:turned" fill="var(--drawing-a)" x="300" y="180" font-size="10" textLength="40" transform="rotate(-90 300 180)">Name</text></svg>';

const INK = 'rgb(7, 8, 9)', PAPER = 'rgb(1, 2, 3)';
const picks = page => page.sent.filter(message => message.t === 'picked').map(message => message.entity);
const click = (x, y) => drag([at(x, y)]);
const marks = (page, kind) => [...box(page).querySelectorAll(`.mark.${kind} :is(path, text)`)];

// The colours come from the window: a shape whose variable is not set has no fill and no stroke.
async function parts() {
  const page = await shown(PARTS);
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: { '--drawing-a': 'rgb(4, 5, 6)', '--drawing-paper': PAPER, '--drawing-selection': INK } });
  return page;
}

async function clicked(...places) {
  const page = await parts();
  for (const [x, y] of places) await click(x, y);
  return picks(page);
}

test('A click picks the shape under it', async () => equal(await clicked([250, 30], [355, 35]), ['a:1', 'a:dot']));

test('A click 4 px from a line picks it, 5 px does not', async () => {
  equal(await clicked([250, 32], [250, 32.5]), ['a:1', '']);    // and its mark is no wider to pick. The line's own half width is half a pixel
});

test('A thick line is picked across its width', async () => {
  equal(await clicked([240, 175], [240, 173]), ['a:thick', '']);    // 8 mm: its ink ends 8 px off its middle, and these are 10 and 14
});

test('Of two lines near a click, the nearer is picked', async () => {
  equal(await clicked([52, 60], [54.5, 60], [250, 105]), ['a:1', 'a:2', 'a:over']);    // the last two are as near: the one drawn last
});

test('A wash is picked only away from its lines', async () => {
  equal(await clicked([48.5, 60], [30, 60], [250, 60], [250, 67]), ['a:1', 'a:wash', 'a:dash', 'a:cover']);    // also when it is drawn over the line
});

test('A slanted line is picked at its ink, not its box', async () => {
  equal(await clicked([70, 170], [40, 185]), ['a:slant', '']);
});

test('A dashed line is picked in its gaps', async () => {
  const page = await parts();
  await click(215, 60);
  equal([picks(page), page.getComputedStyle(box(page).querySelector('[data-entity="a:dash"]')).strokeDasharray], [['a:dash'], '10px, 10px']);
});

test('Text is picked by its box, turned text too', async () => {
  equal(await clicked([220, 126], [320, 178], [296, 138], [296, 137.5]), ['a:"text"', '', 'a:turned', '']);    // its box ends at 140: 4 px, and 5
});

test('A click on nothing clears, and says so once', async () => {
  equal(await clicked([250, 90], [250, 30], [250, 30], [250, 90], [390, 190]), ['a:1', '']);    // a line of no entity is nothing
});

test('Escape clears', async () => {
  const page = await parts(), kept = [];
  page.addEventListener('keydown', e => kept.push(e.defaultPrevented));
  await click(250, 30);
  await press('Escape');
  await press('Escape');
  equal([picks(page), marks(page, 'ink').length, kept], [['a:1', ''], 0, [true, true]]);
});

test('A drag and the right button pick nothing', async () => {
  const page = await parts();
  await drag([at(250, 30), at(260, 30), at(250, 30)]);
  await drag([at(250, 30)], 'right');
  equal(picks(page), []);
});

test('Every shape of what is picked is marked', async () => {
  const page = await parts(), css = mark => page.getComputedStyle(mark);
  await click(250, 30);
  equal(marks(page, 'ink').map(mark => [mark.getAttribute('d'), css(mark).stroke, css(mark).fill]), [['M50 30V110', INK, 'none'], ['M200 30H300', INK, 'none']]);
  equal(marks(page, 'halo').map(mark => css(mark).stroke), [PAPER, PAPER]);
  for (const mark of marks(page, 'ink')) near(parseFloat(css(mark).strokeWidth), 0.5 + 2 / 2);
  for (const mark of marks(page, 'halo')) near(parseFloat(css(mark).strokeWidth), 0.5 + 6 / 2);
  equal(marks(page, 'ink')[0].parentNode.getAttribute('clip-path'), 'url(#c1)');
  equal([...box(page).firstElementChild.children].slice(-2).map(layer => layer.getAttribute('class')), ['mark halo', 'mark ink']);
  await wheel(page, 1, 416, 316);     // 2.4 px a millimetre: a mark keeps its width in pixels
  near(parseFloat(css(marks(page, 'ink')[0]).strokeWidth), 0.5 + 2 / 2.4);
  await click(390, 190);
  equal(marks(page, 'ink').length + marks(page, 'halo').length, 0);
});

test('A picked fill and a picked text take the colour', async () => {
  const page = await parts(), fills = kind => marks(page, kind).map(mark => [mark.localName, page.getComputedStyle(mark).fill]);
  await click(355, 35);
  equal([fills('ink'), fills('halo')], [[['path', INK]], [['path', 'none']]]);
  near(parseFloat(page.getComputedStyle(marks(page, 'ink')[0]).strokeWidth), 2 / 2);     // it has no stroke of its own
  near(parseFloat(page.getComputedStyle(marks(page, 'halo')[0]).strokeWidth), 6 / 2);
  await click(30, 60);
  equal(fills('ink'), [['path', 'none']]);    // a wash gets its edge only
  await click(220, 126);
  equal([fills('ink'), fills('halo')], [[['text', INK]], []]);
});

test('An edited drawing keeps its pick while it holds it', async () => {
  const page = await parts(), other = PARTS.replaceAll('a:1', 'a:9'), now = () => [picks(page), marks(page, 'ink').length];
  expectFailures(page);
  await click(250, 30);
  say(page, 'P1', PARTS + ' ');
  equal(now(), [['a:1'], 2]);
  say(page, 'P1', other);
  equal(now(), [['a:1', ''], 0]);
  await click(250, 30);
  say(page, 'P2', other);     // another drawing, though it holds the entity too
  equal(now(), [['a:1', '', 'a:9', ''], 0]);
  await click(250, 30);
  say(page, 'P2', 'No drawing');
  equal(now(), [['a:1', '', 'a:9', '', 'a:9', ''], 0]);
});
