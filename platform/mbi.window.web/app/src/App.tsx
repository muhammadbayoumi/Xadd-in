// What the page shows. The words go in as text, never as markup.
export interface View {
  words: string;
}

export function App({ words }: View) {
  // The paragraph stays while the words are empty: a screen reader speaks only a change of a status that it already knows.
  return <p id="words" role="status">{words}</p>;
}
