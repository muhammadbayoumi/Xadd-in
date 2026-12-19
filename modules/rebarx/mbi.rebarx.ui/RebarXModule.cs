using System;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform.modules;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's entry type, which the host constructs by name, <c>mbi.rebarx.ui.RebarXModule</c> in <c>mbi.rebarx.ui</c>,
    /// at the first press of RebarX's button (design 2.2.2, 2.4.3). The button and the host's descriptor that names this
    /// type come with part R5 of plan #310; until then nothing constructs it.
    /// </summary>
    public sealed class RebarXModule : IModule
    {
        /// <summary>The module's id, which the host's descriptor repeats (design 2.1; guard G6).</summary>
        public const string ModuleId = "rebarx";

        /// <summary>The entry capability, the only one a module has in phase 1 (design 2.2.5).</summary>
        public const string EntryCapability = "rebarx.core";

        private static readonly ModuleIdentity Own = new ModuleIdentity(ModuleId, "RebarX", typeof(RebarXModule).Assembly.GetName().Version,
                                                                         ModuleContract.Major, ModuleContract.Minor, new[] { EntryCapability });

        /// <summary>The module's version, the add-in's, as its identity gives it; the stamp of its results writes it.</summary>
        internal static Version Version => Own.Version;

        /// <summary>Does no work, as the host requires of an entry type (design 2.2.2).</summary>
        public RebarXModule()
        {
        }

        /// <summary>Who the module is: its id, its name, the add-in's version, the contract it was built against and its entry capability.</summary>
        public ModuleIdentity Identity => Own;

        /// <summary>Keeps nothing of the host yet: the press that uses it comes with parts R3 to R5 of plan #310.</summary>
        public void Initialize(IModuleHost host)
        {
            if (host == null) throw new ArgumentNullException(nameof(host));
        }

        /// <summary>
        /// Refuses every command for now. The press creates and reads the seven tables (the platform's P2 and P2b), writes
        /// the BBS sheet (P3 and R3) and opens the drawing (R4); R5 gives RebarX its button. Until then no button calls this.
        /// </summary>
        public Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            throw new NotSupportedException("RebarX's command '" + context.CommandId + "' comes with part R5 of plan #310.");
        }

        /// <summary>Has nothing to stop.</summary>
        public void Shutdown()
        {
        }
    }
}
