import { post, protocol, type ToPage } from '../../host';
import type { Column, More, RecordRow } from '../messages';
import { fits, nextEdit, received, Unanswered } from '../table/edits';
import { filtering, rowsOf, type Row, type Choice } from './filter';

type Draft = { column: string; before: string; text: string };
type Data = {
  readOnly?: string;
  switches: Map<string, { edit: number; option: number; waiting?: boolean; reason?: string }>;
  row: number; columns: Column[]; cells: Map<string, More & { text: string }>;
  pending: Unanswered; clearedUnits: Map<string, number>; draft?: Draft;
};
type State = {
  none?: string;
  record: ToPage['record']; topic: string; data?: Data; chosen?: string; focus: number; column?: string;
  group?: string; query: string; changed: boolean; held?: Set<string>;
};
let current: State | null = null;
const listeners = new Set<() => void>();

export const record = () => current;

export function onRecord(listener: () => void) {
  listeners.add(listener);
  return () => { listeners.delete(listener); };
}

function show(next: State | null) {
  const topic = next?.data && !filtering(next) && next.record.topics.find(t => t.id === next.topic);
  const rows = topic ? rowsOf(topic, next!.group) : undefined;
  // A topic opens on its first row, and Help follows the marked row.
  const first = rows?.some(row => row.id === next!.chosen) ? undefined : rows?.[0];
  current = next && first ? { ...next, chosen: first.id } : next;
  if (first) tell(first, false);
  for (const listener of listeners) listener();
}

function tell(row: Row, here: boolean, column = row.column, fault = false) {
  const { record, data } = current!;
  const field = column ?? (row.control === 'choice' ? record.topics.find(t => t.id === row.topic)?.choices?.column : row.id);
  post('select', { page: record.page, table: record.id, row: data!.row, column: field ?? '', here, fault: fault || undefined });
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
  show({ query: '', changed: false, focus: 0, ...same, record, topic, chosen: topic === previous ? same?.chosen : undefined });
}

export function filter(query = '', changed = false) {
  if (current) show({ ...current, query, changed, held: undefined });
}

export function release(id: string) {
  if (current?.held?.delete(id)) show({ ...current });
}

/** The focus goes out of a row, which Changed then no longer keeps. */
export function leaveRow(event: React.FocusEvent<HTMLElement>, id: string) {
  const line = event.currentTarget;
  if (event.target === document.activeElement || line.contains(event.relatedTarget)) return;
  const leave = () => { if (!line.contains(document.activeElement)) release(id); };
  // The rows below move up when this one goes, so a press on one of them ends first.
  if (document.querySelector(':active')) addEventListener('pointerup', () => setTimeout(leave), { once: true });
  else leave();
}

function change(topic: string, chosen?: string, asked = false) {
  if (!current || (current.topic === topic && !filtering(current)) || !current.record.topics.some(t => t.id === topic)) return;
  confirmRecord();
  const { record } = current;
  if (asked && current.topic !== topic) post('topic', { page: record.page, table: record.id, topic });
  show({ ...current, topic, group: undefined, chosen, query: '', changed: false, held: undefined });
}

export function open(id: string, chosen?: string) { change(id, chosen, true); }

export function takeTopic({ page, topic }: ToPage['topic']) {
  if (current?.record.page === page) change(topic);
}

const matches = (column: string) => (row: RecordRow) => row.column === column || row.unitColumn === column;

