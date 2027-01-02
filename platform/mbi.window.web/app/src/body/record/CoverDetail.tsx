import { useRef, useState } from 'react';
import type { CoverSettings, More, RecordRow } from '../messages';
import { Icon } from '../../Icon';
import { CoverViews } from './CoverViews';
import './cover-detail.css';

type Props = { cover: CoverSettings; rows: RecordRow[]; chosen?: string; cells: Map<string, More & { text: string }>;
  draft?: { column: string; before: string; text: string } };
const ink = 'var(--color-foreground)';

// Constant diameter and reference span in both views. For the minimum, keep the clear
// gap identical. For a lap, keep the same four members and change only their grouping.
function Gap({ lap, pair, value }: { lap: boolean; pair: boolean; value: string }) {
  const r = 12;
  const centers = pair ? [46, 70, 170, 194] : lap ? [46, 46 + 148 / 3, 194 - 148 / 3, 194] : [70, 170];
  const left = centers[centers.length / 2 - 1] + r, right = centers[centers.length / 2] - r;
  return <>
    <path d="M14 96H226" stroke={ink} strokeOpacity=".42" strokeDasharray="10 3 2 3" />
    {centers.map(x => <g key={x}>
      <circle cx={x} cy={96} r={r} fill={ink} fillOpacity=".14" stroke={ink} strokeWidth="1.35" />
      <path transform={`translate(${x} 96)`} d="M-11 -3l8 -8M-11 3l14 -14M-8 8l16 -16M-3 11l14 -14M3 11l8 -8"
        stroke={ink} strokeWidth="1.2" strokeOpacity=".84" />
    </g>)}
    <g stroke="currentColor">
      <path d={`M${left} 95V47M${right} 95V47`} />
      <path data-gap={right - left} d={`M${left - 8} 55H${right + 8}M${left - 4} 59l8-8M${right - 4} 59l8-8`} strokeWidth="1.6" />
    </g>
    {pair && <path d="M34 118v5h48v-5M158 118v5h48v-5" stroke={ink} strokeOpacity=".75" />}
    <text x={120} y={41} fontSize={15}>{value}</text>
  </>;
}

export function CoverDetail({ cover, rows, chosen, cells, draft }: Props) {
  const [hidden, hide] = useState(false);
  const dialog = useRef<HTMLDialogElement>(null);
  const group = useRef<HTMLDivElement>(null);
  const previous = useRef<(() => void) | null>(null);
  const at = Math.max(0, rows.findIndex(row => row.id === chosen));
  const typed = draft && draft.column === rows[at].column && draft.text !== draft.before ? draft.text.trim() : undefined;
  // Draft labels are provisional. Only the host accepts a number, rejects it or supplies a fallback.
  // A separator in uncommitted text could be a group separator. Only project
  // the host's own decimal format, leaving ambiguous input for the host.
  const numeric = typed?.replace(cover.side.decimal, '.');
  const unambiguous = !typed?.includes('.') || cover.side.decimal === '.';
  const provisional = typed !== undefined && ((typed === '' && at !== 2) ||
    (typed.length <= 9 && unambiguous && /^[0-9]+(\.[0-9]+)?$/.test(numeric ?? '')));
  const read = rows.map(row => {
    if (provisional && row.column === draft?.column) return typed;
    const cell = cells.get(row.column!);
    return cell?.state === 'refused' ? cell.held : cell?.text;
  });
  const display = (i: number) => read[i] ? read[i] + (rows[i].unit ? ' ' + rows[i].unit : '') : rows[i].blank;
  const distance = (i: number) => {
    const cell = cells.get(rows[i].column!);
    const raw = (i === at && provisional) || cell?.state === 'refused' ? read[i] : cell?.open ?? read[i];
    return raw ? Number(raw.replace(cover.side.decimal, '.')) : undefined;
  };
  const pairs = display(3) === rows[3].blank;
  const side = distance(0);
  const caption = at === 0 && side === undefined ? cover.side.variable :
    at === 0 && side === 0 ? cover.side.contact : cover.captions[at === 3 && !pairs ? 4 : at];
  const first = at < 2 ? 0 : at === 2 ? 2 : 4;
  const views = cover.labels.slice(first, first + 2);
  const highlighted = at < 2 ? at : pairs ? 0 : 1;
  const name = rows[at].name;
  const state = provisional ? 'Draft · ' : typed !== undefined || cells.get(rows[at].column!)?.state === 'refused' ? 'Last accepted · ' : '';
  const plots = at < 2 ? <CoverViews cover={cover} value={side} label={display(at)}
    bottom={at === 1 ? distance(1) ?? cover.bottomDefault : undefined} /> : <div className="cover-plots">
    {views.map((title, index) => <div key={title} data-highlight={at === 2 || highlighted === index || undefined}>
      <svg viewBox="0 0 240 160" fill="none" strokeLinecap="round" strokeLinejoin="round"
        role="img" aria-label={title + (at === 2 ? ', ' + display(2) : '')}>
        <Gap lap={at === 3} pair={at === 2 ? index === 1 : index === 0} value={at === 2 ? display(2) + ' min.' : 'Clear gap'} />
      </svg>
      <div>{title}</div>
    </div>)}
  </div>;
  const words = <figcaption>{caption}</figcaption>;
  function enlarge() {
    const pane = group.current!.closest<HTMLElement>('.record')!;
    const el = pane.querySelector<HTMLElement>('tr[aria-current=true] .record-value :is(input,button)') ?? document.activeElement;
    const text = el instanceof HTMLInputElement ? el : null;
    const start = text?.selectionStart, end = text?.selectionEnd, scroll = pane.scrollTop;
    previous.current = () => {
      if (el instanceof HTMLElement && el.isConnected) el.focus({ preventScroll: true });
      if (text && start != null && end != null) text.setSelectionRange(start, end);
      pane.scrollTop = scroll;
    };
    dialog.current?.showModal();
  }
  return <div className="cover-detail" ref={group}>
    <figure>
      <div className="cover-tools">
        <span>{hidden ? 'Diagram' : <><b>{name}</b> · {state}Not to scale</>}</span>
        <button className="button" data-kind="quiet" aria-expanded={!hidden} onPointerDown={e => e.preventDefault()}
          onClick={() => hide(!hidden)}>{hidden ? 'Show diagram' : 'Hide diagram'}</button>
        {!hidden && <button className="button" data-kind="quiet" onPointerDown={e => e.preventDefault()}
          onClick={enlarge} aria-label="Enlarge diagram">
          <Icon name="maximize-2" />Enlarge</button>}
      </div>
      {!hidden && <>{plots}{words}</>}
    </figure>
    <dialog ref={dialog} className="cover-enlarged" aria-label={name} onClose={() => {
      previous.current?.(); previous.current = null;
    }}>
      <div className="cover-tools"><b>{name} · {display(at)}</b><span>{state}Not to scale</span>
        <button className="button" onClick={() => dialog.current?.close()}>Close diagram</button>
      </div>
      <figure>{plots}{words}</figure>
    </dialog>
  </div>;
}
