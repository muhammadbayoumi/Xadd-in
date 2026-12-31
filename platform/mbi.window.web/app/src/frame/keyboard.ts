import { focusRoom } from './PageRoom';

const regions = '.top, .side, .page, .pane';
const last = new Map<Element, HTMLElement>();
const visible = (element: Element) => !element.closest('[hidden], [inert]') && element.checkVisibility({ visibilityProperty: true });
const stop = (element: HTMLElement) => element.tabIndex >= 0 && !element.matches('.edge, :disabled') && visible(element);

const gridOf = (element?: Element | null) => element?.closest('.table')?.querySelector<HTMLElement>('.table-grid');

// The table of a half-typed cell. The table gives the focus on to the cell itself.
function halfTyped(region: Element) {
  const grid = gridOf(region.querySelector('.table-editor:not([hidden])'));
  return grid && stop(grid) ? grid : undefined;
}

// The table whose cursor the window had kept, until the user presses anything.
function kept(region: Element) {
  const grid = gridOf(region.querySelector('.table[data-kept]'));
  return grid && grid !== document.activeElement && stop(grid) ? grid : undefined;
}

function first(region: Element) {
  const scope = region.matches('.page') ? region.querySelector('.page-room')! : region;
  const stops = [...scope.querySelectorAll<HTMLElement>('button, input, select, textarea, a[href], [tabindex]')];
  const found = stops.find(stop), within = (rows: string) => stops.find(each => each.closest(rows) && stop(each));
  // A record with a focusable heading opens there so Enter cannot accidentally undo an edit.
  const intro = found?.closest('.record')?.querySelector<HTMLElement>('header h2[tabindex]');
  if (intro && visible(intro)) return intro;
  // A table goes before the button in its own heading, so the arrows move in it at once.
  const grid = gridOf(found);
  // So does a record's row: in its heading, Enter pressed twice would undo an edit.
  const field = found?.closest('.record') && (within('.record [aria-current=true]') ?? within('.record tbody'));
  return halfTyped(region) ?? (grid && stop(grid) ? grid : field || found);
}

// Only F6 and the sidebar go back to a remembered stop. Without it the focus is given by the rule, and not by the user.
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
  if (!remember && held) held.given = true;
  return true;
}

function cycle(event: KeyboardEvent) {
  moved();
  if (event.key !== 'F6' || event.ctrlKey || event.altKey || event.metaKey) return;
  event.preventDefault();
  if (event.repeat || document.querySelector('.menu:popover-open, .list:popover-open, dialog[open]')) return;
  const paneFirst = document.querySelector('.frame[data-left], .frame[data-stack="top"]');
  const order = paneFirst ? ['.top', '.side', '.pane', '.page'] : ['.top', '.side', '.page', '.pane'];
  if (event.shiftKey) order.reverse();
  const at = order.findIndex(name => document.activeElement?.closest(name));
  for (let i = 1; i <= order.length; i++) {
    if (enter(document.querySelector(order[(at + i) % order.length]))) return;
  }
}

// waiting: for the page's first stop. given: by the rule, and the user has done nothing there yet.
let held: { element: HTMLElement; region: Element; waiting?: boolean; given?: boolean } | undefined;
const moved = () => {
  if (held) held.given = false;
  for (const table of document.querySelectorAll('.table[data-kept]')) table.removeAttribute('data-kept');
};

function restore(changes: MutationRecord[]) {
  if (!held) return;
  // PageRoom.tsx gives its room the focus while the body is covered. It has nothing to wait for before the body is back.
  if (held.element.matches('.page-room') && changes.some(({ type, target }) =>
    type === 'attributes' && target instanceof HTMLElement && target.matches('.page-body') && !target.inert)) held.waiting = true;
  const { element, region } = held;
  if (document.activeElement !== element && document.activeElement !== document.body) return;
  if (visible(element)) {
    if (document.activeElement !== element) return;
    if (held.waiting) enter(region, false);
    // A cell that is open has the keys already. The table's own focus would close it.
    else if (held.given && !element.matches('.table-editor *')) (halfTyped(region) ?? kept(region))?.focus({ preventScroll: true });
    return;
  }
  held = undefined;
  // A press ends the typing in a cell before the press itself is heard. The page must not move under it.
  const grid = element.matches('.table-editor *') && gridOf(element);
  if (grid && visible(grid)) return grid.focus({ preventScroll: true });
  if (region.closest('[inert]')) enter(document.querySelector('.side'));
  else if (region.matches('.page')) enter(region, false);
  else if (!enter(region, region.matches('.side'))) {
    const button = document.querySelector<HTMLElement>('.top-row > button[aria-pressed]');
    if (button && stop(button)) button.focus();
    else enter(document.querySelector('.top'), false);
  }
}

export function hearKeyboard() {
  document.addEventListener('keydown', cycle, true);
  document.addEventListener('mousedown', moved, true);
  document.addEventListener('focusin', ({ target }) => {
    const region = target instanceof HTMLElement && target.closest(regions);
    if (region && !target.matches('.edge, .page-room')) last.set(region, (target.matches('.table-editor *') && gridOf(target)) || target);
    held = region && (region.matches('.page, .pane') || target.matches('.edge')) ? { element: target, region } : undefined;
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
