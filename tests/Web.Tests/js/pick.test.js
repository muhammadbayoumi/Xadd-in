import { equal, press, test } from './run.js';
import { expectFailures } from './page.js';
import { box, drag, near, say, shown, wheel } from './drawing.js';

const sheet = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 200" fill="none">
  <clipPath id="c1"><path d="M0 0H400V150H0Z"/></clipPath>
  <g clip-path="url(#c1)">
    <path data-entity="a:wash" fill="var(--drawing-a)" fill-opacity="0.35" d="M20 20H120V120H20Z"/>
    <path data-entity="a:1" stroke="var(--drawing-a)" stroke-width="0.5" d="M50 30V110"/>
    <path data-entity="a:2" stroke="var(--drawing-a)" stroke-width="0.5" d="M56 30V110"/>
  </g>
  <path data-entity="a:1" stroke="var(--drawing-a)" stroke-width="0.5" d="M200 30H300"/>
  <path data-entity="a:dash" stroke="var(--drawing-a)" stroke-width="0.5" stroke-dasharray="10 10" stroke-linecap="butt" d="M200 60H300"/>
  <path data-entity="a:cover" fill="var(--drawing-a)" fill-opacity="0.35" d="M190 50H310V70H190Z"/>
  <path stroke="var(--drawing-a)" stroke-width="0.5" d="M200 90H300"/>
  <path data-entity="a:thick" stroke="var(--drawing-a)" stroke-width="8" d="M200 180H280"/>
  <path data-entity="a:slant" stroke="var(--drawing-a)" stroke-width="0.5" d="M20 150L120 190"/>
  <path data-entity="a:under" stroke="var(--drawing-a)" stroke-width="0.5" d="M200 105H300"/>
  <path data-entity="a:over" stroke="var(--drawing-a)" stroke-width="0.5" d="M200 105H300"/>
  <path data-entity="a:dot" fill="var(--drawing-a)" d="M350 30H360V40H350Z"/>
  <path data-entity="a:&quot;text&quot;" fill="var(--drawing-paper)" d="M199 119H241V131H199Z"/>
  <text data-entity="a:&quot;text&quot;" fill="var(--drawing-a)" x="200" y="130" font-size="10" textLength="40">Name</text>
  <text data-entity="a:turned" fill="var(--drawing-a)" x="300" y="180" font-size="10" textLength="40" transform="rotate(-90 300 180)">Name</text>
