import type { CSSProperties, ReactNode } from 'react';
import { on } from '../host';
import { place } from '../place';
import { Edge } from './Edge';
import type { Widths } from './messages';
import './frame.css';

interface Shown {
  widths: Widths | null;
}

// The regions of the window, in this order in the document wherever they stand. None is taken out or moved, so what is inside
// keeps its focus, its scrolling and its zoom. A change of the widths changes the grid's own attributes and nothing in them.
function Regions({ widths, body, pane }: Shown & { body: ReactNode; pane: ReactNode }) {
  const side = widths?.sidebar, right = widths?.pane;
  const style = { '--side-width': `${side?.width ?? 0}px`, '--pane-width': `${right?.width ?? 0}px` } as CSSProperties;
  return <div className="frame" style={style} data-over={side?.over || undefined} data-left={right?.left || undefined}
    data-expanded={right?.expanded || undefined}>
    <aside className="side" aria-label="Navigation" hidden={!side?.width}>
      <Edge edge="sidebar" name="Navigation width" width={side?.width ?? 0} limits={side?.edge ?? null} grows={1} />
    </aside>
    <main className="page">{body}</main>
    <aside className="pane" aria-label="Side pane" hidden={!right?.width}>
      {pane}
      <Edge edge="pane" name="Side pane width" width={right?.width ?? 0} limits={right?.edge ?? null} grows={right?.left ? 1 : -1} />
    </aside>
  </div>;
}

// Before the first widths the page has the window alone.
export const [Frame, show] = place<Shown, { body: ReactNode; pane: ReactNode }>({ widths: null }, Regions);

on('widths', ({ sidebar, pane }) => show({ widths: { sidebar, pane } }));
