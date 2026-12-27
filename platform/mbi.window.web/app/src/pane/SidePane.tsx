import { on } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import { show as showBody } from '../body/PageBody';
import { Drawings } from './Drawings';
import './pane.css';

interface Shown {
  pane: ToPage['pane'] | null;
  parts: ToPage['drawing']['parts'];
  visible: boolean;
}

function Panel({ pane, parts, visible }: Shown) {
  if (!pane && !parts.length) return null;
  const key = JSON.stringify([pane?.tab, pane?.view, pane?.choice?.chosen, pane && parts.map(part => part.caption)]);
  return <div className="pane-content" data-alone={!pane || undefined} hidden={!visible}>
    <Drawings key={key} pane={pane} parts={parts} />
  </div>;
}

export const [SidePane, showPane] = place<Shown>({ pane: null, parts: [], visible: false }, Panel);

// The gallery sends just a sheet or the words that take its place.
let alone = true;
export function showingWords() {
  if (alone) showPane({ visible: false });
}
on('pane', pane => {
  alone = false;
  showPane({ pane, visible: true });
});
on('drawing', ({ parts }) => {
  if (alone) showBody({ words: '', tables: null });
  showPane({ parts, visible: true });
});
