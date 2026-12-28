using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.platform.window;
using mbi.rebarx.core;

namespace mbi.rebarx.ui
{
    /// <summary>
    /// RebarX's Settings page as a record grouped by who decides each value (#1291 Q4, the owner's «By who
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
        // The original headings and the lines under them, in sentence case (#1022 -7883720469): the owner's line, then
        // the part of ACI 315R-18 the section comes from. The third cites no standard: it is the sheet's own.
        internal const string DesignTitle = "Design and code";
        internal const string DesignSource = "ACI 315R-18, Part A";
        internal const string DesignLine = "What the engineer sets from the code, the specification and the design drawings. " + DesignSource + ".";
        internal const string DetailingTitle = "Detailing and fabrication";
        internal const string DetailingSource = "ACI 315R-18, Part B";
        internal const string DetailingLine = "What the detailer and the supplier decide. " + DetailingSource + ".";
        /// <summary>The third section's heading: the drawing sheet's values (#755, #681).</summary>
        internal const string SheetTitle = "Drawing sheet";
        /// <summary>The line under <see cref="SheetTitle"/>.</summary>
        internal const string SheetLine = "What every drawing sheet prints in its title block and notes.";

        // v26's fixed row: the shortest lap the schedule takes, rule K-03 (PilePreferences.MinimumLap; review-v26.html:607).
        // Its Source names the code clause a user can look up; the rule's id is never shown (#1022 -7883720469).
        internal const string MinimumLapLabel = "Minimum lap";
        internal static readonly string MinimumLapValue = PilePreferences.MinimumLap.ToString(CultureInfo.InvariantCulture);
        internal const string MinimumLapUnit = "mm";
        internal const string MinimumLapSource = "ACI 318-19 Table 25.5.2.1 and §25.7.3.6";
        // The laps' Sources: the code's lap a blank cell takes (#1368, the owner's ruling of 2026-12-21), with its clause. The
        // ring's is not from the code, and says so («وضح انها مش طبقاا للكود»).
        // These three are a project's that gives no grade, which the page shows before it has a row; with a row, each follows
        // the project's own two grades (LapRow).
        private static readonly LapGrades NoGrades = new LapGrades(null, null);
        internal static readonly string LapLongitudinalSource = LapSource(BarRole.Longitudinal, NoGrades);
        internal static readonly string LapSpiralSource = LapSource(BarRole.Spiral, NoGrades);
        internal static readonly string LapRingSource = LapSource(BarRole.Ring, NoGrades);

        /// <summary>
        /// A lap's Source: the lap a blank cell takes with the project's two grades (<see cref="LapGrades.LapInBars"/>), and
        /// where it comes from (#1527, #1800).
        /// </summary>
        internal static string LapSource(BarRole role, LapGrades grades)
        {
            string small = Diameters(grades.LapInBars(role, PilePreferences.LargeBarFrom - 1));
            if (role == BarRole.Ring)
                return "Not from the code: blank = " + small + ", as a spiral under 20 mm; a welded ring takes its weld";
            string large = Diameters(grades.LapInBars(role, PilePreferences.LargeBarFrom));
            string made = "(f'c " + grades.Concrete.ToString("0.##", CultureInfo.InvariantCulture) + ", fy "
                          + grades.Steel.ToString("0", CultureInfo.InvariantCulture) + "): blank = "
                          + (small == large ? small : small + " to 19 mm, " + large + " from 20 mm");
            return (role == BarRole.Longitudinal ? "ACI 318-25 §25.4.2.3, §25.5.2.1 Class B "
                                                 : "ACI 318-25 §13.4.4.1.1(e) Class B, min. 48d §25.7.3.6 ") + made;
        }

        // A lap's row, its Source worked out from the Steel grade and the Concrete grade the record shows, so it names the lap
        // the schedule takes for a blank cell (#1132).
        private static RecordRow LapRow(string lap, BarRole role, string noGrades)
        {
            string steel = RebarXTables.HeaderOf(PileTables.Settings, PileTables.SteelGrade);
            string concrete = RebarXTables.HeaderOf(PileTables.Settings, PileTables.ConcreteGrade);
            return RecordRow.Column(RebarXTables.HeaderOf(PileTables.Settings, lap), noGrades,
                                    value => LapSource(role, new LapGrades(PileInput.Text(value(steel)), PileInput.Text(value(concrete)))));
        }

        private static string Diameters(double lap) => lap.ToString("0.##", CultureInfo.InvariantCulture) + "d";
        // The box's Source (#1556): what each state gives, as the code's clause and the owner's answer say
        // (-7964274316, -7964322326). It names no edition: the row above it does.
        internal const string RoundAsCodeSource =
            "BS 8666: cut lengths up to the next 25 mm, dimensions to 5 mm. Cleared: cut lengths up to the next mm, dimensions as worked out";

