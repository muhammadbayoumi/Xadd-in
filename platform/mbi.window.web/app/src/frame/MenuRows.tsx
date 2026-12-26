import { Icon } from '../Icon';
import type { FrameButton } from './messages';
import { pressButton } from './press';

// The rows of any menu of the frame, from its groups of buttons, with a divider between two groups. controls/menu.js opens the
// menu, moves in it and closes it before a row is pressed. All stand in one list: a row in a list of its group's would be made
// anew, and lose the focus, when the group's first row goes.
export function MenuRows({ groups }: { groups: { buttons: FrameButton[] }[] }) {
  return groups.filter(({ buttons }) => buttons.length > 0).flatMap(({ buttons }, at) => [
    at > 0 && <hr key={`over ${at}`} />,
    ...buttons.map((button) => <button key={button.press} role="menuitem" tabIndex={-1} aria-disabled={!button.on || undefined}
      aria-description={button.why ?? undefined} data-kind={button.emphasis === 'destructive' ? 'danger' : undefined}
      onClick={() => pressButton(button)}>
      {button.glyph !== null && <Icon name={button.glyph} />}
      <span>{button.label}</span>
    </button>),
  ]);
}
