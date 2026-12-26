import { equal, test } from './run.js';
import { box, drag, resize, say, shown, wheel } from './drawing.js';

// What keeps its size while a drawing is zoomed (#2143). A CSS px is 25.4 / 96 mm, and the drawings are in millimetres.
const px = 25.4 / 96;
const open = (attributes, inside) => `<svg xmlns="http://www.w3.org/2000/svg" ${attributes} fill="none" stroke-linecap="round" stroke-linejoin="round" font-family="Segoe UI">${inside}</svg>`;

// The drawing K of the issue: a box of 60 x 40, A beside its lower right corner and N beside its upper left one.
const inside = '<path data-entity="k:box" stroke="var(--drawing-a)" stroke-width="0.5" d="M0 40H60V0H0Z"/>' +
  '<g data-anchor="60 40"><text data-entity="k:a" fill="var(--drawing-a)" x="63.175" y="38.942" font-size="2.778" textLength="10.583">A</text></g>' +
  '<g data-anchor="0 0"><text fill="var(--drawing-a)" x="-2.646" y="2.998" font-size="2.778" textLength="1.588">N</text></g>';
const K = open('viewBox="0 0 60 40"', inside);

const about = (actual, expected, within, what) => {
  if (!(Math.abs(actual - expected) <= within)) throw new Error(`${what}: got ${actual}, expected ${expected}`);
};

// Pixels per millimetre, and the millimetres in the middle of the page.
function view(page) {
  const svg = box(page).querySelector('svg'), { a, e, f } = svg.getScreenCTM();
  return { scale: a, x: (page.innerWidth / 2 - e) / a, y: (page.innerHeight / 2 - f) / a };
}

function sees(page, scale, x, y, what) {
  const now = view(page);
  about(now.scale, scale, 0.001, `${what} scale`);
  about(now.x, x, 0.01, `${what} x`);
  about(now.y, y, 0.01, `${what} y`);
}

// Where a point in millimetres of a shape's own coordinates is on the screen.
function at(shape, x, y) {
  const { a, b, c, d, e, f } = shape.getScreenCTM();
  return [a * x + c * y + e, b * x + d * y + f];
}

// A text's own size and the length it is laid out to, as they are on the screen now.
function letters(text, when) {
  const { a, b } = text.getScreenCTM(), scale = Math.hypot(a, b);
  about(text.getComputedTextLength() * scale, 6.78, 0.02, `${when}: the letter A at 10.5 px`);
  about(text.textLength.baseVal.value * scale, 40, 0.1, `${when}: the words' length`);
}

const find = (page, selector) => box(page).querySelector(selector);
const picked = (page) => page.sent.filter(m => m.t === 'picked').map(m => m.entity);
const middle = (page) => [page.innerWidth / 2, page.innerHeight / 2];

// LabelledFitTests.The_page_finds_the_same_view holds C# to the same numbers. Change both, or neither.
test('The fit leaves room for the words, as in C#', async () => {
  const page = await shown(K, 332, 300);
  for (const [width, height, scale, x] of [[332, 300, 3.9667, 35.294], [380, 260, 4.7667, 34.406], [700, 500, 10.1, 32.079],
    [332, 120, 2.2, 39.545], [120, 300, 0.7333, 58.636]]) {
    await resize(page, width, height);
    sees(page, scale, x, 20, `${width} x ${height}`);
  }
});

test('The fit is found in four rounds', async () => {
  // 260 px of words from the middle of a line: each round halves what is left to shrink, so the fourth stops a sixteenth of
  // the way off, as LabelledFitTests.The_scale_is_found_in_four_rounds says.
  const page = await shown(open('viewBox="0 0 100 1"', '<path stroke="var(--drawing-a)" stroke-width="0.5" d="M0 0.5H100"/>' +
    `<g data-anchor="50 0.5"><text x="50" y="0.5" font-size="3" textLength="${260 * px}" fill="var(--drawing-a)">words</text></g>`), 400, 300);
  about(view(page).scale, 2.16 + (3.68 - 2.16) / 16, 0.001, 'the scale');
});

test('The fit leaves room for a turned label', async () => {
  // From 12 px over the box, 40 px up: 52 px of the 200 that are free.
  const page = await shown(open('viewBox="0 0 60 40"', '<path stroke="var(--drawing-a)" stroke-width="0.5" d="M0 0H60V40H0Z"/>' +
    `<g data-anchor="30 0"><text x="30" y="${-12 * px}" font-size="3" textLength="${40 * px}" transform="rotate(-90 30 ${-12 * px})" fill="var(--drawing-a)">up</text></g>`), 332, 232);
  sees(page, 3.7, 30, 48 / 3.7, 'the fit');
});

test('A drawing says how far it zooms in', async () => {
  const page = await shown(open('viewBox="0 0 60 40" data-most="3"', inside), 332, 300);
  sees(page, 3, 37, 20, 'the fit');
  await wheel(page, 2, ...middle(page));
  sees(page, 3, 37, 20, 'zoomed');
});

