import { useId, useLayoutEffect, useRef, useState } from 'react';
import type { CoverSettings } from '../messages';

type Sample = CoverSettings['side'];
const ink = 'var(--color-foreground)';
const muted = 'var(--color-muted-foreground)';
const accent = 'var(--color-brand-link)';
const y = 81, fullRadius = 68, fullX = 121;
const detailX = 93, detailRadius = 74, face = 154;

function sideGeometry(sample: Sample, value: number | undefined) {
  const radius = sample.diameter / 2;
  // A dashed outline locates the variable part when the setting has no number.
  const gap = value ?? radius * .15;
  const outer = radius - gap;
  const pitch = outer - sample.spiral - sample.longitudinal / 2;
  const fits = gap >= 0 && outer > sample.ringInset + sample.ring / 2 &&
    pitch * Math.sin(Math.PI / sample.count) >= sample.longitudinal / 2;
  const overview = fullRadius / radius;
  // Keep the same zoom for everyday values. Zoom out for a wider strip.
  const zoom = Math.min(.73, 126 / (gap + sample.ringInset + sample.ring / 2));
  return { sample, radius, value, gap, outer, pitch, fits, overview, zoom };
}
type Geometry = ReturnType<typeof sideGeometry>;

// A cut member is solid. In the detail, trace both faces of each curved member
// separately so its width does not double as an annotation line weight.
function Hoop({ r, diameter, spiral, detail, variable }: {
  r: number; diameter: number; spiral?: boolean; detail: boolean; variable: boolean;
}) {
  const outline = detail && !variable;
  return <g fill="none" stroke={ink} strokeLinecap="butt">
    <circle data-spiral={spiral ? '' : undefined} data-ring={!spiral ? '' : undefined}
      r={r} strokeWidth={diameter} strokeDasharray={variable ? '4 4' : undefined}
      strokeOpacity={outline ? (spiral ? .36 : .13) : (spiral ? .95 : .56)} />
    {outline && <g className="side-edges" strokeOpacity={spiral ? .95 : .6}>
      <circle r={r + diameter / 2} strokeWidth={spiral ? 1.4 : 1} />
      <circle r={r - diameter / 2} strokeWidth={spiral ? 1.15 : 1} />
    </g>}
  </g>;
}

function Section({ g, x, detail = false }: { g: Geometry; x: number; detail?: boolean }) {
  const { radius, value, gap, outer, pitch, sample } = g;
  const scale = detail ? g.zoom : g.overview;
  const variable = value === undefined;
  return <g transform={`translate(${x} ${y})`} fill={ink}>
    <circle r={radius * scale} fillOpacity=".045" />
    {!variable && gap > 0 && <circle data-band="" r={(radius - gap / 2) * scale}
      stroke={accent} strokeOpacity=".24" strokeWidth={gap * scale} fill="none" />}
    <g opacity={variable ? .48 : 1}>
      <Hoop spiral detail={detail} variable={variable}
        r={(outer - sample.spiral / 2) * scale} diameter={sample.spiral * scale} />
      <Hoop detail={detail} variable={variable}
        r={(outer - sample.ringInset) * scale} diameter={sample.ring * scale} />
      {Array.from({ length: sample.count }, (_, i) => <circle key={i} data-longitudinal=""
        transform={`rotate(${i * 360 / sample.count})`} cx={pitch * scale} r={sample.longitudinal / 2 * scale} />)}
    </g>
    <circle data-face="" r={radius * scale} stroke={ink} strokeOpacity=".94" strokeWidth="1.2" fill="none" />
  </g>;
}

function Plan({ g }: { g: Geometry }) {
  // Project the exact boundary of the detail bubble back onto the overview.
  const ratio = g.overview / g.zoom;
  const x = fullX + fullRadius - (face - detailX) * ratio, r = detailRadius * ratio;
  return <>
    <path className="side-axes" d="M44 81H198M121 4V158" stroke={muted} strokeOpacity=".58" strokeWidth=".8"
      strokeDasharray="12 3 2 3" strokeLinecap="butt" />
    <Section g={g} x={fullX} />
    <Callout x={x} cy={y} r={r} mark={g.sample.mark} />
  </>;
}

function Callout({ x, cy, r, mark }: { x: number; cy: number; r: number; mark: string }) {
  return <>
    <g className="side-note" stroke={accent} strokeWidth="1.1">
      <circle cx={x} cy={cy} r={r} strokeDasharray="4 3" />
      <path d={`M${x + r * Math.SQRT1_2} ${cy - r * Math.SQRT1_2} L${x + 47} 34 H233`} />
      <circle cx="245" cy="34" r="12" />
    </g>
    <text data-detail-mark="" x="245" y="39" fontSize="14" fill={accent}>{mark}</text>
  </>;
}

