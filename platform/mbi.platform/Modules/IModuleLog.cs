using System;

namespace mbi.platform.modules
{
    /// <summary>
    /// A module's log, under its own source name (design 2.2.3). Every Error leaves the machine as telemetry, so no message
    /// carries a path, a name or a cell value.
    /// </summary>
    public interface IModuleLog
    {
        /// <summary>Records something worth knowing.</summary>
        void Info(string message);

        /// <summary>Records something that went wrong without failing an operation.</summary>
        void Warning(string message);

        /// <summary>Records a failure, with the exception that caused it.</summary>
        void Error(string message, Exception exception);
    }
}
