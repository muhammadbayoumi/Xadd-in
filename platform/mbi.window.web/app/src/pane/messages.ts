import type { Band } from '../drawing/drawing-view';

// The fields of the side pane, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
type Room = 'side' | 'page';

export interface PaneToWindow {
  /** The project and the page, or the side pane's tab, are those the drawing came for. */
  picked: { room: Room; project: string; page: string; tab: string; entity: string };
  /** With an empty `tab` it is a choice on the page, and `page` names that page. */
  choose: { project: string; tab: string; what: string; value: string; page?: string };
}

/** A row of choices, over the pane or over the page's tables. */
export interface Choice {
  label: string;
  chosen: string;
  items: { text: string; error: string | null }[];
  line: { words: string; value: string; kind: 'typed' | 'derived' | 'inherited'; says: string | null }[];
}

export interface PaneToPage {
  facts: {
    project: string;
    tab: string;
    title: string;
    none: string | null;
    sections: {
      words: boolean;
      sketches: { caption: string; says: string; width: number; height: number; svg: string }[];
      title: string | null;
      card: boolean;
      note: string | null;
      facts: { name: string; value: string; now: boolean }[];
    }[];
  };
  findings: {
    project: string;
    tab: string;
    rows: {
      id: number;
      kind: 'error' | 'warning' | 'info';
      name: string;
      title: string;
      lines: string[];
      last: string[];
      spoken: string;
      go: boolean;
      action?: string;
      place?: string;
    }[];
    failed: { text: string; again: string | null; off: string | null } | null;
    checking: { name: string; slow: string; after: number } | null;
    empty: string | null;
    note: string | null;
    notice?: string;
    at: number | null;
  };
  drawing: { room: Room; parts: { caption: string; svg: string; height: number; hidden: string }[] };
  pane: {
    room: Room;
    tab: string;
    choice: Choice | null;
    views: { id: string; title: string }[];
    view: string;
    notes: { text: string; go: boolean }[];
    none: string | null;
  };
  marked: { room: Room; entities: string[]; band?: Band };
}
