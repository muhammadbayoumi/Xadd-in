// ExcelResultSheets.cs: the host's IResultSheets (#638 PR B; design 3.6.9, 4.6). A module reaches it through
// IModuleHost.TryGetService; ModuleBridge registers it. It refuses the workbook-wide blocks itself, then hands the set to
// ExcelResultWriter.Write and maps the result through ResultSheetsMap.

using System;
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
    /// Writes a module's result sheet set into the workbook of the press. It is made off Excel's thread as well as on it (the
    /// services map's factory), so it reaches the shell's services only inside <see cref="Write"/>, after the thread check.
    /// </summary>
    internal sealed class ExcelResultSheets : IResultSheets
    {
        internal const string LogSource = "ResultSheets";

        private readonly Func<ShellHostServices> _services;
        private readonly ILoggerService _logger;
        private readonly int _uiThreadId;

        /// <param name="services">The shell's services, asked for on Excel's thread only.</param>
        /// <param name="logger">The host's logger; null logs nothing.</param>
        /// <param name="uiThreadId">Excel's thread.</param>
        public ExcelResultSheets(Func<ShellHostServices> services, ILoggerService logger, int uiThreadId)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _logger = logger;
            _uiThreadId = uiThreadId;
        }

        /// <inheritdoc />
        public ResultSheetsWrite Write(WorkbookRef workbook, ResultSheetSet set, string inputFingerprint, ResultSheetAgreements agreed)
        {
            if (Thread.CurrentThread.ManagedThreadId != _uiThreadId)
                throw new InvalidOperationException("Result sheets are written on Excel's thread.");
            if (workbook == null) throw new ArgumentNullException(nameof(workbook));
            if (set == null) throw new ArgumentNullException(nameof(set));
            if (!ResultSheetWrite.IsFingerprint(inputFingerprint))
                throw new ArgumentException("The input fingerprint is 64 lowercase hexadecimal digits.", nameof(inputFingerprint));

            ShellHostServices services = _services();
            // The held RCW is the key table's: never released here.
            Excel.Workbook book;
            if (!services.ExcelAnchors.TryFindHeld(workbook, out book)) return ResultSheetsWrite.Blocked(ResultSheetsBlock.WorkbookClosed);

            try
            {
                if (ExcelTableCreation.IsInProtectedView(book)) return ResultSheetsWrite.Blocked(ResultSheetsBlock.ProtectedView);
                if (book.MultiUserEditing) return ResultSheetsWrite.Blocked(ResultSheetsBlock.SharedWorkbook);
            }
            catch (InvalidComObjectException)
            {
                return ResultSheetsWrite.Blocked(ResultSheetsBlock.WorkbookClosed);
            }
            catch (COMException ex) when (AnchorRules.MeansClosed(ex.ErrorCode))
            {
                return ResultSheetsWrite.Blocked(ResultSheetsBlock.WorkbookClosed);
            }

            ExcelResultWriteResult result = ExcelResultWriter.Write(book, set, inputFingerprint, services.Hasher, agreed);
            Log(result);
            return ResultSheetsMap.From(result, name => SheetStillThere(book, name));
        }

        // Rule 4: an exception's type only, since its message may hold a path.
        private void Log(ExcelResultWriteResult result)
        {
            if (_logger == null) return;
            foreach (ExcelResultSheetWritten sheet in result.Sheets)
            {
                if (sheet.PageSetupError != null)
                    _logger.LogWarning($"Page setup not applied to a result sheet ({sheet.PageSetupError.GetType().Name}); the results stand.", LogSource);
            }
            if (result.Status == ExcelResultWriteStatus.Failed)
                _logger.LogWarning($"A result sheet write stopped midway ({result.Error.GetType().Name}).", LogSource);
        }

        // Whether the workbook still has the sheet: a read that fails names no sheet cut off, since none can be shown to exist.
        private bool SheetStillThere(Excel.Workbook book, string sheetName)
        {
            Excel.Worksheet sheet = null;
            try
            {
                sheet = ExcelResultSheetReader.FindWorksheet(book, sheetName);
                return sheet != null;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidComObjectException)
            {
                _logger?.LogWarning($"Could not tell whether a cut-off result sheet is still there ({ex.GetType().Name}).", LogSource);
                return false;
            }
            finally
            {
                ComInterop.Release(sheet);
            }
        }
    }
}
