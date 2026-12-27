// Opens a card that asks, and gives the one answer it gets.
import { ignoreHeldKey, ignoreSecondClick } from './held.js';

/** @typedef {'cancel' | 'second' | 'action'} Answer */

/** The card that is open, and what stops hearing for it. One asks at a time. @type {{ card: HTMLDialogElement, leave: () => void } | null} */
let asking = null;

/**
 * Opens the card on its Cancel, or on its only button. Escape is Cancel, a press outside is nothing.
 * @param {HTMLDialogElement} card
 * @param {(answer: Answer, returned: boolean) => void} answered called once, when the card has closed and the focus is back on
 *   what opened it. returned is false when that has left the page, and the caller places the focus.
 * @returns {(() => void) | null} closes it without an answer; null when another card is open, and then nothing has happened
 */
export function ask(card, answered) {
  if (asking?.card.matches(':modal')) return null;
  // One that left the page while it was open got no answer, and must hear nothing more.
  asking?.leave();
  const page = card.ownerDocument, opener = page.activeElement, ending = new AbortController(), heard = { signal: ending.signal, capture: true };
  const message = card.querySelector('.card-message');
  /** @returns {HTMLElement[]} */
  const answers = () => [...card.querySelectorAll('[data-answer]')].filter((each) => each instanceof HTMLElement);

  const leave = () => {
    ending.abort();
    changes.disconnect();
    asking = null;
  };

  /** @param {Answer} [answer] */
  const close = (answer) => {
    if (ending.signal.aborted) return;
    leave();
    message?.removeAttribute('tabindex');
    if (card.open) card.close();
    ignoreHeldKey(page);
    ignoreSecondClick(page);
    if (opener instanceof HTMLElement && opener !== page.body) opener.focus({ preventScroll: true });
    // Not whether it is there but whether it took the focus: one that is hidden now does not.
    const back = opener !== page.body && page.activeElement === opener;
    // The browser would leave it, for a while, on a button of the card that has closed.
    if (!back && page.activeElement instanceof HTMLElement) page.activeElement.blur();
    if (answer) answered(answer, back);
  };

  // Tab stops at a message only while there is more of it than is seen.
  const measure = () => {
    if (message?.toggleAttribute('tabindex', message.scrollHeight > message.clientHeight)) message.setAttribute('tabindex', '0');
  };

  const changes = new MutationObserver(measure);

  /** @param {KeyboardEvent} event */
  const onKey = (event) => {
    if (!card.matches(':modal')) return leave();
    const now = page.activeElement, onAnswer = answers().some((each) => each === now);
    if (event.key === 'Enter' || event.key === ' ') {
      // Held on from the press that opened the card, it would answer it.
      if (event.repeat) event.preventDefault();
      else if (event.key === 'Enter' && !onAnswer) {
        event.preventDefault();
        close('cancel');
      }
    } else if (event.key === 'Tab') {
      // Round inside. Past its last button the browser would leave the page for the window round it.
      const stops = [...(message?.hasAttribute('tabindex') ? [message] : []), ...answers()], at = stops.findIndex((each) => each === now);
      const next = stops.at(event.shiftKey ? (at < 0 ? -1 : at - 1) : (at + 1) % stops.length);
      event.preventDefault();
      if (next instanceof HTMLElement) next.focus();
    }
  };

  asking = { card, leave };
  // Taken out of the page while it was open and put back, it says that it is open and is not.
  if (card.open) card.close();
  card.showModal();
  ignoreSecondClick(page);
  measure();
  if (message) changes.observe(message, { childList: true, characterData: true, subtree: true });
  (answers().find((each) => each.dataset.answer === 'cancel') ?? answers()[0])?.focus();
  page.addEventListener('keydown', onKey, heard);
  card.addEventListener('cancel', (event) => {
    // The browser's own Escape would close the card with no answer.
    event.preventDefault();
    close('cancel');
  }, heard);
  card.addEventListener('mousedown', (event) => {
    // A press on the dark layer or beside the words takes the focus from the buttons. The words can still be selected.
    if (event.target instanceof Element && !event.target.closest('.card-message, button')) event.preventDefault();
  }, heard);
  card.addEventListener('click', (event) => {
    const pressed = event.target instanceof Element ? event.target.closest('[data-answer]') : null;
    const answer = pressed instanceof HTMLElement && pressed.getAttribute('aria-disabled') !== 'true' ? pressed.dataset.answer : undefined;
    if (answer === 'cancel' || answer === 'second' || answer === 'action') close(answer);
  }, heard);
  page.defaultView?.addEventListener('resize', measure, heard);
  return () => close();
}
