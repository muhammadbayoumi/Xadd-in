// A sheet's scene, in paper millimetres, as one SVG. The page draws nothing of its own: every number comes from the scene.
const NS = 'http://www.w3.org/2000/svg', MM_PER_DIP = 25.4 / 96, HALO = 2 * MM_PER_DIP, FILL = 0.35;
const ASCENT = 2210 / 2048, DESCENT = 514 / 2048;
const DASH = { Dashed: [6, 4], DashDot: [8, 3, 2, 3], Phantom: [12, 3, 3, 3, 3, 3] };
const BOX = { TopLeft: [0, 0], TopCentre: [-.5, 0], TopRight: [-1, 0], MiddleLeft: [0, -.5], Centre: [-.5, -.5], MiddleRight: [-1, -.5], BottomLeft: [0, -1], BottomCentre: [-.5, -1], BottomRight: [-1, -1] };
const pen = document.createElement('canvas').getContext('2d'); pen.font = '1000px "Segoe UI"';
const widths = new Map(), width = t => { if (!widths.has(t)) widths.set(t, pen.measureText(t).width / 1000); return widths.get(t); };
const el = (name, attrs, parent) => { const e = document.createElementNS(NS, name); for (const k in attrs) if (attrs[k] != null) e.setAttribute(k, attrs[k]); parent?.append(e); return e; };
const n = v => +v.toFixed(3);
export function draw(scene) {
  const svg = el('svg', { viewBox: `0 0 ${scene.w} ${scene.h}`, class: 'sheet' }), Y = y => scene.h - y;
  const path = (p, close) => { let d = ''; for (let i = 0; i < p.length; i += 2) d += (i ? 'L' : 'M') + n(p[i]) + ' ' + n(Y(p[i + 1])); return close ? d + 'Z' : d; };
  const stroke = s => ({ 'data-r': s.r, 'data-e': s.e, 'stroke-width': s.w, fill: 'none', 'stroke-dasharray': DASH[s.k]?.map(d => n(d * MM_PER_DIP)).join(' '), 'stroke-linecap': s.k === 'Solid' ? 'round' : 'butt', 'stroke-linejoin': 'round', class: 'line' });
  for (const layer of scene.layers) {
    const g = el('g', { 'data-layer': layer.id }, svg);
    for (const s of layer.shapes) {
      if (s.t === 'line') el('path', { d: path(s.p, s.c), ...stroke(s) }, g);
      else if (s.t === 'arc') {
        if (Math.abs(s.g) >= 2 * Math.PI) el('circle', { cx: n(s.x), cy: n(Y(s.y)), r: s.d, ...stroke(s) }, g);
        else { const at = a => n(s.x + s.d * Math.cos(a)) + ' ' + n(Y(s.y + s.d * Math.sin(a))); el('path', { d: `M${at(s.s)}A${s.d} ${s.d} 0 ${Math.abs(s.g) > Math.PI ? 1 : 0} ${s.g > 0 ? 0 : 1} ${at(s.s + s.g)}`, ...stroke(s) }, g); }
      } else if (s.t === 'area') el('path', { d: s.p.map(l => path(l, true)).join(''), 'data-r': s.r, 'data-e': s.e, 'fill-rule': 'evenodd', 'fill-opacity': FILL, class: 'area' }, g);
      else if (s.t === 'mark') {
        const x = s.x, y = Y(s.y), r = s.d / 2;
        if (s.k === 'Dot') el('circle', { cx: n(x), cy: n(y), r: n(r), 'data-r': s.r, 'data-e': s.e, class: 'dot' }, g);
        else if (s.k === 'Ring') el('circle', { cx: n(x), cy: n(y), r: n(r), ...stroke({ ...s, k: 'Solid', w: s.w ?? .25 }) }, g);
        else el('path', { d: `M${n(x - r)} ${n(y)}H${n(x + r)}M${n(x)} ${n(y - r)}V${n(y + r)}`, ...stroke({ ...s, k: 'Solid', w: s.w ?? .25 }) }, g);
      } else if (s.t === 'text') {
        const lines = s.v.replace(/\r\n?/g, '\n').split('\n'), [across, down] = BOX[s.a], pitch = (ASCENT + DESCENT) * s.m, high = pitch * lines.length;
        const t = el('g', { transform: `translate(${n(s.x)} ${n(Y(s.y))})` + (s.o ? ` rotate(${-s.o * 180 / Math.PI})` : ''), 'data-e': s.e }, g);
        if (s.h) { const wide = Math.max(...lines.map(width)) * s.m; el('rect', { x: n(across * wide - HALO), y: n(down * high - HALO), width: n(wide + 2 * HALO), height: n(high + 2 * HALO), class: 'halo' }, t); }
        lines.forEach((v, i) => { if (v.trim()) el('text', { y: n(down * high + ASCENT * s.m + i * pitch), 'font-size': s.m, 'text-anchor': ['start', 'middle', 'end'][-across * 2], 'data-r': s.r, class: 'text' }, t).textContent = v; });
      }
    }
  }
  return svg;
}