test('A drawing sent again holds its own cap', async () => {
  const page = await shown(K, 332, 300);
  await wheel(page, 5, ...middle(page));
  about(view(page).scale, 3.9667 * 1.2 ** 5, 0.01, 'zoomed');
  say(page, 'P1', open('viewBox="0 0 60 40" data-most="6"', inside));
  about(view(page).scale, 6, 0.001, 'the same drawing, written again');
});

test('A pane too small for its margin keeps the size', async () => {
  const page = await shown(K, 32, 300); // C# gives 1 / 60 too: one pixel for the drawing.
  about(view(page).scale, 1 / 60, 0.0001, 'the scale');
  letters(find(page, 'g text'), 'in 32 px');
});

test('Words keep their size and their distance', async () => {
  const page = await shown(K, 700, 500);
  const text = find(page, 'g text'), path = find(page, 'path');
  const holds = (when) => {
    const [left, foot] = at(text, 63.175, 38.942), [x, y] = at(path, 60, 40);
    letters(text, when);
    about(left - x, 12, 0.1, `${when}: how far right of the point`);
    about(foot - y, -4, 0.1, `${when}: how far over the point`);
  };
  holds('at the fit');
  const length = () => path.getTotalLength() * path.getScreenCTM().a;
  const before = length();
  about(before, 200 * 10.1, 0.5, 'the box');
  await wheel(page, 3, ...middle(page));
  about(length() / before, 1.728, 0.001, 'the box grows');
  holds('after three notches');
  await wheel(page, 12, ...middle(page));
  about(view(page).scale, 20, 0.001, 'the most');
  holds('at the most');
});

test('A turned label of two lines keeps its turn', async () => {
  // Two lines from the point (30, 20), running up the page, the second 4 mm to the right of the first.
  const line = (x, words) => `<text x="${x}" y="17" font-size="3" textLength="12" transform="rotate(-90 ${x} 17)" fill="var(--drawing-a)">${words}</text>`;
  const page = await shown(open('viewBox="0 0 60 40"', `<path stroke="var(--drawing-a)" stroke-width="0.5" d="M0 0H60V40H0Z"/><g data-anchor="30 20">${line(29, 'one')}${line(33, 'two')}</g>`), 400, 300);
  const [first, second] = box(page).querySelectorAll('text'), path = find(page, 'path');
  const holds = (when) => {
    const [x, y] = at(path, 30, 20), [a, b] = at(first, 29, 17), [c, d] = at(second, 33, 17), [u, v] = at(first, 41, 17);
    about(a - x, -1 / px, 0.1, `${when}: the first line, across`);
    about(b - y, -3 / px, 0.1, `${when}: the first line, down`);
    about(c - a, 4 / px, 0.1, `${when}: the second line, across`);
    about(d - b, 0, 0.1, `${when}: the second line, down`);
    about(u - a, 0, 0.1, `${when}: it runs up, across`);
    about(v - b, -12 / px, 0.1, `${when}: it runs up, down`);
  };
  holds('at the fit');
  await wheel(page, 4, ...middle(page));
  holds('after four notches');
});

test('A label too small to read is not drawn', async () => {
  // 9.9 px to the em, 200 px long: counted, it would shrink the box.
  const small = `<g data-anchor="60 20"><text data-entity="k:small" x="60" y="20" font-size="${9.9 * px}" textLength="${200 * px}" fill="var(--drawing-a)">small</text></g>`;
  const page = await coloured(open('viewBox="0 0 60 40"', '<path stroke="var(--drawing-a)" stroke-width="0.5" d="M0 0H60V40H0Z"/>' + small), 332, 300);
  sees(page, 5, 30, 20, 'the fit');
  equal(find(page, 'g text').getBoundingClientRect().width, 0);
  await drag([[1, 1]]);
  equal(picked(page), []);
});

// Shown with colours: a line whose colour is not known is not there to press.
async function coloured(svg, width, height) {
  const page = await shown(svg, width, height);
  page.say({ t: 'theme', v: 1, id: 'one', dark: false, contrast: false, values: {
    '--drawing-a': 'rgb(4, 5, 6)', '--drawing-paper': 'rgb(1, 2, 3)', '--drawing-selection': 'rgb(7, 8, 9)',
  } });
  return page;
}

// Two piles 45 px apart at the fit, each a ring 18 px wide, and the first one's name over the second ring.
const ring = (x) => `<g data-anchor="${x} 20"><path data-entity="p:${x}"HIT stroke="var(--drawing-a)" stroke-width="0.25" d="M${x + 9 * px} 20A${9 * px} ${9 * px} 0 1 1 ${x - 9 * px} 20A${9 * px} ${9 * px} 0 1 1 ${x + 9 * px} 20Z"/></g>`;
const piles = (hit) => open('viewBox="0 0 60 40" data-most="200"', ('<path stroke="var(--drawing-a)" stroke-width="0.25" d="M0 0H60V40H0Z"/>' + ring(20) + ring(29)).replaceAll('HIT', hit) +
  `<g data-anchor="20 20"><text data-entity="p:20" fill="var(--drawing-a)" x="${20 + 12 * px}" y="${20 + 4 * px}" font-size="${12 * px}" textLength="${50 * px}">A name</text></g>`);

