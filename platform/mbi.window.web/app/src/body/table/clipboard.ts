// Excel takes HTML before plain text. Give it only the tab-separated fields, as TablePaste.ClipboardText does.
function field(text: string) {
  return /[\t\r\n"]/.test(text) ? '"' + text.replaceAll('"', '""') + '"' : text;
}

/**
 * The rows as the clipboard takes them: a line for each, its fields a tab apart in the columns' order, and nothing where there
 * are no rows or no columns. The keys and the Copy button over a table have the same text from here.
 */
export function textOf(rows: number[], columns: string[], names: string[], value: (row: number, at: number) => string,
  extra?: Record<number, string[]>) {
  if (!rows.length || !columns.length) return '';
  const places = columns.map(name => names.indexOf(name));
  return rows.map(row => {
    let next = 0;
    return places.map(at => field(at < 0 ? extra?.[row]?.[next++] ?? '' : value(row, at))).join('\t') + '\r\n';
  }).join('');
}

// By the table's id, and not by the table on the page, which is made anew each time its page is shown.
let last: { table: string; text: string; columns: string[] } | undefined;

export function copy(data: DataTransfer, table: string, whole: boolean, rows: number[], columns: string[],
  names: string[], value: (row: number, at: number) => string, extra?: Record<number, string[]>) {
  if (!rows.length || !columns.length) return;
  const text = textOf(rows, columns, names, value, extra);
  data.setData('text/plain', text);
  last = whole ? { table, text, columns } : undefined;
}

/** Only the last whole-row copy in this table can tell us the sheet order of the pasted fields. */
export function copiedColumns(table: string, text: string) {
  return last?.table === table && last.text === text ? last.columns : undefined;
}

/**
 * A box of one line takes the first line of what is pasted. Edge would put a space for each break: 1 over 234 would be 1 234, which
 * is another number. Excel's quotes around a cell that holds lines go with its other lines. The rest is left to Edge.
 */
export function pasteLine(event: ClipboardEvent) {
  const [first, ...rest] = (event.clipboardData?.getData('text/plain') ?? '').split(/\r\n|\r|\n/);
  if (!rest.some(line => line)) return;
  event.preventDefault();
  document.execCommand('insertText', false, /^"([^"]|"")*$/.test(first) ? first.slice(1).replaceAll('""', '"') : first);
}
