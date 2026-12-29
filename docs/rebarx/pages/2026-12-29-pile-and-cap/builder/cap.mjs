// The example cap, and its drawings in the drawing's own colour roles. The numbers are the study's
// (docs/rebarx/studies/2026-12-29-pile-cap-reinforcement/cap_model.py): 5,100 x 5,100 x 1,500 over four piles of 1,200.
export const cap = { size: 5100, h: 1500, cover: 50, embed: 100, pile: 1200, spacing: 3600, column: 900, project: 1000, bottom: [25, 150, 450], top: [16, 200, 300], side: [16, 200], levels: 6, starters: [16, 25] };
export const across = (d, s) => Math.ceil((cap.size - 2 * cap.cover - d) / s) + 1;
// Bars take a colour by size, as RebarX's sheets do: 25 mm the first, 16 mm the second.
export const ink = 'var(--drawing-ink)', note = 'var(--drawing-annotation,var(--drawing-ink))', steel = 'var(--drawing-bar-1,var(--drawing-ink))', thin = 'var(--drawing-bar-2,var(--drawing-ink))';
export const r = (value) => Math.round(value * 100) / 100;
export const line = (x1, y1, x2, y2, colour, width, dash) => `<path stroke="${colour}" stroke-width="${width}"${dash ? ` stroke-dasharray="${dash}"` : ''} d="M${r(x1)} ${r(y1)}L${r(x2)} ${r(y2)}"/>`;
export const box = (x, y, w, h, colour, width, dash) => `<path stroke="${colour}" stroke-width="${width}"${dash ? ` stroke-dasharray="${dash}"` : ''} d="M${r(x)} ${r(y)}h${r(w)}v${r(h)}h${r(-w)}Z"/>`;
export const concrete = (x, y, w, h) => `<path fill="var(--drawing-concrete,var(--drawing-ink))" fill-opacity="0.35" d="M${r(x)} ${r(y)}h${r(w)}v${r(h)}h${r(-w)}Z"/>`;
export const words = (x, y, text, anchor = 'middle', turn) => `<text x="${r(x)}" y="${r(y)}" font-size="3.1" text-anchor="${anchor}" fill="${note}"${turn ? ` transform="rotate(-90 ${r(x)} ${r(y)})"` : ''}>${text}</text>`;
export const ring = (x, y, q, more) => `<path ${more} d="M${r(x - q)} ${r(y)}a${r(q)} ${r(q)} 0 1 0 ${r(2 * q)} 0a${r(q)} ${r(q)} 0 1 0 ${r(-2 * q)} 0Z"/>`;
export const whole = (w, h, body) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${w} ${h}" data-most="20000" data-at="0 0" fill="none" font-family="Segoe UI">${body}</svg>`;

/** What stands on the cap: the example's column, or a round pier (bridge.mjs). */
const square = { size: cap.column, count: cap.starters[0], bar: cap.starters[1], project: cap.project };

/** The bottom mat from above. Without piles nothing of them is drawn, and nothing says that they are missing. */
export function plan(linked, on = square) {
  const k = 75 / cap.size, x0 = 9, y0 = 5, X = (x) => x0 + (x + cap.size / 2) * k, Y = (y) => y0 + (cap.size / 2 - y) * k, half = cap.size / 2, i = half - cap.cover;
  const [d, s, leg] = cap.bottom, n = across(d, s), place = (at) => -i + d / 2 + at * (2 * i - d) / (n - 1);
  let b = concrete(X(-half), Y(half), cap.size * k, cap.size * k) + box(X(-half), Y(half), cap.size * k, cap.size * k, ink, 0.45);
  if (linked) for (const x of [-1, 1]) for (const y of [-1, 1]) b += ring(X(x * cap.spacing / 2), Y(y * cap.spacing / 2), cap.pile / 2 * k, `stroke="${note}" stroke-width="0.25" stroke-dasharray="1.6 1.1"`) + words(X(x * cap.spacing / 2), Y(y * cap.spacing / 2) + 4.5, `P-00${y > 0 ? (x < 0 ? 1 : 2) : (x < 0 ? 3 : 4)}`);
  b += on.round ? ring(X(0), Y(0), on.size / 2 * k, `stroke="${ink}" stroke-width="0.35"`) : box(X(-on.size / 2), Y(on.size / 2), on.size * k, on.size * k, ink, 0.35);
  for (const at of [0, n - 1]) { b += line(X(-i), Y(place(at)), X(i), Y(place(at)), steel, 0.5); b += line(X(place(at)), Y(-i), X(place(at)), Y(i), steel, 0.5); }
  const y = place(12), x = place(12);   // one bar of each layer, whole, with its legs laid flat
  b += `<path stroke="${steel}" stroke-width="0.8" d="M${r(X(-i))} ${r(Y(y + leg))}V${r(Y(y))}H${r(X(i))}V${r(Y(y + leg))}"/><path stroke="${steel}" stroke-width="0.8" d="M${r(X(x + leg))} ${r(Y(-i))}H${r(X(x))}V${r(Y(i))}H${r(X(x + leg))}"/>`;
  b += words(X(480), Y(y) + 4, `${n} H${d}-01 @ ${s}`) + words(X(x) - 1.3, Y(620), `${n} H${d}-01 @ ${s}`, 'middle', true);
  b += line(X(-half), Y(-half) + 5, X(half), Y(-half) + 5, note, 0.2) + words(X(0), Y(-half) + 9, String(cap.size)) + line(X(-half) - 3, Y(-half), X(-half) - 3, Y(half), note, 0.2) + words(X(-half) - 4.3, Y(0), String(cap.size), 'middle', true);
  return whole(88, 92, b);
}

