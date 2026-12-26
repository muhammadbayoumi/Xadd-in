// The one thing the browser's own button does not do: be off and still say why. A button with aria-disabled="true" keeps the
// focus, so a screen reader reads its aria-description and a tooltip can show it, and this stops its press.

/**
 * Stops the press of every button under root that is off, before anything else under root hears it. Enter and Space press a
 * button through the same event. Called once for a page; the function it gives takes it back.
 * @param {Document | HTMLElement} root
 * @returns {() => void}
 */
export function stopPressesWhenOff(root) {
  /** @param {Event} event */
  const stop = (event) => {
    if (!(event.target instanceof Element) || event.target.closest('button[aria-disabled="true"]') === null) return;
    event.preventDefault();
    event.stopImmediatePropagation();
  };
  root.addEventListener('click', stop, true);
  return () => root.removeEventListener('click', stop, true);
}
