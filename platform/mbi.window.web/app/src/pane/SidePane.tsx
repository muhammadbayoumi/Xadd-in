import { useLayoutEffect, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';
import { putMenuOn } from '../controls/menu.js';
import { pressButton } from '../frame/press';
import type { FrameButton, Widths } from '../frame/messages';
import { Icon } from '../Icon';
import { on, post } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import { show as showBody } from '../body/PageBody';
import { leaveRecord } from '../body/record/record';
import { Drawings } from './Drawings';
import { Facts } from './Facts';
import { Findings } from './Findings';
import './pane.css';

interface Shown {
  facts?: ToPage['facts'];
  findings?: ToPage['findings'];
  frame?: ToPage['frame'];
  region?: Widths['pane'];
  pane: ToPage['pane'] | null;
  parts: ToPage['drawing']['parts'];
  visible: boolean;
}

// Made anew when the pane is hidden or comes back, and so closed: an open menu that nobody sees would hold every shortcut.
function Move({ buttons, region }: { buttons: FrameButton[]; region: Widths['pane'] }) {
  const trigger = useRef<HTMLButtonElement>(null), menu = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => putMenuOn(trigger.current!, menu.current!, { line: 'end' }), []);
  const checked = [region.left, !region.left, region.expanded];
  return <>
    <button className="button" data-kind="icon" aria-label="Move" ref={trigger}><Icon name="maximize-2" /></button>
    <div className="menu" role="menu" aria-label="Move" ref={menu}>
      <div className="menu-words">Move to</div>
      {buttons.flatMap((button, i) => [
        i === 2 && <hr key="divider" />,
        <button role={i === 2 ? 'menuitemcheckbox' : 'menuitemradio'} aria-checked={checked[i]} key={button.press}
          aria-keyshortcuts={button.key?.replace('Ctrl+', 'Control+')} tabIndex={-1} onClick={() => pressButton(button)}>
          <Icon name="check" /><span>{button.label}</span>{button.key && <kbd aria-hidden="true">{button.key}</kbd>}
        </button>,
      ])}
    </div>
  </>;
}

function AllTabs({ frame, press }: { frame: ToPage['frame']; press: (id: string) => void }) {
  const trigger = useRef<HTMLButtonElement>(null), menu = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const button = trigger.current!, list = menu.current!;
    const remove = putMenuOn(button, list, { line: 'end' });
    return () => {
      const focused = button === document.activeElement || list.contains(document.activeElement);
      remove();
      if (focused) button.parentElement?.querySelector<HTMLElement>('[role=tab][aria-selected=true]')?.focus();
    };
  }, []);
  return <>
    <button className="button pane-all" data-kind="icon" aria-label="All tabs" ref={trigger}><Icon name="chevron-down" /></button>
    <div className="menu" role="menu" aria-label="All tabs" ref={menu}>
      {frame.tabs.map(({ id, title }) => <button key={id} role="menuitemradio" aria-checked={id === frame.open?.tab}
        tabIndex={-1} onClick={() => press(id)}>
        <Icon name="check" /><span dir="auto">{title}</span>
      </button>)}
    </div>
  </>;
}

