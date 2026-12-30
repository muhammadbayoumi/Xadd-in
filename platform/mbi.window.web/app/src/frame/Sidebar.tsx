import { Compact } from '../body/record/TopicRow';
import { useCallback, useLayoutEffect, useRef } from 'react';
import type { FocusEvent, KeyboardEvent, ReactNode } from 'react';
import { post } from '../host';
import { onRecord, record } from '../body/record/record';
import { TopicIndex } from '../body/record/TopicIndex';
import { Icon, Picture } from '../Icon';
import { place } from '../place';
import { WithMenu } from './MenuRows';
import type { FrameAccount, FrameProject, FrameToPage, PageRow } from './messages';
import { pressButton } from './press';

type Frame = FrameToPage['frame'];

interface Shown {
  state: ReturnType<typeof record>;
  pages: boolean;
  frame: Frame | null;
  // Whether the sidebar is on the screen. While it is not, nothing can be scrolled to.
  there: boolean;
  close?: (then?: () => void) => void;
  // What is open of the parts that fold, by the key of each. What is not here is as it starts: a project shut, an element open.
  // It stands here and not inside a component, so that it outlives a sidebar that failed to draw.
  folds: Record<string, boolean>;
}

// Two projects of one product have the same ids, so a part is known by all the ids above it too.
const keyOf = (...ids: string[]) => JSON.stringify(ids);
const openPage = (frame: Frame | null) => (frame?.open ? keyOf(frame.open.project, frame.open.page) : null);

// What was drawn last. A frame that failed to draw is not here.
let drawn: Shown = { frame: null, there: false, folds: {}, state: null, pages: false };

// The pages that stand together under one heading. The first run with no heading after one that has one stands apart by a gap.
function runsOf(pages: PageRow[]) {
  const runs: { key: string; section: string | null; pages: PageRow[] }[] = [];
  for (const page of pages) {
    const last = runs.at(-1);
    if (last && last.section === page.section) last.pages.push(page);
    else runs.push({ key: keyOf(page.section ?? '', String(runs.filter((run) => run.section === page.section).length)), section: page.section, pages: [page] });
  }
  return runs;
}

const Words = ({ children }: { children: ReactNode }) => <span className="fade" dir="auto">{children}</span>;

export function Fold({ open, level, words, children, onFold }: { open: boolean; level?: number; words: string; children?: ReactNode; onFold: () => void }) {
  return <button className="nav-row" data-level={level} aria-expanded={open} onClick={onFold}>
    {children}
    <Words>{words}</Words>
    <Icon name={open ? 'chevron-down' : 'chevron-right'} className="nav-chevron" />
  </button>;
}

function Project({ project, open, folds, fold, index }: { project: FrameProject; open: Frame['open']; folds: Shown['folds']; fold: (key: string, open: boolean) => void; index?: PageRow }) {
  const key = keyOf(project.id), shown = folds[key] ?? false;
  return <div data-project={project.id}>
    <div className="nav-fold">
      <Fold open={shown} words={project.title} onFold={() => fold(key, !shown)}><Picture parts={project.mark} /></Fold>
      {project.menu.length > 0 && <WithMenu name={`More for ${project.title}`} label={`More for ${project.title}`} groups={project.menu}
        className="button" kind="icon" placing={() => ({ line: 'end' })}><Icon name="ellipsis" /></WithMenu>}
    </div>
    {shown && <div role="group" aria-label={project.title}>
      {project.elements.map((element) => {
        const part = keyOf(project.id, element.group, element.id), unfolded = folds[part] ?? true;
        return <div key={part}>
          <div className="nav-fold"><Fold open={unfolded} level={2} words={element.title} onFold={() => fold(part, !unfolded)} /></div>
          {unfolded && <div role="group" aria-label={element.title}>{runsOf(element.pages).map((run, at) => {
            const rows = run.pages.map((page) => <button key={page.id} className="nav-row" data-level={3}
              aria-current={open?.project === project.id && open.page === page.id ? 'page' : undefined}
              onClick={page === index ? showTopics : () => post('open', { project: project.id, page: page.id, tab: '' })}>
              <Words>{page.title}</Words>
              {page.count !== null && <span className="nav-count">{page.count}</span>}
              {page === index && <Icon name="chevron-right" className="nav-chevron" />}
            </button>);
            return run.section !== null
              ? <div key={run.key} role="group" aria-label={run.section}><div className="nav-heading" aria-hidden="true">{run.section}</div>{rows}</div>
              : <div key={run.key}>{at > 0 && <div className="nav-gap" />}{rows}</div>;
          })}</div>}
        </div>;
      })}
    </div>}
  </div>;
}

