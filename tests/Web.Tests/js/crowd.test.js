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
const ring = (x, y, r = 9) => `<g data-anchor="${x} ${y}"><path stroke="black" stroke-width="${1.9 * px}"
  d="M${x + r * px} ${y}a${r * px} ${r * px} 0 1 0 ${-2 * r * px} 0a${r * px} ${r * px} 0 1 0 ${2 * r * px} 0"/></g>`;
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
  const wide = visible(page)[0].getBoundingClientRect().width, own = pen.measureText('P1').width;
  if (Math.abs(wide - own) > 0.5) throw new Error(`P1 is ${wide} px wide, not ${own}`);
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
  // The band is under all the letters. A letter's own band would cut the letter before it.
  const [band, ink] = ['halo', 'ink'].map(layer => box(page).querySelector(`.mark.${layer} [data-short] text`));
  equal([band.textContent, ink.textContent], ['P8 · P1', 'P8 · P1']);
  equal([page.getComputedStyle(band).stroke, page.getComputedStyle(band).fill], ['rgb(255, 255, 255)', 'rgb(255, 255, 255)']);
  equal(Math.round(parseFloat(page.getComputedStyle(band).strokeWidth) * band.getScreenCTM().a), 4);
  equal(page.getComputedStyle(ink).stroke, 'none');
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

test('A name keeps clear of a mark, which is round', async () => {
  const page = await plan(grid(5));
  // The mark stands dx, dy px from the name's right end and the middle of its height. A drawing 60 mm wide is at 5 px a mm.
  const shows = (text, dx, dy) => {
    const across = 12 + pen.measureText(text).width + dx, down = -8.35 + dy;
    page.say({ t: 'drawing', v: 1, caption: text + dx + dy, hidden, svg: svg(60, 40, ring(20 + across / 5, 20 + down / 5) + label(20, 20, text, text)) });
    return visible(page).length;
  };
  equal([shows('AB', 9.9, 0), shows('AB', 10, 0)], [0, 1]); // 9 px and half its line of 1.9.
  equal(shows('AB', 8, -15), 1); // Its square meets the name's corner, and it does not.
  equal(shows('A long name goes on', 0, 0), 0); // Into the next cell of 80 px.
  page.say({ t: 'drawing', v: 1, caption: 'Own', hidden, svg: svg(60, 40, ring(20, 20, 14) + label(20, 20, 'AB', 'AB')) });
  equal(visible(page).length, 1);
});

test('Two names at one place both show whole', async () => {
  // As SitePlan writes them: the second line begins where the first one ends.
  const name = (y, text, short) => `<g data-anchor="3.874 32.931" data-short="${short}"><text x="7.049" y="${y}" data-entity="${short}"
    font-size="2.778" textLength="11.076" fill="black">${text}</text></g>`;
  const page = await plan(svg(60, 40, name(31.873, 'A-01 · P1', 'A-01') + name(35.568, 'A-04 · P1', 'A-04')));
  equal(visible(page).map(t => t.textContent), ['A-01 · P1', 'A-04 · P1']);
});

test('A label too small to draw takes no room', async () => {
  const small = '<g data-anchor="20 20"><text x="23" y="19" font-size="1" textLength="5" fill="black">small</text></g>';
  const page = await plan(svg(60, 40, small + label(20, 20, 'First', 'A')));
  equal(visible(page).map(t => t.textContent), ['First']);
});

test('No name is hidden where nothing can say so', async () => {
  const page = await plan(grid(5));
  page.say({ t: 'drawing', v: 1, caption: 'Silent', svg: svg(60, 40, label(20, 20, 'First', 'A') + label(20, 20, 'Second', 'B')) });
  equal([visible(page).length, status(page)], [2, '']);
});

test('The line belongs to its drawing', async () => {
  const page = await plan(grid(120));
  const line = page.document.querySelector('.drawing-count');
  equal([line.getAttribute('role'), line.getClientRects().length, line.textContent !== ''], ['status', 1, true]);
  page.say({ t: 'words', v: 1, text: 'Reading' });
  equal(line.getClientRects().length, 0);
  page.say({ t: 'drawing', v: 1, caption: 'Elevation', svg: svg(60, 40, '<path stroke="black" d="M0 0H60"/>') });
  equal(status(page), '');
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
