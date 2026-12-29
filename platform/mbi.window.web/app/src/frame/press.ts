import { post } from '../host';
import { confirmCell, cursorTable } from '../body/TablesPane';
import { waitForRow } from '../body/rowPress';
import { askFirst } from './Card';
import type { FrameButton } from './messages';

// A click on the sidebar toggle moves focus to the top row before the press. Remember which work area
// the user left, so the toggle and its shortcut give the window the same hint.
let paneToggle: number | undefined;
export function rememberPane(sidebar?: FrameButton) {
  paneToggle = sidebar?.press;
}

// The one way a button of the frame is pressed, wherever it stands. The window finds it by its number. A button that asks first
// opens its card and sends nothing yet. One that is off is stopped before: button.js its press, and shortcuts.ts its key.
export function pressButton(button: FrameButton, event?: KeyboardEvent) {
  const rowKey = button.key === 'Ctrl+Enter';
  const table = rowKey ? cursorTable() : undefined;
  const edited = rowKey && confirmCell(event);
  if (!button.on && !edited) return;
  if (button.confirm !== null) return askFirst(button);
  const turn = table && waitForRow(table, button.press);
  const paneActive = button.press === paneToggle;
  post('press', { button: button.press, confirmed: false, ...(rowKey && { rowKey }), ...(turn && { turn }), ...(paneActive && { paneActive }) });
}