// Match the drawing core in device-independent pixels. Zooming steel should
// not thicken leaders or turn the end ticks into a heavy pair of slashes.
function Dimension({ span, value, label, vertical }: { span: number; value?: number; label: string; vertical?: boolean }) {
  const group = useRef<SVGGElement>(null);
  const figure = useRef<SVGTextElement>(null);
  const [scale, setScale] = useState(1);
  const [tail, setTail] = useState(254);
  useLayoutEffect(() => {
    const svg = group.current!.ownerSVGElement!;
    const observe = new ResizeObserver(([entry]) => {
      const { width, height } = entry.contentRect;
      if (width && height) setScale(Math.min(width / 268, height / 162));
    });
    observe.observe(svg);
    return () => observe.disconnect();
  }, []);
  useLayoutEffect(() => {
    const text = figure.current!;
    const fit = () => {
      const box = text.getBBox();
      if (box.width) setTail(Math.min(265, box.x + box.width + 3));
    };
    fit();
    const watch = new ResizeObserver(fit);
    watch.observe(text);
    return () => watch.disconnect();
  }, [label]);
  const tick = 4 / scale, end = (x: number, cy: number) => `M${x - tick} ${cy + tick}L${x + tick} ${cy - tick}`;
  const measured = value !== undefined && span * scale >= 12;
  const x1 = vertical ? 123 : face - span, x2 = vertical ? x1 : face;
  const y1 = vertical ? y - span / 2 : y, y2 = vertical ? y + span / 2 : y;
  const middle = (x1 + x2) / 2;
  const split = label.lastIndexOf(' ');
  return <g ref={group}>
    <g className="side-note" stroke={accent} strokeWidth="1" strokeLinecap="butt" data-measure={value}>
      {measured ? <>
        {vertical && <path d={`M85 ${y1}H129M85 ${y2}H129`} />}
        <line x1={x1} y1={y1} x2={x2} y2={y2} />
        <path data-leader="" d={`M${x2} ${y}H${tail}`} />
        <path data-ticks="" d={end(x1, y1) + end(x2, y2)} strokeWidth="1.6" />
      </> : <>
        <path data-leader="" d={`M${vertical ? 81 : middle} ${y}H${tail}`} />
        <circle cx={vertical ? 81 : middle} cy={y} r="2" fill={accent} />
      </>}
    </g>
    <text ref={figure} className="side-figure" x={value === undefined ? 170 : 182} y="75" textAnchor="start"
      fontSize={value === undefined ? 14 : label.length > 10 ? 12 : label.length > 9 ? 14 : 17} fill={accent}>
      {value === undefined || split < 0 ? label :
        <>{label.slice(0, split)}<tspan fontSize=".8em" fontWeight="500">{label.slice(split)}</tspan></>}
    </text>
  </g>;
}

function CloseUp({ g, label }: { g: Geometry; label: string }) {
  const clip = useId();
  const { radius, outer, value, gap, zoom, sample } = g;
  const x = face - radius * zoom;
  // The dots land on the curved surfaces, not on the centreline of the steel.
  const at = (r: number, dy: number) => x + Math.sqrt(Math.max(0, (r * zoom) ** 2 - dy ** 2));
  const out = at(radius, 31), dy = Math.min(34, outer * zoom * .65);
  const inside = at(outer, dy);
  return <>
    <defs><clipPath id={clip}><circle cx={detailX} cy={y} r={detailRadius} /></clipPath></defs>
    <g clipPath={`url(#${clip})`}><Section g={g} x={x} detail /></g>
    <g className="side-note" stroke={muted} strokeWidth="1">
      <circle cx={detailX} cy={y} r={detailRadius} strokeOpacity=".62" strokeWidth=".85" />
      <path d={`M${out} 50L171 31H177 M${inside} ${y + dy}L${inside + 17} 132H177`} />
      <circle cx={out} cy="50" r="2" fill={ink} stroke="none" />
      <circle cx={inside} cy={y + dy} r="2" fill={ink} stroke="none" />
    </g>
    <g fontSize="14" className="side-leaders">
      <text x="182" y="36" textAnchor="start">{sample.face}</text>
      <text x="182" y="137" textAnchor="start">{sample.outer}</text>
    </g>
    <Dimension span={gap * zoom} value={value} label={label} />
  </>;
}

