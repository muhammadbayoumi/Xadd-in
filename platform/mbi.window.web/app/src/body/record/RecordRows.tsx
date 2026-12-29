import { Fragment } from 'react';
import { Icon } from '../../Icon';
import type { RecordRow, More } from '../messages';
import { choose } from './record';

type Props = { rows: RecordRow[]; cells: Map<string, More & { text: string }>; chosen?: string };
const words = (text?: string) => text === 'TRUE' ? 'On' : text === 'FALSE' ? 'Off' : text;

export function RecordRows({ rows, cells, chosen }: Props) {
  const selected = rows.find(row => row.id === chosen) ?? rows[0];
  return <table>
    <thead><tr><th scope="col">Setting</th><th scope="col">Project value</th><th scope="col">If blank</th></tr></thead>
    <tbody>{rows.map((row, i) => {
      const cell = cells.get(row.column ?? ''), unit = cells.get(row.unitColumn ?? '');
      const suffix = unit?.text ?? row.unit;
      const fault = cell?.mark ? cell : unit;
      return <Fragment key={row.id}>
        <tr tabIndex={row === selected ? 0 : -1} aria-current={row === selected}
          onClick={() => choose(row)} onKeyDown={event => {
            const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
            if (!step) return;
            event.preventDefault();
            if (rows[i + step]) choose(rows[i + step]);
          }}>
          <th scope="row" dir="auto">{row.name}</th>
          <td dir="auto">{words(cell?.text ?? row.value)}{suffix && <span> {suffix}</span>}</td>
          <td className="record-blank"><strong>If blank · </strong>{words(row.blank)}</td>
        </tr>
        {fault?.mark && fault.note && <tr className="record-note" onClick={() => choose(row)}>
          <td colSpan={3}><Icon name={fault.mark === 'error' ? 'circle-x' : 'triangle-alert'} />{fault.note}</td>
        </tr>}
      </Fragment>;
    })}</tbody>
  </table>;
}
