import { Icon } from '../Icon';
import type { FrameButton } from './messages';
import { pressButton } from './press';

export const kindOf = { primary: 'main', destructive: 'danger', secondary: undefined };

// One button of the frame with its icon and its words, as a banner and a start page have it. Its key there is its number: a press
// that began on one number never ends on another. sameButton finds it again for the focus.
export function PressButton({ button }: { button: FrameButton }) {
  return <button className="button" data-kind={kindOf[button.emphasis]} aria-disabled={!button.on || undefined} aria-description={button.why ?? undefined}
    data-id={button.id} data-key={button.key ?? undefined} onClick={() => pressButton(button)}
    // Its plate is a pixel wider than itself, which a tooltip would take for words that are cut.
    data-tip={button.emphasis === 'primary' ? '' : undefined}>
    {button.glyph !== null && <Icon name={button.glyph} />}
    <span dir="auto">{button.label}</span>
  </button>;
}

// The button that stands now for one that was drawn anew.
export function sameButton(old: Element, inside: Element | null) {
  const id = old.getAttribute('data-id');
  return id === null ? undefined : [...inside?.querySelectorAll<HTMLElement>('[data-id]') ?? []].find((each) => each.dataset.id === id);
}
