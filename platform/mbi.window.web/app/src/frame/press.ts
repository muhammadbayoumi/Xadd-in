import { post } from '../host';
import { askFirst } from './Card';
import type { FrameButton } from './messages';

// The one way a button of the frame is pressed, wherever it stands. The window finds it by its number. A button that asks first
// opens its card and sends nothing yet. One that is off is stopped before: button.js its press, and shortcuts.ts its key.
export function pressButton(button: FrameButton, rowKey = false) {
  if (button.confirm === null) post('press', { button: button.press, confirmed: false, ...(rowKey && { rowKey }) });
  else askFirst(button);
}
