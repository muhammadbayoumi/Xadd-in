// StartupAudit.cs: the start-up audit's decision (design 2.4.1 and 2.4.2, rule L1; guard G1a). PURE, so it is file-linked into
// Core.Tests. The add-in calls it at the end of FinalizeStartup with the names of the loaded assemblies and the modules
// activated this session, and logs one Error when it names any, so telemetry tells the owner.

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core.Modules
{
    /// <summary>Which <c>mbi.</c> assemblies were loaded although no press asked for them.</summary>
    public static class StartupAudit
    {
        private const string MbiPrefix = "mbi.";

        /// <summary>
        /// Every loaded assembly whose name starts with "mbi.", in load order and each once, except the assemblies of an
        /// activated module and, once any module is activated, the platform's (<see cref="ModuleCatalog.PlatformAssemblies"/>), and
        /// once RebarX is, the web window's (<see cref="ModuleCatalog.WebWindowAssemblies"/>). Names compare without regard to case, as
        /// the runtime binds them; a missing name or id is skipped. The ribbon is usable long before FinalizeStartup, so
        /// a user may legitimately press a module first: that is why the activations are an input. A message shown on the
        /// mbi window's card loads the platform with no module pressed (#995 part 2a), so when
        /// <paramref name="platformForDialogs"/> is set the platform's assemblies are expected too, and no module's are.
        /// </summary>
        public static IReadOnlyList<string> Unexpected(IEnumerable<string> loadedNames, IEnumerable<string> activatedIds,
            bool platformForDialogs = false)
        {
            if (loadedNames == null) throw new ArgumentNullException(nameof(loadedNames));
            if (activatedIds == null) throw new ArgumentNullException(nameof(activatedIds));

            var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (platformForDialogs) expected.UnionWith(ModuleCatalog.DialogAssemblies);
            foreach (string id in activatedIds)
            {
                if (string.IsNullOrEmpty(id)) continue;
                expected.UnionWith(ModuleCatalog.DialogAssemblies);
                ModuleDescriptor module = ModuleCatalog.Find(id);
                if (module != null)
                {
                    expected.UnionWith(module.Assemblies);
                    // A product pressed before FinalizeStartup can request the result workbook.
                    expected.Add(ModuleCatalog.ProjectFileAssembly);
                }
                // RebarX is the product the web window shows, and its press is recorded before the window is loaded.
                if (module == ModuleCatalog.RebarX) expected.UnionWith(ModuleCatalog.WebWindowAssemblies);
            }

            var unexpected = new List<string>();
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in loadedNames)
            {
                if (string.IsNullOrEmpty(name) || !name.StartsWith(MbiPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (expected.Contains(name) || !named.Add(name)) continue;
                unexpected.Add(name);
            }

            return unexpected.AsReadOnly();
        }
    }
}