function Account({ account: { name, plan, letter, menu } }: { account: FrameAccount }) {
  // Without a plan the name (or the product when signed out) already stands on the button.
  return <div className="account">
    <WithMenu name="Account" groups={menu} words={plan === null ? undefined : name} className="nav-foot"
      placing={button => ({ side: 'over', gap: 6, width: () => Math.min(272, button.offsetWidth) })}>
      <span className="nav-letter" aria-hidden="true">{letter}</span>
      <Words>{name}{plan !== null && <span className="nav-muted"> · <bdi>{plan}</bdi></span>}</Words>
      <Icon name="chevron-down" />
    </WithMenu>
  </div>;
}

function move(event: KeyboardEvent<HTMLElement>) {
  const { target, key, ctrlKey, altKey, shiftKey, metaKey } = event;
  if (ctrlKey || altKey || shiftKey || metaKey || !(target instanceof HTMLElement) || !target.matches('.nav-row')) return;
  const rows = [...event.currentTarget.querySelectorAll<HTMLElement>('.nav-row')];
  const at = rows.indexOf(target);
  let next: HTMLElement | undefined;
  switch (key) {
    case 'ArrowDown': next = rows[at + 1]; break;
    case 'ArrowUp': next = rows[at - 1]; break;
    case 'Home': next = rows[0]; break;
    case 'End': next = rows.at(-1); break;
    case 'ArrowRight':
      if (target.ariaExpanded === 'false') target.click();
      else if (target.ariaExpanded === 'true') next = target.parentElement?.nextElementSibling?.querySelector<HTMLElement>('.nav-row') ?? undefined;
      break;
    case 'ArrowLeft':
      if (target.ariaExpanded === 'true') target.click();
      else if (target.dataset.level) next = rows.slice(0, at).reverse().find(row => Number(row.dataset.level ?? 1) < Number(target.dataset.level));
      break;
    default:
      if (!/^\p{L}$/u.test(key)) return;
      next = [...rows.slice(at + 1), ...rows.slice(0, at)].find(row => row.querySelector('.fade')?.textContent?.toLowerCase().startsWith(key.toLowerCase()));
  }
  event.preventDefault();
  next?.focus();
}

function locationOf({ frame, state }: Shown) {
  const current = openPage(frame);
  const of = state?.none ? undefined : state?.record.of;
  const element = of && current === keyOf(of.project, of.page)
    ? frame?.projects.find(p => p.id === of.project)?.elements.find(e => e.pages.some(p => p.id === of.page))
    : undefined;
  const index = element?.pages.find(p => p.id === of?.page);
  return { element, index };
}

