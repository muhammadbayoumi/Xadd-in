using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using mbi.platform;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Platform.Tests.Drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// A pile type's cross-section as a scene (plan #310, part R2d), and the bar roles. Every schedule is built through the
    /// core's public API, so each size and place checked here is the core's computation.
    /// </summary>
    public class SectionSceneTests
    {
        private const string Bar1 = "drawing.bar.1";
        private const string Bar2 = "drawing.bar.2";
        private const string Bar4 = "drawing.bar.4";

        [Fact]
        public void A_section_draws_the_pile_spiral_ring_and_bars_from_the_core()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Uniform();
            Scene scene = SectionScene.Draw(type, At(cuts, 0, "A", 6000), "v1");

            Assert.Single(cuts);
            Assert.Equal(1, scene.VerticalExaggeration);
            Assert.Equal("v1", scene.Version);
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2));

            Layer concrete = Layer(scene, "concrete");
            Assert.Equal(2, concrete.Primitives.Count);
            AssertDisc(Assert.IsType<Polygon>(concrete.Primitives[0]), 0.5, "type", "P1");
            AssertCircle((Arc)concrete.Primitives[1], 0.5, PileRoles.Concrete, 1, "type", "P1");

            AssertCircle(Circle(scene, "spiral"), (850 - 10) / 2000.0, PileRoles.Spiral, 1.4, "bar", "P1-02");
            AssertCircle(Circle(scene, "ring"), 774 / 2000.0, PileRoles.Ring, 1.6, "bar", "P1-04");

            // Sixteen bars of T20, the first at the top and then clockwise.
            Marker[] bars = Dots(scene, "bar.1");
            Assert.Equal(16, bars.Length);
            for (int k = 0; k < bars.Length; k++)
            {
                (double x, double y) = Place(k, bars.Length, 0.405, 0);
                AssertDot(bars[k], x, y, 0.02, Bar1, "bar", "P1-01");
            }

            AssertDot(bars[0], 0, 0.405, 0.02, Bar1, "bar", "P1-01");
            AssertDot(bars[4], 0.405, 0, 0.02, Bar1, "bar", "P1-01");
            AssertDot(bars[8], 0, -0.405, 0.02, Bar1, "bar", "P1-01");
            AssertDot(bars[12], -0.405, 0, 0.02, Bar1, "bar", "P1-01");
        }

        private static PileSchedule RisingCount(double spiralChange = 0, AddedBarsStart start = AddedBarsStart.OneLapAbove,
                                               double minimum = 100, bool show = true)
        {
            var project = new PileProject(
                new PilePreferences(12000, 60, 60, 40, minimum, addedBarsStart: start, projection: 40, showLapSections: show, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 10, 32), new LongitudinalZoneRow(1, "P1", 10000, 18000, 14, 32) },
                spiralChange > 0 ? new[] { new SpiralZoneRow(0, "P1", 0, spiralChange, 16, 150),
                                           new SpiralZoneRow(1, "P1", spiralChange, 18000, 16, 125) }
                                 : new[] { new SpiralZoneRow(0, "P1", 0, 18000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) }, Array.Empty<PileRow>());
            return PileSchedule.Build(project);
        }

        private static double[] MeasuredGaps(Marker[] bars)
        {
            var ordered = bars.OrderBy(m => Math.Atan2(m.Point.Y, m.Point.X)).ToArray();
            return ordered.Zip(ordered.Skip(1).Concat(ordered.Take(1)), (a, b) =>
                1000 * (Math.Sqrt(Math.Pow(a.Point.X - b.Point.X, 2) + Math.Pow(a.Point.Y - b.Point.Y, 2)) - (a.Size + b.Size) / 2)).ToArray();
        }

        [Fact]
        public void Lap_detail_shows_the_tightest_stretch_after_the_four_singles_start_without_a_short_bar()
        {
            var schedule = RisingCount(start: AddedBarsStart.AtZoneTop);
            var type = Assert.Single(schedule.Types);
            Assert.All(type.Lines.Skip(10), line =>
            {
                var bar = Assert.Single(line.Bars);
                Assert.Equal(10000, bar.From);
                Assert.Equal(18000, bar.To);
            });
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(3, cuts.Count);
            At(cuts, 0, "A", 5000);
            var lap = At(cuts, 1, "B", 10360);
            At(cuts, 2, "C", 14000);
            var drawn = SectionScene.OnSheet(type, lap, 10, "v1");
            var dots = Dots(drawn, "bar.1");
            Assert.Equal(24, dots.Length);
            var gaps = MeasuredGaps(dots);
            Assert.Equal(10, gaps.Count(g => Math.Abs(g) < 1e-6));
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(gaps.Where(g => g > 1e-6).Min(), double.Parse(warning.Data["clear"], System.Globalization.CultureInfo.InvariantCulture), 6);
            Assert.Contains(drawn.Layers.Single(l => l.Id == "title").Primitives.OfType<Label>(), l => l.Text.Contains("AT LAP"));
        }

        [Fact]
        public void Lap_detail_does_not_duplicate_a_cut_in_a_zone_wholly_inside_the_lap()
        {
            var type = RisingCount(10720).Types.Single();
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(3, cuts.Count);
            Assert.True(Assert.Single(cuts, c => c.At > 8800 && c.At < 10720).AtLap);
            Assert.True(Assert.Single(PileSections.CutsOf(RisingCount(10720, show: false).Types.Single()),
                c => c.At > 8800 && c.At < 10720).AtLap);
        }

        [Fact]
        public void A_bundle_inheriting_uneven_places_checks_the_gap_drawn_between_pairs()
        {
            var schedule = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 40, 100, projection: 40),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 10000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 3000, 10, 32), new LongitudinalZoneRow(1, "P1", 3000, 6000, 14, 32),
                        new LongitudinalZoneRow(2, "P1", 6000, 10000, 28, 32, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 10000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 10000, 20, 2000) }, Array.Empty<PileRow>()));
            var type = schedule.Types.Single();
            var cut = PileSections.CutsOf(type).Last();
            var gaps = MeasuredGaps(Dots(SectionScene.Draw(type, cut, "v1"), "bar.1"));
            Assert.Equal(14, gaps.Count(g => Math.Abs(g) < 1e-6));
            double gap = gaps.Where(g => g > 1e-6).Min();
            Assert.Equal(82.7, gap, 1);
            Assert.Equal(gap, type.Zones[2].ClearSpacing.Value, 6);
            Assert.Contains(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data["from"] == "6000");
        }

        private static PileTypeSchedule RiseThenFall(double stop)
        {
            return PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 60, 40, 100, projection: 40, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 10, 32), new LongitudinalZoneRow(1, "P1", 10000, stop, 14, 32),
                        new LongitudinalZoneRow(2, "P1", stop, 18000, 10, 32) },
                new[] { new SpiralZoneRow(0, "P1", 0, 18000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) }, Array.Empty<PileRow>())).Types.Single();
        }

        [Fact]
        public void Stopping_added_lines_later_keeps_the_earlier_lap_pairs_in_place()
        {
            var type = RiseThenFall(14000);
            var cut = Assert.Single(PileSections.CutsOf(type), c => c.AtLap);
            var bars = Dots(SectionScene.Draw(type, cut, "v1"), "bar.1");
            Assert.Equal(67.3, MeasuredGaps(bars).Where(g => g > 1e-6).Min(), 1);
            // The detail collapses stock laps on a single run. Compare the four added lines
            // with their positions at the same depth when they continue to the toe.
            var control = RisingCount(start: AddedBarsStart.AtZoneTop).Types.Single();
            double[] Added(PileTypeSchedule pile) => DetailParts.BarsAt(pile, cut.At)
                .Where(b => b.Bar.From == 10000).Select(b => b.X).OrderBy(x => x).ToArray();
            Assert.Equal(4, Added(control).Length);
            Assert.Equal(Added(control), Added(type));
        }

        [Fact]
        public void Toe_bars_that_reach_the_bottom_keep_their_section_coordinates()
        {
            var type = RiseThenFall(17600);
            var bottom = Dots(SectionScene.Draw(type, PileSections.CutsOf(type).Last(), "v1"), "bar.1");
            Scene toe = ToeDetailScene.Draw(type, ToeDetailScene.PlanOf(type, 200, 125), "v1");
            var bars = Layer(toe, "toe.bar.32").Primitives.OfType<Polyline>().Where(p => p.Points.Last().Y == -18);
            Assert.Equal(bottom.Select(b => Math.Round(b.Point.X, 6)).Distinct().OrderBy(x => x),
                         bars.Select(b => Math.Round(b.Points.Last().X, 6)).Distinct().OrderBy(x => x));
        }

        [Fact]
        public void Close_lap_and_ordinary_letters_stay_legible_on_the_right_of_the_elevation()
        {
            var type = PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 60, 40, 100, projection: 40, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 1000, 100, 18000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10710, 10, 32), new LongitudinalZoneRow(1, "P1", 10710, 18000, 14, 32) },
                new[] { new SpiralZoneRow(0, "P1", 0, 10800, 16, 150), new SpiralZoneRow(1, "P1", 10800, 18000, 16, 125) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) }, Array.Empty<PileRow>())).Types.Single();
            double ratio = RebarXSheet2.ElevationRatioOf(type), up = RebarXSheet2.ElevationExaggeration(type);
            Scene scene = ElevationScene.Draw(type, "v1", up, null, ratio);
            var letters = Layer(scene, "annotation").Primitives.OfType<Label>().Where(l => l.Text == "B" || l.Text == "C").ToList();
            // The left has neither: 40 mm apart, they do not both fit over their marks (#1910).
            Assert.Equal(new[] { "B", "C" }, letters.Select(l => l.Text).OrderBy(t => t, StringComparer.Ordinal));
            Assert.All(letters, l => Assert.True(l.Anchor.X > 0));
            Assert.True((letters.Max(t => t.Anchor.Y) - letters.Min(t => t.Anchor.Y)) * 1000 * up / ratio >= 3.5);
            foreach (double level in new[] { 10710d, 10800d })
                Assert.All(letters, l => Assert.True(Math.Abs(l.Anchor.Y * 1000 + level) * up / ratio >= 3.5));
            Assert.Equal(new[] { 10715d, 10755d }, PileSections.CutsOf(type).Skip(1).Take(2).Select(c => c.At));
        }

        [Fact]
        public void A_forced_cut_before_added_bars_does_not_hide_the_tightest_lap_detail()
        {
            var type = RisingCount(9000, AddedBarsStart.AtZoneTop).Types.Single();
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(new[] { 4500d, 9500d, 10360d, 14000d }, cuts.Select(c => c.At));
            var forced = At(cuts, 1, "B", 9500);
            var detail = At(cuts, 2, "C", 10360);
            Assert.True(forced.AtLap && detail.AtLap);
            Assert.Equal(20, Dots(SectionScene.Draw(type, forced, "v1"), "bar.1").Length);
            var markers = Dots(SectionScene.Draw(type, detail, "v1"), "bar.1");
            Assert.Equal(24, markers.Length);
            Assert.Equal(67.3, MeasuredGaps(markers).Where(g => g > 1e-6).Min(), 1);
        }

        [Theory]
        [InlineData(AddedBarsStart.AtZoneTop, 40, true)]
        [InlineData(AddedBarsStart.OneLapAbove, 40, false)]
        [InlineData(AddedBarsStart.OneLapAbove, 100, true)]
        public void Lap_detail_needs_a_change_in_places_or_a_spacing_warning(AddedBarsStart start, double minimum, bool detail)
        {
            var type = RisingCount(0, start, minimum).Types.Single();
            var cuts = PileSections.CutsOf(type);
            Assert.Equal(detail ? 3 : 2, cuts.Count);
            Assert.Equal(detail, cuts.Any(c => c.AtLap));
            if (detail)
            {
                double at = start == AddedBarsStart.AtZoneTop ? 10360 : 9760;
                Assert.Equal(at, Assert.Single(cuts, c => c.AtLap).At);
                var elevation = ElevationScene.Draw(type, "v1");
                var lines = Layer(elevation, "section-cut").Primitives.OfType<Polyline>();
                Assert.Equal(2, lines.Count(p => p.Points.All(v => Math.Abs(v.Y + at / 1000) < 1e-8)));
            }
        }

        [Fact]
        public void A_section_inside_the_lap_matches_the_smallest_measured_gap_between_pairs()
        {
            var schedule = RisingCount(10720);
            var type = schedule.Types.Single();
            var cut = Assert.Single(PileSections.CutsOf(type), c => c.At == 10360);
            var markers = Dots(SectionScene.Draw(type, cut, "v1"), "bar.1");
            Assert.Equal(28, markers.Length);
            double[] gaps = MeasuredGaps(markers);
            Assert.Equal(14, gaps.Count(g => Math.Abs(g) < 1e-6));
            Issue warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing && i.Data.ContainsKey("lap"));
            Assert.Equal(gaps.Where(g => g > 1e-6).Min(), double.Parse(warning.Data["clear"], System.Globalization.CultureInfo.InvariantCulture), 6);
        }

        [Fact]
        public void Added_bars_keep_the_original_coordinates_and_the_drawn_clearance_matches_S01()
        {
            var type = RisingCount().Types.Single();
            var cuts = Cuts(type);
            Marker[] upper = Dots(SectionScene.Draw(type, At(cuts, 0, "A", 5000), "v1"), "bar.1");
            Marker[] lower = Dots(SectionScene.Draw(type, At(cuts, 1, "B", 14000), "v1"), "bar.1");
            Assert.Equal(10, upper.Length);
            Assert.Equal(14, lower.Length);
            foreach (Marker original in upper)
                Assert.Contains(lower, m => Math.Abs(m.Point.X - original.Point.X) < 1e-8 && Math.Abs(m.Point.Y - original.Point.Y) < 1e-8);
            // The four additions bisect separate gaps, alternately two and three spaces apart.
            var angles = lower.Select(m => (Math.Atan2(m.Point.X, m.Point.Y) * 180 / Math.PI + 360) % 360);
            Assert.Equal(new[] { 18, 90, 198, 270 }, angles.Select(a => (int)Math.Round(a)).Where(a => a % 36 != 0).OrderBy(a => a));
            var gaps = MeasuredGaps(lower);
            Assert.Equal(8, gaps.Count(g => Math.Round(g, 1) == 83.1));
            Assert.Equal(6, gaps.Count(g => Math.Round(g, 1) == 195.4));
            Assert.Equal(type.Zones[1].ClearSpacing.Value, gaps.Min(), 6);
        }

        [Theory]
        [InlineData(Example.AnyCage, 4)]
        [InlineData(double.NaN, 6)]
        public void A_short_zone_keeps_the_third_bar_in_the_section_and_its_label(double limit, int barsAtEachPlace)
        {
            // #1716. Change the spiral pitch to take a section halfway through the short zone.
            var project = new PileProject(
                new PilePreferences(12000, 50, 60, 40, 100, addedBarsStart: AddedBarsStart.OneLapAbove,
                                    bundleLapStagger: BundleLapStagger.OneLap, maxLiftedCageLength: limit),
                new[] { new PileTypeRow(0, "P1", 1600, 100, 23700, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 10200, 39, 32, 3), new LongitudinalZoneRow(1, "P1", 10200, 11500, 26, 32, 2),
                        new LongitudinalZoneRow(2, "P1", 11500, 23700, 39, 32, 3) },
                new[] { new SpiralZoneRow(0, "P1", 0, 10200, 12, 150), new SpiralZoneRow(1, "P1", 10200, 11500, 12, 100),
                        new SpiralZoneRow(2, "P1", 11500, 23700, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 23700, 20, 2000) }, Array.Empty<PileRow>());
            var type = PileSchedule.Build(project).Types.Single();
            var scene = SectionScene.Draw(type, At(Cuts(type), 1, "B", 10850), "v1");
            // One stock lap in a single cage, or all three bars lapping at the joint, 10,400-12,000.
            Assert.Equal(13 * barsAtEachPlace, Dots(scene, "bar.1").Length);
            var label = scene.Layers.Single(l => l.Id == "bar.bundles").Primitives.OfType<Label>().Single();
            Assert.Equal("13\u00D73H32", label.Text);
        }

        /// <summary>At the first joint each cage keeps its pair, in the elevation's order from outside in.</summary>
        [Fact]
        public void Bundled_cages_meet_in_the_same_order_in_section_and_elevation()
        {
            var type = ElevationSceneTests.PairedPile(fewer: true, change: 18000);       // the bars that stop are shorter, so the lower pair has two marks (#1459)
            var cut = PileSections.CutsOf(type).First(c => c.AtLap);
            var dots = Dots(SectionScene.Draw(type, cut, "v1"), "bar.1");
            var lines = ElevationScene.Draw(type, "v1").Layers.Single(l => l.Id == "bar.1").Primitives.Cast<Polyline>();
            var order = lines.Where(l => l.Points[0].X > 0 && -1000 * l.Points[0].Y <= cut.At && cut.At <= -1000 * l.Points[1].Y)
                .OrderByDescending(l => l.Points[0].X).Select(l => l.Entity.Key).ToArray();
            Assert.Equal(new[] { "P1-01", "P1-01", "P1-03", "P1-01" }, order);
            Assert.Equal(52, dots.Length);
            for (int i = 0; i < dots.Length; i += order.Length)
                Assert.Equal(order, dots.Skip(i).Take(order.Length).Select(d => d.Entity.Key));
        }

        /// <summary>Within a single cage the section keeps each line's original stock order.</summary>
        [Fact]
        public void A_lap_inside_one_cage_preserves_line_order()
        {
            var (type, cuts) = StockLap();
            Assert.Single(type.Cages);
            var dots = Dots(SectionScene.Draw(type, cuts.Last(), "v1"), "bar.1");
            Assert.Equal(type.Lines.SelectMany(l => l.Bars).Select(b => b.Mark), dots.Select(d => d.Entity.Key));
        }

        /// <summary>
        /// What a section says in its middle, in the row under it and beside it, as #2278 asks of cases 19, 16 and 21 in docs/rebarx/cases: in 19
        /// no main bar reaches C, and in 16 and 21 both bars of every pair lap level where A (and C in 21) is cut, four at each place. Beside
        /// it the words are in mark order.
        /// </summary>
        [Theory]
        [InlineData(19, "A", null, false, "(01) \u00B7 12 H25|(03) \u00B7 H12 @150|(05) \u00B7 H20", 12)]
        [InlineData(19, "B", null, false, "(02) \u00B7 12 H20|(03) \u00B7 H12 @150|(06) \u00B7 H20", 12)]
        [InlineData(19, "C", "NO MAIN BARS", false, "(03) \u00B7 H12 @150|(06) \u00B7 H20", 0)]
        [InlineData(16, "A", "13\u00D72H32", true, "(01) \u00B7 52 H32|(03) \u00B7 H16 @150|(08) \u00B7 H20", 52)]
        [InlineData(16, "B", "13\u00D72H32", false, "(01) \u00B7 26 H32|(03) \u00B7 H16 @150|(08) \u00B7 H20", 26)]
        [InlineData(16, "C", "13H32", false, "(02) \u00B7 13 H32|(06) \u00B7 H12 @150|(08) \u00B7 H20", 13)]
        [InlineData(21, "A", "13\u00D72H32", true, "(01) \u00B7 52 H32|(04) \u00B7 H16 @150|(09) \u00B7 H20", 52)]
        [InlineData(21, "B", "13\u00D72H32", false, "(01) \u00B7 26 H32|(04) \u00B7 H16 @150|(09) \u00B7 H20", 26)]
        [InlineData(21, "C", "13\u00D72H32", true, "(01) \u00B7 26 H32|(02) \u00B7 26 H32|(04) \u00B7 H16 @150|(09) \u00B7 H20", 52)]
        [InlineData(21, "D", "13\u00D72H25", false, "(03) \u00B7 26 H25|(07) \u00B7 H12 @150|(10) \u00B7 H20", 26)]
        public void A_section_says_when_no_main_bar_reaches_it_and_when_its_cut_is_in_a_lap_of_bundles(int number, string letter, string middle,
                                                                                                      bool atLap, string names, int bars)
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Case(number);
            Scene sheet = SectionScene.OnSheet(type, cuts.Single(c => c.Letter == letter), 10, "v1");

            string count = middle == null ? (letter == "A" ? "12 H25" : "12 H20")
                : middle.Replace("×", " × ").Replace("13H", "13 H");
            Assert.Equal(atLap ? new[] { count, "+ " + count } : new[] { count }, Texts(sheet, "bar.bundles"));
            Assert.Empty(Under(sheet));
            var labels = Texts(sheet, "callouts").Where(n => !n.StartsWith("LAST ", StringComparison.Ordinal))
                .Select(n => n.Split(new[] { "H20 @" }, StringSplitOptions.None).Length == 2 ? n.Substring(0, n.LastIndexOf(" @", StringComparison.Ordinal)) : n);
            Assert.Equal(names.Split('|'), labels.OrderBy(t => t, StringComparer.Ordinal));
            Assert.Equal(bars, MainBars(sheet).Length);
            if (atLap)
            {
                var rows = sheet.Layers.Single(l => l.Id == "bar.bundles").Primitives.OfType<Label>().ToArray();
                Assert.Equal(DetailParts.RowMm * 0.010, rows[0].Anchor.Y - rows[1].Anchor.Y, 8);
                Assert.All(rows, row => Assert.Equal(LabelAlignment.Centre, row.Alignment));
            }
        }

        /// <summary>The absence of main bars is shown in the same place and style as a bundle name.</summary>
        [Fact]
        public void No_main_bars_is_written_where_a_bundles_name_is()
        {
            (PileTypeSchedule p1, _) = Case(19);
            (PileTypeSchedule proof, IReadOnlyList<SectionCut> cuts) = Case(16);
            Label middle = Middle(SectionScene.Draw(p1, PileSections.CutsOf(p1).Last(), "v1"));
            Label name = Middle(SectionScene.Draw(proof, cuts[1], "v1"));

            Assert.Equal(new[] { "NO MAIN BARS", "13\u00D72H32" }, new[] { middle.Text, name.Text });
            Assert.Equal((name.Anchor, name.Size, name.Unit, name.Alignment, name.Role), (middle.Anchor, middle.Size, middle.Unit, middle.Alignment, middle.Role));
        }

        /// <summary>Only the circles present at the cut get names, even when the main bars are blocked.</summary>
        [Theory]
        [InlineData(double.NaN, true, true, true, "spiral|ring")]
        [InlineData(2.0, true, true, true, "spiral|ring")]
        [InlineData(double.NaN, false, true, true, "spiral")]
        [InlineData(double.NaN, true, false, true, "ring")]
        [InlineData(double.NaN, true, true, false, "spiral")]
        public void A_cut_no_main_bar_reaches_names_the_spiral_and_the_ring_it_has(double bundle, bool main, bool spiral, bool ring, string circles)
        {
            // The main bars end a metre over the cage's bottom, in pairs or not, or the type has no zone of them, which leaves it no ring
            // either. With no bar to stand between, each circle's name takes one of 24 places, at half steps of 1/24 of a turn, and the
            // two names stand a row apart.
            PileTypeSchedule type = Short(bundle, main, spiral, ring);
            if (!main) Assert.True(type.IsBlocked(BarRole.Longitudinal));
            SectionCut cut = PileSections.CutsOf(type).Last();
            Assert.Null(cut.Longitudinal);
            Scene sheet = SectionScene.OnSheet(type, cut, 10, "v1");

            Assert.Equal(new[] { "NO MAIN BARS" }, Texts(sheet, "bar.bundles"));
            Assert.Empty(MainBars(sheet));
            string[] drawn = sheet.Layers.Where(l => l.Id == "spiral" || l.Id == "ring").Select(l => l.Id).ToArray();
            Label[] names = Layer(sheet, "callouts").Primitives.OfType<Label>().Where(l => !l.Text.StartsWith("LAST ", StringComparison.Ordinal)).ToArray();
            Assert.Equal(circles.Split('|'), drawn);
            Assert.Equal(drawn.Select(id => Circle(sheet, id).Entity.Key), names.Select(l => l.Entity.Key));
            Assert.Equal(drawn.Select(id => id == "spiral" ? "H12 @150" : "H20 @925"), names.Select(l => l.Text.Substring(7)));
            Assert.All(names, l => Assert.StartsWith("(" + BarLabels.Number(l.Entity.Key) + ") \u00B7 ", l.Text));

            Marker[] dots = Layer(sheet, "callouts").Primitives.OfType<Marker>().ToArray();
            Assert.Equal(names.Length, dots.Length);
            for (int i = 0; i < names.Length; i++)
            {
                Assert.Equal(names[i].Entity, dots[i].Entity);
                Assert.Equal(dots[i].Point.Y, names[i].Anchor.Y);
                Assert.Equal(Circle(sheet, drawn[i]).Radius, Math.Sqrt(dots[i].Point.X * dots[i].Point.X + dots[i].Point.Y * dots[i].Point.Y), 8);
                double turn = Math.Atan2(dots[i].Point.Y, dots[i].Point.X) / (2 * Math.PI);
                Assert.Equal(0.5, turn * 24 - Math.Floor(turn * 24), 6);
            }
            if (names.Length == 2)
                Assert.True(Math.Abs(dots[0].Point.Y - dots[1].Point.Y) >= 1.45 * RebarXSheet2.TextMm * 0.010);
        }

        /// <summary>A complete pair keeps its two different marks on the second row.</summary>
        [Fact]
        public void A_pair_that_is_not_lapped_keeps_its_marks_row_and_says_nothing_of_a_lap()
        {
            PileTypeSchedule type = StaggeredPairs();
            var first = PileSections.CutsOf(type).First();
            var cut = new SectionCut("A", 1000, first.Longitudinal, first.Spiral, first.Ring);
            Assert.Equal(12, Places(type, cut.At).Count);
            Assert.All(Places(type, cut.At), place => Assert.Equal(2, place.Count));      // one pair at each place: no lap

            Scene sheet = SectionScene.OnSheet(type, cut, 10, "v1");
            Assert.Equal(new[] { "12 × 2H25" }, Texts(sheet, "bar.bundles"));
            Assert.Equal(new[] { "(01) + (02)" }, Under(sheet).Select(l => l.Text));
        }

        /// <summary>A lap of single bars has no bundle annotation.</summary>
        [Fact]
        public void A_stock_lap_of_single_bars_counts_both_groups()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = StockLap();
            Scene sheet = SectionScene.OnSheet(type, At(cuts, 1, "B", 11400), 10, "v1");

            Assert.Equal(32, MainBars(sheet).Length);      // two bars of each line, in the lap
            Assert.Equal(new[] { "16 H20", "+ 16 H20" }, Texts(sheet, "bar.bundles"));
            Assert.Empty(Under(sheet));
        }

        /// <summary>The room for a second row depends on the printed scale.</summary>
        [Theory]
        [InlineData(5)]
        [InlineData(10)]
        [InlineData(20)]
        public void A_small_pile_keeps_both_counts_clear_of_the_bars(double ratio)
        {
            // At a coarse scale there is no room for both rows inside the ring.
            PileTypeSchedule type = SmallPile();
            SectionCut cut = Assert.Single(PileSections.CutsOf(type), c => c.AtLap);
            Assert.Equal(5, Places(type, cut.At).Count);
            Assert.All(Places(type, cut.At), place => Assert.Equal(4, place.Count));      // both bars of every pair lap level there

            Scene sheet = SectionScene.OnSheet(type, cut, ratio, "v1");
            Assert.Equal(new[] { "5 × 2H12", "+ 5 × 2H12" }, Texts(sheet, "bar.bundles"));
            var rows = Layer(sheet, "bar.bundles").Primitives.OfType<Label>();
            Assert.All(rows, label => Assert.True(ratio == 5 ? label.Anchor.X == 0 : label.Anchor.X > 0.2));
            Assert.Empty(Under(sheet));
            Assert.Empty(Texts(sheet, "bundle.marks"));
        }

        [Fact]
        public void CustomTransverseLeadersLeaveRoomForBothCountsOnASmallSection()
        {
            var type = SmallPile(new SectionOptions(SectionProfile.Custom, spiralLeader: true, ringLeader: true));
            var cut = PileSections.CutsOf(type).Single(c => c.AtLap);
            var scene = SectionScene.OnSheet(type, cut, 20, "v1");
            var counts = Layer(scene, "bar.bundles").Primitives.OfType<Label>().ToList();
            Assert.Equal(2, counts.Count);
            Assert.NotEmpty(Texts(scene, "callouts"));
            Assert.All(counts, l => Assert.True(l.Anchor.X / .020 - DetailParts.Width(l.Text) / 2 > SectionUnits.NamesRight(type, 20)));
        }

        /// <summary>Existing single-bar sections keep one callout per mark and leaders between bars.</summary>
        [Fact]
        public void A_section_with_its_main_bars_outside_a_lap_of_bundles_keeps_its_texts()
        {
            // Each longitudinal bar belongs to one count row. In Detailed every mark has a leader, and the
            // spiral's and the ring's names each between two main bars, not at the 24 places a section with no bar takes.
            var piles = new[] { Uniform().Type, StockLap().Type, SizeChange().Type, SizeChange(8000).Type, ThreeBars().Type, RisingCount().Types.Single(),
                                RisingCount(10720).Types.Single(), RisingCount(9000, AddedBarsStart.AtZoneTop).Types.Single(), RiseThenFall(14000), RiseThenFall(17600) };
            foreach (PileTypeSchedule type in piles)
                foreach (SectionCut cut in PileSections.CutsOf(type))
                {
                    Scene sheet = SectionScene.OnSheet(type, cut, 10, "v1");
                    Assert.NotEmpty(MainBars(sheet));
                    var counts = Texts(sheet, "bar.bundles");
                    Assert.Equal(MainBars(sheet).Length, counts.Sum(c => int.Parse(c.TrimStart('+', ' ').Split(' ')[0])));
                    Assert.Empty(Under(sheet));
                    var labels = Layer(sheet, "callouts").Primitives.OfType<Label>().Where(l => !l.Text.StartsWith("LAST ", StringComparison.Ordinal))
                        .ToDictionary(l => l.Entity.Key, l => l.Text);
                    Assert.Equal(Drawn(sheet), labels.Keys.OrderBy(k => k, StringComparer.Ordinal));
                    foreach (string mark in labels.Keys)
                    {
                        var bar = type.Bars.Single(b => b.Mark == mark);
                        int count = MainBars(sheet).Count(b => b.Entity.Key == mark);
                        Assert.Equal(BarLabels.Of(new[] { mark }, count == 0 ? (int?)null : count, bar.Bar, type.ShapeReference,
                                                  bar.Role == BarRole.Spiral ? cut.Spiral?.Pitch : null, null), labels[mark].Split(new[] { " @" }, StringSplitOptions.None).Length == 2 && bar.Role == BarRole.Ring ? labels[mark].Split(new[] { " @" }, StringSplitOptions.None)[0] : labels[mark]);
                    }

                    double[] around = MainBars(sheet).Select(b => Math.Atan2(b.Point.Y, b.Point.X) + (b.Point.Y < 0 ? 2 * Math.PI : 0)).OrderBy(a => a).ToArray();
                    double[] between = around.Zip(around.Skip(1).Concat(around.Take(1).Select(a => a + 2 * Math.PI)), (a, b) => (a + b) / 2).ToArray();
                    foreach (string id in new[] { "spiral", "ring" }.Where(id => sheet.Layers.Any(l => l.Id == id)))
                    {
                        Marker dot = Assert.Single(Layer(sheet, "callouts").Primitives.OfType<Marker>(), m => m.Entity == Circle(sheet, id).Entity);
                        double at = Math.Atan2(dot.Point.Y, dot.Point.X);
                        Assert.Contains(between, b => Math.Abs(Math.Sin(b - at)) < 1e-9 && Math.Cos(b - at) > 0);
                    }
                }
        }

        [Fact]
        public void A_cut_through_a_stock_lap_draws_both_bars_of_each_line_touching()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = StockLap();
            Assert.Equal(2, cuts.Count);

            // Above the lap, each line has one bar.
            Scene above = SectionScene.Draw(type, At(cuts, 0, "A", 2400), "v1");
            Marker[] single = Dots(above, "bar.1");
            Assert.Equal(16, single.Length);
            for (int k = 0; k < single.Length; k++)
            {
                (double x, double y) = Place(k, single.Length, 0.405, 0);
                AssertDot(single[k], x, y, 0.02, Bar1, "bar", "P1-01");
            }

            AssertCircle(Circle(above, "spiral"), 0.42, PileRoles.Spiral, 1.4, "bar", "P1-03");

            // In the lap, 11.20 m to 12.00 m, each line has two: P1-01 then P1-02, side by side and touching.
            Scene lap = SectionScene.Draw(type, At(cuts, 1, "B", 11400), "v1");
            AssertLayers(lap, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1),
                ("ring", PileRoles.Ring, 1), ("bar.1", Bar1, 2));
            Marker[] pairs = Dots(lap, "bar.1");
            Assert.Equal(32, pairs.Length);
            double turn = Math.Asin(((0.02 + 0.02) / 4) / 0.405);     // how far each bar lies off its line's place
            for (int k = 0; k < 16; k++)
            {
                (double x, double y) = Place(k, 16, 0.405, turn);
                AssertDot(pairs[2 * k], x, y, 0.02, Bar1, "bar", "P1-01");
                (x, y) = Place(k, 16, 0.405, -turn);
                AssertDot(pairs[2 * k + 1], x, y, 0.02, Bar1, "bar", "P1-02");
            }

            double y0 = Math.Sqrt(Math.Pow(0.405, 2) - Math.Pow(0.01, 2));
            AssertDot(pairs[0], -0.01, y0, 0.02, Bar1, "bar", "P1-01");
            AssertDot(pairs[1], 0.01, y0, 0.02, Bar1, "bar", "P1-02");
            Assert.Equal(0.02, Distance(pairs[0], pairs[1]), 6);      // a bar's size apart: the two touch
            AssertDot(pairs[8], y0, 0.01, 0.02, Bar1, "bar", "P1-01");
            AssertDot(pairs[9], y0, -0.01, 0.02, Bar1, "bar", "P1-02");

            AssertCircle(Circle(lap, "spiral"), 0.42, PileRoles.Spiral, 1.4, "bar", "P1-05");
            AssertCircle(Circle(lap, "ring"), 0.387, PileRoles.Ring, 1.6, "bar", "P1-07");
        }

        [Fact]
        public void A_cut_where_three_bars_of_a_line_overlap_draws_them_touching_and_centred()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = ThreeBars();
            Scene scene = SectionScene.Draw(type, At(cuts, 1, "B", 11750), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));
            Marker[] t25 = Dots(scene, "bar.1");
            Marker[] t20 = Dots(scene, "bar.2");
            Assert.Equal(24, t25.Length);
            Assert.Equal(12, t20.Length);

            // Line 0's three bars, top down, on the circle of the largest, each touching the next, the three centred on the top.
            double r = (830 - 25) / 2000.0;
            double first = 2 * Math.Asin((0.025 + 0.025) / (4 * r));
            double second = 2 * Math.Asin((0.025 + 0.020) / (4 * r));
            (double x0, double y0) = Place(0, 12, r, (first + second) / 2);
            (double x1, double y1) = Place(0, 12, r, (second - first) / 2);
            (double x2, double y2) = Place(0, 12, r, -(first + second) / 2);
            AssertDot(t25[0], x0, y0, 0.025, Bar1, "bar", "P1-01");
            AssertDot(t25[1], x1, y1, 0.025, Bar1, "bar", "P1-02");
            AssertDot(t20[0], x2, y2, 0.02, Bar2, "bar", "P1-03");
            Assert.Equal(0.025, Distance(t25[0], t25[1]), 6);
            Assert.Equal(0.0225, Distance(t25[1], t20[0]), 6);
        }

        [Fact]
        public void Each_bar_size_keeps_its_role_in_every_section()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = SizeChange();
            Assert.Equal(3, cuts.Count);

            // A: the T25 alone, with the rings inside it.
            Scene a = SectionScene.Draw(type, At(cuts, 0, "A", 3000), "v1");
            AssertLayers(a, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2));
            Marker[] t25 = Dots(a, "bar.1");
            Assert.Equal(16, t25.Length);
            for (int k = 0; k < t25.Length; k++)
            {
                (double x, double y) = Place(k, t25.Length, 0.4025, 0);
                AssertDot(t25[k], x, y, 0.025, Bar1, "bar", "P1-01");
            }

            AssertCircle(Circle(a, "ring"), 764 / 2000.0, PileRoles.Ring, 1.6, "bar", "P1-07");

            // B: in the lap, 6.00 m to 7.00 m, the T25 and the T20 each in its own role's layer.
            Scene b = SectionScene.Draw(type, At(cuts, 1, "B", 6800), "v1");
            AssertLayers(b, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));
            Marker[] upper = Dots(b, "bar.1"), lower = Dots(b, "bar.2");
            Assert.Equal(16, upper.Length);
            Assert.Equal(16, lower.Length);
            double turn = Math.Asin(((0.025 + 0.02) / 4) / 0.4025);
            for (int k = 0; k < 16; k++)
            {
                (double x, double y) = Place(k, 16, 0.4025, turn);
                AssertDot(upper[k], x, y, 0.025, Bar1, "bar", "P1-01");
                (x, y) = Place(k, 16, 0.4025, -turn);
                AssertDot(lower[k], x, y, 0.02, Bar2, "bar", "P1-02");
            }

            double y0 = Math.Sqrt(Math.Pow(0.4025, 2) - Math.Pow(0.01125, 2));
            AssertDot(upper[0], -0.01125, y0, 0.025, Bar1, "bar", "P1-01");
            AssertDot(lower[0], 0.01125, y0, 0.02, Bar2, "bar", "P1-02");
            AssertCircle(Circle(b, "ring"), 764 / 2000.0, PileRoles.Ring, 1.6, "bar", "P1-07");

            // C: the T20 alone, so there is no bar.1 layer.
            Scene c = SectionScene.Draw(type, At(cuts, 2, "C", 9800), "v1");
            AssertLayers(c, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.2", Bar2, 2));
            Marker[] t20 = Dots(c, "bar.2");
            Assert.Equal(16, t20.Length);
            for (int k = 0; k < t20.Length; k++)
            {
                (double x, double y) = Place(k, t20.Length, 0.405, 0);
                AssertDot(t20[k], x, y, 0.02, Bar2, "bar", "P1-02");
            }

            AssertCircle(Circle(c, "spiral"), 0.42, PileRoles.Spiral, 1.4, "bar", "P1-05");
            AssertCircle(Circle(c, "ring"), 774 / 2000.0, PileRoles.Ring, 1.6, "bar", "P1-08");
        }

        [Fact]
        public void Sizes_that_grow_downward_take_roles_largest_first_and_lap_on_the_larger_bar()
        {
            // 16T20 over the first 6 m and 16T25 below: each line is P1-01 T20 from 0 to 6.00 m, then P1-02 T25, the larger,
            // which runs on up from 5.00 m (#1558). The spiral changes pitch at 5.20 m, so cut B falls at 5.60 m, in the lap.
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Sectioned(Schedule(Pile,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 20), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 5200, 10, 150), new SpiralZoneRow(1, "P1", 5200, 12000, 10, 100) }, Rings));
            Assert.Equal(Bar1, PileRoles.Bar(type, 25));
            Assert.Equal(Bar2, PileRoles.Bar(type, 20));

            // Both on the circle of the larger bar, the T25: the upper bar, the T20, counter-clockwise of the place.
            Scene scene = SectionScene.Draw(type, At(cuts, 1, "B", 5600), "v1");
            double y = Math.Sqrt(Math.Pow(0.4025, 2) - Math.Pow(0.01125, 2));
            AssertDot(Dots(scene, "bar.2")[0], -0.01125, y, 0.02, Bar2, "bar", "P1-01");
            AssertDot(Dots(scene, "bar.1")[0], 0.01125, y, 0.025, Bar1, "bar", "P1-02");
        }

        [Fact]
        public void Where_two_ring_marks_meet_at_the_cut_the_ring_inside_the_larger_bar_is_drawn()
        {
            // 12T20 over the first 6 m, then 16T25: the T25 lines start one lap above 6 m, at 5.00 m, so the rings
            // inside the T20, P1-07, end at 5.00 m and those inside the T25, P1-08, start there. Cut B falls at 5.00 m.
            PileSchedule schedule = Schedule(Pile,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 12, 20), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4000, 10, 100), new SpiralZoneRow(1, "P1", 4000, 12000, 10, 150) }, Rings);
            Assert.Equal(new[] { "S-01", "S-01", "Z-10", "Z-09" }, Cutting.ButNotices(schedule.Issues).Select(i => i.RuleId));
            PileTypeSchedule largerBelow = Assert.Single(schedule.Types);
            var belowCuts = Cuts(largerBelow);
            AssertCircle(Circle(SectionScene.Draw(largerBelow, At(belowCuts, 1, "B", 5000), "v1"), "ring"), 764 / 2000.0, PileRoles.Ring, 1.6,
                "bar", "P1-08");

            // 16T25 over the first 6 m, then 16T20: the T25 runs to 7.00 m, so the rings inside it, P1-07, end there and those
            // inside the T20, P1-08, start there. Cut B falls at 7.00 m.
            (PileTypeSchedule largerAbove, IReadOnlyList<SectionCut> aboveCuts) = SizeChange(8000);
            AssertCircle(Circle(SectionScene.Draw(largerAbove, At(aboveCuts, 1, "B", 7000), "v1"), "ring"), 764 / 2000.0, PileRoles.Ring, 1.6,
                "bar", "P1-07");
        }

        [Fact]
        public void A_bar_that_starts_or_ends_at_the_cut_is_drawn()
        {
            // The spiral changes pitch at 4.40 m, so cut B falls at 11.20 m, where each line's P1-02 starts.
            (PileTypeSchedule starts, IReadOnlyList<SectionCut> startCuts) = Sectioned(Schedule(new PileTypeRow(0, "P1", 1000, 75, 18000, 2),
                new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 4400, 10, 150), new SpiralZoneRow(1, "P1", 4400, 18000, 10, 100) },
                new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) }, toe: -20.575));
            Marker[] pairs = Dots(SectionScene.Draw(starts, At(startCuts, 1, "B", 11200), "v1"), "bar.1");
            Assert.Equal(32, pairs.Length);
            Assert.Equal(new[] { "P1-01", "P1-02" }, pairs.Take(2).Select(dot => dot.Entity.Key));

            // The spiral changes pitch at 8.00 m, so cut B falls at 7.00 m, where each line's T25, P1-01, ends.
            (PileTypeSchedule ends, IReadOnlyList<SectionCut> endCuts) = SizeChange(8000);
            Scene scene = SectionScene.Draw(ends, At(endCuts, 1, "B", 7000), "v1");
            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.1", Bar1, 2), ("bar.2", Bar2, 2));
            Assert.Equal(16, Dots(scene, "bar.1").Length);
            Assert.Equal(16, Dots(scene, "bar.2").Length);
        }

        [Fact]
        public void A_line_with_no_bar_at_the_cut_takes_no_place()
        {
            // 16T20 over the first 6 m and 12T20 below: four lines stop at 6.80 m, so the cut at 9.00 m crosses twelve.
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Sectioned(Schedule(Pile,
                new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 20), new LongitudinalZoneRow(1, "P1", 6000, 12000, 12, 20) }, Spiral, Rings));
            Assert.Equal(2, cuts.Count);
            Marker[] bars = Dots(SectionScene.Draw(type, At(cuts, 1, "B", 9000), "v1"), "bar.1");

            // Four stops, one in each quadrant. The other twelve do not move to a new uniform circle.
            int[] kept = { 0, 1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14 };
            Assert.Equal(kept.Length, bars.Length);
            for (int k = 0; k < bars.Length; k++)
            {
                (double x, double y) = Place(kept[k], 16, 0.405, 0);
                AssertDot(bars[k], x, y, 0.02, Bar1, "bar", "P1-01");
            }
            var gaps = MeasuredGaps(bars);
            Assert.Equal(8, gaps.Count(g => Math.Abs(g - (810 * Math.Sin(Math.PI / 16) - 20)) < 1e-6));
            Assert.Equal(4, gaps.Count(g => Math.Abs(g - (810 * Math.Sin(Math.PI / 8) - 20)) < 1e-6));
            Assert.Equal(type.Zones[1].ClearSpacing.Value, gaps.Min(), 6);
        }

        [Fact]
        public void A_section_with_no_ring_zone_has_no_ring_layer()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Uniform(rings: new RingZoneRow[0]);

            Scene scene = SectionScene.Draw(type, Assert.Single(cuts), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("bar.1", Bar1, 2));
        }

        [Fact]
        public void A_type_whose_bars_run_into_each_other_is_not_drawn()
        {
            PileSchedule schedule = Schedule(Pile, SixteenT20, Spiral, new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 16) });
            PileTypeSchedule type = Assert.Single(schedule.Types);
            Assert.True(type.BarsCollide);
            Issue v01 = Assert.Single(schedule.Issues, i => i.RuleId != PileRules.RingGapsDiffer);
            Assert.Equal((PileRules.ValueImpossible, IssueSeverity.Error), (v01.RuleId, v01.Severity));
            SectionCut cut = Assert.Single(Cuts(type));

            Assert.Throws<ArgumentException>(() => SectionScene.Draw(type, cut, "v1"));
        }

        [Fact]
        public void A_null_type_or_cut_is_refused()
        {
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Uniform();

            Assert.Throws<ArgumentNullException>(() => SectionScene.Draw(null, cuts[0], "v1"));
            Assert.Throws<ArgumentNullException>(() => SectionScene.Draw(type, null, "v1"));
            Assert.Throws<ArgumentNullException>(() => PileRoles.Bar(null, 20));
        }

        [Fact]
        public void Bar_roles_follow_the_types_sizes_largest_first()
        {
            (PileTypeSchedule type, _) = SizeChange();
            Assert.Equal("drawing.bar.1", PileRoles.Bar(type, 25));
            Assert.Equal("drawing.bar.2", PileRoles.Bar(type, 20));
            Assert.Throws<ArgumentException>(() => PileRoles.Bar(type, 16));

            // Five sizes: one S-01 Warning at the lap of T32 and T28, and no Error; the fifth takes the fourth's role.
            PileSchedule five = Schedule(Pile, FiveZones(), Spiral, Rings);
            Issue s01 = Assert.Single(five.Issues, i => i.RuleId != PileRules.RingGapsDiffer);
            Assert.Equal((PileRules.ClearSpacing, IssueSeverity.Warning), (s01.RuleId, s01.Severity));
            Assert.True(five.IsComplete);
            PileTypeSchedule varying = Assert.Single(five.Types);

            Assert.Equal(new[] { "drawing.bar.1", "drawing.bar.2", "drawing.bar.3", "drawing.bar.4", "drawing.bar.4" },
                new[] { 32, 28, 25, 20, 16 }.Select(size => PileRoles.Bar(varying, size)));
        }

        [Fact]
        public void A_fifth_size_is_drawn_in_the_fourth_role_s_layer()
        {
            // The spiral changes pitch at 10.00 m, so a cut falls in the lap of the fourth size and the fifth, 9.60 m to 10.40 m.
            PileSchedule schedule = Schedule(Pile, FiveZones(),
                                             new[] { new SpiralZoneRow(0, "P1", 0, 10000, 10, 150), new SpiralZoneRow(1, "P1", 10000, 12000, 10, 100) },
                                             Rings);
            Assert.True(schedule.IsComplete);
            PileTypeSchedule type = Assert.Single(schedule.Types);
            IReadOnlyList<SectionCut> cuts = Cuts(type);
            Assert.Equal(6, cuts.Count);

            Scene scene = SectionScene.Draw(type, At(cuts, 4, "E", 9800), "v1");

            AssertLayers(scene, ("concrete", PileRoles.Concrete, 0), ("spiral", PileRoles.Spiral, 1), ("ring", PileRoles.Ring, 1),
                ("bar.4", Bar4, 2));
            Marker[] dots = Dots(scene, "bar.4");
            Assert.Equal(32, dots.Length);
            double turn = Math.Asin(((0.02 + 0.016) / 4) / 0.405);
            for (int k = 0; k < 16; k++)
            {
                (double x, double y) = Place(k, 16, 0.405, turn);
                AssertDot(dots[2 * k], x, y, 0.02, Bar4, "bar", "P1-04");
                (x, y) = Place(k, 16, 0.405, -turn);
                AssertDot(dots[2 * k + 1], x, y, 0.016, Bar4, "bar", "P1-05");
            }
        }

        [Fact]
        public void The_section_fills_its_concrete_as_the_elevation_does()
        {
            // The owner's choice A (#1258): one role and one wash for the concrete in both views, so the section prints the
            // elevation's light grey under its bars and the dark theme washes it the same.
            (PileTypeSchedule type, IReadOnlyList<SectionCut> cuts) = Uniform();
            Layer concrete = Layer(SectionScene.Draw(type, At(cuts, 0, "A", 6000), "v1"), "concrete");
            Polygon disc = Assert.IsType<Polygon>(concrete.Primitives[0]);
            Polygon box = Assert.IsType<Polygon>(Layer(ElevationScene.Draw(type, "v1"), "concrete").Primitives[0]);

            Assert.Equal((box.FillRole, box.Pattern, box.Holes.Count), (disc.FillRole, disc.Pattern, disc.Holes.Count));
            Assert.Equal(PileRoles.Concrete, disc.FillRole);
            Assert.Equal(FillPattern.Solid, disc.Pattern);
            Assert.DoesNotContain(concrete.Primitives, primitive => primitive is Marker);
        }

        [Fact]
        public void The_sections_match_their_pictures()
        {
            AssertPicture("rebarx-section-default", Uniform(), 0, "P1, section A at 6.000 m");
            AssertPicture("rebarx-section-stock-lap", StockLap(), 1, "P1, section B at 11.400 m, through a lap");
            AssertPicture("rebarx-section-size-change", SizeChange(), 1, "P1, section B at 6.800 m, H25 lapping H20");
            AssertPicture("rebarx-section-three-bars", ThreeBars(), 1, "P1, section B at 11.750 m, three bars of each line");
        }

        // ---- The inputs ----------------------------------------------------------------------------------------

        /// <summary>The defaults of the tests: one pile type P1, and one zone of each kind over its 12 m cage.</summary>
        private static readonly PileTypeRow Pile = new PileTypeRow(0, "P1", 1000, 75, 12000, 2);
        private static readonly LongitudinalZoneRow[] SixteenT20 = { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) };
        private static readonly SpiralZoneRow[] Spiral = { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) };
        private static readonly RingZoneRow[] Rings = { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) };

        /// <summary>The defaults: 16T20, T10@150 and T16@2500 over a 12 m cage of a 1000 mm pile.</summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) Uniform(RingZoneRow[] rings = null)
        {
            return Sectioned(Schedule(Pile, SixteenT20, Spiral, rings ?? Rings));
        }

        /// <summary>An 18 m cage of 16T20, cut from 12 m stock: each line is P1-01 from 0 to 12.00 m, then P1-02 from 11.20 m.</summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) StockLap()
        {
            return Sectioned(Schedule(new PileTypeRow(0, "P1", 1000, 75, 18000, 2), new[] { new LongitudinalZoneRow(0, "P1", 0, 18000, 16, 20) },
                                      new[] { new SpiralZoneRow(0, "P1", 0, 4800, 10, 150), new SpiralZoneRow(1, "P1", 4800, 18000, 10, 100) },
                                      new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) }, toe: -20.575));
        }

        /// <summary>
        /// 16T25 over the first 6 m and 16T20 over the last 6 m: each line is P1-01 T25 from 0 to 7.00 m, then P1-02 T20 from
        /// 6.00 m. The spiral is T10@150 down to <paramref name="spiralBreak"/> and T10@100 below it.
        /// </summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) SizeChange(double spiralBreak = 7600)
        {
            return Sectioned(Schedule(Pile,
                                      new[] { new LongitudinalZoneRow(0, "P1", 0, 6000, 16, 25), new LongitudinalZoneRow(1, "P1", 6000, 12000, 16, 20) },
                                      new[] { new SpiralZoneRow(0, "P1", 0, spiralBreak, 10, 150), new SpiralZoneRow(1, "P1", spiralBreak, 12000, 10, 100) },
                                      Rings));
        }

        /// <summary>
        /// An 18 m cage: 12T25 over the first 11.50 m, then 12T20. Each line is P1-01 T25 from 0 to 12.00 m, P1-02 T25 from
        /// 11.00 to 12.50 m, and P1-03 T20 from 11.50 m, so at 11.75 m it has three bars.
        /// </summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) ThreeBars()
        {
            return Sectioned(Schedule(new PileTypeRow(0, "P1", 1000, 75, 18000, 2),
                                      new[] { new LongitudinalZoneRow(0, "P1", 0, 11500, 12, 25), new LongitudinalZoneRow(1, "P1", 11500, 18000, 12, 20) },
                                      new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P1", 12000, 18000, 10, 100) },
                                      new[] { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) }, toe: -20.575));
        }

        /// <summary>Five zones of 16 bars over a 12 m cage, 2.40 m each: T32, T28, T25, T20, then T16.</summary>
        private static LongitudinalZoneRow[] FiveZones()
        {
            return new[]
            {
                new LongitudinalZoneRow(0, "P1", 0, 2400, 16, 32),
                new LongitudinalZoneRow(1, "P1", 2400, 4800, 16, 28),
                new LongitudinalZoneRow(2, "P1", 4800, 7200, 16, 25),
                new LongitudinalZoneRow(3, "P1", 7200, 9600, 16, 20),
                new LongitudinalZoneRow(4, "P1", 9600, 12000, 16, 16),
            };
        }

        /// <summary>
        /// Cases 16, 19 and 21 of docs/rebarx/cases by their zones. 16 and 21 are the proof pile, TP1: 26 H32 in pairs for 20.9 m of a 24.9 m cage
        /// made in three cages, then 13 H32 (16) or 26 H25 in pairs (21). 19 is P1: 12 H25 for 5 m and 12 H20 for 3 m in a 9 m cage, so its
        /// last metre has no main bar.
        /// </summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) Case(int number)
        {
            bool proof = number != 19;
            string mark = proof ? "TP1" : "P1";
            double length = proof ? 24900 : 9000;
            LongitudinalZoneRow[] bars = number == 16 ? new[] { new LongitudinalZoneRow(0, mark, 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, mark, 20900, length, 13, 32) }
                                          : number == 21 ? new[] { new LongitudinalZoneRow(0, mark, 0, 20900, 26, 32, 2), new LongitudinalZoneRow(1, mark, 20900, length, 26, 25, 2) }
                                                         : new[] { new LongitudinalZoneRow(0, mark, 0, 5000, 12, 25), new LongitudinalZoneRow(1, mark, 5000, 8000, 12, 20) };
            var project = new PileProject(
                proof ? new PilePreferences(12000, 43.75, 50, 48, 80, cover: 100, projection: 53.125, embedment: 75, bottomCover: 100, sections: new SectionOptions(SectionProfile.Detailed))
                      : new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, mark, proof ? 1000 : 1200, 100, length, 1) }, bars,
                proof ? new[] { new SpiralZoneRow(0, mark, 0, 20900, 16, 150), new SpiralZoneRow(1, mark, 20900, length, 12, 150) }
                      : new[] { new SpiralZoneRow(0, mark, 0, length, 12, 150) },
                new[] { new RingZoneRow(0, mark, 0, length, 20, 2000) },
                new[] { new PileRow(0, "P-01", mark, 1000, 2000, -2, -2.1 - length / 1000, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", proof ? 2500 : 1500) });
            var type = PileSchedule.Build(project).Types.Single();
            return (type, PileSections.CutsOf(type));
        }

        /// <summary>
        /// A 1200 mm pile of a 9 m cage whose main bars end where their one zone ends, a metre over the bottom (case 19's gap): 12 H25, in pairs
        /// where <paramref name="bundle"/> is given, or no zone of them at all. Its spiral and its ring run to the bottom unless they are left out.
        /// </summary>
        private static PileTypeSchedule Short(double bundle = double.NaN, bool main = true, bool spiral = true, bool ring = true)
        {
            return PileSchedule.Build(new PileProject(new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, sections: new SectionOptions(SectionProfile.Detailed)),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 9000, 1) },
                main ? new[] { new LongitudinalZoneRow(0, "P1", 0, 8000, 12, 25, bundle) } : Array.Empty<LongitudinalZoneRow>(),
                spiral ? new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) } : Array.Empty<SpiralZoneRow>(),
                ring ? new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) } : Array.Empty<RingZoneRow>(),
                new[] { new PileRow(0, "P-01", "P1", 1000, 2000, -2, -11.1) })).Types.Single();
        }

        /// <summary>
        /// Case 24 above the first staggered lap, where the two bars of each pair have marks 01 and 02.
        /// </summary>
        private static PileTypeSchedule StaggeredPairs() => PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100, maxLiftedCageLength: 24000),
                new[] { new PileTypeRow(0, "P1", 1200, 100, 27400, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 20500, 24, 25, 2), new LongitudinalZoneRow(1, "P1", 20500, 21900, 12, 25),
                        new LongitudinalZoneRow(2, "P1", 21900, 27400, 24, 25, 2) },
                new[] { new SpiralZoneRow(0, "P1", 0, 27400, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 27400, 20, 2000) },
                new[] { new PileRow(0, "P1-1", "P1", 0, 0, -2, -29.5) }, null)).Types.Single();

        /// <summary>
        /// A 400 mm pile: five bundles of two H12 over a 14 m cage, made in two cages, 12,000 and 3,200, so both bars of every pair lap level at
        /// their joint, four at each place, where the lap fails the spacing check and a section is cut on purpose.
        /// </summary>
        private static PileTypeSchedule SmallPile(SectionOptions sections = null) => PileSchedule.Build(new PileProject(
            new PilePreferences(12000, 60, 48, 48, 100, cover: 75, projection: 40, embedment: 75, bottomCover: 100, sections: sections),
            new[] { new PileTypeRow(0, "P1", 400, 75, 14000, 1) }, new[] { new LongitudinalZoneRow(0, "P1", 0, 14000, 10, 12, 2) },
            new[] { new SpiralZoneRow(0, "P1", 0, 14000, 12, 150) }, new[] { new RingZoneRow(0, "P1", 0, 14000, 20, 2000) }, Array.Empty<PileRow>(), null)).Types.Single();

        /// <summary>
        /// Builds type P1's schedule through the core's public API with the preferences and the two piles of the tests; the piles
        /// stand 3.6 m apart on a grid.
        /// </summary>
        private static PileSchedule Schedule(PileTypeRow type, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings, double toe = -14.575)
        {
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, addedBarsStart: AddedBarsStart.OneLapAbove,
                                                             maxLiftedCageLength: Example.AnyCage, sections: new SectionOptions(SectionProfile.Detailed)), new[] { type }, longitudinal, spiral, rings,
                                          new[] { new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, toe), new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, toe) });
            return PileSchedule.Build(project);
        }

        /// <summary>The schedule's one type and its cuts; the schedule holds no issue but its cutting notices.</summary>
        private static (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) Sectioned(PileSchedule schedule)
        {
            Assert.Empty(Cutting.ButNotices(schedule.Issues).Where(i => i.RuleId != PileRules.RingGapsDiffer).Select(Show.Issue));
            PileTypeSchedule type = Assert.Single(schedule.Types);
            return (type, Cuts(type));
        }

        private static IReadOnlyList<SectionCut> Cuts(PileTypeSchedule type)
        {
            return PileSections.Cuts(type.Row.CageLength, type.LongitudinalZones, type.SpiralZones, type.RingZones);
        }

        // ---- The assertions ------------------------------------------------------------------------------------

        /// <summary>The cut at an index, held to its letter and its level in mm.</summary>
        private static SectionCut At(IReadOnlyList<SectionCut> cuts, int index, string letter, double at)
        {
            Assert.Equal(letter, cuts[index].Letter);
            Assert.Equal(at, cuts[index].At, 6);
            return cuts[index];
        }

        /// <summary>The scene's layers in order: each id, with its role and its hit priority.</summary>
        private static void AssertLayers(Scene scene, params (string Id, string Role, int Priority)[] expected)
        {
            Assert.Equal(expected.Select(layer => layer.Id), scene.Layers.Select(layer => layer.Id));
            Assert.Equal(expected.Select(layer => layer.Role), scene.Layers.Select(layer => layer.Role));
            Assert.Equal(expected.Select(layer => layer.Priority), scene.Layers.Select(layer => layer.HitPriority));
        }

        private static Layer Layer(Scene scene, string id) => scene.Layers.Single(layer => layer.Id == id);

        /// <summary>The dots of a layer, in drawing order; the layer holds dots alone.</summary>
        private static Marker[] Dots(Scene scene, string id)
        {
            IReadOnlyList<Primitive> primitives = Layer(scene, id).Primitives;
            Assert.All(primitives, primitive => Assert.IsType<Marker>(primitive));
            return primitives.Cast<Marker>().ToArray();
        }

        /// <summary>The one circle of a layer.</summary>
        private static Arc Circle(Scene scene, string id) => Assert.IsType<Arc>(Assert.Single(Layer(scene, id).Primitives));

        /// <summary>A dot at a place: in metres to 6 places, its size, its role, and what it stands for.</summary>
        private static void AssertDot(Marker dot, double x, double y, double size, string role, string kind, string key)
        {
            Assert.Equal(MarkerKind.Dot, dot.Kind);
            Assert.Equal(x, dot.Point.X, 6);
            Assert.Equal(y, dot.Point.Y, 6);
            Assert.Equal(size, dot.Size, 6);
            Assert.Equal(SizeUnit.World, dot.Unit);
            Assert.Equal(role, dot.Role);
            Assert.Equal(new EntityRef(kind, key), dot.Entity);
        }

        /// <summary>
        /// The pile's filled disc: 360 corners on a circle of the radius about the pile's axis, the first at the right and
        /// then counter-clockwise, filled in the concrete role, no stroke and no holes, and what it stands for.
        /// </summary>
        private static void AssertDisc(Polygon disc, double radius, string kind, string key)
        {
            Assert.Equal(360, disc.Outer.Count);
            for (int i = 0; i < disc.Outer.Count; i++)
            {
                double angle = 2 * Math.PI * i / disc.Outer.Count;
                Assert.Equal(radius * Math.Cos(angle), disc.Outer[i].X, 9);
                Assert.Equal(radius * Math.Sin(angle), disc.Outer[i].Y, 9);
            }

            Assert.Empty(disc.Holes);
            Assert.Equal(PileRoles.Concrete, disc.FillRole);
            Assert.Equal(FillPattern.Solid, disc.Pattern);
            Assert.Null(disc.Stroke);
            Assert.Equal(new EntityRef(kind, key), disc.Entity);
        }

        /// <summary>A circle about the pile's axis: its radius in metres to 6 places, its stroke, and what it stands for.</summary>
        private static void AssertCircle(Arc circle, double radius, string role, double width, string kind, string key)
        {
            Assert.Equal(0.0, circle.Centre.X, 6);
            Assert.Equal(0.0, circle.Centre.Y, 6);
            Assert.Equal(radius, circle.Radius, 6);
            Assert.Equal(0.0, circle.StartAngle, 6);
            Assert.Equal(2 * Math.PI, circle.SweepAngle, 6);
            Assert.Equal((role, LineKind.Solid, width, SizeUnit.Device), (circle.Stroke.Role, circle.Stroke.Kind, circle.Stroke.Width, circle.Stroke.Unit));
            Assert.Equal(new EntityRef(kind, key), circle.Entity);
        }

        /// <summary>Where place k of n lies on a circle of a radius: at the top, then clockwise, turned by an offset in radians.</summary>
        private static (double X, double Y) Place(int k, int n, double radius, double turn)
        {
            double angle = Math.PI / 2 - 2 * Math.PI * k / n + turn;
            return (radius * Math.Cos(angle), radius * Math.Sin(angle));
        }

        private static double Distance(Marker a, Marker b) =>
            Math.Sqrt(Math.Pow(a.Point.X - b.Point.X, 2) + Math.Pow(a.Point.Y - b.Point.Y, 2));

        /// <summary>A layer's words; none where the scene has no such layer.</summary>
        private static string[] Texts(Scene scene, string id) =>
            scene.Layers.Where(l => l.Id == id).SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>The rows under the middle of a section on its sheet: a bundle's marks, or that the cut is at a lap.</summary>
        private static Label[] Under(Scene scene) =>
            scene.Layers.Where(l => l.Id.StartsWith("bundle.", StringComparison.Ordinal)).SelectMany(l => l.Primitives).OfType<Label>().ToArray();

        /// <summary>The middle of a section: its one label, in the layer of the bundles' names.</summary>
        private static Label Middle(Scene scene) => Assert.Single(Assert.Single(scene.Layers, l => l.Id == "bar.bundles").Primitives.OfType<Label>());

        /// <summary>The main bars a section draws, as dots.</summary>
        private static Marker[] MainBars(Scene scene) =>
            scene.Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal) && l.Id != "bar.bundles").SelectMany(l => l.Primitives).OfType<Marker>().ToArray();

        /// <summary>The marks a section draws: of its spiral and ring circles, and of its main bars' dots.</summary>
        private static string[] Drawn(Scene scene) =>
            scene.Layers.Where(l => l.Id == "spiral" || l.Id == "ring" || (l.Id.StartsWith("bar.", StringComparison.Ordinal) && l.Id != "bar.bundles"))
                .SelectMany(l => l.Primitives).Where(p => p is Arc || p is Marker).Select(p => p.Entity.Key).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToArray();

        /// <summary>The places at a cut, each with the bars of it that hold the cut.</summary>
        private static List<List<CageBar>> Places(PileTypeSchedule type, double at) =>
            SectionScene.PlacesAt(type, at, type.Lines.SelectMany(l => l.Bars).Where(b => b.From <= at && at <= b.To));

        /// <summary>Draws a cut's scene as its picture, 400 picture pixels to the metre, and holds it to the picture committed under a name.</summary>
        private static void AssertPicture(string name, (PileTypeSchedule Type, IReadOnlyList<SectionCut> Cuts) built, int index, string caption)
        {
            string drawn = SvgPicture.Draw(SectionScene.Draw(built.Type, built.Cuts[index], "v1"), 400, caption);
            new XmlDocument().LoadXml(drawn);   // well formed, so a browser draws it

            PictureCheck.WriteOrCompare(name, drawn);
        }
    }
}
