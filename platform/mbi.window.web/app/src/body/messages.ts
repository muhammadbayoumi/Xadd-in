// The fields of the page in the middle, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface BodyToWindow {
  select: Record<string, never>;
  draft: Record<string, never>;
  typed: Record<string, never>;
  delete: Record<string, never>;
  paste: Record<string, never>;
  clear: Record<string, never>;
  undo: Record<string, never>;
  redo: Record<string, never>;
}

export interface BodyToPage {
  table: Record<string, never>;
  rows: Record<string, never>;
  answer: Record<string, never>;
  go: Record<string, never>;
}
