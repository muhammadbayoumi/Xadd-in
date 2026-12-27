import { Fragment, useCallback, useLayoutEffect, useMemo, useRef } from 'react';
import type { KeyboardEvent } from 'react';
import { putChoiceOn } from '../controls/choice.js';
import { putMenuOn } from '../controls/menu.js';
import { pressButton } from '../frame/press';
import type { FrameButton, Widths } from '../frame/messages';
import { Icon } from '../Icon';
import { on, post } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import { show as showBody } from '../body/PageBody';
import { Drawings } from './Drawings';
import type { Choice } from './messages';
import './pane.css';
import '../looks/choice-row.css';

// The pane marks a press immediately. Over the tables the mark waits for the next frame.
export function ChoiceRow({ choice, choose, wait = false }: {
  choice: Choice; choose: (value: string) => void; wait?: boolean;
}) {
  const { label, items, chosen, line } = choice;
  const host = useRef<HTMLDivElement>(null), row = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null), list = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const group = row.current!;
    function mark() {
      for (const item of group.querySelectorAll('button')) {
        item.ariaChecked = String(item.value === chosen);
        item.tabIndex = item.value === chosen ? 0 : -1;
      }
    }
    mark();
    const detach = putChoiceOn(host.current!, group, button.current!, list.current!, value => {
      if (wait) mark();
      choose(value);
    });
    if (wait && group.contains(document.activeElement)) group.querySelector<HTMLButtonElement>('button[tabindex="0"]')?.focus();
    return detach;
  }, [choice, choose, wait]);
  const current = items.find(item => item.text === chosen);
  return <div className="choice-row">
    <div className="choice-items">
      {wait && <span className="choice-label">{label}</span>}
      <div className="pane-choice" ref={host}>
        <div className="choice" role="radiogroup" aria-label={label} ref={row}>
          {items.map(({ text, error }) => <button className="button" role="radio" key={text} value={text}
            aria-checked={text === chosen} data-tip={error ?? undefined} aria-description={error ?? undefined}>
            {error && <Icon name="triangle-alert" />}{text}
          </button>)}
        </div>
        <button ref={button} className="button dropdown" aria-label={label} data-tip={current?.error ?? undefined} hidden>
          {current?.error && <Icon name="triangle-alert" />}<span dir="auto">{current?.text}</span><Icon name="chevron-down" />
        </button>
        <div ref={list} className="list" aria-label={label} />
      </div>
    </div>
    {line.length > 0 && <div className="choice-line">
      {line.map(({ words, value, kind, says }, i) => <Fragment key={i}>
        {i > 0 && ' · '}{words}{value && <span data-kind={kind} data-tip={says ?? undefined}
          aria-description={says ?? undefined}>{value}{kind === 'inherited' && ' ↓'}</span>}
      </Fragment>)}
    </div>}
  </div>;
}

interface Shown {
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

function Tabs({ frame, region }: { frame: ToPage['frame']; region?: Widths['pane'] }) {
  const { open, tabs } = frame;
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
  return <div className="pane-tabs">
    <div className="tabs" role="tablist" aria-label="Side pane" onKeyDown={move}>
      {tabs.map(({ id, title }) => <button className="button" data-kind="plain" role="tab" key={id}
        aria-selected={id === open?.tab} tabIndex={id === open?.tab ? 0 : -1} onClick={() => press(id)}><span className="fade" dir="auto">{title}</span></button>)}
    </div>
    {frame.move && region && <Move key={String(region.width > 0)} buttons={frame.move} region={region} />}
  </div>;
}

function Panel({ pane, parts, visible, frame, region }: Shown) {
  const project = frame?.open?.project;
  const choose = useCallback((value: string) => {
    if (project && pane) post('choose', { project, tab: pane.tab, what: 'choice', value });
  }, [project, pane]);
  const drawing = useMemo(() => pane?.choice ? { ...pane, choice: null } : pane, [pane]);
  if (!pane && !parts.length && !frame?.open?.tab) return null;
  const key = JSON.stringify([pane?.tab, pane?.view, pane?.choice?.chosen, pane && parts.map(part => part.caption)]);
  const tab = frame?.tabs.find(t => t.id === frame.open?.tab);
  // Another tab has a body of its own. This one only hides, so the user's place in the drawing is there on the way back.
  const shown = visible && (!frame || !pane || pane.tab === tab?.id);
  return <>
    {frame && tab && <Tabs frame={frame} region={region} />}
    <div className="pane-content" role={tab ? 'tabpanel' : undefined} aria-label={tab?.title}
      data-alone={(!pane && !frame) || undefined} hidden={!shown}>
      {pane?.choice && <ChoiceRow choice={pane.choice} choose={choose} />}
      <Drawings visible={shown} identity={key} pane={drawing} parts={parts} project={project} />
    </div>
  </>;
}

export const [SidePane, showPane] = place<Shown>({ pane: null, parts: [], visible: false }, Panel);

// The gallery sends just a sheet or the words that take its place.
let alone = true;
export function showingBody() {
  if (alone) showPane({ visible: false });
}
on('pane', pane => {
  alone = false;
  showPane({ pane, visible: true });
});
on('drawing', ({ parts }) => {
  if (alone) showBody({ words: '', tables: null });
  showPane({ parts, visible: true });
});
