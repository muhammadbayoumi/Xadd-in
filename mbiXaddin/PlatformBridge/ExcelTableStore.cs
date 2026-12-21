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
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Writes, inserts and deletes rows in the tables of a press's workbook, and watches them for the user's own changes. It
    /// is made off Excel's thread as well as on it (the services map's factory), so it reaches the shell's services only
    /// inside a call, after the thread check, as <see cref="ExcelWorkbookTables"/> does (<c>:41</c>).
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
            return ReadHeld(book, schema, services);
        }

        private static ReadResult ReadHeld(Excel.Workbook book, TableSchema schema, ShellHostServices services)
        {
            ExcelTableRead read;
            try
            {
                read = ExcelTables.ReadTable(book, schema.DefaultName);
            }
            catch (InvalidComObjectException)
            {
                return TableReadMap.Closed;
            }
            catch (COMException ex)
            {
                return TableReadMap.Error(ex.ErrorCode);
            }
            return TableReadMap.From(read, schema, services.Hasher);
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

            TableWritePlan planned = plan(ReadHeld(book, schema, services));
            if (planned.Refusal != null) return planned.Refusal;

            Excel.Worksheet worksheet = null;
            Excel.ListObject listObject = null;
            bool sheetProtected = false;
            try
            {
                if (!Find(book, schema.DefaultName, out worksheet, out listObject))
                    return WriteResult.Fail(WriteOutcome.Missing, "The workbook has no table named '" + schema.DefaultName + "'.");
                sheetProtected = worksheet.ProtectContents;
                return apply(worksheet, listObject, planned);
            }
            catch (InvalidComObjectException)
            {
                return TableWriteMap.Closed;
            }
            catch (COMException ex)
            {
                WriteResult result = TableWriteMap.Error(ex.ErrorCode, sheetProtected);
                if (result.Outcome == WriteOutcome.Failed) _logger?.LogWarning("A table write failed: " + result.Detail, LogSource);
                return result;
            }
            finally
            {
                ComInterop.Release(listObject);
                ComInterop.Release(worksheet);
            }
        }

        // Writes each planned cell with Value2. On a protected sheet a locked target cell is Locked before anything is written.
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
                foreach (TableCellWrite cell in plan.Cells) SetCell(body, cell);
                return WriteResult.Written;
            }
            finally { ComInterop.Release(body); }
        }

        // Adds each planned row with ListRows.Add, then writes its given cells. A row at the end is added without a position,
        // the call that fills a table's insert row when it has no data row (8cf0da8d).
        private static WriteResult ApplyInserts(Excel.Worksheet worksheet, Excel.ListObject listObject, TableWritePlan plan)
        {
            if (worksheet.ProtectContents) return TableWriteMap.Locked(worksheet.Name);
            Excel.ListRows rows = null;
            try
            {
                rows = listObject.ListRows;
                foreach (TableRowInsert insert in plan.Inserts)
                {
                    Excel.ListRow row = null;
                    Excel.Range range = null;
                    try
                    {
                        row = insert.AtEnd ? rows.Add(Type.Missing, true) : rows.Add(insert.Position, true);
                        range = row.Range;
                        foreach (TableCellWrite cell in insert.Cells) SetCell(range, cell);
                    }
                    finally
                    {
                        ComInterop.Release(range);
                        ComInterop.Release(row);
                    }
                }
                return WriteResult.WrittenRows(plan.Inserted);
            }
            finally { ComInterop.Release(rows); }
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

        private static void SetCell(Excel.Range within, TableCellWrite cell)
        {
            Excel.Range target = null;
            try
            {
                target = (Excel.Range)within.Cells[cell.BodyRow, cell.Column];
                target.Value2 = cell.Value2;
            }
            finally { ComInterop.Release(target); }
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
        private sealed class Store : ITableStore
        {
            private readonly ExcelTableStore _tables;
            private readonly WorkbookRef _workbook;

            public Store(ExcelTableStore tables, WorkbookRef workbook)
            {
                _tables = tables;
                _workbook = workbook;
            }

            public ReadResult Read(TableSchema schema) => _tables.Read(_workbook, schema);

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
