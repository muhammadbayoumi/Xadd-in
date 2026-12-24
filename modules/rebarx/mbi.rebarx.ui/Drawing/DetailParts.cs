using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// What sheet 2's details of a pile's end are drawn with (#1359): their paper, their levels in one column, and their
    /// callouts. "s2" is docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 7).
    /// </summary>
    internal static class DetailParts
    {
        private const double TextMm = RebarXSheet2.TextMm;

        // s2:148-149, :290-297: a level's text ends 2.4 mm before its mark's point, and stands over its line; the mark is
        // 3.2 mm wide and 2.24 mm tall, 2 mm past the longest text. A text's box is a line of Segoe UI, ascent and descent.
        internal const double Past = 2;
        private const double GapMark = 2.4, HalfMark = 1.6, MarkTall = 2.24, OffLine = 0.3, Line = (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm * TextMm;

        // s2:274: levels nearer than this have their texts apart: the lowest one's hangs under its line.
        private const double Close = TextMm + 2.5;

        // s2:438-456: one callout's line under the last, its leader 0.25 mm and its dot 1 mm.
        internal const double RowMm = 5.2;
        private const double LeaderMm = 0.25, DotMm = 1, LeaderShort = 0.8, Bend = 3;

        /// <summary>The leaders', the level lines' and the detail boxes' strokes on paper.</summary>
        internal static readonly StrokeStyle Leader = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, LeaderMm, SizeUnit.Paper),
                                             LevelLine = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.35, SizeUnit.Paper),
                                             DetailBox = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 0.35, SizeUnit.Paper);

        /// <summary>A text's width at most, mm of paper: 0.55 em a character of its longest line, over Segoe UI's own for a level or a view's name.</summary>
        internal static double Width(string text) => 0.55 * TextMm / Label.CapHeightPerEm * text.Split('\n').Max(line => line.Length);

        /// <summary>How far a column of levels reaches past the edge its lines start at, mm of paper.</summary>
        internal static double LevelsWidth(IEnumerable<LevelText> levels, double past = Past) => past + levels.Max(l => Width(l.Text)) + GapMark + HalfMark;

        /// <summary>How far under its line the lowest level's text hangs, mm of paper; 0 where it stands over it.</summary>
        internal static double Hangs(IReadOnlyList<LevelText> levels)
        {
            LevelText[] down = levels.OrderByDescending(l => l.Y).ToArray();
            return Hung(down) ? OffLine + Tall(down[down.Length - 1].Text) : 0;
        }

        /// <summary>Where the highest level's text ends, mm of paper over the cut-off; negative infinity with no level.</summary>
        internal static double LevelsTop(IReadOnlyList<LevelText> levels)
        {
            LevelText[] down = levels.OrderByDescending(l => l.Y).ToArray();
            bool hung = Hung(down);
            double foot = double.NegativeInfinity;
            for (int i = down.Length - 1; i >= 0; i--)
                if (!(hung && i == down.Length - 1)) foot = Math.Max(down[i].Y + OffLine, foot) + Tall(down[i].Text);
            return foot;
        }

        // Whether the lowest of the levels, highest first, hangs under its line: the one over it is close, by a line more for each more line it has.
        private static bool Hung(IReadOnlyList<LevelText> down)
            => down.Count > 1 && down[down.Count - 2].Y - down[down.Count - 1].Y < Close + Tall(down[down.Count - 1].Text) - Line;

        // How tall a text's box is, mm of paper.
        private static double Tall(string text) => Line * text.Split('\n').Length;

        /// <summary>A length as the sheet writes it: whole mm, or to two decimals, no separator (#1560's F).</summary>
        internal static string Length(double mm) => mm.ToString("0.##", CultureInfo.InvariantCulture);

        /// <summary>
        /// The levels, in one column right of <paramref name="edge"/> (the owner's round 2, note 2, #1230 -7905370459; s2:290):
        /// each filled mark's point on its own level and only the texts moved. A text stands over its line; the lowest hangs
        /// under its own where the level over it is close, and a text that would meet the one under it moves up. A hung
        /// level's mark, where the two lines are nearer than a mark is tall, points up from under its line. The longest text
        /// starts <paramref name="past"/> mm past the edge.
        /// </summary>
        internal static IEnumerable<Primitive> Levels(EntityRef entity, Paper paper, double edge, IEnumerable<LevelText> levels, double past = Past)
        {
            List<LevelText> down = levels.OrderByDescending(l => l.Y).ToList();
            double mark = edge + LevelsWidth(down, past) - HalfMark;
            int last = down.Count - 1;
            bool hung = Hung(down);
            bool under = hung && down[last - 1].Y - down[last].Y < MarkTall + OffLine;
            double foot = double.NegativeInfinity;      // the lowest a text's foot may stand
            for (int i = last; i >= 0; i--)
            {
                LevelText level = down[i];
                bool hangs = i == last && hung;
                yield return new Polyline(entity, new[] { paper.P(edge, level.Y), paper.P(mark + HalfMark, level.Y) }, false, LevelLine);
                double side = hangs && under ? -MarkTall : MarkTall;
                yield return new Polygon(entity, new[] { paper.P(mark, level.Y), paper.P(mark - HalfMark, level.Y + side), paper.P(mark + HalfMark, level.Y + side) },
                                         null, PileRoles.Annotation, null);
                double y = hangs ? level.Y - OffLine : Math.Max(level.Y + OffLine, foot);
                yield return new Label(entity, paper.P(mark - GapMark, y), level.Text, TextMm, SizeUnit.Paper,
                                       hangs ? LabelAlignment.TopRight : LabelAlignment.BottomRight, 0, PileRoles.Annotation);
                if (!hangs) foot = y + Tall(level.Text);
            }
        }

        /// <summary>
        /// The callouts, one under the other from <paramref name="first"/> down, their texts at <paramref name="text"/> (s2:438-456).
        /// Each leader runs level where its dot can stand at its text's height, and else slopes from the nearest place for it. Words
        /// on two lines have it at their first.
        /// </summary>
        internal static IEnumerable<Primitive> Callouts(Paper paper, double text, double first, IEnumerable<DetailCallout> callouts)
        {
            double row = first;
            foreach (DetailCallout callout in callouts)
            {
                double at = row;
                double dot = callout.Places.Select(p => Math.Min(Math.Max(at, p.Low), p.High)).OrderBy(y => Math.Abs(y - at)).First();
                yield return new Marker(callout.Entity, paper.P(callout.X, dot), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation);
                yield return new Polyline(callout.Entity, Math.Abs(dot - row) < 1e-9
                                              ? new[] { paper.P(callout.X, row), paper.P(text - LeaderShort, row) }
                                              : new[] { paper.P(callout.X, dot), paper.P(text - Bend, row), paper.P(text - LeaderShort, row) }, false, Leader);
                foreach (string line in callout.Words.Split('\n'))
                {
                    yield return new Label(callout.Entity, paper.P(text, row), line, TextMm, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation);
                    row -= RowMm;
                }
            }
        }

        /// <summary>
        /// The spiral's stretches between two depths, mm, as true helixes about x = 0 with the cut-off at y = 0
        /// (<see cref="Helix"/>): each half turn that ends inside, its front at the bar's width at the scale and its back
        /// dashed; and each stretch's callout, its dots where a front half ends.
        /// </summary>
        internal static (List<Primitive> Lines, List<DetailCallout> Callouts) Spiral(PileTypeSchedule type, Paper paper, double from, double to)
        {
            var lines = new List<Primitive>();
            var callouts = new List<DetailCallout>();
            foreach ((ScheduleBar bar, IReadOnlyList<string> marks) in PileScenes.SpiralStretches(type))
            {
                double radius = PileScenes.SpiralRadius(type, bar), pitch = bar.B.Value, end = Math.Min(bar.To, to) + BarCutting.Tolerance;
                var entity = new EntityRef(PileEntities.Bar, bar.Mark);
                var places = new List<(double Low, double High)>();
                int turns = (int)Math.Floor((end - bar.From) / pitch) + 1;
                if (turns < 1) continue;
                (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(-radius, radius, -bar.From, pitch, turns);
                for (int half = 0; half < 2 * turns; half++)
                {
                    double starts = bar.From + half * pitch / 2, ends = starts + pitch / 2;
                    if (starts < from - BarCutting.Tolerance || ends > end) continue;
                    bool isFront = half % 2 == 0;
                    lines.Add(new Polyline(entity, (isFront ? front : back)[half / 2].Select(p => paper.M(p.X, p.Y)).ToArray(), false,
                                           new StrokeStyle(PileRoles.Spiral, isFront ? LineKind.Solid : LineKind.Dashed,
                                                           bar.Bar / paper.Ratio * (isFront ? 1 : Helix.BackShare), SizeUnit.Paper)));
                    if (isFront) places.Add((-ends / paper.Ratio, -ends / paper.Ratio));
                }
                double dot = radius;
                if (bar.To <= end)
                {
                    var last = Helix.LastPart(radius, bar.From, bar.To, pitch, type.Row.CageLength);
                    if (last.Length > 0 && -last[0].Y >= from - BarCutting.Tolerance)
                    {
                        bool frontPart = last[0].X < 0;
                        lines.Add(new Polyline(entity, last.Select(p => paper.M(p.X, p.Y)).ToArray(), false,
                                               new StrokeStyle(PileRoles.Spiral, frontPart ? LineKind.Solid : LineKind.Dashed,
                                                               bar.Bar / paper.Ratio * (frontPart ? 1 : Helix.BackShare), SizeUnit.Paper)));
                        if (places.Count == 0)
                        {
                            dot = last.Last().X;
                            places.Add((-bar.To / paper.Ratio, -bar.To / paper.Ratio));
                        }
                    }
                }
                if (places.Count > 0)
                    callouts.Add(new DetailCallout(entity, BarLabels.Of(marks, null, bar.Bar, type.ShapeReference, pitch, null), dot / paper.Ratio, places));
            }
            return (lines, callouts);
        }

        /// <summary>
        /// The rings the core stands between two depths, mm, each a line across at its bar's width at the scale, and the
        /// callout of each ring zone that has one there.
        /// </summary>
        internal static (List<Primitive> Lines, List<DetailCallout> Callouts) Rings(PileTypeSchedule type, Paper paper, double from, double to)
        {
            var lines = new List<Primitive>();
            var callouts = new List<DetailCallout>();
            foreach (RingZoneRow zone in type.RingZones)
            {
                IReadOnlyList<string> marks = type.Zones.First(z => z.Table == PileTables.Rings && z.Row == zone.Row).Marks;
                if (marks == null) continue;
                List<CageRing> rings = type.Rings.Where(r => marks.Contains(r.Mark) && r.At >= from && r.At <= to).ToList();
                if (rings.Count == 0) continue;
                foreach (CageRing ring in rings)
                    lines.Add(new Polyline(new EntityRef(PileEntities.Bar, ring.Mark), new[] { paper.M(-ring.Diameter / 2, -ring.At), paper.M(ring.Diameter / 2, -ring.At) },
                                           false, new StrokeStyle(PileRoles.Ring, LineKind.Solid, ring.Bar / paper.Ratio, SizeUnit.Paper)));
                int count = type.Bars.Where(b => marks.Contains(b.Mark)).Sum(b => b.PerPile);
                callouts.Add(new DetailCallout(new EntityRef(PileEntities.Bar, rings[0].Mark),
                                               BarLabels.Of(marks, count, zone.Bar, type.ShapeReference, zone.Spacing, null),
                                               rings[0].Diameter / 2 / paper.Ratio, new[] { (-rings[0].At / paper.Ratio, -rings[0].At / paper.Ratio) }));
            }
            return (lines, callouts);
        }

        /// <summary>
        /// The longitudinal bars that hold a depth, mm, seen from the side: each at its place round the cage, as the sections
        /// place them (<see cref="SectionScene.Around"/>), the bars of a bundle side by side at one place, x from the axis. A
        /// bar and the one behind it share an x.
        /// </summary>
        internal static List<(CageBar Bar, double X)> BarsAt(PileTypeSchedule type, double at)
        {
            // Two different runs on a line can both reach cut-off. A stock splice within one run
            // still counts once, even if both its pieces cross the section.
            List<List<CageBar>> held = type.Lines.SelectMany(line => line.Bars.Where(b => b.From <= at && at <= b.To)
                                                      .GroupBy(b => b.Run).Select(run => run.First()))
                                                 .GroupBy(b => b.Place).Select(here => here.ToList()).ToList();
            return held.SelectMany((here, k) => SectionScene.Around(type, here, Math.PI / 2 - 2 * Math.PI * k / held.Count))
                       .Select(b => (b.Bar, b.Radius * Math.Cos(b.Angle))).ToList();
        }

        /// <summary>
        /// The callouts of the bars <see cref="BarsAt"/> gives, one for each size: their marks and how many bar lines hold them,
        /// its dot anywhere on the bar furthest right, between two heights on paper.
        /// </summary>
        internal static IEnumerable<DetailCallout> BarCallouts(PileTypeSchedule type, Paper paper, List<(CageBar Bar, double X)> bars, double low, double high)
            => bars.GroupBy(b => b.Bar.Bar).Select(size =>
            {
                string[] marks = size.Select(b => b.Bar.Mark).Distinct().OrderBy(m => m, StringComparer.Ordinal).ToArray();
                (CageBar right, double x) = size.OrderByDescending(b => b.X).First();
                return new DetailCallout(new EntityRef(PileEntities.Bar, right.Mark), BarLabels.Of(marks, size.Count(), size.Key, type.ShapeReference, null, null),
                                         x / paper.Ratio, new[] { (low, high) });
            });

        /// <summary>A detail's paper at 1:Ratio: its scene is in metres, with the pile's axis at x = 0 and the cut-off at y = 0.</summary>
        internal readonly struct Paper
        {
            internal Paper(double ratio) => Ratio = ratio;

            internal double Ratio { get; }

            /// <summary>A millimetre of paper, in the scene's metres.</summary>
            internal double Mm => Ratio / 1000;

            /// <summary>A place given in mm of paper.</summary>
            internal Point2 P(double x, double y) => new Point2(x * Mm, y * Mm);

            /// <summary>A place given in the model's mm.</summary>
            internal Point2 M(double x, double y) => new Point2(x / 1000, y / 1000);
        }
    }

    /// <summary>One level of a detail: its text and its height on paper, mm over the cut-off.</summary>
    internal readonly struct LevelText
    {
        internal LevelText(string text, double y)
        {
            Text = text;
            Y = y;
        }

        internal string Text { get; }

        internal double Y { get; }
    }

    /// <summary>One callout of a detail: its words, and the x and the heights, mm of paper, where its dot may stand.</summary>
    internal sealed class DetailCallout
    {
        internal DetailCallout(EntityRef entity, string words, double x, IReadOnlyList<(double Low, double High)> places)
        {
            Entity = entity;
            Words = words;
            X = x;
            Places = places;
        }

        internal EntityRef Entity { get; }

        internal string Words { get; }

        internal double X { get; }

        internal IReadOnlyList<(double Low, double High)> Places { get; }
    }
}
