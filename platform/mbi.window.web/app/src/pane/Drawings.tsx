import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import { putChoiceOn } from '../controls/choice.js';
import '../controls/list.css';
import '../controls/dropdown.css';
import '../looks/list.css';
import { Icon } from '../Icon';
import { DrawingPane } from '../DrawingPane';
import type { DrawingView } from '../drawing/drawing-view';
import { post } from '../host';
import type { ToPage } from '../host';

type Pane = ToPage['pane'];

function Choice({ label, items, chosen, choose }: {
  label: string; items: { text: string; id?: string; error?: string | null }[]; chosen: string; choose: (value: string) => void;
}) {
  const host = useRef<HTMLDivElement>(null), row = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null), list = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    // A press marks its choice at once. The window may keep the one it had, and React sees no change to undo.
    for (const item of row.current!.querySelectorAll('button')) item.ariaChecked = String(item.value === chosen);
    return putChoiceOn(host.current!, row.current!, button.current!, list.current!, choose);
  }, [choose]);
  const current = items.find(item => (item.id ?? item.text) === chosen);
  return <div className="pane-choice" ref={host}>
    <div className="choice" role="radiogroup" aria-label={label} ref={row}>
      {items.map(({ id, text, error }) => <button className="button" role="radio" key={id ?? text} value={id ?? text}
        aria-checked={(id ?? text) === chosen} data-tip={error ?? undefined} aria-description={error ?? undefined}>
        {error && <Icon name="triangle-alert" />}{text}
      </button>)}
    </div>
    <button ref={button} className="button dropdown" aria-label={label} data-tip={current?.error ?? undefined} hidden>
      {current?.error && <Icon name="triangle-alert" />}<span dir="auto">{current?.text}</span><Icon name="chevron-down" />
    </button>
    <div ref={list} className="list" aria-label={label} />
  </div>;
}

export function Drawings({ pane, parts, project, identity, visible }: {
  pane: Pane | null; parts: ToPage['drawing']['parts']; project?: string; identity: string; visible: boolean;
}) {
  // A status or widths refresh must not detach the controls and dismiss an open list.
  const choose = useMemo(() => {
    const send = (what: string) => (value: string) => {
      if (project && pane) post('choose', { project, tab: pane.tab, what, value });
    };
    return { choice: send('choice'), view: send('view'), note: send('note') };
  }, [project, pane]);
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

  const drawings = parts.map((part, i) => <DrawingPane key={i} {...part} group={group} visible={visible} />);
  return <>
    {pane?.choice && <div className="pane-tools">
      <Choice {...pane.choice} choose={choose.choice} />
    </div>}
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
      <div className="drawings" key={identity}>
        {drawings[0]}
        {several && <div className="drawing-column">{drawings.slice(1)}</div>}
      </div>}
  </>;
}
