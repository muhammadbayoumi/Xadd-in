import { useMemo, useState } from 'react';
import { DrawingPane } from '../DrawingPane';
import type { DrawingView } from '../drawing/drawing-view';
import { post } from '../host';
import type { ToPage } from '../host';

type Pane = ToPage['pane'];

export function Drawings({ pane, parts }: { pane: Pane | null; parts: ToPage['drawing']['parts'] }) {
  const [fitted, setFitted] = useState(true);
  const several = parts.length > 1;
  const group = useMemo(() => {
    const views = new Set<DrawingView>(), moved = new Set<DrawingView>();
    return {
      several, views,
      pick(entity: string) {
        for (const view of views) view.highlight(entity);
        post('picked', { entity });
      },
      fit(view: DrawingView, atFit: boolean) {
        if (atFit) moved.delete(view);
        else moved.add(view);
        setFitted(!moved.size);
      },
    };
  }, [several]);

  const drawings = parts.map((part, i) => <DrawingPane key={i} {...part} group={group} />);
  return <>
    {pane && <div className="pane-tools">
      <button className="button" data-kind="plain" aria-disabled={fitted || undefined}
        onClick={() => group.views.forEach(view => view.reset())}>Fit</button>
    </div>}
    {pane && pane.notes.length > 0 && <div className="pane-notes">
      {pane.notes.map(({ text }, i) => <div key={i} className="fade" dir="auto">{text}</div>)}
    </div>}
    {pane?.none != null ? <div className="pane-none">{pane.none}</div> :
      <div className="drawings">
        {drawings[0]}
        {several && <div className="drawing-column">{drawings.slice(1)}</div>}
      </div>}
  </>;
}
