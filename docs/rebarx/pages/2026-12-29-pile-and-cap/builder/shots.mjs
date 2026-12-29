// Pictures of RebarX with two elements, Pile and Cap, into ../sheets.   usage: node shots.mjs [look ...]
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { arrows, browser, elevation, here, messages, project } from './window.mjs';
import { plan, section } from './cap.mjs';

const looks = process.argv.slice(2), out = join(here, '..', 'sheets');
mkdirSync(out, { recursive: true });
const column = (name, unit, side = 'right', kind = 'typed', more = {}) => ({ name, title: unit ? `${name} (${unit})` : name, side, kind, ...more });
const head = (add, columns, fixed) => ({ deletes: !fixed, keys: [0], copied: [], add: 'Add ' + add, newRow: 'New ' + add, empty: `No ${add}s yet.`, columns });
const rowsOf = (rows) => rows.map((row, index) => ({ id: index + 1, ...(Array.isArray(row) ? { texts: row } : row) }));
const said = (kind, words, ...at) => at.map((each) => ({ at: each, open: '', kind, says: words }));
const types = ['PC1', 'PC2', 'PC3'], data = project(48);
const caps = Array.from({ length: 12 }, (_, i) => ({ name: 'C' + (i + 1), type: types[i < 8 ? 0 : i < 11 ? 1 : 2], turn: i === 9 ? '90' : '0' }));
const thick = { PC1: '1500', PC2: '1200', PC3: '900' };

function tables(linked) {
  const count = (type) => String(caps.filter((cap) => cap.type === type).length);
  return {
    CapTypes: { id: 'CapTypes', head: head('cap type', [column('Type', '', 'left'), column('Length', 'mm'), column('Width', 'mm'), column('Thickness', 'mm'), column('Bottom cover', 'mm'), column('Cap count', '')]),
      rows: rowsOf([['PC1', '5100', '5100', '1500'], ['PC2', '3900', '1500', '1200'], ['PC3', '1800', '1800', '900']].map((row) => ({ texts: [...row, linked ? '100' : '75', linked ? count(row[0]) : { PC1: '8', PC2: '3', PC3: '1' }[row[0]]], more: [...said('inherited', linked ? 'On the pile heads' : 'No piles, so 75 mm', 4), ...(linked ? said('inherited', 'Counted from Pile caps', 5) : [])] }))) },
    PileCaps: { id: 'PileCaps', head: head('pile cap', [column('Cap', '', 'left'), column('Type', '', 'left', 'typed', { list: types }), column('Rotation', '°'), column('Thickness', 'mm')]),
      rows: rowsOf(caps.map((cap) => ({ texts: [cap.name, cap.type, cap.turn, thick[cap.type]], more: said('inherited', 'From Cap types', 3) }))) },
    CapBars: { id: 'CapBars', head: head('layer', [column('Layer', '', 'left'), column('Bar', 'mm'), column('Spacing', 'mm'), column('Ends', '', 'left', 'typed', { list: ['Bent', 'Straight'] }), column('Leg', 'mm')], true),
      rows: rowsOf([['Bottom, along length', '25', '150', 'Bent', '450'], ['Bottom, along width', '25', '150', 'Bent', '450'], ['Top, along length', '16', '200', 'Bent', '300'], ['Top, along width', '16', '200', 'Bent', '300'], ['Side bars', '16', '200', '', ''], ['Chairs', '16', '1000', '', '']]) },
    CapStarters: { id: 'CapStarters', head: head('column', [column('No.', '', 'left'), column('Length', 'mm'), column('Width', 'mm'), column('Count', ''), column('Bar', 'mm'), column('Projection', 'mm'), column('Ties', '')]), rows: rowsOf([['1', '900', '900', '16', '25', '1000', '3']]) },
    // The pile's own table. The first half stands under caps, the rest under none: a blank Cap is no warning.
    Piles: { id: 'Piles', head: head('pile', [column('Pile', '', 'left'), column('Type', '', 'left', 'typed', { list: ['P1', 'P2', 'P3'] }), column('Easting', 'm'), column('Northing', 'm'), column('Cut-off', 'm'), column('Toe', 'm'), column('Cap', '', 'left', 'typed', { list: caps.map((cap) => cap.name) })]),
      rows: rowsOf(data.piles.map((pile, i) => [pile.name, 'P1', (340.2 + 3.6 * (i % 2) + 9 * (Math.floor(i / 4) % 6)).toFixed(3), (118.45 + (i % 4 < 2 ? 3.6 : 0) + 9 * Math.floor(i / 24)).toFixed(3), '-2.50', '-20.50', i < 8 ? 'C' + (1 + Math.floor(i / 4)) : ''])) },
  };
}

const element = (id, title) => ({ group: 'rebarx', id, title, pages: [['geometry', 'Geometry', 'Input'], ['bars', 'Reinforcement', 'Input'], ['schedule', 'Bar schedule', 'Output'], ['drawing', 'Drawing', 'Output']].map(([page, words, part]) => ({ id: `${id}-${page}`, title: words, section: part, count: null })) });
const elements = [element('pile', 'Pile'), element('cap', 'Cap'), { group: 'rebarx', id: 'project', title: 'Project', pages: [{ id: 'settings', title: 'Settings', section: null, count: null }] }];
const sets = {
  'pile-geometry': [['PileTypes', 'Pile types 3'], ['Piles', 'Piles 48']],
  'cap-geometry': [['CapTypes', 'Cap types 3'], ['PileCaps', 'Pile caps 12']],
  'cap-bars': [['CapBars', 'Cap reinforcement'], ['CapStarters', 'Cap starters']],
};
// name: page, table in sight, drawing, linked to piles
const wanted = {
  'cap-types': ['cap-geometry', 'CapTypes', 'Bottom bars', true], 'pile-caps': ['cap-geometry', 'PileCaps', 'Bottom bars', true],
  'cap-bars': ['cap-bars', 'CapBars', 'Section A-A', true], 'cap-starters': ['cap-bars', 'CapStarters', 'Section A-A', true],
  'cap-alone': ['cap-geometry', 'CapTypes', 'both', false], 'piles': ['pile-geometry', 'Piles', 'pile', true],
};
const [W, H, SIDE, PANE] = [1180, 770, 232, 360];

