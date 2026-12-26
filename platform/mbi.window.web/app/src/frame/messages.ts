// The fields of what stands round the page, by the names of their messages. A field that the page sends is one text, one whole number or one flag:
// the window refuses a list, an object, and a message over 100,000 characters. A name whose task has not come has no field yet.
export interface FrameToWindow {
  press: Record<string, never>;
  open: Record<string, never>;
  drag: Record<string, never>;
  setting: Record<string, never>;
}

export interface FrameToPage {
  frame: Record<string, never>;
  widths: Record<string, never>;
  settings: Record<string, never>;
}
