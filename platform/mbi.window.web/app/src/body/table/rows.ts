import type { RowStatus, TableHead } from '../messages';

export type Head = TableHead & { problems?: string[] };
type Point = { x: number; y: number };
type OpenMenu = (menu: HTMLElement, at: Point, options: { row?: 'first'; by: Element; closed(): void }) => () => void;

export function rowWords(row: RowStatus) {
  return [row.reason, row.says].filter(Boolean).join('\n') || undefined;
}

function disabled(button: HTMLElement, reason?: string) {
  if (reason) {
    button.setAttribute('aria-disabled', 'true');
    button.setAttribute('aria-description', reason);
  } else {
    button.removeAttribute('aria-disabled');
    button.removeAttribute('aria-description');
  }
}

export function nameBin(button: HTMLButtonElement, head: Head, row: RowStatus, cells: { text: string }[]) {
  const keys = head.keys?.length ? head.keys : [0];
  const name = keys.map(at => cells[at]?.text).join(', ');
  button.setAttribute('aria-label', 'Delete row ' + name);
  disabled(button, head.deleteOff ?? (row.state === 'deleting' ? head.deleting : undefined));
}

// One menu across all tables. openMenu returns focus before the button receives its click.
export class RowMenu {
  private readonly menu = document.createElement('div');
  private close?: () => void;

  constructor(private readonly open: OpenMenu) {
    this.menu.className = 'menu';
    this.menu.setAttribute('role', 'menu');
  }

  show(owner: HTMLElement, by: Element, point: Point, keyboard: boolean, icon: Element, count: number, off: string | undefined, take: () => void) {
    this.close?.();
    const button = document.createElement('button'), words = document.createElement('span'), key = document.createElement('kbd');
    button.setAttribute('role', 'menuitem');
    button.dataset.kind = 'danger';
    button.setAttribute('aria-keyshortcuts', 'Delete');
    button.tabIndex = -1;
    words.textContent = count > 1 ? 'Delete ' + count + ' rows' : 'Delete row';
    key.textContent = 'Delete';
    key.setAttribute('aria-hidden', 'true');
    button.append(icon, words, key);
    disabled(button, off);
    if (!off) button.addEventListener('click', take, { once: true });
    this.menu.replaceChildren(button);
    owner.append(this.menu);
    this.close = this.open(this.menu, point, { row: keyboard ? 'first' : undefined, by, closed: () => {
      this.close = undefined;
      this.menu.remove();
    } });
  }

  leave(owner: HTMLElement) {
    if (this.menu.parentElement === owner) this.close?.();
  }
}

export class Problems {
  private previous: string[] = [];
  private readonly list = document.createElement('div');

  constructor(caption: HTMLElement) {
    this.list.setAttribute('role', 'list');
    this.list.className = 'table-problems';
    this.list.hidden = true;
    caption.after(this.list);
  }

  show(messages: string[] = [], status: HTMLElement, error: () => Element) {
    if (messages.length === this.previous.length && messages.every((text, i) => text === this.previous[i])) return;
    const old = [...this.previous];
    const added = messages.filter(text => {
      const at = old.indexOf(text);
      if (at === -1) return true;
      old.splice(at, 1);
      return false;
    });
    this.previous = messages;
    if (added.length) status.textContent = added.join('\n');
    this.list.hidden = !messages.length;
    this.list.replaceChildren();
    const append = (text: string) => {
      const row = document.createElement('div');
      row.setAttribute('role', 'listitem');
      row.append(error(), text);
      this.list.append(row);
    };
    messages.slice(0, 3).forEach(append);
    if (messages.length <= 3) return;
    const more = document.createElement('button');
    more.className = 'button';
    more.dataset.kind = 'quiet';
    more.textContent = 'and ' + (messages.length - 3) + ' more';
    more.addEventListener('click', () => {
      more.remove();
      messages.slice(3).forEach(append);
    });
    this.list.append(more);
  }
}
