using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>
    /// The pure half of reading a table (design 3.6.3): a <see cref="RawTable"/> becomes a <see cref="TableSnapshot"/>.
    /// Headers are matched trimmed and ignoring case; a missing header is a finding, never a guess: a required or key
    /// column's is <see cref="TableProblemKind.MissingHeader"/>, and an optional column's is the warning
    /// <see cref="TableProblemKind.MissingOptionalHeader"/>, whose cells read as empty (#339); a user's own columns are
    /// kept and never touched; text in a number column is a finding and is never parsed; an error cell is a finding; a
    /// fully blank row is skipped without one (design 4.2.3). Rows are known by their key: a missing or repeated key
    /// is a finding, and such rows are told apart by key and sheet row together until it is resolved.
    /// </summary>
    public static class TableReading
    {
        /// <summary>
        /// How keys compare: ordinally and ignoring case, as headers and text choices are matched. In a choice column a key's
        /// part is the choice the cell stands for, so a typed 0.1 and the text "0.1" are one key there. In any other column
        /// a number's part is its G17 text: a typed whole number and its text are one key, but a typed decimal and its text
        /// often are not (1.1 against "1.1"), and for some numbers G17's last digit differs between a 32-bit and a 64-bit
        /// .NET Framework process. Whether those should be one key is the owner's question on #314.
        /// </summary>
        public static readonly StringComparer KeyComparer = StringComparer.OrdinalIgnoreCase;

        private const char KeySeparator = '\u001F';
        private const int QuotedLength = 40;
        private const int RowsNamed = 5;

        /// <summary>
        /// Reads a table against its schema. The only module code it runs is the columns' own checks; an exception one of
        /// them throws reaches the caller.
        /// </summary>
        public static TableSnapshot Read(TableSchema schema, RawTable raw, IContentHasher hasher)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (raw == null) throw new ArgumentNullException(nameof(raw));
            if (hasher == null) throw new ArgumentNullException(nameof(hasher));

            var tableProblems = new List<TableProblem>();
            int columnCount = raw.ColumnCount;

            // Headers: trimmed; under a repeated header the first column is read; a user's own columns are kept.
            var headers = new string[columnCount];
            var columnOf = new Dictionary<string, int>(TableHeaders.Comparer);
            var specs = new ColumnSpec[columnCount];
            for (int c = 0; c < columnCount; c++)
            {
                object element = raw.HeaderCells[0, c];
                CellValue cell;
                if (!ExcelValues.TryRead(element, out cell)) tableProblems.Add(Unsupported(element, null, null, raw.HeaderRow));
                string header = TableHeaders.Normalize(cell.ToString());
                headers[c] = header;

                ColumnSpec spec = schema.FindColumn(header);
                if (columnOf.ContainsKey(header))
                {
                    if (spec != null)
                    {
                        tableProblems.Add(new TableProblem(TableProblemKind.DuplicateHeader, TableRuleIds.DuplicateHeader,
                            "Two columns are named '" + spec.Header + "'; only the first is read.", spec.Header, null, raw.HeaderRow));
                    }
                    continue;
                }
                columnOf.Add(header, c);
                specs[c] = spec;
            }

            // A key column is needed to tell rows apart, so its absence is a finding even when the column is optional.
            // Any other optional column's absence is a warning that names it, and its cells read as empty (#339).
            var keyHeaders = new HashSet<string>(schema.KeyHeaders, TableHeaders.Comparer);
            foreach (ColumnSpec column in schema.Columns)
            {
                if (columnOf.ContainsKey(column.Header)) continue;
                if (column.Required || keyHeaders.Contains(column.Header))
                {
                    tableProblems.Add(new TableProblem(TableProblemKind.MissingHeader, TableRuleIds.MissingHeader,
                        "The table has no column '" + column.Header + "'.", column.Header));
                }
                else
                {
                    tableProblems.Add(new TableProblem(TableProblemKind.MissingOptionalHeader, TableRuleIds.MissingOptionalHeader,
                        "The table has no column '" + column.Header + "', so its cells are read as empty.", column.Header));
                }
            }

            int[] keyColumns = schema.KeyHeaders.Select(header => columnOf.TryGetValue(header, out int c) ? c : -1).ToArray();
            var sharedColumnOf = new ReadOnlyDictionary<string, int>(columnOf);
            var rows = new List<RowSnapshot>();
            var rowProblems = new List<List<TableProblem>>();
            for (int r = 0; r < raw.RowCount; r++)
            {
                int sheetRow = raw.HeaderRow + 1 + r;
                var cells = new CellValue[columnCount];
                bool[] unsupported = null;
                bool blank = true;
                for (int c = 0; c < columnCount; c++)
                {
                    if (!ExcelValues.TryRead(raw.BodyCells[r, c], out cells[c]))
                    {
                        if (unsupported == null) unsupported = new bool[columnCount];
                        unsupported[c] = true;
                        blank = false;
                    }
                    else if (!cells[c].IsBlank)
                    {
                        blank = false;
                    }
                }
                if (blank) continue;

                string key = KeyOf(cells, keyColumns, specs);
                var found = new List<TableProblem>();
                for (int c = 0; c < columnCount; c++)
                {
                    if (unsupported != null && unsupported[c])
                    {
                        found.Add(Unsupported(raw.BodyCells[r, c], headers[c], key, sheetRow));
                        continue;
                    }
                    if (specs[c] == null) continue;
                    TableProblem problem = Check(specs[c], cells[c], keyHeaders.Contains(specs[c].Header), key, sheetRow);
                    if (problem != null) found.Add(problem);
                }

                rows.Add(new RowSnapshot(key, sheetRow, cells, sharedColumnOf, schema));
                rowProblems.Add(found);
            }

            if (schema.KeyHeaders.Count == 0 && rows.Count != 1)
            {
                string holds = rows.Count == 0 ? "no row" : rows.Count.ToString(CultureInfo.InvariantCulture) + " rows";
                tableProblems.Add(new TableProblem(TableProblemKind.WrongRowCount, TableRuleIds.WrongRowCount,
                    "The table holds " + holds + "; it must hold exactly one."));
            }

            AddRepeatedKeys(rows, rowProblems);

            var problems = new List<TableProblem>(tableProblems);
            foreach (List<TableProblem> found in rowProblems) problems.AddRange(found);

            ReadOnlyCollection<string> headerList = Array.AsReadOnly(headers);
            ReadOnlyCollection<RowSnapshot> rowList = rows.AsReadOnly();
            return new TableSnapshot(schema.TableId, raw.ExcelName, headerList, rowList, problems.AsReadOnly(), raw.HasFormulas,
                                     Fingerprints.OfTable(schema, headerList, rowList, hasher));
        }

        /// <summary>A key as a person reads it: the parts of a key of several columns separated by " / ".</summary>
        public static string DisplayKey(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return key.Replace(KeySeparator.ToString(), " / ");
        }

        private static string KeyOf(CellValue[] cells, int[] keyColumns, ColumnSpec[] specs)
        {
            if (keyColumns.Length == 0) return string.Empty;

            var parts = new string[keyColumns.Length];
            for (int k = 0; k < keyColumns.Length; k++)
            {
                if (keyColumns[k] < 0) return string.Empty;
                CellValue cell = cells[keyColumns[k]];
                if (cell.IsBlank || cell.Kind == CellKind.Error) return string.Empty;

                // The one rule for what a choice cell stands for is FindChoice's; a cell that stands for none keeps its text.
                ColumnSpec spec = specs[keyColumns[k]];
                string choice = spec.Type == ColumnType.Choice ? spec.FindChoice(cell) : null;
                parts[k] = choice ?? cell.ToString().Trim();
            }

            if (parts.Length == 1) return parts[0];
            return string.Join(KeySeparator.ToString(), parts.Select(part => part.Replace("\\", "\\\\").Replace("\u001F", "\\x1F")));
        }

        private static TableProblem Check(ColumnSpec spec, CellValue cell, bool isKey, string key, int sheetRow)
        {
            string header = spec.Header;
            if (cell.Kind == CellKind.Error)
            {
                return new TableProblem(TableProblemKind.ErrorValue, TableRuleIds.ErrorValue,
                    "'" + header + "' holds the error " + ExcelErrors.NameOf(cell.ErrorCode) + ".", header, key, sheetRow);
            }

            if (cell.IsBlank)
            {
                if (isKey)
                {
                    return new TableProblem(TableProblemKind.MissingKey, TableRuleIds.MissingKey,
                        "'" + header + "' is empty, so the row has no key.", header, key, sheetRow);
                }
                return spec.Required
                    ? new TableProblem(TableProblemKind.MissingValue, TableRuleIds.MissingValue, "'" + header + "' is empty.", header, key, sheetRow)
                    : null;
            }

            string wrongType = TypeProblem(spec, cell);
            if (wrongType != null)
            {
                return spec.Type == ColumnType.Choice
                    ? new TableProblem(TableProblemKind.NotAChoice, TableRuleIds.NotAChoice, wrongType, header, key, sheetRow)
                    : new TableProblem(TableProblemKind.WrongType, TableRuleIds.WrongType, wrongType, header, key, sheetRow);
            }

            if (spec.Check == null) return null;
            ValueProblem own = spec.Check(cell);
            return own == null ? null : new TableProblem(TableProblemKind.RuleFailed, own.RuleId, own.Message, header, key, sheetRow);
        }

        /// <summary>What is wrong with the kind of a value that is neither blank nor an error, or null when nothing is.</summary>
        private static string TypeProblem(ColumnSpec spec, CellValue cell)
        {
            string header = "'" + spec.Header + "'";
            switch (spec.Type)
            {
                case ColumnType.Number:
                    return cell.Kind == CellKind.Number ? null : header + " needs a number, not " + Describe(cell) + ".";
                case ColumnType.Integer:
                    if (cell.Kind != CellKind.Number) return header + " needs a whole number, not " + Describe(cell) + ".";
                    return IsInt32(cell.Number)
                        ? null
                        : header + " needs a whole number from -2147483648 to 2147483647, not " + Describe(cell) + ".";
                case ColumnType.Boolean:
                    return cell.Kind == CellKind.Boolean ? null : header + " needs TRUE or FALSE, not " + Describe(cell) + ".";
                case ColumnType.Choice:
                    return spec.FindChoice(cell) != null
                        ? null
                        : header + " must be one of " + string.Join(", ", spec.Choices) + ", not " + Describe(cell) + ".";
                default:
                    return null;
            }
        }

        private static bool IsInt32(double number)
        {
            return number == Math.Floor(number) && number >= int.MinValue && number <= int.MaxValue;
        }

        private static void AddRepeatedKeys(IReadOnlyList<RowSnapshot> rows, IReadOnlyList<List<TableProblem>> rowProblems)
        {
            var rowsByKey = new Dictionary<string, List<int>>(KeyComparer);
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Key.Length == 0) continue;
                List<int> same;
                if (!rowsByKey.TryGetValue(rows[i].Key, out same))
                {
                    same = new List<int>();
                    rowsByKey.Add(rows[i].Key, same);
                }
                same.Add(i);
            }

            foreach (List<int> same in rowsByKey.Values.Where(list => list.Count > 1))
            {
                foreach (int i in same)
                {
                    List<int> others = same.Where(j => j != i).Select(j => rows[j].SheetRow).ToList();
                    string named = string.Join(", ", others.Take(RowsNamed).Select(row => row.ToString(CultureInfo.InvariantCulture)));
                    if (others.Count > RowsNamed)
                        named += " and " + (others.Count - RowsNamed).ToString(CultureInfo.InvariantCulture) + " more";
                    string message = "The key '" + Quote(DisplayKey(rows[i].Key)) + "' is also on " + (others.Count == 1 ? "row " : "rows ")
                                     + named + ".";
                    rowProblems[i].Insert(0, new TableProblem(TableProblemKind.DuplicateKey, TableRuleIds.DuplicateKey, message, null,
                                                              rows[i].Key, rows[i].SheetRow));
                }
            }
        }

        private static TableProblem Unsupported(object element, string header, string key, int sheetRow)
        {
            return new TableProblem(TableProblemKind.UnsupportedValue, TableRuleIds.UnsupportedValue,
                "Excel gave a value of a kind it never gives (" + element.GetType().Name + "); it was read as empty.", header, key, sheetRow);
        }

        private static string Describe(CellValue cell)
        {
            return cell.Kind == CellKind.Text ? "the text '" + Quote(cell.Text) + "'" : cell.ToString();
        }

        private static string Quote(string text)
        {
            if (text.Length <= QuotedLength) return text;
            int length = char.IsHighSurrogate(text[QuotedLength - 1]) ? QuotedLength - 1 : QuotedLength;
            return text.Substring(0, length) + "...";
        }
    }
}
