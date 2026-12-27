// The fields of the page in the middle, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface BodyToWindow {
  /** Where the cursor is: the page as `table` gave it, the table, the row (0 on the new-row line) and the column's name, empty when there is no cell. */
  select: { page: string; table: string; row: number; column: string };
  draft: Record<string, never>;
  typed: Record<string, never>;
  delete: Record<string, never>;
  paste: Record<string, never>;
  clear: Record<string, never>;
  undo: Record<string, never>;
  redo: Record<string, never>;
}

/** A fault: its sign and its words. */
export interface Marked {
  mark?: 'error' | 'warning';
  note?: string;
}

/** What a cell has besides its text. A field that is not there has the value beside it. */
export interface More extends Marked {
  /** The text it opens with: the shown one. */
  open?: string;
  /** The column's. */
  side?: 'left' | 'middle' | 'right';
  /** The column's; a filled column's values are derived. */
  kind?: 'typed' | 'derived' | 'inherited';
  /** What an italic value says besides itself: the column's. */
  says?: string;
  /** Written. */
  state?: 'waiting' | 'refused';
  /** Why it was refused, and the project's own value. */
  reason?: string;
  held?: string;
}

export interface Column extends Marked {
  /** An edit names its column by it. */
  name: string;
  /** The name with its unit. */
  title: string;
  side: 'left' | 'right';
  /** Nothing is typed in the last two. */
  kind: 'typed' | 'derived' | 'filled';
  says?: string;
  tip?: string;
  list?: string[];
}

/** A changed cell, whole, by its row's id and its column's place from 0. */
export type ChangedCell = { row: number; at: number; text: string } & More;

export interface TableHead {
  caption?: string;
  /** Why there is no such table: then it shows nothing else. */
  none?: string;
  /** The next four are there only in a table that takes rows. */
  add?: string;
  newRow?: string;
  empty?: string;
  /** A narrow column at the left, for the new row's star. */
  numbered?: boolean;
  columns: Column[];
}

export interface BodyToPage {
  /** A whole table of a page, whose tables stand in the order of `tables`. `last` is the highest edit number the window received. */
  table: {
    page: string;
    tables: string[];
    id: string;
    last: number;
    head: TableHead;
    rows: ({ id: number; texts: string[]; more?: ({ at: number } & More)[] } & Marked)[];
  };
  /** What changed in one. A row that is not in `order` is gone, and one that comes back brings all its cells. */
  rows: {
    id: string;
    order?: number[];
    /** A row's own mark; an entry with none takes it away. */
    marks?: ({ row: number } & Marked)[];
    cells: ChangedCell[];
  };
  answer: Record<string, never>;
  go: Record<string, never>;
}
