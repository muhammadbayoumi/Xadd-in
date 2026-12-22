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
    /// on its left in the owner's one label form (<see cref="BarLabels"/>), its mark in a ring over them, and each lap has a
    /// bracket and its length.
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

        // s2:113, TH and TT (sheet 2's), and s2:658, :671: a bar's words and a lap's length, the title, and the scale's note and
        // a mark's number.
        private const double TextMm = RebarXSheet2.TextMm, TitleMm = RebarXSheet2.TitleMm, SmallMm = 2.5;

        // s2:669-671: the words' bottom 1.2 mm left of the bar's line; the ring of the bar's mark 2.6 mm left of it, 7.2 mm
        // across, standing 5.5 mm over the words' top end.
        private const double WordsOffMm = 1.2, RingOffMm = 2.6, RingMm = 7.2, RingAboveMm = 5.5;

        // s2:674 and s2:678: a lap's bracket from 1.5 to 2.5 mm right of the run's line, and its length 6.2 mm right of it.
        private const double BracketFromMm = 1.5, BracketToMm = 2.5, LapTextOffMm = 6.2;

        // s2:657-658: the title 6 mm left of the first run's line, 11 mm over the highest piece, and its note 6 mm over it.
        private const double TitleOffMm = 6, TitleAboveMm = 11, NoteAboveMm = 6;

        // How wide a character of the words is taken to be, in ems. The page measures its font to stand the ring over the words' top
        // end (s2:665, s11.width); this session does not measure a font, so 0.6 em is its own estimate of a digit's or a capital's
        // width at 3.5 mm.
        private const double EmPerCharacter = 0.6;

        // How far a piece may lie outside its run and still be the run's.
        private const double WithinMm = 1;

        // The direction the words and a lap's length read in: from below, up the page.
        private const double Reading = Math.PI / 2;

        private static readonly Point2 Origin = new Point2(0, 0);

        /// <summary>
        /// Draws a pile type's main bars, the column left of its elevation.
        /// </summary>
        /// <param name="type">The pile type's schedule, as the core computed it: its longitudinal bars and its bar lines.</param>
        /// <param name="version">The fingerprint of the inputs, kept as the scene's version.</param>
        /// <param name="exaggeration">The elevation's vertical exaggeration, which RebarXSheet2 gives as it draws the elevation.</param>
        /// <returns>
        /// The scene, in the elevation's world: three layers, "main-bars" with the bar lines, each in the role of its bar size
        /// (<see cref="PileRoles.Bar"/>); "main-bars.marks" with each bar's mark in a ring; and "main-bars.texts" with the words,
        /// the laps and the title.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// The exaggeration is not one a scene takes (<see cref="Scene.TakesExaggeration"/>), or the version is blank.
        /// </exception>
        /// <exception cref="InvalidOperationException">A run of the schedule has no piece among the type's bar lines (<see cref="Pieces"/>).</exception>
        internal static Scene Draw(PileTypeSchedule type, string version, double exaggeration)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            double across = RebarXSheet2.ElevationRatioOf(type) / 1000, up = across / exaggeration;      // a millimetre of paper, in metres
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var lines = new List<Primitive>();
            var marks = new List<Primitive>();
            var texts = new List<Primitive>();
            string linesRole = null;                       // the lines' layer takes the first run's role; each line keeps its own
            double top = double.NegativeInfinity;          // the highest piece's top
            int i = 0;
            foreach (IGrouping<(double From, double To, double Bar), ScheduleBar> run in Runs(type))
            {
                List<ScheduleBar> bars = run.ToList();
                IReadOnlyList<CageBar> pieces = Pieces(bars, type.Lines);
                double x = i * ColumnMm * across;          // the run's line (s2:661)
                string role = PileRoles.Bar(type, run.Key.Bar);
                linesRole = linesRole ?? role;

                // A run's count is its bar lines, the lines that hold its last piece (Lines): a full stock bar's PerPile counts
                // every full bar of its lines, and the page counts lines (s2:667).
                int count = Lines(type.Lines, pieces[pieces.Count - 1].Mark);
                for (int j = 0; j < pieces.Count; j++)
                {
                    CageBar piece = pieces[j];
                    ScheduleBar bar = Scheduled(bars, piece);
                    var entity = new EntityRef(PileEntities.Bar, piece.Mark);
                    // A lapped bar stands to the left of the bar it laps (s2:663).
                    double xx = x - (j % 2 == 1 ? BarGapMm * across : 0);
                    double from = Metres(-piece.From), to = Metres(-piece.To), middle = (from + to) / 2;

                    // s2:664-665: the bar's line, its ends plain.
                    lines.Add(new Polyline(entity, new[] { new Point2(xx, from), new Point2(xx, to) }, false,
                                           new StrokeStyle(role, LineKind.Solid, BarWidthMm, SizeUnit.Paper)));

                    // s2:667-669: its words, reading from below, their bottom 1.2 mm left of the line at the piece's middle depth.
                    string words = BarLabels.Of(new[] { piece.Mark }, count, piece.Bar, type.ShapeReference, null, bar.Length);
                    texts.Add(new Label(entity, new Point2(xx - WordsOffMm * across, middle), words, TextMm, SizeUnit.Paper,
                                        LabelAlignment.BottomCentre, Reading, PileRoles.Annotation));

                    // s2:668, :670-671: the ring of its mark, over the words' top end, with the mark's number in it. The page's y
                    // runs down (cy = mid - half - 5.5); the scene's runs up, so the ring stands at plus that distance.
                    var ring = new Point2(xx - RingOffMm * across, middle + (words.Length * EmPerCharacter * TextMm / 2 + RingAboveMm) * up);
                    marks.Add(new Marker(entity, ring, MarkerKind.Ring, RingMm, SizeUnit.Paper, PileRoles.Annotation));
                    marks.Add(new Label(entity, ring, BarLabels.Number(piece.Mark), SmallMm, SizeUnit.Paper, LabelAlignment.Centre, 0,
                                        PileRoles.Annotation));

                    top = Math.Max(top, from);
                    if (j == 0) continue;

                    // s2:672-678: the lap, from this bar's top to the bar above's end, drawn 1.5 to 2.5 mm right of the run's line,
                    // and its length along it: the two bars' overlap in millimetres, and how many bar diameters it is.
                    CageBar above = pieces[j - 1];
                    double x1 = x + BracketFromMm * across, x2 = x + BracketToMm * across, low = Metres(-above.To);
                    texts.Add(new Polyline(pile, new[] { new Point2(x1, from), new Point2(x2, from), new Point2(x2, low), new Point2(x1, low) },
                                           false, new StrokeStyle(PileRoles.Annotation, LineKind.Solid, BracketWidthMm, SizeUnit.Paper)));
                    texts.Add(new Label(pile, new Point2(x + LapTextOffMm * across, (from + low) / 2), BarLabels.Lap(above.To - piece.From, piece.Bar),
                                        TextMm, SizeUnit.Paper, LabelAlignment.Centre, Reading, PileRoles.Annotation));
                }
                i++;
            }

            if (lines.Count > 0)
            {
                // s2:657-658: the title over the highest piece, and the note under it.
                texts.Add(new Label(pile, new Point2(-TitleOffMm * across, top + TitleAboveMm * up), "MAIN BARS", TitleMm, SizeUnit.Paper,
                                    LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
                texts.Add(new Label(pile, new Point2(-TitleOffMm * across, top + NoteAboveMm * up), "LENGTHS TO THE ELEVATION'S SCALE",
                                    SmallMm, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, PileRoles.Annotation));
            }

            var layers = new List<Layer>();
            if (lines.Count > 0) layers.Add(new Layer("main-bars", linesRole, lines, 2));
            if (marks.Count > 0) layers.Add(new Layer("main-bars.marks", PileRoles.Annotation, marks, 2));
            if (texts.Count > 0) layers.Add(new Layer("main-bars.texts", PileRoles.Annotation, texts, 1));
            return new Scene(Origin, layers, exaggeration, version);
        }

        /// <summary>
        /// A run's pieces: the stock bars (<see cref="CageBar"/>s) among <paramref name="lines"/> that are counted in the run's
        /// own schedule bars (<paramref name="run"/>), each distinct one taken once, top first. The core cuts every bar line of
        /// a run alike, so its lines repeat the same pieces. A bar of another run of the same size is not the run's, though it
        /// may lie within the run's length: P1's 01 and 03 both run from the pile cap to 11 m, in two runs. A piece lies within
        /// its run to within a millimetre.
        /// </summary>
        /// <param name="run">The run: the type's longitudinal bars of one start, end and size, in mark order.</param>
        /// <param name="lines">The type's bar lines.</param>
        /// <returns>The run's pieces, in order of where they start.</returns>
        /// <exception cref="InvalidOperationException">No bar line holds a piece of the run: the message names the run's bars.</exception>
        internal static IReadOnlyList<CageBar> Pieces(IReadOnlyList<ScheduleBar> run, IReadOnlyList<CageLine> lines)
        {
            var marks = new HashSet<string>(run.Select(b => b.Mark), StringComparer.Ordinal);
            double bar = run[0].Bar, from = run[0].From, to = run[0].To;
            List<CageBar> pieces = lines.SelectMany(line => line.Bars)
                                        .Where(piece => marks.Contains(piece.Mark) && piece.Bar == bar
                                                        && piece.From >= from - WithinMm && piece.To <= to + WithinMm)
                                        .GroupBy(piece => (piece.Mark, piece.From, piece.To)).Select(g => g.First())
                                        .OrderBy(piece => piece.From).ThenBy(piece => piece.Mark, StringComparer.Ordinal).ToList();
            if (pieces.Count == 0)
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "The longitudinal run {0} ({1:g} mm bars, {2} to {3} mm) has no piece among the pile type's bar lines: its main bars are not drawn.",
                    string.Join(", ", run.Select(b => b.Mark)), bar, from, to));
            return pieces;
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
        /// The type's laps as its main bars draw them (s2:672-678), each a run's piece and the piece above it, run by run
        /// (<see cref="Runs"/>, <see cref="Pieces"/>): the lap runs from the piece's top to the end of the one above, and
        /// <see cref="Draw"/> draws it as a bracket beside the run. A run's bars are one size, so the lap's length over that
        /// size is its Ø. A lap where a bar line changes size lies between two runs, and is not among them (#1583).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        internal static IEnumerable<(CageBar Above, CageBar Piece)> Laps(PileTypeSchedule type)
        {
            foreach (IGrouping<(double From, double To, double Bar), ScheduleBar> run in Runs(type))
            {
                IReadOnlyList<CageBar> pieces = Pieces(run.ToList(), type.Lines);
                for (int j = 1; j < pieces.Count; j++) yield return (pieces[j - 1], pieces[j]);
            }
        }

        // The type's longitudinal runs, each its bars of one start, end and size, in the schedule's order: as RebarXSheet2 sizes
        // their place by them (s2:112-140, runs()).
        private static IEnumerable<IGrouping<(double From, double To, double Bar), ScheduleBar>> Runs(PileTypeSchedule type)
        {
            return type.Bars.Where(b => b.Role == BarRole.Longitudinal).GroupBy(b => (b.From, b.To, b.Bar));
        }

        // A piece's schedule bar: the run's bar with its mark, which holds the bar's cut length.
        private static ScheduleBar Scheduled(List<ScheduleBar> run, CageBar piece)
        {
            return run.First(b => b.Mark == piece.Mark);
        }

        // A size or depth the core gives in mm, as the scene takes it: metres.
        private static double Metres(double millimetres)
        {
            return millimetres / 1000.0;
        }
    }
}
