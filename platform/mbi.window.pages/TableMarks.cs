using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>A table mark, with and without its severity prefix.</summary>
    public sealed class TableMark
    {
        /// <summary>Prefixes a message in the window's words.</summary>
        public TableMark(Severity severity, string message, TableEditorWords words)
            : this(severity, message, words.Prefixed(severity, message)) { }

        internal TableMark(Severity severity, string message, string text)
        {
            Severity = severity;
            Message = message;
            Text = text;
        }

        /// <summary>How grave the mark is.</summary>
        public Severity Severity { get; }

        /// <summary>The words to show, including the prefix.</summary>
        public string Text { get; }

        /// <summary>The message without its prefix.</summary>
        public string Message { get; }

        /// <summary>Each line once, in order, under the graver prefix. Either mark may be absent.</summary>
        public static TableMark Joined(TableEditorWords words, TableMark first, TableMark second)
        {
            if (first == null) return second;
            if (second == null) return first;
            var lines = first.Message.Split('\n').Concat(second.Message.Split('\n')).Distinct(StringComparer.Ordinal);
            Severity worst = first.Severity >= second.Severity ? first.Severity : second.Severity;
            return new TableMark(worst, string.Join("\n", lines), words);
        }
    }

    /// <summary>Where marks stand on the rows and columns a window shows.</summary>
    public sealed class TableMarks
    {
        private readonly Dictionary<(TableEditorRow, string), TableMark> _cells = new Dictionary<(TableEditorRow, string), TableMark>();
        private readonly Dictionary<TableEditorRow, TableMark> _rows = new Dictionary<TableEditorRow, TableMark>();
        private readonly Dictionary<string, TableMark> _headers = new Dictionary<string, TableMark>(TableHeaders.Comparer);
        private readonly List<TableProblem> _above = new List<TableProblem>();

        private TableMarks() { }

        /// <summary>One paste warning, kept by row and header across reads until another paste or an edit there.</summary>
        internal sealed class PasteWarning
        {
            internal PasteWarning(TableEditorRow row, string header, string message, TableEditorWords words)
            {
                Row = row;
                Header = header;
                Mark = new TableMark(Severity.Warning, message, words);
            }

            internal TableEditorRow Row { get; }
            internal string Header { get; }
            internal TableMark Mark { get; }

            internal bool At(TableEditorRow row, string header) => Row == row && TableHeaders.Comparer.Equals(Header, header);
        }

        /// <summary>Cell marks by row and the header as shown, including worked-out columns.</summary>
        public IReadOnlyDictionary<(TableEditorRow Row, string Header), TableMark> Cells => _cells;

        /// <summary>Marks on whole rows.</summary>
        public IReadOnlyDictionary<TableEditorRow, TableMark> Rows => _rows;

        /// <summary>Marks on column headers.</summary>
        public IReadOnlyDictionary<string, TableMark> Headers => _headers;

        /// <summary>Problems to list above the table, including those on hidden rows.</summary>
        public IReadOnlyList<TableProblem> Above => _above;

        /// <summary>
        /// Places findings on every matching saved row. Omitted columns receive nothing. A column the window holds
        /// but hides keeps its mark without displacing the row's sign. By default every supplied column is visible.
        /// </summary>
        public static TableMarks Findings(TableSchema schema, IEnumerable<TableEditorRow> rows, IEnumerable<string> headers,
            IEnumerable<Finding> findings, TableEditorWords words, Func<string, bool> visible = null)
        {
            var result = new TableMarks();
            var columns = headers.ToDictionary(TableHeaders.Normalize, TableHeaders.Comparer);
            ILookup<string, TableEditorRow> byKey = null;
            foreach (Finding finding in findings)
            {
                if (finding.Severity == Severity.Info) continue;
                var mark = new TableMark(finding.Severity, finding.Title, words);
                var onACell = new HashSet<string>(TableReading.KeyComparer);
                var subjects = new List<(string Key, string Header)>();
                foreach (EntityRef subject in finding.Subjects)
                {
                    if (!TableEntities.TryRead(subject, out string id, out string key, out string header) || id != schema.TableId) continue;
                    if (header != null && !columns.TryGetValue(TableHeaders.Normalize(header), out header)) continue;
                    if (key == null)
                    {
                        if (header != null) Add(result._headers, header, mark);
                        continue;
                    }
                    if (header != null && (visible == null || visible(header))) onACell.Add(key);
                    subjects.Add((key, header));
                }
                foreach (var subject in subjects)
                {
                    if (subject.Header == null && onACell.Contains(subject.Key)) continue;
                    if (byKey == null) byKey = rows.Where(r => !r.IsNew).ToLookup(r => r.Key ?? string.Empty, TableReading.KeyComparer);
                    foreach (TableEditorRow row in byKey[subject.Key])
                    {
                        if (subject.Header == null) Add(result._rows, row, mark);
                        else Add(result._cells, (row, subject.Header), mark);
                    }
                }
            }
            return result;

            void Add<T>(Dictionary<T, TableMark> at, T key, TableMark mark)
            {
                at.TryGetValue(key, out TableMark before);
                at[key] = TableMark.Joined(words, before, mark);
            }
        }

        /// <summary>Places the first read problem at each location by sheet row, keeping unplaced problems in order.</summary>
        public static TableMarks Problems(IEnumerable<TableEditorRow> rows, IEnumerable<string> headers,
            IEnumerable<TableProblem> problems, TableEditorWords words)
        {
            var result = new TableMarks();
            var columns = headers.ToDictionary(TableHeaders.Normalize, TableHeaders.Comparer);
            Dictionary<int, TableEditorRow> bySheet = null;
            foreach (TableProblem problem in problems)
            {
                string header = null;
                if (problem.Header != null) columns.TryGetValue(TableHeaders.Normalize(problem.Header), out header);
                var mark = new TableMark(TableFindings.SeverityOf(problem), problem.Message, words);
                if (problem.SheetRow > 0)
                {
                    if (bySheet == null)
                    {
                        bySheet = new Dictionary<int, TableEditorRow>();
                        foreach (TableEditorRow shown in rows)
                            if (!shown.IsNew && !bySheet.ContainsKey(shown.SheetRow)) bySheet.Add(shown.SheetRow, shown);
                    }
                    if (!bySheet.TryGetValue(problem.SheetRow, out TableEditorRow row)) result._above.Add(problem);
                    else if (header == null) First(result._rows, row, mark);
                    else First(result._cells, (row, header), mark);
                }
                else if (header != null) First(result._headers, header, mark);
                else result._above.Add(problem);
            }
            return result;

            void First<T>(Dictionary<T, TableMark> at, T key, TableMark mark)
            {
                if (!at.ContainsKey(key)) at.Add(key, mark);
            }
        }

        /// <summary>Excel's refusal wins. A list warning stands only on an otherwise unmarked cell.</summary>
        public static TableMark Cell(TableEditorWords words, TableMark read, TableMark finding, TableMark refusal = null, string offList = null) =>
            refusal ?? TableMark.Joined(words, read, finding) ?? (offList == null ? null : new TableMark(Severity.Warning, offList, words));

        /// <summary>Excel's refusal of a row, else its read problem and findings.</summary>
        public static TableMark Row(TableEditorWords words, TableMark read, TableMark finding, TableMark refusal) =>
            refusal ?? TableMark.Joined(words, read, finding);

        /// <summary>A typing refusal stands alone. Otherwise the first visible cell of a keyed table also says its row's words.</summary>
        public static TableMark Glyph(TableEditorWords words, TableMark cell, TableMark row, bool keyed, bool first, string typedRefusal = null)
        {
            if (typedRefusal != null)
            {
                string prefix = words.ErrorPrefix + " ";
                string message = typedRefusal.StartsWith(prefix, StringComparison.Ordinal) ? typedRefusal.Substring(prefix.Length) : typedRefusal;
                return new TableMark(Severity.Error, message, typedRefusal);
            }
            if (!keyed || !first || row == null) return cell;
            string rest = cell == null ? string.Empty : "\n" + cell.Text;
            Severity severity = cell != null && cell.Severity > row.Severity ? cell.Severity : row.Severity;
            return new TableMark(severity, row.Message + rest, words.RowPrefixed(row.Severity, row.Message) + rest);
        }

        /// <summary>The gravest mark for the row's colour, or null for no mark.</summary>
        public static Severity? RowSeverity(TableMark row, IEnumerable<TableMark> cells)
        {
            Severity? worst = row?.Severity;
            foreach (TableMark cell in cells)
                if (cell != null && (!worst.HasValue || cell.Severity > worst.Value)) worst = cell.Severity;
            return worst;
        }
    }
}
