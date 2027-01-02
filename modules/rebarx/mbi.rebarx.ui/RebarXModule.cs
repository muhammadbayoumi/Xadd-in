using System;
using System.Threading;
using System.Threading.Tasks;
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
    /// at the first press of RebarX's button (design 2.2.2, 2.4.3). Its "open" command opens the host's window on RebarX's
    /// projects, or brings it to the front (#1956 task 12, #3210). The window takes its pages from here (<see cref="CreatePages"/>).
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

        // Made when a window asks for it, and not in Initialize, which does no work.
        private RebarXPaged Paged => _paged ?? (_paged = new RebarXPaged(_host.Log, SheetFontFile.Read, new RebarXExport(
            _host.Dialogs, _host.Log, Background, workbook: Service<IResultWorkbook>(), hasher: Service<IContentHasher>(), ui: _host.Ui)));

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

        /// <summary>Keeps the host, whose window shows RebarX's projects.</summary>
        public void Initialize(IModuleHost host)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>
        /// Opens the host's window on RebarX's projects, or brings it to the front (#3210). The window shows the project of the workbook in front, and asks for it itself: the
        /// press reads no workbook and writes none. A failure to open it reaches the runtime as this entry's. UI thread: the press's own.
        /// </summary>
        public Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (_host == null) throw new InvalidOperationException("RebarX opens only after the host has initialised it.");
            if (!string.Equals(context.CommandId, OpenCommand, StringComparison.Ordinal))
                throw new NotSupportedException("RebarX has no command '" + context.CommandId + "'.");

            IProductWindow window = Service<IProductWindow>() ?? throw new InvalidOperationException("The host has no window for RebarX's projects.");
            window.Open(this, context.OwnerWindow);
            return Task.CompletedTask;
        }

        /// <summary>Has nothing to stop: the host closes its window itself.</summary>
        public void Shutdown()
        {
        }
    }
}
