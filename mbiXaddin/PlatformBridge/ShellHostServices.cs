// ShellHostServices.cs: the host's IHostServices for the shell (design 3.5.1, H1 task 7, #572).
// Made once, by ModuleBridge, the first time the shell is needed; never at start-up (rule L5).

using System;
using System.Globalization;
using mbi.platform;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.platform.window;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.UI;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.PlatformBridge
{
    /// <summary>
    /// What the shell needs from the host: logs through <see cref="ILoggerService"/>, SHA-256 through
    /// <see cref="HashUtility"/>, the workbook anchors over Excel, window placements in <c>window.json</c>, and who is signed in
    /// from the licence, and the contents' validation scheduler (#870).
    /// </summary>
    internal sealed class ShellHostServices : IHostServices, IHostValidation, IHostTableNumbers
    {
        private readonly ILoggerService _logger;
        private readonly IDialogs _dialogs = new ModuleHostAdapter.ModuleDialogsAdapter();
        private readonly Func<AddinSnapshot> _state;
        private readonly Func<Excel.Application> _application;
        private ExcelWorkbookSignals _signals;

        /// <param name="logger">The host's logger; null logs nothing.</param>
        /// <param name="application">Excel's application object, the add-in's own, never released here.</param>
        /// <param name="state">The add-in's state now, whose licence names who is signed in; it may give null.</param>
        public ShellHostServices(ILoggerService logger, Func<Excel.Application> application, Func<AddinSnapshot> state)
        {
            if (application == null) throw new ArgumentNullException(nameof(application));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _logger = logger;
            _application = application;
            TableNumbers = new TableNumberFormat(() =>
            {
                Excel.Application app = application();
                return TableNumberFormat.From(app.UseSystemSeparators, app.DecimalSeparator, app.ThousandsSeparator,
                    CultureInfo.CurrentCulture.NumberFormat);
            });
            ExcelAnchors = new ExcelAnchorSource(application, new WorkbookKeyTable<Excel.Workbook>());
            Settings = new ShellSettingsFile(Paths.ModulesDir, CreateLog(ShellHost.LogSource));
            // The message names the exception's type alone; the logger takes the exception itself, as the bridge's others do.
            Scheduler = new ValidationScheduler(e => _logger?.LogError(
                $"A validation step failed on the UI thread ({e.GetType().Name}); the window goes on.", e, LogSource));
        }

        /// <summary>Excel's separators for the window's tables.</summary>
        public TableNumberFormat TableNumbers { get; }

        // The source the scheduler's faults are logged under.
        private const string LogSource = "Validation";

        /// <summary>The contents' validation scheduler (#870): a WinForms timer on Excel's thread and the thread pool.</summary>
        public IValidationScheduler Scheduler { get; }

        /// <summary>The anchor source itself, for the press's <c>ForActiveWorkbook</c> (task 8).</summary>
        public ExcelAnchorSource ExcelAnchors { get; }

        /// <summary>
        /// Excel's workbooks as a product's window works with them (#2681). Each window has its own and disposes it. All of them hear Excel through the one object of the
        /// application, made with the first of them. Excel's thread only.
        /// </summary>
        /// <param name="format">The product's file, whose marks a workbook has.</param>
        /// <param name="store">Reads and writes the workbooks' tables.</param>
        /// <param name="results">Writes their result sheets.</param>
        internal ExcelBooks BooksOf(ProjectFormat format, IWorkbookTableStore store, IResultSheets results)
        {
            if (_signals == null) _signals = new ExcelWorkbookSignals(_application(), ExcelAnchors, _logger);
            return new ExcelBooks(_application(), ExcelAnchors, _signals, store, results, format, _logger);
        }

        /// <summary>Hears Excel no more: at its end, after the windows and before the held workbooks are let go.</summary>
        internal void EndSignals()
        {
            _signals?.Dispose();
            _signals = null;
        }

        /// <inheritdoc/>
        public IContentHasher Hasher { get; } = new HashUtilityHasher();

        /// <inheritdoc/>
        public IAnchorSource Anchors => ExcelAnchors;

        /// <inheritdoc/>
        public IShellSettingsStore Settings { get; }

        /// <inheritdoc/>
        public IModuleLog CreateLog(string sourceName) => new ModuleHostAdapter.ModuleLogAdapter(_logger, sourceName);

        /// <summary>
        /// The host's dialogs. They are owned by Excel's window today, not by <paramref name="owner"/>: DialogHelper takes
        /// no owner yet (#573). Nothing asks from the shell window before SH-2's close path.
        /// </summary>
        public IDialogs DialogsFor(IntPtr owner) => _dialogs;

        /// <summary>
        /// The licence's registered name and the ribbon licence button's label (<see cref="LicenseAccountLine"/>), or null
        /// while the licence holds no registration.
        /// </summary>
        public ShellAccount Account
        {
            get
            {
                string name, plan;
                return LicenseAccountLine.TryRead(_state(), out name, out plan) ? new ShellAccount(name, plan) : null;
            }
        }

        /// <summary>Conventions Rule 2: SHA-256 only through HashUtility (agreed with the two-way lane, #303).</summary>
        internal sealed class HashUtilityHasher : IContentHasher
        {
            public string Sha256Hex(string text) => HashUtility.Sha256Hex(text);
        }
    }
}
