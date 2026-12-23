using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Sheet 2's main bars, the column left of the elevation, as a scene of their own (#1314 part a, #1106 T5b part 2). "s2"
    /// is docs/rebarx/pages/2026-12-21-sheet-2-content/build.py (rev 7), main_bars() at s2:651-682. The page measures on paper
    /// in millimetres; the scene stands them in metres at the elevation's scale across (<see cref="RebarXSheet2.ElevationRatioOf"/>),
    /// 1:20 for these types, which have no cap (<see cref="RebarXSheet2.ElevationRatio"/>), and up under the exaggeration
    /// RebarXSheet2 draws the elevation at. The schedules are <see cref="RebarXSheet2Tests"/>' P1() and Type(): every piece is
    /// cut by the core, none by the scene. A capped type's scale is RebarXSheet2Tests' (#1329).
    /// </summary>
    public class MainBarsSceneTests
    {
        private const double Tolerance = 1e-9;

        // A millimetre of paper, in metres at the elevation's 1:20 across: the scale of a type without a cap.
        private const double Across = RebarXSheet2.ElevationRatio / 1000;

        // s2:644, COL_W = 38; s2:643, BAR_GAP = TH = 3.5; s2:669, the words 1.2 mm left of the bar; s2:670, its ring 2.6 mm left
        // of it; s2:674, a lap's bracket 1.5 to 2.5 mm right of the run's line; s2:678, its length 6.2 mm right of it.
        private const double Column = 38 * Across, BarGap = 3.5 * Across, WordsOff = 1.2 * Across, RingOff = 2.6 * Across;
        private const double BracketFrom = 1.5 * Across, BracketTo = 2.5 * Across, LapTextOff = 6.2 * Across;

        // s2:657-658: the title 6 mm left of the first run's line, 11 mm over the highest piece, and its note 6 mm over it.
        private const double TitleOff = 6 * Across, TitleAbove = 11, NoteAbove = 6;

        [Fact]
        public void BarLabels_WriteDecision4sForm_InItsOrder()
        {
            // Round 2, note 4 (#1230 -7905884133), s2:384-387: the mark's number, then its count and bar, then its length, a
            // comma for its thousands.
            Assert.Equal("04 \u00B7 10 H25 \u00B7 L = 12,000", BarLabels.Of("P1-04", "10 H25", 12000));
            Assert.Equal("09 \u00B7 1 H12 @2000 \u00B7 L = 3,456", BarLabels.Of("P1-09", "1 H12 @2000", 3456));

            // A callout may leave an end off, never change the order: a part left out is skipped, the others keep their places.
            Assert.Equal("04 \u00B7 L = 12,000", BarLabels.Of("P1-04", null, 12000));
            Assert.Equal("04 \u00B7 L = 12,000", BarLabels.Of("P1-04", "", 12000));
            Assert.Equal("04 \u00B7 10 H25", BarLabels.Of("P1-04", "10 H25", null));
            Assert.Equal("04", BarLabels.Of("P1-04", null, null));

            // A mark's number is the part after its last dash (s2:271, num()); a mark with no dash is returned whole.
            Assert.Equal("04", BarLabels.Number("P1-04"));
            Assert.Equal("X", BarLabels.Number("X"));

            // A bar's size: the reference's steel letter, H in BS 8666:2005 (#1386, the owner's «H everywhere»).
            Assert.Equal("H25", BarLabels.Bar(25, BarShapeReference.Bs8666Of2005));
            Assert.Equal("H12", BarLabels.Bar(12, BarShapeReference.Bs8666Of2005));

            // Every number in the invariant culture: German writes 3.456 for 3,456 and 16,5 for 16.5.
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal("09 \u00B7 1 H12 @2000 \u00B7 L = 3,456", BarLabels.Of("P1-09", "1 H12 @2000", 3456));
                Assert.Equal("H16.5", BarLabels.Bar(16.5, BarShapeReference.Bs8666Of2005));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Fact]
        public void MainBars_EachPieceIsItsCageBar_FromTheOneSchedule()
        {
            // P1 as s2 draws it, with the 40 diameters' projection into the pile cap (#1324): two runs, both lapped. The page prints
            // its pieces (20, 10, [(-1000.0, 11000.0, 'P1-01'), (9500.0, 18000.0, 'P1-02')]) and
            // (25, 10, [(-1000.0, 11000.0, 'P1-03'), (9500.0, 11500.0, 'P1-04')]).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = Draw(type);
            List<Polyline> pieces = Pieces(scene);

            Assert.Equal(new Point2(0, 0), scene.LocalOrigin);
            Near(RebarXSheet2.ElevationExaggeration(type), scene.VerticalExaggeration);
            Assert.Equal("v1", scene.Version);
            Assert.Equal(new[] { "main-bars", "main-bars.marks", "main-bars.texts" }, scene.Layers.Select(l => l.Id));
            Assert.Equal(PileRoles.Bar(type, 25), scene.Layers.Single(l => l.Id == "main-bars").Role);

            // Four pieces, one line each: the stock bars the core cut, whole.
            Assert.Equal(4, pieces.Count);
            foreach (Polyline piece in pieces)
            {
                Assert.Equal(2, piece.Points.Count);
                Near(piece.Points[0].X, piece.Points[1].X);
                // Every bar line's piece of that mark: ten lines run alike, so ten hold it, all from the same place to the same.
                CageBar[] bars = type.Lines.SelectMany(line => line.Bars).Where(b => b.Mark == piece.Entity.Key).ToArray();
                Assert.Equal(10, bars.Length);
                foreach (CageBar bar in bars)
                {
                    Near(-bar.From / 1000, piece.Points[0].Y);
                    Near(-bar.To / 1000, piece.Points[1].Y);
                }
                // s2:663-664: the line 0.7 mm wide on paper, in the role the elevation gives a bar of its size, its ends plain.
                Assert.Equal(0.7, piece.Stroke.Width);
                Assert.Equal(SizeUnit.Paper, piece.Stroke.Unit);
                Assert.Equal(LineKind.Solid, piece.Stroke.Kind);
                Assert.Equal("drawing.bar.1", piece.Stroke.Role);
                Assert.False(piece.Closed);
            }

            // The runs stand 38 mm apart, the first on the scene's origin (s2:661), and a lapped bar 3.5 mm left of its run's
            // line (s2:663).
            Near(0, Piece(pieces, "P1-01").Points[0].X);
            Near(-BarGap, Piece(pieces, "P1-02").Points[0].X);
            Near(Column, Piece(pieces, "P1-03").Points[0].X);
            Near(Column - BarGap, Piece(pieces, "P1-04").Points[0].X);
            Near(1.0, Piece(pieces, "P1-01").Points[0].Y);
            Near(-11.0, Piece(pieces, "P1-01").Points[1].Y);

            // The marks drawn are the schedule's longitudinal marks, each once: the one schedule's, which holds the projection, not
            // a schedule run again (#1324).
            Assert.Equal(
                type.Bars.Where(b => b.Role == BarRole.Longitudinal).Select(b => b.Mark).OrderBy(m => m, StringComparer.Ordinal),
                pieces.Select(p => p.Entity.Key).OrderBy(m => m, StringComparer.Ordinal));

            // The highest piece starts in the pile cap, above the cut-off, by the projection: 40 diameters of H25.
            double highest = pieces.Max(p => p.Points[0].Y);
            Assert.True(highest > 0);
            Near(40 * 25 / 1000.0, highest);
        }

        [Fact]
        public void MainBars_EachPieceIsLabelledInDecision4sForm()
        {
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            double exaggeration = RebarXSheet2.ElevationExaggeration(type);
            Scene scene = Draw(type);
            List<Label> texts = scene.Layers.Single(l => l.Id == "main-bars.texts").Primitives.OfType<Label>().ToList();
            List<Primitive> marks = scene.Layers.Single(l => l.Id == "main-bars.marks").Primitives.ToList();

            foreach (Polyline piece in Pieces(scene))
            {
                ScheduleBar bar = type.Bars.Single(b => b.Mark == piece.Entity.Key);
                // A run's count is its last piece's bar's: 10 in either of P1's runs.
                int count = type.Bars.Last(b => b.Role == BarRole.Longitudinal && b.From == bar.From && b.To == bar.To).PerPile;
                string words = BarLabels.Of(bar.Mark, count + " " + BarLabels.Bar(bar.Bar, BarShapeReference.Bs8666Of2005), bar.Length);

                // Exactly one label of 3.5 mm stands for the piece, and it says its words.
                Label label = Assert.Single(scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Size == 3.5 && l.Entity == piece.Entity);
                Assert.Equal(words, label.Text);
                // s2:669: reading from below, its bottom 1.2 mm left of the bar's line, at the piece's middle depth.
                Assert.Equal(SizeUnit.Paper, label.Unit);
                Assert.Equal(LabelAlignment.BottomCentre, label.Alignment);
                Assert.Equal(Math.PI / 2, label.Angle);
                Assert.Equal(PileRoles.Annotation, label.Role);
                double middle = (piece.Points[0].Y + piece.Points[1].Y) / 2;
                Near(piece.Points[0].X - WordsOff, label.Anchor.X);
                Near(middle, label.Anchor.Y);

                // s2:668, :670-671: its mark in a ring 7.2 mm across, 2.6 mm left of the line, 5.5 mm over its words' top end, which
                // stands half the words' length over their middle: 0.6 em a character at 3.5 mm.
                Marker ring = Assert.Single(marks.OfType<Marker>(), m => m.Entity == piece.Entity);
                Assert.Equal(MarkerKind.Ring, ring.Kind);
                Assert.Equal(7.2, ring.Size);
                Assert.Equal(SizeUnit.Paper, ring.Unit);
                Assert.Equal(PileRoles.Annotation, ring.Role);
                Near(piece.Points[0].X - RingOff, ring.Point.X);
                Near(middle + (label.Text.Length * 0.6 * 3.5 / 2 + 5.5) * Across / exaggeration, ring.Point.Y);
                Assert.True(ring.Point.Y > label.Anchor.Y, "the ring stands over the words, up the page");
                Label number = Assert.Single(marks.OfType<Label>(), l => l.Entity == piece.Entity);
                Assert.Equal(BarLabels.Number(bar.Mark), number.Text);
                Assert.Equal(2.5, number.Size);
                Assert.Equal(LabelAlignment.Centre, number.Alignment);
                Assert.Equal(0, number.Angle);
                Assert.Equal(ring.Point, number.Anchor);
            }

            // s2:667's words for P1: the mark's number, the run's lines and bar, and the stock bar's length.
            Assert.Equal(
                new[] { "01 \u00B7 10 H25 \u00B7 L = 12,000", "02 \u00B7 10 H25 \u00B7 L = 8,500", "03 \u00B7 10 H25 \u00B7 L = 12,000", "04 \u00B7 10 H25 \u00B7 L = 2,000" },
                texts.Where(l => l.Alignment == LabelAlignment.BottomCentre).Select(l => l.Text));

            // s2:657-658: the title and its note over the highest piece, which starts 1,000 mm above the cut-off, 6 mm left of the
            // first run's line, standing for the type.
            Label title = Assert.Single(texts, l => l.Text == "MAIN BARS");
            Assert.Equal(5, title.Size);
            Assert.Equal(new EntityRef(PileEntities.Type, "P1"), title.Entity);
            Assert.Equal(LabelAlignment.BottomLeft, title.Alignment);
            Near(-TitleOff, title.Anchor.X);
            Near(1.0 + TitleAbove * Across / exaggeration, title.Anchor.Y);
            Label note = Assert.Single(texts, l => l.Text == "LENGTHS TO THE ELEVATION'S SCALE");
            Assert.Equal(2.5, note.Size);
            Assert.Equal(new EntityRef(PileEntities.Type, "P1"), note.Entity);
            Assert.Equal(LabelAlignment.BottomLeft, note.Alignment);
            Near(-TitleOff, note.Anchor.X);
            Near(1.0 + NoteAbove * Across / exaggeration, note.Anchor.Y);
        }

        // Past 1:20, each ring keeps its 5.5 mm of paper over its words' top end, and the title and its note keep their 11 and
        // 6 mm over the highest piece, at the type's own scale across (#1329). D1500 on an 18 m cage under a 1500 cap is drawn at
        // 1:37.07. A gap left at 1:20 would print 20/37.07 as tall: 5.9 mm for the title, and a ring 8.6 mm inside its own words
        // (#1462's tests review, MUST-1 and its second round).
        [Fact]
        public void Past_1_to_20_the_rings_the_title_and_its_note_keep_their_paper_gaps_at_the_types_scale()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(1500, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, cap: 1500);
            double ratio = RebarXSheet2.ElevationRatioOf(type);
            Assert.InRange(ratio, 37.07, 37.08);
            double up = ratio / 1000 / RebarXSheet2.ElevationExaggeration(type);      // a millimetre of paper, upwards, in metres

            Scene scene = Draw(type);
            List<Label> texts = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
            List<Marker> rings = scene.Layers.SelectMany(l => l.Primitives).OfType<Marker>().ToList();
            List<Polyline> pieces = Pieces(scene);
            Assert.NotEmpty(pieces);
            foreach (Polyline piece in pieces)
            {
                Label words = Assert.Single(texts, l => l.Entity == piece.Entity && l.Alignment == LabelAlignment.BottomCentre);
                Marker ring = Assert.Single(rings, m => m.Entity == piece.Entity);
                double middle = (piece.Points[0].Y + piece.Points[1].Y) / 2;
                Near(middle + (words.Text.Length * 0.6 * 3.5 / 2 + 5.5) * up, ring.Point.Y);
            }
            double top = pieces.SelectMany(p => p.Points).Max(p => p.Y);
            // One run's heading (#1707): 14 mm left of its line, the note on two lines and the title one line of it, 3.35 mm, higher.
            Label title = Assert.Single(texts, l => l.Text == "MAIN BARS"), note = Assert.Single(texts, l => l.Text == "LENGTHS TO THE\nELEVATION'S SCALE");
            Near(top + (TitleAbove + 3.35) * up, title.Anchor.Y);
            Near(top + NoteAbove * up, note.Anchor.Y);
            Near(-14 * ratio / 1000, title.Anchor.X);
            Near(-14 * ratio / 1000, note.Anchor.X);
        }

        [Fact]
        public void MainBars_ALapIsBracketed_AndWritesItsLength()
        {
            // P1's runs are each longer than one 12 m stock bar: two pieces each, the lower one starting a lap, 1,500 mm (60
            // diameters), above the upper one's end. One bracket per lap, with its length along it (s2:672-678).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Layer texts = Draw(type).Layers.Single(l => l.Id == "main-bars.texts");
            List<Polyline> brackets = texts.Primitives.OfType<Polyline>().ToList();
            List<Label> lengths = texts.Primitives.OfType<Label>().Where(l => l.Alignment == LabelAlignment.Centre).ToList();

            Assert.Equal(2, brackets.Count);
            // The first run's lap: from the lower bar's top, 9,500 down, to the upper one's end, 11,000 down, 1.5 to 2.5 mm right of
            // the run's line; the second run's, 38 mm on.
            Points(brackets[0], (BracketFrom, -9.5), (BracketTo, -9.5), (BracketTo, -11), (BracketFrom, -11));
            Points(brackets[1], (Column + BracketFrom, -9.5), (Column + BracketTo, -9.5), (Column + BracketTo, -11), (Column + BracketFrom, -11));
            foreach (Polyline bracket in brackets)
            {
                Assert.Equal(0.3, bracket.Stroke.Width);
                Assert.Equal(SizeUnit.Paper, bracket.Stroke.Unit);
                Assert.Equal(LineKind.Solid, bracket.Stroke.Kind);
                Assert.Equal(PileRoles.Annotation, bracket.Stroke.Role);
                Assert.False(bracket.Closed);
            }

            // s2:647-648: the lap's length in millimetres, and how many bar diameters it is, 6.2 mm right of the run's line at
            // the lap's middle depth, 10,250 down.
            Assert.Equal(new[] { "LAP 1500 mm (60d)", "LAP 1500 mm (60d)" }, lengths.Select(l => l.Text));
            double[,] at = { { LapTextOff, -10.25 }, { Column + LapTextOff, -10.25 } };
            for (int i = 0; i < lengths.Count; i++)
            {
                Assert.Equal(3.5, lengths[i].Size);
                Assert.Equal(SizeUnit.Paper, lengths[i].Unit);
                Assert.Equal(Math.PI / 2, lengths[i].Angle);
                Assert.Equal(PileRoles.Annotation, lengths[i].Role);
                Near(at[i, 0], lengths[i].Anchor.X);
                Near(at[i, 1], lengths[i].Anchor.Y);
            }

            // One bracket, and one length, for each lap and no other: over every way the type's bar lines run, each stock bar that
            // follows another makes one, of the two cage bars' overlap. A run of one bar has none: the three runs below end in one.
            foreach (PileTypeSchedule other in new[] { type, ThreeRuns() })
            {
                Layer layer = Draw(other).Layers.Single(l => l.Id == "main-bars.texts");
                string[] laps = other.Lines
                    .Select(line => string.Join("|", line.Bars.Select(b => b.Mark)))        // each way of running, once
                    .Distinct()
                    .SelectMany(key => key.Split('|').Zip(key.Split('|').Skip(1), (above, below) => Lap(other, above, below)))
                    .ToArray();
                Assert.Equal(laps.OrderBy(t => t, StringComparer.Ordinal), layer.Primitives.OfType<Label>().Where(l => l.Alignment == LabelAlignment.Centre).Select(l => l.Text).OrderBy(t => t, StringComparer.Ordinal));
                Assert.Equal(laps.Length, layer.Primitives.OfType<Polyline>().Count());
            }
        }

        [Fact]
        public void MainBars_ARunsCount_IsItsLastPieces()
        {
            // A 30 m run of 10 H25 is cut into two full 12 m stock bars and a last one. The full bar's PerPile counts both of its
            // pieces in each of the 10 lines, 20; the last bar's is 10. Every piece's words print the run's count, its last piece's.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1200, 30000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) });
            ScheduleBar[] bars = type.Bars.Where(b => b.Role == BarRole.Longitudinal).ToArray();
            Assert.Equal(new[] { 20, 10 }, bars.Select(b => b.PerPile));

            Scene scene = Draw(type);
            Assert.Equal(3, Pieces(scene).Count);                    // 01 twice, then 02
            List<Label> words = scene.Layers.Single(l => l.Id == "main-bars.texts").Primitives.OfType<Label>()
                                     .Where(l => l.Size == 3.5 && l.Alignment == LabelAlignment.BottomCentre).ToList();
            Assert.Equal(3, words.Count);
            Assert.All(words, label => Assert.Contains(" \u00B7 10 H25 \u00B7 ", label.Text));
        }

        [Fact]
        public void MainBars_ARunWithNoPiece_IsRefused()
        {
            // The core cuts every run it schedules, so no pile type built through it has a run without a piece. The one way the scene
            // meets one is bar lines without the run's bars: it refuses the run, naming it, rather than drawing a column without bars.
            ScheduleBar[] run = RebarXSheet2Tests.P1().Bars.Where(b => b.Role == BarRole.Longitudinal).Take(2).ToArray();
            Assert.Equal(new[] { "P1-01", "P1-02" }, run.Select(b => b.Mark));

            var refused = Assert.Throws<InvalidOperationException>(() => MainBarsScene.Pieces(run, Array.Empty<CageLine>()));
            Assert.Contains("P1-01", refused.Message);
            Assert.Contains("P1-02", refused.Message);
        }

        // The scene as RebarXSheet2 draws it: under the elevation's exaggeration on the sheet.
        private static Scene Draw(PileTypeSchedule type)
            => MainBarsScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(type));

        // Three longitudinal runs: the first two longer than one stock bar, the third 7.5 m, one bar (s2:441).
        private static PileTypeSchedule ThreeRuns()
            => RebarXSheet2Tests.Type(1200, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 30, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 20, 25),
                        new LongitudinalZoneRow(2, "P1", 12000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });

        // s2:647-648, lap_text(): a lap's length from the two cage bars that make it, the upper one's end less the lower one's start.
        private static string Lap(PileTypeSchedule type, string above, string below)
        {
            CageBar upper = type.Lines.SelectMany(line => line.Bars).First(b => b.Mark == above);
            CageBar lower = type.Lines.SelectMany(line => line.Bars).First(b => b.Mark == below);
            double length = Math.Round(upper.To - lower.From);
            return "LAP " + length.ToString("0", CultureInfo.InvariantCulture) + " mm ("
                   + (length / lower.Bar).ToString("g", CultureInfo.InvariantCulture) + "d)";
        }

        private static List<Polyline> Pieces(Scene scene)
            => scene.Layers.Single(l => l.Id == "main-bars").Primitives.OfType<Polyline>().ToList();

        private static Polyline Piece(List<Polyline> pieces, string mark) => Assert.Single(pieces, p => p.Entity.Key == mark);

        private static void Points(Polyline line, params (double X, double Y)[] expected)
        {
            Assert.Equal(expected.Length, line.Points.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Near(expected[i].X, line.Points[i].X);
                Near(expected[i].Y, line.Points[i].Y);
            }
        }

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - Tolerance, expected + Tolerance);
    }
}
