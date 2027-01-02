import type { RecordChoices, RecordRow, RecordTopic } from '../messages';
import type { record } from './record';

type State = NonNullable<ReturnType<typeof record>>;
export const filtering = ({ query, changed }: State) => !!query.trim() || changed;

export type Choice = {
  control: 'choice'; topic: string; id: string; item: RecordChoices['items'][number];
  own: boolean; column?: never; unitColumn?: never; usual: string;
};
export type Row = RecordRow | Choice;

export function rowsOf(topic: RecordTopic, group?: string): Row[] {
  const choices = topic.choices;
  if (!choices) return topic.rows ?? [];
  return choices.items.filter(item => !group || item.group === group).map(item => ({
    control: 'choice', topic: topic.id, id: item.id, item, usual: choices.usual,
    own: item.always === undefined && item.chosen !== item.usual,
  }));
}

export function results(state: State) {
  const terms = state.query.toLowerCase().split(/\s+/).filter(Boolean);
  const lists = new Map(state.data?.columns.map(column => [column.name, column.list]));
  const query = terms.join(' ');
  // An exact setting name takes precedence over a mention in another topic's text.
  // Keep the host's order for partial matches and for the unfiltered list of changes.
  const exact = (row: Row) => row.control !== 'choice' && row.name.toLowerCase() === query;
  const matches = state.record.topics.flatMap(topic => {
    const rows = rowsOf(topic).filter(row => {
      if (state.changed && !row.own && !state.held?.has(row.id)) return false;
      const fields = row.control === 'choice'
        ? [row.item.title, row.id, row.item.words, row.item.group]
        : [row.name, ...(lists.get(row.column ?? '') ?? []), ...(lists.get(row.unitColumn ?? '') ?? [])];
      const text = [topic.title, ...fields].join(' ').toLowerCase();
      return terms.every(term => text.includes(term));
    });
    const first = query ? rows.findIndex(exact) : -1;
    if (first > 0) rows.unshift(...rows.splice(first, 1));
    return rows.length ? [{ ...topic, rows }] : [];
  });
  return query ? matches.sort((a, b) => Number(exact(b.rows[0])) - Number(exact(a.rows[0]))) : matches;
}
