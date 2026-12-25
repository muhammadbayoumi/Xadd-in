import { Grid } from '../grid.js';

// A made-up product in the same shell: a paint calculator. It shares the shell and the table, and nothing else.
export default {
  title: 'Paint planner (sample)',
  start(shell) {
    const pages = {
      rooms: () => {
        const el = document.createElement('div');
        shell.content.replaceChildren(el);
        const grid = new Grid(el, { columns: [{ title: 'Room', width: 160 }, { title: 'Wall area (m²)', number: true, width: 120 }, { title: 'Colour', width: 140 }], onChange: rows => { data = rows; }, onState: s => shell.post({ t: 'state', ...s }) });
        grid.load(data);
      },
      paint: () => {
        const area = data.reduce((s, r) => s + (Number(r[1]) || 0), 0);
        const f = document.createElement('div'); f.className = 'fields';
        const add = (label, node) => { const l = document.createElement('label'); l.textContent = label; f.append(l, node); };
        const cover = document.createElement('input'); cover.value = '10'; cover.dataset.test = 'cover';
        const out = document.createElement('output');
        const calc = () => { out.textContent = (area / (Number(cover.value) || 1)).toFixed(1) + ' litres'; };
        cover.oninput = calc; add('Coverage (m² per litre)', cover); add('Paint for ' + area + ' m²', out); calc();
        shell.content.replaceChildren(f);
      },
    };
    let data = [['Kitchen', '42', 'White'], ['Hall', '68.5', 'Sand'], ['غرفة المعيشة', '75', 'Green']], current;
    const open = id => {
      current = id; pages[id]();
      shell.side([{ title: 'House', items: [['rooms', 'Rooms'], ['paint', 'Paint needed']].map(([p, text]) => ({ id: 'page-' + p, text, current: p === current, run: () => open(p) })) }]);
      shell.status('Sample product. Nothing here is saved.');
    };
    shell.actions([]);
    open('rooms');
    requestAnimationFrame(() => shell.post({ t: 'usable', rows: data.length }));
  },
};
