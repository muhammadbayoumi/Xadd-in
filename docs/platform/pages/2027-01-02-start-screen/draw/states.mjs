import { pathToFileURL } from 'node:url';
const { full } = await import(pathToFileURL(process.env.FRAME_DATA).href);
const icon = (...shapes) => shapes.map(([tag, fields]) => ({ tag, fields }));
const p = d => ['path', { d }];
// RebarX's own mark (LucideIcons.cs:103). RateX's (tag) and StationX's (route) are stand-ins from Lucide: neither is chosen.
const marks = {
  rebarx: icon(p('M2 6.5h14.6'), p('M2 10.5h11.6'), p('M6.5 2v12.4'), p('M11 2v10.6'), p('M3 16Q5.4 13.8 7.6 14.8Q9 12 11.6 12.6Q12 9.4 14.4 9Q14.6 6 17.2 5.8Q17 4 18 3H21V21H3Z')),
  ratex: icon(p('M12.586 2.586A2 2 0 0 0 11.172 2H4a2 2 0 0 0-2 2v7.172a2 2 0 0 0 .586 1.414l8.704 8.704a2.426 2.426 0 0 0 3.42 0l6.58-6.58a2.426 2.426 0 0 0 0-3.42z'), ['circle', { cx: '7.5', cy: '7.5', r: '.5' }]),
  stationx: icon(['circle', { cx: '6', cy: '19', r: '3' }], p('M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15'), ['circle', { cx: '18', cy: '5', r: '3' }]),
};
const button = (id, press, label, more) => ({ id, press, label, glyph: null, emphasis: 'secondary', on: true, why: null, confirm: null, key: null, ...more });
const products = {
  rebarx: { name: 'RebarX', line: 'Reinforcement shop drawings of piles', recent: [['Tower A', 'D:\\Projects\\Tower A', 'Today, 10:42'], ['Ramp B', 'D:\\Projects\\Ramp B', '1 January'], ['Warehouse 7', 'D:\\Projects\\Warehouse 7', '28 December']] },
  ratex: { name: 'RateX', line: 'Prices for the items of a bill', recent: [['Tower A bill', 'D:\\Tenders\\2027', 'Today, 09:15'], ['Road 12, lot 3', 'D:\\Tenders\\2026', '30 December'], ['Fit-out, floor 2', 'D:\\Tenders\\2026', '27 December']], note: 'Newest price on this computer: 1 January 2027.' },
  stationx: { name: 'StationX', line: 'Bridge geometry along a road', recent: [['Bridge 4', 'D:\\Roads\\Bridge 4', 'Yesterday, 16:05'], ['Ramp C', 'D:\\Roads\\Ramp C', '29 December'], ['Overpass 2', 'D:\\Roads\\Overpass 2', '22 December']] },
};
const notice = 'Each project is saved as one .xlsx file. Anything else you add to that file is not kept.';
const widths = narrow => ({ t: 'widths', v: 1, sidebar: { width: narrow ? 0 : 236, over: false, edge: narrow ? null : { least: 216, most: 420 } }, pane: { width: 0, left: false, expanded: false, edge: null } });

// option: 1 one page with a place of the product's own; 2 the same page for all; 3 recent projects in the middle.
function start(id, option, { empty, typing, banners = [], narrow, others } = {}) {
  const it = products[id], add = button('add', 21, 'New project', { glyph: 'plus', emphasis: 'primary' }), box = option === 1 && id === 'ratex';
  const rows = empty ? [] : it.recent;
  const open = button('open', 20, 'Open…', { key: 'Ctrl+O', menu: 20 });
  const begin = box ? { hint: 'Type an item code or a few words', typed: typing, values: [{ id: 'place', name: 'Place', text: 'Egypt · EGP', texts: ['Egypt · EGP', 'Saudi Arabia · SAR'] }], button: add,
    ...(typing && { found: [['EXC-0001', 'Mechanical excavation and loading in ordinary soil'], ['EXC-0002', 'Common excavation excluding loading'], ['EXC-0005', 'Rock excavation']].map(([code, words]) => ({ code, words, more: 'm³' })) }) } : undefined;
  return [widths(narrow), { ...structuredClone(full), open: { project: '', page: 'start', tab: null }, tabs: [], status: [], sidePane: null,
    projects: others ? [{ ...structuredClone(full.projects[0]), id: 'r1', title: 'Tower A', mark: marks.rebarx }] : [],
    top: [button('new', 9, 'New', { glyph: 'plus', key: 'Ctrl+N' }), button('projects', 10, 'Projects', { glyph: 'archive', ...(!others && { current: true }) })],
    ...(option !== 3 && rows.length && { recent: { title: 'Recent', rows: rows.map(([name, place], at) => ({ id: name, name, tip: `${place}\\${name}.xlsx`, open: button('r' + at, 50 + at, name), remove: button('x' + at, 60 + at, 'Remove from list') })) } }),
    page: { state: 'content', title: it.name, main: null, more: [], export: null, banners, choice: null, projects: null,
      start: { title: it.name, text: null, notice, choice: null, actions: box ? [open] : [open, add], product: { mark: marks[id], name: it.name, line: it.line }, note: it.note, begin,
        ...(option === 3 && rows.length && { recent: { title: 'Recent', rows: rows.map(([name, place, when], at) => ({ id: name, name, place, when, open: button('r' + at, 50 + at, name) })) } }) } } }];
}
const gone = [{ id: 'gone', kind: 'warning', close: 70, text: "'Ramp B.xlsx' is not there any more. It was moved, renamed or deleted.", actions: [button('find', 71, 'Find file…'), button('drop', 72, 'Remove from list')] }];
const slow = [{ id: 'slow', kind: 'info', close: 73, text: "'Bridge 4.xlsx' takes long to open. You can go on meanwhile.", actions: [] }];
const shots = [];
for (const id of Object.keys(products)) {
  for (const option of [1, 2, 3]) for (const look of ['clay.light', 'clay.dark']) shots.push([`o${option}-${id}-${look}`, look, start(id, option)]);
  shots.push([`first-${id}`, 'clay.light', start(id, 1, { empty: true })], [`mbi-${id}`, 'mbi.light', start(id, 1)], [`mbid-${id}`, 'mbi.dark', start(id, 1)], [`small-${id}`, 'clay.light', start(id, 1, { narrow: true }), 600, 400]);
}
shots.push(['typing', 'clay.light', start('ratex', 1, { typing: 'exc' })], ['gone', 'clay.light', start('rebarx', 1, { banners: gone })], ['slow', 'clay.light', start('stationx', 1, { banners: slow })], ['others', 'clay.light', start('ratex', 1, { others: true })]);
export { shots };
for (const id of ['ratex']) shots.push(['contrast', 'contrast', start(id, 1)]);
