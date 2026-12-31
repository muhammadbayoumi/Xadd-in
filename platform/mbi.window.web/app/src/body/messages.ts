import { post } from '../host';
import type { Shape } from '../lucide';
import { shownProject } from '../frame/PageRoom';

/** Open a side tab without changing the page. */
export function openTab(tab: string) {
  post('open', { project: shownProject(), page: '', tab });
}

// The fields of the page in the middle, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface BodyToWindow {
  topic: { page: string; table: string; topic: string };
  finished: { turn: number };
  /** Where the cursor is: the page as `table` gave it, the table, the row (negative on the new-row line) and the column's name, empty when there is no cell. */
  select: { page: string; table: string; row: number; column: string; here: boolean; went?: boolean; fault?: boolean };
  /** The text of a cell that is still open. `open` false: it was closed and nothing was taken, and the other fields say nothing. */
  draft: { page: string; table: string; row: number; column: string; text: string; open: boolean };
  /** A text that was taken, with the page's number for it. `back`: a refused text is taken back, and the cell has the project's value again. */
  typed: { edit: number; page: string; table: string; row: number; column: string; text: string; back: boolean };
  switch: { edit: number; page: string; table: string; topic: string; line: string; option: number };
  add: { page: string; table: string; edit: number; row: number };
  /** Comma-separated row ids. */
  delete: { edit: number; page: string; table: string; rows: string };
  paste: CellSelection;
  fill: CellSelection;
  clear: CellSelection;
  /** For undo and redo an empty page means the open page of that project, when the page shown has no tables. */
  undo: { edit: number; page: string; project: string };
  redo: { edit: number; page: string; project: string };
}

/** Comma-separated row ids. Each column name follows its UTF-16 length and a colon. */
type CellSelection = { edit: number; page: string; table: string; rows: string; columns: string };

/** Both forms on the wire. The table handler takes only the table form until issue 2330. */
export type Answer = BodyToPage['answer'] | StepAnswer;

/** The page-wide form of answer: for undo and redo, and for a refused paste, fill or clear whose table has left the page. */
export interface StepAnswer {
  edit: number;
  page: string;
  state?: 'refused';
  says?: string;
  /** Rows that it took out are still shown, and go with a later message. */
  goes?: true;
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
  /** What a copy gives, where it is neither the shown text nor the one it opens with. */
  copy?: string;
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

export interface RowStatus extends Marked {
  total?: true;
  state?: 'new' | 'adding' | 'deleting';
  says?: string;
  reason?: string;
}

export interface TableHead {
  above?: { title: string; lines: string[] }[];
  lines?: string[];
  addOff?: string;
  deleteOff?: string;
  deletes: boolean;
  deleting?: string;
  readOnly?: string;
  keys: number[];
  /** Empty names take their values in order from the row's extra fields. */
  copied: string[];
  extra?: Record<number, string[]>;
  caption?: string;
  kinds?: boolean;
  /** The tab that explains the columns. */
  about?: string;
  /** Why there is no such table: then it shows nothing else. */
  none?: string;
  /** The next four are there only in a table that takes rows. */
  add?: string;
  newRow?: string;
  empty?: string;
  /** A narrow column at the left, for the new row's star. */
  numbered?: boolean;
  columns: Column[];
  /** A Copy button stands at the right end of the heading, with the window's words. `name` is what a screen reader hears. */
  copy?: { label: string; name: string; done: string; refused: string };
}

export interface DetailPath { d: string; width?: string; dash?: string }
/** The four rows, in order, describe side cover, bottom cover, minimum spacing and lap spacing. */
export interface CoverSettings {
  headings: string[]; hints: string[]; individual: string;
  scope: string; bottomDefault: number; definitions: string[];
  side: {
    decimal: string; diameter: number; count: number; longitudinal: number; spiral: number; ring: number; ringInset: number;
    mark: string; title: string; face: string; outer: string; steel: string[];
    variable: string; contact: string; outside: string;
  };
  bottom: { title: string; end: string; face: string; outside: string };
  captions: string[]; labels: string[]; toe: DetailPath[];
}

/** Three diameter multiples, a stagger choice and a fixed minimum length. */
export interface LapSettings {
  headings: string[]; hints: string[]; scope: string; decimal: string; threshold: number;
  materials: string; defaults: { small: number; large?: number }[]; stagger: string[];
  labels: string[]; captions: string[]; lap: string; offset: string; below: string; from: string;
}

export interface HeadSettings {
  unitNames: string[]; exampleDiameter: number; example: string; flush: string;
  headings: string[]; hints: string[]; captions: string[]; labels: string[]; decimal: string; units: string[];
  setback: number; cutOff: string; soffit: string; ends: string; automatic: string; scope: string;
}

export interface RecordTopic {
  id: string; group: string; title: string; icon: Shape[];
  own: number;
  fault?: 'error' | 'warning';
  rows?: RecordRow[];
  choices?: RecordChoices;
  cover?: CoverSettings;
  laps?: LapSettings;
  head?: HeadSettings;
}

export interface RecordRow {
  id: string; name: string;
  column?: string; unit?: string; unitColumn?: string;
  control: 'words' | 'text' | 'lines' | 'list' | 'box';
  value?: string;
  blank: string; own: boolean;
}

export interface RecordChoices {
  column: string;
  name: string; value: string; usual: string; one: string; all: string; note: string; line: string;
  items: { id: string; group: string; title: string; words: string; note?: string;
    options: string[]; chosen: number; usual: number; always?: string }[];
}

export interface BodyToPage {
  sketch: { sketch: null | { caption: string; says: string; svg: string;
    links: { entity: string; table: string; row: number; column: string }[] } };
  topic: { page: string; topic: string };
  record: {
    page: string; id: string;
    of: { project: string; page: string };
    opening: string; undo: boolean; redo: boolean; topics: RecordTopic[];
    faultsTab?: string;
  };
  finish: { turn: number };
  /** A whole table of a page, whose tables stand in the order of `tables`. `last` is the highest edit number the window received. */
  table: {
    page: string;
    tables: string[];
    id: string;
    last: number;
    /** New row ids continue below this number after a reload, and where the table shows another choice. */
    lowest: number;
    /** The saved cell, only for a newly created table. */
    cursor?: { row: number; column: string };
    /** A cell that was open, with the text the window heard last. Also restored when the new-row line returns. */
    draft?: { row: number; at: number; text: string };
    head: TableHead;
    rows: ({ id: number; texts: string[]; more?: ({ at: number } & More)[] } & RowStatus)[];
  };
  /** What changed in one. A row that is not in `order` is gone, and one that comes back brings all its cells. */
  rows: {
    id: string;
    order?: number[];
    /** The whole row status. The id alone clears it. */
    marks?: ({ row: number } & RowStatus)[];
    cells: ChangedCell[];
  };
  /** What became of an edit: written where there is no state. One that waits is answered again when it has ended. */
  answer: {
    id: string;
    edit: number;
    state?: 'waiting' | 'refused';
    /** Also where no cell can say it: the row is gone. */
    reason?: string;
    order?: number[];
    marks?: ({ row: number } & RowStatus)[];
    cells: ChangedCell[];
  };
  /** Row 0 names the new-row line, or with an empty column no cell: the table gets the keyboard alone. With stay the keyboard is not
   * moved: the row was picked on a drawing. With edit, the number of the undo or redo that it answers, it waits for any open cell. */
  go: { page: string; table: string; row: number; column: string; line?: string; stay?: boolean; edit?: number; turn?: number };
}
