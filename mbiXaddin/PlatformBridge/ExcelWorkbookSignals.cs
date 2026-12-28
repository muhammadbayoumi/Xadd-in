using System;
using mbi.platform.modules;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Interop;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// What Excel signals of its workbooks, for every product of the add-in: one object of each application hears it. Excel hands over the workbook once for all who
    /// hear one event, so with two of them each would let go of it, and the second would let go of the table's own (<see cref="ExcelAnchorSource.Hold"/>).
    /// <para>Nothing throws into Excel: what a listener throws is caught for each of them, and logged by its type, since a message can hold a path.</para>
    /// </summary>
    internal sealed class ExcelWorkbookSignals : IDisposable
    {
        private const string LogSource = "OpenWorkbooks";
        private readonly Excel.Application _app;
        private readonly ExcelAnchorSource _anchors;
        private readonly ILoggerService _logger;
        private bool _isDisposed;

        /// <summary>Begins to hear Excel.</summary>
        /// <param name="app">Excel, the add-in's own, never released here.</param>
        /// <param name="anchors">Holds the workbooks.</param>
        /// <param name="logger">The host's log; null logs nothing.</param>
        public ExcelWorkbookSignals(Excel.Application app, ExcelAnchorSource anchors, ILoggerService logger)
        {
            _app = app ?? throw new ArgumentNullException(nameof(app));
            _anchors = anchors ?? throw new ArgumentNullException(nameof(anchors));
            _logger = logger;
            try
            {
                _app.WorkbookOpen += OnActivated;
                _app.WorkbookActivate += OnActivated;
                ((Excel.AppEvents_Event)_app).WorkbookAfterSave += OnAfterSave;
                _app.WorkbookBeforeClose += OnBeforeClose;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>A workbook was opened, or came to the front.</summary>
        internal event Action<Excel.Workbook, WorkbookRef> Activated;

        /// <summary>A save of a workbook ended, and whether Excel says that it is saved.</summary>
        internal event Action<Excel.Workbook, WorkbookRef, bool> AfterSave;

        /// <summary>Excel begins to close a workbook. The user can cancel that yet.</summary>
        internal event Action<Excel.Workbook, WorkbookRef> BeforeClose;

        private void OnActivated(Excel.Workbook book) => Tell(book, (held, workbook) => Each(Activated, act => ((Action<Excel.Workbook, WorkbookRef>)act)(held, workbook)));

        private void OnAfterSave(Excel.Workbook book, bool success) => Tell(book, (held, workbook) => Each(AfterSave, act => ((Action<Excel.Workbook, WorkbookRef, bool>)act)(held, workbook, success)));

        private void OnBeforeClose(Excel.Workbook book, ref bool cancel) => Tell(book, (held, workbook) => Each(BeforeClose, act => ((Action<Excel.Workbook, WorkbookRef>)act)(held, workbook)));

        private void Tell(Excel.Workbook book, Action<Excel.Workbook, WorkbookRef> tell) => Safely(() =>
        {
            // The one hand that takes the event's workbook, whoever listens.
            Excel.Workbook held;
            WorkbookRef workbook = _anchors.Hold(book, out held);
            if (_isDisposed) return;
            tell(held, workbook);

            // With no window open nobody looks whether a workbook has closed, and each one that Excel opens is held.
            if (Activated == null) _anchors.Prune();
        });

        private void Each(Delegate all, Action<Delegate> tell)
        {
            if (all == null) return;
            foreach (Delegate one in all.GetInvocationList()) Safely(() => tell(one));
        }

        /// <summary>Does something that must not throw into Excel.</summary>
        internal void Safely(Action act)
        {
            try { act(); }
            catch (Exception e) { _logger?.LogWarning("An open workbook's signal was not taken in (" + e.GetType().Name + ").", LogSource); }
        }

        /// <summary>Hears Excel no more. Each event is let go of by itself, since Excel can refuse one as it closes.</summary>
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            Safely(() => _app.WorkbookOpen -= OnActivated);
            Safely(() => _app.WorkbookActivate -= OnActivated);
            Safely(() => ((Excel.AppEvents_Event)_app).WorkbookAfterSave -= OnAfterSave);
            Safely(() => _app.WorkbookBeforeClose -= OnBeforeClose);
        }
    }
}
