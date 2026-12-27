// Excel takes HTML before plain text. Give it only the tab-separated fields, as TablePaste.ClipboardText does.
function field(text: string) {
  return /[\t\r\n"]/.test(text) ? '"' + text.replaceAll('"', '""') + '"' : text;
}

// By the table's id, and not by the table on the page, which is made anew each time its page is shown.
let last: { table: string; text: string; columns: string[] } | undefined;

export function copy(data: DataTransfer, table: string, whole: boolean, rows: number[], columns: string[],
  names: string[], value: (row: number, at: number) => string, extra?: Record<number, string[]>) {
  if (!rows.length || !columns.length) return;
  const places = columns.map(name => names.indexOf(name));
  const text = rows.map(row => {
    let next = 0;
    return places.map(at => field(at < 0 ? extra?.[row]?.[next++] ?? '' : value(row, at))).join('\t') + '\r\n';
  }).join('');
  data.setData('text/plain', text);
  last = whole ? { table, text, columns } : undefined;
}

/** Only the last whole-row copy in this table can tell us the sheet order of the pasted fields. */
export function copiedColumns(table: string, text: string) {
  return last?.table === table && last.text === text ? last.columns : undefined;
}
