using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.hosting;

namespace mbi.platform.editing
{
    /// <summary>A table the host found on a sheet, and where it sits, read on Excel's thread.</summary>
    public sealed class ExistingTable
    {
        /// <summary>Creates the table's place.</summary>
        /// <param name="name">The Excel table's name.</param>
        /// <param name="headerRow">Its header row, counted from 1.</param>
        /// <param name="firstColumn">Its first column, counted from 1.</param>
        /// <param name="headers">Its header row's texts, as Excel shows them, from its first column on.</param>
        /// <param name="lastRow">Its last row, the total row included.</param>
        /// <param name="showsTotalRow">Whether its last row is a total row.</param>
        public ExistingTable(string name, int headerRow, int firstColumn, IReadOnlyList<string> headers, int lastRow, bool showsTotalRow = false)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A table name is required.", nameof(name));
            if (headers == null || headers.Count == 0 || headers.Any(h => h == null))
                throw new ArgumentException("A table has at least one header.", nameof(headers));
            string[] headerCopy = headers.ToArray();
            if (headerRow < 1 || lastRow < headerRow || lastRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(lastRow));
            if (firstColumn < 1) throw new ArgumentOutOfRangeException(nameof(firstColumn));
            if ((long)firstColumn + headerCopy.Length - 1 > RawTable.SheetColumns)
                throw new ArgumentOutOfRangeException(nameof(headers));

            Name = name;
            HeaderRow = headerRow;
            FirstColumn = firstColumn;
            Headers = Array.AsReadOnly(headerCopy);
            LastRow = lastRow;
            ShowsTotalRow = showsTotalRow;
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>Its header row.</summary>
        public int HeaderRow { get; }

        /// <summary>Its first column.</summary>
        public int FirstColumn { get; }

        /// <summary>Its header row's texts, as Excel shows them, from its first column on.</summary>
        public IReadOnlyList<string> Headers { get; }

        /// <summary>Its number of columns.</summary>
        public int ColumnCount => Headers.Count;

        /// <summary>Its last row, the total row included.</summary>
        public int LastRow { get; }

        /// <summary>Whether its last row is a total row.</summary>
        public bool ShowsTotalRow { get; }
    }

    /// <summary>A table of the module's that a rewrite in place keeps (design 4.6 rule 3).</summary>
    public sealed class KeptTable
    {
        internal KeptTable(string name, string foundName, int oldHeaderRow, int oldLastRow,
                           int newHeaderRow, int newLastRow, bool keepsTotalRow, bool extended)
        {
            Name = name;
            FoundName = foundName;
            OldHeaderRow = oldHeaderRow;
            OldLastRow = oldLastRow;
            NewHeaderRow = newHeaderRow;
            NewLastRow = newLastRow;
            KeepsTotalRow = keepsTotalRow;
            RestoreEmptyBody = extended;
            ResizeBeforeRowChanges = !extended && !keepsTotalRow && newLastRow - newHeaderRow < oldLastRow - oldHeaderRow;
        }

        /// <summary>The module's name for it.</summary>
        public string Name { get; }

        /// <summary>
        /// Its name on the sheet. When it differs from <see cref="Name"/> in any way, case included, the table is
        /// renamed to <see cref="Name"/> before anything else (answer 5).
        /// </summary>
        public string FoundName { get; }

        /// <summary>Its header row, as found.</summary>
        public int OldHeaderRow { get; }

        /// <summary>Its last row, the total row included, as found.</summary>
        public int OldLastRow { get; }

        /// <summary>Its header row once the plan is carried out: its block's in <see cref="ResultSheetPlan.Layout"/>.</summary>
        public int NewHeaderRow { get; }

        /// <summary>Its last row once the plan is carried out: its block's in <see cref="ResultSheetPlan.Layout"/>.</summary>
        public int NewLastRow { get; }

        /// <summary>
        /// Whether the previous and new results both have a total row. Its total row then stays on, and the row changes
        /// inside it, right above the total row, give it its new height: it is never resized. Excel leaves on, with no error,
        /// a total row that a formula elsewhere refers to, and turning one off moves the cells under it (#1767).
        /// </summary>
        public bool KeepsTotalRow { get; }

        /// <summary>Resize to the original header and single empty body row before inserting rows, then to the final size.</summary>
        public bool RestoreEmptyBody { get; }

        /// <summary>
        /// Whether it shrinks, and so is resized to its new height at its old header row before the row changes. One
        /// that grows, keeps its height or has extra rows beyond the stamp is resized after them, at its new place.
        /// Never true with <see cref="KeepsTotalRow"/>.
        /// </summary>
        public bool ResizeBeforeRowChanges { get; }
    }

    /// <summary>A sheet the host found, under a name a result sheet wants or holding its tables (design 3.6.9, Inspect), read on Excel's thread.</summary>
    public sealed class ExistingSheet
    {
        /// <summary>Creates what was found.</summary>
        /// <param name="name">The sheet's name, as Excel has it.</param>
        /// <param name="stampValue2">The <c>Value2</c> of its cells A1:C7, where a result sheet's stamp sits.</param>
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

        /// <summary>The <c>Value2</c> of A1:C7.</summary>
        public object StampValue2 { get; }

        /// <summary>The tables on it.</summary>
        public IReadOnlyList<ExistingTable> Tables { get; }

        /// <summary>The last row of its used range.</summary>
        public int LastUsedRow { get; }
    }

    /// <summary>A table anywhere in the workbook, and the sheet that holds it, read on Excel's thread (design 4.2.4).</summary>
    public sealed class WorkbookTable
    {
        /// <summary>Creates the table's name and sheet.</summary>
        /// <param name="name">The Excel table's name.</param>
        /// <param name="sheetName">The name of the sheet that holds it.</param>
        public WorkbookTable(string name, string sheetName)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A table name is required.", nameof(name));
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", nameof(sheetName));

