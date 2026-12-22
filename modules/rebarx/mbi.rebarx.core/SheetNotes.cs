using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;

namespace mbi.rebarx.core
{
    /// <summary>
    /// The lines of a pile type's notes block on its drawing sheet (#1450). First come the notes RebarX writes from the model's
    /// inputs, as the owner settled them on #610 step 6 (Q1 «أ: النموذج + أسطر المستخدم», Q2 «أ: بالأقطار وبالمليمتر») and as
    /// the agreed blocks page lists them (docs/rebarx/pages/2026-12-21-a1-sheet-blocks/build.py:95-107), with H for the steel
    /// (#1386). Then come the user's PROJECT NOTES (#681). A line that starts with a space continues the note above it and
    /// takes no number on the sheet (the platform's SheetBlockContent.Notes): the laps' second line, the PROJECT NOTES heading
    /// and the user's lines, as the page draws them. The page's coordinates line waits for #1206.
    /// </summary>
    public static class SheetNotes
    {
        /// <summary>
        /// The notes block's lines for one pile type, in the page's order:
        /// <list type="number">
        /// <item>the units;</item>
        /// <item>the bar-shapes reference;</item>
        /// <item>the steel's letter and grades;</item>
        /// <item>the cover to the spiral, the type's own or the project's (left out when unknown);</item>
        /// <item>the laps of each bar type the schedule has bars of, each of its sizes once in mark order, written as
        /// <c>60d = 1,500 mm (H25)</c>, or <c>300 mm (H6)</c> where a blank lap is raised to its minimum. Longitudinal and
        /// spiral share the first line, and rings take a second;</item>
        /// <item>the stock length;</item>
        /// <item>the spiral's end turns, when the type has a spiral;</item>
        /// <item>the rings inside the longitudinal bars, when it has rings;</item>
        /// <item>the rounding step.</item>
        /// </list>
        /// Then, when there are any, the PROJECT NOTES heading and the user's lines as given.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="preferences">The project's Settings, which the schedule was built with.</param>
        /// <param name="projectNotes">The user's lines (<see cref="ProjectNotes.Lines"/>), in their order.</param>
        /// <returns>The lines, which are not the caller's to change.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="type"/>, <paramref name="preferences"/> or <paramref name="projectNotes"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException"><paramref name="projectNotes"/> holds a null line.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// A reference, an end-turns value or a rounding that RebarX does not have.
        /// </exception>
        public static IReadOnlyList<string> Lines(PileTypeSchedule type, PilePreferences preferences, IReadOnlyList<string> projectNotes)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            if (projectNotes == null) throw new ArgumentNullException(nameof(projectNotes));
            if (projectNotes.Any(line => line == null)) throw new ArgumentException("A project note is null.", nameof(projectNotes));

            string letter = BarShapes.SteelLetter(type.ShapeReference);
            var lines = new List<string>
            {
                "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE.",
                "THIS SCHEDULE COMPLIES WITH " + BarShapes.Name(type.ShapeReference) + ".",
                letter + ": STEEL GRADE " + Grades(type.ShapeReference) + ".",
            };

            // The schedule's own rule (PileScheduleBuilder: a type that gives no cover takes the project's).
            double cover = type.Row.Cover ?? preferences.Cover;
            if (!double.IsNaN(cover)) lines.Add("COVER TO THE SPIRAL: " + Number(cover, "#,0.##") + " mm.");

            // The longitudinal and spiral laps on the note's first line, the rings' on a second, as on the page. Rings sit inside
            // the longitudinal bars and on the spiral: with neither computed, the schedule computes no ring either.
            string[] first = new[] { Laps(type, preferences, BarRole.Longitudinal, "LONGITUDINAL", letter),
                                     Laps(type, preferences, BarRole.Spiral, "SPIRAL", letter) }.Where(p => p != null).ToArray();
            string rings = Laps(type, preferences, BarRole.Ring, "RINGS", letter);
            if (first.Length > 0)
            {
                lines.Add("LAPS: " + string.Join(", ", first) + (rings == null ? "." : ","));
                if (rings != null) lines.Add(" " + rings + ".");
            }