function Tree(shown: Shown) {
  const { frame, there, folds } = shown, current = openPage(frame);
  const { state, pages } = shown, { element, index } = locationOf(shown);
  const topics = !pages && !!index;
  const side = useRef<HTMLDivElement>(null);
  // Where the list of pages stood. A list in a folded sidebar has no scroll to read or to set: its last scroll event gave it.
  const scroll = useRef(0);
  const pagesAt = useRef<HTMLElement>(null);
  const keep = useCallback((node: HTMLElement | null) => {
    pagesAt.current = node;
    return () => {
      if (node?.clientHeight) scroll.current = node.scrollTop;
      pagesAt.current = null;
    };
  }, []);
  useLayoutEffect(() => {
    if (there && pagesAt.current) pagesAt.current.scrollTop = scroll.current;
  }, [topics, there]);
  // What has the focus in the sidebar, and whose it is. The browser tells nobody when an element with the focus is taken away.
  const held = useRef<{ element: Element; menu: Element | null; project: string | undefined } | null>(null);

  useLayoutEffect(() => {
    drawn = shown;
    const lost = held.current;
    if (lost === null || lost.element.isConnected || lost.menu?.isConnected) return;
    held.current = null;
    const rows = [...side.current!.querySelectorAll<HTMLElement>('nav .nav-row')];
    const home = rows.find((row) => lost.project !== undefined && row.closest<HTMLElement>('[data-project]')?.dataset.project === lost.project);
    (home ?? rows.find((row) => row.ariaCurrent === 'page') ?? rows[0])?.focus({ preventScroll: !!index });
  });

  // Another page, or the sidebar back on the screen: its row is brought into view. The same page again moves nothing.
  useLayoutEffect(() => {
    if (there && !topics) side.current?.querySelector('[aria-current="page"]')?.scrollIntoView({ block: 'nearest' });
  }, [current, there]);

  const focused = ({ target }: FocusEvent) => {
    held.current = { element: target, menu: target.closest('.menu'), project: target.closest<HTMLElement>('[data-project]')?.dataset.project };
  };
  const left = ({ target }: FocusEvent) => {
    // Still the active one, it is the window that lost the keyboard, and the row has the focus when the window is back.
    if (target.isConnected && target !== document.activeElement) held.current = null;
  };

  // Before the first frame there is nothing to name as the window's pages.
  if (frame === null) return null;
  return <div className="sidebar" ref={side} onFocus={focused} onBlur={left} onPointerDown={event => {
    // Moving focus out of a cell confirms it. A pointer changing only the level leaves that edit active.
    if (index && document.activeElement?.closest('.table-editor') && event.target instanceof Element &&
      event.target.closest(topics ? '.topic-back' : '.nav-row[aria-current="page"]')) event.preventDefault();
  }}>
    {topics && state && element && index
      ? <TopicIndex state={state} product={element.title} title={index.title} back={showPages} close={shown.close} move={move} there={there} />
      : <nav className="navigation" aria-label="Pages" onKeyDown={move} ref={keep}
        onScroll={event => { scroll.current = event.currentTarget.scrollTop; }}>
      {frame.top.map((button) => <button key={button.press} className="nav-row" aria-disabled={!button.on || undefined}
        aria-current={button.current ? 'page' : undefined} aria-description={button.why ?? undefined} onClick={() => pressButton(button)}>
        {button.glyph !== null && <Icon name={button.glyph} />}
        <Words>{button.label}</Words>
      </button>)}
      {frame.top.length > 0 && frame.projects.length > 0 && <div className="nav-gap" />}
      {frame.projects.map((project) => <Project key={project.id} project={project} open={frame.open} folds={folds} index={index}
        fold={(key, open) => show({ folds: { ...folds, [key]: open } })} />)}
    </nav>}
    {frame.account && <Account account={frame.account} />}
  </div>;
}

// A place of its own inside the region: a frame that fails to draw takes the sidebar away and never the page beside it.
const [Part, draw] = place<Shown>(drawn, Tree);

function Row(shown: Shown) {
  const { state, pages, there } = shown;
  if (there || !state) return null;
  const { element, index } = locationOf(shown);
  return element && index ? <Compact state={state} product={element.title} title={index.title}
    pages={pages} back={showPages} topics={showTopics} /> : null;
}

const [TopicRow, drawRow] = place<Shown>(drawn, Row);

function show(change: Partial<Shown>) {
  draw(change);
  drawRow(drawn);
}
export { TopicRow };
export const Sidebar = Part;

onRecord(() => {
  const state = record();
  const same = state?.record.page === drawn.state?.record.page && state?.topic === drawn.state?.topic;
  show({ state, pages: same && drawn.pages });
});

// Whether the sidebar was asked for by the button over the page, which goes and leaves the focus on nothing.
let entering = false;

export function showPages() {
  show({ pages: true });
  if (drawn.there || !drawn.frame) return;
  entering = drawn.frame.sidebar.on;
  pressButton(drawn.frame.sidebar);
}

export function showTopics() {
  show({ pages: false });
}

// Whether the region is there. Said at each width too, which draws again a sidebar that failed.
export function showSidebar(there: boolean, close: Shown['close']) {
  show({ there, close });
  const find = (row: string) => document.querySelector<HTMLElement>('.sidebar nav ' + row);
  if (there && entering) (find('[aria-current=page]') ?? find('.nav-row'))?.focus();
  entering = false;
}

// A new frame. When the open page is another one its project and element unfold, so that its row is seen; the same page again
// leaves what the user folded.
export function tellSidebar(frame: Frame) {
  const { open } = frame, folds = { ...drawn.folds };
  if (open !== null && openPage(frame) !== openPage(drawn.frame)) {
    folds[keyOf(open.project)] = true;
    const element = frame.projects.find((project) => project.id === open.project)?.elements.find(({ pages }) => pages.some((page) => page.id === open.page));
    if (element) folds[keyOf(open.project, element.group, element.id)] = true;
  }
  show({ frame, folds, pages: drawn.pages && openPage(frame) === openPage(drawn.frame) });
}
