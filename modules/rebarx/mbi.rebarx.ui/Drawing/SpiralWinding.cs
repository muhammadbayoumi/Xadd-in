using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>Half a turn of a spiral seen from the side, in the model's mm: down from the top of the cage, its points y up.</summary>
    internal sealed class SpiralHalf
    {
        internal SpiralHalf(bool front, double from, double to, bool atPitch, Point2[] points)
        {
            Front = front;
            From = from;
            To = to;
            AtPitch = atPitch;
            Points = points;
        }

        /// <summary>Whether it runs in front, left to right; a back one returns behind the cage.</summary>
        internal bool Front { get; }
        internal double From { get; }
        internal double To { get; }

        /// <summary>Whether it drops half the zone's pitch: not one of the end's flat turns, nor of the turn that meets them.</summary>
        internal bool AtPitch { get; }
        internal IReadOnlyList<Point2> Points { get; }
    }

    /// <summary>
    /// How a spiral zone is wound, for every drawing that shows it from the side (#1892): the true helix at the zone's pitch
    /// (<see cref="Helix"/>), and at the spiral's two ends the extra turns the schedule gives there
    /// (<see cref="CageZone.TopTurns"/>, <see cref="CageZone.ToeTurns"/>), lying flat and close together. The first starts where
    /// the spiral does and the last ends where the cage does. A zone without them is wound from its start, half turn by half
    /// turn, while one ends inside it.
    /// </summary>
    internal static class SpiralWinding
    {
        /// <summary>
        /// How far apart the flat turns are drawn, in bars: they touch each other, one bar apart, and two bars side by side print
        /// as one thick line. Four apart, an H12 at 1:20 leaves 0.7 mm clear on each side of the turn behind. The session's own number.
        /// </summary>
        internal const double ApartInBars = 4;

        /// <summary>The zone's half turns, top down, a front one first.</summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="zone">A spiral zone that has bars.</param>
        /// <param name="down">How many times a bar's width the drawing makes of the same length down the pile, over 1 where it is squeezed.</param>
        internal static IReadOnlyList<SpiralHalf> Of(PileTypeSchedule type, CageZone zone, double down = 1)
        {
            ScheduleBar bar = Bar(type, zone);
            double radius = PileScenes.SpiralRadius(type, bar), step = bar.B.Value / 2, end = bar.To;      // mm
            int top = Halves(zone.TopTurns), toe = Halves(zone.ToeTurns);
            // The flat turns never stand further apart than half the pitch, and a zone too short for them closes them up.
            double flat = Math.Min(Math.Min(bar.Bar * ApartInBars * down, bar.B.Value / 2) / 2, (end - bar.From) / (top + toe + 2));
            var halves = new List<SpiralHalf>();
            double at = bar.From;
            void Add(double drop, bool atPitch)
            {
                bool front = halves.Count % 2 == 0;
                // A half turn is a half of a helix twice as deep; a back one is that helix's second half.
                (IReadOnlyList<Point2[]> fronts, IReadOnlyList<Point2[]> backs) = Helix.Of(-radius, radius, front ? -at : -at + drop, 2 * drop, 1);
                halves.Add(new SpiralHalf(front, at, at + drop, atPitch, front ? fronts[0] : backs[0]));
                at += drop;
            }

            for (int i = 0; i < top; i++) Add(flat, false);
            double start = at;
            if (toe == 0)
            {
                for (int i = 1; start + i * step <= end + BarCutting.Tolerance; i++)
                {
                    at = start + (i - 1) * step;
                    Add(step, true);
                }
                return halves;
            }

            // The flat turns at the toe start in front, so an even number of half turns stands over them. They keep the pitch up from
            // the toe, and the turn that starts the zone, or its half, takes up what is left.
            double low = end - toe * flat, room = low - start;
            int count = top % 2 + 2 * (int)Math.Round((room / step - top % 2) / 2, MidpointRounding.AwayFromZero);
            count = Math.Max(count, 2 - top % 2);
            int first = Math.Min(count, 2);
            double meets = (room - (count - first) * step) / first;
            for (int i = 0; i < first; i++) Add(meets, Math.Abs(meets - step) <= BarCutting.Tolerance);
            for (int i = first; i < count; i++)
            {
                at = low - (count - i) * step;
                Add(step, true);
            }
            at = low;
            for (int i = 0; i < toe; i++) Add(flat, false);
            return halves;
        }

        /// <summary>
        /// The extra turns' words, rev 7's (s2:733-737): «+1.5 TURNS AT TOP», AT TOE, or AT TOP AND TOE for a zone with both ends;
        /// null for a zone with none.
        /// </summary>
        internal static string Words(CageZone zone)
        {
            SpiralExtraTurns turns = zone.TopTurns ?? zone.ToeTurns;
            if (turns == null) return null;
            string ends = zone.TopTurns == null ? "TOE" : zone.ToeTurns == null ? "TOP" : "TOP AND TOE";
            return "+" + turns.Turns.ToString("0.##", CultureInfo.InvariantCulture) + " TURNS AT " + ends;
        }

        /// <summary>The bar a zone's stretch is drawn as: that of its first mark.</summary>
        internal static ScheduleBar Bar(PileTypeSchedule type, CageZone zone) => type.Bars.First(b => b.Mark == zone.Marks[0]);

        private static int Halves(SpiralExtraTurns turns) => turns == null ? 0 : (int)Math.Round(2 * turns.Turns);
    }
}
