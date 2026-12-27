import type { Column } from '../messages';

export const choices = (column?: Column) => column?.kind === 'typed' && column.list?.length ? column.list : undefined;
// Alt+F4 closes the window, and Ctrl+F4 is no key of a table.
const isF4 = ({ key, altKey, ctrlKey }: KeyboardEvent) => key === 'F4' && !altKey && !ctrlKey;
export const opensList = (event: KeyboardEvent) => isF4(event) || (event.altKey && event.key === 'ArrowDown');

export type PutList = (input: HTMLInputElement, arrow: HTMLElement, popup: HTMLElement,
  options: { read(): string[]; pick(text: string): void; at: Element }) => {
    show(): boolean;
    sync(): void;
    match(): number;
    close(): void;
    isOpen(): boolean;
    move(by: number): void;
    current(): number;
    to(index: number): void;
    takeOff(): void;
  };

const steps = new Map([['ArrowDown', 1], ['ArrowUp', -1], ['PageDown', 8], ['PageUp', -8]]);

export class Choice {
  readonly popup = document.createElement('div');
  private list?: ReturnType<PutList>;
  private texts?: string[];
  private moved = false;

  constructor(private readonly input: HTMLInputElement, private readonly arrow: HTMLElement,
    private readonly put: PutList, private readonly pick: (text: string) => void) {
    this.popup.className = 'list';
  }

  set(texts?: string[], reposition = false) {
    if (texts === this.texts && !(reposition && this.list?.isOpen())) return;
    const { list, input, arrow, popup } = this;
    const current = list && this.texts?.[list.current()];
    this.texts = texts;
    if (!texts) {
      list?.takeOff();
      this.list = undefined;
      popup.remove();
      arrow.remove();
      return;
    }
    const label = input.parentElement!;
    popup.setAttribute('aria-label', input.getAttribute('aria-label')!);
    if (!list) {
      label.append(arrow);
      label.after(popup);
      this.list = this.put(input, arrow, popup, {
        at: label, pick: this.pick,
        // Both the chevron and the keyboard start a fresh choice.
        read: () => {
          this.moved = false;
          return this.texts!;
        },
      });
    } else if (list.isOpen()) {
      const moved = this.moved;
      list.show();
      list.to(current === undefined ? -1 : texts.indexOf(current));
      this.moved = moved;
    }
  }

  show() { this.list?.show(); }
  isOpen() { return !!this.list?.isOpen(); }
  close() { this.list?.close(); }

  changed() {
    this.moved = false;
    if (this.list?.isOpen()) this.list.sync();
  }

  /** True if the list took this key. Enter and Tab still go to the editor after taking a choice. */
  handles(event: KeyboardEvent, typed: boolean, replace: (text: string) => void) {
    const { list, texts } = this, { key, altKey, ctrlKey } = event;
    if (!list?.isOpen() || !texts) return false;
    if (key === 'Escape') list.close();
    else if (isF4(event) || (altKey && key === 'ArrowUp') || key === 'Enter' || (key === 'Tab' && !ctrlKey)) {
      const text = texts[list.current()];
      const chosen = this.moved || (!typed && list.current() !== list.match());
      list.close();
      if (chosen && text !== undefined) replace(text);
      if (key === 'Enter' || key === 'Tab') return false;
    } else if (!opensList(event)) {
      const step = steps.get(key);
      if (!step) return ['Home', 'End', 'ArrowLeft', 'ArrowRight'].includes(key);
      list.move(step);
      this.moved = true;
    }
    event.preventDefault();
    return true;
  }
}
