import { equal, test } from './run.js';
import { box, drag, resize } from './drawing.js';
import { openPage } from './page.js';

const px = 25.4 / 96;
const hidden = '{shown} of {all} names shown. Zoom in for the rest.';
const pen = document.createElement('canvas').getContext('2d');
pen.font = '10.5px "Segoe UI"';
pen.fontKerning = 'none';
const label = (x, y, text, name = '') =>
  `<g data-anchor="${x} ${y}"${name ? ` data-short="${name}"` : ''}><text x="${x + 12 * px}" y="${y - 4 * px}"
    ${name ? `data-entity="${name}"` : ''} font-size="${10.5 * px}" textLength="${pen.measureText(text).width * px}"
    fill="var(--drawing-annotation)">${text}</text></g>`;
const svg = (w, h, body) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" fill="none" font-family="Segoe UI">${body}</svg>`;

function grid(count) {
  const columns = count === 5 ? 3 : count === 24 ? 6 : count === 120 ? 12 : 25;
  const step = count <= 24 ? 36 : 24;
  const w = (columns - 1) * step, h = (Math.ceil(count / columns) - 1) * step;
  const pad = Math.max(w / 15, h / 9), r = 9 * px;
  let marks = `<path stroke="var(--drawing-annotation)" stroke-dasharray="1 1" stroke-width="${px}" d="M0 0V${h+2*pad}H${w+2*pad}"/>`;
  const edge = (x, y, letter) => `<g data-anchor="${x} ${y}"><text x="${x - 10 * px}" y="${y + 11 * px}"
    font-size="${10.5 * px}" textLength="${pen.measureText(letter).width * px}" fill="var(--drawing-annotation)">${letter}</text></g>`;
  let names = edge(0, 0, 'N') + edge(w + 2 * pad, h + 2 * pad, 'E');
  for (let i = 0; i < count; i++) {
    const x = pad + i % columns * step, y = pad + h - Math.floor(i / columns) * step;
    const name = count === 5 ? ['A-01','A-02','A-03','B-01','B-02'][i] : 'P' + (i + 1);
    const type = count === 5 ? [1,1,2,2,3][i] : 1;
    marks += `<g data-anchor="${x} ${y}"><path data-hit="1" data-entity="${name}" stroke="var(--drawing-annotation)"
      stroke-width="${1.9 * px}" d="M${x+r} ${y}a${r} ${r} 0 1 0 ${-2*r} 0a${r} ${r} 0 1 0 ${2*r} 0"/></g>`;
    marks += `<g data-anchor="${x} ${y}"><path data-hit="1" data-entity="${name}" fill="var(--drawing-annotation)"
      d="M${x + r/6} ${y}a${r/6} ${r/6} 0 1 0 ${-r/3} 0a${r/6} ${r/6} 0 1 0 ${r/3} 0"/></g>`;
    names += label(x, y, name + ' · P' + type, name);
  }
  return svg(w + 2 * pad, h + 2 * pad, marks + names);
}

async function plan(drawing) {
  const page = await openPage(332, 300);
  page.say({ t: 'theme', v: 1, id: 'test', dark: false, contrast: false,
    values: { '--drawing-paper': 'white', '--drawing-annotation': 'black', '--drawing-selection': 'blue' } });
  page.say({ t: 'drawing', v: 1, caption: 'Plan', svg: drawing, hidden });
  return page;
}

const visible = page => [...box(page).querySelectorAll('[data-short] text[data-entity]')].filter(t => t.getClientRects().length);
const status = page => page.document.querySelector('.drawing-count')?.textContent ?? '';
function zoom(page, factor) {
  const event = new page.WheelEvent('wheel', { ctrlKey: true, deltaY: -100 * Math.log(factor), clientX: 166, clientY: 150 });
  Object.defineProperty(event, 'wheelDeltaY', { value: 1000 });
  box(page).dispatchEvent(event);
}
async function choose(page) {
  const rect = box(page).querySelector('path[data-entity="P8"]').getBoundingClientRect();
  await drag([[rect.left, rect.top + rect.height / 2]]);
}

test('Short names together and the chosen one whole', async () => {
  const page = await plan(grid(24));
  equal(visible(page).map(t => t.textContent), Array.from({ length: 24 }, (_, i) => 'P' + (i + 1)));
  await choose(page);
  equal(visible(page).find(t => t.dataset.entity === 'P8').textContent, 'P8 · P1');
  equal(visible(page).length, 24);
  zoom(page, 1.5);
  equal(visible(page).filter(t => t.textContent.endsWith(' · P1')).length, 24);
});

test('The count follows zoom and choice but not pan', async () => {
  const page = await plan(grid(120));
  await choose(page);
  const shown = () => visible(page).map(t => t.textContent);
  const before = shown();
  equal(before, ['P8 · P1', ...Array.from({ length: 10 }, (_, i) => 'P' + 12 * (i + 1))]);
  const count = status(page);
  equal(box(page).querySelector('.mark [data-short] text').textContent, 'P8 · P1');
  await drag([[100, 100], [200, 100]]);
  equal(shown(), before);
  zoom(page, 3);
  equal([visible(page).length, status(page)], [120, '']);
  zoom(page, 3.5 / 3);
  equal(shown().filter(t => t.endsWith(' · P1')).length, 120);
  equal(count, '11 of 120 names shown. Zoom in for the rest.');
});

test('A plan sent to a closed pane finds its room', async () => {
  const page = await plan(grid(5));
  const pane = page.document.querySelector('.body');
  pane.style.display = 'none';
  page.say({ t: 'drawing', v: 1, caption: 'Other', svg: grid(120), hidden });
  pane.style.display = '';
  await resize(page, 332, 300);
  equal(status(page), '10 of 120 names shown. Zoom in for the rest.');
});

test('First wins unless the second is chosen', async () => {
  const page = await plan(svg(60, 40, label(20, 20, 'First', 'A') + label(20, 20, 'Second', 'B') +
    '<path data-entity="B" stroke="black" d="M28 20H32"/>'));
  equal(visible(page).map(t => t.textContent), ['A']);
  await drag([[166, 150]]);
  equal(visible(page).map(t => t.textContent), ['Second']);
});

test('Fixed words take precedence', async () => {
  const page = await plan(svg(60, 40, label(20, 20, 'First', 'A') + label(20, 20, 'N')));
  equal(visible(page).length, 0);
  equal(status(page), '0 of 1 names shown. Zoom in for the rest.');
});

test('The five names keep their types at both fits', async () => {
  const page = await plan(grid(5));
  for (const width of [332, 380]) {
    await resize(page, width, width === 332 ? 300 : 260);
    equal(visible(page).filter(t => t.textContent.includes(' · ')).length, 5);
    equal(status(page), '');
  }
});

test('A notch on 500 marks takes under 50 ms', async () => {
  const page = await plan(grid(500));
  const start = performance.now();
  zoom(page, 1.2);
  const elapsed = performance.now() - start;
  if (elapsed >= 50) throw new Error(`A notch took ${elapsed} ms`);
  equal(visible(page).length < 500, true);
});
