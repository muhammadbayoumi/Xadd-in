using System;
using System.Globalization;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The words of D-01 to D-08 (#1522): what is wrong, that the bars are made as typed, the clause that asks for it, and the
    /// cell to correct. The clause is named and never quoted.
    /// </summary>
    internal static class DetailingWords
    {
        // §13.4.4.1: what the pile's own clause holds for. RebarX does not know the load.
        private const string Where = " where the pile takes uplift or bending";

        /// <summary>The issue's title and line; false for a rule that is not one of these.</summary>
        internal static bool TryWord(Issue issue, IssueWords.Reader data, out string title, out string detail)
        {
            title = null;
            detail = null;
            if (!data.Has("clause")) return false;      // every D rule names one, and no other rule does
            string type = data.Text("type"), clause = data.Text("reference") + ", " + data.Text("clause");
            switch (issue.RuleId)
            {
                case PileRules.DetailingBarCount:
                {
                    double count = data.Number("value");
                    title = type + " has " + Number(count) + (count == 1 ? " main bar" : " main bars") + ", under the least, " + Number(data.Number("limit")) + ".";
                    detail = "They are made as typed. " + clause + " ask for this many" + Where + "."
                             + (data.Text("small") == "true" ? " A lightly loaded pile this narrow may have a single centre bar (13.4.4.1.2)." : "")
                             + Correct(PileTables.Longitudinal, PileTables.Count);
                    return true;
                }
                case PileRules.DetailingLeastSteel:
                    title = type + "'s main bars are " + Percent(data.Number("value"), data.Number("limit")) + " of the pile's area, under the least, "
                            + Percent(data.Number("limit"), 0) + ".";
                    detail = "They are made as typed. " + clause + " asks for this much" + Where + ", unless the design has a third more strength than it needs and little bending. Correct "
                             + RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.Count) + " or "
                             + FindingWords.Cell(PileTables.Longitudinal, PileTables.Bar) + ".";
                    return true;
                case PileRules.DetailingTopLength:
                    title = type + "'s main bars go down " + data.Mm("value") + " mm, short of " + data.Mm("limit") + " mm.";
                    detail = "They are made as typed. " + clause + (data.Text("whole") == "true"
                                 ? " asks for them over the whole of a pile this short" + Where + "."
                                 : " asks for them over the top 3 m or 3 pile diameters" + Where + "; RebarX takes the larger.")
                             + " Correct " + FindingWords.Cell(PileTables.Types, PileTables.CageLength) + " and "
                             + FindingWords.Cell(PileTables.Longitudinal, RebarXTables.Length) + ".";
                    return true;
                case PileRules.DetailingTieSize:
                    title = type + "'s spiral is " + (data.Number("value") == 8 ? "an " : "a ") + Number(data.Number("value")) + " mm bar, under the smallest, " + Number(data.Number("limit")) + " mm.";
                    detail = "It is made as typed. " + clause + " asks for this size"
                             + (data.Text("large") == "true" ? " round main bars that are large or bundled. The pile's own clause, 13.4.4.1.1(e), asks for 10 mm." : Where + ".") + Correct(PileTables.Spiral, PileTables.Bar);
                    return true;
                case PileRules.DetailingEndTurns:
                    title = type + "'s spiral has no extra turns at its ends.";
                    detail = "It is made so, as Settings says. " + clause + " asks for " + Number(data.Number("limit"))
                             + " extra turn at each end" + Where + "." + Correct(PileTables.Settings, PileTables.SpiralEndTurns);
                    return true;
                case PileRules.DetailingTieLap:
                    title = type + "'s spiral lap is " + Whole(Math.Floor(data.Number("value") + 1e-6)) + " mm on " + Number(data.Number("bar"))
                            + " mm bars, under the least, " + Whole(Math.Ceiling(data.Number("limit") - 1e-6)) + " mm.";
                    detail = "It is made as typed. " + clause + " ask for this lap, where the ends are neither hooked nor welded, with steel of " + Number(data.Number("steelMpa")) + " MPa and concrete of "
                             + Number(data.Number("concreteMpa")) + " MPa. Correct " + FindingWords.Cell(PileTables.Settings, PileTables.LapSpiral)
                             + ", or leave it blank for RebarX to work out.";
                    return true;
                case PileRules.DetailingCover:
                    title = type + "'s cover is " + Number(data.Number("value")) + " mm, under the least, " + Number(data.Number("limit")) + " mm.";
                    detail = "The cage is made to the cover typed. " + clause + " asks for this much where the concrete is cast against the ground."
                             + (data.Number("value") >= 40 ? " Inside a permanent casing, a steel pipe or a stable rock socket, 40 mm is enough." : "")
                             + Correct(data.Text("own") == "true" ? PileTables.Types : PileTables.Settings, PileTables.Cover);
                    return true;
                case PileRules.DetailingPitch:
                    title = type + "'s spiral pitch is " + Number(data.Number("value")) + " mm, over the most, " + Number(data.Number("limit")) + " mm.";
                    detail = "It is made as typed. The main bars there are " + Percent(data.Number("steel"), 0.01)
                             + " of the pile's area. Over 1 %, " + clause + " ask for this pitch where the design needs the main bars in compression."
                             + Correct(PileTables.Spiral, PileTables.Pitch);
                    return true;
                default:
                    return false;
            }
        }

        private static string Correct(string table, string column) => " Correct " + FindingWords.Cell(table, column) + ".";

        private static string Number(double value) => value.ToString("#,0.######", CultureInfo.InvariantCulture);

        private static string Whole(double value) => value.ToString("#,0", CultureInfo.InvariantCulture);

        // Two decimals, to the nearest; away from the limit where that would read as the limit itself.
        private static string Percent(double share, double limit)
        {
            double hundredths = share * 10000, shown = Math.Round(hundredths, MidpointRounding.AwayFromZero), bound = Math.Round(limit * 10000);
            if (shown == bound) shown = share < limit ? Math.Floor(hundredths) : Math.Ceiling(hundredths);
            return (shown / 100).ToString("0.00", CultureInfo.InvariantCulture) + " %";
        }
    }
}
