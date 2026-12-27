import { Icon } from '../Icon';
import type { FrameButton } from './messages';
import { pressButton } from './press';

export const kindOf = { primary: 'main', destructive: 'danger', secondary: undefined };

// One button of the frame with its icon and its words, as a banner and a start page have it.
export function PressButton({ button }: { button: FrameButton }) {
  return <button className="button" data-kind={kindOf[button.emphasis]} aria-disabled={!button.on || undefined} aria-description={button.why ?? undefined}
    data-key={button.key ?? undefined} onClick={() => pressButton(button)}
    // Its plate is a pixel wider than itself, which a tooltip would take for words that are cut.
    data-tip={button.emphasis === 'primary' ? '' : undefined}>
    {button.glyph !== null && <Icon name={button.glyph} />}
    <span dir="auto">{button.label}</span>
  </button>;
}
