using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.results
{
    /// <summary>
    /// The words of the findings on Piles, on Pile caps and on bundles that change from zone to zone (#1851), by the owner's
    /// rule that the user sees the reason of every warning, change or omission (#1839 -7995607848): the title says what is wrong,
    /// with the values typed; the line under it, what RebarX does and which cell to correct. The words are the session's own.
    /// </summary>
    internal static class PileWords
    {
        // The most kinds of length or thickness a title lists; the rest are counted.
        private const int MostKinds = 4;

        // The most piles named of each kind; the rest are counted, as KeyFaults counts rows.
        private const int MostNames = 5;

        /// <summary>The issue's title and line; false for a rule with no words here.</summary>
        internal static bool TryWord(Issue issue, IssueWords.Reader data, PileProject project, Func<string, bool> drawn, out string title, out string detail)
        {
            title = null;
            detail = null;
            switch (issue.RuleId)
            {
                case PileRules.PileMarkRepeated:
                    title = "Pile " + data.Text("pile") + " is on " + data.Text("count") + " rows of Piles.";
                    detail = (OfTypesHeld(project, issue) ? "Each row is counted as a pile of its own. " : "") + "Correct Pile in Piles, or delete the extra rows.";
                    return true;
                case PileRules.PileWithoutMark:
                {
                    string type = data.Text("type");
                    title = type.Length == 0 ? "A row of Piles has no Pile name." : "A pile of type " + type + " has no name.";
                    detail = (Holds(project, type) ? "A pile with no name is still counted, but the key plan can't name it. " : "") + "Correct Pile in Piles.";
                    return true;
                }
                case PileRules.TypeWithoutPiles:
                    title = data.Text("type") + " has no piles.";
                    detail = "Its bars are listed for one pile, and its totals are zero. Correct Pile count in Pile types, or add its piles to Piles.";
                    return true;
                case PileRules.PileCountDiffers:
                {
                    int piles = data.Count("count"), placed = data.Count("coordinates");
                    title = data.Text("type") + " has " + Of(piles, "pile") + ", but " + (placed < piles ? "only " : "") + Whole(placed)
                            + (placed == 1 ? " has" : " have") + " an Easting and a Northing.";
                    var missing = project?.Piles.Where(p => !p.HasCoordinates &&
                        PileMarks.Comparer.Equals(PileMarks.Normalize(p.Type ?? ""), data.Text("type"))).ToList();
                    string who = missing == null || missing.Count == 0 ? "A pile without both" :
                        string.Join(", ", missing.Take(3).Select(p => string.IsNullOrWhiteSpace(p.Mark) ? "an unnamed pile" : p.Mark))
                        + (missing.Count > 3 ? " and " + Whole(missing.Count - 3) + " more" : "");
                    detail = who + (missing?.Count > 1 ? " are" : " is") +
                        " counted, but left off the key plan and the pile layout plan. Correct Easting and Northing in Piles.";
                    return true;
                }
                case PileRules.LevelsDoNotHoldCage:
                    Levels(issue, data, project, drawn, out title, out detail);
                    return true;
                case PileRules.TypedCountDiffers:
                    title = data.Text("type") + "'s Pile count is " + Whole(data.Count("count")) + ", but Piles has "
                            + Of(data.Count("piles"), "pile") + " of that type.";
                    detail = "The bar schedule counts the ones in Piles. Correct Pile count in Pile types or leave it blank, or correct Type in Piles.";
                    return true;
                case PileRules.CountedAsTyped:
                    title = data.Text("type") + " is counted from its typed Pile count, " + Whole(data.Count("count")) + ".";
                    detail = "No pile in Piles is of type " + data.Text("type") + ".";
                    return true;
                case PileRules.MissingPileLevels:
                {
                    string type = data.Text("type");
                    int count = data.Count("count"), cutOffs = data.Count("cutOffs"), toes = data.Count("toes");
                    string fields = cutOffs == 0 ? "Toe" : toes == 0 ? "Cut-off" : "Cut-off or Toe";
                    IReadOnlyList<string> named = RowNames(project, issue);
                    string of = Whole(count) + " of " + type + "'s " + Whole(data.Count("piles")) + " piles";
                    title = count == data.Count("piles") && (cutOffs == 0 || toes == 0) ? "No pile of " + type + " has a " + fields + " level."
                        : of + (named == null ? "" : ", " + Named(named, 0, count) + ",") + (count == 1 ? " has no " : " have no ") + fields + " level.";
                    // What the elevation sheet shows in their place: PileBottom.Left draws the bottom cover or, with none, nothing; ElevationScene.Level
                    // gives depths where the piles share no cut-off.
                    detail = "The elevation sheet writes a toe and draws the shaft below the cage only where every pile of a type has both levels. For " + type
                             + " it draws no more than the bottom cover there." + (cutOffs > 0 ? " Its other levels are given as depths below cut-off." : "")
                             + " Enter " + fields + " in Piles.";
                    return true;
                }
                case PileRules.PileLengthsDiffer:
                    title = data.Text("type") + "'s piles are not all one length: " + Kinds(data, "lengths", "length", Names(project, issue, 2)) + ".";
                    detail = "They all get the same cage. Correct Cut-off or Toe in Piles, or give each length a pile type of its own.";
                    return true;
                case PileRules.CapWithoutName:
                    title = "A row of Pile caps has no Cap name.";
                    detail = "A row with no name is left out, as no pile can name it. Correct Cap in Pile caps.";
                    return true;
                case PileRules.CapNameRepeated:
                    title = "Cap " + data.Text("cap") + " is on " + data.Text("count") + " rows of Pile caps.";
                    detail = (FirstThicknessHolds(project, data.Text("cap")) ? "The first row's Thickness is used. "
                                                                             : "Only the first row counts, and its Thickness can't be used. ")
                             + "Correct Cap in Pile caps, or delete the extra rows.";
                    return true;
                case PileRules.UnknownCap:
                {
                    string pile = data.Text("pile");
                    title = (pile.Length == 0 ? "A pile with no name" : "Pile " + pile) + " names cap " + data.Text("cap")
                            + ", which Pile caps does not hold.";
                    detail = (OfTypesHeld(project, issue) ? "It is taken as a pile with no cap. " : "") + "Correct Cap in Piles, or add the cap to Pile caps.";
                    return true;
                }
                case PileRules.CapThicknessesDiffer:
                {
                    title = data.Text("type") + "'s piles stand under caps of different thickness: " + Kinds(data, "thicknesses", "thickness", Names(project, issue, 1), "under ") + ".";
                    List<KeyValuePair<double, int>> kinds = Read(data, "thicknesses", "thickness");
                    int most = kinds.Count == 0 ? 0 : kinds.Max(k => k.Value);
                    List<KeyValuePair<double, int>> common = kinds.Where(k => k.Value == most).ToList();
                    detail = (!drawn(data.Text("type")) ? "" : common.Count == 1 ? "The drawings show " + Texts(kinds)[kinds.IndexOf(common[0])] + " mm, the thickness most of them have. "
                                               : "The drawings show " + data.Mm("drawn") + " mm, the thickness that comes first in Piles. ")
                             + "Correct Cap in Piles, or give each thickness a pile type of its own.";
                    return true;
                }
                case PileRules.CapTies:
                    switch (data.Text("problem"))
                    {
                        case "past":
                            title = data.Text("type") + "'s requested cap steel extends past the main bars.";
                            detail = "The main bars project " + data.Mm("above") + " mm above cut-off, and nothing holds a spiral or ring above them. "
                                     + "The spiral and rings start " + data.Mm("used") + " mm above cut-off instead of " + data.Mm("length") + " mm. "
                                     + "Shorten " + FindingWords.Cell(PileTables.Settings, PileTables.SpiralIntoCapLength) + ", or leave it blank.";
                            return true;
                        case "room":
                            title = data.Text("type") + "'s main bars leave no room for cap steel.";
                            detail = "No spiral or rings are made in the cap. The bars project " + data.Mm("above")
                                     + " mm above cut-off and must project more than " + data.Mm("first") + " mm. "
                                     + "Correct " + FindingWords.Cell(PileTables.Settings, PileTables.Projection)
                                     + ", or the main bars where an error stops them.";
                            return true;
                        case "zone":
                            title = data.Text("type") + " has no working spiral zone at the pile head.";
                            detail = "No spiral is made in the cap. The first zone must make turns and start within "
                                     + data.Mm("first") + " mm of cut-off. Rings can still continue into the cap. "
                                     + "Correct " + data.Text("type") + "'s rows in " + RebarXTables.Words(PileTables.Spiral) + ".";
                            return true;
                        default:
                            return false;
                    }
                case PileRules.BarsPassCap:
                    PastCap(data, out title, out detail);
                    return true;
                case PileRules.BundleChange:
                    Bundles(data, out title, out detail);
                    return true;
                case PileRules.RingGapsDiffer:
                {
                    bool even = data.Text("option") == nameof(RingDistribution.EvenWithBothEnds);
                    int count = data.Count("zones");
                    var gaps = new List<string>();
                    for (int i = 1; i <= count; i++)
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        double gap = data.Number("used" + n);
                        string used = even ? Math.Round(gap).ToString("#,0", CultureInfo.InvariantCulture) : data.Typed("used" + n);
                        if (used == data.Typed("spacing" + n)) used = data.Typed("used" + n);
                        gaps.Add(used + " mm apart " + SpiralRange(data, n)
                                 + (count == 1 ? ". You entered " : " instead of ") + data.Typed("spacing" + n) + " mm");
                    }
                    title = data.Text("type") + "'s rings are " + IssueWords.And(gaps) + ".";
                    detail = even ? "Settings spreads them evenly, with a ring at both ends of the zone. Choose From top to keep "
                                    + (count == 1 ? data.Typed("spacing1") + " mm." : "the spacings you entered.")
                                  : count == 1 ? "The zone has room for one gap only. In Cage, lengthen the zone until " + data.Typed("spacing1") + " mm fits, or enter a Spacing of " + data.Typed("used1") + " mm or less."
                                  : "Each zone has room for one gap only. In Cage, lengthen each zone until its Spacing fits, or enter a Spacing no larger than its gap.";
                    return true;
                }
                case PileRules.LastRingGapDiffers:
                {
                    int count = data.Count("zones");
                    var gaps = new List<string>();
                    for (int i = 1; i <= count; i++)
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        string typed = data.Typed("spacing" + n) + " mm", zone = " in the zone " + SpiralRange(data, n);
                        gaps.Add(data.Typed("used" + n) + " mm" + (count == 1 ? zone + ". You entered " + typed : " instead of " + typed + zone));
                    }
                    title = data.Text("type") + "'s last ring gap is " + IssueWords.And(gaps) + ".";
                    detail = "The room left at the end of " + (count == 1 ? "the" : "each")
                             + " zone is less than one spacing, so its last gap is shorter. No ring is missing.";
                    return true;
                }
                case PileRules.ShortSizeLap:
                {
                    int count = data.Count("count");
                    title = "At " + data.Typed("to") + " mm in " + data.Text("type") + ", " + Of(count, "bar line")
                            + (count == 1 ? " has" : " have") + " a short lap. The shortest lap is " + data.Typed("used")
                            + " mm instead of " + data.Typed("lap") + " mm.";
                    string reason = data.Text("reason");
                    detail = (reason == "head" ? "RebarX gave the lower bars their full projection. The upper zone is too short for the full lap."
                            : reason == "cutOff" ? "RebarX started the lower bars at cut-off. The upper zone is too short for the full lap."
                            : reason == "toe" ? "RebarX stopped the bars at the bottom of the cage. The lower zone is too short for the full lap."
                            : "RebarX kept both changes of bar size. The " + (reason == "upper" ? "upper" : "lower")
                              + " bars are too short for the full lap.")
                            + " Check " + FindingWords.Cell(PileTables.Longitudinal, RebarXTables.Length) + ".";
                    return true;
                }
                case PileRules.BarsOutsideZone:
                {
                    string problem = data.Text("problem");
                    bool added = problem == "added", lap = problem.StartsWith("lap", StringComparison.Ordinal);
                    bool start = added || problem == "lapAbove";
                    int count = data.Count("zones");
                    var ends = new List<string>();
                    for (int i = 1; i <= count; i++)
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        int bars = data.Count("count" + n);
                        double at = data.Number("used" + n);
                        ends.Add(Of(bars, added ? "added bar" : "bar") + (lap ? " of " + data.Typed("bar" + n) + " mm" : "")
                                 + (start ? " start" : " stop") + (bars == 1 ? "s" : "")
                                 + (at < 0 ? " " + IssueWords.Reader.Typed(-at) + " mm above cut-off" : " at " + data.Typed("used" + n) + " mm")
                                 + (count == 1 ? ". You entered " : " instead of ") + data.Typed("typed" + n) + " mm");
                    }
                    title = data.Text("type") + "'s " + IssueWords.And(ends) + ".";
                    string option = lap ? null : data.Text("option");
                    bool single = count == 1 && data.Count("count1") == 1;
                    string these = single ? "this bar" : "these bars", them = single ? "it" : "them";
                    if (lap && count == 1)
                    {
                        double steel = Math.Abs(data.Number("change1") - data.Number("typed1"));
                        detail = "The lap past the change of bar size at " + data.Typed("change1") + " mm needs " + data.Typed("lap1")
                                 + " mm, but you entered " + these + " for only " + IssueWords.Reader.Typed(steel) + " mm there. Make that length at least "
                                 + data.Typed("lap1") + " mm, or enter a shorter lap.";
                    }
                    else if (lap)
                        detail = "Each laps past a change of bar size, further than the length you entered these bars for there. "
                                 + "Make those lengths at least one lap, or enter a shorter lap.";
                    else
                        detail = added ? "Settings starts added bars " + (option == nameof(AddedBarsStart.OneLapAbove)
                                             ? "one lap above their zone." : "at the start of the lower cage.")
                                         + " Choose At zone top to start " + them + " where you entered."
                                       : "Settings extends " + these + " " + (option == nameof(BarsPastZoneChange.OneLap) ? "one lap" : "by the typed length")
                                         + " past " + (single ? "its" : "their") + " zone. Choose None for " + RebarXTables.HeaderOf(PileTables.Settings, PileTables.BarsPastZoneChange)
                                         + " to stop " + them + " at the zone's end.";
                    return true;
                }
                case PileRules.LapNotRaised:
                {
                    string used = data.Typed("used"), name = RebarXTables.HeaderOf(PileTables.Longitudinal, PileTables.RaiseLapBy), why = data.Text("reason");
                    string at = data.Typed("to") + " mm";
                    if (why == "size" || why == "above")
                    {
                        title = data.Text("type") + "'s lap at " + at + " is not raised. You entered " + data.Typed("typed") + " mm.";
                        detail = why == "size" ? "The bars do not change size at the end of this zone. Clear " + name
                                                 + ", or enter it on the zone whose bars change size at its end."
                                               : "Settings runs the lower bars up past the change of bar size, so the lap is already above it. Clear " + name + ".";
                        return true;
                    }
                    bool raised = data.Number("used") > 0;
                    title = data.Text("type") + "'s lap at " + at + (raised ? " is raised by " + used + " mm" : " is not raised")
                            + ". You entered " + data.Typed("typed") + " mm.";
                    detail = (why == "lap" ? "A lap can rise by its whole length at most."
                              : why == "lapAbove" ? "A higher lap would shorten the lap above it, at " + data.Typed("change") + " mm."
                                           : "The bars it joins start " + used + " mm above the change of bar size, so the lap cannot start higher.")
                             + (raised ? " Enter " + used + " or less in " + name + ", in " + RebarXTables.Words(PileTables.Longitudinal) + "."
                                       : " Clear " + name + ".");
                    return true;
                }
                case PileRules.RingLapRounded:
                {
                    int count = data.Count("sizes");
                    double lap = data.Number("lap");
                    // The next multiple of 5 is kept as typed for every bar whose size is a whole number of mm.
                    bool even = lap % 5 == 0;
                    var laps = new List<string>();
                    for (int i = 1; i <= count; i++)
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        even |= data.Number("bar" + n) % 1 != 0;
                        laps.Add(data.Mm("used" + n) + " mm for " + data.Typed("bar" + n) + " mm bars"
                                 + (count == 1 ? ". You entered " + data.Typed("lap") + " bar diameters, " : " instead of ")
                                 + data.Typed("typed" + n) + " mm");
                    }
                    title = "The ring lap is " + IssueWords.And(laps) + "." + (count == 1 ? "" : " You entered " + data.Typed("lap") + " bar diameters.");
                    detail = "Dimensions go up to a multiple of " + data.Mm("step") + " mm because "
                             + RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode)
                             + " is ticked in Settings. " + (even ? "Untick that box to keep what you entered."
                                 : "Enter a multiple of 5 bar diameters, such as "
                                   + (5 * Math.Ceiling(lap / 5)).ToString(CultureInfo.InvariantCulture) + ", or untick that box.");
                    return true;
                }
                case PileRules.SpiralPitchRounded:
                {
                    int count = data.Count("zones");
                    var pitches = new List<string>();
                    for (int i = 1; i <= count; i++)
                    {
                        string n = i.ToString(CultureInfo.InvariantCulture);
                        pitches.Add(data.Mm("used" + n) + " mm " + SpiralRange(data, n)
                                    + (count == 1 ? ". You entered " : " instead of ") + data.Typed("pitch" + n) + " mm");
                    }
                    title = data.Text("type") + "'s spiral is wound at " + IssueWords.And(pitches) + ".";
                    string step = "a multiple of " + data.Mm("step") + " mm";
                    detail = "Dimensions go down to " + step + " because " + RebarXTables.HeaderOf(PileTables.Settings, PileTables.RoundAsCode)
                             + " is ticked in " + RebarXTables.Words(PileTables.Settings) + ". Enter a "
                             + RebarXTables.HeaderOf(PileTables.Spiral, PileTables.Pitch) + " that is " + step + ", or untick that box to keep "
                             + (count == 1 ? data.Typed("pitch1") + " mm." : "the pitches you entered.");
                    return true;
                }
                case PileRules.EmptySpiralZone:
                {
                    int count = data.Count("zones");
                    bool one = count == 1, head = data.Text("problem") == "head";
                    var ranges = Enumerable.Range(1, count).Select(i => SpiralRange(data, i.ToString(CultureInfo.InvariantCulture))).ToList();
                    title = data.Text("type") + (one ? "'s spiral zone " : "'s spiral zones ") + IssueWords.And(ranges)
                            + (one ? " has no turn of its own." : " have no turns of their own.");
                    detail = (head ? (one ? "It ends" : "They end") + " before the first turn's level, " + data.Mm("first") + " mm down."
                                   : "No turn fits below " + data.Mm("first") + " mm, the lowest a turn may stand, 75 mm above the pile's toe.")
                             + " The other zones' spiral is made. Correct "
                             + (head ? FindingWords.Cell(PileTables.Spiral, RebarXTables.Length) + "."
                                     : "the " + RebarXTables.HeaderOf(PileTables.Spiral, RebarXTables.Length) + " of the zones above "
                                       + (one ? "it" : "them") + " in " + RebarXTables.Words(PileTables.Spiral)
                                       + (one ? ", so that it starts higher." : ", so that they start higher."));
                    return true;
                }
                case PileRules.EmptyRingZone:
                    title = data.Text("type") + "'s ring zone from " + data.Mm("from") + " to " + data.Mm("to") + " mm has no ring of its own.";
                    detail = (data.Text("problem") == "toe" ? "No ring of its own fits above " + data.Mm("first") + " mm, the lowest a ring may stand, 75 mm above the pile's toe."
                              : data.Text("problem") == "head"
                                 ? "It ends before the first ring's level, " + data.Mm("first") + " mm down."
                                 : "The zone above already has a ring at " + data.Mm("first") + " mm, and the next one, " + data.Mm("spacing")
                                   + " mm further, is past this zone's end.")
                             + " The other zones' rings are made. Correct "
                             + (data.Text("problem") == "head" ? "" : RebarXTables.HeaderOf(PileTables.Rings, PileTables.Spacing) + " or ")
                             // Where the toe leaves it none, its own length can only push it past the cage: it has to start higher.
                             + (data.Text("problem") == "toe" ? "the " + RebarXTables.HeaderOf(PileTables.Rings, RebarXTables.Length) + " of the zones above it in "
                                                                + RebarXTables.Words(PileTables.Rings) + ", so that it starts higher"
                                                              : FindingWords.Cell(PileTables.Rings, RebarXTables.Length)) + ".";
                    return true;
                case PileRules.CageEndRingLeftOut:
                {
                    string bottom = data.Typed("bottom") + " mm at the bottom", top = data.Has("top") ? data.Typed("top") + " mm at " : null;
                    title = data.Text("type") + "'s rings leave "
                            + (top == null ? bottom + " of the cage."
                               : data.Typed("top") == data.Typed("bottom") ? top + "each end of the cage." : top + "the top of the cage and " + bottom + ".");
                    detail = (top == null ? "The last ring zone" : "The cage") + " is not a whole number of " + data.Typed("spacing")
                             + " mm spacings long, so RebarX uses one ring fewer and keeps the spacing as typed. To have a ring at the end of the cage, correct "
                             + RebarXTables.HeaderOf(PileTables.Rings, RebarXTables.Length) + " or " + FindingWords.Cell(PileTables.Rings, PileTables.Spacing) + ".";
                    return true;
                }
                case PileRules.TransverseAtHead:
                    string ties = data.Text("part");
                    title = data.Text("type") + "'s " + (ties == "both" ? "spiral and rings start" : ties == "spiral" ? "spiral starts" : "rings start")
                            + " at the pile head, 0 mm.";
                    detail = RebarXTables.HeaderOf(PileTables.Settings, PileTables.TransverseBelowHead)
                             + " is cleared in Settings. ACI MNL-66 asks for the first one " + data.Mm("first")
                             + " mm or more below the head. Tick the box to start them there.";
                    return true;
                case PileRules.TransverseAboveToe:
                    string part = data.Text("part");
                    title = data.Text("type") + "'s last " + (part == "both" ? "ring and spiral turn stand" : part == "spiral" ? "spiral turn stands" : "ring stands")
                            + " no lower than " + data.Mm("last") + " mm, 75 mm above the pile's toe.";
                    detail = "The cage ends " + data.Mm("gap") + " mm above the toe, and its main bars go on to its end, at " + data.Mm("cage")
                             + " mm. To " + (part == "spiral" ? "take the spiral to it" : "keep this from moving the " + (part == "both" ? "spiral and the rings" : "rings")) + ", leave 75 mm or more below the cage: correct "
                             + (data.Text("by") == "levels" ? FindingWords.Cell(PileTables.Piles, PileTables.Toe) + ", or "
                                                            : RebarXTables.HeaderOf(PileTables.Types, PileTables.BottomCover) + " or ")
                             + FindingWords.Cell(PileTables.Types, PileTables.CageLength) + ".";
                    return true;
                case PileRules.BarsContinue:
                    if (data.Has("typedBar"))
                    {
                        title = data.Text("type") + " has " + Of(data.Count("actual"), "main bar") + " of " + data.Mm("bar")
                                + " mm from " + data.Mm("from") + " to " + data.Mm("to") + " mm. You entered "
                                + Whole(data.Count("typed")) + " of " + data.Mm("typedBar") + " mm.";
                        detail = "This zone is shorter than one lap, so the larger bars above and below run through it: "
                                 + "smaller bars here would only lie beside them. The schedule and drawing use the actual bars. "
                                 + "Your entries are unchanged. To keep the smaller bars, make the zone at least one lap long: correct "
                                 + FindingWords.Cell(PileTables.Longitudinal, RebarXTables.Length) + ".";
                        return true;
                    }
                    title = data.Text("type") + " has " + Of(data.Count("actual"), "main bar") + " from " + data.Mm("from")
                            + " to " + data.Mm("to") + " mm. You entered " + Whole(data.Count("typed")) + ".";
                    detail = "The returning bars continue through this zone because their ends would be less than one lap apart. "
                             + "The schedule and drawing use the actual count. Your entries are unchanged.";
                    return true;
                default:
                    return false;
            }
        }

        // C-05: the main bars' projection does not fit the thinnest cap.
        private static void PastCap(IssueWords.Reader data, out string title, out string detail)
        {
            bool diameters = data.Text("unit") == "d";
            string Projection(string key) => data.Mm(key) + (!diameters ? " mm" : data.Number(key) == 1 ? " bar diameter" : " bar diameters");
            double embedment = data.Number("embedment");
            string cap = data.Mm("thickness") + " mm thick, less " + (embedment > 0 ? data.Mm("embedment") + " embedment and " : "") + data.Mm("cover") + " cover";
            string thicker = "se a cap at least " + data.Mm("least") + " mm thick: correct "
                             + FindingWords.Cell(PileTables.Caps, PileTables.Thickness) + ".";
            title = data.Text("type") + "'s main bars project further than its pile cap has room for.";
            detail = "They go " + data.Mm("above") + " mm above the cut-off" + (diameters ? " (" + Projection("projection") + ")" : "")
                     + ", and are listed and drawn so. The cap has " + (data.Number("room") > 0 ? "room for " + data.Mm("room") + " mm: " : "no room for them: ") + cap + ". "
                     + (data.Count("most") > 0
                         ? "If the designer confirms the anchorage, correct " + FindingWords.Cell(PileTables.Settings, PileTables.Projection) + ": the most that fits is "
                           + Projection("most") + ". Or u" + thicker
                         : "No projection fits. U" + thicker);
            int piles = data.Count("piles");
            if (data.Number("thickest") > data.Number("thickness"))
                detail += " The thinnest of its caps is reported; " + Of(piles, "pile") + (piles == 1 ? " stands" : " stand") + " under a cap too thin for them.";
        }

        // P-05: a pile's toe is above its cut-off, or its cage and bottom cover are longer than the pile.
        private static void Levels(Issue issue, IssueWords.Reader data, PileProject project, Func<string, bool> drawn, out string title, out string detail)
        {
            string name = data.Text("pile"), pile = name.Length == 0 ? "A pile with no name" : "Pile " + name;
            if (data.Text("problem") == "toe")
            {
                title = pile + " has its Toe, " + Level(data.Number("toe")) + " m, above its Cut-off, " + Level(data.Number("cutOff")) + " m.";
                detail = (Holds(project, data.Text("type")) && drawn(data.Text("type")) ? "Its cage is drawn as typed, but not checked against the pile, whose length is not known. " : "")
                         + "Correct Cut-off or Toe in Piles.";
                return;
            }
            string type = data.Text("type");
            // The issue's last cell is where the bottom cover came from: the type's own, or Settings'.
            bool settings = issue.Cells.Count > 0 && issue.Cells[issue.Cells.Count - 1].Table == PileTables.Settings;
            double cage = data.Number("cage"), cover = data.Number("bottomCover"), length = data.Number("length");
            string[] texts = Texts(new[] { length, cage + cover });
            title = pile + " is " + texts[0] + " mm long, too short for " + type + "'s cage: it needs " + texts[1] + " mm.";
            detail = (cover > 0 ? "That is a cage of " + data.Mm("cage") + " mm and a bottom cover of " + data.Mm("bottomCover") + " mm. " : "")
                     + (drawn(type) ? "The cage is drawn as typed. " : "") + "Correct Cut-off or Toe in Piles, or Cage length " + (cover > 0 && !settings ? "or Bottom cover " : "")
                     + "in Pile types" + (cover > 0 && settings ? ", or Bottom cover in Settings" : "") + ".";
        }

        // Whether the project has a pile type of that mark; a pile of any other is left out, which its own finding says (V-04).
        private static bool Holds(PileProject project, string type)
            => type.Length > 0 && (project == null || project.Types.Any(t => PileMarks.Comparer.Equals(PileMarks.Normalize(t.Mark), PileMarks.Normalize(type))));

        // Whether every pile the issue is on is of a type the project has, so that it is counted.
        private static bool OfTypesHeld(PileProject project, Issue issue)
        {
            if (project == null) return true;
            var rows = new HashSet<int>(issue.Cells.Where(c => c.Table == PileTables.Piles).Select(c => c.Row));
            return project.Piles.Where(p => rows.Contains(p.Row)).All(p => Holds(project, p.Type ?? ""));
        }

        // Whether the first row of a cap's name, the one that counts, has a thickness a cap can have (V-01 says where it has none).
        private static bool FirstThicknessHolds(PileProject project, string cap)
        {
            PileCapRow first = project?.Caps.FirstOrDefault(c => PileMarks.Comparer.Equals(PileMarks.Normalize(c.Cap ?? ""), PileMarks.Normalize(cap)));
            return first == null || (first.Thickness > 0 && first.Thickness <= PileTables.MaxCapThickness);
        }

        // Z-03: bars that go on past a zone's end cannot stay in their bundles, or change size there.
        private static void Bundles(IssueWords.Reader data, out string title, out string detail)
        {
            string type = data.Text("type"), at = data.Mm("from") + " mm";
            if (data.Text("problem") == "size")
            {
                title = type + "'s main bars change size at " + at + ", where they are in bundles.";
                detail = "RebarX kept both sizes and lapped the bars at the change. The laps can crowd the bundles. Check Bar size and Bars per bundle in Longitudinal zones.";
                return;
            }
            title = type + "'s bundles do not line up at " + at + ": " + Zone(data, "above") + " above and " + Zone(data, "below") + " below.";
            detail = "RebarX kept the bar counts and reused the positions of continuing bars. Some positions may have more bars than others. Check Count and Bars per bundle in Longitudinal zones.";
        }

        private static string Zone(IssueWords.Reader data, string side)
        {
            int count = data.Count(side), bundle = data.Count(side + "Bundle");
            if (bundle < 1) data.Fail();
            return bundle <= 1 ? Of(count, "single bar") : Of(count / bundle, "bundle") + " of " + Whole(bundle);
        }

        // "A1 is 9,100 mm; A2 and A3 are 12,000 mm": the piles of each length or thickness, from the smallest.
        private static string Kinds(IssueWords.Reader data, string count, string value, IReadOnlyList<string> names, string under = "")
        {
            List<KeyValuePair<double, int>> kinds = Read(data, count, value);
            string[] texts = Texts(kinds);
            var said = kinds.Take(kinds.Count > MostKinds ? MostKinds - 1 : MostKinds)
                            .Select((k, i) => Named(names, kinds.Take(i).Sum(b => b.Value), k.Value) + (k.Value == 1 ? " is " : " are ") + under + texts[i] + " mm").ToList();
            if (kinds.Count > said.Count)
            {
                int rest = kinds.Skip(said.Count).Sum(k => k.Value);
                said.Add(Whole(rest) + (rest == 1 ? " more is " : " more are up to ") + texts[kinds.Count - 1] + " mm");
            }
            return string.Join("; ", said);
        }

        // The names of the piles an issue cites, in its order, each pile by as many cells as given; null where the project does
        // not hold them all, and an empty one for a pile with no name.
        private static IReadOnlyList<string> Names(PileProject project, Issue issue, int cells)
        {
            if (project == null) return null;
            Dictionary<int, string> names = project.Piles.GroupBy(p => p.Row).ToDictionary(g => g.Key, g => PileMarks.Normalize(g.First().Mark ?? ""));
            string name;
            var cited = issue.Cells.Where((c, i) => i % cells == 0).Select(c => names.TryGetValue(c.Row, out name) ? name : null).ToList();
            return cited.Contains(null) ? null : cited;
        }

        // The names of the piles an issue cites, each once, however many of its cells it cites.
        private static IReadOnlyList<string> RowNames(PileProject project, Issue issue)
        {
            if (project == null) return null;
            var names = project.Piles.GroupBy(p => p.Row).ToDictionary(g => g.Key, g => PileMarks.Normalize(g.First().Mark ?? ""));
            var rows = issue.Cells.Select(c => c.Row).Distinct().ToList();
            return rows.All(names.ContainsKey) ? rows.Select(r => names[r]).ToList() : null;
        }

        // "A1, A2 and 7 more": a kind's piles by name, as concept v26 lists them, those with no name counted; "9" with no names.
        private static string Named(IReadOnlyList<string> names, int from, int count)
        {
            if (names == null || names.Count < from + count) return Whole(count);
            List<string> own = names.Skip(from).Take(count).Where(n => n.Length > 0).ToList(), said = own.Take(MostNames).ToList();
            if (own.Count > MostNames) said.Add(Whole(own.Count - MostNames) + " more");
            if (own.Count < count) said.Add(Whole(count - own.Count) + " with no name");
            return IssueWords.And(said);
        }

        private static List<KeyValuePair<double, int>> Read(IssueWords.Reader data, string count, string value)
        {
            var kinds = new List<KeyValuePair<double, int>>();
            int many = data.Count(count);
            for (int i = 1; i <= many && !data.Failed; i++)
                kinds.Add(new KeyValuePair<double, int>(data.Number(value + Whole(i)), data.Count("piles" + Whole(i))));
            return kinds;
        }

        private static string[] Texts(IEnumerable<KeyValuePair<double, int>> kinds) => Texts(kinds.Select(k => k.Key).ToArray());

        // Lengths in mm as the sheets print them, to a tenth; to as many places more as tell apart two that differ by less.
        private static string[] Texts(double[] values)
        {
            string[] texts = null;
            for (int places = 1; places <= 6; places++)
            {
                texts = values.Select(v => v.ToString("#,0." + new string('#', places), CultureInfo.InvariantCulture)).ToArray();
                if (texts.Distinct(StringComparer.Ordinal).Count() == values.Length) break;
            }
            return texts;
        }

        // A level in m, to the millimetre, with the minus sign (U+2212) where it is below nought.
        private static string Level(double value)
        {
            string text = value.ToString("0.000", CultureInfo.InvariantCulture);
            return text[0] == '-' ? (char)0x2212 + text.Substring(1) : text;
        }

        private static string Of(int count, string thing) => Whole(count) + " " + thing + (count == 1 ? "" : "s");

        private static string SpiralRange(IssueWords.Reader data, string n) =>
            "from " + data.Mm("from" + n) + " to " + data.Mm("to" + n) + " mm";

        private static string Whole(int value) => value.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