function Tabs({ frame, region }: { frame: ToPage['frame']; region?: Widths['pane'] }) {
  const { open, tabs } = frame;
  const row = useRef<HTMLDivElement>(null);
  const [more, setMore] = useState(false);
  useLayoutEffect(() => {
    const el = row.current!;
    const strip = el.querySelector<HTMLElement>('.tabs')!;
    const measure = () => {
      // Try the normal spacing first, even after a resize from a narrower pane. The menu button only
      // takes room after measuring. A long list must never push Move out of the pane.
      el.removeAttribute('data-spacing');
      for (const spacing of ['tight', 'compact', 'overflow']) {
        if (strip.scrollWidth <= strip.clientWidth) break;
        el.dataset.spacing = spacing;
      }
      const overflow = el.dataset.spacing === 'overflow';
      if (overflow) {
        // The strip still holds all the real tabs, so arrows and Home/End keep their usual focus order.
        const selected = strip.querySelector<HTMLElement>('[aria-selected=true]')!;
        if (strip.contains(document.activeElement) && document.activeElement !== selected) selected.focus();
        strip.scrollLeft = selected.getBoundingClientRect().left - strip.firstElementChild!.getBoundingClientRect().left;
      }
      setMore(overflow && tabs.length > 1);
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(el, { box: 'border-box' });
    return () => observer.disconnect();
  }, [frame, region, more]);
  // The window alone moves the mark, with its next frame. Until then a press on the open tab takes back the one before it.
  const asked = useRef(false);
  useLayoutEffect(() => { asked.current = false; }, [frame]);
  const press = (tab: string) => {
    if (!open || (tab === open.tab && !asked.current)) return;
    asked.current = true;
    post('open', { project: open.project, page: '', tab });
  };
  const move = (event: KeyboardEvent<HTMLElement>) => {
    if (event.altKey || event.ctrlKey || event.metaKey) return;
    const { children } = event.currentTarget, last = tabs.length - 1, at = [...children].indexOf(event.target as Element);
    const before = at > 0 ? at - 1 : last, after = at < last ? at + 1 : 0;
    const to = { Home: 0, End: last, ArrowLeft: before, ArrowUp: before, ArrowRight: after, ArrowDown: after }[event.key];
    if (to === undefined) return;
    event.preventDefault();
    (children[to] as HTMLElement).focus();
    press(tabs[to].id);
  };
  return <div className="pane-tabs" ref={row}>
    <div className="tabs" role="tablist" aria-label="Side pane" onKeyDown={move}>
      {tabs.map(({ id, title }) => <button className="button" data-kind="plain" role="tab" key={id}
        aria-selected={id === open?.tab} tabIndex={id === open?.tab ? 0 : -1} onClick={() => press(id)}><span className="fade" dir="auto">{title}</span></button>)}
    </div>
    {more && <AllTabs frame={frame} press={press} />}
    {frame.move && region && <Move key={String(region.width > 0)} buttons={frame.move} region={region} />}
  </div>;
}

function Panel({ pane, parts, visible, frame, region, findings, facts }: Shown) {
  if (!pane && !parts.length && !frame?.open?.tab) return null;
  const tab = frame?.tabs.find(t => t.id === frame.open?.tab);
  // Another tab has a body of its own. This one only hides, so the user's place in the drawing is there on the way back.
  const list = findings && frame?.tabs.find(t => t.id === findings.tab);
  const active = list && list === tab && findings?.project === frame?.open?.project;
  const display = facts && facts.tab === tab?.id && facts.project === frame?.open?.project;
  const shown = !active && !display && visible && (!frame || !pane || pane.tab === tab?.id);
  return <>
    {frame && tab && <Tabs frame={frame} region={region} />}
    <div className="pane-content" role={tab ? 'tabpanel' : undefined} aria-label={tab?.title}
      data-alone={(!pane && !frame) || undefined} hidden={!shown}>
      <Drawings visible={shown} pane={pane} parts={parts} open={frame?.open} normal={!!region?.width && !region.expanded} />
    </div>
    {facts && <Facts data={facts} name={tab?.title} hidden={!display} />}
    {findings && list && <Findings key={JSON.stringify([findings.project, findings.tab])}
      data={findings} title={list.title} hidden={!active} />}
  </>;
}

export const [SidePane, showSide] = place<Shown>({ pane: null, parts: [], visible: false }, Panel);

let current: ToPage['frame']['open'] = null;
export function showPane(change: Partial<Shown>) {
  const open = change.frame?.open;
  if (open !== undefined && (open?.project !== current?.project || open?.page !== current?.page)) {
    current = open;
    leaveRecord(open);
    showBody({ open });
  }
  showSide(change);
}

// The gallery sends just a sheet or the words that take its place.
let alone = true;
export function showingBody() {
  if (alone) showPane({ visible: false });
}
on('findings', findings => showPane({ findings: { ...findings } }));
on('facts', facts => showPane({ facts }));

on('pane', pane => {
  if (pane.room === 'page') {
    showingBody();
    // The host sends an empty view before the next page's tables.
    return pane.view ? showBody({ words: '', tables: null, pane }) : showBody({ pane: null, parts: [] });
  }
  alone = false;
  showPane({ pane, visible: true });
});
on('drawing', ({ room, parts }) => {
  if (room === 'page') return showBody({ parts });
  if (alone) showBody({ words: '', tables: null });
  showPane({ parts, visible: true });
});
