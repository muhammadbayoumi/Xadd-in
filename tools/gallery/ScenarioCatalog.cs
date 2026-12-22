using System.Collections.Generic;
using System.Linq;

namespace mbi.gallery
{
    /// <summary>The one list of scenarios the picker, the capture and Gallery.Tests read.</summary>
    public static class ScenarioCatalog
    {
        public static readonly IReadOnlyList<Scenario> All = Only(DialogScenarios.All().Concat(WindowScenarios.All()).Concat(CanvasScenarios.All()).Concat(TableEditorScenarios.All()).Concat(TableViewScenarios.All()).Concat(RebarXScenarios.All()).ToList());

        // #1377's mock: MBI_GALLERY_ONLY keeps the scenarios whose state holds it ("-1377-"), so a capture draws the mock alone.
        private static IReadOnlyList<Scenario> Only(List<Scenario> all)
        {
            string only = System.Environment.GetEnvironmentVariable("MBI_GALLERY_ONLY");
            return string.IsNullOrEmpty(only) ? all : all.Where(s => s.State.Contains(only)).ToList();
        }
    }
}
