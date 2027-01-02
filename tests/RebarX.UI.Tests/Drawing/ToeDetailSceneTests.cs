using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>DETAIL: PILE TOE on sheet 2, and the box on the elevation that names it (#1411).</summary>
    public class ToeDetailSceneTests
    {
        /// <summary>Every printed line stays in the toe slot, including the stock bar's bottom level (#1920), whatever way the levels are written (#1739).</summary>
        [Fact]
        public void Wide_piles_without_a_spiral_keep_all_toe_text_inside_the_slot()
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach (VaryingLevels way in Enum.GetValues(typeof(VaryingLevels)))
            foreach (double diameter in new[] { 3000.0, 2950, 2900, 2800 })
            foreach (double cage in new[] { 12000.0, 9000 })
            foreach (double bar in new[] { 32.0, 25 })
            foreach (double pitch in new[] { 0.0, 1000, 2000 })
            foreach (double[] below in new[] { new[] { 75.0, 300 }, new[] { 100.0, 15500 }, new[] { 100.0, 480 }, new[] { 100.0, 4000 } })
            {
                var project = new PileProject(
                    new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                    new[] { new PileTypeRow(0, "P1", diameter, 75, cage, 2) },
                    new[] { new LongitudinalZoneRow(0, "P1", 0, cage, 12, bar) }, Array.Empty<SpiralZoneRow>(),
                    pitch == 0 ? Array.Empty<RingZoneRow>() : new[] { new RingZoneRow(0, "P1", 0, cage, 20, pitch) },
                    below.Select((b, i) => new PileRow(i, "P-" + i, "P1", 4 * i, 0, -2 - i, -2 - i - (cage + b) / 1000)).ToArray(), null);
                var type = PileSchedule.Build(project).Types.Single().WithLevels(way);
                Viewport view = Toe(type);
                var labels = All(view).OfType<Label>().Concat(All(view).OfType<Dimension>().Select(d =>
                    new Label(d.Entity, d.TextAt.Value, d.Text, d.Size, d.Unit, LabelAlignment.BottomCentre, 0, d.Role))).ToArray();
                foreach (Label label in labels)
                {
                    Bounds box = RebarXSheet2Tests.OnPaper(view, label, font);
                    double over = Math.Max(view.Paper.MinX - box.MinX, box.MaxX - view.Paper.MaxX);
                    Assert.True(over <= 1e-6, $"{way} {label.Text} by {over:F3} mm at {diameter}, {cage}, H{bar}, rings {pitch}, below {below[1]}");
                    Assert.True(label.Size >= RebarXSheet2.TextMm);
                }
                if (diameter == 3000 && cage == 12000 && bar == 32 && pitch == 0 && below[1] == 300)
                {
                    // The original 150 mm column leaves room for the optional bar stops in this slot.
                    var original = PileBottomTests.Sheet(type, SheetSize.A1.WithTitleColumnWidth(150)).Find(RebarXSheet2.ToeDetailSlot);
                    Assert.Contains(way == VaryingLevels.HighestToLowest ? "BOTTOM \u221212.720 TO \u221213.720" : way == VaryingLevels.CutOffAndToe ? "BOTTOM 10.720 BELOW CUT-OFF" : "BOTTOM \u221210.720",
                                    string.Join(" ", Labels(original)));
                }
                if (cage == 9000 && pitch == 1000 && below[1] == 300)
                    Assert.Contains("10 H20 @1000", string.Join(" ", Labels(view)));
            }
        }

        /// <summary>The split shaft length stays centred inside a tight slot, including its line of capitals.</summary>
        [Fact]
        public void Unreinforced_fits_at_the_edge_of_a_broken_shaft()
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 3000, 75, 9000, 2) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) }, Array.Empty<SpiralZoneRow>(), Array.Empty<RingZoneRow>(),
                new[] { new PileRow(0, "P-0", "P1", 0, 0, -2, -11.1), new PileRow(1, "P-1", "P1", 4, 0, -3, -27.5) }, null);
            var type = PileSchedule.Build(project).Types.Single();
            var slot = new Bounds(0, 0, 152, 125);
            var plan = ToeDetailScene.PlanOf(type, slot.Width, slot.Height);
            var view = new Viewport(RebarXSheet2.ToeDetailSlot, ToeDetailScene.Draw(type, plan, "v"),
                RebarXSheet2.Placed(slot, plan.Ratio, 1, ToeDetailScene.Origin(type, slot, plan)));
            var name = Assert.Single(All(view).OfType<Label>(), l => l.Text == "UNREINFORCED");
            Assert.Contains("100 TO 15500", Lengths(view));
            Assert.True(RebarXSheet2Tests.OnPaper(view, name, SheetFont.Read(out _)).MaxX <= slot.MaxX + 1e-6);
        }

        /// <summary>A shorter bar label leaves room for the last gap and the stop level at the same scale.</summary>
        [Fact]
        public void Shorter_marks_leave_room_for_the_level_and_LAST()
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 2800, 100, 9000, 4) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 8300, 40, 25), new LongitudinalZoneRow(1, "P1", 8300, 9000, 20, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                Enumerable.Range(0, 4).Select(i => new PileRow(i, "P-" + i, "P1", 8.4 * i, 0, -2, -11.1)).ToArray(), null);
            Viewport view = Toe(PileSchedule.Build(project).Types.Single());
            string words = string.Join(" ", Labels(view));
            Assert.Contains("DETAIL: PILE TOE   SCALE 1:25", words);
            Assert.Contains("BOTTOM \u221210.300", words);
            Assert.Contains("+1.5 TURNS", words);
            // Without the dot after a mark the toe has room for the last gap, so the elevation leaves it to the toe (#3114, #3139).
            Assert.Contains("LAST 925", words);
            Assert.DoesNotContain(Labels(PileBottomTests.Sheet(PileSchedule.Build(project).Types.Single()).Find("elevation")), t => t.Contains("LAST"));
        }

        private static Viewport Toe(PileTypeSchedule type) => PileBottomTests.Sheet(type).Find(RebarXSheet2.ToeDetailSlot);

        private static IEnumerable<Primitive> All(Viewport view) => view.Scene.Layers.SelectMany(l => l.Primitives);

        private static double PaperY(Viewport view, double depth) => view.Transform.ToPaper(new Point2(0, -depth / 1000)).Y;

        private static string[] Labels(Viewport view) => All(view).OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>Short bars, an end too close to TOE and piles without a shared cut-off add no level.</summary>
        [Theory]
        [InlineData(8000, true)]
        [InlineData(9150, true)]
        [InlineData(10000, false)]
        public void Bar_bottom_is_omitted_without_room_or_a_level(double end, bool shared)
        {
            Assert.DoesNotContain(Labels(Toe(ElevationSceneTests.BarEnd(end, shared: shared))), t => t.StartsWith("BAR BOTTOM"));
        }

        /// <summary>The bar level aligns with the other marks without moving either level or its words.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Bar_bottom_has_its_own_level_below_the_toe(bool wrap)
        {
            var type = ElevationSceneTests.BarEnd(10000);
            var plan = ToeDetailScene.PlanOf(type, 200, 125);
            plan.TwoLines = wrap;
            Primitive[] Notes(PileTypeSchedule pile) => ToeDetailScene.Draw(pile, plan, "v1").Layers.Single(l => l.Id == "toe.texts").Primitives.ToArray();
            var original = Notes(ElevationSceneTests.BarEnd(9000));
            var notes = Notes(type);
            string separator = wrap ? "\n" : " ";
            Assert.Equal("TOE \u221211.100", Assert.IsType<Label>(notes[2]).Text);
            Assert.Equal("CAGE BOTTOM" + separator + "\u221211.000", Assert.IsType<Label>(notes[5]).Text);
            Assert.Equal("BAR BOTTOM" + separator + "\u221212.000", Assert.IsType<Label>(notes[8]).Text);
            foreach (int i in new[] { 0, 3 })
            {
                Assert.Equal(((Polyline)original[i]).Points, ((Polyline)notes[i]).Points);
                Assert.Equal(((Polygon)original[i + 1]).Outer, ((Polygon)notes[i + 1]).Outer);
                var before = (Label)original[i + 2];
                var after = (Label)notes[i + 2];
                Assert.Equal((before.Anchor, before.Alignment, before.Text), (after.Anchor, after.Alignment, after.Text));
                Assert.Equal(((Polygon)notes[i + 1]).Outer[0].X, ((Polygon)notes[7]).Outer[0].X, 9);
            }
            Assert.All(((Polyline)notes[6]).Points, p => Assert.Equal(-10, p.Y, 9));
            Assert.Equal(-10, ((Polygon)notes[7]).Outer[0].Y, 9);
        }

        /// <summary>Two whole pieces at the same place across both reach the toe view.</summary>
        [Fact]
        public void Shared_pieces_at_one_place_across()
        {
            var type = PileSchedule.Build(new PileProject(
                new PilePreferences(6000, 60, 48, 48, 100, projection: 3580, projectionUnit: ProjectionUnit.Millimetres,
                                    maxLiftedCageLength: 12000, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6500, 4, 32), new LongitudinalZoneRow(1, "P1", 6500, 9000, 2, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) }, new RingZoneRow[0], new PileRow[0])).Types.Single();
            var plan = ToeDetailScene.PlanOf(type, 200, 125);
            plan.Cage = 7000;
            var bars = ToeDetailScene.Draw(type, plan, "v1").Layers.Single(l => l.Id == "toe.bar.32").Primitives.Cast<Polyline>();
            Assert.Contains(bars.GroupBy(b => (b.Entity.Key, Math.Round(b.Points[0].X, 6))),
                g => g.Select(b => b.Points.Last().Y).Distinct().Count() == 2);
        }

        /// <summary>At 1:200 the 150 mm pitch leaves no gap for a dot, so the leader stays level.</summary>
        [Fact]
        public void Closely_spaced_turns_keep_the_original_dot()
        {
            var type = PileBottomTests.Type(new double?[] { 100 });
            // Let the plan show enough of the cage for the extra LAST row at this scale.
            var plan = ToeDetailScene.PlanAt(type, 200, 125, 200);
            var notes = ToeDetailScene.Draw(type, plan, "v").Layers.Single(l => l.Id == "toe.texts").Primitives;
            var label = notes.OfType<Label>().Single(l => l.Text.Contains("12 H25"));
            Assert.Equal(label.Anchor.Y, notes.OfType<Marker>().Single(m => m.Entity.Key == label.Entity.Key).Point.Y, 6);
        }

        /// <summary>A continuous cage has the original callouts and no lap shade.</summary>
        [Fact]
        public void An_unspliced_cage_keeps_the_same_words()
        {
            var view = Toe(PileBottomTests.Type(new double?[] { 100 }));
            Assert.DoesNotContain(view.Scene.Layers, l => l.Id == "toe.lap");
            Assert.Equal(new[] { "(01) 12 H25", "(03) H12 @150 +1.5 TURNS", "(04) 6 H20 @2000" },
                Labels(view).Where(t => t.StartsWith("(") || t.StartsWith("+") || t.StartsWith("BOTTOM ")));
        }

        private static PileTypeSchedule Crowded()
        {
            // No short zone of smaller bars between larger ones: those would take the larger size (#1822).
            var runs = Enumerable.Range(0, 5).Select(i =>
                new LongitudinalZoneRow(i, "P1", i * 600, (i + 1) * 600, 24 - 2 * i, i < 3 ? 25 : 20)).ToArray();
            return PileBottomTests.Type(new double?[] { 75, 300 }, 2500, 3000, runs: runs);
        }

        private static PileTypeSchedule Stops(double[] cutOffs = null) => PileBottomTests.Type(
            cutOffs == null ? new double?[] { 100 } : new double?[] { 100, 100 }, cutOffs: cutOffs, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 8500, 24, 25),
                new LongitudinalZoneRow(1, "P1", 8500, 9000, 12, 25)
            });

        /// <summary>Only the bars that end above the bottom have a level.</summary>
        [Fact]
        public void Only_the_stopped_bars_give_their_bottom_level()
        {
            string[] words = Labels(Toe(Stops()));
            int first = Array.FindIndex(words, t => t.Contains("12 H25"));
            Assert.Equal("BOTTOM \u221210.500", words[first + 1]);
            Assert.Contains("12 H25", words[first + 2]);
            Assert.Single(words, t => t.StartsWith("BOTTOM "));
        }

        /// <summary>Separate stops at the same bar size are named from top to bottom.</summary>
        [Fact]
        public void Two_stops_give_two_levels_in_order()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 8200, 24, 25),
                new LongitudinalZoneRow(1, "P1", 8200, 8600, 18, 25),
                new LongitudinalZoneRow(2, "P1", 8600, 9000, 12, 25)
            });
            var words = Labels(Toe(type));
            Assert.Equal(new[] { "BOTTOM \u221210.200", "BOTTOM \u221210.600" }, words.Where(t => t.StartsWith("BOTTOM ")));
            Assert.Equal(2, words.Count(t => t.Contains("6 H25")));
        }

        /// <summary>Different cut-offs leave no common level: the stop's is written the way Settings chooses (#1739).</summary>
        [Theory]
        [InlineData(VaryingLevels.HighestToLowest, "BOTTOM \u221210.500 TO \u221211.500")]
        [InlineData(VaryingLevels.CutOffAndToe, "BOTTOM 8.500 BELOW CUT-OFF")]
        [InlineData(VaryingLevels.FromCutOff, "BOTTOM \u22128.500")]
        public void A_stop_without_a_common_cut_off_is_written_the_way_chosen(VaryingLevels way, string words)
            => Assert.Contains(words, Labels(Toe(Stops(new[] { -2.0, -3.0 }).WithLevels(way))));

        /// <summary>A larger toe is refused where a note of the one before it would go: its levels, or a dimension of a shorter stretch.</summary>
        [Fact]
        public void An_enlarged_toe_keeps_every_note()
        {
            var type = Crowded();
            var plan = ToeDetailScene.PlanAt(type, 400, 200, 20);
            Assert.True(plan.Stops);
            Assert.True(ToeDetailScene.KeepsNotes(type, plan, plan));
            var small = Enumerable.Range(1, 40).Select(i => ToeDetailScene.PlanAt(type, 400, 200 - 5 * i, 20)).TakeWhile(p => p != null).ToArray();
            Assert.Contains(small, p => !p.Stops);
            Assert.All(small.Where(p => !p.Stops), p => Assert.False(ToeDetailScene.KeepsNotes(type, plan, p)));
            // The same stretch of cage without its levels: only the flag tells, for a bar's own words are not compared there.
            var silent = ToeDetailScene.PlanAt(type, 400, 200, 20);
            silent.Stops = false;
            Assert.False(ToeDetailScene.KeepsNotes(type, plan, silent));
            // With the levels, gaps and turns asked of neither, the words themselves decide: a short stretch loses some.
            plan.Stops = plan.Gaps = plan.Turns = false;
            Assert.Contains(small, p => !ToeDetailScene.KeepsNotes(type, plan, p));
        }

        /// <summary>Enlarging the crowded toe adds the stop levels without losing any cage.</summary>
        [Fact]
        public void A_crowded_toe_keeps_its_scale_and_omits_stops()
        {
            var type = Crowded();
            var size = SheetSize.A1.WithTitleColumnWidth(150);
            var view = PileBottomTests.Sheet(type, size).Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(25, view.Transform.Ratio, 6);
            Assert.Contains(view.Scene.Layers, l => l.Id == "toe.lap");
            Assert.Equal(new[] { "BOTTOM −3.800", "BOTTOM −4.400" }, Labels(view).Where(t => t.StartsWith("BOTTOM ")));

            // The original slot still has no room for stop levels. Its full stretch of cage must survive enlargement.
            var original = RebarXSheet2.Layout.BeforeEnlargement(size, type, SheetFont.Read(out _));
            var crowded = original.DetailViews(type, "v1").Single(v => v.Id == RebarXSheet2.ToeDetailSlot);
            Assert.Equal(25, crowded.Transform.Ratio, 6);
            Assert.Contains(crowded.Scene.Layers, l => l.Id == "toe.lap");
            Assert.DoesNotContain(Labels(crowded), t => t.StartsWith("BOTTOM "));
            double Top(Viewport v) => v.Scene.Layers.Single(l => l.Id == "toe.concrete").Primitives.OfType<Polygon>().Single().Outer.Max(p => p.Y);
            Assert.Equal(-1.739926778, Top(crowded), 9);
            Assert.True(Top(view) >= Top(crowded) - 1e-9);
        }

        /// <summary>When only one extra row fits, the stop takes it.</summary>
        [Fact]
        public void Stops_take_priority_over_extra_turns()
        {
            var type = Stops();
            var plan = ToeDetailScene.PlanAt(type, 180, 65, 20);
            var words = ToeDetailScene.Draw(type, plan, "v").Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);
            Assert.Contains("BOTTOM \u221210.500", words);
            Assert.Contains(words, t => t.EndsWith(" +1.5 TURNS"));
        }

        private static PileTypeSchedule Lapped(int count = 12) => PileBottomTests.Type(new double?[] { 100 }, cage: 11500, cap: 1500,
            runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, count, 25) });

        private static Polyline[] MainBars(Viewport view) => view.Scene.Layers.Where(l => l.Id.StartsWith("toe.bar."))
            .SelectMany(l => l.Primitives).Cast<Polyline>().ToArray();

        /// <summary>Both bars at each near place share the side lines only at the two sides of an even cage.</summary>
        [Theory]
        [InlineData(12, 7)]
        [InlineData(13, 6)]
        public void A_lap_shows_both_marks_at_every_near_place(int count, int places)
        {
            var type = Lapped(count);
            var view = Toe(type);
            var bars = MainBars(view);
            var lap = Assert.Single(type.Laps);
            double radius = (type.SpiralInsideDiameter.Value - 25) / 2;
            double half = Math.Asin(12.5 / radius);
            var angles = Enumerable.Range(0, count).Select(i => type.Layout.AngleAt(type.Row.CageLength, i, count))
                .Where(a => Math.Sin(a) <= 1e-9).ToArray();
            Assert.Equal(places, angles.Length);
            Assert.Equal(2 * places, bars.Length);
            foreach (var mark in new[] { "P1-01", "P1-02" })
            {
                var run = type.Placements.Single(p => p.Mark == mark);
                // The placement spans the run. Its upper stock piece stops at the foot of the lap.
                double end = mark == "P1-01" ? lap.To : run.To;
                var lines = bars.Where(b => b.Entity.Key == mark).ToArray();
                var expected = angles.Select(a => Math.Round(radius * Math.Cos(a + (mark == "P1-01" ? half : -half)), 3));
                Assert.Equal(expected.OrderBy(x => x), lines.Select(b => Math.Round(b.Points[0].X * 1000, 3)).OrderBy(x => x));
                Assert.All(lines, b =>
                {
                    Assert.Equal(b.Points[0].X, b.Points[1].X);
                    Assert.Equal(-end / 1000, b.Points[1].Y, 6);
                    Assert.True(b.Points[0].Y > -lap.To / 1000);
                });
            }
            var below = bars.Where(b => -b.Points[1].Y * 1000 > lap.To).ToArray();
            Assert.All(below, b => Assert.Equal("P1-02", b.Entity.Key));
            Assert.Equal(places, below.Select(b => Math.Round(b.Points[0].X, 6)).Distinct().Count());
        }

        /// <summary>The stopped mark points to its rightmost separate line, the continuing mark to the side.</summary>
        [Fact]
        public void The_stopped_dot_has_its_own_line()
        {
            var view = Toe(Lapped());
            double Dot(string mark) => All(view).OfType<Marker>().Single(m => m.Entity.Key == mark).Point.X;
            double[] Lines(string mark) => MainBars(view).Where(b => b.Entity.Key == mark).Select(b => b.Points[0].X).ToArray();
            var lower = Lines("P1-02");
            Assert.Equal(lower.Max(), Dot("P1-02"), 9);
            Assert.Equal(Lines("P1-01").OrderByDescending(x => x).First(x => lower.All(y => Math.Abs(x - y) >= 0.001)), Dot("P1-01"), 9);
        }

        /// <summary>With an odd count the bar farthest right can be one at the back, which is not drawn: each dot is on a drawn line.</summary>
        [Theory]
        [InlineData(12)]
        [InlineData(13)]
        [InlineData(14)]
        [InlineData(15)]
        [InlineData(17)]
        public void Each_dot_stands_on_a_line_of_its_mark(int count)
        {
            var view = Toe(Lapped(count));
            foreach (string mark in new[] { "P1-01", "P1-02" })
            {
                double dot = All(view).OfType<Marker>().Single(m => m.Entity.Key == mark).Point.X;
                Assert.Contains(MainBars(view), b => b.Entity.Key == mark && Math.Abs(b.Points[0].X - dot) < 1e-9);
            }
        }

        /// <summary>Callouts count the whole cage.</summary>
        [Fact]
        public void Both_lapped_marks_keep_the_full_count()
        {
            var words = Labels(Toe(Lapped()));
            Assert.Contains("(01) 12 H25", words);
            Assert.Contains("(02) 12 H25", words);
        }

        /// <summary>Without a lap, an odd cage retains even the rear lines that have no front counterpart.</summary>
        [Fact]
        public void An_unspliced_odd_cage_keeps_every_line()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 13, 25) });
            var view = Toe(type);
            double radius = (type.SpiralInsideDiameter.Value - 25) / 2000;
            double top = view.Scene.Layers.First().Primitives.OfType<Polygon>().Single().Outer.Max(p => p.Y);
            var run = type.Placements.Single(p => p.Mark == "P1-01");
            var lines = MainBars(view);
            Assert.Equal(13, lines.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                double x = radius * Math.Cos(type.Layout.AngleAt(type.Row.CageLength, i, 13));
                Assert.Equal("P1-01", lines[i].Entity.Key);
                Assert.Equal(x, lines[i].Points[0].X, 9);
                Assert.Equal(x, lines[i].Points[1].X, 9);
                Assert.Equal(Math.Min(top, -run.From / 1000), lines[i].Points[0].Y, 9);
                Assert.Equal(-run.To / 1000, lines[i].Points[1].Y, 9);
            }
        }

        /// <summary>The visible lap fills the spiral from the break down to the upper bars' ends.</summary>
        [Fact]
        public void The_lap_is_clipped_at_the_break_and_ends_at_the_stop()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, cage: 11500, cap: 1500);
            var view = Toe(type);
            var layers = view.Scene.Layers;
            Assert.Equal(new[] { "toe.concrete", "toe.lap", "toe.spiral" }, layers.Take(3).Select(l => l.Id));
            var lap = Assert.IsType<Polygon>(Assert.Single(layers[1].Primitives));
            Assert.Null(lap.Stroke);
            Assert.Equal(PileRoles.Lap, lap.FillRole);
            Assert.Equal(type.SpiralInsideDiameter.Value / 1000, lap.Outer.Max(p => p.X) - lap.Outer.Min(p => p.X), 6);
            Assert.Equal(-Assert.Single(type.Laps).To / 1000, lap.Outer.Min(p => p.Y), 6);
            Assert.Equal(Concrete(view).Single().Max(p => p.Y), lap.Outer.Select(view.Transform.ToPaper).Max(p => p.Y), 6);
            Assert.Contains("BOTTOM \u221213.000", Labels(view));
        }

        /// <summary>A main bar's leader clears every spiral turn at the side.</summary>
        [Fact]
        public void Main_bar_dots_clear_the_spiral()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, cage: 11500, cap: 1500);
            var view = Toe(type);
            double ratio = view.Transform.Ratio;
            double from = -view.Scene.Layers[0].Primitives.OfType<Polygon>().Single().Outer.Max(p => p.Y) * 1000;
            var turns = DetailParts.Spiral(type, new DetailParts.Paper(ratio), from, type.Row.CageLength)
                .Callouts.SelectMany(c => c.Places).ToArray();
            var dots = All(view).OfType<Marker>().Where(m => type.Lines.Any(l => l.Bars.Any(b => b.Mark == m.Entity.Key))).ToArray();
            Assert.Equal(2, dots.Length);
            Assert.NotEmpty(turns);
            Assert.All(dots, dot => Assert.All(turns, turn => Assert.True(Math.Abs(dot.Point.Y * 1000 / ratio - turn.Low) >= 1.2 - 1e-6)));
        }

        /// <summary>
        /// A close pitch can leave a clear place at the break alone, far over the rows. The two dots would then stand on each
        /// other there and their leaders cross, so each keeps the place level with its own row.
        /// </summary>
        [Theory]
        [InlineData(20, 45)]
        [InlineData(25, 50)]
        [InlineData(25, 55)]
        [InlineData(30, 60)]
        public void A_close_pitch_keeps_each_main_bar_dot_at_its_row(double ratio, double pitch)
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, pitch: pitch, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 8500, 24, 25),
                new LongitudinalZoneRow(1, "P1", 8500, 9000, 12, 25)
            });
            // The break falls at different heights between two turns, so that one of them leaves a clear strip under it.
            for (double cage = 65 * ratio; cage < 65 * ratio + pitch; cage += 5)
            {
                var notes = ToeDetailScene.Draw(type, new ToeDetailScene.Plan { Ratio = ratio, Cage = cage, Shaft = 100 / ratio, Stops = true }, "v")
                    .Layers.Single(l => l.Id == "toe.texts").Primitives;
                foreach (Label words in notes.OfType<Label>().Where(l => l.Text.Contains("12 H25")))
                {
                    double dot = notes.OfType<Marker>().Single(m => m.Entity.Key == words.Entity.Key).Point.Y;
                    Assert.True(Math.Abs(dot - words.Anchor.Y) * 1000 / ratio < 2, $"{words.Text}, {cage} mm of cage: {(dot - words.Anchor.Y) * 1000 / ratio:0.##} mm off its row.");
                }
            }
        }

        /// <summary>A lap that starts inside the detail is shaded from its own start, not from the break.</summary>
        [Fact]
        public void A_lap_inside_the_detail_is_shaded_from_its_start()
        {
            var type = PileBottomTests.Type(new double?[] { 100 }, cage: 11500, cap: 1500);
            var lap = Assert.Single(type.Laps);
            var shade = Assert.IsType<Polygon>(Assert.Single(ToeDetailScene.Draw(type, new ToeDetailScene.Plan { Ratio = 40, Cage = 4000, Shaft = 2.5 }, "v")
                .Layers.Single(l => l.Id == "toe.lap").Primitives));
            Assert.True(lap.From > type.Row.CageLength - 4000);
            Assert.Equal(-lap.From / 1000, shade.Outer.Max(p => p.Y), 6);
            Assert.Equal(-lap.To / 1000, shade.Outer.Min(p => p.Y), 6);
            Assert.Equal(0, shade.Outer.Max(p => p.X) + shade.Outer.Min(p => p.X), 6);
        }

        [Fact]
        public void The_scaled_toe_title_survives_the_CAD_viewport_clip()
        {
            var sheet = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { 100 }, 2950, 18000));
            var toe = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(25, toe.Transform.Ratio, 6);
            var texts = mbi.cad.SheetCad.Build(sheet).Entities.OfType<ACadSharp.Entities.MText>().Select(t => t.Value);
            Assert.Contains("DETAIL: PILE HEAD   SCALE 1:25", texts);
            Assert.Contains("DETAIL: PILE TOE   SCALE 1:25", texts);
        }

        private static string[] Lengths(Viewport view) => All(view).OfType<Dimension>().Select(d => d.Text).OrderBy(t => t, StringComparer.Ordinal).ToArray();

        // Where a dimension starts and ends, m under the cut-off.
        private static double[] Ends(Viewport view, string words)
        {
            Dimension at = All(view).OfType<Dimension>().Single(d => d.Text == words);
            return new[] { Math.Round(at.From.Y, 6), Math.Round(at.To.Y, 6) };
        }

        private static double Lowest(Viewport view, string layer) => view.Scene.Layers.Single(l => l.Id == layer).Primitives.OfType<Polyline>().SelectMany(p => p.Points).Min(p => p.Y);

        // Three runs of bars, down to 6 at the bottom: the longest callouts, which leave the detail little free room.
        private static LongitudinalZoneRow[] Runs() => new[] { 18, 12, 6 }.Select((count, i) => new LongitudinalZoneRow(i, "P1", i * 3000, (i + 1) * 3000, count, 25)).ToArray();

        // The concrete's outlines on paper.
        private static Point2[][] Concrete(Viewport view) => view.Scene.Layers.Single(l => l.Id == "toe.concrete").Primitives.OfType<Polygon>()
            .Select(p => p.Outer.Select(view.Transform.ToPaper).ToArray()).ToArray();

        [Fact]
        public void TheToe_IsDrawnTrue_WithItsLevels_ItsCovers_AndItsBars()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }));

            // At 1:15 the pile is 80 mm across, with 100 mm of bottom cover under the cage.
            Point2[] pile = Assert.Single(Concrete(view));
            Assert.Equal(80, pile.Max(p => p.X) - pile.Min(p => p.X), 6);
            Assert.Equal(100 / 15.0, PaperY(view, 9000) - pile.Min(p => p.Y), 6);
            Assert.Contains("DETAIL: PILE TOE   SCALE 1:15", Labels(view));
            Assert.Contains("CAGE BOTTOM \u221211.000", Labels(view));
            Assert.Contains("TOE \u221211.100", Labels(view));
            // The bottom cover, one pitch, and the side cover, from the pile's face to the spiral.
            Assert.Equal(new[] { "100", "150", "75" }, Lengths(view));
            Dimension side = All(view).OfType<Dimension>().Single(d => d.Text == "75");
            Assert.Equal(-0.6, side.From.X, 9);
            Assert.Equal(-0.525, side.To.X, 9);
            // The pitch on the turn next to the last at it, over the flat turns' 3 x 24 mm (#1892): 9,000 - 72 - 2 x 150 = 8,628.
            Assert.Equal(new[] { -8.628, -8.778 }, Ends(view, "150").Select(y => Math.Round(y, 6)));
            Assert.Equal(new[] { -9, -9.1 }, Ends(view, "100"));
            // Each level's mark points at its own depth.
            Assert.Equal(new[] { -9.1, -9 }, view.Scene.Layers.Single(l => l.Id == "toe.texts").Primitives.OfType<Polygon>().Select(m => Math.Round(m.Outer[0].Y, 6)).OrderBy(y => y));

            // Its bars, its spiral and its rings by their marks, as the elevation names them, and none under the cage's bottom.
            foreach (string words in new[] { "12 H25", "H12 @150", "H20 @2000" })
                Assert.Single(Labels(view), t => t.Contains(words));
            Polyline[] steel = view.Scene.Layers.Where(l => l.Id != "toe.concrete" && l.Id != "toe.texts").SelectMany(l => l.Primitives).OfType<Polyline>().ToArray();
            Assert.Equal(-9, steel.SelectMany(p => p.Points).Min(p => p.Y), 9);
            Assert.All(new[] { "toe.spiral", "toe.ring", "toe.bar.25" }, id => Assert.Equal(-9, Lowest(view, id), 6));
            Assert.Equal(-9.1, Lowest(view, "toe.concrete"), 6);
            Assert.All(view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.OfType<Polyline>(), bar => Assert.Equal(25 / 15.0, bar.Stroke.Width, 6));
        }

        /// <summary>The last ring and turn stand 75 mm above the toe, even when the cage ends 50 mm above it.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(50)]
        public void The_last_ring_and_turn_are_dimensioned_to_the_toe(double below)
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { below }));
            double toe = -(9000 + below) / 1000;
            Dimension cover = Assert.Single(All(view).OfType<Dimension>(), d => d.Text == "75" && d.From.Y != d.To.Y);
            Assert.True(cover.Offset < 0);
            Assert.Equal(toe + 0.075, cover.From.Y, 6);
            Assert.Equal(Lowest(view, "toe.ring"), cover.From.Y, 6);
            Assert.Equal(Lowest(view, "toe.spiral"), cover.From.Y, 6);
            Assert.Equal(toe, cover.To.Y, 6);
            Assert.Equal(Lowest(view, "toe.concrete"), cover.To.Y, 6);
            Assert.DoesNotContain("50", Lengths(view));
            Assert.Contains("CAGE BOTTOM \u221211.000", Labels(view));
            if (below == 50) Assert.Contains("TOE \u221211.050", Labels(view));
        }

        /// <summary>Steel reaching the cage bottom leaves the shaft dimension in place, including the default cover.</summary>
        [Theory]
        [InlineData(100.0)]
        [InlineData(null)]
        public void The_shaft_keeps_its_cover_when_the_steel_reaches_the_cage_bottom(double? below)
        {
            Viewport view = Toe(PileBottomTests.Type(new[] { below }));
            Assert.Equal(new[] { "100", "150", "75" }, Lengths(view));
            Assert.Equal(new[] { -9, -9.1 }, Ends(view, "100"));
        }

        /// <summary>A single distance to the toe would hide the different shaft lengths.</summary>
        [Fact]
        public void A_range_keeps_both_lengths_even_with_one_toe_close_to_the_cage()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 50, 100 }));
            Assert.Equal(new[] { "150", "50 TO 100", "75" }, Lengths(view));
            Assert.Equal(new[] { -9, -9.1 }, Ends(view, "50 TO 100"));
        }

        /// <summary>
        /// The spiral's end gives the distance where the pile has no rings. Zones typed short of the cage give theirs, but not
        /// beside a broken shaft, nor from steel that ends above the detail.
        /// </summary>
        [Theory]
        [InlineData(false, 9000, 0, "150", "75", "75")]
        [InlineData(true, 8700, 100, "150", "400", "75")]
        [InlineData(true, 8700, 4000, "150", "75", "UNREINFORCED 4000")]
        [InlineData(true, 6000, 100, "100", "75")]
        public void The_distance_is_from_the_lowest_ring_or_turn_in_the_detail(bool rings, double steel, double below, params string[] lengths)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, steel, 12, 150) },
                rings ? new[] { new RingZoneRow(0, "P1", 0, steel, 20, 2000) } : Array.Empty<RingZoneRow>(),
                new[] { new PileRow(0, "P-0", "P1", 1000, 2000, -2, -11 - below / 1000) }, null);
            Assert.Equal(lengths, Lengths(Toe(PileSchedule.Build(project).Types.Single())));
        }

        /// <summary>The broken shaft keeps its unreinforced length on the right.</summary>
        [Fact]
        public void A_broken_shaft_keeps_its_own_length()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 4000 }));
            Assert.Equal(new[] { "150", "75", "UNREINFORCED 4000" }, Lengths(view));
        }

        [Theory]
        [InlineData(300.0, 300 / 15.0, "300", "TOE \u221211.300")]
        [InlineData(499.0, 499 / 15.0, "499", "TOE \u221211.499")]
        [InlineData(50.0, 50 / 15.0, "75", "TOE \u221211.050")]
        [InlineData(null, 100 / 15.0, "100", null)] // its levels not known: the bottom cover, and no level of the toe
        [InlineData(0.0, 0, "75", null)]
        [InlineData(-500.0, 0, null, null)]
        public void AShortShaft_IsDrawnAtItsOwnLength(double? below, double paper, string length, string toe)
        {
            Viewport view = Toe(PileBottomTests.Type(new[] { below }));
            Point2[] pile = Assert.Single(Concrete(view));
            Assert.Equal(paper, PaperY(view, 9000) - pile.Min(p => p.Y), 6);
            Assert.Equal(new[] { length, "150", "75" }.Where(t => t != null).OrderBy(t => t, StringComparer.Ordinal), Lengths(view));
            Assert.Equal(toe, Labels(view).SingleOrDefault(t => t.StartsWith("TOE", StringComparison.Ordinal)));
        }

        [Fact]
        public void ALongShaft_IsBroken_AndRangesRunFromTheHighestToe()
        {
            // How low each piece of the concrete goes, m.
            double[] view(Viewport v) => v.Scene.Layers.Single(l => l.Id == "toe.concrete").Primitives.OfType<Polygon>().Select(p => p.Outer.Min(q => q.Y)).ToArray();
            Viewport one = Toe(PileBottomTests.Type(new double?[] { 4000 })), range = Toe(PileBottomTests.Type(new double?[] { 4000, 5500 }));
            Assert.Equal(2, Concrete(one).Length);
            // From the cage's bottom to the toe, the break under the cage.
            Assert.Equal(new[] { -9, Math.Round(view(one).Min(), 6) }, Ends(one, "UNREINFORCED 4000"));
            Assert.All(view(one), y => Assert.True(y < -9));
            Assert.Contains("TOE \u221215.000", Labels(one));
            Assert.Contains("UNREINFORCED 4000 TO 5500", Lengths(range));
            Assert.Contains("TOE \u221215.000\nTO \u221216.500", Labels(range));
            Assert.Contains("100 TO 480", Lengths(Toe(PileBottomTests.Type(new double?[] { 100, 480 }))));
            // Different cut-offs have no one level of the cage's bottom.
            string[] apart = Labels(Toe(PileBottomTests.Type(new double?[] { 100, 100 }, cutOffs: new[] { -2.0, -3.0 })));
            Assert.DoesNotContain(apart, t => t.StartsWith("CAGE BOTTOM", StringComparison.Ordinal));
            Assert.Contains("TOE \u221211.100\nTO \u221212.100", apart);
        }

        [Fact]
        public void ABarThatStopsInsideTheDetail_EndsWhereTheCoreEndsIt_AndIsNamed()
        {
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }, runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 8500, 24, 25), new LongitudinalZoneRow(1, "P1", 8500, 9000, 12, 25) }));
            // Twelve of the 24 bars stop at the change, half a metre over the cage's bottom.
            double[] feet = view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.Cast<Polyline>().Select(p => Math.Round(p.Points.Min(q => q.Y), 6)).Distinct().OrderBy(y => y).ToArray();
            Assert.Equal(new[] { -9, -8.5 }, feet);
            Assert.Equal(2, Labels(view).Count(t => t.Contains("12 H25")));
            // Over the change they stand as the section there places 24, those that stop and those that go on in turn round the cage.
            double[] Across(double foot) => view.Scene.Layers.Single(l => l.Id == "toe.bar.25").Primitives.Cast<Polyline>()
                .Where(p => Math.Abs(p.Points.Min(q => q.Y) - foot) < 1e-6).Select(p => p.Points[0].X / (0.525 - 0.0245)).Select(x => Math.Round(x, 1)).Distinct().OrderBy(x => x).ToArray();
            Assert.Equal(Enumerable.Range(0, 24).Where(k => k % 2 == 0).Select(k => Math.Round(Math.Sin(k * Math.PI / 12), 1)).Select(x => x + 0.0).Distinct().OrderBy(x => x), Across(-9));
            Assert.Equal(Enumerable.Range(0, 24).Where(k => k % 2 == 1).Select(k => Math.Round(Math.Sin(k * Math.PI / 12), 1)).Distinct().OrderBy(x => x), Across(-8.5));
        }

        [Fact]
        public void ABarOfTheLastZone_IsDrawnAndNamed_ThoughTheLargerOneOverItReachesTheBottomToo()
        {
            // The 25 mm bars run one lap, 60 x 25 = 1,500 mm, past the change at 8,000: to the cage's bottom, beside the 20 mm bars.
            Viewport view = Toe(PileBottomTests.Type(new double?[] { 100 }, runs: new[] { new LongitudinalZoneRow(0, "P1", 0, 8000, 12, 25), new LongitudinalZoneRow(1, "P1", 8000, 9000, 12, 20) }));
            foreach (string size in new[] { "20", "25" })
            {
                Assert.Contains(Labels(view), t => t.Contains("12 H" + size));
                Assert.Equal(-9, Lowest(view, "toe.bar." + size), 6);
            }
        }

        [Fact]
        public void ThePitch_IsTheLowestSpiralZones()
        {
            var project = new PileProject(new PilePreferences(12000, 60, 60, 30, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1200, 75, 9000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 8000, 12, 100), new SpiralZoneRow(1, "P1", 8000, 9000, 12, 200) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) }, new[] { new PileRow(0, "A1", "P1", 0, 0, -2.0, -11.1) });
            Assert.Contains("200", Lengths(Toe(PileSchedule.Build(project).Types.Single())));
        }

        public static IEnumerable<object[]> Sizes() => new[] { 700.0, 900, 1200, 1500, 1750, 1900, 2000, 2150, 2200, 2500, 2700 }.Select(d => new object[] { d });

        [Theory]
        [MemberData(nameof(Sizes))]
        public void TheToe_IsNeverSmallerThanTheElevation_AndItsWordsMeetNothing(double diameter)
        {
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            foreach ((double?[] below, LongitudinalZoneRow[] runs, double[] cutOffs) in new[] { new double?[] { 100 }, new double?[] { 100, 150 }, new double?[] { 100, 220 }, new double?[] { 100, 300 }, new double?[] { 100, 480 },
                                                 new double?[] { 4000 }, new double?[] { 4000, 5500 }, new double?[] { null } }
                         .SelectMany(b => new[] { (b, (LongitudinalZoneRow[])null, (double[])null), (b, Runs(), null), (b, null, new[] { -2.0, -3.0 }.Take(b.Length).ToArray()) }))
            {
                if (runs != null && diameter > 2200) continue;      // sheet 2 has no room for the three sections of so wide a pile
                PileTypeSchedule type = PileBottomTests.Type(below, diameter, cutOffs: cutOffs, runs: runs);
                Viewport view = Toe(type);
                Assert.Contains("DETAIL: PILE TOE   SCALE 1:" + view.Transform.Ratio, Labels(view));
                Assert.True(view.Transform.Ratio <= RebarXSheet2.ElevationRatioOf(SheetSize.A1, type) + 1e-9, "1:" + view.Transform.Ratio + " is smaller than the elevation, 1:" + RebarXSheet2.ElevationRatioOf(SheetSize.A1, type));
                (string Text, double X0, double X1, double Y0, double Y1)[] texts = All(view).Select(p =>
                {
                    var d = p as Dimension;
                    return p as Label ?? (d == null ? null : new Label(d.Entity, d.TextAt.Value, d.Text, 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, d.Role));
                }).Where(l => l != null).Select(l =>
                {
                    Bounds b = RebarXSheet2Tests.OnPaper(view, l, font);
                    double foot = b.MinY + Label.DescentPerEm * l.Em;
                    return (l.Text, b.MinX, b.MaxX, foot, b.MaxY - (Label.AscentPerEm - Label.CapHeightPerEm) * l.Em);
                }).ToArray();
                Point2[][] pile = Concrete(view);
                // The levels' lines, and the lines down beside the pile of its lengths: no text is struck through by one.
                double face = diameter / 2000;
                var lines = All(view).OfType<Polyline>().Where(l => l.Points.Count == 2 && l.Points.All(p => p.X > face - 1e-9) && Math.Abs(l.Points[0].X - face) < 1e-9 && l.Points[0].Y == l.Points[1].Y)
                                     .Select(l => (A: view.Transform.ToPaper(l.Points[0]), B: view.Transform.ToPaper(l.Points[1])))
                                     .Concat(All(view).OfType<Dimension>().Where(d => d.Offset != 0).Select(d => (A: view.Transform.ToPaper(new Point2(d.From.X + d.Offset, d.To.Y)), B: view.Transform.ToPaper(new Point2(d.From.X + d.Offset, d.From.Y))))).ToArray();
                double left = pile.SelectMany(p => p).Min(p => p.X), right = pile.SelectMany(p => p).Max(p => p.X);
                for (int i = 0; i < texts.Length; i++)
                {
                    var a = texts[i];
                    Assert.True(a.X0 >= view.Paper.MinX - 0.01 && a.X1 <= view.Paper.MaxX + 0.01 && a.Y0 >= view.Paper.MinY - 0.01 && a.Y1 <= view.Paper.MaxY + 0.01, a.Text + " passes the detail's box.");
                    if (!a.Text.StartsWith("DETAIL", StringComparison.Ordinal)) Assert.True(a.X1 < left || a.X0 > right, a.Text + " stands on the pile.");
                    Assert.All(lines, l => Assert.False(a.X0 < Math.Max(l.A.X, l.B.X) && Math.Min(l.A.X, l.B.X) < a.X1 && a.Y0 < Math.Max(l.A.Y, l.B.Y) && Math.Min(l.A.Y, l.B.Y) < a.Y1,
                                                        "A line runs through " + a.Text + " at " + diameter + " with " + string.Join(",", below) + " below."));
                    for (int k = i + 1; k < texts.Length; k++)
                        Assert.False(a.X0 < texts[k].X1 && texts[k].X0 < a.X1 && a.Y0 < texts[k].Y1 && texts[k].Y0 < a.Y1, a.Text + " meets " + texts[k].Text + " at " + diameter);
                }
            }
        }

        [Fact]
        public void TheToe_SharesTheHeadScale_WhereTheMainBarsLeaveItNoFreeRoom()
        {
            var sheet = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { 100 }, 2000, runs: new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 2500, 24, 32), new LongitudinalZoneRow(1, "P1", 2500, 3000, 24, 25), new LongitudinalZoneRow(2, "P1", 3000, 3500, 20, 25),
                new LongitudinalZoneRow(3, "P1", 3500, 6000, 16, 25), new LongitudinalZoneRow(4, "P1", 6000, 9000, 12, 25),
            }));
            Viewport view = sheet.Find(RebarXSheet2.ToeDetailSlot);
            Assert.Equal(156.911632, view.Paper.Width, 6);
            Assert.Equal(20, view.Transform.Ratio);
            Assert.Equal(sheet.Find(RebarXSheet2.HeadDetailSlot).Transform.Ratio, view.Transform.Ratio);
            Assert.Contains("CAGE BOTTOM\n\u221211.000", Labels(view));
        }

        [Theory]
        [InlineData(700.0)]
        [InlineData(1200.0)]
        [InlineData(2500.0)]
        public void TheElevation_BoxesWhatTheDetailDraws_AndNamesIt(double diameter)
        {
            foreach (double below in new[] { 100.0, 4000 })
            {
                Viewport elevation = PileBottomTests.Sheet(PileBottomTests.Type(new double?[] { below }, diameter)).Find(RebarXSheet2.ElevationId),
                         toe = Toe(PileBottomTests.Type(new double?[] { below }, diameter));
                Layer layer = elevation.Scene.Layers.Single(l => l.Id == "detail-box.toe");
                Polyline box = layer.Primitives.OfType<Polyline>().Single(p => p.Closed);
                Assert.Equal("DETAIL: PILE TOE", Assert.Single(layer.Primitives.OfType<Label>()).Text);
                // The box starts at the depth the detail's break stands at, and goes round the pile and its toe.
                Assert.Equal(Concrete(toe).SelectMany(p => p).Max(p => p.Y), toe.Transform.ToPaper(new Point2(0, box.Points.Max(p => p.Y))).Y, 6);
                Point2[] pile = elevation.Scene.Layers.Single(l => l.Id == "concrete").Primitives.OfType<Polygon>().SelectMany(p => p.Outer).ToArray();
                Assert.True(box.Points.Min(p => p.Y) < pile.Min(p => p.Y) && box.Points.Min(p => p.X) < -diameter / 2000 && box.Points.Max(p => p.X) > diameter / 2000);
            }
        }
    }
}
