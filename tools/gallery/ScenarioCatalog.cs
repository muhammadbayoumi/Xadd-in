using System.Collections.Generic;
using System.Linq;

namespace mbi.gallery
{
    /// <summary>The one list of scenarios the picker, the capture and Gallery.Tests read.</summary>
    public static class ScenarioCatalog
    {
        public static readonly IReadOnlyList<Scenario> All = DialogScenarios.All().Concat(WindowScenarios.All()).Concat(CanvasScenarios.All()).Concat(TableEditorScenarios.All()).Concat(TableViewScenarios.All()).Concat(RebarXScenarios.All()).Concat(ProjectMockScenarios.All())
            .Where(s => { string only = System.Environment.GetEnvironmentVariable("MBIX_ONLY"); return string.IsNullOrEmpty(only) || System.Text.RegularExpressions.Regex.IsMatch(s.Surface + "/" + s.State, only); }).ToList();
    }
}
