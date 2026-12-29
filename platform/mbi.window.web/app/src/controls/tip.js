// One tooltip for a whole page: the name of a control that shows only an icon, its shortcut, why it is off, or words that are
// cut. It types nothing of its own: it reads what the control has already.
import { place, watchToClose } from './place.js';

/** How long the pointer or the focus rests before it comes, and how long after both have left it goes: Fluent's number. */
const WAIT = 250;

let ids = 0;

/** @param {Element} control */
const isRow = (control) => (control.getAttribute('role') ?? '').startsWith('menuitem');

/** The words a control cannot show whole, read from the layout as it is now. @param {Element} control */
function cutWords(control) {
  const cut = [control, ...control.querySelectorAll('*')].find((part) =>
    part.clientWidth > 0 && part.scrollWidth > part.clientWidth && (part.textContent ?? '').trim() !== '');
  return cut?.textContent?.trim() ?? '';
}

/**
 * What the tooltip of a control says, or null for none.
 * @param {HTMLElement} control
 */
function textsOf(control) {
  const reason = control.getAttribute('aria-disabled') === 'true' ? control.getAttribute('aria-description') ?? '' : '';
  const cut = cutWords(control);
  // A row of a menu shows its words and its shortcut already.
  if (isRow(control)) return cut || reason ? { name: cut, key: '', reason } : null;
  // What is seen of it: the title inside an icon's picture is no word of the button.
  const { tip, key = '' } = control.dataset, words = control.innerText.trim();
  const own = tip ?? (words === '' ? control.getAttribute('aria-label') ?? '' : cut);
  const name = own || (key || reason ? words : '');
  return name || reason ? { name, key, reason } : null;
}

/**
 * Shows the tooltips of every control under root: each button, and each element with data-tip. The function it gives takes
 * them back. Called once for a page.
 * @param {Document | HTMLElement} root
 * @returns {() => void}
 */
