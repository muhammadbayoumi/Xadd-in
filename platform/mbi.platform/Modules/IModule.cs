using System.Threading;
using System.Threading.Tasks;

namespace mbi.platform.modules
{
    /// <summary>
    /// What a module gives the host (design 2.2.2). The host constructs the entry type by name, so the type is public,
    /// not abstract, and has a public parameterless constructor that does no work; the module composes its objects in
    /// <see cref="Initialize"/>.
    /// </summary>
    public interface IModule
    {
        /// <summary>Who the module is, and the contract version it was built against.</summary>
        ModuleIdentity Identity { get; }

        /// <summary>
        /// Called once on each instance, on the UI thread, inside the runtime's guard. A throw marks the module Failed, and
        /// this instance then gets no Shutdown, so it undoes what it did before the throw: the next press may construct one
        /// new instance and initialise it (design 2.4.4).
        /// </summary>
        void Initialize(IModuleHost host);

        /// <summary>
        /// Runs one entry command. The token is cancelled when Excel closes or the module is switched off.
        /// </summary>
        Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken);

        /// <summary>
        /// Called once, at the end, on an instance whose Initialize returned. It must not throw and must not wait (design
        /// 2.6.2).
        /// </summary>
        void Shutdown();
    }
}
