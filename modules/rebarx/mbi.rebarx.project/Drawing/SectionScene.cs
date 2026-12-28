using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// A pile type's cross-section at one cut, drawn as a platform scene from the core's computation alone (plan #310,
    /// part R2d).
    /// </summary>
    public static class SectionScene
    {
        private const double FullTurn = 2 * Math.PI;
        private static readonly Point2 Axis = new Point2(0, 0);

        // The stroke widths of the R2 drawing page (#350).
        private static readonly StrokeStyle SpiralStroke = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 1.4, SizeUnit.Device);

        // How many corners the pile's filled disc has: the session's own number (#1258), one a degree. The chord then falls
        // short of the circle by r (1 - cos 0.5 deg), under 4e-5 of the radius: 0.02 px on a pile drawn 1000 px across.
        private const int DiscCorners = 360;

        /// <summary>
        /// Draws a pile type's cross-section at one cut, from the core's computation only (plan #310, part R2d). The scene
        /// is in metres, x to the right and y up, with the pile's axis at (0, 0) and no vertical exaggeration: the pile as a
        /// filled area with an arc outline, in the elevation's concrete role and wash (the owner's choice A, #1258), the spiral and the ring as arcs a fixed width on screen (where two ring marks meet at the
        /// cut, the ring inside the larger bar), and each longitudinal bar at the cut a dot at its size, the first at the top
        /// and the rest clockwise. Where the cut crosses a lap, a bar line has two bars there, or three where a stock lap
        /// overlaps a size-change lap, and a bundle has two or three (#1501): all are drawn, side by side and touching. Each layer takes a role
        /// (<see cref="PileRoles"/>). A bar type left out is not drawn (#1839). In the middle, a type that bundles its bars
        /// names its zone at the cut, and where no main bar reaches the cut the middle says NO MAIN BARS (#2278). A type whose drawing stops
        /// (<see cref="PileTypeSchedule.DrawingStops"/>) is not drawn at all: its caller skips it.
        /// </summary>
        /// <param name="type">The pile type's bars, as the core computed them.</param>
        /// <param name="cut">The cut, from <see cref="PileSections.Cuts"/>.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="cut"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// The type's drawing stops (<see cref="PileTypeSchedule.DrawingStops"/>).
        /// </exception>
        public static Scene Draw(PileTypeSchedule type, SectionCut cut, string version)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            if (!PileScenes.Drawable(type))
                throw new ArgumentException("The pile type is not drawn: its drawing stops.", nameof(type));

            // The pile: a filled disc the full size of its diameter, as the elevation fills its concrete (#1258, choice A), so
            // the two share one role and one wash on screen and on paper; and its outline.
            double diameter = Metres(type.Row.Diameter);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, new Primitive[]
                {
                    Disc(pile, diameter / 2),
                    new Arc(pile, Axis, diameter / 2, 0, FullTurn, PileStrokes.Concrete),
                }, 0),
            };

            // The spiral and the ring at the cut: one circle each, about the pile's axis.
            // A zone's spiral has marks of its own in each cage: the one at the cut (#1222).
            List<BarPlacement> spirals = cut.Spiral == null ? new List<BarPlacement>() : PileSections.SpiralBars(type, cut.Spiral).ToList();
            BarPlacement spiral = spirals.FirstOrDefault(b => cut.At <= b.To) ?? spirals.FirstOrDefault();
            if (spiral != null)
                layers.Add(new Layer("spiral", PileRoles.Spiral, new Primitive[] { Circle(spiral, Metres(PileScenes.SpiralRadius(type, spiral)), SpiralStroke) }, 1));

            // Where two ring marks hold the cut, they meet at a shared end: the rings inside one bar size end where those
            // inside the next start. The ring drawn is the one with the smaller diameter, inside the larger bar: it is where
            // the core puts a ring on that level (Profile.Pieces, «at the boundary of two the one of the larger bar»).
            BarPlacement ring = InnermostRing(type, cut.At);
            CageRing placed = ring == null ? null : type.Rings.FirstOrDefault(r => r.Placement == ring);
            if (placed != null)
                layers.Add(new Layer("ring", PileRoles.Ring, new Primitive[] { Circle(ring, Metres(placed.Diameter) / 2, PileStrokes.Ring) }, 1));

            // The longitudinal bars at the cut, each in the list of its role's layer.
            IReadOnlyList<string> roles = PileRoles.BarRoles(type);
            var dots = roles.ToDictionary(role => role, role => new List<Primitive>());
            IReadOnlyDictionary<double, string> rolesBySize = PileRoles.BarRolesBySize(type);
            // The bars of a bundle share one place (CageBar.Place, #1501), so a zone of 13×2 bars has 13 of them.
            var held = PlacesAt(type, cut.At, type.Lines.SelectMany(line => line.Bars).Where(bar => Holds(bar.From, bar.To, cut.At)));
            for (int k = 0; k < held.Count; k++)
                AddBars(dots, type, rolesBySize, held[k], type.Layout.AngleAt(cut.At, k, held.Count));

            int number = 1;
            foreach (string role in roles)
            {
                if (dots[role].Count > 0) layers.Add(new Layer("bar." + number, role, dots[role], 2));
                number++;
            }

            // A type with bundles names the zone inside the ring (#1494). Below the last main bar there may be no zone to name.
            if (type.Sections.Counts && (held.Count == 0 || PileScenes.LongitudinalZones(type).Any(zone => zone.BarsPerBundle > 1)))
                layers.Add(new Layer("bar.bundles", PileRoles.Annotation, new Primitive[]
                {
                    new Label(pile, Axis, held.Count == 0 ? "NO MAIN BARS" : BarLabels.Zone(cut.Longitudinal, type.ShapeReference),
                              RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.Centre, 0, PileRoles.Annotation),
                }, 3));

            return new Scene(Axis, layers, 1, version);
        }

        // The drawing tab fits one isolated section to the available canvas. Use the
        // same annotations as the sheet but keep the tab's own caption and omit the scale.
        internal static Scene Preview(PileTypeSchedule type, SectionCut cut, string version)
        {
            double ratio = SectionUnits.Ratios.FirstOrDefault(r => type.Row.Diameter / r <= 120);
            if (ratio == 0) ratio = RebarXSheet2.CoarsestSectionRatio;
            var view = OnSheet(type, cut, ratio, version, SectionUnits.MostWider);
            return new Scene(view.LocalOrigin, view.Layers.Where(l => l.Id != "title").ToArray(), 1, version);
        }

        /// <summary>
        /// The section as the sheets print it, at 1:<paramref name="ratio"/>: <see cref="Draw"/>'s, with its dimensions
        /// (<see cref="Dimensions"/>), bar names beside it and its title under it (#1412),
        /// «SECTION A–A» and its scale, as rev 7 writes them (s3:179-180, <see cref="SectionUnits"/>). The window's canvas has its
        /// own caption, and no scale on paper. Only the sheet lists the different marks of one complete bundle
        /// a row below the zone name. A lap has a count for each overlapping group.
        /// The names stand <paramref name="wider"/> mm of paper further right than the unit's own width puts them (#2604).
        /// </summary>
        internal static Scene OnSheet(PileTypeSchedule type, SectionCut cut, double ratio, string version, double wider = 0)
        {
            Scene drawn = Draw(type, cut, version);
            var paper = new DetailParts.Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            string name = "SECTION " + cut.Letter + "–" + cut.Letter + (cut.AtLap ? " · AT LAP" : "");
            (double x, double line, double scaleLine) = SectionUnits.TitlePlace(type, ratio, name);
            Label Line(string text, double y, double size) => new Label(pile, paper.P(x, y - Label.DescentPerEm * size / Label.CapHeightPerEm), text, size,
                                                                        SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation);
            var title = new Layer("title", PileRoles.Annotation, new Primitive[]
            {
                Line(name, line, RebarXSheet2.TitleMm), Line(SectionUnits.Scale(ratio), scaleLine, RebarXSheet2.TextMm),
            }, 3);
            var options = type.Sections;
            var sizes = Dimensions(type.Mark, type.Row.Diameter, type.Cover, ratio)
                .Where((dimension, index) => index == 0 ? options.PileDiameter : options.Cover);
            var dimensions = new Layer("dimensions", PileRoles.Annotation, sizes.ToList<Primitive>(), 3);
            var callouts = new Layer("callouts", PileRoles.Annotation, Callouts(type, cut, drawn, paper, wider).ToList(), 3);
            var layers = drawn.Layers.Where(l => l.Id != "bar.bundles").ToList();
            if (options.Counts)
            {
                var rows = CountRows(type, cut);
                string marks = BundleMarks(type, cut.At, cut.Longitudinal);
                if (marks != null && rows.Count == 1 && Fits(drawn, marks, ratio))
                    layers.Add(new Layer("bundle.marks", PileRoles.Annotation, new Primitive[]
                    {
                        new Label(pile, paper.P(0, -DetailParts.RowMm), marks, RebarXSheet2.TextMm, SizeUnit.Paper,
                                  LabelAlignment.Centre, 0, PileRoles.Annotation),
                    }, 3));

                // Keep a selected count visible when the opening is too small. With a
                // transverse leader the count needs its own space beyond the leader.
                double xCount = 0;
                double width = OutsideWidth(drawn, rows, ratio);
                bool leaders = options.MainLeader || options.SpiralLeader || options.RingLeader;
                if (width > 0)
                    xCount = (leaders ? SectionUnits.NamesRight(type, ratio) + wider : type.Row.Diameter / (2 * ratio)) + 2 + width / 2;
                if (width == 0 || !options.MainLeader)
                    layers.Add(new Layer("bar.bundles", PileRoles.Annotation, rows.Select((text, i) =>
                        (Primitive)new Label(pile, paper.P(xCount, ((rows.Count - 1) / 2.0 - i) * DetailParts.RowMm), text,
                            RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.Centre, 0, PileRoles.Annotation)).ToArray(), 3));
            }
            layers.AddRange(new[] { dimensions, callouts, title });
            return new Scene(drawn.LocalOrigin, layers, 1, version);
        }

        private static double OutsideWidth(Scene drawn, IReadOnlyList<string> rows, double ratio)
        {
            double width = rows.Max(text => DetailParts.Width(text));
            double y = (rows.Count - 1) / 2.0 * DetailParts.RowMm + RebarXSheet2.TextMm / 2;
            double inside = ClearRadius(drawn) * 1000 / ratio;
            return inside > 0 && width * width / 4 + y * y > inside * inside ? width : 0;
        }

        internal static double CountMargin(PileTypeSchedule type, double ratio)
        {
            var options = type.Sections;
            if (!options.Counts || options.MainLeader || !(options.SpiralLeader || options.RingLeader)) return 0;
            double extra = 0;
            foreach (var cut in PileSections.CutsOf(type))
            {
                double width = OutsideWidth(Draw(type, cut, "counts"), CountRows(type, cut), ratio);
                if (width > 0) extra = Math.Max(extra, width + 2);
            }
            return extra;
        }

        // Group the pieces physically crossing each line, not the marks in the BBS. A stock
        // bar may lap another bar of the very same mark. At a cage joint keep the two cages
        // separate even where fewer lines continue below the joint.
        private static List<string> CountRows(PileTypeSchedule type, SectionCut cut)
        {
            var pieces = type.Lines.SelectMany(line => line.Bars.Where(b => Holds(b.From, b.To, cut.At))
                .GroupBy(b => type.Cages.LastOrDefault(c => c.From <= b.From + BarCutting.Tolerance)?.From)
                .SelectMany(cage => cage.OrderBy(b => b.From).Select((bar, index) => new { Bar = bar, Cage = cage.Key, Index = index })));
            var rows = new List<string>();
            foreach (var group in pieces.GroupBy(p => (p.Cage, p.Index, p.Bar.Bar)).OrderBy(g => g.Key.Cage).ThenBy(g => g.Key.Index))
            {
                var places = group.GroupBy(p => p.Bar.Place).ToArray();
                int size = places[0].Count();
                string count = size > 1 && places.All(place => place.Count() == size)
                    ? FormattableString.Invariant($"{places.Length} × {size}") : FormattableString.Invariant($"{group.Count()} ");
                rows.Add((rows.Count == 0 ? "" : "+ ") + count + BarLabels.Bar(group.Key.Bar, type.ShapeReference));
            }
            if (rows.Count == 0) rows.Add("NO MAIN BARS");
            return rows;
        }

        private static double ClearRadius(Scene drawn) =>
            drawn.Layers.Where(l => l.Id == "ring" || l.Id == "spiral").SelectMany(l => l.Primitives).Select(p => p.Bounds.MaxX)
                .Concat(drawn.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Marker>()
                    .Select(b => Math.Sqrt(b.Point.X * b.Point.X + b.Point.Y * b.Point.Y) - b.Size / 2)).DefaultIfEmpty(0).Min();

        // Whether a row of bundle marks stands clear of the ring and the bars: in a small pile
        // it would run through its words. The elevation still names the pair there, and the names beside the section every mark.
        private static bool Fits(Scene drawn, string words, double ratio)
        {
            double inside = ClearRadius(drawn);
            double x = DetailParts.Width(words) / 2, y = DetailParts.RowMm + RebarXSheet2.TextMm / 2;      // the row's lower corner, mm of paper
            return Math.Sqrt(x * x + y * y) <= inside * 1000 / ratio;
        }

        /// <summary>The marks of one bundle, only where every place holds the same mix at this depth.</summary>
        internal static string BundleMarks(PileTypeSchedule type, double at, LongitudinalZoneRow zone)
        {
            if (zone == null || !(zone.BarsPerBundle > 1)) return null;
            var held = PlacesAt(type, at, type.Lines.SelectMany(l => l.Bars).Where(b => Holds(b.From, b.To, at)));
            // Check every place before an incomplete or single-mark bundle can end the search.
            if (held.Any(place => place.Count > zone.BarsPerBundle)) return null;
            string[] marks = null;
            foreach (var place in held)
            {
                if (place.Count != zone.BarsPerBundle) return null;
                var here = place.Select(b => BarLabels.Number(b.Mark)).OrderBy(n => n.Length).ThenBy(n => n, StringComparer.Ordinal).ToArray();
                if (here.First() == here.Last() || (marks != null && !marks.SequenceEqual(here))) return null;
                marks = here;
            }
            return marks == null ? null : string.Join(" + ", marks.Select(n => "(" + n + ")"));
        }

        /// <summary>
        /// Whether a bar's name beside the section stands on it at 1:<paramref name="ratio"/>, where its band hides the bars and
        /// circles under it, its own dot too in the worst (#2604).
        /// </summary>
        internal static bool NamesCover(PileTypeSchedule type, SectionCut cut, double ratio)
        {
            double radius = type.Row.Diameter / (2 * ratio), mm = 1000 / ratio;
            foreach (var label in Callouts(type, cut, Draw(type, cut, "names"), new DetailParts.Paper(ratio), 0).OfType<Label>())
            {
                // Include the halo and a second row such as LAST 825, which has no separate leader.
                double near = Math.Max(0, Math.Abs(label.Anchor.Y * mm) - RebarXSheet2.TextMm);
                if (near < radius && label.Anchor.X * mm - 0.8 < Math.Sqrt(radius * radius - near * near) + 1) return true;
            }
            return false;
        }

        // Work in mm of paper. Keep the drawn circles as the authority on which spiral and ring meet the cut.
        private static IEnumerable<Primitive> Callouts(PileTypeSchedule type, SectionCut cut, Scene drawn, DetailParts.Paper paper, double wider)
        {
            var options = type.Sections;
            if (!options.MainLeader && !options.SpiralLeader && !options.RingLeader) yield break;
            double right = SectionUnits.NamesRight(type, paper.Ratio) + wider;
            string last = null;
            var names = new List<(EntityRef Entity, string Words, double Start, Point2[] Places, Point2[] More)>();
            // Equal abscissas on opposite sides of the horizontal can differ by a rounding error.
            Point2[] Ordered(IEnumerable<Point2> places)
            {
                var points = places.OrderByDescending(p => Math.Round(p.X, 9)).ThenByDescending(p => p.Y).ToArray();
                return points.Length > 0 && points[0].X >= -1e-9 ? points.Where(p => p.X >= -1e-9).ToArray() : points;
            }
            void Add(string mark, int? count, double size, double? pitch, IEnumerable<Point2> places, IEnumerable<Point2> more = null)
            {
                Point2[] points = Ordered(places);
                if (points.Length == 0) return;
                string words = BarLabels.Of(new[] { mark }, count, size, type.ShapeReference, pitch, null);
                names.Add((new EntityRef(PileEntities.Bar, mark), words, right - DetailParts.Width(words), points, more == null ? points : Ordered(places.Concat(more))));
            }

            Point2 Polar(double r, double angle) => new Point2(r * Math.Cos(angle), r * Math.Sin(angle));
            var held = PlacesAt(type, cut.At, type.Lines.SelectMany(l => l.Bars).Where(b => Holds(b.From, b.To, cut.At)));
            var bars = held.SelectMany((here, k) => Around(type, here, type.Layout.AngleAt(cut.At, k, held.Count))
                .Select(b => (b.Bar, Angle: (b.Angle + FullTurn) % FullTurn, R: b.Radius / paper.Ratio,
                              Size: b.Bar.Bar / (2 * paper.Ratio), Touch: here.Count > 1)))
                .OrderBy(b => b.Angle).ToArray();
            // A mark can lap itself on one line. Count both dots drawn at the cut.
            var dots = drawn.Layers.SelectMany(l => l.Primitives).OfType<Marker>().ToLookup(m => m.Entity.Key);
            foreach (var group in bars.Where(_ => options.MainLeader).GroupBy(b => b.Bar.Mark).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                Add(group.Key, dots[group.Key].Count(), group.First().Bar.Bar, null,
                    group.Select(b => Polar(b.R + (b.Touch ? b.Size : 0), b.Angle)));
            }

            var gaps = new List<double>();
            var wide = new List<double>();
            var spaces = new List<double>();
            for (int i = 0; i < bars.Length; i++)
            {
                var a = bars[i];
                var b = bars[(i + 1) % bars.Length];
                double turn = b.Angle - a.Angle + (i == bars.Length - 1 ? FullTurn : 0);
                double middle = a.Angle + turn / 2;
                spaces.Add(middle);
                if (turn * (a.R + b.R) / 2 < a.Size + b.Size + 1) continue;
                gaps.Add(middle);
                // More places in a wide gap, half a line apart and 1 mm clear of the bars, for the few bars that leave one gap (#1670).
                double step = DetailParts.Line / a.R / 2, reach = turn / 2 - (Math.Max(a.Size, b.Size) + 1) / a.R;
                for (double off = step; off <= reach; off += step) wide.AddRange(new[] { middle - off, middle + off });
            }
            // With no main bar to stand between, the circles take 24 places of their own, at half steps of 1/24 of a turn, so none
            // stands at the top, a side or the bottom (#2278). The search below chooses among them as it does between the bars.
            if (bars.Length == 0)
                for (int i = 0; i < 24; i++) spaces.Add((i + 0.5) * FullTurn / 24);
            foreach (var arc in drawn.Layers.Where(l => l.Id == "spiral" || l.Id == "ring").SelectMany(l => l.Primitives).OfType<Arc>())
            {
                var bar = type.Bars.First(b => b.Mark == arc.Entity.Key);
                bool ring = bar.Role == BarRole.Ring;
                if (ring ? !options.RingLeader : !options.SpiralLeader) continue;
                double? gap = null;
                if (ring && cut.Ring != null)
                {
                    var cage = type.Cages.FirstOrDefault(c => c.To + BarCutting.Tolerance >= cut.At);
                    var run = DetailParts.CageRuns(type, cut.Ring).Where(r => r.Mark == bar.Mark &&
                        type.Cages.FirstOrDefault(c => c.To + BarCutting.Tolerance >= r.Rings[0].At) == cage)
                        .OrderBy(r => r.Rings.Min(ringAt => Math.Abs(ringAt.At - cut.At))).FirstOrDefault();
                    if (run.First != null) gap = double.Parse(run.First, System.Globalization.CultureInfo.InvariantCulture);
                    last = run.Last;
                }
                Add(bar.Mark, null, bar.Bar, ring ? gap : bar.B,
                    (gaps.Count == 0 ? spaces : gaps).Select(angle => Polar(arc.Radius / paper.Mm, angle)), wide.Select(angle => Polar(arc.Radius / paper.Mm, angle)));
            }

            bool Extra(int index) => last != null && index == names.Count - 1;
            const double height = RebarXSheet2.TextMm;

            // How far apart two names stand. At 1:25 the bars stand closer, and the band behind a name covered the foot of the name over
            // it: a whole line there (#1670). The finer scales keep the 1.45 letter heights their sheets are printed with.
            double lines = paper.Ratio >= RebarXSheet2.CoarsestSectionRatio ? DetailParts.Line : 1.45 * height;
            double rowStep = Math.Max(DetailParts.RowMm, lines);
            double radius = type.Row.Diameter / (2 * paper.Ratio);
            bool Fits(Point2 p, double start)
            {
                double near = Math.Max(0, Math.Abs(p.Y) - height);
                return near >= radius || Math.Sqrt(radius * radius - near * near) + 1 <= start - 0.8;
            }

            var centres = bars.Select(b => (Point: Polar(b.R, b.Angle), b.Size)).ToArray();
            bool Clear(Point2 p) => centres.All(b => b.Point.X <= p.X + 1e-9 || Math.Abs(b.Point.Y - p.Y) >= b.Size + 0.6);

            // Relax clearance, then fit; the same with more places in the wide gaps; then separation. Search in order of constraint,
            // draw in mark order.
            var chosen = new Point2[names.Count];
            for (int pass = 0; pass < 8; pass++)
            {
                double apart = lines * (pass < 6 ? 1 : pass == 6 ? 0.5 : 0);
                int relaxed = pass < 6 ? pass % 3 : 2;
                var order = names.Select((name, i) => (Index: i, Places: (pass < 3 ? name.Places : name.More)
                    .Where(p => (relaxed >= 2 || (Fits(p, name.Start) && (!Extra(i) || Fits(new Point2(p.X, p.Y - rowStep), name.Start)))) && (relaxed >= 1 || Clear(p))).ToArray()))
                    .OrderBy(n => n.Places.Length).ToArray();
                int steps = 0;
                bool Search(int depth)
                {
                    if (depth == order.Length) return true;
                    var next = order[depth];
                    foreach (Point2 p in next.Places)
                    {
                        if (++steps > 20000) return false;
                        if (Extra(next.Index) && pass < 7 && p.Y < -radius + rowStep + height) continue;
                        if (order.Take(depth).Any(n => Math.Abs(chosen[n.Index].Y - p.Y) < apart ||
                            (Extra(n.Index) && Math.Abs(chosen[n.Index].Y - rowStep - p.Y) < apart) ||
                            (Extra(next.Index) && Math.Abs(chosen[n.Index].Y - p.Y + rowStep) < apart))) continue;
                        chosen[next.Index] = p;
                        if (Search(depth + 1)) return true;
                    }
                    return false;
                }
                if (Search(0)) break;
            }

            var stroke = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.25, SizeUnit.Paper);
            for (int i = 0; i < names.Count; i++)
            {
                var name = names[i];
                Point2 p = chosen[i], dot = paper.P(p.X, p.Y);
                yield return new Marker(name.Entity, dot, MarkerKind.Dot, 1.2, SizeUnit.Paper, PileRoles.Annotation);
                yield return new Polyline(name.Entity, new[] { dot, paper.P(name.Start - 0.8, p.Y) }, false, stroke);
                yield return new Label(name.Entity, paper.P(name.Start, p.Y), name.Words, height, SizeUnit.Paper,
                                       LabelAlignment.MiddleLeft, 0, PileRoles.Annotation, true);
                if (Extra(i))
                    yield return new Label(name.Entity, paper.P(name.Start, p.Y - rowStep), "LAST " + last, height,
                                           SizeUnit.Paper, LabelAlignment.MiddleLeft, 0, PileRoles.Annotation, true);
            }
        }

        /// <summary>
        /// A section's dimensions at 1:<paramref name="ratio"/> (#1412), as rev 7 draws them (s3:145-155): the pile's diameter,
        /// mm, on a line over the circle, with the sign Ø that rev 7 leaves out (the coordinator, on #1877), and the cover to the
        /// spiral, mm, in from the circle's left at its middle, the figure outside the circle. No cover's where the schedule has none.
        /// </summary>
        internal static IReadOnlyList<Dimension> Dimensions(string mark, double diameter, double cover, double ratio)
        {
            var paper = new DetailParts.Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, mark);
            double r = diameter / 2;
            var dimensions = new List<Dimension>
            {
                new Dimension(pile, paper.M(-r, 0), paper.M(r, 0), r / 1000 + SectionUnits.DiameterOver * paper.Mm, "Ø" + DetailParts.Length(diameter),
                              RebarXSheet2.TextMm, SizeUnit.Paper, null, PileRoles.Annotation, DimensionTextSide.Above),
            };
            if (cover > 0)
            {
                string words = DetailParts.Length(cover);
                dimensions.Add(new Dimension(pile, paper.M(-r, 0), paper.M(-r + cover, 0), 0, words, RebarXSheet2.TextMm, SizeUnit.Paper,
                                             paper.P(-r / ratio - SectionUnits.CoverOut - DetailParts.Width(words) / 2, 0), PileRoles.Annotation));
            }
            return dimensions;
        }

        /// <summary>
        /// The ring drawn at the cut: of the ring bars that hold it, the one whose rings have the smallest diameter; null
        /// where none does, or none of them has a ring placed. Where two ring marks hold one cut, the smallest is the ring
        /// inside the larger bar, the one the core counts on that level (Profile.Pieces).
        /// </summary>
        internal static BarPlacement InnermostRing(PileTypeSchedule type, double at)
        {
            return type.Placements.Where(bar => bar.Role == BarRole.Ring && Holds(bar.From, bar.To, at))
                            .Where(bar => type.Rings.Any(ring => ring.Placement == bar))
                            .OrderBy(bar => type.Rings.First(ring => ring.Placement == bar).Diameter)
                            .FirstOrDefault();
        }

        /// <summary>Whether a bar holds the cut: from where it starts up to where it ends.</summary>
        private static bool Holds(double from, double to, double at)
        {
            return from <= at && at <= to;
        }

        /// <summary>
        /// The pile's concrete: a filled polygon of <see cref="DiscCorners"/> corners on the circle of a radius about the
        /// pile's axis, the first at the right and then counter-clockwise, in the concrete role with no stroke (its outline
        /// is the arc beside it), as <c>ElevationScene</c> fills its box.
        /// </summary>
        private static Polygon Disc(EntityRef pile, double radius)
        {
            var corners = new Point2[DiscCorners];
            for (int i = 0; i < DiscCorners; i++)
            {
                double angle = FullTurn * i / DiscCorners;
                corners[i] = new Point2(radius * Math.Cos(angle), radius * Math.Sin(angle));
            }

            return new Polygon(pile, corners, null, PileRoles.Concrete, null);
        }

        /// <summary>A full circle about the pile's axis, standing for a bar mark.</summary>
        private static Arc Circle(BarPlacement bar, double radius, StrokeStyle stroke)
        {
            return new Arc(new EntityRef(PileEntities.Bar, bar.Mark), Axis, radius, 0, FullTurn, stroke);
        }

        /// <summary>
        /// The dots of one place's bars that hold the cut, added to their roles' lists. Each lies on the circle of the
        /// spiral's inside diameter less the largest of them. One lies at the place; where a bundle's stand or more lap there,
        /// they lie side by side, each touching the next and all centred on the place, the first top down counter-clockwise
        /// of the next.
        /// </summary>
        private static void AddBars(Dictionary<string, List<Primitive>> dots, PileTypeSchedule type, IReadOnlyDictionary<double, string> rolesBySize,
                                    List<CageBar> here, double place)
        {
            foreach ((CageBar bar, double radius, double angle) in Around(type, here, place))
            {
                string role = rolesBySize[bar.Bar];
                var centre = new Point2(Metres(radius * Math.Cos(angle)), Metres(radius * Math.Sin(angle)));
                dots[role].Add(new Marker(new EntityRef(PileEntities.Bar, bar.Mark), centre, MarkerKind.Dot, Metres(bar.Bar), SizeUnit.World, role));
            }
        }

        // The schedule can list all stopped lines first. Match S-01's key order on
        // either side of a change, even when the occupied slots are evenly spaced.
        internal static List<List<CageBar>> PlacesAt(PileTypeSchedule type, double at, IEnumerable<CageBar> bars)
        {
            var held = bars.GroupBy(b => b.Place).Select(here => here.ToList()).ToList();
            if (type.Layout.HasFixedPositions(at, held.Count))
                held.Sort((a, b) => a[0].Place.CompareTo(b[0].Place));
            return held;
        }

        /// <summary>
        /// Where the bars that share one place round the cage stand, as <see cref="AddBars"/> draws them: each one's distance
        /// from the pile's axis, mm, and its angle. At a joint the upper cage comes first. The stable sort keeps
        /// each cage's bars in their given order, including laps. The pile head's detail stands them there too (<see cref="DetailParts"/>, #1359).
        /// </summary>
        internal static IEnumerable<(CageBar Bar, double Radius, double Angle)> Around(PileTypeSchedule type, List<CageBar> here, double place)
        {
            if (here.Count > 1 && type.Cages.Count > 1)
                here = here.OrderBy(bar => type.Cages.LastOrDefault(c => c.From <= bar.From + BarCutting.Tolerance)?.From).ToList();
            double radius = (type.SpiralInsideDiameter.Value - here.Max(bar => bar.Bar)) / 2.0;      // mm
            // The turn from each bar to the next, so that they touch: their chord, 2R sin(turn / 2), is half the sum of their sizes.
            var turns = new double[here.Count - 1];
            for (int i = 0; i < turns.Length; i++)
                turns[i] = CageLayout.ContactAngle(radius, here[i].Bar, here[i + 1].Bar);

            double angle = place + turns.Sum() / 2.0;
            for (int i = 0; i < here.Count; i++)
            {
                yield return (here[i], radius, angle);
                if (i < turns.Length) angle -= turns[i];
            }
        }

        /// <summary>A size the core gives in mm, as the scene takes it: metres.</summary>
        private static double Metres(double millimetres)
        {
            return millimetres / 1000.0;
        }
    }
}
