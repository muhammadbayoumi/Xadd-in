using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    /// <summary>The selected zone's scheduled bar, its internal splice and the ends it actually closes.</summary>
    internal static class SpiralGuide
    {
        private const int Height = 120;
        private const double Axis = 63, Radius = 54;
        private static readonly StrokeStyle Front = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 2, SizeUnit.Device);
        private static readonly StrokeStyle Back = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, 1, SizeUnit.Device);
        private static readonly StrokeStyle Lap = new StrokeStyle(PileRoles.Lap, LineKind.Solid, 3, SizeUnit.Device);

        internal static IEnumerable<GuideSketch> Of(PileTypeSchedule type, CageZone zone, GuideRow guide, NumberFormatInfo numbers)
        {
            // One zone can cross a cage joint. The cuts on opposite sides of a joint are not an internal splice.
            var groups = zone.Placements.Where(b => !b.InCap).GroupBy(b => (b.From, b.To)).ToList();
            var full = groups.FirstOrDefault(g => g.Sum(b => b.PerPile) > 1);
            var bar = (full ?? groups.FirstOrDefault())?.First().Bar;
            if (bar == null || !(bar.A > bar.Bar) || !(bar.B > 0) || bar.Length <= 0) yield break;
            var helix = new StockHelix(bar, full == null ? 0 : zone.SpiralLap.GetValueOrDefault());
            string Mm(double value) => value.ToString("0.##", numbers) + " mm";
            string mark = BarLabels.Number(bar.Mark);
            var elevation = Elevation(bar, helix);
            Annotate(elevation, guide, "A  Ø" + Mm(bar.A.Value), "B  " + Mm(bar.B.Value) + " pitch",
                "L  " + Mm(bar.Length), (bar.Length / helix.PerTurn).ToString("0.0000", numbers) + " turns",
                Mm(helix.Rise) + " rise");
            yield return guide.Sketch("Elevation · " + BarLabels.Bar(bar.Bar, bar.ShapeReference), elevation, "Bar " + mark, Height);

            if (helix.Lap > 0)
            {
                var plan = Plan(helix);
                Annotate(plan, guide, "Centreline", "Ø" + Mm(bar.A.Value - bar.Bar), Mm(helix.Lap) + " lap",
                    helix.LapAngle.ToString("0.00", numbers) + "°", Mm(helix.LapRise) + " rise");
                yield return guide.Sketch("Internal lap in plan", plan, "Bar " + mark, Height);
            }

            foreach (var part in zone.SpiralStretches)
            {
                if (part.UpperTurns == null && part.LowerTurns == null) continue;
                var placed = groups.FirstOrDefault(g => g.Key.From == part.From && g.Key.To == part.To)?.First();
                if (placed == null || type.SpiralInsideDiameter == null) continue;
                var halves = SpiralWinding.Of(type, placed);
                int cage = 1 + type.Cages.TakeWhile(c => c.To <= part.From + BarCutting.Tolerance).Count();
                foreach (bool upper in new[] { true, false })
                {
                    var turns = upper ? part.UpperTurns : part.LowerTurns;
                    if (turns == null) continue;
                    string end = upper ? (turns == zone.TopTurns ? "Head" : "Upper joint")
                        : turns == zone.ToeTurns ? "Toe" : zone.ToeTurns?.To == part.To ? "Toe and joint" : "Lower joint";
                    var closing = End(halves, turns, upper);
                    Annotate(closing, guide, "+" + turns.Turns.ToString("0.##", numbers) + " turns", "One continuous bar",
                        "Spacing enlarged", Mm(turns.To - turns.From) + " axial", "Depth from head",
                        turns.From.ToString("0.##", numbers) + "–" + Mm(turns.To));
                    yield return guide.Sketch(end + " · Closing turns", closing, "Cage " + cage.ToString("00", numbers), Height);
                }
            }
        }

        private static void Annotate(List<Primitive> lines, GuideRow guide, params string[] labels)
        {
            double step = (Height - 30.0) / (labels.Length - 1);
            for (int i = 0; i < labels.Length; i++) lines.Add(Text(134, Height - 15 - i * step, guide.Fit(labels[i], 113)));
        }

        private static List<Primitive> Elevation(ScheduleBar bar, StockHelix helix)
        {
            double depth = helix.Rise + helix.Offset;
            double scale = Math.Min(2 * Radius / bar.A.Value, (Height - 8) / depth);
            double top = (Height + depth * scale) / 2;
            var lines = new List<Primitive>();
            void Piece(bool next)
            {
                foreach (var segment in helix.Segments(next, 1 / scale))
                {
                    var points = segment.Points.Select(p => new Point2(Axis + p.X * scale, top - p.Y * scale)).ToArray();
                    lines.Add(new Polyline(default, points, false, segment.Front ? (next ? Lap : Front) : Back));
                }
            }
            Piece(false);
            if (helix.Lap > 0) Piece(true);
            if (helix.PitchStart is double first)
                Dimension(lines, 124, top - (first + bar.B.Value) * scale, top - first * scale);
            return lines;
        }

        private static List<Primitive> Plan(StockHelix helix)
        {
            // On a lap longer than one turn the entire circumference is shared in plan.
            double span = Math.Min(360, helix.LapAngle) * Math.PI / 180;
            double start = -(Math.PI + span) / 2;
            var centre = new Point2(Axis, Height / 2);
            var lines = new List<Primitive> { Circle(centre.X, centre.Y, Radius, Front) };
            if (span < 2 * Math.PI)
            {
                foreach (double angle in new[] { start, start + span })
                    lines.Add(Line(centre.X, centre.Y, centre.X + Radius * Math.Cos(angle),
                        centre.Y + Radius * Math.Sin(angle), Light));
                lines.Add(new Arc(default, centre, 16, start, span, Light));
            }
            lines.Add(new Arc(default, centre, Radius, start, span, Lap));
            return lines;
        }

        // Use the elevation's half turns, including its enlarged spacing for touching bars. The
        // adjacent pitched turn stays connected to the same bar. The labels give true depths.
        private static List<Primitive> End(IReadOnlyList<SpiralHalf> halves, SpiralExtraTurns turns, bool upper)
        {
            int take = (int)Math.Round(2 * turns.Turns) + 2;
            var crop = upper ? halves.Take(take).ToList() : halves.Skip(Math.Max(0, halves.Count - take)).ToList();
            double top = crop.First().From, depth = crop.Last().To - top;
            double radius = crop.SelectMany(h => h.Points).Max(p => Math.Abs(p.X));
            var lines = new List<Primitive>();
            foreach (var half in crop)
            {
                var points = half.Points.Select(p => new Point2(Axis + Radius * p.X / radius, Height - 8 + (p.Y + top) * (Height - 16) / depth));
                lines.Add(new Polyline(default, points.ToArray(), false, half.Front ? Front : Back));
            }
            return lines;
        }
    }
}
