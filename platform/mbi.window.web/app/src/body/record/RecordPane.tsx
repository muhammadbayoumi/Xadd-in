import { useLayoutEffect, useRef } from 'react';
import { place } from '../../place';
import { filter, focusControl, onRecord, record } from './record';
import { filtering, results, rowsOf } from './filter';
import { Icon } from '../../Icon';
import { showTopics, TopicRow } from '../../frame/Sidebar';
import { post } from '../../host';
import { nextEdit } from '../table/edits';
import { RecordRows } from './RecordRows';
import './record.css';
import { ChoiceGroups } from './ChoiceRows';
import { CoverDetail } from './CoverDetail';
import { LapDetail } from './LapDetail';
import { HeadDetail } from './HeadDetail';

function Pane({ state }: { state: ReturnType<typeof record> }) {
  const root = useRef<HTMLDivElement>(null);
  const topic = state?.record.topics.find(t => t.id === state.topic);
  const groups = state && filtering(state) ? results(state) : undefined;
  const cover = !groups && topic?.rows?.length === 4 && topic.rows.every(row => row.column) ? topic.cover : undefined;
  const laps = !groups && topic?.rows?.length === 5 && topic.rows[4].control === 'words' ? topic.laps : undefined;
  const head = !groups && topic?.rows?.length === 5 && topic.rows[0].unitColumn ? topic.head : undefined;
  const guide = cover ?? laps ?? head;
  const rows = groups ? groups.flatMap(group => group.rows) : topic ? rowsOf(topic, state?.group) : [];
  useLayoutEffect(() => {
    function shortcut(event: KeyboardEvent) {
      if (!root.current || event.key !== '/' || event.ctrlKey || event.altKey || event.metaKey ||
          event.defaultPrevented || event.isComposing || document.querySelector('dialog[open]')) return;
      const target = event.target;
      if (target instanceof HTMLElement && (target.isContentEditable || target.closest('input, textarea, [role=textbox], .table-card'))) return;
      showTopics();
      const field = document.querySelector<HTMLInputElement>('.topic-row input, .side:not([hidden]) .record-find input');
      if (field) {
        event.preventDefault();
        field.focus();
      }
    }
    document.addEventListener('keydown', shortcut);
    return () => document.removeEventListener('keydown', shortcut);
  }, []);
  useLayoutEffect(() => {
    const pane = root.current;
    if (!pane) return;
    pane.scrollTop = 0;
    const title = pane.querySelector('header')!, heads = pane.querySelector('thead');
    const detail = pane.querySelector<HTMLElement>('.cover-detail');
    const frame = detail?.closest('.frame');
    frame?.setAttribute('data-illustrated-settings', '');
    const measure = () => {
      const height = title.offsetHeight, labels = heads?.offsetHeight ?? 0;
      const diagram = detail?.offsetHeight ?? 0;
      // Keep room for the heading, column labels and a page of rows.
      const pin = window.innerHeight > 540 && pane.clientHeight >= height + labels + diagram + (detail ? 110 : 4 * 61);
      const pinDetail = !!detail && pane.clientHeight >= diagram + labels + 110;
      const pinned = (pin ? height : 0) + (pinDetail ? diagram : 0);
      pane.toggleAttribute('data-pinned', pin);
      if (detail) {
        detail.toggleAttribute('data-sticky', pinDetail);
        detail.style.top = (pin ? height : 0) + 'px';
      }
      pane.style.setProperty('--pinned', pinned + 'px');
      pane.style.scrollPaddingTop = (pinned + labels) + 'px';
    };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(pane);
    observer.observe(title);
    if (detail) observer.observe(detail);
    if (heads) observer.observe(heads);
    return () => {
      observer.disconnect();
      frame?.removeAttribute('data-illustrated-settings');
    };
  }, [topic?.id, state?.group, !!rows.length, !!guide, !state?.data, state?.query, state?.changed]);

  useLayoutEffect(() => {
    // Leave the diagram in view on entry. An explicit move still selects its field.
    if (guide && !state?.focus) return;
    const row = root.current?.querySelector<HTMLElement>('tr[aria-current=true]');
    const controls = row?.querySelectorAll<HTMLElement>('.record-value input, .record-value textarea, .record-value button');
    const field = controls?.[state?.column && row?.dataset.unit === state.column ? 1 : 0];
    if (row) focusControl(field ?? row);
    if (field instanceof HTMLInputElement) field.select();
    if (state?.focus || !topic?.choices) row?.scrollIntoView({ block: 'nearest' });
  }, [state?.focus]);

  if (state?.none) return <div className="empty" role="status"><p dir="auto">{state.none}</p></div>;
  if (!state?.data || !topic) return null;
  const { readOnly } = state.data;
  const { query, changed, record } = state;
  const choices = groups ? groups.find(group => group.choices)?.choices : topic.choices;
  const heading = query.trim() ? 'Search results' : changed ? 'Project changes' : topic.title;
  return <>
    <TopicRow />
    <div className="record" ref={root} data-illustrated={guide ? true : undefined}
      data-cover={cover ? true : undefined} data-laps={laps ? true : undefined} data-head={head ? true : undefined}>
      <header><h2 dir="auto" tabIndex={guide ? -1 : undefined}>{heading}</h2>
        <div>
          {!readOnly && (['undo', 'redo'] as const).map(action => <button key={action} className="button" data-kind="icon"
            aria-label={action === 'undo' ? 'Undo' : 'Redo'} disabled={!record[action]} aria-disabled={!record[action]}
            onClick={() => post(action, { page: record.page, project: record.of.project, edit: nextEdit() })}>
            <Icon name={action + '-2'} />
          </button>)}
          <button className="button" data-kind={guide ? 'quiet' : undefined} aria-pressed={changed} onClick={() => filter(query, !changed)}>
            <Icon name="list-filter" />{changed ? 'Show all' : 'Changed'}
          </button>
        </div>
      </header>
      {cover && topic.rows && <CoverDetail cover={cover} rows={topic.rows} chosen={state.chosen}
        cells={state.data.cells} draft={readOnly ? undefined : state.data.draft} />}
      {laps && topic.rows && <LapDetail laps={laps} rows={topic.rows} chosen={state.chosen}
        cells={state.data.cells} draft={readOnly ? undefined : state.data.draft} />}
      {head && topic.rows && <HeadDetail head={head} rows={topic.rows} chosen={state.chosen}
        cells={state.data.cells} draft={readOnly ? undefined : state.data.draft} />}
      {readOnly && <div className="record-lock"><Icon name="lock" />{readOnly}</div>}
      {!groups && topic.choices && <ChoiceGroups choices={topic.choices} group={state.group} />}
      {rows.length ? <RecordRows cover={cover} laps={laps} head={head} choices={choices} rows={rows} groups={groups}
        locked={!!readOnly} cells={state.data.cells} chosen={state.chosen} /> :
        groups && <div className="empty">
          <h2>No matching settings</h2>
          {changed && <p>Showing changed values.</p>}
          {!!query.trim() && <p>No results for “{query}”.</p>}
          <button className="button" onClick={() => filter()}>Show all settings</button>
        </div>}
    </div>
  </>;
}

const [RecordPane, showRecord] = place({ state: record() }, Pane);
export { RecordPane };
onRecord(() => showRecord({ state: record() }));
