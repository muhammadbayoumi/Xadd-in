using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.stationx.ui
{
    /// <summary>
    /// StationX's entry type, which the host constructs by name, <c>mbi.stationx.ui.StationXModule</c> in
    /// <c>mbi.stationx.ui</c>, at the first press of StationX's button (design 2.2.2, 2.4.3). Its "open" command opens
    /// StationX's window for the press's workbook, or brings it to the front (design 3.2.2). The owner chose the window over
    /// M1's placeholder dialog on 2026-12-16 («Open its window (Recommended)», #643), so that dialog is never built. The
    /// window's content stays empty until StationX's screens fill it. H1 task 8, #303.
    /// </summary>
    public sealed class StationXModule : IModule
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
        /// StationX's window content: no groups, no side-pane tabs, no status items and no bodies until StationX's screens
        /// arrive. It holds nothing, so it has nothing to dispose.
        /// </summary>
        private sealed class StationXContent : IShellContent
        {
            private static readonly WindowContent Empty = new WindowContent(new PageGroup[0]);

            public WindowContent Content => Empty;

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            // StationX has no checks of its own yet; SX-6 wires them (#138 -7836306178, call 2).
            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
