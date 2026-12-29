import { useLayoutEffect, useRef, type KeyboardEventHandler } from 'react';
import { Icon, Picture } from '../../Icon';
import { choose, filter, open, type record } from './record';
import { filtering, results } from './filter';
import './topics.css';

interface Props {
  state: NonNullable<ReturnType<typeof record>>;
  product: string;
  title: string;
  back: () => void;
  move: KeyboardEventHandler<HTMLElement>;
  there: boolean;
}

export function TopicIndex({ state, product, title, back, move, there }: Props) {
  const { record, topic, query, changed } = state;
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
            const first = topics[0], row = first?.rows?.[0];
            if (!active || !row) return;
            event.preventDefault();
            open(first.id, row.id);
            choose(row);
          }
        }} />
      <kbd aria-hidden="true">/</kbd>
    </label>
    <nav className="navigation topics" aria-label={title + ' topics'} onKeyDown={move} ref={nav}>
      {active && !topics.length && <div className="nav-heading">No matching topics</div>}
      {topics.map(({ id, group, title, icon, own, fault }, i) => {
        const count = own + (own === 1 ? ' project override' : ' project overrides');
        return <div key={id}>
          {topics[i - 1]?.group !== group && <div className="nav-heading" dir="auto">{group}</div>}
          <button className="nav-row" aria-current={!active && id === topic ? 'page' : undefined} onClick={() => open(id)}>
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
