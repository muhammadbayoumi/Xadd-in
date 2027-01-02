// The messages that the window's own page is sent in each picture. Every value is invented; the road is calculated here, so the drawing and the table agree.
import { full } from '../../../../tests/Web.Tests/js/frame.data.js';

const icon = (...shapes) => shapes.map(([tag, fields]) => ({ tag, fields }));
// A placeholder from Lucide ("route"): StationX has no mark in the window's icon list yet.
const mark = icon(['circle', { cx: '6', cy: '19', r: '3' }], ['path', { d: 'M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15' }], ['circle', { cx: '18', cy: '5', r: '3' }]);
const button = (id, press, label, more) => ({ id, press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const page = (id, title, section, count = null) => ({ id, title, section, count });
const project = (title, elements) => ({ id: 'p1', title, mark, menu: full.projects[0].menu, elements: [{ group: 'stationx', id: 'bridge', title: 'Bridge', pages: [
  // A page comes into the list when it is built.
  page('axis', 'Road axis', null, elements)] }] });

const top = (onProjects) => [button('new', 9, 'New', { glyph: 'plus', key: 'Ctrl+N' }), button('projects', 10, 'Projects', { glyph: 'archive', ...(onProjects ? { current: true } : {}) })];
const open = button('open', 20, 'Open…', { key: 'Ctrl+O' }), add = button('add', 21, 'New project', { glyph: 'plus' });
const notice = 'Each project is saved as one .xlsx file. Anything else you add to that file is not kept.';
const widths = (pane) => ({ t: 'widths', v: 1, sidebar: { width: 260, over: false, edge: { least: 216, most: 420 } }, pane: { width: pane, left: false, expanded: false, edge: pane ? { least: 332, most: 560 } : null } });
const status = (id, text, tone = 'neutral') => ({ id, text, tone, opensPage: null, opensTab: null, action: null });
const base = { ...structuredClone(full), back: full.back, forward: full.forward };

const projects = (fill) => [widths(0), { ...base, open: { project: '', page: 'projects', tab: null }, projects: [], top: top(true), tabs: [], status: [], sidePane: null,
  page: { state: 'content', title: 'Projects', main: null, more: [], export: null, banners: [], choice: null, start: null, projects: null, ...fill } }];

// The road: kind, length, radius at its start and end, and the side it turns to.
const road = [['Straight', 120], ['Clothoid', 60, Infinity, 300, 'Left'], ['Arc', 150, 300, 300, 'Left'], ['Clothoid', 60, 300, Infinity, 'Left'], ['Straight', 90]];
const start = { station: 0, east: 1000, north: 2000, azimuth: 60 };
function trace() {
  let heading = (90 - start.azimuth) * Math.PI / 180, e = start.east, n = start.north, station = start.station;
  return road.map(([kind, length, from = Infinity, to = Infinity, turn]) => {
    const sign = turn === 'Right' ? -1 : 1, points = [[e, n]], first = { station, e, n, heading }, steps = 400, ds = length / steps;
    for (let i = 0; i < steps; i++) {
      const k = sign * (1 / from + (1 / to - 1 / from) * (i + .5) / steps), middle = heading + k * ds / 2;
      e += Math.cos(middle) * ds; n += Math.sin(middle) * ds; heading += k * ds;
      if ((i + 1) % 20 === 0) points.push([e, n]);
    }
    station += length;
    return { kind, length, from, to, turn, points, first, last: { station, e, n, heading } };
  });
}
const parts = trace(), three = (value) => value.toFixed(3);
const end = parts.at(-1).last;

const column = (name, title, side, more) => ({ name, title, side, kind: 'typed', ...more });
const pageKey = '2:p1axis', tables = ['start', 'elements'];
const head = (caption, columns, more) => ({ caption, numbered: false, deletes: false, keys: [0], copied: columns.map(c => c.name), columns, ...more });
const startHead = head('Road start', [column('Station', 'Station (m)', 'right'), column('East', 'East (m)', 'right'), column('North', 'North (m)', 'right'), column('Azimuth', 'Azimuth (°)', 'right', { tip: 'Clockwise from north.' })]);
const elementsHead = head('Road elements', [column('No.', 'No.', 'left'), column('Type', 'Type', 'left', { list: ['Straight', 'Arc', 'Clothoid'] }), column('Length', 'Length (m)', 'right'),
  column('Start radius', 'Start radius (m)', 'right'), column('End radius', 'End radius (m)', 'right'), column('Turn', 'Turn', 'left', { list: ['Left', 'Right'] }),
  column('Start station', 'Start station (m)', 'right', { kind: 'derived', says: 'The start station and the lengths above this row.' })],
  { add: 'Add element', newRow: 'New element', empty: 'No road elements yet.', deletes: true, deleting: 'This row is already being deleted.' });
const table = (id, head, rows, cursor) => ({ t: 'table', v: 1, page: pageKey, tables, id, last: 0, lowest: 0, head, rows, ...(cursor ? { cursor } : {}) });
const radius = (value) => value === Infinity ? '' : three(value);

const axis = (title, count, tone) => ({ ...base, open: { project: 'p1', page: 'axis', tab: 'drawing' }, projects: [project(title, count)], top: top(false),
  tabs: [{ id: 'drawing', title: 'Drawing' }, { id: 'issues', title: 'Issues' }], status: tone,
  page: { state: 'content', main: null, more: [], export: null, banners: [], start: null, choice: null } });
const pane = (none) => ({ t: 'pane', v: 1, room: 'side', tab: 'drawing', choice: null, views: [], view: '', notes: [], none });

function plan() {
  const all = parts.flatMap(p => p.points), xs = all.map(p => p[0]), ys = all.map(p => p[1]), room = 90, least = Math.min(...xs), most = Math.max(...xs), high = Math.max(...ys), low = Math.min(...ys);
  const k = 62 / Math.max(most - least, (high - low) * .9), x = (e) => (14 + (e - least) * k).toFixed(3), y = (n) => (12 + (high - n) * k).toFixed(3), height = (24 + (high - low) * k).toFixed(3);
  const ink = 'var(--drawing-ink)', line = (i) => parts[i].points.map((p, j) => (j ? 'L' : 'M') + x(p[0]) + ' ' + y(p[1])).join('');
  const marks = [...parts.map(p => p.first), end].map(({ station, e, n, heading }) => {
    const a = [-Math.sin(heading), Math.cos(heading)], at = (d) => [x(e + a[0] * d / k), y(n + a[1] * d / k)], [x1, y1] = at(-1.4), [x2, y2] = at(1.4), [tx, ty] = at(-4);
    return `<path stroke="${ink}" stroke-width="0.2" d="M${x1} ${y1}L${x2} ${y2}"/><text x="${tx}" y="${+ty + 1}" text-anchor="${Number(tx) > 60 ? 'start' : 'middle'}" font-size="2.6" fill="${ink}">${three(station)}</text>`;
  }).join('');
  const lines = parts.map((_, i) => `<path data-entity="row:elements/${i + 1}" stroke="var(--drawing-structure,${ink})" stroke-width="0.5" d="${line(i)}"/>`).join('');
  const north = `<path stroke="${ink}" stroke-width="0.25" d="M7 14V5M5.4 7.6L7 5L8.6 7.6"/><text x="7" y="17.4" text-anchor="middle" font-size="2.8" fill="${ink}">N</text>`;
  return { t: 'drawing', v: 1, room: 'side', parts: [{ caption: 'Road plan', svg: `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${room} ${height}" data-most="1200" data-at="0 0" fill="none" stroke-linecap="round" stroke-linejoin="round" font-family="Segoe UI">${lines}${marks}${north}</svg>`, height: 0, hidden: '' }] };
}

export const states = {
  'a1-straight-to-work': [widths(360), axis('Project 1', null, [status('saved', 'Not saved yet')]),
    table('start', startHead, [{ id: 1, texts: ['', '', '', ''] }], { row: 1, column: 'Station' }), table('elements', elementsHead, []),
    pane('The road is drawn here as you type its start and its first element.')],
  'a2-after-typing': [widths(400), axis('Project 1', String(parts.length), [status('saved', 'Unsaved changes'), status('length', 'Road length ' + three(end.station) + ' m')]),
    table('start', startHead, [{ id: 1, texts: [three(start.station), three(start.east), three(start.north), three(start.azimuth)] }]),
    table('elements', elementsHead, parts.map((p, i) => ({ id: i + 1, texts: [String(i + 1), p.kind, three(p.length), radius(p.from), radius(p.to), p.turn ?? '', three(p.first.station)] })), { row: 3, column: 'Length' }),
    pane(null), plan(), { t: 'marked', v: 1, room: 'side', entities: ['row:elements/3'] }],
  'b-start-page': projects({ start: { title: 'Start or open a project', text: null, notice, actions: [open, { ...add, emphasis: 'primary' }], choice: null } }),
  'c-recent-projects': projects({ projects: { open, add, headers: ['Project', 'Product', 'File', 'Last saved'], rows: [
    ['River bridge', 'StationX', 'D:\\Work\\River bridge.xlsx', 'Today, 10:42'], ['Ramp 2', 'StationX', 'D:\\Work\\Ramp 2.xlsx', 'Yesterday, 16:05'], ['Valley crossing', 'StationX', 'D:\\Work\\Valley crossing.xlsx', '28 December 2026']]
    .map((cells, i) => ({ id: String(i), show: 30 + i, cells, close: button('forget', 40 + i, 'Remove from the list', { glyph: 'x' }) })) } }),
};
export const facts = { end, parts };
