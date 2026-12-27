// The numbers of the page's edits, and which cell still waits for which answer, with no element in it. The page shows a typed text
// at once and never waits, so an answer to an older edit can come when the user has already typed over it.

let last = 0;

/** The window has received an edit of this number: a page that starts anew goes on after it. */
export const received = (number: number) => void (last = Math.max(last, number));

/** The next edit's number: one row of them for all the tables of the page. */
export const nextEdit = () => ++last;

/** The cells of one table whose newest edit has no answer yet. */
export class Unanswered {
  // Keep the text here too. A row can leave the grid and return before its answer.
  private readonly newest = new Map<string, { edit: number; text: string }>();

  /** A cell has a new edit, and what comes for an older one is no longer its own. */
  sent(row: number, column: string, edit: number, text: string) {
    this.newest.set(place(row, column), { edit, text });
  }

  text(row: number, column: string) {
    return this.newest.get(place(row, column))?.text;
  }

  /** That edit has its answer, one that says it waits too: from now on its cell takes whatever comes. */
  answered(edit: number) {
    for (const [cell, newest] of this.newest) if (newest.edit === edit) this.newest.delete(cell);
  }

  /** A whole table came, which holds every edit up to that number. */
  held(edit: number) {
    for (const [cell, newest] of this.newest) if (newest.edit <= edit) this.newest.delete(cell);
  }
}

const place = (row: number, column: string) => `${row}/${column}`;
