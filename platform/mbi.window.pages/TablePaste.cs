using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.editing;
using mbi.window.pages;

namespace mbi.platform.window
{
    /// <summary>Checks the whole gesture before the editor changes any cell.</summary>
    internal sealed class TablePaste
    {
        internal List<CellEditedEventArgs> Edits { get; } = new List<CellEditedEventArgs>();
        internal List<Dictionary<string, CellValue>> Inserted { get; } = new List<Dictionary<string, CellValue>>();
        internal PasteRefusedEventArgs Refusal { get; private set; }
        internal bool UsedShownNumbers { get; private set; }
        internal bool SkippedHeadings { get; private set; }

        internal string Warning(TableEditorWords words)
        {
            if (SkippedHeadings && UsedShownNumbers) return words.PasteWithoutHeadings + "\n" + words.PasteAsShown;
            if (SkippedHeadings) return words.PasteWithoutHeadings;
            if (UsedShownNumbers) return words.PasteAsShown;
            return null;
        }
        internal List<(TableEditorRow Row, string Header)> Covered { get; } = new List<(TableEditorRow, string)>();

        private static TablePaste Refuse(string header, TableEditorRow row, int line, string message) =>
            new TablePaste { Refusal = new PasteRefusedEventArgs(header, row, line, message) };

        // Empty names reserve sheet positions without making a user's column an edit target.
        internal static string[] CopyColumns(TableSchema schema, TableSnapshot table) =>
            table.Headers.Select(h => schema.FindColumn(h)?.Header ?? string.Empty).ToArray();

        internal static string ExtraField(TableCells cells, TableEditorRow row, int at)
        {
            if (row.Read == null) return string.Empty;
            string header = row.ReadHeaders[at];
            return cells.OpeningText(header, row.Read[header]);
        }

        // Keep the original field positions for exact numbers as well as for the plain text.
        internal static List<string> PasteColumns(IReadOnlyList<string> sheet, out int[] fields)
        {
            fields = Enumerable.Range(0, sheet.Count).Where(i => sheet[i].Length != 0).ToArray();
            return fields.Select(i => sheet[i]).ToList();
        }

        internal static TablePaste Plan(TableSchema schema, TableCells cells, IReadOnlyList<string> columns,
            IReadOnlyList<TableEditorRow> rows, int height, int width, IReadOnlyList<string[]> block,
            ExactNumbers exact, TableEditorWords words, TableEditorRow fillFrom = null,
            Func<TableEditorRow, string, bool> selected = null, bool canAdd = true, int[] fields = null)
        {
            int across = fields?.Length ?? (fillFrom == null ? block.Max(line => line.Length) : width);
            int skip = fillFrom == null && IsHeadingLine(schema, columns, block, across, fields) ? 1 : 0;
            int down = fillFrom == null ? block.Count - skip : 1;
            width = Math.Max(width, across);
            height = Math.Max(height, down);
            if (width % across != 0 || height % down != 0)
            {
                width = across;
                height = down;
            }

            TableEditorRow first = rows.FirstOrDefault();
            foreach (string header in columns.Take(width))
                if (cells.WorkedOut(header))
                    return Refuse(header, first, 1, cells.DerivedOf(header)?.Refusal ?? words.PasteOverDerived.Replace("{0}", header));
            if (width > columns.Count)
                return Refuse(columns.Last(), first, 1, words.PastePastLastColumn.Replace("{0}", columns.Last()));

            if (!canAdd && height > rows.Count) return Refuse(columns[0], first, 1, words.PastePastLastRow);

            var plan = new TablePaste { SkippedHeadings = skip != 0 };
            bool mismatch = exact != null && !exact.Matches(block);
            NumberFormatInfo sourceFormat = exact?.SourceFormat(cells.Numbers);
            var numbers = exact != null && exact.Count > 0 && !mismatch
                ? exact.ToDictionary(n => (n.Row, n.Column), n => n.Value) : null;
            for (int r = 0; r < height; r++)
            {
                TableEditorRow row = r < rows.Count ? rows[r] : null;
                // A deleted selection still consumes its clipboard line. Only overflow can insert.
                if (row == null && r < rows.Count) continue;
                var inserted = row == null ? new Dictionary<string, CellValue>(TableHeaders.Comparer) : null;
                int line = skip + r % down;
                for (int c = 0; c < width; c++)
                {
                    string header = columns[c];
                    int source = fields == null ? c % across : fields[c % across];
                    if (selected != null && !selected(row, header)) continue;
                    if (row?.Pending == RowPending.Deleted) return Refuse(header, row, line + 1, words.DeletingRowLocked);
                    CellValue value;
                    if (fillFrom != null) value = fillFrom[header];
                    else
                    {
                        // Short clipboard lines leave the remaining cells alone.
                        if (source >= block[line].Length) continue;
                        string text = block[line][source];
                        value = cells.Typed(text, header, row?[header] ?? CellValue.Empty);
                        if (sourceFormat != null && numbers != null && numbers.TryGetValue((line, source), out CellValue copied)
                            && schema.FindColumn(header)?.Type != ColumnType.Text
                            && Agrees(copied.Number, text, sourceFormat))
                            value = copied;
                        else if (value.Kind == CellKind.Number)
                        {
                            if (mismatch) plan.UsedShownNumbers = plan.UsedShownNumbers || !exact.KnownWhole(value.Number, Tolerance(text.Trim(), cells.Numbers));
                            else if (exact?.UnreadableNumber(line, source) == true) plan.UsedShownNumbers = true;
                            else if (numbers != null && numbers.TryGetValue((line, source), out CellValue full))
                            {
                                if (RoundsTo(full.Number, value.Number, text.Trim(), cells.Numbers)) value = full;
                                else plan.UsedShownNumbers = true;
                            }
                        }
                    }

                    // A new row's missing values are checked with the whole batch.
                    var problem = row == null && value.IsBlank ? null :
                        TableReading.CheckCell(schema, header, value, row?.Key ?? string.Empty, row?.SheetRow ?? 0);
                    if (problem != null)
                    {
                        string prefix = row == null ? "Line " + (line + 1) + " of what you copied: " : string.Empty;
                        return Refuse(header, row, line + 1, prefix + problem.Message);
                    }
                    if (row == null) inserted[header] = value;
                    else
                    {
                        plan.Covered.Add((row, header));
                        if (value != row[header]) plan.Edits.Add(new CellEditedEventArgs(row, header, row[header], value));
                    }
                }
                if (inserted != null) plan.Inserted.Add(inserted);
            }
            return plan;
        }

