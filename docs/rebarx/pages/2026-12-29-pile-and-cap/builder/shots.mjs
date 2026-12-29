// Pictures of RebarX with two elements, Pile and Cap, into ../sheets.   usage: node shots.mjs [look ...]
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { arrows, browser, elevation, here, messages, project } from './window.mjs';
import { plan, section } from './cap.mjs';

const asked = process.argv.slice(2), looks = asked.filter((each) => each.startsWith('clay.')), only = asked.filter((each) => !each.startsWith('clay.')), out = join(here, '..', 'sheets');
mkdirSync(out, { recursive: true });
export const column = (name, unit, side = 'right', kind = 'typed', more = {}) => ({ name, title: unit ? `${name} (${unit})` : name, side, kind, ...more });
export const head = (add, columns, fixed) => ({ deletes: !fixed, keys: [0], copied: [], add: 'Add ' + add, newRow: 'New ' + add, empty: `No ${add}s yet.`, columns });
export const rowsOf = (rows) => rows.map((row, index) => ({ id: index + 1, ...(Array.isArray(row) ? { texts: row } : row) }));
export const said = (kind, words, ...at) => at.map((each) => ({ at: each, open: '', kind, says: words }));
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

export const element = (id, title) => ({ group: 'rebarx', id, title, pages: [['geometry', 'Geometry', 'Input'], ['bars', 'Reinforcement', 'Input'], ['schedule', 'Bar schedule', 'Output'], ['drawing', 'Drawing', 'Output']].map(([page, words, part]) => ({ id: `${id}-${page}`, title: words, section: part, count: null })) });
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
  // The owner did not like the list as it stood, and more elements will come: three shapes of it, each with one element, two and six.
  ...Object.fromEntries(['a', 'b', 'c'].flatMap((list) => ['one', 'two', 'many'].map((many) => [`list-${list}-${many}`, many === 'one' ? ['pile-geometry', 'Piles', 'pile', true, list, many] : ['cap-geometry', 'CapTypes', 'Bottom bars', true, list, many]]))),
  'cap-alone': ['cap-geometry', 'CapTypes', 'both', false], 'piles': ['pile-geometry', 'Piles', 'pile', true],
};
const [W, H, SIDE, PANE] = [1180, 770, 232, 360];

