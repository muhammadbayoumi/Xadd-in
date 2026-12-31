import { useEffectEvent, useLayoutEffect, useRef, useState } from 'react';
import { putDropDownOn } from '../../controls/dropdown.js';
import { SettingsDropdown } from '../../SettingsDropdown';
import { previewNumber } from './SettingDiagram';
import { Icon } from '../../Icon';
import type { RecordRow } from '../messages';
import { cancelField, choose, confirmRecord, record, recordCell, recordSwitch, take, writeDraft } from './record';
import '../../controls/checkbox.css';
import '../../controls/switch.css';

type Props = {
  row: RecordRow; column: string; description: string; unit?: boolean; decimal?: string;
  automatic?: boolean; required?: boolean; head?: boolean; disabled?: boolean;
  unitNames?: string[];
};

export function List({ value, choices, blank, select, said }: {
  value: string; choices: string[]; blank: boolean; select: (text: string) => void;
  said: { 'aria-label': string; 'aria-describedby': string };
}) {
  const button = useRef<HTMLButtonElement>(null), popup = useRef<HTMLDivElement>(null);
  const read = useEffectEvent(() => ({ texts: blank ? ['Blank', ...choices] : choices, value: value || 'Blank' }));
  const pick = useEffectEvent((text: string, index: number) => select(blank && !index ? '' : text));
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

export function RecordField({ row, column, description, unit, decimal, automatic, required, head, disabled, unitNames }: Props) {
  const data = record()!.data!, spec = data.columns.find(c => c.name === column);
  const cell = recordCell(column), refused = cell?.state === 'refused';
  const before = refused ? cell.text : cell?.open ?? cell?.text ?? '';
  const [focused, setFocused] = useState(false), field = useRef<HTMLInputElement & HTMLTextAreaElement>(null);
  // A number shows a separator between its thousands until the keyboard is in its field. A blank shows none of its default here.
  const shows = !focused && before ? cell!.text : before;
  const value = data.draft?.column === column ? data.draft.text : row.control === 'list' || row.control === 'box' || unit ? before : shows;
  // The text changes as the field opens, which loses what Tab selected.
  useLayoutEffect(() => { if (focused && cell && before !== cell.text) field.current?.select(); }, [focused]);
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
      cancelField(column);
    },
  };
  if (unit || row.control === 'list') {
    const choices = spec?.list ?? [];
    // A unit is never blank to the user: the first choice is the one in use until another is taken.
    const shown = unit ? value || choices[0] : value;
    if (unit ? head : decimal) {
      // Show both outcomes before a unit is picked. Changing the unit keeps the number.
      const amount = unitNames && row.column ? recordCell(row.column) : undefined;
      const digits = amount?.state === 'refused' ? '' : amount?.open ?? amount?.text;
      const preview = digits && decimal && previewNumber(digits, decimal) ? digits : '';
      const options = choices.map((text, i) => unitNames ? {
        value: text, short: text, text: unitNames[i] + ' · ' + (preview ? preview + (i ? ' ' : '') : '') + text,
      } : { value: text, text });
      return <SettingsDropdown title={said['aria-label']} value={shown} said={said}
        choices={unit ? options : [{ value: '', text: 'Use default' }, ...options]}
        select={text => {
          if (unit) confirmRecord();
          take(column, text);
        }} />;
    }
    return <List value={shown} choices={choices} blank={!unit} said={said}
      select={text => { if (text !== shown) take(column, text); }} />;
  }
  if (head && row.control === 'box') {
    const on = recordSwitch(row, value);
    return <button className="switch" role="switch" {...said} aria-checked={on}
      onClick={() => take(column, on ? 'FALSE' : 'TRUE')} />;
  }
  if (row.control === 'box') return <button className="checkbox" role="checkbox" {...said}
    aria-checked={value === 'TRUE' || (value === 'FALSE' ? false : 'mixed')} onClick={() => take(column, value === 'TRUE' ? 'FALSE' : 'TRUE')}>
    {value === 'TRUE' ? 'On' : value === 'FALSE' ? 'Off' : value || 'Blank'}
  </button>;

  const lines = row.control === 'lines';
  const input = {
    ...said, value, ref: field, spellCheck: false, autoComplete: 'off', maxLength: 32767,
    'aria-required': required || undefined,
    readOnly: disabled, 'aria-disabled': disabled || undefined,
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
      if (disabled) return;
      const raw = event.currentTarget.value;
      const text = decimal ? raw.replace(/[٠-٩]/g, d => String(d.charCodeAt(0) - 1632))
        .replace(/[۰-۹]/g, d => String(d.charCodeAt(0) - 1776)).replaceAll('٫', decimal) : raw;
      writeDraft(column, before, text);
    },
    onFocus: (event: React.FocusEvent<HTMLInputElement | HTMLTextAreaElement>) => {
      if (!disabled) setFocused(true);
      said.onFocus();
      if (!disabled && decimal && data.draft?.column !== column) event.currentTarget.select();
    },
    onBlur: (event: React.FocusEvent) => {
      // When the window itself lost the keyboard, Edge still has this field as the active element: its text is not finished.
      if (document.activeElement === event.currentTarget) return;
      if (decimal && event.relatedTarget instanceof Element && event.relatedTarget.closest('.cover-detail, .cover-draft')) return;
      setFocused(false);
      // The frame gives the focus back when the expanded pane closes.
      if (!event.currentTarget.closest('.frame[data-expanded]')) confirmRecord();
    },
    onKeyDown: (event: React.KeyboardEvent) => {
      if (disabled) return;
      said.onKeyDown(event);
      // This layout uses native Tab order, including the unit in the same row.
      const tab = decimal && !head && event.key === 'Tab' && !event.shiftKey && !event.altKey && !event.ctrlKey && !event.metaKey;
      if ((!tab && event.key !== 'Enter') || event.nativeEvent.isComposing || (lines && !event.ctrlKey)) return;
      event.preventDefault();
      confirmRecord();
      const tr = event.currentTarget.closest('tr')!;
      const rows = Array.from(tr.parentElement!.children);
      const next = rows.slice(rows.indexOf(tr) + 1).find(next => next.querySelector('.record-value'))
        ?.querySelector<HTMLElement>('.record-value input, .record-value textarea, .record-value button');
      next?.focus();
      // As Tab does: what is typed takes the place of the text there.
      if (next instanceof HTMLInputElement) next.select();
    },
  };
  return <label className="input" data-kind={decimal ? 'quiet' : undefined}>
    {lines ? <textarea {...input} rows={3} dir="auto" /> :
      <input {...input} placeholder={automatic && (!focused || row.unitColumn) && !disabled ? 'Automatic' : undefined}
        dir="auto" inputMode={spec?.side === 'right' ? 'decimal' : undefined} />}
    {row.unit && !row.unitColumn && (!automatic || focused || value) && <span className="input-unit">{row.unit}</span>}
  </label>;
}
