// ExcelWorkbookTableCreation.cs: the host's IWorkbookTableCreation, the creation half of SH-4 (#1220; RebarX R4 step 2e,
// #310). A module reaches it through IModuleHost.TryGetService; ModuleBridge registers it. It finds the press's workbook,
// hands it to ExcelTableCreation.Create with the starting rows, and maps the result through TableCreationMap.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.Core.Logging;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Creates a module's tables in the workbook of the press. It is made off Excel's thread as well as on it (the services
    /// map's factory), so it reaches the shell's services only inside <see cref="Create"/>, after the thread check, as
    /// <see cref="ExcelResultSheets"/> does.
    /// </summary>
    internal sealed class ExcelWorkbookTableCreation : IWorkbookTableCreation
    {
        internal const string LogSource = "TableCreation";

        private readonly Func<ShellHostServices> _services;
        private readonly ILoggerService _logger;
        private readonly int _uiThreadId;

        /// <param name="services">The shell's services, asked for on Excel's thread only.</param>
        /// <param name="logger">The host's logger; null logs nothing.</param>
        /// <param name="uiThreadId">Excel's thread.</param>
        public ExcelWorkbookTableCreation(Func<ShellHostServices> services, ILoggerService logger, int uiThreadId)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _logger = logger;
            _uiThreadId = uiThreadId;
        }

        /// <inheritdoc />
        public TableCreationResult Create(WorkbookRef workbook, IReadOnlyList<TableSchema> schemas,
                                          IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>> startingRows)
        {
            if (Thread.CurrentThread.ManagedThreadId != _uiThreadId)
                throw new InvalidOperationException("Tables are created on Excel's thread.");
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (schemas == null) throw new ArgumentNullException(nameof(schemas));

            ShellHostServices services = _services();
            // The held RCW is the key table's: never released here.
            Excel.Workbook book;
            if (!services.ExcelAnchors.TryFindHeld(workbook, out book)) return TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed);

            ExcelTableCreationResult result;
            try
            {
                result = ExcelTableCreation.Create(book, schemas, startingRows);
            }
            catch (InvalidComObjectException)
            {
                return TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed);
            }
            catch (COMException ex) when (AnchorRules.MeansClosed(ex.ErrorCode))
            {
                return TableCreationResult.Blocked(TableCreationBlock.WorkbookClosed);
            }

            Log(result);
            return TableCreationMap.From(result);
        }

        // An exception's type only, since its message may hold a path; our own InvalidOperationException's message too (ErrorForLog).
        private void Log(ExcelTableCreationResult result)
        {
            if (_logger == null) return;
            if (result.Status == ExcelTableCreationStatus.Failed)
            {
                string left = result.SheetsLeft.Count == 0 ? "none" : string.Join(", ", result.SheetsLeft.Select(s => "'" + s + "'"));
                _logger.LogWarning($"Creating a module's tables stopped midway ({result.ErrorForLog}); sheets left: {left}.", LogSource);
            }
            else if (result.Status == ExcelTableCreationStatus.Created && result.ChoiceListsLeftOut.Count > 0)
            {
                _logger.LogWarning($"Created tables without their in-cell lists: {string.Join(", ", result.ChoiceListsLeftOut)}.", LogSource);
            }
        }
    }
}
