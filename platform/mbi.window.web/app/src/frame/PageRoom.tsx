import { useLayoutEffect } from 'react';
import { ignoreHeldKey } from '../controls/held.js';
import { post } from '../host';
import { Icon } from '../Icon';
import { place } from '../place';
import { WithMenu } from './MenuRows';
import type { FrameToPage } from './messages';
import { kindOf, PressButton } from './PressButton';

// What stands in the page beside its body: the banners over it, and the start page or the loading lines in its place. Each is a
// place of its own and none is round the body, so one that fails to draw takes nothing from it.
type Frame = FrameToPage['frame'];
type PageBanner = NonNullable<Frame['page']>['banners'][number];
type Start = NonNullable<Frame['page']>['start'];

// Two projects of one product have the same ids.
const pageOf = ({ open }: Frame) => (open === null ? null : JSON.stringify([open.project, open.page]));

// The one element that is always there for a focus whose own place has gone. An expanded pane hides the page, and then its tab has it.
export function focusRoom() {
  const room = document.querySelector<HTMLElement>('.page-room')!;
  room.focus({ preventScroll: true });
  if (document.activeElement !== room) document.querySelector<HTMLElement>('.pane [role=tab][aria-selected=true]')?.focus();
}

// Says words to a screen reader, in an element that was there before them. Made new each time, so the same words are said again.
function say(...words: string[]) {
  document.querySelector('.page-said')!.replaceChildren(...words.map((each) => Object.assign(document.createElement('p'), { textContent: each })));
}

const signs = { info: 'info', warning: 'triangle-alert', stop: 'circle-x' };

function Banner({ banner: { text, kind, actions }, onClose }: { banner: Pick<PageBanner, 'text' | 'kind' | 'actions'>; onClose: (() => void) | null }) {
  return <div className="banner" data-kind={kind} role={kind === 'stop' ? 'alert' : 'status'}>
    <Icon name={signs[kind]} />
    <div className="banner-content">
      <p dir="auto">{text}</p>
      {actions.length > 0 && <div className="banner-actions">{actions.map((button) => <PressButton key={button.id} button={button} />)}</div>}
    </div>
    {onClose && <button className="button" data-kind="icon" aria-label="Close" onClick={onClose}><Icon name="x" /></button>}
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
  // By its ids: new words, or a new number under the same button, leave the focus where it is.
  const draw = (banner: PageBanner) => <Banner key={JSON.stringify([page, banner.id])} banner={banner}
    onClose={banner.close === null ? null : () => post('press', { button: banner.close!, confirmed: false })} />;
  return <>
    <div className="banner-pinned">{banners.filter(({ kind }) => kind === 'stop').map(draw)}</div>
    <div className="banner-scroll">
      {line !== null && <Banner key="line" banner={{ text: line, kind: 'info', actions: [] }} onClose={() => showLine(null)} />}
      {banners.filter(({ kind }) => kind !== 'stop').map(draw)}
    </div>
  </>;
}

const [Banners, showBanners] = place<Stacked>(stacked, Stack);

// Draws the banners. A focus that goes with one goes to the banner now in its place, else to the last one, else to the page.
function stack(change: Partial<Stacked>) {
  const all = () => [...document.querySelectorAll('.page-room .banner')];
  const held = document.activeElement, banner = held?.closest('.page-room .banner'), at = banner ? all().indexOf(banner) : -1;
  showBanners(change);
  if (!held || !banner || held.isConnected) return;
  // Held down on a close, Enter would close them all, one after the other.
  ignoreHeldKey(document);
  const now = all(), near = banner.isConnected ? [banner] : [now[at], now.at(-1)];
  const next = near.map((each) => each?.querySelector<HTMLElement>('button:not([aria-disabled="true"])')).find(Boolean);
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
  page: string | null;
  start: Start;
  loading: boolean;
  lines: boolean;
  // still: in sight, and takes nothing, since what is typed now would be lost.
  body: 'seen' | 'still' | 'covered';
}

let filled: Filled = { page: null, start: null, loading: false, lines: false, body: 'seen' };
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

function StartPage({ start: { title, text, notice, actions, choice } }: { start: NonNullable<Start> }) {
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
      {actions.map((button) => <PressButton key={button.id} button={button} />)}
    </div>}
  </div>;
}

function Fill(shown: Filled) {
  useLayoutEffect(() => {
    cover(shown);
    filled = shown;
  });
  if (shown.start !== null) return <StartPage key={shown.page} start={shown.start} />;
  return shown.lines && <div className="loading" role="status" aria-label="Loading">{Array.from({ length: 6 }, (_, at) => <i key={at} />)}</div>;
}

const [InPlaceOfBody, showFill] = place<Filled>(filled, Fill);

function fill(page: string | null, start: Start, loading: boolean) {
  const same = page === filled.page;
  if (loading && same && filled.loading) return;
  clearTimeout(timer);
  if (filled.lines) say();
  const inStart = document.activeElement?.closest('.page-fill > .empty');
  // A page that was just opened shows an empty room, and not the page before it.
  const body = !loading ? (start === null ? 'seen' : 'covered') : same && filled.body === 'seen' ? 'still' : 'covered';
  // Should this drawing fail, the page is no longer taken to be loading, and its next frame begins anew.
  filled = { ...filled, loading: false };
  showFill({ page, start, loading, lines: false, body });
  if (inStart && document.activeElement === document.body) focusRoom();
  if (loading) timer = setTimeout(() => {
    showFill({ lines: true, body: 'covered' });
    say('Loading');
  }, LOADING_AFTER);
}

// A new frame. The new banners of a page that is open already are said; those that a page opens with are not.
export function tellRoom(frame: Frame) {
  const page = pageOf(frame), before = stacked, opened = page !== before.page, banners = frame.page?.banners ?? [];
  fill(page, frame.page?.start ?? null, frame.page?.start === null && frame.page.state === 'loading');
  stack({ page, banners, ...(opened && { line: null }) });
  // Of what was drawn: a frame that failed says nothing.
  news = opened ? [] : stacked.banners.filter((each) => each.kind !== 'stop'
    && !before.banners.some(({ id, text, kind }) => id === each.id && text === each.text && kind === each.kind)).map(({ text }) => text);
  if (opened || news.length > 0) say(...news);
}

export { Banners, InPlaceOfBody };
