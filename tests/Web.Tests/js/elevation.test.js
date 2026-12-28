import { equal, test } from './run.js';
import { box, shown } from './drawing.js';
import { elevation } from './elevation.data.js';

// PaneViewTests checks the exact message. Read the boxes after the page has fitted its SVG.
async function texts() {
  const page = await shown(elevation.parts[0].svg, 345, 300);
  const pane = box(page);
  equal(pane.clientWidth, 345);
  equal(pane.clientHeight, 300);
  return [...pane.querySelectorAll('text')];
}

test('The whole 50 character title fits', async () => {
  const lines = (await texts()).filter(t => /^W+$/.test(t.textContent));
  equal(lines.map(t => t.textContent).join(''), 'W'.repeat(50));
  for (const line of lines) {
    const r = line.getBoundingClientRect();
    equal(r.width > 0 && r.left >= 0 && r.right <= 345 && r.top >= 0 && r.bottom <= 300, true);
  }
});

test('The section letter clears both levels', async () => {
  const labels = await texts();
  const rect = text => labels.find(t => t.textContent === text).getBoundingClientRect();
  const a = rect('A');
  for (const level of ['0.00', '1.00']) {
    const b = rect(level);
    equal(a.height > 0 && b.height > 0 && (a.bottom <= b.top || a.top >= b.bottom || a.right <= b.left || a.left >= b.right), true);
  }
});
