import { useLayoutEffect } from 'react';
import { ignoreHeldKey, ignoreSecondClick } from '../controls/held.js';
import { post } from '../host';
import { Icon } from '../Icon';
import { place } from '../place';
import { WithMenu } from './MenuRows';
import { OpenMenu } from './OpenMenu';
import type { FrameToPage } from './messages';
import { kindOf, PressButton, sameButton } from './PressButton';
import { ProjectsList } from './ProjectsList';
import { ProjectWelcome } from './ProjectWelcome';

// What stands in the page beside its body: the banners over it, and the start page or the loading lines in its place. Each is a
// place of its own and none is round the body, so one that fails to draw takes nothing from it.
type Frame = FrameToPage['frame'];
type PageBanner = NonNullable<Frame['page']>['banners'][number];
type Start = NonNullable<Frame['page']>['start'];
type Projects = NonNullable<Frame['page']>['projects'];

// The last frame that came.
let told: Frame | null = null;

// What stands in the room: the page, its choice, and whether something covers its body.
const bodyOf = (frame: Frame | null) => JSON.stringify([frame?.open?.project, frame?.open?.page, frame?.page?.choice?.chosen, frame?.page?.state, !frame?.page?.start && !frame?.page?.projects]);

/** Whether that frame changes more than what stands round the body. */
export const changesBody = (frame: Frame) => bodyOf(frame) !== bodyOf(told);

/** The project that the page shows, or an empty text. */
export const shownProject = () => told?.open?.project ?? '';

// Two projects of one product have the same ids.
const pageOf = ({ open }: Frame) => (open === null ? null : JSON.stringify([open.project, open.page]));

function leaveRoom({ target }: FocusEvent) {
  // When the window itself lost the keyboard, it is still the active element.
  if (target instanceof Element && target !== document.activeElement) target.removeAttribute('tabindex');
}

// The one element that is always there for a focus whose own place has gone. An expanded pane hides the page, and then its tab has it.
// It can take the focus only while it has it: always, a press on a table's scrollbar would take the focus from the cell being typed in.
export function focusRoom() {
  const room = document.querySelector<HTMLElement>('.page-room')!;
  room.tabIndex = -1;
  room.addEventListener('blur', leaveRoom);
  room.focus({ preventScroll: true });
  if (document.activeElement === room) return;
  room.removeAttribute('tabindex');
  document.querySelector<HTMLElement>('.pane [role=tab][aria-selected=true]')?.focus();
}

// Says words to a screen reader, in an element that was there before them. Made new each time, so the same words are said again.
function say(...words: string[]) {
  document.querySelector('.page-said')!.replaceChildren(...words.map((each) => Object.assign(document.createElement('p'), { textContent: each })));
}

// How long words stay after their banner has gone, so that those just said are not cut off. This file's own value: a screen reader
// takes new words well within it.
const SAID_FOR = 1000;

// Takes away what was said of banners that have gone: a screen reader would still find it in the page. The rest is not touched, or
// it would be said again.
function forget({ banners, line }: Stacked) {
  if (filled.lines) return;
  const standing = [line, ...banners.map(({ text }) => text)];
  const gone = [...document.querySelector('.page-said')!.children].filter((each) => !standing.includes(each.textContent));
  if (gone.length > 0) setTimeout(() => gone.forEach((each) => each.remove()), SAID_FOR);
}

const signs = { info: 'info', warning: 'triangle-alert', stop: 'circle-x' };

// Only a stop is said by itself. The words of the others are said in .page-said, and would be heard twice.
function Banner({ banner: { text, kind, actions, close }, onClose }: { banner: Pick<PageBanner, 'text' | 'kind' | 'actions' | 'close'>; onClose: () => void }) {
  return <div className="banner" data-kind={kind} role={kind === 'stop' ? 'alert' : 'status'} aria-live={kind === 'stop' ? undefined : 'off'}>
    <Icon name={signs[kind]} />
    <div className="banner-content">
      <p dir="auto">{text}</p>
      {actions.length > 0 && <div className="banner-actions">{actions.map((button) => <PressButton key={button.press} button={button} />)}</div>}
    </div>
    {close !== null && <button key={close} className="button" data-kind="icon" data-id="" aria-label="Close" onClick={onClose}><Icon name="x" /></button>}
  </div>;
}

