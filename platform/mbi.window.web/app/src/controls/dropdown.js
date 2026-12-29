// The two forms over a list of choices: a button that shows the value, and an input box that takes any text. The caller keeps the
// value and writes it: it is asked for the choices each time the list opens, and hears what is taken.
import { ignoreHeldKey } from './held.js';
import { putListOn } from './list.js';

/** A list with more rows than are seen at once has a search box. Xadd-in issue 2115, rule 2. */
const SEEN = 8;
/** Letters that follow within half a second are one beginning: the same rule. */
const TOGETHER = 500;

/** @param {Element} element */
const isShut = (element) => ['aria-disabled', 'aria-readonly'].some((name) => element.getAttribute(name) === 'true');

/** @param {string} text */
const low = (text) => text.toLocaleLowerCase();

/**
 * Puts a list on a button that shows the value: the press, the keys, and what a screen reader hears. A list of more than 8 rows
 * has a search box at its top. The function it gives takes all of it off again.
 * @param {HTMLElement} button <button class="button dropdown">, named by aria-label or aria-labelledby; its value stands in a
 *   <span dir="auto">
 * @param {HTMLElement} popup an empty <div class="list">, named as the button
 * @param {object} options
 * @param {() => { texts: string[], value: string, colours?: (string | undefined)[] }} options.read colours: for each text the name
 *   of a CSS variable, whose colour stands as a patch before it
 * @param {(text: string, index: number) => void} options.choose
 * @param {{ search: string, none: string, left: (count: number) => string }} options.words the search box's example, what it says
 *   when nothing is left, and what a screen reader hears of the rows that are left
 * @returns {() => void}
 */
export function putDropDownOn(button, popup, { read, choose, words }) {
  const page = button.ownerDocument, taken = new AbortController(), { signal } = taken;
  /** @type {string[]} */
  let texts = [];
  let value = -1, typed = '', last = -Infinity;

  const box = page.createElement('label'), search = page.createElement('input'), note = page.createElement('div');
  const list = putListOn(button, popup, { pick: (index) => take(index), closed: () => { typed = ''; } });

  /** Takes a row and closes. The focus is on the button before the caller hears of it. @param {number} index */
  function take(index) {
    list.close();
    if (index >= 0) choose(texts[index], index);
  }

  const filter = () => {
    const part = low(search.value), count = texts.filter((text) => low(text).includes(part)).length;
    // Before the rows: the list is placed by its whole height, and these words are part of it.
    note.textContent = count === 0 ? words.none : part === '' ? '' : words.left(count);
    note.toggleAttribute('data-none', count === 0);
    list.only((text) => low(text).includes(part));
    // Nothing typed: the list stands on its value again.
    if (part === '') list.to(value);
  };

  /** @param {string} [letter] */
  const open = (letter = '') => {
    if (isShut(button)) return;
    const now = read();
    texts = now.texts;
    value = texts.indexOf(now.value);
    list.fill(texts, value, now.colours);
    const long = texts.length > SEEN;
    box.hidden = !long;
    note.hidden = !long;
    search.value = letter;
    note.textContent = '';
    note.removeAttribute('data-none');
    // Copied each time: the page may have named the button anew.
    for (const name of ['aria-label', 'aria-labelledby']) {
      const said = button.getAttribute(name);
      if (said === null) search.removeAttribute(name);
      else search.setAttribute(name, said);
    }
    if (!list.open(value, long ? search : undefined) || letter === '') return;
    if (long) filter();
    else {
      // The first row that begins so, wherever the value stands.
      list.to(-1);
      goTo(letter, -Infinity);
    }
  };

  /** Goes to the row that begins with the letters typed together. @param {string} letter @param {number} at */
  const goTo = (letter, at) => {
    typed = at - last < TOGETHER ? typed + low(letter) : low(letter);
    last = at === -Infinity ? performance.now() : at;
    // The same letter again is the next row that begins so, and not a word of two such letters.
    const again = [...typed].every((each) => each === typed[0]), part = again ? typed[0] : typed;
    const from = list.current(), onOne = from >= 0 && low(texts[from]).startsWith(part);
    const order = texts.map((_, index) => index);
    const turned = onOne ? [...order.slice(again ? from + 1 : from), ...order.slice(0, again ? from + 1 : from)] : order;
    const found = turned.find((index) => low(texts[index]).startsWith(part));
    if (found !== undefined) list.to(found);
  };

  /** @param {KeyboardEvent} event */
  const onKey = (event) => {
    const { key, altKey, repeat } = event, held = event.ctrlKey || event.metaKey, isLetter = key.length === 1 && key !== ' ' && !held && !altKey;
    const inText = event.target === search;
    if (!list.isOpen()) {
      if (held || !(isLetter || ['Enter', ' ', 'ArrowDown', 'ArrowUp', 'F4'].includes(key)) || (altKey && key !== 'ArrowDown')) return;
      if (!repeat) {
        open(isLetter ? key : '');
        // Held on, the key would move in the list, or type in the search box, which has the focus now.
        if (!isLetter) ignoreHeldKey(page);
      }
    } else if (key === 'Tab') {
      // The key goes on from the button, which has the focus again.
      take(list.current());
      return;
    } else if (key === 'Escape') {
      list.close();
      ignoreHeldKey(page);
    } else if (key === 'F4' || (altKey && key === 'ArrowUp')) {
      take(list.current());
      ignoreHeldKey(page);
    } else if (key === 'Enter' || (key === ' ' && !inText)) {
      if (list.current() >= 0) {
        take(list.current());
        ignoreHeldKey(page);
      }
    } else if (key === 'ArrowDown' || key === 'ArrowUp') {
      if (!altKey) list.move(key === 'ArrowDown' ? 1 : -1);
    } else if (inText || held || altKey) return;
    else if (key === 'Home') list.to(0);
    else if (key === 'End') list.to(texts.length - 1);
    else if (isLetter) goTo(key, event.timeStamp);
    else return;
    // What the list took is nobody else's: not a card's behind it, and not the browser's own Escape.
    event.preventDefault();
    event.stopPropagation();
  };

  box.className = 'input list-search';
  box.dataset.kind = 'quiet';
  box.hidden = true;
  search.type = 'text';
  search.dir = 'auto';
  search.placeholder = words.search;
  box.append(search);
  note.className = 'list-note';
  note.setAttribute('role', 'status');
  note.hidden = true;
  popup.prepend(box);
  popup.append(note);
  button.setAttribute('role', 'combobox');
  button.setAttribute('aria-haspopup', 'listbox');
  search.setAttribute('role', 'combobox');
  search.setAttribute('aria-haspopup', 'listbox');
  search.setAttribute('aria-controls', button.getAttribute('aria-controls') ?? '');
  search.setAttribute('aria-expanded', 'true');
  search.addEventListener('input', filter, { signal });
  button.addEventListener('keydown', onKey, { signal });
  popup.addEventListener('keydown', onKey, { signal });
  button.addEventListener('click', () => (list.isOpen() ? list.close() : open()), { signal });
  return () => {
    list.takeOff();
    taken.abort();
    box.remove();
    note.remove();
    button.removeAttribute('role');
    button.removeAttribute('aria-haspopup');
  };
}

