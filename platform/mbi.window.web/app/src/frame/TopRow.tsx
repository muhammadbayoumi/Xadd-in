import { useLayoutEffect, useRef, useState } from 'react';
import type { FocusEvent } from 'react';
import { flushSync } from 'react-dom';
import { Icon } from '../Icon';
import { shapes } from '../lucide';
import { place } from '../place';
import { WithMenu } from './MenuRows';
import { OpenMenu } from './OpenMenu';
import { alignTitleTabs, TitleTabs } from './TitleTabs';
import { post } from '../host';
import type { FrameButton, FrameToPage, Widths } from './messages';
import { pressButton } from './press';
import './title-tabs.css';

interface Shown {
  frame: FrameToPage['frame'] | null;
  widths: Widths | null;
  // The window is dragged by the row, from the first caption on.
  drags: boolean;
}

// A button of the row. With an icon alone its words are its name.
function RowButton({ button, kind, pressed, hidden }: { button: FrameButton; kind?: string; pressed?: boolean; hidden?: boolean }) {
  return <button className="button" data-kind={kind} aria-label={kind === 'icon' ? button.label : undefined} aria-pressed={pressed} hidden={hidden}
    aria-keyshortcuts={button.key?.replace('Ctrl+', 'Control+')}
    aria-disabled={!button.on || undefined} aria-description={button.why ?? undefined} data-key={button.key?.replace('ArrowLeft', '←').replace('ArrowRight', '→')} onClick={() => pressButton(button)}
    // Its plate is a pixel wider than itself, which a tooltip would take for words that are cut.
    data-tip={kind === 'main' ? '' : undefined}>
    {kind === 'icon' ? <Icon name={button.glyph ?? ''} /> : button.label}
  </button>;
}

// The window handles presses and exposes the real buttons to screen readers. Pointer changes only redraw these signs.
function Signs({ caption }: { caption: FrameToPage['caption'] | null }) {
  if (!caption) return null;
  const { active, over, maximized } = caption;
  const sign = (name: string, path: string) => <span data-over={over === name || undefined}>
    <svg width="10" height="10" fill="none" stroke="currentColor"><path d={path} /></svg>
  </span>;
  return <span className="caps" aria-hidden="true" data-inactive={!active || undefined}>
    {sign('minimize', 'M0 5.5h10')}
    {sign('maximize', maximized ? 'M.5 2.5h7v7h-7zM2.5 2.5v-2h7v7h-2' : 'M.5.5h9v9h-9z')}
    {sign('close', 'M0 0l10 10M10 0L0 10')}
  </span>;
}

export const [Caption, showCaption] = place<{ caption: FrameToPage['caption'] | null }>({ caption: null }, Signs);

