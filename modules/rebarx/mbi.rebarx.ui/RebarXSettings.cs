using System.Collections.Generic;
using System.Globalization;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Settings page as concept v26 groups it (R4 step 1b part 2, #1022): From the code, Bars, Project specs, each
    /// row Column · Value · Unit · Source (docs/rebarx/pages/2026-12-16-piles-module-concept-v26/review-v26.html,
    /// the v22 layer, :599-613). The owner placed the four columns v26 left out (#986 -7882466896, «شغّل الثلاث بالموصى به»):
    /// Cut length rounding in Bars, Bar shape reference in From the code, Key plan piles and Projection in Project specs.
    /// v26's rows that no column holds (Clear space below the cap top, Toe setback, the Project reference block) are not
    /// shown (#1024). The fourth section, Drawing sheet, holds the drawing sheet's values: its title block and notes
    /// (#755, #681).
    /// </summary>
    internal static class RebarXSettings
    {
        // v26's section headings and the line under each (review-v26.html:606), in sentence case (#1022 -7883720469).
        internal const string CodeTitle = "From the code";
        internal const string CodeLine = "What the project's reference sets. RebarX checks against it.";
        internal const string BarsTitle = "Bars";
        internal const string BarsLine = "Stock, laps, and how the bars are cut and placed.";
        internal const string SpecsTitle = "Project specs";
        internal const string SpecsLine = "The project's own values. A pile type may override them.";
        /// <summary>The fourth section's heading: the drawing sheet's values (#755, #681).</summary>
        internal const string SheetTitle = "Drawing sheet";
        /// <summary>The line under <see cref="SheetTitle"/>.</summary>
        internal const string SheetLine = "What every drawing sheet prints in its title block and notes.";

        // v26's fixed row: the shortest lap the schedule takes, rule K-03 (PilePreferences.MinimumLap; review-v26.html:607).
        // Its Source names the code clause a user can look up; the rule's id is never shown (#1022 -7883720469).
        internal const string MinimumLapLabel = "Minimum lap";
        internal static readonly string MinimumLapValue = PilePreferences.MinimumLap.ToString(CultureInfo.InvariantCulture);
        internal const string MinimumLapUnit = "mm";
        internal const string MinimumLapSource = "ACI 318-19 Table 25.5.2.1 and §25.7.3.6";
        // A lap's Source, with the same minimum the fixed row shows.
        internal static readonly string LapSource = "The engineer; at least " + MinimumLapValue + " " + MinimumLapUnit;

        /// <summary>
        /// The four sections, v26's three in its order, then the drawing sheet's, with v26's Source words where it gives them (review-v26.html:601), in sentence
        /// case, with no internal code: an issue number or a rule's id is never a user's word (#1022, B1 and -7883720469). A
        /// Source that holds only while the value is the default says so ("Default: …"). The rest are blank until #296
        /// writes the window's words (#1022, D1).
        /// </summary>
        internal static IReadOnlyList<RecordSection> Sections { get; } = new[]
        {
            new RecordSection(CodeTitle, CodeLine, new[]
            {
                RecordRow.Fixed(MinimumLapLabel, MinimumLapValue, MinimumLapUnit, MinimumLapSource),
                Row(PileTables.MinClearSpacing, "Default: MNL-66 drilled pier detail"),
                Row(PileTables.LapClearSpacing),
                Row(PileTables.SpiralEndTurns),
                Row(PileTables.BarShapeReference),
            }),
            new RecordSection(BarsTitle, BarsLine, new[]
            {
                Row(PileTables.StockLength, "The supplier"),
                Row(PileTables.LapLongitudinal, LapSource),
                Row(PileTables.LapSpiral, LapSource),
                Row(PileTables.LapRing, "The engineer; a welded ring takes its weld"),
                Row(PileTables.SizeChangeLapBar),
                Row(PileTables.SizeChangeLapPosition),
                Row(PileTables.AddedBarsStart),
                Row(PileTables.RingDistribution),
                Row(PileTables.CutLengthRounding),
            }),
            new RecordSection(SpecsTitle, SpecsLine, new[]
            {
                // The engineer's wording in place of v26's "decided, #310" (#1022, the coordinator's ruling B1).
                Row(PileTables.Cover, "The engineer; a pile type may give its own"),
                // Projection beside Embedment, as the approved study places it (#986 -7882444070).
                Row(PileTables.Embedment),
                Row(PileTables.Projection),
                Row(PileTables.KeyPlanPiles),
            }),
            new RecordSection(SheetTitle, SheetLine, new[]
            {
                Row(RebarXTables.LegalOwner),
                Row(RebarXTables.ProjectName),
                Row(RebarXTables.Client),
                Row(RebarXTables.DrawnBy),
                Row(RebarXTables.CheckedBy),
                Row(RebarXTables.ApprovedBy),
                Row(RebarXTables.Status),
                Row(RebarXTables.DrawingNumberPrefix),
                Row(RebarXTables.Notes),
            }),
        };

        private static RecordRow Row(string core, string source = null) =>
            RecordRow.Column(RebarXTables.HeaderOf(PileTables.Settings, core), source);
    }
}
