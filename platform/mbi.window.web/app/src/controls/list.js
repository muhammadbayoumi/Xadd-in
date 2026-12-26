// The list of choices of an input box or a button. The focus stays with that owner, and the list takes no key: who has the
// owner's keys tells the list where to go.
import { place, watchToClose } from './place.js';

let ids = 0;

/**
 * Puts a list on its owner. The function writes the rows, as text, into the popup, an empty <div class="list"> that the caller
 * keeps on the page, and gives what the caller moves the list with. A row is named by its place among the texts, from 0; -1 is
 * no row.
 * @param {HTMLElement} owner what keeps the focus while the list is open
 * @param {HTMLElement} popup
 * @param {{ pick: (index: number) => void, at?: Element, closed?: () => void }} options pick: hears a press on a row. at: what
 *   the list stands at, such as the cell round the box; the owner when not given. closed: hears that the list has closed.
 */
export function putListOn(owner, popup, { pick, at = owner, closed }) {
  const page = popup.ownerDocument, taken = new AbortController(), { signal } = taken;
  const rows = page.createElement('div');
  let current = -1;
  /** @type {(() => void) | null} */
  let stopWatching = null;

  /** @param {number} index */
  const row = (index) => /** @type {HTMLElement | undefined} */ (rows.children[index]);
  const isOpen = () => stopWatching !== null;

  // The last row that is seen fades while more follow, so the list shows that it goes on. The current one is read, and stays.
  const fade = () => {
    const end = rows.scrollTop + rows.clientHeight, more = end < rows.scrollHeight - 1;
    [...rows.children].forEach((each, index) => {
      const { offsetTop, offsetHeight } = /** @type {HTMLElement} */ (each);
      each.toggleAttribute('data-fades', more && index !== current && offsetTop < end && offsetTop + offsetHeight >= end);
    });
  };

  /** @param {number} index @param {boolean} [byKeys] */
  const to = (index, byKeys = true) => {
    row(current)?.removeAttribute('data-current');
    current = Math.max(-1, Math.min(rows.children.length - 1, index));
    popup.toggleAttribute('data-keys', byKeys);
    const next = row(current);
    if (next) {
      next.setAttribute('data-current', '');
      owner.setAttribute('aria-activedescendant', next.id);
      if (byKeys) next.scrollIntoView({ block: 'nearest' });
    } else owner.removeAttribute('aria-activedescendant');
    fade();
  };

  const close = () => {
    if (stopWatching === null) return;
    stopWatching();
    stopWatching = null;
    to(-1);
    if (popup.isConnected) popup.hidePopover();
    owner.setAttribute('aria-expanded', 'false');
    closed?.();
  };

  /** @param {Event} event */
  const indexOf = ({ target }) => [...rows.children].findIndex((each) => target instanceof Node && each.contains(target));

  rows.className = 'list-rows';
  rows.id = `list-${++ids}`;
  rows.setAttribute('role', 'listbox');
  const name = popup.getAttribute('aria-label');
  if (name !== null) rows.setAttribute('aria-label', name);
  popup.append(rows);
  popup.popover = 'manual';
  owner.setAttribute('aria-expanded', 'false');
  owner.setAttribute('aria-controls', rows.id);
  owner.addEventListener('blur', close, { signal });
  // The scrollbar too: a press there must not take the focus from the owner.
  popup.addEventListener('mousedown', (event) => event.preventDefault(), { signal });
  rows.addEventListener('scroll', fade, { signal });
  rows.addEventListener('click', (event) => {
    const index = indexOf(event);
    if (index >= 0) pick(index);
  }, { signal });
  let last = { x: NaN, y: NaN };
  rows.addEventListener('pointermove', (event) => {
    // The browser also reports a move when rows scroll under a pointer that stands still.
    const moved = event.screenX !== last.x || event.screenY !== last.y, index = indexOf(event);
    last = { x: event.screenX, y: event.screenY };
    if (moved && index >= 0 && index !== current) to(index, false);
  }, { signal });

  return {
    /** Writes the rows, and closes an open list. @param {string[]} texts @param {number} [chosen] the row that has the check */
    fill(texts, chosen = -1) {
      close();
      rows.replaceChildren(...texts.map((text, index) => {
        const each = page.createElement('div'), words = page.createElement('span');
        each.id = `${rows.id}-${index}`;
        each.setAttribute('role', 'option');
        each.setAttribute('aria-selected', String(index === chosen));
        words.dir = 'auto';
        words.textContent = text;
        each.append(words);
        return each;
      }));
    },
    /** Opens the list on a row, or on none, and says whether it did: an empty list does not open. @param {number} index */
    open(index) {
      if (rows.children.length === 0) return false;
      if (!isOpen()) {
        popup.showPopover();
        place(popup, at, { gap: 0, atLeast: () => at.getBoundingClientRect().width });
        stopWatching = watchToClose(popup, at, close);
        owner.setAttribute('aria-expanded', 'true');
      }
      to(index);
      return true;
    },
    /** Goes some rows down, or up when by is negative, and stops at the ends. @param {number} by */
    move(by) {
      const count = rows.children.length, from = current < 0 && by < 0 ? count : current;
      to(Math.max(0, Math.min(count - 1, from + by)));
    },
    /** Goes to a row, to the last one when there are fewer, or to none. @param {number} index */
    to: (index) => to(index),
    current: () => current,
    isOpen,
    close,
    takeOff() {
      close();
      taken.abort();
      rows.remove();
      for (const attribute of ['aria-expanded', 'aria-controls', 'aria-activedescendant']) owner.removeAttribute(attribute);
    },
  };
}
