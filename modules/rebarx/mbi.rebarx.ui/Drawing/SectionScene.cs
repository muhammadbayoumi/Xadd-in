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

        // MOCK (#149 stage 5 fix round; #674 item 1): a circle as a 96-sided polygon, so concrete is an area with a tint.
        internal static IReadOnlyList<Point2> Disc(Point2 centre, double radius)
        {
            var points = new Point2[96];
            for (int i = 0; i < points.Length; i++)
                points[i] = new Point2(centre.X + radius * Math.Cos(FullTurn * i / points.Length), centre.Y + radius * Math.Sin(FullTurn * i / points.Length));
            return points;
        }

        // The stroke widths of the R2 drawing page (#350).
        private static readonly StrokeStyle SpiralStroke = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 1.4, SizeUnit.Device);

        /// <summary>
        /// Draws a pile type's cross-section at one cut, from the core's computation only (plan #310, part R2d). The scene
        /// is in metres, x to the right and y up, with the pile's axis at (0, 0) and no vertical exaggeration: the pile as a
        /// dot with an arc outline, the spiral and the ring as arcs a fixed width on screen (where two ring marks meet at the
        /// cut, the ring inside the larger bar), and each longitudinal bar at the cut a dot at its size, the first at the top
        /// and the rest clockwise. Where the cut crosses a lap, a bar line has two bars there, or three where a stock lap
        /// overlaps a size-change lap: all are drawn, side by side and touching. Each layer takes a role
        /// (<see cref="PileRoles"/>). A type an Error stopped is not drawn (the owner's answer 4): its caller skips such a
        /// type.
        /// </summary>
        /// <param name="type">The pile type's bars, as the core computed them.</param>
        /// <param name="cut">The cut, from <see cref="PileSections.Cuts"/>.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> or <paramref name="cut"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped one of the type's bar types, or the spiral's inside diameter is unknown.
        /// </exception>
        public static Scene Draw(PileTypeSchedule type, SectionCut cut, string version)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (cut == null) throw new ArgumentNullException(nameof(cut));
            if (!PileScenes.Drawable(type))
                throw new ArgumentException("A pile type an Error stopped is not drawn: a bar type of it is blocked, or its section is unknown.", nameof(type));

            // The pile: a dot the full size of its diameter, and its outline.
            double diameter = Metres(type.Row.Diameter);
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, new Primitive[]
                {
                    new Polygon(pile, Disc(Axis, diameter / 2), null, PileRoles.ConcreteArea, null),   // MOCK (#674 1): an area, tinted
                    new Arc(pile, Axis, diameter / 2, 0, FullTurn, PileStrokes.Concrete),
                }, 0),
            };

            // The spiral and the ring at the cut: one circle each, about the pile's axis.
            ScheduleBar spiral = Holding(type, BarRole.Spiral, cut);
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
            List<List<CageBar>> held = type.Lines.Select(line => line.Bars.Where(bar => Holds(bar.From, bar.To, cut.At)).ToList())
                                                 .Where(here => here.Count > 0).ToList();
            for (int k = 0; k < held.Count; k++)
                AddBars(dots, type, rolesBySize, held[k], Math.PI / 2 - FullTurn * k / held.Count);

            int number = 1;
            foreach (string role in roles)
            {
                if (dots[role].Count > 0) layers.Add(new Layer("bar." + number, role, dots[role], 2));
                number++;
            }

            return new Scene(Axis, layers, 1, version);
        }

        /// <summary>The first of a role's bars, in mark order, that holds the cut; null where none does.</summary>
        private static ScheduleBar Holding(PileTypeSchedule type, BarRole role, SectionCut cut)
        {
            return type.Bars.FirstOrDefault(bar => bar.Role == role && Holds(bar.From, bar.To, cut.At));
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

        /// <summary>A full circle about the pile's axis, standing for a bar mark.</summary>
        private static Arc Circle(ScheduleBar bar, double radius, StrokeStyle stroke)
        {
            return new Arc(new EntityRef(PileEntities.Bar, bar.Mark), Axis, radius, 0, FullTurn, stroke);
        }

        /// <summary>
        /// The dots of one bar line's bars that hold the cut, added to their roles' lists. Each lies on the circle of the
        /// spiral's inside diameter less the largest of them. One lies at the line's place; where two or three lap there,
        /// they lie side by side, each touching the next and all centred on the place, the first top down counter-clockwise
        /// of the next.
        /// </summary>
        private static void AddBars(Dictionary<string, List<Primitive>> dots, PileTypeSchedule type, IReadOnlyDictionary<double, string> rolesBySize,
                                    List<CageBar> here, double place)
        {
            double radius = (type.SpiralInsideDiameter.Value - here.Max(bar => bar.Bar)) / 2.0;      // mm
            // The turn from each bar to the next, so that they touch: their chord, 2R sin(turn / 2), is half the sum of their sizes.
            var turns = new double[here.Count - 1];
            for (int i = 0; i < turns.Length; i++)
                turns[i] = 2 * Math.Asin((here[i].Bar + here[i + 1].Bar) / (4 * radius));

            double angle = place + turns.Sum() / 2.0;
            for (int i = 0; i < here.Count; i++)
            {
                CageBar bar = here[i];
                string role = rolesBySize[bar.Bar];
                var centre = new Point2(Metres(radius * Math.Cos(angle)), Metres(radius * Math.Sin(angle)));
                dots[role].Add(new Marker(new EntityRef(PileEntities.Bar, bar.Mark), centre, MarkerKind.Dot, Metres(bar.Bar), SizeUnit.World, role));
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
