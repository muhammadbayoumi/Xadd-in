using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.window.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's entry type, which the host constructs by name, <c>mbi.rebarx.ui.RebarXModule</c> in <c>mbi.rebarx.ui</c>,
    /// at the first press of RebarX's button (design 2.2.2, 2.4.3). Its "open" command opens RebarX's mbi window for the
    /// press's workbook, or brings it to the front, as StationX's does (part R5 of plan #310; the owner moved R5 ahead of
    /// R4 on 2026-12-19, #310 -7864497125). The window's content is R4's, which fills it.
    /// </summary>
    public sealed class RebarXModule : IModule
    {
        /// <summary>The module's id, which the host's descriptor repeats (design 2.1; guard G6).</summary>
        public const string ModuleId = "rebarx";

        /// <summary>The entry capability, the only one a module has in phase 1 (design 2.2.5).</summary>
        public const string EntryCapability = "rebarx.core";

        /// <summary>The entry command of RebarX's button, as the host's descriptor names it.</summary>
        public const string OpenCommand = "open";

        private static readonly ModuleIdentity Own = new ModuleIdentity(ModuleId, "RebarX", typeof(RebarXModule).Assembly.GetName().Version,
                                                                         ModuleContract.Major, ModuleContract.Minor, new[] { EntryCapability });

        private static readonly IShellContentFactory Window = new RebarXWindow();

        private IModuleHost _host;

        /// <summary>The module's version, the add-in's, as its identity gives it; the stamp of its results writes it.</summary>
        internal static Version Version => Own.Version;

        /// <summary>Does no work, as the host requires of an entry type (design 2.2.2).</summary>
        public RebarXModule()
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

            _host.Shell.OpenOrActivate(Window, context.Workbook);
            return Task.CompletedTask;
        }

        /// <summary>Has nothing to stop: the shell closes RebarX's windows itself.</summary>
        public void Shutdown()
        {
        }

        /// <summary>
        /// Makes RebarX's window content. No glyph: the name the window shows is the host's catalogue name (#594).
        /// </summary>
        private sealed class RebarXWindow : IShellContentFactory
        {
            public string ContentId => ModuleId;

            public string Glyph => null;

            public IShellContent Create(IShellContext context) => new RebarXContent();
        }

        /// <summary>
        /// RebarX's window content: no groups, no side-pane tabs, no status items and no bodies until R4 fills them with the
        /// tables, the drawing, the bar list and the issues. It holds nothing, so it has nothing to dispose.
        /// </summary>
        private sealed class RebarXContent : IShellContent
        {
            private static readonly WindowContent Empty = new WindowContent(new PageGroup[0]);

            public WindowContent Content => Empty;

            public Control CreatePageBody(string pageId) => null;

            public Control CreateTabBody(string tabId) => null;

            // RebarX's checks come with R4.
            public Task<FindingSet> ValidateAsync(WorkbookSnapshot snapshot, CancellationToken cancellation) => Task.FromResult(FindingSet.Empty);

            public void Dispose()
            {
            }
        }
    }
}
