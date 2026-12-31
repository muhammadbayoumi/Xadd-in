import { useId, useLayoutEffect, useRef, useState } from 'react';
import type { LapSettings } from '../messages';
import { Callout, type DiagramData, previewNumber, SettingDiagram } from './SettingDiagram';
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

type View = { at: number; span: number; offset: number; laps: LapSettings; value: string; automatic: boolean };

// The two ends are in contact. Only their common length is tinted.
function Splice({ x, start, length, width, top, base }: {
  x: number; start: number; length: number; width: number; top: number; base: number;
}) {
  const end = start - length;
  return <g data-splice="" fill={ink} stroke={ink} strokeWidth={width > 4 ? 1.1 : .65}>
    <rect x={x - width} y={end} width={width} height={base - end} fillOpacity=".32" />
    <rect x={x} y={top} width={width} height={start - top} fillOpacity=".7" />
    <rect x={x - width} y={end} width={width * 2} height={length} fill={accent} fillOpacity=".3" stroke="none" />
  </g>;
}

// Front and rear halves of each turn meet at the sides of the cage.
function Elevation({ view }: { view: View }) {
  const { at, span, offset, laps } = view;
  const coil = at === 1, bundle = at === 3;
  const clip = useId();
  const turns = Array.from({ length: 9 }, (_, i) => 14 + 18 * i);
  const overlap = span * .44;
  return <>
    <clipPath id={clip}><rect x="28" y="12" width="174" height="138" /></clipPath>
    <path d="M113 3V159" stroke={muted} strokeWidth=".8" strokeDasharray="12 3 2 3" opacity=".65" />
    <g clipPath={'url(#' + clip + ')'} stroke={ink}>
      <g strokeWidth="1.05" strokeDasharray="4 3" opacity=".4">
        {turns.map(y => <path key={y} d={`M40 ${y} C40 ${y - 4} 186 ${y - 5} 186 ${y - 9}`} />)}
      </g>
      {[44, 58, 82, 109, 136, 160, 182].map(x => x !== 160 || coil ?
        <path key={x} d={'M' + x + ' 10V152'} strokeWidth="2.65" opacity=".52" /> : null)}
      {bundle ? <>
        <Splice x={156} start={81 + (offset + span) / 4} length={span / 2} width={2.6} top={8} base={154} />
        <Splice x={163} start={81 + (span - offset) / 4} length={span / 2} width={2.6} top={8} base={154} />
      </> : !coil && <Splice x={160} start={81 + overlap / 2} length={overlap} width={3} top={8} base={154} />}
      <g strokeWidth="1.55" opacity=".78">
        {turns.map(y => <path key={y} d={`M40 ${y} C40 ${y + 4} 186 ${y + 5} 186 ${y + 9}`} />)}
      </g>
      {coil && <g strokeLinecap="butt">
        <path d="M88 74L143 76" stroke={ink} strokeWidth="2" />
        <path d="M88 72L143 74M88 74L143 76" stroke={accent} strokeWidth="1.7" />
      </g>}
    </g>
    <path d="M27 12H107l4 -4l4 8l4 -4H199M27 150H107l4 -4l4 8l4 -4H199M30 12V150M196 12V150"
      stroke={ink} strokeWidth="1.1" opacity=".76" />
    <Callout x={coil ? 115 : 160} cy={coil ? 73 : 81} r={coil ? 31 : bundle ? 29 : 26} mark={laps.mark} />
  </>;
}

function RingPlan({ mark }: { mark: string }) {
  return <>
    <path d="M36 81H199M114 4V158" stroke={muted} strokeWidth=".8" strokeDasharray="12 3 2 3" opacity=".66" />
    <path d="M176.25 59.08 A66 66 0 0 1 114 147 A68 68 0 0 1 114 11 A70 70 0 0 1 180.02 104.27"
      stroke={ink} strokeWidth="3.8" strokeLinecap="butt" />
    <path d="M178.14 58.41 A68 68 0 0 1 178.14 103.59" stroke={accent} strokeWidth="7.5" opacity=".5" />
    <Callout x={179} cy={81} r={26} mark={mark} />
  </>;
}

