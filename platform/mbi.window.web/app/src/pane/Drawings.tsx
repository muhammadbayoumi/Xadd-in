import { useLayoutEffect, useMemo, useState } from 'react';
import { tableOf } from '../body/TablesPane';
import { Choice } from '../ChoiceRow';
import { DrawingPane } from '../DrawingPane';
import type { DrawingView } from '../drawing/drawing-view';
import { on, post } from '../host';
import type { ToPage } from '../host';

type Pane = ToPage['pane'];

export function Drawings({ pane, parts, project, identity, visible }: {
  pane: Pane | null; parts: ToPage['drawing']['parts']; project?: string; identity: string; visible: boolean;
}) {
  // A status or widths refresh must not detach the controls and dismiss an open list.
  const choose = useMemo(() => {
    const send = (what: string) => (value: string) => {
      if (project && pane) post('choose', { project, tab: pane.tab, what, value });
    };
    return { view: send('view'), note: send('note') };
  }, [project, pane]);
  const [fitted, setFitted] = useState(true);
  const several = parts.length > 1;
  const group = useMemo(() => {
    const views = new Set<DrawingView>(), moved = new Set<DrawingView>();
    let target = '', waiting = false;
    return {
      several, views,
      go(table: string, row: number, column: string) {
        target = table;
        tableOf(table)?.go(row, column);
        if (waiting) tableOf(table)?.focusCell();
        waiting = false;
      },
      enter() {
        if (target) tableOf(target)?.focusCell();
        else waiting = true;
      },
      pick(entity: string) {
        target = '';
        waiting = false;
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

  useLayoutEffect(() => {
    on('marked', ({ entities }) => {
      for (const view of group.views) view.marked(entities);
    });
    on('go', ({ table, row, column }) => group.go(table, row, column));
  }, [group]);

  const drawings = parts.map((part, i) => <DrawingPane key={i} {...part} group={group} visible={visible} />);
  return <>
    {pane && <div className="pane-tools">
      {pane.views.length > 1 && <Choice label="View" chosen={pane.view}
        items={pane.views.map(({ id, title }) => ({ id, text: title }))} choose={choose.view} />}
      <button className="button" data-kind="plain" aria-disabled={fitted || undefined}
        onClick={() => group.views.forEach(view => view.reset())}>Fit</button>
    </div>}
    {pane && pane.notes.length > 0 && <div className="pane-notes">
      {pane.notes.map(({ text, go }, i) => go
        ? <button className="fade" key={i} dir="auto" onClick={() => choose.note(text)}>{text}</button>
        : <div key={i} className="fade" dir="auto">{text}</div>)}
    </div>}
    {pane?.none != null ? <div className="pane-none">{pane.none}</div> :
      <div className="drawings" key={identity} onDoubleClick={group.enter}
        onKeyDown={event => { if (event.key === 'Enter') group.enter(); }}>
        {drawings[0]}
        {several && <div className="drawing-column">{drawings.slice(1)}</div>}
      </div>}
  </>;
}
