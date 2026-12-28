// Where the cursor of a table is and what is selected, with no element in it. Both are held by the row's id and the column's
// name, and never by a place, so they stay on the user's rows when rows come and go. The new-row line keeps its id when typing makes it a row.

export interface Cell {
  row: number;
  column: string;
}

/** A key as the table hears it. */
export interface Key {
  key: string;
  /** The letter by the user's layout: 65 is A, also where the key gives an Arabic letter. */
  keyCode: number;
  ctrlKey: boolean;
  shiftKey: boolean;
}

export class Selection {
  /** The current cell, or null in a table with no cell. */
  cursor: Cell | null = null;
  /** The rows and the columns of the range: the current cell's alone when nothing more is selected. */
  rows = new Set<number>();
  // Only an explicit row gesture authorizes Delete, even in a one-column table.
  wholeRows = false;
  columns = new Set<string>();
  // The cell where the range began.
  private start: Cell | null = null;
  private order: number[] = [];
  private names: string[] = [];
  private line = 0;

  /** Whether more than the current cell is selected. */
  get several() {
    return this.wholeRows || this.rows.size * this.columns.size > 1;
  }

  /** The current cell's row by its number in the order; the new-row line is the one after the last. -1 is none. */
  get index() {
    return this.cursor ? this.placeOf(this.cursor.row) : -1;
  }

  /** The current cell's column by its place. */
  get at() {
    return this.cursor ? this.names.indexOf(this.cursor.column) : -1;
  }

  /** A change of order does not change membership, but does change the order on the clipboard. */
  selected() {
    return { rows: this.order.filter(row => this.rows.has(row)), columns: this.names.filter(name => this.columns.has(name)) };
  }

  /** A paste takes the old id without drawing or selecting any of the rows it may add. */
  renewLine(line: number) {
    this.line = line;
    this.go(this.order.length, this.at);
  }

  private get last() {
    return this.order.length - 1 + (this.line ? 1 : 0);
  }

  private placeOf(row: number) {
    return row === this.line ? this.order.length : this.order.indexOf(row);
  }

  private cellAt(index: number, at: number): Cell {
    return { row: index >= this.order.length ? this.line : this.order[index], column: this.names[at] };
  }

  /**
   * Takes the table as it is now. The rows that are gone leave the selection. Where the cursor's own row is gone, it goes to the
   * row that is new and stands in its place, else to the nearest of the rows before that is still there, the one below first.
   */
  take(order: number[], names: string[], line: number, saved?: Cell) {
    const before = this.order, was = this.index;
    this.order = order;
    this.names = names;
    this.line = line;
    if (names.length === 0 || this.last < 0) {
      this.cursor = this.start = null;
      this.wholeRows = false;
      this.rows.clear();
      this.columns.clear();
      return;
    }
    if (!this.cursor) {
      if (saved && order.includes(saved.row) && names.includes(saved.column)) return this.go(order.indexOf(saved.row), names.indexOf(saved.column));
      return this.go(0, 0);
    }
    const now = new Set(order), held = new Set(before);
    const there = ({ row, column }: Cell) => (row === this.line || now.has(row)) && names.includes(column);
    const column = names.includes(this.cursor.column) ? this.cursor.column : names[0];
    let row = this.cursor.row;
    if (row !== this.line && !now.has(row)) row = this.nearest(before, was, now, held);
    this.cursor = { row, column };
    if (this.start && !there(this.start)) this.start = this.cursor;
    for (const id of this.rows) if (id !== this.line && !now.has(id)) this.rows.delete(id);
    for (const name of this.columns) if (!names.includes(name)) this.columns.delete(name);
    // What is left of a range stays chosen, also where the cursor had to leave it. One cell is no range.
    if (this.wholeRows) this.columns = new Set(names);
    else if (!this.several) this.only();
  }

  private nearest(before: number[], was: number, now: Set<number>, held: Set<number>): number {
    const typed = this.order[was];
    if (typed !== undefined && !held.has(typed)) return typed;
    for (let away = 1; away <= before.length; away++) {
      for (const near of [before[was + away], before[was - away]]) if (near !== undefined && now.has(near)) return near;
    }
    // None of the rows before is left.
    return this.line ? this.line : this.order[Math.min(was, this.order.length - 1)];
  }

