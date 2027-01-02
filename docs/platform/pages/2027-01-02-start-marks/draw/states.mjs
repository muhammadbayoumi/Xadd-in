import { pathToFileURL } from 'node:url';
import { marks } from './marks.mjs';
const { full } = await import(pathToFileURL(process.env.FRAME_DATA).href);
const button = (id, press, label, more) => ({ id, press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const recent = { RateX: ['Tower A bill', 'Road 12, lot 3', 'Fit-out, floor 2'], StationX: ['Bridge 4', 'Ramp C', 'Overpass 2'] };
const notice = 'Each project is saved as one .xlsx file. Anything else you add to that file is not kept.';
const widths = { t: 'widths', v: 1, sidebar: { width: 236, over: false, edge: { least: 216, most: 420 } }, pane: { width: 0, left: false, expanded: false, edge: null } };
const top = [button('new', 9, 'New', { glyph: 'plus' }), button('projects', 10, 'Projects', { glyph: 'archive', current: true })];
const base = { ...structuredClone(full), open: { project: '', page: 'start', tab: null }, tabs: [], status: [], sidePane: null, top };
const page = { state: 'content', main: null, more: [], export: null, banners: [], choice: null, projects: null, start: null };
const start = (name, mark, line) => [widths, { ...base, projects: [], recent: { title: 'Recent', rows: recent[name].map((n, at) => ({ id: n, name: n, tip: n, open: button('r' + at, 50 + at, n), remove: button('x' + at, 60 + at, 'Remove from list') })) },
  page: { ...page, title: name, start: { title: name, text: null, notice, choice: null, product: { mark: marks[mark], name, line }, actions: [button('open', 20, 'Open…', { menu: 20 }), button('add', 21, 'New project', { glyph: 'plus', emphasis: 'primary' })] } } }];
// The sidebar with a project of two products open: the mark at its smallest.
const open = (name, mark) => [widths, { ...base, projects: [['r1', 'Tower A', marks.rebarx], ['r2', recent[name][0], marks[mark]]].map(([id, title, m]) => ({ ...structuredClone(full.projects[0]), id, title, mark: m })),
  page: { ...page, title: 'Projects', start: { title: 'x', text: null, notice: null, choice: null, actions: [] } } }];
export const lines = { RateX: ['Rates and prices for bills of quantities', 'Prices for the items of a bill', 'Pricing, tenders and cost control'], StationX: ['Bridge geometry along a road', 'Stations, levels and coordinates of bridges'] };
export const choices = { RateX: ['tag', 'bill', 'calculator'], StationX: ['bridge', 'stations', 'route'] };
export const shots = [];
for (const [name, all] of Object.entries(choices)) for (const look of ['clay.light', 'clay.dark']) for (const m of all) shots.push([`mark-${m}-${look}`, look, start(name, m, lines[name][0])], [`side-${m}-${look}`, look, open(name, m)]);
for (const [name, all] of Object.entries(lines)) all.forEach((line, at) => shots.push([`line-${name}-${at + 1}`, 'clay.light', start(name, choices[name][0], line)]));
for (const look of ['clay.light', 'clay.dark']) shots.push([`side-small-${look}`, look, open('RateX', 'small')]);
