// Takes the pictures of the arrangements into ../sheets.   usage: node shots.mjs [look ...]
import { mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { arrangements, arrows, browser, here, messages, project } from './window.mjs';

const data = project(500), out = join(here, '..', 'sheets'), looks = process.argv.slice(2);
mkdirSync(out, { recursive: true });
const big = [1100, 640, 320, 332], small = [600, 400, 0, 0];
const titles = { PileTypes: 'Pile types', Piles: 'Piles', PileCaps: 'Pile caps', Longitudinal: 'Longitudinal', Spiral: 'Spiral', Rings: 'Rings' };
// name, arrangement, page, size, drawing, the table in sight, arrows' style, the table with an issue
const wanted = [
  ['today', 'today', 'piles', big, 'plan'],
  ['names', 'one', 'geometry', big, 'plan', 'Piles', 'names'], ['title', 'one', 'geometry', big, 'plan', 'Piles', 'title'],
  ['names-first', 'one', 'geometry', big, 'elevation', 'PileTypes', 'names'], ['names-last', 'one', 'geometry', big, 'elevation', 'PileCaps', 'names'],
  ['names-issue', 'one', 'geometry', big, 'plan', 'Piles', 'names', 'PileCaps'], ['title-issue', 'one', 'geometry', big, 'plan', 'Piles', 'title', 'PileCaps'],
  ['today-600', 'today', 'piles', small], ['stack', 'b', 'geometry', big, 'elevation'],
  ['cage-together', 'one', 'cage', big, 'elevation'], ['cage-one', 'one', 'cage', big, 'elevation', 'Longitudinal', 'names'],
  ['names-600', 'one', 'geometry', small, null, 'Piles', 'names'], ['title-600', 'one', 'geometry', small, null, 'Piles', 'title'],
];
const seen = {};
await browser(async ({ open, run, shot, later }) => {
  for (const look of looks.length ? looks : ['clay.light', 'clay.dark']) for (const [name, of, page, [w, h, sidebar, pane], drawing, shown, style, issue] of wanted) {
    await open(w, h, messages(of, page, data, { sidebar, pane, look, drawing, shown, issue }));
    const all = arrangements[of].pages[page];
    if (style) await run(`(${arrows})(${JSON.stringify({ style, names: all.map((id) => titles[id]), at: all.indexOf(shown), issue })})`);
    await run('document.activeElement.blur()');
    await later(300);
    // The rows wholly in sight, for the page's numbers, and anything the new row cuts off.
    seen[name] = await run(`(() => { const card = document.querySelector('.tables').getBoundingClientRect(), row = document.querySelector('.choice-row')?.getBoundingClientRect(); return { rows: [...document.querySelectorAll('.table-grid')].map((grid) => { const box = grid.closest('.table-card, .table-box')?.getBoundingClientRect() ?? card; return [...grid.querySelectorAll('tbody tr')].filter((tr) => { const at = tr.getBoundingClientRect(); return at.height > 0 && at.bottom <= Math.min(card.bottom, box.bottom, innerHeight) + 1; }).length; }), top: Math.round(document.querySelector('.table-grid').getBoundingClientRect().top), row: row ? Math.round(row.height) : 0, cut: [...document.querySelectorAll('.choice-items')].some((each) => each.scrollWidth > each.clientWidth + 1), list: !!document.querySelector('.choice-items .dropdown:not([hidden])') }; })()`);
    if (name !== 'today-600') writeFileSync(join(out, `${name}-${look.replace('.', '-')}.png`), Buffer.from(await shot(), 'base64'));
  }
});
writeFileSync(join(here, 'measured', 'pictures.json'), JSON.stringify(seen, null, 1) + '\n');
console.log(JSON.stringify(seen));
process.exit(0);
