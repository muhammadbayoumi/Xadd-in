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

    /// <summary>A sheet the host found, under a name a result sheet wants or holding its tables (design 3.6.9, Inspect), read on Excel's thread.</summary>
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

    /// <summary>Why a result sheet is not written (design 4.6; the owner's answers on #303).</summary>
    public enum ResultSheetRefusalKind
    {
        /// <summary>
        /// A table of the result sheet sits on a sheet that is neither its name nor a "Name (n)", or its tables sit on more
        /// than one of those: the user renamed the sheet or moved a table. Nothing is written until the user renames those
        /// tables or that sheet, or puts the tables back on one sheet.
        /// </summary>
        TablesElsewhere,

        /// <summary>The module's own sheet has no stamp that reads at A1:C6 (R-04). The user is told, and the sheet is rewritten in place only once the user agrees.</summary>
        StampUnreadable,

        /// <summary>A table of the user's sits in the rows the results fill on the module's own sheet. The user moves it first.</summary>
        UserTableAmongResults,

        /// <summary>A defined name already holds the name of a table the plan would create (design 4.2.4).</summary>
        NameTaken,

        /// <summary>Every name from the result sheet's own to "Name (1000)" is another's sheet.</summary>
        NoFreeName,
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

        /// <summary>The module's sheet, as Excel spells it, for <see cref="ResultSheetRefusalKind.StampUnreadable"/> and <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>; <c>null</c> for the others.</summary>
        public string SheetName { get; }

        /// <summary>
        /// For <see cref="ResultSheetRefusalKind.TablesElsewhere"/>, the result sheet's tables that sit where they should
        /// not, each with its sheet, in the result sheet's order. For <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>,
        /// the user's tables among the results, in the sheet's order. Empty for the others.
        /// </summary>
        public IReadOnlyList<WorkbookTable> Tables { get; }

        /// <summary>For <see cref="ResultSheetRefusalKind.NameTaken"/>, the tables the plan would create whose names a defined name holds, in the result sheet's order. Empty for the others.</summary>
        public IReadOnlyList<string> Names { get; }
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
                                 ResultSheetLayout layout, ResultSheetRefusal refusal)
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
        }

        /// <summary>The sheet written: the module's sheet, found by its tables or its stamp, or else the result sheet's own name or the next free "Name (n)" (R-05).</summary>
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

        /// <summary>Why the sheet is not written; <c>null</c> when the plan can be carried out.</summary>
        public ResultSheetRefusal Refusal { get; }
    }

    /// <summary>Plans the write of a result sheet (design 3.6.9 and 4.6).</summary>
    public static class ResultSheetPlanner
    {
        /// <summary>The last number tried for another name: "Name (2)" up to "Name (1000)".</summary>
        public const int LastNumber = 1000;

        /// <summary>
        /// Plans a result sheet's write. A table of the sheet on a non-module sheet, or on more than one module sheet,
        /// refuses <see cref="ResultSheetRefusalKind.TablesElsewhere"/> without inspecting any sheet. A single module sheet
        /// holding any of the sheet's tables is the module's sheet, whatever other names are free: it is rewritten in place
        /// when its stamp reads, or refused <see cref="ResultSheetRefusalKind.StampUnreadable"/> otherwise. With no table of
        /// the sheet anywhere in the workbook, "Name", "Name (2)" and on up to <see cref="LastNumber"/> are tried in turn: a
        /// free name is added, a taken name whose stamp reads is rewritten in place, a taken name whose A1 holds the title
        /// refuses <see cref="ResultSheetRefusalKind.StampUnreadable"/>, any other taken name is skipped, and none free
        /// refuses <see cref="ResultSheetRefusalKind.NoFreeName"/>. A user's table among the results on the module's sheet
        /// refuses <see cref="ResultSheetRefusalKind.UserTableAmongResults"/>. Before any plan is carried out, every table
        /// it would create is checked against the workbook's defined names, and a match refuses
        /// <see cref="ResultSheetRefusalKind.NameTaken"/>.
        /// </summary>
        /// <param name="stamp">The set's stamp, which the sheet opens with.</param>
        /// <param name="sheet">What to write.</param>
        /// <param name="workbook">The workbook's sheets, tables and defined names.</param>
        /// <param name="inspect">Reads the sheet with a name, on Excel's thread; asked only for names in <see cref="WorkbookNames.SheetNames"/>, under their spelling there.</param>
        public static ResultSheetPlan Plan(ResultStamp stamp, ResultSheet sheet, WorkbookNames workbook,
                                           Func<string, ExistingSheet> inspect)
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
            foreach (ResultTable table in sheet.Tables)
            {
                if (workbookTablesByName.TryGetValue(table.Name, out WorkbookTable held))
                    heldTables.Add(held);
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
                if (read == null)
                {
                    return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.StampUnreadable, holderSpelling,
                                                                         Enumerable.Empty<WorkbookTable>(), Enumerable.Empty<string>()));
                }

                ResultSheetPlan plan = Rewrite(sheet, layout, found, holderSpelling, !ExcelNames.Comparer.Equals(holderSpelling, sheet.Name), read);
                return plan.Refusal != null ? plan : CheckDefinedNames(sheet, layout, workbook, plan);
            }

            for (int number = 1; number <= LastNumber; number++)
            {
                string candidate = number == 1 ? sheet.Name : ExcelNames.NumberedSheetName(sheet.Name, number);
                if (!spellings.TryGetValue(candidate, out string spelling))
                {
                    var added = new ResultSheetPlan(candidate, true, number > 1, null, Enumerable.Empty<string>(),
                                                    Enumerable.Empty<RowChange>(), Enumerable.Empty<string>(), layout, null);
                    return CheckDefinedNames(sheet, layout, workbook, added);
                }

                ExistingSheet found = InspectChecked(spelling, workbook, inspect);
                ResultStampRead read = ResultStampRead.TryRead(found.StampValue2, stamp.Title, out bool owned);
                if (read != null)
                {
                    ResultSheetPlan plan = Rewrite(sheet, layout, found, spelling, number > 1, read);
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
            var kept = new HashSet<string>(plan.KeptTables, ExcelNames.Comparer);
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
                                       Enumerable.Empty<string>(), Enumerable.Empty<RowChange>(), Enumerable.Empty<string>(),
                                       layout, refusal);
        }

        // The plan for rewriting the module's sheet in place, or a UserTableAmongResults refusal when a table of someone
        // else's sits in the rows the results fill. The module's tables kept are those found from column A in the sheet's
        // order, each under the one before; the rows are then inserted or deleted segment by segment from the bottom up, so
        // each change leaves the rows above it where they are, and the stamp's first six rows never move.
        private static ResultSheetPlan Rewrite(ResultSheet sheet, ResultSheetLayout layout, ExistingSheet found, string sheetName,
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
            List<WorkbookTable> inTheWay = found.Tables
                .Where(t => !moduleTables.Contains(t.Name) && t.HeaderRow <= oldEnd)
                .Select(t => new WorkbookTable(t.Name, sheetName))
                .ToList();
            if (inTheWay.Count > 0)
            {
                return Refused(sheet, layout, new ResultSheetRefusal(ResultSheetRefusalKind.UserTableAmongResults, sheetName,
                                                                     inTheWay, Enumerable.Empty<string>()));
            }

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

            return new ResultSheetPlan(sheetName, false, diverted, stamp, toDelete, changes, kept, layout, null);
        }
    }
}
