using System;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>Loose cap steel, checked per pile against hand cuts.</summary>
    public class CapTiesTests
    {
        private static Input Pile(bool on = true, double length = double.NaN, double projection = 40, double spacing = 2000,
                                  double start = 0, double cage = 9000, bool close = true, double lift = double.NaN,
                                  FullStockBars full = FullStockBars.FromTop)
        {
            var p = new Input
            {
                Preferences = new PilePreferences(12000, 60, 48, 48, 100, projection: projection, bottomCover: 75,
                    spiralEndTurns: close ? SpiralEndTurns.OneAndAHalf : SpiralEndTurns.None, maxLiftedCageLength: lift,
                    addedBarsStart: AddedBarsStart.OneLapAbove, fullStockBars: full, spiralIntoCap: on, spiralIntoCapLength: length)
            };
            p.Types[0] = new PileTypeRow(0, "P1", 1200, 100, cage, 1);
            p.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, cage, 12, 25);
            p.Spiral[0] = new SpiralZoneRow(0, "P1", start, cage, 12, 150);
            p.Rings[0] = new RingZoneRow(0, "P1", 0, cage, 20, spacing);
            p.Piles.Clear();
            return p;
        }

        private static BarPlacement[] Loose(PileTypeSchedule type) => type.Placements.Where(p => p.InCap).ToArray();

        /// <summary>Like CageZoneTests, with one mark per cut in each of the cage and the cap, in that order.</summary>
        [Theory]
        [MemberData(nameof(PileVectorTheories.CapCaseIds), MemberType = typeof(PileVectorTheories))]
        public void Placements_with_loose_steel(string id)
        {
            foreach (var type in PileVectorTheories.Schedule(id).Types)
            {
                var marks = type.Placements.GroupBy(p => p.Bar).ToList();
                Assert.Equal(type.Bars.Select(b => (b.Mark, b.PerPile)), marks.Select(g => (g.Key.Mark, g.Sum(p => p.PerPile))));
                Assert.Equal(type.Bars.Count, marks.Select(g => (g.Key.Role, g.Key.Shape, g.Key.Bar, g.Key.Length,
                    g.Key.A, g.Key.B, Assert.Single(g.Select(p => p.InCap).Distinct()))).Distinct().Count());
                Assert.Equal(type.KgPerPile, type.Placements.Sum(p => p.PerPile * p.Bar.KgEach), 9);
                var zones = type.Zones.Where(z => z.Placements != null).ToList();
                Assert.Equal(type.Placements.Where(p => p.Role != BarRole.Longitudinal),
                             zones.SelectMany(z => z.Placements).OrderBy(p => p.InCap));
                foreach (var z in zones)
                {
                    Assert.Equal(type.Bars.Where(b => z.Placements.Any(p => p.Bar == b)).Select(b => b.Mark), z.Marks);
                    Assert.All(z.Placements, p => Assert.Equal((z.Table, z.Row, (int?)null), (p.Table, p.Row.Value, p.Run)));
                }
                foreach (var ring in type.Placements.Where(p => p.Role == BarRole.Ring))
                {
                    var own = type.Rings.Where(r => r.Placement == ring).ToList();
                    Assert.Equal(ring.PerPile, own.Count);
                    Assert.All(own, r => Assert.InRange(r.At, ring.From - 1e-6, ring.To + 1e-6));
                }
                var cut = type.Lines.SelectMany(l => l.Bars).ToLookup(b => b.Run);
                foreach (var run in type.Placements.Where(p => p.Role == BarRole.Longitudinal).GroupBy(p => p.Run.Value))
                {
                    Assert.Equal(run.Sum(p => p.PerPile), cut[run.Key].Count());
                    Assert.Equal((cut[run.Key].Min(b => b.From), cut[run.Key].Max(b => b.To)), (run.First().From, run.First().To));
                }
            }
        }

        /// <summary>Each end closes independently. Only joints within the loose spiral take a lap.</summary>
        [Theory]
        [InlineData(double.NaN, true, 925, 2, 5650)]
        [InlineData(500, true, 500, 1, 8275)]
        [InlineData(1000, true, 1000, 2, 7200)]
        [InlineData(1200, true, 925, 2, 5650)]
        [InlineData(double.NaN, false, 925, 1, 7750)]
        public void Hand_cuts(double length, bool close, int height, int stock, int last)
        {
            var before = Pile(false, close: close).Build().Types.Single();
            Assert.Empty(Loose(before));
            var result = Pile(length: length, close: close).Build();
            Assert.Equal(length == 1200 ? "past" : null, result.Issues.SingleOrDefault(i => i.RuleId == "C-06")?.Data["problem"]);
            var type = result.Types.Single();
            var cap = Loose(type);
            Assert.Equal(new[] { 12000, last, 3850 }, cap.Select(p => p.Bar.Length));
            Assert.Equal(new[] { stock, 1, 1 }, cap.Select(p => p.PerPile));
            Assert.Equal(before.Bars.Select(b => (b.Mark, b.PerPile, b.Length)),
                         type.Bars.Take(before.Bars.Count).Select(b => (b.Mark, b.PerPile, b.Length)));
            Assert.Equal(cap.Select(p => p.Mark), type.Bars.Skip(before.Bars.Count).Select(b => b.Mark));
            Assert.All(cap, p =>
            {
                Assert.Equal(-height, p.From);
                Assert.Equal(0, p.To);
                Assert.Single(type.Zones, z => z.Placements?.Contains(p) == true);
            });
            Assert.Equal(-height, type.Rings.Single(r => r.Placement.InCap).At);
            var zone = type.Zones.Single(z => z.Turns > 0);
            var old = before.Zones.Single(z => z.Turns > 0);
            Assert.Equal(-height, zone.SpiralStretches.First().From);
            Assert.Equal(old.TopTurns?.From, zone.TopTurns?.From);
            double turns = height / 150d + (close ? 3 : 0);
            Assert.Equal(turns, zone.Turns.Value - old.Turns.Value, 6);
            Assert.Equal(turns * Math.Sqrt(Math.Pow(988 * Math.PI, 2) + 150 * 150),
                         zone.SpiralLength.Value - old.SpiralLength.Value, 6);
        }

        /// <summary>The gap includes the 75 mm below cut-off.</summary>
        [Theory]
        [InlineData(900, -25)]
        [InlineData(950, 0)]
        public void Last_ring(int spacing, int last)
        {
            Assert.Equal(new double[] { -925, last }, Pile(spacing: spacing).Build().Types.Single().Rings
                .Where(r => r.Placement.InCap).Select(r => r.At));
        }

        /// <summary>Only a positive usable height overrides the default.</summary>
        [Theory]
        [InlineData(0, true)]
        [InlineData(-5, true)]
        [InlineData(12001, true)]
        [InlineData(-5, false)]
        [InlineData(double.NaN, true)]
        public void Blank_or_refused(double length, bool on)
        {
            var result = Pile(on, length).Build();
            Assert.Equal(!double.IsNaN(length), result.Issues.Any(i => i.RuleId == "V-01"));
            Assert.True(result.IsComplete);                 // no bar is missing for it, on or off
            Assert.Equal(on ? 3 : 0, Loose(result.Types.Single()).Length);
            Assert.All(Loose(result.Types.Single()), p => Assert.Equal(-925, p.From));
        }

        /// <summary>There must be room and a working zone at the head.</summary>
        [Fact]
        public void Missing_support()
        {
            foreach (int projection in new[] { 0, 3 })
            {
                var result = Pile(projection: projection).Build();
                Assert.Empty(Loose(result.Types.Single()));
                Assert.Equal("room", result.Issues.Single(i => i.RuleId == "C-06").Data["problem"]);
            }
            var late = Pile(start: 500).Build();
            Assert.Equal("zone", late.Issues.Single(i => i.RuleId == "C-06").Data["problem"]);
            Assert.Equal(BarRole.Ring, Assert.Single(Loose(late.Types.Single())).Role);
        }

        /// <summary>
        /// A head zone of 75 makes no turn, so the zone under it goes up. Its own 75 mm take 2 turns, 6,215 mm in one piece, and
        /// the cap's are in pieces: the zone gives the lap they join by, 48 x 12. The rings stay listed top down.
        /// </summary>
        [Fact]
        public void Short_head_zones()
        {
            var p = Pile();
            p.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 75, 12, 150);
            p.Spiral.Add(new SpiralZoneRow(1, "P1", 75, 150, 12, 150));
            p.Spiral.Add(new SpiralZoneRow(2, "P1", 150, 9000, 12, 150));
            p.Rings[0] = new RingZoneRow(0, "P1", 0, 9000, 20, 900);
            var type = p.Build().Types.Single();
            Assert.Equal(new int?[] { 1, 1, 0 }, Loose(type).Select(b => b.Row));
            var zone = type.Zones.Single(z => z.Table == PileTables.Spiral && z.Row == 1);
            Assert.Equal(new[] { 6225, 12000, 5650 }, zone.Placements.Select(b => b.Bar.Length));
            Assert.Equal(576, zone.SpiralLap);
            Assert.Equal(new double[] { -925, -25, 75, 975 }, type.Rings.Take(4).Select(r => r.At));
        }

        /// <summary>An overlap stops only its own table.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Independent_zones(bool spiral)
        {
            var p = Pile();
            if (spiral) p.Spiral.Add(new SpiralZoneRow(1, "P1", 500, 9000, 12, 150));
            else p.Rings.Add(new RingZoneRow(1, "P1", 500, 9000, 20, 2000));
            var type = p.Build().Types.Single();
            Assert.True(type.IsBlocked(spiral ? BarRole.Spiral : BarRole.Ring));
            Assert.NotEmpty(Loose(type));
            Assert.All(Loose(type), b => Assert.Equal(spiral ? BarRole.Ring : BarRole.Spiral, b.Role));
        }

        /// <summary>Added H20 bars reach the head beside the H25 bars.</summary>
        [Fact]
        public void Shorter_projection()
        {
            var type = Pile().WithLongitudinal(0, 500, 12, 25, 500, 9000, 24, 20).Build().Types.Single();
            Assert.Contains(type.Lines, l => l.Bars.First().From == -800);
            Assert.Contains(type.Lines, l => l.Bars.First().From == -1000);
            Assert.Equal(-725, Loose(type).First().From);
        }

        /// <summary>Cases 02 and 22 keep the loose cuts at the head.</summary>
        [Theory]
        [InlineData(FullStockBars.FromTop)]
        [InlineData(FullStockBars.FromBottom)]
        public void Two_cages(FullStockBars full)
        {
            var p = Pile(cage: 18000, full: full);
            p.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 9000, 12, 150);
            p.Spiral.Add(new SpiralZoneRow(1, "P1", 9000, 18000, 10, 200));
            var type = p.Build().Types.Single();
            Assert.Equal(2, type.Cages.Count);
            Assert.Equal(new[] { 12000, 5650, 3850 }, Loose(type).Select(b => b.Bar.Length));
            Assert.All(Loose(type), b => { Assert.Equal(0, b.Row); Assert.Equal(-925, b.From); });
        }

        /// <summary>Case 16 uses the paired H32 projection and the H16 head spiral.</summary>
        [Fact]
        public void Bundled_head()
        {
            var p = Pile(cage: 24900);
            p.Preferences = new PilePreferences(12000, 43.75, 50, 48, 80, projection: 53.125, bottomCover: 100, spiralIntoCap: true);
            p.Types[0] = new PileTypeRow(0, "P1", 1000, 100, 24900, 1);
            p.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 20900, 26, 32, 2);
            p.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", 20900, 24900, 13, 32));
            p.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 20900, 16, 150);
            p.Spiral.Add(new SpiralZoneRow(1, "P1", 20900, 24900, 12, 150));
            var cap = Loose(p.Build().Types.Single());
            Assert.All(cap, b => Assert.Equal(-1625, b.From));
            Assert.Equal(new[] { (16d, 12000, 2), (16d, 11750, 1), (20d, 3125, 2) },     // one ring at the head too: the cage's first moved down (#298)
                         cap.Select(b => (b.Bar.Bar, b.Bar.Length, b.PerPile)));
        }

        /// <summary>Cap bars do not change the lifting, projection or detailing checks.</summary>
        [Theory]
        [InlineData("K-12")]
        [InlineData("K-13")]
        [InlineData("C-05")]
        [InlineData("D-05")]
        public void Same_findings(string rule)
        {
            PileSchedule Build(bool on)
            {
                var p = Pile(on, projection: rule == "K-13" ? double.NaN : 40, close: rule != "D-05",
                             lift: rule == "K-12" ? 8000 : double.NaN);
                if (rule == "C-05")
                {
                    p.Caps.Add(new PileCapRow(0, "PC", 600));
                    p.Piles.Add(new PileRow(0, "A", "P1", null, null, null, null, cap: "PC"));
                }
                return p.Build();
            }
            var before = Build(false);
            var after = Build(true);
            Assert.Contains(before.Issues, i => i.RuleId == rule);
            Assert.Equal(before.Issues.Select(i => (i.RuleId, i.Severity, string.Join(",", i.Data))),
                         after.Issues.Select(i => (i.RuleId, i.Severity, string.Join(",", i.Data))));
            Assert.Equal(rule == "K-13" ? -1053 : -925, Loose(after.Types.Single()).First().From);
        }
    }
}
