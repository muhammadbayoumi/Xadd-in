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
        internal static readonly AnnotationLayout WindowLayout = AnnotationFit.ForLayer("annotation");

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

        // From the pile face to the end of the longest line, on paper.
        internal const double CalloutReachMm = CutBandMm + CalloutTextInMm + RebarXSheet2.CalloutRoomMm;

        // The page's strokes (template.html): a section cut's marks, .cut, 1.8 px (55); a level's tick, .tick, 1 px (54). Its
        // texts, .lb, are 11 px to the em (56). Its spiral's 0.5 px (.sp and .spb, 49-50) gave way to the bar's width at the scale, the
        // owner's decision 1 on #1313 (Turns).
        private const double TextSize = 11 * Label.CapHeightPerEm;
        private static readonly StrokeStyle CutMark = new StrokeStyle(PileRoles.SectionCut, LineKind.Solid, 1.8, SizeUnit.Device);
        private static readonly StrokeStyle Tick = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, 1, SizeUnit.Device);

        // On paper, the elevation's name (#1361) as step 2's elevation block writes it, and rev 7 keeps it
        // (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py:427): «ELEVATION P1 · NTS», 5 mm (sheet 2's
        // title size), its line 7 mm over the block's foot, at 574 - 7 = 567 mm of its 574 (:116). The cage's foot stands
        // TOP + ROOM = 30 + 524 = 554 mm down the block (:117-118, sheet 2's RoomTop and Room), so the name's line is 13 mm
        // under it. RebarXSheet2Tests holds the name's box inside the elevation's box and under the foot.
        private const double NameMm = RebarXSheet2.TitleMm, NameUnderFootMm = 13;

        // On paper, the callouts (decision 4, #1313 -7905884133; #1412): rev 7's, right of the pile (s2:564-621), in step 2's
        // callout band (s2e = docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py). The band starts a cut band
        // out from the pile's face: 3 mm and a letter's advance, 0.62 of the text's height (s2e:126, :288). A callout's text
        // starts 6 mm into the band (s2e:399), its leader stops 0.8 mm short of it and, where it must slope, bends 3 mm into
        // the band (s2e:421). Its second line stands 1.45 text heights under its first (s2e:400); its leader runs at its first
        // line's middle; its dot is 1.2 mm across (r 0.6, s2:580) and its leader 0.25 mm (s2:580). Each of its lines stands at
        // least a line of text from each cut mark, whose letter is as tall (rev 7's 4 mm, decision 3, -7905425590, s2:577, was
        // for smaller letters: #1261), and from the line of the
        // cap's soffit or the cage's top (the session's own: the cut marks' distance, kept from the line above the column).
        // The text and the bend stand 2.2 mm nearer the pile than those 6 and 3 mm (#1734): the brackets make a label 2.11 mm
        // longer in Segoe UI, so it ends no further out than it did, and the view's edge cuts no digit it did not cut before.
        private const double CalloutMm = RebarXSheet2.TextMm, CutBandMm = 3.0 + 0.62 * CalloutMm, CalloutTextInMm = 3.8,
                             CalloutBendInMm = 0.8, LeaderShortMm = 0.8, CalloutPitchMm = 1.45 * CalloutMm, DotMm = 1.2,
                             LeaderMm = 0.25, ClearMm = CalloutPitchMm;

        // How far down the sheet a ring's leader may slope to a ring clear at its end, mm of paper: past that it runs down the main bars
        // and reads as one of them (#1735). This session's own.
        private const double RingAwayMm = 30;

        // On paper, how far over the pile's top its diameter's line stands (s2e:384, #1412), and how far over the cage's foot the
        // cover is called out, mm of the pile (s2e:234).
        private const double DiameterOverMm = 8, CoverOverFoot = 750;

        // Where its line stands under the toe instead, how far that, or a toe's range on two lines (#1523), moves the elevation's name down, and the room the figure
        // takes over its line, clear of the cap's top, mm of paper: the session's own.
        internal const double FigureRoomMm = 5.6;
        private const double DiameterUnderMm = 7, NameDownMm = 5.5;

        // How far off the pile's face the figure starts beside a narrow pile, past the tick and the extension line, mm of paper: the
        // session's own.
        private const double BesideMm = 2.5;

        // The diameter's figure starts 1.4 mm below the toe. Otherwise keep the capitals a quarter
        // of a millimetre above the leader at 2.2 mm. Its short leg and the name occupy the next
        // line too, so no callout can pass under the long leg (#1874, q216).
        private const double OverDiameterMm = -0.5, OverLeaderMm = 0.2;

        // How wide a character of the diameter's figure is at most, in text heights: this session's measure of Ø1200 in print.
        internal const double FigureWidth = 0.85;

        // Where a depth found by sums is taken to keep a distance it is at, in floating point, mm of the model.
        private const double Slack = 1e-6;

        // How far over a cut's mark its left letter reaches on paper, mm: the font's descent, 1.25, and a 3.5 mm capital.
        private const double LetterMm = 4.8;

        /// <summary>The deepest main bar end, mm below the cut-off, across all bar lines.</summary>
        internal static double MainBarBottom(PileTypeSchedule type)
            => type.Lines.SelectMany(line => line.Bars).Select(bar => bar.To).DefaultIfEmpty(type.Row.CageLength).Max();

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
        /// both sides of the axis, one line for each way the type's bar lines run: each pattern at a place from the section,
        /// and within it each bar on the first track, counting in from the pile's face, that no bar it overlaps
        /// has taken, so a lap shows as two bars side by side. Each cut of <see cref="PileSections.Cuts"/> is marked outside
        /// both of the pile's faces and lettered. The page's texts stand at its offsets: the levels, the cuts' letters, each
        /// zone's bars and pitch, then the title and the note on the cage's proportion, or on paper the elevation's name in
        /// their place (<see cref="Texts"/>). Where the type has a cap
        /// (<see cref="PileTypeSchedule.Cap"/>), it is drawn around the pile's head with its levels (<see cref="Cap"/>,
        /// <see cref="CapTexts"/>); a type without one is drawn as before. Each layer takes a role
        /// (<see cref="PileRoles"/>). A bar type left out is not drawn, nor its zones named (#1839). A type whose
        /// drawing stops (<see cref="PileTypeSchedule.DrawingStops"/>) is not drawn at all: its caller skips it.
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
        /// The type's drawing stops (<see cref="PileTypeSchedule.DrawingStops"/>), its cage length is unknown, or the elevation's
        /// vertical exaggeration, <paramref name="exaggeration"/> or <see cref="Exaggeration"/>'s, is not one a scene takes
        /// (<see cref="Scene.TakesExaggeration"/>).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="capReach"/> is not more than 0, or is NaN; or <paramref name="paperRatio"/> is not a scale: more
        /// than 0 and finite.
        /// </exception>
        public static Scene Draw(PileTypeSchedule type, string version, double? exaggeration = null, double? capReach = null,
                                 double? paperRatio = null)
            => Build(type, version, exaggeration, capReach, paperRatio, false);

        internal static Scene Build(PileTypeSchedule type, string version, double? exaggeration, double? capReach,
                                   double? paperRatio, bool refit, EndNotes shown = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (capReach.HasValue && !(capReach.Value > 0))
                throw new ArgumentOutOfRangeException(nameof(capReach), capReach.Value, "The cap's reach is a length: more than 0.");
            if (paperRatio.HasValue && !(paperRatio.Value > 0 && !double.IsPositiveInfinity(paperRatio.Value)))
                throw new ArgumentOutOfRangeException(nameof(paperRatio), paperRatio.Value, "The scale across is 1:a number more than 0 and finite.");
            PileLeftOutReason? refusal = PileScenes.Refusal(type);
            if (refusal != null && refusal != PileLeftOutReason.Proportion)
                throw new ArgumentException("The pile type is not drawn (" + refusal + ").", nameof(type));
            if (exaggeration == null)
            {
                if (refusal == PileLeftOutReason.Proportion)
                    throw new ArgumentException("The elevation's vertical exaggeration is not one a scene takes.", nameof(type));
                return Drawn(type, version, Exaggeration(type.Row), Tall, capReach, paperRatio, refit, shown);
            }
            if (!Scene.TakesExaggeration(exaggeration.Value))
                throw new ArgumentException("The elevation's vertical exaggeration is not one a scene takes.", nameof(exaggeration));
            // How many times as tall as wide the cage is drawn under it: Tall, in general.
            return Drawn(type, version, exaggeration.Value, exaggeration.Value * type.Row.CageLength / type.Row.Diameter, capReach, paperRatio, refit, shown);
        }

        // The elevation under an exaggeration already checked, the cage drawn tall times as tall as the pile is wide, its cap
        // no further out than the reach, mm, when one is given, and printed on paper at 1:paperRatio across when one is given.
        internal static Scene InPane(PileTypeSchedule type, string version)
            => Drawn(type, version, Exaggeration(type.Row), Tall, null, null, false, null, true);

        private static Scene Drawn(PileTypeSchedule type, string version, double exaggeration, double tall, double? capReach, double? paperRatio, bool refit, EndNotes shown, bool pane = false)
        {
            double inside = type.SpiralInsideDiameter.Value;      // mm
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            double across = type.Row.Diameter / PageWidth;       // mm: one of the R2 drawing page's pixels, across
            // Read once for the type: the spiral's stretches, which its turns and its texts are both drawn from, and the cuts.
            IReadOnlyList<(BarPlacement Bar, IReadOnlyList<string> Marks)> stretches = PileScenes.SpiralStretches(type);
            IReadOnlyList<SectionCut> cuts = PileSections.CutsOf(type);
            List<Primitive> turns = Turns(stretches, type, exaggeration);
            // The longitudinal bars, each in the list of its role's layer.
            IReadOnlyList<string> roles = PileRoles.BarRoles(type);
            var bars = roles.ToDictionary(role => role, role => new List<Primitive>());
            var drawn = AddBars(bars, type, PileRoles.BarRolesBySize(type), inside);
            // On paper the concrete runs on under the cage to the toe (#1523, PileBottom); mm of the model, and how many a mm of paper is, down.
            double mm = paperRatio.HasValue ? paperRatio.Value / exaggeration : 0, length = type.Row.CageLength;
            double toe = paperRatio.HasValue ? length + PileBottom.Depth(type, length / mm) : length;
            double foot = Math.Max(toe, length + PileBottom.SteelBelowCage(type));
            Dimension width = paperRatio.HasValue ? Width(pile, type, bars.Values.SelectMany(b => b), exaggeration, paperRatio.Value, foot) : null;
            IReadOnlyList<Primitive> bottom = paperRatio.HasValue ? PileBottom.Texts(pile, type, toe, capReach ?? double.PositiveInfinity, paperRatio.Value, mm) : Array.Empty<Primitive>();
            // The name goes down under the diameter, or under a toe's range on two lines, which a narrow pile's name would run into.
            bool under = width != null && width.Offset < 0 || bottom.OfType<Label>().Any(l => l.Anchor.Y < -(toe + mm) / 1000);
            List<Primitive> texts = Texts(pile, type, drawn, stretches.Where(s => !s.Bar.InCap).ToArray(), cuts, across, exaggeration, tall, toe, capReach ?? double.PositiveInfinity, paperRatio, under, refit, shown, pane);
            if (shown?.Unmarked.Count > 0) cuts = cuts.Where(c => !shown.Unmarked.Contains(c)).ToArray();
            List<Primitive> marks = CutMarks(pile, type.Row.Diameter / 2, cuts, across, paperRatio);
            texts.AddRange(bottom);
            if (paperRatio.HasValue) texts.AddRange(RightLevels(pile, type, toe, paperRatio.Value, mm, shown));
            var layers = new List<Layer>
            {
                new Layer("concrete", PileRoles.Concrete, paperRatio.HasValue
                    ? PileBottom.Concrete(pile, type, toe, paperRatio.Value, mm)
                    : new[] { Box(pile, type.Row.Diameter / 2, 0, length, PileRoles.Concrete, PileStrokes.Concrete) }, 0),
            };
            if (type.Cap != null)
            {
                double half = CapHalfWidth(type, across, capReach, paperRatio);      // mm
                layers.Add(new Layer("cap", PileRoles.Concrete, Cap(pile, type, half, half, across, tall), 0));
                texts.AddRange(CapTexts(pile, type, half, across, tall, paperRatio));
            }
            if (turns.Count > 0) layers.Add(new Layer("spiral", PileRoles.Spiral, turns, 1));
            if (type.Laps.Count > 0)
                layers.Add(new Layer("lap", PileRoles.Lap, type.Laps.Select(lap => Box(pile, inside / 2, lap.From, lap.To, PileRoles.Lap, null)).ToArray(), 0));
            if (type.Rings.Count > 0)
                layers.Add(new Layer("ring", PileRoles.Ring, type.Rings
                    .Select(ring => Line(new EntityRef(PileEntities.Bar, ring.Mark), -ring.Diameter / 2, ring.At, ring.Diameter / 2, ring.At, PileStrokes.Ring))
                    .ToArray(), 1));

            int number = 1;
            foreach (string role in roles)
            {
                if (bars[role].Count > 0) layers.Add(new Layer("bar." + number, role, bars[role], 2));
                number++;
            }

            if (marks.Count > 0) layers.Add(new Layer("section-cut", PileRoles.SectionCut, marks, 1));
            if (width != null) texts.Add(width);
            if (texts.Count > 0) layers.Add(new Layer("annotation", PileRoles.Annotation, texts, 1));

            return new Scene(Origin, layers, exaggeration, version);
        }

        /// <summary>
        /// The pile's diameter on paper, face to face, with the sign the sections write (<see cref="SectionScene"/>). It stands over
        /// the pile's top, its figure bare on the cap's fill as the cap's own texts are; or, where a bar, the cap's top or the pile head's box would run
        /// through the figure there, on the clear paper under the pile's toe, and the elevation's name under it. A pile drawn too
        /// narrow for its figure has it beside the line there, on the line run out to the right.
        /// </summary>
        private static Dimension Width(EntityRef pile, PileTypeSchedule type, IEnumerable<Primitive> bars, double exaggeration, double paperRatio, double toe)
        {
            double half = type.Row.Diameter / 2, down = paperRatio / exaggeration;      // mm; mm down a mm of paper
            string figure = "\u00D8" + DetailParts.Length(type.Row.Diameter);
            double wide = figure.Length * FigureWidth * RebarXSheet2.TextMm, room = 2 * half / paperRatio;      // mm of paper
            double reach = Metres(wide / 2 * paperRatio);
            bool fits = wide + 1 <= room;
            double box = HeadDetailScene.BoxTop(type, paperRatio, exaggeration);      // the pile head's dashed box, which sheet 2 adds
            bool crossed = !fits || type.Placements.Any(b => b.InCap) || bars.OfType<Polyline>().SelectMany(b => b.Points).Any(p => p.Y > 0 && Math.Abs(p.X) < reach)
                           || type.Cap != null && type.Cap.Thickness - type.Cap.Embedment < (DiameterOverMm + FigureRoomMm) * down
                           || box > DiameterOverMm - 1 && box < DiameterOverMm + FigureRoomMm;
            double at = crossed ? toe : 0;
            double under = fits ? DiameterUnderMm : DiameterUnderMm + 0.4;      // beside the pile, clear of the toe detail's leader over the figure (#2859)
            Point2? beside = fits ? (Point2?)null : Place(half + (BesideMm + wide / 2) * paperRatio, at + under * down);
            return new Dimension(pile, Place(-half, at), Place(half, at), Metres((crossed ? -under : DiameterOverMm) * down), figure,
                                 RebarXSheet2.TextMm, SizeUnit.Paper, beside, PileRoles.Annotation);
        }

        /// <summary>
        /// Draw each distinct bundle or single line on both sides of the axis. Single lines keep the core's order.
        /// A bundle takes tracks in start order, with ties in the core's order. Return the right-hand bars in drawing
        /// order so the marks and bundle names point to exactly the same tracks.
        /// </summary>
        /// <param name="bars">Each bar role's primitives, in drawing order.</param>
        /// <param name="type">The pile type's bar lines, as the core computed them.</param>
        /// <param name="rolesBySize">Each bar size's role, read once for the type (<see cref="PileRoles.BarRolesBySize"/>).</param>
        /// <param name="inside">The spiral's inside diameter, mm.</param>
        private static List<(CageBar Bar, double X, bool First)> AddBars(Dictionary<string, List<Primitive>> bars, PileTypeSchedule type,
                                                                        IReadOnlyDictionary<double, string> rolesBySize, double inside)
        {
            var drawn = new List<(CageBar Bar, double X, bool First)>();
            var bundles = Bundles(type);
            var patterns = Patterns(bundles);
            var positions = patterns.Count > 1 ? SectionPositions(type) : null;
            var bands = new List<(double Inner, double Outer)>();
            var ranges = new List<(int Start, int[] Tracks)>();
            for (int p = 0; p < patterns.Count; p++)
            {
                CageLine[] lines = patterns[p];
                IReadOnlyList<CageBar> pattern = lines.Length == 1 ? lines[0].Bars : lines.SelectMany(l => l.Bars).OrderBy(b => b.From).ToArray();
                int[] tracks = Tracks(pattern);
                double diameter = pattern.Max(b => b.Bar);
                double largest = lines.Length > 1 ? diameter : 0;
                double radius = (inside - diameter) / 2;
                // Reserve the full span of the tracks, even where the laps occur at different depths.
                (double Inner, double Outer) Band(double fraction)
                {
                    double inner = double.PositiveInfinity, outer = double.NegativeInfinity;
                    for (int j = 0; j < pattern.Count; j++)
                    {
                        double x = BarX(inside, pattern[j], fraction, tracks[j], largest);
                        inner = Math.Min(inner, x);
                        outer = Math.Max(outer, x);
                    }
                    return (inner, outer);
                }
                bool Clear(double fraction)
                {
                    var candidate = Band(fraction);
                    return candidate.Inner >= 1.2 * diameter && bands.All(b =>
                        candidate.Inner - b.Outer >= 2.4 * diameter || b.Inner - candidate.Outer >= 2.4 * diameter);
                }
                double share = patterns.Count == 1 ? 1 : positions
                    // A whole bundle alike, not one bar of it: a pair that goes on shares a bar's run with a pair that stops.
                    .Where(pair => bundles.Any(bundle => bundle.Contains(pair.Key) && SameRuns(lines, bundle)))
                    .Select(pair => pair.Value)
                    .Where(x => x > 0.2 && Clear(x))
                    .DefaultIfEmpty().Max();
                if (share == 0)
                {
                    double middle = WidestGapMidpoint(bands, radius);
                    var full = Band(1);
                    share = (middle + (full.Outer - full.Inner) / 2) / radius;      // its first track, half the band out
                }
                if (patterns.Count > 1) bands.Add(Band(share));
                ranges.Add((drawn.Count, tracks));
                for (int j = 0; j < pattern.Count; j++)
                {
                    CageBar bar = pattern[j];
                    drawn.Add((bar, BarX(inside, bar, share, tracks[j], largest),
                               p == 0 && (lines.Length == 1 || lines[0].Bars.Contains(bar))));
                }
            }

            double limit = PileScenes.SpiralZones(type).Count == 0 && type.Rings.Count > 0
                ? type.Rings.Min(r => r.Diameter - r.Bar) : inside;
            FitTracks(drawn, ranges, limit / 2);
            foreach (var range in ranges)
            {
                foreach (int side in Sides)
                    for (int j = range.Start; j < range.Start + range.Tracks.Length; j++)
                    {
                        CageBar bar = drawn[j].Bar;
                        string role = rolesBySize[bar.Bar];
                        double x = side * drawn[j].X;
                        bars[role].Add(Line(new EntityRef(PileEntities.Bar, bar.Mark), x, bar.From, x, bar.To,
                                            new StrokeStyle(role, LineKind.Solid, BarWidth, SizeUnit.Device)));
                    }
            }
            return drawn;
        }

        // Keep every section position unless a stroke crosses the axis or the inside face. In that case
        // order whole bands from outside in, retaining the track order within each one. A track needs
        // room for its widest stock piece, even if the pieces change size at a lap.
        private static void FitTracks(List<(CageBar Bar, double X, bool First)> drawn,
                                      List<(int Start, int[] Tracks)> bands, double room)
        {
            if (drawn.All(b => b.X >= b.Bar.Bar / 2 - Slack && b.X + b.Bar.Bar / 2 <= room + Slack)) return;

            var columns = new List<List<int>>();
            foreach (var band in bands.OrderByDescending(b => drawn[b.Start].X))
            {
                columns.AddRange(Enumerable.Range(band.Start, band.Tracks.Length)
                    .GroupBy(i => band.Tracks[i - band.Start]).OrderBy(g => g.Key).Select(g => g.ToList()));
            }

            var widths = columns.Select(c => c.Max(i => drawn[i].Bar.Bar)).ToList();
            double needed = widths.Sum();
            // Only neighbouring tracks can share a column without reversing a bundle. Prefer disjoint
            // depths, then coincident copies of the same mark, spreading ties over the available columns.
            while (needed > room + Slack && columns.Count > 1)
            {
                int best = 0, fewest = int.MaxValue, smallest = int.MaxValue;
                for (int i = 1; i < columns.Count; i++)
                {
                    int conflicts = 0;
                    foreach (int a in columns[i - 1])
                        foreach (int b in columns[i])
                            if (Overlaps(drawn[a].Bar, drawn[b].Bar))
                                conflicts += drawn[a].Bar.Mark == drawn[b].Bar.Mark ? 1 : drawn.Count;
                    int count = columns[i - 1].Count + columns[i].Count;
                    if (conflicts < fewest || conflicts == fewest && count < smallest)
                    {
                        best = i;
                        fewest = conflicts;
                        smallest = count;
                    }
                }
                needed -= Math.Min(widths[best - 1], widths[best]);
                widths[best - 1] = Math.Max(widths[best - 1], widths[best]);
                widths.RemoveAt(best);
                columns[best - 1].AddRange(columns[best]);
                columns.RemoveAt(best);
            }

            // Retain the same fraction of each clear gap. Reserve the remaining widths on the
            // axis side before moving the outermost track towards its section position.
            double Preferred(int i) => drawn[columns[i][0]].X;
            var gaps = new double[columns.Count];
            for (int i = 1; i < columns.Count; i++)
                gaps[i] = Math.Max(0, Preferred(i - 1) - Preferred(i) - (widths[i - 1] + widths[i]) / 2);
            double clearance = gaps.Sum();
            double spare = Math.Max(0, room - needed);
            double fraction = clearance > spare ? spare / clearance : 1;
            double edge = Math.Min(room, Math.Max(needed + fraction * clearance, Preferred(0) + widths[0] / 2));
            for (int i = 0; i < columns.Count; i++)
            {
                edge -= gaps[i] * fraction;
                foreach (int j in columns[i])
                    drawn[j] = (drawn[j].Bar, edge - widths[i] / 2, drawn[j].First);
                edge -= widths[i];
            }
        }

        /// <summary>Measure from the axis outwards, preferring the outer gap when widths agree within rounding.</summary>
        private static double WidestGapMidpoint(List<(double Inner, double Outer)> bands, double radius)
        {
            if (bands.Count == 0) return radius / 2;
            double inner = 0, widest = 0, middle = 0;
            foreach (var band in bands.OrderBy(b => b.Inner))
            {
                double width = band.Inner - inner;
                if (width >= widest - 1e-12)
                {
                    widest = width;
                    middle = (inner + band.Inner) / 2;
                }
                inner = Math.Max(inner, band.Outer);
            }
            return middle;
        }

        /// <summary>
        /// Each line's horizontal distance from the axis as a share of its radius. Sample one section per
        /// starting depth, 1 mm below the top or cut-off. Stock pieces in a run share its placement and place.
        /// </summary>
        private static Dictionary<CageLine, double> SectionPositions(PileTypeSchedule type)
        {
            var runs = type.Placements.Where(p => p.Role == BarRole.Longitudinal)
                .GroupBy(p => p.Run.Value).ToDictionary(g => g.Key, g => g.First());
            var positions = new Dictionary<CageLine, double>();
            foreach (var start in type.Lines.GroupBy(l => Math.Max(0, runs[l.Bars[0].Run].From) + 1))
            {
                double at = start.Key;
                var held = SectionScene.PlacesAt(type, at, type.Lines.SelectMany(l => l.Bars)
                    .Where(b => runs[b.Run].From <= at && at <= runs[b.Run].To));
                foreach (var line in start)
                {
                    int index = held.FindIndex(place => place[0].Place == line.Bars[0].Place);
                    if (index >= 0) positions.Add(line, Math.Abs(Math.Cos(type.Layout.AngleAt(at, index, held.Count))));
                }
            }
            return positions;
        }

        /// <summary>
        /// A bar's position in mm to the right of the axis. Tracks in a bundle are one largest diameter
        /// apart. A line alone keeps its own <see cref="TrackStep"/> spacing.
        /// </summary>
        private static double BarX(double inside, CageBar bar, double share, int track, double largest)
        {
            double offset = largest > 0 ? track * largest : track * TrackStep * bar.Bar;
            return (inside - bar.Bar) / 2 * share - offset;
        }

        /// <summary>
        /// Join lines sharing a place over a common length in a bundled zone, including links through another line.
        /// Draw each set of runs once, regardless of order but keeping repeated runs. Longest spans come first,
        /// with the core's order breaking ties.
        /// </summary>
        private static List<CageLine[]> Patterns(List<CageLine[]> bundles)
        {
            var patterns = new List<CageLine[]>();
            foreach (var bundle in bundles)
                if (!patterns.Any(pattern => SameRuns(pattern, bundle))) patterns.Add(bundle);
            return patterns.OrderByDescending(group => group.Max(l => l.Bars.Max(b => b.To)) - group.Min(l => l.Bars.Min(b => b.From))).ToList();
        }

        /// <summary>The bar lines, each bundle's together and each single line alone, in the core's order.</summary>
        private static List<CageLine[]> Bundles(PileTypeSchedule type)
        {
            var lines = type.Lines;
            int[] parent = Enumerable.Range(0, lines.Count).ToArray();
            int Root(int i)
            {
                while (parent[i] != i)
                {
                    parent[i] = parent[parent[i]];
                    i = parent[i];
                }
                return i;
            }

            foreach (var zone in PileScenes.LongitudinalZones(type).Where(z => z.BarsPerBundle > 1))
            {
                var parts = lines.SelectMany((line, i) => line.Bars.Select(b => (Line: i, b.Place, From: Math.Max(zone.From, b.From), To: Math.Min(zone.To, b.To))));
                foreach (var place in parts.Where(b => b.To - b.From > Slack).GroupBy(b => b.Place))
                {
                    // In start order a part overlaps the group if it starts before the farthest end so far.
                    int previous = -1;
                    double end = double.NegativeInfinity;
                    foreach (var part in place.OrderBy(b => b.From))
                    {
                        if (part.From < end - Slack) parent[Root(part.Line)] = Root(previous);
                        if (part.To > end) { end = part.To; previous = part.Line; }
                    }
                }
            }

            return Enumerable.Range(0, lines.Count).GroupBy(Root).Select(group => group.Select(i => lines[i]).ToArray()).ToList();
        }

        private static bool SameRuns(CageLine[] one, CageLine[] other)
        {
            if (one.Length != other.Length) return false;
            if (one.Length == 1) return RunAlike(one[0].Bars, other[0].Bars);
            var left = other.ToList();
            foreach (CageLine line in one)
            {
                int match = left.FindIndex(l => RunAlike(line.Bars, l.Bars));
                if (match < 0) return false;
                left.RemoveAt(match);
            }
            return true;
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
        /// The spiral's half turns, stretch by stretch then half turn by half turn, each a half of the true helix
        /// (<see cref="Helix"/>; the owner's decision 1 on #1313, -7905884133: the spiral is drawn as it really is, in the
        /// elevation too, and a straight zigzag is not accepted). A stretch is wound on the circle of
        /// <see cref="PileScenes.SpiralRadius"/>, at its true pitch, from the stretch's start: each turn's
        /// front half runs from the left of the pile to the right while the bar drops half a pitch, solid, and its back half
        /// returns behind it, dashed. A front half is drawn at the bar's width at the scale across (<see cref="SizeUnit.World"/>)
        /// and a back half at <see cref="Helix.BackShare"/> of it, as the spiral's detail draws its helix (s2:406,
        /// <see cref="DetailsScene"/>). The spiral's two ends take their extra turns, flat and close together, and which half
        /// turns are drawn is <see cref="SpiralWinding"/>'s (#1892).
        /// </summary>
        /// <param name="stretches">The type's spiral stretches (<see cref="PileScenes.SpiralStretches"/>).</param>
        /// <param name="type">The pile type's schedule, for the spiral's inside diameter.</param>
        /// <param name="exaggeration">The scene's vertical exaggeration.</param>
        private static List<Primitive> Turns(IReadOnlyList<(BarPlacement Bar, IReadOnlyList<string> Marks)> stretches, PileTypeSchedule type, double exaggeration)
        {
            var turns = new List<Primitive>();
            foreach (BarPlacement stretch in stretches.Select(s => s.Bar))
            {
                var spiral = new EntityRef(PileEntities.Bar, stretch.Mark);
                var solid = new StrokeStyle(PileRoles.Spiral, LineKind.Solid, Metres(stretch.Bar.Bar), SizeUnit.World);
                var dashed = new StrokeStyle(PileRoles.Spiral, LineKind.Dashed, Metres(stretch.Bar.Bar) * Helix.BackShare, SizeUnit.World);
                foreach (SpiralHalf half in Winding(type, stretch, exaggeration))
                    turns.Add(new Polyline(spiral, half.Points.Select(p => new Point2(Metres(p.X), Metres(p.Y))).ToArray(), false, half.Front ? solid : dashed));
            }

            return turns;
        }

        // A stretch's half turns (SpiralWinding), its flat turns as far apart on the drawing as the bar's width makes them.
        private static IReadOnlyList<SpiralHalf> Winding(PileTypeSchedule type, BarPlacement stretch, double exaggeration)
            => SpiralWinding.Of(type, stretch, 1 / exaggeration);

        // On paper a cut's mark ends 4.6 mm from the face and its letter starts at 5.4 mm.
        private const double CutMarkMm = 4.6, CutLetterMm = 5.4;

        /// <summary>
        /// Each cut's two marks at its depth (<see cref="PileSections.Cuts"/>), outside the pile's faces: from 12 to 4 of the
        /// page's pixels outside the left one, then from 4 to 12 outside the right.
        /// </summary>
        /// <param name="pile">What each mark stands for: the type.</param>
        /// <param name="halfWidth">Half the pile's diameter, mm.</param>
        /// <param name="cuts">The type's cuts.</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="paperRatio">The printed scale across, or null on screen.</param>
        private static List<Primitive> CutMarks(EntityRef pile, double halfWidth, IReadOnlyList<SectionCut> cuts, double across, double? paperRatio)
        {
            var marks = new List<Primitive>();
            foreach (SectionCut cut in cuts)
            {
                // On paper the same mark on both sides, from 2 to 4.6 mm out (the owner, 2026-12-29, #3126).
                double near = paperRatio.HasValue ? 2 * paperRatio.Value : 4 * across, far = paperRatio.HasValue ? CutMarkMm * paperRatio.Value : 12 * across;
                marks.Add(Line(pile, -halfWidth - far, cut.At, -halfWidth - near, cut.At, CutMark));
                marks.Add(Line(pile, halfWidth + near, cut.At, halfWidth + far, cut.At, CutMark));
            }

            return marks;
        }

        // Two cuts either side of a change can be closer than a printed letter. Fan their
        // labels out on both faces without changing the depths used to draw the sections.
        private static double[] LetterDepths(IReadOnlyList<SectionCut> cuts, List<double> levels, double pitch, double length)
        {
            var depths = cuts.Select(c => c.At).ToArray();
            for (int first = 0; first < depths.Length; first++)
            {
                int last = first;
                while (last + 1 < depths.Length && depths[last + 1] - depths[last] < pitch) last++;
                if (last == first) continue;
                // Leave room for the depth figures at the zone change between the two cuts.
                int split = (first + last) / 2;
                double middle = (depths[split] + depths[split + 1]) / 2;
                double at = middle - pitch / 2;
                for (int i = split; i >= first; i--, at -= pitch)
                {
                    foreach (double level in levels.AsEnumerable().Reverse())
                        if (Math.Abs(level - at) < pitch) at = level - pitch;
                    depths[i] = at;
                }
                at = middle + pitch / 2;
                for (int i = split + 1; i <= last; i++, at += pitch)
                {
                    foreach (double level in levels)
                        if (Math.Abs(level - at) < pitch) at = level + pitch;
                    depths[i] = at;
                }
                first = last;
            }
            // Preserve reading order even where neighbouring groups expand into each other.
            for (int i = 0; i < depths.Length; i++)
                depths[i] = Math.Max(depths[i], i == 0 ? 0 : depths[i - 1] + pitch);
            for (int i = depths.Length - 1; i >= 0; i--)
                depths[i] = Math.Min(depths[i], i == depths.Length - 1 ? length : depths[i + 1] - pitch);
            return depths;
        }

        /// <summary>
        /// The page's texts, in its order: the levels, each a tick from 14 of the page's pixels outside the pile's left face
        /// to it, with its depth in metres beside the tick; each cut's letter, 15 pixels outside each face; each longitudinal
        /// zone's bars and each spiral stretch's pitch, 30 pixels outside the right face, a spiral's 14 pixels below the
        /// middle of its stretch. Then, on the screen, the title 18 pixels under the cage and the note on the cage's proportion
        /// 34 pixels under it. Each is 11 px, level, and stands for the type. On paper, the zones' bars and pitches are
        /// written as rev 7's callouts in the one label form instead, every ring run among them (<see cref="Callouts"/>;
        /// the coordinator's ruling on #1328, -7958417386), and the elevation's name takes the title's and the note's place
        /// (#1361: the note is the screen's, and rev 7 has neither): «ELEVATION P1 · NTS», 5 mm of paper, centred on the
        /// pile's axis, its line 13 mm of paper under the cage's foot (<see cref="NameUnderFootMm"/>).
        /// </summary>
        /// <param name="pile">What each text stands for: the type.</param>
        /// <param name="type">The pile type's schedule: its cage and its zones.</param>
        /// <param name="drawn">The bars right of the axis, with their drawn x and whether they belong to the first line.</param>
        /// <param name="stretches">The type's spiral stretches (<see cref="PileScenes.SpiralStretches"/>).</param>
        /// <param name="cuts">The type's cuts, read once (<see cref="PileSections.Cuts"/>).</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="exaggeration">The scene's vertical exaggeration (<see cref="Exaggeration"/>, or the caller's).</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        /// <param name="toe">Where the pile's concrete ends, mm down.</param>
        /// <param name="reach">How far from the pile's axis its view's box reaches, mm.</param>
        /// <param name="paperRatio">The scale across the elevation is printed at on paper, as 1:this, or null on the screen.</param>
        /// <param name="nameDown">Whether the pile's diameter (<see cref="Width"/>) or a toe's range on two lines stands under the toe, which moves the elevation's name down.</param>
        /// <param name="refit">Whether the sheet is refitting a narrow stack.</param>
        /// <param name="shown">Notes printed in the end details.</param>
        /// <param name="pane">Include bar marks in the interactive elevation.</param>
        private static List<Primitive> Texts(EntityRef pile, PileTypeSchedule type, IReadOnlyList<(CageBar Bar, double X, bool First)> drawn,
                                             IReadOnlyList<(BarPlacement Bar, IReadOnlyList<string> Marks)> stretches,
                                             IReadOnlyList<SectionCut> cuts, double across, double exaggeration, double tall,
                                             double toe, double reach, double? paperRatio, bool nameDown, bool refit, EndNotes shown, bool pane)
        {
            double halfWidth = type.Row.Diameter / 2, length = type.Row.CageLength;      // mm
            double down = Down(type, tall);                                              // mm: a page pixel, down
            var texts = new List<Primitive>();

            List<double> levels = Levels(type);
            var letters = LetterDepths(cuts, levels, paperRatio.HasValue ? CalloutPitchMm * paperRatio.Value / exaggeration : 11 * down, length);
            if (paperRatio.HasValue)
            {
                // The letters take their places first, clear of the zones' lines, and the chains' words keep out of them.
                double unit = paperRatio.Value / exaggeration;
                double next = (type.Cap == null ? 0 : Soffit(type.Cap)) + 4 * unit;
                for (int i = 0; i < letters.Length; i++)
                {
                    double at = Math.Max(next, letters[i]);
                    foreach (double level in levels)
                        if (Math.Abs(level - at) < ZoneChains.LetterMm * unit) at = level + ZoneChains.LetterMm * unit;
                    letters[i] = at;
                    next = at + CalloutPitchMm * unit;
                }
                // None goes under the cage's foot. Those moved up for it stay off the zones' lines too, nearer to them, for the lines
                // can stand closer than two clear distances there.
                const double clear = 2.5;       // mm: half a printed capital is 1.3
                double last = length - ZoneChains.LetterMm * unit;
                for (int i = letters.Length - 1; i >= 0 && letters[i] > last; i--)
                {
                    foreach (double level in levels.OrderByDescending(l => l))
                        if (Math.Abs(level - last) < clear * unit) last = level - clear * unit;
                    letters[i] = last;
                    last -= CalloutPitchMm * unit;
                }
                // Dense zone lines leave no gaps for section letters. Their white
                // grounds can cover the lines, but must stay clear of level words.
                double first = (type.Cap == null ? 0 : Soffit(type.Cap)) + 4 * unit;
                double bottom = Math.Min(length - 3 * unit, toe - 8 * unit);
                if (CageLevelAt(type, shown, toe, unit) is double cageAt) bottom = Math.Min(bottom, cageAt - 8 * unit);
                if (shown != null && letters.Length > 0 && (letters[0] < first || (letters.Length > 2 || !ToeMarkLevels(type).HasValue) && letters.Last() > bottom))
                {
                    double pitch = CalloutPitchMm * unit;
                    int keep = Math.Max(0, Math.Min(letters.Length, 1 + (int)((bottom - first) / pitch)));
                    if (keep < letters.Length)
                    {
                        cuts = shown.Spread(cuts, keep);
                        Array.Resize(ref letters, keep);
                    }
                    for (int i = 0; i < keep; i++)
                    {
                        letters[i] = Math.Min(bottom - (keep - 1 - i) * pitch, Math.Max(first, cuts[i].At));
                        first = letters[i] + pitch;
                    }
                }
                new ZoneChains(type, paperRatio.Value, unit, toe, reach) { FullFigures = shown?.Narrow == true, Omitted = shown?.Omitted }.Draw(pile, type, texts, letters);
            }
            else
            {
                foreach (double at in levels)
                {
                    texts.Add(Line(pile, -halfWidth - 14 * across, at, -halfWidth, at, Tick));
                    texts.Add(Text(pile, -halfWidth - 17 * across, at, TwoDecimals(at / 1000), LabelAlignment.MiddleRight, false)
                        .WithAnnotation(AnnotationKind.Required, Place(-halfWidth - 14 * across, at)));
                }
            }

            int marksStart = texts.Count;
            for (int i = 0; i < letters.Length; i++)
            {
                SectionCut cut = cuts[i];
                double at = letters[i];
                Primitive leftLeader = null, rightLeader = null;
                if (paperRatio.HasValue)
                {
                    // Beside its mark, the same on both sides, over a zone's line that runs through it. Where the letters had to spread, a line leads to each.
                    double r = paperRatio.Value;
                    double letter = cut.Letter.Length > 1 ? 3 : CutLetterMm;
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (Math.Abs(at - cut.At) > Slack) texts.Add(Line(pile, side * (halfWidth + CutMarkMm * r), cut.At, side * (halfWidth + letter * r), at, Tick));
                        texts.Add(new Label(pile, Place(side * (halfWidth + letter * r), at), cut.Letter, RebarXSheet2.TextMm, SizeUnit.Paper,
                                            side < 0 ? LabelAlignment.MiddleRight : LabelAlignment.MiddleLeft, 0, PileRoles.Annotation, true));
                    }
                    continue;
                }
                if (Math.Abs(at - cut.At) > Slack)
                {
                    leftLeader = Line(pile, -halfWidth - 12 * across, cut.At, -halfWidth - 14 * across, at, Tick);
                    texts.Add(leftLeader);
                    rightLeader = Line(pile, halfWidth + 12 * across, cut.At, halfWidth + 14 * across, at, Tick);
                    texts.Add(rightLeader);
                }
                texts.Add(Text(pile, -halfWidth - 15 * across, at, cut.Letter, LabelAlignment.MiddleRight, false)
                    .WithAnnotation(AnnotationKind.Mark, Place(-halfWidth - 12 * across, cut.At), leftLeader));
                texts.Add(Text(pile, halfWidth + 15 * across, at, cut.Letter, LabelAlignment.MiddleLeft, false)
                    .WithAnnotation(AnnotationKind.Mark, Place(halfWidth + 12 * across, cut.At), rightLeader));
            }

            if (paperRatio.HasValue)
            {
                // A millimetre of paper down is paperRatio / exaggeration of the model's: the sheet draws the scene's y at
                // 1000 × exaggeration / paperRatio mm of paper a metre (RebarXSheet2's Placed).
                var reserved = cuts.Select(c => c.At).Concat(letters).Distinct().ToArray();
                var column = Callouts(type, drawn, stretches, reserved, toe, reach, paperRatio.Value, paperRatio.Value / exaggeration, nameDown, refit, shown);
                if (letters.Length > 26)
                {
                    var marks = texts.Skip(marksStart).OrderBy(p => p is Label).ToArray();
                    texts.RemoveRange(marksStart, marks.Length);
                    texts.AddRange(marks);
                }
                if (shown?.BehindLetters == true || letters.Length > 26) texts.InsertRange(marksStart, column);
                else texts.AddRange(column);
                double depth = Math.Max(toe, length + PileBottom.SteelBelowCage(type)) * exaggeration / paperRatio.Value
                    + NameUnderFootMm + (nameDown ? NameDownMm : 0);
                string title = NameOnSheet(type);
                double shift = 0;
                if (shown != null && depth > shown.MarkDepth)
                {
                    double half = SheetFont.PrintedMm(title) * NameMm / RebarXSheet2.TextMm / 2;
                    shift = Math.Sign(shown.CentreX) * Math.Min(0, Math.Abs(shown.CentreX) - half - CentringMarks.ClearMm - 0.1);
                }
                texts.Add(new Label(pile, Place(shift * paperRatio.Value, depth * paperRatio.Value / exaggeration),
                                    title, NameMm, SizeUnit.Paper, LabelAlignment.BottomCentre, 0,
                                    PileRoles.Annotation));
                return texts;
            }

            if (pane)
            {
                // The pane has no separate strip or schedule. Attach marks to the
                // corresponding elevations, including rings and staggered stock cuts.
                foreach (var zone in PileScenes.LongitudinalZones(type))
                {
                    var marks = type.Lines.SelectMany(l => l.Bars).Where(b => b.Bar == zone.Bar && b.To > zone.From && b.From < zone.To)
                        .Select(b => b.Mark).Distinct().ToArray();
                    if (marks.Length == 0) continue;
                    texts.Add(Text(new EntityRef(PileEntities.Bar, marks[0]), halfWidth + 30 * across, (zone.From + zone.To)/2,
                        BarLabels.Of(marks, BarLabels.Zone(zone,type.ShapeReference), null), LabelAlignment.MiddleLeft, false));
                }
                foreach (var stretch in stretches)
                    texts.Add(Text(new EntityRef(PileEntities.Bar,stretch.Bar.Bar.Mark), halfWidth + 30 * across,
                        (stretch.Bar.From + stretch.Bar.To)/2 + 14*down,
                        BarLabels.Of(stretch.Marks, null, stretch.Bar.Bar.Bar, type.ShapeReference, stretch.Bar.Bar.B, null),
                        LabelAlignment.MiddleLeft,false));
                foreach (var zone in type.RingZones)
                foreach (var run in DetailParts.CageRuns(type,zone).Where(r => !r.Rings[0].Placement.InCap))
                    texts.Add(Text(new EntityRef(PileEntities.Bar,run.Mark), halfWidth + 30 * across,
                        (run.Rings.First().At + run.Rings.Last().At)/2 + 28*down,
                        BarLabels.Of(new[] {run.Mark}, run.Rings.Length, zone.Bar, type.ShapeReference, null, null)
                            + (run.First == null ? "" : " @" + run.First), LabelAlignment.MiddleLeft,false));
            }
            else
            {
                string steel = BarShapes.SteelLetter(type.ShapeReference);     // H in BS 8666:2005 (#669)
                foreach (LongitudinalZoneRow zone in PileScenes.LongitudinalZones(type))
                    texts.Add(Text(pile, halfWidth + 30 * across, (zone.From + zone.To) / 2,
                                   BarLabels.Zone(zone, type.ShapeReference), LabelAlignment.MiddleLeft, paperRatio.HasValue));
                foreach (var (stretch, marks) in stretches)
                    texts.Add(Text(pile, halfWidth + 30 * across, (stretch.From + stretch.To) / 2 + 14 * down,
                                   EndNotes.SpiralName(marks, steel + Number(stretch.Bar.Bar) + "@" + Number(stretch.Bar.B.Value)), LabelAlignment.MiddleLeft, paperRatio.HasValue));
            }

            texts.Add(Text(pile, 0, length + 18 * down, Title(type), LabelAlignment.Centre, false).WithAnnotation(AnnotationKind.Title));
            texts.Add(Text(pile, 0, length + 34 * down,
                           "drawn " + Number(Math.Round(tall, 2)) + "\u00D7 as tall as wide \u00B7 vertical " + TwoDecimals(exaggeration),
                           LabelAlignment.Centre, false).WithAnnotation(AnnotationKind.Note));
            return texts;
        }

        /// <summary>
        /// On paper, the elevation's callouts, rev 7's (s2:564-621) in the one label form (decision 4; <see cref="BarLabels"/>):
        /// each longitudinal mark's «(01) 10 H25», each spiral stretch's «(05, 06) H12 @100», each ring run's
        /// «(09) 10 H20 @2000», and each lap's «LAP 1500 mm (60d)» over «TOP −12.000». Each has a dot on what it names and a
        /// leader out to one column right of the pile, and stands where <see cref="Placed"/> puts it, among the places where the
        /// dot touches what it names alone (<see cref="ClearDots"/>, #1987):
        /// <list type="bullet">
        /// <item>each cage names each longitudinal mark, once for each set of bar lines it stands on together, on its first bar right of the axis, in <see cref="AddBars"/>' order of patterns
        /// and tracks, where the spiral is at the cage's left, clear of the rings and out of the laps. It would stand at the bar's middle on the first line of the longest pattern and 0.3 of the
        /// way down the bar in the others, as step 2 staggers them (s2e:192). Its count is the bar lines holding the mark at that bar's own depths (#1459).
        /// A bar belongs to the last cage starting at or above its top. Where the lowest bars end away from the cage's
        /// bottom, each of their callouts keeps its BOTTOM level even in a full column.</item>
        /// <item>a bundled zone is named once. When its top bundle has different marks, name them and restrict the
        /// dot to the stretch before any main bar starts or ends. Otherwise use the whole zone. Aim for the middle, using
        /// the same clear places as a mark first, after the other callouts and before the cover.</item>
        /// <item>a spiral stretch names its marks and pitch. If another stretch uses any of its marks, it gives each
        /// mark's own count on a separate line, the pitch on the first. Its TOP below the first stretch and any extra turns follow.
        /// Its dot stands on the front half nearest the middle where it crosses the axis clear of rings, or at the end
        /// of a partial half if clear. Without a place for the dot there is no callout.</item>
        /// <item>each run of one ring mark in a zone and cage names its mark, count and gaps between drawn rings, with TOP except for the
        /// highest ring's run where it is level with the first turn. A crowded column gives up the TOPs, then the spiral counts, then keeps the zone's runs by mark alone. The dot stands on the right
        /// end of one of its rings, clear of the spiral's turns, nearest the run's middle or, for a single run, the zone's
        /// middle. A zone that placed no rings has no callout (#1581).</item>
        /// <item>a lap is one of the main bars' (<see cref="MainBarsScene.Laps"/>): two bars of a bar line where they
        /// overlap, a lap where the bar size changes included (#1583), and a line that stops at a zone change and is added again
        /// lower down; each lap once. Its dot is on the right edge of its box, clear as a bar's is, nearest its middle. Its words
        /// are the bars beside the pile's (<see cref="BarLap.Words"/>), then, if only some lines lap, how many of the lines
        /// with a bar in its length lap there. Its TOP is where it starts, as <see cref="Level"/> writes it.</item>
        /// </list>
        /// The cover to the spiral is called out too (#1412), «COVER 75», where the schedule has one: its dot is on the pile's
        /// right face, 750 mm over the cage's foot or at the middle of a shorter cage, or at the nearest depth the other callouts
        /// leave free, and a line runs from it in over the cover.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="drawn">The bars right of the axis, with their drawn x and whether they belong to the first line.</param>
        /// <param name="stretches">The type's spiral stretches (<see cref="PileScenes.SpiralStretches"/>).</param>
        /// <param name="cuts">The type's cuts.</param>
        /// <param name="toe">Where the pile's concrete ends, mm down.</param>
        /// <param name="reach">How far from the pile's axis its view's box reaches, mm.</param>
        /// <param name="across">How many of the model's mm a mm of paper is, across.</param>
        /// <param name="down">How many of the model's mm a mm of paper is, down.</param>
        /// <param name="ringTops">Whether to give the level of the first ring of each cage below the first. Give this up first.</param>
        /// <param name="spiralCounts">Whether to count the bars of stretches sharing a mark. Give this up second.</param>
        /// <param name="cageRings">Whether to split ring marks by cage, as the head and toe details do. Give this up third.</param>
        /// <param name="byCage">Whether to name marks per cage and count partial laps.</param>
        /// <param name="insideTops">Whether to give the start levels of stretches that start inside a cage.</param>
        /// <param name="reduce">Whether a more compact set of callouts can still be tried.</param>
        /// <param name="nameDown">Whether the pile's diameter, or a toe's range on two lines, stands right under the toe.</param>
        /// <param name="refit">Whether the sheet is refitting a narrow stack.</param>
        /// <param name="shown">Notes printed in the end details.</param>
        private static List<Primitive> Callouts(PileTypeSchedule type, IReadOnlyList<(CageBar Bar, double X, bool First)> drawn,
                                                IReadOnlyList<(BarPlacement Bar, IReadOnlyList<string> Marks)> stretches, IReadOnlyList<double> cuts,
                                                double toe, double reach, double across, double down, bool nameDown, bool refit, EndNotes shown,
                                                bool ringTops = true, bool spiralCounts = true, bool cageRings = true,
                                                bool byCage = true, bool insideTops = true, bool reduce = true)
        {
            double inside = type.SpiralInsideDiameter.Value;                                    // mm
            double above = type.Cap != null ? Soffit(type.Cap) : 0;
            var clear = new ClearDots(stretches.SelectMany(s => Winding(type, s.Bar, across / down)).ToList(), type.Rings.Select(ring => ring.At).ToArray(),
                                      MainBarsScene.Laps(type).Select(lap => (lap.From, lap.To)).ToArray(), above + ClearMm * down, down);
            var callouts = new List<Callout>();

            PileCage Cage(CageBar piece) => byCage ? type.Cages.LastOrDefault(c => c.From <= piece.From + Slack) : null;
            // Runs that share a mark (#1459) can stand at different depths. Each is then named, at a place where it stands alone and with its own
            // count. A run with no such place clear is named on its longest stretch beside the same bars, with the count of them all there: a
            // callout never counts more or fewer bars than stand where its dot is. Each bar line is listed with its run, so a run that starts
            // again lower down on the same lines is named again.
            string Holding(Func<CageBar, bool> there) => string.Join(",", type.Lines.Select((line, i) => (Line: i, Bar: line.Bars.FirstOrDefault(there)))
                .Where(l => l.Bar != null).Select(l => l.Line + ":" + l.Bar.Run));
            double lowest = MainBarBottom(type);
            // A piece that ends away from the cage's bottom is named itself, though another of its mark stands over it.
            bool Ends(CageBar piece) => Math.Abs(lowest - type.Row.CageLength) > Slack && Math.Abs(piece.To - lowest) <= Slack;
            (string Lines, bool Ends, (double First, double Last, double X)[] Places) Stand(CageBar piece, double x)
            {
                double[] ends = type.Lines.SelectMany(line => line.Bars).Where(b => b.Mark == piece.Mark).SelectMany(b => new[] { b.From, b.To })
                    .Where(at => at > piece.From + Slack && at < piece.To - Slack).Concat(new[] { piece.From, piece.To }).OrderBy(at => at).ToArray();
                // Off the depth where another run of the mark starts or ends: which bars the dot counts would not be plain there.
                double off = ClearMm * down;
                var whole = ends.Zip(ends.Skip(1), (from, to) => (From: from, To: to, At: (from + to) / 2))
                    .Select(s => (s.From, s.To, s.At, Lines: Holding(b => b.Mark == piece.Mark && b.From < s.At && s.At < b.To))).ToList();
                var depths = whole.Select(s => (From: s.From == piece.From ? s.From : s.From + off, To: s.To == piece.To ? s.To : s.To - off, s.At, s.Lines))
                    .Where(s => s.To - s.From > Slack).ToList();
                string own = Holding(b => b.Mark == piece.Mark && Math.Abs(b.From - piece.From) <= Slack && Math.Abs(b.To - piece.To) <= Slack);
                var alone = clear.OnBar(piece.From, piece.To, x, lap: false).SelectMany(p => depths.Where(s => s.Lines == own)
                    .Select(s => (First: Math.Max(p.First, s.From), Last: Math.Min(p.Last, s.To), p.X))).Where(p => p.First <= p.Last).ToArray();
                if (alone.Length > 0) return (own, Ends(piece), alone);
                var shared = (depths.Count > 0 ? depths : whole).OrderByDescending(s => s.To - s.From).First();
                return (shared.Lines, type.Lines.SelectMany(line => line.Bars).Any(b => b.Mark == piece.Mark && b.From < shared.At && shared.At < b.To && Ends(b)),
                        depths.Count > 0 ? clear.OnBar(shared.From, shared.To, x, lap: false) : new[] { (shared.At, shared.At, x) });
            }

            // A depth below cut-off can overrun even when the leader fits.
            // Use the sheet's fallback if the range fits. If neither fits on
            // one line, keep the requested wording and reserve a second row.
            double room = (shown?.RightMm ?? reach / across) - type.Row.Diameter / (2 * across) - CutBandMm - CalloutTextInMm;
            string[] BarLevel(string prefix, double depth)
            {
                string words = prefix + Level(type, depth);
                if (!Way(type).HasValue || SheetFont.PrintedMm(words) <= room) return new[] { words };
                // Keep a bar bottom on one line above the toe when a range
                // can do so. A TOP can use a second row beside its run.
                if (prefix == "BOTTOM " && Way(type) == VaryingLevels.CutOffAndToe &&
                    SheetFont.PrintedMm(prefix + Level(type.WithLevels(VaryingLevels.HighestToLowest), depth)) <= room)
                    throw RebarXSheet2.NoFit("The bar level extends past the elevation.");
                var lines = LevelLines(type, depth);
                lines[0] = prefix + lines[0];
                return lines;
            }

            var named = new HashSet<(string Mark, PileCage Cage, bool Ends, string Lines)>();
            foreach (var (bar, x, first) in drawn)
            {
                if (!type.Bars.Any(b => b.Role == BarRole.Longitudinal && b.Mark == bar.Mark)) continue;
                var stand = Stand(bar, x);
                if (!named.Add((bar.Mark, Cage(bar), stand.Ends, stand.Lines))) continue;
                string name = BarLabels.Of(new[] { bar.Mark }, stand.Lines.Split(',').Length, bar.Bar, type.ShapeReference, null, null);
                callouts.Add(new Callout(new EntityRef(PileEntities.Bar, bar.Mark),
                                         stand.Ends ? new[] { name }.Concat(BarLevel("BOTTOM ", lowest)).ToArray() : new[] { name },
                                         stand.Places, first ? (bar.From + bar.To) / 2 : bar.From + 0.3 * (bar.To - bar.From)));
            }

            double firstFrom = stretches.Count == 0 ? 0 : stretches.Min(s => s.Bar.From);
            foreach ((BarPlacement stretch, IReadOnlyList<string> spiralMarks) in stretches)
            {
                SpiralHalf[] front = Winding(type, stretch, across / down).Where(half => half.Front).ToArray();
                // It names the pitch, so it points at a turn that has it, where the stretch holds one.
                (double First, double Last, double X)[] places = clear.OnSpiral(front.Any(half => half.AtPitch) ? front.Where(half => half.AtPitch).ToArray() : front);
                if (places.Length == 0) continue;
                var words = new List<string>();
                if (spiralCounts && stretches.Any(other => other.Bar != stretch && other.Marks.Any(spiralMarks.Contains)))
                {
                    var own = type.Placements.Where(p => p.Table == stretch.Table && p.Row == stretch.Row && Math.Abs(p.From - stretch.From) <= Slack);
                    // A last bar cut at the stock length has the stock bars' mark, and counts with them.
                    foreach (var mark in own.GroupBy(p => p.Mark))
                        words.Add(BarLabels.Of(new[] { mark.Key }, mark.Sum(p => p.PerPile), stretch.Bar.Bar, type.ShapeReference,
                                              words.Count == 0 ? stretch.Bar.B : null, null));
                }
                else words.Add(BarLabels.Of(spiralMarks, null, stretch.Bar.Bar, type.ShapeReference, stretch.Bar.B.Value, null));
                if (stretch.From > firstFrom + Slack && (insideTops || type.Cages.Take(type.Cages.Count - 1).Any(cage => Math.Abs(cage.To - stretch.From) <= Slack)))
                    words.AddRange(BarLevel("TOP ", stretch.From));
                string extra = SpiralWinding.Words(type, stretch, shown);
                words.AddRange(SpiralWinding.Lines(extra, RebarXSheet2.CalloutRoomMm));
                callouts.Add(new Callout(new EntityRef(PileEntities.Bar, stretch.Mark), words.ToArray(), places, (stretch.From + stretch.To) / 2)
                    { Tie = (spiralMarks, stretch.From, stretch.To) });
            }

            bool hasLastGap = false;
            double highestRing = type.Rings.Where(r => !r.Placement.InCap).Select(r => r.At).DefaultIfEmpty().Min();
            // The head's detail gives the level of the first turn. A first ring that is not level with it, as where a ring is left out at the
            // cage's end (#298), has its level nowhere else, so its TOP stays in a crowded column too.
            double firstTurn = stretches.Where(s => !s.Bar.InCap).Select(s => s.Bar.From).DefaultIfEmpty(highestRing).Min();
            bool ownLevel = Math.Abs(highestRing - firstTurn) > Slack;
            foreach (RingZoneRow zone in type.RingZones)
            {
                var runs = (cageRings ? DetailParts.CageRuns(type, zone) : DetailParts.RingRuns(DetailParts.RingZone(type, zone).Rings.Where(r => !r.Placement.InCap), zone.Spacing))
                    .Where(run => !run.Rings[0].Placement.InCap).ToArray();
                foreach (var (mark, rings, firstGap, lastGap) in runs)
                {
                    hasLastGap |= lastGap != null;
                    string label = BarLabels.Of(new[] { mark }, rings.Length, zone.Bar, type.ShapeReference, null, null) + (firstGap == null ? "" : " @" + firstGap);
                    var words = new List<string> { label };
                    if (lastGap != null && shown?.Gaps.Contains((rings.Last(), lastGap)) != true) words = new List<string> { label + ",", "LAST " + lastGap };
                    if (rings[0].At > highestRing ? cageRings && ringTops : ownLevel) words.AddRange(BarLevel("TOP ", rings[0].At));
                    double middle = runs.Length == 1 ? (zone.From + zone.To) / 2 : (rings[0].At + rings[rings.Length - 1].At) / 2;
                    callouts.Add(new Callout(new EntityRef(PileEntities.Bar, mark), words.ToArray(), clear.OnRings(rings), middle) { Axis = clear.AtAxis(rings), Tie = (new[] { mark }, zone.From, zone.To) });
                }
            }

            // Each lap of the main bars (MainBarsScene.Laps), once for where it runs and its size: two runs can lap at one place.
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var laps = new HashSet<(double From, double To, string Words)>();
            foreach (BarLap lap in MainBarsScene.Laps(type))
            {
                if (!laps.Add((lap.From, lap.To, lap.Words))) continue;
                double middle = (lap.From + lap.To) / 2;
                var words = new List<string> { lap.Words };
                if (byCage)
                {
                    int lapping = type.Lines.Count(line => line.Laps.Any(l => Math.Abs(l.From - lap.From) <= Slack && Math.Abs(l.To - lap.To) <= Slack));
                    // A bar that stops anywhere inside the lap stands there too.
                    int total = type.Lines.Count(line => line.Bars.Any(b => b.From < lap.To - Slack && b.To > lap.From + Slack));
                    if (lapping != total) words.Add(lapping + " OF " + total + " BARS");
                }
                words.AddRange(BarLevel("TOP ", lap.From));
                // A cage is lifted in one piece: a lap that ends one is where it is joined to the next on site (#1222).
                // Cut from the bottom, the upper bars' feet there can stand at two levels, and the lower bars start at one.
                if (type.Cages.Take(type.Cages.Count - 1).Any(cage => Math.Abs(cage.To - lap.To) < Slack)
                    || type.Cages.Skip(1).Any(cage => Math.Abs(cage.From - lap.From) < Slack)) words.Add("CAGE JOINT");
                callouts.Add(new Callout(pile, words.ToArray(),
                                         clear.OnBar(lap.From, lap.To, inside / 2, lap: true), middle));
            }

            // What is left below a cage that is not broken there, at its own middle, or higher where its last line would else hang under
            // the toe, into the toe detail's name (#1411); the callouts over it keep a line's pitch from it.
            double foot = type.Row.CageLength;
            string[] bottom = PileBottom.Words(type, (reach - type.Row.Diameter / 2) / across - CutBandMm - CalloutTextInMm);
            if (shown?.BottomCover != null && bottom?.First() == "BOTTOM COVER " + shown.BottomCover) bottom = null;
            // The toe's level stands over its line, right of the pile: the last line keeps clear of it.
            var toeLevels = ToeMarkLevels(type);
            double limit = toeLevels.HasValue
                ? toe - (8.5 + (toeLevels.Value.High != toeLevels.Value.Low ? 7 : 0)) * down
                : toe + (nameDown ? OverDiameterMm : OverLeaderMm) * down;
            if (CageLevelAt(type, shown, toe, down) is double cageLevel)
                limit = Math.Min(limit, cageLevel - (8.5 + 7 * (LevelLines(type, foot).Length - 1)) * down);
            foot = Math.Min(foot, limit);
            if (bottom != null)
            {
                double middle = (type.Row.CageLength + toe) / 2;
                double first = Math.Min(middle, limit - (bottom.Length - 1) * CalloutPitchMm * down);
                callouts.Add(new Callout(pile, bottom, new[] { (middle, middle, type.Row.Diameter / 2) }, first));
                foot = Math.Min(foot, first - CalloutPitchMm * down);
            }

            if (type.Cover > 0 && shown?.SideCover != DetailParts.Length(type.Cover))
            {
                double face = type.Row.Diameter / 2, length = type.Row.CageLength;      // mm
                callouts.Add(new Callout(pile, new[] { "COVER " + DetailParts.Length(type.Cover) }, new[] { (0.0, length, face) },
                                         Math.Max(length - CoverOverFoot, length / 2), face - type.Cover));
            }

            // Only where the column would run into what stands under the toe, the diameter, the toe detail's leader or the elevation's name, do its
            // callouts leave one another room over the foot: that can slope a leader that would run level (the review of #1874).
            double bottomLimit = limit;
            // After the usual reductions, check the shaft note above the break's midpoint, including a second line.
            if (!reduce && PileBottom.Broken(type))
            {
                double top = PileBottom.Texts(pile, type, toe, reach, across, down).OfType<Label>()
                    .Where(l => l.Alignment == LabelAlignment.BottomCentre).Select(l => -1000 * l.Anchor.Y).DefaultIfEmpty((type.Row.CageLength + toe) / 2).Min();
                bottomLimit = top - 2 * CalloutMm * down;
            }
            bool tight = false, dense = false, byPlace = false, compact = false;
            List<Primitive> Ordered(bool nearest)
                => Placed(callouts, type.Row.Diameter / 2, cuts, above, type.Row.CageLength, foot, bottomLimit, across, down, tight, dense, nearest, compact);
            List<Primitive> Column()
            {
                // Choose the order with fewer sloping leaders before adding any bundle names.
                int Sloped(List<Primitive> placed) => placed.OfType<Polyline>().Count(line => line.Points.Count > 2);
                List<Primitive> asked = Ordered(false), nearest = Ordered(true);
                byPlace = Sloped(nearest) < Sloped(asked);
                return byPlace ? nearest : asked;
            }

            List<Primitive> column = Column();
            bool PastToe() => column.OfType<Label>().Any(line => -line.Anchor.Y * 1000 > bottomLimit + Slack);
            if (PastToe())
            {
                tight = true;
                column = Column();
            }
            // Keep LAST on its own line. If there is no room for the cover, reserve
            // its row alongside the rings and reduce the pitch without shrinking the text.
            if (hasLastGap && PastToe())
            {
                dense = true;
                column = Column();
            }
            bool PastFoot() => column.OfType<Label>().Count(l => -l.Anchor.Y * 1000 > type.Row.CageLength + Slack) > (bottom?.Length ?? 0);
            // Lose ring levels first, then spiral counts, then the ring counts also given in the head and toe details.
            List<Primitive> FewerLines() => Callouts(type, drawn, stretches, cuts, toe, reach, across, down, nameDown, refit, shown,
                                                   ringTops: false, spiralCounts: ringTops, cageRings: spiralCounts);
            if (cageRings && PastFoot()) return FewerLines();

            // Give up per-cage names and lap counts, then starts inside a cage. Keep every joint's TOP and any turns missing from the ends.
            if (reduce && PastFoot())
                return Callouts(type, drawn, stretches, cuts, toe, reach, across, down, nameDown, refit, shown,
                                ringTops: false, spiralCounts: false, cageRings: false, byCage: false, insideTops: byCage, reduce: insideTops);

            // Only if the finished column still overruns, share the remaining space between all its lines.
            if (dense && PastToe())
            {
                compact = true;
                column = Column();
            }

            // Where repeated tie callouts exhaust the column, keep one
            // identical label per cage. The steel itself remains complete.
            if (PastToe() && shown != null)
            {
                var seen = new HashSet<(int, string)>();
                int removed = callouts.RemoveAll(c =>
                {
                    if (!c.Tie.HasValue || seen.Add((DetailItem.CageAt(type, c.Preferred), string.Join("\n", c.Lines)))) return false;
                    shown.Repeated.Add(c.Tie.Value);
                    return true;
                });
                if (removed > 0) column = Column();
            }

            // Keep the column's order and pitch even if a short zone has to put its name below the column.
            int before = callouts.Count;
            foreach (var zone in PileScenes.LongitudinalZones(type).Where(z => z.BarsPerBundle > 1))
            {
                string name = BarLabels.Zone(zone, type.ShapeReference);
                string marks = SectionScene.BundleMarks(type, zone.From + 1, zone);
                double end = zone.To;
                if (marks != null)
                {
                    name += " \u00B7 " + marks;
                    end = type.Lines.SelectMany(l => l.Bars).SelectMany(b => new[] { b.From, b.To })
                              .Where(at => at > zone.From && at < zone.To).DefaultIfEmpty(zone.To).Min();
                }
                // A bar of the other size laps into the zone too, and the name is not its own.
                var bars = drawn.Where(b => b.Bar.Bar == zone.Bar).Select(b => (First: Math.Max(b.Bar.From, zone.From), Last: Math.Min(b.Bar.To, end), b.X))
                                .Where(b => b.Last - b.First > Slack).ToArray();
                if (bars.Length == 0) continue;
                // As in #2070 cases A and C, look for a clear dot on the first drawn bar.
                // If the column has no room there, any bar inside this zone can take the name.
                var first = bars[0];
                var places = clear.OnBar(first.First, first.Last, first.X, lap: false);
                callouts.Add(new Callout(pile, new[] { name }, places, (zone.From + end) / 2, bundle: bars));
            }
            if (callouts.Count != before)
            {
                column = Ordered(byPlace);
                if (cageRings && PastFoot()) return FewerLines();
            }

            // A late bundle can reverse the order of the dots and cross an earlier leader.
            var dots = column.Zip(column.Skip(1), (dot, line) => dot is Marker ? line as Polyline : null)
                .Where(line => line != null).OrderByDescending(line => line.Points.Last().Y)
                .Select(line => line.Points[0].Y).ToArray();
            if (refit || shown != null && callouts.Count != before && (PastToe() || !dots.SequenceEqual(dots.OrderByDescending(y => y))))
                column = Placed(InDotOrder(callouts, down).ToList(), type.Row.Diameter / 2, cuts, above, type.Row.CageLength,
                                foot, bottomLimit, across, down, tight: true, dense: true, byPlace: true, compact: true, ordered: true);
            // When every possible row is reserved by a cut, route leaders
            // behind the opaque section letters and reserve the toe as usual.
            if (shown != null && PastToe())
            {
                shown.BehindLetters = true;
                return Placed(InDotOrder(callouts, down).ToList(), type.Row.Diameter / 2, Array.Empty<double>(), above, type.Row.CageLength,
                              foot, bottomLimit, across, down, tight: true, dense: true, byPlace: true, compact: true, ordered: true, extraMm: 4);
            }
            return column;
        }

        // Reserve all the names, including bundles and cover. Choose the most constrained dots
        // first, then keep their order all the way from the face to the column.
        private static IEnumerable<Callout> InDotOrder(List<Callout> callouts, double down)
        {
            var taken = new List<double>();
            var fixedDots = new List<Callout>();
            foreach (var c in callouts.OrderBy(c => c.Places.Max(p => p.Last) - c.Places.Min(p => p.First)))
            {
                double gap = DotMm * down;
                var choices = c.Places.Concat(c.Bundle ?? Array.Empty<(double First, double Last, double X)>())
                    .SelectMany(p => new[] { c.Preferred, p.First, p.Last }.Concat(p.First == p.Last ? Array.Empty<double>()
                        : taken.SelectMany(at => new[] { at - gap, at + gap }))
                        .Select(at => (At: Math.Max(p.First, Math.Min(at, p.Last)), p.X)));
                var dot = choices.OrderByDescending(p => taken.All(at => Math.Abs(at - p.At) >= gap - Slack))
                                 .ThenBy(p => Math.Abs(p.At - c.Preferred)).First();
                taken.Add(dot.At);
                fixedDots.Add(new Callout(c.Entity, c.Lines, new[] { (dot.At, dot.At, dot.X) }, dot.At, c.Inner));
            }
            // When two runs have only the same level available, one leader passes through
            // their dots to their consecutive lines. Each line keeps its own bar reference.
            foreach (var level in fixedDots.GroupBy(c => c.Preferred))
            {
                var group = level.OrderBy(c => c.Places[0].X).ToArray();
                var first = group[0];
                yield return group.Length == 1 ? first : new Callout(first.Entity, group.SelectMany(c => c.Lines).ToArray(),
                    first.Places, first.Preferred) { Joined = group };
            }
        }

        /// <summary>
        /// The callouts' primitives, the callouts placed in one column right of the pile in the order of the depths they would
        /// stand at. Each stands where its leader runs level, at the place for its dot nearest the depth it would stand at, as
        /// rev 7 moves them (s2:567-596): each of its lines at least <see cref="ClearMm"/> of paper from every cut's level, its
        /// first line a line's pitch under the last line of the callout before it and <see cref="ClearMm"/> under the line
        /// above the column, and its last line no lower than the cage's foot. Where no place lets its leader run level, its
        /// text stands at the nearest depth that keeps the rest, the foot aside, and its leader slopes from the place for its
        /// dot nearest that depth to <see cref="CalloutBendInMm"/> into the band, then runs level, as step 2 draws a leader
        /// (s2e:421). A callout is its dot (<see cref="MarkerKind.Dot"/>), its leader and its lines, in that order.
        /// </summary>
        /// <param name="callouts">The callouts.</param>
        /// <param name="face">The pile's right face, mm from the axis.</param>
        /// <param name="cuts">The type's cuts.</param>
        /// <param name="above">The line above the column, mm down: the cap's soffit, or the cage's top.</param>
        /// <param name="length">The cage's length, mm: what is called out below it takes none of the column's room.</param>
        /// <param name="foot">The lowest a callout's last line may stand, mm down: the cage's foot, or over what is called out below it.</param>
        /// <param name="bottomLimit">The lowest the bottom cover text can stand above the toe detail leader and diameter, mm down.</param>
        /// <param name="across">How many of the model's mm a mm of paper is, across.</param>
        /// <param name="down">How many of the model's mm a mm of paper is, down.</param>
        /// <param name="tight">Whether each callout leaves the ones after it their room over the foot.</param>
        /// <param name="dense">Reserve a row for the cover and use a shorter pitch for crowded ring zones.</param>
        /// <param name="byPlace">Whether the callouts are placed in the order of their dots' places nearest the depths they would stand at.</param>
        /// <param name="compact">Whether to allow half a leader width between lines as a last resort.</param>
        /// <param name="ordered">Route the slopes between two common verticals in dot order.</param>
        /// <param name="extraMm">Extra room for the letters when their column is full.</param>
        private static List<Primitive> Placed(IEnumerable<Callout> callouts, double face, IReadOnlyList<double> cuts, double above,
                                              double length, double foot, double bottomLimit, double across, double down, bool tight, bool dense, bool byPlace, bool compact,
                                              bool ordered = false, double extraMm = 0)
        {
            double pitch = (dense && !ordered ? 1.2 * CalloutMm : CalloutPitchMm) * down, clear = ClearMm * down;                     // mm down
            double bend = face + (CutBandMm + CalloutBendInMm) * across, text = face + (CutBandMm + CalloutTextInMm + extraMm) * across;
            double leaderEnd = text - LeaderShortMm * across;                                                                // mm across
            var leader = new StrokeStyle(PileRoles.Annotation, LineKind.Solid, LeaderMm, SizeUnit.Paper);
            var primitives = new List<Primitive>();
            double low = above + clear;          // mm: the highest a callout's first line may stand, under the one before it
            // Where the texts and the sloped leaders of the callouts already placed run, from a first text's middle to a last's.
            var taken = new List<(double From, double To)>();
            // A dense column must reserve the cover's row as before, even when a bundle will take first choice of free space.
            var column = callouts.Where(c => c.Bundle == null && (dense || !c.Inner.HasValue))
                // A bottom-cover dot below the cage must follow the last ring even
                // when its text has to move up to clear the toe level.
                .OrderBy(c => c.Places[0].First > length).ThenBy(c => byPlace ? c.Nearest : c.Preferred).ThenBy(c => c.Preferred).ToList();
            var floating = callouts.Where(c => c.Bundle != null).OrderBy(c => c.Preferred).ToList();
            if (!dense || floating.Count > 0) floating.AddRange(callouts.Where(c => c.Inner.HasValue));
            // Where a callout's first line would bring one of its lines to a cut's very distance, and whether all are clear there.
            double[] Edges(int lines) => cuts.SelectMany(cut => Enumerable.Range(0, lines)
                                             .SelectMany(i => new[] { cut - i * pitch - clear, cut - i * pitch + clear })).ToArray();
            bool IsClear(double at, int lines) => cuts.All(cut => Enumerable.Range(0, lines).All(i => Math.Abs(at + i * pitch - cut) >= clear - Slack));
            // The lowest each callout's first line may stand for it and those after it to end over the foot, from the last one up.
            var latest = new Dictionary<Callout, double>();
            // The bottom cover can start below the cage. A cut letter may force it up, so reserve
            // its actual lines before fitting the callouts above it.
            bool Reserve()
            {
                double under = bottomLimit;
                for (int i = column.Count - 1; i >= 0; i--)
                {
                    Callout callout = column[i];
                    int lines = callout.Lines.Length;
                    double last = (callout.Preferred > length ? under : Math.Min(under, foot)) - (lines - 1) * pitch;
                    latest[callout] = new[] { last }.Concat(Edges(lines)).Where(at => at <= last && IsClear(at, lines)).DefaultIfEmpty(last).Max();
                    under = latest[callout] - pitch;
                }
                return under + pitch >= low - Slack;
            }

            if (tight && !Reserve() && dense)
            {
                // A deeper cap shortens the cage on paper. Fit the pitch to the room above the toe,
                // including the cut letters, without changing the font or dropping a LAST line.
                // Normally keep a leader's width between the full text heights.
                double lower = (CalloutMm + (compact ? LeaderMm / 2 : LeaderMm)) * down, upper = pitch;
                while (upper - lower > 0.01 * down)
                {
                    pitch = (lower + upper) / 2;
                    if (Reserve()) lower = pitch;
                    else upper = pitch;
                }
                pitch = lower;
                // A long series of cage joints can exhaust the column. Keep the
                // full capital height between centres before giving up any more rows.
                if (!Reserve())
                {
                    clear = (CalloutMm + LeaderMm) * down;
                    Reserve();
                }
            }
            for (int row = 0; row < column.Count + floating.Count; row++)
            {
                bool free = row >= column.Count;
                Callout callout = free ? floating[row - column.Count] : column[row];
                int lines = callout.Lines.Length;
                double span = (lines - 1) * pitch, preferred = callout.Preferred;
                double[] edges = Edges(lines);
                bool Clear(double at) => IsClear(at, lines);
                // Under the callouts before it all the same, where the column has no room for all of them.
                double limit = !free && latest.TryGetValue(callout, out double lowest) ? Math.Max(lowest, low) : double.PositiveInfinity;

                (double At, double X)? level = null;
                foreach ((double first, double last, double x) in callout.Places)
                {
                    double top = Math.Max(first, low), bottom = Math.Min(Math.Min(last, Math.Max(foot, callout.Preferred) - span), limit);
                    if (top > bottom + Slack) continue;
                    foreach (double at in new[] { Math.Min(Math.Max(preferred, top), bottom), top, bottom }.Concat(edges.Where(e => e >= top && e <= bottom)))
                    {
                        if (Clear(at) && (level == null || Math.Abs(at - preferred) < Math.Abs(level.Value.At - preferred))) level = (at, x);
                    }
                }

                double textAt, dotAt, dotX;
                double? along = null;       // the end of the ring its leader runs along first
                if (free)
                {
                    // A free interval can start or end at a cut, a neighbouring callout or a bar end.
                    var candidates = new[] { preferred, above + clear, foot }.Concat(edges)
                        .Concat(taken.SelectMany(t => new[] { t.From - pitch, t.To + pitch })).ToArray();
                    (double At, double X)? Free((double First, double Last, double X)[] places)
                    {
                        (double At, double X)? best = null;
                        foreach (var place in places)
                        {
                            // Most narrowed places are a single turn. Only an interval needs the column's edges.
                            void Try(double at)
                            {
                                if (at < place.First - Slack || at > place.Last + Slack || at < above + clear - Slack || at > foot + Slack) return;
                                if (best.HasValue && Math.Abs(at - preferred) >= Math.Abs(best.Value.At - preferred)) return;
                                if (Clear(at) && taken.All(t => at <= t.From - pitch + Slack || at >= t.To + pitch - Slack)) best = (at, place.X);
                            }
                            if (place.First != place.Last)
                                foreach (double at in candidates) Try(at);
                            Try(place.First);
                            if (place.First != place.Last) Try(place.Last);
                        }
                        return best;
                    }
                    level = Free(callout.Places) ?? (callout.Bundle == null ? null : Free(callout.Bundle)) ?? level;
                }
                if (level.HasValue)
                {
                    textAt = dotAt = level.Value.At;
                    dotX = level.Value.X;
                }
                else
                {
                    textAt = new[] { Math.Max(Math.Min(preferred, limit), low), low }.Concat(edges.Where(e => e >= low)).Where(Clear)
                                 .OrderBy(at => at > limit + Slack).ThenBy(at => Math.Abs(at - preferred)).DefaultIfEmpty(Math.Max(preferred, low)).First();
                    double wanted = textAt;
                    (dotAt, dotX) = callout.Places.Select(place => (At: Math.Min(Math.Max(wanted, place.First), place.Last), place.X))
                                                   .OrderBy(place => Math.Abs(place.At - wanted)).First();
                    // Rather than far down the main bars, to a ring near its words at the axis, the clearest of those there: level
                    // where the words can stand at it, or along the ring to its end and then to them.
                    double Off(double at) => Math.Abs(at - wanted);
                    if (callout.Axis != null && callout.Axis.Count() > 3 && Off(dotAt) > RingAwayMm * down)
                    {
                        double nearest = callout.Axis.Min(ring => Off(ring.At)), far = Off(dotAt);
                        bool Level(double at) => at >= low - Slack && at <= limit + Slack && Clear(at);
                        // A name already placed between its words and the ring has its leader crossed; one still to come at the place
                        // nearest its own depth may yet stand clear of it.
                        int Crossed(double at)
                        {
                            double high = Math.Min(at, wanted) + Slack, deep = Math.Max(at, wanted) - Slack;
                            return taken.Any(t => t.To > high && t.From < deep) ? 2 : column.Skip(row + 1).Any(c => c.Nearest > high && c.Nearest < deep) ? 1 : 0;
                        }
                        var near = callout.Axis.Where(ring => Off(ring.At) < far - Slack && Off(ring.At) <= nearest + RingAwayMm * down)
                                          .OrderByDescending(ring => ring.Room >= ClearDots.TurnMm * down - Slack).ThenByDescending(ring => Level(ring.At)).ThenBy(ring => Crossed(ring.At)).ThenByDescending(ring => Math.Round(ring.Room, 6)).ThenBy(ring => Off(ring.At)).ToArray();
                        if (near.Length > 0)
                        {
                            (dotAt, dotX, along) = (near[0].At, 0, near[0].End);
                            if (Level(dotAt)) textAt = dotAt;
                        }
                    }
                }

                low = Math.Max(low, textAt + span + pitch);
                // The cover's reserved row has kept the other labels in place. Draw the cover only after the names.
                if (!free && callout.Inner.HasValue && floating.Count > 0) continue;

                // If the slope would pass a section letter, finish the slope between the face
                // and the letter. Its level leg is already clear of every letter and cut.
                double elbow = bend;
                double letterX = face + CutLetterMm * across;
                if (ordered) elbow = Math.Min(bend, letterX - LeaderMm * across);
                else if (dotAt != textAt && letterX < bend && dotX < bend)
                {
                    double from = along ?? dotX;        // where its slope starts
                    double AtX(double x) => dotAt + (textAt - dotAt) * (x - from) / (bend - from);
                    double start = AtX(Math.Max(from, letterX)), end = AtX(Math.Min(bend, letterX + CalloutMm * across));
                    double margin = (CalloutMm * (1 + Label.DescentPerEm / Label.CapHeightPerEm) / 2 + LeaderMm) * down;
                    if (cuts.Any(cut => cut >= Math.Min(start, end) - margin && cut <= Math.Max(start, end) + margin))
                        elbow = face + Math.Min(CalloutBendInMm * across, 10 * face / PageWidth);
                }
                primitives.Add(new Marker(callout.Entity, Place(dotX, dotAt), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation));
                primitives.Add(new Polyline(callout.Entity, dotAt == textAt
                                                ? new[] { Place(dotX, dotAt), Place(leaderEnd, textAt) }
                                                : ordered ? new[] { Place(dotX, dotAt), Place(face, dotAt), Place(elbow, textAt), Place(leaderEnd, textAt) }
                                                          : along.HasValue ? new[] { Place(dotX, dotAt), Place(along.Value, dotAt), Place(elbow, textAt), Place(leaderEnd, textAt) }
                                                                           : new[] { Place(dotX, dotAt), Place(elbow, textAt), Place(leaderEnd, textAt) }, false, leader));
                int line = 0;
                foreach (var member in callout.Joined ?? new[] { callout })
                {
                    if (callout.Joined != null && member.Inner.HasValue)
                        primitives.Add(new Polyline(member.Entity, new[] { Place(member.Inner.Value, dotAt), Place(member.Places[0].X, dotAt) }, false, leader));
                    if (callout.Joined != null && member.Places[0].X > dotX)
                        primitives.Add(new Marker(member.Entity, Place(member.Places[0].X, dotAt), MarkerKind.Dot, DotMm, SizeUnit.Paper, PileRoles.Annotation));
                    foreach (string words in member.Lines)
                        primitives.Add(new Label(member.Entity, Place(text, textAt + line++ * pitch), words, CalloutMm, SizeUnit.Paper,
                                                 LabelAlignment.MiddleLeft, 0, PileRoles.Annotation));
                }
                if (callout.Inner.HasValue)
                    primitives.Add(new Polyline(callout.Entity, new[] { Place(callout.Inner.Value, dotAt), Place(dotX, dotAt) }, false, leader));
                taken.Add((Math.Min(textAt, dotAt), Math.Max(textAt + span, dotAt)));
            }

            return primitives;
        }

        /// <summary>
        /// A callout before it is placed (<see cref="Callouts"/>): what it stands for, its lines, the places its dot may stand,
        /// each a stretch of depths from its first to its last at one x, mm (a stretch of one depth where they are the same),
        /// the depth it would stand at, mm down, and the x a line runs to from its dot, or null for none.
        /// </summary>
        private sealed class Callout
        {
            internal Callout(EntityRef entity, string[] lines, (double First, double Last, double X)[] places, double preferred, double? inner = null,
                             (double First, double Last, double X)[] bundle = null)
            {
                Entity = entity;
                Lines = lines;
                Places = places;
                Preferred = preferred;
                Inner = inner;
                Bundle = bundle;
            }

            internal EntityRef Entity { get; }

            internal string[] Lines { get; }

            internal (double First, double Last, double X)[] Places { get; }

            internal double Preferred { get; }

            internal (IReadOnlyList<string> Marks, double From, double To)? Tie { get; set; }

            internal Callout[] Joined { get; set; }

            /// <summary>For a ring's name, the rings its dot may stand on at the axis where those of its places are far.</summary>
            internal (double At, double End, double Room)[] Axis { get; set; }

            /// <summary>The depth of its places nearest the one it would stand at.</summary>
            internal double Nearest => Places.Select(p => Math.Min(Math.Max(Preferred, p.First), p.Last)).OrderBy(at => Math.Abs(at - Preferred)).First();

            internal double? Inner { get; }

            /// <summary>For a bundle name, its bars inside the zone before the search for clear dots.</summary>
            internal (double First, double Last, double X)[] Bundle { get; }
        }

        // How near the farthest a depth counts as one, mm of paper (#1987).
        private const double NearMm = 0.02;

        /// <summary>
        /// Where a spiral's dot may stand: where one of its front half turns crosses the pile's axis, clear of the rings, or
        /// farthest from them.
        /// </summary>
        /// <param name="front">The front half turns it may stand on.</param>
        /// <param name="rings">Every ring's depth, in order down.</param>
        /// <param name="down">How many of the model's mm a mm of paper is, down.</param>
        internal static (double First, double Last, double X)[] SpiralDots(SpiralHalf[] front, double[] rings, double down)
        {
            // The last of a stretch can be part of a half turn, which ends short of the right (Helix.LastPart): its middle is not on the axis.
            double[] at = front.Where(half => half.Points.Last().X >= -half.Points[0].X - Slack).Select(half => (half.From + half.To) / 2).ToArray();
            return at.Length == 0 ? front.Where(half => Off(half.To, rings) >= ClearMm * down - Slack)
                                       .Select(half => (half.To, half.To, half.Points.Last().X)).ToArray()
                                  : FarEnough(at, rings, ClearMm, down).Select(d => (d, d, 0.0)).ToArray();
        }

        /// <summary>The depths that are the distance given, mm of paper, from every mark, the marks in order; or, where none is, the farthest from them.</summary>
        internal static double[] FarEnough(double[] at, double[] marks, double mm, double down) => FarEnough(at, d => Off(d, marks), mm, down);

        private static double[] FarEnough(double[] at, Func<double, double> room, double mm, double down)
        {
            double[] rooms = at.Select(room).ToArray();
            double most = rooms.Max(), least = most >= mm * down - Slack ? mm * down - Slack : most - NearMm * down;
            return at.Where((d, i) => rooms[i] >= least).ToArray();
        }

        // How far a depth is from the nearest of marks in order.
        private static double Off(double at, double[] marks)
        {
            int i = Array.BinarySearch(marks, at);
            if (i >= 0) return 0;
            i = ~i;
            return Math.Min(i < marks.Length ? marks[i] - at : double.MaxValue, i > 0 ? at - marks[i - 1] : double.MaxValue);
        }

        /// <summary>
        /// Where a callout's dot touches its own bar alone (the owner on #1735, «A نقطة في مكان فاضي»; #1987): depths down the
        /// cage, mm, clear of the rings, of the spiral's turns at the cage's edges and of the laps, as far as the cage has any.
        /// </summary>
        private sealed class ClearDots
        {
            // Mm of paper: from a turn at the right for a dot at a left end, from a lap, and for a ring from a turn at the right; the
            // step the whole of a bar is looked at in. The task's own (#1987).
            internal const double TurnMm = 0.5;
            private const double LapMm = 1, RingTurnMm = 1, StepMm = 0.1;

            private readonly double[] _right, _left, _middle, _rings;
            private readonly (double From, double To)[] _laps;
            private readonly double _top, _down;

            /// <param name="turns">Every stretch's half turns.</param>
            /// <param name="rings">Every ring's depth.</param>
            /// <param name="laps">Every lap's depths.</param>
            /// <param name="top">The highest a dot stands on a bar or a lap.</param>
            /// <param name="down">How many of the model's mm a mm of paper is, down.</param>
            internal ClearDots(IReadOnlyList<SpiralHalf> turns, double[] rings, (double From, double To)[] laps, double top, double down)
            {
                _right = turns.Select(half => half.Front ? half.To : half.From).OrderBy(at => at).ToArray();
                _left = turns.Select(half => half.Front ? half.From : half.To).Distinct().OrderBy(at => at).ToArray();
                // The last of a stretch can end short of the right: its middle is not on the axis (SpiralDots).
                _middle = turns.Where(half => Math.Abs(half.Points.Last().X + half.Points[0].X) <= Slack).Select(half => (half.From + half.To) / 2).OrderBy(at => at).ToArray();
                _rings = rings.OrderBy(at => at).ToArray();
                _laps = laps;
                _top = top;
                _down = down;
            }

            /// <summary>
            /// On a main bar or a lap: where the spiral is on the other side of the cage, clear of the rings; else wherever along it is
            /// clear of both, or farthest from the nearer; and a main bar's out of the laps where one of these is.
            /// </summary>
            internal (double First, double Last, double X)[] OnBar(double from, double to, double x, bool lap)
            {
                double first = Math.Max(from, _top);
                var whole = new[] { (from, to, x) };
                if (first > to + Slack) return whole;
                (double, double, double)[] Out((double First, double Last)[] places)
                    => places.Select(p => (p.First, p.Last, x)).ToArray();

                (double First, double Last)[] opposite = _left.Where(at => at >= first - Slack && at <= to + Slack && Off(at, _right) >= TurnMm * _down - Slack
                                                                           && Off(at, _rings) >= ClearMm * _down - Slack).Select(at => (at, at)).ToArray();
                if (opposite.Length > 0 && lap) return Out(opposite);
                (double First, double Last)[] free = opposite.Where(p => OutOfLaps(p.First)).ToArray();
                if (free.Length > 0) return Out(free);

                double[] steps = Enumerable.Range(0, (int)Math.Floor((to - first) / (StepMm * _down) + 1e-9) + 1).Select(i => first + i * StepMm * _down).ToArray();
                double Room(double at) => Math.Min(Off(at, _rings), Off(at, _right));
                double[] along = FarEnough(steps, Room, ClearMm, _down), clear = lap ? along : along.Where(OutOfLaps).ToArray();
                return clear.Length > 0 ? Out(Runs(clear)) : opposite.Length > 0 ? Out(opposite) : Out(Runs(along));
            }

            /// <summary>On a spiral: where one of the front half turns given crosses the pile's axis, clear of the rings, or farthest from them.</summary>
            internal (double First, double Last, double X)[] OnSpiral(SpiralHalf[] front)
                => SpiralDots(front, _rings, _down);

            /// <summary>On a run's rings: one clear of the spiral's turns at the right, or the farthest from them.</summary>
            internal (double First, double Last, double X)[] OnRings(CageRing[] rings)
            {
                double[] clear = FarEnough(rings.Select(ring => ring.At).ToArray(), _right, RingTurnMm, _down);
                return rings.Where(ring => clear.Contains(ring.At)).Select(ring => (ring.At, ring.At, ring.Diameter / 2)).ToArray();
            }

            /// <summary>
            /// The rings at the pile's axis, each with its right end and its room there from the turns, at most what a ring needs: a turn that
            /// ends at a ring's level on the right crosses the axis a quarter of the pitch off it.
            /// </summary>
            internal (double At, double End, double Room)[] AtAxis(CageRing[] rings)
                => rings.Select(ring => (ring.At, ring.Diameter / 2, Math.Min(Off(ring.At, _middle), RingTurnMm * _down))).ToArray();

            private bool OutOfLaps(double at) => _laps.All(lap => at <= lap.From - LapMm * _down + Slack || at >= lap.To + LapMm * _down - Slack);

            // Steps that follow one another as one stretch.
            private (double First, double Last)[] Runs(double[] steps)
            {
                var runs = new List<(double First, double Last)>();
                foreach (double at in steps)
                    if (runs.Count > 0 && at - runs[runs.Count - 1].Last <= 1.5 * StepMm * _down) runs[runs.Count - 1] = (runs[runs.Count - 1].First, at);
                    else runs.Add((at, at));
                return runs.ToArray();
            }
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
        /// <param name="left">How far left of the axis the cap is drawn, mm: <paramref name="half"/>, or past the levels on paper.</param>
        /// <param name="half">How far right it is drawn, mm (<see cref="CapHalfWidth"/>).</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        private static List<Primitive> Cap(EntityRef pile, PileTypeSchedule type, double left, double half, double across, double tall)
        {
            double top = CapTop(type.Cap), soffit = Soffit(type.Cap);                                  // mm
            double down = Down(type, tall), middle = (top + soffit) / 2;                               // mm
            var cap = new List<Primitive>
            {
                new Polygon(pile, new[]
                {
                    new Point2(Metres(-left), Metres(-top)), new Point2(Metres(half), Metres(-top)),
                    new Point2(Metres(half), Metres(-soffit)), new Point2(Metres(-left), Metres(-soffit)),
                }, null, PileRoles.Concrete, null),
                Line(pile, -left, top, half, top, PileStrokes.Concrete),
                Line(pile, -left, soffit, half, soffit, PileStrokes.Concrete),
            };
            foreach (int side in Sides)
            {
                // The break line: from 6 of the page's pixels above the top to 6 below the soffit, with its zigzag of Zigzag
                // pixels each way at the middle (step 10's cap section draws 3 and 2 of its sheet's mm; the page's pixels are half
                // as big).
                double x = side < 0 ? -left : half;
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
        /// embedment below it. Each has a level mark on the pile's side of its text (#2953), a hollow triangle whose point is on
        /// the line: on the screen 7 of the page's pixels wide and 6 tall. Sheet 2 names the head's detail beside it (<see cref="HeadDetailScene"/>, #1359). Each level is written as
        /// <see cref="Level"/> writes it.
        /// </summary>
        /// <param name="pile">What each text stands for: the type.</param>
        /// <param name="type">The pile type's schedule, with its cap.</param>
        /// <param name="half">Half the width the cap is drawn, mm: its breaks, which the texts stand in from.</param>
        /// <param name="across">One of the page's pixels across, mm.</param>
        /// <param name="tall">How many times as tall as wide the cage is drawn.</param>
        /// <param name="paperRatio">The scale across the elevation is printed at on paper, as 1:this, or null on the screen.</param>
        private static List<Primitive> CapTexts(EntityRef pile, PileTypeSchedule type, double half, double across, double tall,
                                                double? paperRatio)
        {
            double top = CapTop(type.Cap), soffit = Soffit(type.Cap);                                   // mm
            double down = Down(type, tall);                                                             // mm
            if (paperRatio.HasValue)
            {
                // Each on one line (the owner, 2026-12-29, #3126): CAP TOP on the cap's top left of the pile, SOFFIT on the cap right of it, and
                // the embedment dimensioned in the cut-off's place, whose level the head's detail gives.
                double r = paperRatio.Value, mm = down * PageWidth / type.Row.Diameter * r;      // the model's mm a mm of paper, across and down
                double face = type.Row.Diameter / 2, x = face + CapMarkMm * r;
                var cap = new List<Primitive>
                {
                    ZoneChains.Mark(pile, -x / 1000, -top / 1000, r / 1000, mm / 1000),
                    Text(pile, -x - MarkGapMm * r, top, "CAP TOP " + Lines(type, top), LabelAlignment.BottomRight, true),
                    ZoneChains.Mark(pile, x / 1000, -soffit / 1000, r / 1000, mm / 1000),
                    Text(pile, x + MarkGapMm * r, soffit, "SOFFIT " + Lines(type, soffit), LabelAlignment.BottomLeft, true),
                };
                if (!(soffit > 0)) return cap;
                // The figure on a line up out of its dimension, and under the line what it is.
                double dimension = -face - EmbedmentOutMm * r;
                double over = top > -16 * mm ? top - 16 * mm : -9.5 * mm;
                double start = dimension - 1.2 * r - SheetFont.PrintedMm(EmbedmentWords) * r;
                cap.Add(new Dimension(pile, Place(-face, 0), Place(-face, soffit), -EmbedmentOutMm * r / 1000, DetailParts.Length(soffit), RebarXSheet2.TextMm, SizeUnit.Paper,
                                      Place(dimension, over), PileRoles.Annotation));
                cap.Add(Line(pile, start, over, dimension, over, DetailParts.Leader));
                cap.Add(new Label(pile, Place(start, over + 0.8 * mm), EmbedmentWords, RebarXSheet2.TextMm, SizeUnit.Paper, LabelAlignment.TopLeft, 0, PileRoles.Annotation, true));
                return cap;
            }
            // A level on two lines, as on paper, keeps the mark off the pile (#2953).
            string capTop = "CAP TOP " + string.Join("\n", LevelLines(type, top)), soffitText = "SOFFIT " + string.Join("\n", LevelLines(type, soffit));
            double Mark(string text) => half - (14 + 6 * text.Split('\n').Max(line => line.Length)) * across;   // mm from the axis
            return new List<Primitive>
            {
                LevelMark(pile, -Mark(capTop), top, 6 * down, across),
                Text(pile, -Mark(capTop) - 6 * across, top + 3 * down, capTop, LabelAlignment.TopRight, false),
                LevelMark(pile, Mark(soffitText), soffit, -6 * down, across),
                Text(pile, Mark(soffitText) + 6 * across, soffit - 3 * down, soffitText, LabelAlignment.BottomLeft, false),
            };
        }

        // The shaft is drawn no shorter than the cage. Its foot cannot mark a higher toe.
        private static (string High, string Low)? ToeMarkLevels(PileTypeSchedule type)
            => type.ToeDepths != null && type.ToeDepths.Most < type.Row.CageLength / 1000 - 1e-9
                ? null : ToeLevels(type);

        // Leave the mark at the cage bottom. When a short shaft puts the two
        // levels close together, stack the words above the toe's last line.
        private static double? CageLevelAt(PileTypeSchedule type, EndNotes shown, double toe, double down)
        {
            double cage = type.Row.CageLength;
            if (shown?.Levels.Contains("CAGE BOTTOM " + Level(type, cage)) == true) return null;
            var levels = ToeMarkLevels(type);
            if (!levels.HasValue) return cage;
            // A standalone elevation with a shared cut-off and a short shaft
            // already gives the toe level and its distance below the cage.
            if (shown == null && type.CutOff.HasValue && !PileBottom.Broken(type)) return null;
            return Math.Min(cage, toe - (levels.Value.High == levels.Value.Low ? 7 : 14) * down);
        }

        private static IEnumerable<Primitive> RightLevels(EntityRef pile, PileTypeSchedule type, double toe, double across, double down, EndNotes shown)
        {
            double start = type.Row.Diameter / 2 + 2.6 * across;
            IEnumerable<Primitive> Level(string words, double at, double mark, double? textAt = null)
            {
                double width = textAt < at ? 0 : SheetFont.PrintedMm(words);
                yield return Line(pile, start, at, mark + (MarkGapMm + width) * across, at, DetailParts.Leader);
                yield return ZoneChains.Mark(pile, mark / 1000, -at / 1000, across / 1000, down / 1000);
                yield return Text(pile, mark + MarkGapMm * across, textAt ?? at, words, LabelAlignment.BottomLeft, true);
            }
            var levels = Enumerable.Empty<Primitive>();
            if (type.Cap == null || shown?.Levels.Contains("CUT-OFF " + ElevationScene.Level(type, 0)) != true)
                levels = levels.Concat(Level("CUT-OFF " + Lines(type, 0), 0, start + 2.6 * across));
            double cage = type.Row.CageLength;
            if (CageLevelAt(type, shown, toe, down) is double cageLevel)
                levels = levels.Concat(Level("CAGE BOTTOM " + Lines(type, cage), cage, start + 2.6 * across, cageLevel));
            var toeLevels = ToeMarkLevels(type);
            if (!toeLevels.HasValue) return levels;
            var (high, low) = toeLevels.Value;
            return levels.Concat(Level("TOE " + high + (high == low ? "" : "\nTO " + low), toe, start + (shown?.Narrow == true || PileBottom.Broken(type) ? 4.2 : 2.6) * across));
        }

        /// <summary>The name that stands under the elevation on the sheet.</summary>
        internal static string NameOnSheet(PileTypeSchedule type) => "ELEVATION " + type.Mark + " \u00B7 NTS";

        /// <summary>
        /// A level of the cap or the cage, written to three decimals (<see cref="ThreeDecimals"/>), from its depth below the
        /// cut-off, mm: the real level, m, where the type's piles share one cut-off (<see cref="PileTypeSchedule.CutOff"/>),
        /// with a cap or without; where their cut-offs differ, the way Settings chooses (<see cref="LevelLines"/>); and the
        /// depth in metres where a cut-off is missing (the owner's «Real levels», #788 issuecomment-7864135860). The cap's
        /// levels and a lap callout's TOP are written so.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="depth">The depth below the cut-off, mm.</param>
        internal static string Level(PileTypeSchedule type, double depth) => string.Join(" ", LevelLines(type, depth));

        /// <summary>How the type's levels are written, or null where its piles share one cut-off or a level is missing (#1739).</summary>
        internal static VaryingLevels? Way(PileTypeSchedule type) =>
            type.CutOff.HasValue || type.CutOffs == null ? (VaryingLevels?)null : type.VaryingLevels;

        /// <summary>A level's lines (#1739): two where it is a range or a depth with its words, else one.</summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="depth">The depth below the cut-off, mm.</param>
        internal static string[] LevelLines(PileTypeSchedule type, double depth)
        {
            VaryingLevels? way = Way(type);
            if (way == VaryingLevels.HighestToLowest || (way == VaryingLevels.CutOffAndToe && depth == 0))
                return new[] { ThreeDecimals(type.CutOffs.Most - depth / 1000), "TO " + ThreeDecimals(type.CutOffs.Least - depth / 1000) };
            if (way == VaryingLevels.CutOffAndToe)
                return new[] { ThreeDecimals(Math.Abs(depth) / 1000), (depth < 0 ? "ABOVE" : "BELOW") + " CUT-OFF" };
            if (way == VaryingLevels.FromCutOff) return new[] { Signed(-depth / 1000) };
            return new[] { ThreeDecimals(type.CutOff.HasValue ? type.CutOff.Value - depth / 1000 : depth / 1000) };
        }

        /// <summary>A level from the cut-off, m, with its sign: ±0.000 at it, + above and − below.</summary>
        internal static string Signed(double metres) =>
            (Math.Round(metres, 3) == 0 ? "\u00B1" : metres > 0 ? "+" : "") + ThreeDecimals(metres);

        /// <summary>The type's highest and lowest toe, as its levels are written: null where it has none.</summary>
        internal static (string High, string Low)? ToeLevels(PileTypeSchedule type)
        {
            if (type.Toe == null) return null;
            if (Way(type) != VaryingLevels.FromCutOff) return (ThreeDecimals(type.Toe.Most), ThreeDecimals(type.Toe.Least));
            return (Signed(-type.ToeDepths.Least), Signed(-type.ToeDepths.Most));
        }

        /// <summary>A level mark: a hollow triangle 7 of the page's pixels wide, as sheet 2's elevation has it, its point at (x, at) and its base <paramref name="depth"/> below it, mm.</summary>
        private static Primitive LevelMark(EntityRef pile, double x, double at, double depth, double across)
        {
            return new Polyline(pile, new[] { Place(x, at), Place(x - 3.5 * across, at + depth), Place(x + 3.5 * across, at + depth) }, true, Tick);
        }

        // How far the cap is drawn outside each of the pile's faces, in the page's pixels: room for "CAP TOP" and a level of
        // six figures, 11 px text at about 6 px a figure (84 px), 14 px in from the break, and 12 px clear of the face. The
        // session's own, from the design's rule: as far out as the levels need (build.py _cap_in_elevation, the owner 2026-12-18).
        private const double CapRoom = 110;

        // On paper the cap reaches as far out of the pile as the words on it need and no more (the owner, 2026-12-29, #3126): the
        // levels' marks stand 5 mm from the face, clear of the detail's box, and 2 mm is left at the break.
        private const double CapMarkMm = 5, MarkGapMm = 1.8, EmbedmentOutMm = 6.5;
        private const string EmbedmentWords = "PILE EMBEDMENT";

        private static double CapOutMm(PileTypeSchedule type) => CapMarkMm + MarkGapMm + 2
            + new[] { "CAP TOP " + Lines(type, CapTop(type.Cap)), "SOFFIT " + Lines(type, Soffit(type.Cap)), EmbedmentWords }.Max(SheetFont.PrintedMm);

        // A level as the sheet writes it beside its name: on one line, or two where the piles' levels vary (LevelLines).
        private static string Lines(PileTypeSchedule type, double depth) => string.Join("\n", LevelLines(type, depth));

        // How far a break line's zigzag stands out from the line, either way, in the page's pixels.
        private const double Zigzag = 4;

        /// <summary>The zigzag's reach on paper at 1:<paramref name="ratio"/>, mm.</summary>
        internal static double ZigzagMm(PileTypeSchedule type, double ratio) => Zigzag * type.Row.Diameter / PageWidth / ratio;

        /// <summary>
        /// Half the width the cap is drawn, mm: half the pile's diameter and <see cref="CapRoom"/> of the page's pixels; or,
        /// where its break line's zigzag would then pass <paramref name="reach"/>, the reach less the zigzag, so the zigzag
        /// ends on it (#1329's break-line answer); never less than half the pile's diameter. On paper, at 1:<paramref name="paperRatio"/>,
        /// it is as wide as the cap's words need (<see cref="CapOutMm"/>).
        /// </summary>
        private static double CapHalfWidth(PileTypeSchedule type, double across, double? reach, double? paperRatio)
        {
            double room = CapRoom * across;
            if (paperRatio.HasValue) room = CapOutMm(type) * paperRatio.Value;
            double face = type.Row.Diameter / 2, half = face + room;
            return reach.HasValue ? Math.Max(face, Math.Min(half, reach.Value - Zigzag * across)) : half;
        }

        /// <summary>
        /// The full reach of the level column, in mm of paper from the pile axis.
        /// </summary>
        internal static double LeftMm(SheetSize size, PileTypeSchedule type, double ratio, double available)
        {
            double down = ratio / RebarXSheet2.ElevationExaggeration(size, type);
            double toe = type.Row.CageLength + PileBottom.Depth(type, type.Row.CageLength / down);
            double column = new ZoneChains(type, ratio, down, toe, available * ratio).LeftMm;
            return type.Cap == null ? column : Math.Max(column, type.Row.Diameter / 2 / ratio + CapOutMm(type) + ZigzagMm(type, ratio) + 0.5);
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
            return PileSections.Levels(type.Row.CageLength, PileScenes.LongitudinalZones(type), PileScenes.SpiralZones(type), PileScenes.RingZones(type))
                .Concat(new[] { type.Row.CageLength }).ToList();
        }

        /// <summary>
        /// The title: the type's mark, then, where the type has rings, a middle dot, the word "rings" and each ring zone's
        /// bar, with the reference's steel letter, and spacing in metres, as the R2 drawing page writes it.
        /// </summary>
        /// <param name="type">The pile type's schedule, for its mark and its ring zones.</param>
        private static string Title(PileTypeSchedule type)
        {
            // A zone that made no ring, such as one whose rings have no room (F-01, #1839), is not named.
            List<RingZoneRow> rings = PileScenes.RingZones(type).Where(zone => !PileSections.Empty(type, PileTables.Rings, zone)).ToList();
            if (rings.Count == 0) return type.Mark;
            return type.Mark + " \u00B7 rings " + string.Join(", ", rings.Select(zone =>
                BarShapes.SteelLetter(type.ShapeReference) + Number(zone.Bar) + " @ " +
                (zone.Spacing / 1000).ToString("0.00#############", CultureInfo.InvariantCulture) + " m"));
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
        /// A text of the R2 drawing page at (x, at) of the cage, in mm, level, and standing for the type: 11 px on the screen,
        /// and the sheet's text height on paper (#1458).
        /// </summary>
        private static Label Text(EntityRef pile, double x, double at, string text, LabelAlignment alignment, bool onPaper)
        {
            return new Label(pile, new Point2(Metres(x), Metres(-at)), text, onPaper ? RebarXSheet2.TextMm : TextSize,
                             onPaper ? SizeUnit.Paper : SizeUnit.Device, alignment, 0,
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
        /// A level or an exaggeration to two decimals, with a point in every culture: 3.00.
        /// </summary>
        private static string TwoDecimals(double value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// A cap's level in metres to three decimals, with a point in every culture and a minus sign (U+2212) where it is
        /// negative, as the design writes it: −1.425. A level that rounds to nought is written 0.000.
        /// </summary>
        internal static string ThreeDecimals(double value)
        {
            string text = Math.Round(value, 3).ToString("0.000", CultureInfo.InvariantCulture);
            return text == "-0.000" ? "0.000" : text.Replace('-', '\u2212');
        }
    }
}
