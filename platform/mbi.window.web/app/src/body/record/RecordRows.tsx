import { Fragment, useId } from 'react';
import { Icon } from '../../Icon';
import type { CoverSettings, HeadSettings, LapSettings, More, RecordChoices } from '../messages';
import { openTab } from '../messages';
import { RecordField } from './RecordField';
import { automaticLength } from './LapDetail';
import { cancelField, choose, confirmRecord, leaveRow, record, recordCell, recordSwitch, take, writeDraft } from './record';
import { ChoiceRow } from './ChoiceRows';
import type { results, Row } from './filter';

type Props = { rows: Row[]; choices?: RecordChoices; groups?: ReturnType<typeof results>; cover?: CoverSettings; laps?: LapSettings;
  head?: HeadSettings; cells: Map<string, More & { text: string }>; chosen?: string; locked: boolean };
const words = (text?: string) => text === 'TRUE' ? 'On' : text === 'FALSE' ? 'Off' : text;

export function RecordRows({ rows, groups, cells, chosen, choices, locked, cover, laps, head }: Props) {
  const prefix = useId();
  const faultsTab = record()?.record.faultsTab;
  const guide = cover ?? laps ?? head;
  const draft = guide && !locked ? record()?.data?.draft : undefined;
  if (locked && !rows.some(row => row.id === chosen)) chosen = rows[0].id;
  const titles = new Map(groups?.map(group => [group.rows[0], group.title]));
  const mixed = choices && groups?.some(group => !group.choices);
  const heads = choices && !mixed ? [choices.name, choices.value, choices.usual] :
    ['Setting', 'Project value', mixed ? 'If blank / ' + choices.usual : 'If blank'];
  return <table className={choices && !mixed ? 'choices' : undefined} data-groups={choices && !groups ? true : undefined}>
    <thead><tr>{heads.map((head, i) => <th key={i} scope="col">{head}</th>)}</tr></thead>
    <tbody>{rows.map((row, i) => {
      const move = (event: React.KeyboardEvent) => {
        if (event.defaultPrevented || event.nativeEvent.isComposing || event.shiftKey || event.altKey || event.ctrlKey || event.metaKey) return;
        if (event.target !== event.currentTarget && !(event.target as Element).matches('input, [role=checkbox], [role=switch]')) return;
        const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
        if (!step) return;
        event.preventDefault();
        if (rows[i + step]) choose(rows[i + step]);
      };
      const previous = rows[i - 1];
      if (row.control === 'choice') return <ChoiceRow key={JSON.stringify([row.topic, row.id])} row={row}
        locked={locked} current={row.id === chosen} move={move} title={groups ? titles.get(row) :
          previous?.control === 'choice' && previous.item.group === row.item.group ? undefined : row.item.group} />;
      const cell = cells.get(row.column ?? ''), unit = cells.get(row.unitColumn ?? '');
      // An empty unit cell means the first unit, which the record names. A row to read may have one value alone.
      const suffix = unit?.text || row.unit, text = words(cell?.text || row.value);
      const editable = !locked && row.control !== 'words' && row.column;
      const fields = editable ? [recordCell(editable), recordCell(row.unitColumn ?? '')] : [cell, unit];
      const blank = prefix + i;
      const required = !!cover && i === 2;
      const editing = draft && draft.column === editable && draft.before !== draft.text;
      const value = fields[0];
      const inactive = !!head && i === 4 && previous.control === 'box' && !recordSwitch(previous, cells.get(previous.column!)?.text);
      const canClear = i < (laps ? 3 : 2) || (!!head && i === 4 && !inactive);
      const clearable = guide ? canClear && !!value?.text && value.state !== 'refused' && !editing : row.own;
      const cleared = !value?.text && value?.state !== 'refused';
      const clearing = editing && draft.text === '' && i < 2;
      const definition = head?.hints[i] ?? laps?.hints[i] ?? cover?.definitions[i];
      const rule = cover?.hints[i].replace('{default}', words(row.blank) ?? '');
      const hint = head ? (inactive ? 'Extension off' : row.control === 'box' ? (recordSwitch(row, value?.text) ? 'On' : 'Off') :
        ((editing ? draft.text : value?.text) ? 'If blank · ' : 'Using ') +
        (i === 0 ? head.automatic : row.blank)) :
        laps ? (i < 3 ? automaticLength(laps, i, !!(editing ? draft.text : value?.text)) :
        i === 3 ? (cleared ? 'Using ' : 'Default · ') + row.blank : 'Read only') :
        cover && (clearing ? i === 0 ? cover.individual : 'Will use ' + words(row.blank) + '.' :
        definition && (editing || value?.state === 'refused') ? rule :
        editing ? 'Enter to apply · Esc to cancel' :
        required && value?.state === 'refused' && value.held ? 'Kept ' + value.held + ' ' + suffix + '.' :
        cleared && i === 0 ? cover.individual : cleared && !required ? 'Using ' + words(row.blank) :
        rule);
      // The value and its unit can each have a fault: one line each, linked to its own control.
      const faults = fields.map((field, at) => {
        const refused = field?.state === 'refused';
        const column = at ? row.unitColumn : row.column;
        return { id: blank + '-' + at, column, tone: refused ? 'error' : field?.mark,
          note: refused ? (guide && at === 0 && row.name !== column ?
            field.reason?.replace("'" + column + "'", "'" + row.name + "'") : field.reason) : field?.note,
          tab: refused ? undefined : faultsTab };
      });
      const help = definition ? blank + '-definition ' + blank : blank;
      const described = (at: number) => faults[at].note ? help + ' ' + faults[at].id : help;
      return <Fragment key={row.id}>
        {guide && (i === 0 || i === (laps ? 3 : 2)) && <tr className="record-group"><th colSpan={3}>
          <h3>{guide.headings[i === 0 ? 0 : 1]}</h3>
          {i === 0 && <span className="cover-scope">{guide.scope}{laps && ' Leave blank to use project grades.'}</span>}
        </th></tr>}
        {titles.has(row) && <tr className="record-group"><th colSpan={3} dir="auto">{titles.get(row)}</th></tr>}
        <tr tabIndex={!editable && (row.id === chosen || (laps && !row.column)) ? 0 : -1} aria-current={row.id === chosen} data-unit={row.unitColumn}
          data-defined={definition ? true : undefined}
          data-projection={head && i === 0 ? true : undefined}
          data-inactive={inactive || undefined}
          data-fixed={laps && !row.column ? true : undefined}
          onFocus={laps && !editable ? () => choose(row, false) : undefined}
          onBlur={event => leaveRow(event, row.id)}
          onClick={event => { if (!(event.target as Element).closest('.record-value')) choose(row); }}
          onKeyDown={move}>
          <th scope="row" dir="auto">{!guide && row.own && <span className="record-dot" role="img" aria-label="Project override" />}{row.name}
            {required && <small className="record-required">Required</small>}</th>
          {editable ? <td className="record-value" data-state={fields.some(field => field?.state === 'waiting') ? 'waiting' : undefined}>
            <RecordField row={row} column={editable} description={described(0)} decimal={cover?.side.decimal ?? laps?.decimal ?? head?.decimal}
              head={!!head} disabled={inactive} automatic={(!!laps && i < 3) || (!!head && (i === 0 || i === 4))} required={required} />
            {row.unitColumn && <RecordField row={row} column={row.unitColumn} description={described(1)}
              unit head={!!head} unitNames={head?.unitNames} decimal={head?.decimal} />}
          </td> : <td dir="auto">{laps && !row.column && <Icon name="lock" />}{text || 'Blank'}{text && suffix && <span> {suffix}</span>}</td>}
          <td className="record-blank">
            {definition && <span className="cover-definition" id={blank + '-definition'}>{definition}</span>}
            <span id={blank} aria-live={definition ? 'polite' : undefined}>
              {guide ? hint : <><strong>If blank · </strong>{words(row.blank)}</>}
            </span>
            {clearable && editable && <button className="button" data-kind="quiet"
              aria-label={guide ? 'Clear ' + row.name : undefined} onClick={event => {
              event.stopPropagation();
              choose(row);
              if (guide) writeDraft(editable, value?.open ?? value?.text ?? '', '');
              else take(editable, '', false, row.unitColumn);
            }}>Clear</button>}
            {editing && <div className="cover-draft">
              <button type="button" className="button" data-kind="quiet" title={definition ? 'Cancel (Esc)' : undefined} onPointerDown={e => e.preventDefault()}
                onClick={e => { e.stopPropagation(); if (editable) cancelField(editable); choose(row); }}>Cancel</button>
              <button type="button" className="button" data-kind="main" title={definition ? 'Apply (Enter)' : undefined} onPointerDown={e => e.preventDefault()}
                onClick={e => { e.stopPropagation(); confirmRecord(); choose(row); }}>Apply</button>
            </div>}
          </td>
        </tr>
        {faults.map(({ id, tone, note, column, tab }) => note && <tr key={id} className="record-note"
          onClick={tab ? undefined : () => choose(row, true, column)}>
          <td id={id} colSpan={3} data-tone={tone} role={guide && tone === 'error' ? 'alert' : undefined}>
            <Icon name={tone === 'error' ? 'circle-x' : 'triangle-alert'} />
            {tab ? <div className="pane-notes"><button dir="auto" onClick={() => {
              choose(row, false, column, true);
              openTab(tab);
            }}>{note}</button></div> : note}
            {guide && editable && fields[0]?.state === 'refused' && fields[0].held !== undefined &&
              <button type="button" className="button" data-kind="quiet" aria-label={'Restore ' + row.name} onClick={event => {
                event.stopPropagation(); take(editable, fields[0]?.held ?? '', true); choose(row);
              }}>{fields[0].held ? 'Restore ' + fields[0].held + (suffix ? ' ' + suffix : '') : 'Restore blank'}</button>}
          </td>
        </tr>)}
      </Fragment>;
    })}</tbody>
  </table>;
}
