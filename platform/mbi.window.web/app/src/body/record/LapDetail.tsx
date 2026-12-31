import { useId } from 'react';
import type { LapSettings } from '../messages';
import { type DiagramData, previewNumber, SettingDiagram } from './SettingDiagram';
import './lap-detail.css';

const ink = 'var(--color-foreground)';
const accent = 'var(--color-brand-link)';
const muted = 'var(--color-muted-foreground)';

export function automaticLength(laps: LapSettings, i: number, overridden = false) {
  const { small, large } = laps.defaults[i];
  if (overridden) return 'If blank · ' + small + 'd' +
    (large && large !== small ? ' (<' + laps.threshold + ' mm) · ' + large + 'd (≥' + laps.threshold + ' mm)' : '');
  return !large || large === small ? small + 'd' :
    small + 'd ' + laps.below.toLowerCase() + ' · ' + large + 'd ' + laps.from.toLowerCase();
}

type View = { at: number; laps: LapSettings; value: string; automatic: boolean; multiple: number };

// The entire splice fits in one elevation. Keep extension lines fine at any zoom.
function Measure({ start, end, y, first, last }: {
  start: number; end: number; y: number; first: number; last: number;
}) {
  const above = y < first;
  const dy = above ? -6 : 6;
  return <g data-lap-measure="" stroke={accent} strokeWidth="1">
    <path d={`M${start} ${first} V${y + dy}M${end} ${last} V${y + dy}`} strokeOpacity=".74" />
    <line x1={start} y1={y} x2={end} y2={y} />
    <path d={`M${start - 7} ${y} h7M${end} ${y} h7M${start - 4} ${y + 4}l8 -8M${end - 4} ${y + 4}l8 -8`} strokeWidth="1.5" />
  </g>;
}

function Splice({ start, length, y, thickness, hatch }: {
  start: number; length: number; y: number; thickness: number; hatch: string;
}) {
  const end = start + length;
  return <g data-splice="">
    <path d={`M24 ${y} H576`} stroke={muted} strokeDasharray="16 4 2 4" strokeOpacity=".64" />
    <g stroke={ink} strokeWidth="1.05" fill={ink} fillOpacity=".3">
      <rect x={42} y={y - thickness} width={end - 42} height={thickness} />
      <rect x={start} y={y} width={558 - start} height={thickness} />
    </g>
    <rect data-overlap="" x={start} y={y - thickness} width={length} height={2 * thickness} fill={accent} opacity=".4" />
    <path d={`M42 ${y} V${y - thickness} H${end} V${y} H558 V${y + thickness} H${start} V${y} Z`} fill={'url(#' + hatch + ')'} />
    <path d={`M${start} ${y - thickness}H${end} V${y} M${end} ${y + thickness}H${start} V${y}`} stroke={accent} strokeWidth="1.6" />
  </g>;
}

function Value({ view, x, y, stacked = false }: { view: View; x: number; y: number; stacked?: boolean }) {
  const { automatic, laps, at, value } = view;
  const values = laps.defaults[at];
  const both = automatic && values.large && values.small !== values.large;
  return <g className="lap-values" transform={`translate(${x} ${y})`}>
    {both ? [laps.below, laps.from].map((label, i) => <text key={label}
      x={stacked ? 0 : i === 0 ? -80 : 80} y={stacked ? (i ? 14 : -14) : 0}>
      <tspan>{i ? values.large : values.small}d</tspan><tspan dx="7" className="lap-range">{label}</tspan>
    </text>) : <text>{value}</text>}
  </g>;
}

function Straight({ view }: { view: View }) {
  const hatch = useId();
  const { at, value, laps, multiple } = view;
  const stagger = at === 3;
  const length = stagger ? 137 : at === 4 ? 194 : Math.min(356, Math.max(44, multiple * 3.5));
  const step = stagger ? length * (value === laps.stagger[1] ? 1 : 1.3) : 0;
  const start = 300 - (length + step) / 2, end = start + (step || length);
  const t = stagger ? 5 : 6, y = stagger ? 65 : 87;
  return <>
    <defs><pattern id={hatch} width="5" height={t} patternUnits="userSpaceOnUse" y={y}>
      <path d={`M0 ${t} L3 0`} stroke={ink} strokeWidth=".9" opacity=".72" />
    </pattern></defs>
    <Splice start={start} length={length} y={y} thickness={t} hatch={hatch} />
    {stagger && <Splice start={end} length={length} y={109} thickness={t} hatch={hatch} />}
    <Measure start={start} end={end} y={stagger ? 38 : 48} first={y - t - 3} last={stagger ? 101 : y - t - 3} />
    <Value view={view} x={(start + end) / 2} y={stagger ? 26 : 33} />
    {stagger ? <>
      <Measure start={end} end={end + length} y={134} first={117} last={117} />
      <text className="lap-legend" x={end + length / 2} y={154}>{laps.stagger[1]}</text>
    </> : <g className="lap-legend">
      <path d={`M${start} ${y + t + 4}v18M${end} ${y + t + 4}v18`} stroke={muted} />
      <text x={start} y="134">Start</text>
      <text x={end} y="134">End</text>
    </g>}
  </>;
}

// Follow the same angular direction as the elevation and ring plan.
function trace(first: number, last: number, point: (a: number) => number[]) {
  const steps = Math.ceil(Math.abs(last - first) * 30) || 1;
  return Array.from({ length: steps + 1 }, (_, i) =>
    (i ? 'L' : 'M') + point(first + i * (last - first) / steps).join(' ')).join('');
}

