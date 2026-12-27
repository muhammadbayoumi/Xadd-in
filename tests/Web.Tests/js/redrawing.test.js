import { equal, test, until } from './run.js';
import { expectFailures, openPage } from './page.js';
import { box, near, say } from './drawing.js';
import { change, draw, entity, far, look, marked, piles, plan, shown } from './plan.js';
import { frame } from './frame.data.js';
import { pane } from './pane.data.js';

// A drawing that comes again (#2514): what is as before stays in the page, and a large one that is all new comes in a frame
// later.
const all = piles(500), old = plan(all);
const svgOf = (page) => box(page).querySelector('svg');
const groups = (page) => [...svgOf(page).querySelectorAll(':scope > [data-anchor]')];
const posts = (page) => page.sent.filter(({ t }) => t === 'picked').map((message) => message.entity);
const inkOf = (page) => [...box(page).querySelectorAll('.ink text')].filter((text) => text.getClientRects().length).map((text) => text.textContent);
const frames = async (page, count) => {
  for (let i = 0; i < count; i++) await new Promise((resolve) => page.requestAnimationFrame(() => page.setTimeout(resolve)));
};
// Every drawing that comes into the page from now on.
function swaps(page) {
  const seen = [];
  new page.MutationObserver((records) => {
    for (const { addedNodes, removedNodes } of records) seen.push([[...addedNodes].map((svg) => svg.dataset.at), removedNodes.length]);
  }).observe(box(page), { childList: true });
  return seen;
}
const at = (svg) => /data-at="([^"]*)"/.exec(svg)[1];

test('A moved pile leaves the other groups in the page', async () => {
  const page = await shown(old, 'P-213'), before = groups(page), calls = { getBBox: 0, measureText: 0 };
  for (const [type, name] of [[page.SVGGraphicsElement, 'getBBox'], [page.CanvasRenderingContext2D, 'measureText']]) {
    const own = type.prototype[name];
    type.prototype[name] = function (...values) {
      calls[name]++;
      return own.apply(this, values);
    };
  }
  draw(page, plan(change(all, 'P-213', { x: 145.1 })));
  const after = new Set(groups(page));
  equal([before.length, after.size, before.filter((group) => after.has(group)).length], [1502, 1502, 1499]);
  equal(calls, { getBBox: 2, measureText: 1 }); // Its own ring, dot and name.
  equal(inkOf(page), ['P-213 · P1']);
});

test('A changed plan looks like one that is drawn anew', async () => {
  const plans = [all];
  for (const edit of [
    (now) => change(now, 'P-213', { x: 141.3, y: 20.2 }),
    (now) => change(now, 'P-025', { name: 'A longer name', type: 'P22' }),
    (now) => now.filter(({ name }) => name !== 'P-499' && name !== 'P-100'),
    (now) => now.toSpliced(40, 0, { name: 'New', x: 150.3, y: 31.1 }),
    (now) => change(now, 'P-214', { x: 141.3, y: 20.2 }), // On the first one.
    (now) => [now[1], now[0], ...now.slice(2)],
  ]) plans.push(edit(plans.at(-1)));
  const texts = plans.map(plan);
  texts.push(texts.at(-1).replace(/<g [^>]*data-short.*<\/g>/, ''));
  const page = await shown(old, 'P-213'), svg = svgOf(page), changed = [];
  for (const text of texts) {
    draw(page, text);
    equal(svgOf(page) === svg, true);
    changed.push(look(page));
  }
  for (const [i, text] of texts.entries()) equal(changed[i], look(await shown(text, 'P-213')));
});

test('A plan that loses its names loses their count', async () => {
  const page = await shown(old), count = () => page.document.querySelector('.drawing-count').textContent;
  equal(count().endsWith(' of 500 names shown. Zoom in for the rest.'), true);
  draw(page, old.replace(/<g [^>]*data-short.*<\/g>/, ''));
  equal([groups(page).length, count()], [1002, '']);
});

