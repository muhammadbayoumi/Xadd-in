using System.Collections.Generic;
using System.Linq;

namespace mbi.gallery
{
    /// <summary>The one list of scenarios the picker, the capture and Gallery.Tests read.</summary>
    public static class ScenarioCatalog
    {
        // MOCK (#180; never merges): the Module tab study adds its six dialogs after the family's eight.
        public static readonly IReadOnlyList<Scenario> All =
            DialogScenarios.All().Concat(DialogScenarios.ModuleStudy()).ToList();
    }
}
