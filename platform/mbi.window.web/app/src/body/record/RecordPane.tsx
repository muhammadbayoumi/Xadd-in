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

function Pane({ state }: { state: ReturnType<typeof record> }) {
  const root = useRef<HTMLDivElement>(null);
  const topic = state?.record.topics.find(t => t.id === state.topic);
  const groups = state && filtering(state) ? results(state) : undefined;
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
    const measure = () => {
      const height = title.offsetHeight, labels = heads?.offsetHeight ?? 0;
      // Keep room for the heading, column labels and a page of rows.
      const pin = window.innerHeight > 540 && pane.clientHeight >= height + labels + 4 * 61;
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
  }, [topic?.id, state?.group, !!rows.length, !state?.data, state?.query, state?.changed]);

  useLayoutEffect(() => {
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
    <div className="record" ref={root}>
      <header><h2 dir="auto">{heading}</h2>
        <div>
          {!readOnly && (['undo', 'redo'] as const).map(action => <button key={action} className="button" data-kind="icon"
            aria-label={action === 'undo' ? 'Undo' : 'Redo'} disabled={!record[action]} aria-disabled={!record[action]}
            onClick={() => post(action, { page: record.page, project: record.of.project, edit: nextEdit() })}>
            <Icon name={action + '-2'} />
          </button>)}
          <button className="button" aria-pressed={changed} onClick={() => filter(query, !changed)}>
            <Icon name="list-filter" />{changed ? 'Show all' : 'Changed'}
          </button>
        </div>
      </header>
      {readOnly && <div className="record-lock"><Icon name="lock" />{readOnly}</div>}
      {!groups && topic.choices && <ChoiceGroups choices={topic.choices} group={state.group} />}
      {rows.length ? <RecordRows choices={choices} rows={rows} groups={groups}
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