            lines.Add("BARS ARE CUT FROM " + Number(preferences.StockLength, "#,0.##") + " mm STOCK LENGTHS; LONGER RUNS ARE LAPPED AS ABOVE.");
            if (Has(type, BarRole.Spiral)) lines.Add(EndTurns(preferences.SpiralEndTurns));
            if (Has(type, BarRole.Ring)) lines.Add("RINGS ARE FIXED INSIDE THE LONGITUDINAL BARS.");
            lines.Add("CUT LENGTHS ARE ROUNDED UP TO A MULTIPLE OF " + Number(preferences.CutLengthStep, "0") + " mm.");

            if (projectNotes.Count > 0)
            {
                lines.Add(" PROJECT NOTES:");
                lines.AddRange(projectNotes.Select(line => " " + line));
            }
            return new ReadOnlyCollection<string>(lines);
        }

        /// <summary>
        /// One bar type's part of the laps note: its name, then the lap of each of its sizes in the schedule, once each in
        /// mark order; null when the schedule has no bar of it.
        /// </summary>
        private static string Laps(PileTypeSchedule type, PilePreferences preferences, BarRole role, string name, string letter)
        {
            double[] sizes = type.Bars.Where(b => b.Role == role).Select(b => b.Bar).Distinct().ToArray();
            if (sizes.Length == 0) return null;
            return name + " " + string.Join(", ", sizes.Select(bar => Lap(preferences, role, bar, letter)));
        }

        /// <summary>
        /// A bar's lap as the note writes it (#610 step 6, Q2 A): in bar diameters and in mm, the mm rounded half away from
        /// zero. A blank lap raised to its minimum is written in mm alone, since its diameters would not give it.
        /// </summary>
        private static string Lap(PilePreferences preferences, BarRole role, double bar, string letter)
        {
            double inBars = preferences.LapInBars(role, bar), length = preferences.LapLength(role, bar);
            string mm = Number(Math.Round(length, MidpointRounding.AwayFromZero), "#,0") + " mm (" + letter + Number(bar, "0.##") + ")";
            return length > inBars * bar ? mm : Number(inBars, "0.##") + "d = " + mm;
        }

        /// <summary>The spiral's end turns, as the schedule takes them (<see cref="SpiralEndTurns"/>).</summary>
        private static string EndTurns(SpiralEndTurns turns)
        {
            switch (turns)
            {
                case SpiralEndTurns.OneAndAHalf:
                    return "THE SPIRAL TAKES 1.5 EXTRA TURNS AT ITS TOP AND AT ITS BOTTOM; A CHANGE OF PITCH IS NOT AN END.";
                case SpiralEndTurns.None:
                    return "THE SPIRAL TAKES NO EXTRA TURNS AT ITS TOP OR AT ITS BOTTOM.";
                default:
                    throw new ArgumentOutOfRangeException(nameof(turns), turns, "RebarX has no such end turns.");
            }
        }

        /// <summary>
        /// The grades the reference's steel letter stands for: BS 8666:2005 Table 1 writes H for B500A, B500B or B500C to
        /// BS 4449 (#669 issuecomment-7799899845; <see cref="BarShapes.SteelLetter"/>).
        /// </summary>
        private static string Grades(BarShapeReference reference)
        {
            switch (reference)
            {
                case BarShapeReference.Bs8666Of2005:
                    return "B500A, B500B OR B500C TO BS 4449";
                default:
                    throw new ArgumentOutOfRangeException(nameof(reference), reference, "RebarX has no such bar-shapes reference.");
            }
        }

        private static bool Has(PileTypeSchedule type, BarRole role) => type.Bars.Any(b => b.Role == role);

        private static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}