function feed(look, [page, shown, drawing, linked]) {
  const [element, set] = [page.split('-')[0], sets[page].map(([id, words]) => [id, linked ? words : words.replace(/ 12$/, ' 0')])];
  const all = messages('one', 'geometry', data, { sidebar: SIDE, pane: PANE, look, drawing: 'elevation', shown: 'Piles' });
  const frame = all.find((m) => m.t === 'frame');
  frame.projects[0].elements = structuredClone(elements);
  frame.open.page = page;
  const byType = page === 'cap-bars';
  frame.page.choice = byType ? { label: 'Cap type', chosen: 'PC1', items: types.map((text) => ({ text, error: null })), line: ['PC1', '5100 × 5100 × 1500 mm', linked ? '4 piles' : ''].filter(Boolean).map((value) => ({ words: '', value, kind: 'typed', says: null })) }
    : { label: 'Table', chosen: set.find(([id]) => id === shown)[1], items: set.map(([, text]) => ({ text, error: null })), line: [] };
  const made = tables(linked)[shown], pile = drawing === 'pile', one = (caption, svg, height) => ({ caption, svg, height, hidden: '' });
  const parts = pile ? [one('P1', elevation, 470)] : drawing === 'both' ? [one('Bottom bars', plan(linked), 330), one('Section A-A', section(linked), 200)] : drawing === 'Bottom bars' ? [one('Bottom bars', plan(linked), 330), one('Section A-A', section(linked), 230)] : [one('Section A-A', section(linked), 230), one('Bottom bars', plan(linked), 330)];
  return [...all.filter((m) => !['table', 'pane', 'drawing'].includes(m.t)), { t: 'table', v: 1, page, tables: [made.id], last: 0, lowest: -1000, ...made },
    { t: 'pane', v: 1, room: 'side', tab: 'drawing', choice: { label: pile ? 'Pile type' : 'Cap type', chosen: pile ? 'P1' : 'PC1', items: (pile ? ['P1', 'P2', 'P3'] : types).map((text) => ({ text, error: null })), line: [] }, views: [], view: '', notes: [], none: null },
    { t: 'drawing', v: 1, room: 'side', parts }];
}

// The top row names the element too, which the page does not do yet; and a set's names stand over a page's own row of types.
function finish({ element, byType }) {
  const title = document.querySelector('.top-between')?.nextElementSibling;
  title.textContent = element + ' / ' + title.textContent;
  if (byType) { const rows = document.querySelectorAll('.choice-items'), own = [...rows].find((row) => row.textContent.includes('Cap starters')), first = own.parentElement; own.style.margin = '0 0 8px'; first.insertBefore(own, first.firstChild); first.style.flexDirection = 'column'; first.style.alignItems = 'stretch'; }
}

const seen = {};
await browser(async ({ open, run, shot, later }) => {
  for (const look of looks.length ? looks : ['clay.light', 'clay.dark']) for (const [name, spec] of Object.entries(wanted)) {
    const [page, shown, , linked] = spec, set = sets[page];
    await open(W, H, feed(look, spec));
    await run(`(() => { const row = document.querySelector('.nav-row[aria-expanded=false]'); if (row) row.click(); })()`);
    await later(150);
    await run(`(${arrows})(${JSON.stringify({ style: 'names', names: set.map(([, words]) => words.replace(/ \d+$/, '')), at: set.findIndex(([id]) => id === shown) })})`);
    await run(`(${finish})(${JSON.stringify({ element: page.startsWith('cap') ? 'Cap' : 'Pile', byType: page === 'cap-bars' })})`);
    await run('document.activeElement.blur()');
    await later(300);
    seen[name] = await run(`(() => { const nav = document.querySelector('.navigation'); return { title: document.querySelector('.top-between')?.parentElement.textContent, tree: [...document.querySelectorAll('.navigation .nav-row, .navigation .nav-heading')].map((row) => row.textContent), scrolls: nav.scrollHeight > nav.clientHeight + 1, rows: document.querySelectorAll('.table-grid tbody tr').length, cutText: [...document.querySelectorAll('.table-grid th, .table-grid td, .choice-items')].filter((each) => each.scrollWidth > each.clientWidth + 1).map((each) => each.textContent.slice(0, 30)), svg: (() => { const bad = []; for (const svg of document.querySelectorAll('svg[data-most]')) { const all = svg.getBoundingClientRect(), t = [...svg.querySelectorAll('text')].map((x) => [x.textContent, x.getBoundingClientRect()]); for (const [i, [a, p]] of t.entries()) { if (p.left < all.left - 1 || p.right > all.right + 1 || p.top < all.top - 1 || p.bottom > all.bottom + 1) bad.push(a + ' leaves'); for (const [c, q] of t.slice(i + 1)) if (p.left < q.right - 1 && q.left < p.right - 1 && p.top < q.bottom - 1 && q.top < p.bottom - 1) bad.push(a + ' over ' + c); } } return bad; })() }; })()`);
    writeFileSync(join(out, `${name}-${look.replace('.', '-')}.png`), Buffer.from(await shot(), 'base64'));
  }
});
for (const [name, value] of Object.entries(seen)) console.log(name, JSON.stringify(value));
process.exit(0);
