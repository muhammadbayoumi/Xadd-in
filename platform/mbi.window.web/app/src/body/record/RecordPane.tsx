import { useLayoutEffect, useRef } from 'react';
import { place } from '../../place';
import { onRecord, record } from './record';
import { RecordRows } from './RecordRows';
import './record.css';

function Pane({ state }: { state: ReturnType<typeof record> }) {
  const root = useRef<HTMLDivElement>(null);
  const topic = state?.record.topics.find(t => t.id === state.topic);
  useLayoutEffect(() => {
    const pane = root.current;
    if (!pane) return;
    pane.scrollTop = 0;
    const title = pane.querySelector('header')!, heads = pane.querySelector('thead');
    const measure = () => {
      const height = title.offsetHeight, labels = heads?.offsetHeight ?? 0;
      // Keep room for the heading, column labels and a page of rows.
      const pin = pane.clientHeight >= height + labels + 4 * 61;
      pane.toggleAttribute('data-pinned', pin);
      pane.style.setProperty('--pinned', (pin ? height : 0) + 'px');
      pane.style.scrollPaddingTop = ((pin ? height : 0) + labels) + 'px';
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(pane);
    observer.observe(title);
    if (heads) observer.observe(heads);
    return () => observer.disconnect();
  }, [topic?.id, !!topic?.rows?.length, !state?.data]);

  useLayoutEffect(() => {
    const row = root.current?.querySelector<HTMLElement>('tr[tabindex="0"]');
    row?.focus({ preventScroll: true });
    row?.scrollIntoView({ block: 'nearest' });
  }, [state?.focus]);

  if (!state?.data || !topic) return null;
  return <div className="record" ref={root}>
    <header><h2 dir="auto">{topic.title}</h2></header>
    {!!topic.rows?.length && <RecordRows rows={topic.rows} cells={state.data.cells} chosen={state.chosen} />}
  </div>;
}

const [RecordPane, showRecord] = place({ state: record() }, Pane);
export { RecordPane };
onRecord(() => showRecord({ state: record() }));
