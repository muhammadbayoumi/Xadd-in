import { Fragment } from 'react';
import { Icon } from '../Icon';
import type { FrameButton } from './messages';
import { pressButton } from './press';

// The rows of any menu of the frame, from its groups of buttons, with a divider between two groups. controls/menu.js opens the
// menu, moves in it and closes it before a row is pressed.
export function MenuRows({ groups }: { groups: { buttons: FrameButton[] }[] }) {
  return groups.map(({ buttons }, at) => <Fragment key={buttons[0].press}>
    {at > 0 && <hr />}
    {buttons.map((button) => <button key={button.press} role="menuitem" tabIndex={-1} aria-disabled={!button.on || undefined}
      aria-description={button.why ?? undefined} data-kind={button.emphasis === 'destructive' ? 'danger' : undefined}
      onClick={() => pressButton(button)}>
      {button.glyph !== null && <Icon name={button.glyph} />}
      <span>{button.label}</span>
    </button>)}
  </Fragment>);
}
