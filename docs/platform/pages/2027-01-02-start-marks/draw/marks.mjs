// Drawn after Lucide's tag, receipt-text, calculator and route; the bridge and the ticked road are this session's own.
const p = d => ({ tag: 'path', fields: { d } }), c = (cx, cy, r) => ({ tag: 'circle', fields: { cx, cy, r } });
export const marks = {
  rebarx: ['M2 6.5h14.6', 'M2 10.5h11.6', 'M6.5 2v12.4', 'M11 2v10.6', 'M3 16Q5.4 13.8 7.6 14.8Q9 12 11.6 12.6Q12 9.4 14.4 9Q14.6 6 17.2 5.8Q17 4 18 3H21V21H3Z'].map(p),
  tag: [p('M12.586 2.586A2 2 0 0 0 11.172 2H4a2 2 0 0 0-2 2v7.172a2 2 0 0 0 .586 1.414l8.704 8.704a2.426 2.426 0 0 0 3.42 0l6.58-6.58a2.426 2.426 0 0 0 0-3.42z'), c('7.5', '7.5', '.5')],
  bill: ['M4 2v20l2-1 2 1 2-1 2 1 2-1 2 1 2-1 2 1V2l-2 1-2-1-2 1-2-1-2 1-2-1-2 1Z', 'M14 8H8', 'M16 12H8', 'M13 16H8'].map(p),
  calculator: [{ tag: 'rect', fields: { x: '4', y: '2', width: '16', height: '20', rx: '2' } }, ...['M8 6h8', 'M16 14v4', 'M16 10h.01', 'M12 10h.01', 'M8 10h.01', 'M12 14h.01', 'M8 14h.01', 'M12 18h.01', 'M8 18h.01'].map(p)],
  // The calculator for 16 px: the same body and display, with four keys in place of ten.
  small: [{ tag: 'rect', fields: { x: '4', y: '2', width: '16', height: '20', rx: '2' } }, ...['M4 8.5h16', 'M8 13h2', 'M14 13h2', 'M8 17.5h2', 'M14 17.5h2'].map(p)],
  bridge: ['M2 7h20', 'M4 7v12', 'M20 7v12', 'M4 19a8 8 0 0 1 16 0', 'M8 7v5', 'M12 7v4', 'M16 7v5'].map(p),
  route: [c('6', '19', '3'), p('M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15'), c('18', '5', '3')],
  stations: ['M3 21C5 11 11 5 21 3', 'M2.2 13.2l6.4 3', 'M7.4 6.6l4.6 5.4', 'M14.6 2.4l2 6.8'].map(p),
};
