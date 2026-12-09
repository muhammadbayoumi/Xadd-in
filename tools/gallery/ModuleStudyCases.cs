using System.Collections.Generic;
using mbiXaddin.Core;

namespace mbi.gallery
{
    /// <summary>
    /// MOCK (#180, stage 3; never merges): the Module tab study's six dialogs, word for word as the Excel mock's
    /// Mock180Say hands them to DialogHelper.Say, with the button's label, "StationX" (the owner, 2026-12-09, #180). Each tone takes the Show*
    /// method Say calls for it: Info to ShowInfo, Warning to ShowWarning, Error to ShowError.
    /// </summary>
    public static class ModuleStudyCases
    {
        private static readonly string Product = Identity.Product;
        private const string Button = "StationX";

        public static readonly IReadOnlyList<DialogCase> All = new[]
        {
            new DialogCase("Module 1 placeholder", "ShowInfo",
                "Its window isn't built yet.",
                "StationX loaded"),

            new DialogCase("Module 2 first start failure", "ShowWarning",
                "Select " + Button + " to try once more. If it fails again, restart Excel.",
                "StationX didn't start"),

            new DialogCase("Module 3 files missing or damaged", "ShowError",
                "Some of its files are missing or damaged. Restart Excel. If this keeps happening, reinstall " + Product + ".",
                "Couldn't start StationX"),

            new DialogCase("Module 4 files of another version", "ShowError",
                "Its files don't match this version of " + Product + ". Restart Excel. If this keeps happening, reinstall "
                + Product + ".",
                "Couldn't start StationX"),

            new DialogCase("Module 5 failed start", "ShowError",
                "Restart Excel. If this keeps happening, reinstall " + Product + ".",
                "Couldn't start StationX"),

            new DialogCase("Module 6 open failed", "ShowError",
                "Select " + Button + " to try again. If this keeps happening, restart Excel.",
                "Couldn't open StationX"),
        };
    }
}