export function recordTable(table: ToPage['table']) {
  if (current && current.record.page !== table.page) leaveRecord(null);
  if (!current || current.record.id !== table.id) return false;
  const { none, readOnly } = table.head;
  if (none) {
    show({ ...current, none, data: undefined, held: undefined });
    return true;
  }
  if (table.rows.length !== 1) return false;
  received(table.last, table.lowest);
  const row = table.rows[0], columns = table.head.columns;
  const cells: Data['cells'] = new Map(columns.map(({ name }, at) => [name, { text: row.texts[at] }]));
  for (const more of row.more ?? []) cells.set(columns[more.at].name, { ...more, text: row.texts[more.at] });
  const previous = current.data?.row === row.id ? current.data : undefined;
  const pending = previous?.pending ?? new Unanswered();
  pending.held(table.last);
  const clearedUnits = new Map(previous?.clearedUnits);
  for (const [unit, edit] of clearedUnits) if (edit <= table.last) clearedUnits.delete(unit);
  const switches = new Map(previous?.switches);
  for (const [key, change] of switches) if (change.edit <= table.last && !change.waiting) switches.delete(key);
  const data: Data = { readOnly, switches, row: row.id, columns, cells, pending, clearedUnits, draft: readOnly ? undefined : previous?.draft };
  if (!readOnly && !previous && table.draft?.row === row.id) {
    const column = columns[table.draft.at]?.name, cell = cells.get(column);
    if (cell) data.draft = { column, before: cell.open ?? cell.text, text: table.draft.text };
  }
  const { topic: id } = current;
  const topic = current.record.topics.find(t => t.id === id);
  const chosen = current.chosen ?? topic?.rows?.find(matches(table.cursor?.column ?? ''))?.id;
  show({ ...current, chosen, data, none: undefined });
  return true;
}

export function recordCells(message: ToPage['rows' | 'answer']) {
  if (!current?.data || current.record.id !== message.id) return false;
  const { data } = current, cells = new Map(data.cells);
  if ('edit' in message) {
    const entry = [...data.switches].find(([, change]) => change.edit === message.edit);
    if (entry) {
      const [key, change] = entry;
      const fault = message.cells.find(cell => cell.row === data.row && cell.state === 'refused');
      if (fault || message.state === 'refused') {
        data.switches.set(key, { ...change, waiting: false, reason: message.reason ?? fault?.reason ?? '' });
      } else if (message.state === 'waiting') {
        // Its write has not ended: another answer to this edit takes it or refuses it.
        data.switches.set(key, { ...change, waiting: true });
      } else {
        data.switches.delete(key);
        // The answer precedes the refreshed record. Keep the accepted option until then.
        const topics = current.record.topics.map(topic => {
          const choices = topic.choices;
          if (!choices) return topic;
          const items = choices.items.map(item => choiceKey(topic.id, item.id) === key ? { ...item, chosen: change.option } : item);
          return { ...topic, choices: { ...choices, items } };
        });
        current = { ...current, record: { ...current.record, topics } };
      }
    }
  }
  const done = 'edit' in message && data.pending.answered(message.edit);
  if ('edit' in message) {
    for (const [unit, edit] of data.clearedUnits) if (edit === message.edit) data.clearedUnits.delete(unit);
  }
  for (const cell of message.cells) if (cell.row === data.row) cells.set(data.columns[cell.at].name, cell);
  // A refusal can come on the answer alone, without a changed cell.
  if (done && 'edit' in message && message.state === 'refused' && message.reason) {
    const column = data.columns.find(c => done.cell === data.row + '/' + c.name);
    if (column) {
      const cell = cells.get(column.name);
      const held = cell?.held ?? cell?.open ?? cell?.text;
      cells.set(column.name, { text: done.text, state: 'refused', held, reason: message.reason });
    }
  }
  show({ ...current, data: { ...data, cells } });
  return true;
}

// A move already tells Help. Focusing the destination synchronously calls the field's onFocus too.
let moving = false;
export function focusControl(element: HTMLElement) {
  moving = true;
  try { element.focus({ preventScroll: true }); }
  finally { moving = false; }
}

export function choose(row: Row, focus = true, column = row.column, fault = false) {
  if (!current?.data || moving) return;
  show({ ...current, chosen: row.id, column, focus: current.focus + Number(focus),
    held: current.changed ? new Set(current.held).add(row.id) : undefined });
  tell(row, true, column, fault);
}

/** The keyboard goes to the row that is chosen. */
export function focusRow() {
  if (current) show({ ...current, focus: current.focus + 1 });
}

export function selectGroup(group?: string) {
  if (current) show({ ...current, group, chosen: undefined });
}

const choiceKey = (topic: string, line: string) => JSON.stringify([topic, line]);

export function choiceEdit(row: Choice) {
  return current?.data?.switches.get(choiceKey(row.topic, row.id));
}

