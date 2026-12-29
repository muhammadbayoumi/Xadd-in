import { putDropDownOn } from './dropdown.js';
import { smallControls } from './small-controls.js';

// The same options in two forms. Keep measuring the natural row even while the list is in use.
/**
 * @param {HTMLElement} host
 * @param {HTMLElement} row
 * @param {HTMLButtonElement} button
 * @param {HTMLElement} list
 * @param {(value: string) => void} choose
 * @param {boolean} again Whether the list may choose what is chosen already.
 */
export function putChoiceOn(host, row, button, list, choose, again = false) {
  const options = Array.from(row.querySelectorAll('button'));
  const texts = options.map(item => item.textContent ?? '');
  const selected = options.findIndex(item => item.ariaChecked === 'true');
  const take = (/** @type {number} */ index) => {
    if (index >= 0 && (again || index !== selected)) choose(options[index].value);
  };
  const undo = smallControls(host);
  const changed = (/** @type {Event} */ event) => {
    if (event.target instanceof HTMLButtonElement) take(options.indexOf(event.target));
  };
  row.addEventListener('change', changed);
  const detach = putDropDownOn(button, list, {
    read: () => ({ texts, value: texts[selected] ?? '' }),
    choose: (_, index) => take(index),
    words: { search: 'Search', none: 'No matches', left: count => String(count) },
  });
  const errors = new MutationObserver(() => {
    list.querySelectorAll('[role=option]').forEach((item, index) => {
      const reason = options[index].dataset.tip;
      if (reason) {
        item.setAttribute('data-tip', reason);
        item.setAttribute('aria-description', reason);
      }
    });
  });
  errors.observe(list, { childList: true, subtree: true });
  function fit() {
    const crowded = row.offsetWidth > host.clientWidth;
    const focused = host.contains(document.activeElement);
    if (button.hidden === !crowded && row.inert === crowded) return;
    row.inert = crowded;
    button.hidden = !crowded;
    if (focused) (crowded ? button : options[selected] ?? options[0])?.focus();
  }
  // The list is higher than the row, and the browser reports an error where a box changes its own size while it is being told.
  let next = 0;
  const size = new ResizeObserver(() => {
    cancelAnimationFrame(next);
    next = requestAnimationFrame(fit);
  });
  size.observe(host);
  size.observe(row);
  fit();
  return () => {
    size.disconnect();
    cancelAnimationFrame(next);
    errors.disconnect();
    detach();
    undo();
    row.removeEventListener('change', changed);
  };
}
