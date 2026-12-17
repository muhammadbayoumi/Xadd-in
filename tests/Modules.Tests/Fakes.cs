using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.modules;

namespace Modules.Tests
{
    // The fake modules that guard G9 and the loader's tests load by name, and the host-side fakes they talk to. A module
    // must be a public type, so each fake is public. Each keeps what it records on its own instance, so tests that run
    // in parallel never see each other's calls.

    /// <summary>A module that does everything right, and records what the runtime asked of it.</summary>
    public class HealthyModule : IModule
    {
        public const string Id = "healthy";

        public HealthyModule() : this(Identify(Id, ModuleContract.Major, ModuleContract.Minor)) { }

        protected HealthyModule(ModuleIdentity identity) { Identity = identity; }

        public static ModuleIdentity Identify(string id, int contractMajor, int contractMinor)
            => new ModuleIdentity(id, "Healthy", new Version(1, 2, 3, 4), contractMajor, contractMinor, new[] { id + ".core" });

        public virtual ModuleIdentity Identity { get; }
        public IModuleHost Host { get; private set; }
        public int InitializeCalls { get; private set; }
        public int ShutdownCalls { get; private set; }
        public List<EntryContext> Entries { get; } = new List<EntryContext>();
        public List<CancellationToken> Tokens { get; } = new List<CancellationToken>();

        public virtual void Initialize(IModuleHost host)
        {
            InitializeCalls++;
            Host = host;
        }

        public virtual Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            Entries.Add(context);
            Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }

