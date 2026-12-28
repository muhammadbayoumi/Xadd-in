import { post } from '../host';
import { confirmCell, cursorTable } from '../body/TablesPane';
import { waitForRow } from '../body/rowPress';
import { askFirst } from './Card';
import type { FrameButton } from './messages';

// The one way a button of the frame is pressed, wherever it stands. The window finds it by its number. A button that asks first
// opens its card and sends nothing yet. One that is off is stopped before: button.js its press, and shortcuts.ts its key.
export function pressButton(button: FrameButton, event?: KeyboardEvent) {
  const rowKey = button.key === 'Ctrl+Enter';
  const table = rowKey ? cursorTable() : undefined;
  const edited = rowKey && confirmCell(event);
  if (!button.on && !edited) return;
  if (button.confirm !== null) return askFirst(button);
  const turn = table && waitForRow(table, button.press);
  post('press', { button: button.press, confirmed: false, ...(rowKey && { rowKey }), ...(turn && { turn }) });
}
