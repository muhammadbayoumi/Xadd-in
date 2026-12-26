// A key that closes a box is often still down when the focus is back on what is behind it.

/**
 * Keeps the repeats of a key that is held down from what has the focus now, until the key comes up or another is pressed.
 * Called by a box as it closes, whatever closed it.
 * @param {Document} page
 */
export function ignoreHeldKey(page) {
  const ending = new AbortController(), heard = { signal: ending.signal, capture: true };
  page.addEventListener('keydown', (event) => {
    if (!event.repeat) return ending.abort();
    event.preventDefault();
    event.stopImmediatePropagation();
  }, heard);
  page.addEventListener('keyup', () => ending.abort(), heard);
}
