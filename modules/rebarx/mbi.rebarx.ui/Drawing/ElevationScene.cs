using System;
using System.Collections.Generic;
using System.Globalization;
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

        // The R2 drawing page draws the pile 110 px wide and the cage four times that, 440 px, tall (build.py:24-25, :118), and
        // each of its offsets is read in its pixels: one is 1/110 of the pile's diameter across, and 1/440 of the cage down.
        private const double PageWidth = 110;

        // The page's strokes (template.html): a spiral's front half turn, .sp, and its back one, .spb, 0.5 px (49-50); a
        // section cut's marks, .cut, 1.8 px (55); a level's tick, .tick, 1 px (54). Its texts, .lb, are 11 px (56).
        private const double TextSize = 11;
        private static readonly StrokeStyle SpiralFront = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 0.5, SizeUnit.Device);
        private static readonly StrokeStyle SpiralBack = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, 0.5, SizeUnit.Device);
        private static readonly StrokeStyle CutMark = new StrokeStyle(PileRoles.SectionCut, LineKind.Solid, 1.8, SizeUnit.Device);
        private static readonly StrokeStyle Tick = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 1, SizeUnit.Device);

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
        /// <see cref="Exaggeration"/>. The spiral is wound at its true pitch, each of its stretches on the circle of the
        /// spiral's inside diameter plus its own bar, a front half turn solid and the back one behind it dashed. Each lap the
        /// core gives is filled; each ring is a line at its level, as wide as the core cuts it. The longitudinal bars stand on
        /// both sides of the axis, one line for each way the type's bar lines run: the way that spans the most of the cage
        /// outermost, and within it each bar on the first track, counting in from the pile's face, that no bar it overlaps
        /// has taken, so a lap shows as two bars side by side. Each cut of <see cref="PileSections.Cuts"/> is marked outside
        /// both of the pile's faces and lettered. The page's texts stand at its offsets: the levels, the cuts' letters, each
        /// zone's bars and pitch, the title and the note on the cage's proportion. Each layer takes a role
        /// (<see cref="PileRoles"/>). A type an Error stopped is not drawn (the owner's answer 4): its caller skips such a
        /// type.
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
            double across = type.Row.Diameter / PageWidth;       // mm: one of the R2 drawing page's pixels, across
            // Read once for the type: the spiral's stretches, which its turns and its texts are both drawn from, and the cuts.
            IReadOnlyList<ScheduleBar> stretches = SpiralStretches(type);
            IReadOnlyList<SectionCut> cuts = PileSections.Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones,
                                                               type.RingZones);
            List<Primitive> turns = Turns(stretches, type);
            List<Primitive> marks = CutMarks(pile, type.Row.Diameter / 2, cuts, across);
            List<Primitive> texts = Texts(pile, type, stretches, cuts, across, exaggeration);
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, new Primitive[]
                {
                    Box(pile, type.Row.Diameter / 2, 0, type.Row.CageLength, PileRoles.Concrete, PileStrokes.Concrete),
                }, 0),
            };
            if (turns.Count > 0) layers.Add(new Layer("spiral", PileRoles.Spiral, turns, 1));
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

            if (marks.Count > 0) layers.Add(new Layer("section-cut", PileRoles.SectionCut, marks, 1));
            if (texts.Count > 0) layers.Add(new Layer("annotation", PileRoles.Annotation, texts, 1));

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
        /// The type's spiral stretches: its spiral bars in mark order, each stretch once. The core gives a spiral zone two
        /// bars, the full stock bars and the last one, with the zone's start, end, bar and pitch, so a bar that starts and
        /// ends where one kept before it does is skipped, and a stretch is drawn with its first mark. That is the mark the
        /// section draws a cut's spiral with (<see cref="SectionScene"/>).
        /// </summary>
        /// <param name="type">The pile type's bars, as the core computed them.</param>
        private static List<ScheduleBar> SpiralStretches(PileTypeSchedule type)
        {
            var stretches = new List<ScheduleBar>();
            foreach (ScheduleBar bar in type.Bars)
            {
                if (bar.Role == BarRole.Spiral && !stretches.Any(kept => kept.From == bar.From && kept.To == bar.To))
                    stretches.Add(bar);
            }

            return stretches;
        }

        /// <summary>
        /// The spiral's half turns, stretch by stretch then half turn by half turn. A stretch is wound on the circle of
        /// <see cref="PileScenes.SpiralRadius"/>, at its true pitch: each turn is a front half turn, solid, from the left of
        /// the pile to the right, and the back one behind it, dashed, back again. A half turn is drawn while it ends no
        /// further than the stretch's end, within the core's tolerance (<see cref="BarCutting.Tolerance"/>): one that ends at
        /// the end in floating point is drawn, and one that would end past it is not.
        /// </summary>
        /// <param name="stretches">The type's spiral stretches (<see cref="SpiralStretches"/>).</param>
        /// <param name="type">The pile type's schedule, for the spiral's inside diameter.</param>
        private static List<Primitive> Turns(IReadOnlyList<ScheduleBar> stretches, PileTypeSchedule type)
        {
            var turns = new List<Primitive>();
            foreach (ScheduleBar stretch in stretches)
            {
                double radius = PileScenes.SpiralRadius(type, stretch);      // mm
                double half = stretch.B.Value / 2;                           // mm: half a turn's pitch
                var spiral = new EntityRef(PileEntities.Bar, stretch.Mark);
                for (int k = 0; stretch.From + (k + 1) * half <= stretch.To + BarCutting.Tolerance; k++)
                {
                    double from = stretch.From + k * half, to = stretch.From + (k + 1) * half;      // mm
                    turns.Add(k % 2 == 0 ? Line(spiral, -radius, from, radius, to, SpiralFront)
                                         : Line(spiral, radius, from, -radius, to, SpiralBack));
                }
            }

            return turns;
        }

        /// <summary>
        /// Each cut's two marks at its depth (<see cref="PileSections.Cuts"/>), outside the pile's faces: from 12 to 4 of the
        /// page's pixels outside the left one, then from 4 to 12 outside the right.
        /// </summary>
        /// <param name="pile">What each mark stands for: the type.</param>
        /// <param name="halfWidth">Half the pile's diameter, mm.</param>
        /// <param name="cuts">The type's cuts.</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        private static List<Primitive> CutMarks(EntityRef pile, double halfWidth, IReadOnlyList<SectionCut> cuts, double across)
        {
            var marks = new List<Primitive>();
            foreach (SectionCut cut in cuts)
            {
                marks.Add(Line(pile, -halfWidth - 12 * across, cut.At, -halfWidth - 4 * across, cut.At, CutMark));
                marks.Add(Line(pile, halfWidth + 4 * across, cut.At, halfWidth + 12 * across, cut.At, CutMark));
            }

            return marks;
        }

        /// <summary>
        /// The page's texts, in its order: the levels, each a tick from 14 of the page's pixels outside the pile's left face
        /// to it, with its depth in metres beside the tick; each cut's letter, 15 pixels outside each face; each longitudinal
        /// zone's bars and each spiral stretch's pitch, 30 pixels outside the right face, a spiral's 14 pixels below the
        /// middle of its stretch; the title 18 pixels under the cage; and the note on the cage's proportion 34 pixels under
        /// it. Each is 11 px, level, and stands for the type.
        /// </summary>
        /// <param name="pile">What each text stands for: the type.</param>
        /// <param name="type">The pile type's schedule: its cage and its zones.</param>
        /// <param name="stretches">The type's spiral stretches (<see cref="SpiralStretches"/>).</param>
        /// <param name="cuts">The type's cuts, read once (<see cref="PileSections.Cuts"/>).</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="exaggeration">The scene's vertical exaggeration (<see cref="Exaggeration"/>).</param>
        private static List<Primitive> Texts(EntityRef pile, PileTypeSchedule type, IReadOnlyList<ScheduleBar> stretches,
                                             IReadOnlyList<SectionCut> cuts, double across, double exaggeration)
        {
            double halfWidth = type.Row.Diameter / 2, length = type.Row.CageLength;      // mm
            double down = length / (Tall * PageWidth);                                   // mm: a page pixel, down
            var texts = new List<Primitive>();

            foreach (double at in Levels(type))
            {
                texts.Add(Line(pile, -halfWidth - 14 * across, at, -halfWidth, at, Tick));
                texts.Add(Text(pile, -halfWidth - 17 * across, at, TwoDecimals(at / 1000), LabelAlignment.MiddleRight));
            }

            foreach (SectionCut cut in cuts)
            {
                texts.Add(Text(pile, -halfWidth - 15 * across, cut.At, cut.Letter, LabelAlignment.MiddleRight));
                texts.Add(Text(pile, halfWidth + 15 * across, cut.At, cut.Letter, LabelAlignment.MiddleLeft));
            }

            foreach (LongitudinalZoneRow zone in type.LongitudinalZones)
                texts.Add(Text(pile, halfWidth + 30 * across, (zone.From + zone.To) / 2,
                               Number(zone.Count) + "T" + Number(zone.Bar), LabelAlignment.MiddleLeft));
            foreach (ScheduleBar stretch in stretches)
                texts.Add(Text(pile, halfWidth + 30 * across, (stretch.From + stretch.To) / 2 + 14 * down,
                               "T" + Number(stretch.Bar) + "@" + Number(stretch.B.Value), LabelAlignment.MiddleLeft));

            texts.Add(Text(pile, 0, length + 18 * down, Title(type), LabelAlignment.Centre));
            texts.Add(Text(pile, 0, length + 34 * down,
                           "drawn " + Number(Tall) + "\u00D7 as tall as wide \u00B7 vertical " + TwoDecimals(exaggeration),
                           LabelAlignment.Centre));
            return texts;
        }

        /// <summary>
        /// The depths the levels stand at, in mm: the top and the bottom of the cage, and where each of the type's zone rows
        /// starts and ends, each once, shallowest first.
        /// </summary>
        /// <param name="type">The pile type's schedule: its cage and its zones.</param>
        private static List<double> Levels(PileTypeSchedule type)
        {
            return new[] { 0.0, type.Row.CageLength }
                .Concat(Ends(type.LongitudinalZones)).Concat(Ends(type.SpiralZones)).Concat(Ends(type.RingZones))
                .Distinct().OrderBy(at => at).ToList();
        }

        /// <summary>Where each of a kind of the type's zone rows starts and ends, in mm.</summary>
        /// <param name="rows">The zone rows of one kind.</param>
        private static IEnumerable<double> Ends(IEnumerable<PileZoneRow> rows)
        {
            return rows.SelectMany(row => new[] { row.From, row.To });
        }

        /// <summary>
        /// The title: the type's mark, then, where the type has rings, a middle dot, the word "rings" and each ring zone's
        /// bar and spacing in metres, as the R2 drawing page writes it.
        /// </summary>
        /// <param name="type">The pile type's schedule, for its mark and its ring zones.</param>
        private static string Title(PileTypeSchedule type)
        {
            if (type.RingZones.Count == 0) return type.Mark;
            return type.Mark + " \u00B7 rings " + string.Join(", ", type.RingZones.Select(zone =>
                "T" + Number(zone.Bar) + " @ " + TwoDecimals(zone.Spacing / 1000) + " m"));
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

        /// <summary>
        /// A text of the R2 drawing page at (x, at) of the cage, in mm: 11 px, level, and standing for the type.
        /// </summary>
        private static Label Text(EntityRef pile, double x, double at, string text, LabelAlignment alignment)
        {
            return new Label(pile, new Point2(Metres(x), Metres(-at)), text, TextSize, SizeUnit.Device, alignment, 0,
                             PileRoles.Annotation);
        }

        /// <summary>A size or level the core gives in mm, as the scene takes it: metres.</summary>
        private static double Metres(double millimetres)
        {
            return millimetres / 1000.0;
        }

        /// <summary>
        /// A count, a bar or a pitch as the page writes it, with a point in every culture: 20, 25 or 128.8.
        /// </summary>
        private static string Number(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A level, a spacing in metres or an exaggeration to two decimals, with a point in every culture: 3.00.
        /// </summary>
        private static string TwoDecimals(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
