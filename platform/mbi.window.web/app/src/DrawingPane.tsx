import { useLayoutEffect, useRef, useState } from 'react';
import type { ToPage } from './host';
import { DrawingView } from './drawing/drawing-view';
import './drawing/drawing.css';

interface Group {
  several: boolean;
  views: Set<DrawingView>;
  pick: (entity: string) => void;
  fit: (view: DrawingView, fitted: boolean) => void;
}

export function DrawingPane({ caption, svg, hidden, height, group, visible, ratio, main, groupId }: ToPage['drawing']['parts'][number] & { group: Group; visible: boolean }) {
  const status = useRef<HTMLDivElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const view = useRef<DrawingView | null>(null);
  const [failed, setFailed] = useState(false);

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
      // Screen anchors keep their device size. On printed paper every label scales with the ink.
      view.current!.show(caption, ratio ? svg.replaceAll('<g data-anchor=', '<g data-paper-anchor=') : svg, hidden);
      setFailed(false);
    } catch (error) {
      setFailed(true);
      reportError(error);
    }
  }, [group, caption, svg, hidden, ratio]); // Another group is another view, which has no drawing yet.

  return <div className={main ? 'drawing-part drawing-first' : 'drawing-part'} data-group={groupId} data-print={ratio && true}
    style={ratio ? { aspectRatio: ratio } : height ? { height } : { flex: 1 }}>
    <div ref={box} className="drawing" hidden={!visible} />
    <div ref={status} className="drawing-count" role="status" />
    <div className="drawing-failed" role="status">{failed && "Couldn't show this drawing. The log has the cause."}</div>
    {group.several && <div className="drawing-name" aria-hidden="true">{caption}</div>}
  </div>;
}
