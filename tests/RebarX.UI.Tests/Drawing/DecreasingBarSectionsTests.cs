using System;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class DecreasingBarSectionsTests
    {
        [Fact]
        public void The_second_lap_alternates_pairs_with_stopping_bars_and_keeps_the_pair_centres_at_the_next_cut()
        {
            // Book1. At D-D, 13 of the 26 H32s lap their successors and the other 13 end at 20,100 mm.
            var schedule = PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 60, 60, 100, cover: 75, projection: 1700,
                                    projectionUnit: ProjectionUnit.Millimetres, bottomCover: 100, lapSections: LapSections.WhereNeeded),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 25000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 20100, 26, 32), new LongitudinalZoneRow(1, "P1", 20100, 25000, 13, 32) },
                new[] { new SpiralZoneRow(0, "P1", 0, 20100, 16, 150), new SpiralZoneRow(1, "P1", 20100, 25000, 12, 150) },
                Array.Empty<RingZoneRow>(), Array.Empty<PileRow>()));
            var type = Assert.Single(schedule.Types);
            var cuts = PileSections.CutsOf(type);

            // Start just before the top pair so its dots stay together when sorted clockwise.
            double Angle(Marker m) => (Math.Atan2(m.Point.X, m.Point.Y) + 2 * Math.PI + 0.1) % (2 * Math.PI);
            Marker[] Draw(string letter, double at)
            {
                var cut = Assert.Single(cuts, s => s.Letter == letter);
                Assert.Equal(at, cut.At);
                return SectionScene.OnSheet(type, cut, 10, "v1").Layers.Single(l => l.Id == "bar.1")
                                   .Primitives.OfType<Marker>().OrderBy(Angle).ToArray();
            }

            var c = Draw("D", 19280);
            var d = Draw("E", 22690);
            Assert.Equal(39, c.Length);
            Assert.Equal(13, d.Length);

            double Gap(Marker a, Marker b) => 1000 * (Math.Sqrt(Math.Pow(a.Point.X - b.Point.X, 2) +
                Math.Pow(a.Point.Y - b.Point.Y, 2)) - (a.Size + b.Size) / 2);
            var gaps = c.Select((dot, i) => Gap(dot, c[(i + 1) % c.Length])).ToArray();
            var warning = Assert.Single(schedule.Issues, i => i.RuleId == PileRules.ClearSpacing &&
                                        i.Data.ContainsKey("lap") && i.Data["from"] == "18460");
            double clear = gaps.Where(g => g > 1e-6).Min();
            Assert.Equal(clear, double.Parse(warning.Data["clear"], CultureInfo.InvariantCulture), 6);
            Assert.Equal(46.84, clear, 2);
            for (int i = 0; i < d.Length; i++)
            {
                int first = 3 * i;
                Assert.Equal(new[] { "P1-01", "P1-02" }, new[] { c[first].Entity.Key, c[first + 1].Entity.Key }.OrderBy(k => k));
                Assert.Equal("P1-03", c[first + 2].Entity.Key);
                Assert.Equal(0, gaps[first], 6);
                Assert.Equal(clear, gaps[first + 1], 6);
                Assert.Equal(clear, gaps[first + 2], 6);
                Assert.Equal((Angle(c[first]) + Angle(c[first + 1])) / 2, Angle(d[i]), 9);
                Assert.Equal(2 * Math.PI * i / 13, Angle(d[i]) - Angle(d[0]), 9);
            }
        }
    }
}