</svg>`;

const paper = 'rgb(1, 2, 3)', selection = 'rgb(7, 8, 9)';
const point = (x, y) => [2 * x + 16, 2 * y + 116];
const posts = (page) => page.sent.filter(m => m.t === 'picked').map(m => m.entity);
const all = (page, selector) => [...box(page).querySelectorAll(selector)];

async function clicks(...places) {
  const page = await shown(sheet);
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: {
    '--drawing-a': 'rgb(4, 5, 6)', '--drawing-paper': paper, '--drawing-selection': selection,
  } });
  for (const place of places) await drag([point(...place)]);
  return page;
}

test('A range leaves its line visible and pressable', async () => {
  const page = await clicks();
  page.say({ t: 'marked', v: 1, room: 'side', entities: ['a:1'], band: { x: '200', y: '20', width: '100', height: '20' } });
  const band = all(page, '.band');
  equal([band.length, all(page, '.mark').length], [1, 0]);
  equal(page.getComputedStyle(band[0]).pointerEvents, 'none');
  await wheel(page, 1, ...point(250, 30));
  const line = all(page, 'path[data-entity="a:1"]')[1].getBoundingClientRect();
  const rect = all(page, '.band')[0].getBoundingClientRect();
  near(rect.left, line.left);
  near(rect.right, line.right);
  near(rect.top + rect.height / 2, line.top);
  await drag([point(250, 30)]);
  equal(posts(page), ['a:1']);
  equal(all(page, '.band').length, 0);
});

test('A click picks the shape under it', async () => {
  equal(posts(await clicks([250, 30], [355, 35])), ['a:1', 'a:dot']);
});

test('A dot is picked 4 px from its edge too', async () => {
  equal(posts(await clicks([362.5, 35], [362, 35])), ['a:dot']);
});

test('A click 4 px from a line picks it, 5 px does not', async () => {
  equal(posts(await clicks([250, 32], [250, 32.5])), ['a:1', '']);
});

test('A thick line is picked across its width', async () => {
  equal(posts(await clicks([240, 175], [240, 173])), ['a:thick', '']);
});

test('Of two lines near a click, the nearer is picked', async () => {
  equal(posts(await clicks([52, 60], [54.5, 60], [250, 105])), ['a:1', 'a:2', 'a:over']);
});

test('A wash is picked only away from its lines', async () => {
  equal(posts(await clicks([48.5, 60], [30, 60], [250, 60], [250, 67])), ['a:1', 'a:wash', 'a:dash', 'a:cover']);
});

test('A slanted line is picked at its ink, not its box', async () => {
  equal(posts(await clicks([70, 170], [40, 185])), ['a:slant', '']);
});

test('A dashed line is picked in its gaps', async () => {
  const page = await clicks([215, 60]);
  equal(posts(page), ['a:dash']);
  equal(page.getComputedStyle(box(page).querySelector('[data-entity="a:dash"]')).strokeDasharray, '10px, 10px');
});

test('Text is picked by its box, turned text too', async () => {
  equal(posts(await clicks([220, 126], [320, 178], [296, 138], [296, 137.5])), ['a:"text"', '', 'a:turned', '']);
});

test('A click on nothing clears, and says so once', async () => {
  equal(posts(await clicks([250, 90], [250, 30], [250, 30], [250, 90], [390, 190])), ['a:1', '']);
});

test('Escape clears', async () => {
  const page = await clicks([250, 30]);
  const stopped = [];
  page.addEventListener('keydown', event => stopped.push(event.defaultPrevented));
  await press('Escape');
  await press('Escape');
  equal(posts(page), ['a:1', '']);
  equal(stopped, [true, true]);
  equal(all(page, '.mark').length, 0);
});

test('A drag and the right button pick nothing', async () => {
  const page = await clicks();
  await drag([point(250, 30), point(260, 30), point(250, 30)]);
  await drag([point(250, 30)], 'right');
  equal(posts(page), []);
});

function paths(page, group, stroke, width, fill = 'none') {
  const shapes = all(page, '.mark.' + group + ' path');
  for (const shape of shapes) {
    const style = page.getComputedStyle(shape);
    equal([style.stroke, style.fill, shape.hasAttribute('data-entity')], [stroke, fill, false]);
    near(parseFloat(style.strokeWidth), width);
  }
  return shapes.map(shape => shape.getAttribute('d'));
}

test('Every shape of what is picked is marked', async () => {
  const page = await clicks([250, 30]);
  const lines = ['M50 30V110', 'M200 30H300'];
  equal(paths(page, 'ink', selection, 0.5 + 2 / 2), lines);
  equal(paths(page, 'halo', paper, 0.5 + 6 / 2), lines);
  equal(all(page, '.ink path')[0].parentNode.getAttribute('clip-path'), 'url(#c1)');
  const svg = box(page).querySelector('svg');
  equal([...svg.children].slice(-2).map(g => g.getAttribute('class')), ['mark halo', 'mark ink']);
  await wheel(page, 1, 416, 316);
  near(svg.getScreenCTM().a, 2.4);
  equal(paths(page, 'ink', selection, 0.5 + 2 / 2.4), lines);
  await drag([point(390, 190)]);
  equal(all(page, '.mark').length, 0);
  // Zoomed, 4 px are fewer millimetres: 5 px from the first line's ink is not on it.
  await drag([[102, 488.5]]);
  equal(posts(page), ['a:1', '']);
});

test('A single ring keeps its full mark', async () => {
  const page = await shown(sheet.replace('</svg>', `
    <path data-entity="ring" stroke="currentColor" stroke-width="0.5" d="M240 50a10 10 0 1 0 20 0a10 10 0 1 0 -20 0"/>
  </svg>`));
  await drag([point(240, 50)]);
  for (const scale of [2, 2.4]) {
    if (scale > 2) await wheel(page, 1, 416, 316);
    for (const [layer, extra] of [['ink', 2], ['halo', 6]]) {
      const path = box(page).querySelector('.mark.' + layer + ' path');
      near(parseFloat(page.getComputedStyle(path).strokeWidth) * scale, 0.5 * scale + extra);
    }
  }
});

test('Close strokes share room as the view zooms', async () => {
  const page = await shown(sheet.replace('</svg>', `
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M20 50L100 51"/>
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M100 51L20 52"/>
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M20 52L100 53"/>
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M20 90H100"/>
  </svg>`));
  await drag([point(60, 50.5)]);
  function widths(ink, halo) {
    for (const [layer, width, full] of [['ink', ink, 2], ['halo', halo, 6]]) {
      const paths = all(page, '.mark.' + layer + ' path');
      equal(paths.length, 4);
      const scale = paths[0].getScreenCTM().a;
      paths.forEach((path, i) => near(parseFloat(page.getComputedStyle(path).strokeWidth) * scale,
        i === 3 ? 0.5 * scale + full : width));
    }
  }
  widths(1, 0);
  await wheel(page, 1, 416, 316);
  widths(1.2 + 0.2 / 3, 1.4);
  await wheel(page, 11, 416, 316);
  const scale = box(page).querySelector('svg').getScreenCTM().a;
  widths(0.5 * scale + 2, 0.5 * scale + 6);
});

test('A short last turn gives way to the turn over it', async () => {
  const page = await shown(sheet.replace('</svg>', `
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M20 50L100 51"/>
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M20 51.2L60 51.8"/>
    <path data-entity="repeat" stroke="currentColor" stroke-width="0.5" d="M120 51.5L160 52"/>
  </svg>`));
  await drag([point(30, 50.1)]);
  const widths = all(page, '.mark.halo path').map(path => parseFloat(page.getComputedStyle(path).strokeWidth) * 2);
  // The third stands beside the two, and not under them.
  [0, 0, 7].forEach((width, i) => near(widths[i], width));
});

test('A picked fill and a picked text take the colour', async () => {
  const page = await clicks([355, 35]);
  equal(paths(page, 'ink', selection, 2 / 2, selection), ['M350 30H360V40H350Z']);
  equal(paths(page, 'halo', paper, 6 / 2), ['M350 30H360V40H350Z']);
  await drag([point(30, 60)]);
  equal(paths(page, 'ink', selection, 2 / 2), ['M20 20H120V120H20Z']);
  await drag([point(220, 126)]);
  equal(all(page, '.ink *').map(node => node.localName), ['text']);
  equal(page.getComputedStyle(all(page, '.ink text')[0]).fill, selection);
  equal(all(page, '.halo *').length, 0);
});

test('An edited drawing keeps its pick while it holds it', async () => {
  const page = await clicks([250, 30]);
  expectFailures(page);
  const check = (count, expected) => {
    equal(all(page, '.ink path').length, count);
    equal(posts(page), expected);
  };
  say(page, 'P1', sheet + ' ');
  check(2, ['a:1']);
  const next = sheet.replaceAll('a:1', 'a:9');
  say(page, 'P1', next);
  check(0, ['a:1', '']);
  await drag([point(250, 30)]);
  check(2, ['a:1', '', 'a:9']);
  say(page, 'P2', next);
  check(0, ['a:1', '', 'a:9', '']);
  await drag([point(250, 30)]);
  check(2, ['a:1', '', 'a:9', '', 'a:9']);
  say(page, 'P2', 'No drawing');
  check(0, ['a:1', '', 'a:9', '', 'a:9', '']);
});
