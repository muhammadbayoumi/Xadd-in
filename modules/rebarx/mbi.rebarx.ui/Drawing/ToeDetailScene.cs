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
    /// (s2:408-464, toe_detail()): the main bars and the spiral ending over the toe, the ring at the cage's bottom, the bottom
    /// cover, the side cover and one pitch dimensioned, and CAGE BOTTOM and TOE in one column. It is laid out as the pile head's
    /// detail beside it is, its dimensions left of the pile and its levels right, under the callouts. A shaft long enough for the
    /// elevation's break line has one here too (<see cref="PileBottom"/>). Every length and level is the schedule's.
    /// </summary>
    internal static class ToeDetailScene
    {
        /// <summary>The detail's name, here and on the elevation (s2:464, :467).</summary>
        internal const string Name = "DETAIL: PILE TOE";

        // The scales, finest first: rev 7's 1:20; 1:25 (#1893), 1:30 and 1:40, this session's, so that a wide pile's detail need not
        // print smaller than its elevation, which goes down in no steps; then ISO 5455's next.
        private static readonly double[] Ratios = { 20, 25, 30, 40, 50, 100, 200 };

        // Down the slot, mm: over the cage's break; under the toe, the name; between two rows of words; and the shaft under the cage
        // where it is broken, room for two lines of the toe's range and its length. The session's own, but the name's, the head's.
        private const double TopMm = 4, FootMm = 11, ClearMm = 2.5, ShaftMm = 30, GapMm = 3, ZigMm = 1.5;

        // Across, mm: a dimension's line from the pile's face and its words from the line (s2:438-443); the callouts' texts from the
        // face, as at the head; the least left of the pile.
        private const double LineMm = 4, WordsMm = 2, CalloutOutMm = 7, LeastLeftMm = 12;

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
        }

        /// <summary>
        /// How the detail is drawn in a slot of the size given: at the finest scale whose pile, words and callouts it holds, at the
        /// last where none does.
        /// </summary>
        internal static Plan PlanOf(PileTypeSchedule type, double widthMm, double heightMm)
            => Ratios.SelectMany(r => new[] { At(type, r, heightMm, false), At(type, r, heightMm, true) }).FirstOrDefault(p => p != null && Width(type, p) <= widthMm + 1e-6)
               ?? At(type, Ratios[Ratios.Length - 1], heightMm, true, true);

        /// <summary>
        /// The width the detail asks for, no less than the one given and no more than <paramref name="mostWidth"/>, mm: enough for a
        /// scale no smaller than the elevation's (the owner's rule for the head, #1893, and the coordinator's for the toe); where
        /// there is no such room, the one given.
        /// </summary>
        internal static double WidthOf(PileTypeSchedule type, double widthMm, double heightMm, double mostWidth)
        {
            foreach (double ratio in Ratios.Where(r => r <= RebarXSheet2.ElevationRatioOf(type) + 1e-9))
            {
                foreach (bool twoLines in new[] { false, true })
                {
                    Plan plan = At(type, ratio, heightMm, twoLines);
                    double width = plan == null ? double.PositiveInfinity : Math.Max(widthMm, Width(type, plan));
                    if (width <= Math.Max(widthMm, mostWidth)) return width;
                }
            }
            return widthMm;
        }

        // The width of the detail as planned, mm: its dimensions and their words, the pile, and its levels, callouts or length.
        private static double Width(PileTypeSchedule type, Plan plan)
        {
            IReadOnlyList<LevelText> levels = Levels(type, plan);
            // A callout, mostly figures and spaces, takes 0.48 em of Segoe UI a character: 10 in 11 of Width's 0.55 is over it.
            double right = Callouts(type, plan).Select(c => CalloutOutMm + DetailParts.Width(c.Words) * 10 / 11).Concat(new[] { 0.0 }).Max();
            if (levels.Count > 0) right = Math.Max(right, DetailParts.LevelsWidth(levels));
            if (PileBottom.Broken(type)) right = Math.Max(right, LineMm + WordsMm + DetailParts.Width(PileBottom.Unreinforced(type)));
            return plan.Left + type.Row.Diameter / plan.Ratio + right;
        }

        // The plan at one scale, or null where the height does not hold it; with always, the nearest to it.
        private static Plan At(PileTypeSchedule type, double ratio, double heightMm, bool twoLines, bool always = false)
        {
            var plan = new Plan { Ratio = ratio, TwoLines = twoLines, Shaft = PileBottom.Broken(type) ? ShaftMm : Math.Max(0, PileBottom.Left(type)) / ratio };
            IReadOnlyList<LevelText> levels = Levels(type, plan);
            plan.Foot = FootMm + DetailParts.Hangs(levels);
            // The cage's lower half at most, as the rest is the elevation's, or what the callouts over the levels need.
            double room = heightMm - TopMm - plan.Foot - plan.Shaft, length = type.Row.CageLength;
            plan.Cage = Math.Min(Math.Max(room, 1) * ratio, length / 2);
            double needed = Rows(type, plan, levels) + 2 * ClearMm;
            if (plan.Cage < needed * ratio) plan.Cage = Math.Min(Math.Max(room, 1) * ratio, Math.Min(length, needed * ratio));
            if (needed > room + 1e-6 && !always) return null;
            IEnumerable<string> words = new[] { Shaft(type) ?? "", DetailParts.Length(type.Cover), Pitch(type, plan)?.Words ?? "" };
            plan.Left = Math.Max(LeastLeftMm, LineMm + WordsMm + words.Max(DetailParts.Width) + 1);
            return plan;
        }

        // How far the callouts' first row stands over the cage's bottom, mm of paper: they end clear over the levels' texts.
        private static double Rows(PileTypeSchedule type, Plan plan, IReadOnlyList<LevelText> levels)
            => Math.Max(0, DetailParts.LevelsTop(levels) + type.Row.CageLength / plan.Ratio) + ClearMm + Math.Max(0, Callouts(type, plan).Count - 1) * DetailParts.RowMm;

        /// <summary>Where the scene's origin, the pile's axis at the cut-off, stands: far over the slot, which holds the toe on its foot.</summary>
        internal static Point2 Origin(PileTypeSchedule type, Bounds slot, Plan plan)
            => new Point2(slot.MinX + plan.Left + type.Row.Diameter / 2 / plan.Ratio, slot.MinY + plan.Foot + plan.Shaft + type.Row.CageLength / plan.Ratio);

        /// <summary>Draws the detail as <paramref name="plan"/> gives it.</summary>
        /// <param name="type">The pile type's schedule, whose drawing does not stop.</param>
        /// <param name="plan">The scale and the extents.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        internal static Scene Draw(PileTypeSchedule type, Plan plan, string version)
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
            List<Primitive> spiral = DetailParts.Spiral(type, paper, from, length).Lines, rings = DetailParts.Rings(type, paper, from, length).Lines;
            if (spiral.Count > 0) layers.Add(new Layer("toe.spiral", PileRoles.Spiral, spiral, 1));
            if (rings.Count > 0) layers.Add(new Layer("toe.ring", PileRoles.Ring, rings, 1));
            (List<(CageBar Bar, double X)> ending, List<(CageBar Bar, double X)> above) = Bars(type, plan);
            foreach (IGrouping<double, (CageBar Bar, double X)> size in ending.Concat(above).GroupBy(b => b.Bar.Bar))
            {
                string role = PileRoles.Bar(type, size.Key);
                layers.Add(new Layer("toe.bar." + DetailParts.Length(size.Key), role, size.GroupBy(b => (b.Bar.Mark, Math.Round(b.X, 3))).Select(b => b.First()).Select(b =>
                    (Primitive)new Polyline(new EntityRef(PileEntities.Bar, b.Bar.Mark),
                                            new[] { paper.M(b.X, -Math.Max(b.Bar.From, from)), paper.M(b.X, -Math.Min(b.Bar.To, length)) }, false,
                                            new StrokeStyle(role, LineKind.Solid, b.Bar.Bar / sc, SizeUnit.Paper))).ToList(), 2));
            }

            IReadOnlyList<LevelText> levels = Levels(type, plan);
            var notes = new List<Primitive>();
            if (levels.Count > 0) notes.AddRange(DetailParts.Levels(pile, paper, face, levels));
            // A ring drawn level with the upper callouts is called out over them, so that no leader crosses another.
            double first = cage + Math.Max(Rows(type, plan, levels), top - cage - ClearMm - TopMm);
            List<DetailCallout> callouts = Callouts(type, plan);
            var ringMarks = new HashSet<string>(type.Rings.Select(r => r.Mark));
            double between = first - DetailParts.RowMm * callouts.Count(c => !ringMarks.Contains(c.Entity.Key)) / 2;
            notes.AddRange(DetailParts.Callouts(paper, face + CalloutOutMm, first, callouts.OrderBy(c => ringMarks.Contains(c.Entity.Key) && c.Places[0].High > between ? 0 : 1)));

            // A dimension down the pile's side, its words level beside its line: left of the pile, or right with side 1.
            void Down(double high, double low, string words, int side = -1)
            {
                double line = side * (face + LineMm), start = line + side * WordsMm, end = start + side * DetailParts.Width(words), middle = (high + low) / 2;
                notes.Add(new Dimension(pile, paper.P(side * face, high), paper.P(side * face, low), side * LineMm * paper.Mm, words, RebarXSheet2.TextMm, SizeUnit.Paper,
                                        paper.P((start + end) / 2, middle), PileRoles.Annotation, DimensionTextSide.Above, false));
                notes.Add(new Polyline(pile, new[] { paper.P((start + end) / 2, middle), paper.P(end, middle) }, false, DetailParts.Leader));
            }

            if (plan.Shaft > 0 && Shaft(type) != null) Down(cage, toe, Shaft(type));
            if (PileBottom.Broken(type)) Down(cage, toe, PileBottom.Unreinforced(type), 1);
            (double High, double Low, string Words)? pitch = Pitch(type, plan);
            if (pitch.HasValue) Down(pitch.Value.High, pitch.Value.Low, pitch.Value.Words);
            if (type.Cover > 0)
            {
                // The side cover, from the pile's face to the spiral, under the break (s2:444-446).
                double y = top - 2 * TopMm, start = -face - WordsMm, end = start - DetailParts.Width(DetailParts.Length(type.Cover));
                notes.Add(new Dimension(pile, paper.P(-face, y), paper.P(-face + type.Cover / sc, y), 0, DetailParts.Length(type.Cover), RebarXSheet2.TextMm, SizeUnit.Paper,
                                        paper.P((start + end) / 2, y), PileRoles.Annotation, DimensionTextSide.Above, false));
                notes.Add(new Polyline(pile, new[] { paper.P((start + end) / 2, y), paper.P(end, y) }, false, DetailParts.Leader));
            }
            notes.Add(new Label(pile, paper.P(-face - plan.Left, toe - plan.Foot + 0.2), Name + "   " + SectionUnits.Scale(sc), RebarXSheet2.TitleMm, SizeUnit.Paper,
                                LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            layers.Add(new Layer("toe.texts", PileRoles.Annotation, notes, 1));
            return new Scene(new Point2(0, 0), layers, 1, version);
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
        internal static Layer OnElevation(PileTypeSchedule type, Plan plan, Scene elevation, double ratio, double exaggeration, double reach)
        {
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double mm = ratio / 1000, up = mm / exaggeration;                                  // a mm of paper, in metres
            Point2 P(double across, double over) => new Point2(across * mm, over * up);
            double Y(double depth) => -depth * exaggeration / ratio;                           // the model's mm down, on paper
            double face = type.Row.Diameter / 2 / ratio, pixel = 2 * face / 110, length = type.Row.CageLength;
            // 6 mm out as at the head, or short of the depths' and the callouts' texts on a narrow pile; and on the left between the
            // toe's mark and its words, or before the mark where it is further out than the depths' texts; on the right of a broken shaft, between its length's line and words.
            double right = face + Math.Min(PileBottom.Broken(type) ? 5.5 : 6, 15 * pixel), left = face + (15 * pixel >= 5.8 ? 5.8 : Math.Min(2.4, 15 * pixel));
            double high = Y(length - plan.Cage), toe = Y(length) - PileBottom.Depth(type, RebarXSheet2.CageHeight(type)) * exaggeration / ratio, low = toe - 2.2;
            // The name stands right of every text under the toe: the elevation's own name and, on a narrow pile, its diameter. The
            // leader runs along the box's foot, over them, and then down to it. Half an em a character is over what those texts take.
            double Under(Point2 at, string text, double size, double share) => at.Y / up < toe - 0.1 && at.X >= 0 ? at.X / mm + share * 0.5 * size / Label.CapHeightPerEm * text.Length : 0;
            double texts = elevation.Layers.SelectMany(l => l.Primitives).Select(p => p is Label l ? Under(l.Anchor, l.Text, l.Size, l.Anchor.X > 0 ? 1 : 0.5)
                                                                                       : p is Dimension d && d.TextAt.HasValue ? Under(d.TextAt.Value, d.Text, d.Size, 0.5) : 0).Max();
            double x = Math.Min(Math.Max(right + 4, texts), reach / ratio - 2.5 - DetailParts.Width(Name)), y = low - 2.5;
            return new Layer("detail-box.toe", PileRoles.Annotation, new Primitive[]
            {
                new Polyline(pile, new[] { P(-left, high), P(right, high), P(right, low), P(-left, low) }, true, DetailParts.DetailBox),
                new Polyline(pile, new[] { P(right, low), P(Math.Max(right, x - 3), low), P(x, y), P(x + 1.5, y) }, false, DetailParts.Leader),
                new Label(pile, P(x + 2.5, y), Name, RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation),
            }, 1);
        }

        // The bars drawn: those at the cage's bottom, and those at the drawn part's top that stop before it.
        private static (List<(CageBar Bar, double X)> Ending, List<(CageBar Bar, double X)> Above) Bars(PileTypeSchedule type, Plan plan)
        {
            double length = type.Row.CageLength;
            List<(CageBar Bar, double X)> ending = DetailParts.BarsAt(type, length - BarCutting.Tolerance);
            return (ending, DetailParts.BarsAt(type, length - plan.Cage).Where(a => !ending.Any(e => e.Bar.Mark == a.Bar.Mark && e.Bar.To == a.Bar.To && e.Bar.From == a.Bar.From)).ToList());
        }

        // The callouts, top first: the main bars' over the spiral's and the rings' (s2:450-453).
        private static List<DetailCallout> Callouts(PileTypeSchedule type, Plan plan)
        {
            var paper = new DetailParts.Paper(plan.Ratio);
            double length = type.Row.CageLength, from = length - plan.Cage;
            (List<(CageBar Bar, double X)> ending, List<(CageBar Bar, double X)> above) = Bars(type, plan);
            IEnumerable<DetailCallout> Named(List<(CageBar Bar, double X)> bars)
                => bars.Count == 0 ? Enumerable.Empty<DetailCallout>()
                                   : DetailParts.BarCallouts(type, paper, bars, -bars.Min(b => Math.Min(b.Bar.To, length)) / plan.Ratio, -bars.Max(b => Math.Max(b.Bar.From, from)) / plan.Ratio);
            return Named(above).Concat(Named(ending)).Concat(DetailParts.Spiral(type, paper, from, length).Callouts).Concat(DetailParts.Rings(type, paper, from, length).Callouts).ToList();
        }

        // The spiral's pitch, on two turns next to each other left of the axis, the second and third from the bottom where the cage has
        // them (s2:441-443), or null.
        private static (double High, double Low, string Words)? Pitch(PileTypeSchedule type, Plan plan)
        {
            ScheduleBar bar = type.Bars.Where(b => b.Role == BarRole.Spiral && b.B.HasValue).OrderBy(b => b.To).LastOrDefault();
            if (bar == null || !(bar.B.Value / plan.Ratio >= LeastPitchMm)) return null;
            double pitch = bar.B.Value, from = Math.Max(bar.From, type.Row.CageLength - plan.Cage);
            int last = (int)Math.Floor((bar.To - bar.From + BarCutting.Tolerance) / pitch), first = (int)Math.Ceiling((from - bar.From - BarCutting.Tolerance) / pitch);
            int low = Math.Max(first + 1, last - 1);
            if (low > last) return null;
            double at = bar.From + low * pitch;
            return (-(at - pitch) / plan.Ratio, -at / plan.Ratio, DetailParts.Length(pitch));
        }

        // The words of the shaft under the cage where it is drawn whole: its length, or its shortest to its longest. Null where broken.
        private static string Shaft(PileTypeSchedule type)
        {
            if (PileBottom.Broken(type) || !(PileBottom.Left(type) > 0)) return null;
            return type.BelowCage == null ? DetailParts.Length(type.BottomCover.Value) : PileBottom.Lengths(type);
        }

        // CAGE BOTTOM where the piles share a cut-off, and the toe, or the highest over the deepest; where the levels are known.
        private static IReadOnlyList<LevelText> Levels(PileTypeSchedule type, Plan plan)
        {
            var levels = new List<LevelText>();
            double cage = -type.Row.CageLength / plan.Ratio;
            if (type.CutOff.HasValue) levels.Add(new LevelText("CAGE BOTTOM" + (plan.TwoLines ? "\n" : " ") + ElevationScene.Level(type, type.Row.CageLength), cage));
            if (type.Toe != null && plan.Shaft > 0)
                levels.Add(new LevelText("TOE " + ElevationScene.ThreeDecimals(type.Toe.Most)
                                         + (type.Toe.Most > type.Toe.Least ? "\nTO " + ElevationScene.ThreeDecimals(type.Toe.Least) : ""), cage - plan.Shaft));
            return levels;
        }
    }
}
