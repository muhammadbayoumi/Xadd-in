import { equal, test, until } from './run.js';
import { expectFailures } from './page.js';
import { box, drag, near } from './drawing.js';
import { change, draw, entity, far, look, marked, piles, plan, shown } from './plan.js';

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
const wheel = (page) => box(page).dispatchEvent(new page.WheelEvent('wheel',
  { deltaY: -100, wheelDeltaY: 120, clientX: 166, clientY: 150, cancelable: true }));
const escape = (page) => box(page).dispatchEvent(new page.KeyboardEvent('keydown', { key: 'Escape' }));
// How often the page asks for what costs it much, and each place it writes: the browser lays out again whatever is written, the
// same value too. Counted and not timed, so that a slow computer changes nothing. PilesPageTests.cs times the keys in the real window.
function costs(page) {
  const calls = { getBBox: 0, measureText: 0, getComputedStyle: 0 }, written = [];
  for (const [owner, name] of [[page.SVGGraphicsElement.prototype, 'getBBox'], [page.CanvasRenderingContext2D.prototype, 'measureText'],
    [page, 'getComputedStyle']]) {
    const own = owner[name];
    owner[name] = function (...values) {
      calls[name]++;
      return own.apply(this, values);
    };
  }
  new page.MutationObserver((records) => written.push(...records.map(({ attributeName, target }) => attributeName + ' ' + target.localName)))
    .observe(svgOf(page), { attributes: true, subtree: true, attributeFilter: ['transform', 'viewBox', 'd', 'x', 'y'] });
  return { calls, written };
}
// A small drawing, for what the window itself never writes.
const line = (y) => `<path stroke="black" stroke-width="0.25" d="M0 ${y}H60"/>`;
const ring = (x, name) => `<g data-anchor="${x} 20"><path data-entity="${name}" stroke="black" stroke-width="0.25" d="M${x - 2} 20H${x + 2}"/></g>`;
const flat = (...parts) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 40" fill="none">${parts.join('')}</svg>`;

test('A moved pile leaves the other groups in the page', async () => {
  const page = await shown(old, 'P-213'), before = groups(page), { calls, written } = costs(page);
  draw(page, plan(change(all, 'P-213', { x: 145.1 })));
  const after = new Set(groups(page));
  equal([before.length, after.size, before.filter((group) => after.has(group)).length], [1502, 1502, 1499]);
  equal(calls, { getBBox: 2, measureText: 1, getComputedStyle: 6 }); // Its own ring, dot and name, and the two marks of each.
  equal(inkOf(page), ['P-213 · P1']);
  await frames(page, 1);
  equal(written, []);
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
  const path = line(10);
  const sheet = (first, inside, last) => '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 60 40" fill="none">' + first + path +
    `<clipPath id="c"><path d="M0 0H60V40H0Z"/></clipPath><g clip-path="url(#c)">${inside}</g>${path}${last}</svg>`;
  const [a, b, c, d] = [10, 20, 30, 40].map((x, i) => ring(x, 'abcd'[i]));
  const sheets = [sheet(a, b + c, d), sheet(a, d + c, d), sheet(a, d + b + c, d), sheet(a, b + c + d, d), sheet(b, b + c, d), sheet('', b + c, d),
    sheet(a + b, b + c, d), sheet(a, b + c, d + a), sheet(a, b + c, ''), sheet(a, '', d), sheet(a, b + c, d),
    flat(a, b, c), flat(a, d + path, c), flat(a, b, c), flat(a, b + path, c), flat(a, c), flat(a, c, b), flat(c, b)];
  const page = await shown(sheets[0]), changed = sheets.map((svg) => {
    draw(page, svg);
    return look(page);
  });
  for (const [i, svg] of sheets.entries()) equal(changed[i], look(await shown(svg)));
});

