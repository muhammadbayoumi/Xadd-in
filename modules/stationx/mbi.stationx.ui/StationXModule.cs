using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.window.core;
using mbi.window.pages;

namespace mbi.stationx.ui
{
    /// <summary>
    /// StationX's entry type, which the host constructs by name, <c>mbi.stationx.ui.StationXModule</c> in
    /// <c>mbi.stationx.ui</c>, at the first press of StationX's button (design 2.2.2, 2.4.3). Its "open" command opens
    /// StationX's window for the press's workbook, or brings it to the front (design 3.2.2). The owner chose the window over
    /// M1's placeholder dialog on 2026-12-16 («Open its window (Recommended)», #643), so that dialog is never built. The
    /// workbook shell stays empty while the shared host is being migrated. The web window uses
    /// <see cref="Product"/> and <see cref="CreatePages(IProject,IProductProject)"/> for the independent StationX project.
    /// </summary>
    public sealed class StationXModule : IModule, IPagedProduct
    {
        /// <summary>The module's id, which the host's descriptor repeats (design 2.1; guard G6).</summary>
        public const string ModuleId = "stationx";

        /// <summary>The entry capability, the only one a module has in phase 1 (design 2.2.5).</summary>
        public const string EntryCapability = "stationx.core";

        /// <summary>The entry command of StationX's button, as the host's descriptor names it.</summary>
        public const string OpenCommand = "open";

        private static readonly ModuleIdentity Own = new ModuleIdentity(ModuleId, "StationX", typeof(StationXModule).Assembly.GetName().Version,
                                                                         ModuleContract.Major, ModuleContract.Minor, new[] { EntryCapability });

        private static readonly IShellContentFactory Window = new StationXWindow();

        private IModuleHost _host;
        private readonly Lazy<StationProduct> _web = new Lazy<StationProduct>(() => new StationProduct());

        /// <summary>StationX in the shared project window, independent of the active workbook.</summary>
        public IProduct Product => _web.Value;

        /// <summary>Creates the pages of this project only. The window disposes them on close.</summary>
        public IProductPages CreatePages(IProject project, IProductProject open) => _web.Value.CreatePages(project, open);

        /// <summary>Enables the print page for a host that supplies its drawing font and export dialogs.</summary>
        public IProductPages CreatePages(IProject project, IProductProject open, byte[] font, IStationExport export)
            => new StationPages(project, (StationProject)open, font, export);

        /// <summary>Before writing from the preview, refuse a project whose layout we cannot edit.</summary>
        public bool CanSave(IProductProject open) => open is StationProject station && station.Read.CanEdit;

        /// <summary>The table is still entering a new row. Existing-cell drafts belong to the editor.</summary>
        public bool IsTyping(IProductProject open) => open is StationProject station && station.Typing != null;

        /// <summary>Does no work, as the host requires of an entry type (design 2.2.2).</summary>
        public StationXModule()
        {
        }

        /// <summary>Who the module is: its id, its name, the add-in's version, the contract it was built against and its entry capability.</summary>
        public ModuleIdentity Identity => Own;

        /// <summary>Keeps the host, whose shell opens the window.</summary>
        public void Initialize(IModuleHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>
        /// Opens StationX's window for the press's workbook, or activates the one already open. A workbook the shell refuses
        /// (none, Protected View, a shared workbook) throws <see cref="AnchorRefusedException"/>, which reaches the runtime
        /// as this entry's failure. UI thread: the press's own.
        /// </summary>
        public Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (_host == null) throw new InvalidOperationException("StationX opens only after the host has initialised it.");
            if (!string.Equals(context.CommandId, OpenCommand, StringComparison.Ordinal))
                throw new NotSupportedException("StationX has no command '" + context.CommandId + "'.");

            _host.Shell.OpenOrActivate(Window, context.Workbook);
            return Task.CompletedTask;
        }

        /// <summary>Has nothing to stop: the shell closes StationX's windows itself.</summary>
        public void Shutdown()
        {
        }

        /// <summary>
        /// Makes StationX's window content. No glyph: the name the window shows is the host's catalogue name (#594).
        /// </summary>
        private sealed class StationXWindow : IShellContentFactory
        {
            public string ContentId => ModuleId;

            public string Glyph => null;

            public IShellContent Create(IShellContext context) => new StationXContent();
        }

        /// <summary>
        /// Retain the original shell contract for the workbook entry point. All new pages use IPagedProduct.
        /// </summary>
        private sealed class StationXContent : IShellContent
        {
            private static readonly WindowContent Empty = new WindowContent(new PageGroup[0]);

            public WindowContent Content => Empty;

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            // The workbook shell has no project. The web window checks its own StationProject.
            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
