import { useLayoutEffect, useRef } from 'react';
import { openMenu } from '../controls/menu.js';
import { post } from '../host';
import { Icon } from '../Icon';
import { MenuRows } from './MenuRows';
import type { FrameButton, FrameToPage } from './messages';

type Row = 'first' | 'last' | undefined;

// Only one Open button stands at a time. Its pending press goes away with it, even when the next button has the same number.
export function OpenMenu({ button, lines, kind }: { button: FrameButton; lines: FrameToPage['frame']['openLines']; kind?: string }) {
  const anchor = useRef<HTMLButtonElement>(null), menu = useRef<HTMLDivElement>(null);
  const pending = useRef<{ row: Row } | null>(null), close = useRef<(() => void) | null>(null);

  function ask(row: Row) {
    if (!button.on) return;
    // The window can drop a press. Ask again even when the last one has no answer yet.
    pending.current = { row };
    // A screen reader presses without giving the focus.
    anchor.current!.focus();
    post('press', { button: button.menu!, confirmed: false });
  }

  useLayoutEffect(() => () => close.current?.(), []);
  useLayoutEffect(() => {
    if (!lines || !pending.current) return;
    const at = anchor.current!, { row } = pending.current;
    pending.current = null;
    // The user has gone on meanwhile, or a card asks.
    if (document.activeElement !== at) return;
    close.current = openMenu(menu.current!, at, { button: at, row, closed: () => {
      close.current = null;
      at.ariaExpanded = 'false';
    } });
    at.ariaExpanded = 'true';
  }, [lines?.number]);

  return <>
    <button ref={anchor} className="button" data-kind={kind} data-id={button.id} data-key={button.key ?? undefined}
      aria-haspopup="menu" aria-expanded="false" aria-disabled={!button.on || undefined} aria-description={button.why ?? undefined}
      onClick={event => close.current ? close.current() : ask(event.detail === 0 ? 'first' : undefined)}
      onKeyDown={event => {
        if (event.key === 'Escape') pending.current = null;
        if (!['Enter', ' ', 'ArrowDown', 'ArrowUp'].includes(event.key)) return;
        event.preventDefault();
        // The focus stays here until the answer comes, so a held key is heard here too.
        if (!event.repeat) ask(event.key === 'ArrowUp' ? 'last' : 'first');
      }}><span dir="auto">{button.label}</span><Icon name="chevron-down" /></button>
    <div ref={menu} className="menu" role="menu" aria-label={button.label}>
      <MenuRows groups={lines ? [lines] : []} />
    </div>
  </>;
}
