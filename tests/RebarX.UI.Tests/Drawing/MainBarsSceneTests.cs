using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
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

        // #1772: P1's two lapped runs 24.8 mm apart, 9.3 for the first's laps, 6 clear, 6 for the second's words and 3.5 for its lapped bar; s2:643, BAR_GAP = TH = 3.5; s2:669, the words 1.2 mm left of the bar; s2:674, a lap's bracket 1.5
        // to 2.5 mm right of the run's line; s2:678, its length 6.2 mm right of it.
        private const double Column = 24.8 * Across, BarGap = 3.5 * Across, WordsOff = 1.2 * Across;
        private const double BracketFrom = 1.5 * Across, BracketTo = 2.5 * Across, LapTextOff = 6.2 * Across;

        // s2:657-658: the title 14 mm left of the first run's line, 10.5 mm over the highest piece, and its note 2 mm over it.
        private const double TitleOff = 14 * Across, TitleAbove = 10.5, NoteAbove = 2;

        [Fact]
        public void BarLabels_WriteDecision4sForm_InItsOrder()
        {
            // Round 2, note 4 (#1230 -7905884133), s2:384-387: the mark's number, then its count and bar, then its length without grouping.
            Assert.Equal("(04) 10 H25 \u00B7 L = 12000", BarLabels.Of("P1-04", "10 H25", 12000));
            Assert.Equal("(09) 1 H12 @2000 \u00B7 L = 3456", BarLabels.Of("P1-09", "1 H12 @2000", 3456));

            // A callout may leave an end off, never change the order: a part left out is skipped, the others keep their places.
            Assert.Equal("(04) L = 12000", BarLabels.Of("P1-04", null, 12000));
            Assert.Equal("(04) L = 12000", BarLabels.Of("P1-04", "", 12000));
            Assert.Equal("(04) 10 H25", BarLabels.Of("P1-04", "10 H25", null));
            Assert.Equal("(04)", BarLabels.Of("P1-04", null, null));

            // A mark's number is the part after its last dash (s2:271, num()); a mark with no dash is returned whole.
            Assert.Equal("04", BarLabels.Number("P1-04"));
            Assert.Equal("X", BarLabels.Number("X"));

            // In a title, three or more numbers that follow one another are written as a range (#1222); two, or others, in full.
            Assert.Equal("03, 04", BarLabels.Numbers(new[] { "P1-03", "P1-04" }));
            Assert.Equal("03\u201310", BarLabels.Numbers(Enumerable.Range(3, 8).Select(n => "P1-" + n.ToString("00", CultureInfo.InvariantCulture))));
            Assert.Equal("01, 03\u201305, 09, X", BarLabels.Numbers(new[] { "P1-01", "P1-03", "P1-04", "P1-05", "P1-09", "X" }));

            // A bar's size: the reference's steel letter, H in BS 8666:2005 (#1386, the owner's «H everywhere»).
            Assert.Equal("H25", BarLabels.Bar(25, BarShapeReference.Bs8666Of2005));
            Assert.Equal("H12", BarLabels.Bar(12, BarShapeReference.Bs8666Of2005));

            // Every number in the invariant culture: German writes 16,5 for 16.5.
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal("(09) 1 H12 @2000 \u00B7 L = 3456", BarLabels.Of("P1-09", "1 H12 @2000", 3456));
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
            // (25, 10, [(-1000.0, 11000.0, 'P1-01'), (9500.0, 11500.0, 'P1-03')]).
            PileTypeSchedule type = RebarXSheet2Tests.P1();
            Scene scene = Draw(type);
            List<Polyline> pieces = Pieces(scene);

            Assert.Equal(new Point2(0, 0), scene.LocalOrigin);
            Near(RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), scene.VerticalExaggeration);
            Assert.Equal("v1", scene.Version);
            // No circled mark, and no layer for one: the words give the mark (the owner on case 01's print, #1734).
            Assert.Equal(new[] { "main-bars", "main-bars.texts" }, scene.Layers.Select(l => l.Id));
            Assert.Empty(scene.Layers.SelectMany(l => l.Primitives).OfType<Marker>());
            Assert.Equal(PileRoles.Bar(type, 25), scene.Layers.Single(l => l.Id == "main-bars").Role);

            // Four pieces, one line each: the stock bars the core cut, whole.
            Assert.Equal(4, pieces.Count);
            foreach (Polyline piece in pieces)
            {
                Assert.Equal(2, piece.Points.Count);
                Near(piece.Points[0].X, piece.Points[1].X);
                // Every bar line's piece of that mark: ten lines run alike, so ten hold it, all from the same place to the same.
                CageBar[] bars = type.Lines.SelectMany(line => line.Bars).Where(b => b.Mark == piece.Entity.Key && b.Run == (piece.Points[0].X < Column / 2 ? 1 : 2)).ToArray();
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

            // The runs stand 24.8 mm apart, the first on the scene's origin (s2:661), and a lapped bar 3.5 mm left of its run's
            // line (s2:663).
            Near(0, pieces.First(p => p.Entity.Key == "P1-01").Points[0].X);
            Near(-BarGap, Piece(pieces, "P1-02").Points[0].X);
            Near(Column, pieces.Last(p => p.Entity.Key == "P1-01").Points[0].X);
            Near(Column - BarGap, Piece(pieces, "P1-03").Points[0].X);
            Near(1.0, pieces.First(p => p.Entity.Key == "P1-01").Points[0].Y);
            Near(-11.0, pieces.First(p => p.Entity.Key == "P1-01").Points[1].Y);

            // The marks drawn are the longitudinal placements' marks: the one schedule's, which holds the projection, not
            // a schedule run again (#1324).
            Assert.Equal(
                type.Placements.Where(b => b.Role == BarRole.Longitudinal).Select(b => b.Mark).OrderBy(m => m, StringComparer.Ordinal),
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
            double exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            Scene scene = Draw(type);
            List<Label> texts = scene.Layers.Single(l => l.Id == "main-bars.texts").Primitives.OfType<Label>().ToList();

            foreach (Polyline piece in Pieces(scene))
            {
                BarPlacement bar = type.Placements.Single(b => b.Mark == piece.Entity.Key && b.Run == (piece.Points[0].X < Column / 2 ? 1 : 2));
                // A run's count is its last piece's bar's: 10 in either of P1's runs.
                int count = type.Placements.Last(b => b.Role == BarRole.Longitudinal && b.From == bar.From && b.To == bar.To).PerPile;
                string words = BarLabels.Of(bar.Mark, count + " " + BarLabels.Bar(bar.Bar.Bar, BarShapeReference.Bs8666Of2005), bar.Bar.Length);

                // Exactly one label stands for the piece, and it says its words: its mark is not written a second time (#1734).
                Label label = Assert.Single(scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Entity == piece.Entity && Math.Abs(l.Anchor.X + WordsOff - piece.Points[0].X) < 1e-9);
                Assert.Equal(3.5, label.Size);
                Assert.Equal(words, label.Text);
                // s2:669: reading from below, its bottom 1.2 mm left of the bar's line, at the piece's middle depth, but
                // where the lowest bar is shorter than its words, whose foot then stands at its foot, clear of the heading's place.
                Assert.Equal(SizeUnit.Paper, label.Unit);
                Assert.Equal(LabelAlignment.BottomCentre, label.Alignment);
                Assert.Equal(Math.PI / 2, label.Angle);
                Assert.Equal(PileRoles.Annotation, label.Role);
                double middle = (piece.Points[0].Y + piece.Points[1].Y) / 2;
                Near(piece.Points[0].X - WordsOff, label.Anchor.X);
                if (piece.Entity.Key == "P1-03") Assert.InRange(label.Anchor.Y, middle, piece.Points[0].Y);
                else Near(middle, label.Anchor.Y);
            }

            // s2:667's words for P1: the mark's number, the run's lines and bar, and the stock bar's length.
            Assert.Equal(
                new[] { "(01) 10 H25 \u00B7 L = 12000", "(02) 10 H25 \u00B7 L = 8500", "(01) 10 H25 \u00B7 L = 12000", "(03) 10 H25 \u00B7 L = 2000" },
                texts.Where(l => l.Alignment == LabelAlignment.BottomCentre).Select(l => l.Text));

            // s2:657-658: the title and its note over the highest piece, which starts 1,000 mm above the cut-off, 14 mm left of the
            // first run's line, standing for the type.
            Label title = Assert.Single(texts, l => l.Text == "MAIN BARS");
            Assert.Equal(5, title.Size);
            Assert.Equal(new EntityRef(PileEntities.Type, "P1"), title.Entity);
            Assert.Equal(LabelAlignment.BottomLeft, title.Alignment);
            Near(-TitleOff, title.Anchor.X);
            Near(1.0 + TitleAbove * Across / exaggeration, title.Anchor.Y);
            Label note = Assert.Single(texts, l => l.Text == "LENGTHS TO THE\nELEVATION'S SCALE");
            Assert.Equal(2.5, note.Size);
            Assert.Equal(new EntityRef(PileEntities.Type, "P1"), note.Entity);
            Assert.Equal(LabelAlignment.BottomLeft, note.Alignment);
            Near(-TitleOff, note.Anchor.X);
            Near(1.0 + NoteAbove * Across / exaggeration, note.Anchor.Y);
        }

        // Past 1:20, the title and its note keep their 10.5 and 2 mm over the highest piece, at the type's own scale across (#1329).
        // D1500 on an 18 m cage under a 1500 cap is drawn at 1:37.07. A gap left at 1:20 would print 20/37.07 as tall: 5.9 mm for
        // the title (#1462's tests review, MUST-1 and its second round).
        [Fact]
        public void Past_1_to_20_the_title_and_its_note_keep_their_paper_gaps_at_the_types_scale()
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(1500, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, cap: 1500);
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type);
            Assert.InRange(ratio, 37.07, 37.08);
            double up = ratio / 1000 / RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);      // a millimetre of paper, upwards, in metres

            Scene scene = Draw(type);
            List<Label> texts = scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToList();
            List<Polyline> pieces = Pieces(scene);
            Assert.NotEmpty(pieces);
            double top = pieces.SelectMany(p => p.Points).Max(p => p.Y);
            // One run's heading (#1707): 14 mm left of its line.
            Label title = Assert.Single(texts, l => l.Text == "MAIN BARS"), note = Assert.Single(texts, l => l.Text == "LENGTHS TO THE\nELEVATION'S SCALE");
            Near(top + TitleAbove * up, title.Anchor.Y);
            Near(top + NoteAbove * up, note.Anchor.Y);
            Near(-14 * ratio / 1000, title.Anchor.X);
            Near(-14 * ratio / 1000, note.Anchor.X);
        }

        [Fact]
        public void MainBars_ARunThatLapsTheOneAbove_StandsBesideIt_WithTheLapsLength()
        {
            // docs/rebarx/cases/04-smaller-bars-below: 12 H25 to 5 m over 12 H20. The owner: «المسافة بين تفريد الاسياخ كبيرة جدا
            // طول الووصلة مش مذكور» (#1772). The H20 stands 3.5 mm left of the H25 it laps, with the lap bracketed and its length
            // written in the bar it is sized by, the larger (#1583).
            PileTypeSchedule type = RebarXSheet2Tests.Type(1200, 9000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25), new LongitudinalZoneRow(1, "P1", 5000, 9000, 12, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) });
            double across = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / 1000;
            Scene scene = Draw(type);
            List<Polyline> pieces = Pieces(scene);
            Near(0, Piece(pieces, "P1-01").Points[0].X);
            Near(-3.5 * across, Piece(pieces, "P1-02").Points[0].X);
            List<Primitive> texts = scene.Layers.Single(l => l.Id == "main-bars.texts").Primitives.ToList();
            Assert.Equal("LAP 1500 mm (60d)", Assert.Single(texts.OfType<Label>(), l => l.Text.StartsWith("LAP", StringComparison.Ordinal)).Text);
            Points(Assert.Single(texts.OfType<Polyline>()), (1.5 * across, -5), (2.5 * across, -5), (2.5 * across, -6.5), (1.5 * across, -6.5));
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
            // the run's line; the second run's, 24.8 mm on.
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
            Assert.All(words, label => Assert.Contains(" 10 H25 \u00B7 ", label.Text));
        }

        /// <summary>Case 16 with staggered laps. Mark 05 ends above the cage foot in its own column.</summary>
        [Theory]
        [InlineData(24900)]
        [InlineData(46100)] // Same short piece at a smaller drawing scale.
        public void BundledBars_ShortLastLabelClearsBarsAndStaysInItsColumn(int cage)
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125,
                    embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "TP1", 1000, 100, cage, 1) },
                new[] { new LongitudinalZoneRow(0, "TP1", 0, 20900, 26, 32, 2),
                        new LongitudinalZoneRow(1, "TP1", 20900, cage, 13, 32) },
                new[] { new SpiralZoneRow(0, "TP1", 0, 20900, 16, 150), new SpiralZoneRow(1, "TP1", 20900, cage, 12, 150) },
                new[] { new RingZoneRow(0, "TP1", 0, cage, 20, 2000) },
                new[] { new PileRow(0, "P1", "TP1", 0, 0, -2, -2.1 - cage / 1000.0, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 2500) })).Types.Single();
            var bars = RebarXSheet2Tests.SheetOf(type).Find(RebarXSheet2.MainBarsSlot);
            var pieces = Pieces(bars.Scene);
            var last = Piece(pieces, "TP1-04");
            Near(1.4, last.Points[0].Y - pieces.Last(p => p.Entity.Key == "TP1-01").Points[1].Y);
            var labels = bars.Scene.Layers.Last().Primitives.OfType<Label>().ToArray();
            var shortLabel = Assert.Single(labels, l => l.Text == "(04) 13 H32 \u00B7 L = 3225");
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var lines = pieces.Select(p => Bounds.Of(p.Points.Select(pt => bars.Transform.ToPaper(pt)))
                .Inflate(p.Stroke.Width / 2, p.Stroke.Width / 2)).ToArray();
            foreach (var label in labels.Where(l => l.Alignment != LabelAlignment.BottomLeft))
            {
                Bounds box = RebarXSheet2Tests.OnPaper(bars, label, font);
                Assert.True(bars.Paper.Contains(box), label.Text);
                var others = labels.Where(l => l != label).Select(l => RebarXSheet2Tests.OnPaper(bars, l, font));
                Assert.All(lines.Concat(others), b => Assert.True(box.MaxX < b.MinX || b.MaxX < box.MinX ||
                    box.MaxY < b.MinY || b.MaxY < box.MinY, label.Text));
            }
            double foot = bars.Transform.ToPaper(last.Points[1]).Y;
            double clearance = RebarXSheet2Tests.OnPaper(bars, shortLabel, font).MinY - foot;
            Assert.True(clearance >= 0, $"Mark 04 clearance at the column foot: {clearance:F2} mm");
        }

        private static PileTypeSchedule CloseLaps(bool wide = false)
        {
            int[] ends = { 3500, 8500, 10000, 11000, 15000 };
            int[] sizes = { 25, 32, 25, 20, 16 };
            int[] counts = { 36, 32, 32, 28, 24 };
            var zones = ends.Select((end, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : ends[i - 1], end,
                wide ? counts[i] : 24, sizes[i])).ToArray();
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 60, 25, roundAsCode: false, cover: 100, projection: 40,
                    embedment: 75, bottomCover: 0, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 2200, 100, 15000, 1) }, zones,
                new[] { new SpiralZoneRow(0, "P1", 0, 15000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 15000, 20, 2000) },
                new[] { new PileRow(0, "P1", "P1", 0, 0, -2.5, -17.5, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 1000) })).Types.Single();
        }

        /// <summary>Close lengths stay beside their own brackets.</summary>
        [Fact]
        public void CloseLaps_MoveBracketAndLengthTogether()
        {
            var type = CloseLaps();
            var all = Draw(type).Layers.Last().Primitives;
            var brackets = all.OfType<Polyline>().ToArray();
            var labels = all.OfType<Label>().Where(l => l.Alignment == LabelAlignment.Centre).ToArray();
            Assert.Equal(new[] { "LAP 1500 mm (60d)", "LAP 1200 mm (60d)" }, labels.Skip(2).Select(l => l.Text));
            double across = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / 1000;
            Near(8.5, (brackets[3].Points[0].X - brackets[2].Points[0].X) / across);
            Near(8.5, (labels[3].Anchor.X - labels[2].Anchor.X) / across);
            Near(40.5, MainBarsScene.ReachMm(SheetSize.A1, type, false));
        }

        /// <summary>Each scheduled lap has one bracket and its own centred length.</summary>
        [Fact]
        public void CloseLaps_EveryLengthIsAtItsBracketsMiddle()
        {
            var type = CloseLaps();
            var all = Draw(type).Layers.Last().Primitives;
            var brackets = all.OfType<Polyline>().ToArray();
            var labels = all.OfType<Label>().Where(l => l.Alignment == LabelAlignment.Centre).ToArray();
            var laps = MainBarsScene.Laps(type);
            Assert.Equal(laps.Count, brackets.Length);
            Assert.Equal(laps.Count, labels.Length);
            double across = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / 1000;
            double[] columns = { 0, 0, 24.8, 33.3 };
            for (int i = 0; i < laps.Count; i++)
            {
                double x = columns[i], top = -laps[i].From / 1000, bottom = -laps[i].To / 1000;
                Points(brackets[i], ((x + 1.5) * across, top), ((x + 2.5) * across, top),
                    ((x + 2.5) * across, bottom), ((x + 1.5) * across, bottom));
                Assert.Equal(laps[i].Words, labels[i].Text);
                Near((x + 6.2) * across, labels[i].Anchor.X);
                Near((top + bottom) / 2, labels[i].Anchor.Y);
            }
        }

        /// <summary>Printed lap lengths clear all lines and other text.</summary>
        [Fact]
        public void CloseLaps_LengthsHaveClearBoxes()
        {
            var bars = RebarXSheet2Tests.SheetOf(CloseLaps()).Find(RebarXSheet2.MainBarsSlot);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var all = bars.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
            var lines = all.OfType<Polyline>().Select(p => Bounds.Of(p.Points.Select(pt => bars.Transform.ToPaper(pt)))
                .Inflate(p.Stroke.Width / 2, p.Stroke.Width / 2)).ToArray();
            var labels = all.OfType<Label>().ToArray();
            foreach (var length in labels.Where(l => l.Alignment == LabelAlignment.Centre))
            {
                Bounds box = RebarXSheet2Tests.OnPaper(bars, length, font);
                var others = labels.Where(l => l != length).Select(l => RebarXSheet2Tests.OnPaper(bars, l, font));
                Assert.All(lines.Concat(others), b => Assert.True(box.MaxX < b.MinX || b.MaxX < box.MinX ||
                    box.MaxY < b.MinY || b.MaxY < box.MinY, length.Text));
            }
        }

        /// <summary>Two widely spaced stock laps keep their original positions.</summary>
        [Fact]
        public void FarLaps_KeepTheirPlaces()
        {
            var far = RebarXSheet2Tests.Type(2200, 30000, new[] { new LongitudinalZoneRow(0, "P1", 0, 30000, 24, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) });
            var scene = Draw(far);
            var bars = Pieces(scene);
            Points(bars[0], (0, 1), (0, -11));
            const double across = 0.025;
            Points(bars[1], (-3.5 * across, -9.5), (-3.5 * across, -21.5));
            Points(bars[2], (0, -20), (0, -30));
            var all = scene.Layers.Last().Primitives;
            var brackets = all.OfType<Polyline>().ToArray();
            const double from = 1.5 * across, to = 2.5 * across;
            Points(brackets[0], (from, -9.5), (to, -9.5), (to, -11), (from, -11));
            Points(brackets[1], (from, -20), (to, -20), (to, -21.5), (from, -21.5));
            var labels = all.OfType<Label>().Where(l => l.Alignment == LabelAlignment.Centre).ToArray();
            Assert.Equal(new[] { -10.25, -20.75 }, labels.Select(l => Math.Round(l.Anchor.Y, 9)));
            Assert.All(labels, l => Near(6.2 * across, l.Anchor.X));
        }

        /// <summary>A crowded layout keeps the old compact spacing when lanes exceed the sheet limit.</summary>
        [Fact]
        public void WideColumns_DropLanesBeforeCompacting()
        {
            // At the default 170 mm the columns no longer fit beside the details.
            var paper = SheetSize.A1.WithTitleColumnWidth(150);
            var type = CloseLaps(wide: true);
            // Three 24.8 mm gaps before compacting. Keeping a lane would fit only after compacting.
            Assert.True(3 * 24.8 + 7.2 + 8.5 > RebarXSheet2.WidestMainBarsMm(paper));
            Near(68.1, MainBarsScene.ReachMm(paper, type, false));
            Assert.True(68.1 + 8.5 < RebarXSheet2.WidestMainBarsMm(paper));
            var brackets = Draw(type, paper).Layers.Last().Primitives.OfType<Polyline>().ToArray();
            Near(brackets[2].Points[0].X, brackets[3].Points[0].X);
        }

        /// <summary>A column where a length at its own bracket's middle would pass the highest bar keeps one line of brackets.</summary>
        [Fact]
        public void CloseLaps_AtAColumnsEnd_TakeNoLanes()
        {
            // Two close laps in the second column, whose second length would stand over the column's highest bar (#1984, rule 5).
            (double End, double Bar)[] runs = { (250, 25), (3500, 12), (7000, 32), (11500, 20), (12500, 20), (17000, 20) };
            var type = RebarXSheet2Tests.Type(2200, 17000,
                runs.Select((r, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : runs[i - 1].End, r.End, 24, r.Bar)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 17000, 12, 150) }, cap: 1000);
            double across = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / 1000;
            var brackets = Draw(type).Layers.Last().Primitives.OfType<Polyline>().Where(p => p.Points.Count == 4).ToArray();
            Assert.Equal(3, brackets.Length);
            Assert.All(brackets, b => Near(brackets[0].Points[0].X / across, b.Points[0].X / across));
        }

        /// <summary>Many columns stand closer together, clear of the frame's centring mark, and the two end details stay side by side.</summary>
        [Fact]
        public void ManyColumns_StandCloser_BesideTheTwoDetails()
        {
            // At the default 170 mm this pile's toe detail stands under the head's.
            var paper = SheetSize.A1.WithTitleColumnWidth(150);
            (double End, int Count, double Bar)[] runs = { (3500, 20, 20), (7500, 20, 20), (12000, 16, 20), (13500, 12, 25), (19500, 16, 12), (22000, 20, 40), (24000, 20, 12) };
            var type = RebarXSheet2Tests.Type(2200, 24000,
                runs.Select((r, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : runs[i - 1].End, r.End, r.Count, r.Bar)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 24000, 12, 150) }, cap: 1000);
            Near(72.1, MainBarsScene.ReachMm(paper, type, false));
            // The shorter labels leave room for the normal gap beside the toe.
            var layout = RebarXSheet2.Layout.Of(paper, type);
            Assert.False(layout.Under);
            Assert.True(layout.ToeDetail.MaxX <= RebarXSheet2.BlocksColumn(paper).MinX);
            Assert.True(layout.ToeDetail.MinX - layout.HeadDetail.MaxX >= 0.5);
        }

        /// <summary>Where closer columns are still too wide, the toe's detail stands under the head's and the words keep off the mark (#2483).</summary>
        [Fact]
        public void ColumnsTooWideForTheTwoDetails_StayOffTheFramesMark()
        {
            (double End, int Count, double Bar)[] runs = { (4500, 12, 12), (18500, 22, 12), (24000, 12, 12), (29500, 22, 32), (38500, 22, 40), (42000, 20, 12) };
            var type = RebarXSheet2Tests.Type(2200, 42000,
                runs.Select((r, i) => new LongitudinalZoneRow(i, "P1", i == 0 ? 0 : runs[i - 1].End, r.End, r.Count, r.Bar)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 42000, 12, 150) }, cap: 1000);
            Near(96.4, MainBarsScene.ReachMm(SheetSize.A1, type, false));
            Assert.True(RebarXSheet2.Layout.Of(SheetSize.A1, type).Under);
        }

        // The scene as RebarXSheet2 draws it: under the elevation's exaggeration on the sheet.
        private static Scene Draw(PileTypeSchedule type, SheetSize size = null)
            => MainBarsScene.Draw(size ?? SheetSize.A1, type, "v1", RebarXSheet2.ElevationExaggeration(size ?? SheetSize.A1, type));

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