/**
 * Puts a list on an input box with a chevron. The text is the user's: nothing completes it, and a press on a row tells the
 * caller alone. The box's keys are the caller's too, which moves the list by what this gives.
 * @param {HTMLInputElement} input in a <label class="input dropdown-box">
 * @param {HTMLElement} chevron <button class="dropdown-chevron" tabindex="-1" aria-hidden="true"> in the same label
 * @param {HTMLElement} popup an empty <div class="list">, named as the box
 * @param {{ read: () => string[], pick: (text: string, index: number) => void, at?: Element }} options at: what the list stands
 *   at; the box's label when not given
 */
export function putListOnBox(input, chevron, popup, { read, pick, at = input.parentElement ?? input }) {
  const taken = new AbortController(), { signal } = taken;
  /** @type {string[]} */
  let texts = [];
  const list = putListOn(input, popup, { at, pick: (index) => {
    list.close();
    pick(texts[index], index);
  } });

  const match = () => {
    const value = input.value.trim().toUpperCase();
    return texts.findIndex((text) => text.toUpperCase() === value);
  };

  /** Opens the list on the row that is the box's own text, or on none. */
  const show = () => {
    if (input.readOnly || isShut(input)) return false;
    texts = read();
    const index = match();
    list.fill(texts, index);
    return list.open(index);
  };

  input.setAttribute('role', 'combobox');
  input.setAttribute('aria-haspopup', 'listbox');
  // The focus stays in the box, or comes to it.
  chevron.addEventListener('mousedown', (event) => event.preventDefault(), { signal });
  chevron.addEventListener('click', (event) => {
    event.preventDefault();
    if (list.isOpen()) return list.close();
    input.focus();
    show();
  }, { signal });
  return {
    ...list,
    show,
    /** Follow edits without rebuilding the rows or replaying the opening animation. */
    sync() {
      const index = match();
      popup.querySelector('[aria-selected="true"]')?.setAttribute('aria-selected', 'false');
      popup.querySelectorAll('[role="option"]')[index]?.setAttribute('aria-selected', 'true');
      list.to(index);
    },
    match,
    takeOff() {
      list.takeOff();
      taken.abort();
      input.removeAttribute('role');
      input.removeAttribute('aria-haspopup');
    },
  };
}
