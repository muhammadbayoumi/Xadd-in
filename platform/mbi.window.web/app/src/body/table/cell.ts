import { Choice } from './choice';
import { pasteLine } from './clipboard';
import type { PutList } from './choice';
import type { Cell } from './selection';

// Edge puts the first character into the element focused during keydown. The Arabic lam-alef key
// gives Unidentified. For a Japanese or Chinese input method, open with F2 or a click first.
export function startsTyping({ key, ctrlKey, shiftKey }: KeyboardEvent) {
  return !ctrlKey && !(shiftKey && key === ' ') && ([...key].length === 1 || ['Unidentified', 'Dead', 'Process'].includes(key));
}

// A single-line input strips CR and LF on assignment.
const intoBox = (text: string) => text.replaceAll('\n', '\u2028').replaceAll('\r', '\u2029');
const fromBox = (text: string) => text.replaceAll('\u2028', '\n').replaceAll('\u2029', '\r');

export class Editor {
  readonly label = document.createElement('label');
  private readonly input = document.createElement('input');
  private changed = false;
  private opened = '';
  private composing = false;
  private timer = 0;
  private sent?: string;
  spot?: Cell;
  readonly choice: Choice;

  constructor(card: HTMLElement, private readonly draft: (cell: Cell, text: string, open: boolean) => void, leave: () => void,
    arrow: HTMLElement, put: PutList, take: () => void, private readonly closed: () => void) {
    const { label, input } = this;
    label.className = 'input table-editor';
    label.hidden = true;
    Object.assign(input, { type: 'text', dir: 'auto', spellcheck: false, autocomplete: 'off', maxLength: 32767, tabIndex: -1 });
    label.append(input);
    this.choice = new Choice(input, arrow, put, (text) => {
      this.replace(text);
      take();
    });
    card.append(label);
    input.addEventListener('blur', (event) => {
      // When the window itself lost the keyboard, Edge still has this input as the active element.
      if (!this.spot || document.activeElement === input) return;
      if (event.relatedTarget) return leave();
      // Leaving an embedded document clears its active element before it reports the loss of focus.
      const spot = this.spot;
      queueMicrotask(() => {
        if (this.spot === spot && document.hasFocus() && document.activeElement !== input) leave();
      });
    });
    input.addEventListener('paste', pasteLine);
    input.addEventListener('compositionstart', () => { this.composing = true; });
    input.addEventListener('compositionend', () => {
      this.composing = false;
      this.choice.changed();
      this.schedule();
    });
    input.addEventListener('input', (event) => {
      // The one box serves every cell, and Edge still undoes what was typed in the cell before: here that changes nothing.
      if (!this.changed && (event as InputEvent).inputType.startsWith('history') && input.value === this.opened) return;
      input.removeAttribute('aria-invalid');
      this.changed = true;
      if (!this.composing) this.choice.changed();
      this.schedule();
    });
  }

  insert(text: string) {
    if (document.activeElement === this.input) document.execCommand('insertText', false, intoBox(text));
  }

  // A replayed key has no browser default. Apply it only to the box that the table just opened.
  replay(event: KeyboardEvent) {
    const { input } = this;
    if (document.activeElement !== input) return;
    if (startsTyping(event) && [...event.key].length === 1) return this.insert(event.key);
    if (event.ctrlKey && event.keyCode === 65) return input.select();
    switch (event.key) {
      case 'Backspace': return document.execCommand('delete');
      case 'Delete': return document.execCommand('forwardDelete');
      case 'Home': case 'End': case 'ArrowLeft': case 'ArrowRight': {
        const left = event.key === 'ArrowLeft', start = input.selectionStart!, end = input.selectionEnd!;
        const back = left !== input.matches(':dir(rtl)');
        const anchor = input.selectionDirection === 'backward' ? end : start;
        const caret = input.selectionDirection === 'backward' ? start : end;
        const at = event.key === 'Home' ? 0 : event.key === 'End' ? input.value.length :
          !event.shiftKey && start !== end ? (back ? start : end) : Math.max(0, caret + (back ? -1 : 1));
        if (event.shiftKey) input.setSelectionRange(Math.min(anchor, at), Math.max(anchor, at), at < anchor ? 'backward' : 'forward');
        else input.setSelectionRange(at, at);
      }
    }
  }