function Row({ frame, widths, drags }: Shown) {
  const top = useRef<HTMLElement>(null), row = useRef<HTMLDivElement>(null);
  // What gives way when the row has no room, in this order: the project's buttons from the first, the export, the main action.
  // Which of them stand in the page's menu now, by the number of each.
  const [folded, setFolded] = useState<number[]>([]);
  const [cut, setCut] = useState(false);
  // What has the focus in the row. The browser tells nobody when an element with the focus is hidden or taken away.
  const held = useRef<{ element: Element; menu: Element | null } | null>(null);

  const open = frame?.open ?? null, page = frame?.page ?? null;
  const project = frame?.projects.find(({ id }) => id === open?.project);
  const title = project?.elements.flatMap(({ pages }) => pages).find(({ id }) => id === open?.page)?.title;
  const heading = page?.title ?? (project && title !== undefined ? `${project.title} / ${title}` : undefined);
  const own = (project?.menu ?? []).flatMap(({ buttons }) => buttons).filter(({ from }) => from > 0);
  const giving: (FrameButton & { from?: number })[] = [...own, ...(page?.export ? [page.export] : []), ...(page?.main ? [page.main] : [])];
  const away = (button: FrameButton) => folded.includes(button.press);
  const inRow = (button: FrameButton) => own.some(({ press }) => press === button.press) && !away(button);

  // Measured on the elements themselves, from nothing folded, so only the last answer is drawn: what is hidden at the end is what
  // React then hides.
  const fit = useRef(() => {});
  fit.current = () => {
    const box = row.current;
    if (box === null) return;
    const parts = giving.map(({ press }) => box.querySelector<HTMLElement>(`[data-gives="${press}"]`)!), more = box.querySelector<HTMLElement>('.top-more')!;
    const others = groupsOf([]).length > 0;
    const out = giving.map(({ from }) => from !== undefined && window.innerWidth < from);
    const draw = () => {
      parts.forEach((part, at) => { part.hidden = out[at]; });
      more.hidden = !others && !out.includes(true);
    };
    for (draw(); box.scrollWidth > box.clientWidth && out.includes(false); draw()) out[out.indexOf(false)] = true;
    if (frame?.pinned?.length) alignTitleTabs(box.querySelector('.title-strip'));
    const now = giving.filter((_, at) => out[at]).map(({ press }) => press);
    if (now.join() !== folded.join()) setFolded(now);
    const clipped = Array.from(box.querySelectorAll('.top-title .cut')).some((part) => part.scrollWidth > part.clientWidth);
    if (clipped !== cut) setCut(clipped);
  };

  // The page's menu: what the row has no room for, the rest of the project's first group, the page's own, then the project's others.
  function groupsOf(out: number[]) {
    const gone = ({ press }: FrameButton) => out.includes(press);
    const split = page?.export;
    // A split can repeat its main command first, with the full words when the button is short.
    const caption = split?.label, firstOption = split?.others[0]?.label;
    const repeated = firstOption === caption || (caption?.endsWith('…') && firstOption?.startsWith(caption.slice(0, -1)));
    const [first, ...rest] = (project?.menu ?? []).map(({ buttons }) => ({ buttons: buttons.filter((button) => button.from === 0 || gone(button)) }));
    return [{ buttons: [
      ...(page?.main && gone(page.main) ? [page.main] : []),
      ...(split && gone(split) ? (repeated ? split.others : [split, ...split.others]) : []),
      ...(first?.buttons ?? []), ...(page?.more ?? []),
    ] }, ...rest].filter(({ buttons }) => buttons.length > 0);
  }

  // Before the browser paints, at each draw and each new size.
  useLayoutEffect(() => {
    fit.current();
    // A menu keeps the focus itself when one of its rows goes.
    const lost = held.current, there = (at: Element | null) => at !== null && at.isConnected && at.closest('[hidden]') === null;
    if (lost === null || there(lost.menu) || there(lost.element)) return;
    held.current = null;
    const more = row.current?.querySelector<HTMLElement>('.top-more:not([hidden]) > button');
    const tab = lost.element.closest('.title-tab, .title-overflow')
      ? row.current?.querySelector<HTMLElement>('.title-tabs [aria-selected=true], .title-home[aria-pressed=true]') : null;
    (tab ?? more ?? top.current?.querySelector<HTMLElement>('button'))?.focus();
  });
  const there = frame !== null;
  useLayoutEffect(() => {
    if (!there) return;
    const sizes = new ResizeObserver(() => flushSync(() => fit.current()));
    sizes.observe(row.current!);
    return () => sizes.disconnect();
  }, [there]);

  if (frame === null) return null;
  const focused = ({ target }: FocusEvent) => { held.current = { element: target, menu: target.closest('.menu') }; };
  const left = ({ target }: FocusEvent) => { if (target.isConnected && target !== document.activeElement) held.current = null; };
  const groups = groupsOf(folded);
  const pins = open && frame.pinned?.length ? frame.pinned : null;
  const words = <>
    {page?.title === undefined && project && <><bdi className="cut top-project" dir="auto">{project.title}</bdi><span className="top-between"> / </span></>}
    <span className="cut" dir="auto">{page?.title ?? title}</span>
  </>;
  return <header className="top" ref={top} onFocus={focused} onBlur={left}>
    <div className="top-side" data-beside={(widths?.sidebar.width && !widths.sidebar.over) || undefined}>
      <RowButton button={frame.sidebar} kind="icon" />
      <RowButton button={frame.back} kind="icon" />
      <RowButton button={frame.forward} kind="icon" />
    </div>
    <div className="top-page">
      <div className="top-row" ref={row} data-pinned={pins ? true : undefined}>
        {/* A tooltip takes the dragging away while it is open, and one here would keep it away under the pointer. */}
        {heading !== undefined && <h1 className="top-title" data-tip={drags ? undefined : heading}>
          {pins && open ? <button className="title-home" aria-pressed={!pins.some(item => item.id === open.tab)}
            aria-label={heading} onClick={() => post('pin', { project: open.project, tab: '', action: 'page' })}>{words}</button> : words}
        </h1>}
        {/* A menu whose button folds is made new, and so closed: hidden while it is open, it would come back with its button. */}
        <span className="top-more" hidden={groups.length === 0}>
          <WithMenu key={String(groups.length === 0)} name="More for this page" label="More for this page" groups={groups} className="button" kind="icon"
            tip={cut && heading ? `More for this page\n${heading}` : undefined} placing={() => ({})}><Icon name="ellipsis" /></WithMenu>
        </span>
        {pins && open && <TitleTabs key={open.project} project={open.project} items={pins} active={open.tab} />}
        <span className="top-drag" />
        {page?.projects && (page.projects.open.menu === undefined
          ? <RowButton key={page.projects.open.press} button={page.projects.open} kind="plain" />
          : <OpenMenu key={page.projects.open.press} button={page.projects.open} lines={frame.openLines} kind="plain" />)}
        {own.map((button) => <span key={button.press} data-gives={button.press} hidden={!inRow(button)}>
          {/* An icon alone where the window has it. An unknown one leaves the words. */}
          <RowButton button={button} kind={button.glyph && Object.hasOwn(shapes, button.glyph) ? 'icon' : 'plain'} />
        </span>)}
        {/* By its number: another project's is another button, and a press that began on this one never ends on that. */}
        {page?.main && <span key={page.main.press} className="top-main" data-gives={page.main.press} hidden={away(page.main)}><RowButton button={page.main} kind="main" /></span>}
        {page?.export && <span key={page.export.press} data-gives={page.export.press} hidden={away(page.export)}>{page.export.others.length === 0 ? <RowButton button={page.export} />
          : <span className="button-split">
            <RowButton button={page.export} kind="plain" />
            <WithMenu key={String(away(page.export))} name="Export options" label="Export options"
              off={!page.export.on && !page.export.others.some(button => button.on) ? page.export : undefined}
              groups={[{ buttons: page.export.others }]} className="button" kind="plain"
              placing={() => ({ line: 'end' })}><Icon name="chevron-down" /></WithMenu>
          </span>}</span>}
        {frame.sidePane && <RowButton button={frame.sidePane} kind="icon"
          pressed={(widths?.pane.width ?? 0) > 0 && !pins?.some(item => item.id === open?.tab)} />}
      </div>
      <Caption />
    </div>
  </header>;
}

export const [TopRow, showTop] = place<Shown>({ frame: null, widths: null, drags: false }, Row);
