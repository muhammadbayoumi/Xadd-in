namespace Tests.Shared
{
    /// <summary>
    /// The folders beside the add-in whose code ships in its package and runs inside Excel: the module platform and the
    /// modules (design 2.3.1 and 2.9). Three guards read this one list, each project linking this file: the production
    /// project rules (Modules.Tests), the module code rules G13 (Sync.Tests) and the async-without-await guard
    /// (Core.Tests). A folder added here is then held by all three.
    /// </summary>
    internal static class ModuleCodeFolders
    {
        /// <summary>Each folder, as a path from the repository root.</summary>
        public static readonly string[] Names = { "platform", "modules" };
    }
}
