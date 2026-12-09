using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// Hears of each failure a <see cref="ModuleRuntime"/> contained (design 2.4.4). The host implements it: one Error in
    /// the log with the module id, version, reason and exception type (which reaches telemetry), and the dialog the
    /// failure table gives, once per reason per session.
    /// </summary>
    public interface IModuleFailureReporter
    {
        /// <summary>
        /// Reports one failure. The operation names what failed ("load", "initialize", "entry:" with the command id,
        /// "shutdown:" with the stop's reason code, "state-changed" for a listener). The reason is None for a failure that
        /// is not a load or an initialisation. The exception is null when the failure had none.
        /// </summary>
        void Report(string moduleId, string operation, ModuleFailureReason reason, Exception exception);
    }
}
