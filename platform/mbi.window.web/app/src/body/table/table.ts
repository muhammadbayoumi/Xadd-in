// One table on the page, with no React: the header, the rows in view and the look of the new-row line. It keeps what the window
// sent, and works out only where things stand. Text goes in as text.
import { openTab, type BodyToPage, type Column, type RowStatus, type More } from '../messages';
import { shapes } from '../../lucide';
import { Selection } from './selection';
import { copy, copiedColumns, textOf } from './clipboard';
import type { Cell as Spot } from './selection';
import { Editor, startsTyping } from './cell';
import { choices, opensList } from './choice';
import type { PutList } from './choice';
import { nextEdit, nextLine, received, Unanswered } from './edits';
import { nameBin, Problems, rowWords } from './rows';
import type { Head, RowMenu } from './rows';

type Operation = 'paste' | 'fill' | 'clear';
const added = 'New, not saved yet'; // As the window says it: TableEditorWords.AddedRow.
const early = 'The new row is still being added. Copy it again in a moment.';
const fewer = 'Choose fewer rows: 10,000 at most at once.';
const copiedFor = 2000; // How long the Copy button reads that the table is copied.

interface Send {
  range(name: Operation, rows: number[], columns: string[]): boolean;
  delete(rows: number[]): boolean;
  select(cell: Spot & { here: boolean; went?: boolean }): void;
  add(row: number, edit: number): void;
  draft(cell: Spot, text: string, open: boolean): void;
  typed(cell: Spot, text: string, edit: number, back: boolean): void;
  /** A cell that was open is not any more. What it took is sent after this. */
  closed(): void;
  drawn(): void;
  /** The Copy button was pressed: the whole table's text goes to the clipboard. It refuses where the browser does. */
  copy(text: string): Promise<void>;
  /** The page's own line says words, which stand there until they are closed. */
  line(words: string): void;
}

const rowHeight = 34; // v26. Always the same, so a row stands at its number times this, and nothing is measured.
const minimumView = 2 * rowHeight; // The heading and one whole row.
const around = 8; // Rows kept in the page above and below those in view.
const pad = 16; // A cell's two sides.
const spare = 4; // What each cell gives up of them where the columns lack room, for no scrollbar or for more in sight beside it: table.css, data-tight.
const closer = [8, 7, 6]; // And where that is still not enough, the most that brings one more column whole into sight (issue 2543).
const signRoom = 20; // The sign, and what is free before it.
const arrowRoom = (column: Column) => choices(column) ? 23 : 0; // Up to the arrow, which is 28 wide and stands 3 in from the cell's edge.
// A number stands at the right, and its sign in the free room before it. Every other sign stands after its text.
const signBefore = (column: Column, side: string = column.side) => side === 'right' && !choices(column);
const leastWidth = 40;
const leftWidth = 34; // The narrow column with the new row's star.
const closeLeft = 18, closeBin = 24; // It, and the bin's, where the columns stand closer: the star is 16, and a press needs 24.
const nameShare = 0.3; // Most of the width that the first column keeps while the others scroll: today's window (issue 1850).
const still = 4; // How far a hand moves in a click that is no drag: Windows' own SM_CXDRAG at 100 %.
const dragTime = 50; // Between two steps of a drag that has left the table.
// The part in sight of the cell that a press begins on, taken before any table hears the press: the press can move the rows.
let begun: { left: number; top: number; right: number; bottom: number } | undefined;
document.addEventListener('mousedown', ({ target }) => {
  const cell = target instanceof Element ? target.closest('.table-grid td') : null, card = cell?.closest('.table-card');
  begun = undefined;
  if (!cell || !card) return;
  const { left, top, right, bottom } = cell.getBoundingClientRect(), box = card.getBoundingClientRect(), page = card.closest('.table')!.parentElement!.getBoundingClientRect();
  // The head, the keys and the bins stay in view, and hide what scrolls under them.
  const edge = cell.matches('.table-left, .table-key') ? null : cell.parentElement!.querySelector('.table-edge'), bin = cell.parentElement!.querySelector('.table-action');
  begun = {
    left: Math.max(left, edge?.getBoundingClientRect().right ?? left),
    top: Math.max(top, box.top + card.clientTop + rowHeight, page.top),
    right: Math.min(right, bin?.getBoundingClientRect().left ?? right, box.left + card.clientLeft + card.clientWidth),
    bottom: Math.min(bottom, box.top + card.clientTop + card.clientHeight, page.bottom),
  };
}, true);
let tables = 0; // Two tables can have one title, so each names its current cell by a number of its own.
const tail = 6; // Characters that a name cut in the middle keeps of its end: the same.

type Cell = { text: string } & More;
interface Row extends RowStatus {
  cells: Cell[];
}
interface Line {
  bin?: HTMLButtonElement;
  element: HTMLTableRowElement;
  cells: HTMLTableCellElement[];
}
type Fault = 'error' | 'warning';

const signs: Record<Fault, string> = { error: 'circle-x', warning: 'triangle-alert' };

