// The numbers of the page's edits, and which cell still waits for which answer, with no element in it. The page shows a typed text
// at once and never waits, so an answer to an older edit can come when the user has already typed over it.

let last = 0;
let lowest = 0;
let lastAdd = 0;

export const nextLine = () => --lowest;

/** The window has received an edit of this number: a page that starts anew goes on after it. Gives whether the window has gone below
 * every row id that was given out here: those of new rows go on from there. */
export const received = (number: number, row = 0) => {
  const passed = row < lowest;
  last = Math.max(last, number);
  lowest = Math.min(lowest, row);
  return passed;
};

/** The next edit's number: one row of them for all the tables of the page. */
export const nextEdit = () => ++last;

/** Whether the edit of this number was asked for before the last press on Add. */
export const isBeforeAdd = (edit?: number) => edit !== undefined && edit < lastAdd;

/** Check the entire envelope before spending an edit number. */
export function fits(name: string, protocol: number, fields: object) {
  return JSON.stringify({ t: name, v: protocol, ...fields, edit: last + 1 }).length <= 100000;
}

interface Edit {
  row: number;
  /** Undefined for the row itself, which Add made. */
  cell?: string;
  text: string;
}

/** Each outstanding edit keeps a local row alive. Only the latest one protects its cell's text. */
export class Unanswered {
  // Keep the text here too. A row can leave the grid and return before its answer.
  private readonly newest = new Map<string, Edit>();
  private readonly pending = new Map<number, Edit>();
  private lastTyped = 0;

  /** A cell has a new edit, and what comes for an older one is no longer its own. */
  sent(row: number, column: string, edit: number, text: string) {
    const sent = { row, cell: place(row, column), text };
    this.lastTyped = edit;
    this.pending.set(edit, sent);
    this.newest.set(sent.cell, sent);
  }

  typedSince(edit?: number) { return edit !== undefined && edit < this.lastTyped; }

  /** A row that Add made, which waits for its answer as a value does. */
  added(row: number, edit: number) {
    lastAdd = edit;
    this.pending.set(edit, { row, text: '' });
  }

  /** Whether that row, or any, has not been taken by the window yet. */
  adding(row?: number) {
    for (const edit of this.pending.values()) if (edit.cell === undefined && (row === undefined || edit.row === row)) return true;
    return false;
  }

  /** Whether that number is a press on Add, still unanswered. */
  isAdd(edit?: number) {
    const waits = this.pending.get(edit ?? 0);
    return !!waits && waits.cell === undefined;
  }

  waiting(row: number) {
    for (const edit of this.pending.values()) if (edit.row === row) return true;
    return false;
  }

  text(row: number, column: string) {
    return this.newest.get(place(row, column))?.text;
  }

  /** That edit has its answer, one that says it waits too: from now on its cell takes whatever comes. */
  answered(edit: number) {
    const done = this.pending.get(edit);
    if (!done) return;
    this.pending.delete(edit);
    if (done.cell !== undefined && this.newest.get(done.cell) === done) this.newest.delete(done.cell);
    return done;
  }

  /** A whole table came, which holds every edit up to that number. */
  held(edit: number) {
    const held = [];
    for (const number of this.pending.keys()) if (number <= edit) held.push(this.answered(number)!);
    return held;
  }
}

const place = (row: number, column: string) => `${row}/${column}`;