export function switchChoice(row: Choice, option: number) {
  if (!current?.data || row.item.always !== undefined) return;
  const edit = nextEdit();
  current.data.switches.set(choiceKey(row.topic, row.id), { edit, option });
  post('switch', { ...address(), topic: row.topic, line: row.id, option, edit });
  show({ ...current });
}

export function recordCell(column: string) {
  const data = current!.data!;
  if (data.clearedUnits.has(column)) return { text: '' };
  const text = data.pending.text(data.row, column);
  return text === undefined ? data.cells.get(column) : { text };
}

/** An empty switch follows the setting's default until the first click. */
export function recordSwitch(row: RecordRow, value?: string) {
  return /^(true|on)$/i.test((value || row.blank).trim());
}

export function changedDraft() {
  const draft = current?.data?.draft;
  return draft && draft.before !== draft.text;
}

function address() {
  return { page: current!.record.page, table: current!.record.id };
}

export function writeDraft(column: string, before: string, text: string) {
  const data = current?.data;
  if (!data || data.readOnly) return;
  const draft = { column, text, before: data.draft?.column === column ? data.draft.before : before };
  const fields = { ...address(), row: data.row, column, text, open: true };
  if (fits('draft', protocol, fields)) post('draft', fields);
  show({ ...current!, data: { ...data, draft } });
}

export function take(column: string, text: string, back = false, unit?: string) {
  const data = current?.data;
  if (!data || data.readOnly) return;
  const row = data.row;
  const typed = { ...address(), row, column, text: back ? '' : text, back };
  const clear = { ...address(), rows: String(row), columns: column.length + ':' + column + (unit ? unit.length + ':' + unit : '') };
  const empty = !text && !back;
  if (!fits(empty ? 'clear' : 'typed', protocol, empty ? clear : typed)) return;
  const edit = nextEdit();
  // A single clear has one answer for both columns. Keep the unit blank until it
  // arrives, unless the user has already picked another unit.
  data.clearedUnits.delete(column);
  if (unit && empty) data.clearedUnits.set(unit, edit);
  data.pending.sent(row, column, edit, text);
  if (empty) post('clear', { ...clear, edit });
  else post('typed', { ...typed, edit });
  show({ ...current!, data: { ...data, draft: undefined } });
}

/** A cancelled correction also dismisses a previously refused entry. */
export function cancelField(column: string) {
  const data = current?.data;
  if (!data || data.readOnly || (data.draft && data.draft.column !== column)) return;
  const cell = recordCell(column);
  if (cell?.state === 'refused' && cell.held !== undefined) take(column, cell.held, true);
  else confirmRecord(true);
}

export function confirmRecord(cancel = false) {
  const data = current?.data, draft = data?.draft;
  if (!data || data.readOnly || !draft) return false;
  const drop = cancel || !changedDraft();
  if (drop || !draft.text)
    post('draft', { ...address(), row: data.row, column: draft.column, text: '', open: false });
  if (drop) show({ ...current!, data: { ...data, draft: undefined } });
  else {
    // Both Clear and erasing this length reset its unit in the same undo step.
    const unit = !draft.text.trim() ? current!.record.topics.find(t => t.head)?.rows?.find(r => r.column === draft.column)?.unitColumn : undefined;
    take(draft.column, unit ? '' : draft.text, false, unit);
  }
  return true;
}

export function recordGo(place: ToPage['go']) {
  if (!current?.data || current.record.page !== place.page || current.record.id !== place.table) return false;
  // Who has typed since the undo has gone on, and the keyboard stays with them.
  const { edit } = place, { pending, switches } = current.data;
  if (edit !== undefined && (changedDraft() || pending.typedSince(edit) || [...switches.values()].some(s => s.edit > edit))) return true;
  if (place.column) {
    const { topics } = current.record;
    // Only undo knows which individual switch changed. An issue addresses the choices column.
    const topic = topics.find(t => t.rows?.some(matches(place.column)) || t.choices?.column === place.column);
    if (!topic) return true;
    const row = topic.choices ? rowsOf(topic).find(r => edit === undefined || r.id === place.line)
      : topic.rows?.find(matches(place.column));
    if (!row) return true;
    open(topic.id, row.id);
    if (row.control === 'choice' && current.group !== row.item.group) current = { ...current, group: undefined };
    choose(row, true, place.column);
  } else focusRow();
  return true;
}
