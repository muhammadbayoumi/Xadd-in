using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// Bundled bars from the workbook to the drawings and the notices (#1501 part b): 26 H32 typed 2 to a bundle, 13 bundles,
    /// over the example's 18,000 mm cage, laps of 60 diameters (1,920 mm), staggered 1.3 laps (2,496 mm).
    /// </summary>
    public class BundleTests
    {
        private static WorkbookSnapshot Bundled(double stock = 12000, object bundle = null, int count = 26)
            => Example.Workbook(Example.SettingsWithStock(stock),
                                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, count, 32, bundle ?? 2)));

        private static PileTypeSchedule P1(double stock = 12000, object bundle = null, int count = 26)
            => PileSchedule.Build(OneCage(PileInput.Read(Bundled(stock, bundle, count)).Project)).Types.Single();

        // The project with its cages in one piece, however long: a bundle's laps are staggered only inside a cage (#1222), and the
        // Settings table has no row for the limit yet.
        private static PileProject OneCage(PileProject read)
        {
            PilePreferences p = read.Preferences;
            return new PileProject(new PilePreferences(p.StockLength, p.LapLongitudinal, p.LapSpiral, p.LapRing, p.MinClearSpacing, projection: p.Projection,
                                                       embedment: p.Embedment, cover: p.Cover, maxLiftedCageLength: PileTables.MaxCageLength),
                                   read.Types, read.Longitudinal, read.Spiral, read.Rings, read.Piles, read.Caps);
        }

        [Theory]
        [InlineData(2.0, 2.0)]
        [InlineData(null, double.NaN)]      // blank is single bars
        [InlineData("two", 0.0)]            // no number: refused, never read as single bars
        public void Bars_per_bundle_reach_the_core(object typed, double read)
        {
            PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones,
                                                                         Sheet.Row("P1", 1, 18000, 26, 32, typed))));
            Assert.Equal(read, Assert.Single(input.Project.Longitudinal).BarsPerBundle);
        }

        [Theory]
        [InlineData(500.0, 500.0)]
        [InlineData(null, null)]            // blank: as Settings
        [InlineData("half", double.NaN)]    // no number: refused, never read as blank
        public void Raise_lap_by_reaches_the_core(object typed, double? read)
        {
            PileInput input = PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones,
                                                                         Sheet.Row("P1", 1, 18000, 26, 32, null, typed))));
            Assert.Equal(read, Assert.Single(input.Project.Longitudinal).RaiseLapBy);
        }

        [Theory]
        [InlineData("1.3 laps", BundleLapStagger.OnePointThreeLaps)]
        [InlineData("One lap", BundleLapStagger.OneLap)]
        [InlineData(null, BundleLapStagger.OnePointThreeLaps)]
        public void The_stagger_reaches_the_core(string choice, BundleLapStagger read)
        {
            object[] row = Example.SettingsRow();
            Array.Resize(ref row, RebarXTables.Settings.Columns.Count);
            row[RebarXTables.CoreColumns(PileTables.Settings).ToList().IndexOf(PileTables.BundleLapStagger)] = choice;
            Assert.Equal(read, PileInput.Read(Example.Workbook(Example.Settings(row))).Project.Preferences.BundleLapStagger);
        }

        [Fact]
        public void The_section_draws_a_bundles_bars_touching_at_one_place()
        {
            PileTypeSchedule type = P1();
            // A cut clear of every lap: 13 places, 2 dots each.
            SectionCut cut = PileSections.CutsOf(type).First();
            List<CageBar> held = type.Lines.SelectMany(l => l.Bars).Where(b => b.From <= cut.At && cut.At <= b.To).ToList();
            Marker[] dots = SectionScene.Draw(type, cut, "v1").Layers.Where(l => l.Id.StartsWith("bar.", StringComparison.Ordinal))
                                        .SelectMany(l => l.Primitives).OfType<Marker>().ToArray();
            Assert.Equal(held.Count, dots.Length);

            double Apart(Marker a, Marker b) => Math.Sqrt(Math.Pow(a.Point.X - b.Point.X, 2) + Math.Pow(a.Point.Y - b.Point.Y, 2)) * 1000;
            int each = held.Count / 13;
            Assert.True(each >= 2 && held.Count % 13 == 0, held.Count + " bars at the cut.");
            for (int place = 0; place < 13; place++)
            {
                Marker[] bundle = dots.Skip(place * each).Take(each).ToArray();
                for (int i = 1; i < each; i++) Assert.Equal(32, Apart(bundle[i - 1], bundle[i]), 6);
                // the middle of each bundle stands at its place, 1/13 of a turn after the last, the first at the top
                double angle = Math.Atan2(bundle.Average(d => d.Point.X), bundle.Average(d => d.Point.Y));
                double at = 2 * Math.PI * place / 13;
                Assert.Equal(0, Math.Sin((angle - at) / 2), 9);
            }
        }

        /// <summary>
        /// A bar line that stops and comes back stands at its new run's place (<see cref="CageBar.Place"/>): 13 pairs, then 13
        /// single bars, then 26 single bars, and the same pile the other way up.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_bar_that_comes_back_is_drawn_at_its_own_runs_place(bool pairsFirst)
        {
            PileTypeSchedule type = PileSchedule.Build(PileInput.Read(Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 1, 6000, 26, 32, pairsFirst ? (object)2 : null), Sheet.Row("P1", 2, 6000, 13, 32, null),
                Sheet.Row("P1", 3, 6000, 26, 32, pairsFirst ? null : (object)2)))).Project).Types.Single();

            foreach (SectionCut cut in PileSections.CutsOf(type).Where(c => c.At < 6000 || c.At > 12000))
            {
                double[] angles = SectionScene.Draw(type, cut, "v1").Layers.Where(l => l.Id.StartsWith("bar.")).SelectMany(l => l.Primitives).OfType<Marker>()
                                              .Select(d => (Math.Atan2(d.Point.X, d.Point.Y) * 180 / Math.PI + 370) % 360).OrderBy(a => a).ToArray();
                Assert.Equal(26, angles.Length);
                double[] gaps = angles.Select((a, i) => i + 1 < angles.Length ? angles[i + 1] - a : angles[0] + 360 - a).ToArray();
                if (cut.At < 6000 == pairsFirst)
                {
                    Assert.Equal(13, gaps.Count(g => g < 5));       // the two of each pair touch
                    Assert.Equal(13, gaps.Count(g => g > 20));
                }
                else Assert.All(gaps, g => Assert.Equal(360.0 / 26, g, 6));
            }
        }

        [Fact]
        public void Each_section_and_the_BBS_name_the_bundles_and_only_where_there_are_some()
        {
            // 13 bundles of two to 10,000, then 13 single bars.
            WorkbookSnapshot workbook = Example.Workbook(Sheet.Read(RebarXTables.LongitudinalZones,
                Sheet.Row("P1", 1, 10000, 26, 32, 2), Sheet.Row("P1", 2, 8000, 13, 32, null)));
            PileInput input = PileInput.Read(workbook);
            PileTypeSchedule type = PileSchedule.Build(input.Project).Types.Single();
            Assert.Equal(PileSections.CutsOf(type).Select(c => c.At < 10000 ? "13\u00D72H32" : "13 H32"),
                         PileSections.CutsOf(type).Select(c => Named(type, c).Single().Text));
            Assert.Contains("P1 has bundled main bars: 13\u00D72H32, then 13 H32.", BbsSummary.Lines(BbsSchedule.Of(input)));

            PileInput single = PileInput.Read(Bundled(bundle: 1));
            Assert.DoesNotContain("×", Assert.Single(Named(P1(bundle: 1), PileSections.CutsOf(P1(bundle: 1)).First())).Text);
            Assert.DoesNotContain(BbsSummary.Lines(BbsSchedule.Of(single)), line => line.Contains("bundled"));

            Label[] Named(PileTypeSchedule of, SectionCut cut)
                => SectionScene.Draw(of, cut, "v1").Layers.Single(l => l.Id == "dimensions").Primitives.OfType<Label>().ToArray();
        }

        [Fact]
        public void Each_bar_of_a_bundle_has_a_column_of_its_own_beside_the_pile()
        {
            PileTypeSchedule type = P1();
            IReadOnlyList<IReadOnlyList<CageBar>> runs = MainBarsScene.Runs(type);

            // Both start above the cut-off and end at the cage's foot, and are cut apart: 12,000 first, and 2,496 less.
            Assert.Equal(new[] { "P1-01 P1-02", "P1-03 P1-04" }, runs.Select(r => string.Join(" ", r.Select(b => b.Mark))));
            Assert.Single(runs.Select(r => (r[0].From, r[r.Count - 1].To)).Distinct());

            List<Label> words = MainBarsScene.Draw(SheetSize.A1, type, "v1", RebarXSheet2.ElevationExaggeration(SheetSize.A1, type)).Layers
                                             .Single(l => l.Id == "main-bars.texts").Primitives.OfType<Label>().ToList();
            string[] bars = words.Select(l => l.Text).Where(t => t.Contains("L = ")).ToArray();
            Assert.Equal(4, bars.Length);
            Assert.All(bars, text => Assert.Contains(" 13 H32 \u00B7 ", text));
            Assert.Equal(new[] { "LAP 1920 mm (60d)", "LAP 1920 mm (60d)" }, words.Select(l => l.Text).Where(t => t.StartsWith("LAP", StringComparison.Ordinal)));
        }

        [Theory]
        [InlineData(26, 2, "13\u00D72H32")]
        [InlineData(27, 3, "9\u00D73H32")]
        [InlineData(26, 1, "26 H32")]
        public void A_zone_is_named_by_its_bundles(int count, int bundle, string words)
        {
            PileTypeSchedule type = P1(count: count, bundle: bundle);
            Assert.Equal(words, BarLabels.Zone(type.LongitudinalZones.Single(), type.ShapeReference));
            Assert.Contains(words, ElevationScene.Draw(type, "v1").Layers.SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text));
        }

        [Theory]
        [InlineData(9000, "Bars P1-03 and P1-01 lap from 4,580 to 6,500 mm, and bars P1-01 and P1-04 from 11,660 to 13,580 mm.")]
        [InlineData(7000, "Bars P1-03 and P1-01 lap from 2,580 to 4,500 mm, bars P1-01 lap each other from 7,660 to 9,580 mm, "
                          + "and bars P1-01 and P1-04 from 12,740 to 14,660 mm.")]
        [InlineData(9000, "Bars P1-03 and P1-01 lap from 4,580 to 6,500 mm, bars P1-01 lap each other from 11,660 to 13,580 and from "
                          + "18,740 to 20,660 mm, and bars P1-01 and P1-04 from 25,820 to 27,740 mm.", 30000)]
        public void A_bundles_staggered_run_names_the_bars_each_lap_joins(double stock, string title, double cage = 18000)
        {
            WorkbookSnapshot workbook = Example.Workbook(Example.SettingsWithStock(stock),
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, cage, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, cage, 26, 32, 2)));
            // Both runs of the bundle end in one zone, so the second's words follow the first's in one finding (#1447).
            Assert.Contains(PileSchedule.Build(OneCage(PileInput.Read(workbook).Project)).Issues,
                            i => IssueWords.TryWord(i, BarShapeReference.Bs8666Of2020, out string says, out string detail) && (says + " " + detail).Contains(title));
        }
    }
}
