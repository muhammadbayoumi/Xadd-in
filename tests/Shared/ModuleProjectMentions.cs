using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace Tests.Shared
{
    /// <summary>
    /// Where the add-in's project may name a module: only in a project reference into the module's own folder, never a
    /// linked source file, a binary reference or a copied DLL, any of which would put the module in the add-in's own build
    /// (design 2.3.1 and 2.3.2). Each module's core guard links this file and asks it for its own module, so one rule holds
    /// every module (StationX's since M1 part (b2), RebarX's since part R5 of plan #310). That each reference is copy-local
    /// and under no condition is ModuleCatalogTests' rule (Core.Tests).
    /// </summary>
    internal static class ModuleProjectMentions
    {
        /// <summary>
        /// Each element of a project file that names the module and is not inside a project reference into
        /// modules/&lt;id&gt;, as "element include". Comments are not elements, so they are not read.
        /// </summary>
        public static string[] Stray(string project, string moduleId)
        {
            string[] tokens = { "mbi." + moduleId, @"modules\" + moduleId, "modules/" + moduleId };
            string folder = @"..\modules\" + moduleId + @"\";
            return XDocument.Parse(project).Root.DescendantsAndSelf()
                .Where(e => NamesTheModule(e, tokens) && !InsideAModuleReference(e, folder))
                .Select(e => e.Name.LocalName + " " + ((string)e.Attribute("Include") ?? e.Value.Trim()))
                .ToArray();
        }

        /// <summary>The element's own attributes and text, not its children's: each child is judged on its own.</summary>
        private static bool NamesTheModule(XElement element, string[] tokens)
        {
            IEnumerable<string> own = element.Attributes().Select(a => a.Value)
                                             .Concat(element.Nodes().OfType<XText>().Select(t => t.Value));
            return own.Any(text => tokens.Any(token => text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0));
        }

        private static bool InsideAModuleReference(XElement element, string folder)
        {
            XElement reference = element.AncestorsAndSelf().FirstOrDefault(e => e.Name.LocalName == "ProjectReference");
            string include = reference == null ? null : (string)reference.Attribute("Include");
            return include != null
                   && include.Replace('/', '\\').StartsWith(folder, StringComparison.OrdinalIgnoreCase);
        }
    }
}
