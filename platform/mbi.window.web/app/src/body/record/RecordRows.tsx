import { Fragment, useId } from 'react';
import { Icon } from '../../Icon';
import type { RecordRow, More } from '../messages';
import { RecordField } from './RecordField';
import { choose, recordCell } from './record';

type Props = { rows: RecordRow[]; cells: Map<string, More & { text: string }>; chosen?: string };
const words = (text?: string) => text === 'TRUE' ? 'On' : text === 'FALSE' ? 'Off' : text;

export function RecordRows({ rows, cells, chosen }: Props) {
  const prefix = useId();
  const selected = rows.find(row => row.id === chosen) ?? rows[0];
  return <table>
    <thead><tr><th scope="col">Setting</th><th scope="col">Project value</th><th scope="col">If blank</th></tr></thead>
    <tbody>{rows.map((row, i) => {
      const cell = cells.get(row.column ?? ''), unit = cells.get(row.unitColumn ?? '');
      const suffix = unit?.text ?? row.unit;
      const editable = row.control !== 'words' && row.column;
      const fields = editable ? [recordCell(editable), recordCell(row.unitColumn ?? '')] : [cell, unit];
      const fault = fields.find(c => c?.state === 'refused') ?? fields.find(c => c?.mark);
      const refused = fault?.state === 'refused', note = refused ? fault.reason : fault?.note;
      const blank = prefix + i, reason = blank + '-note', description = note ? blank + ' ' + reason : blank;
      return <Fragment key={row.id}>
        <tr tabIndex={row === selected ? 0 : -1} aria-current={row === selected}
          onClick={event => { if (!(event.target as Element).closest('.record-value')) choose(row); }}
          onKeyDown={event => {
            if (event.target !== event.currentTarget) return;
            const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
            if (!step) return;
            event.preventDefault();
            if (rows[i + step]) choose(rows[i + step]);
          }}>
          <th scope="row" dir="auto">{row.name}</th>
          {editable ? <td className="record-value">
            <RecordField row={row} column={editable} description={description} />
            {row.unitColumn && <RecordField row={row} column={row.unitColumn} description={description} unit />}
          </td> : <td dir="auto">{words(cell?.text ?? row.value)}{suffix && <span> {suffix}</span>}</td>}
          <td id={blank} className="record-blank"><strong>If blank · </strong>{words(row.blank)}</td>
        </tr>
        {note && <tr className="record-note" onClick={() => choose(row)}>
          <td id={reason} colSpan={3}><Icon name={refused || fault?.mark === 'error' ? 'circle-x' : 'triangle-alert'} />{note}</td>
        </tr>}
      </Fragment>;
    })}</tbody>
  </table>;
}