test('A shape between two groups is drawn anew', async () => {
  for (const inside of [
    (y) => [`<g data-anchor="10 20"/>${line(y)}<g></g>`, ring(30, 'b')],
    (y) => ['<g>', `<g data-anchor="10 20"/>${line(y)}</g>`], // The last </g> is that of the first <g>.
  ]) {
    const [before, after] = [5, 15].map((y) => flat(...inside(y)));
    const page = await shown(before);
    draw(page, after);
    equal(look(page), look(await shown(after)));
  }
});

test('A group inside a group is read with all the others', async () => {
  const name = (x) => `<g data-anchor="${x} 20"><text x="${x}" y="20" font-size="5" textLength="9">b</text></g>`;
  const within = (...names) => flat(ring(10, 'a'), `<g>${names.join('')}</g>`);
  const page = await shown(within(name(30), name(60))), before = svgOf(page);
  draw(page, within(name(30), name(45), name(60)));
  equal(svgOf(page) === before, false);
  equal(look(page), look(await shown(within(name(30), name(45), name(60)))));
});

test('A new group is refused as in the whole drawing', async () => {
  // What stands before the <svg> makes each text one of another namespace. A group that is read by itself does not know that.
  const first = '<!DOCTYPE svg [<!ATTLIST text xmlns CDATA "urn:other">]>', name = '<text x="30" y="20" font-size="5" textLength="9">b</text>';
  const page = await shown(first + flat(ring(10, 'a')));
  expectFailures(page);
  equal(groups(page).length, 1);
  draw(page, first + flat(ring(10, 'a'), `<g data-anchor="30 20">${name}</g>`));
  equal([box(page).childNodes.length, page.sent.at(-1).text], [0, 'Uncaught Error: A drawing may not hold <text>.']);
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
  for (let i = 0; i < 4; i++) wheel(page);
  draw(page, plan(moved));
  marked(page, 'New'); // In the new plan alone.
  const before = scale(), place = off('P-313');
  wheel(page);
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

test('Escape while a plan waits is told to the window', async () => {
  const page = await shown(old), svg = svgOf(page);
  draw(page, plan(change(far(all, 'P-100'), 'P-213', { name: 'New' })));
  marked(page);
  escape(page);
  equal(posts(page), []);
  marked(page, 'New'); // In the new plan alone, and the window goes on holding it until it is told.
  escape(page);
  equal(posts(page), ['']);
  await until(() => svgOf(page) !== svg);
  equal([posts(page), box(page).querySelectorAll('.mark').length], [[''], 0]);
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

// One part and two have a view each on the same box.
const parts = (page, svg, ...captions) => page.say({ t: 'drawing', v: 1, parts: captions.map((caption) => ({ caption, svg, height: 0, hidden: '' })) });

test('A plan that waits goes with its view', async () => {
  const page = await shown(old), [first, second] = [20, 30].map((by) => plan(far(all, 'P-100', by)));
  draw(page, first);
  parts(page, second, 'Plan', 'Section');
  await frames(page, 4);
  equal([...page.document.querySelectorAll('.drawing > svg')].map((svg) => svg.dataset.at), [at(second), at(second)]);
});

test('A view that is replaced leaves all to the next', async () => {
  const small = plan(piles(20)), page = await shown(small, 'P-013');
  const inks = () => [...page.document.querySelectorAll('.ink text')].map((text) => text.textContent);
  parts(page, small, 'Plan', 'Section');
  marked(page, 'P-014');
  equal(inks(), ['P-014 · P1', 'P-014 · P1']);
  equal(wheel(page), true); // Of two parts a wheel scrolls the pane.
  escape(page);
  equal([inks(), posts(page)], [[], ['']]);
  parts(page, small, 'Plan');
  marked(page, 'P-015');
  equal([inks(), wheel(page)], [['P-015 · P1'], false]);
  escape(page);
  equal([inks(), posts(page)], [[], ['', '']]);
});

test('A pane shown again at once draws what came', async () => {
  const moved = plan(change(all, 'P-213', { x: 141.3, y: 20.2 }));
  for (const [svg, caption] of [[moved, 'Plan'], [moved, 'Other'], [old, 'Plan']]) {
    const page = await shown(old, 'P-213'), part = page.document.querySelector('.drawing-part');
    await frames(page, 2);
    // The browser never tells of this: at the end of the frame the size is as it was.
    part.style.display = 'none';
    draw(page, svg, caption);
    marked(page, 'P-214');
    part.style.display = '';
    await frames(page, 2);
    equal(look(page), look(await shown(svg, 'P-214')));
  }
});

test('A pane shown again at once draws once', async () => {
  const page = await shown(old, 'P-213'), part = page.document.querySelector('.drawing-part');
  await frames(page, 2);
  const { calls } = costs(page);
  part.style.display = 'none';
  draw(page, old, 'Other');
  marked(page, 'P-214');
  part.style.display = '';
  const hidden = calls.getComputedStyle;
  await frames(page, 2);
  const again = calls.getComputedStyle - hidden;
  marked(page, 'P-214');
  equal([again > 0, calls.getComputedStyle - hidden], [true, 2 * again]);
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

test('A grouped plan keeps a drag across a refresh', async () => {
  const svg = plan(piles(4)), page = await shown(svg);
  const refresh = caption => page.say({ t: 'drawing', v: 1, room: 'side', parts: [
    { caption: 'Plan', groupId: 'a', groupTitle: 'Plan', svg, height: 220, hidden: '' },
    { caption, groupId: 'b', groupTitle: 'Detail', svg, height: 220, hidden: '' },
  ] });
  refresh('One');
  const before = svgOf(page).getAttribute('viewBox');
  await drag([[50, 70], [78, 75]]);
  const moved = svgOf(page).getAttribute('viewBox');
  equal(moved !== before, true);
  refresh('Two');
  equal(svgOf(page).getAttribute('viewBox'), moved);
});

test('A plan stays put while another mark moves', async () => {
  const page = await shown(old, 'P-213');
  await frames(page, 2);
  const say = (...others) => page.say({ t: 'marked', v: 1, entities: [entity('P-213'), ...others] });
  const inside = () => {
    const ring = page.document.querySelector('.mark.ink path').getBoundingClientRect();
    return ring.right > 0 && ring.left < page.innerWidth && ring.bottom > 0 && ring.top < page.innerHeight;
  };
  say('bar:1');
  for (let i = 0; i < 2; i++) await drag([[20, 40], [310, 280]]);
  equal(inside(), false);
  const moved = look(page);
  // The bar is in another drawing of the stack: this one has nothing new to show.
  say('bar:2');
  equal(look(page), moved);
  // Another pile is brought into sight, as before.
  marked(page, 'P-214');
  equal(inside(), true);
});

test('A mark writes the place of no other group', async () => {
  const page = await shown(old, 'P-213');
  await frames(page, 2); // The browser tells the size it opened with, and the pile is marked anew.
  const { calls, written } = costs(page);
  marked(page, 'P-214');
  await frames(page, 1);
  equal([written, inkOf(page)], [[], ['P-214 · P1']]);
  equal(calls, { getBBox: 0, measureText: 0, getComputedStyle: 6 }); // Its own ring, dot and name, for two marks.
});

test('The width of a pixel stands on the marks alone', async () => {
  // They alone are drawn by it. On the whole drawing it would restyle every shape at each mark and each notch.
  const page = await shown(old, 'P-213'), svg = svgOf(page);
  const holders = () => [...page.document.querySelectorAll('*')].filter(({ style }) => style.getPropertyValue('--px')).map((each) => each.getAttribute('class'));
  const acts = [() => {}, () => wheel(page), () => marked(page, 'P-214'), () => draw(page, plan(change(all, 'P-213', { x: 145.1 }))),
    () => draw(page, plan(far(all, 'P-100'))), () => until(() => svgOf(page) !== svg)];
  for (const act of acts) {
    await act();
    equal(holders(), ['mark halo', 'mark ink']);
  }
  marked(page);
  equal(holders(), []);
});
