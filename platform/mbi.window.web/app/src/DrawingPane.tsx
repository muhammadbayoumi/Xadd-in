import './drawing/drawing.css';
import { useLayoutEffect, useRef } from 'react';
import { DrawingView } from './drawing/drawing-view';
import { post, type ToPage } from './host';

/** Places a drawing: the view does the rest. While it is hidden the drawing keeps its place and its pick. */
export function DrawingPane({ caption, svg, hidden }: ToPage['drawing'] & { hidden: boolean }) {
  const box = useRef<HTMLDivElement>(null);
  const view = useRef<DrawingView>(null);

  useLayoutEffect(() => { view.current = new DrawingView(box.current!, entity => post('picked', { entity })); }, []);

  // A drawing that is refused must not take the page down with it: the window is told, and the box stays empty.
  useLayoutEffect(() => {
    try { view.current!.show(caption, svg); }
    catch (e) { reportError(e); }
  }, [caption, svg]);

  return <div className="drawing" ref={box} hidden={hidden} />;
}
