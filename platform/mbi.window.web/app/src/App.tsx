import { DrawingPane } from './DrawingPane';
import type { ToPage } from './host';

// What the page shows. The words go in as text, never as markup.
export interface View {
  words: string;
  drawing: ToPage['drawing'] | null;
  drawn: boolean;
}

export function App({ words, drawing, drawn }: View) {
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <>
    <p id="words" role="status">{words}</p>
    {drawing && <DrawingPane {...drawing} hidden={!drawn} />}
  </>;
}