interface Stacked {
  page: string | null;
  banners: PageBanner[];
  // Words of the page's own, first among those that scroll.
  line: string | null;
}

// What was drawn last. A frame that failed to draw is not here.
let stacked: Stacked = { page: null, banners: [], line: null };
// The words of the banners that the last frame brought.
let news: string[] = [];

function Stack(shown: Stacked) {
  useLayoutEffect(() => { stacked = shown; });
  const { page, banners, line } = shown;
  // By its ids: new words are of the same banner.
  const draw = (banner: PageBanner) => <Banner key={JSON.stringify([page, banner.id])} banner={banner}
    onClose={() => post('press', { button: banner.close!, confirmed: false })} />;
  return <>
    <div className="banner-pinned">{banners.filter(({ kind }) => kind === 'stop').map(draw)}</div>
    <div className="banner-scroll">
      {line !== null && <Banner key="line" banner={{ text: line, kind: 'info', actions: [], close: 0 }} onClose={() => showLine(null)} />}
      {banners.filter(({ kind }) => kind !== 'stop').map(draw)}
    </div>
  </>;
}

const [Banners, showBanners] = place<Stacked>(stacked, Stack);

// Draws the banners. A focus that goes with a button goes to the one of the same id in its banner, else to another there; with a
// banner, to the one now in its place, else to the last one, else to the page.
function stack(change: Partial<Stacked>) {
  const all = () => [...document.querySelectorAll('.page-room .banner')];
  const held = document.activeElement, banner = held?.closest('.page-room .banner'), at = banner ? all().indexOf(banner) : -1;
  showBanners(change);
  forget(stacked);
  if (!held || !banner || held.isConnected) return;
  // Held down on a close, Enter would close them all, one after the other, and a double click two.
  ignoreHeldKey(document);
  ignoreSecondClick(document);
  const now = all(), near = banner.isConnected ? [banner] : [now[at], now.at(-1)];
  const next = sameButton(held, banner.isConnected ? banner : null) ?? near.map((each) => each?.querySelector<HTMLElement>('button:not([aria-disabled="true"])')).find(Boolean);
  if (next) next.focus();
  else focusRoom();
}

// The page's own line over its banners, or none. It goes with its close, with another page and with the next card.
export function showLine(line: string | null) {
  if (line === stacked.line) return;
  stack({ line });
  if (line !== null) say(line, ...news);
}

// How long the body stays in sight while its page reads its data: between the 0.1 s that feels immediate and the 1 s that breaks
// a thought (Nielsen, Response Times, 1993).
const LOADING_AFTER = 300;

interface Filled {
  openLines?: Frame['openLines'];
  page: string | null;
  start: Start;
  projects: Projects;
  title?: string;
  loading: boolean;
  lines: boolean;
  // still: in sight, and takes nothing, since what is typed now would be lost.
  body: 'seen' | 'still' | 'covered';
}

let filled: Filled = { page: null, start: null, projects: null, loading: false, lines: false, body: 'seen' };
let timer = 0;
// What had the focus in the body when it was covered, and the page it is of.
let left: { element: HTMLElement; page: string | null } | null = null;

// Only here, after a drawing that went well: one that failed leaves the body as it was.
function cover({ page, body }: Filled) {
  const box = document.querySelector<HTMLElement>('.page-body')!, held = document.activeElement;
  if (body !== 'seen' && held instanceof HTMLElement && box.contains(held)) {
    left = { element: held, page: filled.page };
    focusRoom();
  }
  box.inert = body !== 'seen';
  box.hidden = body === 'covered';
  if (body !== 'seen' || left === null) return;
  if (left.page === page && document.activeElement?.matches('.page-room')) left.element.focus({ preventScroll: true });
  left = null;
}

