import { useLayoutEffect, useRef } from 'react';
import type { ToPage } from './host';
import { DrawingView } from './drawing/drawing-view';
import './drawing/drawing.css';

interface Group {
  several: boolean;
  views: Set<DrawingView>;
  pick: (entity: string) => void;
  fit: (view: DrawingView, fitted: boolean) => void;
}

export function DrawingPane({ caption, svg, hidden, height, group, visible }: ToPage['drawing']['parts'][number] & { group: Group; visible: boolean }) {
  const status = useRef<HTMLDivElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const view = useRef<DrawingView | null>(null);

  useLayoutEffect(() => {
    const current = new DrawingView(box.current!, status.current!, group.pick, fitted => group.fit(current, fitted), group.several);
    view.current = current;
    group.views.add(current);
    return () => {
      current.end();
      group.views.delete(current);
      group.fit(current, true);
    };
  }, [group]);

  useLayoutEffect(() => {
    try {
      view.current!.show(caption, svg, hidden);
    } catch (error) {
      reportError(error);
    }
  }, [group, caption, svg, hidden]); // Another group is another view, which has no drawing yet.

  return <div className="drawing-part" style={height ? { height } : { flex: 1 }}>
    <div ref={box} className="drawing" hidden={!visible} />
    <div ref={status} className="drawing-count" role="status" />
    {group.several && <div className="drawing-name" aria-hidden="true">{caption}</div>}
  </div>;
}
