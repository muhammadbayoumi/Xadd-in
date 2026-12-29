// Pictures of a made-up bridge with Pile, Pile cap and Pier, into ../sheets.   usage: node bridge.mjs [clay.light|clay.dark] [picture ...]
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { arrows, browser, elevation, here, messages, project } from './window.mjs';
import { box, cap, concrete, ink, line, note, plan, r, ring, section, steel, thin, whole, words } from './cap.mjs';
import { column, element, head, look as says, reshape, rowsOf, said } from './shots.mjs';

const asked = process.argv.slice(2), looks = asked.filter((each) => each.startsWith('clay.')), only = asked.filter((each) => !each.startsWith('clay.')), out = join(here, '..', 'sheets');
// Four piers on axes 2 to 5, each on a cap over four piles. The top of a cap: cut-off -2.50, the pile 100 mm into it, 1,500 thick.
export const pier = { round: true, size: 1500, cover: 50, count: 24, bar: 32, project: 1750, height: 8000, hoop: 16, ends: 2000, tight: 100, wide: 150 };
const axes = ['Axis 2', 'Axis 3', 'Axis 4', 'Axis 5'], heights = [8000, 9500, 9500, 8000], top = -2.5 - cap.embed / 1000 + cap.h / 1000;
// The pile's picture is another project's: its two cap levels are written as this bridge's.
const levels = elevation.replace(/CAP TOP [^<\s]+/, `CAP TOP −${(-top).toFixed(3)}`).replace(/SOFFIT [^<\s]+/, `SOFFIT −${(cap.h / 1000 - top).toFixed(3)}`);
if (levels === elevation) throw new Error('The levels were not found.');
const data = project(16);
data.types = data.types.slice(0, 1);

/** The pier from the side, on its cap: the starters lap its bars at the foot, and the hoops are closer at both ends. */
function pierElevation() {
  const k = 100 / pier.height, mid = 34, X = (x) => mid + x * k, Y = (z) => 5 + (pier.height - z) * k, half = pier.size / 2, i = half - pier.cover;
  let b = concrete(X(-half), Y(pier.height), pier.size * k, pier.height * k) + box(X(-half), Y(pier.height), pier.size * k, pier.height * k, ink, 0.45);
  b += `<path stroke="${ink}" stroke-width="0.35" d="M${r(X(-1900))} ${r(Y(-700))}V${r(Y(0))}H${r(X(1900))}V${r(Y(-700))}"/>`;
  for (let z = 50; z < pier.height; z += z < pier.ends || z >= pier.height - pier.ends ? pier.tight : pier.wide) b += line(X(-i), Y(z), X(i), Y(z), thin, 0.22);
  for (const at of [-1, -0.71, -0.26, 0.26, 0.71, 1]) { b += line(X(at * (i - 40)), Y(40), X(at * (i - 40)), Y(pier.height - 60), steel, 0.5); b += line(X(at * (i - 40)) + 0.6, Y(-700), X(at * (i - 40)) + 0.6, Y(pier.project), ink, 0.4); }
  const zone = (from, to, text) => line(X(half) + 4, Y(from), X(half) + 4, Y(to), note, 0.2) + [from, to].map((z) => line(X(half) + 3, Y(z), X(half) + 5, Y(z), note, 0.2)).join('') + words(X(half) + 6.5, Y((from + to) / 2) + (to < 3000 ? -1 : 1), text, 'start');
  b += zone(0, pier.ends, `H${pier.hoop} @ ${pier.tight}`) + zone(pier.ends, pier.height - pier.ends, `H${pier.hoop} @ ${pier.wide}`) + zone(pier.height - pier.ends, pier.height, `H${pier.hoop} @ ${pier.tight}`);
  b += line(X(-half) - 5, Y(0), X(-half) - 5, Y(pier.height), note, 0.2) + words(X(-half) - 6.3, Y(pier.height / 2), String(pier.height), 'middle', true);
  b += line(X(-half) - 2, Y(0), X(-half) - 2, Y(pier.project), note, 0.2) + words(X(-half) - 6.5, Y(pier.project / 2) - 1, 'Lap', 'end') + words(X(-half) - 6.5, Y(pier.project / 2) + 3, String(pier.project), 'end');
  return whole(88, 117, b);
}

