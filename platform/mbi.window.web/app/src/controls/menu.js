// Opens a menu, moves in it by keys and pointer, and closes it. The caller writes the rows and hears their presses; a row that
// is off is stopped by button.js. The keys are those of the menu button pattern of the W3C's ARIA practices.
import { ignoreHeldKey, ignoreSecondClick } from './held.js';
import { place, watchToClose } from './place.js';

/**
 * @typedef {import('./place.js').Placing} Placing
 * @typedef {import('./place.js').Point} Point
 */

/** Closes the menu that is open, if one is. One is open at a time. @type {(() => void) | null} */
let closeOpen = null;

const focusable = 'button, input, select, textarea, a[href], [tabindex], [contenteditable]';

/** @param {HTMLElement} menu @returns {HTMLElement[]} */
const rowsOf = (menu) => [...menu.querySelectorAll('[role^="menuitem"]')].filter((row) => row instanceof HTMLElement);

/** @param {Element} row */
const isOff = (row) => row.getAttribute('aria-disabled') === 'true';

/** @param {Element} row */
const wordsOf = (row) => (row.querySelector('span')?.textContent ?? '').trim().toLocaleLowerCase();

/**
 * A row's own key: one letter, a digit or Backspace alone in aria-keyshortcuts, in lower case. Ctrl+S is a shortcut of the
 * page and not a row's key.
 * @param {Element} row
 */
const keyOf = (row) => /^(\S|Backspace)$/i.exec(row.getAttribute('aria-keyshortcuts') ?? '')?.[1].toLowerCase();

/**
 * What a key press says as a row's key. A keyboard set to Arabic or Greek types its own letters, so there the key's place on the
 * keyboard is read, as Windows does for its menus' letters.
 * @param {KeyboardEvent} event
 */
const pressedKey = ({ key, code }) => (/^[^\x00-\x7f]$/.test(key) ? /^(?:Key|Digit)(\w)$/.exec(code)?.[1] ?? key : key).toLowerCase();

// Every hundredth. A button that its scroll box half hides never fills the rectangle it is watched in, so 1 alone would tell nothing.
const steps = Array.from({ length: 101 }, (_, at) => at / 100);

/**
 * A new row can move a button without resizing it. Watch the rectangle it occupied, and measure again only on a move
 * or a resize. Wait until the next frame to change the height of a menu whose size was just reported.
 * A button that nobody can see any more, below its list's edge or hidden, has nothing for a menu to stand at: it closes.
 * @param {HTMLElement} menu
 * @param {Element | Point} at
 * @param {Placing} placing
 * @param {AbortSignal} signal
 * @param {() => void} close
 */
function follow(menu, at, placing, signal, close) {
  let frame = 0;
  /** @type {IntersectionObserver | undefined} */
  let moved;
  const request = () => {
    if (!frame && !signal.aborted) frame = requestAnimationFrame(update);
  };
  const update = () => {
    frame = 0;
    const scroll = menu.scrollTop;
    place(menu, at, placing);
    menu.scrollTop = scroll;
    const current = menu.ownerDocument.activeElement;
    if (menu.hasAttribute('data-keys') && current && current !== menu && menu.contains(current)) current.scrollIntoView({ block: 'nearest' });

    if (!(at instanceof Element)) return;
    const { top, right, bottom, left } = at.getBoundingClientRect(), root = menu.ownerDocument;
    const margins = [top, root.documentElement.clientWidth - right, root.documentElement.clientHeight - bottom, left];
    moved?.disconnect();
    moved = new IntersectionObserver(() => {
      const next = at.getBoundingClientRect();
      if (next.top !== top || next.left !== left) request();
    }, { root, rootMargin: margins.map((edge) => `${-Math.floor(edge)}px`).join(' '), threshold: steps });
    moved.observe(at);
  };
  update();
  const sizes = new ResizeObserver(request);
  const sight = new IntersectionObserver((seen) => { if (!seen[seen.length - 1].isIntersecting) close(); });
  sizes.observe(menu);
  if (at instanceof Element) {
    sizes.observe(at);
    sight.observe(at);
  }
  signal.addEventListener('abort', () => {
    cancelAnimationFrame(frame);
    moved?.disconnect();
    sizes.disconnect();
    sight.disconnect();
  });
}

/**
 * Opens the menu at an element or a point, and gives what closes it.
 * @param {HTMLElement} menu
 * @param {Element | Point} at
 * @param {Placing & { row?: 'first' | 'last', button?: HTMLElement, by?: Element, closed?: () => void }} [options] row: the row it opens on,
 *   passing over those that are off; none when not given, as for a pointer. button: the menu's own button.
 *   by: what a menu at a point was opened for (watchToClose).
 * @returns {() => void}
 */