test('What stands between the groups keeps its order', async () => {
  const ring = (x, name) => `<g data-anchor="${x} 20"><path data-entity="${name}" stroke="black" stroke-width="0.25" d="M${x - 2} 20H${x + 2}"/></g>`;
  const path = '<path stroke="black" stroke-width="0.25" d="M0 10H60"/>';
  const sheet = (first, inside, last) => '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 40" fill="none">' + first + path +
    `<clipPath id="c"><path d="M0 0H60V40H0Z"/></clipPath><g clip-path="url(#c)">${inside}</g>${path}${last}</svg>`;
  const [a, b, c, d] = [10, 20, 30, 40].map((x, i) => ring(x, 'abcd'[i]));
  const flat = (...parts) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 40" fill="none">${parts.join('')}</svg>`;
  const sheets = [sheet(a, b + c, d), sheet(a, d + c, d), sheet(a, d + b + c, d), sheet(a, b + c + d, d), sheet(b, b + c, d), sheet('', b + c, d),
    sheet(a + b, b + c, d), sheet(a, b + c, d + a), sheet(a, b + c, ''), sheet(a, '', d), sheet(a, b + c, d),
    flat(a, b, c), flat(a, d + path, c), flat(a, b, c), flat(a, b + path, c), flat(a, c), flat(a, c, b), flat(c, b)];
  const page = await shown(sheets[0]), changed = sheets.map((svg) => {
    draw(page, svg);
    return look(page);
  });
  for (const [i, svg] of sheets.entries()) equal(changed[i], look(await shown(svg)));
});

test('A refused group refuses the whole plan', async () => {
  const small = piles(20), moved = plan(change(small, 'P-013', { x: 145.1 }));
  for (const [inside, reason] of [['<image/>', '<image>'], ['<path onclick="parent.ran = 1"/>', 'onclick'], ['<path d="M0 0"', '<parsererror>']]) {
    const page = await shown(plan(small), 'P-013');
    expectFailures(page);
    // In the groups of the pile that moved alone: all the others are as before.
    const refused = moved.replace(/<path data-entity="row:Piles\/P-013"[^>]* fill[^>]*>/, `$&${inside}`);
    equal(refused.length - moved.length, inside.length);
    draw(page, refused);
    equal([box(page).childNodes.length, posts(page)], [0, ['']]);
    const { t, text } = page.sent.find((message) => message.t === 'failed');
    equal([t, text.includes(reason === '<parsererror>' ? 'Uncaught Error: ' : `A drawing may not hold ${reason}.`)], ['failed', true]);
    draw(page, plan(small));
    equal(groups(page).length, 62);
  }
  equal(globalThis.ran, undefined);
});

test('A large plan that is all new comes in whole', async () => {
  const page = await shown(old, 'P-213'), before = look(page), svg = svgOf(page), seen = swaps(page), moved = plan(far(all, 'P-100'));
  draw(page, moved);
  equal([svgOf(page) === svg, look(page)], [true, before]);
  await until(() => svgOf(page) !== svg);
  const after = look(page);
  await frames(page, 3);
  equal(seen, [[[at(moved)], 1]]);
  equal(look(page), after);
  equal(posts(page), []);
  equal(after, look(await shown(moved, 'P-213')));
});

test('The last of two plans in a row is the one shown', async () => {
  const page = await shown(old), seen = swaps(page), [first, second] = [20, 30].map((by) => plan(far(all, 'P-100', by)));
  draw(page, first);
  draw(page, second);
  await frames(page, 4);
  equal(seen, [[[at(second)], 1]]);
  // The one that is still in the page again, with one pile moved: it needs no wait, and the one that waits never comes.
  const moved = far(all, 'P-100', 30);
  draw(page, first);
  draw(page, plan(change(moved, 'P-213', { x: 145.1 })));
  const now = look(page);
  await frames(page, 4);
  equal([seen.length, look(page)], [1, now]);
  // Another drawing does not wait for it.
  draw(page, first);
  draw(page, second, 'Other');
  equal(svgOf(page).dataset.at, at(second));
  await frames(page, 4);
  equal(seen.length, 2);
});

test('A refused plan ends the one that waits', async () => {
  const page = await shown(old, 'P-213');
  expectFailures(page);
  draw(page, plan(far(all, 'P-100')));
  draw(page, 'No drawing');
  equal([box(page).childNodes.length, posts(page)], [0, ['']]);
  await frames(page, 4);
  equal(box(page).childNodes.length, 0);
});

test('What is done while a plan waits is kept', async () => {
  const page = await shown(old), moved = change(far(all, 'P-100'), 'P-213', { name: 'New' });
  const scale = () => svgOf(page).getScreenCTM().a;
  // Pixels from the middle of the page to a pile's ring.
  const off = (name) => {
    const { left, right } = box(page).querySelector(`path[data-entity="${entity(name)}"]`).getBoundingClientRect();
    return (left + right) / 2 - 166;
  };
  const wheel = () => box(page).dispatchEvent(new page.WheelEvent('wheel', { deltaY: -100, wheelDeltaY: 120, clientX: 166, clientY: 150, cancelable: true }));
  for (let i = 0; i < 4; i++) wheel();
  draw(page, plan(moved));
  marked(page, 'New'); // In the new plan alone.
  const before = scale(), place = off('P-313');
  wheel();
  near(scale(), before * 1.2);
  near(off('P-313'), place * 1.2);
  const svg = svgOf(page);
  await until(() => svgOf(page) !== svg);
  near(scale(), before * 1.2);
  near(off('P-313'), place * 1.2);
  equal([inkOf(page), posts(page)], [['New · P1'], []]);
});

