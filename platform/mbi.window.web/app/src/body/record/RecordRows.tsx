import { Fragment, useId } from 'react';
import { Icon } from '../../Icon';
import type { RecordRow, More } from '../messages';
import { RecordField } from './RecordField';
import { choose, recordCell, release, take } from './record';
import type { results } from './filter';

type Props = { rows: RecordRow[]; groups?: ReturnType<typeof results>; cells: Map<string, More & { text: string }>; chosen?: string };
const words = (text?: string) => text === 'TRUE' ? 'On' : text === 'FALSE' ? 'Off' : text;

export function RecordRows({ rows, groups, cells, chosen }: Props) {
  const prefix = useId();
  const titles = new Map(groups?.map(group => [group.rows[0], group.title]));
  return <table>
    <thead><tr><th scope="col">Setting</th><th scope="col">Project value</th><th scope="col">If blank</th></tr></thead>
    <tbody>{rows.map((row, i) => {
      const cell = cells.get(row.column ?? ''), unit = cells.get(row.unitColumn ?? '');
      const suffix = unit?.text ?? row.unit;
      const editable = row.control !== 'words' && row.column;
      const fields = editable ? [recordCell(editable), recordCell(row.unitColumn ?? '')] : [cell, unit];
      const blank = prefix + i;
      // The value and its unit can each have a fault: one line each, linked to its own control.
      const faults = fields.map((field, at) => {
        const refused = field?.state === 'refused';
        return { id: blank + '-' + at, tone: refused ? 'error' : field?.mark, note: refused ? field.reason : field?.note };
      });
      const described = (at: number) => faults[at].note ? blank + ' ' + faults[at].id : blank;
      return <Fragment key={row.id}>
        {titles.has(row) && <tr className="record-group"><th colSpan={3} dir="auto">{titles.get(row)}</th></tr>}
        <tr tabIndex={!editable && row.id === chosen ? 0 : -1} aria-current={row.id === chosen} data-unit={row.unitColumn}
          onBlur={event => {
            const line = event.currentTarget;
            if (event.target === document.activeElement || line.contains(event.relatedTarget)) return;
            const leave = () => { if (!line.contains(document.activeElement)) release(row.id); };
            // The rows below move up when this one goes, so a press on one of them ends first.
            if (document.querySelector(':active')) addEventListener('pointerup', () => setTimeout(leave), { once: true });
            else leave();
          }}
          onClick={event => { if (!(event.target as Element).closest('.record-value')) choose(row); }}
          onKeyDown={event => {
            if (event.defaultPrevented || event.nativeEvent.isComposing || event.shiftKey || event.altKey || event.ctrlKey || event.metaKey) return;
            if (event.target !== event.currentTarget && !(event.target as Element).matches('input, [role=checkbox]')) return;
            const step = event.key === 'ArrowDown' ? 1 : event.key === 'ArrowUp' ? -1 : 0;
            if (!step) return;
            event.preventDefault();
            if (rows[i + step]) choose(rows[i + step]);
          }}>
          <th scope="row" dir="auto">{row.own && <span className="record-dot" role="img" aria-label="Project override" />}{row.name}</th>
          {editable ? <td className="record-value" data-state={fields.some(field => field?.state === 'waiting') ? 'waiting' : undefined}>
            <RecordField row={row} column={editable} description={described(0)} />
            {row.unitColumn && <RecordField row={row} column={row.unitColumn} description={described(1)} unit />}
          </td> : <td dir="auto">{words(cell?.text ?? row.value)}{suffix && <span> {suffix}</span>}</td>}
          <td className="record-blank"><span id={blank}><strong>If blank · </strong>{words(row.blank)}</span>
            {row.own && editable && <button className="button" data-kind="quiet" onClick={event => {
              event.stopPropagation();
              choose(row);
              take(editable, '', false, row.unitColumn);
            }}>Clear</button>}
          </td>
        </tr>
        {faults.map(({ id, tone, note }) => note && <tr key={id} className="record-note" onClick={() => choose(row)}>
          <td id={id} colSpan={3} data-tone={tone}><Icon name={tone === 'error' ? 'circle-x' : 'triangle-alert'} />{note}</td>
        </tr>)}
      </Fragment>;
    })}</tbody>
  </table>;
}
