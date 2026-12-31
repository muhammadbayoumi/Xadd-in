import type { HeadSettings } from '../messages';
import { recordSwitch } from './record';
import { previewNumber, SettingDiagram, type DiagramData } from './SettingDiagram';
import './head-detail.css';

const ink = 'var(--color-foreground)', muted = 'var(--color-muted-foreground)', accent = 'var(--color-brand-link)';
const cut = 86, base = 169;

function Turns({ top, bottom, highlight }: { top: number; bottom: number; highlight: boolean }) {
  const count = Math.max(1, Math.round((bottom - top) / 14));
  const half = (bottom - top) / count / 2;
  return <g stroke={highlight ? accent : ink} strokeWidth="2" strokeLinecap="round">
    <path d={`M226 ${top}H352`} strokeWidth="2.7" />
    {Array.from({ length: count }, (_, i) => {
      const y = top + i * 2 * half;
      return <g key={i}>
        <path d={`M352 ${y}C352 ${y + half * .35} 226 ${y + half * .65} 226 ${y + half}`} />
        <path d={`M226 ${y + half}C226 ${y + half * 1.35} 352 ${y + half * 1.65} 352 ${y + half * 2}`}
          strokeDasharray="4 4" strokeWidth="1.1" opacity=".58" />
      </g>;
    })}
  </g>;
}

function Measure({ top, bottom, value, start, end = 365 }: {
  top: number; bottom: number; value: string; start: number; end?: number;
}) {
  return <g data-head-measure="">
    <g stroke={accent} strokeWidth="1.1">
      <path d={`M${start} ${top}H465`} />
      {bottom > top && <path d={`M${end} ${bottom}H465 M458 ${top - 6}V${bottom + 6}`} />}
      {(bottom > top ? [top, bottom] : [top]).map(y =>
        <path key={y} d={`M453 ${y + 5}l10 -10`} strokeWidth="1.6" />)}
    </g>
    <text x="473" y={(top + bottom) / 2 + 5} textAnchor="start"
      textLength={value.length > 11 ? 116 : undefined} lengthAdjust="spacingAndGlyphs">{value}</text>
  </g>;
}

export function HeadDetail({ head, rows, chosen, cells, draft }: DiagramData & { head: HeadSettings }) {
  const at = Math.max(0, rows.findIndex(r => r.id === chosen)), row = rows[at];
  const raw = draft && draft.column === row.column && draft.before !== draft.text ? draft.text.trim() : undefined;
  const pending = raw !== undefined && (!raw || previewNumber(raw, head.decimal));
  const state = pending ? 'Draft · ' : raw !== undefined || cells.get(row.column!)?.state === 'refused' ? 'Last accepted · ' : '';
  function read(i: number) {
    const cell = cells.get(rows[i].column!);
    return (i === at && pending ? raw : cell?.state === 'refused' ? cell.held : cell?.open ?? cell?.text) ?? '';
  }

  const unit = cells.get(rows[0].unitColumn!)?.text || head.units[0], mm = ' ' + head.units[1];
  const number = (i: number) => Math.max(0, Number(read(i).replace(head.decimal, '.')) || 0);
  const fixed = unit === head.units[1];
  const distance = read(0) ? number(0) : undefined;
  const first = recordSwitch(rows[2], read(2)), extend = recordSwitch(rows[3], read(3));
  // Keep symbolic lengths symbolic. The window does not know a particular cage's diameter.
  const run = distance === undefined ? 64 : distance === 0 ? 0 : Math.min(68, 16 + 48 * distance / (fixed ? 700 : 40));
  const ends = cut - run, soffit = cut + (number(1) ? Math.min(40, 16 + number(1) * .14) : 0);
  const lower = cut + (first ? 21 : 0);
  const available = extend && distance !== 0 && (!fixed || distance === undefined || distance > head.setback);
  const explicit = number(4) > 0 && (!fixed || distance === undefined || number(4) <= distance);
  // Keep an automatic gap distinct from an explicit length that reaches the ends.
  const height = explicit ? (fixed && distance ? Math.max(9, run * (number(4) / distance)) :
    Math.min(run - 4, Math.max(9, number(4) * .09))) : Math.max(9, run - 13);
  const upper = cut - height;
  const projection = read(0) ? read(0) + (fixed ? mm : unit) : head.automatic;
  const embedment = (read(1) || '0') + mm;
  const gap = head.setback + mm;
  const value = at === 0 ? projection : at === 1 ? embedment : at === 2 ? (first ? 'On' : 'Off') :
    !extend ? 'Off' : at === 3 ? 'On' : explicit ? read(4) + mm : 'Automatic';
  const showHeight = at >= 3 && available;
  return <SettingDiagram name={row.name} value={value} state={state} caption={head.captions[at]}>
    <div className="cover-plots head-plots" data-head-view={at}>
      <svg viewBox="0 0 600 178" fill="none" strokeLinejoin="round" role="img"
        aria-label={[head.labels[at], value, head.cutOff, head.soffit].join(', ')}>
        <g stroke={muted} strokeWidth="1.35">
          <path d={`M217 ${soffit}H149V7H429V${soffit}H361 M217 ${base}V${cut}H361V${base}`}
            fill={muted} fillOpacity=".055" />
          <path d="M210 169H278l6 -5 9 10 6 -5H368" />
          <path d="M289 2V163" strokeDasharray="13 3 2 3" opacity=".7" strokeWidth=".9" />
        </g>
        <g stroke={ink} strokeWidth="4.5">
          {[230, 243, 335, 348].map(x => <g key={x}>
            <path d={`M${x} ${base - 2}V${cut}`} />
            <path d={`M${x} ${cut}V${ends}`} stroke={at === 0 ? accent : ink} />
          </g>)}
        </g>
        <Turns top={lower} bottom={base - 4} highlight={at === 2} />
        {available && <g data-cap-ties=""><Turns top={upper} bottom={cut - 2} highlight={showHeight} /></g>}
        <g stroke={muted} strokeWidth="1">
          {run > 22 && <path d={`M128 ${ends}H226`} />}
          <path d={`M128 ${cut}H214 M128 ${soffit}H149`} />
          {soffit === cut && <path d={`M128 ${cut + 23}H142L158 ${cut}`} />}
        </g>
        {run > 22 && <text x="120" y={ends + 5} textAnchor="end">{head.ends}</text>}
        <text x="120" y={cut + 5} textAnchor="end">{head.cutOff}</text>
        <text x="120" y={(soffit === cut ? cut + 23 : soffit) + 5} textAnchor="end">{head.soffit}</text>
        {at === 1 ? <Measure top={cut} bottom={soffit} start={365} end={433} value={embedment} /> :
          at === 2 ? <Measure top={cut} bottom={lower} start={365} end={356} value={first ? '≥ ' + gap : '0' + mm} /> :
          showHeight && explicit ? <Measure top={upper} bottom={cut} start={356} value={read(4) + mm} /> :
          showHeight ? <Measure top={ends} bottom={upper} start={354} end={356} value={gap} /> :
          <Measure top={ends} bottom={cut} start={354} value={projection} />}
      </svg>
    </div>
  </SettingDiagram>;
}