test('A press while a plan waits picks for both', async () => {
  const page = await shown(old, 'P-001'), svg = svgOf(page);
  draw(page, plan(far(all, 'P-100')));
  marked(page, 'P-002');
  const { left, top, height } = box(page).querySelector(`path[data-entity="${entity('P-026')}"]`).getBoundingClientRect();
  const place = { button: 0, buttons: 1, clientX: left, clientY: top + height / 2, bubbles: true };
  box(page).dispatchEvent(new page.PointerEvent('pointerdown', place));
  page.dispatchEvent(new page.PointerEvent('pointerup', place));
  equal([svgOf(page) === svg, posts(page), inkOf(page)], [true, [entity('P-026')], ['P-026 · P1']]);
  await until(() => svgOf(page) !== svg);
  equal([posts(page), inkOf(page)], [[entity('P-026')], ['P-026 · P1']]);
});

test('A pile that goes with a plan that waits is let go', async () => {
  const page = await shown(old, 'P-213'), svg = svgOf(page);
  draw(page, plan(far(all, 'P-100').filter(({ name }) => name !== 'P-213')));
  equal([posts(page), inkOf(page)], [[], ['P-213 · P1']]);
  await until(() => svgOf(page) !== svg);
  equal([posts(page), box(page).querySelectorAll('.mark').length], [[''], 0]);
});

test('A plan that waits goes with its pane', async () => {
  const page = await shown(old, 'P-213');
  draw(page, plan(far(all, 'P-100').filter(({ name }) => name !== 'P-213')));
  page.say({ t: 'drawing', v: 1, parts: [] });
  await frames(page, 4);
  equal([box(page), posts(page)], [null, []]);
});

test('A pane that opens marks its pile whole', async () => {
  const page = await shown(plan(piles(20))), part = page.document.querySelector('.drawing-part');
  part.style.display = 'none';
  await frames(page, 2);
  draw(page, plan(piles(500)), 'Other');
  marked(page, 'P-213');
  part.style.display = '';
  await frames(page, 2);
  const opened = look(page);
  equal(inkOf(page), ['P-213 · P1']);
  equal(opened, look(await shown(old, 'P-213')));
});

test('A mark writes the place of no other group', async () => {
  const page = await shown(old, 'P-213'), written = [];
  // The browser lays out again whatever is written, the same value too.
  new page.MutationObserver((records) => written.push(...records.map(({ attributeName, target }) => attributeName + ' ' + target.localName)))
    .observe(svgOf(page), { attributes: true, subtree: true, attributeFilter: ['transform', 'viewBox', 'd', 'x', 'y'] });
  marked(page, 'P-214');
  await frames(page, 1);
  equal([written, inkOf(page)], [[], ['P-214 · P1']]);
});

test('A mark restyles no shape but its own', async () => {
  const page = await openPage(1400, 700);
  const widths = (width, expanded) => page.say({ t: 'widths', v: 1, sidebar: { width: 0, over: false, edge: null },
    pane: { width, expanded, left: false, edge: null } });
  widths(500, false);
  page.say(frame);
  page.say(pane);
  say(page, 'Plan', old);
  const svg = svgOf(page), middle = (times) => times.sort((a, b) => a - b)[4];
  // The best measure a page has of how much the browser styles again: the time it takes, beside that of all the shapes.
  const time = (act) => middle(Array.from({ length: 9 }, (_, i) => {
    page.getComputedStyle(svg.lastElementChild).stroke;
    const start = page.performance.now();
    act(i);
    page.getComputedStyle(svg.lastElementChild).stroke;
    return page.performance.now() - start;
  }));
  for (const expanded of [false, true]) {
    widths(expanded ? 1400 : 500, expanded);
    const every = time((i) => svg.style.setProperty('--every', i));
    const one = time(() => svg.append(page.document.createElementNS(svg.namespaceURI, 'g')));
    if (one > every / 6) throw new Error(`${expanded ? 'Expanded: a' : 'A'} node took ${one.toFixed(1)} ms, all of them ${every.toFixed(1)} ms.`);
  }
});
