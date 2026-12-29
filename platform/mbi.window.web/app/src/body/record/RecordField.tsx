import { useEffectEvent, useLayoutEffect, useRef } from 'react';
import { putDropDownOn } from '../../controls/dropdown.js';
import { Icon } from '../../Icon';
import type { RecordRow } from '../messages';
import { choose, confirmRecord, record, recordCell, take, writeDraft } from './record';
import '../../controls/checkbox.css';

type Props = { row: RecordRow; column: string; description: string; unit?: boolean };

function List({ value, choices, select, said }: {
  value: string; choices: string[]; select: (text: string) => void;
  said: { 'aria-label': string; 'aria-describedby': string };
}) {
  const button = useRef<HTMLButtonElement>(null), popup = useRef<HTMLDivElement>(null);
  const read = useEffectEvent(() => ({ texts: ['Blank', ...choices], value: value || 'Blank' }));
  const pick = useEffectEvent((text: string, index: number) => select(index ? text : ''));
  useLayoutEffect(() => putDropDownOn(button.current!, popup.current!, {
    read: () => read(), choose: (text, index) => pick(text, index),
    words: { search: 'Search', none: 'No matches', left: count => String(count) },
  }), []);
  return <>
    <button ref={button} className="button dropdown" {...said}>
      <span dir="auto">{value || 'Blank'}</span><Icon name="chevron-down" />
    </button>
    <div className="list" ref={popup} aria-label={said['aria-label']} />
  </>;
}

export function RecordField({ row, column, description, unit }: Props) {
  const data = record()!.data!, head = data.columns.find(c => c.name === column);
  const cell = recordCell(column), refused = cell?.state === 'refused';
  const before = refused ? cell.text : cell?.open ?? cell?.text ?? '';
  const value = data.draft?.column === column ? data.draft.text : before;
  const said = {
    'aria-label': unit ? row.name + ' unit' : row.name,
    'aria-describedby': description,
    'aria-invalid': refused || cell?.mark === 'error' || undefined,
    onFocus: () => {
      if (data.draft && data.draft.column !== column) confirmRecord();
      choose(row, false, column);
    },
    onKeyDown: (event: React.KeyboardEvent) => {
      if (event.key !== 'Escape' || event.defaultPrevented || event.nativeEvent.isComposing) return;
      event.preventDefault();
      if (refused && cell.held !== undefined) take(column, cell.held, true);
      else confirmRecord(true);
    },
  };
  if (unit || row.control === 'list') return <List value={value} choices={head?.list ?? []} said={said}
    select={text => { if (text !== value) take(column, text); }} />;
  if (row.control === 'box') return <button className="checkbox" role="checkbox" {...said}
    aria-checked={value ? value === 'TRUE' : 'mixed'} onClick={() => take(column, value === 'TRUE' ? 'FALSE' : 'TRUE')}>
    {value ? value === 'TRUE' ? 'On' : 'Off' : 'Blank'}
  </button>;

  const lines = row.control === 'lines';
  const input = {
    ...said, value,
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) =>
      writeDraft(column, before, event.currentTarget.value),
    onBlur: (event: React.FocusEvent) => {
      // The frame gives the focus back when the expanded pane closes.
      if (!event.currentTarget.closest('.frame[data-expanded]')) confirmRecord();
    },
    onKeyDown: (event: React.KeyboardEvent) => {
      said.onKeyDown(event);
      if (event.key !== 'Enter' || event.nativeEvent.isComposing || (lines && !event.ctrlKey)) return;
      event.preventDefault();
      confirmRecord();
      const tr = event.currentTarget.closest('tr')!;
      const rows = Array.from(tr.parentElement!.children);
      rows.slice(rows.indexOf(tr) + 1).find(next => next.querySelector('.record-value'))
        ?.querySelector<HTMLElement>('.record-value input, .record-value textarea, .record-value button')?.focus();
    },
  };
  return <label className="input">
    {lines ? <textarea {...input} rows={3} dir="auto" /> :
      <input {...input} dir="auto" inputMode={head?.side === 'right' ? 'decimal' : undefined} />}
    {row.unit && !row.unitColumn && <span className="input-unit">{row.unit}</span>}
  </label>;
}
