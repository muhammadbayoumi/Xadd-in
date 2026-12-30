using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.window.pages;
using static mbi.rebarx.pages.GuideLines;

namespace mbi.rebarx.pages
{
    internal static class SpiralGuide
    {
        private const double Axis = 124, Width = 144;
        private static readonly StrokeStyle Front = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 2, SizeUnit.Device);
        private static readonly StrokeStyle Back = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, 1, SizeUnit.Device);
        private static readonly StrokeStyle Lap = new StrokeStyle(PileRoles.Lap, LineKind.Solid, Front.Width, SizeUnit.Device);
        // Device strokes export at the role's print weight. Only these sketches draw the lap as steel.
        private static readonly PrintPalette Steel = new PrintPalette(RebarXPrint.Palette.LayerPrefix, new[] { PileRoles.Spiral, PileRoles.Lap });
        private const double Figure = 12, Note = Figure * RebarXSheet2.UnderDimensionMm / RebarXSheet2.TextMm;

        internal static FactSection Scheduled(PileTypeSchedule type, CageZone zone, out ScheduleBar drawn, out bool showsLap)
        {
            drawn = null;
            showsLap = false;
            // Two cuts across a cage joint do not make an internal splice.
            var groups = zone.Placements.Where(p => !p.InCap).GroupBy(p => (p.From, p.To)).ToList();
            var stretch = groups.FirstOrDefault(g => g.Sum(p => p.PerPile) > 1) ?? groups.FirstOrDefault();
            if (stretch == null) return null;
            var bar = DetailsScene.StockBar(stretch.ToList());
            if (!(bar.A > bar.Bar) || !(bar.B > 0) || !bar.C.HasValue || bar.Length <= 0) return null;
            var next = stretch.OrderByDescending(p => p.Bar.Length).SelectMany(p => Enumerable.Repeat(p.Bar, p.PerPile)).Skip(1).FirstOrDefault();
            var helix = new StockHelix(bar, next == null ? 0 : zone.SpiralLap.GetValueOrDefault());
            drawn = bar;
            showsLap = helix.Lap > 0;
            var guide = new GuideRow(PileTables.Spiral, null, NumberFormatInfo.InvariantInfo, null);
            var sketches = new List<GuideSketch> { Cut(guide, bar, helix, next, zone) };

            foreach (var part in zone.SpiralStretches)
            {
                if (part.UpperTurns == null && part.LowerTurns == null) continue;
                var placed = groups.FirstOrDefault(g => g.Key.From == part.From && g.Key.To == part.To)?.First();
                if (placed == null || type.SpiralInsideDiameter == null) continue;
                var halves = SpiralWinding.Of(type, placed);
                int cage = 1 + type.Cages.TakeWhile(c => c.To <= part.From + BarCutting.Tolerance).Count();
                void End(SpiralExtraTurns turns, bool upper, string name)
                {
                    if (turns == null) return;
                    int count = (int)Math.Round(2 * turns.Turns);
                    var closing = (upper ? halves.Take(count) : halves.Skip(halves.Count - count)).ToList();
                    var lines = new List<Primitive>();
                    double radius = closing.SelectMany(h => h.Points).Max(p => Math.Abs(p.X));
                    double depth = closing.Last().To - closing.First().From;
                    foreach (var half in closing)
                    {
                        var points = half.Points.Select(p => new Point2(63 + 54 * p.X / radius,
                            58 + 48 * (p.Y + closing.First().From) / depth)).ToArray();
                        lines.Add(new Polyline(default, points, false, half.Front ? Front : Back));
                    }
                    lines.Add(Text(130, 44, turns.Turns.ToString("0.##", CultureInfo.InvariantCulture) + " closing turns"));
                    lines.Add(Text(130, 24, "Spacing enlarged"));
                    sketches.Add(guide.Sketch(name, lines, "Cage " + cage.ToString("00", CultureInfo.InvariantCulture), 68));
                }
                End(part.UpperTurns, true, part.UpperTurns == zone.TopTurns ? "Head" : "Upper joint");
                End(part.LowerTurns, false, part.LowerTurns == zone.ToeTurns ? "Toe" :
                    zone.ToeTurns?.To == part.To ? "Toe and joint" : "Lower joint");
            }

            var last = groups.Last().Last().Bar;
            string note = last.Length < bar.Length ? "Last bar " + BarLabels.Of(last.Mark, null, last.Length) + " mm." : null;
            return new FactSection(null, Array.Empty<Fact>(), note: note, sketches: sketches);
        }

        private static Label Centre(double x, double y, string words, bool vertical = false, double em = Figure)
            => new Label(default, new Point2(x, y), words, em * Label.CapHeightPerEm, SizeUnit.Device,
                LabelAlignment.Centre, vertical ? Math.PI / 2 : 0, Light.Role);

        private static void Across(List<Primitive> lines, double y, string words)
        {
            lines.Add(Line(52, y, 196, y, Light));
            foreach (int x in new[] { 52, 196 }) lines.Add(Line(x, y - 5, x, y + 5, Light));
            lines.Add(Centre(Axis, y + 12, words));
        }

        private static GuideSketch Cut(GuideRow guide, ScheduleBar bar, StockHelix h, ScheduleBar next, CageZone zone)
        {
            double scale = Width / bar.A.Value;
            double pitch = bar.B.Value * scale, rise = h.Rise * scale;
            double shown = h.Lap > 0 ? Math.Min(next.Length, h.PerTurn) : 0;
            double offset = h.Offset + 3 / scale;
            double extra = h.Lap > 0 ? Math.Max(0, (offset - h.LapRise + bar.B.Value) * scale) : 0;
            // Keep the notes centred on their dimensions, even for a fraction of a turn.
            string stock = DetailsScene.StockWords(bar);
            int split = stock.IndexOf(" PER ", StringComparison.Ordinal);
            var turns = guide.TextWidth(stock, Note) <= rise ? new[] { stock }
                : new[] { stock.Substring(0, split), stock.Substring(split + 1) };
            double span = Math.Max(guide.TextWidth(DetailsScene.RiseWords(h), Figure), turns.Max(t => guide.TextWidth(t, Note)));
            double over = Math.Max(0, (span - rise) / 2);
            double head = Math.Max(54, over + 8);
            int height = (int)Math.Ceiling(head + Math.Max(60, rise + Math.Max(extra, over)) + (h.Lap > 0 ? 190 : 12));
            double top = height - head, bottom = top - rise, middle = top - rise / 2;
            var lines = new List<Primitive>();
            Across(lines, top + 26, DetailsScene.AWords(bar));
            lines.Add(Centre(Axis, top + 14, DetailsScene.CentrelineWords(bar), em: Note));
            Dimension(lines, 21, bottom, top, 2);
            lines.Add(Centre(10, middle, DetailsScene.RiseWords(h), true));
            for (int i = 0; i < turns.Length; i++)
                lines.Add(Centre(30 + 12 * i, middle, turns[i], true, Note));
            double start = top - (h.PitchStart ?? Math.Max(0, h.Rise - bar.B.Value) / 2) * scale;
            if (rise >= pitch) Dimension(lines, 208, start - pitch, start);
            lines.Add(Centre(225, Math.Min(top - 18, start - Math.Min(rise, pitch) / 2), DetailsScene.PitchWords(bar), true));

            Point2 Piece(double from, double to, double shift, bool shared)
            {
                Point2 end = default;
                foreach (var segment in h.Segments(from, to, shift, 1 / scale))
                {
                    var points = segment.Points.Select(p => new Point2(Axis + p.X * scale, top - p.Y * scale)).ToArray();
                    lines.Add(new Polyline(default, points, false, shared ? Lap : segment.Front ? Front : Back));
                    end = points.Last();
                }
                return end;
            }

            Piece(0, bar.Length, 0, false);
            if (h.Lap > 0)
            {
                double from = bar.Length - h.Lap;
                // The plan carries the complete overlap even when the next cut stops inside it.
                var end = Piece(from, from + Math.Min(shown, h.Lap), offset, true);
                if (shown > h.Lap) end = Piece(bar.Length, from + shown, offset, false);
                if (shown < next.Length)
                {
                    Point2 At(double x, double y) => new Point2(end.X + x, end.Y + y);
                    lines.Add(new Polyline(default, new[] { At(0, 6), At(0, 2), At(-3, 1), At(3, -1), At(0, -2), At(0, -6) }, false, Strong));
                }
                Plan(lines, 108, h.LapAngle, BarLabels.SpiralLap(h.Lap, zone.SpiralLapInBars.Value), DetailsScene.LapGeometry(h));
            }
            return guide.Sketch(BarLabels.Of(bar.Mark, BarLabels.Bar(bar.Bar, bar.ShapeReference), null), lines, null, height, Steel);
        }

        private static void Plan(List<Primitive> lines, double y, double degrees, string words, string angle)
        {
            const double radius = 52, inner = radius - 8;
            var centre = new Point2(Axis, y);
            lines.Add(Circle(Axis, y, radius, Front));
            double start = -Math.PI / 2 - (degrees % 360) * Math.PI / 360;
            for (double left = degrees; left > 0; left -= 360)
                lines.Add(new Arc(default, centre, inner, start, Math.Min(360, left) * Math.PI / 180, Lap));
            double sweep = degrees * Math.PI / 180;
            if (angle != null)
                lines.Add(new Arc(default, centre, 22, start, Math.Min(sweep, 2 * Math.PI), Light));
            foreach (double a in new[] { start, start + sweep })
            {
                Point2 End(double r) => new Point2(Axis + r * Math.Cos(a), y + r * Math.Sin(a));
                if (angle != null) lines.Add(new Polyline(default, new[] { centre, End(inner - 5) }, false, Light));
                lines.Add(new Polyline(default, new[] { End(inner - 5), End(radius + 5) }, false, Strong));
            }
            if (angle == null) lines.Add(Line(Axis, y - 11, Axis, y - inner, Light));
            else lines.Add(Line(Axis, y - radius, Axis, y - 66, Light));
            lines.Add(Centre(Axis, angle == null ? y : y - 76, words));
            if (angle != null) lines.Add(Centre(Axis, y - 95, angle, em: Note));
        }

        internal static GuideSketch Help(GuideRow guide)
        {
            var lines = new List<Primitive>();
            var turns = Helix.Of(52, 196, 244, 32, 3);
            foreach (var points in turns.Back) lines.Add(new Polyline(default, points, false, Back));
            foreach (var points in turns.Front) lines.Add(new Polyline(default, points, false, Front));
            // The middle 120 degrees of a front half, matching the arc in plan.
            var overlap = turns.Front.Last().Skip(2).Take(9).Select(p => new Point2(p.X, p.Y - 6)).ToArray();
            lines.Add(new Polyline(default, overlap, false, Lap));
            Across(lines, 256, "A");
            Dimension(lines, 42, 148, 244);
            lines.Add(Text(2, 196, guide.Column(RebarXTables.Length).Header));
            Dimension(lines, 205, 196, 228);
            lines.Add(Text(215, 222, "B"));
            lines.Add(Text(215, 205, guide.Column(PileTables.Pitch).Header));
            lines.Add(Text(215, 157, guide.Column(PileTables.Bar).Header));
            lines.Add(Line(210, 157, 177, 166, Light));
            Plan(lines, 72, 120, "Lap", null);
            return guide.Sketch("A is the outside diameter and B is the pitch. Not to scale.", lines, null, 284, Steel);
        }
    }
}