function feed(look, [page, shown, drawing, linked, list, many]) {
  const [open, set] = [page.split('-')[0], sets[page].map(([id, words]) => [id, linked ? words : words.replace(/ 12$/, ' 0')])];
  const all = messages('one', 'geometry', data, { sidebar: SIDE, pane: PANE, look, drawing: 'elevation', shown: 'Piles' });
  const frame = all.find((m) => m.t === 'frame');
  frame.projects[0].elements = structuredClone(elements);
  if (list) {
    // Only the elements that the project has. Beam, Slab and Wall are examples: the owner named the column, "and other elements".
    const more = many === 'many' ? [['column', 'Column'], ['beam', 'Beam'], ['slab', 'Slab'], ['wall', 'Wall']].map((each) => element(...each)) : [];
    frame.projects[0].elements = structuredClone([elements[0], ...(many === 'one' ? [] : [elements[1]]), ...more, elements[2]]);
    for (const each of frame.projects[0].elements) for (const row of each.pages) row.section = null;
  }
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

// The list in another shape. a: only the element in use is open. b: the element is chosen from a menu, over one list. c: the elements alone, their pages over the page.
export function reshape({ list, now }) {
  // A copy that keeps its look away from the place its styles are written for.
  const asDrawn = (node) => { const copy = node.cloneNode(true), look = getComputedStyle(node); for (const name of look) if (!/^(inset|top|left|right|bottom|perspective|transform|transition|animation)/.test(name)) copy.style.setProperty(name, look.getPropertyValue(name)); return copy; };
  const group = document.querySelector('[data-project] > [role=group]'), parts = [...group.children], project = parts.pop(), fold = (part) => part.querySelector('.nav-row');
  const settings = project.querySelector('[data-level="3"]'), gap = document.createElement('div'), add = settings.cloneNode(true);
  gap.className = 'nav-gap'; settings.dataset.level = add.dataset.level = '2'; add.textContent = '+ Add element';
  add.style.color = 'var(--color-muted-foreground)';
  project.replaceChildren(...(list === 'b' ? [] : [add]), gap, settings);
  const mine = parts.find((part) => fold(part).textContent === now);
  if (list === 'b') {
    for (const part of parts) if (part !== mine) part.remove();
    const row = fold(mine);
    row.style.cssText = 'margin: 2px 0 8px 27px; padding-left: 7px; width: calc(100% - 27px); border: 1px solid var(--color-border-control, var(--color-border));';
    row.querySelector('.nav-chevron').style.marginLeft = 'auto';
    for (const each of mine.querySelectorAll('[data-level="3"]')) each.dataset.level = '2';
  }
  if (list === 'c') {
    for (const part of parts) { fold(part).querySelector('.nav-chevron').remove(); fold(part).removeAttribute('aria-expanded'); part.replaceChildren(part.querySelector('.nav-fold')); }
    fold(mine).setAttribute('aria-current', 'page');
    const from = document.querySelector('[role=tablist]'), tabs = asDrawn(from), names = ['Geometry', 'Reinforcement', 'Bar schedule', 'Drawing'];
    tabs.replaceChildren(...[...from.querySelectorAll('[role=tab]')].map((tab, at) => { const each = asDrawn(tab); each.textContent = names[at]; each.style.width = 'auto'; each.style.inlineSize = 'auto'; return each; }));
    Object.assign(tabs.style, { boxSizing: 'border-box', width: '100%', maxWidth: 'none', flex: 'none', padding: '8px 10px', gap: '4px', borderBottom: `1px solid ${getComputedStyle(document.querySelector('.nav-foot')).borderTopColor}` });
    document.querySelector('.page-body').prepend(tabs);
  }
}

// What a picture's page says of itself: its list, what is cut, and the drawings' words that overlap or leave.
export const look = `(() => { const nav = document.querySelector('.navigation'); return { title: document.querySelector('.top-between')?.parentElement.textContent, tree: [...document.querySelectorAll('.navigation .nav-row, .navigation .nav-heading')].map((row) => row.textContent), scrolls: nav.scrollHeight > nav.clientHeight + 1, rows: document.querySelectorAll('.table-grid tbody tr').length, cutText: [...document.querySelectorAll('.table-grid th, .table-grid td, .choice-items')].filter((each) => each.scrollWidth > each.clientWidth + 1).map((each) => each.textContent.slice(0, 30)), svg: (() => { const bad = []; for (const svg of document.querySelectorAll('svg[data-most]')) { const all = svg.getBoundingClientRect(), t = [...svg.querySelectorAll('text')].map((x) => [x.textContent, x.getBoundingClientRect()]); for (const [i, [a, p]] of t.entries()) { if (p.left < all.left - 1 || p.right > all.right + 1 || p.top < all.top - 1 || p.bottom > all.bottom + 1) bad.push(a + ' leaves'); for (const [c, q] of t.slice(i + 1)) if (p.left < q.right - 1 && q.left < p.right - 1 && p.top < q.bottom - 1 && q.top < p.bottom - 1) bad.push(a + ' over ' + c); } } return bad; })() }; })()`;

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const seen = {};
  await browser(async ({ open, run, shot, later }) => {
    for (const theme of looks.length ? looks : ['clay.light', 'clay.dark']) for (const [name, spec] of Object.entries(wanted).filter(([name]) => !only.length || only.includes(name))) {
      const [page, shown, , linked, list] = spec, now = page.startsWith('cap') ? 'Cap' : 'Pile', set = sets[page];
      await open(W, H, feed(theme, spec));
      await run(`(() => { const row = document.querySelector('.nav-row[aria-expanded=false]'); if (row) row.click(); })()`);
      await later(150);
      await run(`(${arrows})(${JSON.stringify({ style: 'names', names: set.map(([, words]) => words.replace(/ \d+$/, '')), at: set.findIndex(([id]) => id === shown) })})`);
      await run(`(${finish})(${JSON.stringify({ element: page.startsWith('cap') ? 'Cap' : 'Pile', byType: page === 'cap-bars' })})`);
      if (list) await run(`(() => { for (const row of document.querySelectorAll('.nav-row[data-level="2"]')) if (!['${now}', 'Project'].includes(row.textContent)) row.click(); })()`);
      if (list) { await later(150); await run(`(${reshape})(${JSON.stringify({ list, now })})`); }
      if (list === 'c') await run(`document.querySelector('.top-between').nextElementSibling.textContent = '${now}'`);
      await run('document.activeElement.blur()');
      await later(300);
      seen[name] = await run(look);
      writeFileSync(join(out, `${name}-${theme.replace('.', '-')}.png`), Buffer.from(await shot(), 'base64'));
    }
  });
  for (const [name, value] of Object.entries(seen)) console.log(name, JSON.stringify(value));
  process.exit(0);
}
