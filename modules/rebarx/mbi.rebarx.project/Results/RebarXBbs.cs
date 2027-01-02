using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.rebarx.project;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The "RebarX BBS" sheet and its stamp, as one result-sheet set (plan #310, part R3, task 5), shaped as the BBS page
    /// the owner answered draws it (docs/rebarx/pages/2026-12-12-bbs-drawn): the stamp, then the summary, the bar bending
    /// schedule, and the masses by bar size and by pile type. Every block and every column is there at every press, so the
    /// platform never finds the module's tables changed between two presses. Nothing writes the set yet: the press that
    /// plans and writes it comes with part R4. Its words, colours and page setup wait for the design study (answer 4).
    /// </summary>
    public static class RebarXBbs
    {
        /// <summary>The sheet's name.</summary>
        public const string SheetName = "RebarX BBS";

        /// <summary>The stamp's title, in A1, which marks the sheet as RebarX's: it stays as it is once a sheet is written.</summary>
        public const string Title = "RebarX results";

        /// <summary>The line under the stamp.</summary>
        public const string Note = "Written by RebarX and rewritten whole at each press. Edits here are lost.";

        /// <summary>
        /// The calculation version, raised when the same inputs may give other results, so a stamp shows which rules wrote
        /// the sheet.
        /// </summary>
        internal const int CalculationVersion = 1;

        /// <summary>
        /// The version of the sheet's tables, written after the calculation version; raised when a table or a column changes.
        /// Internal, as is <see cref="CalculationVersion"/>: both are raised, and a public constant would be compiled into
        /// another assembly with its old value (#597).
        /// </summary>
        internal const string TableLayout = "table layout 1";

        /// <summary>The summary block's title.</summary>
        public const string SummaryTitle = "Summary";

        /// <summary>The schedule block's title.</summary>
        public const string ScheduleTitle = "Bar bending schedule";

        /// <summary>The line under the schedule's title, as the page writes it.</summary>
        public const string Units = "Lengths and dimensions in mm; masses in kg. For shape 77, A is the outside diameter, B the pitch and C the turns.";

        /// <summary>The by-size block's title.</summary>
        public const string BySizeTitle = "Mass by bar size";

        /// <summary>The by-type block's title.</summary>
        public const string ByTypeTitle = "Mass by pile type";

        /// <summary>
        /// The set of a BBS built from an input (<see cref="BbsSchedule.Of(PileInput)"/>): one stamp, and the one sheet
        /// holding the summary (<see cref="BbsSummary"/>), the schedule (<see cref="BbsSchedule.Table"/>) and the two mass
        /// tables (<see cref="BbsMasses"/>), each read from that BBS. The module's version is the add-in's, as its identity
        /// gives it. A BBS of a schedule alone is refused, as the summary refuses it.
        /// </summary>
        /// <param name="bbs">The BBS of the input pressed.</param>
        /// <param name="calculated">When the press calculated it, from the caller's clock, since the core has none; the stamp keeps it to the second.</param>
        /// <param name="workbookName">The workbook's name when written: not blank, and short enough for a cell, as the stamp refuses otherwise.</param>
        /// <param name="printed">The A4 forms, or null to leave the workbook's forms alone.</param>
        /// <param name="note">The line below the stamp.</param>
        public static ResultSheetSet Of(BbsSchedule bbs, DateTimeOffset calculated, string workbookName, IReadOnlyList<PrintedSheet> printed = null, string note = Note)
        {
            if (bbs == null) throw new ArgumentNullException(nameof(bbs));
            IReadOnlyList<string> summary = BbsSummary.Lines(bbs);
            BbsMasses masses = BbsMasses.Of(bbs);

            var stamp = Stamp(calculated, workbookName, note);
            var sheet = new ResultSheet(SheetName, new[]
            {
                new ResultBlock(SummaryTitle, summary),
                new ResultBlock(ScheduleTitle, new[] { Units }, bbs.Table),
                new ResultBlock(BySizeTitle, null, masses.BySize),
                new ResultBlock(ByTypeTitle, null, masses.ByType),
            }, clearBlockingArrays: true);
            return new ResultSheetSet(stamp, new[] { sheet }, printed);
        }

        internal static ResultStamp Stamp(DateTimeOffset calculated, string workbookName, string note) =>
            new ResultStamp(Title, calculated, RebarXProduct.Version.ToString(), CalculationVersion, workbookName, note, new[] { TableLayout });
    }
}
