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
  const rows = next?.data && next.record.topics.find(t => t.id === next.topic)?.rows;
  // A topic opens on its first row, and Help follows the marked row.
  const first = rows?.some(row => row.id === next!.chosen) ? undefined : rows?.[0];
  current = next && first ? { ...next, chosen: first.id } : next;
  if (first) tell(first, false);
  for (const listener of listeners) listener();
}

function tell(row: RecordRow, here: boolean) {
  const { record, data } = current!;
  post('select', { page: record.page, table: record.id, row: data!.row, column: row.column ?? '', here });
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

function change(topic: string, chosen?: string, asked = false) {
  if (!current || current.topic === topic || !current.record.topics.some(t => t.id === topic)) return;
  const { record } = current;
  if (asked) post('topic', { page: record.page, table: record.id, topic });
  show({ ...current, topic, chosen });
}

export function open(id: string, chosen?: string) { change(id, chosen, true); }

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
  show({ ...current, chosen: row.id, focus: current.focus + 1 });
  tell(row, true);
}

export function recordGo(place: ToPage['go']) {
  if (!current?.data || current.record.page !== place.page || current.record.id !== place.table) return false;
  if (place.column) {
    const topic = current.record.topics.find(t => t.rows?.some(matches(place.column)));
    const row = topic?.rows?.find(matches(place.column));
    if (!topic || !row) return true;
    open(topic.id, row.id);
    choose(row);
  } else show({ ...current, focus: current.focus + 1 });
  return true;
}
