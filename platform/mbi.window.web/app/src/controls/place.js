// Puts a box that stands in the browser's top layer beside an element or at a point, inside the window.

/** What is kept free between the box and the window's edges. Xadd-in issue 2103, rule 2. */
const EDGE = 8;

/**
 * @typedef {{ x: number, y: number }} Point
 * @typedef {object} Placing
 * @property {'under' | 'over'} [side] the side it prefers; under when not given
 * @property {'start' | 'end'} [line] the edges that line up; start when not given
 * @property {number} [gap] between the two; 4 from an element (the drawn frame, 2026-12-26) and 0 from a point
 * @property {number} [inset] how far in from the edge that lines up
 * @property {number | (() => number)} [width] the box's width; its own when not given
 * @property {number | (() => number)} [atLeast] the least width of the box
 */

/**
 * Places the box. When the side it prefers has no room and the other has, it takes the other; when neither has, the larger
 * one, and the box scrolls. data-side says which one it took.
 * @param {HTMLElement} box
 * @param {Element | Point} at
 * @param {Placing} [placing]
 */
export function place(box, at, placing = {}) {
  const { side = 'under', line = 'start', gap = at instanceof Element ? 4 : 0, inset = 0, width, atLeast } = placing;
  const from = at instanceof Element ? at.getBoundingClientRect() : new DOMRect(at.x, at.y, 0, 0);
  const { clientWidth, clientHeight } = box.ownerDocument.documentElement;
  const px = (/** @type {number | (() => number) | undefined} */ value) =>
    value === undefined ? '' : `${typeof value === 'function' ? value() : value}px`;
  box.style.width = px(width);
  box.style.minWidth = px(atLeast);
  box.style.maxHeight = '';
  // Not getBoundingClientRect: while the box slides in, that gives a place that is some pixels off.
  const high = box.offsetHeight;
  const room = { under: clientHeight - EDGE - from.bottom - gap, over: from.top - gap - EDGE };
  const other = side === 'under' ? 'over' : 'under';
  const taken = high <= room[side] ? side : high <= room[other] || room[other] > room[side] ? other : side;
  const seen = Math.min(high, Math.max(0, room[taken]));
  if (seen < high) box.style.maxHeight = `${seen}px`;
  // Read after the height, since a box that scrolls can be wider.
  const wide = box.offsetWidth;
  const left = line === 'start' ? from.left + inset : from.right - inset - wide;
  box.style.left = `${Math.max(EDGE, Math.min(left, clientWidth - EDGE - wide))}px`;
  box.style.top = `${taken === 'under' ? from.bottom + gap : from.top - gap - seen}px`;
  box.dataset.side = taken;
}
