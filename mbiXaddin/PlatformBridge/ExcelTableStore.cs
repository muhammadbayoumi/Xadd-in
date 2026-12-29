// ExcelTableStore.cs: the host's IWorkbookTableStore, SH-4's write half (#139; #1277 part 1, #1278). A module reaches it
// through IModuleHost.TryGetService; ModuleBridge registers it. Each call reads the table again (ExcelTables.ReadTable),
// asks TableWriteMap for a plan, and carries the plan out here, the only COM in it.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Engines;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Writes, inserts and deletes rows in the tables of a press's workbook, and watches them for the user's own changes. It
    /// is made off Excel's thread as well as on it (the services map's factory), so it reaches the shell's services only
    /// inside a call, after the thread check, as <see cref="ExcelWorkbookTables"/> does (<c>:41</c>). <see cref="StoreFor"/>
    /// touches nothing of Excel's and may be called on any thread; the store's calls and <see cref="WatchChanges"/> check it.
    /// </summary>
    internal sealed class ExcelTableStore : IWorkbookTableStore
    {
        internal const string LogSource = "TableStore";

        private readonly Func<ShellHostServices> _services;
        private readonly ILoggerService _logger;
        private readonly int _uiThreadId;

        /// <param name="services">The shell's services, asked for on Excel's thread only.</param>
        /// <param name="logger">The host's logger; null logs nothing.</param>
        /// <param name="uiThreadId">Excel's thread.</param>
        public ExcelTableStore(Func<ShellHostServices> services, ILoggerService logger, int uiThreadId)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _logger = logger;
            _uiThreadId = uiThreadId;
        }

        /// <inheritdoc />
        public ITableStore StoreFor(WorkbookRef workbook)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            return new Store(this, workbook);
        }

        /// <inheritdoc />
        public IDisposable WatchChanges(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas, Action<string> changed)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));
            if (changed == null) throw new ArgumentNullException(nameof(changed));
            OnExcelThread();

            // The held RCW is the key table's: never released here, nor by the watcher.
            Excel.Workbook book;
            if (!_services().ExcelAnchors.TryFindHeld(workbook, out book)) return ExcelWorkbookChanges.None;
            return ExcelWorkbookChanges.Watch(book, schemas, changed, _logger);
        }

        private void OnExcelThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != _uiThreadId)
                throw new InvalidOperationException("Tables are written on Excel's thread.");
        }

        private ReadResult Read(WorkbookRef workbook, TableSchema schema)
        {
            OnExcelThread();
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            ShellHostServices services = _services();
            Excel.Workbook book;
            if (!services.ExcelAnchors.TryFindHeld(workbook, out book)) return TableReadMap.Closed;
            return ExcelWorkbookTables.ReadHeld(book, schema, services.Hasher);
        }

        /// <summary>
        /// One call: finds the workbook, reads the table again, plans, and carries the plan out on the table found again by
        /// its name. Nothing is written unless the plan holds; a COM error while carrying it out becomes its outcome.
        /// </summary>
        private WriteResult Change(WorkbookRef workbook, TableSchema schema, Func<ReadResult, TableWritePlan> plan,
                                   Func<Excel.Worksheet, Excel.ListObject, TableWritePlan, WriteResult> apply)
        {
            OnExcelThread();
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            ShellHostServices services = _services();
            // The held RCW is the key table's: never released here.
            Excel.Workbook book;
            if (!services.ExcelAnchors.TryFindHeld(workbook, out book)) return TableWriteMap.Closed;

            TableWritePlan planned = plan(ExcelWorkbookTables.ReadHeld(book, schema, services.Hasher));
            if (planned.Refusal != null) return planned.Refusal;

            Excel.Worksheet worksheet = null;
            Excel.ListObject listObject = null;
            try
            {
                if (!Find(book, schema.DefaultName, out worksheet, out listObject))
                    return WriteResult.Fail(WriteOutcome.Missing, "The workbook has no table named '" + schema.DefaultName + "'.");
                // Before the first change of any kind: a column that the values need is not added for values that cannot go in.
                WriteResult hidden = Hidden(worksheet, listObject, planned);
                if (hidden != null) return hidden;
                return planned.NewColumns.Count == 0 ? apply(worksheet, listObject, planned) : AddColumns(schema, worksheet, listObject, planned, apply);
            }
            catch (InvalidComObjectException)
            {
                return TableWriteMap.Closed;
            }
            catch (COMException ex)
            {
                // A locked target cell on a protected sheet was already Locked before anything was written (ApplyCells), and an
                // insert or delete on one never reaches Excel, so a refusal here is never a locked cell: edit mode is Busy.
                WriteResult result = TableWriteMap.Error(ex.ErrorCode, lockedCell: false);
                if (result.Outcome == WriteOutcome.Failed) _logger?.LogWarning("A table write failed: " + result.Detail, LogSource);
                return result;
            }
            finally
            {
                ComInterop.Release(listObject);
                ComInterop.Release(worksheet);
            }
        }

        // Why a plan cannot go in while rows of the table are hidden, or null (#2697). Under a filter Excel takes a row only at the end, and refuses any other with the
        // code of a busy Excel, so that the edit would wait for good; and it gives an array over a hidden row to other rows.
        private static WriteResult Hidden(Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan)
        {
            if (!TableWriteMap.TakesRows(plan) && ExcelTableBody.IsFiltered(listObject)) return TableWriteMap.RowsHidden(worksheet.Name);
            // Without a new column the cells are the first change, and what writes them looks at the rows itself (BlocksInPlace.Put): asked once, not twice.
            if (plan.Cells.Count == 0 || plan.NewColumns.Count == 0) return null;
            Excel.Range within = null;
            try
            {
                within = listObject.DataBodyRange;
                if (within == null) return null;
                using (var body = new ExcelTableBody(worksheet, within))
                    return BlocksInPlace.CanPut(body, TableWriteMap.Blocks(plan.Cells)) ? null : TableWriteMap.RowsHidden(worksheet.Name);
            }
            finally { ComInterop.Release(within); }
        }

        // Whether an edit that changes cells too can put rows in or out of a table now: under any filter on the sheet the cells may be refused after the rows went (the
        // numbers of the zones after one that is deleted), so nothing of it begins. Where Excel does not answer, that is told as it is and nothing begins: it is no yes.
        private WriteResult TakesRows(WorkbookRef workbook, TableSchema schema)
        {
            OnExcelThread();
            Excel.Workbook book;
            if (!_services().ExcelAnchors.TryFindHeld(workbook, out book)) return TableWriteMap.Closed;
            Excel.Worksheet worksheet = null;
            Excel.ListObject listObject = null;
            try
            {
                return Find(book, schema.DefaultName, out worksheet, out listObject) && ExcelTableBody.HasFilterOn(worksheet) ? TableWriteMap.RowsHidden(worksheet.Name) : WriteResult.Written;
            }
            catch (COMException ex) { return TableWriteMap.Error(ex.ErrorCode, lockedCell: false); }
            catch (InvalidComObjectException) { return TableWriteMap.Closed; }
            finally
            {
                ComInterop.Release(listObject);
                ComInterop.Release(worksheet);
            }
        }

        // Adds the columns that the plan needs and the table lacks (#2643), and then carries it out. The window reads the table again after its own write, so it
        // needs no event of these.
        private static WriteResult AddColumns(TableSchema schema, Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan,
                                              Func<Excel.Worksheet, Excel.ListObject, TableWritePlan, WriteResult> apply)
        {
            Excel.Application app = null;
            try
            {
                app = worksheet.Application;
                Excel.Application excel = app;
                return NewColumns.Put(new ExcelTableColumns(worksheet, listObject), schema, plan.NewColumns, () => WorksheetRenderer.BeginFastWrite(excel),
                                      () => apply(worksheet, listObject, plan));
            }
            finally { ComInterop.Release(app); }
        }

        // Writes the planned cells with Value2, one array write per rectangle of them (TableWriteMap.Blocks), after the re-read
        // has proved them. On a protected sheet a locked target cell is Locked before anything is written.
        private static WriteResult ApplyCells(Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan)
        {
            if (plan.Cells.Count == 0) return WriteResult.Written;
            Excel.Range body = null;
            try
            {
                body = listObject.DataBodyRange;
                if (body == null) return WriteResult.Fail(WriteOutcome.Moved, "The table has no rows any more.");
                if (worksheet.ProtectContents)
                {
                    foreach (TableCellWrite cell in plan.Cells)
                    {
                        if (IsLocked(body, cell)) return TableWriteMap.Locked(worksheet.Name);
                    }
                }
                return SetBlocks(worksheet, body, TableWriteMap.Blocks(plan.Cells)) ? WriteResult.Written : TableWriteMap.RowsHidden(worksheet.Name);
            }
            finally { ComInterop.Release(body); }
        }

        // Adds the rows of a project's open workbook in a few calls (RowsInOneCall); else each planned row with ListRows.Add, then writes its given cells. A row at the end is added without a position,
        // the call that fills a table's insert row when it has no data row (8cf0da8d).
        private static WriteResult ApplyInserts(Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan)
        {
            if (worksheet.ProtectContents) return TableWriteMap.Locked(worksheet.Name);
            // Several rows in one call are pushed in above the last one, which Excel takes under no filter.
            if (RowsInOneCall.IsFor(plan.Inserts) && !ExcelTableBody.HasFilterOn(worksheet))
            {
                // No macro of the workbook's sorts the table between two of these calls. The project looks at it again by itself then (OpenProject.WriteTo).
                Excel.Application app = null;
                try
                {
                    app = worksheet.Application;
                    using (WorksheetRenderer.BeginFastWrite(app)) return RowsInOneCall.Put(new ExcelTableRows(worksheet, listObject), plan.Inserts) ?? WriteResult.WrittenRows(plan.Inserted);
                }
                finally { ComInterop.Release(app); }
            }
            Excel.ListRows rows = null;
            Excel.Application host = null;
            IDisposable quiet = null;
            try
            {
                // Under a filter they go in one by one, and no macro sorts the table between them either.
                if (RowsInOneCall.IsFor(plan.Inserts))
                {
                    host = worksheet.Application;
                    quiet = WorksheetRenderer.BeginFastWrite(host);
                }
                rows = listObject.ListRows;
                foreach (TableRowInsert insert in plan.Inserts)
                {
                    Excel.ListRow row = null;
                    Excel.Range range = null;
                    try
                    {
                        row = insert.AtEnd ? rows.Add(Type.Missing) : rows.Add(insert.Position);
                        range = row.Range;

                        // A calculated column has filled its cell by now. What the project held there does not go over that.
                        Excel.Range added = range;
                        Func<int, bool> filled = _ => false;
                        if (insert.KeepsFormulas && !(range.HasFormula is bool any && !any)) filled = column => ExcelTables.HoldsFormula(added, 0, column);
                        using (var into = new ExcelTableBody(worksheet, range))
                            foreach (TableCellBlock block in TableWriteMap.Blocks(TableWriteMap.Beside(insert.Cells, filled))) BlocksInPlace.PutNew(into, block);
                    }
                    finally
                    {
                        ComInterop.Release(range);
                        ComInterop.Release(row);
                    }
                }
                return WriteResult.WrittenRows(plan.Inserted);
            }
            finally
            {
                ComInterop.Release(rows);
                quiet?.Dispose();
                ComInterop.Release(host);
            }
        }

        // Deletes the planned rows, the lowest first, so no row moves under another.
        private static WriteResult ApplyDeletes(Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan)
        {
            if (plan.Deletes.Count == 0) return WriteResult.Written;
            if (worksheet.ProtectContents) return TableWriteMap.Locked(worksheet.Name);
            Excel.ListRows rows = null;
            try
            {
                rows = listObject.ListRows;
                foreach (int position in plan.Deletes)
                {
                    Excel.ListRow row = null;
                    try
                    {
                        row = rows[position];
                        row.Delete();
                    }
                    finally { ComInterop.Release(row); }
                }
                return WriteResult.Written;
            }
            finally { ComInterop.Release(rows); }
        }

        // Blocks of cells, their corners counted within the body or the inserted row: all of them, or none where a row of one is hidden (#2697).
        internal static bool SetBlocks(Excel.Worksheet worksheet, Excel.Range within, IReadOnlyList<TableCellBlock> blocks)
        {
            using (var body = new ExcelTableBody(worksheet, within)) return BlocksInPlace.Put(body, blocks);
        }

        private static bool IsLocked(Excel.Range within, TableCellWrite cell)
        {
            Excel.Range target = null;
            try
            {
                target = (Excel.Range)within.Cells[cell.BodyRow, cell.Column];
                object locked = target.Locked;
                return !(locked is bool flag) || flag;
            }
            finally { ComInterop.Release(target); }
        }

        /// <summary>
        /// The first table in the workbook whose name equals <paramref name="tableName"/>, ignoring case, with its sheet, as
        /// <see cref="ExcelTables.ReadTable"/> finds it. Both are the caller's to release.
        /// </summary>
        private static bool Find(Excel.Workbook book, string tableName, out Excel.Worksheet worksheet, out Excel.ListObject listObject)
        {
            worksheet = null;
            listObject = null;
            Excel.Sheets worksheets = null;
            try
            {
                worksheets = book.Worksheets;
                int worksheetCount = worksheets.Count;
                for (int i = 1; i <= worksheetCount; i++)
                {
                    Excel.Worksheet sheet = (Excel.Worksheet)worksheets[i];
                    Excel.ListObjects listObjects = null;
                    try
                    {
                        listObjects = sheet.ListObjects;
                        int tableCount = listObjects.Count;
                        for (int j = 1; j <= tableCount; j++)
                        {
                            Excel.ListObject table = listObjects[j];
                            if (string.Equals(table.Name, tableName, StringComparison.OrdinalIgnoreCase))
                            {
                                worksheet = sheet;
                                listObject = table;
                                return true;
                            }
                            ComInterop.Release(table);
                        }
                    }
                    finally
                    {
                        ComInterop.Release(listObjects);
                        if (worksheet == null) ComInterop.Release(sheet);
                    }
                }
                return false;
            }
            finally { ComInterop.Release(worksheets); }
        }

        /// <summary>One workbook's store: the workbook's key, and nothing of Excel's.</summary>
        private sealed class Store : ITableStore, IRowGate
        {
            private readonly ExcelTableStore _tables;
            private readonly WorkbookRef _workbook;

            public Store(ExcelTableStore tables, WorkbookRef workbook)
            {
                _tables = tables;
                _workbook = workbook;
            }

            public ReadResult Read(TableSchema schema) => _tables.Read(_workbook, schema);

            public WriteResult CanChangeRows(TableSchema schema, bool isAtEnd) => isAtEnd ? WriteResult.Written : _tables.TakesRows(_workbook, schema);

            public WriteResult Write(TableSchema schema, IReadOnlyList<CellWrite> writes)
            {
                if (writes == null) throw new ArgumentNullException(nameof(writes));
                return _tables.Change(_workbook, schema, read => TableWriteMap.Write(read, schema, writes), ApplyCells);
            }

            public WriteResult InsertRows(TableSchema schema, int position, IReadOnlyList<IReadOnlyDictionary<string, CellValue>> rows)
            {
                if (rows == null) throw new ArgumentNullException(nameof(rows));
                return _tables.Change(_workbook, schema, read => TableWriteMap.Insert(read, schema, position, rows), ApplyInserts);
            }

            public WriteResult DeleteRows(TableSchema schema, IReadOnlyList<RowRef> rows)
            {
                if (rows == null) throw new ArgumentNullException(nameof(rows));
                return _tables.Change(_workbook, schema, read => TableWriteMap.Delete(read, schema, rows), ApplyDeletes);
            }
        }
    }
}
