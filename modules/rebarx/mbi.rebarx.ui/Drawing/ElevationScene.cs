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
    /// Draws a pile type's elevation as a platform scene, from the core's computation alone (plan #310, parts R2e and
    /// R2f1): the concrete, the longitudinal bars, the laps, the rings and the spiral, each where the core stands it, with
    /// the section cuts and the texts.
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

        // The page's strokes (template.html): a section cut's marks, .cut, 1.8 px (55); a level's tick, .tick, 1 px (54). Its
        // texts, .lb, are 11 px (56). Its spiral's 0.5 px (.sp and .spb, 49-50) gave way to the bar's width at the scale, the
        // owner's decision 1 on #1313 (Turns).
        private const double TextSize = 11;
        private static readonly StrokeStyle CutMark = new StrokeStyle(PileRoles.SectionCut, LineKind.Solid, 1.8, SizeUnit.Device);
        private static readonly StrokeStyle Tick = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 1, SizeUnit.Device);

        // On paper, the elevation's name (#1361) as step 2's elevation block writes it, and rev 7 keeps it
        // (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py:427): «ELEVATION P1 · NTS», 5 mm (sheet 2's
        // title size), its line 7 mm over the block's foot, at 574 - 7 = 567 mm of its 574 (:116). The cage's foot stands
        // TOP + ROOM = 30 + 524 = 554 mm down the block (:117-118, sheet 2's RoomTop and Room), so the name's line is 13 mm
        // under it. RebarXSheet2Tests holds the name's box inside the elevation's box and under the foot.
        private const double NameMm = RebarXSheet2.TitleMm, NameUnderFootMm = 13;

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
        /// Draws a pile type's elevation, from the core's computation only (plan #310, parts R2e and R2f1). The scene is in metres, x
        /// to the right from the pile's axis and y up, with the top of the cage at the origin, so a depth is drawn negative.
        /// The concrete is a box, the pile's width by the cage's length, drawn under the exaggeration of
        /// <see cref="Exaggeration"/>. The spiral is the true helix (<see cref="Turns"/>), wound at its true pitch, each of its
        /// stretches on the circle of the spiral's inside diameter plus its own bar: a front half turn solid and the back one
        /// behind it dashed, at the bar's width. Each lap the
        /// core gives is filled; each ring is a line at its level, as wide as the core cuts it. The longitudinal bars stand on
        /// both sides of the axis, one line for each way the type's bar lines run: the way that spans the most of the cage
        /// outermost, and within it each bar on the first track, counting in from the pile's face, that no bar it overlaps
        /// has taken, so a lap shows as two bars side by side. Each cut of <see cref="PileSections.Cuts"/> is marked outside
        /// both of the pile's faces and lettered. The page's texts stand at its offsets: the levels, the cuts' letters, each
        /// zone's bars and pitch, then the title and the note on the cage's proportion, or on paper the elevation's name in
        /// their place (<see cref="Texts"/>). Where the type has a cap
        /// (<see cref="PileTypeSchedule.Cap"/>), it is drawn around the pile's head with its levels (<see cref="Cap"/>,
        /// <see cref="CapTexts"/>); a type without one is drawn as before. Each layer takes a role
        /// (<see cref="PileRoles"/>). A type an Error stopped is not drawn (the owner's answer 4): its caller skips such a
        /// type.
        /// </summary>
        /// <param name="type">The pile type's bar lines, laps and rings, as the core computed them.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <param name="exaggeration">
        /// The scene's vertical exaggeration, when its caller gives one (#1313: sheet 2 draws the cage at its builder's
        /// height), or <c>null</c> for <see cref="Exaggeration"/>'s, the Drawing tab's. The page's offsets down, the cap's
        /// marks and the note on the cage's proportion all follow it.
        /// </param>
        /// <param name="capReach">
        /// How far from the pile's axis the cap may be drawn, mm, when its caller's box limits it (#1329's break-line answer:
        /// sheet 2's elevation box), or <c>null</c> for no limit. A cap whose break line would pass it stops so that its
        /// break line's zigzag ends on it, but never inside the pile's face; its texts follow it (<see cref="CapTexts"/>).
        /// </param>
        /// <param name="paperRatio">
        /// The scale across that the elevation is printed at, as 1:this, when its caller prints it on paper (sheet 2, at
        /// <see cref="RebarXSheet2.ElevationRatioOf"/>), or <c>null</c> when it is drawn on the screen (the Drawing tab). On
        /// paper the elevation is named under its cage, «ELEVATION P1 · NTS» (#1361), in place of the screen's title and note
        /// on the cage's proportion (<see cref="Texts"/>).
        /// </param>
        /// <returns>The elevation's scene.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// An Error stopped one of the type's bar types, the spiral's inside diameter is unknown, or the elevation's
        /// vertical exaggeration, <paramref name="exaggeration"/> or <see cref="Exaggeration"/>'s, is not one a scene takes
        /// (<see cref="Scene.TakesExaggeration"/>).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="capReach"/> is not more than 0, or is NaN; or <paramref name="paperRatio"/> is not a scale: more
        /// than 0 and finite.
        /// </exception>
        public static Scene Draw(PileTypeSchedule type, string version, double? exaggeration = null, double? capReach = null,
                                 double? paperRatio = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (capReach.HasValue && !(capReach.Value > 0))
                throw new ArgumentOutOfRangeException(nameof(capReach), capReach.Value, "The cap's reach is a length: more than 0.");
            if (paperRatio.HasValue && !(paperRatio.Value > 0 && !double.IsPositiveInfinity(paperRatio.Value)))
                throw new ArgumentOutOfRangeException(nameof(paperRatio), paperRatio.Value, "The scale across is 1:a number more than 0 and finite.");
            PileLeftOutReason? refusal = PileScenes.Refusal(type);
            if (refusal == PileLeftOutReason.Error)
                throw new ArgumentException("A pile type an Error stopped is not drawn: a bar type of it is blocked, or its section is unknown.", nameof(type));
            if (exaggeration == null)
            {
                if (refusal == PileLeftOutReason.Proportion)
                    throw new ArgumentException("The elevation's vertical exaggeration is not one a scene takes.", nameof(type));
                return Drawn(type, version, Exaggeration(type.Row), Tall, capReach, paperRatio);
            }
            if (!Scene.TakesExaggeration(exaggeration.Value))
                throw new ArgumentException("The elevation's vertical exaggeration is not one a scene takes.", nameof(exaggeration));
            // How many times as tall as wide the cage is drawn under it: Tall, in general.
            return Drawn(type, version, exaggeration.Value, exaggeration.Value * type.Row.CageLength / type.Row.Diameter, capReach, paperRatio);
        }

        // The elevation under an exaggeration already checked, the cage drawn tall times as tall as the pile is wide, its cap
        // no further out than the reach, mm, when one is given, and printed on paper at 1:paperRatio across when one is given.
        private static Scene Drawn(PileTypeSchedule type, string version, double exaggeration, double tall, double? capReach, double? paperRatio)
        {
            double inside = type.SpiralInsideDiameter.Value;      // mm
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double across = type.Row.Diameter / PageWidth;       // mm: one of the R2 drawing page's pixels, across
            // Read once for the type: the spiral's stretches, which its turns and its texts are both drawn from, and the cuts.
            IReadOnlyList<ScheduleBar> stretches = SpiralStretches(type);
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            List<Primitive> turns = Turns(stretches, type);
            List<Primitive> marks = CutMarks(pile, type.Row.Diameter / 2, cuts, across);
            List<Primitive> texts = Texts(pile, type, stretches, cuts, across, exaggeration, tall, paperRatio);
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, new Primitive[]
                {
                    Box(pile, type.Row.Diameter / 2, 0, type.Row.CageLength, PileRoles.Concrete, PileStrokes.Concrete),
                }, 0),
            };
            if (type.Cap != null)
            {
                double half = CapHalfWidth(type, across, capReach);      // mm
                layers.Add(new Layer("cap", PileRoles.Concrete, Cap(pile, type, half, across, tall), 0));
                texts.AddRange(CapTexts(pile, type, half, across, tall));
            }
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
        /// bars, the full stock bars and the last one, side by side, with the zone's start, end, bar and pitch, so a bar
        /// that starts and ends where the last one kept does is skipped, and a stretch is drawn with its first mark. That is
        /// the mark the section draws a cut's spiral with (<see cref="SectionScene"/>). It costs one pass over the bars.
        /// </summary>
        /// <param name="type">The pile type's bars, as the core computed them.</param>
        private static List<ScheduleBar> SpiralStretches(PileTypeSchedule type)
        {
            var stretches = new List<ScheduleBar>();
            foreach (ScheduleBar bar in type.Bars)
            {
                if (bar.Role != BarRole.Spiral) continue;
                ScheduleBar last = stretches.Count == 0 ? null : stretches[stretches.Count - 1];
                if (last == null || last.From != bar.From || last.To != bar.To) stretches.Add(bar);
            }

            return stretches;
        }

        // MOCK ONLY (#1379 stage 3, branch claude/1379-drawing-pane-mock, never merges): the spiral's density options.
        // "a" every turn of the true helix (#1328 decision 1: front solid, back dashed, the bar's width at scale); "b" its
        // front halves only; "c" a tone band per stretch (the role's fill at Polygon.FillOpacity, outlined at the least
        // stroke), the zone's pitch label as drawn; "v26" the concept's schematic zigzag (v26.html drawing(): a turn is
        // max(10, 14 x pitch / least pitch) px of a 400 px cage, solid, 0.9 px); "co" the band of "c" outlined only, no
        // fill (#1379 stage 5, B-M2: the fill put the bars at 2.19:1 and the rings at 1.95:1, under 1.4.11's 3:1; without
        // it they keep 3.74:1 and 3.33:1 on the concrete); null keeps main's true helix (#1507).
        /// <summary>MOCK ONLY (#1379): the spiral density option, or null for main.</summary>
        public static string MockDensity;

        /// <summary>
        /// The spiral's half turns, stretch by stretch then half turn by half turn, each a half of the true helix
        /// (<see cref="Helix"/>; the owner's decision 1 on #1313, -7905884133: the spiral is drawn as it really is, in the
        /// elevation too, and a straight zigzag is not accepted). A stretch is wound on the circle of
        /// <see cref="PileScenes.SpiralRadius"/>, at its true pitch, its first turn starting at the stretch's start: each turn's
        /// front half runs from the left of the pile to the right while the bar drops half a pitch, solid, and its back half
        /// returns behind it, dashed. A front half is drawn at the bar's width at the scale across (<see cref="SizeUnit.World"/>)
        /// and a back half at <see cref="Helix.BackShare"/> of it, as the spiral's detail draws its helix (s2:406,
        /// <see cref="DetailsScene"/>). A half turn is drawn while it ends no further than the stretch's end, within the core's
        /// tolerance (<see cref="BarCutting.Tolerance"/>): one that ends at the end in floating point is drawn, and one that would
        /// end past it is not.
        /// </summary>
        /// <param name="stretches">The type's spiral stretches (<see cref="SpiralStretches"/>).</param>
        /// <param name="type">The pile type's schedule, for the spiral's inside diameter.</param>
        private static List<Primitive> Turns(IReadOnlyList<ScheduleBar> stretches, PileTypeSchedule type)
        {
            if (MockDensity != null) return MockTurns(stretches, type, MockDensity);
            var turns = new List<Primitive>();
            foreach (ScheduleBar stretch in stretches)
            {
                double radius = PileScenes.SpiralRadius(type, stretch);      // mm
                double pitch = stretch.B.Value, half = pitch / 2;           // mm
                int halves = 0;
                while (stretch.From + (halves + 1) * half <= stretch.To + BarCutting.Tolerance) halves++;
                if (halves == 0) continue;

                // The helix in the model's mm, y up from the top of the cage, so a depth is drawn negative: whole turns, of which
                // the halves the stretch holds are drawn, front and back in turn.
                (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(-radius, radius, -stretch.From, pitch, (halves + 1) / 2);
                var spiral = new EntityRef(PileEntities.Bar, stretch.Mark);
                var solid = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, Metres(stretch.Bar), SizeUnit.World);
                var dashed = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, Metres(stretch.Bar) * Helix.BackShare, SizeUnit.World);
                for (int k = 0; k < halves; k++)
                {
                    Point2[] points = k % 2 == 0 ? front[k / 2] : back[k / 2];
                    turns.Add(new Polyline(spiral, points.Select(p => new Point2(Metres(p.X), Metres(p.Y))).ToArray(), false,
                                           k % 2 == 0 ? solid : dashed));
                }
            }

            return turns;
        }

        // MOCK ONLY (#1379): see MockDensity.
        private static List<Primitive> MockTurns(IReadOnlyList<ScheduleBar> stretches, PileTypeSchedule type, string density)
        {
            var turns = new List<Primitive>();
            double least = stretches.Min(s => s.B.Value);                    // mm: the type's tightest pitch, for v26
            foreach (ScheduleBar stretch in stretches)
            {
                double radius = PileScenes.SpiralRadius(type, stretch);      // mm
                double pitch = stretch.B.Value;                              // mm
                var spiral = new EntityRef(PileEntities.Bar, stretch.Mark);
                if (density == "c" || density == "co")
                {
                    // Stage 5 round 2 (S10, B-M2's rest): the band's edge set off from the outer bars by three of the page's
                    // pixels, never past one inside the pile's face, so the bars meet the concrete and not the outline (they
                    // touched at 1.06:1).
                    double across = type.Row.Diameter / PageWidth;                           // mm: one of the page's pixels
                    double edge = Math.Min(radius + 3 * across, type.Row.Diameter / 2 - across);
                    turns.Add(Box(spiral, edge, stretch.From, stretch.To, density == "c" ? PileRoles.Spiral : null,
                                  new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 1, SizeUnit.Device)));
                    continue;
                }
                if (density == "v26")
                {
                    double half = Math.Max(10, 14 * pitch / least) / 400 * type.Row.CageLength / 2;      // mm
                    var zig = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, 0.9, SizeUnit.Device);
                    for (int k = 0; stretch.From + (k + 1) * half <= stretch.To + BarCutting.Tolerance; k++)
                    {
                        double from = stretch.From + k * half, to = stretch.From + (k + 1) * half, side = k % 2 == 0 ? 1 : -1;
                        turns.Add(Line(spiral, -side * radius, from, side * radius, to, zig));
                    }
                    continue;
                }
                // The true helix: whole turns, then a last front half where half a turn is left (as main draws half turns).
                double length = stretch.To - stretch.From;
                int whole = (int)Math.Floor(length / pitch + BarCutting.Tolerance / pitch);
                bool lastHalf = length - whole * pitch + BarCutting.Tolerance >= pitch / 2;
                if (whole + (lastHalf ? 1 : 0) < 1) continue;
                (IReadOnlyList<Point2[]> front, IReadOnlyList<Point2[]> back) = Helix.Of(-radius, radius, -stretch.From, pitch, whole + (lastHalf ? 1 : 0));
                var solid = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, stretch.Bar / 1000, SizeUnit.World);
                var dashed = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, stretch.Bar / 1000 * Helix.BackShare, SizeUnit.World);
                for (int k = 0; k < front.Count; k++)
                {
                    turns.Add(new Polyline(spiral, front[k].Select(q => new Point2(Metres(q.X), Metres(q.Y))).ToArray(), false, solid));
                    if (density == "a" && k < whole)
                        turns.Add(new Polyline(spiral, back[k].Select(q => new Point2(Metres(q.X), Metres(q.Y))).ToArray(), false, dashed));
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
        /// middle of its stretch. Then, on the screen, the title 18 pixels under the cage and the note on the cage's proportion
        /// 34 pixels under it. Each is 11 px, level, and stands for the type. On paper the elevation's name takes the title's
        /// and the note's place (#1361: the note is the screen's, and rev 7 has neither): «ELEVATION P1 · NTS», 5 mm of
        /// paper, centred on the pile's axis, its line 13 mm of paper under the cage's foot (<see cref="NameUnderFootMm"/>).
        /// The ring zones the title lists are not written on paper. Sheet 2's RING details give the zones they draw, and rev
        /// 7's ring callouts (#1412) are to give every zone. Until they are drawn, no ring's bar and spacing is given on
        /// sheet 2 in two cases: a #1406 fallback sheet, which draws no details, and a second spacing of one ring bar,
        /// which gets no detail of its own (#1507, the requirements pass's should fix 1).
        /// </summary>
        /// <param name="pile">What each text stands for: the type.</param>
        /// <param name="type">The pile type's schedule: its cage and its zones.</param>
        /// <param name="stretches">The type's spiral stretches (<see cref="SpiralStretches"/>).</param>
        /// <param name="cuts">The type's cuts, read once (<see cref="PileSections.Cuts"/>).</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="exaggeration">The scene's vertical exaggeration (<see cref="Exaggeration"/>, or the caller's).</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        /// <param name="paperRatio">The scale across the elevation is printed at on paper, as 1:this, or null on the screen.</param>
        private static List<Primitive> Texts(EntityRef pile, PileTypeSchedule type, IReadOnlyList<ScheduleBar> stretches,
                                             IReadOnlyList<SectionCut> cuts, double across, double exaggeration, double tall,
                                             double? paperRatio)
        {
            double halfWidth = type.Row.Diameter / 2, length = type.Row.CageLength;      // mm
            double down = Down(type, tall);                                              // mm: a page pixel, down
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

            string steel = BarShapes.SteelLetter(type.ShapeReference);     // H in BS 8666:2005 (#669)
            foreach (LongitudinalZoneRow zone in type.LongitudinalZones)
                texts.Add(Text(pile, halfWidth + 30 * across, (zone.From + zone.To) / 2,
                               Number(zone.Count) + steel + Number(zone.Bar), LabelAlignment.MiddleLeft));
            foreach (ScheduleBar stretch in stretches)
                texts.Add(Text(pile, halfWidth + 30 * across, (stretch.From + stretch.To) / 2 + 14 * down,
                               steel + Number(stretch.Bar) + "@" + Number(stretch.B.Value), LabelAlignment.MiddleLeft));

            if (paperRatio.HasValue)
            {
                // A millimetre of paper down is paperRatio / exaggeration of the model's: the sheet draws the scene's y at
                // 1000 × exaggeration / paperRatio mm of paper a metre (RebarXSheet2's Placed).
                texts.Add(new Label(pile, Place(0, length + NameUnderFootMm * paperRatio.Value / exaggeration),
                                    "ELEVATION " + type.Mark + " \u00B7 NTS", NameMm, SizeUnit.Paper, LabelAlignment.BottomCentre, 0,
                                    PileRoles.Annotation));
                return texts;
            }

            texts.Add(Text(pile, 0, length + 18 * down, Title(type), LabelAlignment.Centre));
            texts.Add(Text(pile, 0, length + 34 * down,
                           "drawn " + Number(Math.Round(tall, 2)) + "\u00D7 as tall as wide \u00B7 vertical " + TwoDecimals(exaggeration),
                           LabelAlignment.Centre));
            return texts;
        }

        /// <summary>
        /// The pile cap around the pile's head (#788 part 3b2, the design of
        /// docs/rebarx/pages/2026-12-18-drawing-sheet-arranged/build.py <c>_cap_in_elevation</c>): its concrete from the cap's
        /// top to its soffit (<see cref="CapTop"/>, <see cref="Soffit"/>), drawn at the cage's vertical scale and not to its
        /// width. It stops <paramref name="half"/> out from the pile's axis (<see cref="CapHalfWidth"/>), where a break line
        /// cuts it, as step 10's cap section cuts it; its top and its soffit are lines, and it has no sides («شيل المربع
        /// المحاوط», the owner, 2026-12-18). The bars that reach the cut-off already run up into it (part 3a).
        /// </summary>
        /// <param name="pile">What the cap stands for: the type.</param>
        /// <param name="type">The pile type's schedule, with its cap.</param>
        /// <param name="half">Half the width the cap is drawn, mm (<see cref="CapHalfWidth"/>).</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        private static List<Primitive> Cap(EntityRef pile, PileTypeSchedule type, double half, double across, double tall)
        {
            double top = CapTop(type.Cap), soffit = Soffit(type.Cap);                                  // mm
            double down = Down(type, tall), middle = (top + soffit) / 2;                               // mm
            var cap = new List<Primitive>
            {
                new Polygon(pile, new[]
                {
                    new Point2(Metres(-half), Metres(-top)), new Point2(Metres(half), Metres(-top)),
                    new Point2(Metres(half), Metres(-soffit)), new Point2(Metres(-half), Metres(-soffit)),
                }, null, PileRoles.Concrete, null),
                Line(pile, -half, top, half, top, PileStrokes.Concrete),
                Line(pile, -half, soffit, half, soffit, PileStrokes.Concrete),
            };
            foreach (int side in Sides)
            {
                // The break line: from 6 of the page's pixels above the top to 6 below the soffit, with its zigzag of Zigzag
                // pixels each way at the middle (step 10's cap section draws 3 and 2 of its sheet's mm; the page's pixels are half
                // as big).
                double x = side * half;
                cap.Add(new Polyline(pile, new[]
                {
                    Place(x, top - 6 * down), Place(x, middle - 6 * down), Place(x - side * Zigzag * across, middle - 2 * down),
                    Place(x + side * Zigzag * across, middle + 2 * down), Place(x, middle + 6 * down), Place(x, soffit + 6 * down),
                }, false, PileStrokes.Concrete));
            }

            return cap;
        }

        /// <summary>
        /// The cap's texts, written on it: CAP TOP and its level on the cap's left part, under its top; SOFFIT and its level on
        /// its right part, over its soffit, since the elevation writes the cut-off's level on the left and the soffit is only the
        /// embedment below it; each with a level mark, a triangle 7 of the page's pixels wide and 6 tall whose point is on the
        /// line, 8 pixels in from the break. "SEE DETAIL 1" stands in the middle of the right part. Each level is written as
        /// <see cref="CapLevel"/> writes it.
        /// </summary>
        /// <param name="pile">What each text stands for: the type.</param>
        /// <param name="type">The pile type's schedule, with its cap.</param>
        /// <param name="half">Half the width the cap is drawn, mm: its breaks, which the texts stand in from.</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        private static List<Primitive> CapTexts(EntityRef pile, PileTypeSchedule type, double half, double across, double tall)
        {
            double top = CapTop(type.Cap), soffit = Soffit(type.Cap);                                   // mm
            double down = Down(type, tall), face = type.Row.Diameter / 2;                               // mm
            double left = -half + 8 * across, right = half - 8 * across;                                         // mm: the marks' points
            return new List<Primitive>
            {
                LevelMark(pile, left, top, 6 * down, across),
                Text(pile, -half + 14 * across, top + 3 * down, "CAP TOP " + CapLevel(type.Cap, top), LabelAlignment.TopLeft),
                LevelMark(pile, right, soffit, -6 * down, across),
                Text(pile, half - 14 * across, soffit - 3 * down, "SOFFIT " + CapLevel(type.Cap, soffit), LabelAlignment.BottomRight),
                Text(pile, (face + half) / 2, (top + soffit) / 2, "SEE DETAIL 1", LabelAlignment.Centre),
            };
        }

        /// <summary>
        /// A level of the cap, written to three decimals (<see cref="ThreeDecimals"/>), from its depth below the cut-off, mm: the
        /// real level, m, where the type's piles share one cut-off (<see cref="PileTypeCap.CutOff"/>), and the depth in metres
        /// otherwise (the owner's «Real levels», #788 issuecomment-7864135860).
        /// </summary>
        private static string CapLevel(PileTypeCap cap, double depth)
        {
            return ThreeDecimals(cap.CutOff.HasValue ? cap.CutOff.Value - depth / 1000 : depth / 1000);
        }

        /// <summary>A level mark: a filled triangle 7 of the page's pixels wide, its point at (x, at) and its base <paramref name="depth"/> below it, mm.</summary>
        private static Primitive LevelMark(EntityRef pile, double x, double at, double depth, double across)
        {
            return new Polygon(pile, new[] { Place(x, at), Place(x - 3.5 * across, at + depth), Place(x + 3.5 * across, at + depth) },
                               null, PileRoles.Annotation, null);
        }

        // How far the cap is drawn outside each of the pile's faces, in the page's pixels: room for "CAP TOP" and a level of
        // six figures, 11 px text at about 6 px a figure (84 px), 14 px in from the break, and 12 px clear of the face. The
        // session's own, from the design's rule: as far out as the levels need (build.py _cap_in_elevation, the owner 2026-12-18).
        private const double CapRoom = 110;

        // How far a break line's zigzag stands out from the line, either way, in the page's pixels.
        private const double Zigzag = 4;

        /// <summary>
        /// Half the width the cap is drawn, mm: half the pile's diameter and <see cref="CapRoom"/> of the page's pixels; or,
        /// where its break line's zigzag would then pass <paramref name="reach"/>, the reach less the zigzag, so the zigzag
        /// ends on it (#1329's break-line answer); never less than half the pile's diameter.
        /// </summary>
        private static double CapHalfWidth(PileTypeSchedule type, double across, double? reach)
        {
            double face = type.Row.Diameter / 2, half = face + CapRoom * across;
            return reach.HasValue ? Math.Max(face, Math.Min(half, reach.Value - Zigzag * across)) : half;
        }

        /// <summary>The cap's top as a depth below the cut-off, mm (#788 issuecomment-7836615841): the soffit less the thickness.</summary>
        private static double CapTop(PileTypeCap cap) => cap.Embedment - cap.Thickness;

        /// <summary>The cap's soffit as a depth below the cut-off, mm: the embedment.</summary>
        private static double Soffit(PileTypeCap cap) => cap.Embedment;

        /// <summary>One of the page's pixels down, mm: the cage is tall × 110 of them tall (4 × 110 at the fixed proportion).</summary>
        private static double Down(PileTypeSchedule type, double tall) => type.Row.CageLength / (tall * PageWidth);

        /// <summary>
        /// The depths the levels stand at, in mm, shallowest first: those of <see cref="PileSections.Levels"/>, between
        /// which the sections are cut, so two zone ends within the core's tolerance are one; then the bottom of the cage.
        /// </summary>
        /// <param name="type">The pile type's schedule: its cage and its zones.</param>
        private static List<double> Levels(PileTypeSchedule type)
        {
            return PileSections.Levels(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones)
                .Concat(new[] { type.Row.CageLength }).ToList();
        }

        /// <summary>
        /// The title: the type's mark, then, where the type has rings, a middle dot, the word "rings" and each ring zone's
        /// bar, with the reference's steel letter, and spacing in metres, as the R2 drawing page writes it.
        /// </summary>
        /// <param name="type">The pile type's schedule, for its mark and its ring zones.</param>
        private static string Title(PileTypeSchedule type)
        {
            if (type.RingZones.Count == 0) return type.Mark;
            return type.Mark + " \u00B7 rings " + string.Join(", ", type.RingZones.Select(zone =>
                BarShapes.SteelLetter(type.ShapeReference) + Number(zone.Bar) + " @ " + TwoDecimals(zone.Spacing / 1000) + " m"));
        }

        /// <summary>
        /// A straight line between two places of the cage, in mm: x from the pile's axis, to the right positive, and a depth
        /// from the top of the cage.
        /// </summary>
        private static Primitive Line(EntityRef entity, double x1, double at1, double x2, double at2, StrokeStyle stroke)
        {
            return new Polyline(entity, new[] { new Point2(Metres(x1), Metres(-at1)), new Point2(Metres(x2), Metres(-at2)) }, false, stroke);
        }

        /// <summary>A place of the cage, in mm: x from the pile's axis, to the right positive, and a depth from the top of the cage.</summary>
        private static Point2 Place(double x, double at)
        {
            return new Point2(Metres(x), Metres(-at));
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

        /// <summary>
        /// A cap's level in metres to three decimals, with a point in every culture and a minus sign (U+2212) where it is
        /// negative, as the design writes it: −1.425. A level that rounds to nought is written 0.000.
        /// </summary>
        private static string ThreeDecimals(double value)
        {
            string text = Math.Round(value, 3).ToString("0.000", CultureInfo.InvariantCulture);
            return text == "-0.000" ? "0.000" : text.Replace('-', '\u2212');
        }
    }
}
