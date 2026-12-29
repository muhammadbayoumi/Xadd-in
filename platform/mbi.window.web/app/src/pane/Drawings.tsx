import { useLayoutEffect, useMemo, useRef, useState } from 'react';
import { onStayed, tableOf } from '../body/TablesPane';
import { Choice, ChoiceRow } from '../ChoiceRow';
import { DrawingPane } from '../DrawingPane';
import type { DrawingView } from '../drawing/drawing-view';
import { on, post } from '../host';
import type { ToPage } from '../host';

type Pane = ToPage['pane'];
type Position = { id: string; offset: number; order: string[] };
const places = new Map<string, Position>();

// Each column scrolls independently when expanded. Remember the last one the user moved.
function navigation(stack: HTMLDivElement, key: string, initial: string | undefined, mark: (id: string) => void) {
  const parts = [...stack.querySelectorAll<HTMLElement>('[data-group]')];
  const starts = new Map<string, HTMLElement>();
  for (const part of parts) if (!starts.has(part.dataset.group!)) starts.set(part.dataset.group!, part);
  const order = [...starts.keys()];
  const column = (part: HTMLElement) => part.parentElement!.clientWidth ? part.parentElement! : stack;
  const top = (part: HTMLElement, box: HTMLElement) => part.getBoundingClientRect().top - box.getBoundingClientRect().top;
  const remember = (id: string, offset: number) => {
    places.set(key, { id, offset, order });
    mark(id);
  };
  const positions = new Map<HTMLElement, number>();
  function jump(id: string, offset = 0) {
    const part = starts.get(id)!;
    const box = column(part);
    box.scrollTop += top(part, box) + offset;
    positions.set(box, box.scrollTop);
    remember(id, offset);
  }
  function restore() {
    if (!stack.clientWidth || !starts.size) return;
    // Leave just enough room to put even a short final group at the top.
    const ends = new Map<HTMLElement, HTMLElement>();
    for (const part of parts) ends.set(column(part), part);
    for (const [box, end] of ends) {
      const last = starts.get(end.dataset.group!)!;
      const height = end.getBoundingClientRect().bottom - last.getBoundingClientRect().top;
      end.style.marginBottom = Math.max(0, box.clientHeight - height) + 'px';
      positions.set(box, box.scrollTop);
    }
    const saved = places.get(key);
    if (saved && starts.has(saved.id)) jump(saved.id, saved.offset);
    else {
      const previous = saved?.order.slice(0, saved.order.indexOf(saved.id)).reverse().find(id => starts.has(id));
      jump(previous ?? (!saved && initial && starts.has(initial) ? initial : order[0]));
    }
  }
  function scroll(event: Event) {
    const box = event.target as HTMLElement;
    if (!stack.clientWidth || positions.get(box) === box.scrollTop) return;
    const here = [...starts].filter(([, part]) => column(part) === box);
    if (!here.length) return;
    positions.set(box, box.scrollTop);
    const end = box.scrollHeight - box.clientHeight - box.scrollTop < 1;
    const [id, part] = here.reverse().find(([, part]) => end || top(part, box) <= box.clientHeight / 3) ?? here[here.length - 1];
    remember(id, -top(part, box));
  }
  restore();
  const size = () => [stack.clientWidth, stack.clientHeight, stack.firstElementChild?.clientWidth].join();
  let previous = size();
  const resize = new ResizeObserver(() => {
    if (previous === size()) return;
    previous = size();
    restore();
  });
  resize.observe(stack);
  for (const child of stack.children) resize.observe(child);
  stack.addEventListener('scroll', scroll, true);
  return { jump, restore, end() {
    resize.disconnect();
    stack.removeEventListener('scroll', scroll, true);
    for (const part of parts) part.style.marginBottom = '';
  } };
}

const active = new Map<Pane['room'], (message: ToPage['marked']) => void>();
on('marked', message => active.get(message.room ?? 'side')?.(message));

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
  const items = useMemo(() => [...new Map(parts.filter(p => p.groupId).map(p =>
    [p.groupId!, { id: p.groupId!, text: p.groupTitle! }])).values()], [parts]);
  const grouped = !page && items.length > 0;
  const identity = grouped ? place : JSON.stringify([place, pane?.view, pane?.choice?.chosen, pane && parts.map(part => part.caption)]);
  const [fitted, setFitted] = useState(true);
  const stack = useRef<HTMLDivElement>(null);
  const first = useRef<HTMLDivElement>(null);
  const sections = useRef<HTMLDivElement>(null);
  const several = grouped || parts.length > 1;
  const stacked = !page && !grouped && several && visible;
  const [chosen, mark] = useState('');
  const nav = useRef<ReturnType<typeof navigation> | null>(null);
  const jumps = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    if (!grouped || !visible || !stack.current) return;
    nav.current = navigation(stack.current, JSON.stringify([project, open?.page, pane?.tab]), pane?.firstGroup, mark);
    for (const button of jumps.current!.querySelectorAll('button[role=radio]')) {
      button.setAttribute('data-tip', button.textContent ?? '');
    }
    return () => { nav.current?.end(); nav.current = null; };
  }, [grouped, visible, parts, project, open?.page, pane?.tab, pane?.firstGroup, pane?.none, normal]);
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
    if (grouped || !room || !column) return;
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
    active.set(room, ({ entities, band }) => {
      for (const view of group.views) view.marked(entities, band);
      // A range normally brings itself into sight. A grouped pane keeps the reader's place.
      if (band) nav.current?.restore();
    });
    if (!page) onStayed(group.went);
    return () => { active.delete(room); };
  }, [group, room, page]);

  const named = grouped || parts.some(p => p.main);
  const main = Math.max(0, parts.findIndex(p => p.main));
  const split = parts.some(p => p.secondColumn);
  const right = (i: number) => split ? parts[i].secondColumn : i > 0;
  const drawings = parts.map((part, i) => {
    const key = grouped ? JSON.stringify([part.groupId, part.caption]) : i;
    return part.words
      ? <div key={key} className="drawing-part pane-none" data-group={part.groupId} style={{ height: part.height }}>{part.words}</div>
      : <DrawingPane key={key} {...part} main={named && i === main} group={group} visible={visible} />;
  });
  // A page note that explains the empty view is pressed in its middle. Side notes keep their own targets.
  const reason = page && pane?.none != null ? pane.notes.find(note => note.go && note.text === pane.none) : undefined;
  const notes = pane?.notes.filter(note => note !== reason);
  const content = pane?.none != null ? <div className="pane-none">{reason
    ? <button dir="auto" onClick={() => choose.note(reason.text)}>{reason.text}</button>
    : pane.none}</div> :
      <div className="drawings" ref={stack} key={identity} data-several={several || undefined} onDoubleClick={group.enter}
        data-grouped={grouped || undefined} onScrollCapture={grouped ? undefined : readScroll}
        onKeyDown={event => { if (event.key === 'Enter') group.enter(); }}>
        {several ? <>
          <div className={named ? 'drawing-left' : 'drawing-first'} ref={first}>{drawings.filter((_, i) => !right(i))}</div>
          <div className="drawing-column" ref={sections}>{drawings.filter((_, i) => right(i))}</div>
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
    {grouped && !pane?.none && <div className="drawing-jumps" ref={jumps}
      onClickCapture={event => {
        const button = (event.target as Element).closest<HTMLButtonElement>('button[role=radio]');
        if (button?.value === chosen) nav.current?.jump(chosen);
      }}>
      <Choice label="Go to" items={items} chosen={chosen || items[0].id} choose={id => nav.current?.jump(id)} />
    </div>}
    {!page && content}
  </>;
}
