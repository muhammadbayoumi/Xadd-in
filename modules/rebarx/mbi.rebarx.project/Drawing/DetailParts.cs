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
        // Both ends use the same paper scale. Keep the intermediate steps for wide piles.
        internal static IReadOnlyList<double> Ratios { get; } = new double[] { 10, 15, 20, 25, 30, 40, 50, 100, 200 };

        // Plan the existing sheet first. Only the final pair can take the two finer scales.
        internal static IEnumerable<double> OriginalRatios => Ratios.Where(r => r >= 20);

        private const double TextMm = RebarXSheet2.TextMm;

        // A level's mark stands beside the drawing, 1 mm past the edge its line starts at, and its text starts 2.4 mm after the
        // mark's point (#2953, as ISO 129-1:2004's figure 58). The mark is 3.2 mm wide and 2.24 mm tall (s2:148-149). A column
        // of levels keeps the room it had with its marks at the far end: 6 mm and the longest text's estimate, which CAGE BOTTOM
        // and its level pass by 0.9 mm. A text stands over its line; its box is a line of Segoe UI, ascent and descent.
        internal const double Past = 1, TextPast = Past + HalfMark + GapMark;
        private const double RoomMm = 6;
        private const double GapMark = 2.4, HalfMark = 1.6, MarkTall = 2.24, OffLine = 0.3;

        /// <summary>The height of one line of the sheets' text with the band behind it, mm of paper.</summary>
        internal const double Line = (Label.AscentPerEm + Label.DescentPerEm) / Label.CapHeightPerEm * TextMm;

        // s2:274: levels nearer than this have their texts apart: the lowest one's hangs under its line.
        private const double Close = TextMm + 2.5;

        // s2:438-456: one callout's line under the last, its leader 0.25 mm and its dot 1 mm.
        internal const double RowMm = 5.2;
        private const double LeaderMm = 0.25, DotMm = 1, LeaderShort = 0.8, Bend = 3;

        /// <summary>How far each side of the pile its dashed box stands on the elevation, mm of paper: centred on the pile (the owner, 2026-12-29, #2953), inside the cut marks, which start 2 mm out.</summary>
        internal const double BoxOutMm = 1.5;

        /// <summary>The leaders', the level lines' and the detail boxes' strokes on paper.</summary>
        internal static readonly StrokeStyle Leader = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, LeaderMm, SizeUnit.Paper),
                                             LevelLine = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.35, SizeUnit.Paper),
                                             DetailBox = new StrokeStyle(PileRoles.Annotation, LineKind.Dashed, 0.35, SizeUnit.Paper);

        /// <summary>A text's width at most, mm of paper: 0.55 em a character of its longest line, over Segoe UI's own for a level or a view's name.</summary>
        internal static double Width(string text) => 0.55 * TextMm / Label.CapHeightPerEm * text.Split('\n').Max(line => line.Length);

        /// <summary>How far a column of levels reaches past the edge its lines start at, mm of paper: its room, with <paramref name="over"/> mm more where asked, or its printed words where they are longer.</summary>
        internal static double LevelsWidth(IEnumerable<LevelText> levels, double over = 0)
            => levels.Max(l => Math.Max(RoomMm + over + Width(l.Text), TextPast + SheetFont.PrintedMm(l.Text)));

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
        /// each solid mark's point on its own level and only the texts moved. A text stands over its line; the lowest hangs
        /// under its own where the level over it is close, and a text that would meet the one under it moves up. A hung
        /// level's mark, where the two lines are nearer than a mark is tall, points up from under its line. The marks stand
        /// <paramref name="past"/> mm past the edge and the texts start <see cref="TextPast"/> mm past it, and each line runs
        /// under its text to <paramref name="width"/> mm past the edge (<see cref="LevelsWidth"/>).
        /// </summary>
        internal static IEnumerable<Primitive> Levels(EntityRef entity, Paper paper, double edge, IEnumerable<LevelText> levels, double past = Past, double? width = null)
        {
            List<LevelText> down = levels.OrderByDescending(l => l.Y).ToList();
            double mark = edge + past + HalfMark;
            double end = edge + (width ?? LevelsWidth(down));
            int last = down.Count - 1;
            bool hung = Hung(down);
            bool under = hung && down[last - 1].Y - down[last].Y < MarkTall + OffLine;
            double foot = double.NegativeInfinity;      // the lowest a text's foot may stand
            for (int i = last; i >= 0; i--)
            {
                LevelText level = down[i];
                bool hangs = i == last && hung;
                yield return new Polyline(entity, new[] { paper.P(edge, level.Y), paper.P(end, level.Y) }, false, LevelLine);
                double side = hangs && under ? -MarkTall : MarkTall;
                yield return new Polygon(entity, new[] { paper.P(mark, level.Y), paper.P(mark - HalfMark, level.Y + side), paper.P(mark + HalfMark, level.Y + side) },
                                         null, PileRoles.Annotation, null, FillPattern.Opaque);
                double y = hangs ? level.Y - OffLine : Math.Max(level.Y + OffLine, foot);
                yield return new Label(entity, paper.P(edge + TextPast, y), level.Text, TextMm, SizeUnit.Paper,
                                       hangs ? LabelAlignment.TopLeft : LabelAlignment.BottomLeft, 0, PileRoles.Annotation);
                if (!hangs) foot = y + Tall(level.Text);
            }
        }

        /// <summary>The side cover, from the pile's face at (-face, y) in to the spiral, its figure left of the pile over a line (s2:444-446).</summary>
        internal static IEnumerable<Primitive> SideCover(EntityRef pile, Paper paper, double face, double y, double cover, double offset = 2)
        {
            double start = -face - offset, end = start - Width(Length(cover)), middle = (start + end) / 2;
            yield return new Dimension(pile, paper.P(-face, y), paper.P(-face + cover / paper.Ratio, y), 0, Length(cover), TextMm, SizeUnit.Paper,
                                       paper.P(middle, y), PileRoles.Annotation, DimensionTextSide.Above, false);
            yield return new Polyline(pile, new[] { paper.P(middle, y), paper.P(end, y) }, false, Leader);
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
        /// The callouts in the order of their marks from the top (the owner, 2026-12-29, #3126), each on one dot, chosen so that no leader
        /// crosses another; or null where no choice of dots does that. A leader is straight from its dot to the bend, so two keep their order
        /// between the bars and the words where they have it over the outermost bar. A ring is drawn right across the pile, and its dot can
        /// stand further in: its leader then passes under those of lower marks. The least total slope wins.
        /// </summary>
        /// <param name="type">The pile type's schedule, whose bars are in the marks' order.</param>
        /// <param name="callouts">What the detail names, with every place for its dots, mm of paper.</param>
        /// <param name="text">Where the words start, mm of paper from the axis.</param>
        /// <param name="first">The height of the first line's middle.</param>
        internal static IReadOnlyList<DetailCallout> InMarkOrder(PileTypeSchedule type, IEnumerable<DetailCallout> callouts, double text, double first)
        {
            const double apart = 1, steps = 6;      // mm between two leaders over the outermost bar; places tried on a ring, out to in
            var ranks = type.Bars.Select((bar, i) => (bar.Mark, i)).ToDictionary(b => b.Mark, b => b.i);
            var rings = new HashSet<string>(type.Rings.Select(r => r.Mark));
            List<DetailCallout> rows = callouts.OrderBy(c => ranks.TryGetValue(c.Entity.Key, out int rank) ? rank : int.MaxValue).ToList();
            if (rows.Count == 0) return rows;
            double edge = rows.Min(c => c.X), bend = text - Bend, row = first;
            // For each row, its dots with the height of the leader over the edge, and the cheapest way down to each.
            var ways = new List<(DetailCallout Dot, double Over, double Cost, int From)[]>();
            foreach (DetailCallout callout in rows)
            {
                double at = row;
                double[] heights = callout.Places.SelectMany(p => p.High - p.Low < apart ? new[] { (p.Low + p.High) / 2 }
                    : new[] { Math.Min(Math.Max(at, p.Low), p.High) }.Concat(Enumerable.Range(0, 1 + (int)((p.High - p.Low) / apart)).Select(i => p.High - i * apart))).Distinct().ToArray();
                double[] across = rings.Contains(callout.Entity.Key) ? Enumerable.Range(0, (int)steps).Select(i => callout.X * (1 - i / steps)).ToArray() : new[] { callout.X };
                var before = ways.LastOrDefault();
                var here = new List<(DetailCallout Dot, double Over, double Cost, int From)>();
                foreach (double y in heights)
                    foreach (double x in across)
                    {
                        double over = x >= edge ? y : y + (at - y) * (edge - x) / (bend - x), cost = Math.Abs(y - at) + (callout.X - x) * 0.1;
                        int from = -1;
                        if (before != null)
                        {
                            for (int i = 0; i < before.Length; i++)
                                if (before[i].Over - over >= apart - 1e-9 && (from < 0 || before[i].Cost < before[from].Cost)) from = i;
                            if (from < 0) continue;
                            cost += before[from].Cost;
                        }
                        here.Add((new DetailCallout(callout.Entity, callout.Words, x, new[] { (y, y) }), over, cost, from));
                    }
                if (here.Count == 0) return null;
                ways.Add(here.ToArray());
                row -= RowMm * callout.Words.Split('\n').Length;
            }
            var chosen = new DetailCallout[rows.Count];
            int pick = Array.IndexOf(ways[rows.Count - 1], ways[rows.Count - 1].OrderBy(w => w.Cost).First());
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                chosen[i] = ways[i][pick].Dot;
                pick = ways[i][pick].From;
            }
            return chosen;
        }

        // A tall stack may show several more bar ends. Order their rows by the actual
        // dots, leaving enough rows under each for the remainder. All slopes start at
        // the face and end at the same bend, so they keep that order across the gap. A dot
        // lower than under, the top of a level's words beside the face, has its leader rise
        // over them inside the pile first.
        internal static IEnumerable<Primitive> OrderedCallouts(Paper paper, double face, double text, double first,
                                                               double spare, IEnumerable<DetailCallout> callouts,
                                                               double under = double.NegativeInfinity)
        {
            double row = first;
            var dots = new List<(DetailCallout Name, double At)>();
            foreach (var name in callouts)
            {
                double at = name.Places.Select(p => Math.Min(Math.Max(row, p.Low), p.High))
                                .OrderByDescending(y => dots.All(d => Math.Abs(d.At - y) >= DotMm))
                                .ThenBy(y => Math.Abs(y - row)).First();
                dots.Add((name, at));
                row -= name.Words.Split('\n').Length * RowMm;
            }
            row = first;
            // A dot that the raised leaders would pass rises with them, so that none crosses it at the face.
            var levels = dots.Select(d => d.At).Distinct().OrderBy(at => at).ToList();
            int below = levels.Count(at => at < under);
            while (below > 0 && below < levels.Count && levels[below] < under + 0.5 * below + 0.3) below++;
            double raised = below == 0 ? double.NegativeInfinity : levels[below - 1];
            double rise = dots.Where(d => d.At <= raised).Select(d => d.Name.X).DefaultIfEmpty().Max();
            foreach (var level in dots.GroupBy(d => d.At).OrderByDescending(g => g.Key))
            {
                double dot = level.Key;
                double drop = Math.Min(spare, Math.Max(0, row - dot));
                row -= drop;
                spare -= drop;
                var left = level.OrderBy(d => d.Name.X).First().Name;
                yield return new Marker(left.Entity, paper.P(left.X, dot), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation);
                yield return new Polyline(left.Entity, dot <= raised
                    ? new[] { paper.P(left.X, dot), paper.P(rise, dot), paper.P(face, under + 0.5 * below--), paper.P(text - Bend, row), paper.P(text - LeaderShort, row) }.Distinct().ToArray()
                    : dot == row
                    ? new[] { paper.P(left.X, dot), paper.P(text - LeaderShort, row) }
                    : new[] { paper.P(left.X, dot), paper.P(face, dot), paper.P(text - Bend, row), paper.P(text - LeaderShort, row) }, false, Leader);
                foreach (var item in level)
                {
                    var name = item.Name;
                    if (name.X > left.X)
                        yield return new Marker(name.Entity, paper.P(name.X, dot), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation);
                    foreach (string line in name.Words.Split('\n'))
                    {
                        yield return new Label(name.Entity, paper.P(text, row), line, TextMm, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation);
                        row -= RowMm;
                    }
                }
            }
        }

        /// <summary>
        /// The spiral's stretches between two depths, mm, as true helixes about x = 0 with the cut-off at y = 0
        /// (<see cref="Helix"/>): each half turn that ends inside, its front at the bar's width at the scale and its back
        /// dashed; and each stretch's callout, its dots where a front half ends. With <paramref name="turns"/>, a callout also names
        /// the extra turns drawn in its stretch.
        /// </summary>
        internal static (List<Primitive> Lines, List<DetailCallout> Callouts) Spiral(PileTypeSchedule type, Paper paper, double from, double to, bool turns = false, EndNotes shown = null)
        {
            var lines = new List<Primitive>();
            var callouts = new List<DetailCallout>();
            foreach ((BarPlacement bar, IReadOnlyList<string> marks) in PileScenes.SpiralStretches(type))
            {
                double dot = PileScenes.SpiralRadius(type, bar), pitch = bar.Bar.B.Value;
                var entity = new EntityRef(PileEntities.Bar, bar.Mark);
                var places = new List<(double Low, double High)>();
                foreach (SpiralHalf half in SpiralWinding.Of(type, bar))
                {
                    if (half.From < from - BarCutting.Tolerance || half.To > to + BarCutting.Tolerance) continue;
                    lines.Add(new Polyline(entity, half.Points.Select(p => paper.M(p.X, p.Y)).ToArray(), false,
                                           new StrokeStyle(PileRoles.Spiral, half.Front ? LineKind.Solid : LineKind.Dashed,
                                                           bar.Bar.Bar / paper.Ratio * (half.Front ? 1 : Helix.BackShare), SizeUnit.Paper)));
                    if (half.Front && (places.Count == 0 || half.Points.Last().X == dot))
                    {
                        // A short stretch can show only a partial turn. Use its real end for the leader.
                        dot = half.Points.Last().X;
                        places.Add((-half.To / paper.Ratio, -half.To / paper.Ratio));
                    }
                }
                if (places.Count > 0)
                {
                    // The elevation names all cage bars, but omits the cap spiral. Only the head can name it there.
                    bool toe = from > 0 && to >= type.Row.CageLength - BarCutting.Tolerance;
                    var names = bar.InCap ? marks : new[] { toe ? marks.Last() : marks.First() };
                    string extra = turns ? SpiralWinding.Within(type, bar, from, to, shown) : null;
                    callouts.Add(new DetailCallout(entity, BarLabels.Of(names, null, bar.Bar.Bar, type.ShapeReference, pitch, null) + (extra == null ? "" : " " + extra),
                                                   dot / paper.Ratio, places));
                }
            }
            return (lines, callouts);
        }

        // A boundary ring belongs to the zone that placed it (#1532, #1459). The rings hold the one in the pile cap; the gaps are the pile's (#2858).
        internal static (IReadOnlyList<string> Marks, CageRing[] Rings, string First, string Last) RingZone(PileTypeSchedule type, RingZoneRow zone)
        {
            CageZone made = type.Zones.First(z => z.Table == PileTables.Rings && z.Row == zone.Row);
            CageRing[] rings = made.Placements == null ? Array.Empty<CageRing>() : type.Rings.Where(r => made.Placements.Contains(r.Placement)).ToArray();
            var gaps = BarLabels.RingGaps(rings.Where(r => !r.Placement.InCap).Select(r => r.At).ToArray(), zone.Spacing);
            return (made.Marks, rings, gaps.First, gaps.Last);
        }

        /// <summary>
        /// For a crowded elevation, consecutive rings of one mark across cages, counting the gap from the preceding ring in this zone. A lone first ring has none
        /// there and takes the gap to the next one: spread evenly, the rings stand closer than the spacing typed.
        /// </summary>
        internal static IEnumerable<(string Mark, CageRing[] Rings, string First, string Last)> RingRuns(PileTypeSchedule type, RingZoneRow zone)
            => RingRuns(RingZone(type, zone).Rings, zone.Spacing);

        /// <summary>Split one zone by depth, keeping separate runs even when a mark returns.</summary>
        internal static IEnumerable<(string Mark, CageRing[] Rings, string First, string Last)> RingRuns(IEnumerable<CageRing> placed, double spacing)
        {
            var rings = placed.OrderBy(r => r.At).ToArray();
            int start = 0;
            while (start < rings.Length)
            {
                int end = start + 1;
                while (end < rings.Length && rings[end].Mark == rings[start].Mark) end++;
                int above = Math.Max(0, start - 1), below = Math.Max(end, 2);
                var gaps = BarLabels.RingGaps(rings.Skip(above).Take(below - above).Select(r => r.At).ToArray(), spacing);
                yield return (rings[start].Mark, rings.Skip(start).Take(end - start).ToArray(), gaps.First, gaps.Last);
                start = end;
            }
        }

        /// <summary>
        /// Consecutive rings of one mark in one cage. The first cage reaching a ring owns it, including in a joint.
        /// Only gaps between rings of this run count, so a lone ring has no spacing.
        /// </summary>
        internal static IEnumerable<(string Mark, CageRing[] Rings, string First, string Last)> CageRuns(PileTypeSchedule type, RingZoneRow zone)
        {
            var rings = RingZone(type, zone).Rings.OrderBy(r => r.At).ToArray();
            int start = 0;
            while (start < rings.Length)
            {
                // Where all main bars stop short, rings below them have no matching cage.
                var cage = type.Cages.FirstOrDefault(c => c.To + BarCutting.Tolerance >= rings[start].At);
                int end = start + 1;
                while (end < rings.Length && rings[end].Mark == rings[start].Mark &&
                       (cage == null || rings[end].At <= cage.To + BarCutting.Tolerance)) end++;
                var run = rings.Skip(start).Take(end - start).ToArray();
                var gaps = BarLabels.RingGaps(run.Select(r => r.At).ToArray(), zone.Spacing);
                yield return (run[0].Mark, run, run.Length == 1 ? null : gaps.First, gaps.Last);
                start = end;
            }
        }

        /// <summary>
        /// The rings the core stands between two depths, mm, each a line across at its bar's width at the scale, and the
        /// full count and first gap of each cage run in view. With gaps, a short last gap too, on a line of its own, if both its
        /// rings are drawn.
        /// </summary>
        internal static (List<Primitive> Lines, List<DetailCallout> Callouts) Rings(PileTypeSchedule type, Paper paper, double from, double to, bool gaps = false, EndNotes shown = null)
        {
            var lines = new List<Primitive>();
            var callouts = new List<DetailCallout>();
            foreach (RingZoneRow zone in type.RingZones)
            foreach (var placed in CageRuns(type, zone))
            {
                List<CageRing> rings = placed.Rings.Where(r => r.At >= from && r.At <= to).ToList();
                if (rings.Count == 0) continue;
                foreach (CageRing ring in rings)
                    lines.Add(new Polyline(new EntityRef(PileEntities.Bar, ring.Mark), new[] { paper.M(-ring.Diameter / 2, -ring.At), paper.M(ring.Diameter / 2, -ring.At) },
                                           false, new StrokeStyle(PileRoles.Ring, LineKind.Solid, ring.Bar / paper.Ratio, SizeUnit.Paper)));
                string words = BarLabels.Of(new[] { placed.Mark }, placed.Rings.Length, zone.Bar, type.ShapeReference, null, null);
                if (placed.First != null) words += " @" + placed.First;
                if (gaps && placed.Last != null && (rings.Last().At == placed.Rings.Last().At ||
                    zone.To < type.Row.CageLength && rings.First().At == placed.Rings.First().At))
                {
                    words += "\nLAST " + placed.Last;
                    shown?.Gaps.Add((placed.Rings.Last(), placed.Last));
                }
                callouts.Add(new DetailCallout(new EntityRef(PileEntities.Bar, placed.Mark), words,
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
            var bars = type.Lines.SelectMany(line => line.Bars.Where(b => b.From <= at && at <= b.To)
                                                 .GroupBy(b => b.Run).Select(run => run.First()));
            var held = SectionScene.PlacesAt(type, at, bars);
            return held.SelectMany((here, k) => SectionScene.Around(type, here, type.Layout.AngleAt(at, k, held.Count)))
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

        // Mostly figures and spaces, about 0.48 em per character. Allow 0.50 em.
        internal double Width => DetailParts.Width(Words) * 10 / 11;

        // Keep the marks together and put the count and size below them only when needed.
        internal DetailCallout Fit(double width)
        {
            if (Width <= width) return this;
            // Keep the closing turns with the mark when the pitch needs its own line.
            DetailCallout under = TurnsUnder(width);
            if (under != this) return under.Fit(width);
            const string separator = " \u00B7 ";
            int i = Words.IndexOf(separator, StringComparison.Ordinal);
            if (i < 0) return this;
            return new DetailCallout(Entity, Words.Substring(0, i) + "\n" + Words.Substring(i + separator.Length), X, Places);
        }

        /// <summary>Prefer the mark and turns on one line even when the whole callout cannot fit.</summary>
        internal DetailCallout TurnsUnder(double width)
        {
            int turns = Width <= width ? -1 : Words.IndexOf(" +", StringComparison.Ordinal);
            if (turns < 0) return this;
            var under = new DetailCallout(Entity, Words.Substring(0, turns) + "\n" + Words.Substring(turns + 1), X, Places);
            const string separator = " \u00B7 ";
            int size = Words.IndexOf(separator, StringComparison.Ordinal);
            if (size > 0 && size < turns)
            {
                // Keep the cap spiral's shared size and pitch beside both marks when the turns wrap.
                if (Words.IndexOf(',', 0, size) >= 0 && under.Width <= width) return under;
                string first = Words.Substring(0, size) + Words.Substring(turns);
                string second = Words.Substring(size + separator.Length, turns - size - separator.Length);
                var stacked = new DetailCallout(Entity, first + "\n" + second, X, Places);
                if (stacked.Width <= width) return stacked;
            }
            return under;
        }

        internal double X { get; }

        internal IReadOnlyList<(double Low, double High)> Places { get; }
    }
}
