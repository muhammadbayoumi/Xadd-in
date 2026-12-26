// One table on the page, with no React: the header, the rows in view and the look of the new-row line. It keeps what the window
// sent, and works out only where things stand. Text goes in as text.
import type { BodyToPage, Column, Marked, More } from '../messages';
import { shapes } from '../../lucide';

const rowHeight = 34; // v26. Always the same, so a row stands at its number times this, and nothing is measured.
const around = 8; // Rows kept in the page above and below those in view.
const pad = 16; // A cell's two sides.
const signRoom = 20; // The sign, and what is free before it.
const leastWidth = 40;
const leftWidth = 34; // The narrow column with the new row's star.
const nameShare = 0.3; // Most of the width that the first column keeps while the others scroll: today's window (issue 1850).
const tail = 6; // Characters that a name cut in the middle keeps of its end: the same.

type Cell = { text: string } & More;
interface Row extends Marked {
  cells: Cell[];
}
interface Line {
  element: HTMLTableRowElement;
  cells: HTMLTableCellElement[];
}
type Fault = 'error' | 'warning';

const signs: Record<Fault, string> = { error: 'circle-x', warning: 'triangle-alert' };

// An icon is made once and copied. The browser reads the shapes as HTML, which knows an <svg> without its address.
const made = new Map<string, Element>();
function sign(fault: Fault): Element {
  let icon = made.get(fault);
  if (!icon) {
    const parts = shapes[signs[fault]].map(({ tag, fields }) => `<${tag} ${Object.entries(fields).map(([name, value]) => `${name}="${value}"`).join(' ')}/>`);
    const text = `<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${parts.join('')}</svg>`;
    icon = new DOMParser().parseFromString(text, 'text/html').body.firstElementChild!;
    icon.setAttribute('data-sign', fault);
    made.set(fault, icon);
  }
  return document.importNode(icon, true);
}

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

export class Table {
  private readonly caption: HTMLElement;
  private readonly card: HTMLElement;
  private readonly sizes: ResizeObserver;
  private readonly pen = document.createElement('canvas').getContext('2d')!;
  private readonly widths = new Map<string, number>();
  private columns: Column[] = [];
  private order: number[] = [];
  private rows = new Map<number, Row>();
  private readonly drawn = new Map<number, Line>();
  // The least width of each column, and whether one of its cells has a sign, which all of them then make room for.
  private least: number[] = [];
  private signed: boolean[] = [];
  private numbered = false;
  private grid: HTMLTableElement | null = null;
  private body!: HTMLTableSectionElement;
  private over!: HTMLTableRowElement;
  private under!: HTMLTableRowElement;
  private empty: HTMLTableRowElement | null = null;
  private heads: HTMLTableCellElement[] = [];
  private cols: HTMLElement[] = [];
  private fonts = { typed: '', italic: '', head: '' };
  // The canvas gives its font back in words of its own, so what was set last is kept here.
  private font = '';
  // How wide the first column is, and whether a name may have to be cut in it.
  private nameRoom = 0;
  private fitted = '';

  constructor(private readonly root: HTMLElement) {
    root.className = 'table';
    this.caption = make('div', 'table-caption', root);
    this.card = make('div', 'table-card', root);
    this.card.addEventListener('scroll', () => this.draw());
    this.sizes = new ResizeObserver(() => {
      if (!this.grid) return;
      this.fit();
      this.draw();
    });
    this.sizes.observe(this.card);
  }

  close() {
    this.sizes.disconnect();
    this.root.replaceChildren();
  }

  /** Shows a whole table. It keeps where it is scrolled. */
  show({ head, rows }: BodyToPage['table']) {
    const { scrollTop, scrollLeft } = this.card;
    this.caption.textContent = head.caption ?? '';
    this.caption.hidden = !head.caption;
    this.columns = head.columns;
    this.numbered = head.numbered === true;
    this.order = rows.map((row) => row.id);
    this.rows = new Map(rows.map(({ id, texts, more = [], mark, note }) => {
      const cells: Cell[] = texts.map((text) => ({ text }));
      for (const { at, ...what } of more) Object.assign(cells[at], what);
      return [id, { cells, mark, note }];
    }));
    this.drawn.clear();
    this.grid = null;
    if (head.none !== undefined) {
      this.card.replaceChildren(make('p', 'table-none'));
      this.card.firstElementChild!.textContent = head.none;
      return;
    }
    this.build(head);
    this.measure();
    this.space(0, 0);
    this.fit();
    this.card.scrollTop = scrollTop;
    this.card.scrollLeft = scrollLeft;
    this.draw();
  }