// An icon is made once and copied. The browser reads the shapes as HTML, which knows an <svg> without its address.
const made = new Map<string, Element>();
function sign(fault: Fault | 'chevron-down' | 'trash-2' | 'plus'): Element {
  let icon = made.get(fault);
  if (!icon) {
    const shape = fault === 'error' || fault === 'warning' ? signs[fault] : fault;
    const parts = shapes[shape].map(({ tag, fields }) => `<${tag} ${Object.entries(fields).map(([name, value]) => `${name}="${value}"`).join(' ')}/>`);
    const text = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${parts.join('')}</svg>`;
    icon = new DOMParser().parseFromString(text, 'text/html').body.firstElementChild!;
    if (fault === 'error' || fault === 'warning') icon.setAttribute('data-sign', fault);
    made.set(fault, icon);
  }
  return document.importNode(icon, true);
}

const isNumber = (text: string) => /^[\p{Nd}\s.,+\-\u2212\u066b\u066cEe]+$/u.test(text) && /\p{Nd}/u.test(text);
const worse = (one?: Fault, other?: Fault): Fault | undefined => (one === 'error' || other === 'error' ? 'error' : one ?? other);
const faultOf = (cell: Cell): Fault | undefined => (cell.state === 'refused' ? 'error' : cell.mark);
const lines = (...texts: (string | undefined)[]) => texts.filter(Boolean).join('\n') || undefined;

function set(element: Element, name: string, value: string | undefined) {
  if (value === undefined) element.removeAttribute(name);
  else if (element.getAttribute(name) !== value) element.setAttribute(name, value);
}

/** The words an element says, to the tooltip and to a screen reader. */
function say(element: Element, words: string | undefined) {
  set(element, 'data-tip', words);
  set(element, 'aria-description', words);
}

/** The font an element's text has, as a canvas takes it. The short form is empty where digits have one width. */
function fontOf(element: Element) {
  const { fontStyle, fontWeight, fontSize, fontFamily } = getComputedStyle(element);
  return `${fontStyle} ${fontWeight} ${fontSize} ${fontFamily}`;
}

function make<Tag extends keyof HTMLElementTagNameMap>(tag: Tag, name: string, parent?: Element): HTMLElementTagNameMap[Tag] {
  const element = document.createElement(tag);
  if (name) element.className = name;
  parent?.append(element);
  return element;
}

const sizeOf = ({ clientWidth, clientHeight }: HTMLElement) => `${clientWidth} ${clientHeight}`;

export class Table {
  // Several cards share one page scroll. On a new size only the last cell brought into view moves it, if it was in sight before. The
  // browser scrolls by itself too when a card has a new height, so the places after it do not tell what was in sight.
  private static readonly pages = new WeakMap<HTMLElement, { card: HTMLElement; seen: boolean; size: string }>();
  private head!: Head;
  private readonly problems: Problems;
  private pressedBin?: HTMLButtonElement;
  private get actionWidth() { return this.head.deletes ? (this.nearer ? closeBin : rowHeight) : 0; }

  private readonly caption: HTMLElement;
  private readonly lists: HTMLElement[] = [];
  private readonly card: HTMLElement;
  private readonly sizes: ResizeObserver;
  private sizing = 0;
  private viewHeight = 0;
  private viewWidth = 0;
  // The cursor went to a cell while something hid the page: a press on the expanded drawing. The cell comes into view with the page.
  private owed = false;
  private readonly pen = document.createElement('canvas').getContext('2d')!;
  private readonly widths = new Map<string, number>();
  private columns: Column[] = [];
  private order: number[] = [];
  private rows = new Map<number, Row>();
  private readonly drawn = new Map<number, Line>();
  // The least width of each column, and whether one of its cells has a sign, which all of them then make room for.
  private least: number[] = [];
  private titles: number[] = [];
  private signed: boolean[] = [];
  private numbered = false;
  private grid: HTMLTableElement | null = null;
  private body!: HTMLTableSectionElement;
  private over!: HTMLTableRowElement;
  private under!: HTMLTableRowElement;
  private empty: HTMLTableRowElement | null = null;
  private heads: HTMLTableCellElement[] = [];
  private cols: HTMLElement[] = [];
  private fonts = { typed: '', italic: '', head: '', total: '' };
  // The canvas gives its font back in words of its own, so what was set last is kept here.
  private font = '';
  // How wide the first column is, and whether a name may have to be cut in it.
  private nameRoom = 0;
  private titleRoom = 0;
  private fitted = '';
  private sides = pad;
  // The columns stand closer than data-tight has them, with a long title on two lines. That one's least width, for each column.
  private nearer = false;
  private folded: number[] = [];
  private readonly picked = new Selection();
  private id = '';
  private error = false;
  private readonly cursorId = `table-cursor-${++tables}`;
  private readonly words: HTMLElement;
  private newRow: HTMLTableRowElement | null = null;
  // Where each column begins, and where the last one ends.
  private starts: number[] = [0];
  private fixed = 1;
  // The columns that what stays at the sides covers in part.
  private covered: number[] = [];
  // What the window was told last, and whether it is told with the next picture.
  private told?: Spot & { here: boolean };
  private here = false;
  private lineId = 0;
  private oldLine = 0;
  private readOnly?: string;
  private deferred?: () => boolean;
  private suspended?: BodyToPage['table']['draft'];
  // Only rows never seen in the session order belong here. Keep any explanation until the row leaves.
  private readonly local = new Map<number, string[]>();
  private telling = 0;
  private stopDrag = () => {};

  private readonly editor: Editor;
  private readonly arrow = make('button', 'dropdown-chevron');
  private readonly add = make('button', 'button');
  private readonly addWords = document.createTextNode('');
  // The Copy button over the table, where the window gives its words. It reads that the table is copied until copyTimer ends.
  private readonly copyAll = make('button', 'button');
  private readonly copyWords = document.createTextNode('');
  private copyTimer = 0;
  private readonly heading = document.createTextNode('');
  private kinds?: HTMLElement;
  private readonly pending = new Unanswered();
  private readonly status: HTMLElement;
  private readonly events = new AbortController();
  private reason = '';
  private gone = '';
  private first = true;
  private typed: number[] = [];

  constructor(private readonly root: HTMLElement, readonly page: string, private readonly send: Send, put: PutList, private readonly menu: RowMenu) {
    root.className = 'table';
    this.caption = make('div', 'table-caption', root);
    this.problems = new Problems(this.caption);
    this.caption.append(this.heading);
    this.add.dataset.kind = 'add';
    this.add.append(sign('plus'), this.addWords);
    this.add.addEventListener('click', () => {
      if (this.add.hasAttribute('aria-disabled')) return;
      this.finish();
      this.flush();
      this.addRow();
    });
    this.copyAll.append(this.copyWords);
    this.copyAll.addEventListener('click', () => this.copyWhole());
    this.card = make('div', 'table-card', root);
    this.words = make('div', 'table-words', root);
    // A screen reader has them from the cell.
    this.words.setAttribute('aria-hidden', 'true');
    this.words.hidden = true;
    this.status = make('div', 'table-status', root);
    this.status.setAttribute('role', 'status');
    const { arrow } = this;
    arrow.tabIndex = -1;
    arrow.setAttribute('aria-hidden', 'true');
    arrow.append(sign('chevron-down'));
    arrow.addEventListener('mousedown', (event) => event.preventDefault());
    arrow.addEventListener('click', () => {
      if (!this.editor.spot) this.openList();
    });
    this.editor = new Editor(this.card, (cell, text, open) => {
      this.flush();
      send.draft(cell, text, open);
    }, () => this.finish(), arrow, put, () => this.finish(false, true), send.closed);
    const options = { signal: this.events.signal, capture: true };
    document.addEventListener('keydown', () => this.dismiss(), options);
    document.addEventListener('mousedown', (event) => {
      this.dismiss();
      // The card's own scrollbar and the box leave the edit open.
      const target = event.target as Node;
      if (this.editor.spot && target !== this.card && !this.editor.label.contains(target) && !this.editor.choice.popup.contains(target)) {
        this.cancelGo();
        this.finish();
      }
    }, options);
    this.card.addEventListener('focusin', () => this.focus(true));
    this.card.addEventListener('focusout', ({ relatedTarget }) => {
      if (relatedTarget) {
        if (!this.card.contains(relatedTarget as Node)) this.focus(false);
      } else queueMicrotask(() => {
        if (document.hasFocus() && !this.card.contains(document.activeElement)) this.focus(false);
      });
    });
    this.card.addEventListener('contextmenu', event => {
      if (this.editor.label.contains(event.target as Node)) return;
      event.preventDefault();
      const cell = event.target instanceof Element && event.target.closest<HTMLElement>('td');
      if (cell && cell.parentElement?.dataset.row) this.context(cell, event);
    });
    this.card.addEventListener('keydown', (event) => this.press(event));
    this.card.addEventListener('mousedown', (event) => this.point(event));
    this.card.addEventListener('scroll', () => {
      this.draw();
      this.look();
    });
    this.card.addEventListener('input', () => this.cover());
    // The pane has the window's size, and nothing here changes it: what follows from it is done at once, so no picture shows the
    // columns of before. The card's own size also follows from what is done here, by a scrollbar or the words under it. The browser
    // reports it as an error when that changes again while it is being told, so what follows from the card waits for the next picture.
    const pane = root.parentElement!;
    pane.addEventListener('scroll', () => this.look(), { signal: this.events.signal });
    this.sizes = new ResizeObserver((changes) => {
      if (changes.some(({ target }) => target === pane)) return this.sized();
      cancelAnimationFrame(this.sizing);
      this.sizing = requestAnimationFrame(() => this.sized());
    });
    this.sizes.observe(pane, { box: 'border-box' });
    this.sizes.observe(this.card);
  }

  private sized() {
    this.fitKinds();
    this.listStops();
    // While a pane over the whole window hides the card, it has no size. What was in sight before counts when it is back.
    if (!this.grid || !this.card.clientHeight) return;
    // The box already has its new size. Use the previous size and column widths with the user's latest scroll.
    const rowSeen = this.owed || this.away(this.viewHeight) === 0;
    const page = Table.pages.get(this.root.parentElement!), current = page?.card === this.card, seen = current && page.seen;
    const columnSeen = this.owed || Math.abs(this.sideways(this.viewWidth)) < 1;
    this.owed = false;
    this.fit();
    // A name can be cut now, or no longer.
    this.speak();
    this.keepInView(rowSeen, columnSeen);
    this.draw();
    if (current) this.keepOnPage(seen);
    this.send.drawn();
  }

  close() {
    this.menu.leave(this.root);
    this.cancelGo();
    if (this.editor.spot) this.editor.suspend();
    this.focus(false);
    this.events.abort();
    this.stopDrag();
    cancelAnimationFrame(this.sizing);
    cancelAnimationFrame(this.telling);
    clearTimeout(this.copyTimer);
    this.sizes.disconnect();
    this.root.replaceChildren();
  }

  private listStops() {
    for (const list of this.lists) list.tabIndex = list.scrollHeight > list.clientHeight ? 0 : -1;
  }

  private notes(head: BodyToPage['table']['head']) {
    // The results come anew with every change, also while the user reads the lines.
    const before = this.lists.map(list => ({ top: list.scrollTop, focused: list === document.activeElement }));
    for (const list of this.lists) {
      this.sizes.unobserve(list);
      list.remove();
    }
    this.lists.length = 0;
    while (this.caption.previousElementSibling) this.caption.previousElementSibling.remove();
    const add = (before: HTMLElement, texts: string[]) => {
      const list = make('ul', 'table-lines');
      for (const text of texts) make('li', '', list).textContent = text;
      before.before(list);
      this.lists.push(list);
      this.sizes.observe(list);
      return list;
    };
    for (const { title, lines } of head.above ?? []) {
      const caption = make('div', 'table-caption');
      caption.textContent = title;
      this.caption.before(caption);
      if (lines.length) add(this.caption, lines);
    }
    if (head.lines?.length) add(this.card, head.lines).id = this.cursorId + '-lines';
    this.listStops();
    before.slice(0, this.lists.length).forEach(({ top, focused }, at) => {
      this.lists[at].scrollTop = top;
      if (focused) this.lists[at].focus({ preventScroll: true });
    });
  }

  private captionLine(head: BodyToPage['table']['head']) {
    this.notes(head);
    const showAdd = head.add && head.none === undefined;
    this.caption.hidden = !head.caption && !showAdd && !head.copy;
    this.heading.data = head.caption ?? '';
    if (!showAdd || !head.kinds) {
      this.kinds?.remove();
      this.kinds = undefined;
    } else if (!this.kinds) {
      const key = this.kinds = make('span', 'table-kinds');
      for (const [kind, words] of [['typed', 'Typed'], ['inherited', 'Inherited ↓'], ['derived', 'Derived']]) {
        if (key.childElementCount) key.append(' · ');
        const label = make('span', '', key);
        label.dataset.kind = kind;
        label.textContent = words;
      }
      this.heading.after(key);
    }
    this.copyLine(head.copy);
    // One button for good: a press on it takes the open cell's text, and the table that answers can come before the release.
    const { add } = this;
    if (!showAdd) return add.remove();
    if (this.addWords.data !== head.add) this.addWords.data = head.add!;
    say(add, head.addOff);
    set(add, 'aria-disabled', head.addOff && 'true');
    if (!add.isConnected) this.caption.append(add);
    this.fitKinds();
  }

  private fitKinds() {
    if (!this.kinds) return;
    // Leave one button height between the last word and Add.
    this.kinds.hidden = false;
    const button = this.add.getBoundingClientRect();
    this.kinds.hidden = this.kinds.getBoundingClientRect().right + button.height + button.width > this.caption.getBoundingClientRect().right;
  }

  // The Copy button over the table with the window's words. While the button reads that the table is copied, its own words wait.
  private copyLine(copy: BodyToPage['table']['head']['copy']) {
    if (!copy) {
      clearTimeout(this.copyTimer);
      this.copyTimer = 0;
      return this.copyAll.remove();
    }
    if (!this.copyTimer) {
      this.copyWords.data = copy.label;
      this.copyAll.setAttribute('aria-label', copy.name);
    }
    if (!this.copyAll.isConnected) this.caption.append(this.copyAll);
  }

  // What a cell gives the clipboard: a typed one the text it opens with, as a number's whole digits, and any other what it shows, a number with no separator between its thousands.
  private readonly cellText = (row: number, at: number) => {
    const cell = this.rows.get(row)!.cells[at];
    return this.kindOf(cell, at) === 'typed' ? cell.open ?? cell.text : cell.copy ?? (cell.open || cell.text);
  };

  /** The whole table as Ctrl+A and then Ctrl+C give it: every row the page holds, also those out of sight, in the sheet's columns. */
  private wholeText() {
    return textOf(this.order, this.head.copied ?? [], this.columns.map(column => column.name), this.cellText, this.head.extra);
  }

  // A press on the Copy button. The selection, the scroll and the cursor are not touched, and the button keeps the keyboard.
  private copyWhole() {
    const words = this.head.copy;
    if (!words) return;
    this.send.copy(this.wholeText()).then(() => this.copied(words), () => {
      // Of a table that has gone nothing is said, and the button no longer tells of the copy before.
      if (!this.copyAll.isConnected) return;
      clearTimeout(this.copyTimer);
      this.copyEnds();
      this.send.line(words.refused);
    });
  }

  private copied(words: NonNullable<BodyToPage['table']['head']['copy']>) {
    // The table can have gone, or lost its button, while the browser answered.
    if (!this.copyAll.isConnected) return;
    this.copyWords.data = words.done;
    this.copyAll.setAttribute('aria-label', words.done);
    // Said once, by the table's own status: the button's new words are not said by themselves.
    this.status.replaceChildren(words.done);
    clearTimeout(this.copyTimer);
    this.copyTimer = window.setTimeout(() => this.copyEnds(), copiedFor);
  }

  private copyEnds() {
    this.copyTimer = 0;
    const words = this.head.copy;
    if (!words || !this.copyAll.isConnected) return;
    this.copyWords.data = words.label;
    this.copyAll.setAttribute('aria-label', words.name);
  }

  // The row is here at once, as one typed on the new-row line is, so the keys that come before the window's answer are its own. The
  // window can be long in answering, while Excel calculates. It takes the row over with its answer, and says what it copied into it.
  private addRow() {
    const row = nextLine(), edit = nextEdit();
    this.local.set(row, []);
    this.rows.set(row, { cells: this.columns.map(() => ({ text: '' })), state: 'new', says: added });
    this.order = [...this.order, row];
    this.picked.take(this.order, this.columns.map((column) => column.name), this.lineId);
    this.count();
    this.pending.added(row, edit);
    this.send.add(row, edit);
    if (this.typed.length) this.picked.go(this.order.length - 1, this.typed[0]);
    this.reveal();
    this.focusCell();
  }

  private explain({ row, text, cell }: { row: number; text: string; cell?: string }, reason?: string) {
    if (reason) this.local.get(row)?.push(lines(text, reason)!);
    else if (cell !== undefined && !text.trim()) this.local.get(row)?.push('The first value was blank, so no row was added.');
  }

  private sessionOrder() {
    return this.order.filter(id => !this.local.has(id));
  }

  private keep(order: number[]) {
    if (!this.local.size) return order;
    const shown = new Set(order), kept = [...order];
    for (const [id, reasons] of this.local) {
      if (shown.has(id)) this.local.delete(id);
      else if (this.pending.waiting(id) || (this.editor.spot?.row === id && this.editor.busy)) kept.push(id);
      else {
        this.local.delete(id);
        // Every row that goes says so, until the next key or press that is not in an open cell.
        if (reasons.length) this.gone = lines(this.gone, ...reasons)!;
      }
    }
    return kept;
  }

  /** Shows a whole table. It keeps where it is scrolled. */
  show({ id, head, rows, last, lowest, draft, cursor }: BodyToPage['table']) {
    this.id = id;
    this.pressedBin = undefined;
    // The window passes the ids given out here where it shows another choice: a new row then says by its id which one it was begun in.
    if (received(last, lowest)) this.oldLine = this.lineId;
    if (this.editor.spot?.row !== this.lineId) this.renewLine();
    // A row that it does not hold was refused, and it says why nothing can be added.
    const held = new Set(rows.map((row) => row.id));
    for (const done of this.pending.held(last)) this.explain(done, held.has(done.row) ? undefined : head.addOff);
    const initial = this.first;
    this.first = false;
    const editing = this.editor.spot, adds = head.newRow !== undefined && head.none === undefined;
    const order = this.keep(rows.map(row => row.id));
    if (editing && editing.row === this.lineId && !adds) {
      if (this.editor.busy && this.editor.text) {
        const text = this.editor.text;
        this.suspended = { row: editing.row, at: this.picked.at, text };
        this.reason = lines(text, head.addOff) ?? text;
        this.editor.suspend(true);
        if (this.here) this.grid?.focus({ preventScroll: true });
      } else this.finish(true, true);
    } else if (editing && (head.none !== undefined || rows.some(row => row.id === editing.row && row.state === 'deleting') || (editing.row !== this.lineId && !order.includes(editing.row)) ||
      !head.columns.some(({ name }) => name === editing.column))) this.finish(false, true);
    if (initial && !adds && draft && draft.row < 0 && !order.includes(draft.row)) this.suspended = draft;
    const returning = draft && !editing && held.has(draft.row) && !this.order.includes(draft.row);
    const restore = adds && this.suspended ? this.suspended : initial || returning ? draft : undefined;
    const creation = restore && restore.row < 0 && !order.includes(restore.row);
    this.lineId = adds ? (creation ? restore.row : this.lineId || nextLine()) : 0;
    this.readOnly = head.readOnly;
    const focused = this.grid === document.activeElement;
    const { scrollTop, scrollLeft } = this.card;
    this.head = head;
    this.captionLine(head);
    this.problems.show(this.head.problems, this.status, () => sign('error'));
    const previous = this.columns, oldRows = this.rows;
    this.columns = head.columns;
    this.typed = this.columns.flatMap(({ kind }, at) => kind === 'typed' ? [at] : []);
    this.numbered = head.numbered === true;
    this.order = order;
    this.rows = new Map(rows.map(({ id, texts, more = [], ...status }) => {
      const cells: Cell[] = texts.map((text) => ({ text }));
      for (const { at, ...what } of more) Object.assign(cells[at], what);
      this.columns.forEach(({ name }, at) => {
        const text = this.pending.text(id, name);
        if (text !== undefined) cells[at] = { text };
      });
      return [id, { cells, ...status }];
    }));
    for (const id of this.local.keys()) {
      const cells = this.columns.map(({ name }) => oldRows.get(id)?.cells[previous.findIndex(c => c.name === name)] ?? { text: '' });
      this.rows.set(id, { ...oldRows.get(id), cells });
    }
    this.drawn.clear();
    this.covered = [];
    this.card.querySelector('.table-grid, .table-none')?.remove();
    this.grid = null;
    if (head.none !== undefined) {
      this.card.style.minHeight = this.root.style.minHeight = '';
      this.card.prepend(make('p', 'table-none'));
      this.card.firstElementChild!.textContent = head.none;
      this.picked.take([], [], 0);
      this.flush();
      this.moved();
      return;
    }
    this.card.style.minHeight = `${minimumView}px`;
    this.build(head);
    this.picked.take(this.order, this.columns.map((column) => column.name), this.lineId, initial ? cursor : undefined);
    this.measure();
    this.space(0, 0);
    this.fit();
    this.card.scrollTop = scrollTop;
    this.card.scrollLeft = scrollLeft;
    if (initial && cursor) {
      // The keys belong here too, where the page gives them by its own rule: frame/keyboard.ts reads this.
      this.root.dataset.kept = '';
      this.reveal();
    } else this.draw();
    // Its own focus alone: a table never takes it from another part of the window.
    if (focused) this.grid!.focus({ preventScroll: true });
    if (!this.editing && this.deferred) this.finish();
    else if (!this.editing && restore) this.restoreDraft(restore);
    this.moved();
    this.send.drawn();
  }

  // The new-row line takes a new id where its own is from another choice.
  private renewLine() {
    if (!this.lineId || this.lineId !== this.oldLine) return;
    const here = this.picked.cursor?.row === this.lineId;
    this.lineId = nextLine();
    if (here) this.picked.renewLine(this.lineId);
  }

  private restoreDraft(draft: NonNullable<BodyToPage['table']['draft']>) {
    const index = draft.row === this.lineId ? this.order.length : this.order.indexOf(draft.row);
    if (!this.grid || this.readOnly || index < 0 || !this.typed.includes(draft.at)) return false;
    if (draft === this.suspended) {
      this.suspended = undefined;
      this.reason = '';
    }
    const focused = this.grid === document.activeElement;
    this.picked.go(index, draft.at);
    this.open(false, draft.text);
    if (focused) this.editor.resume();
    return true;
  }

  /** Takes the cells, the marks and the rows that changed. */
  change(message: BodyToPage['rows'] | BodyToPage['answer']) {
    // Only where rows can have moved: the press itself takes the text of an open cell, and that answer comes before the release.
    // Add's own answer moves none where the row stands where the page put it.
    const stays = 'edit' in message && this.pending.isAdd(message.edit) && !!message.order
      && [...message.order, ...this.order.filter((id) => this.local.has(id) && !message.order!.includes(id))].join() === this.order.join();
    if (message.order && !stays) this.pressedBin = undefined;
    const { marks = [], cells } = message;
    if (this.editor.spot && marks.some(m => m.row === this.editor.spot?.row && m.state === 'deleting')) this.finish(false, true);
    let order = message.order;
    const edit = 'edit' in message ? message.edit : undefined;
    if ('reason' in message && message.reason) {
      this.status.textContent = message.reason;
      if (!cells.some((cell) => cell.reason === message.reason)) this.reason = message.reason;
    }
    if (edit !== undefined) {
      const done = this.pending.answered(edit);
      if (done && this.local.has(done.row)) {
        this.explain(done, 'reason' in message ? message.reason : undefined);
        order ??= this.sessionOrder();
      }
    }
    this.reconcile(order && this.keep(order), cells, marks);
  }

  private reconcile(order: number[] | undefined, cells: BodyToPage['rows']['cells'], marks: NonNullable<BodyToPage['rows']['marks']>) {
    if (!this.grid) return this.speak();
    // The first row in view, and how much of it is scrolled away: it stays there, whatever comes above it.
    const first = Math.floor(this.card.scrollTop / rowHeight), within = this.card.scrollTop - first * rowHeight, before = this.order;
    if (order) {
      const kept = new Set(order);
      if (this.editor.spot && this.editor.spot.row !== this.lineId && order.indexOf(this.editor.spot.row) !== this.picked.index) this.editor.choice.close();
      if (this.editor.spot && this.editor.spot.row !== this.lineId && !kept.has(this.editor.spot.row)) this.finish(false, true);
      for (const id of before) {
        if (kept.has(id)) continue;
        this.rows.delete(id);
        this.drawn.get(id)?.element.remove();
        this.drawn.delete(id);
      }
      this.order = order;
    }
    const touched = new Set<number>();
    for (const { row: id, at, ...what } of cells) {
      let row = this.rows.get(id);
      if (!row) this.rows.set(id, (row = { cells: this.columns.map(({ name }) => ({ text: this.pending.text(id, name) ?? '' })) }));
      if (this.pending.text(id, this.columns[at].name) !== undefined) continue;
      // Whole as it came: a field that is not there is not as before.
      row.cells[at] = what;
      this.widen(at, what, row.total);
      touched.add(id);
    }
    for (const { row: id, ...status } of marks) {
      const row = this.rows.get(id);
      if (!row) continue;
      this.rows.set(id, { cells: row.cells, ...status });
      if (status.total !== row.total) row.cells.forEach((cell, at) => this.widen(at, cell, status.total));
      if (status.mark || status.reason) this.signed[0] = true;
      touched.add(id);
    }
    this.fit();
    for (const id of touched) {
      const line = this.drawn.get(id);
      if (line) this.write(line, this.rows.get(id)!);
    }
    if (order) {
      const now = new Map(order.map((id, index) => [id, index]));
      const near = [...before.slice(first), ...before.slice(0, first).reverse()].find((id) => now.has(id));
      // The table is as high as it will be before it is scrolled, or the browser would hold it to the old height.
      this.space(0, this.drawn.size);
      if (near !== undefined && before.length > 0) this.card.scrollTop = now.get(near)! * rowHeight + within;
      this.count();
      this.picked.take(order, this.columns.map((column) => column.name), this.lineId);
    }
    this.draw();
    this.moved();
    this.send.drawn();
  }

  // ---- What stands always ----

  private build(head: BodyToPage['table']['head']) {
    const grid = (this.grid = make('table', 'table-grid'));
    grid.setAttribute('role', 'grid');
    grid.setAttribute('aria-multiselectable', 'true');
    // One table is one stop of Tab, and names its current cell: so no focus is lost with a row that leaves the view.
    grid.tabIndex = 0;
    grid.addEventListener('focus', () => this.editor.resume());
    grid.addEventListener('copy', event => {
      if (this.editing) return;
      event.preventDefault();
      if (!event.clipboardData) return;
      const { rows, columns } = this.picked.selected(), whole = this.picked.wholeRows;
      // What Add copied into it is not here yet.
      if (rows.some((row) => this.pending.adding(row))) return this.notice(early);
      copy(event.clipboardData, this.id, whole, rows, whole ? this.head.copied ?? [] : columns,
        this.columns.map(column => column.name), this.cellText, this.head.extra);
    });
    grid.addEventListener('paste', event => {
      if (this.editing) return;
      event.preventDefault();
      this.range('paste', false, event.clipboardData?.getData('text/plain'));
    });
    grid.setAttribute('aria-label', head.caption || head.columns[0]?.title || '');
    if (head.lines?.length) grid.setAttribute('aria-describedby', this.cursorId + '-lines');
    if (head.readOnly) grid.setAttribute('aria-readonly', 'true');
    const group = make('colgroup', '', grid);
    this.cols = Array.from({ length: head.columns.length + (this.numbered ? 1 : 0) + (head.deletes ? 1 : 0) }, () => make('col', '', group));
    const row = make('tr', '', make('thead', '', grid));
    row.setAttribute('aria-rowindex', '1');
    if (this.numbered) make('th', 'table-left', row);
    this.heads = head.columns.map((column, at) => {
      const cell = make('th', at === 0 ? 'table-first' : '', row);
      cell.dataset.side = column.side;
      // Over a list at the left its title needs no room for the arrow.
      cell.toggleAttribute('data-choice', !!choices(column) && column.side !== 'left');
      make('span', '', cell).textContent = column.title;
      if (column.mark) cell.append(sign(column.mark));
      say(cell, column.note ?? column.tip);
      if (head.about) cell.dataset.about = '';
      return cell;
    });
    row.addEventListener('mousedown', event => {
      if (event.button !== 0) return;
      // Default focus would report the old column, even on a heading with no action.
      event.preventDefault();
      const cell = event.target instanceof Element && event.target.closest('th');
      if (!head.about || !cell) return;
      const at = this.heads.indexOf(cell);
      if (at < 0) return;
      if (this.picked.cursor) {
        this.picked.go(this.picked.index, at);
        this.focusCell();
        this.reveal();
        this.flush();
      }
      openTab(head.about);
    });
    if (head.deletes) make('th', 'table-action', row).setAttribute('aria-hidden', 'true');
    this.body = make('tbody', '', grid);
    this.over = this.gap();
    this.under = this.gap();
    this.empty = null;
    this.newRow = null;
    if (head.newRow !== undefined) {
      const line = make('tr', 'table-new', this.body), star = make('td', this.numbered ? 'table-left' : 'table-first', line);
      star.textContent = this.numbered ? '*' : '* ';
      const first = this.numbered ? make('td', 'table-first', line) : star;
      make('b', '', first).textContent = head.newRow;
      for (let at = 1; at < head.columns.length; at++) make('td', '', line);
      line.querySelectorAll<HTMLElement>('td:not(.table-left)').forEach((cell, at) => {
        cell.dataset.at = String(at);
        cell.toggleAttribute('data-choice', !!choices(this.columns[at]));
      });
      if (head.deletes) make('td', 'table-action', line).setAttribute('aria-hidden', 'true');
      this.newRow = line;
      this.empty = make('tr', 'table-empty', this.body);
      const cell = make('td', '', this.empty);
      cell.colSpan = this.cols.length;
      make('div', '', cell).textContent = head.empty ?? '';
    }
    this.card.prepend(grid);
    this.count();
    // The fonts the cells have, read from the page and typed nowhere.
    const probe = make('td', '', make('tr', '', this.body));
    this.fonts.typed = fontOf(probe);
    this.fonts.head = this.heads[0] ? fontOf(this.heads[0]) : '';
    probe.parentElement!.toggleAttribute('data-total', true);
    this.fonts.total = fontOf(probe);
    probe.parentElement!.removeAttribute('data-total');
    probe.dataset.kind = 'derived';
    this.fonts.italic = fontOf(probe);
    probe.parentElement!.remove();
  }

  // An empty row that is as high as the rows that are not in the page.
  private gap() {
    const row = make('tr', 'table-gap', this.body);
    row.setAttribute('aria-hidden', 'true');
    make('td', '', row).colSpan = Math.max(1, this.cols.length);
    return row;
  }

  private count() {
    const line = this.body.querySelector('.table-new'), empty = this.empty !== null && this.order.length === 0;
    this.grid!.setAttribute('aria-rowcount', String(1 + this.order.length + (line ? 1 : 0) + (empty ? 1 : 0)));
    line?.setAttribute('aria-rowindex', String(this.order.length + 2));
    this.empty?.setAttribute('aria-rowindex', '3');
    if (this.empty) this.empty.hidden = !empty;
  }

  // ---- Widths ----

  private widthOf(text: string, font: string): number {
    const key = `${font}|${text}`;
    let width = this.widths.get(key);
    if (width === undefined) {
      if (this.font !== font) this.pen.font = this.font = font;
      // Most cells are numbers, whose characters are few and stand as wide together as each alone: they are added up.
      width = text.length > 1 && /^[\d., -]+$/.test(text) ? [...text].reduce((sum, each) => sum + this.widthOf(each, font), 0) : this.pen.measureText(text).width;
      this.widths.set(key, width);
    }
    return width;
  }

  private kindOf(cell: Cell, at: number) {
    return cell.kind ?? (this.columns[at].kind === 'typed' ? 'typed' : 'derived');
  }

  private shown(cell: Cell, at: number) {
    // Another table's value has an arrow behind it: today's window, ValueLook.
    return this.kindOf(cell, at) === 'inherited' && cell.text ? `${cell.text} \u2193` : cell.text;
  }

  private cellFont(cell: Cell, at: number, total?: boolean) {
    return total ? this.fonts.total : this.kindOf(cell, at) === 'typed' ? this.fonts.typed : this.fonts.italic;
  }

  // Every text counts, also of rows that are not in view, or a column would jump as they come.
  private measure() {
    this.widths.clear();
    this.titles = this.columns.map(({ title }) => Math.max(leastWidth, Math.ceil(this.widthOf(title, this.fonts.head)) + 1 + pad));
    this.folded = this.columns.map(({ title }) => {
      const words = title.split(' '), wide = (part: string[]) => this.widthOf(part.join(' '), this.fonts.head);
      const least = Math.min(wide(words), ...words.slice(1).map((_, at) => Math.max(wide(words.slice(0, at + 1)), wide(words.slice(at + 1)))));
      return Math.max(leastWidth, Math.ceil(least) + 1 + pad);
    });
    this.least = this.columns.map(() => 0);
    this.signed = this.columns.map(({ mark }) => mark !== undefined);
    for (const row of this.rows.values()) {
      row.cells.forEach((cell, at) => this.widen(at, cell, row.total));
      if (row.mark || row.reason) this.signed[0] = true;
    }
  }

  // A column grows with a text and never shrinks before the table comes anew, so nothing jumps while the user types.
  private widen(at: number, cell: Cell, total?: boolean) {
    // A canvas gives a hair less than a slanted text takes.
    const width = this.widthOf(this.shown(cell, at), this.cellFont(cell, at, total));
    this.least[at] = Math.max(this.least[at], Math.ceil(width) + 1 + pad);
    if (faultOf(cell)) this.signed[at] = true;
  }

  // The title takes no room for a sign or an arrow that only the cells have, where it and they stand at different sides.
  private wide(at: number, text: number, titles = this.titles) {
    const column = this.columns[at], body = text > pad + 1 ? text : leastWidth, room = (this.signed[at] ? signRoom : 0) + arrowRoom(column), title = titles[at];
    return signBefore(column) || (column.side === 'left' && choices(column)) ? Math.max(title + (column.mark ? signRoom : 0), body + room) : Math.max(title, body) + room;
  }

  // Raise the whole table's floor so the next table follows its words. Only the card's client area
  // can give up space: its border and any horizontal scrollbar stay outside the two visible rows.
  private roomForRow() {
    if (!this.grid) return;
    const last = this.words.hidden ? this.card : this.words;
    const height = last.getBoundingClientRect().bottom - this.root.getBoundingClientRect().top;
    this.root.style.minHeight = `${height - this.card.clientHeight + minimumView}px`;
  }

  private fit() {
    this.fitColumns();
    this.roomForRow();
  }

  private fitColumns() {
    const sumOf = (widths: number[]) => widths.reduce((sum, width) => sum + width, 0), view = this.card.clientWidth, bin = this.head.deletes ? rowHeight : 0;
    let left = this.numbered ? leftWidth : 0, room = view - left - bin, least = this.least.map((width, at) => this.wide(at, width)), sides = pad;
    const tight = sumOf(least) > room;
    if (tight) {
      least = least.map((width) => width - spare);
      sides = pad - spare;
    }
    // How many columns are whole in sight before any scroll.
    const whole = (widths: number[], free: number) => {
      const first = Math.min(widths[0], Math.floor(view * nameShare));
      let count = 0;
      for (let end = first; end <= free && count < widths.length; end += widths[++count] ?? 0);
      return count;
    };
    this.nearer = false;
    // Only where a heading with its unit, 'Cut-off (m)', takes room that it gives back on two lines: every other table stays as it is.
    if (tight && sumOf(least) > room && this.least.some((width, at) => / \(.+\)$/.test(this.columns[at].title) && this.wide(at, width, this.folded) < this.wide(at, width))) {
      const near = view - (left && closeLeft) - (bin && closeBin);
      let most = whole(least, room);
      for (const each of closer) {
        const widths = this.least.map((width, at) => this.wide(at, width, this.folded) - pad + each), count = whole(widths, near);
        if (count <= most) continue;
        most = count;
        least = widths;
        sides = each;
        this.nearer = true;
      }
      if (this.nearer) {
        left &&= closeLeft;
        room = near;
      }
    }
    const all = sumOf(least);
    // The first column stays while the others scroll, so it keeps to its share where they do.
    const most = Math.floor(this.card.clientWidth * nameShare), cut = all > room && least[0] > most;
    if (cut) least[0] = most;
    const rest = cut ? least.slice(1) : least, sum = rest.reduce((total, width) => total + width, 0), free = room - (cut ? most : 0);
    // Whole pixels, and together the whole room: each column ends where its share of it does.
    let share = 0, end = 0;
    const wide = sum >= free ? rest : rest.map((width) => {
      share += width;
      const start = end;
      end = Math.round((share / sum) * free);
      return end - start;
    });
    const widths = [...(left ? [left] : []), ...(cut ? [most] : []), ...wide];
    this.grid!.style.setProperty('--view', `${this.card.clientWidth}px`);
    // Only consecutive keys from the left stay. Even when the widths do not change, the card may cross the halfway point.
    const starts = widths.slice(left ? 1 : 0).reduce((all, width) => [...all, all.at(-1)! + width], [left]);
    let keys = 0;
    while (keys < this.columns.length && this.head.keys?.includes(keys)) keys++;
    const fixed = keys > 1 && starts[keys] <= this.card.clientWidth / 2 ? keys : 1;
    const now = `${widths.join()}|${this.signed.join()}|${cut}|${sides}|${this.nearer}|${fixed}`;
    if (now === this.fitted && this.cols[0]?.style.width) return;
    this.fitted = now;
    this.sides = sides;
    set(this.card, 'data-tight', this.nearer ? 'more' : tight ? '' : undefined);
    this.card.style.setProperty('--cell', this.nearer ? `${sides / 2}px` : '');
    this.starts = starts;
    if (this.actionWidth) widths.push(this.actionWidth);
    widths.forEach((width, index) => (this.cols[index].style.width = `${width}px`));
    this.grid!.style.width = `${widths.reduce((total, width) => total + width, 0)}px`;
    this.fixed = fixed;
    this.pinKeys(this.heads);
    if (this.newRow) this.pinKeys([...this.newRow.querySelectorAll<HTMLElement>('td[data-at]')]);
    for (const line of this.drawn.values()) this.pinKeys(line.cells);
    this.heads.forEach((cell, at) => cell.toggleAttribute('data-room', this.columns[at].side === 'right' && choices(this.columns[at]) ? this.signed[at] : !!this.columns[at].mark));
    const first = (widths[left ? 1 : 0] ?? 0) - this.sides, names = first - (this.signed[0] ? signRoom : 0) - arrowRoom(this.columns[0]);
    this.titleRoom = cut ? first - (this.heads[0]?.hasAttribute('data-room') ? signRoom : 0) - (this.heads[0]?.hasAttribute('data-choice') ? arrowRoom(this.columns[0]) : 0) : Infinity;
    this.nameRoom = cut ? names : Infinity;
    this.title();
    for (const [id, line] of this.drawn) this.write(line, this.rows.get(id)!);
  }

  private pinKeys(cells: HTMLElement[]) {
    cells.forEach((cell, at) => {
      if (at >= this.fixed && !cell.classList.contains('table-key')) return;
      cell.classList.toggle('table-key', at < this.fixed);
      cell.classList.toggle('table-edge', at === this.fixed - 1);
      cell.style.left = at < this.fixed ? `${this.starts[at]}px` : '';
    });
  }

  // The first column's title is cut as its names are: it never scrolls into view.
  private title() {
    const [cell] = this.heads, [column] = this.columns;
    if (!cell) return;
    const words = this.cut(column.title, this.fonts.head, this.titleRoom);
    cell.firstElementChild!.textContent = words;
    say(cell, column.note ?? column.tip ?? (words === column.title ? undefined : column.title));
  }

  private name(cell: Cell, total?: boolean) {
    return this.cut(this.shown(cell, 0), this.cellFont(cell, 0, total));
  }

  // A name that is too long is cut in its middle and keeps its end, which is where names differ.
  private cut(text: string, font: string, room = this.nameRoom): string {
    if (this.widthOf(text, font) <= room) return text;
    // By what a reader sees as one letter, so that none is cut in two.
    const letters = [...new Intl.Segmenter().segment(text)].map(({ segment }) => segment);
    let best = '\u2026', low = 1, high = letters.length - 1;
    while (low <= high) {
      const keep = (low + high) >> 1, end = Math.min(tail, (keep + 1) >> 1);
      const candidate = `${letters.slice(0, keep - end).join('')}\u2026${letters.slice(letters.length - end).join('')}`;
      if (this.widthOf(candidate, font) <= room) {
        best = candidate;
        low = keep + 1;
      } else high = keep - 1;
    }
    return best;
  }

  // ---- The rows in view ----

  private space(first: number, last: number) {
    const put = (row: HTMLTableRowElement, count: number) => {
      row.hidden = count === 0;
      row.firstElementChild!.setAttribute('height', String(count * rowHeight));
      (row.firstElementChild as HTMLElement).style.height = `${count * rowHeight}px`;
    };
    put(this.over, first);
    put(this.under, this.order.length - last);
  }

  private draw() {
    if (!this.grid) return;
    const { scrollTop, clientHeight, scrollLeft } = this.card;
    this.grid.toggleAttribute('data-sideways', scrollLeft > 0);
    const first = Math.max(0, Math.min(this.order.length, Math.floor(scrollTop / rowHeight)) - around);
    const last = Math.min(this.order.length, Math.ceil((scrollTop + clientHeight - rowHeight) / rowHeight) + around);
    const wanted = this.order.slice(first, last), kept = new Set(wanted);
    for (const [id, line] of this.drawn) {
      if (kept.has(id)) continue;
      line.element.remove();
      this.drawn.delete(id);
    }
    let before: Element = this.over;
    wanted.forEach((id, index) => {
      let line = this.drawn.get(id);
      if (!line) {
        line = this.line(id);
        this.write(line, this.rows.get(id)!);
        this.drawn.set(id, line);
      }
      set(line.element, 'aria-rowindex', String(first + index + 2));
      if (before.nextElementSibling !== line.element) before.after(line.element);
      before = line.element;
    });
    this.space(first, last);
    this.mark();
    this.cover();
    this.position();
  }

  // What stays at the sides, or the card's edge, covers a part of a column. A value with a digit would then read as another one, -12.75 as
  // -12.7, and a cell with nothing as one with no value: it shows a mark in its place until all of it is in sight (issue 2533).
  private cover() {
    const { scrollLeft, clientWidth } = this.card, { starts, grid } = this, left = scrollLeft + starts[this.fixed], right = scrollLeft + clientWidth - this.actionWidth;
    grid!.toggleAttribute('data-under', starts.at(-1)! - right >= 1);
    const now = this.columns.map((_, at) => at).filter((at) => at >= this.fixed && starts[at] < right && starts[at + 1] > left && (starts[at] < left || starts[at + 1] > right));
    const mark = Math.ceil(this.widthOf('\u2026', this.fonts.typed));
    this.card.style.setProperty('--mark', `${mark}px`);
    for (const at of now) {
      if (starts[at] < left) this.card.style.setProperty('--cut-left', `${left - starts[at]}px`);
      if (starts[at + 1] > right) this.card.style.setProperty('--cut-right', `${starts[at + 1] - right}px`);
    }
    for (const at of new Set([...this.covered, ...now])) {
      for (const [id, { cells }] of this.drawn) {
        const row = this.rows.get(id)!;
        const cell = row.cells[at], cut = now.includes(at) ? this.cutAt(cell, at, left, right, false, row.total) : undefined;
        set(cells[at], 'data-cut', cut);
        cells[at].toggleAttribute('data-signless', now.includes(at) && !!faultOf(cell) && !this.signShows(cell, at, left, right, cut && mark));
      }
    }
    this.covered = now;
    // An open box as its cell. The next key brings it into view.
    const { spot, label, text } = this.editor, at = this.picked.at;
    set(label, 'data-cut', spot && now.includes(at) ? this.cutAt({ text, side: this.rows.get(spot.row)?.cells[at].side, kind: 'typed' }, at, left, right, true) : undefined);
  }

  // Whether a cell's sign is whole in sight, with room for the mark beside it where the number has one. Its places are table.css's.
  private signShows(cell: Cell, at: number, left: number, right: number, mark = 0) {
    const column = this.columns[at], from = this.starts[at], to = this.starts[at + 1] - (document.documentElement.dataset.theme === 'contrast' ? 1 : 0);
    const lean = this.nearer ? 3 : 0;
    if (signBefore(column, cell.side ?? column.side)) return from + 7 - lean >= left && from + 24 - lean + mark + 1 <= right;
    const sign = to - (choices(column) ? 31 : 8) + lean - 16;
    return sign - 4 - mark >= left && sign + 16 <= right;
  }

  private cutAt(cell: Cell, at: number, left: number, right: number, open = false, total?: boolean) {
    const text = this.shown(cell, at), wide = this.widthOf(text, this.cellFont(cell, at, total));
    // Words that no scroll shows whole are read by scrolling, and an open box by its caret. A part of a number is another number.
    if (!/\p{Nd}/u.test(text) || (wide > right - left && (open || !isNumber(cell.text)))) return undefined;
    // A contrast theme draws a line at each cell's right.
    const lined = document.documentElement.dataset.theme === 'contrast' ? 1 : 0, from = this.starts[at] + this.sides / 2, side = cell.side ?? this.columns[at].side;
    const to = this.starts[at + 1] - lined - this.sides / 2 - (this.signed[at] && !signBefore(this.columns[at], side) ? signRoom : 0) - arrowRoom(this.columns[at]), begins = Math.max(from, side === 'right' ? to - wide : side === 'middle' ? (from + to - wide) / 2 : from);
    return begins < left - 0.5 ? 'left' : Math.min(to, begins + wide) > right + 0.5 ? 'right' : undefined;
  }

  // ---- The cursor and the selection ----

  /** Shows them on the rows that are in the page. */
  private mark() {
    const { cursor, rows, columns, several, index } = this.picked, names = this.columns.map(({ name }) => name);
    const put = (element: HTMLTableRowElement, id: number, above: boolean, below: boolean) => {
      const current = cursor?.row === id, chosen = several && rows.has(id);
      element.toggleAttribute('data-current', current);
      if (chosen || current) element.setAttribute('aria-selected', 'true');
      else element.removeAttribute('aria-selected');
      element.querySelectorAll<HTMLElement>('td[data-at]').forEach((cell, at) => {
        const here = current && cursor!.column === names[at], inside = chosen && columns.has(names[at]);
        cell.toggleAttribute('data-cursor', here);
        cell.toggleAttribute('data-picked', inside);
        // One ring round the range: each cell draws the sides of it that it stands at.
        const sides = inside ? `${above ? 't' : ''}${below ? 'b' : ''}${columns.has(names[at - 1]) ? '' : 'l'}${columns.has(names[at + 1]) ? '' : 'r'}` : '';
        set(cell, 'data-sides', sides || undefined);
        if (cell.id) cell.removeAttribute('id');
      });
    };
    for (const [id, line] of this.drawn) {
      const place = Number(line.element.getAttribute('aria-rowindex')) - 2;
      put(line.element, id, !rows.has(this.order[place - 1]), !rows.has(this.order[place + 1]));
    }
    if (this.newRow) {
      put(this.newRow, this.lineId, true, true);
      // Its words go while the ring is on a cell they run over.
      const words = this.newRow.querySelector('b')!, end = this.starts[0] + this.sides + this.widthOf(words.textContent!, this.fonts.typed);
      this.newRow.toggleAttribute('data-over', cursor?.row === this.lineId && this.starts[this.picked.at] < end);
      this.newRow.toggleAttribute('data-long', end > this.starts[this.fixed]);
    }
    const there = cursor !== null && (cursor.row === this.lineId ? this.newRow !== null : this.drawn.has(cursor.row)) && index >= 0;
    const cell = there ? this.grid?.querySelector('[data-cursor]') : null;
    if (cell) cell.id = this.cursorId;
    if (!this.editor.spot) this.placeArrow(cell ?? null);
    if (this.grid) set(this.grid, 'aria-activedescendant', cell?.id);
  }

  /** Puts the current cell's words under the table. They take their room from the card, and a cell that was in view stays there. */
  private speak() {
    const cell = this.picked.cursor, row = cell && this.rows.get(cell.row), words = lines(this.gone, this.gone.split('\n').includes(this.reason) ? '' : this.reason) || (row && lines(this.spoken(row, this.picked.at), rowWords(row))) || '';
    if (this.words.textContent === words && this.error === !!this.words.firstElementChild) return;
    const seen = this.away() === 0;
    this.words.textContent = words;
    this.words.classList.toggle('table-problems', this.error);
    if (this.error) {
      const line = make('div', '');
      line.append(sign('error'), words);
      this.words.replaceChildren(line);
    }
    this.words.hidden = !words;
    this.roomForRow();
    if (seen && this.away() !== 0) {
      this.card.scrollTop += this.away();
      this.draw();
    }
  }

  /** How far the view has to go down, or up below 0, to show the current row whole. */
  private away(height = this.card.clientHeight) {
    // When even one row cannot fit, leave its top below the heading.
    const top = this.picked.index * rowHeight - this.card.scrollTop, room = Math.max(0, height - 2 * rowHeight);
    const down = top < 0 ? top : Math.max(0, top - room);
    // On a screen of 125 % the browser rounds where it is scrolled to a part of a pixel.
    return this.picked.index < 0 || Math.abs(down) < 1 ? 0 : down;
  }

  // After the cursor moved, or what stands under it changed: the words under the table, and the window.
  private moved() {
    this.speak();
    if (this.telling) return;
    // Once for each picture, and the last place alone: a held arrow does not fill the window's queue.
    this.telling = requestAnimationFrame(() => this.flush());
  }

  private focus(here: boolean) {
    if (this.here === here || this.events.signal.aborted) return;
    // A first focus can precede the first picture. Report the initial position before entry.
    if (!this.told) this.flush();
    this.here = here;
    this.flush();
  }

  private flush(went = false) {
    cancelAnimationFrame(this.telling);
    this.telling = 0;
    const now = this.picked.cursor ?? { row: 0, column: '' };
    if (!went && now.row === this.told?.row && now.column === this.told.column && this.here === this.told.here) return;
    this.told = { ...now, here: this.here };
    this.send.select(went ? { ...this.told, went } : this.told);
  }

  /** Whether a row that Add made waits for the window's answer. */
  get adding() { return this.pending.adding(); }

  /** Whether a value was typed here after that edit was asked for. */
  typedSince(edit?: number) { return this.pending.typedSince(edit); }

  get editing() { return !!this.editor.spot; }

  /** Confirm the value without moving off the row the page action will use. */
  confirmCell(event?: KeyboardEvent) {
    if (event) this.editor.leaves(event);
    this.finish(false, true);
  }

  tellCursor() {
    this.flush();
    return this.picked.cursor;
  }

  atCell(row: number, column: string) {
    const spot = this.picked.cursor;
    return spot && spot.row === (row || this.lineId) && spot.column === column &&
      this.grid?.querySelector('[data-cursor]')?.checkVisibility() &&
      (this.grid === document.activeElement || this.editor.label.contains(document.activeElement));
  }

  replay(key: KeyboardEvent | string) {
    if (!this.here || !this.grid?.querySelector('[data-cursor]')) return;
    if (typeof key === 'string') {
      if (!this.editing) this.open(true);
      this.editor.insert(key);
      return;
    }
    this.dismiss();
    this.press(key);
    if (!key.defaultPrevented && this.editing) this.editor.replay(key);
  }

  /** Whether that message would take away the row of the cell that is open. */
  losesCell(message: BodyToPage['table' | 'rows' | 'answer']) {
    const { spot } = this.editor;
    if (!spot || message.id !== this.id) return false;
    const rows = 'tables' in message ? message.rows.map(row => row.id) : message.order;
    return !!rows && spot.row !== this.lineId && !this.local.has(spot.row) && !rows.includes(spot.row);
  }

  get focused() { return this.here; }
  get connected() { return this.root.isConnected; }
  /** Whether it was filled, and has no cell in that column to give. */
  lacks(column: string) { return this.columns.length > 0 && !(this.grid && this.columns.some(({ name }) => name === column)); }

  notice(text: string, error = false) {
    this.error = error;
    this.reason = this.status.textContent = text;
    this.speak();
  }

  cancelGo() { this.deferred = undefined; }

  /** Moves the cursor once no cell is open. The move says whether it went. */
  requestGo(move: () => boolean, stay = false, step = false) {
    if (this.editor.spot && (step || this.editor.busy)) this.deferred = move;
    else {
      this.finish(false, !stay);
      move();
    }
  }

  /** Puts the cursor on a cell, and the keyboard with it unless that is to stay where it is. */
  go(row: number, column: string, stay = false) {
    if (!column) {
      if (this.grid) this.reveal();
      return this.focusCell();
    }
    const index = this.lineId && (!row || row === this.lineId) ? this.order.length : this.order.indexOf(row);
    const at = this.columns.findIndex(c => c.name === column);
    if (!this.grid || index < 0 || at < 0) return;
    this.picked.go(index, at);
    this.reveal();
    if (stay) this.flush(true);
    else this.focusCell();
  }

  private dismiss() {
    const { gone } = this;
    if (!this.editor.spot) this.gone = '';
    if (!this.reason && gone === this.gone) return;
    this.error = false;
    this.reason = '';
    this.speak();
  }

  private placeArrow(cell: Element | null) {
    if (!cell?.hasAttribute('data-choice') || cell.closest('tr')?.dataset.state === 'deleting') this.arrow.remove();
    else if (this.arrow.parentElement !== cell) cell.append(this.arrow);
  }

  private openList() {
    if (this.editor.spot) this.reveal();
    else this.open(true);
    this.editor.choice.show();
  }

  private open(select: boolean, restored?: string) {
    const { cursor, at } = this.picked;
    if (!cursor || !this.typed.includes(at) || this.rows.get(cursor.row)?.state === 'deleting') return;
    if (this.readOnly) {
      this.reason = this.readOnly;
      this.status.textContent = this.reason;
      return this.speak();
    }
    const row = this.rows.get(cursor.row), cell = row?.cells[at] ?? { text: '' }, column = this.columns[at];
    this.reveal();
    this.editor.prepare(cursor, row ? `${column.title}, ${row.cells[0].text}` : column.title, column.side === 'right',
      faultOf(cell) === 'error', cell.open ?? cell.text, restored);
    // Without a position the box stands below the grid and a temporary scrollbar changes what cover sees.
    this.position();
    this.editor.show(select);
    this.cover();
  }

  private position() {
    if (!this.editor.spot) return;
    const { index, at, cursor } = this.picked, { label } = this.editor;
    const list = choices(this.columns[at]);
    const side = this.rows.get(cursor!.row)?.cells[at].side ?? this.columns[at].side;
    const leading = (at === 0 && !!this.rows.get(cursor!.row)?.reason) || (this.signed[at] && signBefore(this.columns[at], side));
    const trailing = this.signed[at] && !leading;
    label.toggleAttribute('data-room', trailing);
    const left = this.starts[at] + (leading ? signRoom : 0);
    const width = this.starts[at + 1] - left - (trailing && !list ? signRoom : 0);
    label.dataset.side = side;
    label.toggleAttribute('data-lead', leading);
    label.toggleAttribute('data-first', at < this.fixed);
    const before = label.style.cssText;
    label.style.top = `${(index + 1) * rowHeight + 3}px`;
    label.style.left = `${left + (at < this.fixed ? this.card.scrollLeft : 0) + 3}px`;
    label.style.width = `${width - 6}px`;
    this.editor.choice.set(list, before !== label.style.cssText);
  }

  private finish(cancel = false, focus = false) {
    const move = this.deferred;
    this.cancelGo();
    this.take(cancel, focus);
    // The key that closed the cell goes on where the cursor stayed.
    const went = move?.();
    // The line may have come back while a different box still held the user's text.
    return !!went || !!(focus && this.suspended && this.restoreDraft(this.suspended));
  }

  private take(cancel: boolean, focus: boolean) {
    const spot = this.editor.spot;
    if (!spot) return;
    const { row, column } = spot, at = this.picked.at, creating = row === this.lineId;
    const data = this.rows.get(row) ?? { cells: this.columns.map(() => ({ text: '' } as Cell)) };
    const cell = data.cells[at];
    const back = cancel && cell.state === 'refused' && cell.held !== undefined && this.pending.text(row, column) === undefined;
    const active = this.editor.label.contains(document.activeElement);
    const text = this.editor.close(cancel || (creating && !this.editor.text), back);
    this.placeArrow(this.grid?.querySelector('[data-cursor]') ?? null);
    if (focus && active) this.grid?.focus({ preventScroll: true });
    if (!back && text === undefined) {
      if (creating) this.renewLine();
      if (this.local.has(row) && !this.pending.waiting(row)) {
        this.reconcile(this.keep(this.sessionOrder()), [], []);
      }
      return;
    }
    this.flush();
    if (creating) {
      this.local.set(row, []);
      this.rows.set(row, data);
      this.order = [...this.order, row];
      this.lineId = nextLine();
      this.picked.take(this.order, this.columns.map(c => c.name), this.lineId);
      this.count();
    }
    const edit = nextEdit();
    const shown = data.cells[at] = { text: back ? cell.held ?? '' : text! };
    this.pending.sent(row, column, edit, shown.text);
    this.widen(at, shown);
    this.fit();
    const line = this.drawn.get(row);
    if (line) this.write(line, data);
    this.cover();
    this.speak();
    if (creating) this.draw();
    this.send.typed(spot, text ?? '', edit, back);
  }

  private range(name: Operation, single = false, text?: string) {
    const { cursor, wholeRows } = this.picked;
    if (!cursor) return;
    if (this.readOnly) return this.notice(this.readOnly);
    const { rows, columns } = single ? { rows: [cursor.row], columns: [cursor.column] } : this.picked.selected();
    const creating = cursor.row === this.lineId && (single || !wholeRows);
    if (creating) {
      if (name !== 'paste') return;
      rows.push(this.lineId);
    }
    if (!rows.length || !columns.length) return;
    const original = text !== undefined && (wholeRows || columns[0] === this.columns[0].name)
      ? copiedColumns(this.id, text) : undefined;
    if (rows.length > 10000) return this.notice(fewer);
    this.flush();
    if (!this.send.range(name, rows, original ?? columns)) return this.notice(fewer);
    if (creating) {
      this.lineId = nextLine();
      this.picked.renewLine(this.lineId);
      this.moved();
    }
  }

  private press(event: KeyboardEvent) {
    if (!this.grid || event.isComposing || event.metaKey) return;
    // A held key pastes once: on the new-row line each paste goes to a line of its own, and the rows would come many times.
    if (event.repeat && !this.editing && !event.altKey && (event.ctrlKey ? event.keyCode === 86 : event.shiftKey && event.key === 'Insert')) {
      return event.preventDefault();
    }
    if (event.ctrlKey && !event.shiftKey && !event.altKey) {
      const zero = event.code === 'Digit0' || event.code === 'Numpad0';
      if (event.keyCode === 68 || (zero && !this.editing)) {
        event.preventDefault();
        if (!this.editing && !event.repeat) this.range(zero ? 'clear' : 'fill', zero);
        return;
      }
    }
    if (!this.editing && (event.key === 'ContextMenu' || (event.shiftKey && event.key === 'F10'))) {
      event.preventDefault();
      if (!event.repeat && this.picked.cursor && this.picked.cursor.row !== this.lineId) {
        this.reveal();
        const cell = this.grid.querySelector<HTMLElement>('[data-cursor]');
        if (cell) this.context(cell);
      }
      return;
    }
    if (!this.editing && event.key === 'Delete') {
      event.preventDefault();
      if (!event.repeat && !event.altKey && !event.ctrlKey && !event.shiftKey) {
        if (this.picked.wholeRows) this.remove(this.picked.rows);
        else this.range('clear');
      }
      return;
    }
    const list = opensList(event) && choices(this.columns[this.picked.at]);
    if (list && !this.editor.choice.isOpen()) {
      event.preventDefault();
      return this.openList();
    }
    if (this.editor.spot) {
      // Edge brings an input into view, but not from under the header and the keys.
      if (!this.editor.leaves(event)) return this.reveal();
      if (this.finish(event.key === 'Escape', true) || event.key === 'Escape') {
        event.preventDefault();
        return;
      }
    } else {
      // Alt+Left is the window's Back, and the Windows key is Windows'.
      if (event.altKey) return;
      if (event.key === 'F2' || startsTyping(event)) {
        this.open(event.key !== 'F2');
        // Where nothing is typed the browser would scroll by a space.
        if (!this.editor.spot) event.preventDefault();
        return;
      }
    }
    const page = Math.max(1, Math.floor((this.card.clientHeight - rowHeight) / rowHeight));
    if (!this.picked.key(event, page, this.readOnly ? [] : this.typed)) return;
    event.preventDefault();
    this.reveal();
  }

  private sideways(width = this.card.clientWidth) {
    const at = this.picked.at;
    if (at < this.fixed) return 0;
    const left = this.starts[at] - this.card.scrollLeft - this.starts[this.fixed];
    const right = this.starts[at + 1] - this.card.scrollLeft - width + this.actionWidth;
    // If the two ends cannot fit together, show the end where the value stands.
    if (right > left) {
      const side = this.rows.get(this.picked.cursor!.row)?.cells[at].side ?? this.columns[at].side;
      if (side === 'right') return right;
    }
    return Math.min(left, Math.max(0, right));
  }

  private keepInView(vertical: boolean, horizontal: boolean) {
    // The first size can change before the browser tells of it.
    this.viewHeight = this.card.clientHeight;
    this.viewWidth = this.card.clientWidth;
    if (this.picked.index < 0) return;
    const down = vertical && this.away(), across = horizontal && this.sideways();
    if (down) this.card.scrollTop += down;
    if (across) this.card.scrollLeft += across;
  }

  /** Brings the current cell into view, whole and by the least move, and draws: the browser would tell of the scroll later. */
  private reveal() {
    this.owed = !this.card.clientHeight;
    // First the words, since the card has the room that they leave.
    this.speak();
    this.keepInView(true, true);
    this.draw();
    this.keepOnPage(true);
    this.moved();
  }

  private keepOnPage(keep: boolean) {
    const body = this.root.parentElement!, cell = this.grid!.querySelector('[data-cursor]');
    if (keep && cell) {
      const { top, bottom } = cell.getBoundingClientRect(), view = body.getBoundingClientRect();
      if (top < view.top) body.scrollTop -= view.top - top;
      else if (bottom > view.bottom) body.scrollTop += bottom - view.bottom;
    }
    Table.pages.set(body, { card: this.card, seen: keep || this.inSight(), size: sizeOf(body) });
  }

  private inSight() {
    const cell = this.grid?.querySelector('[data-cursor]');
    if (!cell || this.away() !== 0) return false;
    const { top, bottom } = cell.getBoundingClientRect(), view = this.root.parentElement!.getBoundingClientRect();
    return top > view.top - 1 && bottom < view.bottom + 1;
  }

  // The user scrolled, or the browser did. A new size that sized() has not heard of yet is no scroll of the user's.
  private look() {
    const body = this.root.parentElement!, page = Table.pages.get(body);
    if (page?.card === this.card && page.size === sizeOf(body)) page.seen = this.inSight();
  }

  focusCell() {
    this.grid?.focus({ preventScroll: true });
  }

  // Capture only eligible ids. A later read may narrow this set, never widen it.
  private targets(ids: Set<number>) {
    const rows = this.order.filter(id => ids.has(id) && this.rows.get(id)?.state !== 'deleting');
    const off = this.head.deleteOff ?? (!rows.length ? this.head.deleting : undefined);
    return { rows, off };
  }

  private remove(ids: Set<number>) {
    if (!this.grid || !this.grid.isConnected || !ids.size) return;
    this.grid.focus({ preventScroll: true });
    if (this.readOnly) return this.notice(this.readOnly);
    if (ids.size > 10000) return this.notice(fewer);
    const { rows, off } = this.targets(ids);
    if (off || !rows.length || !this.head.deletes) {
      if (off) {
        this.reason = this.status.textContent = off;
        this.speak();
      }
      return;
    }
    this.flush();
    if (!this.send.delete(rows)) this.notice(fewer);
  }

  private context(cell: HTMLElement, event?: MouseEvent) {
    const id = Number(cell.parentElement?.dataset.row);
    if (!this.grid || !id || !this.order.includes(id)) return;
    const selected = this.picked.rows.has(id);
    if (!selected) {
      this.picked.go(this.order.indexOf(id), Number(cell.dataset.at ?? 0));
      this.draw();
      this.moved();
    }
    this.grid.focus({ preventScroll: true });
    const ids = selected && this.picked.wholeRows ? this.picked.rows : new Set([id]);
    const { rows, off } = this.targets(ids);
    if (!this.head.deletes && !off) return;
    const rect = cell.getBoundingClientRect();
    const point = event ? { x: event.clientX, y: event.clientY } : { x: rect.left, y: rect.bottom };
    this.menu.show(this.root, point, !event, sign('trash-2'), rows.length, off, () => this.remove(new Set(rows)));
  }

  // ---- The pointer ----

  private point(event: MouseEvent) {
    if (this.arrow.contains(event.target as Node)) return;
    const cell = event.target instanceof Element ? event.target.closest('td') : null, row = cell?.parentElement as HTMLTableRowElement | null;
    if (cell?.classList.contains('table-action')) {
      event.preventDefault();
      return;
    }
    if (event.button !== 0 || !this.grid || !cell || !(row!.dataset.row || row === this.newRow)) return;
    // The table takes the keys itself, and no text is marked.
    let opens = this.grid === document.activeElement && cell.hasAttribute('data-cursor') && !event.shiftKey && !event.ctrlKey;
    event.preventDefault();
    this.grid.focus({ preventScroll: true });
    const index = row === this.newRow ? this.order.length : Number(row!.getAttribute('aria-rowindex')) - 2, whole = cell.dataset.at === undefined;
    if (whole) this.picked.whole(index, event.shiftKey);
    else {
      const at = Number(cell.dataset.at);
      const start = row === this.newRow && this.typed.length && !this.typed.includes(at) ? this.typed[0] : at;
      this.picked.go(index, start, event.shiftKey);
    }
    this.reveal();
    this.stopDrag();
    // The new-row line begins no range.
    if (row === this.newRow) {
      if (opens) this.open(true);
      return;
    }
    const ending = new AbortController(), view = this.card.ownerDocument.defaultView!;
    const from = begun!, { scrollTop, scrollLeft } = this.card;
    let { clientX: x, clientY: y } = event, drags = false, turned = false;
    const follow = (move: MouseEvent) => {
      ({ clientX: x, clientY: y } = move);
      if (Math.max(Math.abs(x - event.clientX), Math.abs(y - event.clientY)) > still) {
        opens = false;
        // Inside that part the hand still means the cell it pressed, wherever the rows have gone.
        if (x < from.left || x >= from.right || y < from.top || y >= from.bottom) drags = true;
      }
    };
    const step = () => {
      // The wheel turned in this press starts a drag under a still pointer too. No other scroll does: the view can still glide from
      // a turn before the press, and a row that the press made in the table above moves the card.
      if (!drags && (!turned || (this.card.scrollTop === scrollTop && this.card.scrollLeft === scrollLeft))) return;
      drags = true;
      opens = false;
      const { left, top } = this.card.getBoundingClientRect();
      const inside = x - left - this.card.clientLeft, along = inside < this.starts[this.fixed] ? inside : inside + this.card.scrollLeft;
      const to = Math.floor((y - top - this.card.clientTop - rowHeight + this.card.scrollTop) / rowHeight);
      const at = Math.max(0, this.starts.filter((start) => start <= along).length - 1);
      const { index: was, at: had } = this.picked, goal = Math.max(0, Math.min(this.order.length - 1, to)), side = whole ? had : Math.min(this.columns.length - 1, at);
      if (goal === was && side === had) return;
      if (whole) this.picked.whole(goal, true);
      else this.picked.go(goal, side, true);
      this.reveal();
    };
    // The view follows a drag past its edge, also while the pointer stands still there.
    const timer = view.setInterval(step, dragTime);
    this.stopDrag = () => {
      view.clearInterval(timer);
      ending.abort();
    };
    view.addEventListener('mousemove', follow, { signal: ending.signal });
    view.addEventListener('wheel', () => { turned = true; }, { signal: ending.signal, passive: true });
    view.addEventListener('mouseup', (up) => {
      follow(up);
      step();
      this.stopDrag();
      if (opens && cell.contains(up.target as Node)) this.open(true);
    }, { signal: ending.signal });
    view.addEventListener('blur', () => this.stopDrag(), { signal: ending.signal });
  }

  private line(id: number): Line {
    const element = make('tr', '');
    element.dataset.row = String(id);
    if (this.numbered) make('td', 'table-left', element);
    const cells = this.columns.map((column, at) => {
      const cell = make('td', at === 0 ? 'table-first' : '', element);
      cell.dataset.at = String(at);
      cell.toggleAttribute('data-choice', !!choices(column));
      if (column.kind !== 'typed') cell.setAttribute('aria-readonly', 'true');
      // A text begins at the side of its own direction, and stands on the cell's side.
      make('span', '', cell).dir = 'auto';
      return cell;
    });
    this.pinKeys(cells);
    if (!this.head.deletes) return { element, cells };
    const bin = make('button', 'button', make('td', 'table-action', element));
    bin.dataset.kind = 'icon';
    bin.tabIndex = -1;
    bin.append(sign('trash-2'));
    bin.addEventListener('mousedown', event => {
      if (event.button === 0) this.pressedBin = bin;
    });
    bin.addEventListener('click', event => {
      // The second of a double click would delete the row that has come up under the pointer.
      const valid = !event.detail || (event.detail === 1 && this.pressedBin === bin);
      this.pressedBin = undefined;
      if (valid && bin.isConnected) this.remove(new Set([id]));
    });
    return { element, cells, bin };
  }

  // A number that no scroll shows whole.
  private tooWide(cell: Cell, at: number, total?: boolean) {
    const font = this.cellFont(cell, at, total);
    return at >= this.fixed && isNumber(cell.text) && this.widthOf(this.shown(cell, at), font) > this.card.clientWidth - this.actionWidth - this.starts[this.fixed];
  }

  // The words under the table: why a value was refused, else its marks', else a name that was cut or a number too wide for the view.
  private spoken(row: Row, at: number): string | undefined {
    const cell = row.cells[at];
    if (!cell) return undefined;
    if (cell.state === 'refused') return cell.reason;
    return lines(at === 0 ? row.note : undefined, cell.note) ?? ((at === 0 && this.name(cell, row.total) !== this.shown(cell, 0)) || this.tooWide(cell, at, row.total) ? this.shown(cell, at) : undefined);
  }

  private write({ element, cells, bin }: Line, row: Row) {
    element.toggleAttribute('data-total', !!row.total);
    set(element, 'data-state', row.state);
    set(element, 'aria-description', rowWords(row));
    if (bin) nameBin(bin, this.head, row, row.cells);
    let gravest: Fault | undefined = row.reason ? 'error' : row.mark;
    row.cells.forEach((cell, at) => {
      const place = cells[at], text = place.firstElementChild!, words = at === 0 ? this.name(cell, row.total) : this.shown(cell, at), whole = this.shown(cell, at);
      if (text.textContent !== words) text.textContent = words;
      set(place, 'data-side', cell.side ?? this.columns[at].side);
      const kind = this.kindOf(cell, at);
      set(place, 'data-kind', kind === 'typed' ? undefined : kind);
      set(place, 'data-state', cell.state);
      const leading = at === 0 && !!row.reason;
      place.toggleAttribute('data-leading', leading);
      place.toggleAttribute('data-room', this.signed[at] && !leading);
      // One sign for one fault. The row's own stands in the first cell, joined with that cell's.
      const own = faultOf(cell), refused = cell.state === 'refused', fault = at === 0 ? worse(row.reason ? 'error' : row.mark, own) : own;
      const drawn = place.querySelector('svg[data-sign]');
      if (drawn?.getAttribute('data-sign') !== (fault ?? undefined)) {
        drawn?.remove();
        if (fault) place.append(sign(fault));
      }
      place.toggleAttribute('data-signed', !!fault);
      set(place, 'aria-invalid', fault === 'error' ? 'true' : undefined);
      const notes = refused ? cell.reason : lines(at === 0 ? row.note : undefined, cell.note);
      say(place, notes ?? (kind === 'typed' ? undefined : lines(cell.says ?? this.columns[at].says)) ?? (words === whole ? undefined : whole));
      gravest = worse(gravest, own);
    });
    set(element, 'data-fault', gravest);
  }
}
