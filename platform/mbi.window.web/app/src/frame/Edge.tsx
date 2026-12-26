import { useRef } from 'react';
import type { KeyboardEvent, PointerEvent } from 'react';
import { post } from '../host';
import type { Limits } from './messages';

// How far one press of an arrow key moves the edge: the drawn frame, 2026-12-26.
const STEP = 16;

interface Props {
  edge: 'sidebar' | 'pane';
  name: string;
  width: number;
  limits: Limits;
  // 1 where the region grows as its edge goes right, and -1 where it grows as the edge goes left.
  grows: 1 | -1;
}

// The handle on the edge of a region. It only asks: the window answers with the widths, so the edge never passes a limit and
// comes back. It stays in the document while it is hidden, or a drag that is under way would never hear its end.
export function Edge({ edge, name, width, limits, grows }: Props) {
  const held = useRef<{ x: number; width: number; asked: number | null } | null>(null);
  const keyed = useRef<number | null>(null);
  const ask = (state: 'moving' | 'done', to: number) => post('drag', { edge, state, width: to });

  function press(event: PointerEvent<HTMLDivElement>) {
    if (event.button !== 0) return;
    // The focus stays in the cell where the user was, and no text is selected.
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    held.current = { x: event.clientX, width, asked: null };
  }

  function move(event: PointerEvent) {
    const from = held.current;
    if (from === null) return;
    const to = Math.round(from.width + (event.clientX - from.x) * grows);
    if (to === (from.asked ?? from.width)) return;
    from.asked = to;
    ask('moving', to);
  }

  // The one end of a drag: a release, a pen that was taken away, or a handle that was hidden meanwhile.
  function release() {
    const asked = held.current?.asked ?? null;
    held.current = null;
    if (asked !== null) ask('done', asked);
  }

  function key(event: KeyboardEvent) {
    const way = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (way === 0 || event.ctrlKey || event.altKey || event.shiftKey || event.metaKey) return;
    event.preventDefault();
    keyed.current = width + STEP * way * grows;
    ask('moving', keyed.current);
  }

  // Once for a key that was held, so that the window writes its file once.
  function letGo() {
    const asked = keyed.current;
    keyed.current = null;
    if (asked !== null) ask('done', asked);
  }

  return <div className="edge" hidden={limits === null} role="separator" tabIndex={0} aria-orientation="vertical" aria-label={name}
    aria-valuemin={limits?.least} aria-valuemax={limits?.most} aria-valuenow={width}
    onPointerDown={press} onPointerMove={move} onLostPointerCapture={release} onDoubleClick={() => post('drag', { edge, state: 'restored' })}
    onKeyDown={key} onKeyUp={letGo} onBlur={letGo} />;
}
