using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// Excel as the program that has a project's file open (#1956, tasks 13 and 14): it asks Excel and hears its events, and the rules are
    /// <see cref="OpenBooks{TBook}"/>'s. What Excel does was measured on 2026-12-28 (#1956 -8140018449).
    /// <para>
    /// A workbook is held once, by the table that the press uses (<see cref="ExcelAnchorSource.Hold"/>), so the object is the same as long as it is open, and is
    /// let go by that table alone. All of it is Excel's thread's. Nothing throws into Excel: what an event brings is caught here and logged by its type, since a
    /// message can hold a path.
    /// </para>
    /// </summary>
    internal sealed class ExcelBooks : IBookSource<Excel.Workbook>, IDisposable
    {
        private const string LogSource = "OpenWorkbooks";

        private readonly Excel.Application _app;
        private readonly ExcelAnchorSource _anchors;
        private readonly IWorkbookTableStore _store;
        private readonly IResultSheets _results;
        private readonly ProjectFormat _format;
        private readonly ILoggerService _logger;
        private readonly Dictionary<Excel.Workbook, WorkbookRef> _held = new Dictionary<Excel.Workbook, WorkbookRef>();
        private readonly Timer _closing = new Timer { Interval = 500 };

        /// <param name="app">Excel, the add-in's own, never released here.</param>
        /// <param name="anchors">Holds the workbooks.</param>
        /// <param name="store">Reads and writes their tables.</param>
        /// <param name="results">Writes their result sheets.</param>
        /// <param name="format">The product's file, whose marks a workbook has.</param>
        /// <param name="logger">The host's log; null logs nothing.</param>
        public ExcelBooks(Excel.Application app, ExcelAnchorSource anchors, IWorkbookTableStore store, IResultSheets results, ProjectFormat format, ILoggerService logger)
        {
            _app = app ?? throw new ArgumentNullException(nameof(app));
            _anchors = anchors ?? throw new ArgumentNullException(nameof(anchors));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _results = results ?? throw new ArgumentNullException(nameof(results));
            _format = format ?? throw new ArgumentNullException(nameof(format));
            _logger = logger;
            Books = new OpenBooks<Excel.Workbook>(this);
            Books.Closed += Forget;
            _closing.Tick += SeeClosing;
            Excel.AppEvents_Event events = _app;
            events.WorkbookOpen += OnOpen;
            events.WorkbookActivate += OnActivate;
            events.WorkbookAfterSave += OnAfterSave;
            events.WorkbookBeforeClose += OnBeforeClose;
        }

        /// <summary>The open workbooks, as a window works with them.</summary>
        internal OpenBooks<Excel.Workbook> Books { get; }

        /// <inheritdoc/>
        public string Name => "Excel";

        // ---- What Excel tells

        private void OnOpen(Excel.Workbook book) => Heard(book, Books.Activated);

        private void OnActivate(Excel.Workbook book) => Heard(book, Books.Activated);

        private void OnAfterSave(Excel.Workbook book, bool success) => Heard(book, held => Books.AfterSave(held, success));

        // The user can cancel it at Excel's question. Nothing is cancelled here.
        private void OnBeforeClose(Excel.Workbook book, ref bool cancel) => Heard(book, held =>
        {
            Books.BeforeClose(held);
            _closing.Start();
        });

        private void Heard(Excel.Workbook book, Action<Excel.Workbook> then) => Safely(() => then(Held(book)));

        // Excel has no event for a workbook that was closed. While its question is on the screen it takes no call, and nothing is known yet.
        private void SeeClosing(object sender, EventArgs e) => Safely(() =>
        {
            Books.LookAtClosing();
            if (Books.IsClosing && IsReady()) Books.ClosingEnded();
            if (!Books.IsClosing) _closing.Stop();
        });

        private void Safely(Action act)
        {
            try { act(); }
            catch (Exception e) { _logger?.LogWarning("An open workbook's signal was not taken in (" + e.GetType().Name + ").", LogSource); }
        }

        private void Forget(IOpenBook closed) => _held.Remove(((ExcelOpenBook)closed).Workbook);

        // The one object of a workbook that Excel just handed over.
        private Excel.Workbook Held(Excel.Workbook fetched)
        {
            Excel.Workbook held;
            WorkbookRef workbook = _anchors.Hold(fetched, out held);
            _held[held] = workbook;
            return held;
        }

        // ---- What Excel is asked

        /// <inheritdoc/>
        public IReadOnlyList<Excel.Workbook> All()
        {
            Excel.Workbooks books = null;
            try
            {
                books = _app.Workbooks;
                var all = new List<Excel.Workbook>();
                for (int i = 1; i <= books.Count; i++) all.Add(Held(books[i]));
                return all;
            }
            catch (COMException)
            {
                return null;
            }
            finally { ComInterop.Release(books); }
        }

        /// <inheritdoc/>
        public bool TryPathOf(Excel.Workbook book, out string path, out string name)
        {
            path = null;
            name = null;
            try
            {
                name = book.Name;
                if (string.IsNullOrEmpty(book.Path)) return true;
                path = book.FullName;
                if (path.IndexOf("://", StringComparison.Ordinal) < 0) return true;

                // A file in OneDrive's folder goes by its address on the web. It is one here only if it is there.
                path = CloudAddresses.PathOf(path, OneDriveFolders.Read());
                if (path != null && !File.Exists(path)) path = null;
                return true;
            }
            catch (Exception e) when (e is COMException || e is InvalidComObjectException)
            {
                return false;
            }
        }

        /// <inheritdoc/>
        public bool IsClosed(Excel.Workbook book)
        {
            WorkbookRef workbook;
            Excel.Workbook held;
            return !_held.TryGetValue(book, out workbook) || !_anchors.TryFindHeld(workbook, out held);
        }

        /// <inheritdoc/>
        public Excel.Workbook Open(string path, out string reason)
        {
            reason = null;
            string file = Path.GetFileName(path);
            if (!IsReady())
            {
                reason = "Excel is busy. Finish the cell that is being edited there, or close its dialog.";
                return null;
            }
            Excel.Workbooks books = null;
            try
            {
                books = _app.Workbooks;
                Excel.Workbook book = books.Open(path);
                if (book != null) return Held(book);
                reason = "Excel did not open " + file + ".";
                return null;
            }
            catch (COMException e)
            {
                _logger?.LogWarning("Excel did not open a project's file (0x" + e.ErrorCode.ToString("X8") + ").", LogSource);
                reason = "Excel could not open " + file + ". Open it in Excel to see why.";
                return null;
            }
            finally { ComInterop.Release(books); }
        }

        // Whether Excel takes a call: not while a cell is edited or a question is on the screen.
        private bool IsReady()
        {
            try { return _app.Ready; }
            catch (COMException) { return false; }
        }

        /// <inheritdoc/>
        public bool IsReadOnly(Excel.Workbook book)
        {
            try
            {
                if (book.ReadOnly) return true;
                string path, name;
                return TryPathOf(book, out path, out name) && path != null && File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0;
            }
            catch (Exception e) when (e is COMException || e is InvalidComObjectException || e is IOException || e is UnauthorizedAccessException)
            {
                // What Excel says of the save tells it then.
                return false;
            }
        }

        /// <inheritdoc/>
        public WriteResult Save(Excel.Workbook book)
        {
            try
            {
                book.Save();
                return WriteResult.Written;
            }
            catch (COMException e)
            {
                return TableWriteMap.Error(e.ErrorCode, lockedCell: false);
            }
            catch (InvalidComObjectException)
            {
                return TableWriteMap.Closed;
            }
        }

        /// <inheritdoc/>
        public IOpenBook Of(Excel.Workbook book, Func<string> path) => new ExcelOpenBook(book, _held[book], path, Books, _store, _results, ProjectFileMarks.Questions(_format));

        /// <summary>Hears Excel no more. The workbooks stay the table's.</summary>
        public void Dispose()
        {
            _closing.Dispose();
            Safely(() =>
            {
                Excel.AppEvents_Event events = _app;
                events.WorkbookOpen -= OnOpen;
                events.WorkbookActivate -= OnActivate;
                events.WorkbookAfterSave -= OnAfterSave;
                events.WorkbookBeforeClose -= OnBeforeClose;
            });
        }
    }
}
