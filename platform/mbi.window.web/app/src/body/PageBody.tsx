import { showingBody } from '../pane/SidePane';
import { on } from '../host';
import { place } from '../place';
import { TablesPane, tableOf } from './TablesPane';
import './body.css';

// What the page shows. The words go in as text, never as markup.
interface View {
  words: string;
  /** The page whose tables are shown, and their ids; null while something else is. */
  tables: { page: string; ids: string[] } | null;
}

function Body({ words, tables }: View) {
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <div className="body">
    <p id="words" role="status">{words}</p>
    {tables && <TablesPane page={tables.page} tables={tables.ids} />}
  </div>;
}

export const [PageBody, show] = place<View>({ words: '', tables: null }, Body);

// The text goes in as text, never as markup.
on('words', ({ text }) => { showingBody(); show({ words: text, tables: null }); });

// A table comes with the ids of all its page's tables, so the page is laid out once and each finds its place.
on('table', (table) => {
  showingBody();
  show({ words: '', tables: { page: table.page, ids: table.tables } });
  tableOf(table.id)?.show(table);
});
on('rows', (rows) => tableOf(rows.id)?.change(rows));
