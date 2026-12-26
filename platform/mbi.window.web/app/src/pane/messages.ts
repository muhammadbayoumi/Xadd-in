// The fields of the side pane, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface PaneToWindow {
  picked: { entity: string };
  choose: Record<string, never>;
}

export interface PaneToPage {
  drawing: { caption: string; svg: string; hidden?: string };
  pane: Record<string, never>;
  marked: Record<string, never>;
}
