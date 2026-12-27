import { useLayoutEffect, useRef } from 'react';
import { post } from './host';
import type { ToPage } from './host';
import { DrawingView } from './drawing/drawing-view';
import './drawing/drawing.css';

export function DrawingPane({ caption, svg, hidden, drawn }: ToPage['drawing']['parts'][number] & { drawn: boolean }) {
  const status = useRef<HTMLDivElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const view = useRef<DrawingView | null>(null);

  useLayoutEffect(() => {
    view.current = new DrawingView(box.current!, status.current!, entity => post('picked', { entity }));
  }, []);

  useLayoutEffect(() => {
    try {
      view.current!.show(caption, svg, hidden);
    } catch (error) {
      reportError(error);
    }
  }, [caption, svg, hidden]);

  return <>
    <div ref={box} className="drawing" hidden={!drawn} />
    <div ref={status} className="drawing-count" role="status" hidden={!drawn} />
  </>;
}
