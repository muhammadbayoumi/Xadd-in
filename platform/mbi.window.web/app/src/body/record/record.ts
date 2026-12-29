import { post, type ToPage } from '../../host';
import type { More, RecordRow } from '../messages';
import { received } from '../table/edits';

type Data = { row: number; columns: string[]; cells: Map<string, More & { text: string }> };
type State = { record: ToPage['record']; topic: string; data?: Data; chosen?: string; focus: number };
let current: State | null = null;
const listeners = new Set<() => void>();

export const record = () => current;

export function onRecord(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

function show(next: State | null) {
  current = next;
  for (const listener of listeners) listener();
}

/** Another page is open: its next record opens the topic that the window names. */
export function leaveRecord(open: ToPage['frame']['open']) {
  const of = current?.record.of;
  if (of && (open?.project !== of.project || open.page !== of.page)) show(null);
}

export function takeRecord(record: ToPage['record']) {
  const same = current?.record.page === record.page && current.record.id === record.id ? current : null;
  const previous = same?.topic ?? null;
  const topic = previous !== null && record.topics.some(t => t.id === previous) ? previous : record.opening;
  show({ record, topic, data: same?.data, chosen: topic === previous ? same?.chosen : undefined, focus: same?.focus ?? 0 });
}

function change(topic: string) {
  if (!current || current.topic === topic || !current.record.topics.some(t => t.id === topic)) return;
  const { record } = current;
  show({ ...current, topic, chosen: undefined });
  return record;
}

export function open(id: string) {
  const record = change(id);
  if (record) post('topic', { page: record.page, table: record.id, topic: id });
}

export function takeTopic({ page, topic }: ToPage['topic']) {
  if (current?.record.page === page) change(topic);
}

const matches = (column: string) => (row: RecordRow) => row.column === column || row.unitColumn === column;

export function recordTable(table: ToPage['table']) {
  if (current && current.record.page !== table.page) leaveRecord(null);
  if (!current || current.record.id !== table.id || table.rows.length !== 1) return false;
  received(table.last, table.lowest);
  const row = table.rows[0], columns = table.head.columns.map(c => c.name);
  const cells: Data['cells'] = new Map(columns.map((name, at) => [name, { text: row.texts[at] }]));
  for (const more of row.more ?? []) cells.set(columns[more.at], { ...more, text: row.texts[more.at] });
  const { topic: id } = current;
  const topic = current.record.topics.find(t => t.id === id);
  const chosen = current.chosen ?? topic?.rows?.find(matches(table.cursor?.column ?? ''))?.id;
  show({ ...current, chosen, data: { row: row.id, columns, cells } });
  return true;
}

export function recordCells(message: ToPage['rows' | 'answer']) {
  if (!current?.data || current.record.id !== message.id) return false;
  const { data } = current, cells = new Map(data.cells);
  for (const cell of message.cells) if (cell.row === data.row) cells.set(data.columns[cell.at], cell);
  show({ ...current, data: { ...data, cells } });
  return true;
}

export function choose(row: RecordRow) {
  if (!current?.data) return;
  const { record, data } = current;
  show({ ...current, chosen: row.id, focus: current.focus + 1 });
  post('select', { page: record.page, table: record.id, row: data.row, column: row.column ?? '', here: true });
}

export function recordGo(place: ToPage['go']) {
  if (!current?.data || current.record.page !== place.page || current.record.id !== place.table) return false;
  if (place.column) {
    const topic = current.record.topics.find(t => t.rows?.some(matches(place.column)));
    const row = topic?.rows?.find(matches(place.column));
    if (!topic || !row) return true;
    open(topic.id);
    choose(row);
  } else show({ ...current, focus: current.focus + 1 });
  return true;
}