export function openMenu(menu, at, { row, button, by, closed, ...placing } = {}) {
  closeOpen?.();
  const page = menu.ownerDocument;
  const back = button ?? page.activeElement;
  const ending = new AbortController(), { signal } = ending;

  /** @param {HTMLElement | undefined} next @param {boolean} [byKeys] */
  const go = (next, byKeys = true) => {
    // The ring is for the keyboard, and the pointer moves the same focus.
    menu.toggleAttribute('data-keys', byKeys);
    (next ?? menu).focus({ preventScroll: !byKeys });
  };

  const close = () => {
    if (signal.aborted) return;
    ending.abort();
    changes.disconnect();
    stopWatching();
    closeOpen = null;
    // First the focus, then the box: a box that hides with the focus inside would leave it nowhere.
    if (back instanceof HTMLElement && back.isConnected) back.focus({ preventScroll: true });
    if (menu.isConnected) menu.hidePopover();
    ignoreHeldKey(page);
    closed?.();
  };

  /** @param {KeyboardEvent} event */
  const onKey = (event) => {
    const rows = rowsOf(menu), now = rows.findIndex((each) => each === page.activeElement), { key } = event;
    const held = event.ctrlKey || event.altKey || event.metaKey, hasKeys = rows.some(keyOf);
    const own = held || !hasKeys ? undefined : rows.find((each) => keyOf(each) === pressedKey(event));
    if (key === 'Enter' || key === ' ') {
      // Held on from the press that opened the menu, it would press the first row.
      if (event.repeat) event.preventDefault();
      event.stopPropagation();
      return;
    }
    if (own) {
      go(own);
      if (!event.repeat) own.click();
    } else if (key === 'Escape' || key === 'Tab') close();
    else if (key === 'ArrowDown') go(rows[(now + 1) % rows.length]);
    else if (key === 'ArrowUp') go(rows[now > 0 ? now - 1 : rows.length - 1]);
    else if (key === 'Home') go(rows[0]);
    else if (key === 'End') go(rows[rows.length - 1]);
    else if (key.length === 1 && !held) {
      // Where rows have keys of their own, a letter means nothing else.
      const letter = key.toLocaleLowerCase();
      const found = [...rows.slice(now + 1), ...rows.slice(0, now + 1)].find((each) => wordsOf(each).startsWith(letter));
      if (found && !hasKeys) go(found);
    } else if (key !== 'ArrowLeft' && key !== 'ArrowRight') return;
    // What the menu took is nobody else's: not the sidebar's or a card's behind it, and not the browser's own Escape.
    event.preventDefault();
    event.stopPropagation();
  };

  let last = { x: NaN, y: NaN };
  /** @param {PointerEvent} event */
  const onMove = (event) => {
    // The browser also reports a move when rows scroll under a pointer that stands still.
    const moved = event.screenX !== last.x || event.screenY !== last.y;
    last = { x: event.screenX, y: event.screenY };
    const over = event.target instanceof Element ? event.target.closest('[role^="menuitem"]') : null;
    if (moved && over instanceof HTMLElement && over !== page.activeElement) go(over, false);
  };

  /** @param {Event} event */
  const onClick = (event) => {
    const pressed = event.target instanceof Element ? event.target.closest('[role^="menuitem"]') : null;
    // Before the row hears it, so that what the row opens takes the focus after the button has it.
    if (pressed && !isOff(pressed)) {
      if (event instanceof MouseEvent && event.detail > 0) ignoreSecondClick(page);
      close();
    }
  };

  const changes = new MutationObserver(() => {
    // The current row left the page. The next key would go to the page behind.
    if (!signal.aborted && !menu.contains(page.activeElement)) go(undefined, false);
  });

  menu.popover = 'manual';
  menu.tabIndex = -1;
  menu.showPopover();
  follow(menu, at, placing, signal, close);
  closeOpen = close;
  menu.addEventListener('keydown', onKey, { signal });
  menu.addEventListener('pointermove', onMove, { signal });
  menu.addEventListener('click', onClick, { signal, capture: true });
  // A press on the menu's own button closes it with the click that follows. Until then the focus stays in the menu.
  button?.addEventListener('mousedown', (event) => event.preventDefault(), { signal });
  // Before the observer below, so that a menu whose button has gone is closed and not given the focus.
  const stopWatching = watchToClose(menu, at, (event) => {
    // A press on nothing would take the focus from the button again.
    if (event?.target instanceof Element && event.target.closest(focusable) === null) event.preventDefault();
    close();
  }, by);
  changes.observe(menu, { childList: true, subtree: true });

  const rows = rowsOf(menu), on = rows.filter((each) => !isOff(each)), from = on.length > 0 ? on : rows;
  if (row) go(from.at(row === 'first' ? 0 : -1));
  else go(undefined, false);
  return close;
}

/**
 * Puts a menu on its button: the press, the keys, and what a screen reader hears. The function it gives takes it off again.
 * Nothing else may write aria-expanded on the button.
 * @param {HTMLElement} button
 * @param {HTMLElement} menu
 * @param {Placing} [placing]
 * @returns {() => void}
 */
export function putMenuOn(button, menu, placing = {}) {
  const taken = new AbortController(), { signal } = taken;
  /** @type {(() => void) | null} */
  let close = null;

  /** @param {'first' | 'last'} [row] */
  const show = (row) => {
    close = openMenu(menu, button, { ...placing, row, button, closed: () => {
      close = null;
      button.setAttribute('aria-expanded', 'false');
    } });
    button.setAttribute('aria-expanded', 'true');
  };

  button.setAttribute('aria-haspopup', 'menu');
  button.setAttribute('aria-expanded', 'false');
  button.addEventListener('click', (event) => {
    if (close) close();
    else if (!isOff(button)) show(event.detail === 0 ? 'first' : undefined); // 0: pressed by a screen reader, not a pointer
  }, { signal });
  button.addEventListener('keydown', (event) => {
    const press = event.key === 'Enter' || event.key === ' ';
    if (!press && event.key !== 'ArrowDown' && event.key !== 'ArrowUp') return;
    event.preventDefault();
    if (!isOff(button)) show(event.key === 'ArrowUp' ? 'last' : 'first');
  }, { signal });
  return () => {
    close?.();
    taken.abort();
    button.removeAttribute('aria-haspopup');
    button.removeAttribute('aria-expanded');
  };
}
