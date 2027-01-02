using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// A pile type's elevation as a scene (plan #310, parts R2e and R2f1), the entity kinds and the lap role. Every schedule is built
    /// through the core's public API, so each size and place checked here is the core's computation.
    /// </summary>
    public class ElevationSceneTests
    {
        /// <summary>The two pairs in #2886 used to put the outer H32 beyond the section letters.</summary>
        [Fact]
        public void Crowded_pairs_stay_inside_the_spiral()
        {
            var pile = CrowdedPile(1200, true, true, new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 10000, 18, 32, 2),
                new LongitudinalZoneRow(1, "P1", 10000, 13000, 22, 16, 2)
            });
            CheckTracks(pile);
            var right = MainLines(BundlePaper(pile)).Where(l => l.Points[0].X > 0).ToArray();
            Assert.Equal(58, right.Length);
            Assert.Equal(0.466, right.Max(l => l.Points[0].X), 9);
            Assert.All(right.GroupBy(l => l.Points[0].X), group => Assert.Single(group.Select(l => l.Entity.Key).Distinct()));
        }

        /// <summary>Enough room for every track. The H16 tracks close evenly and print with white space between them.</summary>
        [Fact]
        public void Crowded_tracks_close_evenly_before_sharing()
        {
            var pile = CrowdedPile(1091, true, true, new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 3000, 14, 32, 2),
                new LongitudinalZoneRow(1, "P1", 3000, 7000, 22, 16, 2)
            });
            CheckTracks(pile);
            var right = MainLines(BundlePaper(pile)).Where(l => l.Points[0].X > 0)
                .OrderByDescending(l => l.Points[0].X).ToArray();
            Assert.Equal(16, right.Length);
            var gaps = right.Zip(right.Skip(1), (a, b) => 1000 * (a.Points[0].X - b.Points[0].X)).ToArray();
            Assert.True(gaps.Min() / RebarXSheet2.ElevationRatioOf(SheetSize.A1, pile) > PrintPalette.ThickMm);
            Assert.InRange(gaps[4], 16.001, 31.999);
            foreach (int i in new[] { 5, 6, 7, 8, 12, 13, 14 }) Assert.Equal(gaps[4], gaps[i], 9);
        }

        /// <summary>Exercise both cage boundaries, with singles, pairs and triples on short and long piles.</summary>
        [Fact]
        public void Crowded_patterns_keep_their_runs_and_dots()
        {
            var random = new Random(2886);
            for (int zones = 2; zones <= 9; zones++)
            {
                CheckTracks(RandomPile(random, zones, zones == 2 ? 600 : random.Next(600, 2501), true, zones % 2 == 0));
                CheckTracks(RandomPile(random, zones, zones == 9 ? 2500 : random.Next(600, 2501), false, zones % 2 != 0));
            }
        }

        private static PileTypeSchedule RandomPile(Random random, int zones, int diameter, bool cap, bool spiral)
        {
            for (int attempt = 0; attempt < 100; attempt++)
            {
                var rows = new List<LongitudinalZoneRow>();
                int start = 0;
                for (int i = 0; i < zones; i++)
                {
                    int end = start + random.Next(3, 12) * 1000;
                    int bundle = random.Next(1, 4);
                    int count = random.Next(6, 13) * bundle;
                    int size = new[] { 16, 20, 25, 32 }[random.Next(4)];
                    rows.Add(new LongitudinalZoneRow(i, "P1", start, end, count, size, bundle));
                    start = end;
                }
                var pile = CrowdedPile(diameter, cap, spiral, rows.ToArray());
                if (!pile.DrawingStops) return pile;
            }
            throw new InvalidOperationException("No drawable sample.");
        }

        private static PileTypeSchedule CrowdedPile(int diameter, bool cap, bool spiral, LongitudinalZoneRow[] rows)
        {
            double cage = rows.Last().To;
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 50, 48, 80, cover: 100, projection: 60, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", diameter, 100, cage, 1) }, rows,
                spiral ? new[] { new SpiralZoneRow(0, "P1", 0, cage, 18, 150) } : Array.Empty<SpiralZoneRow>(),
                new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -2 - (cage + 100) / 1000, cap: cap ? "PC1" : null) },
                cap ? new[] { new PileCapRow(0, "PC1", 1500) } : null)).Types.Single();
        }

        private static Polyline[] MainLines(Scene scene) => scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal))
            .SelectMany(l => l.Primitives.Cast<Polyline>()).ToArray();

        private static double Inside(PileTypeSchedule type) => type.Bars.Any(b => b.Role == BarRole.Spiral)
            ? type.SpiralInsideDiameter.Value : type.Rings.Min(r => r.Diameter - r.Bar);

        private static void CheckTracks(PileTypeSchedule type)
        {
            var sizes = type.Bars.Where(b => b.Role == BarRole.Longitudinal).ToDictionary(b => b.Mark, b => b.Bar);
            Assert.NotEmpty(sizes);
            double radius = Inside(type) / 2;
            string[] Sections() => PileSections.CutsOf(type).Select(c => SvgPicture.Draw(SectionScene.Draw(type, c, "v1"), 1000, c.Letter)).ToArray();
            var schedule = type.Bars.Select(b => (b.Mark, b.Bar, b.Length, b.Total)).ToArray();
            var sections = Sections();
            var paper = BundlePaper(type);
            var bars = MainLines(paper);
            var right = bars.Where(b => b.Points[0].X > 0).ToArray();
            var left = bars.Where(b => b.Points[0].X < 0).ToArray();
            Assert.Equal(right.Length * 2, bars.Length);
            Assert.Equal(right.Select(l => (l.Entity.Key, l.Points[0].X, l.Points[0].Y, l.Points[1].Y)),
                         left.Select(l => (l.Entity.Key, -l.Points[0].X, l.Points[0].Y, l.Points[1].Y)));
            foreach (var line in right)
            {
                double x = line.Points[0].X * 1000, half = sizes[line.Entity.Key] / 2;
                Assert.InRange(x, half - 1e-6, radius - half + 1e-6);
                Assert.Equal(line.Points[0].X, line.Points[1].X);
            }
            var runs = type.Lines.SelectMany(l => l.Bars).Select(b => (b.Mark, b.From, b.To)).Distinct();
            foreach (var run in runs)
                Assert.Contains(right, l => l.Entity.Key == run.Mark && Math.Abs(l.Points[0].Y * 1000 + run.From) < 1e-6
                    && Math.Abs(l.Points[1].Y * 1000 + run.To) < 1e-6);
            foreach (var call in Callouts(paper).Where(c => sizes.ContainsKey(c.Dot.Entity.Key)))
                Assert.Contains(right, l => l.Entity.Key == call.Dot.Entity.Key && l.Points[0].X == call.Dot.Point.X
                    && l.Points[0].Y >= call.Dot.Point.Y && call.Dot.Point.Y >= l.Points[1].Y);
            Assert.Equal(bars.SelectMany(l => l.Points), MainLines(ElevationScene.Draw(type, "v1")).SelectMany(l => l.Points));
            Assert.Equal(schedule, type.Bars.Select(b => (b.Mark, b.Bar, b.Length, b.Total)));
            Assert.Equal(sections, Sections());
        }

        /// <summary>Measure the same device text the elevation canvas draws, including both ends of every cut.</summary>
        [Theory]
        [InlineData(2, false)]
        [InlineData(27, false)]
        [InlineData(50, false)]
        [InlineData(2, true)]
        [InlineData(27, true)]
        [InlineData(50, true)]
        public void Window_elevation_keeps_the_whole_title_and_separates_the_labels(int count, bool web)
        {
            string mark = count == 2 ? "P1" : count == 27 ? "P4-NORTH-ABUTMENT-TEMPORARY" : new string('W', count);
            var pile = One(Schedule(new PileTypeRow(0, mark, 600, 75, 40000, 2), mark,
                new[] { new LongitudinalZoneRow(0, mark, 0, 1000, 8, 16), new LongitudinalZoneRow(1, mark, 1000, 40000, 8, 20) },
                new[] { new SpiralZoneRow(0, mark, 0, 40000, 10, 150) },
                new[] { new RingZoneRow(0, mark, 0, 40000, 20, 2000) }, toe: -42.575));
            Scene source = ElevationScene.Draw(pile, "test");
            var part = PileDrawingBodies.Elevation(new PileTypeDrawing(mark, source, Array.Empty<PileSectionDrawing>()));
            Assert.Contains(mark, part.Caption);
            Label[] original = Labels(source, "annotation");
            string title = original.Single(l => l.Text.StartsWith(mark, StringComparison.Ordinal)).Text;
            var errors = new List<string>();
            using var renderer = new SceneRenderer(DrawingPalettes.From(Oxygen.Tokens.PackRegistry.ClayLight));
            TextMeasure measure = web
                ? FontMeasure.Of(new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"))))
                : renderer.Measure;
            foreach (int width in new[] { 345, 405 })
            foreach (int height in new[] { 300, 393, 560, 700, 900 })
            {
                var size = new System.Drawing.Size(width, height);
                var (scene, view) = part.Layout(part.Scene, size, 96, LabelledFit.MostDipPerMetre, measure, null);
                double arrangedScale = view.Scale;
                // The browser fits the arranged SVG once more, keeping device text at its original size.
                if (web) view = LabelledFit.Of(scene, size, 96, LabelledFit.MostDipPerMetre, measure);

                Label[] labels = Labels(scene, "annotation");
                var boxes = new List<(string Text, System.Drawing.RectangleF Box)>();
                foreach (Label label in labels)
                {
                    var p = view.ToDevice(label.Anchor);
                    var s = measure(label, view.DeviceLength(label.Em, label.Unit));
                    var offset = label.BoxCorner(s.Width, s.Height, 1);
                    var box = new System.Drawing.RectangleF(p.X + (float)offset.Item1, p.Y + (float)offset.Item2, s.Width, s.Height);
                    if (box.Left < 0 || box.Right > width || box.Top < 0 || box.Bottom > height)
                        errors.Add($"{width}x{height} clipped {label.Text} {box}");
                    foreach (var other in boxes.Where(b => b.Box.IntersectsWith(box)))
                        errors.Add($"{width}x{height} {other.Text} / {label.Text}");
                    boxes.Add((label.Text, box));
                }
                Label heading = labels.Single(l => l.Annotation == AnnotationKind.Title);
                Assert.Equal(title, heading.Text.Replace("\n", ""));
                foreach (Label required in original.Where(l => l.Annotation == AnnotationKind.Required))
                    Assert.Contains(labels, l => l.Text == required.Text);
                Assert.Equal(2, labels.Count(l => l.Text == "A"));
                Assert.Equal(original.Single(l => l.Annotation == AnnotationKind.Title).Em, heading.Em);
                if (count == 50)
                {
                    Assert.Contains("\n", heading.Text);
                    Assert.True(boxes.Single(b => b.Text == heading.Text).Box.Bottom < view.ToDevice(new Point2(0, 0)).Y);
                }
                if (height == 900)
                {
                    Assert.Contains(labels, l => l.Text.StartsWith("drawn "));
                    var cage = LabelledFit.Of(source, size, 96, LabelledFit.MostDipPerMetre,
                        (l, em) => l.Text == title ? new System.Drawing.SizeF(0, measure(l, em).Height) : measure(l, em));
                    Assert.True(arrangedScale >= cage.Scale - 0.001, $"{width}x{height} {arrangedScale} < {cage.Scale}");
                    if (web)
                    {
                        var withoutWidth = LabelledFit.Of(scene, size, 96, LabelledFit.MostDipPerMetre,
                            (l, em) => l == heading ? new System.Drawing.SizeF(0, measure(l, em).Height) : measure(l, em));
                        Assert.True(view.Scale >= withoutWidth.Scale - 0.001);
                    }
                }
            }
            Assert.Empty(errors);
        }

        /// <summary>
        /// Levels and letters a few hundred millimetres apart move for each other, and each column still reads from the top down:
        /// the levels, the letters beside them, and the letters on the right, which have to move only in a low pane.
        /// </summary>
        [Theory]
        [InlineData(20000, 10000, 500, false)]
        [InlineData(30000, 15000, 300, true)]
        [InlineData(40000, 1000, 0, true)]   // #1554's, 600 wide: only its bars change, a metre under the head
        public void Window_elevation_keeps_the_order_of_close_levels_and_letters(int cage, int change, int apart, bool cap)
        {
            bool slim = apart == 0;
            LongitudinalZoneRow Bars(int row, int from, int to, int count, int size) => new LongitudinalZoneRow(row, "P1", from, to, count, size);
            SpiralZoneRow Spiral(int row, int from, int to, int size, int pitch) => new SpiralZoneRow(row, "P1", from, to, size, pitch);
            RingZoneRow Rings(int row, int from, int to, int size, int spacing) => new RingZoneRow(row, "P1", from, to, size, spacing);
            int spirals = change + apart, rings = spirals + apart;
            // The laps' lengths stay blank: the cage's joints then make a cut on each side of a change.
            var pile = Assert.Single(PileSchedule.Build(new PileProject(
                new PilePreferences(12000, double.NaN, double.NaN, double.NaN, 100, addedBarsStart: AddedBarsStart.OneLapAbove, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", slim ? 600 : 1000, 100, cage, 1) },
                slim ? new[] { Bars(0, 0, change, 8, 16), Bars(1, change, cage, 8, 20) } : new[] { Bars(0, 0, change, 16, 25), Bars(1, change, cage, 8, 25) },
                slim ? new[] { Spiral(0, 0, cage, 10, 150) } : new[] { Spiral(0, 0, spirals, 12, 100), Spiral(1, spirals, cage, 12, 200) },
                slim ? new[] { Rings(0, 0, cage, 20, 2000) } : new[] { Rings(0, 0, rings, 20, 2000), Rings(1, rings, cage, 16, 3000) },
                new[] { new PileRow(0, "P-01", "P1", 1000, 2000, -2, -2.1 - cage / 1000.0, cap: cap ? "PC1" : null) },
                cap ? new[] { new PileCapRow(0, "PC1", 1500) } : null)).Types);
            Scene source = ElevationScene.Draw(pile, "test");
            using var renderer = new SceneRenderer(DrawingPalettes.From(Oxygen.Tokens.PackRegistry.ClayLight));
            TextMeasure web = FontMeasure.Of(new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"))));
            var columns = new (string Name, Func<Label, bool> Holds)[]
            {
                ("levels", l => l.Annotation == AnnotationKind.Required && l.Alignment == LabelAlignment.MiddleRight && char.IsDigit(l.Text[0])),
                ("left letters", l => l.Annotation == AnnotationKind.Mark && l.Alignment == LabelAlignment.MiddleRight),
                ("right letters", l => l.Annotation == AnnotationKind.Mark && l.Alignment == LabelAlignment.MiddleLeft)
            };
            var errors = new List<string>();
            foreach (int height in new[] { 480, 360 })
            foreach (int width in new[] { 332, 345, 405 })
            foreach (TextMeasure measure in new[] { renderer.Measure, web })
            {
                var (scene, _) = ElevationScene.WindowLayout(source, new System.Drawing.Size(width, height), 96, LabelledFit.MostDipPerMetre, measure, null);
                foreach (var (name, holds) in columns)
                {
                    string Read(Scene of) => string.Join(" ", Labels(of, "annotation").Where(holds).OrderByDescending(l => l.Anchor.Y).Select(l => l.Text));
                    Assert.Contains(" ", Read(source));
                    if (Read(scene) != Read(source)) errors.Add($"{width}x{height} {name}: {Read(scene)}");
                }
            }
            Assert.True(errors.Count == 0, string.Join("\n", errors));
        }

        /// <summary>A large, clear elevation must keep its original fit and all of its primitives.</summary>
        [Fact]
        public void Window_elevation_leaves_a_clear_drawing_unchanged()
        {
            Scene source = ElevationScene.Draw(Uniform(), "clear");
            using var renderer = new SceneRenderer(DrawingPalettes.From(Oxygen.Tokens.PackRegistry.ClayLight));
            var size = new System.Drawing.Size(800, 1000);
            var fit = LabelledFit.Of(source, size, 96, LabelledFit.MostDipPerMetre, renderer.Measure);
            var (scene, view) = ElevationScene.WindowLayout(source, size, 96, LabelledFit.MostDipPerMetre, renderer.Measure, null);
            Assert.Same(source, scene);
            Assert.Equal(fit.Scale, view.Scale);
            Assert.Equal(fit.WorldCentre, view.WorldCentre);
        }

        private const string Bar1 = "drawing.bar.1";
        private const string Bar2 = "drawing.bar.2";
        private const string Bar3 = "drawing.bar.3";

        internal static PileTypeSchedule BarEnd(double end, double change = 5000, bool shared = true)
            => Drawing.PileBottomTests.Type(new double?[] { 100, 100 }, cutOffs: new[] { -2.0, shared ? -2 : -3 },
                runs: new[] { new LongitudinalZoneRow(0, "P1", 0, change, 12, 25), new LongitudinalZoneRow(1, "P1", change, end, 12, 20) });

        /// <summary>Only the lower mark gives its end, as two levels where the cut-offs differ (#1739).</summary>
        [Theory]
        [InlineData(10000, true, "\u221212.000")]
        [InlineData(8000, true, "\u221210.000")]
        [InlineData(9150, true, "\u221211.150")]
        [InlineData(10000, false, "\u221212.000 TO \u221213.000")]
        public void Bar_bottom_names_only_the_lowest_mark(double end, bool shared, string level)
        {
            string[] words = PaperCallouts(BarEnd(end, shared: shared));
            Assert.Contains("(01) 12 H25", words);
            Assert.Contains("(02) 12 H20 / BOTTOM " + level, words);
        }

        /// <summary>The H25 lap runs 60 diameters past 8,500 mm, ending with the H20 at 10,000 mm.</summary>
        [Fact]
        public void Bar_bottom_names_both_marks_that_end_together()
        {
            string[] words = PaperCallouts(BarEnd(10000, 8500));
            Assert.Contains("(01) 12 H25 / BOTTOM \u221212.000", words);
            Assert.Contains("(02) 12 H20 / BOTTOM \u221212.000", words);
        }

        /// <summary>Where the lowest bars reach the cage bottom, a zone stop and a lap both keep one-line bar labels.</summary>
        [Theory]
        [InlineData(20)]
        [InlineData(25)]
        public void Bar_bottom_keeps_the_normal_bar_callouts(double lower)
        {
            var type = Drawing.PileBottomTests.Type(new double?[] { 100 }, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 5000, 24, 25),
                new LongitudinalZoneRow(1, "P1", 5000, 9000, 12, lower)
            });
            double across = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / 1000;
            var marks = type.Bars.Where(b => b.Role == BarRole.Longitudinal).Select(b => b.Mark).ToArray();
            var bars = Callouts(BundlePaper(type)).Where(c => marks.Contains(c.Dot.Entity.Key)).ToArray();
            Assert.Equal(marks.OrderBy(m => m), bars.Select(c => c.Dot.Entity.Key).OrderBy(m => m));
            foreach (var bar in bars)
            {
                Assert.Single(bar.Lines);
                AssertCalloutForm(bar.Dot, bar.Leader, bar.Lines, 0.6, across, across / RebarXSheet2.ElevationExaggeration(SheetSize.A1, type));
            }
        }

        /// <summary>The lower spiral starts at the upper cage's foot, 1.5 m below the lap's top.</summary>
        [Fact]
        public void Lower_spiral_names_its_level_between_pitch_and_turns()
        {
            // Case 02 splits 33 stock bars at 11 m. Each tail comes before the level or turns.
            var type = Dotted(18000, 150, 2000);
            var spirals = PaperCallouts(type).Where(text => text.Contains(" H12 @")).ToArray();
            Assert.Equal(new[] { "(03) 20 H12 @150 / (04) 1 H12 / +1.5 TURNS AT TOP",
                                 "(03) 13 H12 @150 / (05) 1 H12 / TOP \u221213.000 / +1.5 TURNS AT TOE" }, spirals);
            Assert.Equal(type.Bars.Single(b => b.Mark == "P1-03").PerPile,
                         spirals.Sum(line => int.Parse(line.Split(' ')[1], CultureInfo.InvariantCulture)));
        }

        /// <summary>A last bar that rounds up to the stock length is one more stock bar, so its mark has one line.</summary>
        [Fact]
        public void A_last_bar_cut_at_the_stock_length_counts_with_the_stock_bars()
        {
            // The lower cage takes 16 stock bars and 11,987.9 mm, cut at 12,000 by the 25 mm step.
            var type = Dotted(18650, 125, 2000);
            var spirals = PaperCallouts(type).Where(text => text.Contains(" H12 @")).ToArray();
            Assert.Equal(new[] { "(03) 24 H12 @125 / (04) 1 H12 / +1.5 TURNS AT TOP",
                                 "(03) 17 H12 @125 / TOP \u221213.000 / +1.5 TURNS AT TOE" }, spirals);
            Assert.Equal(type.Bars.Single(b => b.Mark == "P1-03").PerPile, 24 + 17);
        }

        /// <summary>Case 11 shares stock only between the outer stretches of one cage.</summary>
        [Fact]
        public void One_cage_counts_a_pitch_that_returns_after_another_pitch()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4500, 12, 25), new LongitudinalZoneRow(1, "P1", 4500, 9000, 6, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 6000, 12, 150),
                        new SpiralZoneRow(2, "P1", 6000, 9000, 12, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 0, 0, -2, -11.1) }, null)).Types.Single();
            Assert.Single(type.Cages);
            Assert.Equal(new[] { "(03) 8 H12 @100 / (04) 1 H12 / +1.5 TURNS AT TOP",
                                 "(05, 06) H12 @150 / TOP \u22125.000",
                                 "(03) 8 H12 @100 / (07) 1 H12 / TOP \u22128.000 / +1.5 TURNS AT TOE" },
                         PaperCallouts(type).Where(text => text.Contains(" H12 @")));
        }

        /// <summary>Drop ring levels, then spiral counts, then the split between ring runs.</summary>
        [Theory]
        [InlineData(90, false, false)]
        [InlineData(95, false, false)]
        [InlineData(110, false, false)]
        public void Full_column_keeps_cage_ring_counts_longer_than_spiral_counts(double ratio, bool counted, bool ringTop)
        {
            // Case 07 has six rings above the joint and one at the foot. Increasing the scale
            // denominator first costs the lower ring's TOP, then two tail rows, then the split.
            var type = Dotted(11500, 150, 2000);
            var calls = Callouts(ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, ratio));
            var rings = calls.Where(c => c.Lines[0].Text.Contains(" H20")).SelectMany(c => c.Lines).Select(l => l.Text);
            Assert.Equal(ratio >= 95 ? new[] { "(06) 7 H20 @2000,", "LAST 1425" } : ringTop ? new[] { "(06) 6 H20 @2000", "(06) 1 H20", "TOP −13.500" }
                                     : new[] { "(06) 6 H20 @2000", "(06) 1 H20" }, rings);
            var spirals = calls.Where(c => c.Lines[0].Text.Contains(" H12 @")).SelectMany(c => c.Lines).Select(l => l.Text);
            Assert.Equal(counted ? new[] { "(03) 20 H12 @150", "(04) 1 H12", "+1.5 TURNS AT TOP",
                                           "(03) 1 H12 @150", "(05) 1 H12", "TOP \u221213.000", "+1.5 TURNS AT TOE" }
                                 : new[] { "(03, 04) H12 @150", "+1.5 TURNS AT TOP",
                                           "(03, 05) H12 @150", "TOP \u221213.000", "+1.5 TURNS AT TOE" }, spirals);
        }

        /// <summary>A pitch change inside one cage gives a level or, without a shared cut-off, the highest and the lowest (#1739).</summary>
        [Theory]
        [InlineData(-2.5, "\u22125.500")]
        [InlineData(-3, "\u22125.500 TO \u22126.000")]
        public void Lower_spiral_at_a_pitch_change_gives_its_start(double second, string top)
        {
            PileTypeSchedule type = TwoPatterns(cutOff2: second);
            Assert.Single(type.Cages);
            Assert.Contains("(05, 06) H12 @150 / TOP " + top + " / +1.5 TURNS AT TOE", PaperCallouts(type));
        }

        /// <summary>The first spiral keeps every dot, leader and line of the single-spiral column.</summary>
        [Fact]
        public void One_spiral_keeps_the_callout_primitives()
        {
            var type = Dotted(9000, 150, 2000);
            Assert.Single(type.Cages);
            Assert.Empty(type.Laps);
            var calls = Callouts(BundlePaper(type));
            string At(Point2 p) => FormattableString.Invariant($"{p.X:F6},{p.Y:F6}");
            Assert.Equal(new[]
            {
                "0.475500,-3.827691", "0.475500,-3.827691 0.763400,-3.827691", "0.779400,-3.827691 (01) 12 H25",
                "0.452500,-4.075000", "0.452500,-4.075000 0.763400,-4.075000", "0.779400,-4.075000 (04) 6 H20 @2000,", "0.779400,-4.176936 LAST 925",
                "0.000000,-4.615191", "0.000000,-4.615191 0.763400,-4.615191", "0.779400,-4.615191 (02, 03) H12 @150",
                "0.779400,-4.717127 +1.5 TURNS", "0.779400,-4.819063 AT TOP AND TOE",
                "0.600000,-9.050000", "0.600000,-9.050000 0.719400,-8.929270 0.763400,-8.929270", "0.779400,-8.929270 BOTTOM COVER 100",
                "0.600000,-8.250000", "0.600000,-8.250000 0.763400,-8.250000", "0.779400,-8.250000 COVER 100"
            }, calls.SelectMany(c => new[] { At(c.Dot.Point), string.Join(" ", c.Leader.Points.Select(At)) }
                .Concat(c.Lines.Select(l => At(l.Anchor) + " " + l.Text))));
        }

        /// <summary>A joint keeps its level even when the toe leaves no room for extra turns.</summary>
        [Fact]
        public void Lower_spiral_keeps_a_crowded_joint()
        {
            var type = Dotted(11500, 150, 2000);
            var calls = Callouts(ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, 200));
            Assert.Equal(new[] { "(03, 05) H12 @150", "TOP \u221213.000", "+1.5 TURNS AT TOE" },
                         calls.Single(c => c.Dot.Entity.Key == "P1-03" && c.Dot.Point.Y < -11).Lines.Select(l => l.Text));
        }

        /// <summary>Case 21 leaves a line's pitch between every pair of rows, including both bundle names.</summary>
        [Fact]
        public void Lower_spirals_leave_room_for_bundles_rings_and_cover()
        {
            var type = PairedPile();
            var calls = Callouts(BundlePaper(type));
            string[] expected =
            {
                "(01) 26 H32", "(01) 26 H32", "(02) 26 H32", "(03) 26 H25", "13\u00D72H32", "13\u00D72H25",
                // Only the first two cages share (04), 15 of the 30 H16 bars each. The last uses H12.
                "(04) 15 H16 @150 / (05) 1 H16 / +1.5 TURNS AT TOP",
                "(04) 15 H16 @150 / (06) 1 H16 / TOP \u221212.300",
                "(07, 08) H12 @150 / TOP \u221222.900 / +1.5 TURNS AT TOE",
                // Twelve 2 m spaces leave 450 mm each end. From cut-off −2, five rings precede the
                // 10.3 m joint, six precede 20.9 m and the last two fit the H25 cage (10).
                "(09) 6 H20 @2000 / TOP \u221212.450", "(09) 5 H20 @2000 / TOP \u22122.450", "(10) 2 H20 @2000 / TOP \u221224.450",
                "LAP 1400 mm (43.75d) / TOP \u221210.900 / CAGE JOINT", "LAP 1400 mm (43.75d) / TOP \u221221.500 / CAGE JOINT",
                "LAP 1400 mm (43.75d) / TOP \u221222.900", "COVER 100", "BOTTOM COVER 100"
            };
            Assert.Equal(expected.OrderBy(t => t), calls.Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))).OrderBy(t => t));
            AssertCalloutsClear(calls, type, 0.075, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / RebarXSheet2.ElevationExaggeration(SheetSize.A1, type) / 1000);
        }

        /// <summary>The head and toe name the same five and two rings as the first and last cages in the elevation.</summary>
        [Fact]
        public void A_full_column_counts_the_rings_as_the_details_do()
        {
            var type = PairedPile();
            string[] Rings(Scene scene) => scene.Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text)
                                                .Where(t => t.Contains(" H20")).ToArray();
            string[] elevation = Rings(BundlePaper(type));
            string[] details = Rings(HeadDetailScene.Draw(type, HeadDetailScene.PlanOf(SheetSize.A1, type, 200, 125), "v1"))
                       .Concat(Rings(ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 125), "v1"))).ToArray();
            Assert.Equal(new[] { "(09) 5 H20 @2000", "(10) 2 H20 @2000" }, details);
            Assert.All(details, words => Assert.Contains(words, elevation));
        }

        /// <summary>A first ring offset from the first turn needs its own TOP even in a full column (#298).</summary>
        [Theory]
        [InlineData("E", 2000, "(04) 6 H20 @2000, / LAST 925")]                 // at 75, with the first turn
        [InlineData("E", 2200, "(04) 5 H20 @2200 / TOP \u22122.100")]
        [InlineData("A", 1900, "(07) 6 H20 @1900 / TOP \u22122.100", "(07) 5 H20 @1900 / TOP \u221213.500", "(07) 3 H20 @1900 / TOP \u221223.000")]
        // The packed column fits every TOP. At 100 + 1900n the joints split 6/5/3. In C the
        // 21 m ring still surrounds the lap, leaving only the 22.9 and 24.8 m rings on (09).
        [InlineData("C", 1900, "(08) 6 H20 @1900 / TOP \u22122.100", "(08) 5 H20 @1900 / TOP \u221213.500", "(08) 1 H20 / TOP \u221223.000", "(09) 2 H20 @1900 / TOP \u221224.900")]
        [InlineData("G", 1900, "(08) 6 H20 @1900 / TOP \u22122.100", "(08) 5 H20 @1900 / TOP \u221213.500", "(08) 3 H20 @1900 / TOP \u221223.000")]
        public void The_first_ring_has_its_level_where_it_is_not_level_with_the_first_turn(string row, double spacing, params string[] expected)
        {
            PileTypeSchedule type = BundleTrialType(row, ringSpacing: spacing);
            var calls = Callouts(BundlePaper(type));
            Assert.Equal(expected, calls.Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))).Where(t => t.Contains(" H20")));
            Assert.All(calls.SelectMany(c => c.Lines), l => Assert.True(-1000 * l.Anchor.Y < type.Row.CageLength + 1500, l.Text));
        }

        /// <summary>With the 75 mm box cleared the first turn stands at the head, and the ring's level is measured from there (#298).</summary>
        [Theory]
        [InlineData(2250, "(04) 5 H20 @2250")]                                // both at the head
        [InlineData(2212.5, "(04) 5 H20 @2213 / TOP \u22122.075")]            // the ring alone 75 down
        public void The_first_rings_level_is_told_from_the_first_turn_at_the_head_too(double spacing, string expected)
            => Assert.Equal(expected, Assert.Single(Callouts(BundlePaper(BundleTrialType("E", ringSpacing: spacing, belowHead: false)))
                .Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))), t => t.Contains(" H20")));

        /// <summary>Only the second joint of case 16 loses half the bars.</summary>
        [Fact]
        public void Only_a_partial_lap_names_the_lines_that_lap()
        {
            Assert.Equal(new[]
            {
                "LAP 1400 mm (43.75d) / TOP \u221210.900 / CAGE JOINT",
                "LAP 1400 mm (43.75d) / 13 OF 26 BARS / TOP \u221221.500 / CAGE JOINT"
            }, LapCallouts(PairedPile(fewer: true)));
        }

        /// <summary>Case 22's lower stock bars start 12 m above the foot. All twelve lines lap.</summary>
        [Fact]
        public void A_full_lap_from_the_bottom_keeps_its_three_lines()
        {
            var type = Dotted(18000, 150, 2000, FullStockBars.FromBottom);
            Assert.Equal("LAP 1500 mm (60d) / TOP \u22128.000 / CAGE JOINT", Assert.Single(LapCallouts(type)));
        }

        /// <summary>Case 16's two full lengths have the same mark on different tracks.</summary>
        [Fact]
        public void Each_cage_points_to_its_own_bar_of_a_repeated_mark()
        {
            var paper = BundlePaper(PairedPile(fewer: true));
            var calls = Callouts(paper).Where(c => c.Dot.Entity.Key == "P1-01").OrderByDescending(c => c.Dot.Point.Y).ToArray();
            Assert.Equal(2, calls.Length);
            var bars = Lines(paper, "bar.1").Where(b => b.Entity.Key == "P1-01" && b.Points[0].X > 0)
                .OrderByDescending(b => b.Points[0].Y).ToArray();
            Assert.Equal(4, bars.Length);
            for (int i = 0; i < calls.Length; i++)
            {
                Assert.Equal("(01) 26 H32", Assert.Single(calls[i].Lines).Text);
                Assert.Contains(bars, b => OnOutline(b, calls[i].Dot.Point));
                Assert.InRange(-calls[i].Dot.Point.Y, i == 0 ? 0 : 10.3, i == 0 ? 8.9 : 19.5);
            }
        }

        /// <summary>Identical stock lengths can share a mark even when fewer lines carry it below.</summary>
        [Fact]
        public void A_mark_counts_only_the_lines_in_its_cage()
        {
            var type = PairedPile(fewer: true, change: 10300);
            Assert.Equal(new[] { "(01) 26 H32", "(01) 13 H32" },
                         PaperCallouts(type).Where(text => text.StartsWith("(01)", StringComparison.Ordinal)));
        }

        /// <summary>A short column drops both additions before dropping spiral information.</summary>
        [Fact]
        public void Crowded_column_keeps_the_shared_marks_and_laps()
        {
            var type = PairedPile(fewer: true);
            var calls = Callouts(ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, 200));
            Assert.Equal(new[] { "(01) 26 H32", "(02) 13 H32" },
                         calls.Select(c => c.Lines[0].Text).Where(text => text.EndsWith(" H32", StringComparison.Ordinal)).OrderBy(text => text));
            Assert.Equal(new[] { "LAP 1400 mm (43.75d)", "TOP \u221221.500", "CAGE JOINT" },
                         calls.Last(c => c.Lines[0].Text.StartsWith("LAP ", StringComparison.Ordinal)).Lines.Select(l => l.Text));
        }

        /// <summary>
        /// Whole bars from the bottom, in one cage of 30 m whose zone runs 500 mm past it: the lower two pieces are both whole
        /// 12 m bars, so they have one mark. The lower one still says where it ends, with its dot on it.
        /// </summary>
        [Fact]
        public void The_lower_of_two_pieces_of_one_mark_says_where_it_ends()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: Example.AnyCage, fullStockBars: FullStockBars.FromBottom),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 30000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 30500, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 30000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 30000, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -32.1, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();
            Assert.Single(type.Cages);
            Assert.Equal("P1-02 -1000 9500, P1-01 8000 20000, P1-01 18500 30500", string.Join(", ", type.Lines[0].Bars.Select(b => FormattableString.Invariant($"{b.Mark} {b.From} {b.To}"))));
            var call = Assert.Single(Callouts(BundlePaper(type)), c => c.Lines.Any(l => l.Text == "BOTTOM \u221232.500"));
            Assert.Equal("(01) 12 H25", call.Lines[0].Text);
            Assert.InRange(-1000 * call.Dot.Point.Y, 20000, 30500);
        }

        /// <summary>
        /// The second joint's lap runs from 19500 to 20900. Where the other 13 bars stop inside it, high or low, they still
        /// stand there and do not lap.
        /// </summary>
        [Theory]
        [InlineData(20100)]
        [InlineData(20300)]
        public void Bars_that_stop_inside_a_lap_are_counted_among_those_there(double change)
            => Assert.Contains("LAP 1400 mm (43.75d) / 13 OF 26 BARS / TOP \u221221.500 / CAGE JOINT", LapCallouts(PairedPile(true, change)));

        /// <summary>Twelve more bars start under the joint's lap. They do not stand there, so all twelve that do lap.</summary>
        [Fact]
        public void Bars_that_start_under_a_lap_are_not_counted_there()
        {
            var type = TwelveHundred(new[] { new SpiralZoneRow(0, "P1", 0, 18000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2000) },
                                     runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 14000, 12, 25), new LongitudinalZoneRow(1, "P1", 14000, 18000, 24, 25) });
            Assert.Contains(type.Lines, line => line.Bars.All(b => type.Laps.All(lap => b.From >= lap.To)));
            Assert.NotEmpty(LapCallouts(type));
            Assert.DoesNotContain(LapCallouts(type), text => text.Contains(" OF "));
        }

        internal static PileTypeSchedule PairedPile(bool fewer = false, double change = 20900, LapSections lapSections = LapSections.None)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, lapSections: lapSections),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 24900, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, change, 26, 32, 2),
                        fewer ? new LongitudinalZoneRow(1, "P1", change, 24900, 13, 32) : new LongitudinalZoneRow(1, "P1", 20900, 24900, 26, 25, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 20900, 16, 150), new SpiralZoneRow(1, "P1", 20900, 24900, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 24900, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -27, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 2500) })).Types.Single();

        [Fact]
        public void An_elevation_draws_the_concrete_rings_and_bars_from_the_core()
        {
            PileTypeSchedule type = Uniform();
            Scene scene = ElevationScene.Draw(type, "v1");

            Assert.Equal(new Point2(0, 0), scene.LocalOrigin);
            Assert.Equal(4 * 1000.0 / 12000, scene.VerticalExaggeration, 12);
            Assert.Equal("v1", scene.Version);
            Assert.Empty(type.Laps);
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.5, 0, -12, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P1");

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { -0.075, -2.575, -5.075, -7.575, -10.075, -12 };     // the first 75 mm below the head (#1561)
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P1-04", at[i], 774 / 2000.0);               // inside the T20: 830 - 2 * 20 - 16

            AssertBars(scene, "bar.1",                                     // on the circle of 830 less 20
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12));
        }

        [Fact]
        public void A_stock_lap_is_filled_and_its_two_bars_stand_on_two_tracks()
        {
            Scene scene = ElevationScene.Draw(StockLap(), "v2");

            Assert.Equal(4 * 1000.0 / 18000, scene.VerticalExaggeration, 12);
            Assert.Equal("v2", scene.Version);
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.5, 0, -18, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P1");

            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -11.2, -12, PileRoles.Lap, null, "type", "P1");

            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -((830 - 20) / 2000.0 - 1.6 * 0.02), -11.2, -18),      // track 1
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", (830 - 20) / 2000.0 - 1.6 * 0.02, -11.2, -18));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { -0.25, -2.75, -5.25, -7.75, -10.25, -12.75, -15.25, -17.75 };     // 500 left over, half at each end (#298)
            Assert.Equal(8, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P1-07", at[i], 774 / 2000.0);
        }

        [Fact]
        public void Each_bar_size_takes_its_role_and_each_ring_its_diameter()
        {
            Scene scene = ElevationScene.Draw(SizeChange(), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2), ("bar.2", Bar2, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -6, -7, PileRoles.Lap, null, "type", "P1");

            // The T25 is drawing.bar.1 and the T20 drawing.bar.2, each on the circle of its own size.
            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 25) / 2000.0, 0, -7),
                (Bar1, "P1-01", (830 - 25) / 2000.0, 0, -7));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-02", -((830 - 20) / 2000.0 - 1.6 * 0.02), -6, -12),         // track 1
                (Bar2, "P1-02", (830 - 20) / 2000.0 - 1.6 * 0.02, -6, -12));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { -0.075, -2.575, -5.075, -7.575, -10.075, -12 };     // the first 75 mm below the head (#1561)
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < 3; i++)
                AssertRing(rings[i], "P1-07", at[i], 764 / 2000.0);             // inside the T25
            for (int i = 3; i < 6; i++)
                AssertRing(rings[i], "P1-08", at[i], 774 / 2000.0);             // inside the T20
        }

        [Fact]
        public void Sizes_that_grow_downward_keep_their_roles_largest_first()
        {
            // 12T20 over the first 6 m, then 16T25: twelve lines run P1-01 T20 to 6.00 m, and P1-02 T25, the larger,
            // from one lap above, 5.00 m, to the bottom (#1558); the four lines added are P1-02 too.
            var schedule = Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4000, 10, 100), new SpiralZoneRow(1, "P1", 4000, 12000, 10, 150) }, Rings);
            Assert.Equal(new[] { "S-01", "S-01", "Z-10" }, Cutting.ButNotices(schedule.Issues).Select(i => i.RuleId));
            PileTypeSchedule type = Assert.Single(schedule.Types);
            Scene scene = ElevationScene.Draw(type, "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2), ("bar.2", Bar2, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            // The T25 takes drawing.bar.1 though the T20 comes first top down. Of its two patterns, the one that spans the
            // cage takes the full radius. At 5.001 m the added lines at 15 degrees are too close to it,
            // so the 75-degree places give the next share.
            AssertBars(scene, "bar.1",
                (Bar1, "P1-02", -((830 - 25) / 2000.0 - 1.6 * 0.025), -5, -12),        // track 1
                (Bar1, "P1-02", (830 - 25) / 2000.0 - 1.6 * 0.025, -5, -12),
                (Bar1, "P1-02", -(830 - 25) / 2000.0 * Math.Sin(Math.PI / 12), -5, -12),
                (Bar1, "P1-02", (830 - 25) / 2000.0 * Math.Sin(Math.PI / 12), -5, -12));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-01", -(830 - 20) / 2000.0, 0, -6),
                (Bar2, "P1-01", (830 - 20) / 2000.0, 0, -6));

            Polyline[] rings = Lines(scene, "ring");
            double[] at = { -0.075, -2.575, -5.075, -7.575, -10.075, -12 };     // the first 75 mm below the head (#1561)
            Assert.Equal(6, rings.Length);
            for (int i = 0; i < 2; i++)
                AssertRing(rings[i], "P1-07", at[i], 774 / 2000.0);             // inside the T20
            for (int i = 2; i < 6; i++)
                AssertRing(rings[i], "P1-08", at[i], 764 / 2000.0);             // inside the T25
        }

        private static PileTypeSchedule SixStop()
            => One(Schedule(new PileTypeRow(0, "P1", 1200, 100, 9000, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 5000, 12, 25), new LongitudinalZoneRow(1, "P1", 5000, 9000, 6, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                toe: -11.6, projection: 40, embedment: 75, capThickness: 1500));

        private static Marker[] UpperBars(PileTypeSchedule type)
            => Layer(SectionScene.Draw(type, Cuts(type).First(), "v1"), "bar.1").Primitives.Cast<Marker>().ToArray();

        /// <summary>Each of the two runs reaches as far across as its outermost dot in the upper section.</summary>
        [Fact]
        public void Six_of_twelve_stop_at_the_sides_of_the_section()
        {
            var type = SixStop();
            var dots = UpperBars(type);
            var lines = Lines(ElevationScene.Draw(type, "v1"), "bar.1");
            Assert.Equal(12, dots.Length);
            Assert.Equal(4, lines.Length);
            foreach (var line in lines)
                Assert.Equal(dots.Where(d => d.Entity == line.Entity).Max(d => Math.Abs(d.Point.X)), Math.Abs(line.Points[0].X), 9);
        }

        /// <summary>Nearby singles each have their own leader above the change, without a bundle name.</summary>
        [Fact]
        public void Six_stopping_bars_and_six_continuing_bars_are_named_separately()
        {
            var type = SixStop();
            var paper = BundlePaper(type);
            var calls = Callouts(paper);
            Assert.DoesNotContain(calls.SelectMany(c => c.Lines), l => l.Text.Contains("\u00D7"));
            var bars = type.Placements.Where(p => p.Role == BarRole.Longitudinal).ToArray();
            Assert.Equal(2, bars.Length);
            Assert.All(bars, p => Assert.Equal(6, p.PerPile));
            var lines = Layer(paper, "bar.1").Primitives.OfType<Polyline>().Where(l => l.Points[0].X > 0).ToArray();
            foreach (var bar in bars)
            {
                var call = Assert.Single(calls, c => c.Dot.Entity.Key == bar.Mark);
                Assert.Equal("(" + bar.Mark.Substring(3) + ") " + bar.PerPile + " H25", call.Lines[0].Text);
                var point = call.Dot.Point;
                Assert.InRange(-1000 * point.Y, bars.Max(p => p.From), bars.Min(p => p.To) - 1e-6);
                Assert.True(OnOutline(Assert.Single(lines, l => l.Entity == call.Dot.Entity), point));
                var other = Assert.Single(lines, l => l.Entity != call.Dot.Entity);
                Assert.True(Math.Abs(point.X - other.Points[0].X) * 1000 >= 2.4 * 25);
            }
            AssertDotsClear(type);
        }

        /// <summary>Every fourth bar stops. With a further reduction, the third pattern also needs its own room.</summary>
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public void Separate_patterns_take_the_widest_clear_section_place_or_the_widest_gap_midpoint(int count)
        {
            var zones = Enumerable.Range(0, count).Select(i => new LongitudinalZoneRow(i, "P1", 4000 * i,
                i == count - 1 ? 12000 : 4000 * (i + 1), 16 - 4 * i, 20)).ToArray();
            var type = One(Schedule(Pile, "P1", zones, Spiral, Rings));
            var dots = UpperBars(type);
            var lines = Lines(ElevationScene.Draw(type, "v1"), "bar.1").Where(l => l.Points[0].X > 0).ToArray();
            Assert.Equal(count, lines.Length);
            for (int i = 0; i < count; i++)
            {
                var previous = lines.Take(i).Select(l => l.Points[0].X);
                bool Clear(double x) => previous.All(p => Math.Abs(x - p) >= 2.4 * 0.020);
                var places = dots.Where(d => d.Entity == lines[i].Entity).Select(d => Math.Abs(d.Point.X));
                // The only fallback here is the third line, midway between the two already drawn.
                double expected = places.Where(x => x > 0.2 * 0.405 && Clear(x)).DefaultIfEmpty(previous.DefaultIfEmpty().Average()).Max();
                Assert.Equal(expected, lines[i].Points[0].X, 9);
                Assert.True(Clear(lines[i].Points[0].X), "Expected at least 48 mm between H20 patterns at " + string.Join(", ", lines.Select(l => l.Points[0].X * 1000)));
            }
        }

        /// <summary>The axis bounds the innermost gap. Equal gaps favour the one farther from the axis.</summary>
        [Theory]
        [InlineData(10, 8, 6, 18, 54, false)]
        [InlineData(12, 9, 8, 0, 60, true)]
        public void A_pattern_without_a_clear_place_uses_the_widest_gap(int top, int middle, int bottom,
                                                                          int outerAngle, int innerAngle, bool outerGap)
        {
            var zones = new[] { new LongitudinalZoneRow(0, "P1", 0, 4000, top, 20),
                                new LongitudinalZoneRow(1, "P1", 4000, 8000, middle, 20),
                                new LongitudinalZoneRow(2, "P1", 8000, 12000, bottom, 20) };
            var type = Assert.Single(Schedule(Pile, "P1", zones, Spiral, Rings).Types);
            var lines = Lines(ElevationScene.Draw(type, "v1"), "bar.1").Select(l => l.Points[0].X).Where(x => x > 0).ToArray();
            // Ten places give shares 0.951 and 0.588, leaving more room to the axis.
            // Twelve give 1 and 0.5, leaving equal gaps. The outer midpoint is 0.75.
            double outer = 0.405 * Math.Cos(outerAngle * Math.PI / 180);
            double inner = 0.405 * Math.Cos(innerAngle * Math.PI / 180);
            Assert.Equal(3, lines.Length);
            Assert.Equal(outer, lines[0], 9);
            Assert.Equal(inner, lines[1], 9);
            Assert.Equal((inner + (outerGap ? outer : 0)) / 2, lines[2], 9);
        }

        [Fact]
        public void Bar_lines_that_stop_take_their_section_places_or_the_widest_gap_midpoint()
        {
            // 16T20, then 12, then 8: four lines stop at 8.00 m, four at 4.00 m, each at its zone's end (#1494), and eight
            // run the whole cage. The longest takes the full radius. Of the diagonal places at 22.5 and 67.5 degrees,
            // only 67.5 clears the full radius by 48 mm. The last pattern has neither place free.
            // The gap from 155 to 405 is wider than the 155 to the axis, so it takes their midpoint, 280 mm.
            PileTypeSchedule three = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4000, 16, 20), new LongitudinalZoneRow(1, "P1", 4000, 8000, 12, 20), new LongitudinalZoneRow(2, "P1", 8000, 12000, 8, 20) },
                Spiral, Rings));
            Scene scene = ElevationScene.Draw(three, "v1");
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));
            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -(830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), 0, -8),
                (Bar1, "P1-02", (830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), 0, -8),
                (Bar1, "P1-03", -(830 - 20) / 2000.0 * ((1 + Math.Sin(Math.PI / 8)) / 2), 0, -4),
                (Bar1, "P1-03", (830 - 20) / 2000.0 * ((1 + Math.Sin(Math.PI / 8)) / 2), 0, -4));

            // 16T20, then 12, then 16 again: four lines stop at 4.00 m and start again a lap above 8 m, at 7.20 m. Both
            // patterns span the cage, so they keep the core's order; the two bars of such a line do not overlap, so both
            // take track 0 at the same 67.5-degree place as the second pattern above.
            var returning = Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 4000, 16, 20), new LongitudinalZoneRow(1, "P1", 4000, 8000, 12, 20), new LongitudinalZoneRow(2, "P1", 8000, 12000, 16, 20) },
                Spiral, Rings);
            // The four returning lines fill the four vacated slots. The twelve that
            // continue never move, so the clear gap stays above the 100 mm minimum.
            Assert.Equal(new[] { "Z-10" }, Cutting.ButNotices(returning.Issues).Select(i => i.RuleId));
            PileTypeSchedule two = Assert.Single(returning.Types);
            Assert.All(two.Zones.Where(z => z.Table == PileTables.Longitudinal),
                z => Assert.Equal(810 * Math.Sin(Math.PI / 16) - 20, z.ClearSpacing.Value, 8));
            Scene sameSpan = ElevationScene.Draw(two, "v1");
            AssertLayers(sameSpan, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));
            AssertBars(sameSpan, "bar.1",
                (Bar1, "P1-01", -(830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-01", (830 - 20) / 2000.0, 0, -12),
                (Bar1, "P1-02", -(830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), 0, -4),
                (Bar1, "P1-03", -(830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), -7.2, -12),
                (Bar1, "P1-02", (830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), 0, -4),
                (Bar1, "P1-03", (830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), -7.2, -12));
        }

        [Fact]
        public void A_line_s_bars_take_the_lowest_track_no_bar_they_overlap_has_taken()
        {
            Scene scene = ElevationScene.Draw(FourBars(), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2), ("bar.3", Bar3, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));
            AssertBox(Assert.Single(Boxes(scene, "lap")), 830 / 2000.0, -11, -12.7, PileRoles.Lap, null, "type", "P1");

            AssertBars(scene, "bar.1",
                (Bar1, "P1-01", -(830 - 25) / 2000.0, 0, -12),                        // track 0
                (Bar1, "P1-02", -((830 - 25) / 2000.0 - 1.6 * 0.025), -11, -12.5),     // track 1
                (Bar1, "P1-01", (830 - 25) / 2000.0, 0, -12),
                (Bar1, "P1-02", (830 - 25) / 2000.0 - 1.6 * 0.025, -11, -12.5));
            AssertBars(scene, "bar.2",
                (Bar2, "P1-03", -((830 - 20) / 2000.0 - 2 * 1.6 * 0.02), -11.5, -12.7),     // track 2
                (Bar2, "P1-03", (830 - 20) / 2000.0 - 2 * 1.6 * 0.02, -11.5, -12.7));
            AssertBars(scene, "bar.3",
                (Bar3, "P1-04", -((830 - 16) / 2000.0 - 3 * 1.6 * 0.016), -11.9, -18),      // track 3
                (Bar3, "P1-04", (830 - 16) / 2000.0 - 3 * 1.6 * 0.016, -11.9, -18));

            // The same, with the T20 ending where the T16 starts: each line is P1-03 T20 from 11.50 to 12.80 m, and P1-04
            // from 12.00 m, where P1-01 ends. P1-04 only touches P1-01, so it takes track 0 again.
            PileTypeSchedule touching = One(Schedule(EighteenMetres, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, 12, 25), new LongitudinalZoneRow(1, "P1", 11500, 12000, 12, 20), new LongitudinalZoneRow(2, "P1", 12000, 18000, 12, 16) },
                SpiralTo12000, RingsTo18000, toe: -20.575));
            Scene touches = ElevationScene.Draw(touching, "v1");
            AssertBars(touches, "bar.2",
                (Bar2, "P1-03", -((830 - 20) / 2000.0 - 2 * 1.6 * 0.02), -11.5, -12.8),     // track 2
                (Bar2, "P1-03", (830 - 20) / 2000.0 - 2 * 1.6 * 0.02, -11.5, -12.8));
            AssertBars(touches, "bar.3",
                (Bar3, "P1-04", -(830 - 16) / 2000.0, -12, -18),                           // track 0
                (Bar3, "P1-04", (830 - 16) / 2000.0, -12, -18));
        }

        [Fact]
        public void A_lap_is_read_from_the_bars_overlap_not_their_order_in_the_line()
        {
            // Where the bars below start one lap above the change (the larger bars, running up), the core lists a line's second bar
            // starting above its first: each of the four lines added at 6.00 m is P1-03 T20 from 5.20 to 6.30 m, then P1-02
            // T32 from 5.02 m. P1-02 laps P1-03 all the same, so it stands one track, 1.6 T32, further in than its own place.
            PileTypeSchedule type = One(Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 8, 20), new LongitudinalZoneRow(1, "P1", 6000, 6300, 12, 20), new LongitudinalZoneRow(2, "P1", 6300, 12000, 12, 32) },
                Spiral, Rings));
            IReadOnlyList<CageBar> added = type.Lines[type.Lines.Count - 1].Bars;
            Assert.Equal(new[] { ("P1-03", 5200.0, 6300.0, 20.0), ("P1-02", 5020.0, 12000.0, 32.0) },
                added.Select(bar => (bar.Mark, bar.From, bar.To, bar.Bar)));

            Scene scene = ElevationScene.Draw(type, "v1");
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("lap", PileRoles.Lap, 0), ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2), ("bar.2", Bar2, 2),
                ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            // The eight lines that run the whole cage are one pattern, at the full radius; the four added take the 67.5-degree
            // places at 5.201 m, since 22.5 degrees leaves less than 2.4 times 32 mm beside the first pattern.
            // Each laps, so its T32, P1-02, is on track 1.
            AssertBars(scene, "bar.2",                                                     // the T20
                (Bar2, "P1-01", -(830 - 20) / 2000.0, 0, -6.3),
                (Bar2, "P1-01", (830 - 20) / 2000.0, 0, -6.3),
                (Bar2, "P1-03", -(830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), -5.2, -6.3),
                (Bar2, "P1-03", (830 - 20) / 2000.0 * Math.Sin(Math.PI / 8), -5.2, -6.3));
            AssertBars(scene, "bar.1",                                                     // the T32
                (Bar1, "P1-02", -((830 - 32) / 2000.0 - 1.6 * 0.032), -5.02, -12),                  // track 1
                (Bar1, "P1-02", (830 - 32) / 2000.0 - 1.6 * 0.032, -5.02, -12),
                (Bar1, "P1-02", -((830 - 32) / 2000.0 * Math.Sin(Math.PI / 8) - 1.6 * 0.032), -5.02, -12),  // track 1, though it starts above P1-03
                (Bar1, "P1-02", (830 - 32) / 2000.0 * Math.Sin(Math.PI / 8) - 1.6 * 0.032, -5.02, -12));
        }

        [Fact]
        public void Each_bar_is_drawn_with_the_role_Bar_gives_its_size()
        {
            // Both drawings look each bar's role up in one map of the type's sizes, read once for the type. The map is the
            // drawings' own, so the elevation is asked: of the four-bars type's three sizes, every bar drawn takes the role
            // PileRoles.Bar gives its size.
            PileTypeSchedule type = FourBars();
            Polyline[] drawn = ElevationScene.Draw(type, "v1").Layers.Where(layer => layer.Id.StartsWith("bar.", StringComparison.Ordinal))
                                                      .SelectMany(layer => layer.Primitives).Cast<Polyline>().ToArray();

            Assert.Equal(8, drawn.Length);
            Assert.Equal(new[] { 16.0, 20.0, 25.0 }, drawn.Select(line => Size(type, line)).Distinct().OrderBy(size => size));
            Assert.All(drawn, line => Assert.Equal(PileRoles.Bar(type, Size(type, line)), line.Stroke.Role));
        }

        [Fact]
        public void A_long_cage_has_a_lap_at_each_stock_joint()
        {
            // A 30 m cage of 20T25: each line is P2-01 from 0 to 12.00 m, P2-01 from 11.00 to 23.00 m, then P2-02 from 22.00 m.
            // The type's mark is typed with a space on each side.
            PileTypeSchedule type = One(Schedule(new PileTypeRow(0, " P2 ", 1200, 75, 30000, 2), "P2",
                new[] { new LongitudinalZoneRow(0, "P2", 0, 30000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P2", 0, 30000, 12, 150) },
                new[] { new RingZoneRow(0, "P2", 0, 30000, 20, 3000) }, toe: -33.5));
            Assert.Equal("P2", type.Mark);
            Assert.Equal(new[] { (11000.0, 12000.0), (22000.0, 23000.0) }, type.Laps.Select(lap => (lap.From, lap.To)));
            Assert.Equal(1026.0, type.SpiralInsideDiameter);

            Scene scene = ElevationScene.Draw(type, "v3");

            Assert.Equal(4 * 1200.0 / 30000, scene.VerticalExaggeration, 12);
            Assert.Equal("v3", scene.Version);
            AssertBox(Assert.Single(Boxes(scene, "concrete")), 0.6, 0, -30, "drawing.concrete", ("drawing.concrete", 1.0), "type", "P2");

            Polygon[] laps = Boxes(scene, "lap");
            Assert.Equal(2, laps.Length);
            AssertBox(laps[0], 1026 / 2000.0, -11, -12, PileRoles.Lap, null, "type", "P2");
            AssertBox(laps[1], 1026 / 2000.0, -22, -23, PileRoles.Lap, null, "type", "P2");

            AssertBars(scene, "bar.1",
                (Bar1, "P2-01", -(1026 - 25) / 2000.0, 0, -12),                       // track 0
                (Bar1, "P2-01", -((1026 - 25) / 2000.0 - 1.6 * 0.025), -11, -23),      // track 1
                (Bar1, "P2-02", -(1026 - 25) / 2000.0, -22, -30),                      // track 0 again: it does not overlap the first
                (Bar1, "P2-01", (1026 - 25) / 2000.0, 0, -12),
                (Bar1, "P2-01", (1026 - 25) / 2000.0 - 1.6 * 0.025, -11, -23),
                (Bar1, "P2-02", (1026 - 25) / 2000.0, -22, -30));

            Polyline[] rings = Lines(scene, "ring");
            Assert.Equal(11, rings.Length);
            for (int i = 0; i < rings.Length; i++)
                AssertRing(rings[i], "P2-05", i < 10 ? -0.075 - 3.0 * i : -30, 956 / 2000.0);     // inside the T25: 1026 - 2 * 25 - 20
        }

        [Fact]
        public void A_type_without_ring_zones_has_no_ring_layer()
        {
            PileTypeSchedule type = Uniform(rings: new RingZoneRow[0]);

            AssertLayers(ElevationScene.Draw(type, "v1"), ("concrete", PileRoles.Concrete, 0), ("spiral", "drawing.spiral", 1),
                ("bar.1", Bar1, 2), ("section-cut", "drawing.section-cut", 1), ("annotation", "drawing.annotation", 1));

            // With no ring zone the title names none: it is the type's mark alone, the last text but one, above the note.
            Label[] texts = Labels(ElevationScene.Draw(type, "v1"), "annotation");
            AssertLabel(texts[texts.Length - 2], 0, -12 - 18 * 12.0 / 440, "P1", LabelAlignment.Centre);
        }

        [Fact]
        public void The_spiral_is_drawn_turn_by_turn_at_its_true_pitch()
        {
            // The core gives the spiral as two bars of one stretch, 75 mm below the head (#1561) to 12.00 m: T10 at a pitch of 150, wound on the circle of
            // 830 + 10, so at a radius of 0.42 m. A turn is two half turns of 75 mm, each a half of the true helix (decision 1,
            // #1313 -7905884133): a front one, solid at the T10's 10 mm, curving from the left face to the right, then the back
            // one behind it, dashed at 7 mm, from the right face back to the left. Each is drawn with the stretch's first mark.
            // The three half turns at each end lie flat (#1892): half as deep, since the window squeezes this elevation to a third and
            // the flat turns stand no further apart than half the pitch. The turn under the top's takes what the pitch leaves.
            PileTypeSchedule type = Uniform();
            Assert.Equal(830.0, type.SpiralInsideDiameter);
            Assert.Equal(new[] { ("P1-02", 75.0, 12000.0, 10.0, 150.0), ("P1-03", 75.0, 12000.0, 10.0, 150.0) },
                SpiralBars(type).Select(bar => (bar.Mark, bar.From, bar.To, bar.Bar.Bar, bar.Bar.B.Value)));

            Polyline[] turns = Lines(ElevationScene.Draw(type, "v1"), "spiral");

            Assert.Equal(163, turns.Length);
            double at = -0.075;
            for (int k = 0; k < turns.Length; k++)
            {
                double side = k % 2 == 0 ? -1 : 1, drop = k < 5 || k >= 160 ? 0.0375 : 0.075;
                AssertTurn(turns[k], "P1-02", 10, side * 0.42, at, -side * 0.42, at - drop,
                    k % 2 == 0 ? LineKind.Solid : LineKind.Dashed);
                at -= drop;
            }
            Assert.Equal(-12, at, 9);
        }

        [Fact]
        public void Each_cage_s_spiral_is_drawn_and_named_by_its_own_marks()
        {
            // 18 m with a blank crane limit is two cages, of 12,000 and 6,800, that lap 800: the upper one's spiral is wound to
            // its bars' foot, 12.00 m, and the lower one's starts there (#1222). Both stretches use P1-03.
            PileTypeSchedule type = One(Schedule(EighteenMetres, "P1", new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 10, 150) }, RingsTo18000, toe: -20.575, lifted: double.NaN));
            Assert.Equal(new[] { ("P1-03", 75.0, 12000.0), ("P1-04", 75.0, 12000.0), ("P1-03", 12000.0, 18000.0), ("P1-05", 12000.0, 18000.0) },
                SpiralBars(type).Select(bar => (bar.Mark, bar.From, bar.To)));

            // Three flat half turns at the pile's head and three at its foot, none where the cages meet (#1892).
            Polyline[] turns = Lines(ElevationScene.Draw(type, "v1"), "spiral");
            // From 75 to 12000 mm, three flat halves of 37.5 mm leave 157 full halves of 75 mm and a final 37.5 mm arc.
            Assert.Equal(new[] { ("P1-03", -0.075, 161), ("P1-03", -12.0, 81) },
                turns.GroupBy(turn => turn.Points.First().Y > -12).Select(g => (Assert.Single(g.Select(l => l.Entity.Key).Distinct()), Math.Round(g.First().Points.First().Y, 6), g.Count())));

            var paper = new DetailParts.Paper(50);
            Assert.Equal(new[] { "(03) H10 @150", "(03) H10 @150" },
                         DetailParts.Spiral(type, paper, 0, 18000).Callouts.Select(callout => callout.Words));
        }

        [Fact]
        public void Each_spiral_stretch_is_wound_on_its_own_bar_s_centre_line_in_both_views()
        {
            // T12@100 down to 3.00 m, then T10@175. The core takes the spiral's inside diameter as the pile's diameter less
            // twice the cover and twice the largest spiral bar, 1000 - 2 * 75 - 2 * 12, and each stretch is wound on the circle
            // of it plus its own bar (#422 item 2): 826 + 12, then 826 + 10. The section draws the same circle at a cut in
            // each stretch.
            PileTypeSchedule type = One(Schedule(Pile, "P1", SixteenT20,
                new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 12000, 10, 175) }, Rings));
            Assert.Equal(826.0, type.SpiralInsideDiameter);
            Assert.Equal(new[] { ("P1-02", 75.0, 3000.0, 12.0, 100.0), ("P1-03", 75.0, 3000.0, 12.0, 100.0),
                                 ("P1-04", 3000.0, 12000.0, 10.0, 175.0), ("P1-05", 3000.0, 12000.0, 10.0, 175.0) },
                SpiralBars(type).Select(bar => (bar.Mark, bar.From, bar.To, bar.Bar.Bar, bar.Bar.B.Value)));

            // From 75 mm three flat half turns of 25 mm (#1892), then 57 at a half pitch of 50 to 3000. The last zone ends in three of
            // 43.75; 100 at 87.5 stand over them, and the turn that starts the zone takes the 118.75 mm left.
            Polyline[] turns = Lines(ElevationScene.Draw(type, "v1"), "spiral");
            Assert.Equal(165, turns.Length);
            // The T12 stretch at its 12 mm, the T10 one at its 10 mm.
            AssertTurn(turns[0], "P1-02", 12, -0.419, -0.075, 0.419, -0.1, LineKind.Solid);
            AssertTurn(turns[59], "P1-02", 12, 0.419, -2.95, -0.419, -3, LineKind.Dashed);
            AssertTurn(turns[60], "P1-04", 10, -0.418, -3, 0.418, -3.059375, LineKind.Solid);
            AssertTurn(turns[161], "P1-04", 10, 0.418, -11.78125, -0.418, -11.86875, LineKind.Dashed);
            AssertTurn(turns[164], "P1-04", 10, -0.418, -11.95625, 0.418, -12, LineKind.Solid);

            IReadOnlyList<SectionCut> cuts = Cuts(type);
            Assert.Equal(new[] { ("A", 1500.0), ("B", 7500.0) }, cuts.Select(cut => (cut.Letter, cut.At)));
            Scene first = SectionScene.Draw(type, cuts[0], "v1"), second = SectionScene.Draw(type, cuts[1], "v1");
            Assert.Equal(0.419, Assert.IsType<Arc>(Assert.Single(Layer(first, "spiral").Primitives)).Radius, 6);
            Assert.Equal(0.418, Assert.IsType<Arc>(Assert.Single(Layer(second, "spiral").Primitives)).Radius, 6);
        }

        [Fact]
        public void A_half_turn_that_ends_at_its_stretch_s_end_is_drawn()
        {
            // A spiral of T10@103.2 from 75 mm (#1561) down to 1.494 m, then T10@150 over the rest of a 12 m cage; the core gives the first
            // stretch the bars P1-02 and P1-03, the second P1-04 and P1-05. Three flat half turns of 25.8 mm (#1892) and 26 of 51.6 end at
            // 1494.0000000000002 in floating point: a hair past where the first stretch ends, within the core's tolerance
            // (BarCutting.Tolerance). So its 29th half turn is drawn, and the second stretch starts with a front half turn
            // of its own.
            var spiral = new[]
            {
                new SpiralZoneRow(0, "P1", 0, 1494, 10, 103.2), new SpiralZoneRow(1, "P1", 1494, 12000, 10, 150),
            };
            PileTypeSchedule type = One(Schedule(Pile, "P1", SixteenT20, spiral, Rings));

            Polyline[] turns = Lines(ElevationScene.Draw(type, "v1"), "spiral");

            Assert.Equal(170, turns.Length);       // 29, then 138 over the toe's flat three
            AssertTurn(turns[28], "P1-02", 10, -0.42, -1.4424, 0.42, -1.494, LineKind.Solid);
            Assert.Equal((new EntityRef("bar", "P1-04"), LineKind.Solid), (turns[29].Entity, turns[29].Stroke.Kind));
            Assert.Equal(-1.494, turns[29].Points[0].Y, 9);
        }

        [Fact]
        public void Each_cut_is_marked_outside_both_faces_and_lettered()
        {
            // The middle at 11.40 m is in the lap. B stands 200 mm before it at 11.00 m (#1524). The page draws each cut's
            // marks from 4 to 12 of its pixels outside each face, and its letter 15 outside (build.py:157-177).
            PileTypeSchedule type = StockLap();
            Scene scene = ElevationScene.Draw(type, "v2");
            IReadOnlyList<SectionCut> cuts = Cuts(type);
            Assert.Equal(new[] { ("A", 2400.0), ("B", 8000.0) }, cuts.Select(cut => (cut.Letter, cut.At)));
            double px = 1.0 / 110;                                      // m: one of the page's pixels across

            Polyline[] marks = Lines(scene, "section-cut");
            (double From, double To, double At)[] expected =
            {
                (-0.5 - 12 * px, -0.5 - 4 * px, -2.4), (0.5 + 4 * px, 0.5 + 12 * px, -2.4),
                (-0.5 - 12 * px, -0.5 - 4 * px, -8), (0.5 + 4 * px, 0.5 + 12 * px, -8),
            };
            Assert.Equal(expected.Length, marks.Length);
            for (int i = 0; i < marks.Length; i++)
            {
                AssertPoints(marks[i].Points, (expected[i].From, expected[i].At), (expected[i].To, expected[i].At));
                Assert.False(marks[i].Closed);
                AssertStroke(marks[i].Stroke, "drawing.section-cut", 1.8);
                Assert.Equal(new EntityRef("type", "P1"), marks[i].Entity);
            }

            // The letters come after the three levels' labels: each cut's on the left, then on the right.
            Label[] texts = Labels(scene, "annotation");
            Assert.Equal(new[] { "0.00", "4.80", "18.00" }, texts.Take(3).Select(text => text.Text));
            AssertLabel(texts[3], -0.5 - 15 * px, -2.4, "A", LabelAlignment.MiddleRight);
            AssertLabel(texts[4], 0.5 + 15 * px, -2.4, "A", LabelAlignment.MiddleLeft);
            AssertLabel(texts[5], -0.5 - 15 * px, -8, "B", LabelAlignment.MiddleRight);
            AssertLabel(texts[6], 0.5 + 15 * px, -8, "B", LabelAlignment.MiddleLeft);
        }

        [Fact]
        public void The_texts_are_written_where_the_page_writes_them()
        {
            // A pile like the page's P1 (#350). Each of the page's offsets is read in its pixels: the pile 110 px wide and the
            // cage 440 px tall, so one is 1/110 of the pile across and 1/440 of the cage down.
            PileTypeSchedule type = TwoPatterns();
            Scene scene = ElevationScene.Draw(type, "v1");
            Assert.Equal(new[] { ("A", 1500.0), ("B", 7000.0), ("C", 15000.0) }, Cuts(type).Select(cut => (cut.Letter, cut.At)));
            IReadOnlyList<Primitive> annotation = Layer(scene, "annotation").Primitives;
            double across = 1.2 / 110, down = 18.0 / 440;      // m: one of the page's pixels, across and down

            Assert.Equal(20, annotation.Count);

            // 0 to 7: each level in turn, a tick from 14 px outside the left face to it, then its depth in metres beside it.
            (double At, string Metres)[] levels = { (0, "0.00"), (-3, "3.00"), (-11, "11.00"), (-18, "18.00") };
            for (int i = 0; i < levels.Length; i++)
            {
                Polyline tick = Assert.IsType<Polyline>(annotation[2 * i]);
                AssertPoints(tick.Points, (-0.6 - 14 * across, levels[i].At), (-0.6, levels[i].At));
                Assert.False(tick.Closed);
                AssertStroke(tick.Stroke, "drawing.annotation", 1);
                Assert.Equal(new EntityRef("type", "P1"), tick.Entity);
                AssertLabel(Assert.IsType<Label>(annotation[2 * i + 1]), -0.6 - 17 * across, levels[i].At, levels[i].Metres,
                    LabelAlignment.MiddleRight);
            }

            // 8 to 13: each cut's letter, 15 px outside the left face, then outside the right.
            (string Letter, double At)[] letters = { ("A", -1.5), ("B", -7), ("C", -15) };
            for (int i = 0; i < letters.Length; i++)
            {
                AssertLabel(Assert.IsType<Label>(annotation[8 + 2 * i]), -(0.6 + 15 * across), letters[i].At, letters[i].Letter,
                    LabelAlignment.MiddleRight);
                AssertLabel(Assert.IsType<Label>(annotation[9 + 2 * i]), 0.6 + 15 * across, letters[i].At, letters[i].Letter,
                    LabelAlignment.MiddleLeft);
            }

            // 14 to 17: each longitudinal zone's bars, then each spiral stretch's pitch, 30 px outside the right face; a
            // spiral's 14 px below the middle of its stretch, the first of which starts at 75 mm (#1561).
            double beside = 0.6 + 30 * across;
            AssertLabel(Assert.IsType<Label>(annotation[14]), beside, -5.5, "20 H25", LabelAlignment.MiddleLeft);
            AssertLabel(Assert.IsType<Label>(annotation[15]), beside, -14.5, "10 H25", LabelAlignment.MiddleLeft);
            AssertLabel(Assert.IsType<Label>(annotation[16]), beside, -1.5375 - 14 * down, "(03, 04) H12@100", LabelAlignment.MiddleLeft);
            AssertLabel(Assert.IsType<Label>(annotation[17]), beside, -10.5 - 14 * down, "(05, 06) H12@150", LabelAlignment.MiddleLeft);

            // 18 and 19: the title, 18 px under the cage, and the note on the cage's proportion and the scene's exaggeration,
            // 34 px under it.
            AssertLabel(Assert.IsType<Label>(annotation[18]), 0, -18 - 18 * down, "P1 \u00B7 rings H16 @ 2.00 m", LabelAlignment.Centre);
            AssertLabel(Assert.IsType<Label>(annotation[19]), 0, -18 - 34 * down, "drawn 4\u00D7 as tall as wide \u00B7 vertical 0.27",
                LabelAlignment.Centre);
        }

        [Fact]
        public void Levels_within_the_core_s_tolerance_are_written_once()
        {
            // The ends of two kinds of zone are not checked against each other, so they can lie a hair apart: the
            // longitudinal bars' first zone here ends at 1609.9999999, and the spiral's at 1610, and the core gives no issue. The elevation's levels are PileSections' own, which
            // keep two ends within the tolerance as one, the shallower, for the cuts too; so the level is written once.
            var longitudinal = new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 1609.9999999, 16, 20), new LongitudinalZoneRow(1, "P1", 1609.9999999, 12000, 16, 20),
            };
            var spiral = new[]
            {
                new SpiralZoneRow(0, "P1", 0, 1610, 10, 150), new SpiralZoneRow(1, "P1", 1610, 12000, 10, 150),
            };
            PileTypeSchedule type = One(Schedule(Pile, "P1", longitudinal, spiral, Rings));
            Assert.Equal(new[] { (75.0, 1610.0), (1610.0, 12000.0) },
                SpiralBars(type).Select(bar => (bar.From, bar.To)).Distinct());
            IReadOnlyList<Primitive> annotation = Layer(ElevationScene.Draw(type, "v1"), "annotation").Primitives;
            Label[] texts = annotation.OfType<Label>().ToArray();
            Polyline[] ticks = annotation.OfType<Polyline>().ToArray();

            Assert.Equal("1.61", Assert.Single(texts, text => text.Text == "1.61").Text);
            Assert.Equal(3, ticks.Length);              // one for each of 0, 1.61 and 12.00 m
            Assert.Equal(new[] { "0.00", "1.61", "12.00" }, texts.Take(3).Select(text => text.Text));
            double across = 1.0 / 110;                  // m: one of the page's pixels across
            double level = -1.6099999999;               // m: where the shallower of the two ends lies
            AssertPoints(ticks[1].Points, (-0.5 - 14 * across, level), (-0.5, level));
            AssertLabel(texts[1], -0.5 - 17 * across, level, "1.61", LabelAlignment.MiddleRight);
        }

        [Fact]
        public void The_title_lists_each_ring_zone()
        {
            // Rings T16@2000 down to 6 m, then T12@3000 to the cage's 12 m bottom: the title names both, in zone order.
            var rings = new[] { new RingZoneRow(0, "P1", 0, 6000, 16, 2000), new RingZoneRow(1, "P1", 6000, 12000, 12, 3000) };
            PileTypeSchedule type = One(Schedule(Pile, "P1", SixteenT20, Spiral, rings));

            Assert.Contains("P1 \u00B7 rings H16 @ 2.00 m, H12 @ 3.00 m",
                Labels(ElevationScene.Draw(type, "v1"), "annotation").Select(text => text.Text));
        }

        [Fact]
        public void The_texts_write_a_point_in_every_culture()
        {
            // A spiral of T10@128.8 down to 1.61 m, then T10@150 over the rest of a 12 m cage: its pitch has a decimal
            // fraction, 128.8, and its first stretch ends at 1.61 m. German writes a decimal comma, 1,61 and 0,33: every
            // number takes the invariant culture, so no text changes with the thread's.
            var spiral = new[]
            {
                new SpiralZoneRow(0, "P1", 0, 1610, 10, 128.8), new SpiralZoneRow(1, "P1", 1610, 12000, 10, 150),
            };
            PileTypeSchedule type = One(Schedule(Pile, "P1", SixteenT20, spiral, Rings));
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(new[] { "0.00", "1.61", "12.00", "A", "A", "B", "B", "16 H20", "(02, 03) H10@128.8", "(04, 05) H10@150",
                                     "P1 \u00B7 rings H16 @ 2.50 m", "drawn 4\u00D7 as tall as wide \u00B7 vertical 0.33" },
                    Labels(ElevationScene.Draw(type, "v1"), "annotation").Select(text => text.Text));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Fact]
        public void A_type_whose_bars_run_into_each_other_is_not_drawn()
        {
            // Rings no further apart than their bar's size (V-01): the bars are made, and none is drawn.
            PileSchedule schedule = Schedule(Pile, "P1", SixteenT20, Spiral, new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 16) });
            PileTypeSchedule type = Assert.Single(schedule.Types);
            Assert.Empty(type.Blocked);
            Assert.True(type.BarsCollide);

            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(type, "v1"));
        }

        [Fact]
        public void The_cage_is_drawn_four_times_as_tall_as_the_pile_is_wide()
        {
            Assert.Equal(4 * 1000.0 / 12000, ElevationScene.Exaggeration(new PileTypeRow(0, "P1", 1000, 75, 12000, 2)), 12);
            Assert.Equal(4 * 1200.0 / 30000, ElevationScene.Exaggeration(new PileTypeRow(0, "P2", 1200, 75, 30000, 8)), 12);
            Assert.Equal(1e6, ElevationScene.Exaggeration(new PileTypeRow(0, "P3", 7812.5, 75, 0.03125, 1)));
        }

        [Fact]
        public void A_scene_takes_the_exaggeration_up_to_its_limit_and_no_further()
        {
            // At the limit: 4 * 7812.5 / 0.03125 is exactly 1e6, the most a scene takes. The low end, 1e-6, cannot come from
            // the core: V-01 refuses a cage longer than 200000 mm, and below it so long a cage needs a pile narrower than
            // 0.05 mm, in which no cage fits (F-01).
            // So short a cage is warned of, and has no spiral (V-06, Z-02, #1839).
            PileTypeSchedule at = Assert.Single(Schedule(new PileTypeRow(0, "P1", 7812.5, 75, 0.03125, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03125, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03125, 10, 150) }, new RingZoneRow[0]).Types);
            Assert.Equal(1e6, ElevationScene.Draw(at, "v1").VerticalExaggeration);

            // Past it: 4 * 7812.5 / 0.03 is past 1e6. The drawing asks the scene before it builds one, so it refuses with its
            // own exception, not with the ArgumentOutOfRangeException of the scene's constructor.
            PileTypeSchedule past = Assert.Single(Schedule(new PileTypeRow(0, "P1", 7812.5, 75, 0.03, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 0.03, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 0.03, 10, 150) }, new RingZoneRow[0]).Types);
            Assert.False(Scene.TakesExaggeration(ElevationScene.Exaggeration(past.Row)));
            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(past, "v1"));
        }

        [Fact]
        public void A_null_type_or_row_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => ElevationScene.Draw(null, "v1"));
            Assert.Throws<ArgumentNullException>(() => ElevationScene.Exaggeration(null));
        }

        [Fact]
        public void A_given_exaggeration_is_drawn_and_its_texts_follow_it()
        {
            // Sheet 2 (#1313) draws the cage at its own height: 0.5 on an 18 m cage of a 1200 mm pile is 7.5 times as tall as
            // wide, so a page pixel down is 18 m / (7.5 x 110).
            Scene scene = ElevationScene.Draw(Capped(), "v1", 0.5);
            double across = 1.2 / 110, down = 18.0 / (7.5 * 110), half = 1.8;      // m
            IReadOnlyList<Primitive> annotation = Layer(scene, "annotation").Primitives;

            Assert.Equal(0.5, scene.VerticalExaggeration);
            AssertLabel(Assert.IsType<Label>(annotation[18]), 0, -18 - 18 * down, "P1 \u00B7 rings H16 @ 2.00 m", LabelAlignment.Centre);
            AssertLabel(Assert.IsType<Label>(annotation[19]), 0, -18 - 34 * down, "drawn 7.5\u00D7 as tall as wide \u00B7 vertical 0.50",
                LabelAlignment.Centre);
            // The cap's marks take the same pixel down.
            AssertMark(annotation[20], -half + 98 * across, 1.425, -6 * down, across);

            // The fixed overload is not changed by it.
            Assert.Equal("drawn 4\u00D7 as tall as wide \u00B7 vertical 0.27",
                         Assert.IsType<Label>(Layer(ElevationScene.Draw(Capped(), "v1"), "annotation").Primitives[19]).Text);
        }

        [Fact]
        public void Sheet_2_s_exaggeration_rounds_the_proportion_and_draws_the_cap_s_breaks_at_its_pixel()
        {
            // Sheet 2's own exaggeration on the capped P1: the cage 524 / (1 + 1425 / 18000) mm tall, its 1500 mm cap drawn
            // 1500 / 18000 of that thick, 40.46 mm, and the pile no wider than that (#1329, «1. ≤ cap thickness»): 1:29.66
            // across. So the cage is drawn 18000 / 1500 = 12 times as tall as wide, at 1200 / 1500 = 0.8 vertical; the note
            // rounds the proportion to two places, so a float a hair off 12 is written 12.
            PileTypeSchedule type = Capped();
            double exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            Assert.Equal(0.8, exaggeration, 12);
            double tall = exaggeration * 18000 / 1200;
            Assert.Equal(12, tall, 9);
            Scene scene = ElevationScene.Draw(type, "v1", exaggeration);

            Assert.Equal("drawn 12\u00D7 as tall as wide \u00B7 vertical 0.80",
                         Assert.IsType<Label>(Layer(scene, "annotation").Primitives[19]).Text);

            // The break lines take the given exaggeration's pixel down, not the Drawing tab's 4.
            double across = 1.2 / 110, down = 18.0 / (tall * 110), half = 1.8;      // m
            IReadOnlyList<Primitive> cap = Layer(scene, "cap").Primitives;
            foreach ((int i, int side) in new[] { (3, -1), (4, 1) })
            {
                double x = side * half;
                AssertPoints(Assert.IsType<Polyline>(cap[i]).Points, (x, 1.425 + 6 * down), (x, 0.675 + 6 * down),
                    (x - side * 4 * across, 0.675 + 2 * down), (x + side * 4 * across, 0.675 - 2 * down), (x, 0.675 - 6 * down),
                    (x, -0.075 - 6 * down));
            }
        }

        [Fact]
        public void On_paper_the_elevation_is_named_under_its_cage_in_place_of_the_title_and_the_note()
        {
            // #1361: sheet 2 names the elevation «ELEVATION P1 · NTS», as step 2's elevation block writes it and rev 7 keeps it
            // (docs/rebarx/pages/2026-12-16-drawing-sheet-elevation-full/build.py:427): 5 mm of paper, centred on the pile's
            // axis, its line 18.5 mm below the foot to clear the diameter. The capped P1 is printed at 1:29.66 across under a vertical
            // exaggeration of 0.8 (#1329), so a millimetre of paper down is 29.66 / 0.8 of the model's.
            PileTypeSchedule type = Capped();
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            Assert.Equal(29.66, ratio, 2);
            Scene paper = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            Scene screen = ElevationScene.Draw(type, "v1", exaggeration);
            IReadOnlyList<Primitive> named = Layer(paper, "annotation").Primitives, shown = Layer(screen, "annotation").Primitives;

            Assert.Equal(24, shown.Count);
            Assert.Equal(60, named.Count);
            Assert.Equal("DDDDDPPPPLLLLLLMPLLMPLMPLLMPLLMPLLLMPLMPLMPLPLPPLPPLPLPLDPLD", string.Concat(named.Select(p => p is Polyline ? "P" : p is Marker ? "M" : p is Dimension ? "D" : "L")));
            Assert.Equal(new[] { "A", "A", "B", "B", "C", "C" }, named.OfType<Label>().Where(l => l.Text.Length == 1).Select(l => l.Text));
            Assert.Equal(new[] { -18.0, -0.075, 0, 1.425 }, named.OfType<Polyline>().Where(p => p.Closed).Select(p => Math.Round(p.Points[0].Y, 6)).OrderBy(y => y));
            Assert.Contains(named.OfType<Label>(), l => l.Text == "SOFFIT −2.575");
            Assert.All(named.OfType<Label>(), l => Assert.Equal(SizeUnit.Paper, l.Unit));
            Assert.Equal(new[] { "20 H25", "10 H25", "(04, 05) H12@100", "(06, 07) H12@150" }, shown.Skip(14).Take(4).Cast<Label>().Select(l => l.Text));
            Assert.Equal(8, named.OfType<Marker>().Count());
            Assert.Equal(6, named.OfType<Dimension>().Count(d => d.From.X == d.To.X));
            foreach (Label cap in shown.Skip(20).OfType<Label>())
            {
                var words = Assert.Single(named.OfType<Label>(), l => l.Text == cap.Text);
                Assert.Equal(RebarXSheet2.TextMm, words.Size);
            }
            foreach (Polygon mark in shown.Skip(20).OfType<Polygon>())
                Assert.Contains(named.OfType<Polyline>(), l => l.Closed && l.Points.Count == 3 && Math.Abs(l.Points[0].Y - mark.Outer[0].Y) < 1e-9);
            Assert.Equal(-18.0, Assert.Single(named.OfType<Dimension>(), d => d.From.Y == d.To.Y).From.Y, 9);
            Label name = Assert.Single(named.OfType<Label>(), l => l.Text.StartsWith("ELEVATION "));
            Assert.Equal("ELEVATION P1 \u00B7 NTS", name.Text);
            Assert.Equal(0, name.Anchor.X, 9);
            Assert.Equal(-(18000 + 18.5 * ratio / exaggeration) / 1000, name.Anchor.Y, 9);
            Assert.Equal((5.0, SizeUnit.Paper, LabelAlignment.BottomCentre, 0.0, "drawing.annotation"),
                         (name.Size, name.Unit, name.Alignment, name.Angle, name.Role));
            Assert.Equal(new EntityRef("type", "P1"), name.Entity);
            Assert.DoesNotContain(named.OfType<Label>(), label => label.Text.StartsWith("drawn ", StringComparison.Ordinal)
                                                                  || label.Text.StartsWith("P1 \u00B7 rings", StringComparison.Ordinal));

            // All concrete and steel outside the cap still match the screen.
            Assert.Equal(screen.Layers.Select(layer => layer.Id), paper.Layers.Select(layer => layer.Id));
            Assert.Equal(screen.VerticalExaggeration, paper.VerticalExaggeration);
            foreach (Layer layer in screen.Layers.Where(layer => layer.Id != "annotation" && layer.Id != "cap" && layer.Id != "section-cut"))
                AssertSameLayer(layer, Layer(paper, layer.Id));
            Assert.Equal(0.6 + (8.8 + SheetFont.PrintedMm("PILE EMBEDMENT")) * ratio / 1000, Layer(paper, "cap").Primitives[0].Bounds.MaxX, 9);
        }

        [Fact]
        public void On_paper_each_mark_stretch_ring_zone_and_lap_is_called_out_level_in_the_one_label_form()
        {
            // #1328 b3a (#1412; decision 4, #1313 -7905884133): on paper the zones' texts give way to rev 7's callouts
            // (docs/rebarx/pages/2026-12-21-sheet-2-content/build.py:564-621). Each callout is a dot on what it names, a leader
            // out to one column right of the pile, and its words in the one label form. TwoPatterns' P1 prints at 1:20 across
            // under a vertical exaggeration of 0.5395 (RebarXSheet2's own), so a millimetre of paper is 20 mm of the model
            // across and 37.07 mm down. A line's pitch, 1.45 × 3.5 mm, is 188.1 mm.
            PileTypeSchedule type = TwoPatterns(toe: -20.5);
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            Assert.Equal(20, ratio, 9);
            double down = ratio / exaggeration / 1000;                              // m of the model a mm of paper down
            Scene paper = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            List<(Marker Dot, Polyline Leader, Label[] Lines)> callouts = Callouts(paper);

            // Each longitudinal mark, spiral stretch, ring zone and lap is called out once, in the order of the depths they
            // stand at, each with its dot on the layer of what it names:
            // Each dot stands clear of the rest (#1987): a bar's and the lap's where a turn is at the cage's left, a line's pitch,
            // 188.1 mm, from every ring; a spiral's where a front half crosses the axis; a ring's 1 mm of paper, 37 mm, from every
            // turn at the right.
            // - 03, 04 would stand at its stretch's middle, 1.5375 m, too near cut A's level, 1.5 m. It stands on the front half
            //   nearest it that is a line's pitch from the level or more, 1.7 to 1.75 m: at its middle, 1.725 m, on the axis.
            // - 01 would stand at its bar's middle, 6 m. A ring is at 6.075 m, and the turn at 5.9625 m is 112.5 mm from it, so it
            //   stands at the one before, 5.8125 m.
            // - 07 would stand at its zone's middle, 9 m. The ring nearest is at 8.075 m, 62.5 mm from the nearest turn at the
            //   right, so it stands there.
            // - 05, 06 would stand at its stretch's middle, 10.4625 m, as the spiral ends 75 over the toe (#1561), between front halves
            //   with their middles at 10.35 and 10.5 m: at the nearer.
            // - The lap would stand at its middle, 11.5 m: at 11.5125 m, on its box's right edge, 513 mm out. Its length is counted in its lower
            //   bar's diameter, 1000 / 25 = 40Ø. Ten more lines reach 12 m without lapping. Its TOP is a level, though the type has no cap: its piles share
            //   the cut-off −2.5, and −2.5 − 11 = −13.500 (#1544).
            // - 02 would stand at its bar's middle, 14.5 m, which is cut C's level. It stands at the turn at the left nearest it that
            //   is a line's pitch away and from every ring, 14.8125 m: the one at 14.2125 m is 137.5 mm from the ring at 14.075 m.
            // - The cover stands 750 mm over the cage's foot, on the pile's face (#1412).
            Assert.Equal(1500, Cuts(type)[0].At, 9);
            Assert.Equal(14962.5, Cuts(type)[2].At, 9);
            var expected = new[]
            {
                ("bar:P1-03", "spiral", "(03, 04) H12 @100 / +1.5 TURNS AT TOP", 0.0, -1.725),
                ("bar:P1-01", "bar.", "(01) 20 H25", 0.5005 * Math.Cos(Math.PI / 10), -5.8125),
                ("bar:P1-07", "ring", "(07) 10 H16 @2000, / LAST 1850", 0.48, -8.075),
                ("bar:P1-05", "spiral", "(05, 06) H12 @150 / TOP \u22125.500 / +1.5 TURNS AT TOE", 0.0, -10.5),
                ("type:P1", "lap", "LAP 1000 mm (40d) / 10 OF 20 BARS / TOP \u221213.500", 0.513, -11.5125),
                ("bar:P1-02", "bar.", "(02) 10 H25", 0.5005 * Math.Cos(Math.PI / 10) - 0.040, -14.5125),
                ("type:P1", "concrete", "COVER 75", 0.6, -17.25),
            };
            Assert.Equal(expected.Select(e => (e.Item1, e.Item3)),
                         callouts.Select(c => (c.Dot.Entity.ToString(), string.Join(" / ", c.Lines.Select(l => l.Text)))));
            for (int i = 0; i < expected.Length; i++)
            {
                (Marker dot, Polyline leader, Label[] lines) = callouts[i];
                Assert.Equal(expected[i].Item4, dot.Point.X, 9);
                Assert.Equal(expected[i].Item5, dot.Point.Y, 9);
                Assert.Contains(paper.Layers.Where(layer => layer.Id.StartsWith(expected[i].Item2, StringComparison.Ordinal)).SelectMany(layer => layer.Primitives),
                                p => p.Entity == dot.Entity && OnOutline(p, dot.Point));
                AssertCalloutForm(dot, leader, lines, 0.6, ratio / 1000, down);

                // Every leader runs level here: the text's first line stands at the dot's depth.
                Assert.Equal(2, leader.Points.Count);
                Assert.Equal(dot.Point.Y, lines[0].Anchor.Y, 9);
            }
            AssertCalloutsClear(callouts, type, 0, down);

            // On the screen the zones' short texts stay, and no callout is drawn.
            IReadOnlyList<Primitive> shown = Layer(ElevationScene.Draw(type, "v1", exaggeration), "annotation").Primitives;
            Assert.Empty(shown.OfType<Marker>());
            Assert.Equal(new[] { "20 H25", "10 H25", "(03, 04) H12@100", "(05, 06) H12@150" },
                         shown.OfType<Label>().Where(l => l.Anchor.X > 0 && l.Text.Contains("H")).Select(l => l.Text));
        }

        // #2070, A to F. A and B differ only in where the cage is lifted.
        internal static PileTypeSchedule BundleTrialType(string row, double? pileDiameter = null, double ringSpacing = 2000, bool belowHead = true)
        {
            double diameter = pileDiameter ?? (row == "D" ? 1500 : 1200);
            double cage = row == "E" ? 9000 : row == "D" || row == "F" || row == "H" || row == "I" ? 24000 : 24900;
            double lift = row == "B" || row == "F" ? Example.AnyCage : double.NaN;
            var zones = new List<LongitudinalZoneRow>();
            void Zone(double from, double to, int count, int size, int bundle = 1)
                => zones.Add(new LongitudinalZoneRow(zones.Count, "P1", from, to, count, size, bundle));
            switch (row)
            {
                case "A":
                case "B": Zone(0, 20900, 26, 32, 2); Zone(20900, cage, 13, 32); break;
                case "C": Zone(0, 20900, 26, 32, 2); Zone(20900, cage, 26, 25, 2); break;
                case "D": Zone(0, 12000, 36, 32, 3); Zone(12000, cage, 12, 32); break;
                case "E": Zone(0, cage, 24, 32, 2); break;
                case "I": Zone(0, 15000, 16, 32); Zone(15000, 20000, 12, 32); Zone(20000, cage, 8, 32); break;
                case "H": Zone(0, 15000, 24, 32, 2); Zone(15000, cage, 6, 32); break;
                case "F": Zone(0, 12000, 20, 32); Zone(12000, cage, 10, 32); break;
                // One short bundled zone after A's first. Its name cannot fit there and must clear the whole column.
                case "G": Zone(0, 20900, 26, 32, 2); Zone(20900, 21000, 26, 32, 2); Zone(21000, cage, 13, 32); break;
                default: throw new ArgumentOutOfRangeException(nameof(row));
            }
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, maxLiftedCageLength: lift, transverseBelowHead: belowHead),
                new[] { new PileTypeRow(0, "P1", diameter, 100, cage, 1) }, zones.ToArray(),
                new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, cage, 20, ringSpacing) },
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -2 - (cage + 100) / 1000, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();
        }

        /// <summary>Every lap track stays clear of the other pattern, including the fourth track of a pair.</summary>
        [Theory]
        [InlineData("H", 1700, 529.3, 625.3, 265.0, 361.0)]
        [InlineData("F", 1400, 492.8, 544.0, 125.6, 176.8)]
        public void Lapped_patterns_keep_their_whole_bands_apart(string row, double diameter, double firstInner,
            double firstOuter, double secondInner, double secondOuter)
        {
            var type = BundleTrialType(row, diameter);
            var xs = Lines(ElevationScene.Draw(type, "v1"), "bar.1").Select(l => l.Points[0].X * 1000).Where(x => x > 0).ToArray();
            // H continues one member of a pair. Its five pieces use four tracks inwards from 625.3 mm, its place at 30 degrees.
            // The other four tracks start from 361 mm, the 60-degree place. F has three single pieces followed by two.
            int split = row == "H" ? 5 : 3;
            var first = xs.Take(split).ToArray();
            var second = xs.Skip(split).ToArray();
            Assert.Equal(row == "H" ? 9 : 5, xs.Length);
            Assert.True(first.Min() - second.Max() >= 2.4 * 32, string.Join(", ", xs));
            Assert.Equal(firstInner, first.Min(), 1);
            Assert.Equal(firstOuter, first.Max(), 1);
            Assert.Equal(secondInner, second.Min(), 1);
            Assert.Equal(secondOuter, second.Max(), 1);
        }

        /// <summary>
        /// On the Ø1700 pile the bars that go on are paired with bars that stop, and other places hold two that stop. Each pair
        /// stands where a section has that very pair, not where it has another pair with one bar alike.
        /// </summary>
        [Fact]
        public void A_bundle_stands_where_the_section_has_that_bundle()
        {
            var type = BundleTrialType("H", 1700);
            var held = SectionScene.PlacesAt(type, 1, type.Lines.SelectMany(l => l.Bars).Where(b => b.From <= 1 && 1 <= b.To));
            var going = type.Lines.Where(l => l.Bars.Max(b => b.To) > 15001).SelectMany(l => l.Bars).ToHashSet();
            double Place(bool goesOn) => held.Select((here, i) => (here, x: 722 * Math.Abs(Math.Cos(type.Layout.AngleAt(1, i, held.Count)))))
                .Where(h => h.here.Any(going.Contains) == goesOn).Max(h => h.x);
            Assert.Equal(722 * Math.Cos(Math.PI / 6), Place(true), 6);
            Assert.Equal(722, Place(false), 6);
            string mark = going.First(b => b.From < 0).Mark;
            var xs = Lines(ElevationScene.Draw(type, "v1"), "bar.1").Where(l => l.Points[0].X > 0).Select(l => (l.Entity.Key, X: l.Points[0].X * 1000)).ToArray();
            Assert.Equal(Place(true), xs.Take(5).Max(l => l.X), 6);
            Assert.Contains(xs.Take(5), l => l.Key == mark);
        }

        /// <summary>
        /// Both groups that stop lap, and stand at the same places seen from the side. The second one's band, not its first
        /// track, is in the middle of the gap.
        /// </summary>
        [Fact]
        public void A_lapped_pattern_in_the_gap_leaves_the_same_room_on_both_sides()
        {
            var xs = Lines(ElevationScene.Draw(BundleTrialType("I", 1700), "v1"), "bar.1").Select(l => Math.Round(l.Points[0].X * 1000, 6)).Where(x => x > 0)
                .Distinct().OrderBy(x => x).ToArray();
            Assert.Equal(6, xs.Length);                 // three bands of two tracks, 1.6 x 32 mm apart
            Assert.All(new[] { 0, 2, 4 }, i => Assert.Equal(51.2, xs[i + 1] - xs[i], 4));
            Assert.Equal(722, xs[5], 4);
            Assert.Equal(722 * Math.Sin(Math.PI / 8), xs[1], 4);
            Assert.Equal(xs[2] - xs[1], xs[4] - xs[3], 4);
        }

        /// <summary>
        /// In a small pile the 72-degree place is over 0.2 of the radius, but its lap would end 32.8 mm from the axis, nearer
        /// its mirror image than two patterns may stand.
        /// </summary>
        [Fact]
        public void A_band_that_would_reach_the_axis_uses_the_gap()
        {
            const double radius = (800 - 2 * 100 - 2 * 12 - 32) / 2.0;
            Assert.InRange(radius * Math.Cos(2 * Math.PI / 5) - 51.2, 0, 1.2 * 32);
            var xs = Lines(ElevationScene.Draw(BundleTrialType("F", 800), "v1"), "bar.1").Select(l => l.Points[0].X * 1000).Where(x => x > 0).Skip(3).ToArray();
            Assert.Equal(2, xs.Length);
            double first = radius * Math.Cos(Math.PI / 10) - 51.2;
            Assert.Equal(first / 2, xs.Average(), 4);
        }

        /// <summary>A lone stopping bar one slot from the axis clears the other pattern but lies inside 0.2 R.</summary>
        [Fact]
        public void A_section_place_inside_one_fifth_of_the_radius_uses_the_gap()
        {
            var zones = new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 32, 20),
                                new LongitudinalZoneRow(1, "P1", 6000, 12000, 31, 20) };
            var type = Assert.Single(Schedule(new PileTypeRow(0, "P1", 1700, 75, 12000, 2), "P1", zones, Spiral, Rings).Types);
            var dot = Assert.Single(UpperBars(type), d => d.Entity.Key == "P1-02");
            double radius = 0.755;
            Assert.Equal(radius * Math.Sin(Math.PI / 16), Math.Abs(dot.Point.X), 9);
            var lines = Lines(ElevationScene.Draw(type, "v1"), "bar.1");
            Assert.Equal(radius / 2, Assert.Single(lines, l => l.Entity == dot.Entity && l.Points[0].X > 0).Points[0].X, 9);
        }

        private static Scene BundlePaper(PileTypeSchedule type)
            => ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));

        [Theory]
        [InlineData("A", "01 472 -1700 10300,01 440 -1700 10300,01 408 8900 20900,01 376 8900 20900,02 472 19500 24900")]
        [InlineData("B", "03 472 -1700 8475,01 440 -1700 10300,01 408 7075 19075,01 472 8900 20900,04 440 17675 20900,02 408 19500 24900")]
        [InlineData("C", "01 472 -1700 10300,01 440 -1700 10300,01 408 8900 20900,01 376 8900 20900,02 472 19500 22300,02 440 19500 22300,03 411.5 20900 24900,03 379.5 20900 24900")]
        [InlineData("D", "01 622 -1700 10300,01 590 -1700 10300,01 558 -1700 10300,03 526 8900 12000,03 494 8900 12000,01 462 8900 20900,02 622 19500 24000")]
        [InlineData("E", "01 472 -1700 9000,01 440 -1700 9000")]
        // F has singles. At radius 472, 18 degrees leaves only 23 mm to the side, so the second pattern takes
        // 72 degrees (36 leaves only 67 mm of the required 76.8). Each second track is 1.6 times 32 mm inside its first.
        [InlineData("F", "01 448.899 -1700 10300,01 397.699 8900 20900,02 448.899 19500 24000,01 145.856 -1700 10300,03 94.656 8900 12000")]
        public void Bundle_bars_stand_side_by_side_and_mirror_one_another(string row, string expected)
        {
            PileTypeSchedule type = BundleTrialType(row);
            string[] bars = expected.Split(',');
            foreach (Scene scene in new[] { BundlePaper(type), ElevationScene.Draw(type, "v1") })
            {
                var lines = scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal))
                                 .SelectMany(l => l.Primitives.OfType<Polyline>()).ToList();
                Assert.Equal(2 * bars.Length, lines.Count);
                foreach (string bar in bars)
                {
                    string[] parts = bar.Split(' ');
                    double x = double.Parse(parts[1], CultureInfo.InvariantCulture);
                    double from = double.Parse(parts[2], CultureInfo.InvariantCulture), to = double.Parse(parts[3], CultureInfo.InvariantCulture);
                    foreach (int side in new[] { -1, 1 })
                    {
                        Polyline line = Assert.Single(lines, l => l.Entity.Key == "P1-" + parts[0] && Math.Abs(l.Points[0].X * 1000 - side * x) <= 0.01
                                                                  && Math.Abs(l.Points[0].Y * 1000 + from) <= 0.01);
                        Assert.InRange(Math.Abs(line.Points[1].X * 1000 - side * x), 0, 0.01);
                        Assert.InRange(Math.Abs(line.Points[1].Y * 1000 + to), 0, 0.01);
                    }
                }
            }
        }

        private static PileTypeSchedule Case24() => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: 24000),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 27400, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 20500, 24, 25, 2), new LongitudinalZoneRow(1, "P1", 20500, 21900, 12, 25),
                        new LongitudinalZoneRow(2, "P1", 21900, 27400, 24, 25, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 27400, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 27400, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 0, 0, -2, -29.5) }, null)).Types.Single();

        /// <summary>
        /// Where two runs share a mark at different depths, each has its own callout with its own count (#1459): in case 24 the 12,000 bars
        /// stand 12 from the head and 12 lower down. The schedule alone adds them to 24.
        /// </summary>
        [Fact]
        public void Runs_that_share_a_mark_are_counted_where_they_stand()
        {
            PileTypeSchedule type = Case24();
            Assert.Equal(new[] { 24, 24, 24 }, type.Bars.Where(b => b.Role == BarRole.Longitudinal).Select(b => b.PerPile));
            Assert.Equal(new[] { "(01) 12 H25", "(01) 12 H25", "(02) 12 H25", "(02) 12 H25", "(03) 24 H25" },
                         MainBarCallouts(type).Select(c => c.Lines[0].Text).OrderBy(t => t, StringComparer.Ordinal));
        }

        private static PileTypeSchedule Added(double cage, AddedBarsStart start, params (double From, double To, int Count)[] zones) => PileSchedule.Build(new PileProject(
            new PilePreferences(12000, 40, 40, 40, 100, cover: 75, addedBarsStart: start, spiralEndTurns: SpiralEndTurns.None, maxLiftedCageLength: Example.AnyCage),
            new[] { new PileTypeRow(0, "P1", 1200, 75, cage, 1) }, zones.Select((z, i) => new LongitudinalZoneRow(i, "P1", z.From, z.To, z.Count, 25)).ToArray(),
            new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, 100) }, new[] { new RingZoneRow(0, "P1", 0, cage, 20, 2500) }, new PileRow[0], null)).Types.Single();

        /// <summary>Bars that stop and start again lower down on the same lines, cut alike, are named at both places (ChatGPT's review of #2319).</summary>
        [Fact]
        public void A_run_that_starts_again_on_its_lines_is_named_again()
        {
            PileTypeSchedule type = Added(14000, AddedBarsStart.OneLapAbove, (0, 6000, 20), (6000, 9000, 10), (9000, 14000, 20));
            string mark = type.Lines[19].Bars[0].Mark;
            Assert.Equal(new[] { (mark, 0.0, 6000.0), (mark, 8000.0, 14000.0) }, type.Lines[19].Bars.Select(b => (b.Mark, b.From, b.To)));
            var named = MainBarCallouts(type).Where(c => c.Dot.Entity.Key == mark).OrderByDescending(c => c.Dot.Point.Y).ToArray();
            Assert.Equal(new[] { "10 H25", "10 H25" }, named.Select(c => c.Lines[0].Text.Substring(5)));
            Assert.True(named[0].Dot.Point.Y > -6 && named[1].Dot.Point.Y < -8);
        }

        /// <summary>Two runs beside each other but for 100 mm have one callout, with the level where the lower one ends (ChatGPT's review of #2319).</summary>
        [Fact]
        public void Runs_that_stand_together_are_named_once()
        {
            var type = Added(12000, AddedBarsStart.AtZoneTop, (0, 100, 10), (100, 12100, 20));
            var named = Assert.Single(MainBarCallouts(type), c => c.Dot.Entity.Key == "P1-01");
            Assert.Equal(new[] { "(01) 20 H25", "BOTTOM 12.100" }, named.Lines.Select(l => l.Text));
        }

        /// <summary>A main bar's callout counts the bar lines that hold its mark where its dot stands, whatever shares the mark elsewhere.</summary>
        [Fact]
        public void Every_main_bar_callout_counts_the_bars_at_its_dot()
        {
            // ChatGPT's review of #2319: ten bars from the head, and ten identical ones that start lower down, at a turn for one of these depths.
            // The last two share a mark over all but 100 and 10 mm.
            var types = new[] { "A", "B", "C", "D", "E", "F", "G" }.Select(row => BundleTrialType(row)).Concat(new[] { Case24(), PairedPile(fewer: true), PairedPile(fewer: true, change: 10300),
                Added(12000, AddedBarsStart.AtZoneTop, (0, 100, 10), (100, 12100, 20)), Added(20000, AddedBarsStart.AtZoneTop, (0, 19900, 10), (19900, 19910, 16), (19910, 20000, 20)) })
                .Concat(Enumerable.Range(0, 8).Select(i => 5925.0 + 25 * i).Select(at => Added(at + 12000, AddedBarsStart.AtZoneTop, (0, at, 10), (at, at + 12000, 20))));
            foreach (PileTypeSchedule type in types)
                foreach (var callout in MainBarCallouts(type))
                {
                    double at = -1000 * callout.Dot.Point.Y;
                    int there = type.Lines.Count(line => line.Bars.Any(b => b.Mark == callout.Dot.Entity.Key && b.From <= at && at <= b.To));
                    Assert.StartsWith("(" + callout.Dot.Entity.Key.Substring(3) + ") " + there + " H", callout.Lines[0].Text);
                }
        }

        private static IEnumerable<(Marker Dot, Polyline Leader, Label[] Lines)> MainBarCallouts(PileTypeSchedule type) => Callouts(BundlePaper(type)).Where(c =>
            type.Bars.Any(b => b.Role == BarRole.Longitudinal && b.Mark == c.Dot.Entity.Key));

        /// <summary>Case 24 names the two staggered lines together only above their first lap.</summary>
        [Fact]
        public void Bundle_name_identifies_the_pair_above_the_first_lap()
        {
            var type = Case24();
            var scene = BundlePaper(type);
            var calls = Callouts(scene).Where(c => c.Lines[0].Text.Contains("\u00D7")).OrderByDescending(c => c.Dot.Point.Y).ToArray();
            Assert.Equal(new[] { "12\u00D72H25 \u00B7 (01) + (02)", "12\u00D72H25", "12\u00D72H25" },
                         calls.Select(c => Assert.Single(c.Lines).Text));
            var dot = calls[0].Dot.Point;
            // (02) starts 1000 above the head and runs 10050. Its lap starts 1500 before its end.
            Assert.True(-1000 * dot.Y > 0 && -1000 * dot.Y < 10050 - 1000 - 1500);
            Assert.Contains(scene.Layers.Where(l => l.Id.StartsWith("bar.")).SelectMany(l => l.Primitives.OfType<Polyline>()),
                b => (b.Entity.Key == "P1-01" || b.Entity.Key == "P1-02") && Math.Abs(b.Points[0].X - dot.X) < 1e-8
                     && b.Points[0].Y >= dot.Y && b.Points[1].Y <= dot.Y);
        }

        // In A, C and D the first lap stands at a cage joint, where a bundle's laps are level: every bar of it runs from -1700 to 10300, one mark (#1459).
        // The name then stands for the whole zone, nearest its middle: 10450 in A and C, 6000 in D. A and C have the same bars there, so the same place.
        [Theory]
        [InlineData("A", "13\u00D72H32", 472, 8790)]
        [InlineData("C", "13\u00D72H32", 472, 8790)]
        [InlineData("C", "13\u00D72H25", 411.5, 23910)]
        [InlineData("D", "12\u00D73H32", 622, 5772)]
        [InlineData("E", "12\u00D72H32", 472, 5027.7)]
        public void Bundle_name_points_to_its_own_zone(string row, string name, double x, double at)
        {
            var callout = Assert.Single(Callouts(BundlePaper(BundleTrialType(row))), c => c.Lines[0].Text == name);
            Assert.Equal(new EntityRef("type", "P1"), callout.Dot.Entity);
            Assert.Equal(2, callout.Leader.Points.Count);
            Assert.InRange(Math.Abs(1000 * callout.Dot.Point.X - x), 0, 0.01);
            Assert.InRange(-1000 * callout.Dot.Point.Y, at - 5, at + 5);
        }

        [Theory]
        [InlineData("A", 1)]
        [InlineData("B", 1)]
        [InlineData("C", 2)]
        [InlineData("D", 1)]
        [InlineData("E", 1)]
        [InlineData("F", 0)]
        [InlineData("G", 2)]
        public void Bundle_names_leave_a_line_between_callouts(string row, int names)
        {
            PileTypeSchedule type = BundleTrialType(row);
            var calls = Callouts(BundlePaper(type));
            double mm = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            double[] depths = calls.SelectMany(c => c.Lines).Select(l => -l.Anchor.Y * 1000 / mm).OrderBy(d => d).ToArray();
            for (int i = 1; i < depths.Length; i++)
                Assert.True(depths[i] - depths[i - 1] >= 1.45 * 3.5 - 0.01, $"Callout lines at {depths[i - 1]} and {depths[i]} mm on paper.");
            Assert.Equal(names, calls.Count(c => c.Lines[0].Text.Contains("\u00D7")));
        }

        // Only the cover may move for bundle names. The second (01) starts at 8900 and runs 12000.
        // In D it wants 8900 + 0.3 x 12000 = 12500, in A and C its middle at 14900.
        // A, C and D split at 10300 and 20900. A and C lose the ring at the cage's end, so theirs stand at 450 + 2000 n (#298).
        // The ring at 4450 leaves the spiral its middle at 5227.5. At 16450 the ring comes before
        // the spiral in A. In C the extra lap favours dot order, so the spiral keeps its middle at 15587.5.
        // At D's first middle, 4075 is too close to a turn.
        // D's cuts at 6000 and 18000 favour ordering by nearest dot, putting 14075 before the spiral.
        // D can now use 10300 + 15 pitches for the bar. A and C use the upper ring of the last pair at 22450,
        // and D uses 22075. In D its TOP leaves the next spiral at least 22075 + 2 x 247.21 down.
        [Theory]
        [InlineData("A", new double[] { 4140, 4450, 5227.5, 9540, 15250, 16450, 17087.5, 20050, 21210, 21847.5, 22450, 24950 },
                         new double[] { 4140, 4705.929, 5227.5, 9540, 15250, 16450, 17087.5, 20050, 21210, 21847.5, 23450, 24315.421 })]
        [InlineData("C", new double[] { 4140, 4450, 5227.5, 9540, 15250, 16450, 17087.5, 20050, 20800, 21210, 22710, 21997.5, 22450, 24950 },
                         new double[] { 4140, 4705.929, 5227.5, 9540, 15250, 16450, 17087.5, 20050, 20900, 21210, 21808.496, 22064.425, 23088.142, 24315.421 })]
        [InlineData("D", new double[] { 4722, 6075, 6409.5, 9672, 10450, 12550, 14987.5, 18075, 20350, 21078, 21415.5, 22075, 24050 },
                         new double[] { 4722, 6075, 6409.5, 9672, 10450, 12550, 14987.5, 18075, 20350, 21091.638, 21415.5, 22944.312, 23438.737 })]
        [InlineData("E", new double[] { 3677.691, 4075, 4615.191, 9050 },
                         new double[] { 3677.691, 4075, 4615.191, 8929.27 })]
        public void Bundle_names_leave_the_other_callouts_in_place(string row, double[] expected, double[] text)
        {
            var others = Callouts(BundlePaper(BundleTrialType(row))).Where(c => !c.Lines[0].Text.Contains("\u00D7")
                && !c.Lines[0].Text.StartsWith("COVER ", StringComparison.Ordinal)).ToArray();
            Assert.Equal(expected.Length, others.Length);
            for (int i = 0; i < others.Length; i++)
            {
                Assert.InRange(Math.Abs(-1000 * others[i].Dot.Point.Y - expected[i]), 0, 0.01);
                Assert.InRange(Math.Abs(-1000 * others[i].Lines[0].Anchor.Y - text[i]), 0, 0.01);
            }
        }

        // The single bar run, rings and cuts are the same either way. A dense column may have reserved a row for the cover.
        [Theory]
        [InlineData(40, 83)]
        [InlineData(52, 64)]
        [InlineData(54, 61)]
        public void Bundle_name_leaves_a_dense_ring_column_in_place(int zones, int spacing)
        {
            int height = 9000 / zones;
            double[] Column(int bundle)
            {
                var project = new PileProject(
                    new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                    new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                    new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 24, 25, bundle) },
                    new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                    Enumerable.Range(0, zones).Select(i => new RingZoneRow(i, "P1", i * height, (i + 1) * height, 20, spacing)),
                    new[] { new PileRow(0, "P1", "P1", 1000, 2000, -2, -11.1, cap: "PC1") },
                    new[] { new PileCapRow(0, "PC1", 1500) });
                var calls = Callouts(BundlePaper(PileSchedule.Build(project).Types.Single()));
                Assert.Equal(bundle - 1, calls.Count(c => c.Lines[0].Text.Contains("\u00D7")));
                return calls.Where(c => !c.Lines[0].Text.Contains("\u00D7") && !c.Lines[0].Text.StartsWith("COVER ", StringComparison.Ordinal))
                    .SelectMany(c => c.Lines).Select(l => l.Anchor.Y).ToArray();
            }
            Assert.Equal(Column(1), Column(2));
        }

        [Fact]
        public void Bundle_name_is_already_on_the_screen()
        {
            var labels = ElevationScene.Draw(BundleTrialType("A"), "v1").Layers.SelectMany(l => l.Primitives).OfType<Label>().ToArray();
            Assert.Equal(18, labels.Length);
            Assert.Single(labels, l => l.Text == "13\u00D72H32");
        }

        // A pile of #1987's cases: one zone of each, its cage under a 1500 mm cap.

        private static PileTypeSchedule Dotted(double cage, double pitch, double rings, FullStockBars stock = FullStockBars.FromTop)
            => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, fullStockBars: stock),
                new[] { new PileTypeRow(0, "P1", 1200, 100, cage, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, cage, 12, pitch) },
                rings > 0 ? new[] { new RingZoneRow(0, "P1", 0, cage, 20, rings) } : new RingZoneRow[0],
                new[] { new PileRow(0, "P1-1", "P1", 1000, 2000, -2, -2 - (cage + 100) / 1000, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 1500) })).Types.Single();

        // The depths of the callouts' dots on sheet 2's elevation, mm, by their words' start: a bar's, a spiral's, a ring's or a lap's.
        private static (string Kind, double Dot, double Text, double X)[] Dots(PileTypeSchedule type)
            => Callouts(ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type)))
                .Select(c => (Kind(c.Lines[0].Text), -1000 * c.Dot.Point.Y, -1000 * c.Lines[0].Anchor.Y, 1000 * c.Dot.Point.X)).ToArray();

        private static string Kind(string words) => words.StartsWith("LAP", StringComparison.Ordinal) ? "lap" : words.Contains(" H25") ? "bar" : words.Contains(" H12 @") ? "spiral"
            : words.Contains(" H20") ? "ring" : words.StartsWith("COVER", StringComparison.Ordinal) ? "cover" : "bottom";

        // Each bar's and lap's dot is a line's pitch from every ring and touches no turn at the cage's right, where any place on it is so;
        // and each spiral's is on a front half of a spiral, on the axis.
        private static void AssertDotsClear(PileTypeSchedule type)
        {
            double exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), down = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) / exaggeration;    // mm
            SpiralHalf[] halves = PileScenes.SpiralStretches(type).SelectMany(s => SpiralWinding.Of(type, s.Bar, 1 / exaggeration)).ToArray();
            double[] right = halves.Select(h => h.Front ? h.To : h.From).ToArray(), left = halves.Select(h => h.Front ? h.From : h.To).ToArray();
            double Off(double at, double[] marks) => marks.Length == 0 ? double.MaxValue : marks.Min(m => Math.Abs(m - at));
            bool Clear(double at) => Off(at, type.Rings.Select(r => r.At).ToArray()) >= 1.45 * 3.5 * down - 1e-6 && Off(at, right) >= 0.5 * down - 1e-6;
            double top = (type.Cap == null ? 0 : type.Cap.Embedment) + 1.45 * 3.5 * down;
            int seen = 0;
            foreach ((Marker dot, Polyline _, Label[] lines) in Callouts(ElevationScene.Draw(type, "v1", exaggeration, null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type))))
            {
                double at = -1000 * dot.Point.Y;
                string words = lines[0].Text;
                (double From, double To)[] on = words.StartsWith("LAP", StringComparison.Ordinal) ? MainBarsScene.Laps(type).Where(l => l.From <= at && at <= l.To).Select(l => (l.From, l.To)).ToArray()
                    : type.Lines.SelectMany(l => l.Bars).Where(b => "bar:" + b.Mark == dot.Entity.ToString()).Select(b => (b.From, b.To)).ToArray();
                if (on.Length > 0)
                {
                    seen++;
                    Assert.True(Clear(at) || !on.Any(s => left.Any(l => l >= Math.Max(s.From, top) && l <= s.To && Clear(l))), words + " at " + at);
                }
                else if (type.Bars.Any(b => b.Role == BarRole.Spiral && "bar:" + b.Mark == dot.Entity.ToString()))
                {
                    seen++;
                    Assert.Equal(0, dot.Point.X, 9);
                    // Its own stretch's.
                    BarPlacement own = PileScenes.SpiralStretches(type).Select(s => s.Bar).Single(b => "bar:" + b.Mark == dot.Entity.ToString() && b.From <= at && at <= b.To);
                    Assert.Contains(SpiralWinding.Of(type, own, 1 / exaggeration), h => h.Front && Math.Abs((h.From + h.To) / 2 - at) < 1e-6);
                }
            }
            Assert.True(seen >= 2);
        }

        [Fact]
        public void On_paper_the_dots_stand_clear_on_piles_of_several_zones_and_cages()
        {
            foreach (PileTypeSchedule type in new[] { TwoPatterns(), TwoRingZones(), TwoRingZones(projection: 40, embedment: 75, capThickness: 1500), StockLap(), SizeChange(), ThirtyMetres(), Capped() })
                AssertDotsClear(type);
        }

        [Fact]
        public void On_paper_a_spiral_drawn_as_part_of_a_half_turn_alone_keeps_its_dot_on_it()
        {
            // The last zone holds only the start of a front half, which runs past the cage's foot and ends short of the right: its middle is not
            // on the axis, so the dot stays at its end, as before (#1987, rule 6; ChatGPT's read of #2157).
            var drawn = new[]
            {
                new SpiralHalf(true, 8970, 9030, false, Helix.LastPart(500, 8970, 9030, 160, true)),
            };
            var places = ElevationScene.SpiralDots(drawn, new double[0], 25);
            (double First, double Last, double X) only = Assert.Single(places);
            Assert.Equal((9030.0, 9030.0), (only.First, only.Last));
            Assert.Equal(drawn[0].Points.Last().X, only.X, 9);
        }

        [Fact]
        public void On_paper_a_ring_that_is_clear_is_taken_before_one_that_is_nearly_so()
        {
            // At 50 mm of the model a mm of paper, rings 50 and 49.5 mm from a turn at the right: the 0.02 mm the farthest are told
            // to is for when none is clear.
            Assert.Equal(new[] { 1050.0 }, ElevationScene.FarEnough(new[] { 1050.0, 2049.5 }, new[] { 1000.0, 2000.0 }, 1, 50));
            Assert.Equal(new[] { 1049.0, 2048.5 }, ElevationScene.FarEnough(new[] { 1049.0, 2048.5, 2040.0 }, new[] { 1000.0, 2000.0 }, 1, 50));
        }

        [Theory]
        [InlineData(9000, 150, 2000, "bar 3827.7, spiral 4615.2, ring 4075")]
        // Split at 11000. Around 5075 the 150 pitch passes 10 from 4075 and 60 from 6075.
        // Around 15037.5 it passes 10 from 14075 and 40 from 16075. At pitch 50 the regular
        // rings tie at 12.5 clearance. The bars and spirals already occupy the rows above each
        // run's middle. The upper ring follows the bar, the lower follows the spiral and its TOP.
        // After 6075 the first clear front midpoint is 5527.5 + 5 x 150 or 5550 + 15 x 50.
        [InlineData(18000, 150, 2000, "bar 5040, ring 6075, spiral 6277.5, lap 10290, bar 13710, spiral 14797.5, ring 16075")]
        // Above bottom cover at 11550 reserve two ring rows and four spiral rows at 126.15.
        // The spiral starts at 10793.1, above its first full midpoint at 11148. The bar takes
        // its middle (9500 + 11500) / 2. Its dot stays below the lap, whose three rows move
        // back three turns from 10289.5 to leave room for the cover and bar.
        [InlineData(11500, 150, 2000, "bar 5039.5, ring 6075, spiral 6277, lap 9839.5, bar 11110.5 > 10240.8, spiral 11148 > 10367, ring 11500 > 10871.6")]
        [InlineData(18000, 50, 2000, "bar 4987.5, ring 6075, spiral 6300, lap 10287.5, bar 13762.5, spiral 14725, ring 16075")]
        [InlineData(9000, 150, 150, "bar 4164, spiral 4615.2, ring 4275")]
        [InlineData(9000, 150, 0, "bar 3977.7, spiral 4615.2")]
        public void On_paper_each_dot_stands_clear_of_the_rings_the_spiral_and_the_laps(double cage, double pitch, double rings, string depths)
        {
            // The owner on #1735: «A نقطة في مكان فاضي», and a spiral's dot at the middle of its turn. The depths are #1987's trial.
            AssertDotsClear(Dotted(cage, pitch, rings));
            var dots = Dots(Dotted(cage, pitch, rings)).Where(d => d.Kind != "cover" && d.Kind != "bottom").ToArray();
            string got = string.Join(", ", dots.Select(d => FormattableString.Invariant($"{d.Kind} {d.Dot:0.0}") + (Math.Abs(d.Dot - d.Text) > 0.5 ? FormattableString.Invariant($" > {d.Text:0.0}") : "")));
            var expected = depths.Split(new[] { ", " }, StringSplitOptions.None).Select(e => e.Split(' ')).ToArray();
            Assert.True(expected.Length == dots.Length, got);
            Assert.Equal(expected.Select(e => e[0]).OrderBy(k => k), dots.Select(d => d.Kind).OrderBy(k => k));
            foreach (string kind in dots.Select(d => d.Kind).Distinct())
            {
                string[][] of = expected.Where(e => e[0] == kind).ToArray();
                var at = dots.Where(d => d.Kind == kind).OrderBy(d => d.Dot).ToArray();
                for (int i = 0; i < of.Length; i++)
                {
                    double dot = double.Parse(of[i][1], System.Globalization.CultureInfo.InvariantCulture);
                    Assert.True(Math.Abs(dot - at[i].Dot) <= 0.5, got);
                    Assert.True(Math.Abs((of[i].Length > 2 ? double.Parse(of[i][3], System.Globalization.CultureInfo.InvariantCulture) : dot) - at[i].Text) <= 0.5, got);
                    if (kind == "spiral") Assert.Equal(0, at[i].X, 6);
                }
            }
        }

        [Fact]
        public void On_paper_a_bundles_name_points_at_a_bar_of_its_own_size()
        {
            // docs/rebarx/cases/21: the H32 bars run one lap down into the zone of H25, and «13×2H25» had its dot on one of them.
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, maxLiftedCageLength: 12000),
                new[] { new PileTypeRow(0, "TP1", 1000, 100, 24900, 1) },
                new[] { new LongitudinalZoneRow(0, "TP1", 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, "TP1", 20900, 24900, 26, 25, 2) },
                new[] { new SpiralZoneRow(0, "TP1", 0, 20900, 16, 150), new SpiralZoneRow(1, "TP1", 20900, 24900, 12, 150) },
                new[] { new RingZoneRow(0, "TP1", 0, 24900, 20, 2000) },
                new[] { new PileRow(0, "P1", "TP1", 0, 0, -2, -27, cap: "PC1") }, new[] { new PileCapRow(0, "PC1", 2500) })).Types.Single();
            Scene paper = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            foreach (LongitudinalZoneRow zone in PileScenes.LongitudinalZones(type))
            {
                Point2 dot = Assert.Single(Callouts(paper), c => c.Lines[0].Text == BarLabels.Zone(zone, type.ShapeReference)).Dot.Point;
                Polyline[] under = paper.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Polyline>()
                                        .Where(p => OnOutline(p, dot)).ToArray();
                Assert.NotEmpty(under);
                Assert.All(under, bar => Assert.Equal(zone.Bar, type.Bars.First(b => "bar:" + b.Mark == bar.Entity.ToString()).Bar));
            }
        }

        [Fact]
        public void Even_ring_callouts_match_the_five_drawn_gaps_on_paper()
        {
            PileTypeSchedule type = NineMetreRings(RingDistribution.EvenWithBothEnds);
            Scene paper = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            var depths = Lines(paper, "ring").Select(line => -1000 * line.Points[0].Y).OrderBy(y => y).ToArray();
            Assert.Equal(6, depths.Length);
            Assert.Equal(75, depths.First(), 6);
            Assert.Equal(9000, depths.Last(), 6);
            var gaps = depths.Zip(depths.Skip(1), (a, b) => b - a).ToArray();
            Assert.All(gaps, gap => Assert.Equal(1785, gap, 6));
            var ring = Assert.Single(Callouts(paper), c => c.Lines[0].Text.Contains("6 H20 @"));
            Assert.EndsWith("6 H20 @1785", Assert.Single(ring.Lines).Text);
            // The zone's own words beside its line give the same gap (#2520).
            Assert.Contains(paper.Layers.SelectMany(l => l.Primitives).OfType<Dimension>(), d => d.Text == "RING H20 @1785 \u00B7 9000");
        }

        [Fact]
        public void The_elevation_gives_the_even_spacing_and_the_ring_detail_keeps_the_mark_and_length()
        {
            PileTypeSchedule type = NineMetreRings(RingDistribution.EvenWithBothEnds);
            var item = new DetailItem(DetailKind.Ring, type.RingZones[0], 4500);
            Scene detail = DetailsScene.Draw(type, new[] { item }, 10, "v1");
            var labels = detail.Layers.SelectMany(l => l.Primitives).OfType<Label>();
            // The standalone ring detail lists each mark and its length (#1976). Both drawings give the gap.
            Assert.Equal("(04) 6 H20 @1785 \u00B7 L = 3829", Assert.Single(labels, l => l.Text.Contains("6 H20")).Text);
            Assert.Contains(PaperCallouts(type), text => text.EndsWith("6 H20 @1785", StringComparison.Ordinal));
        }

        [Fact]
        public void A_short_final_ring_gap_has_its_own_line()
        {
            var type = NineMetreRings(RingDistribution.FromTopWithBottomRing);
            var callout = Assert.Single(PaperCallouts(type), text => text.Contains("6 H20 @"));
            Assert.EndsWith("6 H20 @2000, / LAST 925", callout);
        }

        [Fact]
        public void An_exact_half_millimetre_difference_needs_no_last_line_for_fractional_spacing()
        {
            // The last interval is 445.775 mm. Its difference from 446.275 mm is exactly the threshold.
            var type = NineMetreRings(RingDistribution.FromTopWithBottomRing, 446.275);
            var callout = Assert.Single(PaperCallouts(type), text => text.Contains("21 H20 @"));
            Assert.EndsWith("21 H20 @446", callout);
        }

        private static PileTypeSchedule NineMetreRings(RingDistribution distribution, double spacing = 2000)
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 9000, 2), "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, spacing) }, toe: -11.575, ringDistribution: distribution));
        }

        /// <summary>
        /// Where the turns end too near the middle rings at the right, a ring's dot stands on a near ring at the pile's axis, clear of the
        /// turns that cross there, and not on a far one with its leader down the main bars (#1735).
        /// </summary>
        [Theory]
        [InlineData(1800, true)]
        [InlineData(2600, false)]
        public void On_paper_a_ring_is_named_near_its_words(double diameter, bool cap)
        {
            var type = PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 48, 48, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", diameter, null, 12000, 4) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 24, 32) },
                Enumerable.Range(0, 3).Select(i => new SpiralZoneRow(i, "P1", 4000 * i, 4000 * (i + 1), 12, i == 1 ? 200 : 150)).ToArray(),
                new[] { new RingZoneRow(0, "P1", 0, 12000, 20, 2000) }, new[] { new PileRow(0, "A", "P1", 0, 0, -2, -14.1, cap: cap ? "C" : null) },
                cap ? new[] { new PileCapRow(0, "C", 1500) } : null)).Types.Single();
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), down = 1000 * exaggeration / ratio;
            Scene paper = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            var ring = type.Bars.First(b => b.Role == BarRole.Ring).Mark;
            var parts = paper.Layers.SelectMany(l => l.Primitives).ToArray();
            var named = parts.Zip(parts.Skip(1), (a, b) => (Dot: a as Marker, Leader: b as Polyline)).Where(p => p.Dot != null && p.Leader != null && p.Dot.Entity.Key == ring).ToArray();
            Assert.Equal(new[] { -6.075, -12.0 }, named.Select(p => p.Dot.Point.Y));
            Assert.Equal(0, named[0].Dot.Point.X, 9);
            Assert.Equal(diameter / 2000 - 0.13, named[1].Dot.Point.X, 9);
            // Where each half turn of the spiral crosses the axis.
            double[] crossings = Lines(paper, "spiral").SelectMany(t => t.Points.Zip(t.Points.Skip(1), (p, q) => (P: p, Q: q)))
                .Where(e => e.P.X * e.Q.X <= 0 && e.P.X != e.Q.X).Select(e => e.P.Y - e.P.X * (e.Q.Y - e.P.Y) / (e.Q.X - e.P.X)).ToArray();
            Assert.All(named.Where(p => p.Dot.Point.X == 0), p => Assert.True(crossings.Min(y => Math.Abs(y - p.Dot.Point.Y)) * down >= 0.9, "A turn runs through the ring's dot."));
            foreach (var (dot, leader) in named)
            {
                Assert.Contains(type.Rings, r => Math.Abs(r.At + dot.Point.Y * 1000) < 1e-6);
                Assert.InRange(Math.Abs(leader.Points.First().Y - leader.Points.Last().Y) * down, 0, 40);
                // From the axis it follows its ring to the end, then slopes.
                if (leader.Points.Count == 4)
                {
                    Assert.Equal(leader.Points[0].Y, leader.Points[1].Y);
                    Assert.Equal(type.Rings.First(r => Math.Abs(r.At + dot.Point.Y * 1000) < 1e-6).Diameter / 2000, leader.Points[1].X, 9);
                }
                // It crosses the leader of no other name.
                double Side(Point2 a, Point2 b, Point2 q) => (b.X - a.X) * (q.Y - a.Y) - (b.Y - a.Y) * (q.X - a.X);
                foreach (var other in parts.Zip(parts.Skip(1), (a, b) => a is Marker ? b as Polyline : null).Where(l => l != null && l != leader))
                    foreach (var (a, b) in leader.Points.Zip(leader.Points.Skip(1), (a, b) => (a, b)))
                        foreach (var (e, f) in other.Points.Zip(other.Points.Skip(1), (e, f) => (e, f)))
                            Assert.False(Side(a, b, e) * Side(a, b, f) < -1e-12 && Side(e, f, a) * Side(e, f, b) < -1e-12, "The ring's leader crosses " + other.Entity.Key + $" ({a.X},{a.Y}) ({b.X},{b.Y}) x ({e.X},{e.Y}) ({f.X},{f.Y})");
            }
        }

        [Fact]
        public void On_paper_every_ring_zone_is_called_out_two_of_one_bar_too_and_a_leader_slopes_where_none_can_run_level()
        {
            // The coordinator's ruling on #1328 (-7958417386): b3 lists every ring zone on every sheet. Here the H16 rings stand
            // 2 m apart in the top 100 mm and 3 m apart below. Both zones share a mark: the first zone's two rings
            // stand at 0.075 and 0.1 m, and the second zone's six from 3.1 m down. Each zone is called out with its own count and
            // spacing. The next run starts at -2.5 - 3.1 = -5.600. The spiral pitch changes 3 m below -2.5, at -5.500.
            PileTypeSchedule type = TwoRingZones();
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            double down = ratio / exaggeration / 1000;
            List<(Marker Dot, Polyline Leader, Label[] Lines)> callouts = Callouts(ElevationScene.Draw(type, "v1", exaggeration, null, ratio));
            Assert.Equal(new[]
            {
                "(08) 2 H16 @25", "(04, 05) H12 @100 / +1.5 TURNS AT TOP", "(03) 10 H25", "(01) 10 H25", "(08) 6 H16 @3000, / LAST 2825 / TOP \u22125.600",
                "(06, 07) H12 @150 / TOP \u22125.500 / +1.5 TURNS AT TOE", "LAP 1000 mm (40d) / TOP \u221213.500", "(02) 10 H25", "COVER 75",
            }, callouts.Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))));
            foreach ((Marker dot, Polyline leader, Label[] lines) in callouts) AssertCalloutForm(dot, leader, lines, 0.6, ratio / 1000, down);
            AssertCalloutsClear(callouts, type, 0, down);

            // The first zone's rings stand above the column's top, a line's pitch under the cage's top, so no leader to them can
            // run level. Its text stands at the nearest depth that keeps the rest: a line's pitch under the column's top, with cut A
            // at 1.55 m. Its leader slopes to 0.8 mm into the callouts' band, and then runs level (s2e:421). It starts at the ring
            // at 0.075 m: the spiral's first turn is at the right at 0.1 m, on the other ring (#1987).
            Assert.Equal(1550, Cuts(type)[0].At, 9);
            AssertSloped(callouts[0], "P1-08", 0.075, -0.18813334923664121, 0.6, ratio / 1000);

            // The ten bars that stop end where their zone ends, at 11 m, as RebarX draws them by default since #1500 (Bars past
            // zone change None). So 03's callout follows the bar's new end: it would stand 0.3 of the way down the bar, at
            // 3.3 m, and stands at the turn at the left nearest that and a line's pitch from the ring at 3.1 m, 3.4125 m (#1987).
            (Marker Dot, Polyline Leader, Label[] Lines) stopping = Assert.Single(callouts, c => c.Lines[0].Text == "(03) 10 H25");
            // As in TwoPatterns, the lap leaves less than 60 mm to the 36-degree place, so 03 takes 72 degrees.
            Assert.Equal(0.5005 * Math.Cos(2 * Math.PI / 5), stopping.Dot.Point.X, 9);
            Assert.Equal(-3.4125, stopping.Dot.Point.Y, 9);
            Assert.Equal(-3.4125, stopping.Lines[0].Anchor.Y, 9);

            // Under a cap, the column's top is the cap's soffit, 75 mm down, so the text stands a line's pitch under the soffit,
            // lower than cut A alone would put it. The lap's TOP is a level from the same cut-off, −2.5:
            // −2.5 − 10 = −12.500. The projection moves the lap to 10-11 m, so the ten lines ending at 11 m cross its middle.
            PileTypeSchedule capped = TwoRingZones(projection: 40, embedment: 75, capThickness: 1500);
            ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, capped);
            exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, capped);
            down = ratio / exaggeration / 1000;
            callouts = Callouts(ElevationScene.Draw(capped, "v1", exaggeration, null, ratio));
            AssertSloped(callouts[0], "P1-07", 0.075, -0.2631333492366412, 0.6, ratio / 1000);
            Assert.Single(callouts, c => c.Lines.Select(l => l.Text).SequenceEqual(new[] { "LAP 1000 mm (40d)", "10 OF 20 BARS", "TOP \u221212.500" }));
            AssertCalloutsClear(callouts, capped, 0.075, down);
        }

        [Fact]
        public void On_paper_a_ring_zone_counts_the_rings_the_core_placed_in_it_and_a_zone_that_placed_none_has_no_callout()
        {
            // #1546's gate (architecture and code quality MUST-1, tests MUST-3 and SHOULD-2): a ring zone's callout names the
            // marks of the rings the core placed in it (CageZone.Marks, #1532) and counts them, never the rings that stand
            // within its depths. Under «From top» a zone's first ring stands at its top, unless the zone above has a ring there:
            // - TwoRingZones' first zone, 2 m apart over the top 100 mm, places one ring, at 0.075. The second, 3 m apart below,
            //   places six from its top: at 0.1, 3.1, 6.1, 9.1, 12.1 and 15.1 m. The ring at 0.1 m stands within both zones'
            //   depths, and is the second's.
            // - Rings 1.975 m apart to 6 m, 2 m apart to 7 m, then 2.5 m apart: the first zone places four, 75 mm to 6 m; the
            //   second none, since the ring at 6 m is the first's and its next would stand at 8 m; the third five, at 7, 9.5,
            //   12, 14.5 and 17 m. The second has no callout. The lower runs start 0.1 and 7 m below -2.5 respectively.
            Assert.Equal(new[] { "(08) 1 H16", "(08) 6 H16 @3000 / TOP \u22122.600" }, RingCallouts(TwoRingZones(ringDistribution: RingDistribution.FromTop)));

            PileTypeSchedule three = TwelveHundred(new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                                                   new[] { new RingZoneRow(0, "P1", 0, 6000, 16, 1975), new RingZoneRow(1, "P1", 6000, 7000, 16, 2000),
                                                           new RingZoneRow(2, "P1", 7000, 18000, 16, 2500) }, RingDistribution.FromTop);
            Assert.Empty(DetailParts.RingRuns(three, three.RingZones[1]));
            Assert.Empty(three.Zones.Single(zone => zone.Table == PileTables.Rings && zone.Row == 1).Marks);
            Assert.Equal(new[] { "(08) 4 H16 @1975", "(08) 5 H16 @2500 / TOP \u22129.500" }, RingCallouts(three));
        }

        [Fact]
        public void On_paper_each_lap_the_bars_beside_the_pile_draw_is_called_out_once_in_its_own_bar_size_and_a_bar_counts_its_lines()
        {
            // #1546's gate (architecture MUST-2, requirements MUST-1, tests MUST-1 and MUST-2): the elevation calls out the main
            // bars' laps (MainBarsScene.Laps), each once: two bars of a bar line, where they overlap, counted in the bar the
            // core sizes the lap by (#1583).
            // - FourBars: 01 T25 from 0 to 12.00 m laps 02 T25 from 11.00 m by 1000 mm, 40Ø. 03 T20 over 02 and 04 T16 over 03
            //   are where a bar line changes size, between two runs, each 40 of the larger bar. The 1.70 m stretch the three laps
            //   make together is no lap.
            // - SizeChange's one lap is T25 over T20: 40Ø of the T25.
            // - ThirtyMetres laps at 11 and at 22 m. Its 01 is counted in its 20 bar lines, though the pile takes 40 of it
            //   (architecture SHOULD-1; s2:615).
            Assert.Equal(new[] { "LAP 1000 mm (40d) / TOP \u221213.500", "LAP 1000 mm (40d) / TOP \u221214.000", "LAP 800 mm (40d) / TOP \u221214.400" }, LapCallouts(FourBars()));
            Assert.Equal("LAP 1000 mm (40d)", Assert.Single(LapCallouts(SizeChange())).Split('/')[0].Trim());

            PileTypeSchedule thirty = ThirtyMetres();
            Assert.Equal(40, thirty.Bars.First(bar => bar.Role == BarRole.Longitudinal).PerPile);
            Assert.Equal(new[] { "LAP 1000 mm (40d) / TOP \u221213.500", "LAP 1000 mm (40d) / TOP \u221224.500" }, LapCallouts(thirty));
            // Its 01 is two pieces on each line, so the bars beside the pile bracket two laps: none beside the upper 01, which
            // starts no lap, though the lower 01, of its mark, does (my own read of fix round 2: MainBarsScene.Same).
            Assert.Equal(2, MainBarsScene.Draw(SheetSize.A1, thirty, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, thirty)).Layers
                                         .Single(layer => layer.Id == "main-bars.texts").Primitives.OfType<Polyline>().Count());
            string[] texts = PaperCallouts(thirty);
            Assert.Contains("(01) 20 H25", texts);
            Assert.Contains("(02) 20 H25", texts);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(1500.0)]
        public void On_paper_a_lap_s_top_is_two_levels_where_the_piles_share_no_cut_off_with_a_cap_or_without(double? capThickness)
        {
            // #1544: the shared cut-off is the type's, so its cap changes nothing. The lap starts 11 m down the cage.
            PileTypeSchedule shared = TwoPatterns(capThickness: capThickness), differ = TwoPatterns(cutOff2: -3.0, capThickness: capThickness);
            Assert.Equal(capThickness == null, shared.Cap == null);
            Assert.Equal(new[] { "LAP 1000 mm (40d) / 10 OF 20 BARS / TOP \u221213.500" }, LapCallouts(shared));
            Assert.Equal(new[] { "LAP 1000 mm (40d) / 10 OF 20 BARS / TOP \u221213.500 TO \u221214.000" }, LapCallouts(differ));
        }

        [Fact]
        public void Short_zone_has_no_half_lap_box_or_callout_on_the_elevation()
        {
            var schedule = Schedule(Pile, "P1",
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25), new LongitudinalZoneRow(1, "P1", 6000, 6500, 10, 25),
                        new LongitudinalZoneRow(2, "P1", 6500, 12000, 16, 25) }, Spiral, Rings);
            Assert.Equal(new[] { PileRules.BarsContinue }, schedule.Issues.Select(i => i.RuleId));
            var type = schedule.Types.Single();
            Assert.Empty(LapCallouts(type));
            Assert.Empty(type.Laps);
            Assert.All(type.LongitudinalZones, z => Assert.Equal(16, z.Count));
            Assert.All(type.Lines, line => Assert.Equal(12000, Assert.Single(line.Bars).To));
        }

        [Fact]
        public void On_paper_a_lap_between_two_runs_of_one_size_is_called_out_and_the_bars_beside_the_pile_bracket_their_runs_laps()
        {
            // #1546's architecture re-review, SHOULD-2: a bar line that stops at a zone change and is added again lower down laps
            // itself between two runs, 03 over 04 from 8.00 to 9.00 m, and the elevation names that lap with the one inside a
            // run, 01 over 02 at 11 m. The bars beside the pile bracket both. No lap rule sizes the first, so it has its length alone (#1583).
            // Where 03 stops at the zone change, 6 m, it does not reach 04, and there is no lap.
            string lap = "LAP 1000 mm (40d)";
            PileTypeSchedule restart = Restart(BarsPastZoneChange.TypedLength, 3000);
            Assert.Equal(new[] { "LAP 1000 mm / 10 OF 20 BARS / TOP \u221210.500", lap + " / 10 OF 20 BARS / TOP \u221213.500" }, LapCallouts(restart));
            Scene beside = MainBarsScene.Draw(SheetSize.A1, restart, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, restart));
            Assert.Equal(new[] { lap, "LAP 1000 mm" }, beside.Layers.Single(layer => layer.Id == "main-bars.texts").Primitives.OfType<Label>()
                                              .Where(label => label.Text.StartsWith("LAP ", StringComparison.Ordinal)).Select(label => label.Text));
            // Even without an extension, the added lines start at 8 m and cross the 11.5 m lap midpoint.
            Assert.Equal(new[] { lap + " / 10 OF 20 BARS / TOP \u221213.500" }, LapCallouts(Restart(BarsPastZoneChange.None, double.NaN)));
        }

        /// <summary>Cases 02, 04 and 07. Each dot lands on the right end of a ring in its own part of the zone.</summary>
        [Theory]
        [InlineData(18000, 6, "(06) 6 H20 @2000", "(06) 4 H20 @2000, / LAST 1925 / TOP \u221214.075")]
        [InlineData(9000, 4, "(05) 4 H20 @2000", "(06) 2 H20 @925 / TOP \u221210.075")]
        [InlineData(11500, 6, "(06) 6 H20 @2000", "(06) 1 H20 / TOP \u221213.500")]
        public void Each_ring_run_names_its_own_gaps_and_start(int length, int upper, string first, string second)
        {
            var type = length == 9000 ? Drawing.RingRunsTests.Pile(length, 25, 20) : Drawing.RingRunsTests.Pile(length, 25);
            var calls = Callouts(BundlePaper(type)).Where(c => type.Rings.Any(r => r.Mark == c.Dot.Entity.Key)).ToArray();
            Assert.Equal(new[] { first, second }, calls.Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))));
            for (int i = 0; i < calls.Length; i++)
            {
                var dot = calls[i].Dot;
                Assert.Contains(i == 0 ? type.Rings.Take(upper) : type.Rings.Skip(upper),
                    r => r.Mark == dot.Entity.Key && Math.Abs(r.At + dot.Point.Y * 1000) < 1e-6
                        && Math.Abs(r.Diameter / 2 - dot.Point.X * 1000) < 1e-6);
            }
        }

        /// <summary>Each ring run has its own count and spacing.</summary>
        [Fact]
        public void On_paper_a_ring_zone_across_a_change_of_bar_size_names_and_counts_each_run()
        {
            // Below -2.5 the new marks start at 75 + 3 pitches of 2500, and at 75 + 6 and 7 pitches of 2100. Mark 10 stands alone.
            Assert.Equal(new[] { "(07) 3 H16 @2500", "(08) 3 H16 @2500, / LAST 1925 / TOP \u221210.075" }, RingCallouts(SizeChange()));
            Assert.Equal(new[] { "(09) 6 H16 @2100", "(10) 1 H16 / TOP \u221215.175", "(11) 3 H16 @2100, / LAST 1125 / TOP \u221217.275" },
                         RingCallouts(FourBars(new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2100) })));
        }

        /// <summary>Each mark points to its own ring even near the head.</summary>
        [Fact]
        public void On_paper_a_ring_zone_across_an_early_change_dots_each_marks_own_ring()
        {
            PileTypeSchedule early = One(Schedule(Pile, "P1",
                                                  new[] { new LongitudinalZoneRow(0, "P1", 0, 2000, 16, 25), new LongitudinalZoneRow(1, "P1", 2000, 12000, 16, 20) },
                                                  new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) }, Rings));
            IReadOnlyList<string> marks = early.Zones.Single(zone => zone.Table == PileTables.Rings).Marks;
            Assert.Equal(2, marks.Count);
            Scene paper = ElevationScene.Draw(early, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, early), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, early));
            var rings = Layer(paper, "ring").Primitives.OfType<Polyline>();
            foreach (string mark in marks)
            {
                var call = Assert.Single(Callouts(paper), c => c.Dot.Entity.Key == mark);
                Assert.StartsWith("(" + BarLabels.Number(mark) + ")", call.Lines[0].Text);
                Assert.Contains(rings, r => r.Entity.Key == mark && r.Points.Last().Equals(call.Dot.Point));
            }
        }

        /// <summary>Case 01 retains its dots, leaders and labels in elevation, head and toe order.</summary>
        [Fact]
        public void One_size_ring_callouts_keep_their_primitives()
        {
            var type = Drawing.RingRunsTests.Pile(9000, 25);
            var elevation = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            var head = HeadDetailScene.Draw(type, HeadDetailScene.PlanOf(SheetSize.A1, type, 200, 125), "v1");
            var toe = ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 125), "v1");
            string At(Point2 p) => FormattableString.Invariant($"{p.X:F6},{p.Y:F6}");
            string Describe(Primitive p) => p is Marker dot ? At(dot.Point) :
                p is Polyline line ? string.Join(" ", line.Points.Select(At)) : At(((Label)p).Anchor) + " " + ((Label)p).Text;
            var calls = new[] { elevation, head, toe }.SelectMany(scene => scene.Layers.SelectMany(l => l.Primitives)
                .SkipWhile(p => !(p is Marker && p.Entity.Key == type.Rings[0].Mark)).TakeWhile(p => p.Entity.Key == type.Rings[0].Mark).Select(Describe));
            Assert.Equal(new[]
            {
                "0.452500,-4.075000",
                "0.452500,-4.075000 0.763400,-4.075000",
                "0.779400,-4.075000 (04) 6 H20 @2000,",
                "0.779400,-4.176936 LAST 925",
                "0.301667,-0.075000",
                "0.301667,-0.075000 0.680000,-0.383000 0.724000,-0.383000",
                "0.740000,-0.383000 (04) 6 H20 @2000",
                "0.452500,-8.075000",
                "0.452500,-8.075000 0.680000,-7.376971 0.724000,-7.376971",
                "0.740000,-7.376971 (04) 6 H20 @2000",
                "0.740000,-7.480971 LAST 925"
            }, calls);
        }

        [Fact]
        public void On_paper_each_line_of_a_callout_keeps_clear_of_the_cuts_not_only_its_first()
        {
            // The lap's middle, 11.5 m, is not where a turn is at the cage's left: 11.55 m is (#1987). The cut at 12.20 m leaves
            // both lines of the callout room there.
            PileTypeSchedule type = TwelveHundred(new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 12500, 12, 150),
                                                          new SpiralZoneRow(2, "P1", 12500, 18000, 12, 100) },
                                                  new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2000) });
            double ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type), exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type);
            double down = ratio / exaggeration / 1000;
            Assert.Contains(Cuts(type), cut => cut.At == 12250);
            List<(Marker Dot, Polyline Leader, Label[] Lines)> callouts = Callouts(ElevationScene.Draw(type, "v1", exaggeration, null, ratio));
            (Marker Dot, Polyline Leader, Label[] Lines) lap = Assert.Single(callouts, c => c.Lines[0].Text.StartsWith("LAP ", StringComparison.Ordinal));
            Assert.Equal(-11.55, lap.Lines[0].Anchor.Y, 9);
            Assert.Equal(lap.Dot.Point.Y, lap.Lines[0].Anchor.Y, 9);
            AssertCalloutsClear(callouts, type, 0, down);
        }

        /// <summary>A short front arc can carry a dot only if it clears the rings by a line pitch.</summary>
        [Theory]
        [InlineData(50, 2000, true)]
        [InlineData(10, 1500, false)]
        public void On_paper_a_partial_spiral_has_a_callout_only_where_its_dot_clears_the_rings(double length, double spacing, bool named)
        {
            // The short arc starts 3 m below -2.5. The final stretch starts another 10 or 50 mm down.
            double end = 3000 + length;
            PileTypeSchedule type = TwelveHundred(new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, end, 12, 150),
                                                          new SpiralZoneRow(2, "P1", end, 18000, 12, 150) },
                                                  new[] { new RingZoneRow(0, "P1", 0, 18000, 16, spacing) });
            string mark = Assert.Single(type.Zones.Single(zone => zone.Table == PileTables.Spiral && zone.Row == 1).Marks);
            double exaggeration = RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), ratio = RebarXSheet2.ElevationRatioOf(SheetSize.A1, type);
            Scene paper = ElevationScene.Draw(type, "v1", exaggeration, null, ratio);
            Polyline arc = Assert.Single(Lines(paper, "spiral"), line => line.Entity.Key == mark);
            Assert.Equal(-end / 1000, arc.Points.Last().Y, 9);
            double clear = 1.45 * 3.5 * ratio / exaggeration;
            var calls = Callouts(paper).Where(c => c.Dot.Entity.Key == mark).ToArray();
            if (named)
            {
                var call = Assert.Single(calls);
                Assert.Equal(new[] { "(06) H12 @150", "TOP \u22125.500" }, call.Lines.Select(l => l.Text));
                Assert.Equal(arc.Points.Last().X, call.Dot.Point.X, 9);
                Assert.Equal(arc.Points.Last().Y, call.Dot.Point.Y, 9);
                Assert.All(type.Rings, r => Assert.True(Math.Abs(r.At + 1000 * call.Dot.Point.Y) >= clear - 1e-6));
            }
            else
            {
                // The ring at 3075 mm is within one line pitch of the entire 10 mm arc.
                Assert.Contains(type.Rings, r => Math.Max(Math.Abs(r.At - 3000), Math.Abs(r.At - end)) < clear);
                Assert.Empty(calls);
            }
            Assert.Equal(new[] { "(04, 05) H12 @100 / +1.5 TURNS AT TOP", "(07, 08) H12 @150 / TOP " + ElevationScene.Level(type, end) + " / +1.5 TURNS AT TOE" },
                         PaperCallouts(type).Where(text => text.Contains(" H12 @") && !text.StartsWith("(06)", StringComparison.Ordinal)).ToArray());
        }

        [Fact]
        public void On_paper_the_name_is_the_type_s_own_mark_at_the_elevation_s_own_proportion_too()
        {
            // #1507's tests pass, should fixes 1 and 2: the name carries the type's own mark, here P2 typed « P2 », and a paper
            // ratio is taken when the proportion is the elevation's own (Exaggeration: 4 D / L), not only when the sheet gives
            // one. The 30 m P2 of 1200 mm is drawn at 4 × 1200 / 30000 = 0.16, so at 1:20 a millimetre of paper down is
            // 20 / 0.16 = 125 of the model's. Its toe is 1 m under the cage, so 44 mm of broken shaft stand there (#1523): the name's
            // line stands (44 + 13) × 125 = 7125 mm under the cage's foot, 37.125 m down.
            PileTypeSchedule type = One(Schedule(new PileTypeRow(0, " P2 ", 1200, 75, 30000, 2), "P2",
                new[] { new LongitudinalZoneRow(0, "P2", 0, 30000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P2", 0, 30000, 12, 150) },
                new[] { new RingZoneRow(0, "P2", 0, 30000, 20, 3000) }, toe: -33.5));

            Scene paper = ElevationScene.Draw(type, "v1", paperRatio: 20);

            Assert.Equal(0.16, paper.VerticalExaggeration, 12);
            Label[] labels = Layer(paper, "annotation").Primitives.OfType<Label>().ToArray();
            Label name = Assert.Single(labels, label => label.Text.StartsWith("ELEVATION ", StringComparison.Ordinal));
            Assert.Equal("ELEVATION P2 " + (char)0xB7 + " NTS", name.Text);
            Assert.Equal(new EntityRef("type", "P2"), name.Entity);
            Assert.Equal(0, name.Anchor.X, 9);
            Assert.Equal(-37.125, name.Anchor.Y, 9);
            Assert.DoesNotContain(labels, label => label.Text.StartsWith("drawn ", StringComparison.Ordinal)
                                                   || label.Text.StartsWith("P2 " + (char)0xB7, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-20.0)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void A_paper_ratio_that_is_no_scale_is_refused(double ratio)
        {
            var refused = Assert.Throws<ArgumentOutOfRangeException>(() => ElevationScene.Draw(Capped(), "v1", 0.8, null, ratio));
            Assert.Equal("paperRatio", refused.ParamName);
        }

        [Fact]
        public void A_given_exaggeration_a_scene_does_not_take_is_refused()
        {
            Assert.False(Scene.TakesExaggeration(0));
            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(Capped(), "v1", 0));
            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(Capped(), "v1", 2e6));
            Assert.Throws<ArgumentException>(() => ElevationScene.Draw(Capped(), "v1", double.NaN));
            Assert.Throws<ArgumentNullException>(() => ElevationScene.Draw(null, "v1", 0.5));
            Assert.Equal(1e6, ElevationScene.Draw(Capped(), "v1", 1e6).VerticalExaggeration);
        }

        [Fact]
        public void The_kinds_and_the_lap_role_are_the_agreed_ones()
        {
            Assert.Equal("type", PileEntities.Type);
            Assert.Equal("bar", PileEntities.Bar);
            Assert.Equal("drawing.lap", PileRoles.Lap);
            Assert.Equal("drawing.spiral", PileRoles.Spiral);
            Assert.Equal("drawing.section-cut", PileRoles.SectionCut);
            Assert.Equal("drawing.annotation", PileRoles.Annotation);
        }

        [Fact]
        public void A_cap_is_drawn_around_the_pile_s_head_with_break_lines_and_no_sides()
        {
            // The design's P1 (#788 3b2): a 1500 mm cap the pile's head enters 75 mm, so its top stands 1425 mm above the
            // cut-off and its soffit 75 mm below. It is drawn 110 of the page's pixels outside each face: 0.6 + 1.2 m.
            PileTypeSchedule type = Capped();
            Assert.Equal((1500.0, 75.0), (type.Cap.Thickness, type.Cap.Embedment));
            Scene scene = ElevationScene.Draw(type, "v1");
            double across = 1.2 / 110, down = 18.0 / 440, half = 1.8;      // m

            string[] ids = scene.Layers.Select(layer => layer.Id).ToArray();
            Assert.Equal(new[] { "concrete", "cap" }, ids.Take(2));
            Assert.Equal((PileRoles.Concrete, 0), (Layer(scene, "cap").Role, Layer(scene, "cap").HitPriority));

            IReadOnlyList<Primitive> cap = Layer(scene, "cap").Primitives;
            Assert.Equal(5, cap.Count);
            AssertBox(Assert.IsType<Polygon>(cap[0]), half, 1.425, -0.075, PileRoles.Concrete, null, "type", "P1");
            foreach ((int i, double y) in new[] { (1, 1.425), (2, -0.075) })
            {
                Polyline edge = Assert.IsType<Polyline>(cap[i]);
                AssertPoints(edge.Points, (-half, y), (half, y));
                Assert.False(edge.Closed);
                AssertStroke(edge.Stroke, PileRoles.Concrete, 1);
                Assert.Equal(new EntityRef("type", "P1"), edge.Entity);
            }

            // Each break line: from 6 px above the top to 6 px under the soffit, its zigzag of 4 px about the middle, 0.675 m.
            foreach ((int i, int side) in new[] { (3, -1), (4, 1) })
            {
                Polyline cut = Assert.IsType<Polyline>(cap[i]);
                double x = side * half;
                AssertPoints(cut.Points, (x, 1.425 + 6 * down), (x, 0.675 + 6 * down), (x - side * 4 * across, 0.675 + 2 * down),
                    (x + side * 4 * across, 0.675 - 2 * down), (x, 0.675 - 6 * down), (x, -0.075 - 6 * down));
                Assert.False(cut.Closed);
                AssertStroke(cut.Stroke, PileRoles.Concrete, 1);
            }

            // No side: nothing of the cap runs down either break but the break line itself.
            Assert.DoesNotContain(cap.OfType<Polygon>(), polygon => polygon.Stroke.HasValue);
        }

        [Fact]
        public void A_cap_past_its_reach_stops_there_between_its_break_lines_and_its_texts_follow_it()
        {
            // Sheet 2's break-line answer (#1329 -7909260086): a cap drawn past the elevation's box stops at the box's edges.
            // The capped P1's cap is drawn 1.8 m out from the axis and its zigzag 4 px further; a reach of 1.5 m stops it at
            // 1.5 m less the zigzag, so the zigzag ends on the reach, on each side.
            Scene scene = ElevationScene.Draw(Capped(), "v1", capReach: 1500);
            double across = 1.2 / 110, down = 18.0 / 440, reach = 1.5, half = reach - 4 * across;      // m

            IReadOnlyList<Primitive> cap = Layer(scene, "cap").Primitives;
            Assert.Equal(5, cap.Count);
            AssertBox(Assert.IsType<Polygon>(cap[0]), half, 1.425, -0.075, PileRoles.Concrete, null, "type", "P1");
            AssertPoints(Assert.IsType<Polyline>(cap[1]).Points, (-half, 1.425), (half, 1.425));
            AssertPoints(Assert.IsType<Polyline>(cap[2]).Points, (-half, -0.075), (half, -0.075));
            foreach ((int i, int side) in new[] { (3, -1), (4, 1) })
            {
                double x = side * half;
                AssertPoints(Assert.IsType<Polyline>(cap[i]).Points, (x, 1.425 + 6 * down), (x, 0.675 + 6 * down),
                    (x - side * 4 * across, 0.675 + 2 * down), (x + side * 4 * across, 0.675 - 2 * down), (x, 0.675 - 6 * down),
                    (x, -0.075 - 6 * down));
            }
            Bounds drawn = cap.Aggregate(Bounds.Empty, (bounds, primitive) => bounds.Union(primitive.Bounds));
            Assert.Equal(-reach, drawn.MinX, 9);
            Assert.Equal(reach, drawn.MaxX, 9);

            // The cap's texts stand where they stand on a whole cap, from the breaks where the cap now stops: CAP TOP and its
            // mark in from the left one, SOFFIT and its mark in from the right one.
            IReadOnlyList<Primitive> annotation = Layer(scene, "annotation").Primitives;
            Assert.Equal(24, annotation.Count);
            AssertMark(annotation[20], -half + 98 * across, 1.425, -6 * down, across);
            AssertLabel(Assert.IsType<Label>(annotation[21]), -half + 92 * across, 1.425 - 3 * down, "CAP TOP \u22121.075", LabelAlignment.TopRight);
            AssertMark(annotation[22], half - 92 * across, -0.075, 6 * down, across);
            AssertLabel(Assert.IsType<Label>(annotation[23]), half - 86 * across, -0.075 + 3 * down, "SOFFIT \u22122.575", LabelAlignment.BottomLeft);

            // The reach cuts the cap alone: the pile, its bars and its other texts are drawn as without one.
            Scene whole = ElevationScene.Draw(Capped(), "v1");
            foreach (Layer layer in scene.Layers.Where(l => l.Id != "cap" && l.Id != "annotation"))
                AssertSameLayer(Layer(whole, layer.Id), layer);
            AssertSamePrimitives(Layer(whole, "annotation").Primitives.Take(20).ToList(), annotation.Take(20).ToList());
        }

        [Fact]
        public void A_reach_the_cap_does_not_pass_changes_nothing()
        {
            // The capped P1's cap ends 1.8 m from the axis and its zigzag 4 px, 43.6 mm, further: a reach beyond that, or an
            // infinite one, draws the scene drawn without a reach. So does a type without a cap, whatever the reach.
            Scene whole = ElevationScene.Draw(Capped(), "v1");
            AssertSameScene(whole, ElevationScene.Draw(Capped(), "v1", capReach: 1850));
            AssertSameScene(whole, ElevationScene.Draw(Capped(), "v1", capReach: double.PositiveInfinity));

            PileTypeSchedule uncapped = TwoPatterns(projection: 40, embedment: 75);
            Assert.Null(uncapped.Cap);
            AssertSameScene(ElevationScene.Draw(uncapped, "v1"), ElevationScene.Draw(uncapped, "v1", capReach: 100));

            // The reach goes with a given exaggeration too, as sheet 2 gives both.
            Scene given = ElevationScene.Draw(Capped(), "v1", 0.5, 1500);
            Assert.Equal(0.5, given.VerticalExaggeration);
            Assert.Equal(1.5, Layer(given, "cap").Primitives.Aggregate(Bounds.Empty, (bounds, primitive) => bounds.Union(primitive.Bounds)).MaxX, 9);
        }

        [Theory]
        // The pile's face is 0.6 m from the axis and the zigzag 4 px, 43.6 mm: a reach short of 643.6 mm would cut the cap
        // inside the pile, so the cap is drawn as wide as the pile, its breaks on the faces.
        [InlineData(643.0)]
        [InlineData(600.0)]
        [InlineData(1.0)]
        public void A_reach_inside_the_pile_s_face_draws_the_cap_as_wide_as_the_pile(double reach)
        {
            Scene scene = ElevationScene.Draw(Capped(), "v1", capReach: reach);
            AssertBox(Assert.IsType<Polygon>(Layer(scene, "cap").Primitives[0]), 0.6, 1.425, -0.075, PileRoles.Concrete, null, "type", "P1");
        }

        [Theory]
        [InlineData(0.0)]
        [InlineData(-1500.0)]
        [InlineData(double.NegativeInfinity)]
        [InlineData(double.NaN)]
        public void A_reach_that_is_no_length_is_refused(double reach)
        {
            var refused = Assert.Throws<ArgumentOutOfRangeException>(() => ElevationScene.Draw(Capped(), "v1", capReach: reach));
            Assert.Equal("capReach", refused.ParamName);
            Assert.Throws<ArgumentOutOfRangeException>(() => ElevationScene.Draw(Capped(), "v1", 0.5, reach));
        }

        [Fact]
        public void The_bars_that_reach_the_cut_off_run_up_into_the_cap_and_stop_under_its_top()
        {
            Scene scene = ElevationScene.Draw(Capped(), "v1");

            double[] tops = scene.Layers.Where(layer => layer.Id.StartsWith("bar.", StringComparison.Ordinal))
                .SelectMany(layer => layer.Primitives.OfType<Polyline>()).Select(bar => bar.Points.Max(point => point.Y)).ToArray();
            Assert.Equal(1.0, tops.Max(), 9);                       // 40 x 25 mm above the cut-off
            Assert.True(tops.Max() < 1.425, "The bars stop under the cap's top.");
            Assert.Equal(0.0, Assert.Single(Boxes(scene, "concrete")).Outer.Max(point => point.Y), 9);     // the pile still stops at the cut-off
        }

        [Fact]
        public void The_cap_s_levels_are_written_on_it()
        {
            Scene scene = ElevationScene.Draw(Capped(), "v1");
            double across = 1.2 / 110, down = 18.0 / 440, half = 1.8;      // m
            IReadOnlyList<Primitive> annotation = Layer(scene, "annotation").Primitives;

            // The type's own 20 texts come first, as for a type with no cap; the cap's four follow.
            Assert.Equal(24, annotation.Count);
            Assert.Equal("drawn 4\u00D7 as tall as wide \u00B7 vertical 0.27", Assert.IsType<Label>(annotation[19]).Text);

            // CAP TOP on the left part, under the top: the text 8 px in from the break and its mark after it, on the pile's side (#2953).
            AssertMark(annotation[20], -half + 98 * across, 1.425, -6 * down, across);
            AssertLabel(Assert.IsType<Label>(annotation[21]), -half + 92 * across, 1.425 - 3 * down, "CAP TOP \u22121.075", LabelAlignment.TopRight);

            // SOFFIT on the right part, over the soffit: its mark on the pile's side, then the text to 8 px from the break.
            AssertMark(annotation[22], half - 92 * across, -0.075, 6 * down, across);
            AssertLabel(Assert.IsType<Label>(annotation[23]), half - 86 * across, -0.075 + 3 * down, "SOFFIT \u22122.575", LabelAlignment.BottomLeft);

            // Neither names a detail: sheet 2 puts the detail's box and name on it (#1359, HeadDetailSceneTests).
        }

        [Theory]
        // Both piles' cut-off is -2.5: the real levels, the cut-off less each depth (the owner's «Real levels», #788 -7864135860).
        [InlineData(-2.5, 1500.0, 75.0, "CAP TOP \u22121.075", "SOFFIT \u22122.575")]       // the design's P1
        [InlineData(-2.5, 1500.0, double.NaN, "CAP TOP \u22121.000", "SOFFIT \u22122.500")] // a blank embedment is none: the soffit at the cut-off
        [InlineData(-2.5, 600.0, 800.0, "CAP TOP \u22122.700", "SOFFIT \u22123.300")]      // a cap thinner than its embedment: its top below the cut-off
        [InlineData(-2.5, 1234.0, 75.0, "CAP TOP \u22121.341", "SOFFIT \u22122.575")]
        [InlineData(1.0, 1500.0, 75.0, "CAP TOP 2.425", "SOFFIT 0.925")]                   // above the datum: no sign
        // The piles' cut-offs differ, -2.5 and -3.0: each level from the highest pile to the lowest (#1739).
        [InlineData(-3.0, 1500.0, double.NaN, "CAP TOP \u22121.000\nTO \u22121.500", "SOFFIT \u22122.500\nTO \u22123.000")]
        [InlineData(-3.0, 600.0, 0.0, "CAP TOP \u22121.900\nTO \u22122.400", "SOFFIT \u22122.500\nTO \u22123.000")]
        [InlineData(-3.0, 1000.0, 1000.0, "CAP TOP \u22122.500\nTO \u22123.000", "SOFFIT \u22123.500\nTO \u22124.000")]   // a cap no thicker than the embedment
        [InlineData(-3.0, 600.0, 800.0, "CAP TOP \u22122.700\nTO \u22123.200", "SOFFIT \u22123.300\nTO \u22123.800")]     // a cap thinner than its embedment
        [InlineData(-3.0, 1234.0, 75.0, "CAP TOP \u22121.341\nTO \u22121.841", "SOFFIT \u22122.575\nTO \u22123.075")]
        public void The_cap_s_levels_are_real_whether_the_piles_share_a_cut_off_or_not(double cutOff2, double thickness, double embedment,
                                                                                               string top, string soffit)
        {
            CultureInfo culture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                double cutOff1 = cutOff2 == 1.0 ? 1.0 : -2.5;
                PileTypeSchedule type = TwoPatterns(embedment: embedment, capThickness: thickness, cutOff1: cutOff1, cutOff2: cutOff2);
                Assert.Equal(cutOff1 == cutOff2 ? cutOff1 : (double?)null, type.CutOff);
                string[] texts = Labels(ElevationScene.Draw(type, "v1"), "annotation").Select(label => label.Text).ToArray();
                Assert.Equal(new[] { top, soffit }, texts.Skip(texts.Length - 2));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = culture;
            }
        }

        [Fact]
        public void A_type_without_a_cap_draws_none()
        {
            // The piles name no cap, so the type's cap is null though the embedment is typed: the elevation is as before.
            PileTypeSchedule type = TwoPatterns(projection: 40, embedment: 75);
            Assert.Null(type.Cap);
            Scene scene = ElevationScene.Draw(type, "v1");

            Assert.DoesNotContain(scene.Layers, layer => layer.Id == "cap");
            Assert.Equal(20, Layer(scene, "annotation").Primitives.Count);
            Assert.DoesNotContain(Labels(scene, "annotation"), label => label.Text.Contains("CAP") || label.Text.Contains("SOFFIT"));
        }

        [Fact]
        public void The_elevations_match_their_pictures()
        {
            // Only the capped and two-pattern pictures move: 18 and 72 degrees replace full and half radius.
            AssertPicture("rebarx-elevation-cap", Capped(-20.575), "P1's elevation under a 1500 mm cap, its bars 40\u00D8 into it");
            AssertPicture("rebarx-elevation-default", Uniform(), "P1's elevation: a 12.000 m cage of 16H20");
            AssertPicture("rebarx-elevation-two-patterns", TwoPatterns(), "P1's elevation: 20H25, ten of them stopping at 12.000 m");
            AssertPicture("rebarx-elevation-size-change", SizeChange(), "P1's elevation: 16H25 lapping 16H20 at 6.000 m");
            AssertPicture("rebarx-elevation-four-bars", FourBars(), "P1's elevation: H25, H20 and H16, four bars of each line at 11.900 m");
        }

        // ---- The inputs ----------------------------------------------------------------------------------------

        /// <summary>The defaults of the tests: one pile type P1, and one zone of each kind over its 12 m cage.</summary>
        private static readonly PileTypeRow Pile = new PileTypeRow(0, "P1", 1000, 75, 12000, 2);
        private static readonly LongitudinalZoneRow[] SixteenT20 = { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) };
        private static readonly SpiralZoneRow[] Spiral = { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) };
        private static readonly RingZoneRow[] Rings = { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) };

        /// <summary>An 18 m cage in a 1000 mm pile, its 16T20 zone and its T16@2500 rings.</summary>
        private static readonly PileTypeRow EighteenMetres = new PileTypeRow(0, "P1", 1000, 75, 18000, 2);
        private static readonly LongitudinalZoneRow[] SixteenT20To18000 = { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) };
        private static readonly RingZoneRow[] RingsTo18000 = { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) };

        /// <summary>The spiral over an 18 m cage: T10@150 down to 4.80 m and T10@100 below it, or down to 12.00 m.</summary>
        private static readonly SpiralZoneRow[] SpiralTo4800 = { new SpiralZoneRow(0, "P1", 0, 4800, 10, 150), new SpiralZoneRow(1, "P1", 4800, 18000, 10, 100) };
        private static readonly SpiralZoneRow[] SpiralTo12000 = { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P1", 12000, 18000, 10, 100) };

        /// <summary>The defaults: 16T20, T10@150 and T16@2500 over a 12 m cage of a 1000 mm pile.</summary>
        private static PileTypeSchedule Uniform(RingZoneRow[] rings = null)
        {
            return One(Schedule(Pile, "P1", SixteenT20, Spiral, rings ?? Rings));
        }

        /// <summary>An 18 m cage of 16T20, cut from 12 m stock: each line is P1-01 from 0 to 12.00 m, then P1-02 from 11.20 m.</summary>
        private static PileTypeSchedule StockLap()
        {
            return One(Schedule(EighteenMetres, "P1", SixteenT20To18000, SpiralTo4800, RingsTo18000, toe: -20.575));
        }

        /// <summary>
        /// 16T25 over the first 6 m and 16T20 over the last 6 m: each line is P1-01 T25 from 0 to 7.00 m, then P1-02 T20 from
        /// 6.00 m. The spiral is T10@150 down to 7.60 m and T10@100 below it.
        /// </summary>
        private static PileTypeSchedule SizeChange()
        {
            return One(Schedule(Pile, "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 7600, 10, 150), new SpiralZoneRow(1, "P1", 7600, 12000, 10, 100) }, Rings));
        }

        /// <summary>
        /// An 18 m cage: 12T25 to 11.50 m, 12T20 to 11.90 m, then 12T16. Each line is P1-01 T25 from 0 to 12.00 m, P1-02 T25
        /// from 11.00 to 12.50 m, P1-03 T20 from 11.50 to 12.70 m and P1-04 T16 from 11.90 m: from 11.90 to 12.00 m all four
        /// overlap.
        /// </summary>
        private static PileTypeSchedule FourBars(RingZoneRow[] rings = null)
        {
            return One(Schedule(EighteenMetres, "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, 12, 25), new LongitudinalZoneRow(1, "P1", 11500, 11900, 12, 20), new LongitudinalZoneRow(2, "P1", 11900, 18000, 12, 16) },
                               SpiralTo12000, rings ?? RingsTo18000, toe: -20.575));
        }

        /// <summary>
        /// A pile like the R2 drawing page's P1: a 1200 mm pile with an 18 m cage of 20T25, ten of them stopping at 12.00 m,
        /// one lap past their zone as the page drew them before #1494 (Bars past zone change One lap, #1500); T12@100 down
        /// to 3.00 m and T12@150 below; T16 rings at 2 m.
        /// </summary>
        private static PileTypeSchedule TwoPatterns(double projection = 0, double embedment = double.NaN, double? capThickness = null,
                                                    double cutOff1 = -2.5, double cutOff2 = -2.5, double toe = -20.575)
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 18000, 2), "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 11000, 20, 25), new LongitudinalZoneRow(1, "P1", 11000, 18000, 10, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                               new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2000) }, toe: toe,
                               projection: projection, embedment: embedment, capThickness: capThickness, cutOff1: cutOff1, cutOff2: cutOff2,
                               past: BarsPastZoneChange.OneLap));
        }

        /// <summary>
        /// The design's P1 under its cap (docs/rebarx/pages/2026-12-18-drawing-sheet-arranged): <see cref="TwoPatterns"/> with
        /// the bars projecting 40Ø, 1000 mm, into a 1500 mm cap that the pile's head enters 75 mm. The cap's top is 1425 mm
        /// above the cut-off.
        /// </summary>
        private static PileTypeSchedule Capped(double toe = -20.5)
        {
            return TwoPatterns(projection: 40, embedment: 75, capThickness: 1500, toe: toe);        // the cage on its toe, or 75 above it
        }

        /// <summary>
        /// <see cref="TwoPatterns"/>' zones with its H16 rings in two zones: 2 m apart in the top 100 mm, which holds two rings,
        /// at 0 and 0.1 m, and 3 m apart below. Its bars that stop end where their zone ends, as RebarX draws them by default
        /// since #1500, where TwoPatterns keeps the drawing page's ends, one lap past.
        /// </summary>
        private static PileTypeSchedule TwoRingZones(double projection = 0, double embedment = double.NaN, double? capThickness = null,
                                                     RingDistribution ringDistribution = RingDistribution.FromTopWithBottomRing)
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 18000, 2), "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 11000, 20, 25), new LongitudinalZoneRow(1, "P1", 11000, 18000, 10, 25) },
                               new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150) },
                               new[] { new RingZoneRow(0, "P1", 0, 100, 16, 2000), new RingZoneRow(1, "P1", 100, 18000, 16, 3000) }, toe: -20.5,
                               projection: projection, embedment: embedment, capThickness: capThickness, ringDistribution: ringDistribution));
        }

        /// <summary>
        /// <see cref="TwoRingZones"/>' pile and bars, 20H25 with ten of them stopping at 11.00 m, with the spiral and the rings
        /// given, under the ring distribution given.
        /// </summary>
        private static PileTypeSchedule TwelveHundred(SpiralZoneRow[] spiral, RingZoneRow[] rings,
                                                      RingDistribution ringDistribution = RingDistribution.FromTopWithBottomRing, LongitudinalZoneRow[] runs = null)
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 18000, 2), "P1",
                               runs ?? new[] { new LongitudinalZoneRow(0, "P1", 0, 11000, 20, 25), new LongitudinalZoneRow(1, "P1", 11000, 18000, 10, 25) },
                               spiral, rings, toe: -20.5, ringDistribution: ringDistribution));
        }

        /// <summary>
        /// A 30 m cage of 20H25 in a 1200 mm pile, cut from 12 m stock: each line is P2-01 from 0 to 12 m, P2-01 again from
        /// 11 to 23 m and P2-02 from 22 m.
        /// </summary>
        private static PileTypeSchedule ThirtyMetres()
        {
            return One(Schedule(new PileTypeRow(0, "P2", 1200, 75, 30000, 2), "P2",
                               new[] { new LongitudinalZoneRow(0, "P2", 0, 30000, 20, 25) },
                               new[] { new SpiralZoneRow(0, "P2", 0, 30000, 12, 150) },
                               new[] { new RingZoneRow(0, "P2", 0, 30000, 20, 3000) }, toe: -33.5));
        }

        /// <summary>
        /// An 18 m cage whose bar lines thin out and fill in again (#1546's architecture re-review): 20 H25 to 6 m, 10 H25 to 9 m,
        /// then 20 H25 again. Ten lines run the whole cage, 01 then 02, which lap at 11 m. The other ten stop at 6 m and are added
        /// again at 9 m: 03, then 04 from 8 m, on the same lines. Where 03 runs on past the zone change to 9 m, a typed 3000 mm,
        /// the two lap over 1000 mm, between two runs; where it stops at 6 m, they do not meet.
        /// </summary>
        private static PileTypeSchedule Restart(BarsPastZoneChange past, double pastLength)
        {
            return One(Schedule(new PileTypeRow(0, "P1", 1200, 75, 18000, 2), "P1",
                               new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 20, 25), new LongitudinalZoneRow(1, "P1", 6000, 9000, 10, 25),
                                       new LongitudinalZoneRow(2, "P1", 9000, 18000, 20, 25) },
                               SpiralTo12000, RingsTo18000, toe: -20.575, past: past, pastLength: pastLength));
        }

        /// <summary>The texts of a type's callouts on paper, at its sheet's ratio and exaggeration, in drawing order.</summary>
        private static string[] PaperCallouts(PileTypeSchedule type)
        {
            Scene paper = ElevationScene.Draw(type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type), null, RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
            return Callouts(paper).Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))).ToArray();
        }

        [Fact]
        public void Only_the_surviving_joint_is_labelled_on_the_elevation()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 100, 60, 60, 100, BarPastSizeChange.Smaller, AddedBarsStart.OneLapAbove,
                    cover: 75, projection: 40, embedment: 75, maxLiftedCageLength: 2000,
                    barsPastZoneChange: BarsPastZoneChange.TypedLength, barsPastZoneChangeLength: 3000),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 12000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 100, 6, 12), new LongitudinalZoneRow(1, "P1", 100, 500, 4, 16),
                        new LongitudinalZoneRow(2, "P1", 500, 12000, 6, 32) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 16, 125) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 25, 1600) }, Array.Empty<PileRow>(), null)).Types.Single();
            Assert.Equal(3700, type.Cages.First().To);
            string joint = Assert.Single(LapCallouts(type), call => call.Contains("CAGE JOINT"));
            Assert.StartsWith("LAP 3200 mm", joint);
        }

        /// <summary>The texts of a type's lap callouts on paper, in drawing order.</summary>
        private static string[] LapCallouts(PileTypeSchedule type)
        {
            return PaperCallouts(type).Where(text => text.StartsWith("LAP ", StringComparison.Ordinal)).ToArray();
        }

        /// <summary>The texts of a type's ring callouts on paper, in drawing order.</summary>
        private static string[] RingCallouts(PileTypeSchedule type)
        {
            return Callouts(BundlePaper(type)).Where(c => type.Rings.Any(r => r.Mark == c.Dot.Entity.Key))
                .Select(c => string.Join(" / ", c.Lines.Select(l => l.Text))).ToArray();
        }

        /// <summary>The paper's callouts in drawing order, each a dot, its leader and its lines (ElevationScene.Placed).</summary>
        private static List<(Marker Dot, Polyline Leader, Label[] Lines)> Callouts(Scene paper)
        {
            var callouts = new List<(Marker, Polyline, Label[])>();
            IReadOnlyList<Primitive> texts = Layer(paper, "annotation").Primitives;
            for (int i = 0; i < texts.Count; i++)
            {
                if (!(texts[i] is Marker dot)) continue;
                Label[] lines = texts.Skip(i + 2).TakeWhile(p => p is Label l && l.Size == 3.5 && l.Alignment == LabelAlignment.MiddleLeft).Cast<Label>().ToArray();
                callouts.Add((dot, Assert.IsType<Polyline>(texts[i + 1]), lines));
            }
            return callouts;
        }

        /// <summary>
        /// A callout's own form (ElevationScene.Placed). Its dot is 1.2 mm across (s2:580). Its leader is solid and 0.25 mm
        /// wide, runs from the dot, and stops 0.8 mm of paper short of the text. Its lines are 3.5 mm, level, set middle left
        /// 8.97 mm of paper right of the pile's face: a cut band of 3 + 0.62 × 3.5 mm (s2e:288), then 3.8 mm (#1734) into the
        /// callouts' band (s2e:399). Each line stands 1.45 text heights under the one before (s2e:400). Every part stands for
        /// what the dot stands for, in the annotation role.
        /// </summary>
        /// <param name="face">The pile's right face, m from the axis.</param>
        /// <param name="across">How many m of the model a mm of paper is, across.</param>
        /// <param name="down">How many m of the model a mm of paper is, down.</param>
        private static void AssertCalloutForm(Marker dot, Polyline leader, Label[] lines, double face, double across, double down)
        {
            Assert.Equal((MarkerKind.Dot, 1.2, SizeUnit.Paper, "drawing.annotation"), (dot.Kind, dot.Size, dot.Unit, dot.Role));
            Assert.Equal(("drawing.annotation", LineKind.Solid, 0.25, SizeUnit.Paper),
                         (leader.Stroke.Role, leader.Stroke.Kind, leader.Stroke.Width, leader.Stroke.Unit));
            Assert.False(leader.Closed);
            Assert.Equal(dot.Entity, leader.Entity);
            Assert.Equal(dot.Point, leader.Points[0]);
            Assert.NotEmpty(lines);
            double text = face + (3 + 0.62 * 3.5 + 3.8) * across;
            Point2 end = leader.Points[leader.Points.Count - 1];
            Assert.Equal(text - 0.8 * across, end.X, 9);
            Assert.Equal(lines[0].Anchor.Y, end.Y, 9);
            for (int i = 0; i < lines.Length; i++)
            {
                Assert.Equal((3.5, SizeUnit.Paper, LabelAlignment.MiddleLeft, 0.0, "drawing.annotation"),
                             (lines[i].Size, lines[i].Unit, lines[i].Alignment, lines[i].Angle, lines[i].Role));
                Assert.Equal(dot.Entity, lines[i].Entity);
                Assert.Equal(text, lines[i].Anchor.X, 9);
                Assert.Equal(lines[0].Anchor.Y - i * 1.45 * 3.5 * down, lines[i].Anchor.Y, 9);
            }
        }

        /// <summary>
        /// Every callout line stands a line's pitch or more under the column's top and from each cut's level, and a line's
        /// pitch, 1.45 text heights, or more from every other line (decision 3, #1313 -7905884133; rev 7's assert, s2:577).
        /// </summary>
        /// <param name="top">The column's top, m down: the cap's soffit, or the cage's top.</param>
        /// <param name="down">How many m of the model a mm of paper is, down.</param>
        private static void AssertCalloutsClear(IEnumerable<(Marker Dot, Polyline Leader, Label[] Lines)> callouts, PileTypeSchedule type, double top, double down)
        {
            double[] depths = callouts.SelectMany(c => c.Lines).Select(line => -line.Anchor.Y).OrderBy(depth => depth).ToArray();
            foreach (double depth in depths)
            {
                Assert.True(depth >= top + 1.45 * 3.5 * down - 1e-9, depth + " m stands less than a line's pitch under the column's top, " + top + " m.");
                foreach (SectionCut cut in Cuts(type))
                    Assert.True(Math.Abs(depth - cut.At / 1000) >= 1.45 * 3.5 * down - 1e-9, depth + " m stands less than a line's pitch from cut " + cut.Letter + ".");
            }
            for (int i = 1; i < depths.Length; i++)
                Assert.True(depths[i] - depths[i - 1] >= 1.45 * 3.5 * down - 1e-9, depths[i - 1] + " and " + depths[i] + " m stand closer than a line's pitch.");
        }

        /// <summary>
        /// A ring callout whose leader slopes: its dot is on the ring's right end, at <paramref name="ring"/> m down, and its
        /// text stands at <paramref name="text"/> (a y, m). Its leader bends 0.8 mm of paper into the callouts' band, at the
        /// text's level (s2e:421).
        /// </summary>
        private static void AssertSloped((Marker Dot, Polyline Leader, Label[] Lines) callout, string mark, double ring, double text, double face, double across)
        {
            Assert.Equal(new EntityRef("bar", mark), callout.Dot.Entity);
            Assert.Equal(0.48, callout.Dot.Point.X, 9);
            Assert.Equal(-ring, callout.Dot.Point.Y, 9);
            Assert.Equal(3, callout.Leader.Points.Count);
            Assert.Equal(face + (3 + 0.62 * 3.5 + 0.8) * across, callout.Leader.Points[1].X, 9);
            Assert.Equal(text, callout.Leader.Points[1].Y, 9);
            Assert.Equal(text, callout.Lines[0].Anchor.Y, 9);
        }

        /// <summary>Whether a point lies on a polyline's or a polygon's outline, to within a nanometre of the model.</summary>
        private static bool OnOutline(Primitive primitive, Point2 point)
        {
            IReadOnlyList<Point2> points = primitive is Polyline line ? line.Points
                                         : primitive is Polygon polygon ? polygon.Outer.Concat(new[] { polygon.Outer[0] }).ToList()
                                         : (IReadOnlyList<Point2>)new Point2[0];
            for (int i = 1; i < points.Count; i++)
            {
                Point2 a = points[i - 1], b = points[i];
                double length = Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                double cross = (b.X - a.X) * (point.Y - a.Y) - (b.Y - a.Y) * (point.X - a.X);
                double along = ((point.X - a.X) * (b.X - a.X) + (point.Y - a.Y) * (b.Y - a.Y)) / length;
                if (Math.Abs(cross) <= 1e-9 * length && along >= -1e-9 && along <= length + 1e-9) return true;
            }
            return false;
        }

        /// <summary>
        /// Builds a schedule through the core's public API with the preferences and the two piles of the tests, of the type
        /// <paramref name="mark"/>; the piles stand 3.6 m apart on a grid.
        /// </summary>
        /// <param name="pastLength">How far past a zone change a bar that stops there runs, mm, where <paramref name="past"/> is a typed length.</param>
        private static PileSchedule Schedule(PileTypeRow type, string mark, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings, double toe = -14.575,
                                             double projection = 0, double embedment = double.NaN, double? capThickness = null,
                                             double cutOff1 = -2.5, double cutOff2 = -2.5,
                                             BarsPastZoneChange past = BarsPastZoneChange.None,
                                             RingDistribution ringDistribution = RingDistribution.FromTopWithBottomRing,
                                             double pastLength = double.NaN, double lifted = Example.AnyCage)
        {
            string cap = capThickness.HasValue ? "PC1" : null;
            // Not rounded (#1556): the scene draws the schedule's numbers as they come, and these tests work them out unrounded;
            // the rounding is the core's, tested there (CodeRoundingTests).
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, addedBarsStart: AddedBarsStart.OneLapAbove,
                                                             roundAsCode: false, projection: projection, embedment: embedment,
                                                              barsPastZoneChange: past, barsPastZoneChangeLength: pastLength,
                                                              ringDistribution: ringDistribution, maxLiftedCageLength: lifted), new[] { type },
                                          longitudinal, spiral, rings,
                                          new[] { new PileRow(0, "A1", mark, 1000.0, 2000.0, cutOff1, toe, cap: cap), new PileRow(1, "A2", mark, 1003.6, 2000.0, cutOff2, toe + cutOff2 - cutOff1, cap: cap) },
                                          capThickness.HasValue ? new[] { new PileCapRow(0, "PC1", capThickness.Value) } : null);
            return PileSchedule.Build(project);
        }

        /// <summary>The schedule's one type; the schedule holds no issue but its cutting notices a ring zone's with no ring (#1594), the line on a cage that reaches its toe (#1561), and the ring left out at a cage's end (#298), which stop nothing.</summary>
        private static PileTypeSchedule One(PileSchedule schedule)
        {
            Assert.Empty(Cutting.ButNotices(schedule.Issues).Where(i => i.RuleId != PileRules.EmptyRingZone && i.RuleId != PileRules.TransverseAboveToe
                && i.RuleId != PileRules.RingGapsDiffer && i.RuleId != PileRules.BarsOutsideZone && i.RuleId != PileRules.CageEndRingLeftOut).Select(Show.Issue));
            return Assert.Single(schedule.Types);
        }

        // ---- The assertions ------------------------------------------------------------------------------------

        /// <summary>The scene's layers in order: each id, with its role and its hit priority.</summary>
        private static void AssertLayers(Scene scene, params (string Id, string Role, int Priority)[] expected)
        {
            Assert.Equal(expected.Select(layer => layer.Id), scene.Layers.Select(layer => layer.Id));
            Assert.Equal(expected.Select(layer => layer.Role), scene.Layers.Select(layer => layer.Role));
            Assert.Equal(expected.Select(layer => layer.Priority), scene.Layers.Select(layer => layer.HitPriority));
        }

        private static Layer Layer(Scene scene, string id) => scene.Layers.Single(layer => layer.Id == id);

        /// <summary>The type's spiral bars, in mark order.</summary>
        private static IEnumerable<BarPlacement> SpiralBars(PileTypeSchedule type) => type.Placements.Where(bar => bar.Role == BarRole.Spiral);

        /// <summary>Where the type's cross-sections are cut (R2c), each with its letter.</summary>
        private static IReadOnlyList<SectionCut> Cuts(PileTypeSchedule type)
        {
            return PileSections.CutsOf(type);
        }

        /// <summary>The labels of a layer, in drawing order; a layer's ticks are left out.</summary>
        private static Label[] Labels(Scene scene, string id) => Layer(scene, id).Primitives.OfType<Label>().ToArray();

        /// <summary>The size of the longitudinal bar a drawn bar stands for: that of its mark.</summary>
        private static double Size(PileTypeSchedule type, Polyline line)
        {
            return type.Bars.Single(bar => bar.Role == BarRole.Longitudinal && bar.Mark == line.Entity.Key).Bar;
        }

        /// <summary>The lines of a layer, in drawing order; the layer holds polylines alone.</summary>
        private static Polyline[] Lines(Scene scene, string id)
        {
            IReadOnlyList<Primitive> primitives = Layer(scene, id).Primitives;
            Assert.All(primitives, primitive => Assert.IsType<Polyline>(primitive));
            return primitives.Cast<Polyline>().ToArray();
        }

        /// <summary>The areas of a layer, in drawing order; the layer holds polygons alone.</summary>
        private static Polygon[] Boxes(Scene scene, string id)
        {
            IReadOnlyList<Primitive> primitives = Layer(scene, id).Primitives;
            Assert.All(primitives, primitive => Assert.IsType<Polygon>(primitive));
            return primitives.Cast<Polygon>().ToArray();
        }

        /// <summary>The lines of a layer as the bars they stand for, in order: each its role, mark and x, and the depths it runs from and to.</summary>
        private static void AssertBars(Scene scene, string id, params (string Role, string Mark, double X, double From, double To)[] expected)
        {
            Polyline[] bars = Lines(scene, id);
            Assert.Equal(expected.Length, bars.Length);
            for (int i = 0; i < expected.Length; i++)
                AssertBar(bars[i], expected[i].Role, expected[i].Mark, expected[i].X, expected[i].From, expected[i].To);
        }

        /// <summary>
        /// A box of half a width from a depth to another: its outer loop and no holes, its fill, a stroke (solid, in device
        /// pixels) or none, and what it stands for.
        /// </summary>
        private static void AssertBox(Polygon box, double halfWidth, double from, double to, string fillRole, (string Role, double Width)? stroke,
                                      string kind, string key)
        {
            AssertPoints(box.Outer, (-halfWidth, from), (halfWidth, from), (halfWidth, to), (-halfWidth, to));
            Assert.Empty(box.Holes);
            Assert.Equal(fillRole, box.FillRole);
            if (stroke == null) Assert.Null(box.Stroke);
            else AssertStroke(box.Stroke, stroke.Value.Role, stroke.Value.Width);
            Assert.Equal(new EntityRef(kind, key), box.Entity);
        }

        /// <summary>A bar at x from a depth to another: two points, not closed, the bar's stroke, and the mark it stands for.</summary>
        private static void AssertBar(Polyline line, string role, string mark, double x, double from, double to)
        {
            AssertPoints(line.Points, (x, from), (x, to));
            Assert.False(line.Closed);
            AssertStroke(line.Stroke, role, 1.6);
            Assert.Equal(new EntityRef("bar", mark), line.Entity);
        }

        /// <summary>A ring at a level, half as wide as it is cut: two points, not closed, the ring's stroke, and the mark it is counted in.</summary>
        private static void AssertRing(Polyline line, string mark, double at, double halfWidth)
        {
            AssertPoints(line.Points, (-halfWidth, at), (halfWidth, at));
            Assert.False(line.Closed);
            AssertStroke(line.Stroke, "drawing.ring", 1.6);
            Assert.Equal(new EntityRef("bar", mark), line.Entity);
        }

        /// <summary>
        /// A half turn of the spiral, a half of the true helix (decision 1, #1313 -7905884133; Helix, s2:391-407): 13 points,
        /// not closed, from (x1, y1) to (x2, y2) with x2 = -x1, point i at x1 cos(π i / 12) across and i / 12 of the way down,
        /// so it curves round at the cage's edges; the spiral's stroke at the bar's width at the scale across, metres in the
        /// drawing, solid, or dashed at 0.7 of it (s2:406); and the bar mark it is drawn with.
        /// </summary>
        /// <param name="bar">The spiral bar's size, mm.</param>
        private static void AssertTurn(Polyline turn, string mark, double bar, double x1, double y1, double x2, double y2, LineKind kind)
        {
            Assert.Equal(-x1, x2, 9);
            Assert.Equal(13, turn.Points.Count);
            for (int i = 0; i <= 12; i++)
            {
                Assert.Equal(x1 * Math.Cos(Math.PI * i / 12), turn.Points[i].X, 6);
                Assert.Equal(y1 + (y2 - y1) * i / 12, turn.Points[i].Y, 6);
            }
            Assert.False(turn.Closed);
            Assert.Equal(("drawing.spiral", kind, SizeUnit.World), (turn.Stroke.Role, turn.Stroke.Kind, turn.Stroke.Unit));
            Assert.Equal((kind == LineKind.Solid ? 1 : 0.7) * bar / 1000, turn.Stroke.Width, 12);
            Assert.Equal(new EntityRef("bar", mark), turn.Entity);
        }

        /// <summary>
        /// A text of the page: its anchor in metres to 6 places, its text, 11 px and level, its alignment, the annotation
        /// role, and the type it stands for.
        /// </summary>
        private static void AssertLabel(Label label, double x, double y, string text, LabelAlignment alignment)
        {
            Assert.Equal(x, label.Anchor.X, 6);
            Assert.Equal(y, label.Anchor.Y, 6);
            Assert.Equal(text, label.Text);
            Assert.Equal(11.0, label.Em, 9);        // the page's px to the em
            Assert.Equal(SizeUnit.Device, label.Unit);
            Assert.Equal(alignment, label.Alignment);
            Assert.Equal(0, label.Angle);
            Assert.Equal("drawing.annotation", label.Role);
            Assert.Equal(new EntityRef("type", "P1"), label.Entity);
        }

        /// <summary>Two scenes alike: the same exaggeration and layers, each layer as <see cref="AssertSameLayer"/> holds.</summary>
        private static void AssertSameScene(Scene expected, Scene actual)
        {
            Assert.Equal(expected.VerticalExaggeration, actual.VerticalExaggeration);
            Assert.Equal(expected.Layers.Select(layer => layer.Id), actual.Layers.Select(layer => layer.Id));
            for (int i = 0; i < expected.Layers.Count; i++) AssertSameLayer(expected.Layers[i], actual.Layers[i]);
        }

        /// <summary>Two layers alike: the same id and role, and the same primitives (<see cref="AssertSamePrimitives"/>).</summary>
        private static void AssertSameLayer(Layer expected, Layer actual)
        {
            Assert.Equal((expected.Id, expected.Role), (actual.Id, actual.Role));
            AssertSamePrimitives(expected.Primitives, actual.Primitives);
        }

        /// <summary>
        /// Two lists of primitives alike, one by one: of the same kind, standing for the same entity, with exactly the same
        /// bounds, and a label with the same text at the same anchor.
        /// </summary>
        private static void AssertSamePrimitives(IReadOnlyList<Primitive> expected, IReadOnlyList<Primitive> actual)
        {
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].GetType(), actual[i].GetType());
                Assert.Equal(expected[i].Entity, actual[i].Entity);
                Assert.Equal(expected[i].Bounds, actual[i].Bounds);
                if (expected[i] is Label label)
                    Assert.Equal((label.Text, label.Anchor), (((Label)actual[i]).Text, ((Label)actual[i]).Anchor));
            }
        }

        /// <summary>A line's points, in metres to 6 places.</summary>
        private static void AssertPoints(IReadOnlyList<Point2> points, params (double X, double Y)[] expected)
        {
            Assert.Equal(expected.Length, points.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].X, points[i].X, 6);
                Assert.Equal(expected[i].Y, points[i].Y, 6);
            }
        }

        /// <summary>A stroke as the R2 drawing page draws it: solid, a width in device pixels.</summary>
        private static void AssertStroke(StrokeStyle? stroke, string role, double width)
        {
            Assert.True(stroke.HasValue, "There is a stroke.");
            Assert.Equal((role, LineKind.Solid, width, SizeUnit.Device), (stroke.Value.Role, stroke.Value.Kind, stroke.Value.Width, stroke.Value.Unit));
        }

        /// <summary>A level mark: a hollow triangle whose point is at (x, y) and whose base, 7 page pixels wide, is <paramref name="height"/> above it, m.</summary>
        private static void AssertMark(Primitive mark, double x, double y, double height, double across)
        {
            Polyline triangle = Assert.IsType<Polyline>(mark);
            Assert.True(triangle.Closed);
            AssertPoints(triangle.Points, (x, y), (x - 3.5 * across, y + height), (x + 3.5 * across, y + height));
            AssertStroke(triangle.Stroke, "drawing.annotation", 1);
            Assert.Equal(new EntityRef("type", "P1"), triangle.Entity);
        }

        /// <summary>Draws a type's elevation as its picture, 200 picture pixels to the metre, and holds it to the picture committed under a name.</summary>
        private static void AssertPicture(string name, PileTypeSchedule type, string caption)
        {
            string drawn = SvgPicture.Draw(ElevationScene.Draw(type, "v1"), 200, caption);
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            PictureCheck.WriteOrCompare(name, drawn);
        }
    }
}
