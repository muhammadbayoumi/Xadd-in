using System.Collections.Generic;
using System.Globalization;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Settings page as a record in three sections, grouped by who decides each value (#1291 Q4, the owner's «By who
    /// decides (Recommended)», -7904100550). ACI 315R-18 has a part for the engineer, who sets the cover, the laps and what
    /// detailing needs (Part A), and a part for the detailer, the placing drawings and the bar list (Part B). So Design and code
    /// is the engineer's, Detailing and fabrication is the detailer's and the supplier's, and Drawing sheet is what every sheet
    /// prints in its title block and notes (#755, #681). The study that proposed the grouping, with each column's place, is
    /// docs/rebarx/pages/2026-12-21-data-entry (its group A).
    /// Each row is Column · Value · Unit · Source, as concept v26 drew it (review-v26.html:599-613; #1022). Only the record is
    /// grouped: the workbook's table keeps its columns, named and ordered as they are, and a row takes its value by its column's
    /// header. v26's bar-mass line shows as two fixed rows at the top of Design and code (#1024). v26's rows that no column
    /// holds (Clear space below the cap top, Toe setback, the project's reference) are not shown.
    /// </summary>
    internal static class RebarXSettings
    {
        // The three sections' headings and the lines under them, in sentence case (#1022 -7883720469): the owner's line, then
        // the part of ACI 315R-18 the section comes from. The third cites no standard: it is the sheet's own.
        internal const string DesignTitle = "Design and code";
        internal const string DesignSource = "ACI 315R-18, Part A";
        // MOCK (#1132 step 3), row 15: the line names the specification, where the tolerances, tests and over-casting come from.
        internal const string DesignLine = "What the engineer sets from the code, the specification and the design drawings. " + DesignSource + ".";
        internal const string DetailingTitle = "Detailing and fabrication";
        internal const string DetailingSource = "ACI 315R-18, Part B";
        internal const string DetailingLine = "What the detailer and the supplier decide. " + DetailingSource + ".";
        /// <summary>The third section's heading: the drawing sheet's values (#755, #681).</summary>
        internal const string SheetTitle = "Drawing sheet";
        /// <summary>The line under <see cref="SheetTitle"/>.</summary>
        // MOCK (#1132 stage 5 round 2, N10): today's line, which the UI PR keeps until the sheet prints the section's three new
        // rows; the line then becomes "What every drawing sheet prints.".
        internal const string SheetLine = "What every drawing sheet prints in its title block and notes.";

        // v26's fixed row: the shortest lap the schedule takes, rule K-03 (PilePreferences.MinimumLap; review-v26.html:607).
        // Its Source names the code clause a user can look up; the rule's id is never shown (#1022 -7883720469).
        internal const string MinimumLapLabel = "Minimum lap";
        internal static readonly string MinimumLapValue = PilePreferences.MinimumLap.ToString(CultureInfo.InvariantCulture);
        internal const string MinimumLapUnit = "mm";
        internal const string MinimumLapSource = "ACI 318-19 Table 25.5.2.1 and §25.7.3.6";
        // The laps' Sources: the code's lap a blank cell takes (#1368, the owner's ruling of 2026-12-21), with its clause. The
        // ring's is not from the code, and says so («وضح انها مش طبقاا للكود»).
        internal const string LapLongitudinalSource =
            "ACI 318-19 §25.4.2.3, §25.5.2.1 Class B (f'c 30, fy 420): blank = 48Ø to 19 mm, 60Ø from 20 mm";
        internal const string LapSpiralSource = "ACI 318-19 §25.7.3.6: blank = 48Ø";
        internal const string LapRingSource = "Not from the code: blank = 48Ø, as the spiral; a welded ring takes its weld";
        // The box's Source (#1556): what each state gives, as the code's clause and the owner's answer say
        // (-7964274316, -7964322326). It names no edition: the row above it does.
        internal const string RoundAsCodeSource =
            "BS 8666: cut lengths up to the next 25 mm, dimensions to 5 mm. Cleared: cut lengths up to the next mm, dimensions as worked out";

        // v26's bar-mass line (review-v26.html:209-212, moved into From the code by the v22 layer, :606-609), as two fixed rows:
        // the density, then the formula. The density's value is the core's own (BarCutting.SteelDensity), and the formula's
        // source names it from there, so the two rows cannot disagree. From the code's rows lead Design and code since
        // #1291 Q4 grouped the page by who decides.
        internal const string DensityLabel = "Steel density, \u03C1";
        internal static readonly string DensityValue = BarCutting.SteelDensity.ToString(CultureInfo.InvariantCulture);
        internal const string DensityUnit = "kg/m\u00B3";
        internal const string DensitySource = "Nominal density of steel bars";
        internal const string MassLabel = "Bar mass, \u03BC";
        internal const string MassValue = "\u03C1 \u00D7 \u03C0 \u00D7 (d / 1000)\u00B2 / 4";
        internal const string MassUnit = "kg/m";
        internal static readonly string MassSource =
            "Steel density " + DensityValue + " " + DensityUnit + " times the bar's nominal area; d in mm";

        /// <summary>
        /// The three sections, by who decides, in ACI 315R-18's order (#1291 Q4, option A): the engineer's, then the detailer's
        /// and the supplier's, then the drawing sheet's. Every column of Settings is one section's row alone, and each row keeps
        /// the Source it had: the grouping moves no value. A Source that holds only while the value is the default says so
        /// ("Default: …"). The rest are blank until #296 writes the window's words (#1022, D1).
        /// No internal code reaches a user: an issue number or a rule's id is never a user's word (#1022, B1 and -7883720469).
        /// </summary>
        internal static IReadOnlyList<RecordSection> Sections { get; } = new[]
        {
            // The engineer's: the rows no column holds first, the steel's density and the bar mass (#1024), then the code's
            // minimum lap.
            new RecordSection(DesignTitle, DesignLine, new[]
            {
                RecordRow.Fixed(DensityLabel, DensityValue, DensityUnit, DensitySource),
                RecordRow.Fixed(MassLabel, MassValue, MassUnit, MassSource),
                RecordRow.Fixed(MinimumLapLabel, MinimumLapValue, MinimumLapUnit, MinimumLapSource),
                Row(PileTables.BarShapeReference),
                // Beside the code (#1556, the owner's «فى settings بجانب الكود», -7964274316): whether the schedule rounds as
                // it says.
                Row(PileTables.RoundAsCode, RoundAsCodeSource),
                // The project's bar sizes (#1301, part a), after the standard its bars' shapes are read from: the study's order
                // (docs/rebarx/pages/2026-12-21-data-entry/build.py). Its Source is blank until #296 writes the window's words.
                Row(RebarXTables.BarSizes),
                Row(PileTables.LapLongitudinal, LapLongitudinalSource),
                Row(PileTables.LapSpiral, LapSpiralSource),
                Row(PileTables.LapRing, LapRingSource),
                // The engineer's wording in place of v26's "decided, #310" (#1022, the coordinator's ruling B1).
                Row(PileTables.Cover, "The engineer; a pile type may give its own"),
                Row(PileTables.BottomCover, "The engineer; a pile type may give its own; blank = 75 mm"),
                Row(PileTables.MinClearSpacing, "Default: MNL-66 drilled pier detail"),
                Row(PileTables.LapClearSpacing),
                Row(PileTables.SpiralEndTurns),
                Row(PileTables.Projection),
                Row(PileTables.Embedment),
                // How far the bars that stop where a zone has fewer bars run past it (#1500): the engineer's, since the design
                // drawing sets where a bar is no longer needed and its anchorage past it (#1494; ACI 318-19 §9.7.3.3).
                Row(PileTables.BarsPastZoneChange, "Default: the design drawing's zone end"),
                Row(PileTables.BarsPastZoneChangeLength),
                // MOCK (#1132 step 3), table B: the materials and the method, the specification's figures, then the testing.
                // After #1534's two rows, which keep their places after Embedment (#1132 stage 5 round 3, F3).
                Row(PileTables.ConcreteGrade, Engineer),
                Row(PileTables.Slump, Engineer),
                Row(PileTables.SteelGrade, Engineer),
                Row(PileTables.ConcreteMethod, null),
                Row(PileTables.OverCasting, "Blank = " + Number(PileLevels.DefaultOverCasting) + " mm"),
                Row(PileTables.PositionTolerance, Blank(Engineer, PilePreferences.DefaultPositionTolerance, " mm")),
                Row(PileTables.VerticalityTolerance, Engineer + "; blank = " + Number(PilePreferences.DefaultVerticalityTolerance)
                                                     + ", for 1:" + Number(PilePreferences.DefaultVerticalityTolerance)),
                Row(PileTables.ConcreteTests, Engineer),
                Row(PileTables.CslTubeDiameter, Blank(Engineer, CslTubes.DefaultTubeDiameter, " mm")),
                Row(PileTables.CslAboveCutOff, "Blank = " + Number(CslTubes.DefaultAboveCutOff) + " mm"),
            }),
            // The detailer's and the supplier's.
            new RecordSection(DetailingTitle, DetailingLine, new[]
            {
                Row(PileTables.StockLength, "The supplier"),
                Row(PileTables.SizeChangeLapBar),
                Row(PileTables.SizeChangeLapPosition),
                Row(PileTables.AddedBarsStart),
                Row(PileTables.RingDistribution),
                // MOCK (#1132 step 3), table B: the cage's supports, which the detailer shows.
                Row(PileTables.SpacerFewest, Blank(Detailer, Spacers.DefaultFewestPerLevel, "")),
                Row(PileTables.SpacerSpacing, Blank(Detailer, Spacers.DefaultLevelSpacing, " mm")),
            }),
            // The drawing sheet's values: its key plan, its title block and its notes (#755, #681). Those on main; the rest
            // join when they land.
            new RecordSection(SheetTitle, SheetLine, new[]
            {
                Row(PileTables.KeyPlanPiles),
                // MOCK (#1132 step 3), table B: what the sheet prints, after Key plan piles; no Source, as Key plan piles has none (round 2, S9).
                Row(PileTables.TestPileTitle),
                Row(PileTables.SettingOutPiles),
                Row(PileTables.CoordinateGrid, null),
                Row(RebarXTables.ProjectName),
                Row(RebarXTables.DrawnBy),
                Row(RebarXTables.CheckedBy),
                Row(RebarXTables.ApprovedBy),
                Row(RebarXTables.Notes),
            }),
        };

        // MOCK (#1132 step 3): who decides, and what a blank takes (row 16).
        private const string Engineer = "The engineer";
        private const string Detailer = "The detailer";

        private static string Blank(string who, double value, string unit) => who + "; blank = " + Number(value) + unit;

        private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

        private static RecordRow Row(string core, string source = null) =>
            RecordRow.Column(RebarXTables.HeaderOf(PileTables.Settings, core), source);
    }
}
