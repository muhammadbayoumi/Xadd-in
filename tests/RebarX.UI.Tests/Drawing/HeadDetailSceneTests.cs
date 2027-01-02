using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// Sheet 2's DETAIL: PILE HEAD (#1359). The piles are <see cref="RebarXSheet2Tests.Type"/>'s: their cut-off at −2.500,
    /// their bars 40 diameters over it and their heads 75 mm into the cap. A length on paper is its millimetres over the
    /// scale, and the scene is in metres with the cut-off at y = 0.
    /// </summary>
    public class HeadDetailSceneTests
    {
        private static PileTypeSchedule Pile(double diameter = 1200, double? cap = 1500)
            => RebarXSheet2Tests.Type(diameter, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25), new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) }, cap,
                // Use H12 on smaller piles to keep the lap shorter than the ring.
                new[] { new RingZoneRow(0, "P1", 0, 18000, diameter < 1000 ? 12 : 20, 2000) });

        // One pile type of one run of 26 main bars, for the inputs Type does not take: the head's embedment, mm, the bars' size,
        // whose projection is 40 diameters, how many of them are bundled, and the spiral's first zone, mm.
        private static PileTypeSchedule Other(double diameter, double cage, double? cap, double embedment, double bar, double perBundle = 1, double spiral = 0,
                                              double first = 0, double projection = 40, ProjectionUnit unit = ProjectionUnit.BarDiameters,
                                              double stock = 12000, double lap = 60)
        {
            var project = new PileProject(
                new PilePreferences(stock, lap, 60, 60, 20, roundAsCode: false, cover: 75, projection: projection, embedment: embedment,
                                    maxLiftedCageLength: Example.AnyCage, projectionUnit: unit),
                new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 1) },
                first > 0 ? new[] { new LongitudinalZoneRow(0, "P1", 0, first, 26, bar), new LongitudinalZoneRow(1, "P1", first, cage, 13, bar) }
                          : new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 26, bar, barsPerBundle: perBundle) },
                spiral > 0 ? new[] { new SpiralZoneRow(0, "P1", 0, spiral, 12, 100), new SpiralZoneRow(1, "P1", spiral, cage, 16, 100) }
                           : new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 100) },
                // Use H12 on small piles to keep the lap short.
                new[] { new RingZoneRow(0, "P1", 0, cage, diameter > 600 ? 20 : 12, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -2.6 - cage / 1000, cap: cap.HasValue ? "PC1" : null) },
                cap.HasValue ? new[] { new PileCapRow(0, "PC1", cap.Value) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        private static PlatformSheet Sheet(PileTypeSchedule type, SheetSize size = null)
            => RebarXSheet2.Of(size ?? SheetSize.A1, type, new TitleBlock("[Legal owner]", "[Project]", "[Client]", "[AB]", "[CD]", "[EF]", TitleBlock.DefaultStatus, "PRJ-RX", null),
                               new[] { "ALL DIMENSIONS ARE IN mm AND LEVELS IN m. DO NOT SCALE." }, [], [], [], null, 3, "v1", new List<string>().AddRange);

        private static Viewport Detail(PileTypeSchedule type) => Sheet(type).Find(RebarXSheet2.HeadDetailSlot);

        private static IEnumerable<T> Drawn<T>(Viewport detail, string layer) where T : Primitive
            => detail.Scene.Layers.Where(l => l.Id.StartsWith(layer, StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<T>();

        private static string[] Texts(Viewport detail) => Drawn<Label>(detail, "head.texts").Select(l => l.Text).ToArray();

        private static void Near(double expected, double actual) => Assert.InRange(actual, expected - 1e-6, expected + 1e-6);

        [Fact]
        public void The_head_shows_both_sizes_and_the_longest_projection_when_a_size_lap_reaches_cut_off()
        {
            var project = new PileProject(
                new PilePreferences(12000, 40, 48, 48, 35, projection: double.NaN, embedment: 150),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 400, 12, 20), new LongitudinalZoneRow(1, "P1", 400, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2, -11.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 2200) });
            PileTypeSchedule type = PileSchedule.Build(project).Types.Single();
            Viewport detail = Detail(type);
            Assert.Contains("1743", Drawn<Dimension>(detail, "head.texts").Select(d => d.Text));
            Assert.Contains(Texts(detail), s => s.Contains("12 H20"));
            Assert.Contains(Texts(detail), s => s.Contains("12 H25"));
        }

        [Theory]
        [InlineData(600.0, -12.0)] [InlineData(600.0, 612.5)] [InlineData(600.0, -112.0)]
        [InlineData(800.0, -12.0)] [InlineData(800.0, 612.5)] [InlineData(800.0, -112.0)]
        [InlineData(1000.0, -12.0)] [InlineData(1000.0, 612.5)] [InlineData(1000.0, -112.0)]
        public void The_box_stays_clear_of_the_cap_s_texts_at_any_level(double diameter, double cutOff)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 20, roundAsCode: false, cover: 75, projection: 40, embedment: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", diameter, 75, 12000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 8, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 12000, 12, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, cutOff, cutOff - 12.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1200) });
            Viewport elevation = Sheet(PileSchedule.Build(project).Types.Single()).Find(RebarXSheet2.ElevationId);
            Bounds box = Assert.Single(elevation.Scene.Layers, l => l.Id == "detail-box.head").Primitives.OfType<Polyline>().First().Bounds;
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Label text = Assert.Single(elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text.StartsWith("CAP TOP"));
            double gap = elevation.Transform.ToPaper(new Point2(box.MinX, 0)).X - RebarXSheet2Tests.OnPaper(elevation, text, font).MaxX;
            Assert.True(gap > 0, "the box's line passes " + -gap + " mm into " + text.Text);
        }

        [Theory]
        [InlineData(200.0)]
        [InlineData(220.0)]
        public void Pile_cap_is_written_on_one_line_where_the_cap_is_too_thin_for_two(double cap)
        {
            Viewport detail = Detail(Other(800, 9000, cap, 75, 40));
            Assert.InRange(cap / detail.Transform.Ratio, 10, 11.4);      // mm of paper: two lines of the words take 11.4
            AssertWordsOverTheCap(detail, cap, 75);
        }

        [Theory]
        [InlineData(600.0, 600.0, 20.0)]
        [InlineData(1200.0, 1500.0, 20.0)]
        [InlineData(1200.0, null, 20.0)]
        [InlineData(1200.0, 3000.0, 20.0)]      // the cap alone is 150 mm tall: the slot takes free room (#1893)
        [InlineData(2000.0, 1500.0, 20.0)]      // the pile, the least of its cap and the levels take a wider slot
        public void The_detail_and_its_words_stand_inside_the_slot_and_apart(double diameter, double? cap, double ratio)
        {
            Viewport detail = Detail(Pile(diameter, cap));
            Near(ratio, detail.Transform.Ratio);
            AssertStandsInside(detail);
        }

        [Theory]
        // Each of these printed a sheet 2 before it had this detail, and has to print one with it (#1794's review).
        [InlineData(1000.0, 12000.0, 1900.0, 300.0, 25.0, 0.0, 0.0, 15.0)]      // the callouts under a deep soffit pass the slot's first size
        [InlineData(1200.0, 12000.0, 1500.0, 300.0, 40.0, 0.0, 0.0, 20.0)]      // 1600 mm of projection over the same soffit
        [InlineData(2000.0, 18000.0, 4550.0, 100.0, 25.0, 0.0, 0.0, 20.0)]      // the thickest cap, 227 mm tall
        [InlineData(1200.0, 12000.0, 1500.0, 100.0, 25.0, 200.0, 300.0, 20.0)]  // four callouts, beside a first run of 300 mm
        [InlineData(1500.0, 12000.0, null, 0.0, 50.0, 0.0, 0.0, 15.0)]          // on the elevation, the name over 2000 mm of projection
        public void A_sheet_that_printed_without_the_detail_prints_with_it(double diameter, double cage, double? cap, double embedment, double bar,
                                                                           double spiral, double first, double ratio)
        {
            PlatformSheet sheet = Sheet(Other(diameter, cage, cap, embedment, bar, spiral: spiral, first: first));
            Viewport detail = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Near(ratio, detail.Transform.Ratio);
            Near(ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio);
            AssertStandsInside(detail);
            AssertNamedInside(sheet.Find(RebarXSheet2.ElevationId));
        }

        [Theory]
        // #1813: the room over the cut-off was the cap's alone, so bars that stand out of a thin cap, or far over the cut-off
        // where there is none, passed the elevation's top and the sheet was refused. The owner's rule for such a pile is a
        // warning (#1747), so the sheet prints.
        [InlineData(1200.0, 9000.0, 300.0, 75.0, 25.0)]
        [InlineData(1200.0, 6000.0, 300.0, 75.0, 40.0)]
        [InlineData(600.0, 9000.0, 300.0, 75.0, 25.0)]               // the pile #1813 was found on
        [InlineData(1000.0, 6000.0, null, 0.0, 50.0)]
        [InlineData(1200.0, 6000.0, 300.0, 75.0, 40.0, 3000.0)]      // two runs, whose heading always stands over their bars
        public void Bars_that_stand_far_over_the_cap_or_the_cut_off_print(double diameter, double cage, double? cap, double embedment, double bar, double first = 0)
        {
            PileTypeSchedule type = Other(diameter, cage, cap, embedment, bar, first: first);
            PlatformSheet sheet = Sheet(type);
            Viewport elevation = sheet.Find(RebarXSheet2.ElevationId);
            double top = elevation.Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).Max(p => p.Bounds.MaxY);
            Near(40 * bar / 1000, top);
            // The room over the bars, mm: the pile head's box and name, or the main bars' heading where two runs keep it there.
            Near(first > 0 ? 20 : 8, RebarXSheet2.AboveCutOffMm(SheetSize.A1, type) - RebarXSheet2.CageHeight(SheetSize.A1, type) * 40 * bar / cage);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Viewport mainBars = sheet.Find(RebarXSheet2.MainBarsSlot);
            foreach (Label words in mainBars.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Where(l => l.Text == "MAIN BARS" || l.Text.StartsWith("LENGTHS", StringComparison.Ordinal)))
                Assert.True(mainBars.Paper.Contains(RebarXSheet2Tests.OnPaper(mainBars, words, font)), words.Text + " inside the frame");
            AssertNamedInside(elevation);
            Viewport detail = sheet.Find(RebarXSheet2.HeadDetailSlot);
            AssertStandsInside(detail);
        }

        // PILE CAP stands over a cap too thin for its two words one under the other.
        private static void AssertWordsOverTheCap(Viewport detail, double cap, double embedment)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            {
                Label words = Assert.Single(Drawn<Label>(detail, "head.texts"), l => l.Text == "PILE CAP");
                Near((cap - embedment + 3.5 * detail.Transform.Ratio) / 1000, words.Anchor.Y);
                // Between the outermost bar and the cap's break line, which runs 3 mm over the cap.
                Bounds box = RebarXSheet2Tests.OnPaper(detail, words, font);
                double At(double x) => detail.Transform.ToPaper(new Point2(x, 0)).X;
                Assert.True(box.MaxX < At(Drawn<Polyline>(detail, "head.concrete").Max(l => l.Bounds.MaxX)) - 2, "PILE CAP ends inside the break");
                Assert.True(box.MinX > At(Drawn<Polyline>(detail, "head.bar").Max(l => l.Bounds.MaxX)), "PILE CAP starts past the bars");
            }
        }

        // #1802: a pile of the zones given, H25 bars, under a 1500 mm cap or none.
        private static PileTypeSchedule Ties(IEnumerable<SpiralZoneRow> spirals, IEnumerable<RingZoneRow> rings, bool cap = true, double diameter = 1200, double embedment = 75, double firstBars = 0,
                                             RingDistribution distribution = RingDistribution.FromTopWithBottomRing, bool below = true)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 20, ringDistribution: distribution, roundAsCode: false, cover: 75, projection: 40, embedment: embedment, maxLiftedCageLength: Example.AnyCage, transverseBelowHead: below),
                new[] { new PileTypeRow(0, "P1", diameter, 75, 9000, 1) },
                firstBars > 0 ? new[] { new LongitudinalZoneRow(0, "P1", 0, firstBars, 12, 25), new LongitudinalZoneRow(1, "P1", firstBars, 9000, 12, 25) }
                              : new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, spirals, rings,
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -11.6, cap: cap ? "PC1" : null) },
                cap ? new[] { new PileCapRow(0, "PC1", 1500) } : null);
            return PileSchedule.Build(project).Types.Single();
        }

        [Fact]
        public void Cleared_box_draws_the_ring_at_cut_off_without_a_dimension()
        {
            var type = Ties(new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 100) },
                            new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, below: false);
            var detail = Detail(type);
            Near(0, Assert.Single(Drawn<Polyline>(detail, "head.ring")).Points[0].Y);
            Assert.DoesNotContain(Drawn<Dimension>(detail, "head.texts"), d => d.Entity.Kind == PileEntities.Bar && (d.Text == "75" || d.Text == "0"));
        }

        public static IEnumerable<object[]> FirstTies()
        {
            SpiralZoneRow Spiral(int row, double from, double to) => new SpiralZoneRow(row, "P1", from, to, 12, 150);
            RingZoneRow Ring(int row, double from, double to) => new RingZoneRow(row, "P1", from, to, 20, 2000);
            SpiralZoneRow[] spiral = { Spiral(0, 0, 9000) }, twoSpirals = { Spiral(0, 0, 40), Spiral(1, 40, 9000) };
            RingZoneRow[] rings = { Ring(0, 0, 9000) }, twoRings = { Ring(0, 0, 40), Ring(1, 40, 9000) };
            foreach (bool cap in new[] { true, false })
                foreach (double diameter in new[] { 1200.0, 2000.0 })
                {
                    yield return new object[] { Ties(spiral, rings, cap, diameter), "75" };
                    yield return new object[] { Ties(spiral, new RingZoneRow[0], cap, diameter), "75" };
                }
            // A first zone too short to make a ring or a turn: the core starts the next one at 75 too (#1561).
            yield return new object[] { Ties(twoSpirals, new RingZoneRow[0]), "75" };
            yield return new object[] { Ties(twoSpirals, twoRings), "75" };
            // A pile deep in its cap: the text hangs under the soffit, not under the ring.
            yield return new object[] { Ties(spiral, rings, embedment: 300), "75" };
        }

        [Fact]
        public void A_first_ring_below_the_pile_drawn_is_not_dimensioned()
        {
            // The detail stops with the first zone of main bars, here above the first ring and turn.
            Viewport detail = Detail(Ties(new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, firstBars: 50));
            Assert.DoesNotContain(Drawn<Dimension>(detail, "head.texts"), d => d.Entity.Kind == PileEntities.Bar && d.Text == "75");
            AssertStandsInside(detail);
        }

        [Theory]
        [MemberData(nameof(FirstTies))]
        public void The_first_ring_and_turn_are_dimensioned_from_the_cut_off(PileTypeSchedule type, string text)
        {
            Viewport detail = Detail(type);
            double first = type.Rings.Select(r => r.At).Concat(type.Placements.Where(b => b.Role == BarRole.Spiral).Select(b => b.From)).Min();
            // No cap's thickness and no projection goes under the cut-off, but the cap's embedment: this one starts on it.
            Dimension dimension = Assert.Single(Drawn<Dimension>(detail, "head.texts"), d => Math.Abs(d.From.Y) < 1e-9);
            Near(-first / 1000, dimension.To.Y);
            Assert.Equal(text, dimension.Text);
            // A line drawn there ends on: the first ring, or the helix's start.
            Near(-first / 1000, detail.Scene.Layers.Where(l => l.Id == "head.ring" || l.Id == "head.spiral").SelectMany(l => l.Primitives).Max(p => p.Bounds.MaxY));
            // Its text hangs under the cap and the line, clear of the pile's face, and its line stands under the projection's.
            double soffit = type.Cap == null ? 0 : -type.Cap.Embedment / 1000;
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var words = new Label(dimension.Entity, dimension.TextAt.Value, dimension.Text, dimension.Size, dimension.Unit, LabelAlignment.BottomCentre, 0, dimension.Role, true);
            Bounds paper = RebarXSheet2Tests.OnPaper(detail, words, font);
            Assert.True(paper.MaxY < detail.Transform.ToPaper(new Point2(0, soffit)).Y, "under the cap");
            Assert.True(paper.MaxY < detail.Transform.ToPaper(dimension.To).Y, "under the line");
            Assert.True(paper.MaxX < detail.Transform.ToPaper(new Point2(-type.Row.Diameter / 2000, 0)).X, "left of the pile");
            Dimension projection = Assert.Single(Drawn<Dimension>(detail, "head.texts"), d => Math.Abs(d.To.Y) < 1e-9 && d.From.Y > 0);
            Near(projection.From.X + projection.Offset, dimension.From.X + dimension.Offset);
            Near(dimension.From.X + dimension.Offset, dimension.TextAt.Value.X);
            AssertStandsInside(detail);
        }

        [Fact]
        public void A_bundle_s_bars_stand_side_by_side_at_its_place_as_the_section_draws_them()
        {
            // 13 bundles of two H25: 13 places round the cage, not 26, and all 26 bars counted in their name.
            PileTypeSchedule type = Other(1200, 12000, 1500, 75, 25, perBundle: 2);
            PlatformSheet sheet = Sheet(type);
            Viewport detail = sheet.Find(RebarXSheet2.HeadDetailSlot);
            double[] round = SectionBars(sheet);
            Assert.Equal(26, round.Length);
            Assert.Equal(round, Drawn<Polyline>(detail, "head.bar.").Select(b => Math.Round(b.Points[0].X, 6)).OrderBy(x => x));
            Assert.Contains(Texts(detail), t => t.EndsWith(" 26 H25", StringComparison.Ordinal));
        }

        // The places across the pile of the bars section A draws, each once, from the left.
        private static double[] SectionBars(PlatformSheet sheet)
            => sheet.Find("section-A").Scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Marker>()
                .Select(m => Math.Round(m.Point.X, 6)).Distinct().OrderBy(x => x).ToArray();

        [Theory]
        [InlineData(2639)]
        [InlineData(2640)]
        public void Five_zones_leave_the_full_bar_size_inside_the_head(double diameter)
        {
            var runs = Enumerable.Range(0, 5).Select(i => new LongitudinalZoneRow(i, "P1", i * 3600, (i + 1) * 3600, 24 - 2 * i, 25)).ToArray();
            var sheet = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { 100 }, diameter, 18000, runs: runs));
            Viewport head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Assert.Equal(head.Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            Assert.Contains(Texts(head), text => text.Contains("(01, 04, 05, 06)"));
            Assert.Contains(Texts(head), text => text.Contains("24 H25"));
            AssertStandsInside(head);
        }

        private static void AssertStandsInside(Viewport detail)
        {
            Near(1, detail.Scene.VerticalExaggeration);
            // Its first size, or more of the sheet's free room (#1893).
            Assert.True(detail.Paper.Width >= 177.88 - 1e-6 && detail.Paper.Height >= 114.25 - 1e-6, detail.Paper.ToString());

            Bounds slot = detail.Paper.Inflate(1e-6, 1e-6);
            foreach (Primitive primitive in detail.Scene.Layers.SelectMany(l => l.Primitives).Where(p => !(p is Label)))
                foreach (Point2 corner in new[] { new Point2(primitive.Bounds.MinX, primitive.Bounds.MinY), new Point2(primitive.Bounds.MaxX, primitive.Bounds.MaxY) })
                    Assert.True(slot.Contains(detail.Transform.ToPaper(corner)), primitive.GetType().Name + " of " + primitive.Entity.Key);

            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            List<(string Text, Bounds Box)> words = Drawn<Label>(detail, "head.texts").Select(l => (l.Text, RebarXSheet2Tests.OnPaper(detail, l, font))).ToList();
            Assert.All(words, w => Assert.True(slot.Contains(w.Box), w.Text));
            for (int i = 0; i < words.Count; i++)
                for (int j = i + 1; j < words.Count; j++)
                    Assert.False(Math.Min(words[i].Box.MaxX, words[j].Box.MaxX) - Math.Max(words[i].Box.MinX, words[j].Box.MinX) > 1e-6
                                 && Math.Min(words[i].Box.MaxY, words[j].Box.MaxY) - Math.Max(words[i].Box.MinY, words[j].Box.MinY) > 0.35,
                                 words[i].Text + " meets " + words[j].Text);
            Assert.Contains("DETAIL: PILE HEAD   SCALE 1:" + detail.Transform.Ratio.ToString("0"), Texts(detail));
        }

        // Every head detail that prints is no smaller than its elevation (#1893, the owner: «scale pile head details لا ينبغى ان يكون اقل من scale elevation»).
        public static IEnumerable<object[]> Sizes()
            => from diameter in new[] { 600.0, 1000, 1500, 2000 } from cap in new double?[] { null, 600, 1500, 2500, 4000 } select new object[] { diameter, cap };

        [Theory]
        [MemberData(nameof(Sizes))]
        public void The_detail_is_no_smaller_than_the_elevation(double diameter, double? cap)
        {
            PileTypeSchedule type = Pile(diameter, cap);
            Viewport detail = Detail(type);
            Assert.True(detail.Transform.Ratio <= RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) + 1e-6, "1:" + detail.Transform.Ratio + " beside 1:" + RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            AssertStandsInside(detail);
        }

        [Theory]
        [InlineData(1200, 1500d)]
        [InlineData(2600, 2500d)]
        [InlineData(2700, null)]
        [InlineData(3000, null)]
        [InlineData(3500, null)]
        public void Head_and_toe_share_the_actual_scale_and_print_it_in_both_titles(double diameter, double? cap)
        {
            var type = RebarXSheet2Tests.Type(diameter, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, cap);
            PlatformSheet sheet = Sheet(type);
            Viewport head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Viewport toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(head.Transform.Ratio, toe.Transform.Ratio, 6);
            string scale = "   SCALE 1:" + head.Transform.Ratio.ToString("0");
            Assert.Contains("DETAIL: PILE HEAD" + scale, Texts(head));
            Assert.Contains("DETAIL: PILE TOE" + scale, Drawn<Label>(toe, "toe.texts").Select(l => l.Text));
            AssertStandsInside(head);
        }

        [Fact]
        public void A_shared_scale_keeps_the_larger_drawing_available_with_a_cap_break()
        {
            var type = RebarXSheet2Tests.Type(2200, 18000, Enumerable.Range(0, 3).Select(i =>
                new LongitudinalZoneRow(i, "P1", i * 6000, (i + 1) * 6000, 24 - 2 * i, 25)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) }, 2500);
            PlatformSheet sheet = Sheet(type);
            Viewport head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Assert.True(head.Transform.Ratio <= 25, "Head at 1:" + head.Transform.Ratio);
            Assert.Equal(head.Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            Assert.Contains(Drawn<Dimension>(head, "head.texts"), d => d.Text == "2500");
            AssertStandsInside(head);
        }

        // Check the actual layout first. Then exercise the warning at the former pair scale,
        // independently of how much room the current layout can find for these piles.
        private static PlatformSheet CheckEnlargement(PileTypeSchedule type, double ratio, double former, SheetSize size = null)
        {
            size ??= SheetSize.A1;
            var sheet = Sheet(type, size);
            Assert.True(ratio < RebarXSheet2.ElevationRatioOf(size, type));
            Assert.Null(RebarXSheet2.ScaleWarning(type, sheet));
            Assert.Equal(ratio, sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, 6);
            Assert.Equal(ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            var original = RebarXSheet2.Layout.BeforeEnlargement(size, type, SheetFont.Read(out _));
            var views = original.DetailViews(type, "v1");
            Assert.All(views, view => Assert.Equal(former, view.Transform.Ratio, 6));
            return new PlatformSheet(sheet.Size, views, sheet.Print);
        }

        [Fact]
        public void A_detail_smaller_than_the_elevation_says_why()
        {
            PileTypeSchedule ordinary = Pile(), wide = Wide();
            Assert.Null(RebarXSheet2.ScaleWarning(ordinary, Sheet(ordinary)));
            var smaller = CheckEnlargement(wide, 30, 40);
            Assert.Contains("head detail at 1:40 and the toe detail at 1:40", RebarXSheet2.ScaleWarning(wide, smaller));
            Assert.True(smaller.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio > RebarXSheet2.ElevationRatioOf(SheetSize.A1, wide));
        }

        [Theory]
        [InlineData(2617)]
        [InlineData(2618)]
        [InlineData(2650)]
        public void Wrapping_the_toe_words_gives_both_details_room_at_one_to_twenty_five(int diameter)
        {
            PileTypeSchedule type = RebarXSheet2Tests.Type(diameter, 18000,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 24, 25), new LongitudinalZoneRow(1, "P1", 9000, 18000, 18, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) }, 2500);
            PlatformSheet sheet = Sheet(type);
            Viewport head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            AssertStandsInside(head);
            Assert.Equal(25, head.Transform.Ratio, 6);
            Assert.Equal(head.Transform.Ratio, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            Assert.Null(RebarXSheet2.ScaleWarning(type, sheet));
        }

        [Theory]
        [InlineData(2638, true)]
        [InlineData(2639, true)]
        [InlineData(2640, false)]
        public void A_small_difference_in_scale_stays_visible_in_the_warning(int diameter, bool smaller)
        {
            // The elevation spans 88 mm. Ratios 29.98 and 29.99 must not round to the shared 1:30.
            PileTypeSchedule type = Wide(diameter);
            // The pair reaches 1:30 in the room that a 150 mm title column leaves.
            PlatformSheet sheet = CheckEnlargement(type, 25, 30, SheetSize.A1.WithTitleColumnWidth(150));
            Assert.Equal(30, sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, 6);
            Assert.Equal(30, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            string warning = RebarXSheet2.ScaleWarning(type, sheet);
            if (!smaller) Assert.Null(warning);
            else
            {
                Assert.Contains("head detail at 1:30 and the toe detail at 1:30", warning);
                Assert.Contains("elevation's 1:29.", warning);
            }
        }

        // #1893: two lines of toe callouts on a wide pile can require one scale step more.
        [Fact]
        public void The_scale_warning_also_names_a_smaller_toe()
        {
            // No short zone of smaller bars between larger ones: those would take the larger size (#1822).
            var runs = Enumerable.Range(0, 5).Select(i =>
                new LongitudinalZoneRow(i, "P1", i * 600, (i + 1) * 600, 24 - 2 * i, i < 3 ? 25 : 20)).ToArray();
            PileTypeSchedule type = PileBottomTests.Type(new double?[] { 75, 300 }, 2500, 3000, runs: runs);
            var size = SheetSize.A1.WithTitleColumnWidth(150);
            PlatformSheet sheet = CheckEnlargement(type, 25, 25, size);
            Assert.Equal(25, sheet.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            Assert.Equal(25, sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, 6);
            Assert.Null(RebarXSheet2.ScaleWarning(type, sheet));
            // The enlarged pair now fits at 1:25. A wider pile with a second
            // line of levels still needs a smaller pair than the elevation.
            var wider = PileBottomTests.Type(new double?[] { 75, 300 }, 3519, 3000, cutOffs: new[] { -2.0, -2.4 }, runs: runs);
            var crowded = Sheet(wider, size);
            Assert.Equal(40, crowded.Find(RebarXSheet2.ToeDetailSlot).Transform.Ratio, 6);
            Assert.Contains("head detail at 1:40 and the toe detail at 1:40", RebarXSheet2.ScaleWarning(wider, crowded));
        }

        private static PileTypeSchedule Wide(double diameter = 3000)
            => RebarXSheet2Tests.Type(diameter, 18000, Enumerable.Range(0, 5).Select(i =>
                    new LongitudinalZoneRow(i, "P1", i * 3600, (i + 1) * 3600, 24 - 2 * i, 25)).ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 100) });

        [Fact]
        public void A_cap_the_sheet_has_no_room_for_is_drawn_with_a_break_line_and_its_true_sizes()
        {
            // Three sections leave the column 46 mm of free room, too little for a 4 m cap: its plain part, over the bars, is broken.
            PileTypeSchedule type = RebarXSheet2Tests.Type(1000, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 20, 25) },
                Enumerable.Range(0, 3).Select(i => new SpiralZoneRow(i, "P1", 6000 * i, 6000 * (i + 1), 12, 100 + 50 * (i % 2))).ToArray(), 4000);
            Viewport detail = Detail(type);
            AssertStandsInside(detail);
            Assert.True(detail.Transform.Ratio <= RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) + 1e-6);
            Assert.Contains(Drawn<Dimension>(detail, "head.texts"), d => d.Text == "4000");
            Bounds? top = HeadDetailScene.CapTopText(SheetSize.A1, type, detail.Paper, RebarXSheet2.Layout.Of(SheetSize.A1, type).HeadPlan);
            Assert.True(top.HasValue);
            Assert.True(top.Value.MinX >= SheetSize.A1.Width / 2 + 1.5 - 1e-6 || top.Value.MaxX <= SheetSize.A1.Width / 2
                        || top.Value.MaxY <= RebarXSheet2.Inside(SheetSize.A1).MaxY - SheetFrame.CentringMarkReachMm + 1e-6, top.Value.ToString());

            // The cap's concrete in two pieces, 3 mm of paper apart, both over the bars and under PILE CAP.
            double Mm(double metres) => metres * 1000 / detail.Transform.Ratio;
            Bounds[] cap = Drawn<Polygon>(detail, "head.concrete").Select(p => p.Bounds).Where(b => b.Width > 1.01).OrderBy(b => b.MinY).ToArray();
            Assert.Equal(2, cap.Length);
            // Both edges of the gap need their zigzag, even if the concrete fill is already split.
            foreach (double edge in new[] { cap[0].MaxY, cap[1].MinY })
                Assert.Contains(Drawn<Polyline>(detail, "head.concrete"), line =>
                    line.Points.Count == 6 && Math.Abs(line.Points[0].Y - edge) < 1e-9
                    && line.Bounds.MinY < edge && line.Bounds.MaxY > edge && line.Bounds.Width > cap[0].Width);
            Near(3, Mm(cap[1].MinY - cap[0].MaxY));
            double bars = Drawn<Polyline>(detail, "head.bar").Max(l => l.Bounds.MaxY);
            Assert.True(Mm(cap[0].MaxY - bars) >= 3 - 1e-6, "The break stands clear of the bars.");
            Assert.True(Mm(Drawn<Label>(detail, "head.texts").Single(l => l.Text == "PILE CAP").Anchor.Y - cap[1].MinY) > 1.75, "The break stands clear of the cap's words.");
            Assert.True(cap[1].MaxY < 4 - 0.075, "The cap is drawn shorter than it is.");
            Assert.Equal(cap[1].MaxY, Drawn<Dimension>(detail, "head.texts").Single(d => d.Text == "4000").From.Y, 9);
        }

        [Theory]
        [InlineData(200)]
        [InlineData(325)]
        [InlineData(600)]
        public void Embedment_clears_the_cap_name(int thickness)
        {
            var view = Detail(Pile(600, thickness));
            var cap = Drawn<Label>(view, "head.texts").Single(l => l.Text.StartsWith("PILE"));
            var figure = Drawn<Dimension>(view, "head.texts").Single(d => d.From.X > 0 && d.From.X == d.To.X && d.Text == "75")
                .Parts(view.Transform.View).OfType<Label>().Single();
            Bounds Box(Label label) => RebarXSheet2Tests.OnPaper(view, label, ZoneChainsTests.Font);
            Assert.False(Box(cap).Intersects(Box(figure)));
        }

        [Fact]
        public void The_details_match_their_pictures()
        {
            // What the other tests do not state in numbers: the concrete's outline and break lines, the bars down to the
            // pile's break, each callout's dot on its steel and its leader, the level lines and the cap's words.
            // Where the bars pass a thin cap on a narrow pile, the cap's words stand beside them.
            void Picture(string name, PileTypeSchedule type, string caption)
                => PictureCheck.WriteOrCompare(name, SvgPicture.Draw(Detail(type).Scene, 400, caption));
            Picture("rebarx-head-detail-cap", Pile(), "The pile head of a 1200 mm pile under a 1500 mm cap");
            Picture("rebarx-head-detail-thin-cap", Pile(600, 600), "The pile head of a 600 mm pile under a 600 mm cap");
        }

        [Fact]
        public void The_cap_s_thickness_and_the_bars_projection_are_measured_where_they_are_drawn()
        {
            Dimension[] dims = Drawn<Dimension>(Detail(Pile()), "head.texts").ToArray();
            Assert.Equal(new[] { "1500", "1000", "75", "75", "75" }, dims.Select(d => d.Text));
            Near(1.425, dims[0].From.Y);                    // the cap's top, 1500 less the head's 75 over the cut-off
            Near(-0.075, dims[0].To.Y);                     // its soffit
            Near(1.0, dims[1].From.Y);                      // 40 x 25 mm over the cut-off
            Near(0, dims[1].To.Y);
            // Both lines stand left of what they measure: 8 mm of paper out of the break and 10 out of the bars, at 1:20.
            Near(-8 * 0.02, dims[0].Offset);
            Near(-10 * 0.02, dims[1].Offset);
        }

        [Theory]
        [InlineData(75, ProjectionUnit.Millimetres, 750, 750)]
        [InlineData(100, ProjectionUnit.Millimetres, 750, 750)]
        [InlineData(150, ProjectionUnit.Millimetres, 750, 750)]
        [InlineData(75, ProjectionUnit.BarDiameters, 40, 1000)]
        [InlineData(100, ProjectionUnit.BarDiameters, 40, 1000)]
        [InlineData(150, ProjectionUnit.BarDiameters, 40, 1000)]
        [InlineData(75, ProjectionUnit.BarDiameters, double.NaN, 1128)]
        [InlineData(150, ProjectionUnit.Millimetres, double.NaN, 1128)]
        public void Embedment_moves_the_soffit_but_never_the_bar_tip_or_its_dimension(double embedment, ProjectionUnit unit,
                                                                                    double value, double expected)
        {
            PileTypeSchedule type = Other(1200, 9000, 1500, embedment, 25, projection: value, unit: unit);
            Viewport detail = Detail(type);
            var dims = Drawn<Dimension>(detail, "head.texts").ToArray();
            Near(-embedment / 1000, dims[0].To.Y);
            Near((1500 - embedment) / 1000, dims[0].From.Y);
            Near(0, dims[1].To.Y);
            Near(expected / 1000, dims[1].From.Y);
            Near((expected + embedment) / 1000, dims[1].From.Y - dims[0].To.Y);
            Near(expected / 1000, Drawn<Polyline>(detail, "head.bar.").Max(b => b.Points[0].Y));
            Assert.Equal(-2.5, type.CutOff);
            Assert.All(type.Bars.Where(b => b.Role == BarRole.Longitudinal), b => Near(9000 + expected, b.Length));
        }

        /// <summary>The upper stock bar and the crossing bar stand beside each other for their full lap.</summary>
        [Fact]
        public void Long_projection_shows_the_full_dimension_box_and_lap()
        {
            var type = Other(1200, 9000, null, 0, 32, projection: 200, stock: 6000, lap: 40);
            var sheet = Sheet(type);
            var head = sheet.Find(RebarXSheet2.HeadDetailSlot);
            var dim = Assert.Single(Drawn<Dimension>(head, "head.texts"), d => d.Text == "6400");
            Near(6.4, dim.From.Y);
            Near(0, dim.To.Y);
            var box = Drawn<Polyline>(sheet.Find(RebarXSheet2.ElevationId), "detail-box.head").First();
            Assert.True(box.Bounds.MaxY > 6.4);
            var bars = Drawn<Polyline>(head, "head.bar.").ToArray();
            var upper = bars.Where(b => Math.Abs(b.Bounds.MinY - 0.4) < 1e-6).OrderBy(b => b.Points[0].X).First();
            Near(6.4, upper.Bounds.MaxY);
            var crossing = bars.Where(b => Math.Abs(b.Bounds.MaxY - 1.68) < 1e-6)
                               .OrderBy(b => b.Points[0].X).First();
            Near(1.28, crossing.Bounds.MaxY - upper.Bounds.MinY);
            Assert.True(Math.Abs(crossing.Points[0].X - upper.Points[0].X) > 0.032);
        }

        /// <summary>A short slot limits the drawing but keeps the scheduled projection in the text.</summary>
        [Fact]
        public void Long_projection_keeps_its_value_when_the_upper_bar_is_clipped()
        {
            var type = Other(1200, 9000, null, 0, 32, projection: 200, stock: 6000, lap: 40);
            var plan = HeadDetailScene.PlanOf(SheetSize.A1, type, 178, 55);
            var scene = HeadDetailScene.Draw(type, plan, "v1");
            var dim = Assert.Single(scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(), d => d.Text == "6400");
            double tip = scene.Layers.Where(l => l.Id.StartsWith("head.bar.", StringComparison.Ordinal))
                              .SelectMany(l => l.Primitives).OfType<Polyline>().Max(b => b.Bounds.MaxY);
            Assert.InRange(tip, 1.68, (55 - plan.Foot) * plan.Ratio / 1000);
            Near(tip, dim.From.Y);
            Near(0, dim.To.Y);
        }

        [Fact]
        public void The_head_dimension_reaches_the_tip_even_when_a_lap_is_above_cut_off()
        {
            var type = Other(1200, 9000, 3600, 100, 20, projection: 3200, unit: ProjectionUnit.Millimetres, stock: 3000);
            Assert.Contains(type.Lines.SelectMany(line => line.Bars), b => b.To < 0);
            var plan = HeadDetailScene.PlanOf(SheetSize.A1, type, 177.88, 114.25);
            var scene = HeadDetailScene.Draw(type, plan, "v1");
            var dimension = scene.Layers.SelectMany(l => l.Primitives).OfType<Dimension>().ElementAt(1);
            Near(0, dimension.To.Y);
            Near(3.2, dimension.From.Y);
            Near(3.2, scene.Layers.Where(l => l.Id.StartsWith("head.bar.", StringComparison.Ordinal))
                           .SelectMany(l => l.Primitives).OfType<Polyline>().Max(b => b.Points[0].Y));
        }

        [Fact]
        public void Each_level_points_at_its_height_and_embedment_replaces_the_soffit_mark()
        {
            Viewport detail = Detail(Pile());
            Polygon[] marks = Drawn<Polygon>(detail, "head.texts").ToArray();
            Assert.Equal(new[] { 0, 1.425 }, marks.Select(m => Math.Round(m.Outer[0].Y, 9)));
            Assert.Single(marks.Select(m => Math.Round(m.Outer[0].X, 9)).Distinct());      // one column
            Assert.All(marks, m => Assert.Equal((PileRoles.Annotation, FillPattern.Opaque), (m.FillRole, m.Pattern)));     // filled, as the owner asked (#1230)

            Dictionary<string, Label> texts = Drawn<Label>(detail, "head.texts").ToDictionary(l => l.Text);
            Assert.Equal(LabelAlignment.BottomLeft, texts["CAP TOP \u22121.075"].Alignment);
            Assert.Equal(LabelAlignment.BottomLeft, texts["CUT-OFF \u22122.500"].Alignment);
            Assert.DoesNotContain(texts.Keys, s => s.StartsWith("SOFFIT"));
            var embed = Assert.Single(Drawn<Dimension>(detail, "head.texts"), d => d.From.X > 0 && d.To.Y == 0);
            Assert.Equal("75", embed.Text);
            Near(-0.075, embed.From.Y);
        }

        /// <summary>Levels that vary, on two lines: each view's lines reach their words' ends inside its box, and on the screen the cap's marks stand off the pile.</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest)]
        [InlineData(VaryingLevels.CutOffAndToe)]
        [InlineData(VaryingLevels.FromCutOff)]
        public void Levels_that_vary_keep_their_marks_off_the_pile_and_their_words_on_their_lines(VaryingLevels way)
        {
            PileTypeSchedule type = PileBottomTests.Type(new double?[] { 100, 100 }, cap: 1500, cutOffs: new[] { -2.0, -3.0 }).WithLevels(way);
            PlatformSheet sheet = Sheet(type);
            foreach (string view in new[] { RebarXSheet2.HeadDetailSlot, RebarXSheet2.ToeDetailSlot })
            {
                Viewport v = sheet.Find(view);
                Primitive[] all = v.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
                Point2[][] lines = all.OfType<Polyline>().Where(p => p.Stroke.Equals(DetailParts.LevelLine)).Select(p => p.Points.Select(v.Transform.ToPaper).ToArray()).ToArray();
                Bounds[] words = all.OfType<Label>().Where(l => System.Text.RegularExpressions.Regex.IsMatch(l.Text, "^(CAP TOP|CUT-OFF|SOFFIT|CAGE BOTTOM|TOE)[ \n]"))
                    .Select(l => FontMeasure.OnPaper(l, v.Transform, SheetFont.Read(out _), fromCapitals: true)).ToArray();
                Assert.NotEmpty(words);
                double end = lines.Max(l => l.Max(p => p.X));
                Assert.All(words, w => Assert.True(w.MaxX <= end + 0.01 && w.MaxX <= v.Paper.MaxX, view + " " + w + " past " + end));
            }
            Scene screen = ElevationScene.Draw(type, "v1");
            Polyline[] marks = screen.Layers.Single(l => l.Id == "annotation").Primitives.OfType<Polyline>().Where(p => p.Closed && p.Points.Count == 3).ToArray();
            Assert.Equal(2, marks.Length);
            Assert.All(marks, m => Assert.All(m.Points, p => Assert.True(Math.Abs(p.X) > type.Row.Diameter / 2000, m.Points[0] + " stands in the pile")));
        }

        /// <summary>The elevation's dashed boxes, the head's and the toe's, are centred on the pile (the owner, 2026-12-29).</summary>
        [Theory]
        [InlineData(600.0, null)]
        [InlineData(600.0, 1500.0)]
        [InlineData(1200.0, 1500.0)]
        [InlineData(2000.0, null)]
        [InlineData(3000.0, 1500.0)]
        public void Both_boxes_on_the_elevation_are_centred_on_the_pile(double diameter, double? cap)
        {
            Viewport elevation = Sheet(PileBottomTests.Type(new double?[] { 100 }, diameter, cap: cap)).Find("elevation");
            foreach (string id in new[] { "detail-box.head", "detail-box.toe" })
            {
                double[] across = elevation.Scene.Layers.Single(l => l.Id == id).Primitives.OfType<Polyline>().First().Points.Select(p => p.X).ToArray();
                Assert.Equal(-across.Min(), across.Max(), 9);
                Assert.True(across.Max() > diameter / 2000);
            }
        }

        /// <summary>The head's dashed box stands clear of the soffit's mark (#2953).</summary>
        [Fact]
        public void The_head_s_box_on_the_elevation_stands_clear_of_the_soffit_s_mark()
        {
            Viewport elevation = Sheet(PileSchedule.Build(BarScheduleFormTests.Case("01-simple-pile")).Types.Single()).Find("elevation");
            Point2 At(Point2 p) => elevation.Transform.ToPaper(p);
            double right = elevation.Scene.Layers.Single(l => l.Id == "detail-box.head").Primitives.OfType<Polyline>().First(p => p.Closed).Points.Max(p => At(p).X);
            Label soffit = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Single(l => l.Text.StartsWith("SOFFIT ", StringComparison.Ordinal));
            Assert.Equal(DetailParts.BoxOutMm, right - At(new Point2(0.6, 0)).X, 6);
            Assert.True(At(soffit.Anchor).X - ZoneChains.MarkMm > right + 1);
        }

        /// <summary>On every view a level's mark stands between the drawing and its words (#2953): capped, not capped, thin, on the toe, and with a broken shaft.</summary>
        [Theory]
        [InlineData("01-simple-pile", null)]
        [InlineData("08-no-cap", null)]
        [InlineData("12-three-types", null)]
        [InlineData("14-thin-cap", null)]
        [InlineData(null, 0.0)]
        [InlineData(null, 900.0)]
        public void Every_level_has_its_mark_beside_the_drawing_and_its_words_after_it(string id, double? below)
        {
            var types = id != null ? PileSchedule.Build(BarScheduleFormTests.Case(id)).Types : new[] { PileBottomTests.Type(new double?[] { below }) };
            foreach (PileTypeSchedule type in types)
            {
                PlatformSheet sheet = Sheet(type);
                foreach (string view in new[] { "elevation", RebarXSheet2.HeadDetailSlot, RebarXSheet2.ToeDetailSlot })
                {
                    Viewport v = sheet.Find(view);
                    Primitive[] all = v.Scene.Layers.SelectMany(l => l.Primitives).ToArray();
                    Point2[][] marks = (view == "elevation" ? all.OfType<Polyline>().Where(p => p.Closed && p.Points.Count == 3).Select(p => p.Points)
                                                            : all.OfType<Polygon>().Where(p => p.FillRole == PileRoles.Annotation && p.Outer.Count == 3).Select(p => p.Outer))
                        .Select(points => points.Select(v.Transform.ToPaper).ToArray()).ToArray();
                    Bounds[] words = all.OfType<Label>().Where(l => l.Angle == 0 && System.Text.RegularExpressions.Regex.IsMatch(l.Text, "^(CAP TOP|CUT-OFF|SOFFIT|CAGE BOTTOM|BAR BOTTOM|TOE)[ \n][\u2212\u00B1+0-9]|^(CAP TOP|CUT-OFF|CAGE BOTTOM|CAGE|TOE)$"))
                        .Select(l => FontMeasure.OnPaper(l, v.Transform, SheetFont.Read(out _), fromCapitals: true)).ToArray();
                    Assert.NotEmpty(marks);
                    Assert.Equal(words.Length, marks.Length);
                    if (view != "elevation") Assert.All(all.OfType<Polygon>().Where(p => p.FillRole == PileRoles.Annotation), p => Assert.Equal(FillPattern.Opaque, p.Pattern));
                    double axis = v.Transform.ToPaper(new Point2(0, 0)).X;
                    foreach (Point2[] mark in marks)
                    {
                        bool right = mark[0].X > axis;
                        double far = right ? mark.Max(p => p.X) : mark.Min(p => p.X);
                        Bounds own = words.Where(w => w.MinX > axis == right).OrderBy(w => Math.Max(0, Math.Max(w.MinY - mark[0].Y, mark[0].Y - w.MaxY))).First();
                        Assert.True(right ? own.MinX > far - 0.01 : own.MaxX < far + 0.01, $"{id} {type.Mark} {view}: a mark at {mark[0]} and words {own}");
                        Assert.InRange(right ? own.MinX - far : far - own.MaxX, 0, 2.5);
                    }
                }
            }
        }

        [Fact]
        public void The_steel_is_the_schedule_s_at_its_true_size_and_place()
        {
            PileTypeSchedule type = Pile();
            Viewport detail = Detail(type);

            // The main bars from 1000 mm over the cut-off, 25 mm wide at 1:20, at the places the section draws them round the cage.
            Polyline[] bars = Drawn<Polyline>(detail, "head.bar.").ToArray();
            Assert.All(bars, b => Near(1.0, b.Points.Max(p => p.Y)));
            Assert.All(bars, b => Near(1.25, b.Stroke.Width));
            Assert.Equal(SectionBars(Sheet(type)), bars.Select(b => Math.Round(b.Points[0].X, 6)).OrderBy(x => x));

            // The spiral's front solid and its back dashed at 0.7 of it: from 75 mm under the cut-off down (#1561) its one and a half flat
            // turns, 48 mm apart where an H12 is (#1892), then the turns at a 100 mm pitch.
            Polyline[] spiral = Drawn<Polyline>(detail, "head.spiral").ToArray();
            Polyline[] front = spiral.Where(h => h.Stroke.Kind == LineKind.Solid).ToArray(), back = spiral.Where(h => h.Stroke.Kind == LineKind.Dashed).ToArray();
            Assert.Equal(5, front.Length);                  // the pile is drawn 453 mm down
            Assert.All(front, h => Near(0.6, h.Stroke.Width));
            Assert.All(back, h => Near(0.42, h.Stroke.Width));
            Near(-0.075, front.Max(h => h.Bounds.MaxY));
            Near(-0.048, front[1].Bounds.MaxY - front[0].Bounds.MaxY);
            for (int k = 3; k < front.Length; k++) Near(-0.1, front[k].Bounds.MaxY - front[k - 1].Bounds.MaxY);

            // The first ring, at the schedule's own depth and diameter.
            Polyline ring = Assert.Single(Drawn<Polyline>(detail, "head.ring"));
            CageRing first = type.Rings.OrderBy(r => r.At).First();
            Near(-first.At / 1000, ring.Points[0].Y);
            Near(first.Diameter / 1000, ring.Bounds.Width);
            Near(1.0, ring.Stroke.Width);
        }

        [Theory]
        [InlineData(RebarXSheet2.HeadDetailSlot, RingDistribution.EvenWithBothEnds, "1785")]
        [InlineData(RebarXSheet2.ToeDetailSlot, RingDistribution.EvenWithBothEnds, "1785")]
        [InlineData(RebarXSheet2.HeadDetailSlot, RingDistribution.FromTopWithBottomRing, "2000")]
        [InlineData(RebarXSheet2.ToeDetailSlot, RingDistribution.FromTopWithBottomRing, "2000")]
        public void End_details_name_the_spacing_and_only_a_visible_short_last_bay(string slot, RingDistribution distribution, string spacing)
        {
            // Six rings from 75 to 9000 make five equal bays of 1785, or four of 2000 and a last one of 925.
            PileTypeSchedule type = Ties(new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                                         new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, distribution: distribution);
            string mark = type.Bars.Single(b => b.Role == BarRole.Ring).Mark;
            var labels = Sheet(type).Find(slot).Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>();
            string first = "(" + BarLabels.Number(mark) + ") 6 H20 @" + spacing;
            bool last = slot == RebarXSheet2.ToeDetailSlot && distribution == RingDistribution.FromTopWithBottomRing;
            Assert.Equal(last ? new[] { first, "LAST 925" } : new[] { first }, labels.Where(l => l.Entity.Key == mark).Select(l => l.Text));
        }

        [Fact]
        public void The_ring_the_spiral_and_the_bars_are_named_in_the_one_label_form()
        {
            PileTypeSchedule type = Pile();
            string Marks(BarRole role) => "(" + string.Join(", ", type.Bars.Where(b => b.Role == role).Select(b => BarLabels.Number(b.Mark))) + ")";
            string[] words = Texts(Detail(type)).Where(t => t.StartsWith("(", StringComparison.Ordinal)).ToArray();
            Assert.Equal(3, words.Length);
            Assert.Equal(Marks(BarRole.Ring) + " 10 H20 @2000", words[2]);
            Assert.Equal("(04) H12 @100 +1.5 TURNS", words[1]);
            // Mark 02's bars start lower down: at the cut-off, each of the 20 bar lines holds 01 or 03.
            Assert.Equal(new[] { "P1-01", "P1-03" }, type.Lines.Select(l => l.Bars.Single(b => b.From <= 0 && b.To >= 0).Mark).Distinct().OrderBy(m => m));
            Assert.Equal("(01, 03) 20 H25", words[0]);
        }

        [Fact]
        public void A_type_with_no_cap_shows_its_bars_standing_free_and_the_cut_off_alone()
        {
            Viewport detail = Detail(Pile(cap: null));
            string[] texts = Texts(detail);
            Assert.Contains("CUT-OFF \u22122.500", texts);
            Assert.DoesNotContain(texts, t => t.StartsWith("CAP TOP", StringComparison.Ordinal) || t.StartsWith("SOFFIT", StringComparison.Ordinal) || t.StartsWith("PILE", StringComparison.Ordinal));
            Assert.Equal(new[] { "1000", "75", "75" }, Drawn<Dimension>(detail, "head.texts").Select(d => d.Text));
            Near(0, Assert.Single(Drawn<Polygon>(detail, "head.concrete")).Bounds.MaxY);       // the pile alone, to its cut-off
        }

        [Theory]
        [InlineData(1200.0, 1500.0)]
        [InlineData(600.0, 600.0)]
        [InlineData(1200.0, null)]
        [InlineData(1200.0, 600.0)]      // the bars pass through the cap: the box holds their tops too
        public void The_elevation_boxes_what_the_detail_shows_and_names_it(double diameter, double? cap)
        {
            PileTypeSchedule type = Pile(diameter, cap);
            PlatformSheet sheet = Sheet(type);
            Viewport elevation = sheet.Find(RebarXSheet2.ElevationId), detail = sheet.Find(RebarXSheet2.HeadDetailSlot);
            Layer named = Assert.Single(elevation.Scene.Layers, l => l.Id == "detail-box.head");
            Polyline box = named.Primitives.OfType<Polyline>().First();
            Assert.True(box.Closed);
            Assert.Equal(LineKind.Dashed, box.Stroke.Kind);
            Bounds pile = Drawn<Polygon>(detail, "head.concrete").First().Bounds;             // the pile the detail draws
            Assert.True(box.Bounds.MinX < pile.MinX && box.Bounds.MaxX > pile.MaxX);
            Assert.True(box.Bounds.MinY < pile.MinY && box.Bounds.MaxY > pile.MaxY);
            if (!cap.HasValue || cap < 1000) Assert.True(box.Bounds.MaxY > 1.0 , "the bars' tops");
            AssertNamedInside(elevation);
            // The old words named a detail that no drawing had.
            Assert.DoesNotContain(elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>(), l => l.Text.StartsWith("SEE DETAIL", StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(1800.0, 11000.0)]
        [InlineData(2000.0, 6000.0)]
        public void On_a_wide_pile_the_leader_ends_before_the_name(double diameter, double cage)
        {
            // The name starts left of the box's corner there, and a leader from the corner crossed its first letter (#1837's gate).
            Layer named = Assert.Single(Sheet(Other(diameter, cage, null, 0, 25)).Find(RebarXSheet2.ElevationId).Scene.Layers, l => l.Id == "detail-box.head");
            List<Polyline> lines = named.Primitives.OfType<Polyline>().ToList();
            Label name = Assert.Single(named.Primitives.OfType<Label>());
            Assert.True(lines[1].Points[0].X <= lines[0].Bounds.MaxX);
            Assert.Equal(lines[0].Bounds.MaxY, lines[1].Points[0].Y, 9);
            Assert.All(lines[1].Points, p => Assert.True(p.X < name.Anchor.X));
        }

        [Theory]
        [InlineData(-12.0, "CAP TOP \u221210.900")]
        [InlineData(612.5, "CAP TOP 613.600")]
        public void On_a_narrow_pile_the_box_stays_clear_of_the_cap_s_texts(double cutOff, string capTop)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 60, 20, roundAsCode: false, cover: 75, projection: 40, embedment: 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", 600, 75, 12000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 8, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 12000, 12, 2000) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, cutOff, cutOff - 12.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1200) });
            Viewport elevation = Sheet(PileSchedule.Build(project).Types.Single()).Find(RebarXSheet2.ElevationId);
            Bounds box = Assert.Single(elevation.Scene.Layers, l => l.Id == "detail-box.head").Primitives.OfType<Polyline>().First().Bounds;
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            var labels = elevation.Scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            Label text = Assert.Single(labels, l => l.Text.StartsWith("CAP TOP"));
            Assert.Equal(capTop, text.Text == "CAP TOP" ? text.Text + " " + labels[Array.IndexOf(labels, text) + 1].Text : text.Text);
            Bounds words = RebarXSheet2Tests.OnPaper(elevation, text, font);
            Assert.True(words.MaxX < elevation.Transform.ToPaper(new Point2(box.MinX, 0)).X, "the box meets " + capTop);
        }

        private static void AssertNamedInside(Viewport elevation)
        {
            Layer named = Assert.Single(elevation.Scene.Layers, l => l.Id == "detail-box.head");
            Label name = Assert.Single(named.Primitives.OfType<Label>());
            Assert.Equal("DETAIL: PILE HEAD", name.Text);
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            Assert.True(elevation.Paper.Contains(RebarXSheet2Tests.OnPaper(elevation, name, font)));
        }
    }
}
