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


        // How many corners the pile's filled disc has: the session's own number (#1258), one a degree. The chord then falls
        // short of the circle by r (1 - cos 0.5 deg), under 4e-5 of the radius: 0.02 px on a pile drawn 1000 px across.
        private const int DiscCorners = 360;

        /// <summary>
        /// Draws a pile type's cross-section at one cut, from the core's computation only (plan #310, part R2d). The scene
        /// is in metres, x to the right and y up, with the pile's axis at (0, 0) and no vertical exaggeration: the pile as a
        /// filled area with an arc outline, in the elevation's concrete role and wash (the owner's choice A, #1258), the spiral and the ring at their own diameters (where two ring marks meet at the
        /// cut, the ring inside the larger bar), and each longitudinal bar at the cut a dot at its size, the first at the top
        /// and the rest clockwise. Where the cut crosses a lap, a bar line has two bars there, or three where a stock lap
        /// overlaps a size-change lap, and a bundle has two or three (#1501): all are drawn, side by side and touching. Each layer takes a role
        /// (<see cref="PileRoles"/>). A bar type left out is not drawn (#1839). The main bar description sits under the diameter line. A type whose drawing stops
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
            => Annotated(type, cut, RebarXSheet2.SectionRatio, version, false, 0);

        private static Scene Steel(PileTypeSchedule type, SectionCut cut, string version, double ratio)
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
                layers.Add(new Layer("spiral", PileRoles.Spiral, new Primitive[] { Circle(spiral, Metres(PileScenes.SpiralRadius(type, spiral)), PileRoles.Spiral, ratio) }, 1));

            // Where two ring marks hold the cut, they meet at a shared end: the rings inside one bar size end where those
            // inside the next start. The ring drawn is the one with the smaller diameter, inside the larger bar: it is where
            // the core puts a ring on that level (Profile.Pieces, «at the boundary of two the one of the larger bar»).
            BarPlacement ring = InnermostRing(type, cut);
            CageRing placed = ring == null ? null : type.Rings.FirstOrDefault(r => r.Placement == ring);
            if (placed != null)
                layers.Add(new Layer("ring", PileRoles.Ring, new Primitive[] { Circle(ring, Metres(placed.Diameter) / 2, PileRoles.Ring, ratio) }, 1));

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

            return new Scene(Axis, layers, 1, version);
        }

        internal static Scene OnSheet(PileTypeSchedule type, SectionCut cut, double ratio, string version, double extraBelow = 0)
            => Annotated(type, cut, ratio, version, true, extraBelow);

        // Measure the complete set of callouts before placing any titles. Keep
        // the steel and leaders for the views instead of drawing them twice.
        internal static Scene[] OnSheets(PileTypeSchedule type, IReadOnlyList<SectionCut> cuts, double ratio)
        {
            var scenes = cuts.Select(c => Annotated(type, c, ratio, "place", false, 0)).ToArray();
            SectionUnits.MeasureCuts(type, cuts, ratio, scenes);
            for (int i = 0; i < scenes.Length; i++)
            {
                var layers = scenes[i].Layers.ToList();
                layers.Add(Title(type, cuts[i], ratio, 0));
                scenes[i] = new Scene(scenes[i].LocalOrigin, layers, 1, "place");
            }
            return scenes;
        }

        private static Layer Title(PileTypeSchedule type, SectionCut cut, double ratio, double extraBelow)
        {
            var paper = new DetailParts.Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            string name = "SECTION " + cut.Letter + "–" + cut.Letter + (cut.AtLap ? " · AT LAP" : "");
            var baseline = paper.P(SectionUnits.TitleX(type, ratio, name), -SectionUnits.TitleDepth(type, ratio) - extraBelow);
            return new Layer("title", PileRoles.Annotation, SectionUnits.Caption(pile, baseline, name, ratio), 3);
        }

        private static Scene Annotated(PileTypeSchedule type, SectionCut cut, double ratio, string version, bool caption, double extraBelow)
        {
            Scene drawn = Steel(type, cut, version, ratio);
            var paper = new DetailParts.Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var rows = Description(type, cut, ratio);
            double extra = (rows.Count - 1) * NoteStep;
            var dims = Dimensions(type.Mark, type.Row.Diameter, type.Cover, ratio, extra).ToList<Primitive>();
            for (int i = 0; i < rows.Count; i++)
                dims.Add(new Label(pile, paper.P(0, type.Row.Diameter/(2*ratio) + extra + 0.95 - i * NoteStep),
                    rows[i], RebarXSheet2.UnderDimensionMm, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, PileRoles.Annotation));
            var layers = drawn.Layers.ToList();
            layers.Add(new Layer("dimensions", PileRoles.Annotation, dims, 3));
            layers.Add(new Layer("callouts", PileRoles.Annotation, Callouts(type, cut, drawn, paper).ToList(), 3));
            if (caption) layers.Add(Title(type, cut, ratio, extraBelow));
            return new Scene(drawn.LocalOrigin, layers, 1, version);
        }

        internal const double NoteStep = RebarXSheet2.UnderDimensionMm * 1.5;

        internal static List<string> Description(PileTypeSchedule type, SectionCut cut, double ratio)
        {
            var held = type.Lines.SelectMany(l => l.Bars).Where(b => Holds(b.From,b.To,cut.At)).ToList();
            var words = held.GroupBy(b => b.Bar).Select(g => cut.Longitudinal != null && cut.Longitudinal.Bar == g.Key &&
                (cut.Longitudinal.Count == g.Count() || cut.Longitudinal.BarsPerBundle > 1) ? BarLabels.Zone(cut.Longitudinal, type.ShapeReference)
                : g.Count() + " " + BarLabels.Bar(g.Key, type.ShapeReference)).ToList();
            if (words.Count == 0) words.Add("NO MAIN BARS");
            var rows = new List<string>();
            foreach (string word in words)
            {
                string joined = rows.LastOrDefault() + " + " + word;
                if (rows.Count > 0 && SheetFont.PrintedMm(joined) * RebarXSheet2.UnderDimensionMm / RebarXSheet2.TextMm + 3 < type.Row.Diameter / ratio)
                    rows[rows.Count-1] = joined;
                else rows.Add(word);
            }
            return rows;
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

        internal static IEnumerable<Label> Names(PileTypeSchedule type, SectionCut cut, double ratio)
        {
            var paper = new DetailParts.Paper(ratio);
            return Callouts(type, cut, Steel(type,cut,"measure",ratio),paper).OfType<Label>();
        }

        // A corner's near edge is tangent to the pile at the innermost text row.
        // Keep the same anchor for both lines, even when one is much shorter.
        internal static double Corner(double radius, int rows = 2)
        {
            double near = Math.Max(0, radius - rows * DetailParts.RowMm - 0.6);
            return Math.Sqrt(radius * radius - near * near) + 0.9;
        }

        private static IEnumerable<Primitive> Callouts(PileTypeSchedule type, SectionCut cut, Scene drawn, DetailParts.Paper paper)
        {
            double r = type.Row.Diameter / (2 * paper.Ratio);
            var steel = drawn.Layers.SelectMany(l => l.Primitives).ToArray();
            var bars = steel.OfType<Marker>().ToArray();
            var names = new List<(EntityRef Entity, string Name, string Figures, int X, int Y, IEnumerable<Point2> Targets)>();
            var held = PlacesAt(type, cut.At, type.Lines.SelectMany(l => l.Bars).Where(b => Holds(b.From,b.To,cut.At)));
            int main = 0;
            // Without marks the size and lap action identify the printed group.
            var groups = bars.GroupBy(b => b.Entity.Key).Select(group =>
            {
                var bar = type.Bars.First(b => b.Mark == group.Key);
                var pieces = held.SelectMany(p => p).Where(b => b.Mark == group.Key).ToArray();
                string action = "";
                if (cut.AtLap || held.Any(p => p.Count > (cut.Longitudinal?.BarsPerBundle > 1 ? cut.Longitudinal.BarsPerBundle : 1)))
                {
                    bool ends = pieces.Any(b => held.Any(p => p.Contains(b) && p.Any(c => c.From > b.From)));
                    bool starts = pieces.Any(b => held.Any(p => p.Contains(b) && p.Any(c => c.To < b.To)));
                    action = ends && starts ? "LAPPED" : ends ? "END" : "CONTINUE";
                }
                return (bar, action, group);
            });
            foreach (var same in groups.GroupBy(g => (g.bar.Bar, g.action)))
            {
                var group = same.SelectMany(g => g.group).ToArray();
                var words = BarLabels.Section(type, same.First().bar, group.Length, null, same.Key.action);
                int side = main++ % 2 == 0 ? 1 : -1;
                names.Add((group.First().Entity, words.Name, words.Figures, side, -side, group.Select(m => m.Point)));
            }
            foreach (var arc in steel.OfType<Arc>().Where(a => a.Stroke.Role != PileRoles.Concrete))
            {
                var bar = type.Bars.First(b => b.Mark == arc.Entity.Key);
                bool ring = bar.Role == BarRole.Ring;
                var words = BarLabels.Section(type, bar, null, cut, "");
                int side = ring ? -1 : 1;
                var targets = Enumerable.Range(0,181).Select(i => new Point2(side * arc.Radius * Math.Cos(i*FullTurn/720),
                                                                            side * arc.Radius * Math.Sin(i*FullTurn/720)));
                names.Add((arc.Entity, words.Name, words.Figures, side, side, targets));
            }

            double Square(double x) => x*x;
            double Distance(Point2 p, Point2 q) => Square(p.X-q.X) + Square(p.Y-q.Y);
            double Gap(Point2 a, Point2 b, Point2 p)
            {
                double t = Math.Max(0, Math.Min(1, ((b.X-a.X)*(p.X-a.X)+(b.Y-a.Y)*(p.Y-a.Y))/Distance(a,b)));
                return Math.Sqrt(Distance(new Point2(a.X+t*(b.X-a.X),a.Y+t*(b.Y-a.Y)),p));
            }
            var used = new List<(Point2 Dot, Point2 End)>();
            double Cross(Point2 a, Point2 b, Point2 p) => (b.X-a.X)*(p.Y-a.Y)-(b.Y-a.Y)*(p.X-a.X);
            bool Crosses(Point2 a, Point2 b, Point2 c, Point2 d)
                => Cross(a,b,c)*Cross(a,b,d) < 0 && Cross(c,d,a)*Cross(c,d,b) < 0;
            // Each main-bar row is interchangeable until it is paired with a bar.
            // Use the near corners first. After the third line the following rows
            // form a column just outside the circle.
            var slots = new List<(Point2 End, double X, double Y, bool Heading, int Side)>();
            foreach (var corner in names.GroupBy(n => (n.X,n.Y)))
            {
                int sx = corner.Key.X, sy = corner.Key.Y;
                int count = corner.Count();
                double edge = Math.Max(r, 15);
                double y = sy > 0 ? edge - 5 : -edge + 1 + count * DetailParts.RowMm;
                for (int i = 1; i <= count; i++)
                {
                    double x = sx * (count > 2 ? r + 1.5 : Corner(r, count+1));
                    double baseline = y - i*DetailParts.RowMm;
                    // A long column on the left passes the cover dimension.
                    // Leave both its figure and its horizontal line clear.
                    if (sx < 0 && sy > 0 && count > 2 && baseline < 6 && type.Cover > 0)
                        baseline -= 11;
                    double near = sy < 0 && count == 1 ? baseline + DetailParts.RowMm + 2.8 : baseline+1.6;
                    // With two figures the leader to the lower row passes the heading.
                    double gap = count == 2 ? 4.5 : 0.8;
                    slots.Add((paper.P(x-sx*gap,near), x, baseline, i == 1, sx));
                }
            }

            // Swapping crossed segments strictly reduces their combined length.
            // Pair the shortest available paths before placing the two circles,
            // whose targets can move freely between the main bars.
            var order = Enumerable.Range(0,names.Count).ToArray();
            var points = new Point2[main,main];
            var lengths = new double[main,main];
            for (int i = 0; i < main; i++)
            for (int j = 0; j < main; j++)
            {
                var end = slots[i].End;
                var p = names[j].Targets.OrderBy(q => Distance(q,end)).First();
                points[i,j] = p;
                lengths[i,j] = Math.Sqrt(Distance(p,end));
            }
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < main; i++)
                for (int j = i+1; j < main; j++)
                {
                    int a = order[i], b = order[j];
                    if (lengths[i,b]+lengths[j,a] >= lengths[i,a]+lengths[j,b]-1e-9) continue;
                    order[i] = b;
                    order[j] = a;
                    changed = true;
                }
            } while (changed);

            for (int i = 0; i < names.Count; i++)
            {
                var name = names[order[i]];
                var slot = slots[i];
                var end = slot.End;
                double Penalty(Point2 p)
                {
                    double score = Distance(p,end);
                    // Approach from the circle side, never through the lettering.
                    if (slot.Side * (p.X - end.X) > 0) score += 500;
                    foreach (var m in bars)
                        if (p != m.Point && Gap(p,end,m.Point) < m.Size/2 + 0.15*paper.Mm) score += 100;
                    foreach (var previous in used)
                        if (Crosses(p,end,previous.Dot,previous.End) || Gap(p,end,previous.Dot) < paper.Mm ||
                            Gap(previous.Dot,previous.End,p) < paper.Mm) score += 1000;
                    for (int j = i+1; j < main; j++)
                        if (Crosses(p,end,points[j,order[j]],slots[j].End)) score += 1000;
                    return score;
                }
                Point2 dot = default;
                double best = double.PositiveInfinity;
                foreach (var target in name.Targets.OrderBy(p => Distance(p,end)))
                {
                    double score = Penalty(target);
                    if (score >= best) continue;
                    best = score;
                    dot = target;
                    if (best == Distance(target,end)) break;
                }
                used.Add((dot,end));
                yield return new Polyline(name.Entity, new[] {dot,end}, false, DetailParts.Leader);
                yield return new Marker(name.Entity, dot, MarkerKind.Dot, 1.1, SizeUnit.Paper, DrawingRoles.Paper);
                var alignment = slot.Side > 0 ? LabelAlignment.BottomLeft : LabelAlignment.BottomRight;
                if (slot.Heading)
                    yield return new Label(name.Entity, paper.P(slot.X,slot.Y+DetailParts.RowMm), name.Name, RebarXSheet2.TextMm,
                                           SizeUnit.Paper, alignment, 0, PileRoles.Annotation);
                yield return new Label(name.Entity, paper.P(slot.X,slot.Y), name.Figures, RebarXSheet2.TextMm,
                                       SizeUnit.Paper, alignment, 0, PileRoles.Annotation);
            }
        }

        /// <summary>
        /// A section's dimensions at 1:<paramref name="ratio"/> (#1412), as rev 7 draws them (s3:145-155): the pile's diameter,
        /// mm, on a line over the circle, with the sign Ø that rev 7 leaves out (the coordinator, on #1877), and the cover to the
        /// spiral, mm, in from the circle's left at its middle, the figure outside the circle. No cover's where the schedule has none.
        /// </summary>
        internal static IReadOnlyList<Dimension> Dimensions(string mark, double diameter, double cover, double ratio, double extra = 0)
        {
            var paper = new DetailParts.Paper(ratio);
            var pile = new EntityRef(PileEntities.Type, mark);
            double r = diameter / 2;
            var dimensions = new List<Dimension>
            {
                new Dimension(pile, paper.M(-r, r), paper.M(r, r), (SectionUnits.DiameterOver + extra) * paper.Mm, "Ø" + DetailParts.Length(diameter),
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
        private static Arc Circle(BarPlacement bar, double radius, string role, double ratio)
        {
            var stroke = new StrokeStyle(role, LineKind.Solid, Math.Max(0.5, bar.Bar.Bar / ratio), SizeUnit.Paper);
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
