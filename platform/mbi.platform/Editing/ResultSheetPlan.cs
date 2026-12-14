using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>A table the host found on a sheet, and where it sits, read on Excel's thread.</summary>
    public sealed class ExistingTable
    {
        /// <summary>Creates the table's place.</summary>
        /// <param name="name">The Excel table's name.</param>
        /// <param name="headerRow">Its header row, counted from 1.</param>
        /// <param name="firstColumn">Its first column, counted from 1.</param>
        /// <param name="columnCount">Its number of columns.</param>
        /// <param name="lastRow">Its last row, the total row included.</param>
        public ExistingTable(string name, int headerRow, int firstColumn, int columnCount, int lastRow)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A table name is required.", nameof(name));
            if (headerRow < 1 || lastRow < headerRow || lastRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(lastRow));
            if (firstColumn < 1 || columnCount < 1 || (long)firstColumn + columnCount - 1 > RawTable.SheetColumns)
                throw new ArgumentOutOfRangeException(nameof(columnCount));

            Name = name;
            HeaderRow = headerRow;
            FirstColumn = firstColumn;
            ColumnCount = columnCount;
            LastRow = lastRow;
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>Its header row.</summary>
        public int HeaderRow { get; }

        /// <summary>Its first column.</summary>
        public int FirstColumn { get; }

        /// <summary>Its number of columns.</summary>
        public int ColumnCount { get; }

        /// <summary>Its last row, the total row included.</summary>
        public int LastRow { get; }
    }

    /// <summary>A sheet the host found under a name a result sheet wants (design 3.6.9, Inspect), read on Excel's thread.</summary>
    public sealed class ExistingSheet
    {
        /// <summary>Creates what was found.</summary>
        /// <param name="name">The sheet's name, as Excel has it.</param>
        /// <param name="stampValue2">The <c>Value2</c> of its cells A1:C6, where a result sheet's stamp sits.</param>
        /// <param name="tables">The tables on it, each name once.</param>
        /// <param name="lastUsedRow">The last row of its used range; 0 for an empty sheet.</param>
        public ExistingSheet(string name, object stampValue2, IReadOnlyList<ExistingTable> tables, int lastUsedRow)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A sheet name is required.", nameof(name));
            if (tables == null || tables.Any(t => t == null)) throw new ArgumentException("A table is missing.", nameof(tables));
            if (tables.Select(t => t.Name).Distinct(ExcelNames.Comparer).Count() != tables.Count)
                throw new ArgumentException("A table name repeats, and Excel never repeats one.", nameof(tables));
            if (lastUsedRow < 0 || lastUsedRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(lastUsedRow));

            Name = name;
            StampValue2 = stampValue2;
            Tables = tables.ToList().AsReadOnly();
            LastUsedRow = lastUsedRow;
        }

        /// <summary>The sheet's name.</summary>
        public string Name { get; }

        /// <summary>The <c>Value2</c> of A1:C6.</summary>
        public object StampValue2 { get; }

        /// <summary>The tables on it.</summary>
        public IReadOnlyList<ExistingTable> Tables { get; }

        /// <summary>The last row of its used range.</summary>
        public int LastUsedRow { get; }
    }

    /// <summary>Where one block of a result sheet sits.</summary>
    public sealed class ResultBlockLayout
    {
        internal ResultBlockLayout(int titleRow, int lineCount, int headerRow, int bodyRowCount, int totalRow, int lastRow)
        {
            TitleRow = titleRow;
            LineCount = lineCount;
            HeaderRow = headerRow;
            BodyRowCount = bodyRowCount;
            TotalRow = totalRow;
            LastRow = lastRow;
        }

        /// <summary>The title row.</summary>
        public int TitleRow { get; }

        /// <summary>The number of lines, from the row under the title.</summary>
        public int LineCount { get; }

        /// <summary>The table's header row; 0 for a block of lines only.</summary>
        public int HeaderRow { get; }

        /// <summary>The table's body rows, from the row under the header; at least 1, since an empty table keeps one empty row.</summary>
        public int BodyRowCount { get; }

        /// <summary>The table's total row; 0 without one.</summary>
        public int TotalRow { get; }

        /// <summary>The block's last row.</summary>
        public int LastRow { get; }
    }

    /// <summary>
    /// Where each part of a result sheet sits, decided here where design 4.6 is silent, as RebarX's BBS page draws it
    /// (docs/rebarx/pages/2026-12-12-bbs-drawn): the stamp from row 1 and one blank row; then each block in turn, its
    /// title row, its lines, and its table's header row, body and total row, with one blank row between blocks;
    /// everything from column A.
    /// </summary>
    public sealed class ResultSheetLayout
    {
        internal ResultSheetLayout(int stampLastRow, IReadOnlyList<ResultBlockLayout> blocks, int columnCount)
        {
            StampLastRow = stampLastRow;
            Blocks = blocks;
            ColumnCount = columnCount;
        }

        /// <summary>The stamp's last row: its note.</summary>
        public int StampLastRow { get; }

        /// <summary>Where each block sits, in the sheet's order.</summary>
        public IReadOnlyList<ResultBlockLayout> Blocks { get; }

        /// <summary>The results' last row: the last block's.</summary>
        public int LastRow => Blocks[Blocks.Count - 1].LastRow;

        /// <summary>The widest part's columns: at least 3, the stamp's A to C.</summary>
        public int ColumnCount { get; }

        /// <summary>Lays a sheet out under its set's stamp. Throws when it does not fit on one sheet's rows.</summary>
        public static ResultSheetLayout Of(ResultStamp stamp, ResultSheet sheet)
        {
            if (stamp == null) throw new ArgumentNullException(nameof(stamp));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));

            var blocks = new List<ResultBlockLayout>(sheet.Blocks.Count);
            int columns = Columns;
            long last = stamp.RowCount;
            foreach (ResultBlock block in sheet.Blocks)
            {
                long title = last + 2;
                long header = 0, body = 0, total = 0;
                last = title + block.Lines.Count;
                if (block.Table != null)
                {
                    header = last + 1;
                    body = Math.Max(block.Table.Rows.Count, 1);
                    last = header + body;
                    if (block.Table.TotalRow != null) total = last = last + 1;
                    columns = Math.Max(columns, block.Table.Columns.Count);
                }
                if (last > RawTable.LastSheetRow)
                    throw new ArgumentException("The results take more than a sheet's 1,048,576 rows.", nameof(sheet));

                blocks.Add(new ResultBlockLayout((int)title, block.Lines.Count, (int)header, (int)body, (int)total, (int)last));
            }

            return new ResultSheetLayout(stamp.RowCount, blocks.AsReadOnly(), columns);
        }

        // The stamp's columns: A to C.
        private const int Columns = 3;
    }

    /// <summary>Whether a row change inserts or deletes.</summary>
    public enum RowChangeKind
    {
        /// <summary>Whole rows inserted, so everything from the row down moves down.</summary>
        Insert,

        /// <summary>Whole rows deleted, so everything under them moves up.</summary>
        Delete,
    }

    /// <summary>Whole sheet rows inserted or deleted, counted in the rows as they are when the change runs (design 4.6, rule 3).</summary>
    public struct RowChange : IEquatable<RowChange>
    {
        private RowChange(RowChangeKind kind, int row, int count)
        {
            Kind = kind;
            Row = row;
            Count = count;
        }

        /// <summary>Whether it inserts or deletes.</summary>
        public RowChangeKind Kind { get; }

        /// <summary>The first row inserted, or the first row deleted.</summary>
        public int Row { get; }

        /// <summary>How many rows.</summary>
        public int Count { get; }

        /// <summary><paramref name="count"/> rows inserted at <paramref name="row"/>.</summary>
        public static RowChange Insert(int row, int count) => new RowChange(RowChangeKind.Insert, row, count);

        /// <summary><paramref name="count"/> rows deleted from <paramref name="row"/> down.</summary>
        public static RowChange Delete(int row, int count) => new RowChange(RowChangeKind.Delete, row, count);

        /// <summary>The same kind, row and count.</summary>
        public bool Equals(RowChange other) => Kind == other.Kind && Row == other.Row && Count == other.Count;

        /// <summary>See <see cref="Equals(RowChange)"/>.</summary>
        public override bool Equals(object obj) => obj is RowChange other && Equals(other);

        /// <summary>A hash that agrees with <see cref="Equals(RowChange)"/>.</summary>
        public override int GetHashCode() => ((int)Kind * 397 ^ Row) * 397 ^ Count;

        /// <summary>The change in words, such as "insert 2 at 7".</summary>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} at {2}", Kind == RowChangeKind.Insert ? "insert" : "delete", Count, Row);
        }
    }

    /// <summary>
    /// How a result sheet is written (design 4.6, rewrite rules 2 and 3): to which sheet; whether it is created; and, for
    /// a rewrite in place, the module's tables deleted first, the whole rows then inserted or deleted, and the tables
    /// kept and resized. After the row changes every kept table's header sits on its row in <see cref="Layout"/>, and
    /// whatever lies under the old results lies under the new ones. The rows change in the gaps between the tables,
    /// never through one (rule 3), as long as a kept table that shrinks is resized before the row changes and one that
    /// grows after them.
    /// </summary>
    public sealed class ResultSheetPlan
    {
        internal ResultSheetPlan(string sheetName, bool createsSheet, bool isDiverted, ResultStampRead oldStamp,
                                 IEnumerable<string> tablesToDelete, IEnumerable<RowChange> rowChanges, IEnumerable<string> keptTables,
                                 ResultSheetLayout layout)
        {
            SheetName = sheetName;
            CreatesSheet = createsSheet;
            IsDiverted = isDiverted;
            OldStamp = oldStamp;
            TablesToDelete = tablesToDelete.ToList().AsReadOnly();
            RowChanges = rowChanges.ToList().AsReadOnly();
            KeptTables = keptTables.ToList().AsReadOnly();
            Layout = layout;
        }

        /// <summary>The sheet written: the result sheet's own name, or the next free "Name (n)" when that is another's sheet.</summary>
        public string SheetName { get; }

        /// <summary>Whether the sheet is added; otherwise it is rewritten in place.</summary>
        public bool CreatesSheet { get; }

        /// <summary>Whether the results go to another name than the result sheet's own, which the user is told (R-05).</summary>
        public bool IsDiverted { get; }

        /// <summary>The stamp on the sheet rewritten in place, for R-01 and R-02; <c>null</c> for a sheet added.</summary>
        public ResultStampRead OldStamp { get; }

        /// <summary>The module's tables on the sheet that cannot be kept where they are; deleted first, then created anew.</summary>
        public IReadOnlyList<string> TablesToDelete { get; }

        /// <summary>The whole rows inserted or deleted after that, in order.</summary>
        public IReadOnlyList<RowChange> RowChanges { get; }

        /// <summary>
        /// The tables kept and resized: one that shrinks before the row changes, one that grows after them. Every other
        /// table of the result sheet is created.
        /// </summary>
        public IReadOnlyList<string> KeptTables { get; }

        /// <summary>Where everything sits once the row changes are made.</summary>
        public ResultSheetLayout Layout { get; }
    }

    /// <summary>Plans the write of a result sheet (design 3.6.9 and 4.6).</summary>
    public static class ResultSheetPlanner
    {
        /// <summary>The last number tried for another name: "Name (2)" up to "Name (1000)".</summary>
        public const int LastNumber = 1000;

        /// <summary>
        /// Plans a result sheet's write. The sheet with its name is rewritten in place when it is the module's: its stamp
        /// reads under the module's title, and no table but the module's own sits in the rows the results fill. Otherwise,
        /// "Name (2)", "Name (3)" and on are tried in turn, and the first that is free or the module's takes the results
        /// (R-05): a free name is added, the module's is rewritten in place. A sheet that is not the module's is never touched.
        /// </summary>
        /// <param name="stamp">The set's stamp, which the sheet opens with.</param>
        /// <param name="sheet">What to write.</param>
        /// <param name="sheetNames">The name of every sheet in the workbook.</param>
        /// <param name="inspect">Reads the sheet with a name, on Excel's thread; asked only for names in <paramref name="sheetNames"/>.</param>
        public static ResultSheetPlan Plan(ResultStamp stamp, ResultSheet sheet, IReadOnlyCollection<string> sheetNames,
                                           Func<string, ExistingSheet> inspect)
        {
            if (stamp == null) throw new ArgumentNullException(nameof(stamp));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (sheetNames == null) throw new ArgumentNullException(nameof(sheetNames));
            if (inspect == null) throw new ArgumentNullException(nameof(inspect));
            if (sheetNames.Any(name => name == null)) throw new ArgumentException("A sheet name is missing.", nameof(sheetNames));

            ResultSheetLayout layout = ResultSheetLayout.Of(stamp, sheet);
            var spellings = new Dictionary<string, string>(ExcelNames.Comparer);
            foreach (string name in sheetNames)
            {
                if (!spellings.ContainsKey(name)) spellings.Add(name, name);
            }

            for (int number = 1; number <= LastNumber; number++)
            {
                string candidate = number == 1 ? sheet.Name : ExcelNames.NumberedSheetName(sheet.Name, number);
                if (!spellings.TryGetValue(candidate, out string spelling))
                {
                    return new ResultSheetPlan(candidate, true, number > 1, null, Enumerable.Empty<string>(), Enumerable.Empty<RowChange>(),
                                               Enumerable.Empty<string>(), layout);
                }

                ExistingSheet found = inspect(spelling);
                if (found == null || !ExcelNames.Comparer.Equals(found.Name, spelling))
                    throw new InvalidOperationException("The host gave no sheet named '" + spelling + "', though the workbook has one.");

                ResultStampRead read = ResultStampRead.TryRead(found.StampValue2, stamp.Title, out _);
                ResultSheetPlan plan = read == null ? null : TryRewrite(sheet, layout, found, spelling, number > 1, read);
                if (plan != null) return plan;
            }

            throw new InvalidOperationException("Every name from '" + sheet.Name + "' to '"
                                                + ExcelNames.NumberedSheetName(sheet.Name, LastNumber) + "' is another's sheet.");
        }

        // The plan for rewriting the module's sheet in place, or null when a table of someone else's sits in the rows the
        // results fill. The module's tables kept are those found from column A in the sheet's order, each under the one
        // before; the rows are then inserted or deleted segment by segment from the bottom up, so each change leaves the
        // rows above it where they are, and the stamp's first six rows never move.
        private static ResultSheetPlan TryRewrite(ResultSheet sheet, ResultSheetLayout layout, ExistingSheet found, string sheetName,
                                                  bool diverted, ResultStampRead stamp)
        {
            var onSheet = found.Tables.ToDictionary(t => t.Name, ExcelNames.Comparer);
            var anchors = new List<KeyValuePair<ExistingTable, ResultBlockLayout>>();
            var kept = new List<string>();
            var toDelete = new List<string>();
            int above = ResultStampRead.Rows;
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ResultTable table = sheet.Blocks[i].Table;
                if (table == null || !onSheet.TryGetValue(table.Name, out ExistingTable old)) continue;
                if (old.FirstColumn == 1 && old.HeaderRow > above)
                {
                    anchors.Add(new KeyValuePair<ExistingTable, ResultBlockLayout>(old, layout.Blocks[i]));
                    kept.Add(table.Name);
                    above = old.LastRow;
                }
                else
                {
                    toDelete.Add(table.Name);
                }
            }

            // Where the old results end: under the last table kept; with none, at the last row used, since every row from
            // the stamp down is then the module's. A stamp that reads fills row 6, so that row is never above the stamp.
            int oldEnd = anchors.Count > 0 ? anchors[anchors.Count - 1].Key.LastRow : found.LastUsedRow;
            var moduleTables = new HashSet<string>(sheet.Tables.Select(t => t.Name), ExcelNames.Comparer);
            if (found.Tables.Any(t => !moduleTables.Contains(t.Name) && t.HeaderRow <= oldEnd)) return null;

            // With nothing under the old results, rows added at their foot would move nothing.
            bool nothingBelow = found.LastUsedRow <= oldEnd;
            var changes = new List<RowChange>();
            int lowerOld = oldEnd + 1, lowerNew = layout.LastRow + 1;
            for (int k = anchors.Count - 1; k >= 0; k--)
            {
                ExistingTable old = anchors[k].Key;
                ResultBlockLayout place = anchors[k].Value;
                int delta = (lowerNew - place.HeaderRow) - (lowerOld - old.HeaderRow);
                if (delta > 0 && !(k == anchors.Count - 1 && nothingBelow)) changes.Add(RowChange.Insert(old.LastRow + 1, delta));
                else if (delta < 0) changes.Add(RowChange.Delete(old.HeaderRow + place.LastRow - place.HeaderRow + 1, -delta));
                lowerOld = old.HeaderRow;
                lowerNew = place.HeaderRow;
            }

            int top = lowerNew - lowerOld;
            if (top > 0 && !(anchors.Count == 0 && nothingBelow)) changes.Add(RowChange.Insert(ResultStampRead.Rows + 1, top));
            else if (top < 0) changes.Add(RowChange.Delete(layout.StampLastRow + 1, -top));

            return new ResultSheetPlan(sheetName, false, diverted, stamp, toDelete, changes, kept, layout);
        }
    }
}