  /** Takes the cells, the marks and the rows that changed. */
  change({ order, marks = [], cells }: BodyToPage['rows']) {
    if (!this.grid) return;
    // The first row in view, and how much of it is scrolled away: it stays there, whatever comes above it.
    const first = Math.floor(this.card.scrollTop / rowHeight), within = this.card.scrollTop - first * rowHeight, before = this.order;
    if (order) {
      const kept = new Set(order);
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
      if (!row) this.rows.set(id, (row = { cells: this.columns.map(() => ({ text: '' })) }));
      // Whole as it came: a field that is not there is not as before.
      row.cells[at] = what;
      this.widen(at, what);
      touched.add(id);
    }
    for (const { row: id, mark, note } of marks) {
      const row = this.rows.get(id);
      if (!row) continue;
      row.mark = mark;
      row.note = note;
      if (mark) this.signed[0] = true;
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
    }
    this.draw();
  }

  // ---- What stands always ----

  private build(head: BodyToPage['table']['head']) {
    const grid = (this.grid = make('table', 'table-grid'));
    grid.setAttribute('role', 'grid');
    grid.setAttribute('aria-label', head.caption || head.columns[0]?.title || '');
    const group = make('colgroup', '', grid);
    this.cols = Array.from({ length: head.columns.length + (this.numbered ? 1 : 0) }, () => make('col', '', group));
    const row = make('tr', '', make('thead', '', grid));
    row.setAttribute('aria-rowindex', '1');
    if (this.numbered) make('th', 'table-left', row);
    this.heads = head.columns.map((column, at) => {
      const cell = make('th', at === 0 ? 'table-first' : '', row);
      cell.dataset.side = column.side;
      make('span', '', cell).textContent = column.title;
      if (column.mark) cell.append(sign(column.mark));
      say(cell, column.note ?? column.tip);
      return cell;
    });
    this.body = make('tbody', '', grid);
    this.over = this.gap();
    this.under = this.gap();
    this.empty = null;
    if (head.newRow !== undefined) {
      const line = make('tr', 'table-new', this.body), star = make('td', this.numbered ? 'table-left' : 'table-first', line);
      star.textContent = this.numbered ? '*' : `* ${head.newRow}`;
      if (this.numbered) make('td', 'table-first', line).textContent = head.newRow;
      for (let at = 1; at < head.columns.length; at++) make('td', '', line);
      this.empty = make('tr', 'table-empty', this.body);
      const cell = make('td', '', this.empty);
      cell.colSpan = this.cols.length;
      cell.textContent = head.empty ?? '';
    }
    this.card.replaceChildren(grid);
    this.count();
    // The fonts the cells have, read from the page and typed nowhere.
    const probe = make('td', '', make('tr', '', this.body));
    this.fonts = { typed: fontOf(probe), italic: '', head: this.heads[0] ? fontOf(this.heads[0]) : '' };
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

  private need(cell: Cell, at: number) {
    // A canvas gives a hair less than a slanted text takes.
    return Math.ceil(this.widthOf(this.shown(cell, at), this.kindOf(cell, at) === 'typed' ? this.fonts.typed : this.fonts.italic)) + 1 + pad;
  }

  // Every text counts, also of rows that are not in view, or a column would jump as they come.
  private measure() {
    this.widths.clear();
    this.least = this.columns.map(({ title }) => Math.max(leastWidth, Math.ceil(this.widthOf(title, this.fonts.head)) + 1 + pad));
    this.signed = this.columns.map(({ mark }) => mark !== undefined);
    for (const row of this.rows.values()) {
      row.cells.forEach((cell, at) => this.widen(at, cell));
      if (row.mark) this.signed[0] = true;
    }
  }

  // A column grows with a text and never shrinks before the table comes anew, so nothing jumps while the user types.
  private widen(at: number, cell: Cell) {
    this.least[at] = Math.max(this.least[at], this.need(cell, at));
    if (faultOf(cell)) this.signed[at] = true;
  }

  private fit() {
    const left = this.numbered ? leftWidth : 0, room = this.card.clientWidth - left;
    const least = this.least.map((width, at) => width + (this.signed[at] ? signRoom : 0));
    const all = least.reduce((sum, width) => sum + width, 0);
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
    const widths = [...(this.numbered ? [leftWidth] : []), ...(cut ? [most] : []), ...wide];
    const now = `${widths.join()}|${this.signed.join()}|${cut}`;
    if (now === this.fitted && this.cols[0]?.style.width) return;
    this.fitted = now;
    widths.forEach((width, index) => (this.cols[index].style.width = `${width}px`));
    this.grid!.style.width = `${widths.reduce((total, width) => total + width, 0)}px`;
    this.grid!.toggleAttribute('data-numbered', this.numbered);
    this.heads.forEach((cell, at) => cell.toggleAttribute('data-room', this.signed[at]));
    const names = (widths[left ? 1 : 0] ?? 0) - pad - (this.signed[0] ? signRoom : 0);
    this.nameRoom = cut ? names : Infinity;
    this.title();
    for (const [id, line] of this.drawn) this.write(line, this.rows.get(id)!);
  }

  // The first column's title is cut as its names are: it never scrolls into view.
  private title() {
    const [cell] = this.heads, [column] = this.columns;
    if (!cell) return;
    const words = this.cut(column.title, this.fonts.head);
    cell.firstElementChild!.textContent = words;
    say(cell, column.note ?? column.tip ?? (words === column.title ? undefined : column.title));
  }

  private name(cell: Cell) {
    return this.cut(this.shown(cell, 0), this.kindOf(cell, 0) === 'typed' ? this.fonts.typed : this.fonts.italic);
  }

  // A name that is too long is cut in its middle and keeps its end, which is where names differ.
  private cut(text: string, font: string): string {
    if (this.widthOf(text, font) <= this.nameRoom) return text;
    // By what a reader sees as one letter, so that none is cut in two.
    const letters = [...new Intl.Segmenter().segment(text)].map(({ segment }) => segment);
    let best = '\u2026', low = 1, high = letters.length - 1;
    while (low <= high) {
      const keep = (low + high) >> 1, end = Math.min(tail, (keep + 1) >> 1);
      const candidate = `${letters.slice(0, keep - end).join('')}\u2026${letters.slice(letters.length - end).join('')}`;
      if (this.widthOf(candidate, font) <= this.nameRoom) {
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
  }

  private line(id: number): Line {
    const element = make('tr', '');
    element.dataset.row = String(id);
    if (this.numbered) make('td', 'table-left', element);
    const cells = this.columns.map((column, at) => {
      const cell = make('td', at === 0 ? 'table-first' : '', element);
      cell.dataset.at = String(at);
      if (column.kind !== 'typed') cell.setAttribute('aria-readonly', 'true');
      // A text begins at the side of its own direction, and stands on the cell's side.
      make('span', '', cell).dir = 'auto';
      return cell;
    });
    return { element, cells };
  }

  private write({ element, cells }: Line, row: Row) {
    let gravest = row.mark;
    row.cells.forEach((cell, at) => {
      const place = cells[at], text = place.firstElementChild!, words = at === 0 ? this.name(cell) : this.shown(cell, at), whole = this.shown(cell, at);
      if (text.textContent !== words) text.textContent = words;
      set(place, 'data-side', cell.side ?? this.columns[at].side);
      const kind = this.kindOf(cell, at);
      set(place, 'data-kind', kind === 'typed' ? undefined : kind);
      set(place, 'data-state', cell.state);
      place.toggleAttribute('data-room', this.signed[at]);
      // One sign for one fault. The row's own stands in the first cell, joined with that cell's.
      const own = faultOf(cell), refused = cell.state === 'refused', fault = at === 0 ? worse(row.mark, own) : own;
      const drawn = place.querySelector('svg');
      if (drawn?.getAttribute('data-sign') !== (fault ?? undefined)) {
        drawn?.remove();
        if (fault) place.append(sign(fault));
      }
      set(place, 'aria-invalid', fault === 'error' ? 'true' : undefined);
      const notes = refused ? cell.reason : lines(at === 0 ? row.note : undefined, cell.note);
      say(place, notes ?? (kind === 'typed' ? undefined : lines(cell.says ?? this.columns[at].says)) ?? (words === whole ? undefined : whole));
      gravest = worse(gravest, own);
    });
    set(element, 'data-fault', gravest);
  }
}
