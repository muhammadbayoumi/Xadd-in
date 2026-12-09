using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// What a loader gives back (design 2.4.3): a module, or the reason it could not give one, with the exception behind
    /// that reason when there was one.
    /// </summary>
    public sealed class ModuleLoadResult
    {
        private ModuleLoadResult(IModule module, ModuleFailureReason failure, Exception exception)
        {
            Module = module;
            Failure = failure;
            Exception = exception;
        }

        /// <summary>The module, newly constructed; null when the load failed.</summary>
        public IModule Module { get; }

        /// <summary>Why the load failed; None when it did not.</summary>
        public ModuleFailureReason Failure { get; }

        /// <summary>
        /// The full name of the exception's type, which is what goes in the log line and telemetry: never the message
        /// text (design 2.4.3). Null when the failure had no exception.
        /// </summary>
        public string ExceptionType => Exception?.GetType().FullName;

        /// <summary>
        /// The exception behind the failure, kept beside its type on the owner's answer of 2026-12-09 (#127), so the host
        /// can log it on this machine. Its message can hold a path, so it never leaves as telemetry. Null when none.
        /// </summary>
        public Exception Exception { get; }

        /// <summary>A load that gave a module.</summary>
        public static ModuleLoadResult Loaded(IModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            return new ModuleLoadResult(module, ModuleFailureReason.None, null);
        }

        /// <summary>A load that failed for the reason given, with the exception behind it, or null when none.</summary>
        public static ModuleLoadResult Failed(ModuleFailureReason reason, Exception exception)
        {
            if (reason == ModuleFailureReason.None)
                throw new ArgumentException("A failed load names why it failed.", nameof(reason));

            return new ModuleLoadResult(null, reason, exception);
        }
    }
}