        private static bool IsHeadingLine(TableSchema schema, IReadOnlyList<string> columns,
            IReadOnlyList<string[]> block, int across, int[] fields)
        {
            if (block.Count < 2 || across > columns.Count) return false;
            bool hasNonText = false;
            for (int c = 0; c < across; c++)
            {
                string header = columns[c];
                int source = fields == null ? c : fields[c];
                if (source >= block[0].Length) return false;
                string field = TableHeaders.Normalize(block[0][source]);
                if (field.Length == 0 || !TableHeaders.Comparer.Equals(field, header)) return false;
                if (schema.FindColumn(header)?.Type != ColumnType.Text) hasNonText = true;
            }
            return hasNonText;
        }

        internal static bool Agrees(double full, string text, NumberFormatInfo format) =>
            TypedNumber.TryRead(text, format, out double shown) && RoundsTo(full, shown, text.Trim(), format);

        private static bool RoundsTo(double full, double shown, string text, NumberFormatInfo format) => Math.Abs(full - shown) <= Tolerance(text, format);

        // Half of the last decimal shown, and a hair; below 0 where the text's exponent cannot be read.
        private static double Tolerance(string text, NumberFormatInfo format)
        {
            int exponent = 0;
            int e = text.IndexOfAny(new[] { 'e', 'E' });
            if (e >= 0)
            {
                if (!int.TryParse(text.Substring(e + 1), NumberStyles.Integer, format, out exponent)) return -1;
                text = text.Substring(0, e);
            }
            string point = format.NumberDecimalSeparator;
            int at = text.IndexOf(point, StringComparison.Ordinal);
            int decimals = at < 0 ? 0 : text.Length - at - point.Length;
            return 0.500001 * Math.Pow(10, (double)exponent - decimals);
        }


        /// <summary>Excel's tab-separated text, read back by <see cref="ClipboardBlock"/>.</summary>
        internal static string ClipboardText(IEnumerable<IEnumerable<string>> rows)
        {
            var text = new StringBuilder();
            foreach (var row in rows)
            {
                bool first = true;
                foreach (string field in row)
                {
                    if (!first) text.Append('\t');
                    first = false;
                    if (field.Contains("\t") || field.Contains("\r") || field.Contains("\n") || field.Contains("\""))
                        text.Append('"').Append(field.Replace("\"", "\"\"")).Append('"');
                    else text.Append(field);
                }
                text.Append("\r\n");
            }
            return text.ToString();
        }

        /// <summary>
        /// The block a text from Excel's clipboard holds: lines of tab-separated cells. A cell Excel quotes, because it
        /// holds a line break, a tab or a quote, is one cell, with its doubled quotes made single. The line break that ends
        /// the last line makes no line of its own.
        /// </summary>
        internal static List<string[]> ClipboardBlock(string text)
        {
            var block = new List<string[]>();
            var line = new List<string>();
            var cell = new StringBuilder();
            int i = 0;
            bool ended = false;
            while (i < text.Length)
            {
                ended = false;
                if (cell.Length == 0 && text[i] == '"' && QuotedCellEnds(text, i))
                {
                    // A quoted cell: up to the quote that is not doubled.
                    for (i++; i < text.Length; i++)
                    {
                        if (text[i] != '"') cell.Append(text[i]);
                        else if (i + 1 < text.Length && text[i + 1] == '"') cell.Append(text[++i]);
                        else { i++; break; }
                    }
                    continue;
                }
                char c = text[i];
                if (c == '\t')
                {
                    line.Add(cell.ToString());
                    cell.Clear();
                    i++;
                }
                else if (c == '\r' || c == '\n')
                {
                    line.Add(cell.ToString());
                    cell.Clear();
                    block.Add(line.ToArray());
                    line.Clear();
                    i += c == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
                    ended = true;
                }
                else
                {
                    cell.Append(c);
                    i++;
                }
            }
            if (!ended || block.Count == 0)
            {
                line.Add(cell.ToString());
                block.Add(line.ToArray());
            }
            return block;
        }

        /// <summary>
        /// Whether the quote at <paramref name="start"/> opens a cell Excel quoted: its closing quote, the one not doubled,
        /// is followed by a tab, a line break or the end. Otherwise the quote is the cell's own text, as a typed «"A» is.
        /// </summary>
        private static bool QuotedCellEnds(string text, int start)
        {
            for (int i = start + 1; i < text.Length; i++)
            {
                if (text[i] != '"') continue;
                if (i + 1 < text.Length && text[i + 1] == '"') { i++; continue; }
                return i + 1 == text.Length || text[i + 1] == '\t' || text[i + 1] == '\r' || text[i + 1] == '\n';
            }
            return false;
        }
    }
}
