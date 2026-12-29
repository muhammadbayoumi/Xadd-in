import { useLayoutEffect, useRef, type KeyboardEventHandler } from 'react';
import { Icon, Picture } from '../../Icon';
import { choose, filter, focusRow, open, type record } from './record';
import { filtering, results } from './filter';
import './topics.css';

interface Props {
  state: NonNullable<ReturnType<typeof record>>;
  product: string;
  title: string;
  back: () => void;
  move: KeyboardEventHandler<HTMLElement>;
  there: boolean;
  close?: (then?: () => void) => void;
}

export function TopicIndex({ state, product, title, back, move, there, close }: Props) {
  const { record, topic } = state;
  const active = filtering(state);
  const topics = active ? results(state) : record.topics;
  const nav = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    if (there) nav.current?.querySelector('[aria-current="page"]')?.scrollIntoView({ block: 'nearest' });
  }, [record.page, topic, there, active]);

  return <>
    <button className="nav-row topic-back" onClick={back}>
      <Icon name="arrow-left" /><span className="fade" dir="auto">Back to {product}</span>
    </button>
    <FindSetting state={state} compact={false} close={close} />
    <nav className="navigation topics" aria-label={title + ' topics'} onKeyDown={move} ref={nav}>
      {active && !topics.length && <div className="nav-heading">No matching topics</div>}
      {topics.map(({ id, group, title, icon, own, fault }, i) => {
        const count = own + (own === 1 ? ' project override' : ' project overrides');
        return <div key={id}>
          {topics[i - 1]?.group !== group && <div className="nav-heading" dir="auto">{group}</div>}
          <button className="nav-row" aria-current={!active && id === topic ? 'page' : undefined} onClick={() => { open(id); close?.(); }}>
            <Picture parts={icon} />
            <span className="fade" dir="auto">{title}</span>
            {own !== 0 && <span className="nav-count" role="img" data-tip={count} aria-label={count}>{own}</span>}
            {fault && <span className="topic-fault" role="img" aria-label="Has issues"><Icon name="triangle-alert" /></span>}
          </button>
        </div>;
      })}
    </nav>
  </>;
}

export function FindSetting({ state, compact, close }: Pick<Props, 'state' | 'close'> & { compact: boolean }) {
  const { query, changed } = state;
  return (
    <label className="input record-find" data-kind="quiet">
      <Icon name="search" />
      <input aria-label="Find a setting" placeholder="Find a setting" value={query} dir="auto"
        onChange={event => filter(event.target.value, changed)}
        onKeyDown={event => {
          if (event.nativeEvent.isComposing) return;
          if (event.key === 'Escape') {
            event.preventDefault();
            filter();
          } else if (event.key === 'Enter') {
            if (!filtering(state)) return;
            const first = results(state)[0], row = first?.rows[0];
            if (!row) return;
            event.preventDefault();
            open(first.id, row.id);
            choose(row);
            // The page behind the sidebar takes no focus until the sidebar is gone.
            close?.(focusRow);
          }
        }} />
      {!compact && <kbd aria-hidden="true">/</kbd>}
    </label>
  );
}
