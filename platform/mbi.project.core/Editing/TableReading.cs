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
    /// column's is <see cref="TableProblemKind.MissingHeader"/>, and an optional column's is normally the warning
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
        public static readonly StringComparer KeyComparer = new UnitComparer();

        /// <summary>
        /// Compares each UTF-16 unit in the invariant upper case, one at a time, which is how OrdinalIgnoreCase compares on
        /// .NET Framework. On .NET 8 OrdinalIgnoreCase also folds letters outside the BMP, which <see cref="FoldKey"/> keeps
        /// apart (#821), so two rows would be one there while their findings' keys were two (#1956 task 1).
        /// </summary>
        private sealed class UnitComparer : StringComparer
        {
            public override int Compare(string x, string y)
            {
                if (ReferenceEquals(x, y)) return 0;
                if (x == null) return -1;
                if (y == null) return 1;
                int shared = Math.Min(x.Length, y.Length);
                for (int i = 0; i < shared; i++)
                {
                    int difference = Fold(x[i]) - Fold(y[i]);
                    if (difference != 0) return difference;
                }
                return x.Length - y.Length;
            }

            public override bool Equals(string x, string y)
            {
                if (ReferenceEquals(x, y)) return true;
                return x != null && y != null && x.Length == y.Length && Compare(x, y) == 0;
            }

            public override int GetHashCode(string text)
            {
                if (text == null) throw new ArgumentNullException(nameof(text));
                int hash = 17;
                foreach (char unit in text) hash = unchecked(hash * 31 + Fold(unit));
                return hash;
            }
        }

        private static char Fold(char unit) => char.ToUpperInvariant(unit);

        /// <summary>
        /// A key in the one form <see cref="KeyComparer"/> treats as equal: each UTF-16 unit in the invariant upper case,
        /// one at a time. Never string.ToUpperInvariant, which also folds letters outside the BMP that KeyComparer keeps
        /// apart (#821).
        /// </summary>
        /// <param name="key">A key; not null.</param>
        public static string FoldKey(string key)
        {
            var folded = new char[key.Length];
            for (int i = 0; i < key.Length; i++) folded[i] = Fold(key[i]);
            return new string(folded);
        }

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
            // Unless quiet, any other optional column's absence is a warning that names it, and its cells read as empty (#339).
            // The advice is true because a store adds the column with its first value (TableSchema.ColumnToAdd, #2643).
            var keyHeaders = new HashSet<string>(schema.KeyHeaders, TableHeaders.Comparer);
            foreach (ColumnSpec column in schema.Columns)
            {
                if (columnOf.ContainsKey(column.Header)) continue;
                if (column.Required || keyHeaders.Contains(column.Header))
                {
                    tableProblems.Add(new TableProblem(TableProblemKind.MissingHeader, TableRuleIds.MissingHeader,
                        "The table has no column '" + column.Header + "'.", column.Header));
                }
                else if (!column.QuietWhenMissing)
                {
                    tableProblems.Add(new TableProblem(TableProblemKind.MissingOptionalHeader, TableRuleIds.MissingOptionalHeader,
                        "The table has no column '" + column.Header + "', so its cells are read as empty. To add the column, enter a value in it.", column.Header));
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
                                     Fingerprints.OfTable(schema, headerList, rowList, hasher), raw.HeaderRow, raw.RowCount, raw.Formulas);
        }

        /// <summary>A key as a person reads it: the parts of a key of several columns separated by " / ".</summary>
        public static string DisplayKey(string key)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            return key.Replace(KeySeparator.ToString(), " / ");
        }

        /// <summary>
        /// The key a row holding these values would have, by the rule <see cref="RowSnapshot.Key"/> states, so a key the
        /// edit model builds from new values matches the one a read gives (design 3.6.4, 3.6.5). Values are found by header,
        /// trimmed and ignoring case; a key header with no value counts as a blank cell.
        /// </summary>
        public static string KeyOf(TableSchema schema, IReadOnlyDictionary<string, CellValue> values)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (values == null) throw new ArgumentNullException(nameof(values));

            var parts = new string[schema.KeyHeaders.Count];
            for (int k = 0; k < parts.Length; k++)
            {
                string header = schema.KeyHeaders[k];
                parts[k] = KeyPart(ValueUnder(values, header), schema.FindColumn(header));
                if (parts[k] == null) return string.Empty;
            }
            return JoinKey(parts);
        }

        /// <summary>
        /// The value rules of one cell (stage 1, design 3.6.4 step 1, 3.6.8): exactly the check a read makes of that cell,
        /// or <c>null</c> when the value is fine or the header is not one the schema knows (a user's own column). The key
        /// and the sheet row are only carried into the problem; the key may be <c>null</c>.
        /// </summary>
        public static TableProblem CheckCell(TableSchema schema, string header, CellValue cell, string key, int sheetRow)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            if (header == null) throw new ArgumentNullException(nameof(header));

            ColumnSpec spec = schema.FindColumn(header);
            if (spec == null) return null;
            bool isKey = schema.KeyHeaders.Contains(spec.Header, TableHeaders.Comparer);
            return Check(spec, cell, isKey, key, sheetRow);
        }

        private static string KeyOf(CellValue[] cells, int[] keyColumns, ColumnSpec[] specs)
        {
            var parts = new string[keyColumns.Length];
            for (int k = 0; k < keyColumns.Length; k++)
            {
                if (keyColumns[k] < 0) return string.Empty;
                parts[k] = KeyPart(cells[keyColumns[k]], specs[keyColumns[k]]);
                if (parts[k] == null) return string.Empty;
            }
            return JoinKey(parts);
        }

        /// <summary>One key cell's part, or <c>null</c> when the cell is blank or an error, so the row has no key.</summary>
        private static string KeyPart(CellValue cell, ColumnSpec spec)
        {
            if (cell.IsBlank || cell.Kind == CellKind.Error) return null;

            // The one rule for what a choice cell stands for is FindChoice's; a cell that stands for none keeps its text.
            string choice = spec.Type == ColumnType.Choice ? spec.FindChoice(cell) : null;
            return choice ?? cell.ToString().Trim();
        }

        private static string JoinKey(string[] parts)
        {
            if (parts.Length == 0) return string.Empty;
            if (parts.Length == 1) return parts[0];
            return string.Join(KeySeparator.ToString(), parts.Select(part => part.Replace("\\", "\\\\").Replace("\u001F", "\\x1F")));
        }

        private static CellValue ValueUnder(IReadOnlyDictionary<string, CellValue> values, string header)
        {
            CellValue value;
            if (values.TryGetValue(header, out value)) return value;
            foreach (KeyValuePair<string, CellValue> entry in values)
            {
                if (entry.Key != null && TableHeaders.Comparer.Equals(TableHeaders.Normalize(entry.Key), header)) return entry.Value;
            }
            return CellValue.Empty;
        }

        private static TableProblem Check(ColumnSpec spec, CellValue cell, bool isKey, string key, int sheetRow)
        {
            string header = spec.Header;
            if (cell.Kind == CellKind.Error)
            {
                return new TableProblem(TableProblemKind.ErrorValue, TableRuleIds.ErrorValue,
                    "'" + header + "' holds the error " + ExcelErrors.NameOf(cell.ErrorCode) + ".", header, key, sheetRow,
                    warning: spec.WarnOnInvalidChoice);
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
                if (spec.NonNumericWarning != null)
                    return new TableProblem(TableProblemKind.WrongType, TableRuleIds.WrongType, spec.NonNumericWarning,
                                            header, key, sheetRow, warning: true);
                return spec.Type == ColumnType.Choice
                    ? new TableProblem(TableProblemKind.NotAChoice, TableRuleIds.NotAChoice, wrongType, header, key, sheetRow,
                                       warning: spec.WarnOnInvalidChoice)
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
            TableProblem[] repeated = RepeatedKeys(rows.Select(row => (row.Key, row.SheetRow)).ToList());
            for (int i = 0; i < rows.Count; i++)
            {
                if (repeated[i] != null) rowProblems[i].Insert(0, repeated[i]);
            }
        }

        /// <summary>
        /// The repeated-key problem of each row, <c>null</c> where its key is blank or held once (design 3.6.5): the read's
        /// rule, and the edit's on the rows as a batch would leave them, where a new row's sheet row is 0.
        /// </summary>
        internal static TableProblem[] RepeatedKeys(IReadOnlyList<(string Key, int SheetRow)> rows)
        {
            var problems = new TableProblem[rows.Count];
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
                    List<int> onSheet = others.Where(row => row > 0).ToList();
                    int fresh = others.Count - onSheet.Count;
                    var places = new List<string>();
                    if (onSheet.Count > 0) places.Add(NameRows(onSheet));
                    if (fresh > 0) places.Add(fresh == 1 ? "a new row" : fresh.ToString(CultureInfo.InvariantCulture) + " new rows");
                    string message = "The key '" + Quote(DisplayKey(rows[i].Key)) + "' is also on " + string.Join(" and ", places) + ".";
                    problems[i] = new TableProblem(TableProblemKind.DuplicateKey, TableRuleIds.DuplicateKey, message, null,
                                                   rows[i].Key, rows[i].SheetRow);
                }
            }
            return problems;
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

        /// <summary>
        /// Sheet rows as a message names them: "row 9", or "rows 5, 9, 12", the first five named and the rest counted
        /// ("rows 1, 2, 3, 4, 5 and 2 more"), in the order given; there is at least one.
        /// </summary>
        internal static string NameRows(IReadOnlyList<int> rows)
        {
            string named = string.Join(", ", rows.Take(RowsNamed).Select(row => row.ToString(CultureInfo.InvariantCulture)));
            if (rows.Count > RowsNamed) named += " and " + (rows.Count - RowsNamed).ToString(CultureInfo.InvariantCulture) + " more";
            return (rows.Count == 1 ? "row " : "rows ") + named;
        }

        /// <summary>A key or a value as a message quotes it: cut after 40 characters, never inside a surrogate pair.</summary>
        internal static string Quote(string text)
        {
            if (text.Length <= QuotedLength) return text;
            int length = char.IsHighSurrogate(text[QuotedLength - 1]) ? QuotedLength - 1 : QuotedLength;
            return text.Substring(0, length) + "...";
        }
    }
}
