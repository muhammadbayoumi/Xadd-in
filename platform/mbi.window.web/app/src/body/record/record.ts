import { post, type ToPage } from '../../host';

type State = { record: ToPage['record']; topic: string };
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
  const previous = current?.record.page === record.page ? current.topic : null;
  const topic = previous !== null && record.topics.some(t => t.id === previous) ? previous : record.opening;
  show({ record, topic });
}

function change(topic: string) {
  if (!current || current.topic === topic || !current.record.topics.some(t => t.id === topic)) return;
  const { record } = current;
  show({ record, topic });
  return record;
}

export function open(id: string) {
  const record = change(id);
  if (record) post('topic', { page: record.page, table: record.id, topic: id });
}

export function takeTopic({ page, topic }: ToPage['topic']) {
  if (current?.record.page === page) change(topic);
}
