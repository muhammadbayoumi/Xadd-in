using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// DETAIL: PILE HEAD, at the top of sheet 2's middle column (#1359): the pile's head in its cap, true to scale. It is rev
    /// 7's cap section (step 10's cap_detail(), docs/rebarx/pages/2026-12-18-drawing-sheet-by-sheet/build.py:165-218, cited as
    /// "s10", as docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, "s2", changes it): the cap between its break lines,
    /// the main bars going up into it, the spiral as its true helix, the first ring, the cap's thickness and the bars'
    /// projection dimensioned, and CAP TOP, CUT-OFF and SOFFIT in one column. Every size comes from the schedule. A type
    /// without a cap is drawn the same, its bars standing free over the cut-off.
    /// </summary>
    internal static class HeadDetailScene
    {
        /// <summary>The detail's name, here and on the elevation (s2:224).</summary>
        internal const string Name = "DETAIL: PILE HEAD";

        // Down the slot, mm: over the highest level, room for its text or the breaks; under the pile's break, the name.
        private const double TopMm = 7, FootMm = 11;

        // Across, mm: left of the break, the thickness's dimension 8 mm out (s10:201) and its text; the least of the cap
        // drawn beside the pile, for the projection's dimension 10 mm out from the bars (s10:204).
        private const double LeftMm = 16, ThicknessOutMm = 8, ProjectionOutMm = 10, SpiralOutMm = 3.4, BesideMm = 17;

        // What more of a cap is drawn beside the pile where PILE CAP stands over it on one line, 19.5 mm long, clear of the break.
        private const double ThinBesideMm = 4;

        // The least of the pile drawn under the cut-off, mm of the model: rev 7's 300 (CAP_BELOW). More is drawn where the
        // slot has the room, until the callouts beside it end level with the pile's break.
        private const double LeastBelow = 300, PileMm = 30;

        // The least room over the cut-off that the bars are cut short to stand in, mm of paper. This session's own size.
        private const double LeastAboveMm = 10;

        // From the pile's face to the line of its embedment, and how far over the break its side cover stands, mm of paper.
        private const double EmbedmentOutMm = 7, CoverUpMm = 6;

        // The callouts, mm: their texts right of the pile's face, the first this far under the soffit, clear of its hung text.
        private const double CalloutOutMm = 7, CalloutDownMm = 5;

        // What a cap with a break line keeps over the bars, mm: 3 clear of them, the break, and the 8 PILE CAP takes under the top.
        // The break is two zigzags GapMm apart, each going ZigMm up and down. This session's own sizes.
        private const double PlainMm = 17, GapMm = 3, ZigMm = 1.5, NameMm = 8;

        /// <summary>The scale and the extents the detail is drawn with in its slot.</summary>
        internal sealed class Plan
        {
            /// <summary>The scale, as 1:this.</summary>
            internal double Ratio;

            /// <summary>Half the cap's drawn width, or the pile's where there is no cap, mm of paper.</summary>
            internal double Half;

            /// <summary>Space from the start of the bar text to the right edge, mm of paper.</summary>
            internal double BarWidth;

            /// <summary>Room for the ties when the stack uses its extra height for wrapping.</summary>
            internal double TieWidth = double.PositiveInfinity;

            /// <summary>Whether to keep the callouts in dot order on a refitted sheet.</summary>
            internal bool Ordered;

            /// <summary>How much of the pile is drawn under the cut-off, mm of the model.</summary>
            internal double Below;

            /// <summary>Room for the bars above the cut-off, mm of the model; 0 where the callouts under it take the whole slot.</summary>
            internal double Above;

            /// <summary>How much of the cap over the bars a break line leaves out, mm of paper; 0 for a whole cap.</summary>
            internal double Cut;

            /// <summary>How far the slot's foot stands under the cut-off, mm of paper.</summary>
            internal double Foot;

            /// <summary>Whether the spiral's callout says its extra turns, on a line more.</summary>
            internal bool Turns;

            /// <summary>Whether the rings' callouts say a short last gap, on a line more.</summary>
            internal bool Gaps;
        }

        /// <summary>
        /// How the detail is drawn in a slot of the size given. At each scale at least as large as the elevation's (#1893),
        /// try a whole cap before a break through the plain part above the bars. Smaller scales are a last resort.
        /// The cap is drawn one pile diameter each side of the axis
        /// (s2, s10.CAP_HALF = D), or as far as the slot goes.
        /// </summary>
        internal static Plan PlanOf(SheetSize size, PileTypeSchedule type, double widthMm, double heightMm)
            => Plans(size, type, widthMm, heightMm).First();

        // A scale is usable on sheet 2 only if the toe also fits.
        internal static IEnumerable<Plan> Plans(SheetSize size, PileTypeSchedule type, double widthMm, double heightMm, bool narrow = false)
        {
            foreach (var (ratio, cut) in Scales(size, type))
            {
                Plan bare = At(type, ratio, widthMm, heightMm, cut, narrow: narrow);
                if (bare == null) continue;
                Plan plan = At(type, ratio, widthMm, heightMm, cut, turns: true, narrow: narrow) ?? bare;
                // The rings' last gap comes after all the rest: the elevation gives it too (#2244).
                yield return At(type, ratio, widthMm, heightMm, cut, turns: plan.Turns, gaps: true, narrow: narrow) ?? plan;
            }
            // Preserve the last-resort drawing even if the normal fit tests fail.
            yield return At(type, DetailParts.Ratios.Last(), widthMm, heightMm, last: true);
        }

        /// <summary>
        /// Candidate head slots in print order. The toe may need to keep some of the width, so the
        /// caller can try the next scale. Prefer a whole cap, then a break through its plain part.
        /// </summary>
        internal static IEnumerable<(double Width, double Height)> Slots(SheetSize size, PileTypeSchedule type, double widthMm, double heightMm,
                                                                        double mostWidth, double mostHeight)
        {
            double levels = DetailParts.LevelsWidth(Levels(type, 1));
            foreach (var (ratio, cut) in Scales(size, type))
            {
                if (!cut && At(type, ratio, widthMm, heightMm, turns: true) != null) yield break;
                double width = Math.Max(widthMm, LeftMm + 2 * LeastHalf(type, ratio) + levels);
                if (width > mostWidth) continue;
                if (cut)
                {
                    if (At(type, ratio, width, mostHeight, cut: true) != null) yield return (width, mostHeight);
                    continue;
                }
                // Try the extra row for the turns first, then the same scale without it.
                foreach (bool turns in new[] { true, false })
                {
                    Plan plan = At(type, ratio, width, mostHeight, turns: turns);
                    if (plan != null) yield return (width, Math.Max(heightMm, plan.Foot + Over(type) / ratio + (TopMm + Second(type))));
                }
            }
        }

        // Both the slot search and the final drawing try a whole cap, then a cap break
        // at the preferred scales. Use spare width even when both details must be smaller.
        private static IEnumerable<(double Ratio, bool Cut)> Scales(SheetSize size, PileTypeSchedule type)
        {
            double limit = RebarXSheet2.ElevationRatioOf(size, type) + 1e-9;
            foreach (double r in DetailParts.OriginalRatios)
            {
                yield return (r, false);
                if (type.Cap != null && r <= limit) yield return (r, true);
            }
        }

        // A level of two lines (#1739) needs one more over the cap and under the soffit.
        private static double Second(PileTypeSchedule type) => type.Cap != null && ElevationScene.LevelLines(type, 1).Length > 1 ? DetailParts.Line : 0;

        // How far the detail reaches over the cut-off, mm: to the cap's top, or to the bars' where they stand out of it.
        private static double Over(PileTypeSchedule type) => Math.Max(0, Math.Max(type.Cap == null ? 0 : CapTop(type), Projection(type)));

        // The least half of the cap's width drawn, or of the pile's room without one, mm of paper.
        private static double LeastHalf(PileTypeSchedule type, double ratio)
            => type.Row.Diameter / 2 / ratio + BesideMm + (Thin(type, ratio) ? ThinBesideMm : 0);

        // Keep the same depth of cage and the optional notes when enlarging a printed detail.
        internal static Plan Enlarged(PileTypeSchedule type, Plan previous, double ratio, double width, double height)
        {
            // A shallower window can drop the first visible turn of a second spiral.
            double keep = PileScenes.SpiralStretches(type).Count(s => s.Bar.From < previous.Below) > 1
                ? previous.Below : Math.Min(previous.Below, PileMm * ratio);
            Plan Try(bool cut) => At(type, ratio, width, height, cut, turns: true, gaps: true,
                                     narrow: true, keep: keep)
                ?? At(type, ratio, width, height, cut, turns: previous.Turns, gaps: previous.Gaps,
                      narrow: true, keep: keep);
            return Try(false) ?? Try(true);
        }

        internal static Plan ForStack(PileTypeSchedule type, double ratio, double width, double height)
        {
            Plan Try(bool cut) => At(type, ratio, width, height, cut, turns: true, gaps: true, narrow: true)
                ?? At(type, ratio, width, height, cut, turns: true, narrow: true)
                ?? At(type, ratio, width, height, cut, narrow: true);
            return Try(false) ?? Try(true);
        }

        internal static double MinimumWidth(PileTypeSchedule type, double ratio)
            => LeftMm + 2 * (type.Cap == null ? type.Row.Diameter / 2 / ratio : LeastHalf(type, ratio))
               + DetailParts.LevelsWidth(Levels(type, 1));

        /// <summary>The least width that names every spiral with its extra turns on one line.</summary>
        internal static double OneLineWidth(PileTypeSchedule type, double ratio)
            => Math.Max(MinimumWidth(type, ratio), LeftMm + (type.Cap == null ? type.Row.Diameter / 2 / ratio : LeastHalf(type, ratio))
                                                   + type.Row.Diameter / 2 / ratio + CalloutOutMm + TieWords(type, ratio, LeastBelow));

        private static double TieWords(PileTypeSchedule type, double ratio, double below)
            => DetailParts.Spiral(type, new DetailParts.Paper(ratio), TieStart(type), below, true).Callouts.Select(c => c.Width).DefaultIfEmpty(0).Max();

        internal static double Height(PileTypeSchedule type, Plan plan)
            => plan.Foot + Over(type) / plan.Ratio - plan.Cut + TopMm + Second(type);

        // The plan at one scale, or null where the slot does not hold it. With cut, the cap's plain part gives what the height lacks.
        // The last scale is always taken.
        private static Plan At(PileTypeSchedule type, double ratio, double widthMm, double heightMm, bool cut = false, bool last = false,
                               bool turns = false, bool gaps = false, bool narrow = false, double keep = 0)
        {
            double over = Over(type) / ratio;                            // mm of paper
            // The bars drawn are the first zone's: the detail stops where it does, or where the cage does with no main bars (#1839).
            IReadOnlyList<LongitudinalZoneRow> zones = PileScenes.LongitudinalZones(type);
            double deepest = zones.Count == 0 ? type.Row.CageLength : Math.Min(type.Row.CageLength, zones[0].To), least = Math.Min(Math.Max(LeastBelow, keep), deepest);
            double room = widthMm - LeftMm - DetailParts.LevelsWidth(Levels(type, 1));
            double half = Math.Max(type.Cap == null ? 0 : Math.Min(type.Row.Diameter / ratio, room / 2), LeastHalf(type, ratio));
            // Without a cap the levels start at the pile face. LeftMm already holds the
            // projection dimension, so a narrow stack can use both cap margins (#2875).
            if (narrow && type.Cap == null) half = type.Row.Diameter / 2 / ratio;
            // The cap gives way to a spiral named with its extra turns on one line, down to its least (#3126).
            else if (narrow && turns) half = Math.Max(LeastHalf(type, ratio), Math.Min(half, widthMm - LeftMm - type.Row.Diameter / 2 / ratio - CalloutOutMm - TieWords(type, ratio, least)));
            if (2 * half > room + 1e-6 && !last) return null;
            double embedded = (type.Cap?.Embedment ?? 0) / ratio, taken = 0;
            double barWidth = widthMm - LeftMm - half - type.Row.Diameter / 2 / ratio - CalloutOutMm;
            var bars = DetailParts.BarCallouts(type, new DetailParts.Paper(ratio), DetailParts.BarsAt(type, 0), -least / ratio, -embedded)
                                  .Select(c => c.Fit(barWidth)).ToList();
            if (!last && bars.Any(c => c.Width > barWidth + 1e-6)) return null;
            double tieWidth = narrow ? barWidth : double.PositiveInfinity;
            int barLines = bars.Sum(c => c.Words.Split('\n').Length);
            if (cut)
            {
                // What the least of the pile and its callouts lack, out of what the cap has over the bars and PlainMm.
                taken = over + (TopMm + Second(type)) + FootMm + Math.Max(least / ratio, embedded + CalloutDownMm + (CalloutLines(type, ratio, least, turns, gaps, barLines, barWidth, tieWidth) - 1) * DetailParts.RowMm + 1) - heightMm;
                if (type.Cap == null || taken <= 0 || taken > (CapTop(type) - Projection(type)) / ratio - PlainMm) return null;
                over -= taken;
            }
            double below = (heightMm - (TopMm + Second(type)) - FootMm - over) * ratio;   // mm of the model
            if (below < least - 1e-6 && !last) return null;
            // The pile goes down to level with the last callout where it can, and what more of it is drawn may show one more.
            // As much of it as shows the turns at their pitch under the flat ones, where the slot has the height.
            double drawn = Math.Max(least, Math.Min(Math.Min(below, PileMm * ratio), deepest)), callouts;
            for (int count = 0; ; )
            {
                int now = CalloutLines(type, ratio, drawn, turns, gaps, barLines, barWidth, tieWidth);
                callouts = embedded + CalloutDownMm + (now - 1) * DetailParts.RowMm + 1;
                if (now == count) break;
                count = now;
                drawn = Math.Max(drawn, Math.Min(Math.Min(below, callouts * ratio), deepest));
            }
            double foot = Math.Max(drawn / ratio, callouts) + FootMm;
            if (foot + over + (TopMm + Second(type)) > heightMm + 1e-6 && !last) return null;
            return new Plan { Ratio = ratio, Half = half, BarWidth = barWidth, TieWidth = tieWidth, Below = drawn, Foot = foot, Cut = taken, Turns = turns, Gaps = gaps,
                              Above = Math.Max(0, heightMm - foot - (TopMm + Second(type))) * ratio };
        }

        // How many lines the detail's callouts take with this much of the pile drawn: its ring zones', its spiral stretches' and its bars'.
        private static int CalloutLines(PileTypeSchedule type, double ratio, double below, bool turns, bool gaps, int barLines, double barWidth, double tieWidth)
        {
            var paper = new DetailParts.Paper(ratio);
            double from = TieStart(type);
            return barLines + DetailParts.Rings(type, paper, from, below, gaps).Callouts
                .Concat(DetailParts.Spiral(type, paper, from, below, turns).Callouts).Select(c => c.TurnsUnder(barWidth).Fit(tieWidth)).Sum(c => c.Words.Split('\n').Length);
        }

        /// <summary>Where the scene's origin, the pile's axis at the cut-off, stands in the slot: the detail at its left, its name on its foot.</summary>
        internal static Point2 Origin(Bounds slot, Plan plan)
            => new Point2(slot.MinX + LeftMm + plan.Half, slot.MinY + plan.Foot);

        /// <summary>Where the cap's top level is written on the sheet, with the detail in the slot given, mm; null without a cap.</summary>
        internal static Bounds? CapTopText(SheetSize size, PileTypeSchedule type, Bounds slot, Plan plan = null)
        {
            if (plan == null) plan = PlanOf(size, type, slot.Width, slot.Height);
            Point2 origin = Origin(slot, plan);
            Label text = Draw(type, plan, "place").Layers.SelectMany(l => l.Primitives).OfType<Label>()
                                             .FirstOrDefault(l => l.Text.StartsWith("CAP TOP ", StringComparison.Ordinal));
            if (text == null) return null;
            double left = origin.X + text.Anchor.X * 1000 / plan.Ratio, foot = origin.Y + text.Anchor.Y * 1000 / plan.Ratio;
            // Its box stands on the anchor: the capitals begin the font's descent over it.
            return new Bounds(left, foot, left + DetailParts.Width(text.Text), foot + Label.DescentPerEm * text.Em + text.Size + (text.Text.Split('\n').Length - 1) * DetailParts.Line);
        }

        /// <summary>Draws the detail as <paramref name="plan"/> gives it.</summary>
        /// <param name="type">The pile type's schedule, whose drawing does not stop.</param>
        /// <param name="plan">The scale and the extents.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <param name="shown">Records the notes drawn for the elevation.</param>
        internal static Scene Draw(PileTypeSchedule type, Plan plan, string version, EndNotes shown = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var paper = new DetailParts.Paper(plan.Ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double sc = plan.Ratio, face = type.Row.Diameter / 2 / sc, half = plan.Half, foot = -plan.Below / sc;      // mm of paper
            double soffit = type.Cap == null ? 0 : -type.Cap.Embedment / sc, top = type.Cap == null ? 0 : CapTop(type) / sc - plan.Cut;

            // The concrete: the cap to its soffit and the pile under it, so the head inside the cap is not washed twice.
            var concrete = new List<Primitive> { Fill(pile, paper, -face, face, foot, soffit) };
            Polyline Edge(params (double X, double Y)[] at)
                => new Polyline(pile, at.Select(p => paper.P(p.X, p.Y)).ToArray(), false, PileStrokes.Concrete);
            concrete.Add(Edge((-face, foot), (-face, 0), (face, 0), (face, foot)));
            concrete.Add(Edge((-face - 4, foot), (-2, foot), (0, foot + 2), (2, foot - 2), (4, foot), (face + 4, foot)));
            if (type.Cap != null)
            {
                // The break stands midway in the plain part under the cap's name.
                double low = plan.Cut > 0 ? (Projection(type) / sc + top - NameMm - GapMm) / 2 : top, high = plan.Cut > 0 ? low + GapMm : top;
                concrete.Add(Fill(pile, paper, -half, half, soffit, low));
                if (plan.Cut > 0)
                {
                    concrete.Add(Fill(pile, paper, -half, half, high, top));
                    foreach (double y in new[] { low, high })
                        concrete.Add(Edge((-half - 2, y), (-2 * ZigMm, y), (-ZigMm, y + ZigMm), (ZigMm, y - ZigMm), (2 * ZigMm, y), (half + 2, y)));
                }
                concrete.Add(Edge((-half, top), (half, top)));
                foreach (int side in new[] { -1, 1 })
                {
                    double x = side * half, middle = (low + soffit) / 2;
                    concrete.Add(Edge((x, soffit), (side * face, soffit)));
                    if (plan.Cut > 0) concrete.Add(Edge((x, top + 3), (x, high)));
                    concrete.Add(Edge((x, plan.Cut > 0 ? low : top + 3), (x, middle + 3), (x - 2 * side, middle + 1), (x + 2 * side, middle - 1), (x, middle - 3), (x, soffit - 3)));
                }
            }

            double from = TieStart(type);
            (List<Primitive> spiral, List<DetailCallout> spiralNames) = DetailParts.Spiral(type, paper, from, plan.Below, plan.Turns, shown);
            (List<Primitive> rings, List<DetailCallout> ringNames) = DetailParts.Rings(type, paper, from, plan.Below, plan.Gaps, shown);
            List<(CageBar Bar, double X)> bars = DetailParts.BarsAt(type, 0);
            // Under many callouts the slot can have no room over the cut-off to show a bar in: the bars then go up whole, as the pile
            // does down, and the view's edge ends them.
            double projection = Projection(type), tip = plan.Above >= LeastAboveMm * sc ? Math.Min(projection, plan.Above) : projection;
            var pieces = HeadPieces(type, bars).Where(b => b.Bar.To >= 0 || -b.Bar.To < tip).ToList();
            var layers = new List<Layer> { new Layer("head.concrete", PileRoles.Concrete, concrete, 0) };
            if (spiral.Count > 0) layers.Add(new Layer("head.spiral", PileRoles.Spiral, spiral, 1));
            if (rings.Count > 0) layers.Add(new Layer("head.ring", PileRoles.Ring, rings, 1));
            foreach (IGrouping<double, (CageBar Bar, double X)> size in pieces.GroupBy(b => b.Bar.Bar))
            {
                string role = PileRoles.Bar(type, size.Key);
                var visible = size.GroupBy(b => (Math.Round(b.X, 3), Math.Min(0, b.Bar.To))).Select(g => g.First());
                layers.Add(new Layer("head.bar." + DetailParts.Length(size.Key), role, visible.Select(b =>
                    (Primitive)new Polyline(new EntityRef(PileEntities.Bar, b.Bar.Mark),
                                            new[] { paper.M(b.X, Math.Min(-b.Bar.From, tip)), paper.M(b.X, -Math.Min(b.Bar.To, plan.Below)) }, false,
                                            new StrokeStyle(role, LineKind.Solid, b.Bar.Bar / sc, SizeUnit.Paper))).ToList(), 2));
            }

            var notes = new List<Primitive>();
            var levels = Levels(type, sc, plan.Cut);
            shown?.Record(levels);
            notes.AddRange(DetailParts.Levels(pile, paper, type.Cap == null ? face : half, levels));
            var ties = ringNames.Concat(spiralNames).Select(c => c.TurnsUnder(plan.BarWidth).Fit(plan.TieWidth));
            // The rows are below the cap, so its spiral leader lands on the lowest front turn.
            if (from < 0) ties = ties.OrderByDescending(c => c.Places.Min(p => p.Low));
            var names = ties.Concat(DetailParts.BarCallouts(type, paper, bars, foot, soffit).Select(c => c.Fit(plan.BarWidth)));
            names = names.ToList();
            double row = soffit - CalloutDownMm;
            IReadOnlyList<DetailCallout> inOrder = plan.Ordered ? null : DetailParts.InMarkOrder(type, names, face + CalloutOutMm, row);
            notes.AddRange(inOrder != null ? DetailParts.Callouts(paper, face + CalloutOutMm, row, inOrder)
                : !plan.Ordered
                ? DetailParts.Callouts(paper, face + CalloutOutMm, row, names)
                : DetailParts.OrderedCallouts(paper, face, face + CalloutOutMm, row, 0, names));

            // Keep the figure inside the cap where it fits. For a shallower
            // cap put both texts above it, the figure first.
            double figureY = top >= 6 ? Math.Min(5, top - 5) : 5;
            if (type.Cap != null)
            {
                // A line drawn down has its left on +x, so an offset out to the left is negative.
                notes.Add(Dim(pile, paper, -half, top, soffit, ThicknessOutMm, type.Cap.Thickness));
                // PILE CAP over the bars, or beside them where they leave it no room, or over the cap where it is too thin for two lines.
                double over = top - projection / sc;
                bool thin = Thin(type, sc);
                // Leave room above the figure for half the name's height,
                // including the second line when it stands beside the bars.
                double centre = thin ? top + 3.5 : (top + soffit) / 2;
                if (type.Cap.Embedment > 0) centre = Math.Max(centre, figureY + (thin ? 8 : 12));
                notes.Add(new Label(pile, over >= 8 ? paper.P(0, top - 4.5) : paper.P((face + half) / 2, centre),
                                    over >= 8 || thin ? "PILE CAP" : "PILE\nCAP",
                                    RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.Centre, 0, PileRoles.Annotation));
            }
            if (projection > 0 && pieces.Count > 0)
            {
                (CageBar highest, double x) = pieces.OrderBy(b => b.Bar.From).ThenBy(b => b.X).First();
                notes.Add(Dim(new EntityRef(PileEntities.Bar, highest.Mark), paper, x / sc, tip / sc, 0, ProjectionOutMm + (x - bars.Min(b => b.X)) / sc, projection));
            }
            BarPlacement cap = type.Placements.FirstOrDefault(b => b.InCap && b.Role == BarRole.Spiral);
            if (cap != null)
                notes.Add(Dim(new EntityRef(PileEntities.Bar, cap.Mark), paper, bars.Min(b => b.X) / sc, -cap.From / sc, 0, SpiralOutMm, -cap.From));
            (string mark, double radius, double first) = FirstTie(type);
            double coverY = foot + CoverUpMm;
            int? behindTie = null;
            if (mark != null && first > 0 && first <= plan.Below)
            {
                // Under the projection's line, from the cut-off down: the first ring and turn, 75 mm by the core's rule (#1561).
                double x = -radius / sc, line = (bars.Count > 0 ? bars.Min(b => b.X) / sc : x) - ProjectionOutMm;
                double firstY = Math.Min(soffit, -first / sc) - 7.8;
                // Where the cover leader runs behind the figure, paint it
                // first so the figure's white ground interrupts the stroke.
                if (coverY > firstY && coverY < firstY + 5) behindTie = notes.Count;
                notes.Add(new Dimension(new EntityRef(PileEntities.Bar, mark), paper.P(x, 0), paper.P(x, -first / sc), -(x - line) * paper.Mm,
                                        DetailParts.Length(first), RebarXSheet2.TextMm, SizeUnit.Paper,
                                        paper.P(line, firstY), PileRoles.Annotation));
            }
            if (type.Cap?.Embedment > 0)
                notes.Add(new Dimension(pile, paper.P(face, soffit), paper.P(face, 0), -EmbedmentOutMm * paper.Mm,
                                        DetailParts.Length(type.Cap.Embedment), RebarXSheet2.TextMm, SizeUnit.Paper,
                                        paper.P(face + EmbedmentOutMm, figureY), PileRoles.Annotation));
            // Keep the side cover below the first tie's figure.
            if (type.Cover > 0 && soffit - foot >= 11)
            {
                if (shown != null) shown.SideCover = DetailParts.Length(type.Cover);
                notes.InsertRange(behindTie ?? notes.Count, DetailParts.SideCover(pile, paper, face, coverY, type.Cover,
                    soffit - foot < 18 ? 14 : 2));
            }
            notes.Add(new Label(pile, paper.P(-half - ThicknessOutMm, -plan.Foot + 0.2), Name + "   SCALE " + SectionUnits.Scale(sc), RebarXSheet2.TitleMm,
                                SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            layers.Add(new Layer("head.texts", PileRoles.Annotation, notes, 1));
            return new Scene(new Point2(0, 0), layers, 1, version);
        }

        /// <summary>
        /// On the elevation, a dashed box round what the detail draws and a leader from it to the detail's name over the cap
        /// (rev 7, s2:196-212; the owner's notes 4 and 5).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="plan">The detail's plan, for how much of the pile it shows.</param>
        /// <param name="elevation">The elevation, whose cap's texts the box stays clear of.</param>
        /// <param name="ratio">The elevation's scale across, as 1:this.</param>
        /// <param name="exaggeration">Its vertical exaggeration.</param>
        /// <param name="reach">How far from the axis its box lets it draw, mm of the model.</param>
        /// <param name="room">How far over the cut-off its box lets it draw, mm of paper.</param>
        /// <param name="link">Sheet reference when both end details moved.</param>
        internal static Layer OnElevation(PileTypeSchedule type, Plan plan, Scene elevation, double ratio, double exaggeration, double reach, double room, string link = "")
        {
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double mm = ratio / 1000, up = mm / exaggeration;                                  // a mm of paper, in metres
            Point2 P(double x, double y) => new Point2(x * mm, y * up);
            double Y(double over) => over * exaggeration / ratio;                              // the model's mm over the cut-off, on paper
            double face = type.Row.Diameter / 2 / ratio, pixel = 2 * face / 110;
            double top = Top(type, ratio, exaggeration);
            // Keep the box centred on the pile, and clear of the soffit's mark on the right.
            double texts = elevation.Layers.SelectMany(l => l.Primitives).OfType<Label>()
                .Where(l => l.Text.StartsWith("SOFFIT ", StringComparison.Ordinal))
                .Select(l => l.Anchor.X / mm - ZoneChains.MarkMm)       // its level mark, on the pile's side of it (#2953)
                .DefaultIfEmpty(double.PositiveInfinity).Min();
            double right = Math.Max(face + 1, Math.Min(face + DetailParts.BoxOutMm, texts - 1)), left = right;
            double high = Math.Min(BoxTop(type, ratio, exaggeration), room - 0.5), low = Y(-plan.Below) - 1;
            // The name stands over the cap's break lines, which run 6 of the elevation's pixels past its top, as far as the view goes.
            // Where that is left of the box's corner, the leader starts under the name's start, not to cross it.
            double x1 = Math.Min(right + 6, reach / ratio - 2.5 - DetailParts.Width(Name + link)), y1 = Math.Min(top + 6 * pixel + 3, room - RebarXSheet2.TextMm);
            return new Layer("detail-box.head", PileRoles.Annotation, new Primitive[]
            {
                new Polyline(pile, new[] { P(-left, high), P(right, high), P(right, low), P(-left, low) }, true, DetailParts.DetailBox),
                new Polyline(pile, new[] { P(Math.Min(right, x1), high), P(x1, y1), P(x1 + 1.5, y1) }, false, DetailParts.Leader),
                new Label(pile, P(x1 + 2.5, y1), Name + link, RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation),
            }, 1);
        }

        /// <summary>How far over the cut-off the top of the box on the elevation is drawn where its view has room, mm of paper.</summary>
        internal static double BoxTop(PileTypeSchedule type, double ratio, double exaggeration) => Top(type, ratio, exaggeration) - 1.5;

        // What the box's top is measured from, mm of paper over the cut-off: over the bars' tops, or the cap's top where they stop in it.
        private static double Top(PileTypeSchedule type, double ratio, double exaggeration)
        {
            double bars = Projection(type), cap = type.Cap == null ? 0 : CapTop(type);
            return bars > cap || type.Cap == null ? bars * exaggeration / ratio + 3 : cap * exaggeration / ratio;
        }

        // Work up from the cut-off, alternating sides of each stock lap at the elevation's 1.6 diameter spacing.
        // The bar count and callouts still describe the section at the cut-off.
        private static List<(CageBar Bar, double X)> HeadPieces(PileTypeSchedule type, List<(CageBar Bar, double X)> atCutOff)
        {
            var pieces = new List<(CageBar Bar, double X)>(atCutOff);
            var positions = atCutOff.ToDictionary(b => b.Bar, b => b.X);
            foreach (CageLine line in type.Lines)
            {
                if (!line.Bars.Any(b => b.To < 0)) continue;
                foreach (CageBar crossing in line.Bars.Where(positions.ContainsKey))
                {
                    double x = positions[crossing], step = (x < 0 ? -1.6 : 1.6) * crossing.Bar;
                    bool beside = true;
                    foreach (CageBar bar in line.Bars.Reverse())
                    {
                        if (bar.To >= 0 || bar.Run != crossing.Run) continue;
                        pieces.Add((bar, beside ? x + step : x));
                        beside = !beside;
                    }
                }
            }
            return pieces;
        }

        private static double Projection(PileTypeSchedule type) =>
            Math.Max(0, type.Lines.SelectMany(line => line.Bars).Select(bar => -bar.From).DefaultIfEmpty(0).Max());

        // Whether the cap is drawn too thin at 1:ratio for PILE CAP on two lines, 11.4 mm of letters.
        private static bool Thin(PileTypeSchedule type, double ratio) => type.Cap != null && (type.Cap.Thickness / ratio < 12 ||
            type.Cap.Embedment > 0 && CapTop(type) / ratio < 24 && (CapTop(type) - Projection(type)) / ratio < 8);

        private static double TieStart(PileTypeSchedule type) => type.Placements.Any(b => b.InCap) ? -Projection(type) : 0;

        // The pile's highest ring or spiral turn as the core placed it: its mark, the radius it is drawn at and its depth under the cut-off.
        private static (string Mark, double Radius, double At) FirstTie(PileTypeSchedule type)
            => type.Rings.Where(r => !r.Placement.InCap).Select(r => (r.Mark, r.Diameter / 2, r.At))
                .Concat(type.Placements.Where(b => !b.InCap && b.Role == BarRole.Spiral).Select(b => (b.Mark, PileScenes.SpiralRadius(type, b), b.From)))
                .OrderBy(t => t.Item3).FirstOrDefault();

        // The cap's top over the cut-off, mm.
        private static double CapTop(PileTypeSchedule type) => type.Cap.Thickness - type.Cap.Embedment;

        // The levels, written as the elevation writes them, at 1:ratio, the cap's top brought down by what a break line leaves out.
        private static IReadOnlyList<LevelText> Levels(PileTypeSchedule type, double ratio, double cut = 0)
        {
            LevelText At(string name, double over, double less = 0) => new LevelText(name + " " + string.Join("\n", ElevationScene.LevelLines(type, -over)), over / ratio - less);
            return type.Cap == null ? new[] { At("CUT-OFF", 0) }
                                    : new[] { At("CAP TOP", CapTop(type), cut), At("CUT-OFF", 0) };
        }

        private static Primitive Fill(EntityRef pile, DetailParts.Paper paper, double left, double right, double low, double high)
            => new Polygon(pile, new[] { paper.P(left, low), paper.P(right, low), paper.P(right, high), paper.P(left, high) }, null, PileRoles.Concrete, null);

        private static Primitive Dim(EntityRef entity, DetailParts.Paper paper, double x, double from, double to, double outMm, double length)
            => new Dimension(entity, paper.P(x, from), paper.P(x, to), -outMm * paper.Mm, DetailParts.Length(length), RebarXSheet2.TextMm, SizeUnit.Paper,
                             null, PileRoles.Annotation, DimensionTextSide.Above);
    }
}
