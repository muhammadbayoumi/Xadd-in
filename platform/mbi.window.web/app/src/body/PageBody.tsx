import { DrawingPane } from '../DrawingPane';
import { on } from '../host';
import type { ToPage } from '../host';
import { place } from '../place';
import './body.css';

// What the page shows. The words go in as text, never as markup.
interface View {
  words: string;
  drawing: ToPage['drawing'] | null;
  drawn: boolean;
}

function Body({ words, drawing, drawn }: View) {
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <div className="body">
    <p id="words" role="status">{words}</p>
    {drawing && <DrawingPane {...drawing} hidden={!drawn} />}
  </div>;
}

export const [PageBody, show] = place<View>({ words: '', drawing: null, drawn: false }, Body);

// The text goes in as text, never as markup.
on('words', ({ text }) => show({ words: text, drawn: false }));
on('drawing', ({ caption, svg }) => show({ words: '', drawing: { caption, svg }, drawn: true }));
