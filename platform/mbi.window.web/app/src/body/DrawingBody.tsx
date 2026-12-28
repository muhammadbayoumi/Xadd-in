import { useMemo } from 'react';
import type { ToPage } from '../host';
import { Drawings } from '../pane/Drawings';

type Parts = ToPage['drawing']['parts'];

// The original viewBox is the sheet in millimetres. Keep the paper inside the SVG so it moves with the ink.
// Scenes have their own scale limit and no paper edge.
function paper(part: Parts[number]) {
  const head = part.svg.slice(0, part.svg.indexOf('>') + 1);
  const box = /viewBox="([^"]+)"/.exec(head);
  if (!box || head.includes('data-most=')) return part;
  const [x, y, w, h] = box[1].split(' ').map(Number);
  const edge = `<path class="sheet-paper" d="M${x} ${y}h${w}v${h}H${x}Z"/>`;
  return { ...part, svg: head.replace('<svg ', '<svg class="sheet" ') + edge + part.svg.slice(head.length) };
}

export function DrawingBody({ pane, parts, open }: {
  pane: ToPage['pane']; parts: Parts; open: ToPage['frame']['open'];
}) {
  const sheets = useMemo(() => parts.map(paper), [parts]);
  return <div className="drawing-body">
    <Drawings pane={pane} parts={sheets} open={open} visible />
  </div>;
}
