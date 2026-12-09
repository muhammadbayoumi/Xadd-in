namespace mbi.platform.modules
{
    /// <summary>Where a module is in its life in the session (design 2.6.1).</summary>
    public enum ModuleRuntimeState
    {
        /// <summary>Nothing of the module is loaded: it has not been pressed yet.</summary>
        NotLoaded,

        /// <summary>The module is being loaded, checked and initialised.</summary>
        Loading,

        /// <summary>The module is initialised and runs entry commands.</summary>
        Ready,

        /// <summary>The module could not be loaded or initialised; the runtime's Failure says why.</summary>
        Failed,

        /// <summary>The module was stopped, for Excel's shutdown or its switch; nothing reaches it again.</summary>
        Stopped,
    }
}