type Point = [number, number];

// One screen-size end tick in both the preview and the enlarged view.
function Measure({ a, b, line, extensions, lead }: {
  a: Point; b: Point; line?: string; extensions: string; lead: string;
}) {
  const group = useRef<SVGGElement>(null);
  const [tick, setTick] = useState(4);
  useLayoutEffect(() => {
    const svg = group.current!.ownerSVGElement!;
    const watch = new ResizeObserver(([entry]) => {
      const { width, height } = entry.contentRect;
      if (width && height) setTick(4 / Math.min(width / 268, height / 162));
    });
    watch.observe(svg);
    return () => watch.disconnect();
  }, []);
  const slash = ([x, y]: Point) => `M${x - tick} ${y + tick}l${2 * tick} ${-2 * tick}`;
  return <g className="side-note" data-lap-measure="" ref={group} stroke={accent} strokeWidth="1" strokeLinecap="butt">
    <path d={extensions} />
    {line ? <path d={line} /> : <line x1={a[0]} y1={a[1]} x2={b[0]} y2={b[1]} />}
    <path d={lead} />
    <path data-ticks="" d={slash(a) + slash(b)} strokeWidth="1.6" />
  </g>;
}

function StraightDetail({ view, clip }: { view: View; clip: string }) {
  const { at, span, offset } = view;
  const bundle = at === 3, x = 125;
  const start = 81 + (span + offset) / 2, end = start - (bundle ? offset : span);
  const first = bundle ? 52 : 78, second = bundle ? 88 : first;
  return <>
    <g clipPath={clip}>
      <rect x={first - 11} y={end} width={x - first + 11} height={start - end} fill={accent} opacity=".12" />
      <Splice x={first} start={start} length={span} width={10} top={0} base={162} />
      {bundle && <Splice x={second} start={end} length={span} width={10} top={0} base={162} />}
    </g>
    <Measure a={[x, end]} b={[x, start]} extensions={`M${second + (bundle ? 13 : 3)} ${end} H131M${first + 13} ${start} H131`}
      lead={`M125 ${(start + end) / 2}H145L159 81H253`} />
  </>;
}

function CurvedDetail({ view, clip }: { view: View; clip: string }) {
  const { span } = view;
  const axis = -106, r = 186, sweep = span / (2 * r);
  const point = (radius: number, angle: number): Point =>
    [axis + radius * Math.cos(angle), 81 + radius * Math.sin(angle)];
  const arc = (radius: number, from: number, to: number) =>
    `M${point(radius, from)}A${radius} ${radius} 0 0 1 ${point(radius, to)}`;
  const a = point(231, -sweep), b = point(231, sweep);
  return <>
    <g clipPath={clip} strokeLinecap="butt">
      {[r - 5, r + 5].map((radius, i) => <g key={i}>
        <path d={arc(radius, i ? -.6 : -sweep, i ? sweep : .6)} stroke={ink} strokeWidth="10" opacity={i ? .7 : .32} />
        <path d={arc(radius - 5, i ? -.6 : -sweep, i ? sweep : .6) + arc(radius + 5, i ? -.6 : -sweep, i ? sweep : .6)}
          stroke={ink} strokeWidth="1.1" />
        <path d={arc(radius, -sweep, sweep)} stroke={accent} strokeWidth="10" opacity=".45" />
      </g>)}
      <path d={arc(212, -sweep, sweep)} stroke={accent} strokeWidth="36" opacity=".12" />
    </g>
    <Measure a={a} b={b} line={arc(231, -sweep, sweep)}
      extensions={`M${point(r + 2, -sweep)}L${point(237, -sweep)}M${point(r + 12, sweep)}L${point(237, sweep)}`}
      lead="M125 81H253" />
  </>;
}

