using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// Draws a pile type's elevation as a platform scene, from the core's computation alone (plan #310, part R2e): the
    /// concrete, the longitudinal bars, the laps and the rings, each where the core stands it.
    /// </summary>
    public static class ElevationScene
    {
        // The cage is drawn four times as tall as the pile is wide (plan #310 issuecomment-7690083367): the concept page's
        // cage, 400 by 96 px.
        private const double Tall = 4;

        // The R2 drawing page (#350): a bar drawn 1.6 px wide (template.html:47), and where the bars of a line overlap, the
        // next one 1.6 bar diameters further in (build.py:148).
        private const double BarWidth = 1.6;
        private const double TrackStep = 1.6;

        private static readonly Point2 Origin = new Point2(0, 0);
        private static readonly int[] Sides = { -1, 1 };

        /// <summary>
        /// The vertical exaggeration of a pile type's elevation: its cage drawn four times as tall as the pile is wide,
        /// whatever the cage's length. It is public so that a caller can ask <see cref="Scene.TakesExaggeration"/> of it,
        /// and skip and report a type a scene cannot take, rather than catch an exception.
        /// </summary>
        /// <param name="row">The pile type's row: the pile's diameter and its cage's length, mm.</param>
        /// <returns>Four times the pile's diameter over its cage's length.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="row"/> is null.</exception>
        public static double Exaggeration(PileTypeRow row)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            return Tall * row.Diameter / row.CageLength;
        }

        /// <summary>
        /// Draws a pile type's elevation, from the core's computation only (plan #310, part R2e). The scene is in metres, x
        /// to the right from the pile's axis and y up, with the top of the cage at the origin, so a depth is drawn negative.
        /// The concrete is a box, the pile's width by the cage's length, drawn under the exaggeration of
        /// <see cref="Exaggeration"/>. Each lap the core gives is filled; each ring is a line at its level, as wide as the
        /// core cuts it. The longitudinal bars stand on both sides of the axis, one line for each way the type's bar lines
        /// run: the way that spans the most of the cage outermost, and within it each bar on the first track, counting in
        /// from the pile's face, that no bar it overlaps has taken, so a lap shows as two bars side by side. Each layer takes
        /// a role (<see cref="PileRoles"/>). A type an Error stopped is not drawn (the owner's answer 4): its caller skips
        /// such a type.
        /// </summary>
        /// <param name="type">The pile type's bar lines, laps and rings, as the core computed them.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <returns>The elevation's scene.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped one of the type's bar types, the spiral's inside diameter is unknown, or the elevation's
        /// vertical exaggeration is not one a scene takes (<see cref="Scene.TakesExaggeration"/>).
        /// </exception>
        public static Scene Draw(PileTypeSchedule type, string version)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (type.Blocked.Count > 0 || !type.SpiralInsideDiameter.HasValue)
                throw new ArgumentException("A pile type an Error stopped is not drawn: a bar type of it is blocked, or its section is unknown.", nameof(type));
            double exaggeration = Exaggeration(type.Row);
            if (!Scene.TakesExaggeration(exaggeration))
                throw new ArgumentException("The elevation's vertical exaggeration is not one a scene takes.", nameof(type));

            double inside = type.SpiralInsideDiameter.Value;      // mm
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, new Primitive[]
                {
                    Box(pile, type.Row.Diameter / 2, 0, type.Row.CageLength, PileRoles.Concrete, PileStrokes.Concrete),
                }, 0),
            };
            if (type.Laps.Count > 0)
                layers.Add(new Layer("lap", PileRoles.Lap, type.Laps.Select(lap => Box(pile, inside / 2, lap.From, lap.To, PileRoles.Lap, null)).ToArray(), 0));
            if (type.Rings.Count > 0)
                layers.Add(new Layer("ring", PileRoles.Ring, type.Rings
                    .Select(ring => Line(new EntityRef(PileEntities.Bar, ring.Mark), -ring.Diameter / 2, ring.At, ring.Diameter / 2, ring.At, PileStrokes.Ring))
                    .ToArray(), 1));

            // The longitudinal bars, each in the list of its role's layer.
            IReadOnlyList<string> roles = PileRoles.BarRoles(type);
            var bars = roles.ToDictionary(role => role, role => new List<Primitive>());
            AddBars(bars, type, PileRoles.BarRolesBySize(type), inside);
            int number = 1;
            foreach (string role in roles)
            {
                if (bars[role].Count > 0) layers.Add(new Layer("bar." + number, role, bars[role], 2));
                number++;
            }

            return new Scene(Origin, layers, exaggeration, version);
        }

        /// <summary>
        /// The longitudinal bars, added to the lists of their roles. Two bar lines that run alike, bar by bar, are one
        /// pattern, drawn once on each side of the axis: the left side's bars in the core's order, then the right side's. A
        /// pattern stands at a share of the radius of each of its bars, the circle of the spiral's inside diameter less the
        /// bar's own size (<see cref="Patterns"/>), and within it a bar is moved in one track for each track that
        /// <see cref="Tracks"/> gives it.
        /// </summary>
        /// <param name="bars">Each bar role's primitives, in drawing order.</param>
        /// <param name="type">The pile type's bar lines, as the core computed them.</param>
        /// <param name="rolesBySize">Each bar size's role, read once for the type (<see cref="PileRoles.BarRolesBySize"/>).</param>
        /// <param name="inside">The spiral's inside diameter, mm.</param>
        private static void AddBars(Dictionary<string, List<Primitive>> bars, PileTypeSchedule type, IReadOnlyDictionary<double, string> rolesBySize,
                                    double inside)
        {
            List<IReadOnlyList<CageBar>> patterns = Patterns(type.Lines);
            for (int p = 0; p < patterns.Count; p++)
            {
                IReadOnlyList<CageBar> pattern = patterns[p];
                int[] tracks = Tracks(pattern);
                double share = 1 - (double)p / patterns.Count;
                foreach (int side in Sides)
                {
                    for (int j = 0; j < pattern.Count; j++)
                    {
                        CageBar bar = pattern[j];
                        string role = rolesBySize[bar.Bar];
                        double x = side * ((inside - bar.Bar) / 2 * share - tracks[j] * TrackStep * bar.Bar);      // mm
                        bars[role].Add(Line(new EntityRef(PileEntities.Bar, bar.Mark), x, bar.From, x, bar.To,
                                            new StrokeStyle(role, LineKind.Solid, BarWidth, SizeUnit.Device)));
                    }
                }
            }
        }

        /// <summary>
        /// The ways the type's bar lines run, each taken once at its first line among them: two lines are one pattern when
        /// their bars are the same one by one. A pattern's span is from where its bars start to where they end. The patterns
        /// of the largest span come first, and those of one span keep the core's order.
        /// </summary>
        /// <param name="lines">The type's bar lines, as the core computed them.</param>
        private static List<IReadOnlyList<CageBar>> Patterns(IReadOnlyList<CageLine> lines)
        {
            var patterns = new List<IReadOnlyList<CageBar>>();
            foreach (CageLine line in lines)
            {
                if (!patterns.Any(pattern => RunAlike(pattern, line.Bars))) patterns.Add(line.Bars);
            }

            return patterns.OrderByDescending(pattern => pattern.Max(bar => bar.To) - pattern.Min(bar => bar.From)).ToList();
        }

        /// <summary>Whether two bar lines run alike: as many bars, and each pair with the same mark, start, end and size.</summary>
        private static bool RunAlike(IReadOnlyList<CageBar> one, IReadOnlyList<CageBar> other)
        {
            return one.Count == other.Count
                   && !one.Where((bar, i) => bar.Mark != other[i].Mark || bar.From != other[i].From || bar.To != other[i].To || bar.Bar != other[i].Bar)
                          .Any();
        }

        /// <summary>
        /// The track of each bar of one pattern, in the core's order: the lowest that no earlier bar of the pattern it
        /// overlaps has taken. Two bars overlap when each starts above where the other ends; two that only touch, one
        /// starting where the other ends, do not overlap, as the core reads a lap. The core does not always list a line's
        /// bars in order of their starts, so neither of the two is taken to be the upper one.
        /// </summary>
        /// <param name="bars">The pattern's bars, in the core's order.</param>
        private static int[] Tracks(IReadOnlyList<CageBar> bars)
        {
            var tracks = new int[bars.Count];
            for (int j = 0; j < bars.Count; j++)
            {
                int track = 0;
                while (Enumerable.Range(0, j).Any(i => tracks[i] == track && Overlaps(bars[j], bars[i]))) track++;
                tracks[j] = track;
            }

            return tracks;
        }

        /// <summary>Whether two bars of one pattern overlap, as the core reads a lap: each starts above where the other ends.</summary>
        private static bool Overlaps(CageBar one, CageBar other)
        {
            return one.From < other.To && other.From < one.To;
        }

        /// <summary>
        /// A straight line between two places of the cage, in mm: x from the pile's axis, to the right positive, and a depth
        /// from the top of the cage.
        /// </summary>
        private static Primitive Line(EntityRef entity, double x1, double at1, double x2, double at2, StrokeStyle stroke)
        {
            return new Polyline(entity, new[] { new Point2(Metres(x1), Metres(-at1)), new Point2(Metres(x2), Metres(-at2)) }, false, stroke);
        }

        /// <summary>
        /// A box across the cage from one depth to another, in mm: its sides at half a width either side of the pile's axis,
        /// with no holes.
        /// </summary>
        private static Primitive Box(EntityRef entity, double halfWidth, double from, double to, string fillRole, StrokeStyle? stroke)
        {
            return new Polygon(entity, new[]
            {
                new Point2(Metres(-halfWidth), Metres(-from)), new Point2(Metres(halfWidth), Metres(-from)),
                new Point2(Metres(halfWidth), Metres(-to)), new Point2(Metres(-halfWidth), Metres(-to)),
            }, null, fillRole, stroke);
        }

        /// <summary>A size or level the core gives in mm, as the scene takes it: metres.</summary>
        private static double Metres(double millimetres)
        {
            return millimetres / 1000.0;
        }
    }
}
