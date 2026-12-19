using System.Collections.Generic;
using System.Linq;

namespace mbi.gallery
{
    /// <summary>The one list of scenarios the picker, the capture and Gallery.Tests read.</summary>
    public static class ScenarioCatalog
    {
        public static readonly IReadOnlyList<Scenario> All = DialogScenarios.All().Concat(WindowScenarios.All()).Concat(WindowScenarios.Mock887()).Concat(CanvasScenarios.All()).Concat(TableEditorScenarios.All()).ToList();
    }
}