// The toe view and its circular crop use the same projection of the source paths.
function Toe({ cover, g, bottom, label, detail }: {
  cover: CoverSettings; g: Geometry; bottom: number; label: string; detail: boolean;
}) {
  const clip = useId(), cage = useId();
  const foot = 150, centre = 115, top = 10, scale = 64 / g.radius;
  const end = foot - bottom * scale;
  const wide = g.outer * scale / 19.8;
  // Centre the vertical dimension on the gap beside the last visible shaft.
  const ratio = Math.min(.73, 95 / Math.max(1, bottom)) / scale;
  const x = centre + 18.266 * wide + (detailX - 81) / ratio;
  const cy = (foot + end) / 2, span = (foot - end) * ratio;
  const scene = <>
    <rect x="51" y={top} width="128" height={foot - top} fill={ink} fillOpacity=".045" />
    {bottom > 0 && <rect data-band="" x="51" width="128" y={end} height={foot - end} fill={accent} fillOpacity=".24" />}
    <defs><clipPath id={cage}><rect x="51" y={top} width="128" height={end - top} /></clipPath></defs>
    <g clipPath={`url(#${cage})`}>
      <g transform={`translate(${centre} ${end}) scale(${wide} 2.56) translate(-525.128 -147.376)`}>
        {cover.toe.map(({ width, dash, d }, i) =>
          <path key={i} d={d} stroke={ink} strokeOpacity={dash ? .42 : .9} strokeWidth={width}
            strokeDasharray={dash} strokeLinecap="butt" />)}
      </g>
    </g>
    <path className="side-axes" stroke={ink} strokeWidth="1.2"
      d="M51 10V150H179V10M41 10H110L113 7L117 13L120 10H189" />
  </>;
  if (!detail) return <>{scene}<Callout x={x} cy={cy} r={detailRadius / ratio} mark={g.sample.mark} /></>;
  return <>
    <defs><clipPath id={clip}><circle cx={detailX} cy={y} r={detailRadius} /></clipPath></defs>
    <g clipPath={`url(#${clip})`}>
      <g data-toe-view="" transform={`translate(${detailX} ${y}) scale(${ratio}) translate(${-x} ${-cy})`}>{scene}</g>
    </g>
    <g className="side-note" stroke={muted} strokeWidth="1">
      <circle cx={detailX} cy={y} r={detailRadius} strokeOpacity=".62" strokeWidth=".85" />
      <path d={`M81 ${y - span / 2}L150 26H177 M81 ${y + span / 2}L150 136H177`} />
      <circle cx="81" cy={y - span / 2} r="2" fill={ink} stroke="none" />
      <circle cx="81" cy={y + span / 2} r="2" fill={ink} stroke="none" />
    </g>
    <g fontSize="14" className="side-leaders">
      <text x="182" y="31" textAnchor="start">{cover.bottom.end}</text>
      <text x="182" y="141" textAnchor="start">{cover.bottom.face}</text>
    </g>
    <Dimension vertical span={span} value={bottom} label={label} />
  </>;
}

export function CoverViews({ cover, value, bottom, label }: {
  cover: CoverSettings; value?: number; bottom?: number; label: string;
}) {
  const g = sideGeometry(cover.side, value);
  const toe = bottom !== undefined;
  if (!g.fits || (toe && !(bottom >= 0 && bottom <= 500)))
    return <div className="side-unavailable" role="status"><b>{label}</b>{toe ? cover.bottom.outside : cover.side.outside}</div>;
  const titles = toe ? [cover.labels[1], cover.bottom.title] : [cover.labels[0], cover.side.title];
  const notes = toe ? [cover.bottom.end, cover.bottom.face] : [cover.side.face, cover.side.outer];
  return <><div className="cover-plots side-plots">
    {titles.map((title, i) => <div key={title} data-highlight={i === 1 || undefined}>
      <svg viewBox="0 0 268 162" fill="none" strokeLinecap="round" strokeLinejoin="round"
        role="img" aria-label={[title, label, ...(i ? notes : [])].join(', ')}>
        {toe ? <Toe cover={cover} g={g} bottom={bottom} label={label} detail={i === 1} /> :
          i ? <CloseUp g={g} label={label} /> : <Plan g={g} />}
      </svg>
      <div>{title}</div>
    </div>)}
  </div>
    {!toe && <ul className="side-key">{cover.side.steel.map((text, i) => <li key={text}>
      <svg aria-hidden="true" width="16" height="12" viewBox="0 0 16 12" fill={ink}>
        {i === 0 ? <circle cx="8" cy="6" r="4.5" /> :
          <g stroke={ink} strokeOpacity={i === 1 ? .95 : .6} fillOpacity={i === 1 ? .36 : .13}>
            <path d={i === 1 ? 'M0 3.5H16V8.5H0Z' : 'M0 1.5H16V10.5H0Z'} />
          </g>}
      </svg>{text}
    </li>)}</ul>}
  </>;
}