/** The pier cut across. */
function pierSection() {
  const k = 44 / pier.size, x = 44, y = 26, half = pier.size / 2, i = half - pier.cover, at = i - pier.hoop - pier.bar / 2;
  let b = ring(x, y, half * k, 'fill="var(--drawing-concrete,var(--drawing-ink))" fill-opacity="0.35"') + ring(x, y, half * k, `stroke="${ink}" stroke-width="0.45"`) + ring(x, y, (i - pier.hoop / 2) * k, `stroke="${thin}" stroke-width="0.5"`);
  for (let n = 0; n < pier.count; n++) { const turn = 2 * Math.PI * n / pier.count; b += ring(x + at * k * Math.cos(turn), y + at * k * Math.sin(turn), 0.75, `fill="${steel}"`); }
  return whole(88, 58, b + words(x, y - 1, `${pier.count} H${pier.bar}`) + words(x, y + 3.5, `H${pier.hoop} hoops`) + words(x, y + half * k + 5, `Ø${pier.size}`));
}

const derived = (words, ...at) => said('inherited', words, ...at);
const tables = (alone) => ({
  Piles: { head: head('pile', [column('Pile', '', 'left'), column('Type', '', 'left', 'typed', { list: ['P1'] }), column('Easting', 'm'), column('Northing', 'm'), column('Cut-off', 'm'), column('Toe', 'm'), column('Pile cap', '', 'left', 'typed', { list: ['C1', 'C2', 'C3', 'C4'] })]),
    rows: rowsOf(data.piles.map((pile, i) => [pile.name, 'P1', (345 + 30 * Math.floor(i / 4) + (i % 2 ? 1.8 : -1.8)).toFixed(3), (120 + (i % 4 < 2 ? 1.8 : -1.8)).toFixed(3), '-2.50', '-20.50', 'C' + (1 + Math.floor(i / 4))])) },
  CapTypes: { head: head('cap type', [column('Type', '', 'left'), column('Length', 'mm'), column('Width', 'mm'), column('Thickness', 'mm'), column('Bottom cover', 'mm'), column('Cap count', '')]),
    rows: rowsOf([{ texts: ['PC1', '5100', '5100', '1500', alone ? '75' : '100', '4'], more: [...derived(alone ? 'No piles, so 75 mm' : 'On the pile heads', 4), ...(alone ? [] : derived('Counted from Pile caps', 5))] }]) },
  PileCaps: { head: head('pile cap', [column('Cap', '', 'left'), column('Type', '', 'left', 'typed', { list: ['PC1'] }), column('Rotation', '°'), column('Thickness', 'mm')]),
    rows: rowsOf([1, 2, 3, 4].map((n) => ({ texts: ['C' + n, 'PC1', '0', '1500'], more: derived('From Cap types', 3) }))) },
  CapBars: { head: head('layer', [column('Layer', '', 'left'), column('Bar', 'mm'), column('Spacing', 'mm'), column('Ends', '', 'left', 'typed', { list: ['Bent', 'Straight'] }), column('Leg', 'mm')], true),
    rows: rowsOf([['Bottom, along length', '25', '150', 'Bent', '450'], ['Bottom, along width', '25', '150', 'Bent', '450'], ['Top, along length', '16', '200', 'Bent', '300'], ['Top, along width', '16', '200', 'Bent', '300'], ['Side bars', '16', '200', '', ''], ['Chairs', '16', '1000', '', '']]) },
  CapStarters: { head: head('column', [column('No.', '', 'left'), column('Length or Ø', 'mm'), column('Width', 'mm'), column('Count', ''), column('Bar', 'mm'), column('Projection', 'mm'), column('Ties', '')]),
    rows: rowsOf([{ texts: ['1', '1500', '', '24', '32', '1750', '3'], more: derived('From pier type PR1', 1, 2, 3, 4, 5) }]) },
  PierTypes: { head: head('pier type', [column('Type', '', 'left'), column('Shape', '', 'left', 'typed', { list: ['Circular', 'Rectangular'] }), column('Length or Ø', 'mm'), column('Width', 'mm'), column('Cover', 'mm'), column('Pier count', '')]),
    rows: rowsOf([{ texts: ['PR1', 'Circular', '1500', '', '50', '4'], more: derived('Counted from Piers', 5) }]) },
  Piers: { head: head('pier', [column('Pier', '', 'left'), column('Type', '', 'left', 'typed', { list: ['PR1'] }), column('Pile cap', '', 'left', 'typed', { list: ['C1', 'C2', 'C3', 'C4'] }), column('Bottom', 'm'), column('Top', 'm'), column('Height', 'mm', 'right', 'derived')]),
    rows: rowsOf(axes.map((name, i) => ({ texts: [name, 'PR1', 'C' + (i + 1), top.toFixed(2), (top + heights[i] / 1000).toFixed(2), String(heights[i])], more: derived('Top of the pile cap', 3) }))) },
  VerticalBars: { head: head('bar', [column('No.', '', 'left'), column('Count', ''), column('Bar', 'mm'), column('Lap on starters', 'mm')]), rows: rowsOf([['1', '24', '32', '1750']]) },
  Hoops: { head: head('zone', [column('Zone', '', 'left'), column('Length', 'mm'), column('Bar', 'mm'), column('Spacing', 'mm')], true),
    rows: rowsOf([['Bottom', '2000', '16', '100'], { texts: ['Middle', 'The rest', '16', '150'], more: derived('What the other two leave of each pier', 1) }, ['Top', '2000', '16', '100']]) },
});

