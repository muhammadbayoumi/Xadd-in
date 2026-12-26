// What the tests of the drawing share: a page that shows a drawing, what is seen of it, and a real mouse on it.
import { mouse, until } from './run.js';
import { openPage } from './page.js';

/** 400 mm by 200 mm. In a page of 832 by 632 its width decides the fit: 2 px a millimetre. */
export const SHEET = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 400 200" fill="none"><path d="M0 0H400" stroke="var(--drawing-a,var(--drawing-ink))" stroke-width="0.5"/></svg>';

export const box = page => page.document.querySelector('.drawing');
export const say = (page, caption, svg) => page.say({ t: 'drawing', v: 1, caption, svg });

/** Opens the page and shows a drawing. `page.turned` gets one entry for each wheel event: whether the page kept it for itself. */
export async function shown(svg = SHEET, width = 832, height = 632) {
  const page = await openPage(width, height);
  page.turned = [];
  page.addEventListener('wheel', e => page.turned.push(e.defaultPrevented));
  say(page, 'P1', svg);
  return page;
}

/** Fails unless two numbers are within a hundredth of each other. */
export function near(actual, expected) {
  if (!(Math.abs(actual - expected) < 0.01)) throw new Error(`got ${actual}, expected ${expected}`);
}

/** Fails unless the drawing has this scale, in CSS px a millimetre, and this millimetre at the page's top left corner. */
export function sees(page, scale, left, top) {
  const { a, b, d, e, f } = box(page).firstElementChild.getScreenCTM();
  [[a, scale], [d, scale], [b, 0], [-e / a, left], [-f / a, top]].forEach(pair => near(...pair));
}

/** Turns the wheel at a place: 3 is three notches up, -2 two down. */
export async function wheel(page, notches, x, y, more) {
  for (let left = Math.abs(notches); left > 0; left--) {
    const before = page.turned.length;
    await mouse('mouseWheel', x, y, { deltaX: 0, deltaY: -100 * Math.sign(notches), ...more });
    await until(() => page.turned.length > before);
  }
}

/** Gives the page another size, and waits until it has drawn itself in it. */
export async function resize(page, width, height) {
  page.frameElement.style.width = width + 'px';
  page.frameElement.style.height = height + 'px';
  for (let frame = 0; frame < 2; frame++) await new Promise(done => page.requestAnimationFrame(done));
}

/** Presses a button at the first place, moves over the others and lets it go at the last. */
export async function drag(points, button = 'left') {
  const held = { button, buttons: button === 'left' ? 1 : 2 };
  await mouse('mouseMoved', ...points[0]);
  await mouse('mousePressed', ...points[0], { ...held, clickCount: 1 });
  for (const point of points.slice(1)) await mouse('mouseMoved', ...point, held);
  await mouse('mouseReleased', ...points[points.length - 1], { button, clickCount: 1 });
}