/** A section through the piles. Without them the mat rests at 75 mm. */
export function section(linked, on = square) {
  const k = 75 / cap.size, x0 = 4, high = cap.h + on.project, face = on.size / 2, y0 = 5, half = cap.size / 2, i = half - cap.cover, X = (x) => x0 + (x + half) * k, Y = (z) => y0 + (high - z) * k;
  const [d, s, leg] = cap.bottom, [td, ts, tleg] = cap.top, zb = (linked ? cap.embed : 75) + d / 2, zt = cap.h - cap.cover - td / 2, n = across(d, s), m = across(td, ts);
  let b = concrete(X(-half), Y(cap.h), cap.size * k, cap.h * k) + box(X(-half), Y(cap.h), cap.size * k, cap.h * k, ink, 0.45);
  b += `<path stroke="${ink}" stroke-width="0.35" d="M${r(X(-face))} ${r(Y(cap.h))}V${r(Y(high - 150))}M${r(X(face))} ${r(Y(cap.h))}V${r(Y(high - 150))}"/>`;
  if (linked) for (const p of [-cap.spacing / 2, cap.spacing / 2]) b += `<path stroke="${note}" stroke-width="0.3" d="M${r(X(p - 600))} ${r(Y(-500))}V${r(Y(cap.embed))}H${r(X(p + 600))}V${r(Y(-500))}"/>` + [-500, -250, 0, 250, 500].map((q) => line(X(p + q), Y(-500), X(p + q), Y(1100), note, 0.2)).join('');
  const bent = (z, up, colour) => `<path stroke="${colour}" stroke-width="0.7" d="M${r(X(-i))} ${r(Y(z + up))}V${r(Y(z))}H${r(X(i))}V${r(Y(z + up))}"/>`;
  b += bent(zb, leg, steel) + bent(zt, -tleg, thin);
  for (let j = 0; j < n; j++) b += ring(X(-i + d / 2 + j * (2 * i - d) / (n - 1)), Y(zb + d) - 0.2, 0.42, `fill="${steel}"`);
  for (let j = 0; j < m; j++) b += ring(X(-i + td / 2 + j * (2 * i - td) / (m - 1)), Y(zt - td) + 0.2, 0.36, `fill="${thin}"`);
  for (let j = 1; j <= cap.levels; j++) for (const side of [-1, 1]) b += ring(X(side * (i - 30)), Y(zb + 38 + j * (zt - zb - 64) / (cap.levels + 1)), 0.45, `fill="${thin}"`);
  for (const side of [-1, 1]) { b += `<path stroke="${steel}" stroke-width="0.6" d="M${r(X(side * (face - 70)))} ${r(Y(high))}V${r(Y(zb + 60))}H${r(X(side * (face + 330)))}"/>`; b += line(X(side * face * 0.29), Y(high), X(side * face * 0.29), Y(zb + 60), steel, 0.6); }
  const under = linked ? -500 : 0;
  b += words(X(face + 110), Y(cap.h + 620), `${on.count} H${on.bar}-04`, 'start') + words(X(-half), Y(cap.h) - 1.6, `${m} H${td}-02 @ ${ts}`, 'start') + words(X(0), Y(0) + 4.2, `${n} H${d}-01 @ ${s}`);
  b += line(X(half) + 2.5, Y(0), X(half) + 2.5, Y(cap.h), note, 0.2) + words(X(half) + 6, Y(cap.h / 2), String(cap.h), 'middle', true);
  return whole(88, r(Y(under) + 8), b);
}