        // The embedment's Source (#1635, the owner's «مع وضع الفقرات الداعمة فى settings», -7967496042): the code's minimum and
        // what a new project starts with (PilePreferences.DefaultEmbedment), in the order that shows both numbers and both
        // sources at the window's default width, where the cell cuts a longer text.
        internal static readonly string EmbedmentSource =
            "Min. 75 mm: IBC 2018 §1810.3.11. Default " + PilePreferences.DefaultEmbedment.ToString(CultureInfo.InvariantCulture)
            + " mm: CRSI pile caps guide, 4 in. for concrete piles";

        // The bundle stagger's Source (#1501): each choice's clause, the default first.
        internal const string BundleLapStaggerSource = "EN 1992-1-1 §8.9.3(3): 1.3 laps. ACI 318-25 §25.6.1.7: one lap. A blank lap is 20 % longer for 3 bars, §25.6.1.5";

        // Which bar runs on past a size change (#1558): the lap's clause, and whose decision the other choice is (#1559).
        internal const string BarPastSizeChangeSource =
            "Lap: the larger bar's, ACI 318-19 §25.5.2.2. Smaller: the designer decides, §25.4.1.1";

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
        /// The Drawing sheet section's row for the title block's legal owner (#1557), to stand right after Project: the two are
        /// the title block's own, and the names after them are the people who sign it. No section holds it until the sheets
        /// print it (#1557 part c), when the table gets its column. Its Source is blank until #296 writes the window's words.
        /// Declared above <see cref="Sections"/>, which will hold it: static properties are set in the order they are written.
        /// </summary>
        internal static RecordRow LegalOwnerRow { get; } = RecordRow.Column(RebarXTables.LegalOwnerSpec.Header, null);

