// Takes the pictures of the arrangements into ../sheets.   usage: node shots.mjs [look ...]
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { arrangements, browser, here, messages, project } from './window.mjs';

const data = project(500), out = join(here, '..', 'sheets'), looks = process.argv.slice(2);
mkdirSync(out, { recursive: true });
const count = { PileTypes: data.types.length, Piles: data.piles.length, PileCaps: data.caps.length };
const big = [1100, 640, 320, 332], small = [600, 400, 0, 0];
// name, arrangement, page, size, drawing, down to the last table
const wanted = [
  ['today', 'today', 'piles', big, 'plan'], ['a', 'a', 'geometry', big, 'elevation'], ['b', 'b', 'geometry', big, 'elevation'], ['c', 'c', 'piles', big, 'plan'],
  ['a-piles', 'a', 'geometry', big, 'plan', true], ['b-caps', 'b', 'geometry', big, 'elevation', true], ['reinforcement', 'a', 'cage', big, 'elevation'],
  ['a-600', 'a', 'geometry', small], ['b-600', 'b', 'geometry', small], ['c-600', 'c', 'piles', small],
];
await browser(async ({ open, run, shot, later, click }) => {
  for (const look of looks.length ? looks : ['clay.light', 'clay.dark']) for (const [name, of, page, [w, h, sidebar, pane], drawing, down] of wanted) {
    await open(w, h, messages(of, page, data, { sidebar, pane, look, drawing }));
    // The one thing the page does not have today: the count beside a table's name, in the sidebar's own style for counts.
    if (page === 'geometry') await run(`[...document.querySelectorAll('.table-caption')].forEach((caption, at) => { const said = document.createElement('span'); said.className = 'nav-count'; said.textContent = ${JSON.stringify((arrangements[of].pages.geometry).map((id) => String(count[id])))}[at]; said.style.margin = '0 0 0 8px'; said.style.fontWeight = 400; const words = document.createTreeWalker(caption, NodeFilter.SHOW_TEXT); while (words.nextNode()) if (/^Pile/.test(words.currentNode.data.trim())) { words.currentNode.after(said); break; } })`);
    if (down) {
      const last = arrangements[of].pages.geometry[2];
      await run(`say(${JSON.stringify({ t: 'go', v: 1, page, table: last, row: 1, column: last === 'Piles' ? 'Pile' : 'Cap' })})`);
      await later(150);
      await run(`(() => { const box = document.querySelector('.tables'); box.scrollTop = box.scrollHeight; })()`);
    }
    await later(250);
    writeFileSync(join(out, `${name}-${look.replace('.', '-')}.png`), Buffer.from(await shot(), 'base64'));
  }
});
process.exit(0);
