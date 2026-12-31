import type { HeadSettings } from '../messages';
import { recordSwitch } from './record';
import { previewNumber, SettingDiagram, type DiagramData } from './SettingDiagram';
import './head-detail.css';

const ink = 'var(--color-foreground)', muted = 'var(--color-muted-foreground)', accent = 'var(--color-brand-link)';
const cut = 109, base = 186;
const axis = 289, radius = 50;
// Twelve equally spaced positions project to seven ordinates in this elevation.
const ordinates = Array.from({ length: 7 }, (_, i) => axis - radius * Math.cos(i * Math.PI / 6));

function Turns({ top, bottom, highlight }: { top: number; bottom: number; highlight: boolean }) {
  const count = Math.max(1, Math.round((bottom - top) / 15));
  const step = (bottom - top) / count;
  const arc = (start: number, back: boolean) => Array.from({ length: 25 }, (_, i) => {
    const t = i / 24, x = axis + (back ? 53 : -53) * Math.cos(t * Math.PI);
    return (i ? 'L' : 'M') + x + ' ' + (start + (t + Number(back)) * step / 2);
  }).join('');
  return <g stroke={highlight ? accent : ink} strokeLinecap="round">
    <path d={`M236 ${top}H342`} strokeWidth="2.15" />
    {Array.from({ length: count }, (_, i) => {
      const y = top + i * step;
      return <g key={i}>
        <path d={arc(y, true)} strokeDasharray="3 3.5" strokeWidth="1" opacity=".55" />
        <path d={arc(y, false)} strokeWidth="1.55" />
      </g>;
    })}
  </g>;
}

function Measure({ top, bottom, value, start, end = 356 }: {
  top: number; bottom: number; value: string; start: number; end?: number;
}) {
  return <g data-head-measure="">
    <g stroke={accent}>
      <path d={`M${start} ${top}H454`} strokeWidth=".95" opacity=".8" />
      {bottom > top && <>
        <path d={`M${end} ${bottom}H454`} strokeWidth=".95" opacity=".8" />
        <line x1="448" y1={top} x2="448" y2={bottom} strokeWidth="1.2" />
        <path d={`M448 ${top}v-6M448 ${bottom}v6`} strokeWidth="1.2" />
      </>}
      {(bottom > top ? [top, bottom] : [top]).map(y =>
        <path key={y} d={`M444 ${y + 4}l8 -8`} strokeWidth="1.7" />)}
    </g>
    <text x="463" y={(top + bottom) / 2 + 5} textAnchor="start"
      textLength={value.length > 11 ? 128 : undefined} lengthAdjust="spacingAndGlyphs">{value}</text>
  </g>;
}

// The example length only describes the displayed specimen. It never writes a project value.
function exampleLength(raw: string, head: HeadSettings) {
  const digits = raw.replace(head.decimal, '.');
  const length = Number(digits) * head.exampleDiameter;
  if (!Number.isFinite(length) || length <= 0 || length > 1e6) return '';
  const precision = digits.split('.')[1]?.length ?? 0;
  const n = new Intl.NumberFormat(head.decimal === ',' ? 'de' : 'en', { maximumFractionDigits: Math.min(precision, 9) });
  return head.example.replace('{d}', String(head.exampleDiameter)) + ' · ' +
    raw + head.units[0] + ' = ' + n.format(length) + ' ' + head.units[1];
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
  const length = distance === undefined ? undefined : distance * (fixed ? 1 : head.exampleDiameter);
  // Reserve room for both ticks on short dimensions, then compress long lengths to fit the sheet.
  const run = length === undefined ? 78 : length === 0 ? 0 : length > 1000 ?
    71 + 21 * (1 - Math.exp((1000 - length) / 450)) : Math.max(14, length * .071);
  const ends = cut - run, endLabel = Math.min(ends, cut - 23);
  const soffit = cut + (number(1) ? Math.min(42, 12 + number(1) * .09) : 0);
  const lower = cut + (first ? 15 : 0);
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
  const example = at === 0 && !fixed && previewNumber(read(0), head.decimal) ? exampleLength(read(0), head) : '';
  return <SettingDiagram name={row.name} value={value} state={state} caption={example || head.captions[at]}>
    <div className="cover-plots head-plots" data-head-view={at}>
      <svg viewBox="0 0 600 194" fill="none" strokeLinejoin="round" role="img"
        aria-label={[head.labels[at], value, head.cutOff, head.soffit].join(', ')}>
        <g stroke={muted} strokeWidth="1.25">
          <path d={`M227 ${soffit}H151V8H427V${soffit}H351 M227 ${base}V${cut}H351V${base}`}
            fill={muted} fillOpacity=".06" />
          <path d="M221 186H278l6 -5 9 10 6 -5H357" />
        </g>
        <Turns top={lower} bottom={base - 3} highlight={at === 2} />
        {available && <g data-cap-ties=""><Turns top={upper} bottom={cut - 2} highlight={showHeight} /></g>}
        <g stroke={ink} strokeWidth="2.85">
          {ordinates.map(x => <g key={x}>
            <path d={`M${x} ${base - 2}V${cut}`} />
            {run > 0 && <line data-projected="" x1={x} y1={ends} x2={x} y2={cut} stroke={at === 0 ? accent : ink} />}
          </g>)}
        </g>
        <g stroke={muted} strokeWidth="1">
          {run > 0 && <path d={`M128 ${endLabel}H181L206 ${ends}H235`} />}
          <path d={`M128 ${cut}H223 M128 ${soffit}H151`} />
          {soffit === cut && <path d={`M128 ${cut + 23}H142L158 ${cut}`} />}
        </g>
        {run > 0 && <text x="120" y={endLabel + 5} textAnchor="end">{head.ends}</text>}
        <text x="120" y={cut + 5} textAnchor="end">{head.cutOff}</text>
        <text x="120" y={(soffit === cut ? cut + 23 : soffit) + 5} textAnchor="end">{head.soffit}</text>
        {at === 1 ? <Measure top={cut} bottom={soffit} start={356} end={431} value={embedment} /> :
          at === 2 ? <Measure top={cut} bottom={lower} start={356} end={346} value={first ? '≥ ' + gap : '0' + mm} /> :
          showHeight && explicit ? <Measure top={upper} bottom={cut} start={346} value={read(4) + mm} /> :
          showHeight ? <Measure top={ends} bottom={upper} start={344} end={346} value={gap} /> :
          run === 0 ? <g data-no-projection="">
            <circle cx="339" cy={cut} r="2.5" fill={accent} />
            <path d={`M339 ${cut}L379 70H448`} stroke={accent} />
            <text x="458" y="75" textAnchor="start">{head.flush}</text>
          </g> : <Measure top={ends} bottom={cut} start={344} value={projection} />}
      </svg>
    </div>
  </SettingDiagram>;
}
