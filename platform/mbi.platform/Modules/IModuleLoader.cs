namespace mbi.platform.modules
{
    /// <summary>
    /// Finds a module's entry type by name and constructs it (design 2.4.3). Today's loader is
    /// <see cref="ProbingPathLoader"/>; a catalogue later swaps in its own.
    /// </summary>
    public interface IModuleLoader
    {
        /// <summary>
        /// Loads the entry type from the named assembly and constructs one new instance. Never throws: each failure comes
        /// back as a reason.
        /// </summary>
        ModuleLoadResult Load(string assemblyName, string entryTypeName);
    }
}
