import type { RecordRow, RecordTopic } from '../messages';
import type { record } from './record';

type State = NonNullable<ReturnType<typeof record>>;
export const filtering = ({ query, changed }: State) => !!query.trim() || changed;

// Choice lines come separately from ordinary settings. Keep their visible text and
// their search terms separate so neither the current value nor the default matches.
export function rowsOf(topic: RecordTopic): RecordRow[] {
  return topic.choices?.items.map(item => ({
    id: item.id, name: item.title, control: 'words' as const, own: item.always === undefined && item.chosen !== item.usual,
    value: item.always ?? item.options[item.chosen], blank: item.options[item.usual] ?? '',
  })) ?? topic.rows ?? [];
}

export function results(state: State) {
  const terms = state.query.toLowerCase().split(/\s+/).filter(Boolean);
  const lists = new Map(state.data?.columns.map(column => [column.name, column.list]));
  return state.record.topics.flatMap(topic => {
    const rows = rowsOf(topic).filter((row, index) => {
      if (state.changed && !row.own && !state.held?.has(row.id)) return false;
      const item = topic.choices?.items[index];
      const fields = [topic.title, row.name, ...(lists.get(row.column ?? '') ?? []), ...(lists.get(row.unitColumn ?? '') ?? [])];
      if (item) fields.push(item.id, item.words, item.group);
      const text = fields.join(' ').toLowerCase();
      return terms.every(term => text.includes(term));
    });
    return rows.length ? [{ ...topic, rows }] : [];
  });
}
