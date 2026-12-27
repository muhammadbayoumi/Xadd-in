import { useLayoutEffect, useRef } from 'react';
import { smallControls } from '../controls/small-controls.js';
import { putMenuOn } from '../controls/menu.js';
import { pressButton } from '../frame/press';
import type { FrameButton, Widths } from '../frame/messages';
import { Icon } from '../Icon';
import { on, post } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import { show as showBody } from '../body/PageBody';
import { Drawings } from './Drawings';
import './pane.css';

interface Shown {
  frame?: ToPage['frame'];
  region?: Widths['pane'];
  pane: ToPage['pane'] | null;
  parts: ToPage['drawing']['parts'];
  visible: boolean;
}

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
  const tabs = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const root = tabs.current!, undo = smallControls(root);
    const open = ({ target }: Event) => {
      if (frame.open && target instanceof HTMLButtonElement && target.value !== frame.open.tab)
        post('open', { project: frame.open.project, page: '', tab: target.value });
    };
    root.addEventListener('change', open);
    return () => { undo(); root.removeEventListener('change', open); };
  }, [frame]);
  return <div className="pane-tabs">
    <div ref={tabs} className="tabs" role="tablist" aria-label="Side pane">
      {frame.tabs.map(({ id, title }) => <button className="button" data-kind="plain" role="tab" value={id}
        key={id} aria-selected={id === frame.open?.tab}><span className="fade" dir="auto">{title}</span></button>)}
    </div>
    {frame.move && region && <Move buttons={frame.move} region={region} />}
  </div>;
}

function Panel({ pane, parts, visible, frame, region }: Shown) {
  if (!pane && !parts.length && !frame?.open?.tab) return null;
  const key = JSON.stringify([pane?.tab, pane?.view, pane?.choice?.chosen, pane && parts.map(part => part.caption)]);
  const tab = frame?.tabs.find(t => t.id === frame.open?.tab);
  // Another tab has a body of its own. This one only hides, so the user's place in the drawing is there on the way back.
  const shown = visible && (!frame || !pane || pane.tab === tab?.id);
  return <>
    {frame && tab && <Tabs frame={frame} region={region} />}
    <div className="pane-content" role={tab ? 'tabpanel' : undefined} aria-label={tab?.title}
      data-alone={(!pane && !frame) || undefined} hidden={!shown}>
      <Drawings visible={shown} identity={key} pane={pane} parts={parts} project={frame?.open?.project} />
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