export function showTips(root) {
  const page = root instanceof Document ? root : root.ownerDocument, ending = new AbortController();
  const heard = { signal: ending.signal, capture: true };
  // Everything is heard on the whole page, so that the pointer that leaves root and an Escape outside it are heard too.
  /** @param {EventTarget | null} target @returns {HTMLElement | null} */
  const controlOf = (target) => {
    const control = target instanceof Element ? target.closest('button, [data-tip]') : null;
    return control instanceof HTMLElement && root.contains(control) ? control : null;
  };
  /** @type {{ control: HTMLElement, box: HTMLElement, hide: () => void } | null} */
  let shown = null;
  /** The control under the pointer, and below it the one the keyboard is on. @type {HTMLElement | null} */
  let pointed = null;
  /** @type {HTMLElement | null} */
  let focused = null;
  /** Put away by a press or by Escape, each until the pointer or the focus comes to it again. @type {Set<HTMLElement>} */
  const away = new Set();
  /** Whether the pointer moved last, or the focus. */
  let pointerLast = true;
  let timer = 0;

  /** @param {HTMLElement} control */
  const show = (control) => {
    const texts = control.checkVisibility() && !control.matches('[aria-expanded="true"]:is([aria-haspopup], [aria-controls])') ? textsOf(control) : null;
    if (texts === null) return;
    const box = page.createElement('div'), had = control.getAttribute('aria-describedby');
    box.className = 'tip';
    box.setAttribute('role', 'tooltip');
    box.popover = 'manual';                  // an auto one would close the menu that is open
    /** @type {string[]} */
    const adds = [];
    /** A part of the tooltip, as text. One that adds to the control's name is tied to it. @param {string} text @param {string} [name] */
    const part = (text, name) => {
      const made = page.createElement('span');
      made.textContent = text;
      if (name) {
        made.className = name;
        made.id = `tip-${++ids}`;
        adds.push(made.id);
      }
      box.append(made);
      return made;
    };
    if (texts.name) part(texts.name);
    if (texts.key) part(texts.key, 'tip-key');
    if (texts.reason) part(texts.reason, 'tip-reason');
    // aria-describedby takes the place of aria-description, so a description that is not shown here is kept beside the rest.
    const kept = control.getAttribute('aria-description');
    if (adds.length > 0 && kept && !texts.reason) part(kept, 'tip-kept').hidden = true;
    const tied = [had, ...adds].filter(Boolean).join(' ');
    if (adds.length > 0) control.setAttribute('aria-describedby', tied);

    const changes = new MutationObserver(() => putAway(control));
    const hide = () => {
      stopWatching();
      changes.disconnect();
      if (adds.length > 0 && control.getAttribute('aria-describedby') === tied) {
        if (had === null) control.removeAttribute('aria-describedby');
        else control.setAttribute('aria-describedby', had);
      }
      box.remove();
      shown = null;
    };
    // Inside an open dialog, since everything outside it is out of the pointer's reach.
    (control.closest('dialog') ?? page.body).append(box);
    box.showPopover();
    // A vertical resize handle spans the work area. Its hint must sit alongside it.
    const beside = control.matches('[role="separator"][aria-orientation="vertical"]') ? control
      : isRow(control) ? control.closest('[role="menu"]') ?? undefined : undefined;
    place(box, control, { gap: 6, line: 'centre', beside });
    const stopWatching = watchToClose(box, control, () => putAway(control));
    changes.observe(control, { subtree: true, childList: true, characterData: true, attributes: true,
      attributeFilter: ['aria-label', 'aria-disabled', 'aria-description', 'aria-expanded', 'aria-pressed', 'aria-checked', 'aria-selected', 'aria-valuenow', 'data-tip', 'data-key'] });
    shown = { control, box, hide };
  };

  /** Hides it at once, and keeps it away. @param {HTMLElement | null} control */
  const putAway = (control) => {
    clearTimeout(timer);
    if (control) away.add(control);
    shown?.hide();
  };

  // Where the pointer rests on one control and the keyboard is on another, what moved last has the tooltip, if it has one.
  const rest = () => {
    clearTimeout(timer);
    const wanted = (pointerLast ? [pointed, focused] : [focused, pointed]).find((each) => each !== null && !away.has(each) && textsOf(each) !== null) ?? null;
    if (wanted === (shown?.control ?? null)) return;
    timer = setTimeout(() => {
      shown?.hide();
      if (wanted) show(wanted);
    }, WAIT);
  };

  page.addEventListener('pointerover', (event) => {
    // On the tooltip itself it still rests on the control.
    const next = shown && event.target instanceof Node && shown.box.contains(event.target) ? shown.control : controlOf(event.target);
    if (next === pointed) return;
    pointed = next;
    pointerLast = true;
    if (next) away.delete(next);
    rest();
  }, heard);
  page.addEventListener('pointerout', (event) => {
    // Out of the window.
    if (!(event instanceof PointerEvent) || event.relatedTarget !== null) return;
    pointed = null;
    rest();
  }, heard);
  page.addEventListener('focusin', (event) => {
    // The browser knows whether the keyboard brought it, also from outside the page. A press's focus opens none.
    focused = event.target instanceof Element && event.target.matches(':focus-visible') ? controlOf(event.target) : null;
    if (focused) {
      pointerLast = false;
      away.delete(focused);
    }
    rest();
  }, heard);
  page.addEventListener('focusout', () => {
    focused = null;
    rest();
  }, heard);
  // A press by the pointer or by a key.
  for (const press of ['pointerdown', 'click']) page.addEventListener(press, (event) => putAway(controlOf(event.target)), heard);
  // What takes an open tooltip away also stops one that is on its way.
  const stop = () => clearTimeout(timer);
  page.addEventListener('scroll', stop, heard);
  // A menu or a card that closes takes its controls along, and leaves them in the page.
  for (const closing of ['toggle', 'close']) page.addEventListener(closing, () => { if (shown && !shown.control.checkVisibility()) putAway(shown.control); }, heard);
  for (const change of ['resize', 'blur']) page.defaultView?.addEventListener(change, stop, { signal: ending.signal });
  page.addEventListener('keydown', (event) => {
    // The press of a button that is off never becomes a click.
    if (event.key === 'Enter' || event.key === ' ') putAway(controlOf(event.target));
    if (event.key !== 'Escape' || shown === null) return;
    const { control } = shown;
    putAway(control);
    // Of the control with the focus, this Escape was for the tooltip alone, and the next one is for what is behind it. The
    // browser's own Escape is stopped too, which would close a card. Anywhere else the key has its own work to do.
    if (!control.contains(page.activeElement)) return;
    event.preventDefault();
    event.stopImmediatePropagation();
  }, heard);

  return () => {
    ending.abort();
    putAway(null);
  };
}
