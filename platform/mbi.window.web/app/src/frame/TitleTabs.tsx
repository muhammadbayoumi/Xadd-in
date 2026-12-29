import { useLayoutEffect, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';
import { putMenuOn } from '../controls/menu.js';
import { post } from '../host';
import { Icon } from '../Icon';
import { dropTab } from '../pane/detach';
import { useTabDrag } from '../pane/tabDrag';
import type { FrameToPage } from './messages';

interface Tabs {
  project: string;
  items: NonNullable<FrameToPage['frame']['pinned']>;
  active: string | null;
}

function Overflow({ items, active }: Pick<Tabs, 'items' | 'active'>) {
  const trigger = useRef<HTMLButtonElement>(null), menu = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => putMenuOn(trigger.current!, menu.current!, { line: 'end' }), []);
  return <>
    <button className="button title-overflow" data-kind="icon" ref={trigger} aria-label="All title bar tabs"><Icon name="chevron-down" /></button>
    <div className="menu" ref={menu} role="menu" aria-label="All title bar tabs">
      {items.map(({ id, title }) => <button key={id} role="menuitemradio" aria-checked={id === active} tabIndex={-1}
        onClick={() => dropTab(id)}><Icon name="check" /><span dir="auto">{title}</span></button>)}
    </div>
  </>;
}

// Measuring the top row temporarily unfolds its buttons. Even at the same final size, the browser can have
// clamped the scroll position while the strip was narrower. Keep the return button in view too.
export function alignTitleTabs(row: HTMLElement | null) {
  if (!row) return;
  const tab = row.querySelector('[data-current]') ?? row.firstElementChild;
  if (!tab) return;
  const bounds = row.getBoundingClientRect(), item = tab.getBoundingClientRect();
  if (item.left < bounds.left) row.scrollLeft += item.left - bounds.left;
  else if (item.right > bounds.right) row.scrollLeft += item.right - bounds.right;
}

export function TitleTabs({ project, items, active }: Tabs) {
  const host = useRef<HTMLDivElement>(null), strip = useRef<HTMLDivElement>(null);
  const [overflow, setOverflow] = useState(false);
  const drag = useTabDrag(project);
  const selected = items.findIndex(item => item.id === active);
  useLayoutEffect(() => {
    const row = strip.current!, box = host.current!;
    // Measure against the space before the overflow button takes its share.
    const measure = () => {
      setOverflow(row.scrollWidth > box.clientWidth && items.length > 1);
      alignTitleTabs(row);
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(row);
    return () => observer.disconnect();
  }, [items, selected]);

  const back = (tab: string) => post('pin', { project, tab, action: 'return' });
  function key(event: KeyboardEvent<HTMLButtonElement>, index: number) {
    if (event.altKey || event.metaKey || event.ctrlKey || event.shiftKey) return;
    if (event.key === 'Delete') {
      event.preventDefault();
      if (!event.repeat) back(items[index].id);
      return;
    }
    const count = items.length;
    const to = { Home: 0, End: count - 1, ArrowLeft: (index + count - 1) % count, ArrowRight: (index + 1) % count }[event.key];
    if (to === undefined) return;
    event.preventDefault();
    strip.current!.children[to].querySelector<HTMLButtonElement>('[role=tab]')!.focus();
    dropTab(items[to].id);
  }

  return <div className="title-tabs" ref={host}>
    <div className="title-strip" role="tablist" aria-label="Title bar tabs" ref={strip}>
      {items.map(({ id, title }, index) => <div className="title-tab" role="presentation" key={id} data-current={id === active || undefined}>
        <button role="tab" aria-selected={id === active} tabIndex={index === Math.max(0, selected) ? 0 : -1}
          aria-keyshortcuts="Delete" aria-description="Delete returns this tab to the side pane" {...drag(id)}
          onKeyDown={event => key(event, index)} onClick={() => dropTab(id)}>
          <Icon name="layers-2" /><span className="cut" dir="auto">{title}</span>
        </button>
        <button className="title-return" tabIndex={-1} aria-label={`Return ${title} to side pane`} onClick={() => back(id)}><Icon name="x" /></button>
      </div>)}
    </div>
    {overflow && <Overflow items={items} active={active} />}
  </div>;
}