  private replace(text: string) {
    if (this.input.value === intoBox(text)) return;
    this.input.select();
    document.execCommand('insertText', false, intoBox(text));
  }

  private schedule() {
    clearTimeout(this.timer);
    if (!this.spot || !this.changed || this.composing) return;
    this.timer = window.setTimeout(() => {
      const text = fromBox(this.input.value);
      if (this.spot && !this.composing && this.sent !== text) {
        this.sent = text;
        this.draft(this.spot, text, true);
      }
    }, 300);
  }

  prepare(spot: Cell, name: string, decimal: boolean, wrong: boolean, value: string, restored?: string) {
    const { input } = this;
    this.spot = spot;
    this.sent = restored;
    this.changed = restored !== undefined;
    input.setAttribute('aria-label', name);
    input.inputMode = decimal ? 'decimal' : 'text';
    if (wrong && !this.changed) input.setAttribute('aria-invalid', 'true');
    else input.removeAttribute('aria-invalid');
    input.value = intoBox(restored ?? value);
    this.opened = input.value;
  }

  show(select: boolean) {
    const { input } = this;
    this.label.hidden = false;
    if (!this.changed || document.activeElement === document.body) input.focus({ preventScroll: true });
    input.setSelectionRange(select ? 0 : input.value.length, input.value.length);
  }

  /** A restored draft may have opened while another control held the keyboard. */
  resume() {
    if (this.spot) this.input.focus({ preventScroll: true });
  }

  get busy() {
    return this.changed || this.composing;
  }

  get text() {
    return fromBox(this.input.value);
  }

  /** Leaving a page, or losing the new-row line, leaves the latest draft open in the session. */
  suspend(force = false) {
    const text = this.text;
    if (this.spot && this.busy && (force || this.sent !== text)) this.draft(this.spot, text, true);
    this.sent = undefined;
    this.close(true, false);
  }

  close(cancel: boolean, back: boolean) {
    const text = !cancel && this.changed ? fromBox(this.input.value) : undefined;
    if (text === undefined && !back && this.sent !== undefined) this.draft({ row: 0, column: '' }, '', false);
    this.choice.set();
    if (this.spot) this.closed();
    this.spot = undefined;
    this.composing = false;
    clearTimeout(this.timer);
    this.label.hidden = true;
    return text;
  }

  /** True when the grid should take the text and handle this key. Leave editing commands to the input. */
  leaves(event: KeyboardEvent) {
    if (this.composing || this.choice.handles(event, this.changed, (text) => this.replace(text))) return false;
    const { key, ctrlKey, code } = event, { input } = this;
    const start = input.selectionStart, end = input.selectionEnd, length = input.value.length;
    if (ctrlKey && (code === 'Digit0' || code === 'Numpad0')) {
      event.preventDefault();
      input.select();
      document.execCommand('delete');
      return false;
    }
    switch (key) {
      case 'ArrowLeft': case 'ArrowRight':
        return !event.altKey && start === end && start === ((key === 'ArrowLeft') === input.matches(':dir(rtl)') ? length : 0);
      case 'Home': case 'End': return start === 0 && end === length;
      case 'PageUp': case 'PageDown':
        if (!this.changed) return true;
        event.preventDefault();
        return false;
      case 'Tab': return !ctrlKey;
      case 'Enter': case 'Escape': case 'ArrowUp': case 'ArrowDown': return true;
      case 'F2': case 'F4': if (!event.altKey) event.preventDefault();
    }
    return false;
  }
}
