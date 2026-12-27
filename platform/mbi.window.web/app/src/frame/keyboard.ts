import { focusRoom } from './PageRoom';

const regions = '.top, .side, .page, .pane';
const last = new Map<Element, HTMLElement>();
const visible = (element: Element) => !element.closest('[hidden], [inert]') && element.checkVisibility({ visibilityProperty: true });
const stop = (element: HTMLElement) => element.tabIndex >= 0 && !element.matches('.edge, :disabled') && visible(element);

function first(region: Element) {
  const scope = region.matches('.page') ? region.querySelector('.page-room')! : region;
  return [...scope.querySelectorAll<HTMLElement>('button, input, select, textarea, a[href], [tabindex]')].find(stop);
}

// Only F6 and the sidebar over the page go back to a remembered stop.
function enter(region: Element | null, remember = true) {
  if (!region || !visible(region)) return false;
  const previous = remember && last.get(region);
  const current = remember && region.querySelector<HTMLElement>('[aria-current=page]');
  const target = previous && region.contains(previous) && stop(previous) ? previous : current && stop(current) ? current : first(region);
  if (target) target.focus();
  else if (region.matches('.page')) {
    focusRoom();
    // A banner or a dialog can also leave focus here. Only our own fallback waits for a new stop.
    if (held?.element.matches('.page-room')) held.waiting = true;
  } else return false;
  return true;
}

function cycle(event: KeyboardEvent) {
  if (event.key !== 'F6' || event.ctrlKey || event.altKey || event.metaKey) return;
  event.preventDefault();
  if (event.repeat || document.querySelector('.menu:popover-open, .list:popover-open, dialog[open]')) return;
  const order = document.querySelector('.frame[data-left]') ? ['.top', '.side', '.pane', '.page'] : ['.top', '.side', '.page', '.pane'];
  if (event.shiftKey) order.reverse();
  const at = order.findIndex(name => document.activeElement?.closest(name));
  for (let i = 1; i <= order.length; i++) {
    if (enter(document.querySelector(order[(at + i) % order.length]))) return;
  }
}

let held: { element: HTMLElement; region: Element; waiting?: boolean } | undefined;

function restore() {
  if (!held) return;
  const { element, region } = held;
  if (document.activeElement !== element && document.activeElement !== document.body) return;
  if (visible(element)) {
    if (held.waiting && document.activeElement === element) first(region)?.focus();
    return;
  }
  held = undefined;
  if (region.closest('[inert]')) enter(document.querySelector('.side'));
  else if (region.matches('.page')) enter(region, false);
  else if (!enter(region, false)) {
    const button = document.querySelector<HTMLElement>('.top-row > button[aria-pressed]');
    if (button && stop(button)) button.focus();
    else enter(document.querySelector('.top'), false);
  }
}

export function hearKeyboard() {
  document.addEventListener('keydown', cycle, true);
  document.addEventListener('focusin', ({ target }) => {
    const region = target instanceof HTMLElement && target.closest(regions);
    if (region && !target.matches('.edge, .page-room')) last.set(region, target);
    held = region && region.matches('.page, .pane') ? { element: target, region } : undefined;
  });
  document.addEventListener('focusout', ({ target }) => {
    // Edge still reports a removed element as connected during focusout. A click on empty space leaves it visible.
    queueMicrotask(() => {
      if (held && held.element === target && document.activeElement === document.body && visible(held.element)) held = undefined;
    });
  });
  new MutationObserver(restore).observe(document.body, {
    subtree: true, childList: true, attributes: true, attributeFilter: ['hidden', 'inert', 'data-expanded'],
  });
}

export function openPage() {
  if (document.activeElement === document.body && !enter(document.querySelector('.page'), false)) enter(document.querySelector('.side'));
}
