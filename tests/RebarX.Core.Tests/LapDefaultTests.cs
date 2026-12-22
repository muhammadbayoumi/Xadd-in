using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// A blank lap takes ACI 318-19's (#1368, the owner's ruling of 2026-12-21): 48Ø for a longitudinal bar to 19 mm, 60Ø from
    /// 20 mm, 48Ø for the spiral, and the spiral's 48Ø for a ring, not from the code. A typed lap still wins.
    /// </summary>
    public class LapDefaultTests
    {
        private const double Blank = double.NaN;

        [Fact]
        public void Blank_laps_raise_no_issue_and_give_a_schedule()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank) }.Build();

            Assert.Empty(schedule.Issues);
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.NotEmpty(Expect.Bars(type, BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(type, BarRole.Spiral));
            Assert.NotEmpty(Expect.Bars(type, BarRole.Ring));
        }

        /// <summary>
        /// K-01 reports the lap it reads: with the shortest stock bar, 1000 mm, every lap from 500 mm is too long, so the
        /// length a blank lap takes shows in the issue of its bar type.
        /// </summary>
        [Theory]
        [InlineData(12, 48)]
        [InlineData(16, 48)]
        [InlineData(19, 48)]
        [InlineData(20, 60)]
        [InlineData(25, 60)]
        public void A_blank_longitudinal_lap_takes_48_bars_to_19_mm_and_60_from_20_mm(double bar, double inBars)
        {
            var input = new Input { Preferences = Input.With(stock: 1000, lapLong: Blank) }.WithLongitudinal(0, 12000, 10, bar);

            Issue issue = TooLong(input.Build(), "longitudinal");

            Assert.Equal(inBars * bar, Number(issue, "lap"));
            Expect.Cell(issue.Cells[0], PileTables.Settings, 0, PileTables.LapLongitudinal);
        }

        [Fact]
        public void A_blank_spiral_lap_takes_48_bars()
        {
            var input = new Input { Preferences = Input.With(stock: 1000, lapSpiral: Blank) };
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 12, 150);

            Assert.Equal(48 * 12.0, Number(TooLong(input.Build(), "spiral"), "lap"));
        }

        [Fact]
        public void A_typed_lap_still_wins()
        {
            var input = new Input { Preferences = Input.With(stock: 1000, lapLong: 40) }.WithLongitudinal(0, 12000, 10, 20);

            Assert.Equal(40 * 20.0, Number(TooLong(input.Build(), "longitudinal"), "lap"));
        }

        /// <summary>
        /// A cage longer than a stock bar laps its runs, so the schedule a blank lap gives is the one its default typed
        /// gives, and differs from another lap's.
        /// </summary>
        [Theory]
        [InlineData(16, 48, 60)]
        [InlineData(25, 60, 48)]
        public void A_blank_longitudinal_lap_schedules_as_its_default_typed(double bar, double inBars, double other)
        {
            string blank = Longitudinal(LongCage(Input.With(lapLong: Blank), bar));

            Assert.Equal(Longitudinal(LongCage(Input.With(lapLong: inBars), bar)), blank);
            Assert.NotEqual(Longitudinal(LongCage(Input.With(lapLong: other), bar)), blank);
        }

        [Fact]
        public void A_blank_ring_lap_takes_48_bars_not_from_the_code()
        {
            string blank = Bars(new Input { Preferences = Input.With(lapRing: Blank) }.Build(), BarRole.Ring);

            Assert.Equal(Bars(new Input { Preferences = Input.With(lapRing: 48) }.Build(), BarRole.Ring), blank);
            Assert.NotEqual(Bars(new Input { Preferences = Input.With(lapRing: 40) }.Build(), BarRole.Ring), blank);
        }

        /// <summary>
        /// The ring's default has no minimum, as a typed ring lap has none: a T5 ring's 48Ø is 240 mm, under 300, and is kept.
        /// </summary>
        [Fact]
        public void A_blank_ring_lap_is_not_raised_to_the_minimum()
        {
            Input Rings(double lap)
            {
                var input = new Input { Preferences = Input.With(lapRing: lap) };
                input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 5, 2500);
                return input;
            }

            PileSchedule schedule = Rings(Blank).Build();

            Assert.Empty(schedule.Issues);
            Assert.Equal(Bars(Rings(48).Build(), BarRole.Ring), Bars(schedule, BarRole.Ring));
        }

        /// <summary>
        /// A blank spiral lap under 300 mm is raised to it: a T5 spiral's 48Ø is 240 mm, which K-03 would refuse typed, so it
        /// schedules as 60Ø, 300 mm, typed.
        /// </summary>
        [Fact]
        public void A_blank_spiral_lap_under_300_mm_is_raised_to_300_mm()
        {
            Input Spiral(double lap)
            {
                var input = new Input { Preferences = Input.With(lapSpiral: lap) };
                input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 5, 150);
                return input;
            }

            PileSchedule schedule = Spiral(Blank).Build();

            Assert.Empty(schedule.Issues);
            Assert.Equal(Bars(Spiral(60).Build(), BarRole.Spiral), Bars(schedule, BarRole.Spiral));
            Assert.Equal(PileRules.LapTooShort, Assert.Single(Spiral(48).Build().Issues).RuleId);
        }

        /// <summary>A T6 longitudinal bar's 48Ø is 288 mm: raised to 300 mm, it schedules as 50Ø typed.</summary>
        [Fact]
        public void A_blank_longitudinal_lap_under_300_mm_is_raised_to_300_mm()
        {
            PileSchedule schedule = LongCage(Input.With(lapLong: Blank), 6).Build();

            Assert.DoesNotContain(schedule.Issues, i => i.RuleId == PileRules.LapTooShort);
            Assert.Equal(Longitudinal(LongCage(Input.With(lapLong: 50), 6)), Bars(schedule, BarRole.Longitudinal));
        }

        /// <summary>
        /// #1357's probe: P1 with one longitudinal zone of T25, one spiral zone of T12 at 150 and no ring zone, its laps blank.
        /// Before #1368 its three blank laps were V-01 Errors and nothing was drawn.
        /// </summary>
        [Fact]
        public void The_probe_of_1357_with_blank_laps_gives_a_schedule()
        {
            var input = new Input { Preferences = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank) }
                .WithLongitudinal(0, 12000, 10, 25);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 12000, 12, 150);
            input.Rings.Clear();

            PileSchedule schedule = input.Build();

            Assert.DoesNotContain(schedule.Issues, i => i.Severity == IssueSeverity.Error);
            PileTypeSchedule type = Expect.Type(schedule, "P1");
            Assert.NotEmpty(Expect.Bars(type, BarRole.Longitudinal));
            Assert.NotEmpty(Expect.Bars(type, BarRole.Spiral));
        }

        /// <summary>P1 with a 20 m cage, longer than a 12 m stock bar, so its longitudinal runs are lapped.</summary>
        private static Input LongCage(PilePreferences settings, double bar)
        {
            var input = new Input { Preferences = settings }.WithLongitudinal(0, 20000, 10, bar);
            input.Types[0] = new PileTypeRow(0, "P1", 1000, 75, 20000, 2);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 20000, 10, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 20000, 16, 2500);
            input.Piles.Clear();
            return input;
        }

        private static string Longitudinal(Input input) => Bars(input.Build(), BarRole.Longitudinal);

        /// <summary>P1's bars of one role, each as bar, length, per pile, from and to, in mark order.</summary>
        private static string Bars(PileSchedule schedule, BarRole role)
        {
            return string.Join("; ", Expect.Bars(Expect.Type(schedule, "P1"), role).Select(b => string.Format(
                CultureInfo.InvariantCulture, "{0} {1} x{2} {3}-{4}", b.Bar, b.Length, b.PerPile, b.From, b.To)));
        }

        /// <summary>The one K-01 of a bar type, by its role's name.</summary>
        private static Issue TooLong(PileSchedule schedule, string role)
        {
            return Assert.Single(schedule.Issues, i => i.RuleId == PileRules.LapTooLong && i.Data["role"] == role);
        }

        private static double Number(Issue issue, string key)
        {
            return double.Parse(issue.Data[key], CultureInfo.InvariantCulture);
        }
    }
}