            Name = name;
            SheetName = sheetName;
        }

        /// <summary>The Excel table's name.</summary>
        public string Name { get; }

        /// <summary>The name of the sheet that holds it.</summary>
        public string SheetName { get; }
    }

    /// <summary>The workbook's sheets, tables and defined names, read on Excel's thread before a result sheet is planned (design 4.2.4).</summary>
    public sealed class WorkbookNames
    {
        /// <summary>Creates the workbook's names.</summary>
        /// <param name="sheetNames">The name of every sheet in the workbook, worksheets and chart sheets alike.</param>
        /// <param name="tables">Every table in the workbook.</param>
        /// <param name="definedNames">Every defined name, without a sheet's prefix.</param>
        public WorkbookNames(IReadOnlyCollection<string> sheetNames, IReadOnlyCollection<WorkbookTable> tables, IReadOnlyCollection<string> definedNames)
        {
            if (sheetNames == null) throw new ArgumentNullException(nameof(sheetNames));
            if (tables == null) throw new ArgumentNullException(nameof(tables));
            if (definedNames == null) throw new ArgumentNullException(nameof(definedNames));

            List<string> sheetList = sheetNames.ToList();
            List<WorkbookTable> tableList = tables.ToList();
            List<string> nameList = definedNames.ToList();

            if (sheetList.Any(name => name == null)) throw new ArgumentException("A sheet name is missing.", nameof(sheetNames));
            if (tableList.Any(t => t == null)) throw new ArgumentException("A table is missing.", nameof(tables));
            if (nameList.Any(name => name == null)) throw new ArgumentException("A defined name is missing.", nameof(definedNames));
            if (tableList.Select(t => t.Name).Distinct(ExcelNames.Comparer).Count() != tableList.Count)
                throw new ArgumentException("A table name repeats, and Excel never repeats one.", nameof(tables));

            var sheets = new HashSet<string>(sheetList, ExcelNames.Comparer);
            if (tableList.Any(t => !sheets.Contains(t.SheetName)))
                throw new ArgumentException("A table sits on a sheet the workbook does not have.", nameof(tables));

            SheetNames = sheetList.AsReadOnly();
            Tables = tableList.AsReadOnly();
            DefinedNames = nameList.AsReadOnly();
        }

        /// <summary>The name of every sheet in the workbook, worksheets and chart sheets alike.</summary>
        public IReadOnlyList<string> SheetNames { get; }

        /// <summary>Every table in the workbook.</summary>
        public IReadOnlyList<WorkbookTable> Tables { get; }

        /// <summary>Every defined name, without a sheet's prefix.</summary>
        public IReadOnlyList<string> DefinedNames { get; }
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

        /// <summary>
        /// Whole arrays split by this change (#1867). Each boundary is the first row below a cut. An insert
        /// has one cut, a deletion has two. An array wholly inside the deleted rows needs no separate clear.
        /// </summary>
        /// <param name="lastColumn">The last used column on the result sheet.</param>
        /// <param name="hasArray">Whether any cell from the left to the right column of a row belongs to an array.</param>
        /// <param name="arrayAt">The full array containing a cell, given its row and column.</param>
        public IEnumerable<SheetRange> SplitArrays(int lastColumn, Func<int, int, int, bool> hasArray,
                                                   Func<int, int, SheetRange> arrayAt)
        {
            foreach (int boundary in Boundaries())
            {
                int first = 1;
                while (first <= lastColumn && hasArray(boundary, first, lastColumn))
                {
                    // Find the first array by halves (at most 14 probes), then skip its entire width.
                    int last = lastColumn;
                    while (first < last)
                    {
                        int middle = (first + last) / 2;
                        if (hasArray(boundary, first, middle)) last = middle;
                        else first = middle + 1;
                    }

                    SheetRange array = arrayAt(boundary, first);
                    if (array.FirstColumn > first || array.LastColumn < first ||
                        array.FirstRow > boundary || array.LastRow < boundary)
                        throw new InvalidOperationException("The array does not contain the cell queried.");
                    // An array crossing both edges of a deletion was already found at the upper edge.
                    if (array.FirstRow < boundary && (boundary == Row || array.FirstRow >= Row))
                        yield return array;
                    first = array.LastColumn + 1;
                }
            }
        }

        private IEnumerable<int> Boundaries()
        {
            if (Row > 1) yield return Row;
            if (Kind == RowChangeKind.Delete && Count <= RawTable.LastSheetRow - Row) yield return Row + Count;
        }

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

    /// <summary>A block of cells, its rows and columns counted from 1 and both ends included.</summary>
    public sealed class SheetRange : IEquatable<SheetRange>
    {
        /// <summary>Creates a block of cells.</summary>
        /// <param name="firstRow">The first row, counted from 1.</param>
        /// <param name="lastRow">The last row, included.</param>
        /// <param name="firstColumn">The first column, counted from 1.</param>
        /// <param name="lastColumn">The last column, included.</param>
        public SheetRange(int firstRow, int lastRow, int firstColumn, int lastColumn)
        {
            if (firstRow < 1) throw new ArgumentOutOfRangeException(nameof(firstRow));
            if (lastRow < firstRow || lastRow > RawTable.LastSheetRow) throw new ArgumentOutOfRangeException(nameof(lastRow));
            if (firstColumn < 1) throw new ArgumentOutOfRangeException(nameof(firstColumn));
            if (lastColumn < firstColumn || lastColumn > RawTable.SheetColumns) throw new ArgumentOutOfRangeException(nameof(lastColumn));

            FirstRow = firstRow;
            LastRow = lastRow;
            FirstColumn = firstColumn;
            LastColumn = lastColumn;
        }

        /// <summary>The first row, counted from 1.</summary>
        public int FirstRow { get; }

        /// <summary>The last row, included.</summary>
        public int LastRow { get; }

        /// <summary>The first column, counted from 1.</summary>
        public int FirstColumn { get; }

        /// <summary>The last column, included.</summary>
        public int LastColumn { get; }

        /// <summary>The same rows and columns.</summary>
        public bool Equals(SheetRange other)
        {
            return other != null
                && FirstRow == other.FirstRow
                && LastRow == other.LastRow
                && FirstColumn == other.FirstColumn
                && LastColumn == other.LastColumn;
        }

        /// <summary>See <see cref="Equals(SheetRange)"/>.</summary>
        public override bool Equals(object obj) => Equals(obj as SheetRange);

        /// <summary>A hash that agrees with <see cref="Equals(SheetRange)"/>.</summary>
        public override int GetHashCode()
        {
            return (((FirstRow * 397 ^ LastRow) * 397) ^ FirstColumn) * 397 ^ LastColumn;
        }

        /// <summary>The range in words, such as "rows 7-14, columns 1-3".</summary>
        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "rows {0}-{1}, columns {2}-{3}",
                                 FirstRow, LastRow, FirstColumn, LastColumn);
        }
    }

    /// <summary>What the user agreed to when a result sheet is refused, so that it is written after all (design 4.6; the owner's answers on #303).</summary>
    [Flags]
    public enum ResultSheetAgreements
    {
        /// <summary>Nothing: every refusal stands.</summary>
        None = 0,

        /// <summary>Through R-04's "Rewrite result sheets", that the module's own sheet, refused <see cref="ResultSheetRefusalKind.StampUnreadable"/> because no stamp of the module's reads at A1:C7, is rewritten in place (the owner's answer 3).</summary>
        RewriteUnreadableStamp = 1,

        /// <summary>That the tables with other columns than the module writes, refused <see cref="ResultSheetRefusalKind.ColumnsDiffer"/>, are deleted and created again.</summary>
        RecreateChangedTables = 2,

        /// <summary>That a sheet holding none of the module's tables, refused <see cref="ResultSheetRefusalKind.NoModuleTables"/>, is rewritten in place (the owner's answer 8). Under a stamp that reads, the old results end at the stamp's results row (<see cref="ResultStampRead.ResultsLastRow"/>), and only under one that does not does every row from the stamp down to the last used row count as the old results.</summary>
        RewriteWithoutTables = 4,
    }

    /// <summary>Why a result sheet is not written (design 4.6; the owner's answers on #303).</summary>
    public enum ResultSheetRefusalKind
    {
        /// <summary>
        /// A table of the result sheet, under a name it has now, had or dropped, sits on a sheet that is neither its name
        /// nor a "Name (n)", or its tables sit on more than one of those: the user renamed the sheet or moved a table.
        /// Nothing is written until the user renames those tables or that sheet, or puts the tables back on one sheet.
        /// </summary>
        TablesElsewhere,

        /// <summary>The module's own sheet has no stamp that reads at A1:C7 (R-04). The user is told, and the sheet is rewritten in place only once the user agrees.</summary>
        StampUnreadable,

        /// <summary>A table of the user's sits in the rows the results fill on the module's own sheet. The user moves it first.</summary>
        UserTableAmongResults,

        /// <summary>A defined name already holds the name the plan gives a table, by creating it or by renaming a kept one (design 4.2.4).</summary>
        NameTaken,

        /// <summary>Every name from the result sheet's own to "Name (1000)" is another's sheet.</summary>
        NoFreeName,

        /// <summary>
        /// Tables of the module's on the sheet have other columns than the module writes: the user's edit, or a newer
        /// module's layout (design 4.6 rule 3). The user is told; once they agree
        /// (<see cref="ResultSheetAgreements.RecreateChangedTables"/>), those tables are deleted and created again.
        /// </summary>
        ColumnsDiffer,

        /// <summary>
        /// The sheet is the module's, but it holds none of the module's tables, so under a stamp that does not read, where
        /// the old results end is unknown. The user is told; once they agree (<see cref="ResultSheetAgreements.RewriteWithoutTables"/>),
        /// the sheet is rewritten in place: under a stamp that reads, the old results end at the stamp's results row, and
        /// only under one that does not does every row from the stamp down to the last used row count as the old results
        /// (the owner's answer 8).
        /// </summary>
        NoModuleTables,

        /// <summary>
        /// A table of the module's, under a name it has now, had or dropped, is not where the module wrote it. It may be off
        /// column A, out of the blocks' order, in the stamp's rows, or below the old results' last row. Nothing is written,
        /// and no agreement lifts it. The user puts the table back (the owner's answer on #303, -7707308977).
        /// </summary>
        TablesMoved,
    }

    /// <summary>Why a result sheet is not written, and what is in the way.</summary>
    public sealed class ResultSheetRefusal
    {
        internal ResultSheetRefusal(ResultSheetRefusalKind kind, string sheetName, IEnumerable<WorkbookTable> tables, IEnumerable<string> names)
        {
            Kind = kind;
            SheetName = sheetName;
            Tables = (tables ?? Enumerable.Empty<WorkbookTable>()).ToList().AsReadOnly();
            Names = (names ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
        }

        /// <summary>Why the sheet is not written.</summary>
        public ResultSheetRefusalKind Kind { get; }

        /// <summary>The module's sheet, as Excel spells it, for <see cref="ResultSheetRefusalKind.StampUnreadable"/>, <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>, <see cref="ResultSheetRefusalKind.ColumnsDiffer"/>, <see cref="ResultSheetRefusalKind.NoModuleTables"/> and <see cref="ResultSheetRefusalKind.TablesMoved"/>; <c>null</c> for the others.</summary>
        public string SheetName { get; }

        /// <summary>
        /// For <see cref="ResultSheetRefusalKind.TablesElsewhere"/>, the result sheet's tables that sit where they should
        /// not, each with its sheet, in the result sheet's order. For <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>,
        /// the user's tables among the results; for <see cref="ResultSheetRefusalKind.ColumnsDiffer"/>, the tables with other
        /// columns than the module writes, under their names on the sheet; for <see cref="ResultSheetRefusalKind.TablesMoved"/>,
        /// the tables the user moved, under their names on the sheet; each in the sheet's order. Empty for the others.
        /// </summary>
        public IReadOnlyList<WorkbookTable> Tables { get; }

        /// <summary>For <see cref="ResultSheetRefusalKind.NameTaken"/>, the tables the plan would create, or the kept ones it would rename, whose names a defined name holds, in the result sheet's order. Empty for the others.</summary>
        public IReadOnlyList<string> Names { get; }
    }

    /// <summary>
    /// How a result sheet is written (design 4.6, rewrite rules 2 and 3): to which sheet; whether it is created; and, for
    /// a rewrite in place, the module's tables deleted first, the whole rows then inserted or deleted, and the tables
    /// kept and resized. After the row changes every kept table's header sits on its row in <see cref="Layout"/>, and
    /// edits outside the inputs can be overwritten. The rows change in the gaps between the tables, in extra rows
    /// absorbed below the old results, or right above the total row of a table that keeps it
    /// (<see cref="KeptTable.KeepsTotalRow"/>), as long as the host carries a rewrite in place out in this order:
    /// <list type="number">
    /// <item><description>rename the kept tables found under another name (<see cref="KeptTable.FoundName"/>);</description></item>
    /// <item><description>delete <see cref="TablesToDelete"/>;</description></item>
    /// <item><description>turn off the total row of every kept table without <see cref="KeptTable.KeepsTotalRow"/>;</description></item>
    /// <item><description>restore the previous empty extent of a table Excel extended below the results;</description></item>
    /// <item><description>resize the kept tables that shrink (<see cref="KeptTable.ResizeBeforeRowChanges"/>);</description></item>
    /// <item><description>make <see cref="RowChanges"/>, in order;</description></item>
    /// <item><description>resize the other kept tables without <see cref="KeptTable.KeepsTotalRow"/>;</description></item>
    /// <item><description>clear <see cref="ClearRanges"/>;</description></item>
    /// <item><description>write the stamp, with <see cref="Layout"/>'s <see cref="ResultSheetLayout.LastRow"/> as its results row, the titles and lines, each kept table's headers, number formats and body, create every other table, and only then show and write the total rows (#1765).</description></item>
    /// </list>
    /// </summary>
    public sealed class ResultSheetPlan
    {
        internal ResultSheetPlan(string sheetName, bool createsSheet, bool isDiverted, ResultStampRead oldStamp,
                                 IEnumerable<string> tablesToDelete, IEnumerable<RowChange> rowChanges, IEnumerable<KeptTable> keptTables,
                                 ResultSheetLayout layout, ResultSheetRefusal refusal, IEnumerable<SheetRange> clearRanges = null,
                                 IEnumerable<string> changedTables = null, IEnumerable<string> droppedTables = null)
        {
            SheetName = sheetName;
            CreatesSheet = createsSheet;
            IsDiverted = isDiverted;
            OldStamp = oldStamp;
            TablesToDelete = tablesToDelete.ToList().AsReadOnly();
            RowChanges = rowChanges.ToList().AsReadOnly();
            KeptTables = keptTables.ToList().AsReadOnly();
            Layout = layout;
            Refusal = refusal;
            ClearRanges = (clearRanges ?? Enumerable.Empty<SheetRange>()).ToList().AsReadOnly();
            ChangedTables = (changedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
            DroppedTables = (droppedTables ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
        }

        /// <summary>The sheet written: the module's sheet, found by its tables or its stamp, or else the result sheet's own name or the next free "Name (n)" (R-05).</summary>
        public string SheetName { get; }

        /// <summary>Whether the sheet is added; otherwise it is rewritten in place.</summary>
        public bool CreatesSheet { get; }

        /// <summary>Whether the results go to another name than the result sheet's own, which the user is told (R-05).</summary>
        public bool IsDiverted { get; }

        /// <summary>
        /// The stamp on the sheet rewritten in place, for R-01 and R-02; <c>null</c> for a sheet added, and for a sheet
        /// rewritten in place though its stamp does not read, the user having agreed (R-04).
        /// </summary>
        public ResultStampRead OldStamp { get; }

        /// <summary>
        /// The module's tables on the sheet, under their names there, deleted first: in the blocks' order, those that
        /// cannot be kept where they are, which are created anew, and those whose columns changed
        /// (<see cref="ChangedTables"/>), created again under the module's names; then, in the sheet's order, the
        /// dropped ones (<see cref="DroppedTables"/>), never created again.
        /// </summary>
        public IReadOnlyList<string> TablesToDelete { get; }

        /// <summary>The whole rows inserted or deleted after that, in order.</summary>
        public IReadOnlyList<RowChange> RowChanges { get; }

        /// <summary>
        /// The tables kept and resized, in the order of the sheet's blocks: one that shrinks before the row changes, one
        /// that grows after them. Every other table of the result sheet is created.
        /// </summary>
        public IReadOnlyList<KeptTable> KeptTables { get; }

        /// <summary>The module's tables deleted and created again because their columns changed (design 4.6 rule 3), under the module's names, in the sheet's order. The user agreed to it (<see cref="ResultSheetAgreements.RecreateChangedTables"/>).</summary>
        public IReadOnlyList<string> ChangedTables { get; }

        /// <summary>The tables of earlier table layouts deleted for good, under their names on the sheet, in the sheet's order. The user is told (answer 5). Empty for a sheet added and for a refusal.</summary>
        public IReadOnlyList<string> DroppedTables { get; }

        /// <summary>
        /// The cells cleared after the row changes, before anything is written. Every cell from row 8 down to
        /// <see cref="Layout"/>'s last row, and from column A to <see cref="Layout"/>'s column count, that no kept table
        /// covers at its new place. Rows 1 to 7 are rewritten by the stamp. Empty for a sheet added and for a refusal.
        /// </summary>
        public IReadOnlyList<SheetRange> ClearRanges { get; }

        /// <summary>Where everything sits once the row changes are made.</summary>
        public ResultSheetLayout Layout { get; }

        /// <summary>Why the sheet is not written; <c>null</c> when the plan can be carried out.</summary>
        public ResultSheetRefusal Refusal { get; }
    }

    /// <summary>Plans the write of a result sheet (design 3.6.9 and 4.6).</summary>
    public static class ResultSheetPlanner
    {
        /// <summary>The last number tried for another name: "Name (2)" up to "Name (1000)".</summary>
        public const int LastNumber = 1000;

        /// <summary>
        /// Plans a result sheet's write. A table of the sheet's, found under a name it has now, a former name or a dropped
        /// one, on a non-module sheet, or on more than one module sheet, refuses
        /// <see cref="ResultSheetRefusalKind.TablesElsewhere"/> without inspecting any sheet. A single module sheet
        /// holding any of them is the module's sheet, whatever other names are free: it is rewritten in place when its
        /// stamp reads, or refused <see cref="ResultSheetRefusalKind.StampUnreadable"/> otherwise. With no table of the
        /// sheet anywhere in the workbook, "Name", "Name (2)" and on up to <see cref="LastNumber"/> are tried in turn: a
        /// free name is added, a taken name whose stamp reads is rewritten in place, a taken name whose A1 holds the title
        /// refuses <see cref="ResultSheetRefusalKind.StampUnreadable"/>, any other taken name is skipped, and none free
        /// refuses <see cref="ResultSheetRefusalKind.NoFreeName"/>. A sheet refused
        /// <see cref="ResultSheetRefusalKind.StampUnreadable"/> is rewritten in place instead, with no stamp read, when
        /// the user agreed (<see cref="ResultSheetAgreements.RewriteUnreadableStamp"/>). A user's table among the results
        /// on the module's sheet refuses <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>. A table of the
        /// module's with other columns than it writes refuses <see cref="ResultSheetRefusalKind.ColumnsDiffer"/>, and a sheet
        /// with none of its tables <see cref="ResultSheetRefusalKind.NoModuleTables"/>, until the user agrees
        /// (<see cref="ResultSheetAgreements.RecreateChangedTables"/>, <see cref="ResultSheetAgreements.RewriteWithoutTables"/>).
        /// Once the module's sheet is rewritten, a table of the module's on it that is not where the module wrote it, off
        /// column A, in the stamp's rows, out of the blocks' order or below the old results' last row, refuses
        /// <see cref="ResultSheetRefusalKind.TablesMoved"/> before any other refusal of the rewrite, whatever the user agreed.
        /// When the stamp confirms the previous output was empty, the last table may have extra rows below the
        /// stamped end if its header is still in place and its columns match.
        /// Before any plan is carried out, every name it gives a table is checked against the workbook's defined names, and
        /// a match refuses <see cref="ResultSheetRefusalKind.NameTaken"/>.
        /// </summary>
        /// <param name="stamp">The set's stamp, which the sheet opens with.</param>
        /// <param name="sheet">What to write.</param>
        /// <param name="workbook">The workbook's sheets, tables and defined names.</param>
        /// <param name="inspect">Reads the sheet with a name, on Excel's thread; asked only for names in <see cref="WorkbookNames.SheetNames"/>, under their spelling there.</param>
        /// <param name="agreed">What the user agreed to, each lifting the refusal its member of <see cref="ResultSheetAgreements"/> names. Without an agreement, that refusal stands.</param>
        /// <param name="hasher">Verifies a previous empty output. Without it a table beyond the stamp is refused.</param>
        public static ResultSheetPlan Plan(ResultStamp stamp, ResultSheet sheet, WorkbookNames workbook,
                                           Func<string, ExistingSheet> inspect, ResultSheetAgreements agreed = ResultSheetAgreements.None,
                                           IContentHasher hasher = null)
        {
            if (stamp == null) throw new ArgumentNullException(nameof(stamp));
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (inspect == null) throw new ArgumentNullException(nameof(inspect));

            ResultSheetLayout layout = ResultSheetLayout.Of(stamp, sheet);
            var spellings = new Dictionary<string, string>(ExcelNames.Comparer);
            foreach (string name in workbook.SheetNames)
            {
                if (!spellings.ContainsKey(name)) spellings.Add(name, name);
            }

            var workbookTablesByName = workbook.Tables.ToDictionary(t => t.Name, ExcelNames.Comparer);
            var heldTables = new List<WorkbookTable>();
            foreach (string name in ModuleNames(sheet))
            {
                if (workbookTablesByName.TryGetValue(name, out WorkbookTable held)) heldTables.Add(held);
            }

            if (heldTables.Count > 0)
            {
                var holders = new HashSet<string>(ExcelNames.Comparer);
                var nonModuleHolders = new HashSet<string>(ExcelNames.Comparer);
                foreach (WorkbookTable held in heldTables)
                {
                    if (holders.Add(held.SheetName) && !IsModuleName(sheet.Name, held.SheetName))
                        nonModuleHolders.Add(held.SheetName);
                }

                if (nonModuleHolders.Count > 0)
                {
                    List<WorkbookTable> elsewhere = heldTables.Where(t => nonModuleHolders.Contains(t.SheetName)).ToList();
                    return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.TablesElsewhere, null,
                                                                         elsewhere, Enumerable.Empty<string>()));
                }

                if (holders.Count > 1)
                {
                    return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.TablesElsewhere, null,
                                                                         heldTables, Enumerable.Empty<string>()));
                }

                string holderSpelling = spellings[heldTables[0].SheetName];
                ExistingSheet found = InspectChecked(holderSpelling, workbook, inspect);
                ResultStampRead read = ResultStampRead.TryRead(found.StampValue2, stamp.Title, out _);
                if (read == null && !agreed.HasFlag(ResultSheetAgreements.RewriteUnreadableStamp))
                {
                    return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.StampUnreadable, holderSpelling,
                                                                         Enumerable.Empty<WorkbookTable>(), Enumerable.Empty<string>()));
                }

                ResultSheetPlan plan = Rewrite(sheet, layout, found, holderSpelling, !ExcelNames.Comparer.Equals(holderSpelling, sheet.Name), read, agreed, hasher);
                return plan.Refusal != null ? plan : CheckDefinedNames(sheet, layout, workbook, plan);
            }

            for (int number = 1; number <= LastNumber; number++)
            {
                string candidate = number == 1 ? sheet.Name : ExcelNames.NumberedSheetName(sheet.Name, number);
                if (!spellings.TryGetValue(candidate, out string spelling))
                {
                    var added = new ResultSheetPlan(candidate, true, number > 1, null, Enumerable.Empty<string>(),
                                                    Enumerable.Empty<RowChange>(), Enumerable.Empty<KeptTable>(), layout, null);
                    return CheckDefinedNames(sheet, layout, workbook, added);
                }

                ExistingSheet found = InspectChecked(spelling, workbook, inspect);
                ResultStampRead read = ResultStampRead.TryRead(found.StampValue2, stamp.Title, out bool owned);
                if (read != null || (owned && agreed.HasFlag(ResultSheetAgreements.RewriteUnreadableStamp)))
                {
                    ResultSheetPlan plan = Rewrite(sheet, layout, found, spelling, number > 1, read, agreed, hasher);
                    return plan.Refusal != null ? plan : CheckDefinedNames(sheet, layout, workbook, plan);
                }

                if (owned)
                {
                    return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.StampUnreadable, spelling,
                                                                         Enumerable.Empty<WorkbookTable>(), Enumerable.Empty<string>()));
                }
            }

            return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.NoFreeName, null,
                                                                 Enumerable.Empty<WorkbookTable>(), Enumerable.Empty<string>()));
        }

        // Every name the module lays claim to on a sheet: each table's, then its former names, then the dropped tables'.
        private static IEnumerable<string> ModuleNames(ResultSheet sheet)
        {
            foreach (ResultTable table in sheet.Tables)
            {
                yield return table.Name;
                foreach (string formerName in table.FormerNames) yield return formerName;
            }
            foreach (string dropped in sheet.DroppedTables) yield return dropped;
        }

        private static bool IsModuleName(string baseName, string name)
        {
            if (ExcelNames.Comparer.Equals(baseName, name)) return true;
            for (int number = 2; number <= LastNumber; number++)
            {
                if (ExcelNames.Comparer.Equals(ExcelNames.NumberedSheetName(baseName, number), name)) return true;
            }
            return false;
        }

        private static ExistingSheet InspectChecked(string spelling, WorkbookNames workbook, Func<string, ExistingSheet> inspect)
        {
            ExistingSheet found = inspect(spelling);
            if (found == null || !ExcelNames.Comparer.Equals(found.Name, spelling))
                throw new InvalidOperationException("The host gave no sheet named '" + spelling + "', though the workbook has one.");

            var expectedTables = new HashSet<string>(
                workbook.Tables.Where(t => ExcelNames.Comparer.Equals(t.SheetName, spelling)).Select(t => t.Name),
                ExcelNames.Comparer);
            if (!expectedTables.SetEquals(found.Tables.Select(t => t.Name)))
                throw new InvalidOperationException("The host's tables on '" + spelling + "' differ from the workbook's.");

            return found;
        }

        private static ResultSheetPlan CheckDefinedNames(ResultSheet sheet, ResultSheetLayout layout, WorkbookNames workbook,
                                                         ResultSheetPlan plan)
        {
            if (workbook.DefinedNames.Count == 0) return plan;
            var defined = new HashSet<string>(workbook.DefinedNames, ExcelNames.Comparer);
            // A kept table found under another name is renamed, which Excel refuses when a defined name holds its new one.
            var kept = new HashSet<string>(plan.KeptTables.Where(t => ExcelNames.Comparer.Equals(t.FoundName, t.Name)).Select(t => t.Name),
                                           ExcelNames.Comparer);
            List<string> taken = sheet.Tables
                .Select(t => t.Name)
                .Where(name => !kept.Contains(name) && defined.Contains(name))
                .ToList();
            if (taken.Count == 0) return plan;

            return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.NameTaken, null,
                                                                 Enumerable.Empty<WorkbookTable>(), taken));
        }

        private static ResultSheetPlan Refused(ResultSheet sheet, ResultSheetLayout layout, ResultSheetRefusal refusal)
        {
            return new ResultSheetPlan(refusal.SheetName ?? sheet.Name, false, false, null,
                                       Enumerable.Empty<string>(), Enumerable.Empty<RowChange>(), Enumerable.Empty<KeptTable>(),
                                       layout, refusal);
        }

        // Whether a table found on the sheet has other columns than the module writes now (design 4.6, rule 3).
        private static bool ColumnsChanged(ExistingTable old, ResultTable table)
        {
            if (old.Headers.Count != table.Columns.Count) return true;
            for (int c = 0; c < old.Headers.Count; c++)
            {
                if (!TableHeaders.Comparer.Equals(TableHeaders.Normalize(old.Headers[c]), table.Columns[c].Header)) return true;
            }
            return false;
        }

        // #1855: Excel can absorb text into a table or turn a formula into its total row. Current cells cannot tell
        // whether the table was empty before the edit. Compare the stored output with one blank row per table.
        private static bool WasEmpty(ResultSheet sheet, ResultStampRead stamp, IContentHasher hasher)
        {
            if (hasher == null) return false;
            var empty = new List<ResultTableCells>();
            foreach (ResultTable table in sheet.Tables)
            {
                var cells = new object[2, table.Columns.Count];
                for (int c = 0; c < table.Columns.Count; c++) cells[0, c] = table.Columns[c].Header;
                empty.Add(new ResultTableCells(table.Name, 2, table.Columns.Count, cells));
            }
            return ResultFingerprints.Of(empty, hasher) == stamp.OutputFingerprint;
        }

        // The plan for rewriting the module's sheet in place, or a refusal: TablesMoved when a table of the module's is not
        // where the module wrote it, whatever the user agreed; UserTableAmongResults when a table of someone else's sits in
        // the rows the results fill; ColumnsDiffer or NoModuleTables when the user did not agree. Each block's table is the
        // sheet's table under its name, or else under the first of its former names; once no table has moved, it is kept
        // when it has the columns the module writes now. The rows are then inserted or deleted segment by segment from the
        // bottom up, so each change leaves the rows above it where they are, and the stamp's first seven rows never move.
        private static ResultSheetPlan Rewrite(ResultSheet sheet, ResultSheetLayout layout, ExistingSheet found, string sheetName,
                                               bool diverted, ResultStampRead stamp, ResultSheetAgreements agreed, IContentHasher hasher)
        {
            var onSheet = found.Tables.ToDictionary(t => t.Name, ExcelNames.Comparer);
            var moduleNames = new HashSet<string>(ModuleNames(sheet), ExcelNames.Comparer);

            // Each block's table on the sheet.
            var oldOf = new ExistingTable[sheet.Blocks.Count];
            var foundOfBlocks = new HashSet<ExistingTable>();
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ResultTable table = sheet.Blocks[i].Table;
                if (table == null) continue;
                ExistingTable old;
                if (onSheet.TryGetValue(table.Name, out old))
                {
                    oldOf[i] = old;
                    foundOfBlocks.Add(old);
                    continue;
                }
                foreach (string formerName in table.FormerNames)
                {
                    if (onSheet.TryGetValue(formerName, out old))
                    {
                        oldOf[i] = old;
                        foundOfBlocks.Add(old);
                        break;
                    }
                }
            }

            // The dropped tables: of the module's, but no block's.
            List<ExistingTable> dropped = found.Tables.Where(t => moduleNames.Contains(t.Name) && !foundOfBlocks.Contains(t)).ToList();

            // The tables the user moved, which nothing lifts: off column A, or in the stamp's rows; a block's table also
            // above the closest earlier block's table that was found and did not move, so out of the blocks' order, and not
            // itself an earlier table for the next. A table below the stamped end normally moved too.
            var moved = new HashSet<ExistingTable>();
            ExistingTable extended = null;
            int stampRows = ResultStampRead.Rows;
            int above = stampRows;
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ExistingTable old = oldOf[i];
                if (old == null) continue;
                if (old.FirstColumn != 1 || old.HeaderRow <= above)
                {
                    moved.Add(old);
                    continue;
                }
                if (stamp != null && old.LastRow > stamp.ResultsLastRow)
                {
                    if (i == oldOf.Length - 1 && old.HeaderRow + 1 == stamp.ResultsLastRow
                        && !ColumnsChanged(old, sheet.Blocks[i].Table) && WasEmpty(sheet, stamp, hasher))
                        extended = old;
                    else moved.Add(old);
                    continue;
                }
                above = old.LastRow;
            }
            foreach (ExistingTable old in dropped)
            {
                if (old.FirstColumn != 1 || old.HeaderRow <= stampRows || (stamp != null && old.LastRow > stamp.ResultsLastRow)) moved.Add(old);
            }
            if (moved.Count > 0)
            {
                return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.TablesMoved, sheetName,
                                                                     found.Tables.Where(moved.Contains).Select(t => new WorkbookTable(t.Name, sheetName)),
                                                                     Enumerable.Empty<string>()));
            }

            // The kept tables: once no table has moved, every block's table found is in column A and in order, so one is
            // kept when it has the module's columns.
            var anchors = new List<KeyValuePair<ExistingTable, ResultBlockLayout>>();
            var kept = new List<KeptTable>();
            var widths = new List<int>();
            var deletedOf = new Dictionary<ExistingTable, ResultTable>();
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                ResultTable table = sheet.Blocks[i].Table;
                ExistingTable old = oldOf[i];
                if (table == null || old == null) continue;
                ResultBlockLayout place = layout.Blocks[i];
                if (ColumnsChanged(old, table))
                {
                    deletedOf.Add(old, table);
                    continue;
                }
                anchors.Add(new KeyValuePair<ExistingTable, ResultBlockLayout>(old, place));
                widths.Add(table.Columns.Count);
                kept.Add(new KeptTable(table.Name, old.Name, old.HeaderRow, old.LastRow, place.HeaderRow, place.LastRow,
                                       old != extended && old.ShowsTotalRow && place.TotalRow != 0, old == extended));
            }

            // Deleted, each under its name on the sheet: the blocks' tables not kept, in the blocks' order; then every
            // other table of the module's on the sheet, which is dropped for good, in the sheet's order.
            var toDelete = new List<string>();
            for (int i = 0; i < sheet.Blocks.Count; i++)
            {
                if (oldOf[i] != null && deletedOf.ContainsKey(oldOf[i])) toDelete.Add(oldOf[i].Name);
            }
            List<string> droppedTables = dropped.Select(t => t.Name).ToList();
            toDelete.AddRange(droppedTables);

            // The tables whose columns changed, in the sheet's order.
            List<ExistingTable> changed = found.Tables
                .Where(t => deletedOf.ContainsKey(t) && ColumnsChanged(t, deletedOf[t])).ToList();

            // Where the old results end: under a stamp that reads, at its results row, which says where the module's last
            // write ended, with module tables on the sheet and with none. Under one that does not read, the user having
            // agreed, it is under the lowest of the module's tables on the sheet, kept or not; with none on the sheet it is
            // unknown, so the sheet is refused unless the user agreed, and then every row from the stamp down to the last
            // used row counts as the old results.
            List<ExistingTable> moduleTables = found.Tables.Where(t => moduleNames.Contains(t.Name)).ToList();
            if (moduleTables.Count == 0 && !agreed.HasFlag(ResultSheetAgreements.RewriteWithoutTables))
            {
                return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.NoModuleTables, sheetName,
                                                                     Enumerable.Empty<WorkbookTable>(), Enumerable.Empty<string>()));
            }
            int oldEnd = stamp != null ? stamp.ResultsLastRow
                                       : moduleTables.Select(t => t.LastRow).DefaultIfEmpty(found.LastUsedRow).Max();
            List<WorkbookTable> inTheWay = found.Tables
                .Where(t => !moduleNames.Contains(t.Name) && t.HeaderRow <= oldEnd)
                .Select(t => new WorkbookTable(t.Name, sheetName))
                .ToList();
            if (inTheWay.Count > 0)
            {
                return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.UserTableAmongResults, sheetName,
                                                                     inTheWay, Enumerable.Empty<string>()));
            }

            if (changed.Count > 0 && !agreed.HasFlag(ResultSheetAgreements.RecreateChangedTables))
            {
                return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.ColumnsDiffer, sheetName,
                                                                     changed.Select(t => new WorkbookTable(t.Name, sheetName)), Enumerable.Empty<string>()));
            }

            // An extension can share rows with a neighboring table. Leave its header below the new results
            // or the next press would refuse UserTableAmongResults. Resize the extension after the inserts.
            int foot = oldEnd;
            if (extended != null)
                foot = found.Tables.Where(t => t.HeaderRow > oldEnd).Select(t => t.HeaderRow - 1)
                            .Append(extended.LastRow).Min();
            bool nothingBelow = found.LastUsedRow <= foot;
            var changes = new List<RowChange>();
            int lowerOld = foot + 1, lowerNew = layout.LastRow + 1;
            for (int k = anchors.Count - 1; k >= 0; k--)
            {
                ExistingTable old = anchors[k].Key;
                ResultBlockLayout place = anchors[k].Value;
                int delta = (lowerNew - place.HeaderRow) - (lowerOld - old.HeaderRow);
                // Resize releases surplus rows outside the stamp without deleting whole worksheet rows.
                if (old == extended) delta = Math.Max(0, delta);
                // A table that keeps its total row takes its own rows inside it, right above that row, and only the rest in the
                // gap under it.
                bool keepsTotalRow = kept[k].KeepsTotalRow;
                int inside = keepsTotalRow ? (place.LastRow - place.HeaderRow) - (old.LastRow - old.HeaderRow) : 0;
                delta -= inside;
                if (delta > 0 && !(k == anchors.Count - 1 && nothingBelow))
                    changes.Add(RowChange.Insert((old == extended ? foot : old.LastRow) + 1, delta));
                else if (delta < 0)
                    changes.Add(RowChange.Delete(keepsTotalRow ? old.LastRow + 1 : old.HeaderRow + place.LastRow - place.HeaderRow + 1, -delta));
                if (inside > 0) changes.Add(RowChange.Insert(old.LastRow, inside));
                else if (inside < 0) changes.Add(RowChange.Delete(old.LastRow + inside, -inside));
                lowerOld = old.HeaderRow;
                lowerNew = place.HeaderRow;
            }

            int top = lowerNew - lowerOld;
            if (top > 0 && !(anchors.Count == 0 && nothingBelow)) changes.Add(RowChange.Insert(ResultStampRead.Rows + 1, top));
            else if (top < 0) changes.Add(RowChange.Delete(layout.StampLastRow + 1, -top));

            return new ResultSheetPlan(sheetName, false, diverted, stamp, toDelete, changes, kept, layout, null,
                                       ClearRanges(layout, kept, widths), changed.Select(t => deletedOf[t].Name).ToList(), droppedTables);
        }

        // The cells no kept table covers at its new place, from row 8 down to the results' last row and from column A to
        // the layout's last column: each run of rows free of kept tables, across all the columns, and, in a kept table's
        // own rows, what lies to the right of it when it is narrower than the layout.
        private static List<SheetRange> ClearRanges(ResultSheetLayout layout, IReadOnlyList<KeptTable> kept, IReadOnlyList<int> widths)
        {
            var ranges = new List<SheetRange>();
            int row = ResultStampRead.Rows + 1;
            for (int k = 0; k < kept.Count; k++)
            {
                if (kept[k].NewHeaderRow > row)
                    ranges.Add(new SheetRange(row, kept[k].NewHeaderRow - 1, 1, layout.ColumnCount));
                if (widths[k] < layout.ColumnCount)
                    ranges.Add(new SheetRange(kept[k].NewHeaderRow, kept[k].NewLastRow, widths[k] + 1, layout.ColumnCount));
                row = kept[k].NewLastRow + 1;
            }
            if (row <= layout.LastRow) ranges.Add(new SheetRange(row, layout.LastRow, 1, layout.ColumnCount));
            return ranges;
        }
    }
}
