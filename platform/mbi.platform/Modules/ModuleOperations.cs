namespace mbi.platform.modules
{
    /// <summary>
    /// The operations a <see cref="ModuleRuntime"/> reports a failure under (<see cref="IModuleFailureReporter"/>), named
    /// in one place for the runtime and the host. Entry, shutdown and listener failures all carry the reason None, so the
    /// operation is what tells them apart: the failure table gives an entry failure a dialog (design 2.4.4), and the host
    /// only logs the other two.
    /// </summary>
    public static class ModuleOperations
    {
        /// <summary>Loading the module by name, and checking its identity and contract.</summary>
        public const string Load = "load";

        /// <summary>Building the host the module is initialised with, and the module's Initialize.</summary>
        public const string Initialize = "initialize";

        /// <summary>A <see cref="ModuleRuntime.StateChanged"/> listener, which is host code.</summary>
        public const string StateChanged = "state-changed";

        /// <summary>Begins the operation of an entry command; the command id follows it.</summary>
        public const string EntryPrefix = "entry:";

        /// <summary>Begins the operation of a module's Shutdown; the stop's reason code follows it.</summary>
        public const string ShutdownPrefix = "shutdown:";

        /// <summary>The operation of the entry command with this id.</summary>
        public static string ForEntry(string commandId) => EntryPrefix + commandId;

        /// <summary>The operation of a Shutdown run for a stop with this reason code.</summary>
        public static string ForShutdown(string reasonCode) => ShutdownPrefix + reasonCode;
    }
}
