import { Grid } from '../grid.js';

// RebarX's Piles table, for the test. The columns are the product's (modules/rebarx, PileRow).
const columns = [
  { title: 'Pile', width: 110 }, { title: 'Type', width: 80 },
  { title: 'X (m)', number: true, width: 100 }, { title: 'Y (m)', number: true, width: 100 },
  { title: 'Cut-off (m)', number: true }, { title: 'Toe (m)', number: true },
  { title: 'On key plan', width: 90 }, { title: 'Cap', width: 110 }, { title: 'Platform (m)', number: true, width: 100 },
];

export default {
  title: 'RebarX',
  start(shell) {
    let projects = [], active = null, grid = null;
    const project = () => projects.find(p => p.id === active);
    const command = name => { grid.finish(true); shell.post({ t: 'command', name, project: active }); };
    const el = document.createElement('div');
    shell.content.replaceChildren(el);
    grid = new Grid(el, {
      columns,
      onChange: rows => { project().rows = rows; shell.post({ t: 'rows', project: active, rows }); count(); },
      onState: s => shell.post({ t: 'state', project: active, ...s }),
      onPaste: () => shell.post({ t: 'paste' }),
    });
    shell.on('exact', m => grid.exact(m.cells));
    const count = () => shell.status(`Piles: ${project().rows.length} rows`);
    const select = id => {
      if (id !== active) { if (active) grid.finish(true); active = id; grid.r = grid.c = 0; }
      grid.load(project().rows); side(); count();
      shell.notice(project().closed ? 'This project’s workbook is closed in Excel. You can keep working here, save it, or open it in Excel again.' : '');
    };
    const side = () => shell.side([{ title: 'Projects', items: projects.map(p => ({
      id: 'project-' + p.id, text: p.name, current: p.id === active, note: p.closed ? 'Workbook closed' : p.open ? 'Open in Excel' : p.path ? 'Saved file' : 'Not saved yet',
      run: () => { grid.finish(true); shell.post({ t: 'command', name: 'select', project: p.id }); select(p.id); } })) }]);
    shell.actions([
      { id: 'new', text: 'New project', run: () => command('new') },
      { id: 'save', text: 'Save', run: () => command('save') },
      { id: 'excel', text: 'Open in Excel', primary: true, run: () => command('excel') },
    ]);
    // The host sends everything it holds when the window opens, returns from Excel, or reloads after a crash.
    shell.on('projects', m => {
      projects = m.projects;
      select(m.active);
      if (m.pending) { grid.move(m.pending.r, m.pending.c); grid.begin('edit', m.pending.value); }
      requestAnimationFrame(() => requestAnimationFrame(() => { grid.input.focus(); shell.rects(); shell.post({ t: 'usable', rows: project().rows.length, stamp: m.stamp }); }));
    });
    // Same data, new labels: for example after a save, or when a workbook closes behind the window.
    shell.on('labels', m => { for (const l of m.projects) Object.assign(projects.find(p => p.id === l.id) || {}, l); side(); shell.notice(project()?.closed ? 'This project’s workbook is closed in Excel. You can keep working here, save it, or open it in Excel again.' : ''); });
    addEventListener('keydown', e => { if (e.ctrlKey && e.code === 'KeyS') { e.preventDefault(); if (!e.repeat) command('save'); } });
  },
};
