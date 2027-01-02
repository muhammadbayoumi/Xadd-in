using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// DETAIL: PILE TOE (#1411): the lowest part of the cage and the pile under it, true to scale both ways, as rev 7 drew it
    /// (s2:408-464, toe_detail()): the main bars, the last ring and the end of the spiral, the bottom
    /// cover, the side cover and one pitch dimensioned, and CAGE BOTTOM and TOE in one column. It is laid out as the pile head's
    /// detail beside it is, its dimensions left of the pile and its levels right, under the callouts. A shaft long enough for the
    /// elevation's break line has one here too (<see cref="PileBottom"/>). Every length and level is the schedule's.
    /// </summary>
    internal static class ToeDetailScene
    {
        /// <summary>The detail's name, here and on the elevation (s2:464, :467).</summary>
        internal const string Name = "DETAIL: PILE TOE";

        // Down the slot, mm: over the cage's break; under the toe, the name; between two rows of words; and the shaft under the cage
        // where it is broken, room for two lines of the toe's range and its length. The session's own, but the name's, the head's.
        private const double TopMm = 4, FootMm = 11, ClearMm = 2.5, ShaftMm = 30, GapMm = 3, ZigMm = 1.5;

        // Across, mm: a dimension's line from the pile's face and its words from the line (s2:438-443); the callouts' texts from the
        // face, as at the head; the least left of the pile.
        private const double LineMm = 4, WordsMm = 2, CalloutOutMm = 7, LeastLeftMm = 12;

        // The session's own, mm: clearance from the shaft dimension line and extra room for CAGE BOTTOM on its own line.
        private const double NameOverMm = 3.5;

        // A pitch drawn shorter than this has no dimension, mm: its two ticks would meet. The session's own.
        private const double LeastPitchMm = 2;

        /// <summary>The scale and the extents the detail is drawn with in its slot.</summary>
        internal sealed class Plan
        {
            /// <summary>The scale, as 1:this.</summary>
            internal double Ratio;

            /// <summary>How much of the cage is drawn, up from its bottom, mm of the model.</summary>
            internal double Cage;

            /// <summary>The shaft under the cage, its toe under the slot's foot's name, and the pile's left face from the slot's left, mm of paper.</summary>
            internal double Shaft, Foot, Left;

            /// <summary>Whether CAGE BOTTOM has its level on a second line, as the elevation writes it where its room is short.</summary>
            internal bool TwoLines;

            /// <summary>Whether to keep the callouts in dot order on a refitted sheet.</summary>
            internal bool Ordered;

            /// <summary>Whether the spiral's callout says its extra turns, on a line more.</summary>
            internal bool Turns;

            /// <summary>Whether the main bars that stop above the cage's bottom give their levels.</summary>
            internal bool Stops;

            /// <summary>Whether the rings' callouts say a short last gap, on a line more.</summary>
            internal bool Gaps;

            /// <summary>How far right of the pile's face words may reach, mm of paper: longer ones take two lines, as the shaft's range then does.</summary>
            internal double Room = double.PositiveInfinity;

            // The actual slot, even when the original layout did not need wrapping.
            internal double SlotWidth = double.PositiveInfinity;
            internal Func<string, double> Measure;
        }

        /// <summary>
        /// How the detail is drawn in a slot of the size given: at the finest scale whose pile, words and callouts it holds, at the
        /// last where none does.
        /// </summary>
        internal static Plan PlanOf(PileTypeSchedule type, double widthMm, double heightMm)
            => DetailParts.OriginalRatios.Select(r => PlanAt(type, widthMm, heightMm, r)).First(p => p != null);

        // Try wrapping at this scale before asking for a smaller drawing of both ends.
        internal static Plan PlanAt(PileTypeSchedule type, double widthMm, double heightMm, double ratio, double keep = 0)
        {
            Plan bare = Plans(type, ratio, heightMm, widthMm, keep).FirstOrDefault(p => p != null && Width(type, p) <= widthMm + 1e-6);
            if (bare == null && ratio == DetailParts.Ratios.Last()) bare = At(type, ratio, heightMm, true, double.PositiveInfinity, true);
            if (bare == null) return null;
            // Keep the scale and wrapping already found. A stop level takes priority over the extra turns.
            Plan Named(bool stops, bool turns, bool gaps = false)
            {
                Plan Within(double width)
                {
                    Plan plan = At(type, ratio, heightMm, bare.TwoLines, width, turns: turns, stops: stops, gaps: gaps, keep: keep);
                    return plan != null && Width(type, plan) <= widthMm + 1e-6 ? plan : null;
                }
                // A stop's level too long for the slot in one line is tried in more (#1739).
                return double.IsInfinity(bare.Room) ? Within(double.PositiveInfinity) ?? (stops ? Within(widthMm) : null) : Within(widthMm);
            }
            Plan named = Named(true, true) ?? Named(true, false) ?? Named(false, true) ?? bare;
            // The rings' last gap comes after all the rest: the elevation gives it too (#2244).
            Plan chosen = Named(named.Stops, named.Turns, true) ?? named;

            // Preserve the shared scale, anchors and line breaks of existing sheets. Check the printed lines
            // against the actual slot only after choosing that layout, including its optional notes.
            var font = SheetFont.Read(out _);
            if (font == null) return chosen;
            Func<string, double> measure = SheetFont.Width(font);
            bool Holds(Plan plan)
            {
                plan.Measure = measure;
                plan.SlotWidth = widthMm;
                double room = heightMm - TopMm - plan.Foot - plan.Shaft;
                var callouts = Callouts(type, plan);
                return Rows(type, plan, Levels(type, plan), callouts) + 2 * ClearMm <= room + 1e-6 && Fits(type, plan, callouts);
            }
            // A line that takes a second row can need the room of an optional note: the last gap gives way first, then the extra
            // turns, and only then the scale (#1920). A stopped bar's level never does.
            if (Holds(chosen) || ratio == DetailParts.Ratios.Last()) return chosen;
            return new[] { named, named.Turns ? Named(named.Stops, false) : null }.FirstOrDefault(p => p != null && Holds(p));
        }

        // Use the same anchors and alignments as the printer, including the title and the levels.
        private static bool Fits(PileTypeSchedule type, Plan plan, List<DetailCallout> callouts)
        {
            double origin = plan.Left + type.Row.Diameter / (2 * plan.Ratio);
            foreach (Primitive note in Notes(type, plan, callouts))
            {
                var label = note as Label;
                var dimension = note as Dimension;
                if (label == null && dimension == null) continue;
                double x = origin + (label?.Anchor ?? dimension.TextAt.Value).X * 1000 / plan.Ratio;
                double width = (label?.Text ?? dimension.Text).Split('\n').Max(plan.Measure)
                               * (label?.Size ?? dimension.Size) / Label.CapHeightPerEm;
                double left = x + Label.BoxOffset(label?.Alignment ?? LabelAlignment.BottomCentre).Across * width;
                if (left < -1e-6 || left + width > plan.SlotWidth + 1e-6) return false;
            }
            return true;
        }

        // The ways to draw it at one scale, best first: every words on one line, the cage's level on two, and all that is too long for the width.
        private static IEnumerable<Plan> Plans(PileTypeSchedule type, double ratio, double heightMm, double widthMm, double keep = 0)
        {
            yield return At(type, ratio, heightMm, false, double.PositiveInfinity, keep: keep);
            yield return At(type, ratio, heightMm, true, double.PositiveInfinity, keep: keep);
            yield return At(type, ratio, heightMm, true, widthMm, keep: keep);
        }

        /// <summary>
        /// The width the detail asks for, no less than the one given and no more than <paramref name="mostWidth"/>, mm: enough for a
        /// scale no smaller than the elevation's (the owner's rule for the head, #1893, and the coordinator's for the toe); where
        /// there is no such room, the one given.
        /// </summary>
        internal static double WidthOf(SheetSize size, PileTypeSchedule type, double widthMm, double heightMm, double mostWidth)
        {
            foreach (double ratio in DetailParts.OriginalRatios.Where(r => r <= RebarXSheet2.ElevationRatioOf(size, type) + 1e-9))
            {
                foreach (Plan plan in Plans(type, ratio, heightMm, Math.Max(widthMm, mostWidth)))
                {
                    double width = plan == null ? double.PositiveInfinity : Math.Max(widthMm, Width(type, plan));
                    if (width <= Math.Max(widthMm, mostWidth)) return width;
                }
            }
            return widthMm;
        }

        // At the new scale the old stretch of cage still has to be visible, including any stopped bars.
        internal static double Height(PileTypeSchedule type, Plan previous, double ratio)
        {
            double shaft = PileBottom.Broken(type) ? ShaftMm : Math.Max(0, PileBottom.Left(type)) / ratio;
            return TopMm + previous.Foot + shaft + previous.Cage / ratio
                   + Math.Max(0, PileBottom.SteelBelowCage(type) / ratio - shaft);
        }

        // A shorter stretch of cage is usable only when every level, dimension and callout still prints.
        internal static bool KeepsNotes(PileTypeSchedule type, Plan previous, Plan candidate)
        {
            if (previous.Stops && !candidate.Stops || previous.Gaps && !candidate.Gaps || previous.Turns && !candidate.Turns)
                return false;
            // With the full cage extent, grouped bar marks can now print individually with their stop levels.
            bool shorter = candidate.Cage + 1e-6 < previous.Cage;
            IEnumerable<string> Words(Plan plan) => Notes(type, plan, Callouts(type, plan))
                .Where(p => shorter || p is Dimension || p.Entity.Kind != PileEntities.Bar)
                .Select(p => (p as Label)?.Text ?? (p as Dimension)?.Text)
                .Where(text => text != null && !text.StartsWith(Name, StringComparison.Ordinal))
                .Select(text => text.Replace("\n", "").Replace(" ", "").Replace("\u00B7", ""));
            var left = Words(candidate).ToList();
            return Words(previous).All(left.Remove);
        }

        // The width of the detail as planned, mm: its dimensions and their words, the pile, and its levels, callouts or length.
        private static double Width(PileTypeSchedule type, Plan plan)
        {
            IReadOnlyList<LevelText> levels = Levels(type, plan);
            double right = Callouts(type, plan).Select(c => CalloutOutMm + c.Width).Concat(new[] { 0.0 }).Max();
            if (levels.Count > 0) right = Math.Max(right, LevelsWidth(type, plan, levels));
            if (PileBottom.Broken(type)) right = Math.Max(right, LineMm + WordsMm + DetailParts.Width(Unreinforced(type, plan)) + PileBottom.CapitalsMm);
            return plan.Left + type.Row.Diameter / plan.Ratio + right;
        }

        // How far past the pile's face the levels' marks stand, mm. Where the shaft's length is dimensioned on that side, its line
        // comes down on the toe's between the mark and the text: 0.7 mm after the one and before the other.
        private const double SideLineMm = 4.3;
        private static double Past(PileTypeSchedule type) => PileBottom.Broken(type) && type.Toe != null ? 0.4 : DetailParts.Past;

        // How far past the face the levels reach, mm. CAGE BOTTOM on a line of its own, all capitals, runs over Width's estimate.
        private static double LevelsWidth(PileTypeSchedule type, Plan plan, IReadOnlyList<LevelText> levels)
            => DetailParts.LevelsWidth(levels, plan.TwoLines && type.CutOff.HasValue ? NameOverMm : 0);

        // The plan at one scale, or null where the height does not hold it; with always, the nearest to it. Words that a detail of
        // widthMm has no room for take two lines.
        private static Plan At(PileTypeSchedule type, double ratio, double heightMm, bool twoLines, double widthMm, bool always = false,
                               bool turns = false, bool stops = false, bool gaps = false, double keep = 0)
        {
            var plan = new Plan { Ratio = ratio, TwoLines = twoLines, Turns = turns, Stops = stops, Gaps = gaps, Shaft = PileBottom.Broken(type) ? ShaftMm : Math.Max(0, PileBottom.Left(type)) / ratio };
            plan.Cage = type.Row.CageLength / 2;
            plan.Left = LeftOf(type, plan, !double.IsInfinity(widthMm));
            plan.Room = widthMm - plan.Left - type.Row.Diameter / ratio;
            IReadOnlyList<LevelText> levels = Levels(type, plan);
            plan.Foot = FootMm + DetailParts.Hangs(levels) + Math.Max(0, PileBottom.SteelBelowCage(type) / ratio - plan.Shaft);
            // The cage's lower half at most, as the rest is the elevation's, or what the callouts over the levels need.
            double room = heightMm - TopMm - plan.Foot - plan.Shaft, length = type.Row.CageLength;
            // Callouts can have extended the original view past halfway. Keep that stretch when enlarging.
            plan.Cage = Math.Min(Math.Max(room, 1) * ratio, Math.Max(length / 2, keep));
            double needed = Rows(type, plan, levels) + 2 * ClearMm;
            if (plan.Cage < needed * ratio)
            {
                plan.Cage = Math.Min(Math.Max(room, 1) * ratio, Math.Min(length, needed * ratio));
                needed = Rows(type, plan, levels) + 2 * ClearMm;      // more of the cage may show one more bar to call out
            }
            if (needed > room + 1e-6 && !always) return null;
            plan.Left = LeftOf(type, plan, !double.IsInfinity(widthMm));
            return plan;
        }

        // What stands left of the pile, mm: the dimensions and their words, and 1 mm over them but in a narrow detail.
        private static double LeftOf(PileTypeSchedule type, Plan plan, bool narrow)
            => Math.Max(LeastLeftMm, LineMm + WordsMm + (narrow ? 0 : 1) + new[] { Shaft(type, narrow) ?? "", DetailParts.Length(type.Cover), Pitch(type, plan)?.Words ?? "" }.Max(DetailParts.Width));

        // How far the callouts' first row stands over the cage's bottom, mm of paper: they end clear over the levels' texts.
        private static double Rows(PileTypeSchedule type, Plan plan, IReadOnlyList<LevelText> levels, List<DetailCallout> callouts = null)
            => Math.Max(0, DetailParts.LevelsTop(levels) + type.Row.CageLength / plan.Ratio) + ClearMm
               + Math.Max(0, (callouts ?? Callouts(type, plan)).Sum(Lines) - 1) * DetailParts.RowMm;

        private static int Lines(DetailCallout callout) => callout.Words.Split('\n').Length;

        /// <summary>Where the scene's origin, the pile's axis at the cut-off, stands: far over the slot, which holds the toe on its foot.</summary>
        internal static Point2 Origin(PileTypeSchedule type, Bounds slot, Plan plan)
            => new Point2(slot.MinX + plan.Left + type.Row.Diameter / 2 / plan.Ratio, slot.MinY + plan.Foot + plan.Shaft + type.Row.CageLength / plan.Ratio);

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
            double sc = plan.Ratio, length = type.Row.CageLength, from = length - plan.Cage;                            // mm of the model
            double face = type.Row.Diameter / 2 / sc, top = -from / sc, cage = -length / sc, toe = cage - plan.Shaft;   // mm of paper

            // The concrete from the break over the cage's end to the toe, in two pieces where the shaft is broken.
            Primitive Fill(double low, double high)
                => new Polygon(pile, new[] { paper.P(-face, low), paper.P(face, low), paper.P(face, high), paper.P(-face, high) }, null, PileRoles.Concrete, null);
            Primitive Edge(params (double X, double Y)[] at) => new Polyline(pile, at.Select(p => paper.P(p.X, p.Y)).ToArray(), false, PileStrokes.Concrete);
            var concrete = new List<Primitive> { Edge((-face - 4, top), (-2, top), (0, top + 2), (2, top - 2), (4, top), (face + 4, top)) };
            if (PileBottom.Broken(type))
            {
                double zig = Math.Min(2 * ZigMm, face / 2), upper = (cage + toe + GapMm) / 2, lower = upper - GapMm;
                (double X, double Y)[] Break(double y) => new[] { (face, y), (zig, y), (zig / 2, y + ZigMm), (-zig / 2, y - ZigMm), (-zig, y), (-face, y) };
                concrete.InsertRange(0, new[] { Fill(upper, top), Fill(toe, lower) });
                concrete.Add(Edge(new[] { (face, top) }.Concat(Break(upper)).Concat(new[] { (-face, top) }).ToArray()));
                concrete.Add(Edge(new[] { (face, toe) }.Concat(Break(lower)).Concat(new[] { (-face, toe), (face, toe) }).ToArray()));
            }
            else
            {
                concrete.Insert(0, Fill(toe, top));
                concrete.Add(Edge((-face, top), (-face, toe), (face, toe), (face, top)));
            }

            var layers = new List<Layer> { new Layer("toe.concrete", PileRoles.Concrete, concrete, 0) };
            var laps = type.Laps.Where(lap => lap.To > from).Select(lap =>
            {
                double half = type.SpiralInsideDiameter.Value / 2, high = -Math.Max(from, lap.From), low = -lap.To;
                return (Primitive)new Polygon(pile, new[] { paper.M(-half, low), paper.M(half, low), paper.M(half, high), paper.M(-half, high) }, null, PileRoles.Lap, null);
            }).ToList();
            if (laps.Count > 0) layers.Add(new Layer("toe.lap", PileRoles.Lap, laps, 0));
            double steelEnd = length + PileBottom.SteelBelowCage(type);
            List<Primitive> spiral = DetailParts.Spiral(type, paper, from, steelEnd).Lines, rings = DetailParts.Rings(type, paper, from, steelEnd).Lines;
            if (spiral.Count > 0) layers.Add(new Layer("toe.spiral", PileRoles.Spiral, spiral, 1));
            if (rings.Count > 0) layers.Add(new Layer("toe.ring", PileRoles.Ring, rings, 1));
            var (ending, above) = Bars(type, plan, laps.Count > 0);
            foreach (IGrouping<double, (CageBar Bar, double X)> size in ending.Concat(above).GroupBy(b => b.Bar.Bar))
            {
                string role = PileRoles.Bar(type, size.Key);
                layers.Add(new Layer("toe.bar." + DetailParts.Length(size.Key), role, size.GroupBy(b => (b.Bar.Mark, Math.Round(b.X, 3), b.Bar.From, b.Bar.To)).Select(b => b.First()).Select(b =>
                    (Primitive)new Polyline(new EntityRef(PileEntities.Bar, b.Bar.Mark),
                                            new[] { paper.M(b.X, -Math.Max(b.Bar.From, from)), paper.M(b.X, -b.Bar.To) }, false,
                                            new StrokeStyle(role, LineKind.Solid, b.Bar.Bar / sc, SizeUnit.Paper))).ToList(), 2));
            }

            layers.Add(new Layer("toe.texts", PileRoles.Annotation, Notes(type, plan, Callouts(type, plan, shown), shown), 1));
            return new Scene(new Point2(0, 0), layers, 1, version);
        }

        private static List<Primitive> Notes(PileTypeSchedule type, Plan plan, List<DetailCallout> callouts, EndNotes shown = null)
        {
            var paper = new DetailParts.Paper(plan.Ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double sc = plan.Ratio, length = type.Row.CageLength, from = length - plan.Cage;
            double face = type.Row.Diameter / 2 / sc, top = -from / sc, cage = -length / sc, toe = cage - plan.Shaft;
            IReadOnlyList<LevelText> levels = Levels(type, plan);
            var notes = new List<Primitive>();
            shown?.Record(levels);
            if (levels.Count > 0) notes.AddRange(DetailParts.Levels(pile, paper, face, levels, Past(type), LevelsWidth(type, plan, levels)));
            // Draw BAR BOTTOM separately so neither the cage nor the toe moves. Leave it to the elevation if its words would overlap.
            double lowest = ElevationScene.MainBarBottom(type);
            if (type.CutOff.HasValue && lowest > length + BarCutting.Tolerance)
            {
                string words = "BAR BOTTOM" + (plan.TwoLines ? "\n" : " ") + ElevationScene.Level(type, lowest);
                var bottom = new[] { new LevelText(words, -lowest / sc) };
                if (DetailParts.LevelsTop(bottom) <= levels.Min(l => l.Y) - DetailParts.Hangs(levels))
                    notes.AddRange(DetailParts.Levels(pile, paper, face, bottom, Past(type),
                                                      Math.Max(LevelsWidth(type, plan, levels), DetailParts.LevelsWidth(bottom))));
            }
            // A ring drawn level with the upper callouts is called out over them, and one over the spiral's row before the spiral, so
            // that no leader crosses another.
            double first = cage + Math.Max(Rows(type, plan, levels, callouts), top - cage - ClearMm - TopMm);
            var ringMarks = new HashSet<string>(type.Rings.Select(r => r.Mark));
            double between = first - DetailParts.RowMm * callouts.Where(c => !ringMarks.Contains(c.Entity.Key)).Sum(Lines) / 2;
            var spiralMarks = new HashSet<string>(type.Bars.Where(b => b.Role == BarRole.Spiral).Select(b => b.Mark));
            double spiralRow = first - DetailParts.RowMm * callouts.Where(c => !ringMarks.Contains(c.Entity.Key) && !spiralMarks.Contains(c.Entity.Key)).Sum(Lines);
            int Order(DetailCallout c) => !ringMarks.Contains(c.Entity.Key) ? spiralMarks.Contains(c.Entity.Key) ? 3 : 1
                                          : c.Places[0].High > between ? 0 : c.Places[0].High > spiralRow - DetailParts.RowMm / 2 ? 2 : 4;
            notes.AddRange(plan.Ordered
                ? DetailParts.OrderedCallouts(paper, face, face + CalloutOutMm, first, first - cage - Rows(type, plan, levels, callouts), callouts.OrderBy(Order),
                                              levels.Count > 0 ? DetailParts.LevelsTop(levels) : double.NegativeInfinity)
                : DetailParts.Callouts(paper, face + CalloutOutMm, first, callouts.OrderBy(Order)));

            // A dimension down the pile's side, its words level beside its line, a first line over them: left of the pile, or right with side 1.
            void Down(double high, double low, string words, int side = -1)
            {
                double off = side > 0 ? SideLineMm : LineMm, line = side * (face + off), start = side * (face + LineMm + WordsMm), end = start + side * DetailParts.Width(words), middle = (high + low) / 2;
                string[] lines = words.Split('\n');
                double centre = (start + end) / 2;
                if (plan.Measure != null)
                {
                    double half = lines.Max(plan.Measure) * RebarXSheet2.TextMm / Label.CapHeightPerEm / 2;
                    double left = -face - plan.Left;
                    centre = Math.Max(left + half, Math.Min(centre, left + plan.SlotWidth - half));
                }
                if (lines.Length > 1)
                    notes.Add(new Label(pile, paper.P(centre, middle + DetailParts.RowMm), lines[0], RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation));
                notes.Add(new Dimension(pile, paper.P(side * face, high), paper.P(side * face, low), side * off * paper.Mm, lines[lines.Length - 1], RebarXSheet2.TextMm, SizeUnit.Paper,
                                        paper.P(centre, middle), PileRoles.Annotation, DimensionTextSide.Above, false));
                notes.Add(new Polyline(pile, new[] { paper.P(centre, middle), paper.P(end, middle) }, false, DetailParts.Leader));
            }

            // Where the last ring and turn stop above the cage bottom, give their distance to the toe.
            // The levels already give the short shaft's length, whose dimension would overlap this one.
            double cross = type.Rings.Select(r => r.At)
                .Concat(type.Placements.Where(b => b.Role == BarRole.Spiral).Select(b => b.To)).DefaultIfEmpty(from).Max();
            bool same = type.BelowCage == null || type.BelowCage.Most - type.BelowCage.Least <= BarCutting.Tolerance;
            if (cross > from && cross < length - BarCutting.Tolerance && same && !PileBottom.Broken(type))
                Down(-cross / sc, toe, DetailParts.Length(length + Math.Max(0, PileBottom.Left(type)) - cross));
            else
            {
                string shaft = Shaft(type, !double.IsInfinity(plan.Room));
                if (plan.Shaft > 0 && shaft != null)
                {
                    Down(cage, toe, shaft);
                    if (shown != null) shown.BottomCover = shaft;
                }
            }
            if (PileBottom.Broken(type)) Down(cage, toe, Unreinforced(type, plan), 1);
            (double High, double Low, string Words)? pitch = Pitch(type, plan);
            // Not beside the side cover's words, under the break: a short cage's few turns can leave it no other place, and its callout gives it.
            if (pitch.HasValue && (type.Cover <= 0 || Math.Abs((pitch.Value.High + pitch.Value.Low) / 2 - (top - 2 * TopMm)) >= DetailParts.RowMm)) Down(pitch.Value.High, pitch.Value.Low, pitch.Value.Words);
            if (type.Cover > 0)
            {
                // The side cover, from the pile's face to the spiral, under the break (s2:444-446).
                if (shown != null) shown.SideCover = DetailParts.Length(type.Cover);
                notes.AddRange(DetailParts.SideCover(pile, paper, face, top - 2 * TopMm, type.Cover));
            }
            // Keep the anchor inside both CAD clipping edges after conversion to model coordinates.
            const double inset = 0.2;
            notes.Add(new Label(pile, paper.P(-face - plan.Left + inset, toe - plan.Foot + inset), Name + "   SCALE " + SectionUnits.Scale(sc), RebarXSheet2.TitleMm, SizeUnit.Paper,
                                LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            return notes;
        }

        /// <summary>
        /// On the elevation, a dashed box round what the detail draws and a leader from it to the detail's name, as at the pile's
        /// head (s2:467-481, toe_box()).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="plan">The detail's plan, for how much of the cage it shows.</param>
        /// <param name="elevation">The elevation, whose texts under the toe the name stays clear of.</param>
        /// <param name="ratio">The elevation's scale across, as 1:this.</param>
        /// <param name="exaggeration">Its vertical exaggeration.</param>
        /// <param name="reach">How far from the axis its box lets it draw, mm of the model.</param>
        /// <param name="size">The project drawing paper.</param>
        /// <param name="link">Sheet reference when both end details moved.</param>
        internal static Layer OnElevation(SheetSize size, PileTypeSchedule type, Plan plan, Scene elevation, double ratio, double exaggeration, double reach, string link = "")
        {
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double mm = ratio / 1000, up = mm / exaggeration;                                  // a mm of paper, in metres
            Point2 P(double across, double over) => new Point2(across * mm, over * up);
            double Y(double depth) => -depth * exaggeration / ratio;                           // the model's mm down, on paper
            double face = type.Row.Diameter / 2 / ratio, pixel = 2 * face / 110, length = type.Row.CageLength;
            // Centred on the pile, as the head's box is.
            double side = face + DetailParts.BoxOutMm, left = side;
            double high = Y(length - plan.Cage), toe = Y(length + PileBottom.Depth(type, RebarXSheet2.CageHeight(size, type)));
            double low = Math.Min(toe, Y(length + PileBottom.SteelBelowCage(type))) - 2.2;
            // The name stands right of every text under the toe: the elevation's own name and, on a narrow pile, its diameter. The
            // leader runs along the box's foot, over them, and then down to it. Half an em a character is over what those texts take.
            double Under(Point2 at, string text, double height, double share)
            {
                if (at.Y / up >= toe - 0.1) return 0;
                // The elevation title may have shifted left to clear the centring mark.
                if (link.Length > 0 && text.StartsWith("ELEVATION ", StringComparison.Ordinal))
                    return at.X / mm + SheetFont.PrintedMm(text) * height / RebarXSheet2.TextMm / 2;
                return at.X >= 0 ? at.X / mm + share * 0.5 * height / Label.CapHeightPerEm * text.Length : 0;
            }
            double texts = elevation.Layers.SelectMany(l => l.Primitives).Select(p => p is Label l ? Under(l.Anchor, l.Text, l.Size, l.Anchor.X > 0 ? 1 : 0.5)
                                                                                       : p is Dimension d && d.TextAt.HasValue ? Under(d.TextAt.Value, d.Text, d.Size, 0.5) : 0).Max();
            string caption = link.Length == 0 ? Name : Name + "\n" + link.TrimStart();
            double labelWidth = RebarXSheet2.Layout.NeedsStack(size) ? SheetFont.PrintedMm(caption) : DetailParts.Width(Name);
            double x = Math.Min(Math.Max(side + 6, texts + (link.Length == 0 ? 0 : 4)), reach / ratio - 2.5 - labelWidth), y = low - (link.Length == 0 ? 2.5 : 5);
            // Where the pile's diameter stands under the toe, level with the box's foot, the foot is open round its figure (#2859).
            Dimension figure = elevation.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().FirstOrDefault(d => d.From.Y == d.To.Y && d.From.Y < 0 && !d.TextAt.HasValue
                && low > (d.From.Y + d.Offset) / up && low < (d.From.Y + d.Offset) / up + ElevationScene.FigureRoomMm);
            double open = figure == null ? 0 : figure.Text.Length * ElevationScene.FigureWidth * RebarXSheet2.TextMm / 2 + 0.5;
            return new Layer("detail-box.toe", PileRoles.Annotation, new Primitive[]
            {
                figure == null ? new Polyline(pile, new[] { P(-left, high), P(side, high), P(side, low), P(-left, low) }, true, DetailParts.DetailBox)
                               : new Polyline(pile, new[] { P(open, low), P(side, low), P(side, high), P(-left, high), P(-left, low), P(-open, low) }, false, DetailParts.DetailBox),
                // On a pile so wide that its name starts under the box, straight down from the box's foot, not back through the name.
                new Polyline(pile, x < side ? new[] { P(x, low), P(x, y), P(x + 1.5, y) } : new[] { P(side, low), P(Math.Max(side, x - 3), low), P(x, y), P(x + 1.5, y) }, false, DetailParts.Leader),
                new Label(pile, P(x + 2.5, y), caption, RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation),
            }, 1);
        }

        // Count the whole cage. Where a lap shows, draw only the near half so rear bars do not look like a second bar
        // below the lap. Choose whole places before Around separates the bars, keeping both bars at each side.
        private static (List<(CageBar Bar, double X)> Ending, List<(CageBar Bar, double X)> Above) Bars(PileTypeSchedule type, Plan plan, bool nearOnly = false)
        {
            double length = type.Row.CageLength, from = length - plan.Cage;
            bool Ends(CageBar bar) => bar.To >= length - BarCutting.Tolerance;
            double steelEnd = length + PileBottom.SteelBelowCage(type);
            List<List<CageBar>> places = type.Lines.Select(line => line.Bars.Where(b => b.To > from + BarCutting.Tolerance && b.From < steelEnd - BarCutting.Tolerance).ToList())
                                                   .Where(line => line.Count > 0).GroupBy(line => line[0].Place).Select(here => here.SelectMany(line => line).ToList()).ToList();
            int n = places.Count;
            // A stopped line may be first in the schedule. Preserve its actual place when bars
            // were inserted, just as in the transverse section at the top of this detail.
            var ordered = type.Layout.HasFixedPositions(length, n)
                ? places.OrderBy(p => p[0].Place) : SpreadStops(places, Ends);
            List<(CageBar Bar, double X)> bars = ordered
                .Select((here, at) => (Here: here, Angle: type.Layout.AngleAt(length, at, n)))
                .Where(p => !nearOnly || Math.Sin(p.Angle) <= 1e-9)
                .SelectMany(p => SectionScene.Around(type, p.Here, p.Angle)).Select(b => (b.Bar, b.Radius * Math.Cos(b.Angle))).ToList();
            return (bars.Where(b => Ends(b.Bar)).ToList(), bars.Where(b => !Ends(b.Bar)).ToList());
        }

        private static IEnumerable<List<CageBar>> SpreadStops(List<List<CageBar>> places, Func<CageBar, bool> ends)
        {
            int n = places.Count, kept = places.Count(here => here.Any(ends)), k = 0;
            var round = new List<CageBar>[n];
            foreach (List<CageBar> here in places.Where(here => here.Any(ends))) round[k++ * n / kept] = here;
            // Those that stop at one depth are spread among those that stop at another, too.
            var stopped = new Queue<List<CageBar>>(places.Where(here => !here.Any(ends)).GroupBy(here => here.Max(b => b.To))
                .SelectMany(g => g.Select((here, i) => (Here: here, Share: (i + 0.5) / g.Count()))).OrderBy(p => p.Share).Select(p => p.Here));
            return round.Select(here => here ?? stopped.Dequeue());
        }

        // The callouts, top first: the main bars' over the spiral's and the rings' (s2:450-453).
        private static List<DetailCallout> Callouts(PileTypeSchedule type, Plan plan, EndNotes shown = null)
        {
            var paper = new DetailParts.Paper(plan.Ratio);
            double length = type.Row.CageLength, from = length - plan.Cage;
            (List<(CageBar Bar, double X)> ending, List<(CageBar Bar, double X)> above) = Bars(type, plan);
            IEnumerable<DetailCallout> Named(List<(CageBar Bar, double X)> bars)
                => bars.Count == 0 ? Enumerable.Empty<DetailCallout>()
                                   : DetailParts.BarCallouts(type, paper, bars, -bars.Min(b => b.Bar.To) / plan.Ratio, -bars.Max(b => Math.Max(b.Bar.From, from)) / plan.Ratio);
            double steelEnd = length + PileBottom.SteelBelowCage(type);
            var spiral = DetailParts.Spiral(type, paper, from, steelEnd, plan.Turns, shown).Callouts;
            var turns = spiral.SelectMany(c => c.Places).Select(p => p.Low).OrderBy(y => y).ToArray();
            var stopped = plan.Stops
                ? above.GroupBy(b => Math.Round(b.Bar.To)).OrderBy(g => g.Key).SelectMany(g => Named(g.ToList())
                    .Select(c => new DetailCallout(c.Entity, c.Words + "\n" + Bottom(type, plan, g.Key), c.X, c.Places)))
                : Named(above);
            IEnumerable<DetailCallout> goingOn = Named(ending);
            if (type.Laps.Any(lap => lap.To > from))
            {
                var near = Bars(type, plan, nearOnly: true);
                var drawn = near.Ending.Concat(near.Above).ToList();
                stopped = stopped.Select(c =>
                {
                    // The side line can carry both marks. Prefer a line clear of other marks by 1 mm in the model.
                    double x = near.Above.Where(b => b.Bar.Mark == c.Entity.Key &&
                            drawn.All(other => other.Bar.Mark == b.Bar.Mark || Math.Abs(other.X - b.X) >= 1))
                        .Select(b => b.X / plan.Ratio).DefaultIfEmpty(c.X).Max();
                    return new DetailCallout(c.Entity, c.Words, x, c.Places);
                });
                // The bar farthest right can be one at the back, which is not drawn: with an odd count, none stands before it.
                goingOn = goingOn.Select(c => new DetailCallout(c.Entity, c.Words,
                    near.Ending.Where(b => b.Bar.Mark == c.Entity.Key).Select(b => b.X / plan.Ratio).DefaultIfEmpty(c.X).Max(), c.Places));
            }
            return stopped.Concat(goingOn).Select(c => ClearOfTurns(c, turns)).Concat(spiral).Concat(DetailParts.Rings(type, paper, from, steelEnd, plan.Gaps, shown).Callouts)
                          .Select(c => Wrap(c.Fit(plan.Room - CalloutOutMm), plan, type.Row.Diameter)).ToList();
        }

        // A stop's level on one line; where the column has no room for that, its two halves (#1739).
        private static string Bottom(PileTypeSchedule type, Plan plan, double depth)
        {
            string line = "BOTTOM " + ElevationScene.Level(type, depth);
            return DetailParts.Width(line) * 10 / 11 <= plan.Room - CalloutOutMm ? line : "BOTTOM " + string.Join("\n", ElevationScene.LevelLines(type, depth));
        }

        // Keep each existing row unless it crosses the slot. Split the marks first, then a long
        // second row at a word boundary (BOTTOM / depth, or count and size / spacing).
        private static DetailCallout Wrap(DetailCallout callout, Plan plan, double diameter)
        {
            if (plan.Measure == null) return callout;
            double room = plan.SlotWidth - plan.Left - diameter / plan.Ratio - CalloutOutMm;
            bool FitsLine(string line) => plan.Measure(line) * RebarXSheet2.TextMm / Label.CapHeightPerEm <= room + 1e-6;
            string Split(string line)
            {
                if (FitsLine(line)) return line;
                int mark = BarLabels.AfterMark(line);
                if (mark >= 0) return line.Substring(0, mark) + "\n" + Split(line.Substring(mark + 1));
                int space = line.LastIndexOf(' ');
                if (space < 0) return line;
                return Split(line.Substring(0, space)) + "\n" + line.Substring(space + 1);
            }
            string words = string.Join("\n", callout.Words.Split('\n').Select(Split));
            return words == callout.Words ? callout : new DetailCallout(callout.Entity, words, callout.X, callout.Places);
        }

        // Leave 1.2 mm of paper either side of each turn, unless the pitch leaves nowhere for the dot between two of them: the
        // strip left at the break alone is far from the rows, and would take every bar's dot.
        private static DetailCallout ClearOfTurns(DetailCallout bar, double[] turns)
        {
            const double gap = 1.2;
            var places = new List<(double Low, double High)>();
            foreach (var place in bar.Places)
            {
                double low = place.Low;
                foreach (double turn in turns)
                {
                    if (turn - gap > place.High) break;
                    if (turn - gap >= low) places.Add((low, turn - gap));
                    low = Math.Max(low, turn + gap);
                }
                if (low <= place.High) places.Add((low, place.High));
            }
            bool close = bar.Places.Any(place => turns.Count(turn => turn > place.Low && turn < place.High) > 1
                                                 && !places.Any(p => p.Low > place.Low && p.High < place.High));
            return places.Count == 0 || close ? bar : new DetailCallout(bar.Entity, bar.Words, bar.X, places);
        }

        // Words on two lines, parted at their first separator.
        private static string InTwo(string words, string at)
        {
            int i = words.IndexOf(at, StringComparison.Ordinal);
            return i < 0 ? words : words.Substring(0, i) + "\n" + words.Substring(i + at.Length);
        }

        // The words of a broken shaft, on two lines where the plan has no room for one.
        private static string Unreinforced(PileTypeSchedule type, Plan plan)
        {
            string words = PileBottom.Unreinforced(type);
            return LineMm + WordsMm + DetailParts.Width(words) + PileBottom.CapitalsMm <= plan.Room ? words : InTwo(words, " ");
        }

        // The spiral's pitch, on two turns next to each other left of the axis, the second from the last at the pitch where the cage has
        // them (s2:441-443), or null.
        private static (double High, double Low, string Words)? Pitch(PileTypeSchedule type, Plan plan)
        {
            BarPlacement bar = type.Placements.Where(b => b.Role == BarRole.Spiral && b.Bar.B.HasValue).OrderBy(b => b.To).LastOrDefault();
            if (bar == null || !(bar.Bar.B.Value / plan.Ratio >= LeastPitchMm)) return null;
            double pitch = bar.Bar.B.Value, from = Math.Max(bar.From, type.Row.CageLength - plan.Cage) - BarCutting.Tolerance;
            IReadOnlyList<SpiralHalf> halves = SpiralWinding.Of(type, bar);
            // Whole turns at the pitch, over the flat ones at the cage's end.
            double[] turns = halves.Zip(halves.Skip(1), (f, b) => (Front: f, Back: b)).Where(t => t.Front.Front && t.Front.AtPitch && t.Back.AtPitch && t.Front.From >= from)
                                   .Select(t => t.Front.From).ToArray();
            if (turns.Length == 0) return null;
            double at = turns[Math.Max(0, turns.Length - 2)];
            return (-at / plan.Ratio, -(at + pitch) / plan.Ratio, DetailParts.Length(pitch));
        }

        // The words of the shaft under the cage where it is drawn whole: its length, or its shortest to its longest, on two lines in a
        // narrow detail. Null where broken.
        private static string Shaft(PileTypeSchedule type, bool narrow)
        {
            if (PileBottom.Broken(type) || PileBottom.SteelBelowCage(type) > BarCutting.Tolerance || !(PileBottom.Left(type) > 0)) return null;
            string words = type.BelowCage == null ? DetailParts.Length(type.BottomCover.Value) : PileBottom.Lengths(type);
            return narrow ? InTwo(words, " ") : words;
        }

        // CAGE BOTTOM where the piles share a cut-off, and the toe, or the highest over the deepest. Draw adds BAR BOTTOM
        // below these levels where it fits, without changing the plan.
        private static IReadOnlyList<LevelText> Levels(PileTypeSchedule type, Plan plan)
        {
            var levels = new List<LevelText>();
            double cage = -type.Row.CageLength / plan.Ratio;
            if (type.CutOff.HasValue || PileBottom.Broken(type))
                levels.Add(new LevelText("CAGE BOTTOM" + (plan.TwoLines ? "\n" : " ")
                    + string.Join("\n", ElevationScene.LevelLines(type, type.Row.CageLength)), cage));
            if (type.Toe != null && plan.Shaft > 0)
            {
                var (high, low) = ElevationScene.ToeLevels(type).Value;
                levels.Add(new LevelText("TOE " + high + (high != low ? "\nTO " + low : ""), cage - plan.Shaft));
            }
            return levels;
        }
    }
}
