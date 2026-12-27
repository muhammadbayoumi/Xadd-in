import { mouse, until } from './run.js';
import { openPage } from './page.js';

export const SHEET = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 200" fill="none"><path d="M0 0H400" stroke="var(--drawing-a,var(--drawing-ink))" stroke-width="0.5"/></svg>';
export const box = (page) => page.document.querySelector('.drawing');
export const say = (page, caption, svg, hidden = '') => page.say({ t: 'drawing', v: 1, parts: [{ caption, svg, height: 0, hidden }] });

export async function shown(svg = SHEET, width = 832, height = 632) {
  const page = await openPage(width, height);
  page.turned = [];
  page.addEventListener('wheel', (event) => page.turned.push(event.defaultPrevented));
  say(page, 'P1', svg);
  return page;
}

export function near(actual, expected) {
  if (!(Math.abs(actual - expected) < 0.01)) throw new Error(`Got ${actual}, expected ${expected}`);
}

// Read the actual mapping to pixels, including the browser's fit inside the box.
export function sees(page, scale, left, top) {
  const { a, b, c, d, e, f } = box(page).querySelector('svg').getScreenCTM();
  near(a, scale);
  near(d, scale);
  near(b, 0);
  near(c, 0);
  near(-e / a, left);
  near(-f / a, top);
}

export async function wheel(page, notches, x, y, more = {}) {
  for (let i = 0; i < Math.abs(notches); i++) {
    const before = page.turned.length;
    await mouse('mouseWheel', x, y, { deltaX: 0, deltaY: -100 * Math.sign(notches), ...more });
    // Edge acknowledges the command before the page receives it.
    await until(() => page.turned.length > before);
  }
}

export async function drag(points, button = 'left') {
  const held = { button, buttons: button === 'left' ? 1 : 2 };
  await mouse('mouseMoved', ...points[0]);
  await mouse('mousePressed', ...points[0], { ...held, clickCount: 1 });
  for (const point of points.slice(1)) await mouse('mouseMoved', ...point, held);
  await mouse('mouseReleased', ...points.at(-1), { button, clickCount: 1 });
}

export async function resize(page, width, height) {
  const style = page.frameElement.style;
  style.width = `${width}px`;
  style.height = `${height}px`;
  // The browser stretches the old picture until the resize observer has run.
  await new Promise((resolve) => page.requestAnimationFrame(() => page.requestAnimationFrame(resolve)));
}
