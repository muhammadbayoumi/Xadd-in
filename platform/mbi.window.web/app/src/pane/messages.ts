// The fields of the side pane, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface PaneToWindow {
  picked: { entity: string };
  choose: { project: string; tab: string; what: string; value: string };
}

export interface PaneToPage {
  drawing: { parts: { caption: string; svg: string; height: number; hidden: string }[] };
  pane: {
    tab: string;
    choice: {
      label: string;
      chosen: string;
      items: { text: string; error: string | null }[];
      line: { words: string; value: string; kind: 'typed' | 'derived' | 'inherited'; says: string | null }[];
    } | null;
    views: { id: string; title: string }[];
    view: string;
    notes: { text: string; go: boolean }[];
    none: string | null;
  };
  marked: Record<string, never>;
}
