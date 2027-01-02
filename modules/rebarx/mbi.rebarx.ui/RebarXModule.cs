using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's entry type, which the host constructs by name, <c>mbi.rebarx.ui.RebarXModule</c> in <c>mbi.rebarx.ui</c>,
    /// at the first press of RebarX's button (design 2.2.2, 2.4.3). Its "open" command opens RebarX's mbi window for the
    /// press's workbook, or brings it to the front, as StationX's does (part R5 of plan #310; the owner moved R5 ahead of
    /// R4 on 2026-12-19, #310 -7864497125). The window's content is R4's (<see cref="RebarXContent"/>).
    /// </summary>
    public sealed class RebarXModule : IModule, IPagedProduct
    {
        /// <summary>The module's id, which the host's descriptor repeats (design 2.1; guard G6).</summary>
        public const string ModuleId = RebarXProduct.ProductId;

        /// <summary>The entry capability, the only one a module has in phase 1 (design 2.2.5).</summary>
        public const string EntryCapability = "rebarx.core";

        /// <summary>The entry command of RebarX's button, as the host's descriptor names it.</summary>
        public const string OpenCommand = "open";

        private static readonly ModuleIdentity Own = new ModuleIdentity(ModuleId, RebarXProduct.ProductName, RebarXProduct.Version,
                                                                         ModuleContract.Major, ModuleContract.Minor, new[] { EntryCapability });

        private IModuleHost _host;
        private RebarXPaged _paged;

        // The workbooks, by key, whose window has shown the one-time undo notice in this Excel session (#1285 rule 9): a
        // second window on the same workbook does not show it again.
        private readonly HashSet<string> _undoNoticed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The module's name, as its identity gives it; the dialogs after a write that wrote nothing name it (#1095).</summary>
        internal static string Name => Own.DisplayName;

        /// <summary>Does no work, as the host requires of an entry type (design 2.2.2).</summary>
        public RebarXModule()
        {
        }

        /// <summary>Who the module is: its id, its name, the add-in's version, the contract it was built against and its entry capability.</summary>
        public ModuleIdentity Identity => Own;

        /// <summary>RebarX with no window, the same object each time; null before the host has initialised the module.</summary>
        public IProduct Product => _host == null ? null : Paged.Product;

        // Made when a window asks for it, and not in Initialize: nothing of that window can then stop RebarX's own button.
        private RebarXPaged Paged => _paged ?? (_paged = new RebarXPaged(_host.Log, SheetFontFile.Read, new RebarXExport(
            _host.Dialogs, _host.Log, Background, workbook: Service<IResultWorkbook>(), hasher: Service<IContentHasher>(), ui: _host.Ui), Service<IPictureDecoder>()));

        private T Service<T>() where T : class => _host.TryGetService(out T service) ? service : null;

        // The host's background, or null where it gives none.
        private IValidationScheduler Background()
        {
            IValidationScheduler background;
            _host.TryGetService(out background);
            return background;
        }

        /// <inheritdoc/>
        public IProductPages CreatePages(IProject project, IProductProject open)
        {
            if (_host == null) throw new InvalidOperationException("RebarX makes its pages only after the host has initialised it.");
            return Paged.CreatePages(project, open);
        }

        /// <summary>Keeps the host, whose shell opens the window.</summary>
        public void Initialize(IModuleHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>
        /// Opens RebarX's window for the press's workbook, or activates the one already open. A workbook the shell refuses
        /// (none, Protected View, a shared workbook) throws <see cref="AnchorRefusedException"/>, which reaches the runtime
        /// as this entry's failure. Every other command is refused until R4 gives it. UI thread: the press's own.
        /// </summary>
        public Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (_host == null) throw new InvalidOperationException("RebarX opens only after the host has initialised it.");
            if (!string.Equals(context.CommandId, OpenCommand, StringComparison.Ordinal))
                throw new NotSupportedException("RebarX's command '" + context.CommandId + "' comes with part R4 of plan #310.");

            // The press's workbook's tables, read through the host's reader; a host without one opens the window on the first open.
            IWorkbookTables tables;
            ITableReader reader = _host.TryGetService(out tables) && context.Workbook != null ? tables.ReaderFor(context.Workbook) : null;
            // What Calculate writes through: the host's result sheets, and its hasher for the fingerprint the sheet is stamped with
            // (#1095). Each is null where the host has none, as TryGetService answers, and the item then cannot run.
            IResultSheets sheets;
            IContentHasher hasher;
            _host.TryGetService(out sheets);
            _host.TryGetService(out hasher);
            // What Choose element › Pile creates the ten tables through (#1221); null where the host has none, and its item
            // then cannot run.
            IWorkbookTableCreation creation;
            _host.TryGetService(out creation);
            // What the window writes the user's edits through, and follows the sheet's changes by (#1277 part 3, #1285); null
            // where the host has none, and the window then only reads, as before.
            IWorkbookTableStore store;
            _host.TryGetService(out store);
            WorkbookRef workbook = context.Workbook;
            _host.Shell.OpenOrActivate(
                new RebarXWindow(reader, sheets, hasher, workbook, () => DateTimeOffset.Now, creation, store, () => ClaimUndoNotice(workbook), Service<IResultWorkbook>()),
                workbook);
            return Task.CompletedTask;
        }

        /// <summary>
        /// True the first time it is asked for a workbook in this Excel session, false after: whether the window's first write
        /// in it shows the undo notice (#1285 rule 9). Null names no workbook, and has none.
        /// </summary>
        internal bool ClaimUndoNotice(WorkbookRef workbook) => workbook != null && _undoNoticed.Add(workbook.Key);

        /// <summary>Has nothing to stop: the shell closes RebarX's windows itself.</summary>
        public void Shutdown()
        {
        }

        /// <summary>
        /// Makes RebarX's window content for one press, which reads the press's workbook (<see cref="RebarXContent"/>) and
        /// writes its BBS sheet through the host's result sheets when Calculate is pressed (#1095), and creates RebarX's tables
        /// through the host's table creation when Choose element › Pile is pressed (#1221).
        /// No glyph: the name the window shows is the host's catalogue name (#594).
        /// </summary>
        private sealed class RebarXWindow : IShellContentFactory
        {
            private readonly ITableReader _reader;
            private readonly IResultSheets _sheets;
            private readonly IContentHasher _hasher;
            private readonly IResultWorkbook _results;
            private readonly WorkbookRef _workbook;
            private readonly Func<DateTimeOffset> _clock;
            private readonly IWorkbookTableCreation _creation;
            private readonly IWorkbookTableStore _store;
            private readonly Func<bool> _claimUndoNotice;

            /// <summary>
            /// Keeps what the content needs: the press's workbook's reader, what Calculate writes through, the table
            /// creation Choose element creates through, and the store the tables write through, each null where the host has
            /// none. <paramref name="clock"/> gives the moment of a write; <paramref name="claimUndoNotice"/> whether the
            /// first write shows the undo notice.
            /// </summary>
            public RebarXWindow(ITableReader reader, IResultSheets sheets, IContentHasher hasher, WorkbookRef workbook,
                                Func<DateTimeOffset> clock, IWorkbookTableCreation creation, IWorkbookTableStore store,
                                Func<bool> claimUndoNotice, IResultWorkbook results)
            {
                _results = results;
                _reader = reader;
                _sheets = sheets;
                _hasher = hasher;
                _workbook = workbook;
                _clock = clock ?? throw new ArgumentNullException(nameof(clock));
                _creation = creation;
                _store = store;
                _claimUndoNotice = claimUndoNotice;
            }

            public string ContentId => ModuleId;

            public string Glyph => null;

            public IShellContent Create(IShellContext context) =>
                new RebarXContent(context, _reader, _sheets, _hasher, _workbook, _clock, _creation, _store, _claimUndoNotice, _results);
        }
    }
}