test('A press finds the layer the window put first', async () => {
  for (const [hit, entity] of [[' data-hit="1"', 'p:29'], ['', 'p:20']]) {
    const page = await coloured(piles(hit), 332, 232);
    about(view(page).scale, 5, 0.001, 'the scale');
    const [x, y] = at(find(page, 'path'), 29, 20);
    await drag([[x - 5, y]]);
    equal(picked(page), [entity]);
  }
});

test('A press beside a mark finds it at every zoom', async () => {
  const page = await coloured(piles(' data-hit="1"'), 332, 232);
  const seen = [];
  for (const notches of [0, 13]) {
    const [x, y] = at(find(page, 'path'), 20, 20);
    await wheel(page, notches, x, y); // About the mark, so it stays there.
    if (notches) about(view(page).scale / 5, 1.2 ** 13, 0.01, 'over ten times');
    // The ring's outer edge is 9 px and half its line, 9.47, from the point. 3.9 px past it is near enough, and 5.1 is not.
    await drag([[x - 13.4, y]]);
    await drag([[x - 14.6, y]]);
    seen.push(...picked(page).splice(0));
    page.sent.length = 0;
  }
  equal(seen, ['p:20', '', 'p:20', '']);
});

test('A picked mark is lined 2 px wider at every zoom', async () => {
  const page = await coloured(piles(' data-hit="1"'), 332, 232);
  const own = 0.25 / px; // The ring's own line, in pixels.
  const [x, y] = at(find(page, 'path'), 29, 20);
  await drag([[x + 9, y]]);
  const holds = (when) => {
    const shape = find(page, 'path[data-entity="p:29"]').getBoundingClientRect();
    for (const [layer, wider] of [['ink', 2], ['halo', 6]]) {
      const copy = find(page, `.mark.${layer} path`), width = parseFloat(page.getComputedStyle(copy).strokeWidth);
      about(width * copy.getScreenCTM().a, own + wider, 0.05, `${when}: the ${layer}'s line`);
      const place = copy.getBoundingClientRect();
      about(place.left, shape.left, 0.05, `${when}: the ${layer}'s left`);
      about(place.top, shape.top, 0.05, `${when}: the ${layer}'s top`);
    }
  };
  holds('at the fit');
  await wheel(page, 3, ...middle(page));
  holds('after three notches');
});

test('500 piles take a notch in under 50 ms', async () => {
  const groups = Array.from({ length: 500 }, (_, i) => {
    const x = 6 * (i % 25), y = 6 * Math.floor(i / 25);
    return `<g data-anchor="${x} ${y}"><path data-entity="p:${i}" data-hit="1" stroke="var(--drawing-a)" stroke-width="0.25" d="M${x + 2.4} ${y}A2.4 2.4 0 1 1 ${x - 2.4} ${y}A2.4 2.4 0 1 1 ${x + 2.4} ${y}Z"/></g>` +
      `<g data-anchor="${x} ${y}"><path data-entity="p:${i}" data-hit="1" fill="var(--drawing-a)" d="M${x - 0.4} ${y}H${x + 0.4}V${y + 0.4}Z"/></g>` +
      `<g data-anchor="${x} ${y}"><text data-entity="p:${i}" fill="var(--drawing-a)" x="${x + 3.175}" y="${y - 1.058}" font-size="2.778" textLength="11">P${i} · P1</text></g>`;
  }).join('') + ['N', 'E'].map(word => `<g data-anchor="0 0"><text x="-3" y="-3" font-size="2.778" textLength="1.6" fill="var(--drawing-a)">${word}</text></g>`).join('');
  const page = await shown(open('viewBox="0 0 144 114"', groups), 332, 300);
  equal(box(page).querySelectorAll('[data-anchor]').length, 1502);
  const svg = find(page, 'svg'), times = [], before = view(page).scale;
  for (let notch = 0; notch < 6; notch++) {
    const start = page.performance.now();
    box(page).dispatchEvent(new page.WheelEvent('wheel', { deltaY: -100, wheelDeltaY: 120, clientX: 166, clientY: 150, cancelable: true }));
    svg.getBoundingClientRect();
    times.push(page.performance.now() - start);
  }
  about(view(page).scale / before, 1.2 ** 6, 0.001, 'six notches');
  times.sort((a, b) => a - b);
  // One of the six may be slow: the first draws every group, and a busy computer stops for others.
  if (times[4] >= 50) throw new Error(`A notch took ${times.map(t => t.toFixed(1)).join(', ')} ms.`);
});