        /// <summary>
        /// The first three groups retain their order (#1291 Q4, option A). Sections and elevations follow the sheet settings.
        /// Every column of Settings is one section's row alone, and each row keeps
        /// the Source it had: the grouping moves no value. A Source that holds only while the value is the default says so
        /// ("Default: …"). The rest are blank until #296 writes the window's words (#1022, D1).
        /// No internal code reaches a user: an issue number or a rule's id is never a user's word (#1022, B1 and -7883720469).
        /// </summary>
        internal static IReadOnlyList<RecordSection> Sections { get; } = new[]
        {
            // The engineer's: the rows no column holds first, the steel's density and the bar mass (#1024), then the code's
            // minimum lap.
            new RecordSection(DesignTitle, DesignLine, Shown(
                RecordRow.Fixed(DensityLabel, DensityValue, DensityUnit, DensitySource),
                RecordRow.Fixed(MassLabel, MassValue, MassUnit, MassSource),
                RecordRow.Fixed(MinimumLapLabel, MinimumLapValue, MinimumLapUnit, MinimumLapSource),
                Row(PileTables.BarShapeReference),
                // Beside the code (#1556, the owner's «فى settings بجانب الكود», -7964274316): whether the schedule rounds as
                // it says.
                Row(PileTables.RoundAsCode, RoundAsCodeSource),
                // The code the cage is checked against (#1522), after the one its bars' shapes come from.
                Row(PileTables.DetailingReference, "Checks each pile's cage and warns; no bar changes"),
                // The project's bar sizes (#1301, part a), after the standard its bars' shapes are read from: the study's order
                // (docs/rebarx/pages/2026-12-21-data-entry/build.py). Its Source is blank until #296 writes the window's words.
                Row(RebarXTables.BarSizes),
                LapRow(PileTables.LapLongitudinal, BarRole.Longitudinal, LapLongitudinalSource),
                LapRow(PileTables.LapSpiral, BarRole.Spiral, LapSpiralSource),
                LapRow(PileTables.LapRing, BarRole.Ring, LapRingSource),
                // The engineer's wording in place of v26's "decided, #310" (#1022, the coordinator's ruling B1).
                Row(PileTables.Cover, "The engineer; a pile type may give its own"),
                Row(PileTables.BottomCover, "The engineer; a pile type may give its own; blank = 75 mm"),
                Row(PileTables.MinClearSpacing, "At 100 mm, laps allow 80 mm with aggregate up to 20 mm. Other limits apply everywhere."),
                Row(PileTables.LapClearSpacing),
                Row(PileTables.SpiralEndTurns),
                RecordRow.Column(RebarXTables.HeaderOf(PileTables.Settings, PileTables.Projection),
                                 "Above pile cut-off, excluding embedment. Blank uses ACI 318-25 tension development length (Ld). Enter 0 for none, or a number in d or mm.",
                                 unitHeader: RebarXTables.HeaderOf(PileTables.Settings, PileTables.ProjectionUnit)),
                Row(PileTables.Embedment, EmbedmentSource),
                Row(PileTables.TransverseBelowHead, "ACI MNL-66(20), FND-150 item 9. Cleared: they start at the pile head"),
                Row(PileTables.SpiralIntoCap, "Off: the spiral and rings stop at the pile head. On: they go on round the bars in the cap"),
                Row(PileTables.SpiralIntoCapLength, "Above pile cut-off; blank = "
                    + PilePreferences.FirstTransverseBelowHead.ToString(CultureInfo.InvariantCulture) + " mm below the bars' ends"),
                // How far the bars that stop where a zone has fewer bars run past it (#1500): the engineer's, since the design
                // drawing sets where a bar is no longer needed and its anchorage past it (#1494; ACI 318-19 §9.7.3.3).
                Row(PileTables.BarsPastZoneChange, "Default: the design drawing's zone end"),
                Row(PileTables.BarsPastZoneChangeLength),
                Row(PileTables.BundleLapStagger, BundleLapStaggerSource),
                // #1132's: the materials and the method, the specification's figures, then the testing.
                Row(PileTables.ConcreteGrade, Engineer),
                Row(PileTables.Slump, Engineer),
                Row(PileTables.MaxAggregateSize, "Leave blank to keep the minimum clear spacing at laps."),
                Row(PileTables.SteelGrade, Engineer),
                Row(PileTables.ConcreteMethod),
                Row(PileTables.OverCasting, "Blank = " + Number(PileLevels.DefaultOverCasting) + " mm"),
                Row(PileTables.PositionTolerance, Blank(Engineer, PilePreferences.DefaultPositionTolerance, " mm")),
                Row(PileTables.VerticalityTolerance, Blank(Engineer, PilePreferences.DefaultVerticalityTolerance,
                                                           ", for 1:" + Number(PilePreferences.DefaultVerticalityTolerance))),
                Row(PileTables.ConcreteTests, Engineer),
                Row(PileTables.CslTubeDiameter, Blank(Engineer, CslTubes.DefaultTubeDiameter, " mm")),
                Row(PileTables.CslAboveCutOff, "Blank = " + Number(CslTubes.DefaultAboveCutOff) + " mm"))),
            // The detailer's and the supplier's.
            new RecordSection(DetailingTitle, DetailingLine, Shown(
                Row(PileTables.StockLength, "The supplier"),
                // The longest cage lifted, after the stock length a blank limit takes (#1222 -7992574843).
                Row(PileTables.MaxLiftedCageLength, "The crane; blank = the stock length"),
                Row(PileTables.FullStockBars, Detailer),
                Row(PileTables.SpiralAtCageJoint),
                Row(PileTables.BarPastSizeChange, BarPastSizeChangeSource),
                Row(PileTables.AddedBarsStart, "Default is the zone top. At lower cage start extends matching bars only."),
                Row(PileTables.RingDistribution),
                // The cage's supports, which the detailer shows (#1132).
                Row(PileTables.SpacerFewest, Blank(Detailer, Spacers.DefaultFewestPerLevel, string.Empty)),
                Row(PileTables.SpacerSpacing, Blank(Detailer, Spacers.DefaultLevelSpacing, " mm")))),
            // The drawing sheet's values: its key plan, its title block and its notes (#755, #681). Those on main; the rest
            // join when they land.
            new RecordSection(SheetTitle, SheetLine, Shown(
                Row(PileTables.KeyPlanPiles),
                Row(PileTables.ShowLapSections, "Show the tightest gap where spacing fails or the bar count changes within a lap."),
                // What the sheet prints of #1132's, after Key plan piles and, as it, with no Source. The section's line stays as
                // it is until the sheet prints them.
                Row(PileTables.TestPileTitle),
                Row(PileTables.SettingOutPiles),
                Row(PileTables.CoordinateGrid),
                Row(RebarXTables.ProjectName),
                Row(RebarXTables.DrawnBy),
                Row(RebarXTables.CheckedBy),
                Row(RebarXTables.ApprovedBy),
                Row(RebarXTables.Notes))),
            new RecordSection("Pile sections", "Choose Custom to use the switches below. The other profiles keep your choices for later.",
                new[] { Row(PileTables.SectionProfile) }.Concat(SectionSwitch.All.Select(s => Row(s.Key))).ToArray()),
            new RecordSection("Pile elevation", "Ring labels apply whenever rings are labelled. Choose Custom to use the four switches.",
                Shown(Row(PileTables.ElevationProfile), Row(PileTables.RingLabels), Row(PileTables.ElevationMainLeader),
                      Row(PileTables.ElevationBundles), Row(PileTables.ElevationSpiralLeader), Row(PileTables.ElevationRingLeader))),
        };

        // Who decides a value, and what a blank one takes (#1132).
        private const string Engineer = "The engineer";
        private const string Detailer = "The detailer";

        private static string Blank(string who, double value, string unit) => who + "; blank = " + Number(value) + unit;

        private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

        // A column's row, or null for a column this build leaves out (RebarXTables.IsLeftOut), which Shown drops.
        private static RecordRow Row(string core, string source = null) =>
            RebarXTables.IsLeftOut(PileTables.Settings, core)
                ? null : RecordRow.Column(RebarXTables.HeaderOf(PileTables.Settings, core), source);

        private static RecordRow[] Shown(params RecordRow[] rows) => rows.Where(row => row != null).ToArray();
    }
}
