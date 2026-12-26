// The list of an input box: the menu's box and rows, while the focus stays in the box. It takes no key: who owns the box's keys
// tells the list where to go.
import { place } from './place.js';

let ids = 0;
/** @param {HTMLElement} element */
const idOf = (element) => element.id || (element.id = `list-part-${++ids}`);

/**
 * Puts a list on its input box.
 * @param {HTMLElement} box the input box, which keeps the focus
 * @param {HTMLElement} list
 * @param {{ pick: (row: HTMLElement) => void, at?: Element }} options pick: hears a press on a row. at: what the list stands
 *   at, such as the cell round the box; the box itself when not given.
 */
export function putListOn(box, list, { pick, at = box }) {
  const taken = new AbortController(), { signal } = taken;
  /** @type {HTMLElement | null} */
  let current = null;

  /** @returns {HTMLElement[]} */
  const rows = () => [...list.querySelectorAll('[role="option"]')].filter((row) => row instanceof HTMLElement);
  const isOpen = () => list.matches(':popover-open');

  /** @param {HTMLElement | null} row @param {boolean} [byKeys] */
  const to = (row, byKeys = true) => {
    current?.removeAttribute('aria-selected');
    current = row;
    list.toggleAttribute('data-keys', byKeys);
    if (row === null) {
      box.removeAttribute('aria-activedescendant');
      return;
    }
    row.setAttribute('aria-selected', 'true');
    box.setAttribute('aria-activedescendant', idOf(row));
    if (byKeys) row.scrollIntoView({ block: 'nearest' });
  };

  const close = () => {
    if (!isOpen()) return;
    to(null);
    list.hidePopover();
    box.setAttribute('aria-expanded', 'false');
  };

  /** @param {Event} event */
  const rowOf = (event) => {
    const row = event.target instanceof Element ? event.target.closest('[role="option"]') : null;
    return row instanceof HTMLElement ? row : null;
  };

  list.popover = 'manual';
  box.setAttribute('aria-expanded', 'false');
  box.setAttribute('aria-controls', idOf(list));
  box.addEventListener('blur', close, { signal });
  // The scrollbar too: a press there must not take the focus from the box.
  list.addEventListener('mousedown', (event) => event.preventDefault(), { signal });
  list.addEventListener('click', (event) => {
    const row = rowOf(event);
    if (row && row.getAttribute('aria-disabled') !== 'true') pick(row);
  }, { signal });
  let last = { x: NaN, y: NaN };
  list.addEventListener('pointermove', (event) => {
    // The browser also reports a move when rows scroll under a pointer that stands still.
    const moved = event.screenX !== last.x || event.screenY !== last.y, row = rowOf(event);
    last = { x: event.screenX, y: event.screenY };
    if (moved && row && row !== current) to(row, false);
  }, { signal });

  return {
    /** Opens it on a row, or on none. An empty list does not open. @param {HTMLElement | null} row */
    open(row) {
      if (rows().length === 0) return false;
      if (!isOpen()) list.showPopover();
      place(list, at, { gap: 0, atLeast: () => at.getBoundingClientRect().width });
      box.setAttribute('aria-expanded', 'true');
      to(row);
      return true;
    },
    /** Goes some rows down, or up when by is negative, and stops at the ends. @param {number} by */
    move(by) {
      const all = rows(), now = current === null ? (by > 0 ? -1 : all.length) : all.indexOf(current);
      to(all[Math.max(0, Math.min(all.length - 1, now + by))] ?? null);
    },
    to: (/** @type {HTMLElement | null} */ row) => to(row),
    current: () => current,
    isOpen,
    close,
    takeOff() {
      close();
      taken.abort();
      box.removeAttribute('aria-expanded');
      box.removeAttribute('aria-controls');
    },
  };
}
