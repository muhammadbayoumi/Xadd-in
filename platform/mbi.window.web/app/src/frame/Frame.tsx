import type { CSSProperties, ReactNode } from 'react';
import { ChoiceRow } from '../ChoiceRow';
import { stopPressesWhenOff } from '../controls/button.js';
import { showTips } from '../controls/tip.js';
import { on, post } from '../host';
import { rowFrame } from '../body/rowPress';
import { showPane } from '../pane/SidePane';
import { trackTabs } from '../pane/detach';
import { place } from '../place';
import { Question, tellCard } from './Card';
import { Edge } from './Edge';
import { hearKeyboard, openPage } from './keyboard';
import type { FrameToPage, Widths } from './messages';
import { Banners, changesBody, InPlaceOfBody, tellRoom } from './PageRoom';
import { pressButton, rememberPane } from './press';
import { Settings } from './Settings';
import { hearShortcuts } from './shortcuts';
import { showSidebar, Sidebar, tellSidebar } from './Sidebar';
import { showStatus, StatusLine } from './StatusLine';
import { showCaption, showTop, TopRow } from './TopRow';
import '../controls/banner.css';
import '../controls/button.css';
import '../controls/card.css';
import '../controls/empty.css';
import '../controls/fade.css';
import '../controls/loading.css';
import '../controls/menu.css';
import '../controls/navigation.css';
import '../controls/tip.css';
import '../looks.css';
import '../looks/banner.css';
import '../looks/card.css';
import '../looks/loading.css';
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
const banners = <Banners />, inPlaceOfBody = <InPlaceOfBody />, question = <Question />, settings = <Settings />;

// The regions of the window, in this order in the document wherever they stand. None is taken out or moved, so what is inside
// keeps its focus, its scrolling and its zoom. A change of the widths changes the grid's own attributes and nothing in them.
function Regions({ widths, body, pane }: Shown & { body: ReactNode; pane: ReactNode }) {
  const side = widths?.sidebar, right = widths?.pane;
  const covered = side?.over && side.width > 0;
  const stack = right?.width && !right.expanded && (right.dock === 'top' || right.dock === 'bottom') ? right.dock : undefined;
  const style = { '--side-width': `${side?.width ?? 0}px`, '--pane-width': `${right?.width ?? 0}px`,
    '--pane-height': `${right?.height ?? 0}px` } as CSSProperties;
  return <div className="frame" style={style} data-over={side?.over || undefined} data-left={right?.left || undefined} data-stack={stack}
    data-expanded={right?.expanded || undefined} data-covered={covered || undefined}>
    {top}
    <aside className="side" aria-label="Navigation" hidden={!side?.width}>
      {sidebar}
      <Edge edge="sidebar" name="Navigation width" size={side?.width ?? 0} limits={side?.edge ?? null} grows={1} />
    </aside>
    <main className="page" inert={covered}>
      {/* PageRoom.tsx sets whether the body is hidden, and writes what is said. */}
      <div className="page-room banner-page">
        {banners}
        <div className="page-said" role="status" />
        <div className="page-fill">
          <div className="page-body">
            <Choices />
            {body}
          </div>
          {inPlaceOfBody}
        </div>
      </div>
      {status}
    </main>
    <aside className="pane" aria-label="Side pane" hidden={!right?.width} inert={covered}>
      {pane}
      <Edge edge={stack ? 'pane-height' : 'pane'} name={stack ? 'Side pane height' : 'Side pane width'}
        size={(stack ? right?.height : right?.width) ?? 0} limits={right?.edge ?? null} grows={stack === 'top' || right?.left ? 1 : -1} />
    </aside>
    {covered && <div className="over-press" />}
    {question}
    {settings}
  </div>;
}

// Before the first widths the page has the window alone.
export const [Frame, show] = place<Shown, { body: ReactNode; pane: ReactNode }>({ widths: null }, Regions);

