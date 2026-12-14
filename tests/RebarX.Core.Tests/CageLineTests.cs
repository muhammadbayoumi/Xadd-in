using System.Collections.Generic;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>The longitudinal bar lines and laps a <see cref="PileTypeSchedule"/> carries for the drawing.</summary>
    public class CageLineTests
    {
        [Fact]
        public void A_run_of_one_stock_bar_is_one_bar_and_no_lap()
        {
            var input = new Input();

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 12000, 20));
            Assert.Empty(p1.Laps);
            MatchesSchedule(p1);
        }

        [Fact]
        public void The_study_example_stops_ten_lines_and_laps_ten()
        {
            var input = new Input
            {
                Settings = Input.With(lapLong: 60, lapSpiral: 60, lapRing: 60),
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1200, 75, 18000, 2) },
                Spiral = new List<SpiralZoneRow>
                {
                    new SpiralZoneRow(0, "P1", 0, 3000, 12, 100),
                    new SpiralZoneRow(1, "P1", 3000, 18000, 12, 150),
                },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 20, 2000) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5),
                },
            }.WithLongitudinal(0, 10000, 20, 25, 10000, 18000, 10, 25);

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(20, p1.Lines.Count);
            for (int i = 0; i < 10; i++)
                ExpectLine(p1.Lines[i], ("P1-03", 0, 11500, 25));
            for (int i = 10; i < 20; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 25), ("P1-02", 10500, 18000, 25));
            ExpectLaps(p1.Laps, (10500, 12000));
            Assert.Equal(new[] { ("P1-01", 12000, 10), ("P1-02", 7500, 10), ("P1-03", 11500, 10) },
                         Expect.Bars(p1, BarRole.Longitudinal).Select(b => (b.Mark, b.Length, b.PerPile)));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_size_change_laps_every_line_where_the_sizes_meet()
        {
            var input = new Input().WithLongitudinal(0, 6000, 16, 25, 6000, 12000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 7000, 25), ("P1-02", 6000, 12000, 20));
            ExpectLaps(p1.Laps, (6000, 7000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_run_of_three_stock_bars_gives_each_its_mark()
        {
            var input = new Input
            {
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 30000, 2) },
                Longitudinal = new List<LongitudinalZoneRow> { new LongitudinalZoneRow(0, "P1", 0, 30000, 16, 20) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 30000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 30000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -32.5),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -32.5),
                },
            };

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            foreach (CageLine line in p1.Lines)
                ExpectLine(line, ("P1-01", 0, 12000, 20), ("P1-01", 11200, 23200, 20), ("P1-02", 22400, 30000, 20));
            ExpectLaps(p1.Laps, (11200, 12000), (22400, 23200));
            Assert.Equal(new[] { ("P1-01", 32), ("P1-02", 16) },
                         Expect.Bars(p1, BarRole.Longitudinal).Select(b => (b.Mark, b.PerPile)));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_bar_added_where_one_stopped_keeps_its_own_mark()
        {
            var input = new Input
            {
                Types = new List<PileTypeRow> { new PileTypeRow(0, "P1", 1000, 75, 18000, 2) },
                Spiral = new List<SpiralZoneRow> { new SpiralZoneRow(0, "P1", 0, 18000, 10, 150) },
                Rings = new List<RingZoneRow> { new RingZoneRow(0, "P1", 0, 18000, 16, 2500) },
                Piles = new List<PileRow>
                {
                    new PileRow(0, "A1", "P1", 1000.0, 2000.0, -2.5, -20.5),
                    new PileRow(1, "A2", "P1", 1003.6, 2000.0, -2.5, -20.5),
                },
            }.WithLongitudinal(0, 6000, 16, 20, 6000, 12000, 8, 20, 12000, 18000, 16, 20);

            PileSchedule schedule = input.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.Equal(16, p1.Lines.Count);
            for (int i = 0; i < 8; i++)
                ExpectLine(p1.Lines[i], ("P1-01", 0, 12000, 20), ("P1-02", 11200, 18000, 20));
            for (int i = 8; i < 16; i++)
                ExpectLine(p1.Lines[i], ("P1-03", 0, 6800, 20), ("P1-04", 11200, 18000, 20));
            ExpectLaps(p1.Laps, (11200, 12000));
            MatchesSchedule(p1);
        }

        [Fact]
        public void A_blocked_longitudinal_bar_type_has_no_lines_and_no_laps()
        {
            var input = new Input { Settings = Input.With(lapLong: 250) };

            PileSchedule schedule = input.Build();

            PileTypeSchedule p1 = Expect.Type(schedule, "P1");
            Assert.True(p1.IsBlocked(BarRole.Longitudinal));
            Assert.Empty(p1.Lines);
            Assert.Empty(p1.Laps);
        }

        private static void ExpectLine(CageLine line, params (string Mark, double From, double To, double Bar)[] expected)
        {
            Assert.Equal(expected.Length, line.Bars.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                CageBar actual = line.Bars[i];
                Assert.Equal(expected[i].Mark, actual.Mark);
                Assert.Equal(expected[i].From, actual.From, 6);
                Assert.Equal(expected[i].To, actual.To, 6);
                Assert.Equal(expected[i].Bar, actual.Bar);
            }
        }

        private static void ExpectLaps(IReadOnlyList<CageLap> laps, params (double From, double To)[] expected)
        {
            Assert.Equal(expected.Length, laps.Count);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i].From, laps[i].From, 6);
                Assert.Equal(expected[i].To, laps[i].To, 6);
            }
        }

        /// <summary>
        /// Every bar on every line carries a longitudinal schedule bar's mark, matches its diameter and rounded cut length,
        /// and each longitudinal schedule bar appears on the lines as many times as its <see cref="ScheduleBar.PerPile"/>.
        /// </summary>
        private static void MatchesSchedule(PileTypeSchedule type)
        {
            Dictionary<string, ScheduleBar> longitudinal = Expect.Bars(type, BarRole.Longitudinal)
                .ToDictionary(b => b.Mark);
            Dictionary<string, int> counts = longitudinal.Keys.ToDictionary(m => m, m => 0);
            foreach (CageBar bar in type.Lines.SelectMany(l => l.Bars))
            {
                Assert.True(longitudinal.ContainsKey(bar.Mark), "Unknown mark " + bar.Mark + ".");
                ScheduleBar scheduled = longitudinal[bar.Mark];
                Assert.Equal(scheduled.Bar, bar.Bar);
                Assert.Equal(scheduled.Length, BarCutting.RoundUp(bar.To - bar.From));
                counts[bar.Mark]++;
            }
            foreach (ScheduleBar scheduled in longitudinal.Values)
                Assert.Equal(scheduled.PerPile, counts[scheduled.Mark]);
        }
    }
}
