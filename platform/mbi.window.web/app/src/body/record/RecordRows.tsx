import { Fragment, useId } from 'react';
import { Icon } from '../../Icon';
import type { RecordChoices, More } from '../messages';
import { openTab } from '../messages';
import { RecordField } from './RecordField';
import { choose, leaveRow, record, recordCell, take } from './record';
import { ChoiceRow } from './ChoiceRows';
import type { results, Row } from './filter';

type Props = { rows: Row[]; choices?: RecordChoices; groups?: ReturnType<typeof results>; cells: Map<string, More & { text: string }>; chosen?: string; locked: boolean };
const words = (text?: string) => text === 'TRUE' ? 'On' : text === 'FALSE' ? 'Off' : text;

export function RecordRows({ rows, groups, cells, chosen, choices, locked }: Props) {
  const prefix = useId();
  const faultsTab = record()?.record.faultsTab;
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
        if (event.target !== event.currentTarget && !(event.target as Element).matches('input, [role=checkbox]')) return;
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
      // The value and its unit can each have a fault: one line each, linked to its own control.
      const faults = fields.map((field, at) => {
        const refused = field?.state === 'refused';
        const column = at ? row.unitColumn : row.column;
        return { id: blank + '-' + at, column, tone: refused ? 'error' : field?.mark,
          note: refused ? field.reason : field?.note, tab: refused ? undefined : faultsTab };
      });
      const described = (at: number) => faults[at].note ? blank + ' ' + faults[at].id : blank;
      return <Fragment key={row.id}>
        {titles.has(row) && <tr className="record-group"><th colSpan={3} dir="auto">{titles.get(row)}</th></tr>}
        <tr tabIndex={!editable && row.id === chosen ? 0 : -1} aria-current={row.id === chosen} data-unit={row.unitColumn}
          onBlur={event => leaveRow(event, row.id)}
          onClick={event => { if (!(event.target as Element).closest('.record-value')) choose(row); }}
          onKeyDown={move}>
          <th scope="row" dir="auto">{row.own && <span className="record-dot" role="img" aria-label="Project override" />}{row.name}</th>
          {editable ? <td className="record-value" data-state={fields.some(field => field?.state === 'waiting') ? 'waiting' : undefined}>
            <RecordField row={row} column={editable} description={described(0)} />
            {row.unitColumn && <RecordField row={row} column={row.unitColumn} description={described(1)} unit />}
          </td> : <td dir="auto">{text || 'Blank'}{text && suffix && <span> {suffix}</span>}</td>}
          <td className="record-blank"><span id={blank}><strong>If blank · </strong>{words(row.blank)}</span>
            {row.own && editable && <button className="button" data-kind="quiet" onClick={event => {
              event.stopPropagation();
              choose(row);
              take(editable, '', false, row.unitColumn);
            }}>Clear</button>}
          </td>
        </tr>
        {faults.map(({ id, tone, note, column, tab }) => note && <tr key={id} className="record-note"
          onClick={tab ? undefined : () => choose(row, true, column)}>
          <td id={id} colSpan={3} data-tone={tone}>
            <Icon name={tone === 'error' ? 'circle-x' : 'triangle-alert'} />
            {tab ? <div className="pane-notes"><button dir="auto" onClick={() => {
              choose(row, false, column, true);
              openTab(tab);
            }}>{note}</button></div> : note}
          </td>
        </tr>)}
      </Fragment>;
    })}</tbody>
  </table>;
}
