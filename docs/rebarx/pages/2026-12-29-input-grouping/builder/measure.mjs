// Measures the arrangements in the real page, with real wheel turns and keys.
// usage: node measure.mjs <piles> "<size>" <arrangement> [...]  writes measured/<piles>-<size>-<arrangements>.json
import { writeFileSync } from 'node:fs';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { browser, here, messages, project } from './window.mjs';

const sizes = { '1100 open': [1100, 640, 320, 332], '1100 closed': [1100, 640, 320, 0], '800 open': [800, 640, 0, 332], '600 closed': [600, 400, 0, 0] };
const found = {}, [, , piles, wanted, ...which] = process.argv;
await browser(async ({ open, run, key, wheel, click, later }) => {
  await run('1');
  const state = () => run(`(() => { const box = document.querySelector('.tables'), at = box.getBoundingClientRect();
    return { top: Math.round(box.scrollTop), most: box.scrollHeight - box.clientHeight, height: box.clientHeight, x: at.x + at.width / 2, y: at.y + at.height * 0.6,
      tables: [...box.querySelectorAll('.table')].map((each) => { const r = each.getBoundingClientRect(), card = each.querySelector('.table-card'), c = card.getBoundingClientRect();
        const head = card.querySelector('thead, [role=columnheader]').getBoundingClientRect();
        return { from: Math.round(r.top - at.top), height: Math.round(r.height), own: Math.round(card.scrollTop), ownMost: card.scrollHeight - card.clientHeight, seen: Math.max(0, Math.round(Math.min(c.bottom, at.bottom) - Math.max(c.top, at.top))), headSeen: head.top >= at.top - 1 && head.bottom <= at.bottom + 1 }; }),
      keys: [...box.querySelectorAll('.table')].findIndex((each) => each.contains(document.activeElement)) }; })()`);
  const count = +piles, name = wanted, [w, h, sidebar, pane] = sizes[name];
  for (const of of which) {
    const page = of === 'today' ? 'piles' : 'geometry', data = project(count), said = messages(of, page, data, { sidebar, pane, drawing: 'plan' });
    const times = []; for (let turn = 0; turn < 3; turn++) times.push(await open(w, h, said));
    const first = await state(), one = { ms: Math.round(times.sort((x, y) => x - y)[1]), first };
    if (of !== 'today') {
      // The wheel, with the pointer resting in the middle of the page, until the last table's head is in sight.
      let turns = 0, now = first;
      while (!(now.tables[2].headSeen && now.tables[2].seen >= 34 * 2) && turns < 400) { await wheel(first.x, first.y, 120); turns++; await later(35); now = await state(); }
      one.wheel = turns; one.after = now;
      // Tab from the first table's first cell to the last table.
      await open(w, h, said);
      await run(`document.querySelectorAll('.table')[0].querySelector('[tabindex="0"]').focus()`);
      let tabs = 0, reached = { 0: 0 };
      now = await state();
      while (now.keys !== 2 && tabs < 60) { await key('Tab'); tabs++; now = await state(); reached[now.keys] ??= tabs; }
      one.tab = { tabs, reached, end: now.keys };
    }
    found[`${count} · ${name} · ${of}`] = one;
  }
});
mkdirSync(join(here, 'measured'), { recursive: true });
writeFileSync(join(here, 'measured', `${piles}-${wanted.replace(' ', '-')}-${which.join('')}.json`), JSON.stringify(found, null, 1));
for (const [name, one] of Object.entries(found)) console.log(name, '|', one.ms, 'ms | room', one.first.height, '| scroll', one.first.most, '|', one.first.tables.map((t) => `${t.from}+${t.height} seen ${t.seen} own ${t.ownMost}`).join('; '), '| wheel', one.wheel, '| tab', JSON.stringify(one.tab));
process.exit(0);
