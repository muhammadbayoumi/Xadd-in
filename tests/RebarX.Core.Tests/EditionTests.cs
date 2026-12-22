using System;
using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// The two editions of BS 8666 a project may name (#1555): BS 8666:2020, a new project's, and BS 8666:2005, RebarX's
    /// first. The schedule differs only in the ring: 2020's Table 5 cuts shape 75 at pi (A - d) + B + 25 where 2005's Table 3
    /// cuts it at pi (A - d) + B, before the length step rounds it up. The spiral (77) and the straight bars (00) are the
    /// same in both. The notes are SheetNotesTests'.
    /// </summary>
    public class EditionTests
    {
        private const double Blank = double.NaN;

        [Theory]
        // CS-02's ring 09 (#1513): 1200 - 2 x 75 - 2 x 12 = 1026 inside the spiral, less 2 x 25 and 20, is a 956 centre
        // line, A 976; its lap 60 x 20 = 1,200; to the mm, pi x 956 + 1,200 = 4,203.4 is 4,204, and 4,229 with 2020's 25.
        [InlineData(1200, 12, 25, 20, 60, CutLengthRounding.OneMm, 4204, 4229)]
        // CS-15's ring 10 (#1513): 800 - 150 - 20 = 630, less 2 x 20 and 16, is a 574 centre line, A 590; its lap the blank
        // 48 x 16 = 768; to 25 mm, pi x 574 + 768 = 2,571.3 is 2,575, and 2,596.3 with 2020's 25 is 2,600.
        [InlineData(800, 10, 20, 16, Blank, CutLengthRounding.TwentyFiveMm, 2575, 2600)]
        public void Under_2020_a_ring_is_cut_25_mm_longer_before_its_step_rounds_it(double pile, double spiral, double longitudinal,
                                                                                    double ring, double lapRing,
                                                                                    CutLengthRounding rounding, int in2005, int in2020)
        {
            Assert.Equal(new[] { in2005 }, RingLengths(Ring(pile, spiral, longitudinal, ring, lapRing, rounding, BarShapeReference.Bs8666Of2005)));
            Assert.Equal(new[] { in2020 }, RingLengths(Ring(pile, spiral, longitudinal, ring, lapRing, rounding, BarShapeReference.Bs8666Of2020)));
        }

        [Theory]
        [InlineData(CutLengthRounding.TwentyFiveMm)]
        [InlineData(CutLengthRounding.OneMm)]
        public void Between_the_editions_only_the_rings_change_each_25_mm_and_its_weight(CutLengthRounding rounding)
        {
            // The model's example P1, its rings inside the H25 bars of both zones, and a second type whose H16 and H12 rings sit
            // inside H25 and then H20 bars: every bar the schedule cuts, under each edition.
            PileSchedule y2005 = Project(rounding, BarShapeReference.Bs8666Of2005).Build();
            PileSchedule y2020 = Project(rounding, BarShapeReference.Bs8666Of2020).Build();

            Assert.Equal(Describe(y2005.Issues), Describe(y2020.Issues));
            Assert.Equal(y2005.Types.Select(t => t.Mark), y2020.Types.Select(t => t.Mark));
            double added = 0;
            foreach (PileTypeSchedule before in y2005.Types)
            {
                PileTypeSchedule after = Expect.Type(y2020, before.Mark);
                Assert.Equal(before.Bars.Count, after.Bars.Count);
                for (int i = 0; i < before.Bars.Count; i++)
                {
                    ScheduleBar a = before.Bars[i], b = after.Bars[i];
                    Assert.Equal(Same(a), Same(b));
                    Assert.Equal(BarShapeReference.Bs8666Of2005, a.ShapeReference);
                    Assert.Equal(BarShapeReference.Bs8666Of2020, b.ShapeReference);
                    Assert.Equal(a.Length + (a.Role == BarRole.Ring ? 25 : 0), b.Length);
                    added += (b.Length - a.Length) / 1000.0 * b.KgPerMetre * b.Total;
                }
            }
            Assert.True(y2005.Types.All(t => t.Bars.Any(b => b.Role == BarRole.Ring)), "A type cuts no ring.");
            Assert.True(added > 0);
            Assert.Equal(y2005.KgTotal + added, y2020.KgTotal, tolerance: 1e-6);
        }

        [Fact]
        public void A_ring_its_stock_bar_just_holds_under_2005_is_longer_than_it_under_2020()
        {
            // 1886 - 2 x 75 - 2 x 10 = 1716 inside the spiral, less 2 x 20 and 16, is a 1,660 centre line; with the blank lap
            // 48 x 16 = 768, pi x 1,660 + 768 = 5,983.0. Under 2005 that is cut 6,000, as long as the 6,000 mm stock bar; under
            // 2020 it is 6,008.0, cut 6,025, which no stock bar makes (K-02), so the rings stop.
            PileSchedule y2005 = StockRing(BarShapeReference.Bs8666Of2005).Build();
            PileSchedule y2020 = StockRing(BarShapeReference.Bs8666Of2020).Build();

            Assert.DoesNotContain(y2005.Issues, i => i.RuleId == PileRules.RingLongerThanStock);
            Assert.Equal(new[] { 6000 }, RingLengths(y2005));
            Issue issue = Expect.Single(y2020, PileRules.RingLongerThanStock);
            Assert.Equal("6025", issue.Data["length"]);
            Expect.Blocks(issue, (OutputKind.RingBars, "P1"));
            Assert.Empty(Expect.Bars(Expect.Type(y2020, "P1"), BarRole.Ring));
        }

        [Fact]
        public void A_refused_edition_gives_no_ring_length_so_K_02_reads_none()
        {
            // RuleTests' ring that no stock bar makes (13,025 mm, a T32 ring in a 4 m pile), under a reference RebarX does not
            // have: V-01 refuses it and stops every bar, and K-02 reads no ring, whose length the edition gives (#1555).
            var input = new Input { Preferences = Input.With(shapes: (BarShapeReference)2) };
            input.Types[0] = new PileTypeRow(0, "P1", 4000, 75, 12000, 2);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 32);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 32, 2500);

            PileSchedule schedule = input.Build();

            Expect.Cell(Expect.Single(schedule, PileRules.ValueImpossible).Cells.Single(), PileTables.Settings, 0, PileTables.BarShapeReference);
            Expect.Only(schedule, PileRules.ValueImpossible);
        }

        /// <summary>One type P1, a 12 m cage: 12 longitudinal bars, a spiral at 150 and rings at 2.5 m, cover 75.</summary>
        private static PileSchedule Ring(double pile, double spiral, double longitudinal, double ring, double lapRing,
                                         CutLengthRounding rounding, BarShapeReference edition)
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: lapRing, rounding: rounding, shapes: edition),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", pile, 75, 12000, 2) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 12000, spiral, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 12000, ring, 2500) },
            };
            return input.WithLongitudinal(0, 12000, 12, longitudinal).Build();
        }

        /// <summary>
        /// The model's example P1 (an 18 m cage of H25 bars, 20 then 10, an H12 spiral at 100 then 150, H20 rings at 2 m) and
        /// P2, a 1000 mm pile whose H25 bars become H20 at 6 m, with H16 rings to 5 m and H12 rings below.
        /// </summary>
        private static Input Project(CutLengthRounding rounding, BarShapeReference edition)
        {
            var input = new Input
            {
                Preferences = Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60, rounding: rounding, shapes: edition),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 75, 18000, 2), new PileTypeRow(1, "P2", 1000, 75, 12000, 2) },
                Longitudinal = new List<LongitudinalZoneRow>
                {
                    new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25),
                    new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25),
                    new LongitudinalZoneRow(2, "P2", 0, 6000, 16, 25),
                    new LongitudinalZoneRow(3, "P2", 6000, 12000, 16, 20),
                },
                Spiral = new List<SpiralZoneRow>
                {
                    new SpiralZoneRow(0, "P1", 0, 3000, 12, 100), new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150),
                    new SpiralZoneRow(2, "P2", 0, 12000, 10, 150),
                },
                Rings = new List<RingZoneRow>
                {
                    new RingZoneRow(0, "P1", 0, 18000, 20, 2000),
                    new RingZoneRow(1, "P2", 0, 5000, 16, 2000), new RingZoneRow(2, "P2", 5000, 12000, 12, 2500),
                },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5), new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5),
                    new PileRow(2, "B1", "P2", 1000.0, 2010.0, -2.5, -14.5), new PileRow(3, "B2", "P2", 1003.6, 2010.0, -2.5, -14.5),
                },
            };
            return input;
        }

        /// <summary>The ring of the K-02 test: a 1886 mm pile, 6,000 mm stock bars and a 5 m cage, which no lap cuts.</summary>
        private static Input StockRing(BarShapeReference edition)
        {
            return new Input
            {
                Preferences = Input.With(stock: 6000, lapRing: Blank, shapes: edition),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1886, 75, 5000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 5000, 16, 20) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 5000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 5000, 16, 2500) },
            };
        }

        private static int[] RingLengths(PileSchedule schedule)
        {
            return schedule.Types.SelectMany(t => t.Bars).Where(b => b.Role == BarRole.Ring).Select(b => b.Length).Distinct().ToArray();
        }

        /// <summary>What a bar keeps whatever the edition: all but its length, its weight and its reference.</summary>
        private static string Same(ScheduleBar bar)
        {
            return string.Join(" | ", bar.Mark, bar.Type, bar.Role, bar.Shape, bar.ShapeCode, bar.Bar, bar.PerPile, bar.Piles, bar.Total,
                               bar.A, bar.B, bar.C, bar.From, bar.To, bar.KgPerMetre,
                               bar.Role == BarRole.Ring ? "ring" : bar.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        private static string[] Describe(IEnumerable<Issue> issues)
        {
            return issues.Select(i => i.RuleId + " " + i.Severity + " "
                                      + string.Join(", ", i.Data.OrderBy(d => d.Key, StringComparer.Ordinal).Select(d => d.Key + "=" + d.Value)))
                         .ToArray();
        }
    }
}
