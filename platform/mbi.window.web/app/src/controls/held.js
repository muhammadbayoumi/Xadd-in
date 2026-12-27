// The key or the click that opens or closes a box often goes on: the key is still down when the focus is back on what is behind
// it, and the second click of a double click lands on what came under the pointer.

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

// The browser counts the clicks: 1 begins anew, after a pause or in another place. Kept as one function, so that asking for it
// again adds nothing while it still hears.
const parts = ['mousedown', 'click', 'dblclick'];
/** @param {Event} event */
function stopSecondClick(event) {
  if (!(event instanceof UIEvent)) return;
  if (event.detail >= 2) {
    event.preventDefault();
    event.stopImmediatePropagation();
  } else if (event.type === 'mousedown') for (const part of parts) event.currentTarget?.removeEventListener(part, stopSecondClick, true);
}

/**
 * Keeps the rest of a double click from what is under the pointer now, until the next first press of the mouse, a pen or a finger.
 * Called where a click can put something else under the pointer.
 * @param {Document} page
 */
export function ignoreSecondClick(page) {
  // On the window, before anything the page hears itself.
  for (const part of parts) page.defaultView?.addEventListener(part, stopSecondClick, true);
}
