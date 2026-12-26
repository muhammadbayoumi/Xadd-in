import { useLayoutEffect, useRef } from 'react';
import { post } from './host';
import type { ToPage } from './host';
import { DrawingView } from './drawing/drawing-view';
import './drawing/drawing.css';

export function DrawingPane({ caption, svg, hidden }: ToPage['drawing'] & { hidden: boolean }) {
  const box = useRef<HTMLDivElement>(null);
  const view = useRef<DrawingView | null>(null);

  useLayoutEffect(() => {
    view.current = new DrawingView(box.current!, entity => post('picked', { entity }));
  }, []);

  useLayoutEffect(() => {
    try {
      view.current!.show(caption, svg);
    } catch (error) {
      reportError(error);
    }
  }, [caption, svg]);

  return <div ref={box} className="drawing" hidden={hidden} />;
}
