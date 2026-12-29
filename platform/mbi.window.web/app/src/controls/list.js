// The list of choices of an input box or a button. The focus stays with that owner, or with a search box in the list's own popup,
// and the list takes no key: who has the keys tells the list where to go.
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
  let current = -1, wide = 0;
  /** What has the focus while the list is open, and so names the current row. */
  let keeper = owner;
  /** @type {(() => void) | null} */
  let stopWatching = null;

  /** @param {Element} each */
  const isShown = (each) => !(/** @type {HTMLElement} */ (each).hidden);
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
      keeper.setAttribute('aria-activedescendant', next.id);
      if (byKeys) next.scrollIntoView({ block: 'nearest' });
    } else keeper.removeAttribute('aria-activedescendant');
    fade();
  };

  const close = () => {
    if (stopWatching === null) return;
    stopWatching();
    stopWatching = null;
    to(-1);
    keeper = owner;
    // First the focus, then the box: a box that hides with the focus inside would leave it nowhere.
    if (popup.contains(page.activeElement)) owner.focus({ preventScroll: true });
    if (popup.isConnected) popup.hidePopover();
    owner.setAttribute('aria-expanded', 'false');
    closed?.();
  };

  /** @param {FocusEvent} event */
  const left = ({ relatedTarget }) => {
    if (!(relatedTarget instanceof Node && (popup.contains(relatedTarget) || owner.contains(relatedTarget)))) close();
  };

  /** @param {Event} event */
  const indexOf = ({ target }) => [...rows.children].findIndex((each) => target instanceof Node && each.contains(target));

  rows.className = 'list-rows';
  rows.id = `list-${++ids}`;
  rows.setAttribute('role', 'listbox');
  popup.append(rows);
  popup.popover = 'manual';
  owner.setAttribute('aria-expanded', 'false');
  owner.setAttribute('aria-controls', rows.id);
  owner.addEventListener('blur', left, { signal });
  popup.addEventListener('focusout', left, { signal });
  // The scrollbar too: a press there must not take the focus from who has it. In the search box a press puts the caret.
  popup.addEventListener('mousedown', (event) => { if (event.target !== keeper) event.preventDefault(); }, { signal });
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
    /** Writes the rows, and closes an open list. @param {string[]} texts @param {number} [chosen] the row that has the check
     *  @param {(string | undefined)[]} [colours] the variable of each row's patch of colour */
    fill(texts, chosen = -1, colours = []) {
      close();
      rows.replaceChildren(...texts.map((text, index) => {
        const each = page.createElement('div'), words = page.createElement('span');
        each.id = `${rows.id}-${index}`;
        each.setAttribute('role', 'option');
        each.setAttribute('aria-selected', String(index === chosen));
        words.dir = 'auto';
        words.textContent = text;
        const colour = colours[index];
        if (colour) {
          const patch = page.createElement('i');
          patch.className = 'colour-patch';
          patch.style.background = `var(${colour})`;
          each.append(patch);
        }
        each.append(words);
        return each;
      }));
    },
    /**
     * Opens the list on a row, or on none, and says whether it did: an empty list does not open.
     * @param {number} index
     * @param {HTMLElement} [search] an element of the popup that takes the focus while the list is open
     */
    open(index, search) {
      if (rows.children.length === 0) return false;
      if (!isOpen()) {
        // Read each time: the page may have named it anew.
        rows.setAttribute('aria-label', popup.getAttribute('aria-label') ?? '');
        popup.showPopover();
        place(popup, at, { gap: 0, atLeast: () => at.getBoundingClientRect().width });
        wide = popup.offsetWidth;
        stopWatching = watchToClose(popup, at, close);
        owner.setAttribute('aria-expanded', 'true');
        if (search) {
          keeper = search;
          search.focus();
        }
      }
      to(index);
      return true;
    },
    /** Goes some rows down, or up when by is negative, and stops at the ends. @param {number} by */
    move(by) {
      const shown = [...rows.children].flatMap((each, index) => (isShown(each) ? index : []));
      const from = current < 0 && by < 0 ? shown.length : shown.indexOf(current);
      to(shown[Math.max(0, Math.min(shown.length - 1, from + by))] ?? -1);
    },
    /**
     * Leaves only the rows whose text the test takes, the first of them current, and gives their count. An open list keeps its
     * width and its side.
     * @param {(text: string) => boolean} test
     */
    only(test) {
      for (const each of rows.children) /** @type {HTMLElement} */ (each).hidden = !test(each.textContent ?? '');
      if (isOpen()) place(popup, at, { gap: 0, side: popup.dataset.side === 'over' ? 'over' : 'under', width: wide });
      to([...rows.children].findIndex(isShown));
      return [...rows.children].filter(isShown).length;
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
