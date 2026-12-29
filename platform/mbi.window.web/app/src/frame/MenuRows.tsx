import { useId, useLayoutEffect, useRef } from 'react';
import type { ReactNode } from 'react';
import { putMenuOn } from '../controls/menu.js';
import type { Placing } from '../controls/place.js';
import { Icon } from '../Icon';
import type { FrameButton, FrameGroup } from './messages';
import { pressButton } from './press';

// The rows of any menu of the frame, from its groups of buttons, with a divider between two groups. controls/menu.js opens the
// menu, moves in it and closes it before a row is pressed. All stand in one list: a row in a list of its group's would be made
// anew, and lose the focus, when the group's first row goes. A key is written for the eye and said to a screen reader.
export function MenuRows({ groups }: { groups: FrameGroup[] }) {
  return groups.filter(({ buttons }) => buttons.length > 0).flatMap(({ buttons }, at) => [
    at > 0 && <hr key={`over ${at}`} />,
    ...buttons.map((button) => <button key={button.press} role="menuitem" tabIndex={-1} aria-disabled={!button.on || undefined}
      aria-description={button.why ?? undefined} aria-keyshortcuts={button.key?.replace('Ctrl+', 'Control+')}
      data-kind={button.emphasis === 'destructive' ? 'danger' : undefined} onClick={() => pressButton(button)}>
      {button.glyph !== null && <Icon name={button.glyph} />}
      <span>{button.label}</span>
      {button.key !== null && <kbd aria-hidden="true">{button.key}</kbd>}
    </button>),
  ]);
}

// A button with a menu of its own. The menu is always in the page, closed, as controls/menu.js wants it. off: a button that is off,
// and with it the menu, for the reason it has.
export function WithMenu({ name, groups, words, placing, className, kind, label, tip, off, children }: { name: string; groups: FrameGroup[]; words?: ReactNode;
  placing: (button: HTMLElement) => Placing; className: string; kind?: string; label?: string; tip?: string; off?: FrameButton; children: ReactNode }) {
  const button = useRef<HTMLButtonElement>(null), menu = useRef<HTMLDivElement>(null), who = useId();
  // Once: what the menu holds can change while it is open.
  useLayoutEffect(() => putMenuOn(button.current!, menu.current!, placing(button.current!)), []);
  return <>
    <button ref={button} className={className} data-kind={kind} aria-label={label} data-tip={tip} aria-disabled={off && true} aria-description={off?.why ?? undefined}>{children}</button>
    <div ref={menu} className="menu" role="menu" aria-label={name} aria-describedby={words === undefined ? undefined : who}>
      {words !== undefined && <div className="menu-words" id={who} dir="auto">{words}</div>}
      <MenuRows groups={groups} />
    </div>
  </>;
}
