import { useLayoutEffect, useRef, type KeyboardEventHandler } from 'react';
import { Icon, Picture } from '../../Icon';
import { open, type record } from './record';
import './topics.css';

interface Props {
  state: NonNullable<ReturnType<typeof record>>;
  product: string;
  title: string;
  back: () => void;
  move: KeyboardEventHandler<HTMLElement>;
  there: boolean;
}

export function TopicIndex({ state: { record, topic }, product, title, back, move, there }: Props) {
  const nav = useRef<HTMLElement>(null);
  useLayoutEffect(() => {
    if (there) nav.current?.querySelector('[aria-current="page"]')?.scrollIntoView({ block: 'nearest' });
  }, [record.page, topic, there]);

  return <>
    <button className="nav-row topic-back" onClick={back}>
      <Icon name="arrow-left" /><span className="fade" dir="auto">Back to {product}</span>
    </button>
    <nav className="navigation topics" aria-label={title + ' topics'} onKeyDown={move} ref={nav}>
      {record.topics.map(({ id, group, title, icon, own, fault }, i) => {
        const count = own + (own === 1 ? ' project override' : ' project overrides');
        return <div key={id}>
          {record.topics[i - 1]?.group !== group && <div className="nav-heading" dir="auto">{group}</div>}
          <button className="nav-row" aria-current={id === topic ? 'page' : undefined} onClick={() => open(id)}>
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