  private only() {
    this.start = this.cursor;
    this.rows = new Set([this.cursor!.row]);
    this.columns = new Set([this.cursor!.column]);
  }

  /** Goes to a cell by its places, or lengthens the range to it from the cell where it began. */
  go(index: number, at: number, lengthen = false) {
    this.wholeRows = false;
    const passed = lengthen ? this.passed() : null;
    // The new-row line is in no range of several cells.
    const row = Math.max(0, Math.min(lengthen ? Math.max(0, this.order.length - 1) : this.last, index));
    this.cursor = this.cellAt(row, Math.max(0, Math.min(this.names.length - 1, at)));
    if (!lengthen || !this.start || this.start.row === this.line || this.cursor.row === this.line) return this.only();
    const [top, bottom] = [this.placeOf(this.start.row), this.index].sort((a, b) => a - b);
    const [left, right] = [this.names.indexOf(this.start.column), this.at].sort((a, b) => a - b);
    this.rows = new Set(this.order.slice(top, bottom + 1).filter((id) => !passed!.has(id)));
    this.columns = new Set(this.names.slice(left, right + 1));
  }

  // The rows that came between the selected ones: the user did not choose them, so a longer range does not take them either.
  private passed() {
    if (!this.start || !this.cursor) return new Set<number>();
    const [top, bottom] = [this.placeOf(this.start.row), this.index].sort((a, b) => a - b);
    return new Set(this.order.slice(top, bottom + 1).filter((id) => !this.rows.has(id) && id !== this.cursor!.row));
  }

  /** Selects whole rows: the one of that place, or all from where the range began. */
  whole(index: number, lengthen = false) {
    if (index < 0 || index >= this.order.length) return this.go(index, this.at);
    this.go(index, lengthen ? this.at : 0, lengthen);
    this.columns = new Set(this.names);
    this.wholeRows = true;
  }

  /** Does what a key says, and whether it was one of the table's. page is how many rows a page goes. */
  key({ key, keyCode, ctrlKey, shiftKey }: Key, page: number, typed: number[]): boolean {
    if (!this.cursor) return false;
    const { index, at } = this, bottom = Math.max(0, this.order.length - 1), end = this.names.length - 1;
    const to = (row: number, column: number) => (this.go(row, column, shiftKey), true);
    if (keyCode === 65 && ctrlKey && !shiftKey && this.order.length > 0) {
      this.wholeRows = true;
      this.rows = new Set(this.order);
      this.columns = new Set(this.names);
      return true;
    }
    switch (key) {
      case 'Enter':
        if (!ctrlKey) this.go(index + 1, at);
        return true;
      case 'Tab': {
        if (ctrlKey || !typed.length) return false;
        const next = shiftKey ? typed.filter((place) => place < at).at(-1) : typed.find((place) => place > at);
        const row = next !== undefined ? index : index + (shiftKey ? -1 : 1);
        if (row < 0 || row > this.last) return false;
        this.go(row, next ?? (shiftKey ? typed.at(-1)! : typed[0]));
        return true;
      }
      case 'ArrowUp': return to(ctrlKey ? 0 : index - 1, at);
      case 'ArrowDown': return to(ctrlKey ? Math.max(index, bottom) : index + 1, at);
      case 'ArrowLeft': return to(index, ctrlKey ? 0 : at - 1);
      case 'ArrowRight': return to(index, ctrlKey ? end : at + 1);
      case 'Home': return to(ctrlKey ? 0 : index, 0);
      case 'End': return to(ctrlKey ? bottom : index, end);
      case 'PageUp': return to(index - page, at);
      case 'PageDown': return to(Math.max(index, Math.min(bottom, index + page)), at);
      case ' ':
        if (!shiftKey || ctrlKey || this.cursor.row === this.line) return false;
        this.wholeRows = true;
        this.columns = new Set(this.names);
        return true;
      default: return false;
    }
  }
}
