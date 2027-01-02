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
    /// Each longitudinal run of the type's one schedule is drawn as the stock bars the core cuts it into, one line each, a run
    /// that laps the one above it in the same column (#1772), at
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
        // s2:643, BAR_GAP = TH: how far left of its column's line a lapped bar stands.
        // Where a bar on the line has no room for its words between the bars it laps, 7.5 mm: the words, 6 mm with what they stand
        // off the bar, then fit between the two lines (this session's own, #1772).
        private const double BarGapMm = TextMm, WideBarGapMm = 7.5;

        // How far apart the columns stand (#1772): no more than what is between them needs. The owner on the page's 38 mm:
        // «المسافة بين تفريد الاسياخ كبيرة جدا». Words reach 6 mm left of their bar at the sheet's text height, and a lap's
        // length 9.3 mm right of its column's line. A lap's length then stands 1.5 mm clear of the next column's words, and a bar
        // without one 3.5 mm, further than those words stand from their own bar. A lap's length at the height of the next column's words
        // reads as theirs at 1.5 mm, so it stands 6 mm clear, but where the columns would then be wider than the sheet has room
        // for (RebarXSheet2.WidestMainBarsMm(size)). This session's own.
        private const double WordsReachMm = 6, LapReachMm = 9.3, AfterLapMm = 1.5, BesideWordsMm = 6, AfterBarMm = 3.5;

        // How far past WidestMainBarsMm the columns can go with the head's and the toe's details still side by side, mm: tried on 2,469 piles, the widest drawn was
        // 5.9 past it and the least refused 6.1 (#2177).
        private const double PastWidestMm = 6;

        // How far right of its line a column reaches in the main bars' box, whose edge is 3 mm further: s2:460 and s2:459.
        private const double BarEdgeMm = 1.2, LapEdgeMm = 7.2;

        // Between two texts along one line, mm.
        private const double ApartMm = 2;

        // s2:664 and s2:674: a bar's line, and a lap's bracket.
        private const double BarWidthMm = 0.7, BracketWidthMm = 0.3;

        // s2:113, TH and TT (sheet 2's), and s2:658, :671: a bar's words and a lap's length, the title, and the scale's note.
        private const double TextMm = RebarXSheet2.TextMm, TitleMm = RebarXSheet2.TitleMm, SmallMm = RebarXSheet2.UnderDimensionMm;

        // s2:669: the words' bottom 1.2 mm left of the bar's line.
        private const double WordsOffMm = 1.2;

        // s2:674 and s2:678: a lap's bracket from 1.5 to 2.5 mm right of the run's line, and its length 6.2 mm right of it.
        // Each further lane moves both the bracket and its length right by LaneMm.
        private const double BracketFromMm = 1.5, BracketToMm = 2.5, LapTextOffMm = 6.2, LaneMm = 8.5;

        // s2:657-658: the title over the highest piece, and its note between the two. The page's note is one line, 60 mm at the
        // sheet's text heights (#1261), wider than most types' bars: it takes two. The note's foot stands 2 mm over the piece and
        // the title's 10.5, which leaves 2 mm between the title and the capitals under it. Both start 14 mm left of the first
        // column's line, 2 mm inside the frame, as the bars are often narrower than they are (#1707, #1772). This session's own places.
        private const double TitleOffMm = 14, TitleAboveMm = 10.5, NoteAboveMm = 2;

        // The title's width, 36.98 mm: Segoe UI's advances of "MAIN BARS" at capitals of 5 mm, 5.18 em. The note's two lines are
        // narrower, 27.6 and 31.6 mm. The tests measure them in the font.
        private const double TitleWidthMm = 37;

        // The heading needs 20 mm over the highest piece: the title's 10.5 and its line, 1.33 em of 7.14 mm. Bars that run
        // far into a thin cap leave less under the frame (#1707's gate: H32 under a 1000 mm cap). It then stands under the lowest
        // piece, the title's foot 10.5 mm down and the note as far under it as above: 19 mm of the 20 that RebarXSheet2 leaves
        // between the cage's foot and the frame, at the level of the elevation's own name.
        internal const double HeadingRoomMm = 20;
        private const double FootTitleMm = 10.5, TitleLineMm = 1.33 * TitleMm;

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
        /// <param name="size">The project drawing paper.</param>
        internal static Scene Draw(SheetSize size, PileTypeSchedule type, string version, double exaggeration, bool heading = true)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            double across = RebarXSheet2.ElevationRatioOf(size, type) / 1000, up = across / exaggeration;      // a millimetre of paper, in metres
            var pile = new EntityRef(PileEntities.Type, type.Mark);
            var lines = new List<Primitive>();
            var texts = new List<Primitive>();
            string linesRole = null;                       // the lines' layer takes the first run's role; each line keeps its own
            double top = double.NegativeInfinity;          // the highest piece's top
            double foot = double.PositiveInfinity;         // the lowest piece's end
            double mark = RebarXSheet2.CentringMarkMm(size, type);
            IReadOnlyList<Column> columns = Columns(size, type);
            foreach (Column column in columns)
            {
                double x = column.X * across;                                  // the column's line (s2:661)
                foreach (Piece piece in column.Pieces)
                {
                    CageBar bar = piece.Bar;
                    string role = PileRoles.Bar(type, bar.Bar);
                    linesRole = linesRole ?? role;
                    var entity = new EntityRef(PileEntities.Bar, bar.Mark);
                    double xx = x - (piece.Left ? column.Gap * across : 0);      // a lapped bar stands to the left of the bar it laps (s2:663)
                    double from = Metres(-bar.From), to = Metres(-bar.To);

                    // s2:664-665: the bar's line, its ends plain.
                    lines.Add(new Polyline(entity, new[] { new Point2(xx, from), new Point2(xx, to) }, false,
                                           new StrokeStyle(role, LineKind.Solid, BarWidthMm, SizeUnit.Paper)));
                    top = Math.Max(top, from);
                    foot = Math.Min(foot, to);
                }

                // s2:667-669: the bars' words, reading from below, their bottom 1.2 mm left of the line.
                foreach ((Piece piece, double at) in PlacedWords(column.Pieces, column.Gap, column == columns[0] ? mark : double.NaN, column.WordMm))
                    texts.Add(new Label(new EntityRef(PileEntities.Bar, piece.Bar.Mark),
                                        new Point2(x - (WordsOffMm + (piece.Left ? column.Gap : 0)) * across, -at * up), piece.Words, column.WordMm,
                                        SizeUnit.Paper, LabelAlignment.BottomCentre, Reading, PileRoles.Annotation));

                // s2:672-678: each lap from the lower bar's top to the upper's end, drawn 1.5 to 2.5 mm right of the line, and its
                // words along it.
                foreach ((BarLap lap, double at) in PlacedLaps(column, up * 1000))
                {
                    double lane = x + (column.Lanes?[lap] ?? 0) * LaneMm * across;
                    double x1 = lane + BracketFromMm * across, x2 = lane + BracketToMm * across, high = Metres(-lap.From), low = Metres(-lap.To);
                    texts.Add(new Polyline(pile, new[] { new Point2(x1, high), new Point2(x2, high), new Point2(x2, low), new Point2(x1, low) },
                                           false, new StrokeStyle(PileRoles.Annotation, LineKind.Solid, BracketWidthMm, SizeUnit.Paper)));
                    texts.Add(new Label(pile, new Point2(lane + (LapTextOffMm + (column.TwoLines ? column.ExtraMm / 2 : 0)) * across, -at * up), column.LapText(lap),
                                        column.LapMm, SizeUnit.Paper, LabelAlignment.Centre, Reading, PileRoles.Annotation));
                }
            }

            if (heading && lines.Count > 0)
            {
                // s2:657-658: the title over the highest piece, and the note under it (#1707).
                double left = -TitleOffMm * across;
                double title = top + TitleAboveMm * up, note = top + NoteAboveMm * up;
                if (RebarXSheet2.AboveCutOffMm(size, type) - top / up < HeadingRoomMm)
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
        /// How far right of the first column's line the main bars reach on sheet 2, mm of paper, the 3 mm to their box's edge
        /// aside: their last column and its laps, and the heading where it is drawn and is wider (#1707).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="heading">Whether the heading is drawn.</param>
        /// <param name="size">The project drawing paper.</param>
        internal static double ReachMm(SheetSize size, PileTypeSchedule type, bool heading)
        {
            IReadOnlyList<Column> columns = Columns(size, type);
            if (columns.Count == 0) return 0;
            double right = Right(columns);
            return heading ? Math.Max(right, TitleWidthMm - TitleOffMm) : right;
        }

        // How far right of the first column's line the columns reach, mm.
        private static double Right(IReadOnlyList<Column> columns)
            => columns.Max(column => column.X + (column.Laps.Count > 0 ? LapEdgeMm + column.ExtraMm : BarEdgeMm));

        // A stock bar in its column: left of the column's line or on it, and its words. Its ends are mm of paper under the cut-off.
        private sealed class Piece
        {
            internal CageBar Bar;
            internal bool Left, Top, Foot;             // Top, Foot: whether it reaches the cage's top or its foot
            internal string Words;
            internal double From, To;
        }

        // Bars drawn over one another: a run, and under it the run that laps it, and so on down. X is mm right of the first column's line.
        private sealed class Column
        {
            internal double WordMm = TextMm, LapMm = TextMm;
            internal bool TwoLines;
            internal Dictionary<BarLap, int> Lanes;
            internal double ExtraMm => TwoLines ? 4.5 : (Lanes?.Values.Max() ?? 0) * LaneMm;
            internal double High => Pieces.Min(piece => piece.From);
            internal double Low => Pieces.Max(piece => piece.To) + FootTitleMm - TitleLineMm;
            internal string LapText(BarLap lap) => TwoLines ? lap.Words.Replace(" mm ", "\nmm ") : lap.Words;
            internal double LapWidth(BarLap lap) => DetailParts.Width(LapText(lap)) * LapMm / TextMm;
            internal double X, Gap;                    // Gap: how far left of the line the lapped bars stand
            internal List<Piece> Pieces;
            internal List<BarLap> Laps;
        }

        // The type's columns, left to right (#1772). A run that laps the end of the run above it stands in that run's column, each bar
        // left or right of the one it laps, as the bars of one run do; where two runs lap one, the run of more bars does. A run that
        // only passes alongside has a column of its own. The box the sheet keeps (ReachMm) and the drawing both take them from here.
        private static IReadOnlyList<Column> Columns(SheetSize size, PileTypeSchedule type)
        {
            double down = type.Row.CageLength / RebarXSheet2.CageHeight(size, type);         // the model's mm in a mm of paper, down
            IReadOnlyList<IReadOnlyList<CageBar>> runs = Runs(type);
            IReadOnlyList<BarLap> laps = Laps(type);
            int Count(IReadOnlyList<CageBar> run) => type.Lines.Count(line => line.Bars.Any(bar => bar.Run == run[0].Run));

            var next = new Dictionary<int, IReadOnlyList<CageBar>>();          // by the run above
            var under = new HashSet<int>();
            foreach (IReadOnlyList<CageBar> run in runs)
            {
                IReadOnlyList<CageBar> below = runs.Where(r => !under.Contains(r[0].Run) && r[0].Run != run[0].Run
                                                               && laps.Any(lap => lap.Above.Run == run[0].Run && lap.Below.Run == r[0].Run)
                                                               && r[0].From >= run[run.Count - 1].From)
                                                   .OrderByDescending(Count).FirstOrDefault();
                if (below == null) continue;
                next[run[0].Run] = below;
                under.Add(below[0].Run);
            }

            var columns = new List<Column>();
            double mark = RebarXSheet2.CentringMarkMm(size, type);
            foreach (IReadOnlyList<CageBar> first in runs.Where(run => !under.Contains(run[0].Run)))
            {
                var pieces = new List<Piece>();
                for (IReadOnlyList<CageBar> run = first; run != null; run = next.TryGetValue(run[0].Run, out IReadOnlyList<CageBar> then) ? then : null)
                {
                    List<Piece> added = run.Select(bar => new Piece
                    {
                        Bar = bar, From = bar.From / down, To = bar.To / down, Top = bar.From <= 0, Foot = bar.To >= type.Row.CageLength - 1,
                        // A run's count is its bar lines (s2:667): a full stock bar's PerPile counts every full bar of its lines.
                        Words = BarLabels.Of(new[] { bar.Mark }, Count(run), bar.Bar, type.ShapeReference, null,
                                             type.Bars.First(b => b.Role == BarRole.Longitudinal && b.Mark == bar.Mark).Length),
                    }).ToList();
                    // A run whose bars, or those above, would then have no room for their words beside them has a column of its own.
                    if (pieces.Count > 0 && !HaveRoom(Sided(pieces.Concat(added)), BarGapMm, columns.Count == 0 ? mark : double.NaN))
                    {
                        columns.Add(Alone(pieces, columns.Count == 0 ? mark : double.NaN));
                        pieces.Clear();
                    }
                    pieces.AddRange(added);
                }
                columns.Add(Alone(pieces, columns.Count == 0 ? mark : double.NaN));
            }
            // Where two runs lap one at one depth, its column has the lap once, as the elevation does.
            foreach (Column column in columns)
                column.Laps = laps.Where(lap => column.Pieces.Any(piece => Same(piece.Bar, lap.Below)))
                                  .GroupBy(lap => (lap.From, lap.To, lap.Words)).Select(same => same.First()).ToList();
            // On a long cage of short stock a whole column of lap lengths may be taller than
            // the cage. Use the sheet's smaller lettering only where the normal size cannot fit.
            foreach (Column column in columns)
            {
                double height = column.Pieces.Max(piece => piece.To) - column.Pieces.Min(piece => piece.From);
                if (column.Laps.Sum(lap => DetailParts.Width(lap.Words) + ApartMm) - ApartMm > height)
                {
                    column.LapMm = SmallMm;
                    // If even the small text would overrun the frame, wrap at the units.
                    // Both the drawing and its reserved width include the second line.
                    column.TwoLines = column.Laps.Sum(column.LapWidth) + (column.Laps.Count - 1) * ApartMm > height;
                }
                var words = PlacedWords(column.Pieces, column.Gap, column == columns[0] ? mark : double.NaN);
                if (words.Select((w, i) => words.Skip(i + 1).Any(v => w.Piece.Left == v.Piece.Left &&
                    Math.Abs(w.At - v.At) < (DetailParts.Width(w.Piece.Words) + DetailParts.Width(v.Piece.Words)) / 2)).Any(overlap => overlap))
                    column.WordMm = SmallMm;
            }
            foreach (Column column in columns) AssignLanes(column, down);
            Space(columns, down, mark, BesideWordsMm);
            if (columns.Any(c => c.Lanes != null))
            {
                Column last = columns[columns.Count - 1];
                if (last.X + LapEdgeMm + last.ExtraMm > RebarXSheet2.WidestMainBarsMm(size))
                {
                    foreach (Column column in columns) column.Lanes = null;
                    Space(columns, down, mark, BesideWordsMm);
                }
            }
            // Closer together; and over the frame's mark where that alone keeps the head's and the toe's details side by side. Where even that
            // does not, the toe's detail stands under the head's (#2483), and the words stay off the mark.
            if (columns.Count > 0 && columns[columns.Count - 1].X + LapEdgeMm > RebarXSheet2.WidestMainBarsMm(size)) Space(columns, down, mark, AfterLapMm);
            if (columns.Count > 0 && columns[columns.Count - 1].X + LapEdgeMm > RebarXSheet2.WidestMainBarsMm(size) + PastWidestMm)
            {
                Space(columns, down, double.NaN, AfterLapMm);
                if (Right(columns) >= RebarXSheet2.WidestMainBarsMm(size) + PastWidestMm) Space(columns, down, mark, AfterLapMm);
            }
            return columns;
        }

        // A column's bars, left of its line and on it by turns. The bars on the line have the bars they lap in their words' way, and
        // the bars left of it do not. So the column starts on the side that leaves fewer bars too short for their words there (#1741).
        private static List<Piece> Sided(IEnumerable<Piece> bars)
        {
            List<Piece> pieces = bars.ToList();
            int Short(int side) => pieces.Where((piece, j) => j % 2 == side && !Fits(Clear(pieces, j))).Count();
            int first = Short(1) < Short(0) ? 0 : 1;
            for (int j = 0; j < pieces.Count; j++) pieces[j].Left = j % 2 == first;
            return pieces;
        }

        // The column of these bars: the lapped ones 3.5 mm left of its line, or further where a bar's words need it.
        private static Column Alone(List<Piece> bars, double mark)
        {
            List<Piece> pieces = Sided(bars);
            return new Column { Pieces = pieces, Gap = HaveRoom(pieces, BarGapMm, mark) ? BarGapMm : WideBarGapMm };
        }

        // Whether the bars on one line are apart, and each bar's words stand level with the bar, clear of the bars it laps and of
        // one another.
        private static bool HaveRoom(List<Piece> pieces, double gap, double mark)
        {
            List<(Piece Piece, double At)> words = PlacedWords(pieces, gap, mark);
            bool Apart((Piece Piece, double At) one, (Piece Piece, double At) other)
                => (one.Piece.Left != other.Piece.Left && gap > BarGapMm)
                   || Math.Abs(one.At - other.At) >= (DetailParts.Width(one.Piece.Words) + DetailParts.Width(other.Piece.Words)) / 2 + 1;
            return pieces.Skip(2).Zip(pieces, (bar, before) => bar.From - before.To).All(clear => clear >= ApartMm)
                   && words.Select((one, j) => (pieces[j].Left || Fits(Clear(pieces, j))) && one.At >= one.Piece.From && one.At <= one.Piece.To
                                            && words.Skip(j + 1).All(other => Apart(one, other))).All(fits => fits);
        }

        // The columns' places, each as far right of the one before as what is between them needs; beside is the room after a lap's
        // length that stands at the height of the next column's words.
        private static void Space(List<Column> columns, double down, double mark, double beside)
        {
            // The first column's bars left of its line stand no nearer the frame than 3.5 mm left of where its line would be.
            // Where its words have no place off the centring mark, given in mark, they stand right of the mark's end, 6 mm left of the line.
            if (columns.Count > 0)
            {
                Column first = columns[0];
                bool crossed = !double.IsNaN(mark) && PlacedWords(first.Pieces, first.Gap, mark, first.WordMm)
                                   .Any(w => w.Piece.Left && Math.Abs(w.At + mark) < 0.4 * DetailParts.Width(w.Piece.Words));
                first.X = first.Gap - (crossed ? -0.5 : BarGapMm);
            }
            for (int i = 1; i < columns.Count; i++)
            {
                Column before = columns[i - 1], column = columns[i];
                var words = PlacedWords(column.Pieces, column.Gap, double.NaN, column.WordMm).Select(w => (w.At, Half: DetailParts.Width(w.Piece.Words) / 2)).ToList();
                bool level = PlacedLaps(before, down).Any(lap => words.Any(w => Math.Abs(w.At - lap.At) < w.Half + before.LapWidth(lap.Lap) / 2 + ApartMm));
                column.X = before.X + (before.Laps.Count == 0 ? AfterBarMm : LapReachMm + before.ExtraMm + (level ? beside : AfterLapMm)) + WordsReachMm
                           + (column.Pieces.Any(piece => piece.Left) ? column.Gap : 0);
            }
        }

        private static double Middle(BarLap lap, double down) => (lap.From + lap.To) / 2 / down;

        // A lane must clear both the printed length and its bracket. Try the leftmost lane first.
        private static void AssignLanes(Column column, double down)
        {
            var laps = column.Laps;
            if (laps.Count < 2 || column.LapMm != TextMm || column.TwoLines) return;
            if (!PlacedLaps(column, down).Any(p => Math.Abs(p.At - Middle(p.Lap, down)) >= 0.5)
                && !laps.Skip(1).Where((lap, i) => lap.From < laps[i].To).Any()) return;

            double high = column.High, low = column.Low;
            var lanes = new Dictionary<BarLap, int>();
            var ends = new List<double>();
            foreach (BarLap lap in laps)
            {
                double middle = Middle(lap, down), width = column.LapWidth(lap);
                if (middle - width / 2 < high || middle + width / 2 > low) return;
                double half = Math.Max(width, (lap.To - lap.From) / down) / 2;
                int lane = ends.FindIndex(end => end + ApartMm <= middle - half);
                if (lane < 0)
                {
                    lane = ends.Count;
                    ends.Add(middle + half);
                }
                else ends[lane] = middle + half;
                lanes.Add(lap, lane);
            }
            column.Lanes = lanes;
        }

        // In lanes each length stays at its bracket's middle. Otherwise push lengths apart within
        // the column's limits, leaving room for the heading under the foot (#1707).
        private static IReadOnlyList<(BarLap Lap, double At)> PlacedLaps(Column column, double down)
        {
            if (column.Lanes != null) return column.Laps.Select(lap => (lap, Middle(lap, down))).ToList();
            double[] half = column.Laps.Select(lap => column.LapWidth(lap) / 2).ToArray();
            double[] at = column.Laps.Select(lap => Middle(lap, down)).ToArray();
            double low = column.Low;
            for (int i = at.Length - 1; i >= 0; i--)
            {
                at[i] = Math.Min(at[i], low - half[i]);
                low = at[i] - half[i] - ApartMm;
            }
            // The bottom-up pass can push the first length over MAIN BARS or past the frame.
            double high = column.High;
            for (int i = 0; i < at.Length; i++)
            {
                at[i] = Math.Max(at[i], high + half[i]);
                high = at[i] + half[i] + ApartMm;
            }
            return column.Laps.Select((lap, i) => (lap, at[i])).ToList();
        }

        // Where a bar's words can stand beside it clear of the bars it laps, their middle, mm of paper under the cut-off.
        private static (double High, double Low) Clear(List<Piece> pieces, int j)
        {
            double room = DetailParts.Width(pieces[j].Words) / 2 + 1;
            double high = j > 0 ? Math.Max(pieces[j].From, pieces[j - 1].To) : pieces[j].From;
            double low = j + 1 < pieces.Count ? Math.Min(pieces[j].To, pieces[j + 1].From) : pieces[j].To;
            return (high + room, low - room);
        }

        private static bool Fits((double High, double Low) clear) => clear.High <= clear.Low;

        // Where the words of a column's bars stand, each beside its own bar and never further along than its ends: at the bar's
        // middle, moved to stay between its laps where the bar is on the line and the bars it laps stand in its words' way (#1261),
        // off the frame's centring mark, where mark is given, and off the words before them on its line. The words of a bar that
        // reaches the cage's top do not rise over it, nor those of one that reaches its foot hang under it: the heading or the
        // frame is there.
        private static List<(Piece Piece, double At)> PlacedWords(List<Piece> pieces, double gap, double mark, double size = TextMm)
        {
            var placed = new List<(Piece Piece, double At)>();
            for (int j = 0; j < pieces.Count; j++)
            {
                Piece piece = pieces[j];
                double half = DetailParts.Width(piece.Words) * size / TextMm / 2, room = half + 1;
                bool open = piece.Left || gap > BarGapMm;                                      // no lapped bar in the words' way
                (double High, double Low) clear = open ? (piece.From + room, piece.To - room) : Clear(pieces, j);
                double high = piece.From, low = piece.To, middle = (high + low) / 2;            // the furthest the words' middle goes
                if (Fits(clear)) (high, low) = clear;
                // The width estimate counts spaces as digits. At an open end that excess
                // can leave an entire short piece beyond the printed letters.
                else if (piece.Top) low = Math.Max(low, high += open ? 0.8 * half : half);
                // A shorter run can end above the cage foot. Keep its last label inside
                // the column too, on the side already clear of the preceding bar.
                else if (piece.Foot || (open && j == pieces.Count - 1 && j > 0))
                {
                    double extent = open ? 0.8 * half + 0.5 : half;
                    if (piece.Foot && open && size == SmallMm) extent -= FootTitleMm - TitleLineMm - 1;
                    high = Math.Min(high, low -= extent);
                }
                double wanted = Math.Min(Math.Max(middle, high), low);

                // There, or the nearest place just over or under what is in the way. DetailParts.Width gives these words about a quarter
                // too much, so beside an open bar they may pass its end by a quarter of it, and in print they still end with the bar.
                double slack = open && !piece.Top && !piece.Foot && j < pieces.Count - 1 ? half / 2 : 0;
                var taken = placed.Where(p => p.Piece.Left == piece.Left).Select(p => (p.At, Room: room + DetailParts.Width(p.Piece.Words) * size / TextMm / 2)).ToList();
                if (!double.IsNaN(mark)) taken.Add((-mark, room));
                bool Free(double y) => y >= high - slack && y <= low + slack && taken.All(t => Math.Abs(y - t.At) >= t.Room - 1e-9);
                List<double> free = new[] { wanted }.Concat(taken.SelectMany(t => new[] { t.At - t.Room, t.At + t.Room })).Where(Free)
                                                    .OrderBy(y => Math.Abs(y - wanted)).ToList();
                placed.Add((piece, free.Count > 0 ? free[0] : wanted));
            }
            // The last short piece cannot move past the foot. In a crowded column work back up each side
            // from it, using the same printed extent as at an open end. The bars alternate sides, and in
            // the wide gap there is no lapped bar in the way. Space still clears the frame's centring mark.
            if (size == SmallMm && gap > BarGapMm)
            {
                double Half(Piece p) => 0.8 * DetailParts.Width(p.Words) * size / TextMm / 2;
                for (int j = placed.Count - 3; j >= 0; j--)
                {
                    var here = placed[j];
                    var below = placed[j + 2];
                    double latest = below.At - Half(below.Piece) - 1 - Half(here.Piece);
                    double earliest = here.Piece.From + (here.Piece.Top ? Half(here.Piece) : 0);
                    if (latest < here.At)
                        placed[j] = (here.Piece, Math.Min(here.At, Math.Max(earliest, latest)));
                }
            }
            return placed;
        }

        /// <summary>
        /// The type's longitudinal runs in the core's order (<see cref="CageBar.Run"/>), each its distinct stock bars, top first:
        /// a run's bar lines are cut alike, so they repeat its pieces. The bars of a bundle start, end and are sized together but
        /// are cut apart, each a run and a column of its own (#1501).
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
        /// The type's laps (s2:672-678), as the core gives them on each of its bar lines (<see cref="CageLine.Laps"/>, #1583): two
        /// bars of a run, or two runs, one size or two, where they overlap; each lap once, top first. <see cref="Draw"/> brackets
        /// them beside the bars, and the elevation calls out each (<see cref="ElevationScene"/>).
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <returns>The laps, in order of where they start.</returns>
        internal static IReadOnlyList<BarLap> Laps(PileTypeSchedule type)
        {
            var laps = new List<BarLap>();
            foreach (CageLineLap lap in type.Lines.SelectMany(line => line.Laps))
                if (!laps.Any(one => Same(one.Above, lap.Above) && Same(one.Below, lap.Below)))
                    laps.Add(new BarLap(lap));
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
    /// A lap of a pile type's main bars (<see cref="MainBarsScene.Laps"/>): two bars of a bar line, where they overlap. Its words
    /// are the one place a lap's length and its multiple are written, for the bars beside the pile and the elevation alike.
    /// </summary>
    internal sealed class BarLap
    {
        private readonly CageLineLap _lap;

        internal BarLap(CageLineLap lap) => _lap = lap;

        /// <summary>The bar above: the lap ends where it ends.</summary>
        internal CageBar Above => _lap.Above;

        /// <summary>The bar below: the lap starts at its top.</summary>
        internal CageBar Below => _lap.Below;

        /// <summary>Where the lap starts, mm down from the top of the cage.</summary>
        internal double From => _lap.From;

        /// <summary>Where the lap ends, mm down from the top of the cage.</summary>
        internal double To => _lap.To;

        /// <summary>The lap's words: its length and how many diameters of the bar it is sized by that is (<see cref="BarLabels.Lap"/>).</summary>
        internal string Words => BarLabels.Lap(_lap.Length, _lap.Bar);
    }
}