function SpiralDetail({ view, clip }: { view: View; clip: string }) {
  const left = 80 - view.span / 2, right = 80 + view.span / 2;
  return <>
    <g clipPath={clip}>
      <path d="M29 5V156M131 5V156" stroke={ink} opacity=".21" strokeWidth="8" />
      <g transform="rotate(10 80 81)">
        <rect x={left} y={54} width={view.span} height={46} fill={accent} opacity=".12" />
        <g fill={ink} stroke={ink} strokeWidth="1.1">
          <rect x="-5" y={90} width={right + 5} height="10" fillOpacity=".4" />
          <rect x={left} y={100} width={174 - left} height="10" fillOpacity=".72" />
          <rect x={left} y={90} width={view.span} height={20} fill={accent} fillOpacity=".3" stroke="none" />
        </g>
      </g>
    </g>
    <g transform="rotate(10 80 81)">
      <Measure a={[left, 54]} b={[right, 54]} extensions={`M${left} 97V48M${right} 87V48`}
        lead={`M${right} 54H145L157.8 67.3`} />
    </g>
    <path d="M159 81H253" stroke={accent} vectorEffect="non-scaling-stroke" />
  </>;
}

function Detail({ view }: { view: View }) {
  const id = useId(), clip = 'url(#' + id + ')';
  const { at, laps, automatic, value } = view;
  const { small, large } = laps.defaults[at] ?? {};
  const split = automatic && large && small !== large;
  const label = at === 3 ? laps.offset : at === 4 ? laps.labels[4] : laps.lap;
  return <>
    <clipPath id={id}><circle cx="81" cy="81" r="74" /></clipPath>
    <circle cx="81" cy="81" r="74" stroke={muted} strokeOpacity=".7" fill={ink} fillOpacity=".04" />
    {at === 1 ? <SpiralDetail view={view} clip={clip} /> : at === 2 ? <CurvedDetail view={view} clip={clip} /> :
      <StraightDetail view={view} clip={clip} />}
    <g className="lap-values">
      {split ? <>
        <text x="164" y="50" textAnchor="start" fill={accent}>{small}d</text>
        <text x="164" y="70" textAnchor="start">{laps.below}</text>
        <text x="164" y="105" textAnchor="start" fill={accent}>{large}d</text>
        <text x="164" y="125" textAnchor="start">{laps.from}</text>
      </> : <>
        <text x="164" y="74" textAnchor="start" fill={accent} textLength={value.length > 9 ? 91 : undefined}
          lengthAdjust="spacingAndGlyphs">{value}</text>
        <text x="164" y="101" textAnchor="start">{label}</text>
      </>}
    </g>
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
  const span = at === 3 ? 42 : !Number.isFinite(multiple) ? 76 : Math.max(34, Math.min(104, 1.15 * multiple));
  const offset = at === 3 ? span * (value === laps.stagger[1] ? 1 : 1.3) : 0;
  const view = { at, span, offset, laps, value, automatic };
  const title = 'Detail ' + laps.mark + ' · ' + (at === 3 ? laps.offset : at === 4 ? laps.lap : row.name);
  const caption = at === 0 && automatic ? laps.materials : laps.captions[at];
  return <SettingDiagram name={row.name} value={value} state={state} caption={caption}>
    <div className="cover-plots side-plots lap-plots" data-lap-view={at}>
      {[laps.labels[at], title].map((label, i) => <div key={label} data-highlight={i === 1 || undefined}>
        <svg viewBox="0 0 268 162" fill="none" strokeLinejoin="round" role="img" aria-label={label + ', ' + value}>
          {i ? <Detail view={view} /> : at === 2 ? <RingPlan mark={laps.mark} /> : <Elevation view={view} />}
        </svg>
        <div>{label}</div>
      </div>)}
    </div>
    {at < 3 && caption !== laps.materials && <div className="lap-materials">{laps.materials}</div>}
  </SettingDiagram>;
}
