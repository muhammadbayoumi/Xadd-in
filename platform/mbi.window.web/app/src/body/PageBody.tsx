import { showingBody } from '../pane/SidePane';
import { DrawingBody } from './DrawingBody';
import type { ToPage } from '../host';
import { on } from '../host';
import { place } from '../place';
import { dropKeys } from './rowPress';
import { takeRecord, takeTopic } from './record/record';
import { TablesPane, tableOf } from './TablesPane';
import './body.css';

// What the page shows. The words go in as text, never as markup.
interface View {
  open: ToPage['frame']['open'];
  pane: ToPage['pane'] | null;
  parts: ToPage['drawing']['parts'];
  words: string;
  /** The page whose tables are shown, and their ids; null while something else is. */
  tables: { page: string; ids: string[] } | null;
}

function Body({ words, tables, pane, parts, open }: View) {
  if (pane) return <DrawingBody pane={pane} parts={parts} open={open} />;
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <div className="body">
    <p id="words" role="status">{words}</p>
    {tables && <TablesPane page={tables.page} tables={tables.ids} />}
  </div>;
}

export const [PageBody, show] = place<View>({ words: '', tables: null, open: null, pane: null, parts: [] }, Body);

// The text goes in as text, never as markup.
on('words', ({ text }) => { if (text) dropKeys(); showingBody(); show({ pane: null, parts: [], words: text, tables: null }); });

on('record', takeRecord);
on('topic', takeTopic);

// A table comes with the ids of all its page's tables, so the page is laid out once and each finds its place.
on('table', (table) => {
  showingBody();
  show({ pane: null, parts: [], words: '', tables: { page: table.page, ids: table.tables } });
  tableOf(table.id)?.show(table);
});
on('rows', (rows) => tableOf(rows.id)?.change(rows));
