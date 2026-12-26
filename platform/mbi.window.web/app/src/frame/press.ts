import { post } from '../host';
import type { FrameButton } from './messages';

// The one way a button of the frame is pressed, wherever it stands. The window finds it by its number. A button that asks first
// sends nothing yet: its card comes with task 2.10, in this function.
export function pressButton({ press, confirm }: FrameButton) {
  if (confirm === null) post('press', { button: press, confirmed: false });
}
