using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// Hears of each failure a <see cref="ModuleRuntime"/> contained (design 2.4.4). The host implements it: one Error in
    /// the log with the module id, version, reason and exception type (which reaches telemetry), and the dialog the
    /// failure table gives: once per session for a failure that leaves the module Failed for the session, and on every
    /// press for an entry failure (#180 row 37). The version is the runtime's
    /// <see cref="ModuleRuntime.ModuleVersion"/>, which is already set when a failure after the module's identity is
    /// reported.
    /// </summary>
    public interface IModuleFailureReporter
    {
        /// <summary>
        /// Reports one failure. The operation is one of the <see cref="ModuleOperations"/> and names what failed. The
        /// reason is None for a failure that is not a load or an initialisation. The exception is null when the failure
        /// had none.
        /// </summary>
        void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception);
    }
}
