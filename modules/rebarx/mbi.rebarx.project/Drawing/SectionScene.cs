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
            BarPlacement ring = InnermostRing(type, cut);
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
            if (held.Count == 0 || PileScenes.LongitudinalZones(type).Any(zone => zone.BarsPerBundle > 1))
                layers.Add(new Layer("bar.bundles", PileRoles.Annotation, new Primitive[]
                {
                    new Label(pile, Axis, held.Count == 0 ? "NO MAIN BARS" : BarLabels.Zone(cut.Longitudinal, type.ShapeReference),
                              RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.Centre, 0, PileRoles.Annotation),
                }, 3));

            return new Scene(Axis, layers, 1, version);
        }

        /// <summary>
        /// The section as the sheets print it, at 1:<paramref name="ratio"/>: <see cref="Draw"/>'s, with its dimensions
        /// (<see cref="Dimensions"/>), bar names beside it and its title under it (#1412),
        /// «SECTION A–A» and its scale, as rev 7 writes them (s3:179-180, <see cref="SectionUnits"/>). The window's canvas has its
        /// own caption, and no scale on paper. Only the sheet lists the different marks of one complete bundle
        /// a row below the zone name. Where a place holds more bars than a bundle has, the row says AT LAP (#2278).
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
            var dimensions = new Layer("dimensions", PileRoles.Annotation, Dimensions(type.Mark, type.Row.Diameter, type.Cover, ratio).ToList<Primitive>(), 3);
            var callouts = new Layer("callouts", PileRoles.Annotation, Callouts(type, cut, drawn, paper, wider).ToList(), 3);
            var layers = drawn.Layers.Concat(new[] { dimensions, callouts, title }).ToList();
            string marks = BundleMarks(type, cut.At, cut.Longitudinal, out bool atLap);
            string row = atLap ? "AT LAP" : marks;
            if (row != null && Fits(drawn, row, ratio))
                layers.Add(new Layer(atLap ? "bundle.lap" : "bundle.marks", PileRoles.Annotation, new Primitive[]
                {
                    new Label(pile, paper.P(0, -DetailParts.RowMm), row, RebarXSheet2.TextMm, SizeUnit.Paper,
                              LabelAlignment.Centre, 0, PileRoles.Annotation),
                }, 3));
            return new Scene(drawn.LocalOrigin, layers, 1, version);
        }

        // Whether a row under the zone's name, a bundle's marks or AT LAP, stands clear of the ring and the bars: in a small pile
        // it would run through its words. The elevation still names the pair there, and the names beside the section every mark.
        private static bool Fits(Scene drawn, string words, double ratio)
        {
            double inside = drawn.Layers.Where(l => l.Id == "ring").SelectMany(l => l.Primitives).Select(p => p.Bounds.MaxX)
                .Concat(drawn.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Marker>()
                             .Select(b => Math.Sqrt(b.Point.X * b.Point.X + b.Point.Y * b.Point.Y) - b.Size / 2)).DefaultIfEmpty(0).Min();
            double x = DetailParts.Width(words) / 2, y = DetailParts.RowMm + RebarXSheet2.TextMm / 2;      // the row's lower corner, mm of paper
            return Math.Sqrt(x * x + y * y) <= inside * 1000 / ratio;
        }

        /// <summary>The marks of one bundle, only where every place holds the same mix at this depth.</summary>
        internal static string BundleMarks(PileTypeSchedule type, double at, LongitudinalZoneRow zone) =>
            BundleMarks(type, at, zone, out _);

        private static string BundleMarks(PileTypeSchedule type, double at, LongitudinalZoneRow zone, out bool atLap)
        {
            atLap = false;
            if (zone == null || !(zone.BarsPerBundle > 1)) return null;
            var held = PlacesAt(type, at, type.Lines.SelectMany(l => l.Bars).Where(b => Holds(b.From, b.To, at)));
            // Check every place before an incomplete or single-mark bundle can end the search.
            atLap = held.Any(place => place.Count > zone.BarsPerBundle);
            if (atLap) return null;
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
            foreach (Polyline leader in Callouts(type, cut, Draw(type, cut, "names"), new DetailParts.Paper(ratio), 0).OfType<Polyline>())
            {
                Point2 end = leader.Points[leader.Points.Count - 1];
                double near = Math.Max(0, Math.Abs(end.Y * mm) - RebarXSheet2.TextMm / 2);       // the name's edge nearest the axis
                if (near < radius && end.X * mm < Math.Sqrt(radius * radius - near * near)) return true;
            }
            return false;
        }

        // Work in mm of paper. Keep the drawn circles as the authority on which spiral and ring meet the cut.
        private static IEnumerable<Primitive> Callouts(PileTypeSchedule type, SectionCut cut, Scene drawn, DetailParts.Paper paper, double wider)
        {
            double right = SectionUnits.NamesRight(type, paper.Ratio) + wider;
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
            foreach (var group in bars.GroupBy(b => b.Bar.Mark).OrderBy(g => g.Key, StringComparer.Ordinal))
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
                Add(bar.Mark, null, bar.Bar, bar.Role == BarRole.Ring ? null : bar.B,
                    (gaps.Count == 0 ? spaces : gaps).Select(angle => Polar(arc.Radius / paper.Mm, angle)), wide.Select(angle => Polar(arc.Radius / paper.Mm, angle)));
            }

            const double height = RebarXSheet2.TextMm;

            // How far apart two names stand. At 1:25 and smaller the bars stand closer, and the band behind a name covered the foot of the name over
            // it: a whole line there (#1670). The finer scales keep the 1.45 letter heights their sheets are printed with.
            double lines = paper.Ratio >= RebarXSheet2.CoarsestSectionRatio ? DetailParts.Line : 1.45 * height;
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
            bool close = true;
            for (int pass = 0; pass < 8; pass++)
            {
                double apart = lines * (pass < 6 ? 1 : pass == 6 ? 0.5 : 0);
                int relaxed = pass < 6 ? pass % 3 : 2;
                var order = names.Select((name, i) => (Index: i, Places: (pass < 3 ? name.Places : name.More)
                    .Where(p => (relaxed >= 2 || Fits(p, name.Start)) && (relaxed >= 1 || Clear(p))).ToArray()))
                    .OrderBy(n => n.Places.Length).ToArray();
                int steps = 0;
                bool Search(int depth)
                {
                    if (depth == order.Length) return true;
                    var next = order[depth];
                    foreach (Point2 p in next.Places)
                    {
                        if (++steps > 20000) return false;
                        if (order.Take(depth).Any(n => Math.Abs(chosen[n.Index].Y - p.Y) < apart)) continue;
                        chosen[next.Index] = p;
                        if (Search(depth + 1)) return true;
                    }
                    return false;
                }
                if (!Search(0)) continue;
                close = pass > 5;
                break;
            }

            // Where the bars leave no places a whole line apart, the names stand so and their leaders bend to them, left of them all (#2575).
            // Past the last dot only, so that no leader crosses another, and never higher or lower than the bars let a name stand.
            double most = names.SelectMany(n => n.More).Select(p => Math.Abs(p.Y)).DefaultIfEmpty(0).Max();
            double[] heights = chosen.Select(p => p.Y).ToArray(), spread = Apart(heights, DetailParts.Line, most);
            // Two bars at one height, one left and one right: their leaders part on the way, 2 mm at the bend, a 1.2 mm dot and clear of it.
            double[] bend = Apart(heights, 2, most);
            double knee = names.Count == 0 ? 0 : names.Min(n => n.Start) - 0.8, past = Math.Min(knee, chosen.Select(p => p.X).DefaultIfEmpty(0).Max());

            var stroke = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 0.25, SizeUnit.Paper);
            for (int i = 0; i < names.Count; i++)
            {
                var name = names[i];
                Point2 p = chosen[i], dot = paper.P(p.X, p.Y);
                yield return new Marker(name.Entity, dot, MarkerKind.Dot, 1.2, SizeUnit.Paper, PileRoles.Annotation);
                double y = close ? spread[i] : p.Y;
                Point2 end = paper.P(name.Start - 0.8, y);
                yield return new Polyline(name.Entity, close && Math.Abs(y - p.Y) > 1e-9 ? new[] { dot, paper.P(past, bend[i]), paper.P(knee, y), end }.Distinct().ToArray() : new[] { dot, end }, false, stroke);
                yield return new Label(name.Entity, paper.P(name.Start, y), name.Words, height, SizeUnit.Paper,
                                       LabelAlignment.MiddleLeft, 0, PileRoles.Annotation, true);
            }
        }

        // The heights nearest to those given that stand in the same order and at least a gap apart: those too close move as one, about their middle.
        // None passes the most, up or down; where they are too many for the gap, they stand evenly between the two.
        private static double[] Apart(double[] at, double gap, double most)
        {
            if (at.Length > 1) gap = Math.Min(gap, 2 * most / (at.Length - 1));
            int[] down = Enumerable.Range(0, at.Length).OrderByDescending(i => at[i]).ToArray();
            var groups = new List<(double Sum, int Count)>();      // each name's height with the gaps over it put back
            for (int n = 0; n < down.Length; n++)
            {
                (double Sum, int Count) group = (at[down[n]] + n * gap, 1);
                while (groups.Count > 0 && groups.Last().Sum / groups.Last().Count < group.Sum / group.Count)
                {
                    group = (group.Sum + groups.Last().Sum, group.Count + groups.Last().Count);
                    groups.RemoveAt(groups.Count - 1);
                }
                groups.Add(group);
            }
            double[] middles = groups.SelectMany(g => Enumerable.Repeat(g.Sum / g.Count, g.Count)).ToArray();
            var apart = new double[at.Length];
            for (int n = 0; n < down.Length; n++) apart[down[n]] = Math.Max((at.Length - 1) * gap - most, Math.Min(most, middles[n])) - n * gap;
            return apart;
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
        private static BarPlacement InnermostRing(PileTypeSchedule type, SectionCut cut)
        {
            return type.Placements.Where(bar => bar.Role == BarRole.Ring && Holds(bar.From, bar.To, cut.At))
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