const sets = {
  'pile-geometry': [['PileTypes', 'Pile types 1'], ['Piles', 'Piles 16']], 'cap-geometry': [['CapTypes', 'Cap types 1'], ['PileCaps', 'Pile caps 4']], 'cap-bars': [['CapBars', 'Cap reinforcement'], ['CapStarters', 'Cap starters']],
  'pier-geometry': [['PierTypes', 'Pier types 1'], ['Piers', 'Piers 4']], 'pier-bars': [['VerticalBars', 'Vertical bars'], ['Hoops', 'Hoops']],
};
const names = { pile: 'Pile', cap: 'Pile cap', pier: 'Pier' }, marks = { pile: 'P1', cap: 'PC1', pier: 'PR1' };
const wanted = {
  'bridge-piles': ['pile-geometry', 'Piles'], 'bridge-pile-caps': ['cap-geometry', 'PileCaps'], 'bridge-cap-bars': ['cap-bars', 'CapBars'], 'bridge-starters': ['cap-bars', 'CapStarters'],
  'bridge-piers': ['pier-geometry', 'Piers'], 'bridge-vertical-bars': ['pier-bars', 'VerticalBars'], 'bridge-hoops': ['pier-bars', 'Hoops'], 'pile-cap-alone': ['cap-geometry', 'CapTypes', true],
};
const [W, H, SIDE, PANE] = [1180, 770, 232, 360];

