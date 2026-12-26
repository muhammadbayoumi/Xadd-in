import { DrawingPane } from '../DrawingPane';
import { on } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import { TablesPane, tableOf } from './TablesPane';
import './body.css';

// What the page shows. The words go in as text, never as markup.
interface View {
  words: string;
  drawing: ToPage['drawing'] | null;
  drawn: boolean;
  /** The page whose tables are shown, and their ids; null while something else is. */
  tables: { page: string; ids: string[] } | null;
}

function Body({ words, drawing, drawn, tables }: View) {
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <div className="body">
    <p id="words" role="status">{words}</p>
    {drawing && <DrawingPane {...drawing} hidden={!drawn} />}
    {tables && <TablesPane page={tables.page} tables={tables.ids} />}
  </div>;
}

export const [PageBody, show] = place<View>({ words: '', drawing: null, drawn: false, tables: null }, Body);

// The text goes in as text, never as markup.
on('words', ({ text }) => show({ words: text, drawn: false, tables: null }));
on('drawing', ({ caption, svg }) => show({ words: '', drawing: { caption, svg }, drawn: true, tables: null }));

// A table comes with the ids of all its page's tables, so the page is laid out once and each finds its place.
on('table', (table) => {
  show({ words: '', drawn: false, tables: { page: table.page, ids: table.tables } });
  tableOf(table.id)?.show(table);
});
on('rows', (rows) => tableOf(rows.id)?.change(rows));