function StartPage({ start: { title, text, notice, actions, choice }, openLines }: { start: NonNullable<Start>; openLines?: Frame['openLines'] }) {
  // Off when all of them are.
  const off = choice?.items.every(({ on }) => !on) ? choice.items[0] : undefined;
  return <div className="empty">
    {title !== null && (text === null && notice === null ? <p dir="auto">{title}</p> : <h2 dir="auto">{title}</h2>)}
    {text !== null && <p dir="auto">{text}</p>}
    {notice !== null && <p dir="auto">{notice}</p>}
    {(choice !== null || actions.length > 0) && <div>
      {choice && <WithMenu key={`choice ${choice.id}`} name={choice.label} groups={[{ buttons: choice.items }]} className="button" kind={kindOf[choice.emphasis]} off={off} placing={() => ({})}>
        {choice.glyph !== null && <Icon name={choice.glyph} />}<span dir="auto">{choice.label}</span><Icon name="chevron-down" />
      </WithMenu>}
      {actions.map((button) => button.menu === undefined ? <PressButton key={button.press} button={button} />
        : <OpenMenu key={button.press} button={button} lines={openLines} />)}
    </div>}
  </div>;
}

function Fill(shown: Filled) {
  useLayoutEffect(() => {
    cover(shown);
    filled = shown;
  });
  if (shown.start?.recent) return <ProjectWelcome key={shown.page} start={shown.start} />;
  if (shown.start !== null) return <StartPage key={shown.page} start={shown.start} openLines={shown.openLines} />;
  if (shown.projects) return <div className="tables projects"><ProjectsList projects={shown.projects} title={shown.title} /></div>;
  return shown.lines && <div className="loading" role="status" aria-live="off" aria-label="Loading">{Array.from({ length: 6 }, (_, at) => <i key={at} />)}</div>;
}

const [InPlaceOfBody, showFill] = place<Filled>(filled, Fill);

function fill(page: string | null, { page: content, openLines }: Frame) {
  const start = content?.start ?? null, projects = content?.projects ?? null;
  const loading = !start && !projects && content?.state === 'loading';
  const same = page === filled.page;
  if (loading && same && filled.loading) return;
  clearTimeout(timer);
  if (filled.lines) say();
  const held = document.activeElement, inStart = held?.closest('.page-fill > .empty');
  // A page that was just opened shows an empty room, and not the page before it.
  const body = !loading ? (start || projects ? 'covered' : 'seen') : same && filled.body === 'seen' ? 'still' : 'covered';
  // Should this drawing fail, the page is no longer taken to be loading, and its next frame begins anew.
  filled = { ...filled, loading: false };
  const fromList = held?.closest('.projects');
  showFill({ page, start, projects, openLines, title: content?.title, loading, lines: false, body });
  if (fromList && start && same) document.querySelector<HTMLElement>('.page-fill .empty [data-kind=main]')?.focus();
  if (held && inStart && document.activeElement === document.body) {
    // What is held or pressed again belongs to the button that has gone.
    ignoreHeldKey(document);
    ignoreSecondClick(document);
    const again = inStart.isConnected ? sameButton(held, inStart) : undefined;
    if (again) again.focus();
    else focusRoom();
  }
  if (loading) timer = setTimeout(() => {
    showFill({ lines: true, body: 'covered' });
    say('Loading');
  }, LOADING_AFTER);
}

// A new frame. The new banners of a page that is open already are said; those that a page opens with are not.
export function tellRoom(frame: Frame) {
  told = frame;
  const page = pageOf(frame), before = stacked, opened = page !== before.page, banners = frame.page?.banners ?? [];
  fill(page, frame);
  stack({ page, banners, ...(opened && { line: null }) });
  // Of what was drawn: a frame that failed says nothing.
  news = opened ? [] : stacked.banners.filter((each) => each.kind !== 'stop'
    && !before.banners.some(({ id, text, kind }) => id === each.id && text === each.text && kind === each.kind)).map(({ text }) => text);
  if (opened || news.length > 0) say(...news);
}

export { Banners, InPlaceOfBody };
