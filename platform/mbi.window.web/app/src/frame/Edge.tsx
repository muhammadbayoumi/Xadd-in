import { useLayoutEffect, useRef } from 'react';
import type { KeyboardEvent, PointerEvent } from 'react';
import { post } from '../host';
import type { Limits } from './messages';

// How far one press of an arrow key moves the edge: the drawn frame, 2026-12-26.
const STEP = 16;

interface Props {
  edge: 'sidebar' | 'pane' | 'pane-height';
  name: string;
  size: number;
  limits: Limits;
  // 1 where the region grows as its edge goes right or down, -1 for left or up.
  grows: 1 | -1;
}

// The handle on the edge of a region. It only asks: the window answers with the widths, so the edge never passes a limit and
// comes back. It stays in the document while it is hidden, or a drag that is under way would never hear its end.
export function Edge({ edge, name, size, limits, grows }: Props) {
  const horizontal = edge === 'pane-height';
  const help = `Drag or use ${horizontal ? '↑ ↓' : '← →'} to resize. Double-click to reset.`;
  const position = (event: PointerEvent) => horizontal ? event.clientY : event.clientX;
  const held = useRef<{ pointer: number; start: number; size: number; asked: number | null } | null>(null);
  const keyed = useRef<{ key: string; asked: number } | null>(null);
  const ask = (state: 'moving' | 'done', to: number) =>
    post('drag', horizontal ? { edge, state, height: to } : { edge, state, width: to });

  function press(event: PointerEvent<HTMLDivElement>) {
    // One pointer drags at a time: a mouse pressed while a pen holds the edge takes nothing over.
    if (event.button !== 0 || held.current !== null) return;
    event.currentTarget.setPointerCapture(event.pointerId);
    held.current = { pointer: event.pointerId, start: position(event), size, asked: null };
  }

  function move(event: PointerEvent) {
    const from = held.current;
    if (from?.pointer !== event.pointerId) return;
    const to = Math.round(from.size + (position(event) - from.start) * grows);
    if (to === (from.asked ?? from.size)) return;
    from.asked = to;
    ask('moving', to);
  }

  // The one end of a drag: a release, a pen that was taken away, or a handle that was hidden meanwhile.
  function release(event: PointerEvent) {
    if (held.current?.pointer !== event.pointerId) return;
    const { asked } = held.current;
    held.current = null;
    if (asked !== null) ask('done', asked);
  }

  function key(event: KeyboardEvent) {
    const way = event.key === (horizontal ? 'ArrowDown' : 'ArrowRight') ? 1 :
      event.key === (horizontal ? 'ArrowUp' : 'ArrowLeft') ? -1 : 0;
    if (way === 0 || event.ctrlKey || event.altKey || event.shiftKey || event.metaKey) return;
    event.preventDefault();
    const asked = size + STEP * way * grows;
    keyed.current = { key: event.key, asked };
    ask('moving', asked);
  }

  // Once for a key that was held, so that the window writes its file once. Another key's release is not the arrow's.
  function letGo(key?: string) {
    const last = keyed.current;
    if (last === null || (key !== undefined && key !== last.key)) return;
    keyed.current = null;
    ask('done', last.asked);
  }

  // The browser tells a focused handle nothing when it is hidden, and the key's release goes to nobody.
  const still = limits === null;
  useLayoutEffect(() => { if (still) letGo(); }, [still]);

  // A release after a move to a different edge must not change the new split.
  useLayoutEffect(() => { held.current = null; keyed.current = null; }, [edge, grows]);

  return <div className="edge" hidden={still} role="separator" tabIndex={0}
    aria-orientation={horizontal ? 'horizontal' : 'vertical'} aria-label={name}
    aria-valuemin={limits?.least} aria-valuemax={limits?.most} aria-valuenow={size} data-tip={help} aria-description={help}
    // The focus stays in the cell where the user was, and no text is selected. Not at the pointer's own event: no mousedown would
    // come after it, and an open menu closes by that.
    onMouseDown={(event) => { if (event.button === 0) event.preventDefault(); }}
    onPointerDown={press} onPointerMove={move} onLostPointerCapture={release} onDoubleClick={() => post('drag', { edge, state: 'restored' })}
    onKeyDown={key} onKeyUp={(event) => letGo(event.key)} onBlur={() => letGo()} />;
}
