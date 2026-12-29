import { useEffectEvent, useLayoutEffect, useRef } from 'react';
import { putDropDownOn } from '../../controls/dropdown.js';
import { Icon } from '../../Icon';
import { filtering, results } from './filter';
import { open, type record } from './record';
import { FindSetting } from './TopicIndex';

type State = NonNullable<ReturnType<typeof record>>;
type Props = { state: State; product: string; title: string; pages: boolean; back: () => void; topics: () => void };

function TopicList({ state, title }: Pick<Props, 'state' | 'title'>) {
  const button = useRef<HTMLButtonElement>(null), popup = useRef<HTMLDivElement>(null);
  const active = filtering(state);
  const topics = active ? results(state) : state.record.topics;
  const labels = topics.map(t => t.title + (t.own ? ' · ' + t.own : '') + (t.fault ? ' ⚠' : ''));
  const current = active ? -1 : topics.findIndex(t => t.id === state.topic);
  const texts = topics.map((t, i) => t.group ? t.group + ' / ' + labels[i] : labels[i]);
  const read = useEffectEvent(() => ({ texts, value: texts[current] ?? '' }));
  const pick = useEffectEvent((index: number) => open(topics[index].id));
  useLayoutEffect(() => putDropDownOn(button.current!, popup.current!, {
    read: () => read(), choose: (_, index) => pick(index),
    words: { search: 'Search', none: 'No matches', left: count => String(count) },
  }), []);
  const name = title + ' topics';
  return <>
    <button ref={button} className="button dropdown" aria-label={name} disabled={!topics.length}>
      <span dir="auto">{active ? topics.length ? 'Matching topics' : 'No results' : labels[current]}</span>
      <Icon name="chevron-down" />
    </button>
    <div className="list" ref={popup} aria-label={name} />
  </>;
}

export function Compact({ state, product, title, pages, back, topics }: Props) {
  const label = 'Back to ' + product;
  return <div className="topic-row">
    {pages ? <button className="button" onClick={topics}>{title}<Icon name="chevron-right" /></button> : <>
      <button className="button" data-kind="icon" aria-label={label} data-tip={label} onClick={back}>
        <Icon name="arrow-left" />
      </button>
      <FindSetting state={state} compact />
      <TopicList state={state} title={title} />
    </>}
  </div>;
}
