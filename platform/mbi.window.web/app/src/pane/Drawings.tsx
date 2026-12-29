import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import { onStayed, tableOf } from '../body/TablesPane';
import { Choice, ChoiceRow } from '../ChoiceRow';
import { DrawingPane } from '../DrawingPane';
import type { DrawingView } from '../drawing/drawing-view';
import { on, post } from '../host';
import type { ToPage } from '../host';

type Pane = ToPage['pane'];

const active = new Map<Pane['room'], Set<DrawingView>>();
on('marked', ({ room, entities }) => {
  for (const view of active.get(room ?? 'side') ?? []) view.marked(entities);
});

export function Drawings({ pane, parts, open, visible, normal }: {
  normal?: boolean;
  pane: Pane | null; parts: ToPage['drawing']['parts']; open?: ToPage['frame']['open']; visible: boolean;
}) {
  const room = pane?.room ?? 'side', page = room === 'page';
  const project = open?.project, id = page ? open?.page : undefined;
  // A status or widths refresh must not detach the controls and dismiss an open list.
  const choose = useMemo(() => {
    const send = (what: string) => (value: string) => {
      if (project && pane) post('choose', { project, ...(id && { page: id }), tab: pane.tab, what, value });
    };
    return { choice: send('choice'), view: send('view'), note: send('note') };
  }, [project, pane, id]);
  // Where the drawing came for, and not what is open now: the next frame comes before its drawing does.
  const from = useMemo(() => ({ project: project ?? '', page: id ?? '', tab: pane?.tab ?? '' }), [parts]);
  // Another place's drawing gets views of its own. A press that began on this one, or a pick in it, is never taken for the next one's.
  const place = JSON.stringify(from);
  const identity = JSON.stringify([place, pane?.view, pane?.choice?.chosen, pane && parts.map(part => part.caption)]);
  const [fitted, setFitted] = useState(true);
  const stack = useRef<HTMLDivElement>(null);
  const first = useRef<HTMLDivElement>(null);
  const sections = useRef<HTMLDivElement>(null);
  const several = parts.length > 1;
  const stacked = !page && several && visible;
  const [scrolled, setScrolled] = useState(false);
  function readScroll() {
    setScrolled(!!(stack.current?.scrollTop || first.current?.scrollTop || sections.current?.scrollTop));
  }
  useLayoutEffect(() => {
    // Other drawings start at the top. The same ones keep their place while another tab or a closed pane hides them.
    readScroll();
  }, [stacked, normal, identity]);
  useLayoutEffect(() => {
    // Beside the first drawing the sections scroll by themselves, and under it the whole stack does. The section being read stays
    // when a new width makes one of the other. It is noted at each scroll, as the browser drops the place with the box.
    const room = stack.current, column = sections.current;
    if (!room || !column) return;
    const above = () => first.current!.firstElementChild!.getBoundingClientRect().height;
    const turned = () => room.clientWidth > 0 && wide !== column.clientWidth > 0; // A hidden pane is neither.
    let wide = false, at = 0, into = -1; // How far down the stack, and down its sections. Less than none is the first drawing.
    const note = ({ target }: Event) => {
      // The browser moves the stack to its top for the columns, and can say so before the new size.
      if (target !== (wide ? column : room) || turned()) return;
      at = room.scrollTop;
      into = wide ? column.scrollTop || -1 : at - above();
    };
    const sizes = new ResizeObserver(() => {
      if (!turned()) return;
      wide = !wide;
      if (wide) column.scrollTop = into;
      else room.scrollTop = into < 0 ? at : into + above();
    });
    sizes.observe(room);
    room.addEventListener('scroll', note, true);
    return () => {
      sizes.disconnect();
      room.removeEventListener('scroll', note, true);
    };
  }, [several, identity, pane?.none]);
  const group = useMemo(() => {
    const views = new Set<DrawingView>(), moved = new Set<DrawingView>();
    let target = '', waiting = false;
    return {
      several, views,
      went(table: string) {
        target = table;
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
        post('picked', { room, ...from, entity });
      },
      fit(view: DrawingView, atFit: boolean) {
        if (atFit) moved.delete(view);
        else moved.add(view);
        setFitted(!moved.size);
      },
    };
  }, [several, room, place]);

  useLayoutEffect(() => {
    active.set(room, group.views);
    if (!page) onStayed(group.went);
    return () => { active.delete(room); };
  }, [group, room, page]);

  const drawings = parts.map((part, i) => <DrawingPane key={i} {...part} group={group} visible={visible} />);
  // A page note that explains the empty view is the view's link. Side notes keep their own targets.
  const reason = page && pane?.none != null ? pane.notes.find(note => note.go && note.text === pane.none) : undefined;
  const notes = pane?.notes.filter(note => note !== reason);
  const content = pane?.none != null ? <div className="pane-none">{reason
    ? <a href="#" dir="auto" onClick={event => { event.preventDefault(); choose.note(reason.text); }}
        onKeyDown={event => {
          if (event.key === ' ') {
            event.preventDefault();
            if (!event.repeat) event.currentTarget.click();
          }
        }}>{reason.text}</a>
    : pane.none}</div> :
      <div className="drawings" ref={stack} key={identity} data-several={several || undefined} onDoubleClick={group.enter}
        onScrollCapture={readScroll}
        onKeyDown={event => { if (event.key === 'Enter') group.enter(); }}>
        {several ? <>
          <div className="drawing-first" ref={first}>{drawings[0]}</div>
          <div className="drawing-column" ref={sections}>{drawings.slice(1)}</div>
        </> : drawings[0]}
      </div>;
  return <>
    {page && content}
    {pane?.choice && <ChoiceRow choice={pane.choice} choose={choose.choice} wait={page} />}
    {pane && <div className="pane-tools">
      {pane.views.length > 1 && <Choice label="View" chosen={pane.view}
        items={pane.views.map(({ id, title }) => ({ id, text: title }))} choose={choose.view} />}
      <button className="button" data-kind="plain" aria-disabled={(fitted && !(stacked && scrolled)) || undefined}
        onClick={() => {
          group.views.forEach(view => view.reset());
          if (stacked) {
            for (const ref of [stack, first, sections]) if (ref.current) ref.current.scrollTop = 0;
            setScrolled(false);
          }
        }}>Fit</button>
    </div>}
    {notes && notes.length > 0 && <div className="pane-notes" tabIndex={0}>
      {notes.map(({ text, go }, i) => go
        ? <button key={i} dir="auto" onClick={() => choose.note(text)}>{text}</button>
        : <div key={i} dir="auto">{text}</div>)}
    </div>}
    {!page && content}
  </>;
}