// Case 16 uses a 784 mm centreline diameter, 150 mm pitch and 16 mm wire.
// The two ends meet on the front turn. The leader points to the wire, never to its vertical rise.
function Spiral({ view }: { view: View }) {
  const pi = Math.PI;
  const scale = .195, r = 392 * scale, pitch = 150 * scale, width = 16 * scale;
  const half = Math.min(pi * .49, view.multiple * width / (2 * Math.hypot(r, pitch / (2 * pi))));
  const turn = (a: number, b: number, shift: number) =>
    trace(a, b, angle => [201 + r * Math.sin(angle), 82 + pitch * angle / (2 * pi) + shift]);
  const d = width / 2 + .45;
  return <>
    <path d="M201 3V161" stroke={muted} strokeDasharray="12 3 2 3" opacity=".55" />
    {[-2,-1,0,1].map(i => <path key={i} d={turn((2*i + .5)*pi, (2*i + 1.5)*pi, i < 0 ? -d : d)}
      stroke={ink} strokeWidth={width * .65} strokeDasharray="4 3" opacity=".48" />)}
    {[-2,-1,1,2].map(i => <path key={i} d={turn((2*i - .5)*pi, (2*i + .5)*pi, i < 0 ? -d : d)}
      stroke={ink} strokeWidth={width} opacity=".82" />)}
    {[-d,d].map((offset,i) => <g key={i} strokeWidth={width}>
      <path stroke={ink} d={turn(i ? -half : -pi/2, i ? pi/2 : half, offset)} />
      <path data-shared-arc="" stroke={accent} d={turn(-half, half, offset)} />
    </g>)}
    <path d="M227 83L301 42H484" stroke={accent} />
    <circle cx="227" cy="83" r="2.6" fill={accent} />
    <text className="lap-legend" x="393" y="32">{view.laps.lap}</text>
    <Value view={view} x={393} y={92} stacked />
  </>;
}

// The continuous loop returns to the inner radius through a tangent transition,
// leaving two distinct ends over the shared arc on the right.
function Ring({ view }: { view: View }) {
  const pi = Math.PI, outer = 70, inner = 65, half = Math.min(.93 * pi, view.multiple / 34);
  const at = (a: number, r: number) => [212 + r * Math.cos(a), 81 + r * Math.sin(a)];
  const arc = (a: number, b: number, r: number) => trace(a, b, t => at(t, r));
  const ease = Math.min(pi / 2, pi - half);
  const loop = trace(-half, 2 * pi + half, a => {
    const t = Math.min(1, Math.max(0, (a - pi) / ease));
    return at(a, outer + (inner - outer) * t * t * (3 - 2 * t));
  });
  return <>
    <path d="M126 81H298M212 1V161" stroke={muted} strokeDasharray="13 3 2 3" opacity=".62" />
    <path d={loop} stroke={ink} strokeWidth="3.9" />
    <path data-shared-arc="" d={arc(-half, half, outer) + arc(-half, half, inner)} stroke={accent} strokeWidth="3.9" />
    <g stroke={accent} strokeWidth="1.1">
      {[-half, half].map((a,i) => <path key={i} d={`M${at(a, 60)}L${at(a, 76)}`} />)}
      <path d="M282 81L322 81H459" />
    </g>
    <circle cx="282" cy="81" r="2.5" fill={accent} />
    <Value view={view} x={390} y={69} />
    <text className="lap-legend" x="390" y="103">{view.laps.lap}</text>
  </>;
}

export function LapDetail({ laps, rows, chosen, cells, draft }: DiagramData & { laps: LapSettings }) {
  const at = Math.max(0, rows.findIndex(r => r.id === chosen)), row = rows[at];
  const cell = row.column ? cells.get(row.column) : undefined;
  const raw = draft && draft.column === row.column && draft.before !== draft.text ? draft.text.trim() : undefined;
  const pending = raw !== undefined && (!raw || previewNumber(raw, laps.decimal));
  const state = pending ? 'Draft · ' : raw !== undefined || cell?.state === 'refused' ? 'Last accepted · ' : '';
  const text = pending ? raw : cell?.state === 'refused' ? cell.held : cell?.open ?? cell?.text;
  const automatic = at < 3 && !text;
  const value = automatic ? automaticLength(laps, at) : at === 3 ? text || row.blank :
    at === 4 ? row.value + ' ' + row.unit : text + 'd';
  // Illustrative geometry only. The host supplies the actual multiples and the fixed minimum.
  const multiple = automatic ? laps.defaults[at].small : Number(text?.replace(laps.decimal, '.'));
  const view = { at, laps, value, automatic, multiple: Number.isFinite(multiple) ? multiple : 0 };
  const caption = at === 0 && automatic ? laps.materials : laps.captions[at];
  return <SettingDiagram name={row.name} value={value} state={state} caption={caption}>
    <div className="cover-plots lap-plots" data-lap-view={at}>
      <svg viewBox="0 0 600 162" fill="none" strokeLinejoin="round" role="img"
        aria-label={[laps.labels[at], at === 3 ? laps.offset : laps.lap, value].join(', ')}>
        {at === 1 ? <Spiral view={view} /> : at === 2 ? <Ring view={view} /> : <Straight view={view} />}
      </svg>
    </div>
    {at < 3 && caption !== laps.materials && <div className="lap-materials">{laps.materials}</div>}
  </SettingDiagram>;
}
