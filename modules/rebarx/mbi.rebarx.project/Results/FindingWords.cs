using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The words of the findings the owner's rule on #1839 turned from Errors into Warnings, and of those left that stop a
    /// drawing. A finding warns and the drawing goes on: a value that cannot be used is named beside the one used in its
    /// place, and where nothing can take its place the words say what is left out. Only bars that run into each other stop a
    /// type's drawings. The title says what is wrong, with the value typed and the one used; the line under it says what RebarX
    /// did, why, and which cell to correct (the owner's answer, #1839 issuecomment-7995607848). The words are the session's
    /// own.
    /// </summary>
    internal static class FindingWords
    {
        private static string NoDrawings(string type, PileTypeSchedule scheduled)
            => type + (scheduled != null && BbsSchedule.LeavesOut(scheduled) ? " has no drawings and no bar schedule." : " has no drawings. Its bar schedule is still written.");

        /// <summary>A cell as these words name it: "Count in Longitudinal zones".</summary>
        internal static string Cell(string table, string column) => RebarXTables.HeaderOf(table, column) + " in " + RebarXTables.Words(table);

        // The cell to correct, the last sentence of a finding's line.
        private static string Correct(string table, string column) => " Correct " + Cell(table, column) + ".";

        private static readonly string LongerStock = Cell(PileTables.Settings, PileTables.StockLength);

        private static readonly string MaxLifted = Cell(PileTables.Settings, PileTables.MaxLiftedCageLength);

        // The table of a bar type's zones, and the Settings column of its lap, by the core's name of the bar type.
        private static string ZonesOf(string role) => role == "longitudinal" ? PileTables.Longitudinal : role == "spiral" ? PileTables.Spiral : PileTables.Rings;

        private static string LapOf(string role) => Cell(PileTables.Settings, role == "longitudinal" ? PileTables.LapLongitudinal
                                                                              : role == "spiral" ? PileTables.LapSpiral : PileTables.LapRing);

        // V-01's data: the value used in place of the one typed, and that value where the cell is read as blank (Issues.cs).
        private const string Used = "used", Blank = "blank", Unused = "unused";

        private static readonly string Minus = ((char)0x2212).ToString();

        private static readonly IReadOnlyDictionary<OutputKind, string> Bars = new Dictionary<OutputKind, string>
        {
            [OutputKind.LongitudinalBars] = "main bars",
            [OutputKind.SpiralBars] = "spiral",
            [OutputKind.RingBars] = "rings",
        };

        /// <summary>A type's bars as these words name them: "main bars", "spiral" and "rings".</summary>
        internal static string Of(BarRole role)
            => Bars[role == BarRole.Longitudinal ? OutputKind.LongitudinalBars : role == BarRole.Spiral ? OutputKind.SpiralBars : OutputKind.RingBars];

        /// <summary>
        /// The issue's title and line; false for a rule with no words here, or a form of one.
        /// <paramref name="scheduled"/> gives the type as it was calculated, null for one whose bars are all made.
        /// </summary>
        internal static bool TryWord(Issue issue, IssueWords.Reader data, BarShapeReference reference, Func<string, PileTypeSchedule> scheduled,
                                     out string title, out string detail)
        {
            title = null;
            detail = null;
            switch (issue.RuleId)
            {
                case PileRules.ValueImpossible:
                    Value(issue, data, scheduled, out title, out detail);
                    return true;
                case PileRules.TypeWithoutMark:
                    title = "A row of Pile types has no Type.";
                    detail = "A row with no Type is left out, as no zone can name it. Type its mark: " + Cell(PileTables.Types, PileTables.Type) + ".";
                    return true;
                case PileRules.TypeMarkRepeated:
                    title = "Type " + data.Text("type") + " is on " + data.Text("count") + " rows of Pile types.";
                    detail = "Its first row is used and the others are left out, as a mark names one type. Change the mark on the other rows.";
                    return true;
                case PileRules.UnknownType:
                {
                    string type = data.Text("type"), row = data.Has("pile") ? "pile" : "zone";
                    title = type.Length == 0 ? "A " + row + " has no Type."
                                             : "A " + row + " names type " + type + ", which Pile types does not hold.";
                    detail = "The " + row + " is left out, as there is no such type to put it in. Correct its Type"
                             + (type.Length == 0 ? "." : ", or add " + type + " to Pile types.");
                    return true;
                }
                case PileRules.TypeMarkTooLong:
                    title = "A pile type's mark is " + data.Text("length") + " characters long; the most is " + data.Text("max") + ".";
                    detail = "Its bar marks are cut short, to fit in an Excel cell. Type a shorter mark: " + Cell(PileTables.Types, PileTables.Type) + ".";
                    return true;
                case PileRules.ZonesDoNotCover:
                    if (data.Text("problem") != "beyond") return false;
                    title = PastTitle(data.Text("type"), new[] { data.Text("role") }, data.Number("to"), data.Number("from"));
                    detail = ZoneDifference(data, data.Number("to"), data.Number("from"), data.Text("role"));
                    return true;
                case PileRules.ProjectNameTooLong:
                    if (data.Has("printed") || data.Has("outside"))
                    {
                        var source = issue.Cells.First();
                        if (source.Table == PileTables.Types)
                        {
                            title = "The pile type name is too long for the drawing title box.";
                            detail = "Only the name prints (" + data.Text("printed") + "). Shorten Type in Pile types to bring back the drawing title.";
                            return true;
                        }
                        string field = Cell(source.Table, source.Column);
                        title = field + " is too long for its box on the drawing.";
                        detail = "";
                        if (data.Has("printed"))
                            detail = (source.Table == PileTables.Parties ? "Legal owner shows " : "The drawing shows ")
                                + "“" + data.Text("printed") + "”. ";
                        if (data.Has("outside")) detail += source.Table == PileTables.Parties
                            ? "The name prints past the edges of the party’s box. " : "The text prints past the edges of the box. ";
                        detail += "Shorten " + field + ".";
                        return true;
                    }
                    title = "The project's name is too long for its block on the sheets.";
                    detail = "It prints past the block's edges. Shorten it in Settings.";
                    return true;
                case PileRules.CageShorterThanDiameter:
                    title = data.Text("type") + "'s cage is " + Number(data.Number("cage")) + " mm long, shorter than the pile is wide, "
                            + Number(data.Number("diameter")) + " mm.";
                    // No cage is longer in metres than the longest one RebarX takes.
                    detail = (data.Number("cage") <= PileTables.MaxCageLength / 1000 ? "It looks typed in metres. Bar lengths follow the zones. Type it in mm: "
                                                                                     : "Bar lengths follow the zones. Check ")
                             + Cell(PileTables.Types, PileTables.CageLength) + ".";
                    return true;
                case PileRules.NoZones:
                    if (data.Has("toe"))
                    {
                        ToeTooNear(data, out title, out detail);
                        return true;
                    }
                    if (data.Has("cage"))
                    {
                        title = NoneFits(data);
                        detail = (data.Number("cage") > data.Number("first") ? Correct(ZonesOf(data.Text("role")), RebarXTables.Length)
                                                                            : Correct(PileTables.Types, PileTables.CageLength)).TrimStart();
                        return true;
                    }
                    // A type with no zones in any table is not finished (#1886): each kind it lacks says the same, so it is told once.
                    if (issue.Severity == IssueSeverity.Info)
                    {
                        title = data.Text("type") + "'s cage isn't entered yet, so it has no bars and no sheet.";
                        detail = "Type its zones in Cage.";
                        return true;
                    }
                    title = data.Text("type") + " has no " + Zones(data.Text("role")) + ".";
                    detail = Sentences(LeftOut(issue), "No row says which bars to use. Add a row for " + data.Text("type") + " to "
                                                       + RebarXTables.Words(ZonesOf(data.Text("role"))) + ".");
                    return true;
                case PileRules.BundleStaggerShort:
                    title = data.Text("type") + "'s bundle lap starts are " + Number(data.Number("actual"))
                          + " mm apart. The selected stagger requires at least " + Number(data.Number("required")) + " mm.";
                    detail = "Check " + (data.Text("upper") == data.Text("lower") ? "the " + data.Text("upper") + " bars"
                           : data.Text("upper") + " and " + data.Text("lower")) + " at "
                           + Number(data.Number("from")) + " and " + Number(data.Number("to"))
                           + " mm from cut-off. Review the cuts or stock length. This warning alone does not prevent scheduling or drawing.";
                    return true;
                case PileRules.LapTooLong:
                    LapTooLong(issue, data, reference, out title, out detail);
                    return true;
                case PileRules.LapTooShort:
                    title = data.Text("type") + "'s " + Lap(data.Text("role")) + " is " + data.Mm("lap") + " mm, shorter than the least, "
                            + data.Mm("minimum") + " mm.";
                    detail = "It is used as typed, but too short a lap may not carry the bar's force. Correct " + LapOf(data.Text("role")) + ".";
                    return true;
                case PileRules.CageSplitByStock:
                {
                    int cages = data.Count(CageKeys.Cages);
                    List<string> lengths = Enumerable.Range(1, cages).Select(i =>
                        Number(data.Number(CageKeys.To + i.ToString(CultureInfo.InvariantCulture)) - data.Number(CageKeys.From + i.ToString(CultureInfo.InvariantCulture)))).ToList();
                    title = data.Text(CageKeys.Type) + " is made in " + data.Text(CageKeys.Cages) + " cages, " + IssueWords.And(lengths) + " mm long.";
                    // Blank, or typed and refused: the rule is the same, and the cell's own finding says which.
                    detail = "With no usable " + MaxLifted + ", a cage is taken as no longer than a stock bar, " + data.Mm(CageKeys.Limit)
                             + " mm, and each has its own spiral."
                             + (data.Has(CageKeys.Whole) ? " The " + (data.Has(CageKeys.Short) ? "first" : "last") + " one is mostly lap: one cage in place of the "
                                                           + (data.Has(CageKeys.Short) ? "first" : "last") + " two would be "
                                                           + data.Mm(CageKeys.Whole) + " mm long." : "")
                             + " If the crane lifts a longer or a shorter one, type its length there.";
                    return true;
                }
                case PileRules.CageOverLimit:
                {
                    // Which cage, as two can be as long. A blank limit is the stock length, which nobody typed as the crane's.
                    bool typed = issue.Cells.Any(c => c.Table == PileTables.Settings && c.Column == PileTables.MaxLiftedCageLength);
                    string length = data.Mm(CageKeys.Length), limit = data.Mm(CageKeys.Limit);
                    // A tenth can hide the excess. Keep enough places to show the difference the core found.
                    if (length == limit)
                    {
                        length = data.Number(CageKeys.Length).ToString("#,0.######", CultureInfo.InvariantCulture);
                        limit = data.Number(CageKeys.Limit).ToString("#,0.######", CultureInfo.InvariantCulture);
                    }
                    title = data.Text(CageKeys.Type) + "'s cage from " + Number(data.Number(CageKeys.From)) + " to " + Number(data.Number(CageKeys.To))
                            + " mm is " + length + " mm long, longer than the " + limit
                            + (typed ? " mm the crane lifts." : " mm stock bar.");
                    detail = "It is still made and drawn, as no bar is cut short to suit a cage. "
                             + (typed ? "Correct " + MaxLifted + ", or for shorter bars " + LongerStock + "."
                                      : "If the crane lifts it, type its length: " + MaxLifted + ". For shorter bars, correct " + LongerStock + ".");
                    return true;
                }
                case PileRules.BundleLapsLevel:
                {
                    List<string> laps = Enumerable.Range(1, data.Count(CageKeys.Joints)).Select(i =>
                        data.Mm(CageKeys.From + i.ToString(CultureInfo.InvariantCulture)) + " to " + data.Mm(CageKeys.To + i.ToString(CultureInfo.InvariantCulture))).ToList();
                    title = data.Text(CageKeys.Type) + "'s bundled bars lap at one place where two cages meet, from " + IssueWords.And(laps) + " mm.";
                    string bars = data.Count(CageKeys.Bundle) == 2 ? "both bars of a bundle"
                        : laps.Count == 1 ? "all " + data.Text(CageKeys.Bundle) + " bars of a bundle"
                        : "the bars of each bundle that continue across the joint";
                    detail = "Each cage is made alone, so " + bars + " end level at its joint. The codes ask that laps in a "
                             + "bundle do not overlap (ACI 318-25 25.6.1.7), or stand 1.3 laps apart (EN 1992-1-1 8.9.3(3)). Correct "
                             + Cell(PileTables.Longitudinal, PileTables.BarsPerBundle) + ", or for fewer joints " + MaxLifted + ".";
                    return true;
                }
                case PileRules.SpiralLapPastJoint:
                    title = data.Text(CageKeys.Type) + "'s spiral changes size at " + data.Mm(CageKeys.At) + " mm, and its lap there reaches past the joint of two cages at "
                            + data.Mm(CageKeys.Joint) + " mm.";
                    detail = "It is cut with its whole lap, but each cage has its own spiral, so the lap belongs inside one cage. Move the change of size away from the joint: correct "
                             + Cell(PileTables.Spiral, RebarXTables.Length) + ".";
                    return true;
                case PileRules.RingLongerThanStock:
                    title = data.Text("type") + "'s ring is " + data.Mm("length") + " mm long, longer than the " + data.Mm("stock") + " mm stock bar.";
                    detail = "It is drawn and listed at that length, but can't be cut in one piece. Correct " + LongerStock + ", or make the ring by other means.";
                    return true;
                case PileRules.NoRoom:
                    if (data.Text("part") == "ring")
                    {
                        title = data.Text("type") + "'s rings have no room inside the main bars.";
                        detail = "This zone's rings are left out, as they would run into those bars. Type a smaller bar: "
                                 + Cell(PileTables.Rings, PileTables.Bar) + ".";
                        return true;
                    }
                    title = data.Text("type") + " has no room for its cage: its bars run into each other.";
                    detail = data.Text("type") + " has no drawings, and its bars are left out. Its Diameter, Cover and bars leave "
                             + Number(data.Number("room")) + " mm across. Correct " + RebarXTables.HeaderOf(PileTables.Types, PileTables.Diameter)
                             + " or " + Cell(PileTables.Types, PileTables.Cover) + ", or use smaller bars.";
                    return true;
                case PileRules.ClearSpacing:
                    ClearSpacing(issue, data, scheduled, out title, out detail);
                    return true;
                default:
                    return DetailingWords.TryWord(issue, data, out title, out detail);
            }
        }

        // Z-02 where the zones as typed have room for a turn or a ring, and the toe takes it (#2490).
        private static void ToeTooNear(IssueWords.Reader data, out string title, out string detail)
        {
            bool spiral = data.Text("role") == "spiral";
            title = data.Text("type") + (spiral ? " has no spiral: no turn" : " has no rings: none") + " fits above the pile's toe.";
            detail = (spiral ? "The spiral runs" : "The rings stand") + " from " + (data.Number("first") > 0 ? data.Mm("first") + " mm below " : "")
                     + "the top of the cage to 75 mm above the toe, and the toe is " + data.Mm("toe") + " mm down. Check "
                     + Cell(PileTables.Types, PileTables.CageLength) + ": it is " + data.Mm("cage")
                     + " mm. To keep it, leave 75 mm or more between the cage and the toe: correct "
                     + (data.Text("by") == "levels" ? Cell(PileTables.Piles, PileTables.Toe) : Cell(PileTables.Types, PileTables.BottomCover)) + ".";
        }

        // Z-02 where a type has spiral or ring zones, and all end above the level the first turn or ring may stand at.
        private static string NoneFits(IssueWords.Reader data)
        {
            bool spiral = data.Text("role") == "spiral";
            double cage = data.Number("cage"), first = data.Number("first");
            return data.Text("type") + " has no " + (spiral ? "spiral" : "rings") + ": its "
                   + (cage > first ? Zones(data.Text("role")) + " end" : "cage, " + Number(cage) + " mm long, ends")
                   + " before the first " + (spiral ? "turn" : "ring") + ", " + Number(first) + " mm down.";
        }

        // S-01: bars closer than the minimum, or, as an Error, bars that run into each other (#1839).
        // They are not said to be made as typed: another finding can have replaced a value of theirs, or left them out (#2918).
        private static void ClearSpacing(Issue issue, IssueWords.Reader data, Func<string, PileTypeSchedule> scheduled,
                                         out string title, out string detail)
        {
            string type = data.Text("type"), bars = data.Has("bundle") ? "bundles" : "main bars";
            string where = (data.Has("lap") ? " at the lap from " : " from ") + Stretch(data.Number("from"), data.Number("to"));
            if (issue.Severity == IssueSeverity.Error)
            {
                title = type + "'s " + bars + " run into each other" + where + ".";
                detail = NoDrawings(type, scheduled(type)) + " Type fewer or smaller bars: " + Cell(PileTables.Longitudinal, PileTables.Count) + ".";
                return;
            }
            string clear = data.Mm("clear"), minimum = data.Mm("minimum");
            // Keep tenths unless rounding hides the shortfall. S-01 compares to 0.000001 mm.
            for (int digits = 2; clear == minimum && digits <= 6; digits++)
            {
                string format = "#,0." + new string('#', digits);
                clear = data.Number("clear").ToString(format, CultureInfo.InvariantCulture);
                minimum = data.Number("minimum").ToString(format, CultureInfo.InvariantCulture);
            }
            title = type + "'s " + bars + " are " + clear + " mm apart" + where + ", under the least, " + minimum + " mm.";
            // At the joint K-15 is raised for, the reason is the same: the bundles lap level there (#1222).
            bool level = data.Has("level");
            detail = (level ? "Two cages meet there, so " + (data.Count("level") == 2 ? "both" : "all " + data.Text("level"))
                              + " bars of each bundle lap at one place, which its own warning explains. " : "")
                     + "Concrete may not flow between them. Correct "
                     + (level ? RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.BarsPerBundle) + ", " : "")
                     + RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count) + " or " + Cell(PileTables.Longitudinal, PileTables.Bar) + ", or "
                     + Cell(PileTables.Settings, PileTables.MinClearSpacing) + ".";
        }

        // The cage's top is the cut-off: a lap in the pile cap stands above it, and its levels are below nought (#825).
        private static string Stretch(double from, double to)
        {
            string text = IssueWords.Reader.Millimetres(Math.Abs(from));
            if (text == "0" || from > 0) return text + " to " + IssueWords.Reader.Millimetres(to) + " mm";
            string end = IssueWords.Reader.Millimetres(Math.Abs(to));
            if (end == "0") return text + " mm above the cut-off down to it";
            return to < 0 ? text + " to " + end + " mm above the cut-off" : text + " mm above the cut-off to " + end + " mm below it";
        }

        // K-01: a lap of half a stock bar or more. It is used as typed while it can be cut, and else a blank lap's is.
        private static void LapTooLong(Issue issue, IssueWords.Reader data, BarShapeReference reference, out string title, out string detail)
        {
            string type = data.Text("type"), lap = data.Mm("lap") + " mm", stock = data.Mm("stock") + " mm stock bar";
            if (data.Has("bundle"))
            {
                title = type + "'s " + stock + " is too short for the selected stagger of " + lap
                      + " laps in bundles of " + data.Text("bundle") + ".";
                detail = "Lap starts may coincide or be too close together. Check " + LapOf(data.Text("role")) + ", or " + LongerStock + ".";
                return;
            }
            title = type + "'s " + Lap(data.Text("role")) + (data.Has("bar") ? " for " + BarShapes.TypeAndSize(data.Number("bar"), reference) : "") + " is " + lap;
            string rule = "A lap must leave at least " + Number(PilePreferences.LeastLeftOfStock) + " mm of each stock bar";
            string level = data.Has("level")
                ? " Where the stock bar is too short for the selected stagger, the bars in each bundle lap at one level."
                : "";
            if (data.Has(Used))
            {
                title += ", too long for a " + stock + "; " + data.Mm(Used) + " mm is used.";
                string beside = data.Has("beside") ? " Beside bundles of three it is 20 % longer, " + data.Mm("beside") + " mm." : "";
                string away = data.Has("away") ? " Away from bundles of three it is " + data.Mm("away") + " mm." : "";
                detail = rule + ", so the lap of a blank cell is used." + beside + away + OtherLaps(data, reference) + level + " Correct " + LapOf(data.Text("role")) + ".";
            }
            else if (issue.Blocks.Count > 0)
            {
                title += ", too long for a " + stock + ".";
                detail = Sentences(LeftOut(issue), rule + ". Correct " + LongerStock + ".");
            }
            else
            {
                title += ", half a " + stock + " or more.";
                detail = "That lap is used, but where bars lap, it takes much of the steel." + level
                       + " Correct " + LapOf(data.Text("role")) + ", or " + LongerStock + ".";
            }
        }

        private static string OtherLaps(IssueWords.Reader data, BarShapeReference reference)
        {
            if (!data.Has("others")) return "";
            var words = new System.Text.StringBuilder();
            foreach (string row in data.Text("others").Split(';'))
            {
                double[] values = row.Split(',').Select(data.ParseNumber).ToArray();
                if (values.Length < 3 || values.Length > 4 || data.Failed)
                {
                    data.Fail();
                    return "";
                }
                words.Append(" " + BarShapes.TypeAndSize(values[0], reference) + "'s lap of " + IssueWords.Reader.Millimetres(values[1])
                    + " mm is too long too; " + IssueWords.Reader.Millimetres(values[2]) + " mm is used");
                if (values.Length == 4) words.Append(", and " + IssueWords.Reader.Millimetres(values[3]) + " mm beside bundles of three");
                words.Append(".");
            }
            return words.ToString();
        }

        // V-01: a value that cannot be used, in the words of its column.
        private static void Value(Issue issue, IssueWords.Reader data, Func<string, PileTypeSchedule> scheduled, out string title, out string detail)
        {
            title = null;
            detail = null;
            string field = data.Text("field"), table = issue.Cells.Count > 0 ? issue.Cells[0].Table : null;
            double value = data.Any("value");
            if (table != null && (field == PileTables.From || field == PileTables.To))
            {
                ZonePlace(issue, data, field, value, out title, out detail);
                return;
            }
            if (RebarXTables.Find(table) == null || !RebarXTables.CoreColumns(table).Contains(field))
            {
                data.Fail();
                return;
            }
            string header = RebarXTables.HeaderOf(table, field), unit = RebarXTables.Spec(table, field).Unit, correct = Correct(table, field);
            if (field == PileTables.Projection && data.Has("unit")) unit = data.Text("unit");

            if (RebarXTables.IsOption(table, field))
            {
                string taken = data.Has(Used) ? RebarXTables.ChoiceText(table, field, data.Number(Used)) : null;
                title = header + (field == PileTables.RoundAsCode || field == PileTables.TransverseBelowHead ? " is neither TRUE nor FALSE" : " holds none of its choices")
                        + (taken == null ? "." : "; " + taken + " is used.");
                detail = (issue.Blocks.Count > 0 ? LeftOut(issue) : taken == null ? "The value is not used." : "It is what a blank cell takes.") + correct;
                return;
            }

            string typed = double.IsNaN(value) ? " is blank or not a number" : " is " + With(value, unit);
            if (data.Has("step"))
            {
                title = header + typed + "; " + With(data.Number(Used), unit) + " is used.";
                detail = "It goes in steps of " + With(data.Number("step"), unit) + "." + correct;
                return;
            }
            if (data.Has("bundle"))
            {
                title = header + typed + ", which bundles of " + data.Text("bundle") + " do not divide; single bars are used.";
                detail = "To bundle them, type a multiple of " + data.Text("bundle") + ": " + Cell(table, field) + ".";
                return;
            }
            if (issue.Severity == IssueSeverity.Error)
            {
                // A pitch or a spacing not more than its bar, which is the range's least.
                string type = data.Text("type");
                title = header + typed + ", not more than its " + With(data.Number("min"), unit) + " bar: the bars run into each other.";
                detail = (issue.Blocks.Count > 0 ? type + " has no drawings. " + LeftOut(issue) : NoDrawings(type, scheduled(type))) + correct;
                return;
            }
            string range = Range(data, unit);
            if (field == PileTables.PileCount && double.IsNaN(value))
            {
                // Left blank, as most are: a type is counted from its rows in Piles (#1915).
                title = data.Text("type") + "'s number of piles isn't known, so it has no totals.";
                detail = "Add its piles in Piles, or type its " + header + " in " + RebarXTables.Words(table) + ".";
                return;
            }
            if (!data.Has(Used))
            {
                title = header + typed + "; it must be " + range + ".";
                detail = (issue.Blocks.Count > 0 ? LeftOut(issue)
                       : field == PileTables.PileCount ? CountedFromPiles(data)
                       : "The value is not used.") + correct;
                return;
            }
            detail = "It must be " + range + "." + correct;
            if (data.Text(Used) == Unused)
            {
                // The height in the cap alone (#2416).
                title = header + typed + "; it is not used.";
                detail = RebarXTables.HeaderOf(table, PileTables.SpiralIntoCap) + " is off. " + detail;
                return;
            }
            if (data.Text(Used) == Blank)
            {
                title = header + typed + "; " + NoneOf(field) + " is used, as for a blank cell.";
                return;
            }
            double used = data.Number(Used);
            title = header + typed + "; " + (used == value ? "it is used as typed." : With(used, unit) + " is used.");
        }

        /// <summary>
        /// V-01 on a cell the table itself finds wrong, in the words of both (#334): what is wrong with the cell, then what RebarX
        /// does without it, and where to put it right. False where the issue's data does not read.
        /// </summary>
        /// <param name="issue">The core's V-01, or its V-04 on a Type left blank.</param>
        /// <param name="problem">The table's own problem on the same cell.</param>
        /// <param name="line">The line the core's words say (<see cref="Value"/>).</param>
        /// <param name="title">The cause and the effect.</param>
        /// <param name="detail">Where to put it right.</param>
        internal static bool OfCell(Issue issue, TableProblem problem, string line, out string title, out string detail)
        {
            var data = new IssueWords.Reader(issue);
            bool type = issue.RuleId == PileRules.UnknownType;
            string table = issue.Cells[0].Table, field = type ? PileTables.Type : data.Text("field");
            bool key = problem.Kind == TableProblemKind.MissingKey, blank = key || problem.Kind == TableProblemKind.MissingValue;
            // "Key" is not a word the user types (#1897).
            string cause = key ? problem.Header + " is empty" : Cause(problem);
            string where = (blank ? "Type it in " : "Correct it in ") + RebarXTables.Words(table) + ".";
            detail = where;
            if (type) title = cause + ", so the " + (data.Has("pile") ? "pile" : "zone") + " is left out.";
            else if (data.Has(Used))
            {
                string used = RebarXTables.IsOption(table, field) ? RebarXTables.ChoiceText(table, field, data.Number(Used))
                              : data.Text(Used) == Blank ? NoneOf(field) : With(data.Number(Used), RebarXTables.Spec(table, field).Unit);
                title = cause + "; " + used + " is used.";
            }
            else if (issue.Blocks.Count > 0)
            {
                // Nothing takes the place of a size of the pile, so the type has no drawing at all.
                bool size = table == PileTables.Types && (field == PileTables.Diameter || field == PileTables.CageLength);
                string effect = size ? data.Text("type") + " isn't drawn." : LeftOut(issue);
                foreach (string first in new[] { "The ", "Every " })
                    if (effect.StartsWith(first, StringComparison.Ordinal)) effect = char.ToLowerInvariant(effect[0]) + effect.Substring(1);
                title = cause + ", so " + effect;
            }
            else
            {
                title = cause + ".";
                // A type that Piles names keeps its totals, whatever is typed for its count, so what is lost is told with its condition.
                if (field == PileTables.PileCount) detail = CountedFromPiles(data) + Correct(table, field);
                else if (!blank && line != null) detail = line;
            }
            return !data.Failed;
        }

        // The table's own words on a cell, its column's name with no quotes and no full stop.
        private static string Cause(TableProblem problem)
        {
            string cause = problem.Message.TrimEnd('.'), quoted = "'" + problem.Header + "'";
            return cause.StartsWith(quoted, StringComparison.Ordinal) ? problem.Header + cause.Substring(quoted.Length) : cause;
        }

        /// <summary>The column's warning with the rejected text, kept to one line as in the table.</summary>
        internal static (string Title, string Detail) ProjectionText(string text)
        {
            string entry = text.Replace('\r', ' ').Replace('\n', ' ');
            if (entry.Length > 40) entry = entry.Substring(0, char.IsHighSurrogate(entry[39]) ? 39 : 40) + "...";
            return ("Bar projection needs a number. The text '" + entry + "' gives no projection (0 mm).",
                    "Only an empty cell takes the development length. Enter a number in Bar projection and choose d or mm in Bar projection unit in Settings.");
        }

        /// <summary>A Legal owner that is none of the parties' roles: the sheets' cell is left empty, never the contractor's (#1557).</summary>
        internal static (string Title, string Detail) LegalOwner(TableProblem problem)
            => (Cause(problem) + "; the sheets print no legal owner.",
                "Choose one of the parties in Settings, or leave it empty for the contractor.");

        /// <summary>
        /// A Settings cell that may be blank and holds no number (#1661), which RebarX reads as blank: what is wrong with it, what
        /// is used, and why. False for a column that a blank does not leave to RebarX.
        /// </summary>
        /// <param name="problem">The table's own problem on the cell.</param>
        /// <param name="field">The column, as the core names it.</param>
        /// <param name="settings">The settings as read, whose grades give a blank lap.</param>
        /// <param name="title">The cause and the effect.</param>
        /// <param name="detail">Why, and where to put it right.</param>
        internal static bool OfUnread(TableProblem problem, string field, PilePreferences settings, out string title, out string detail)
        {
            string effect, why = "It is what a blank cell takes.";
            string Used(double value) => With(value, RebarXTables.Spec(PileTables.Settings, field).Unit) + " is used";
            string Lap(BarRole role, double bar) => With(Math.Round(new LapGrades(settings.SteelGrade, settings.ConcreteGrade).LapInBars(role, bar), 2), "d");
            switch (field)
            {
                case PileTables.LapLongitudinal:
                case PileTables.LapSpiral:
                    BarRole role = field == PileTables.LapSpiral ? BarRole.Spiral : BarRole.Longitudinal;
                    string small = Lap(role, PilePreferences.LargeBarFrom - 1), large = Lap(role, PilePreferences.LargeBarFrom);
                    effect = NoneOf(field) + " is used";
                    why = "A blank cell takes " + (small == large ? small : small + " to 19 mm, " + large + " from 20 mm") + ".";
                    break;
                // Not the code's (RebarXSettings.LapSource), so its number is given.
                case PileTables.LapRing: effect = Lap(BarRole.Ring, PilePreferences.LargeBarFrom) + " is used"; break;
                // An error alone: text has the column's own warning. It is read as 0, and not as a blank.
                case PileTables.Projection:
                    effect = "no projection (0 mm) is used";
                    why = "Only an empty cell takes the development length.";
                    break;
                case PileTables.Embedment:
                case PileTables.MaxAggregateSize:
                case PileTables.MaxLiftedCageLength: effect = NoneOf(field) + " is used"; break;
                case PileTables.SpiralIntoCapLength:
                    effect = settings.SpiralIntoCap ? NoneOf(field) + " is used" : "it is not used";
                    if (!settings.SpiralIntoCap) why = RebarXTables.HeaderOf(PileTables.Settings, PileTables.SpiralIntoCap) + " is off.";
                    break;
                // Nothing takes its place. Where a type takes it, the core tells of it.
                case PileTables.Cover:
                    effect = "it is not used";
                    why = "No pile type takes it now; one with no " + RebarXTables.HeaderOf(PileTables.Settings, field) + " of its own would be left out.";
                    break;
                case PileTables.BottomCover:
                    effect = "a pile type with none of its own takes " + With(PilePreferences.DefaultBottomCover, RebarXTables.Millimetres);
                    break;
                // Read only with Typed length, where the core tells of it.
                case PileTables.BarsPastZoneChangeLength:
                    effect = "it is not used";
                    why = RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarsPastZoneChange) + " is not "
                          + RebarXTables.ChoiceText(PileTables.Settings, PileTables.BarsPastZoneChange, (int)BarsPastZoneChange.TypedLength) + ".";
                    break;
                case PileTables.CslTubeDiameter: effect = Used(CslTubes.DefaultTubeDiameter); break;
                case PileTables.CslAboveCutOff: effect = Used(CslTubes.DefaultAboveCutOff); break;
                case PileTables.SpacerFewest: effect = Used(Spacers.DefaultFewestPerLevel); break;
                case PileTables.SpacerSpacing: effect = Used(Spacers.DefaultLevelSpacing); break;
                case PileTables.OverCasting: effect = Used(PileLevels.DefaultOverCasting); break;
                case PileTables.PositionTolerance: effect = Used(PilePreferences.DefaultPositionTolerance); break;
                case PileTables.VerticalityTolerance:
                    effect = "1:" + Number(PilePreferences.DefaultVerticalityTolerance) + " is used"; break;
                default:
                    title = detail = null;
                    return false;
            }
            title = Cause(problem) + "; " + effect + ".";
            detail = why + " Correct it in " + RebarXTables.Words(PileTables.Settings) + ".";
            return true;
        }

        private static string CountedFromPiles(IssueWords.Reader data)
            => data.Text("type") + " takes its number of piles from Piles; if no pile names it, it has no totals.";

        // What is used where a refused value leaves its cell as a blank one.
        private static string NoneOf(string field)
            => field == PileTables.LapLongitudinal || field == PileTables.LapSpiral || field == PileTables.LapRing ? "the code's lap"
             : field == PileTables.SpiralIntoCapLength ? "the default height"
             : field == PileTables.RaiseLapBy ? "Settings"
             : field == PileTables.MaxLiftedCageLength ? "the stock length" : "none";

        // V-01 on where a zone starts or ends, which no table holds: both come from the Lengths, its own and those above it.
        private static void ZonePlace(Issue issue, IssueWords.Reader data, string field, double value, out string title, out string detail)
        {
            string length = RebarXTables.HeaderOf(issue.Cells[0].Table, RebarXTables.Length);
            double least = data.Number("min");
            bool starts = field == PileTables.From;
            detail = Sentences(LeftOut(issue), "Correct " + Cell(issue.Cells[0].Table, RebarXTables.Length) + ".");
            if (double.IsNaN(value) || double.IsInfinity(value))
                title = "Where the zone " + (starts ? "starts" : "ends") + " is not known: its " + length + ", or one above it, is blank or not a number.";
            else if (value <= least)
                title = starts ? "The zone starts above the top of the cage: a " + length + " above it is less than 0."
                               : length + " is " + With(value - least, RebarXTables.Millimetres) + "; it must be more than 0.";
            else
                title = "The zone " + (starts ? "starts" : "ends") + " at " + With(value, RebarXTables.Millimetres) + ", past the longest cage, "
                        + With(data.Number("max"), RebarXTables.Millimetres) + ".";
        }

        /// <summary>
        /// What an issue leaves out, "P1's main bars and rings are left out.", by the outputs it names (<see cref="Issue.Blocks"/>):
        /// types that lose the same bars are named together. Null where it names none.
        /// </summary>
        private static string LeftOut(Issue issue)
        {
            var said = new List<string>();
            if (issue.Blocks.Any(k => k.Kind == OutputKind.KeyPlan)) said.Add("The key plan is left out.");
            var alike = issue.Blocks.Where(k => Bars.ContainsKey(k.Kind)).GroupBy(k => k.Subject ?? "", PileMarks.Comparer)
                             .Select(type => new { type.Key, Kinds = type.Select(k => k.Kind).Distinct().OrderBy(k => k).ToArray() })
                             .GroupBy(type => string.Join("|", type.Kinds));
            foreach (var group in alike)
            {
                OutputKind[] kinds = group.First().Kinds;
                string whose = group.First().Key.Length == 0 ? "Every type" : IssueWords.And(group.Select(type => type.Key).ToArray());
                string bars = kinds.Length == Bars.Count ? "bars" : IssueWords.And(kinds.Select(k => Bars[k]).ToArray());
                said.Add(whose + "'s " + bars + (bars == Bars[OutputKind.SpiralBars] ? " is" : " are") + " left out.");
            }
            return said.Count == 0 ? null : string.Join(" ", said);
        }

        /// <summary>Keep the lengths supplied for each role, even when they disagree with the cage (#1839).</summary>
        internal static string ZoneDifference(IssueWords.Reader data, double total, double cage, params string[] roles)
        {
            string distance = Number(Math.Abs(total - cage)) + " mm";
            string where = total > cage ? " past" : " short of";
            string toe = data.Has("pastToe") ? " The bars extend " + data.Mm("pastToe") + " mm past the toe of the shortest pile." : "";
            return "RebarX kept the zone lengths as entered, ending " + distance + where + " the cage bottom." + toe
                   + " Either length could be wrong. Check " + Cell(PileTables.Types, PileTables.CageLength) + " and "
                   + RebarXTables.Length + " in " + IssueWords.And(roles.Select(role => RebarXTables.Words(ZonesOf(role))).ToArray()) + ".";
        }

        /// <summary>Its title, in mm as the tables are typed: the zones of each kind named reach the same total.</summary>
        internal static string PastTitle(string type, IReadOnlyList<string> roles, double total, double cage) =>
            type + "'s " + IssueWords.And(roles.ToArray()) + " zones add up to " + Number(total) + " mm, but its cage is " + Number(cage) + " mm long.";

        private static string Sentences(params string[] said) => string.Join(" ", said.Where(one => !string.IsNullOrEmpty(one)));

        // The core's name of a bar type, "longitudinal", "spiral" or "ring", in these words.
        private static string Zones(string role) => (role == "longitudinal" ? "main bar" : role) + " zones";

        private static string Lap(string role) => (role == "longitudinal" ? "main bar" : role) + " lap";

        // The range a value must be in: "more than 0 and at most 10,000 mm", "0 to 500 mm", "a whole number from 1 to 1,000".
        private static string Range(IssueWords.Reader data, string unit)
        {
            string min = Number(data.Number("min")), max = With(data.Number("max"), unit);
            string whole = data.Has("whole") ? "a whole number " : "";
            return whole + (data.Has("above") ? "more than " + min + " and at most " + max : (whole.Length > 0 ? "from " : "") + min + " to " + max);
        }

        // A value with its unit, a lap in bar diameters as the sheets write it, 60d.
        private static string With(double value, string unit) => Number(value) + (unit == null ? "" : unit == "d" ? unit : " " + unit);

        // A number as typed, to six decimals, with the minus sign (U+2212) where it is negative.
        private static string Number(double value)
        {
            string text = value.ToString("#,0.######", CultureInfo.InvariantCulture);
            return text[0] == '-' ? Minus + text.Substring(1) : text;
        }
    }
}
