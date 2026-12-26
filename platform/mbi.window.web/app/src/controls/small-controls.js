import { stopPressesWhenOff } from './button.js';

// Each control is a native button, so Space, Enter, the label and a pointer all take the same path.
// A choice or a tab list has one stop, on the current option. Only a new value sends a change.
const groups = '.choice[role="radiogroup"], .tabs[role="tablist"]';
const options = ':scope > button[role="radio"], :scope > button[role="tab"]';

/** @param {HTMLButtonElement} button */
const enabled = button => !button.disabled && button.getAttribute('aria-disabled') !== 'true';

/** @param {Element} group @returns {HTMLButtonElement[]} */
const buttons = group => Array.from(group.querySelectorAll(options));

/** @param {Element} group @param {HTMLButtonElement} [next] */
function select(group, next) {
  const tabs = group.getAttribute('role') === 'tablist';
  const state = tabs ? 'aria-selected' : 'aria-checked';
  const items = buttons(group);
  const before = items.find(item => item.getAttribute(state) === 'true');
  const current = next ?? before ?? items.find(enabled);
  const stop = current && enabled(current) ? current : items.find(enabled);
  for (const item of items) {
    item.tabIndex = item === stop ? 0 : -1;
    item.setAttribute(state, String(item === current));
    const id = tabs && item.getAttribute('aria-controls');
    if (id) {
      const panel = item.ownerDocument.getElementById(id);
      if (panel) panel.hidden = item !== current;
    }
  }
  return before !== current;
}

/**
 * Install after placing the controls. The returned function removes the listeners.
 * An inactive button keeps its aria-description and can still be read.
 * @param {Document | HTMLElement} root
 */
export function smallControls(root) {
  const undo = stopPressesWhenOff(root);
  root.querySelectorAll(groups).forEach(group => select(group));

  /** @param {Event} event */
  function click(event) {
    const button = event.target instanceof Element && event.target.closest('button');
    if (!button || !enabled(button)) return;
    if (button.matches('.switch[role="switch"], .checkbox[role="checkbox"]')) {
      button.setAttribute('aria-checked', String(button.getAttribute('aria-checked') !== 'true'));
    } else {
      const group = button.parentElement;
      if (!group?.matches(groups) || !button.matches('[role="radio"], [role="tab"]') || !select(group, button)) return;
    }
    button.dispatchEvent(new Event('change', { bubbles: true }));
  }

  /** @param {Event} event */
  function move(event) {
    if (!(event instanceof KeyboardEvent) || event.altKey || event.ctrlKey || event.metaKey) return;
    const current = event.target;
    if (!(current instanceof HTMLButtonElement) || !enabled(current)) return;
    const group = current.parentElement;
    if (!group?.matches(groups)) return;
    const items = buttons(group).filter(enabled);
    const at = items.indexOf(current);
    if (at < 0) return;
    let to;
    switch (event.key) {
      case 'Home': to = 0; break;
      case 'End': to = items.length - 1; break;
      case 'ArrowLeft':
      case 'ArrowUp': to = (at + items.length - 1) % items.length; break;
      case 'ArrowRight':
      case 'ArrowDown': to = (at + 1) % items.length; break;
      default: return;
    }
    event.preventDefault();
    items[to].focus();
    if (select(group, items[to])) items[to].dispatchEvent(new Event('change', { bubbles: true }));
  }

  root.addEventListener('click', click);
  root.addEventListener('keydown', move);
  return () => {
    root.removeEventListener('click', click);
    root.removeEventListener('keydown', move);
    undo();
  };
}

/**
 * A count belongs inside its label's button or link, with no tab stop of its own.
 * @param {HTMLElement} badge
 * @param {number} count
 */
export function setCount(badge, count) {
  badge.hidden = !(count > 0);
  badge.setAttribute('role', 'img');
  badge.textContent = badge.hidden ? '' : count > 99 ? '99+' : String(count);
  if (badge.hidden) badge.removeAttribute('aria-label');
  else badge.setAttribute('aria-label', String(count));
}
