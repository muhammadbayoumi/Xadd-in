// ExcelWorkbookTables.cs: the host's IWorkbookTables (SH-4's read slice, #139; RebarX R4, #310). A module reaches it through
// IModuleHost.TryGetService; ModuleBridge registers it. Writing the tables stays with the rest of SH-4's ITableStore.

using System;
using System.Runtime.InteropServices;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Reads the tables of a press's workbook. It is made off Excel's thread as well as on it (the services map's factory),
    /// so it reaches the shell's services only inside a read, after the thread check, as <see cref="ExcelResultSheets"/> does.
    /// </summary>
    internal sealed class ExcelWorkbookTables : IWorkbookTables
    {
        private readonly Func<ShellHostServices> _services;
        private readonly int _uiThreadId;

        /// <param name="services">The shell's services, asked for on Excel's thread only.</param>
        /// <param name="uiThreadId">Excel's thread.</param>
        public ExcelWorkbookTables(Func<ShellHostServices> services, int uiThreadId)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _uiThreadId = uiThreadId;
        }

        /// <inheritdoc />
        public ITableReader ReaderFor(WorkbookRef workbook)
        {
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            return new Reader(this, workbook);
        }

        private ReadResult Read(WorkbookRef workbook, TableSchema schema)
        {
            if (Thread.CurrentThread.ManagedThreadId != _uiThreadId)
                throw new InvalidOperationException("Tables are read on Excel's thread.");
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            ShellHostServices services = _services();
            // The held RCW is the key table's: never released here.
            Excel.Workbook book;
            if (!services.ExcelAnchors.TryFindHeld(workbook, out book)) return TableReadMap.Closed;
            return ReadHeld(book, schema, services.Hasher);
        }

        /// <summary>
        /// Reads one table of a held workbook, on Excel's thread: a workbook closed under the read is
        /// <see cref="TableReadMap.Closed"/>, a COM refusal goes through <see cref="TableReadMap.Error"/>. The one read path
        /// of the host's tables, shared with <see cref="ExcelTableStore"/>.
        /// </summary>
        internal static ReadResult ReadHeld(Excel.Workbook book, TableSchema schema, IContentHasher hasher)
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
            return TableReadMap.From(read, schema, hasher);
        }

        /// <summary>One workbook's reader: the workbook's key, and nothing of Excel's.</summary>
        private sealed class Reader : ITableReader
        {
            private readonly ExcelWorkbookTables _tables;
            private readonly WorkbookRef _workbook;

            public Reader(ExcelWorkbookTables tables, WorkbookRef workbook)
            {
                _tables = tables;
                _workbook = workbook;
            }

            public ReadResult Read(TableSchema schema) => _tables.Read(_workbook, schema);
        }
    }
}
