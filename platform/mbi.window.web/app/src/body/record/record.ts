import { post, type ToPage } from '../../host';

type State = { record: ToPage['record']; topic: string };
let current: State | null = null;
const listeners = new Set<() => void>();

export const record = () => current;

export function onRecord(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

function show(next: State) {
  current = next;
  for (const listener of listeners) listener();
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
