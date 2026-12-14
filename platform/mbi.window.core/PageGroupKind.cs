namespace mbi.window.core
{
    /// <summary>
    /// The kind of a <see cref="PageGroup"/> of the window's list's B1b (#306, part 6): a module's group, or the group
    /// for the tools.
    /// </summary>
    public enum PageGroupKind
    {
        /// <summary>A module's group, holding its pages.</summary>
        Module,

        /// <summary>The group for the tools.</summary>
        Tools
    }
}
