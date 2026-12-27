using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace mbi.platform.modules
{
    /// <summary>
    /// Owns one module's life in the session (design 2.4.3 and 2.6.1). On the first press it loads the module by name,
    /// checks its identity and contract, and initialises it; then it runs each entry command; at the end it stops it.
    /// It is guard ring 1: nothing the module, the loader, the host factory or a state listener throws gets out of it,
    /// and each failure is reported and leaves the state the failure table gives (design 2.4.4). Each module has its own
    /// runtime, so a module that fails blocks no other. Use it on Excel's UI thread only: it takes no lock.
    /// </summary>
    public sealed class ModuleRuntime
    {
        private readonly string _moduleId;
        private readonly string _assemblyName;
        private readonly string _entryTypeName;
        private readonly IModuleLoader _loader;
        private readonly IModuleFailureReporter _reporter;

        private IModule _module;
        private CancellationToken _shutdownToken;
        private string _stopReason;
        private bool _retryOnNextPress;
        private bool _retried;

        /// <summary>
        /// Creates the runtime for the module a descriptor names: the id the module must report, its assembly and its
        /// entry type. Nothing is loaded until the first <see cref="EnsureReady"/>.
        /// </summary>
        public ModuleRuntime(string moduleId, string assemblyName, string entryTypeName,
                             IModuleLoader loader, IModuleFailureReporter reporter)
        {
            _moduleId = moduleId ?? throw new ArgumentNullException(nameof(moduleId));
            _assemblyName = assemblyName ?? throw new ArgumentNullException(nameof(assemblyName));
            _entryTypeName = entryTypeName ?? throw new ArgumentNullException(nameof(entryTypeName));
            _loader = loader ?? throw new ArgumentNullException(nameof(loader));
            _reporter = reporter ?? throw new ArgumentNullException(nameof(reporter));
        }

        /// <summary>
        /// Raised after each change of <see cref="State"/>, on the thread that made it, with this runtime as the sender.
        /// A listener that throws is reported, and the listeners after it still hear of the change.
        /// </summary>
        public event EventHandler StateChanged;

        /// <summary>Where the module is in its life. It starts NotLoaded; Stopped is the end.</summary>
        public ModuleRuntimeState State { get; private set; }

        /// <summary>Why the last load or initialisation failed; None while none has, and again once a retry succeeds.</summary>
        public ModuleFailureReason Failure { get; private set; }

        /// <summary>
        /// Whether the next press tries once more: true only while the module is Failed after its first Initialize failure
        /// (design 2.4.4). The host keeps its button enabled meanwhile and disables it once the module is Failed with no
        /// retry pending (design 2.5.5, row 5). It is already true when the state listeners and the reporter hear of the
        /// failure.
        /// </summary>
        public bool RetryPending => State == ModuleRuntimeState.Failed && _retryOnNextPress;

        /// <summary>
        /// The version the module last reported with its identity; null until one has been read. It is kept as soon as the
        /// identity is read, so the host logs it with Module_Ready and with a failure after that point, such as a contract
        /// that does not match (design 2.4.4, 2.6.6 and 2.6.7).
        /// </summary>
        public Version ModuleVersion { get; private set; }

        /// <summary>How long the loader took at the last load, for the host to log (design 2.4.3).</summary>
        public TimeSpan LoadTime { get; private set; }

        /// <summary>How long the module's Initialize took at the last initialisation, for the host to log.</summary>
        public TimeSpan InitializeTime { get; private set; }

        /// <summary>
        /// Makes the module Ready, loading and initialising it on the first press, and answers whether it is. Ready answers
        /// true at once and asks for no host. Failed answers false, except that the press after an Initialize failure tries
        /// once more with a new instance (design 2.4.4). Stopped answers false, and so does a press made while the module
        /// is loading. Every failure is reported before this returns.
        /// </summary>
        /// <param name="hostFactory">Builds the host the module is initialised with; called only when one is needed.</param>
        /// <returns>Whether the module is Ready.</returns>
        public bool EnsureReady(Func<IModuleHost> hostFactory)
        {
            if (hostFactory == null) throw new ArgumentNullException(nameof(hostFactory));
            if (State == ModuleRuntimeState.Ready) return true;

            bool retry = RetryPending;
            if (State != ModuleRuntimeState.NotLoaded && !retry) return false;
            if (retry)
            {
                _retryOnNextPress = false;
                _retried = true;
            }

            Failure = ModuleFailureReason.None;
            SetState(ModuleRuntimeState.Loading);
            if (State != ModuleRuntimeState.Loading) return false;   // a listener stopped the runtime

            IModule module = Load();
            if (module == null) return false;

            CancellationToken shutdownToken;
            if (!Initialize(module, hostFactory, out shutdownToken)) return false;

            if (State != ModuleRuntimeState.Loading)
            {
                // Stopped while the module initialised: it finished its Initialize, so it is owed its Shutdown.
                ShutdownInGuard(module, _stopReason);
                return false;
            }

            _module = module;
            _shutdownToken = shutdownToken;
            SetState(ModuleRuntimeState.Ready);
            return State == ModuleRuntimeState.Ready;
        }

        /// <summary>The module while it is Ready, for what it offers besides its commands; null before that, and once it failed or stopped.</summary>
        public IModule Module => State == ModuleRuntimeState.Ready ? _module : null;

        /// <summary>
        /// Runs one entry command of a Ready module with the host's shutdown token, and answers whether it completed. A
        /// throw from the module, at once or after an await, is reported each time, and the module stays Ready. A
        /// cancellation once the shutdown token is cancelled is no failure and is not reported. A module that is not Ready
        /// runs nothing. A null context faults the returned task.
        /// </summary>
        public async Task<bool> RunEntryAsync(EntryContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (State != ModuleRuntimeState.Ready) return false;

            IModule module = _module;
            CancellationToken shutdownToken = _shutdownToken;
            try
            {
                await module.RunEntryAsync(context, shutdownToken);
                return true;
            }
            catch (OperationCanceledException) when (shutdownToken.IsCancellationRequested)
            {
                // Excel is closing, or the module is being switched off: an entry that stops for that has not failed.
                return false;
            }
            catch (Exception exception)
            {
                Report(ModuleOperations.ForEntry(context.CommandId), ModuleFailureReason.None, exception);
                return false;
            }
        }

        /// <summary>
        /// Ends the module's life, for the reason given (Excel closing, the module switched off); no call reaches the module
        /// afterwards. A module that reached Ready, or finished its Initialize while being stopped, gets its Shutdown inside
        /// the guard, and a throw from it is reported under the reason. Nothing here waits (design 2.6.2): timing Shutdown
        /// against its Warning is the caller's. A second Stop does nothing.
        /// </summary>
        public void Stop(string reasonCode)
        {
            if (reasonCode == null) throw new ArgumentNullException(nameof(reasonCode));
            if (State == ModuleRuntimeState.Stopped) return;

            IModule module = State == ModuleRuntimeState.Ready ? _module : null;
            _module = null;
            _stopReason = reasonCode;
            SetState(ModuleRuntimeState.Stopped);
            if (module != null) ShutdownInGuard(module, reasonCode);
        }

        private IModule Load()
        {
            ModuleLoadResult result;
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                result = _loader.Load(_assemblyName, _entryTypeName);
            }
            catch (Exception exception)
            {
                // A loader promises never to throw; one that does has given nothing the runtime can trust.
                LoadTime = clock.Elapsed;
                Fail(ModuleFailureReason.AssemblyInvalid, ModuleOperations.Load, exception, false);
                return null;
            }

            LoadTime = clock.Elapsed;
            if (result == null)
            {
                Fail(ModuleFailureReason.AssemblyInvalid, ModuleOperations.Load,
                     new InvalidOperationException("The module loader returned no result."), false);
                return null;
            }

            if (result.Failure != ModuleFailureReason.None)
            {
                Fail(result.Failure, ModuleOperations.Load, result.Exception, false);
                return null;
            }

            ModuleIdentity identity;
            try
            {
                identity = result.Module.Identity;
            }
            catch (Exception exception)
            {
                Fail(ModuleFailureReason.IdentityMismatch, ModuleOperations.Load, exception, false);
                return null;
            }

            // Kept before the checks, so a failure from here on is reported with the version the module gave.
            if (identity != null) ModuleVersion = identity.Version;

            if (identity == null || !string.Equals(identity.Id, _moduleId, StringComparison.Ordinal))
            {
                Fail(ModuleFailureReason.IdentityMismatch, ModuleOperations.Load, null, false);
                return null;
            }

            if (!ModuleContract.IsCompatible(identity.ContractMajor, identity.ContractMinor))
            {
                Fail(ModuleFailureReason.ContractMismatch, ModuleOperations.Load, null, false);
                return null;
            }

            return result.Module;
        }

        private bool Initialize(IModule module, Func<IModuleHost> hostFactory, out CancellationToken shutdownToken)
        {
            shutdownToken = CancellationToken.None;
            IModuleHost host;
            try
            {
                host = hostFactory();
                if (host != null) shutdownToken = host.ShutdownToken;
            }
            catch (Exception exception)
            {
                Fail(ModuleFailureReason.InitializeFailed, ModuleOperations.Initialize, exception, true);
                return false;
            }

            if (host == null)
            {
                Fail(ModuleFailureReason.InitializeFailed, ModuleOperations.Initialize,
                     new InvalidOperationException("The host factory returned no host."), true);
                return false;
            }

            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                module.Initialize(host);
            }
            catch (Exception exception)
            {
                InitializeTime = clock.Elapsed;
                Fail(ModuleFailureReason.InitializeFailed, ModuleOperations.Initialize, exception, true);
                return false;
            }

            InitializeTime = clock.Elapsed;
            return true;
        }

        /// <summary>
        /// Marks a failed load or initialisation and reports it. An Initialize failure may be retried once, on the next
        /// press. A runtime stopped meanwhile stays Stopped.
        /// </summary>
        private void Fail(ModuleFailureReason reason, string operation, Exception exception, bool retryable)
        {
            if (State == ModuleRuntimeState.Loading)
            {
                Failure = reason;
                _retryOnNextPress = retryable && !_retried;
                SetState(ModuleRuntimeState.Failed);
            }

            Report(operation, reason, exception);
        }

        private void ShutdownInGuard(IModule module, string reasonCode)
        {
            try
            {
                module.Shutdown();
            }
            catch (Exception exception)
            {
                Report(ModuleOperations.ForShutdown(reasonCode), ModuleFailureReason.None, exception);
            }
        }

        private void SetState(ModuleRuntimeState state)
        {
            State = state;
            EventHandler listeners = StateChanged;
            if (listeners == null) return;

            foreach (EventHandler listener in listeners.GetInvocationList())
            {
                try
                {
                    listener(this, EventArgs.Empty);
                }
                catch (Exception exception)
                {
                    Report(ModuleOperations.StateChanged, ModuleFailureReason.None, exception);
                }
            }
        }

        private void Report(string operation, ModuleFailureReason reason, Exception exception)
        {
            try
            {
                _reporter.Report(_moduleId, operation, reason, exception);
            }
            catch (Exception)
            {
                // Deliberately dropped. The reporter is where a failure goes, so one that fails itself leaves nowhere to
                // send it, and letting its exception out would break the promise this runtime keeps (ring 1, design 2.6.1).
            }
        }
    }
}