let frame: FrameToPage['frame'] | null = null;
let returnTo: HTMLElement | null = null;
let over = false;
let asked = false;
// What has the focus once the sidebar over the page is gone, where it is not the sidebar's button.
let after: (() => void) | undefined;
const inSidebar = (target: EventTarget | null) => target instanceof Element && target.closest('.side') !== null;
const openTab = () => document.querySelector<HTMLElement>('.pane [role=tab][aria-selected=true]');
const toggle = () => document.querySelector<HTMLElement>('.top-side > button');

function noteWork({ target }: Event) {
  if (!(target instanceof Element) || target.closest('.edge')) return;
  if (target.closest('.pane')) rememberPane(frame?.sidebar);
  else if (target.closest('.page')) rememberPane();
}
document.addEventListener('focusin', noteWork, true);
document.addEventListener('pointerdown', noteWork, true);

let drags = false;
on('caption', (caption) => {
  showCaption({ caption });
  if (drags) return;
  drags = true;
  showTop({ drags });
});

on('widths', ({ sidebar, pane }) => {
  const widths = { sidebar, pane }, had = inSidebar(document.activeElement);
  if (!pane.width) rememberPane();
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
  showSidebar(sidebar.width > 0, closeOver);
  showTop({ widths });
  // The browser leaves the focus on nothing when the sidebar goes with it.
  if (had && sidebar.width === 0) {
    if (after) after();
    else toggle()?.focus();
  }
  after = undefined;
});

// Whether the pane lay over the page, with its tabs drawn, at the last frame.
let covered = false;

// A window with one tab has no frame: only the pane draws.
on('standalone', ({ project, tab, title }) => {
  document.title = title;
  showPane({ frame: { open: { project, tab, page: '' }, tabs: [{ id: tab, title }], standalone: true } });
});

// The one handler of the frame: it hands it to each part that draws from it.
on('frame', (next) => {
  trackTabs(next);
  rowFrame(next, changesBody(next));
  const opening = frame === null;
  // The user may be in the pane still, and no new focus says so.
  if (frame?.open?.project !== next.open?.project || frame?.open?.page !== next.open?.page) {
    rememberPane(document.activeElement?.closest('.pane') ? next.sidebar : undefined);
  }
  frame = next;
  tellSidebar(next);
  const inPane = document.activeElement?.closest('.pane-content'), chooser = document.activeElement?.closest('.pane-tabs') && document.activeElement;
  showPane({ frame: next });
  // Another tab hides what had the focus.
  if (inPane?.closest('[hidden]')) openTab()?.focus();
  showTop({ frame: next });
  // Its menu moved the tab to the title bar, and went with the pane's own tabs.
  if (chooser && !chooser.isConnected) document.querySelector<HTMLElement>('.title-strip [aria-selected=true]')?.focus();
  showStatus({ frame: next });
  tellRoom(next);
  // They are of the body: while the page reads its data they stay with it, under the same cover.
  if (next.page?.state !== 'loading') showChoices({ frame: next });
  document.title = document.querySelector('.top-title')?.textContent || 'Window';
  if (opening) openPage();
  // An expanded pane hides the page with the focus in it, and its tabs are drawn only with this frame. Until it next draws, Edge
  // still names the hidden element as the one with the focus: a focus there is one on nothing too.
  // Once, as the pane comes over the page: a later frame would take the arrows from a user who scrolls the pane, and open another tab.
  const active = document.activeElement, tab = document.querySelector('.frame[data-expanded]') ? openTab() : null;
  if (tab && !covered && (active === document.body || active?.closest('.page'))) tab.focus();
  covered = !!tab;
  tellCard(next);
});

// A sidebar that lies over the page closes by a press outside it and by Escape. It asks once until the widths come: a second
// press of the same button would open it again.
function closeOver(then?: () => void) {
  if (!over || asked || !frame?.sidebar.on) return;
  asked = true;
  after = then;
  pressButton(frame.sidebar);
}
// The click too: Enter, Space and a screen reader press with no mouse.
for (const press of ['mousedown', 'click']) document.addEventListener(press, (event) => {
  // A card is over the sidebar too.
  if (!(event.target instanceof Element) || inSidebar(event.target) || event.target.closest('dialog')) return;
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
hearKeyboard();

// Once for the whole page.
stopPressesWhenOff(document);
showTips(document);
