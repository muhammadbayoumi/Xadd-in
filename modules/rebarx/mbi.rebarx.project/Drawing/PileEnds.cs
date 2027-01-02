using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    // Collected while drawing the chosen plans only. Equal figures in different
    // runs, or on a pitch dimension instead of a cover, are not interchangeable.
    internal sealed class EndNotes
    {
        // The cap is limited by the nearer edge. Callouts on the right
        // can use all the way to that edge of the elevation, in paper mm.
        internal EndNotes(double rightMm) => RightMm = rightMm;
        internal double RightMm { get; }
        internal bool Narrow, BehindLetters;
        internal double CentreX = double.PositiveInfinity, MarkDepth = double.PositiveInfinity;
        internal readonly List<string> Omitted = new List<string>();
        internal readonly HashSet<SectionCut> Unmarked = new HashSet<SectionCut>();
        internal readonly List<(IReadOnlyList<string> Marks, double From, double To)> Repeated =
            new List<(IReadOnlyList<string>, double, double)>();
        private readonly List<string> _ranges = new List<string>();
        private int _total;

        internal SectionCut[] Spread(IReadOnlyList<SectionCut> cuts, int keep)
        {
            _total = cuts.Count;
            var selected = new HashSet<int>(Enumerable.Range(0, keep)
                .Select(i => (int)System.Math.Round(i * (cuts.Count - 1.0) / System.Math.Max(1, keep - 1))));
            for (int i = 0; i < cuts.Count; i++)
            {
                if (selected.Contains(i)) continue;
                string first = cuts[i].Letter;
                Unmarked.Add(cuts[i]);
                while (i + 1 < cuts.Count && !selected.Contains(i + 1)) Unmarked.Add(cuts[++i]);
                _ranges.Add(first == cuts[i].Letter ? first : first + " to " + cuts[i].Letter);
            }
            return cuts.Where(c => !Unmarked.Contains(c)).ToArray();
        }

        internal void Warn(PileTypeSchedule type, int sheet, System.Action<(string Title, string Detail)> report)
        {
            if (report == null || Omitted.Count + Unmarked.Count + Repeated.Count == 0) return;
            string ListOf(List<string> items, bool brief)
                => brief && items.Count > 3 ? string.Join(", ", items.Take(3)) + " and " + (items.Count - 3) + " more"
                                            : string.Join(", ", items);
            string Message(bool brief)
            {
                var names = new List<string>();
                if (Omitted.Count > 0) names.Add(ListOf(Omitted, brief));
                if (_ranges.Count > 0)
                    names.Add("section marks " + ListOf(_ranges, brief) + " (" + Unmarked.Count + " of " + _total + ")");
                if (Repeated.Count > 0)
                {
                    string Depth(double mm) => (mm / 1000).ToString("0.00#", System.Globalization.CultureInfo.InvariantCulture) + " m";
                    var marks = Repeated.SelectMany(r => r.Marks).Distinct().OrderBy(m => m).Select(m => "(" + BarLabels.Number(m) + ")").ToList();
                    names.Add(Repeated.Count + " repeated tie callouts for " + (marks.Count == 2 ? string.Join(" and ", marks) : ListOf(marks, brief))
                        + " from " + Depth(Repeated.Min(r => r.From)) + " to " + Depth(Repeated.Max(r => r.To)) + " below cut-off");
                }
                return "Sheet " + sheet + " has too little room. RebarX left out " + string.Join(", ", names) + ".";
            }
            string levels = Unmarked.Count == 0 ? "" : " Unmarked cuts: " + string.Join(", ", Unmarked.OrderBy(c => c.At)
                .Select(c => c.Letter + " at " + ElevationScene.Level(type, c.At))) + ".";
            report((Message(true), Message(false) + levels + " Check the zone lengths in Cage and the sections sheets."));
        }

        internal readonly HashSet<(CageRing Last, string Gap)> Gaps = new HashSet<(CageRing, string)>();
        internal readonly HashSet<SpiralExtraTurns> Turns = new HashSet<SpiralExtraTurns>();
        internal readonly HashSet<string> Levels = new HashSet<string>();
        internal string SideCover, BottomCover;

        internal void Record(IEnumerable<LevelText> levels)
        {
            foreach (var level in levels) Levels.Add(level.Text.Replace('\n', ' '));
        }

        internal static string SpiralName(IReadOnlyList<string> marks, string sizeAndPitch)
            => marks.Count > 1 ? BarLabels.Of(marks, sizeAndPitch, null) : sizeAndPitch;
    }

    /// <summary>The two details at the first scale that fits both slots.</summary>
    internal static class PileEnds
    {
        internal const double HeadWidth = 177.88, HeadHeight = 114.25;
        internal const double ToeWidth = 170.12, ToeHeight = 91.0;

        internal static (HeadDetailScene.Plan Head, ToeDetailScene.Plan Toe) Plans(
            SheetSize size, PileTypeSchedule type, double headWidth, double headHeight, double toeWidth, double toeHeight = ToeHeight) =>
            HeadDetailScene.Plans(size, type, headWidth, headHeight)
                .Select(plan => (Head: plan, Toe: ToeDetailScene.PlanAt(type, toeWidth, toeHeight, plan.Ratio)))
                .First(pair => pair.Toe != null);

        /// <summary>
        /// The two for the pane, or null where no scale holds them. The pane scrolls, so its paper may be taller than the sheet's slot:
        /// it takes the least height at which every note stands, and says what the enlarged pair of sheet 2 says.
        /// </summary>
        internal static (Viewport Head, Viewport Toe)? Of(SheetSize size, PileTypeSchedule type, string version)
        {
            (HeadDetailScene.Plan Head, ToeDetailScene.Plan Toe) best = default;
            double tall = 0;
            int most = -1;
            // Try 1.5 before 1.6 so a short cage with long projecting steel (case 13)
            // can fit its notes without a blank band above the toe.
            foreach (double times in new[] { 1, 1.3, 1.5, 1.6, 2 })
            {
                var pair = Plans(size, type, HeadWidth, HeadHeight * times, ToeWidth, ToeHeight * times);
                // The last scale is taken without asking whether the words fit.
                if (pair.Head.Ratio == DetailParts.Ratios.Last()) continue;
                int notes = new[] { pair.Head.Turns, pair.Head.Gaps, pair.Toe.Turns, pair.Toe.Gaps, pair.Toe.Stops }.Count(said => said);
                if (notes <= most) continue;
                (best, tall, most) = (pair, times, notes);
                if (notes == 5) break;
            }
            if (most < 0) return null;

            var (head, toe) = best;
            // The toe fills its paper with more of the cage. The head ends over its cap, with nothing above it.
            var h = new Bounds(0, 0, HeadWidth, System.Math.Min(HeadHeight * tall, HeadDetailScene.Height(type, head)));
            var t = new Bounds(0, 0, ToeWidth, ToeHeight * tall);
            return (new Viewport(RebarXSheet2.HeadDetailSlot, InPane(HeadDetailScene.Draw(type, head, version), HeadDetailScene.Name),
                        RebarXSheet2.Placed(h, head.Ratio, 1, HeadDetailScene.Origin(h, head))),
                    new Viewport(RebarXSheet2.ToeDetailSlot, InPane(ToeDetailScene.Draw(type, toe, version), ToeDetailScene.Name),
                        RebarXSheet2.Placed(t, toe.Ratio, 1, ToeDetailScene.Origin(type, t, toe))));
        }

        // The pane scales the paper to its width. Its details have no links to zones.
        private static Scene InPane(Scene scene, string title)
        {
            Primitive Unlinked(Primitive shape)
            {
                if (shape is Label label)
                {
                    string text = label.Text.StartsWith(title + "   ", System.StringComparison.Ordinal) ? title : label.Text;
                    return new Label(default, label.Anchor, text, label.Size, label.Unit, label.Alignment,
                        label.Angle, label.Role, label.Halo, label.OffsetAcross, label.OffsetUp);
                }
                if (shape is Polygon p) return new Polygon(default, p.Outer, p.Holes, p.FillRole, p.Stroke, p.Pattern);
                if (shape is Polyline line) return new Polyline(default, line.Points, line.Closed, line.Stroke);
                if (shape is Marker m) return new Marker(default, m.Point, m.Kind, m.Size, m.Unit, m.Role);
                if (shape is Dimension d) return new Dimension(default, d.From, d.To, d.Offset, d.Text, d.Size, d.Unit,
                    d.TextAt, d.Role, d.TextSide, d.Halo, d.LineBreak);
                return shape;
            }

            var layers = scene.Layers.Select(l => new Layer(l.Id, l.Role, l.Primitives.Select(Unlinked).ToList(), l.HitPriority));
            return new Scene(scene.LocalOrigin, layers.ToList(), scene.VerticalExaggeration, scene.Version);
        }
    }
}
