using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// The fingerprints of design 3.6.6 (SR-f), and the output fingerprint of a result sheet (4.6). A table's covers its id, the headers the schema knows that the table has,
    /// in schema order, and its rows sorted by key (by the tokens of their key cells, never by the key's text), each value
    /// as a type tag plus, for a number, its IEEE 754 binary64 bits in hexadecimal with -0 as +0 and, for text, its
    /// characters escaped. Bits need no formatting, so nothing depends on culture, on "R" or on whether the process is
    /// 32-bit. A sort, a column move or a user's extra column changes nothing; a value moved by one unit in the last place
    /// changes it. The workbook's covers the table fingerprints in table id order. The first line of each hashed text names
    /// its format, so a later format can never be mistaken for this one.
    /// </summary>
    internal static class Fingerprints
    {
        internal const string TableFormat = "mbi.table-fingerprint/1";
        internal const string WorkbookFormat = "mbi.workbook-fingerprint/1";
        internal const string ResultFormat = "mbi.result-fingerprint/1";

        internal static string OfTable(TableSchema schema, IReadOnlyList<string> sheetHeaders, IReadOnlyList<RowSnapshot> rows,
                                       IContentHasher hasher)
        {
            return hasher.Sha256Hex(TableText(schema, sheetHeaders, rows));
        }

        internal static string OfWorkbook(IEnumerable<TableSnapshot> tables, IContentHasher hasher)
        {
            return hasher.Sha256Hex(WorkbookText(tables));
        }

        /// <summary>The text whose SHA-256 is the table's fingerprint: one line for the id, one per known header, one per row.</summary>
        internal static string TableText(TableSchema schema, IReadOnlyList<string> sheetHeaders, IReadOnlyList<RowSnapshot> rows)
        {
            var columnsUnder = new Dictionary<string, int>(TableHeaders.Comparer);
            foreach (string header in sheetHeaders)
            {
                int seen;
                columnsUnder.TryGetValue(header, out seen);
                columnsUnder[header] = seen + 1;
            }

            List<ColumnSpec> known = schema.Columns.Where(column => columnsUnder.ContainsKey(column.Header)).ToList();

            var text = new StringBuilder();
            text.Append(TableFormat).Append('\n');
            text.Append("id\t").Append(Escape(schema.TableId)).Append('\n');
            foreach (ColumnSpec column in known)
            {
                // How many columns carry the header: a repeat changes what is read, so it changes the fingerprint too.
                text.Append("header\t").Append(Escape(column.Header)).Append('\t')
                    .Append(columnsUnder[column.Header].ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            // Rows sort by the tokens of their key cells, then by the whole line; never by the key's text, whose G17 spelling
            // of a number differs between a 32-bit and a 64-bit .NET Framework process for some numbers (#314).
            List<string> knownHeaders = known.Select(column => column.Header).ToList();
            List<string> keyHeaders = schema.KeyHeaders.Where(header => columnsUnder.ContainsKey(header)).ToList();
            IEnumerable<string> lines = rows
                .Select(row => new KeyValuePair<string, string>(Tokens(row, keyHeaders), Tokens(row, knownHeaders)))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .ThenBy(pair => pair.Value, StringComparer.Ordinal)
                .Select(pair => pair.Value);
            foreach (string line in lines)
                text.Append("row").Append(line).Append('\n');

            return text.ToString();
        }

        /// <summary>The text whose SHA-256 is the workbook's fingerprint: one line per table, in table id order.</summary>
        internal static string WorkbookText(IEnumerable<TableSnapshot> tables)
        {
            var text = new StringBuilder();
            text.Append(WorkbookFormat).Append('\n');
            foreach (TableSnapshot table in tables.OrderBy(t => t.TableId, StringComparer.Ordinal))
                text.Append("table\t").Append(Escape(table.TableId)).Append('\t').Append(table.Fingerprint).Append('\n');
            return text.ToString();
        }

        /// <summary>
        /// The text whose SHA-256 is a result sheet's output fingerprint (design 4.6, R-02): a line naming each table, in
        /// the order given, then one line per row of its range, header row first, each cell as its token. Unlike an input
        /// table's, nothing is sorted: the module wrote the rows in this order, and a row moved by hand is a change.
        /// </summary>
        internal static string ResultText(IEnumerable<ResultTableCells> tables)
        {
            var text = new StringBuilder();
            text.Append(ResultFormat).Append('\n');
            foreach (ResultTableCells table in tables)
            {
                text.Append("table\t").Append(Escape(table.Name)).Append('\n');
                for (int r = 0; r < table.RowCount; r++)
                {
                    text.Append("row");
                    for (int c = 0; c < table.ColumnCount; c++)
                        text.Append('\t').Append(Token(table.Cells[r, c]));
                    text.Append('\n');
                }
            }
            return text.ToString();
        }

        /// <summary>
        /// Backslash, tab, line feed and carriage return escaped, and a lone surrogate written as \u and four hex digits
        /// (UTF-8 would turn every lone surrogate into the same U+FFFD), so two different texts never give the same line.
        /// </summary>
        internal static string Escape(string text)
        {
            var escaped = new StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\\') escaped.Append("\\\\");
                else if (ch == '\t') escaped.Append("\\t");
                else if (ch == '\n') escaped.Append("\\n");
                else if (ch == '\r') escaped.Append("\\r");
                else if (char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    escaped.Append(ch).Append(text[i + 1]);
                    i++;
                }
                else if (char.IsSurrogate(ch)) escaped.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                else escaped.Append(ch);
            }
            return escaped.ToString();
        }

        private static string Tokens(RowSnapshot row, IEnumerable<string> headers)
        {
            var line = new StringBuilder();
            foreach (string header in headers)
                line.Append('\t').Append(Token(row[header]));
            return line.ToString();
        }

        private static string Token(CellValue value)
        {
            switch (value.Kind)
            {
                case CellKind.Number:
                    // -0 and the subnormals are already +0 here: CellValue.FromNumber turns them into what Excel keeps (#128).
                    return "n" + BitConverter.DoubleToInt64Bits(value.Number).ToString("x16", CultureInfo.InvariantCulture);
                case CellKind.Text:
                    return "t" + Escape(value.Text);
                case CellKind.Boolean:
                    return value.Boolean ? "b1" : "b0";
                case CellKind.Error:
                    return "x" + value.ErrorCode.ToString(CultureInfo.InvariantCulture);
                default:
                    return "e";
            }
        }
    }
}