        public virtual void Shutdown() => ShutdownCalls++;
    }

    /// <summary>A public class that is not a module.</summary>
    public class NotAModuleAtAll { }

    /// <summary>A module type that cannot be constructed.</summary>
    public abstract class AbstractModule : HealthyModule { }

    /// <summary>A module with no public parameterless constructor.</summary>
    public class NoParameterlessConstructorModule : HealthyModule
    {
        public NoParameterlessConstructorModule(int unused) { }
    }

    /// <summary>A module type that is not public.</summary>
    internal class InternalModule : HealthyModule { }

    /// <summary>An open generic module type, which cannot be constructed as it stands.</summary>
    public class GenericModule<T> : HealthyModule { }

    /// <summary>A healthy module that runs a test's callbacks inside its calls, after recording each one.</summary>
    public class CallbackModule : HealthyModule
    {
        public Func<ModuleIdentity> ReadingIdentity { get; set; }
        public Action DuringInitialize { get; set; }
        public Func<CancellationToken, Task> DuringEntry { get; set; }
        public Action DuringShutdown { get; set; }

        public override ModuleIdentity Identity => ReadingIdentity != null ? ReadingIdentity() : base.Identity;

        public override void Initialize(IModuleHost host)
        {
            base.Initialize(host);
            DuringInitialize?.Invoke();
        }

        public override Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            base.RunEntryAsync(context, cancellationToken);
            return DuringEntry != null ? DuringEntry(cancellationToken) : Task.CompletedTask;
        }

        public override void Shutdown()
        {
            base.Shutdown();
            DuringShutdown?.Invoke();
        }
    }

    /// <summary>
    /// An exception of a type no catch would name. The other fakes throw InvalidOperationException, so a catch narrowed
    /// to that one type would pass them all; this one would get out of it.
    /// </summary>
    public sealed class UnforeseenException : Exception
    {
        public UnforeseenException(string message) : base(message) { }
    }

    public class ThrowingConstructorModule : HealthyModule
    {
        public ThrowingConstructorModule() { throw new InvalidOperationException("constructor"); }
    }

    /// <summary>Reports an id that is not its descriptor's.</summary>
    public class WrongIdModule : HealthyModule
    {
        public WrongIdModule() : base(Identify("another", ModuleContract.Major, ModuleContract.Minor)) { }
    }

    public class IdentityThrowsModule : HealthyModule
    {
        public override ModuleIdentity Identity => throw new InvalidOperationException("identity");
    }

    public class NullIdentityModule : HealthyModule
    {
        public override ModuleIdentity Identity => null;
    }

    /// <summary>Built for a contract with a newer minor: it may call a service this host does not have.</summary>
    public class NewerMinorModule : HealthyModule
    {
        public NewerMinorModule() : base(Identify(Id, ModuleContract.Major, ModuleContract.Minor + 1)) { }
    }

    public class NewerMajorModule : HealthyModule
    {
        public NewerMajorModule() : base(Identify(Id, ModuleContract.Major + 1, 0)) { }
    }

    public class OlderMajorModule : HealthyModule
    {
        public OlderMajorModule() : base(Identify(Id, ModuleContract.Major - 1, 0)) { }
    }

    public class InitializeThrowsModule : HealthyModule
    {
        public override void Initialize(IModuleHost host)
        {
            base.Initialize(host);
            throw new InvalidOperationException("initialize");
        }
    }

    /// <summary>Throws before it returns a task.</summary>
    public class EntryThrowsAtOnceModule : HealthyModule
    {
        public override Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
            => throw new InvalidOperationException("entry, at once");
    }

    /// <summary>Returns a task that faults after an await.</summary>
    public class EntryThrowsAfterAwaitModule : HealthyModule
    {
        public override async Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
        {
            await Task.Yield();
            throw new InvalidOperationException("entry, after an await");
        }
    }

    /// <summary>Gives up with the token it was given, whether or not that token was cancelled.</summary>
    public class EntryCancelledModule : HealthyModule
    {
        public override Task RunEntryAsync(EntryContext context, CancellationToken cancellationToken)
            => throw new OperationCanceledException(cancellationToken);
    }

    public class ShutdownThrowsModule : HealthyModule
    {
        public override void Shutdown()
        {
            base.Shutdown();
            throw new InvalidOperationException("shutdown");
        }
    }

    /// <summary>Hands out the results it was given, in order, and counts the calls.</summary>
    public sealed class ScriptedLoader : IModuleLoader
    {
        private readonly Queue<Func<ModuleLoadResult>> _results;

        public ScriptedLoader(params Func<ModuleLoadResult>[] results) { _results = new Queue<Func<ModuleLoadResult>>(results); }

        public int Calls { get; private set; }

        public ModuleLoadResult Load(string assemblyName, string entryTypeName)
        {
            Calls++;
            return _results.Dequeue()();
        }
    }

    /// <summary>The probing loader, counting the calls it answers.</summary>
    public sealed class CountingLoader : IModuleLoader
    {
        private readonly IModuleLoader _inner = new ProbingPathLoader();

        public int Calls { get; private set; }

        public ModuleLoadResult Load(string assemblyName, string entryTypeName)
        {
            Calls++;
            return _inner.Load(assemblyName, entryTypeName);
        }
    }

    /// <summary>A loader that breaks its promise never to throw.</summary>
    public sealed class ThrowingLoader : IModuleLoader
    {
        public ModuleLoadResult Load(string assemblyName, string entryTypeName) => throw new InvalidOperationException("loader");
    }

    /// <summary>A loader that answers nothing.</summary>
    public sealed class SilentLoader : IModuleLoader
    {
        public ModuleLoadResult Load(string assemblyName, string entryTypeName) => null;
    }

    public sealed class Report
    {
        public Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception)
        {
            ModuleId = moduleId;
            Operation = operation;
            Reason = reason;
            Exception = exception;
        }

        public string ModuleId { get; }
        public string Operation { get; }
        public ModuleFailureReason Reason { get; }
        public Exception Exception { get; }
    }

    public sealed class RecordingReporter : IModuleFailureReporter
    {
        public List<Report> Reports { get; } = new List<Report>();

        public void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception)
            => Reports.Add(new Report(moduleId, operation, reason, exception));
    }

    /// <summary>Records each report, and runs a test's callback as it hears one, as a host reads the runtime there.</summary>
    public sealed class CallbackReporter : IModuleFailureReporter
    {
        private readonly Action _onReport;

        public CallbackReporter(Action onReport) { _onReport = onReport; }

        public List<Report> Reports { get; } = new List<Report>();

        public void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception)
        {
            Reports.Add(new Report(moduleId, operation, reason, exception));
            _onReport();
        }
    }

    public sealed class ThrowingReporter : IModuleFailureReporter
    {
        public int Calls { get; private set; }

        public void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception)
        {
            Calls++;
            throw new InvalidOperationException("reporter");
        }
    }

    public sealed class FakeHost : IModuleHost
    {
        public CancellationTokenSource Closing { get; } = new CancellationTokenSource();
        public RecordingLog Recorded { get; } = new RecordingLog();

        public IModuleLog Log => Recorded;
        public IDialogs Dialogs => null;
        public IUiDispatcher Ui => null;
        public CancellationToken ShutdownToken => Closing.Token;
        public Version HostVersion { get; } = new Version(1, 0, 1, 78);
        public mbi.platform.hosting.IShell Shell { get; set; }

        public bool TryGetService<T>(out T service) where T : class
        {
            service = null;
            return false;
        }
    }

    /// <summary>A module log that records each line; safe to write from a continuation on another thread.</summary>
    public sealed class RecordingLog : IModuleLog
    {
        private readonly object _gate = new object();
        private readonly List<string> _infos = new List<string>();
        private readonly List<string> _warnings = new List<string>();
        private readonly List<(string Message, Exception Exception)> _errors = new List<(string, Exception)>();
        private readonly TaskCompletionSource<bool> _firstError = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Completes when the first error is logged.</summary>
        public Task FirstError => _firstError.Task;

        public IReadOnlyList<string> Infos { get { lock (_gate) return _infos.ToArray(); } }
        public IReadOnlyList<string> Warnings { get { lock (_gate) return _warnings.ToArray(); } }
        public IReadOnlyList<(string Message, Exception Exception)> Errors { get { lock (_gate) return _errors.ToArray(); } }

        public void Info(string message) { lock (_gate) _infos.Add(message); }
        public void Warning(string message) { lock (_gate) _warnings.Add(message); }

        public void Error(string message, Exception exception)
        {
            lock (_gate) _errors.Add((message, exception));
            _firstError.TrySetResult(true);
        }
    }

    /// <summary>A module log that throws on every line, an InvalidOperationException unless told otherwise, and signals each attempt.</summary>
    public sealed class ThrowingLog : IModuleLog
    {
        private readonly TaskCompletionSource<bool> _firstError = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Func<Exception> _fault;

        public ThrowingLog() : this(() => new InvalidOperationException("log")) { }

        public ThrowingLog(Func<Exception> fault) { _fault = fault; }

        public Task FirstError => _firstError.Task;

        public void Info(string message) => throw _fault();
        public void Warning(string message) => throw _fault();

        public void Error(string message, Exception exception)
        {
            _firstError.TrySetResult(true);
            throw _fault();
        }
    }
}
