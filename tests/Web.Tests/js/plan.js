import { openPage } from './page.js';
import { box, say } from './drawing.js';

// A plan of piles as the window writes it (SceneSvg.cs): a millimetre a metre, each pile a ring, a dot and a name.
const px = 25.4 / 96;
const number = (value) => String(Math.round(value * 1000) / 1000);
const line = 'stroke="var(--drawing-annotation,var(--drawing-ink))" stroke-width="0.25"';
const fill = 'fill="var(--drawing-annotation,var(--drawing-ink))"';
const hidden = '{shown} of {all} names shown. Zoom in for the rest.';
export const entity = (name) => 'row:Piles/' + name;

function circle(x, y, r, attributes) {
  const k = r * 0.5523, at = (dx, dy) => number(x + dx) + ' ' + number(y + dy);
  return `<path${attributes} d="M${at(r, 0)}C${at(r, -k)} ${at(k, -r)} ${at(0, -r)}C${at(-k, -r)} ${at(-r, -k)} ${at(-r, 0)}` +
    `C${at(-r, k)} ${at(-k, r)} ${at(0, r)}C${at(k, r)} ${at(r, k)} ${at(r, 0)}Z"/>`;
}

export function plan(piles) {
  const pad = 5, left = Math.min(...piles.map((pile) => pile.x)) - pad, top = Math.min(...piles.map((pile) => pile.y)) - pad;
  const width = Math.max(...piles.map((pile) => pile.x)) + pad - left, height = Math.max(...piles.map((pile) => pile.y)) + pad - top;
  const group = (x, y, inside, short = '') => `<g data-anchor="${number(x)} ${number(y)}"${short}>${inside}</g>`;
  const text = (x, y, words, more = '') =>
    `<text${more} ${fill} x="${number(x)}" y="${number(y)}" font-size="2.778" textLength="${number(words.length * 5.5 * px)}" xml:space="preserve">${words}</text>`;
  let marks = '', names = '';
  for (const { name, type = 'P1', x, y } of piles) {
    const at = [x - left, y - top], named = ` data-entity="${entity(name)}"`;
    marks += group(...at, circle(...at, 9 * px, `${named} data-hit="1" ${line}`)) + group(...at, circle(...at, 1.5 * px, `${named} data-hit="1" ${fill}`));
    names += group(...at, text(at[0] + 12 * px, at[1] - 4 * px, `${name} · ${type}`, named), ` data-short="${name}"`);
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${number(width)} ${number(height)}" data-most="20000" data-at="${number(left)} ${number(top)}"` +
    ' fill="none" stroke-linecap="round" stroke-linejoin="round" font-family="Segoe UI">' +
    `<path ${line} stroke-dasharray="1.588 1.058" d="M0 ${number(height)}L${number(width)} ${number(height)}"/><path ${line} d="M0 ${number(height)}L0 0"/>` +
    group(width, height, text(width - 1.4, height + 3.5, 'E')) + group(0, 0, text(-3.1, 3, 'N')) + marks + names + '</svg>';
}

// So many piles, 25 in a row.
export const piles = (count) => Array.from({ length: count }, (_, i) =>
  ({ name: 'P-' + String(i + 1).padStart(3, '0'), x: 100 + 3.6 * (i % 25), y: 3.6 * Math.floor(i / 25) }));
// The same piles, with one that is changed. Far takes it out of all the others, so that the paper and every place on it are new.
export const change = (all, name, values) => all.map((pile) => (pile.name === name ? { ...pile, ...values } : pile));
export const far = (all, name, by = 20) => change(all, name, { x: 100 - by });

export const draw = (page, svg, caption = 'Plan') => say(page, caption, svg, hidden);
export const marked = (page, ...names) => page.say({ t: 'marked', v: 1, entities: names.map(entity) });

export async function shown(svg, ...names) {
  const page = await openPage(332, 300);
  page.say({ t: 'theme', v: 1, id: 'test', dark: false, contrast: false,
    values: { '--drawing-paper': 'white', '--drawing-ink': 'black', '--drawing-annotation': 'black', '--drawing-selection': 'blue' } });
  draw(page, svg);
  if (names.length) marked(page, ...names);
  return page;
}

// All that is drawn, in its order: what it is, its words, its place on the screen and its mark.
export const look = (page) => [...box(page).querySelectorAll('path, text')].filter((shape) => shape.getClientRects().length).map((shape) => {
  const { x, y, width, height } = shape.getBoundingClientRect(), layer = shape.closest('.mark')?.getAttribute('class') ?? '';
  return [layer, shape.dataset.entity, shape.textContent, ...[x, y, width, height].map((value) => value.toFixed(1))].join(' ');
}).concat(page.document.querySelector('.drawing-count').textContent);
