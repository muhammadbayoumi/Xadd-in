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
    /// Sheet 2's main bars, the column left of the elevation (#1314 part a, #1106 T5b part 2), as the owner's reference page
    /// draws them: docs/rebarx/pages/2026-12-21-sheet-2-content/build.py, cited as "s2" (rev 7), main_bars() at s2:651-682.
    /// Each longitudinal run of the type's one schedule is drawn as the stock bars the core cuts it into, one line each, at
    /// the elevation's own vertical scale, so every bar stands level with the part of the pile it fills. A bar's words stand
    /// on its left in the owner's one label form (<see cref="BarLabels"/>), which gives its mark, and each lap has a bracket and its
    /// length. The page's ring of the mark over the words is not drawn: the owner took it off (#1734).
    /// <para>
    /// The marks, the lengths and the places come from the schedule and from the type's bar lines, which hold the projection
    /// into the pile cap (#1324): nothing is cut again here. The scene's world is the elevation's own (<see cref="ElevationScene"/>):
    /// x in metres, and y the depth below the cut-off in metres, negative, so <see cref="RebarXSheet2"/> places it under the
    /// elevation's exaggeration with its origin on the cut-off. Every length the page measures on paper is a paper unit
    /// (<see cref="SizeUnit.Paper"/>), and the page's offsets are placed in metres at the elevation's scale across, the
    /// type's (<see cref="RebarXSheet2.ElevationRatioOf"/>, 1:20 or smaller under a thick enough cap), and up under the
    /// exaggeration it is drawn at.
    /// </para>
    /// </summary>
    internal static class MainBarsScene
    {
        // s2:644, COL_W, and s2:643, BAR_GAP = TH: from one run's line to the next's, and how far left a lapped bar stands.
        private const double ColumnMm = 38, BarGapMm = TextMm;

        // s2:664 and s2:674: a bar's line, and a lap's bracket.
        private const double BarWidthMm = 0.7, BracketWidthMm = 0.3;

        // s2:113, TH and TT (sheet 2's), and s2:658, :671: a bar's words and a lap's length, the title, and the scale's note.
        private const double TextMm = RebarXSheet2.TextMm, TitleMm = RebarXSheet2.TitleMm, SmallMm = 2.5;

        // s2:669: the words' bottom 1.2 mm left of the bar's line.
        private const double WordsOffMm = 1.2;

        // s2:674 and s2:678: a lap's bracket from 1.5 to 2.5 mm right of the run's line, and its length 6.2 mm right of it.
        private const double BracketFromMm = 1.5, BracketToMm = 2.5, LapTextOffMm = 6.2;

        // s2:657-658: the title 6 mm left of the first run's line and over the highest piece, and its note between the two. The
        // page's note is one line, 60 mm at the sheet's text heights (#1261), which passes the column of two runs: it takes two
        // lines, whatever the runs. The note's foot stands 2 mm over the piece and the title's 10.5, which leaves 2 mm between
        // the title and the capitals under it. This session's own places.
        private const double TitleOffMm = 6, TitleAboveMm = 10.5, NoteAboveMm = 2;

        // The heading of a type of one run (#1707). One run's column is its bar's own and a few millimetres, so its heading
        // starts 14 mm left of the line, 2 mm inside the frame.
        private const double OneRunTitleOffMm = 14;

        // The title's width, 36.98 mm: Segoe UI's advances of "MAIN BARS" at capitals of 5 mm, 5.18 em. The note's two lines are
        // narrower, 27.6 and 31.6 mm. The tests measure them in the font.
        private const double TitleWidthMm = 37;

        // One run's heading needs 20 mm over the highest piece: the title's 10.5 and its line, 1.33 em of 7.14 mm. Bars that run
        // far into a thin cap leave less under the frame (#1707's gate: H32 under a 1000 mm cap). It then stands under the lowest
        // piece, the title's foot 10.5 mm down and the note as far under it as above: 19 mm of the 20 that RebarXSheet2 leaves
        // between the cage's foot and the frame, at the level of the elevation's own name.
        internal const double HeadingRoomMm = 20;
        private const double FootTitleMm = 10.5;

        // The direction the words and a lap's length read in: from below, up the page.
        private const double Reading = Math.PI / 2;

        private static readonly Point2 Origin = new Point2(0, 0);

        /// <summary>
        /// Draws a pile type's main bars, the column left of its elevation.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it: its longitudinal bars and its bar lines.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <param name="exaggeration">The elevation's vertical exaggeration, which RebarXSheet2 gives as it draws the elevation.</param>
        /// <param name="heading">Whether the title and its note are drawn: not where the sheet has no room for one run's (#1707).</param>
        /// <returns>
        /// The scene, in the elevation's world: two layers, "main-bars" with the bar lines, each in the role of its bar size
        /// (<see cref="PileRoles.Bar"/>), and "main-bars.texts" with the words, the laps and the title.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// The exaggeration is not one a scene takes (<see cref="Scene.TakesExaggeration"/>), or the version is blank.
        /// </exception>
        internal static Scene Draw(PileTypeSchedule type, string version, double exaggeration, bool heading = true)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            double across = RebarXSheet2.ElevationRatioOf(type) / 1000, up = across / exaggeration;      // a millimetre of paper, in metres
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var lines = new List<Primitive>();
            var texts = new List<Primitive>();
            string linesRole = null;                       // the lines' layer takes the first run's role; each line keeps its own
            double top = double.NegativeInfinity;          // the highest piece's top
            double foot = double.PositiveInfinity;         // the lowest piece's end
            IReadOnlyList<BarLap> laps = Laps(type);
            int i = 0;
            foreach (IReadOnlyList<CageBar> pieces in Runs(type))
            {
                double x = i * ColumnMm * across;          // the run's line (s2:661)
                string role = PileRoles.Bar(type, pieces[0].Bar);
                linesRole = linesRole ?? role;

                // A run's count is its bar lines (s2:667): a full stock bar's PerPile counts every full bar of its lines.
                int count = type.Lines.Count(line => line.Bars.Any(bar => bar.Run == pieces[0].Run));
                for (int j = 0; j < pieces.Count; j++)
                {
                    CageBar piece = pieces[j];
                    ScheduleBar bar = type.Bars.First(b => b.Role == BarRole.Longitudinal && b.Mark == piece.Mark);
                    var entity = new EntityRef(PileEntities.Bar, piece.Mark);
                    // A lapped bar stands to the left of the bar it laps (s2:663).
                    double xx = x - (j % 2 == 1 ? BarGapMm * across : 0);
                    double from = Metres(-piece.From), to = Metres(-piece.To), middle = (from + to) / 2;
                    string words = BarLabels.Of(new[] { piece.Mark }, count, piece.Bar, type.ShapeReference, null, bar.Length);

                    // s2:664-665: the bar's line, its ends plain.
                    lines.Add(new Polyline(entity, new[] { new Point2(xx, from), new Point2(xx, to) }, false,
                                           new StrokeStyle(role, LineKind.Solid, BarWidthMm, SizeUnit.Paper)));

                    // s2:667-669: its words, reading from below, their bottom 1.2 mm left of the line at the piece's middle depth. The
                    // bars this one laps stand in the words' way, 3.5 mm left of it: where its length between the laps holds the
                    // words, they stand there (#1261). The first run's also stand off the frame's centring mark, over or under it.
                    double room = (DetailParts.Width(words) / 2 + 1) * up, highest = from - room, lowest = to + room;
                    if (j % 2 == 0 && j > 0) highest = Math.Min(highest, Metres(-pieces[j - 1].To) - room);
                    if (j % 2 == 0 && j + 1 < pieces.Count) lowest = Math.Max(lowest, Metres(-pieces[j + 1].From) + room);
                    if (lowest <= highest) middle = Math.Min(Math.Max(middle, lowest), highest);
                    double mark = RebarXSheet2.CentringMarkMm(type) * up;
                    if (i == 0 && Math.Abs(middle - mark) < room)
                        middle = new[] { mark + room, mark - room }.Where(at => at >= lowest && at <= highest)
                                                                   .OrderBy(at => Math.Abs(at - middle)).DefaultIfEmpty(middle).First();
                    texts.Add(new Label(entity, new Point2(xx - WordsOffMm * across, middle), words, TextMm, SizeUnit.Paper,
                                        LabelAlignment.BottomCentre, Reading, PileRoles.Annotation));

                    top = Math.Max(top, from);
                    foot = Math.Min(foot, to);

                    // s2:672-678: the lap this bar starts with the run's bar above it (Laps), from this bar's top to that bar's
                    // end, drawn 1.5 to 2.5 mm right of the run's line, and its words along it.
                    foreach (BarLap lap in laps.Where(started => Same(started.Below, piece) && started.Above.Run == piece.Run))
                    {
                        double x1 = x + BracketFromMm * across, x2 = x + BracketToMm * across, low = Metres(-lap.To);
                        texts.Add(new Polyline(pile, new[] { new Point2(x1, from), new Point2(x2, from), new Point2(x2, low), new Point2(x1, low) },
                                               false, new StrokeStyle(PileRoles.Annotation, LineKind.Solid, BracketWidthMm, SizeUnit.Paper)));
                        texts.Add(new Label(pile, new Point2(x + LapTextOffMm * across, (from + low) / 2), lap.Words,
                                            TextMm, SizeUnit.Paper, LabelAlignment.Centre, Reading, PileRoles.Annotation));
                    }
                }
                i++;
            }

            if (heading && lines.Count > 0)
            {
                // s2:657-658: the title over the highest piece, and the note under it; one run's further left (#1707).
                bool one = i == 1;
                double left = -(one ? OneRunTitleOffMm : TitleOffMm) * across;
                double title = top + TitleAboveMm * up, note = top + NoteAboveMm * up;
                if (one && RebarXSheet2.AboveCutOffMm(type) - top / up < HeadingRoomMm)
                {
                    note += foot - FootTitleMm * up - title;
                    title = foot - FootTitleMm * up;
                }
                texts.Add(new Label(pile, new Point2(left, title), "MAIN BARS", TitleMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                texts.Add(new Label(pile, new Point2(left, note),
                                    "LENGTHS TO THE\nELEVATION'S SCALE", SmallMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            }

            var layers = new List<Layer>();
            if (lines.Count > 0) layers.Add(new Layer("main-bars", linesRole, lines, 2));
            if (texts.Count > 0) layers.Add(new Layer("main-bars.texts", PileRoles.Annotation, texts, 1));
            return new Scene(Origin, layers, exaggeration, version);
        }

        /// <summary>
        /// How far right of the first run's line the heading of a type of <paramref name="runs"/> runs reaches, mm of paper, where
        /// it can pass the runs themselves: one run's title (#1707). Zero for any other type: two runs' column holds the heading.
        /// </summary>
        internal static double HeadingReachMm(int runs) => runs == 1 ? TitleWidthMm - OneRunTitleOffMm : 0;

        /// <summary>
        /// The type's longitudinal runs in the core's order (<see cref="CageBar.Run"/>), each its distinct stock bars, top first:
        /// a run's bar lines are cut alike, so they repeat its pieces. The bars of a bundle start, end and are sized together but
        /// are cut apart, each a run and a column of its own (#1501). <see cref="RebarXSheet2"/> sizes the runs' place by these.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        internal static IReadOnlyList<IReadOnlyList<CageBar>> Runs(PileTypeSchedule type)
        {
            return type.Lines.SelectMany(line => line.Bars).GroupBy(piece => piece.Run).OrderBy(run => run.Key)
                             .Select(run => (IReadOnlyList<CageBar>)run.GroupBy(piece => (piece.Mark, piece.From, piece.To)).Select(g => g.First())
                                                                       .OrderBy(piece => piece.From)
                                                                       .ThenBy(piece => piece.Mark, StringComparer.Ordinal).ToList())
                             .ToList();
        }

        /// <summary>
        /// How many of a main bar the sheet writes beside it: the bar lines that hold its mark (s2:615, s2:667). A full stock
        /// bar's PerPile counts every full bar of its lines, two to a line on a long cage, so it is not that count.
        /// </summary>
        /// <param name="lines">The type's bar lines.</param>
        /// <param name="mark">The bar's mark.</param>
        internal static int Lines(IReadOnlyList<CageLine> lines, string mark)
        {
            return lines.Count(line => line.Bars.Any(bar => string.Equals(bar.Mark, mark, StringComparison.Ordinal)));
        }

        /// <summary>
        /// The type's laps (s2:672-678): on each of its bar lines (<see cref="PileTypeSchedule.Lines"/>, top down), a bar and the
        /// bar above it, where the two overlap and are one size; each lap once, top first. A line that stops at a zone change and
        /// is added again lower down laps itself there, between two runs, as the core makes it. A lap where a bar line changes
        /// size is not among them: its Ø is the core's to give (#1583). <see cref="Draw"/> brackets those whose two bars are of
        /// one run, beside the run, and the elevation calls out each (<see cref="ElevationScene"/>).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns>The laps, in order of where they start.</returns>
        internal static IReadOnlyList<BarLap> Laps(PileTypeSchedule type)
        {
            var laps = new List<BarLap>();
            foreach (CageLine line in type.Lines)
                for (int j = 1; j < line.Bars.Count; j++)
                {
                    CageBar above = line.Bars[j - 1], below = line.Bars[j];
                    if (below.From < above.To && below.Bar == above.Bar && !laps.Any(lap => Same(lap.Above, above) && Same(lap.Below, below)))
                        laps.Add(new BarLap(above, below));
                }
            return laps.OrderBy(lap => lap.From).ThenBy(lap => lap.Below.Mark, StringComparer.Ordinal).ToList();
        }

        // Whether two stock bars are one piece: of one run and mark, from and to one place. The bar lines of a run repeat its pieces.
        private static bool Same(CageBar one, CageBar other)
        {
            return one.Run == other.Run && string.Equals(one.Mark, other.Mark, StringComparison.Ordinal)
                   && one.From == other.From && one.To == other.To;
        }

        // A size or depth the core gives in mm, as the scene takes it: metres.
        private static double Metres(double millimetres)
        {
            return millimetres / 1000.0;
        }
    }

    /// <summary>
    /// A lap of a pile type's main bars (<see cref="MainBarsScene.Laps"/>): a bar of a bar line and the bar above it on that
    /// line, of one size, where the two overlap. Its words are the one place a lap's length and its multiple are written, for the
    /// bars beside the pile and the elevation alike.
    /// </summary>
    internal sealed class BarLap
    {
        internal BarLap(CageBar above, CageBar below)
        {
            Above = above;
            Below = below;
        }

        /// <summary>The bar above: the lap ends where it ends.</summary>
        internal CageBar Above { get; }

        /// <summary>The bar below: the lap starts at its top.</summary>
        internal CageBar Below { get; }

        /// <summary>Where the lap starts, mm down from the top of the cage: the bar below's top.</summary>
        internal double From => Below.From;

        /// <summary>Where the lap ends, mm down from the top of the cage: the bar above's end.</summary>
        internal double To => Above.To;

        /// <summary>The lap's words: the two bars' overlap in millimetres and how many of their diameters it is (<see cref="BarLabels.Lap"/>).</summary>
        internal string Words => BarLabels.Lap(To - From, Below.Bar);
    }
}
