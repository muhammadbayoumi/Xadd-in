using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The lines of a pile type's notes block on its drawing sheet (#1450). First come the notes RebarX writes from the model's
    /// inputs, as the owner settled them on #610 step 6 (Q1 «أ: النموذج + أسطر المستخدم», Q2 «أ: بالأقطار وبالمليمتر») and as
    /// the agreed blocks page lists them (docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py:95-107), with H for the steel
    /// (#1386). Then come the user's PROJECT NOTES (#681). A line that starts with a space continues the note above it and
    /// takes no number on the sheet (the platform's SheetBlockContent.Notes): the steel's second line under BS 8666:2020
    /// (#1555), the laps' continuation lines, the PROJECT NOTES heading and the user's lines, as the page draws them. The page's
    /// coordinates line waits for #1206.
    /// </summary>
    public static class SheetNotes
    {
        // Stored in project files. Never renumber or reuse these identifiers.
        /// <summary>Identifier for units and levels.</summary>
        public const string Units = "N-01";

        /// <summary>Units common to the layout and the type drawings.</summary>
        public const string UnitsText = "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.";
        /// <summary>Identifier for shape codes.</summary>
        public const string Shapes = "N-02";
        /// <summary>Identifier for steel grades.</summary>
        public const string SteelGrade = "N-03";
        /// <summary>Identifier for cover.</summary>
        public const string Cover = "N-04";
        /// <summary>Identifier for lap lengths.</summary>
        public const string LapLengths = "N-05";
        /// <summary>Identifier for bundle lap positions.</summary>
        public const string BundlePositions = "N-06";
        /// <summary>Identifier for stock length.</summary>
        public const string Stock = "N-07";
        /// <summary>Identifier for spiral turns.</summary>
        public const string SpiralTurns = "N-08";
        /// <summary>Identifier for pile cap ties.</summary>
        public const string CapTies = "N-09";
        /// <summary>Identifier for spiral changes.</summary>
        public const string SpiralChanges = "N-10";
        /// <summary>Identifier for rings.</summary>
        public const string Rings = "N-11";
        /// <summary>Identifier for cut length rounding.</summary>
        public const string Rounding = "N-12";
        /// <summary>Identifier for the schedule reference.</summary>
        public const string Schedule = "N-13";

        /// <summary>All generated notes in drawing order.</summary>
        public static IReadOnlyList<string> Names { get; } = Array.AsReadOnly(new[]
        {
            Units, Shapes, SteelGrade, Cover, LapLengths, BundlePositions, Stock,
            SpiralTurns, CapTies, SpiralChanges, Rings, Rounding, Schedule
        });

        /// <summary>
        /// The notes block's lines for one pile type, in the page's order:
        /// <list type="number">
        /// <item>the units, and where the piles' cut-offs differ and the levels are from the cut-off, a line that says so (#1739);</item>
        /// <item>the BS 8666 edition for shape codes and steel notation, regardless of rounding. The compliance claim
        /// belongs to the A4 schedule (#1649).</item>
        /// <item>the steel's letter and grades, which BS 8666:2020 gives on two lines;</item>
        /// <item>the cover to the spiral, or to the main bars where the spiral is left out (#1839): the type's own or the project's;</item>
        /// <item>the sizes that set the main bar laps and all spiral and ring sizes, each once in mark order, written as
        /// <c>60d = 1,500 mm (H25)</c>; a blank lap raised to its minimum keeps the rule and names the minimum,
        /// <c>48d, MIN. 300 mm (H6)</c>. Where main bars change size at a lap, the last line names the larger bar's rule;</item>
        /// <item>where main bars stand in bundles, how one bundle's laps stand: level at a joint between two cages and where the
        /// bars change size, staggered elsewhere, by the least the schedule has (#1809, #1981);</item>
        /// <item>the stock length;</item>
        /// <item>the spiral's end turns, when the type has a spiral, and what joins the spirals of two cages (#1222);</item>
        /// <item>the lap where the spiral changes pitch or size inside a cage;</item>
        /// <item>the rings inside the longitudinal bars and which cage owns them at a joint, when it has rings;</item>
        /// <item>the rounding step.</item>
        /// </list>
        /// Then, when there are any, the PROJECT NOTES heading and the user's lines as given.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="preferences">The project's Settings, which the schedule was built with.</param>
        /// <param name="scheduleSheet">The bar schedule's sheet number, when printed separately.</param>
        /// <param name="projectNotes">The user's lines (<see cref="ProjectNotes.Lines"/>), in their order.</param>
        /// <returns>The lines, which are not the caller's to change.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="type"/>, <paramref name="preferences"/> or <paramref name="projectNotes"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="projectNotes"/> holds a null line, or <paramref name="type"/> has no drawings
        /// (<see cref="PileTypeSchedule.DrawingStops"/>). A bar type a Warning left out has no line of its own (#1839).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">A bar-shapes reference RebarX does not have.</exception>
        /// <param name="elevation">Sheet showing the turns.</param>
        /// <param name="print">Which generated notes to include by name. The default includes all.</param>
        public static IReadOnlyList<string> Lines(PileTypeSchedule type, PilePreferences preferences, IReadOnlyList<string> projectNotes, int? scheduleSheet = null, int elevation = 1,
                                                  Func<string, bool> print = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            if (projectNotes == null) throw new ArgumentNullException(nameof(projectNotes));
            if (projectNotes.Any(line => line == null)) throw new ArgumentException("A project note is null.", nameof(projectNotes));
            var lines = Named(type, preferences, scheduleSheet, elevation, print == null || print(LapLengths))
                .Where(line => print == null || print(line.Name)).Select(line => line.Text).ToList();
            if (projectNotes.Count > 0)
            {
                lines.Add(" PROJECT NOTES:");
                lines.AddRange(projectNotes.Select(line => " " + line));
            }
            return lines.AsReadOnly();
        }

        /// <summary>Generated lines before the project's choices, including each continuation under its parent's name.</summary>
        public static IReadOnlyList<(string Name, string Text)> Named(PileTypeSchedule type, PilePreferences preferences, int? scheduleSheet, int elevation, bool showLaps)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            if (type.DrawingStops) throw new ArgumentException("The pile type has no notes: its drawing stops.", nameof(type));

            string letter = BarShapes.SteelLetter(type.ShapeReference);
            var lines = new List<(string Name, string Text)>();
            void Add(string name, string text) => lines.Add((name, text));
            void Group(string name, IEnumerable<string> words)
            {
                foreach (string line in words) Add(name, line);
            }

            Add(Units, UnitsText);
            if (!type.CutOff.HasValue && type.CutOffs != null && type.VaryingLevels == VaryingLevels.FromCutOff)
                Add(Units, " LEVELS ARE FROM EACH PILE'S CUT-OFF, \u00B10.000: + ABOVE IT, \u2212 BELOW IT.");
            Add(Shapes, "SHAPE CODES AND STEEL NOTATION TO " + BarShapes.Name(type.ShapeReference) + ".");
            Group(SteelGrade, Steel(letter, type.ShapeReference));

            // With no spiral the main bars are the outermost (#1839). A type with neither has no cover, and one with no bars no cutting (#1904).
            if (Has(type, BarRole.Longitudinal) || Has(type, BarRole.Spiral))
                Add(Cover, (type.IsBlocked(BarRole.Spiral) ? "COVER TO THE MAIN BARS: " : "COVER TO THE SPIRAL: ") + Number(type.Cover, "0.##") + " mm.");

            // The longitudinal and spiral laps share the note's first line and the rings' takes a second, as on the page;
            // rings without either take the first line themselves.
            BarShapeReference reference = type.ShapeReference;
            // Only sizes that set a lap count (#2243). An overlap with no sizing bar has no lap to print.
            var laps = type.Lines.SelectMany(line => line.Laps).Where(lap => !double.IsNaN(lap.Bar)).ToList();
            // A blank lap is longer in a bundle of three and beside one (#1580), whatever the bundle of the bar that sizes it, so
            // each lap's own length says which it is. The longer one leads when there is no ordinary main bar lap.
            bool InThree(CageLineLap lap) => lap.Length > (1 + PilePreferences.BundleOfThreeLap) / 2
                                                          * preferences.LapSource(BarRole.Longitudinal, lap.Bar).LapLength(BarRole.Longitudinal, lap.Bar);
            double[] three = type.LongitudinalZones.Select(z => z.Bar).Distinct().Where(bar => laps.Any(lap => lap.Bar == bar && InThree(lap))).ToArray();
            string bundles = three.Length == 0 || !Has(type, BarRole.Longitudinal) ? null
                : "LONGITUDINAL IN BUNDLES OF THREE "
                  + string.Join(", ", three.Select(bar => Lap(preferences, BarRole.Longitudinal, bar, reference, PilePreferences.BundleOfThreeLap)));
            double[] other = laps.Where(lap => !InThree(lap)).Select(lap => lap.Bar).Distinct().ToArray();
            string single = Laps(type, preferences, BarRole.Longitudinal, "LONGITUDINAL", reference, other);
            string[] first = new[] { single ?? bundles,
                                     Laps(type, preferences, BarRole.Spiral, "SPIRAL", reference) }.Where(p => p != null).ToArray();
            string rings = Laps(type, preferences, BarRole.Ring, "RINGS", reference);
            if (first.Length > 0)
            {
                string[] after = new[] { single == null ? null : bundles, rings }.Where(p => p != null).ToArray();
                Add(LapLengths, "LAPS: " + string.Join(", ", first) + (after.Length == 0 ? "." : ","));
                for (int i = 0; i < after.Length; i++) Add(LapLengths, " " + after[i] + (i == after.Length - 1 ? "." : ","));
            }
            else if (rings != null) Add(LapLengths, "LAPS: " + rings + ".");
            if (laps.Any(lap => lap.Above.Bar != lap.Below.Bar))
                Add(LapLengths, " WHERE THE MAIN BARS CHANGE SIZE, THE LAP IS THE LARGER BAR'S.");

            Group(BundlePositions, BundleLaps(type, reference));
            if (type.Bars.Count > 0)
                Add(Stock, "BARS ARE CUT FROM " + Number(preferences.StockLength, "0.##") + " mm STOCK LENGTHS; LONGER RUNS ARE LAPPED"
                    + (showLaps ? " AS ABOVE." : "."));
            if (Has(type, BarRole.Spiral))
                Group(SpiralTurns, EndTurns(preferences, elevation, JointReached(type, BarCutting.Tolerance), JointReached(type, -BarCutting.Tolerance)));
            bool spiralInCap = type.Placements.Any(b => b.InCap && b.Role == BarRole.Spiral);
            bool ringsInCap = type.Placements.Any(b => b.InCap && b.Role == BarRole.Ring);
            if (spiralInCap || ringsInCap)
            {
                string bars = spiralInCap ? (ringsInCap ? "SPIRAL AND RINGS" : "SPIRAL") : "RINGS";
                Add(CapTies, "THE " + bars + " IN THE PILE CAP " + (ringsInCap ? "ARE" : "IS") + " FIXED ON SITE, AFTER THE PILE HEAD IS CUT DOWN.");
            }
            if (Has(type, BarRole.Spiral) && type.SpiralZones.Take(type.SpiralZones.Count - 1).Any(zone =>
                    type.Cages.All(cage => Math.Abs(zone.To - cage.To) > BarCutting.Tolerance)))
                Add(SpiralChanges, "WHERE THE SPIRAL CHANGES PITCH OR SIZE INSIDE A CAGE, ONE SPIRAL LAPS THE OTHER.");
            if (Has(type, BarRole.Ring)) Add(Rings, type.Cages.Count > 1
                ? "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS; AT A JOINT THEY ARE THE UPPER CAGE'S."
                : "RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.");
            Add(Rounding, "CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF " + Number(preferences.CutLengthStep, "0") + " mm.");

            if (scheduleSheet.HasValue)
                Add(Schedule, "BAR SCHEDULE: SEE SHEET " + scheduleSheet.Value.ToString(CultureInfo.InvariantCulture) + ".");

            return lines.AsReadOnly();
        }

        /// <summary>
        /// One bar type's part of the laps note: its name, then the lap of each of its sizes in the schedule, once each in
        /// mark order, only those among <paramref name="among"/> where it is given; null when the schedule has no such bar.
        /// </summary>
        private static string Laps(PileTypeSchedule type, PilePreferences preferences, BarRole role, string name, BarShapeReference reference,
                                   double[] among = null)
        {
            double[] sizes = type.Bars.Where(b => b.Role == role && (among == null || among.Contains(b.Bar)))
                                 .Select(b => b.Bar).Distinct().ToArray();
            if (sizes.Length == 0) return null;
            return name + " " + string.Join(", ", sizes.Select(bar => Lap(preferences, role, bar, reference)));
        }

        /// <summary>
        /// A bar's lap as the note writes it (#610 step 6, Q2 A: both units, never mm alone): in bar diameters and in mm, the
        /// mm rounded half away from zero, and the bar as its labels write it (<see cref="BarShapes.TypeAndSize"/>). A blank
        /// lap the rule leaves under <see cref="PilePreferences.MinimumLap"/> is raised to it, and the note keeps the rule and
        /// names the minimum, as the code writes a lap: the larger of its rule and 300 mm (ACI 318-19 Table 25.5.2.1 for a
        /// longitudinal bar, §25.7.3.6 for a spiral). An H6 spiral's 48d is 288 mm, so it prints <c>48d, MIN. 300 mm (H6)</c>
        /// (#1481, the owner's answer), and in a bundle of three both are <paramref name="times"/> as long (#1580); a typed 50 on an H6 prints <c>50d = 300 mm (H6)</c>.
        /// </summary>
        private static string Lap(PilePreferences preferences, BarRole role, double bar, BarShapeReference reference, double times = 1)
        {
            preferences = preferences.LapSource(role, bar);     // a typed lap no stock bar can take is a blank (#1839)
            double inBars = preferences.LapInBars(role, bar) * times, length = preferences.LapLength(role, bar) * times;
            string relation = length > inBars * bar ? "d, MIN. " : "d = ";
            return Number(inBars, "0.##") + relation + Number(Math.Round(length, MidpointRounding.AwayFromZero), "0") + " mm ("
                   + BarShapes.TypeAndSize(bar, reference) + ")";
        }

        /// <summary>Whether the spiral goes on <paramref name="past"/> a joint, mm, or only reaches it: the last can fall below the lowest turn (#1561).</summary>
        private static bool JointReached(PileTypeSchedule type, double past) =>
            type.Cages.Take(Math.Max(0, type.Cages.Count - 1)).Any(cage => type.Zones.SelectMany(z => z.SpiralStretches).Any(s => s.To > cage.To + past));

        // In the 141 mm notes column four H40-to-H20 measurements take 137 mm at 2.2 mm capitals.
        // Five shorter measurements can still reach 150 mm. Count the leading continuation space too.
        private const int StaggerLineLength = 90;

        /// <summary>
        /// How the laps of one bundle's bars stand (#1981), read from the schedule's own laps: level at a joint between two
        /// cages, where the owner keeps them in one place (#1222), and where the bars change size, and staggered elsewhere
        /// (#1494), by the smallest distance the schedule has between the tops of two of them, for each bar size, rounded down
        /// so that it is never more than was drawn. The bars of a bundle share a <see cref="CageBar.Place"/>. No lines where
        /// no two bars of a bundle lap, and no word of a stagger where two of its laps are level inside a cage.
        /// </summary>
        private static IEnumerable<string> BundleLaps(PileTypeSchedule type, BarShapeReference reference)
        {
            double[] joints = type.Cages.Take(type.Cages.Count - 1).Select(cage => cage.To).ToArray();
            var laps = type.Lines.SelectMany((line, index) => line.Laps.Select(lap => new
            {
                Lap = lap,
                Line = index,
                lap.Above.Place,
                Joint = Array.FindIndex(joints, joint => Math.Abs(joint - lap.To) <= BarCutting.Tolerance),
            })).ToList();
            var inside = laps.Where(l => l.Joint < 0).ToList();

            bool atJoint = laps.Where(l => l.Joint >= 0).GroupBy(l => (l.Place, l.Joint))
                               .Any(level => level.Select(l => l.Line).Distinct().Count() > 1);
            bool atSize = inside.Where(l => l.Lap.Above.Bar != l.Lap.Below.Bar).GroupBy(l => (l.Place, Math.Round(l.Lap.From)))
                                .Any(level => level.Select(l => l.Line).Distinct().Count() > 1);

            var staggers = new List<(double Bar, double Least)>();
            foreach (var size in inside.Where(l => l.Lap.Above.Bar == l.Lap.Below.Bar).GroupBy(l => l.Lap.Above.Bar))
            {
                double[] apart = size.GroupBy(l => l.Place)
                                     .SelectMany(place => place.SelectMany(one => place.Where(other => other.Line > one.Line)
                                                                                        .Select(other => Math.Abs(other.Lap.From - one.Lap.From))))
                                     .ToArray();
                if (apart.Length > 0) staggers.Add((size.Key, apart.Min()));
            }
            bool staggered = staggers.Count > 0 && staggers.All(s => s.Least > BarCutting.Tolerance);

            const string bundle = "THE LAPS OF ONE BUNDLE'S BARS ARE ";
            var lines = new List<string>();
            if (atJoint) lines.Add(bundle + "LEVEL AT A JOINT BETWEEN TWO CAGES");
            if (atSize) lines.Add((atJoint ? " AND " : bundle + "LEVEL ") + "WHERE THE BARS CHANGE SIZE");
            if (staggered)
            {
                List<string> words = staggers.Select(s => " " + Number(BarCutting.RoundDown(s.Least, 1), "0") + " mm (" + BarShapes.TypeAndSize(s.Bar, reference) + "),").ToList();
                words[words.Count - 1] = words[words.Count - 1].TrimEnd(',');
                if (lines.Count > 0)
                {
                    lines[lines.Count - 1] += ",";
                    words.Add(atSize ? " ELSEWHERE" : " INSIDE A CAGE");
                }

                // Many bar sizes go on under it, as the notes block does not wrap a line.
                string by = (lines.Count == 0 ? bundle : " AND ") + "STAGGERED BY AT LEAST";
                foreach (string word in words)
                    if (by.Length + word.Length <= StaggerLineLength) by += word;
                    else
                    {
                        lines.Add(by);
                        by = word;
                    }
                lines.Add(by);
            }
            if (lines.Count > 0) lines[lines.Count - 1] += ".";
            return lines;
        }

        /// <summary>
        /// The spiral's extra turns at each end, as the schedule winds them (<see cref="PilePreferences.SpiralExtraTurns"/>), and,
        /// for a pile made in more than one cage, what the spirals do where two meet (<see cref="SpiralAtCageJoint"/>, #1222), so
        /// that nobody takes the joint for an end.
        /// </summary>
        private static IEnumerable<string> EndTurns(PilePreferences preferences, int elevation, bool joint, bool reached)
        {
            double turns = preferences.SpiralExtraTurns, closing = preferences.SpiralJointTurns;
            string ends = turns > 0
                ? "THE SPIRAL TAKES " + Number(turns, "0.##") + " EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH "
                : "THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.";
            // The elevation sheet spreads them, as turns that touch print as one thick line (#1892).
            string apart = " THE EXTRA TURNS TOUCH EACH OTHER; SHEET " + elevation.ToString(CultureInfo.InvariantCulture) + " DRAWS THEM APART FOR CLARITY.";
            const string laps = "THE UPPER CAGE'S SPIRAL LAPS THE LOWER ONE'S.";
            // Broken here, as the notes block holds about 100 characters on a line and does not wrap them.
            if (joint && closing == 0)
                return new[] { turns > 0 ? ends + "OR" : ends, (turns > 0 ? " A JOINT BETWEEN TWO CAGES IS NOT AN END." : "") + " AT A JOINT " + laps }
                    .Concat(turns > 0 ? new[] { apart } : new string[0]);
            var lines = new List<string> { turns > 0 ? ends + "IS NOT AN END." : ends };
            // The spiral can end at the joint itself: it closes there, and there is no other to lap.
            bool closes = !joint && reached && closing > 0;
            if (joint || closes)
                lines.Add(turns > 0
                    ? " THE EXTRA AND CLOSING TURNS TOUCH EACH OTHER; SHEET " + elevation.ToString(CultureInfo.InvariantCulture) + " DRAWS THEM APART FOR CLARITY."
                    : " THE CLOSING TURNS TOUCH EACH OTHER; SHEET " + elevation.ToString(CultureInfo.InvariantCulture) + " DRAWS THEM APART FOR CLARITY.");
            else if (turns > 0) lines.Add(apart);
            if (closes) lines.Add(" WHERE IT ENDS AT THE JOINT BETWEEN TWO CAGES THE SPIRAL TAKES " + Number(closing, "0.##") + " CLOSING TURNS.");
            if (!joint) return lines;
            lines.Add(" AT A JOINT BETWEEN TWO CAGES EACH SPIRAL TAKES " + Number(closing, "0.##") + " CLOSING TURNS, "
                      + (preferences.SpiralLapsAtJoint ? "AND" : "WITH NO LAP."));
            if (preferences.SpiralLapsAtJoint) lines.Add(" " + laps);
            return lines;
        }

        /// <summary>
        /// The steel's note: the grades the reference's letter stands for (<see cref="BarShapes.SteelLetter"/>). BS 8666:2005
        /// Table 1 writes H for B500A, B500B or B500C to BS 4449 at every size (#669 issuecomment-7799899845). BS 8666:2020
        /// Table 1 keeps that up to 12 mm and narrows H to B500B or B500C above it, so its note takes a second line, which
        /// continues the first: the owner's answers on #1555 (-7963549076, -7963703376), worded as the page the owner answered.
        /// </summary>
        private static IEnumerable<string> Steel(string letter, BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2020:
                    return new[] { letter + ": STEEL GRADE B500A, B500B OR B500C TO BS 4449 UP TO 12 mm,", " B500B OR B500C ABOVE 12 mm." };
                case BarShapeReference.Bs8666Of2005:
                    return new[] { letter + ": STEEL GRADE B500A, B500B OR B500C TO BS 4449." };
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        private static bool Has(PileTypeSchedule type, BarRole role) => type.Bars.Any(b => b.Role == role);

        private static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}
