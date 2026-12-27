import type { CSSProperties, ReactNode } from 'react';
import { ChoiceRow } from '../ChoiceRow';
import { stopPressesWhenOff } from '../controls/button.js';
import { showTips } from '../controls/tip.js';
import { on, post } from '../host';
import { showPane } from '../pane/SidePane';
import { place } from '../place';
import { Edge } from './Edge';
import type { FrameToPage, Widths } from './messages';
import { pressButton } from './press';
import { hearShortcuts } from './shortcuts';
import { showSidebar, Sidebar, tellSidebar } from './Sidebar';
import { showStatus, StatusLine } from './StatusLine';
import { showTop, TopRow } from './TopRow';
import '../controls/button.css';
import '../controls/fade.css';
import '../controls/menu.css';
import '../controls/navigation.css';
import '../controls/tip.css';
import '../looks.css';
import '../looks/menu.css';
import '../looks/navigation.css';
import '../looks/tip.css';
import './frame.css';

interface Shown {
  widths: Widths | null;
}

function PageChoice({ frame }: { frame: FrameToPage['frame'] | null }) {
  const { open, page } = frame ?? {};
  if (!open || page?.state !== 'content' || !page.choice) return null;
  return <ChoiceRow choice={page.choice} wait choose={value =>
    post('choose', { project: open.project, page: open.page, tab: '', what: 'choice', value })} />;
}

const [Choices, showChoices] = place<{ frame: FrameToPage['frame'] | null }>({ frame: null }, PageChoice);

// The same element each time, so a change of the widths does not draw it again by itself.
const sidebar = <Sidebar />, top = <TopRow />, status = <StatusLine />;

// The regions of the window, in this order in the document wherever they stand. None is taken out or moved, so what is inside
// keeps its focus, its scrolling and its zoom. A change of the widths changes the grid's own attributes and nothing in them.
function Regions({ widths, body, pane }: Shown & { body: ReactNode; pane: ReactNode }) {
  const side = widths?.sidebar, right = widths?.pane;
  const style = { '--side-width': `${side?.width ?? 0}px`, '--pane-width': `${right?.width ?? 0}px` } as CSSProperties;
  return <div className="frame" style={style} data-over={side?.over || undefined} data-left={right?.left || undefined}
    data-expanded={right?.expanded || undefined}>
    {top}
    <aside className="side" aria-label="Navigation" hidden={!side?.width}>
      {sidebar}
      <Edge edge="sidebar" name="Navigation width" width={side?.width ?? 0} limits={side?.edge ?? null} grows={1} />
    </aside>
    <main className="page">
      <Choices />
      <div className="page-body">{body}</div>
      {status}
    </main>
    <aside className="pane" aria-label="Side pane" hidden={!right?.width}>
      {pane}
      <Edge edge="pane" name="Side pane width" width={right?.width ?? 0} limits={right?.edge ?? null} grows={right?.left ? 1 : -1} />
    </aside>
    {side?.over && side.width > 0 && <div className="over-press" />}
  </div>;
}

// Before the first widths the page has the window alone.
export const [Frame, show] = place<Shown, { body: ReactNode; pane: ReactNode }>({ widths: null }, Regions);

let frame: FrameToPage['frame'] | null = null;
let returnTo: HTMLElement | null = null;
let over = false;
let asked = false;
const inSidebar = (target: EventTarget | null) => target instanceof Element && target.closest('.side') !== null;
const openTab = () => document.querySelector<HTMLElement>('.pane [role=tab][aria-selected=true]');
const toggle = () => document.querySelector<HTMLElement>('.top-side > button');

on('widths', ({ sidebar, pane }) => {
  const widths = { sidebar, pane }, had = inSidebar(document.activeElement);
  over = sidebar.over && sidebar.width > 0;
  asked = false;
  const active = document.activeElement;
  const leaving = pane.expanded && active instanceof HTMLElement && active.closest('.page, .pane > .edge');
  if (leaving) returnTo = active;
  show({ widths });
  showPane({ region: pane });
  if (leaving) openTab()?.focus();
  if (!pane.expanded && returnTo) {
    // What was pressed in the sidebar or the top row keeps the focus.
    if (!document.activeElement?.closest('.side, .top')) returnTo.focus();
    returnTo = null;
  }
  showSidebar(sidebar.width > 0);
  showTop({ widths });
  // The browser leaves the focus on nothing when the sidebar goes with it.
  if (had && sidebar.width === 0) toggle()?.focus();
});

// The one handler of the frame: it hands it to each part that draws from it.
on('frame', (next) => {
  frame = next;
  tellSidebar(next);
  showChoices({ frame: next });
  const inPane = document.activeElement?.closest('.pane-content');
  showPane({ frame: next });
  // Another tab hides what had the focus.
  if (inPane?.closest('[hidden]')) openTab()?.focus();
  showTop({ frame: next });
  showStatus({ frame: next });
});

// A sidebar that lies over the page closes by a press outside it and by Escape. It asks once until the widths come: a second
// press of the same button would open it again.
function closeOver() {
  if (!over || asked || !frame?.sidebar.on) return;
  asked = true;
  pressButton(frame.sidebar);
}
// The click too: Enter, Space and a screen reader press with no mouse.
for (const press of ['mousedown', 'click']) document.addEventListener(press, (event) => {
  if (!(event.target instanceof Element) || inSidebar(event.target)) return;
  if (toggle()?.contains(event.target)) {
    // Its own press asks already.
    if (press === 'click' && over && frame?.sidebar.on) asked = true;
    return;
  }
  // The focus stays in the sidebar until it goes, and goes to its button from there.
  if (over && event.target.closest('button') === null) event.preventDefault();
  closeOver();
}, { capture: true });
document.addEventListener('keydown', (event) => {
  if (event.key === 'Escape' && !event.defaultPrevented && !event.isComposing && document.querySelector('dialog[open]') === null) closeOver();
});
hearShortcuts(document, () => frame);

// Once for the whole page.
stopPressesWhenOff(document);
showTips(document);
