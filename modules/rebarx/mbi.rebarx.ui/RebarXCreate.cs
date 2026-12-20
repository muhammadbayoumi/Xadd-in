using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.platform.modules;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Choose element › Pile (plan #310, part R4 step 2e-2; #1221): the press that creates RebarX's seven tables
    /// (<see cref="RebarXTables.All"/>) in the press's workbook through the host's <see cref="IWorkbookTableCreation"/>
    /// (#1220). It writes the Settings row alone, as <see cref="RebarXTables.StartingSettingsRow"/> gives it, and leaves
    /// every other table empty: the owner's answer «Settings row only (Recommended)» of 2026-12-20, recorded on #310.
    /// <see cref="RebarXContent"/> puts it in the first open's choice, asks whether it can run and presses it, on the
    /// window's thread, as the creation runs (<see cref="IWorkbookTableCreation.Create"/>).
    /// </summary>
    internal sealed class RebarXCreate
    {
        /// <summary>
        /// The title of the dialog after a press that created nothing: "<paramref name="moduleName"/> couldn't create its
        /// tables", shaped as <see cref="RebarXCalculate.WriteFailedTitle"/>. One dialog for every ending that wrote nothing,
        /// with the reason in the Log Viewer, is the shape the owner chose for Calculate ("One dialog (Recommended)",
        /// 2026-12-20, #1095).
        /// </summary>
        public static string CreateFailedTitle(string moduleName) => moduleName + " couldn't create its tables";

        /// <summary>
        /// The body of that dialog: the tables were not created, and the reason is in the Log Viewer, the product's name for
        /// it. Shaped as <see cref="RebarXCalculate.WriteFailedBody"/>, the owner's choice of 2026-12-20 on #1095; a reason
        /// of its own for each ending waits for #296.
        /// </summary>
        public static readonly string CreateFailedBody =
            RebarXModule.Name + "'s tables were not created. The reason is in the Log Viewer.";

        private readonly IWorkbookTableCreation _creation;
        private readonly WorkbookRef _workbook;

        /// <summary>
        /// Makes Choose element › Pile for one window. <paramref name="creation"/> is the host's service and
        /// <paramref name="workbook"/> the press's workbook, each null where there is none: the press then cannot run
        /// (<see cref="CanRun"/>).
        /// </summary>
        internal RebarXCreate(IWorkbookTableCreation creation, WorkbookRef workbook)
        {
            _creation = creation;
            _workbook = workbook;
        }

        /// <summary>Whether a press can run: the host gives its table creation and the press gives a workbook.</summary>
        internal bool CanRun => _creation != null && _workbook != null;

        /// <summary>
        /// Creates RebarX's seven tables in the press's workbook, with the Settings row as their one starting row, and gives
        /// the service's result. An exception the service throws is not caught here: <see cref="RebarXContent"/> logs it and
        /// tells the user.
        /// </summary>
        /// <exception cref="InvalidOperationException"><see cref="CanRun"/> is false.</exception>
        internal TableCreationResult Run()
        {
            // The window gates the press by CanRun. The rule holds here too, whoever calls.
            if (!CanRun)
                throw new InvalidOperationException("RebarX creates its tables only when the host creates tables and the press gives a workbook.");
            var startingRows = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, CellValue>>>(StringComparer.Ordinal)
            {
                [RebarXTables.Settings.TableId] = new[] { RebarXTables.StartingSettingsRow() },
            };
            return _creation.Create(_workbook, RebarXTables.All, startingRows);
        }

        /// <summary>
        /// Why a creation created nothing, for the log: its status; its block, or, of a creation that failed, its exception's
        /// type, since its message may hold a path; then each list that is not empty, each name in single quotes. For one,
        /// "Blocked, NamesTaken, sheets taken 'Settings'".
        /// </summary>
        internal static string WhyNotCreated(TableCreationResult result)
        {
            string text = result.Status.ToString();
            if (result.Status == TableCreationStatus.Blocked) text += ", " + result.Block;
            else if (result.Status == TableCreationStatus.Failed) text += ", " + result.Error.GetType().Name;
            text += Names("names taken", result.NamesTaken);
            text += Names("sheets taken", result.SheetsTaken);
            text += Names("sheets left", result.SheetsLeft);
            return text;
        }

        // ", <label> 'a', 'b'" for a list that is not empty, and nothing for an empty one.
        private static string Names(string label, IReadOnlyList<string> names) =>
            names.Count == 0 ? "" : ", " + label + " '" + string.Join("', '", names) + "'";
    }
}
