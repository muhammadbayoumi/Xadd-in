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
        /// (<see cref="PileRoles"/>). A bar type left out is not drawn (#1839). A type whose drawing stops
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
            List<ScheduleBar> spirals = cut.Spiral == null ? new List<ScheduleBar>() : PileSections.SpiralBars(type, cut.Spiral).ToList();
            ScheduleBar spiral = spirals.FirstOrDefault(b => cut.At <= b.To) ?? spirals.FirstOrDefault();
            if (spiral != null)
                layers.Add(new Layer("spiral", PileRoles.Spiral, new Primitive[] { Circle(spiral, Metres(PileScenes.SpiralRadius(type, spiral)), SpiralStroke) }, 1));

            // Where two ring marks hold the cut, they meet at a shared end: the rings inside one bar size end where those
            // inside the next start. The ring drawn is the one with the smaller diameter, inside the larger bar: it is where
            // the core puts a ring on that level (Profile.Pieces, «at the boundary of two the one of the larger bar»).
            ScheduleBar ring = InnermostRing(type, cut);
            CageRing placed = ring == null ? null : type.Rings.FirstOrDefault(r => r.Mark == ring.Mark);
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

            // Where the type bundles its bars, each section names its zone's, such as 13×2H32, inside the ring (the owner's
            // decision, #1494 -7955087371): a cut across a lap has one dot more than the bundle has bars.
            if (PileScenes.LongitudinalZones(type).Any(zone => zone.BarsPerBundle > 1))
                layers.Add(new Layer("bar.bundles", PileRoles.Annotation, new Primitive[]
                {
                    new Label(pile, Axis, BarLabels.Zone(cut.Longitudinal, type.ShapeReference), RebarXSheet2.TextMm, SizeUnit.Paper,
                              LabelAlignment.Centre, 0, PileRoles.Annotation),
                }, 3));

            return new Scene(Axis, layers, 1, version);
        }

        /// <summary>
        /// The section as the sheets print it, at 1:<paramref name="ratio"/>: <see cref="Draw"/>'s, with its dimensions
        /// (<see cref="Dimensions"/>) and its title under it (#1412),
        /// «SECTION A–A» and its scale, as rev 7 writes them (s3:179-180, <see cref="SectionUnits"/>). The window's canvas has its
        /// own caption, and no scale on paper.
        /// </summary>
        internal static Scene OnSheet(PileTypeSchedule type, SectionCut cut, double ratio, string version)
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
            return new Scene(drawn.LocalOrigin, drawn.Layers.Concat(new[] { dimensions, title }).ToList(), 1, version);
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
        private static ScheduleBar InnermostRing(PileTypeSchedule type, SectionCut cut)
        {
            return type.Bars.Where(bar => bar.Role == BarRole.Ring && Holds(bar.From, bar.To, cut.At))
                            .Where(bar => type.Rings.Any(ring => ring.Mark == bar.Mark))
                            .OrderBy(bar => type.Rings.First(ring => ring.Mark == bar.Mark).Diameter)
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
        private static Arc Circle(ScheduleBar bar, double radius, StrokeStyle stroke)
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

        // Stopping a line can change the schedule's order. Only the nonuniform layout
        // assigns a specific angle to a place. Keep the original order on uniform circles.
        internal static List<List<CageBar>> PlacesAt(PileTypeSchedule type, double at, IEnumerable<CageBar> bars)
        {
            var held = bars.GroupBy(b => b.Place).Select(here => here.ToList()).ToList();
            if (type.Layout.HasFixedPositions(at, held.Count))
                held.Sort((a, b) => a[0].Place.CompareTo(b[0].Place));
            return held;
        }

        /// <summary>
        /// Where the bars that share one place round the cage stand, as <see cref="AddBars"/> draws them: each one's distance
        /// from the pile's axis, mm, and its angle. The pile head's detail stands them there too (<see cref="DetailParts"/>, #1359).
        /// </summary>
        internal static IEnumerable<(CageBar Bar, double Radius, double Angle)> Around(PileTypeSchedule type, List<CageBar> here, double place)
        {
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