function feed(theme, [page, shown, alone]) {
  const open = page.split('-')[0], byType = page.endsWith('bars'), set = sets[page].map(([id, text]) => [id, alone ? text.replace(/ 4$/, ' 0') : text]);
  const all = messages('one', 'geometry', data, { sidebar: SIDE, pane: PANE, look: theme, drawing: 'elevation', shown: 'Piles' }), frame = all.find((m) => m.t === 'frame'), home = frame.projects[0];
  home.title = 'Bridge 1';
  home.elements = [...(alone ? ['cap'] : ['pile', 'cap', 'pier']).map((id) => element(id, names[id])), { group: 'rebarx', id: 'project', title: 'Project', pages: [{ id: 'settings', title: 'Settings', section: null, count: null }] }];
  for (const each of home.elements) for (const row of each.pages) row.section = null;
  frame.open.page = page;
  const facts = { cap: ['PC1', '5100 × 5100 × 1500 mm', '4 piles', '1 pier'], pier: ['PR1', 'Ø1500 mm', '8000 to 9500 mm high'] }[open];
  frame.page.choice = byType ? { label: names[open] + ' type', chosen: marks[open], items: [{ text: marks[open], error: null }], line: facts.map((value) => ({ words: '', value, kind: 'typed', says: null })) }
    : { label: 'Table', chosen: set.find(([id]) => id === shown)[1], items: set.map(([, text]) => ({ text, error: null })), line: [] };
  const one = (caption, svg, height) => ({ caption, svg, height, hidden: '' }), on = alone ? undefined : pier;
  const across = one('Section A-A', section(!alone, on), alone ? 200 : 250), above = one('Bottom bars', plan(!alone, on), 330);
  const parts = open === 'pile' ? [one('P1', levels, 470)] : open === 'pier' ? (byType && shown === 'VerticalBars' ? [one('Section A-A', pierSection(), 210), one('PR1', pierElevation(), 430)] : [one('PR1', pierElevation(), 430), one('Section A-A', pierSection(), 210)]) : byType ? [across, above] : [above, across];
  return [...all.filter((m) => !['table', 'pane', 'drawing'].includes(m.t)), { t: 'table', v: 1, page, tables: [shown], last: 0, lowest: -1000, id: shown, ...tables(alone)[shown] },
    { t: 'pane', v: 1, room: 'side', tab: 'drawing', choice: { label: names[open] + ' type', chosen: marks[open], items: [{ text: marks[open], error: null }], line: [] }, views: [], view: '', notes: [], none: null }, { t: 'drawing', v: 1, room: 'side', parts }];
}

// The top row names the element too, and a set's names stand over the row of types.
function finish({ name, second }) {
  const title = document.querySelector('.top-between').nextElementSibling;
  title.textContent = name + ' / ' + title.textContent;
  if (second) { const rows = document.querySelectorAll('.choice-items'), own = [...rows].find((row) => row.textContent.includes(second)), first = own.parentElement; own.style.margin = '0 0 8px'; first.insertBefore(own, first.firstChild); first.style.flexDirection = 'column'; first.style.alignItems = 'stretch'; }
}

const seen = {};
await browser(async ({ open, run, shot, later }) => {
  for (const theme of looks.length ? looks : ['clay.light', 'clay.dark']) for (const [name, spec] of Object.entries(wanted).filter(([name]) => !only.length || only.includes(name))) {
    const [page, shown] = spec, now = names[page.split('-')[0]], set = sets[page];
    await open(W, H, feed(theme, spec));
    await run(`(${arrows})(${JSON.stringify({ style: 'names', names: set.map(([, text]) => text.replace(/ \d+$/, '')), at: set.findIndex(([id]) => id === shown) })})`);
    await run(`(${finish})(${JSON.stringify({ name: now, second: page.endsWith('bars') ? set[1][1] : '' })})`);
    // One element open, and the project's own row, whose Settings the shape moves out.
    await run(`(() => { for (const row of document.querySelectorAll('.nav-row[data-level="2"]')) if ((row.getAttribute('aria-expanded') === 'true') !== ['${now}', 'Project'].includes(row.textContent)) row.click(); })()`);
    await later(150);
    await run(`(${reshape})(${JSON.stringify({ list: 'a', now })})`);
    await run('document.activeElement.blur()');
    await later(300);
    seen[name] = await run(says);
    writeFileSync(join(out, `${name}-${theme.replace('.', '-')}.png`), Buffer.from(await shot(), 'base64'));
  }
});
for (const [name, value] of Object.entries(seen)) console.log(name, JSON.stringify(value));
process.exit(0);
