// Puts a box that stands in the browser's top layer beside an element or at a point, inside the window, and says when it has to
// close. What the keys do and where the focus goes are the caller's.

/** What is kept free between the box and the window's edges. Xadd-in issue 2103, rule 2. */
const EDGE = 8;

/**
 * @typedef {{ x: number, y: number }} Point
 * @typedef {object} Placing
 * @property {'under' | 'over'} [side] the side it prefers; under when not given
 * @property {'start' | 'centre' | 'end'} [line] the edges that line up, or the middles; start when not given
 * @property {number} [gap] between the two; 4 from an element (the drawn frame, 2026-12-26) and 0 from a point
 * @property {number} [inset] how far in from the edge that lines up
 * @property {number | (() => number)} [width] the box's width; its own when not given
 * @property {number | (() => number)} [atLeast] the least width of the box
 * @property {Element} [beside] what the box stands beside when there is room, such as the menu round a row: after it, else
 *   before it, level with the element it is placed at
 */

/**
 * Places the box. When the side it prefers has no room and the other has, it takes the other; when neither has, the larger
 * one, and the box scrolls. data-side says which one it took.
 * @param {HTMLElement} box
 * @param {Element | Point} at
 * @param {Placing} [placing]
 */
export function place(box, at, placing = {}) {
  const { side = 'under', line = 'start', gap = at instanceof Element ? 4 : 0, inset = 0, width, atLeast, beside } = placing;
  const { clientWidth, clientHeight } = box.ownerDocument.documentElement;
  // Keep a point inside both margins before measuring the room above and below it.
  const from = at instanceof Element ? at.getBoundingClientRect()
    : new DOMRect(at.x, Math.max(EDGE, Math.min(at.y, clientHeight - EDGE)), 0, 0);
  // Sliding in moves a box but keeps its size, so the exact width can be read. offsetWidth rounds it.
  const wideNow = () => box.getBoundingClientRect().width;
  const px = (/** @type {number | (() => number) | undefined} */ value) =>
    value === undefined ? '' : `${typeof value === 'function' ? value() : value}px`;
  box.style.width = px(width);
  box.style.minWidth = px(atLeast);
  box.style.maxHeight = '';
  // Not getBoundingClientRect: while the box slides in, that gives a place that is some pixels off.
  const high = box.offsetHeight;
  if (beside) {
    const round = beside.getBoundingClientRect(), after = round.right + gap, before = round.left - gap - wideNow();
    const level = Math.min(from.top + (from.height - high) / 2, clientHeight - EDGE - high);
    const goesAfter = after + wideNow() <= clientWidth - EDGE;
    if (goesAfter || before >= EDGE) {
      box.style.left = `${goesAfter ? after : before}px`;
      box.style.top = `${Math.max(EDGE, level)}px`;
      box.dataset.side = goesAfter ? 'after' : 'before';
      return;
    }
  }
  const room = { under: clientHeight - EDGE - from.bottom - gap, over: from.top - gap - EDGE };
  const other = side === 'under' ? 'over' : 'under';
  const taken = high <= room[side] ? side : high <= room[other] || room[other] > room[side] ? other : side;
  const seen = Math.min(high, Math.max(0, room[taken]));
  if (seen < high) box.style.maxHeight = `${seen}px`;
  // Read after the height, since a box that scrolls can be wider.
  const wide = wideNow();
  const left = line === 'start' ? from.left + inset : line === 'end' ? from.right - inset - wide : from.left + (from.width - wide) / 2;
  box.style.left = `${Math.max(EDGE, Math.min(left, clientWidth - EDGE - wide))}px`;
  box.style.top = `${taken === 'under' ? from.bottom + gap : from.top - gap - seen}px`;
  box.dataset.side = taken;
}

/**
 * Calls leave when an open box has to close: a press outside it and what it stands at, a scroll outside it, a new size of the
 * window, the window losing the keyboard, or either of the two leaving the page. The caller closes the box, and calls the
 * function this gives, which stops the watching.
 * @param {HTMLElement} box
 * @param {Element | Point} at
 * @param {(event?: Event) => void} leave the press, for a caller that wants to stop what the browser does with it
 * @param {Element | Point} [by] what a box at a point was opened for: a scroll of it from before the box closes nothing
 * @returns {() => void}
 */
export function watchToClose(box, at, leave, by = at) {
  const page = box.ownerDocument, view = page.defaultView, ending = new AbortController(), { signal } = ending;
  /** @param {Event} event @param {boolean} [alsoAt] */
  const inside = ({ target }, alsoAt = false) => target instanceof Node && (box.contains(target) || (alsoAt && at instanceof Element && at.contains(target)));
  page.addEventListener('mousedown', (event) => { if (!inside(event, true)) leave(event); }, { signal, capture: true });
  // The browser tells of a scroll only with the next picture. One from before the box opened is told after it, and is known by this:
  // what scrolled still stands where it stood then.
  /** @type {Map<Element, string>} */
  const stood = new Map();
  const placeOf = (/** @type {Element} */ { scrollLeft, scrollTop }) => `${scrollLeft} ${scrollTop}`;
  for (let each = by instanceof Element ? by : null; each; each = each.parentElement) stood.set(each, placeOf(each));
  page.addEventListener('scroll', (event) => {
    const { target } = event;
    if (!inside(event) && !(target instanceof Element && stood.get(target) === placeOf(target))) leave();
  }, { signal, capture: true });
  view?.addEventListener('blur', () => leave(), { signal });
  view?.addEventListener('resize', () => leave(), { signal });
  const changes = new MutationObserver(() => {
    if (!box.isConnected || (at instanceof Element && !at.isConnected)) leave();
  });
  changes.observe(page, { childList: true, subtree: true });
  return () => {
    ending.abort();
    changes.disconnect();
  };
}
