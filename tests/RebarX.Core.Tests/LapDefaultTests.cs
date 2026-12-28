using System;
using System.Globalization;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    /// <summary>
    /// A blank lap takes ACI 318-25's (#1368, #1800); with no grade given, 48Ø for a longitudinal or spiral bar to 19 mm, 60Ø from
    /// 20 mm, and the small spiral bar's 48Ø for a ring, not from the code. A typed lap still wins.
    /// </summary>
    public class LapDefaultTests
    {
        private const double Blank = double.NaN;

        [Fact]
        public void Blank_laps_raise_no_issue_and_give_a_schedule()
        {
            PileSchedule schedule = new Input { Preferences = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank) }.Build();

            Expect.Only(schedule);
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

            Expect.Only(schedule);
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

            Expect.Only(schedule);
            Assert.Equal(Bars(Spiral(60).Build(), BarRole.Spiral), Bars(schedule, BarRole.Spiral));
            PileSchedule shorter = Spiral(48).Build();
            Expect.Single(shorter, PileRules.LapTooShort);
            Expect.Only(shorter, PileRules.LapTooShort);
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

        /// <summary>
        /// Where the bar size changes, T16 to T25, the larger bar's lap sets the lap: blank, that is the T25's 60Ø, as typed 60
        /// gives, and not 48Ø (#1409 gate, tests SHOULD-1).
        /// </summary>
        [Fact]
        public void A_blank_lap_at_a_size_change_takes_the_larger_bars_default()
        {
            string Schedule(double lap) => Longitudinal(new Input { Preferences = Input.With(lapLong: lap) }
                .WithLongitudinal(0, 6000, 10, 16, 6000, 12000, 10, 25));

            string blank = Schedule(Blank);

            Assert.Equal(Schedule(60), blank);
            Assert.NotEqual(Schedule(48), blank);
        }

        /// <summary>
        /// Bars added going down start one lap above their zone: blank, a T20's 60Ø, 1200 mm, so at 6000 - 1200 = 4800 (#1409
        /// gate, tests SHOULD-2).
        /// </summary>
        [Fact]
        public void Bars_added_with_a_blank_lap_start_one_default_lap_above_their_zone()
        {
            var input = new Input { Preferences = Input.With(lapLong: Blank) }.WithLongitudinal(0, 6000, 10, 20, 6000, 12000, 14, 20);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            Assert.Contains(Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal), b => b.From == 4800);
            Assert.DoesNotContain(Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal), b => b.From == 5200);
        }

        /// <summary>
        /// Bars that stop run one lap past their zone when BarsPastZoneChange is OneLap (#1500): blank, a T16's 48Ø, 768 mm,
        /// so to 6000 + 768 = 6768 (#1409 gate, tests SHOULD-3).
        /// </summary>
        [Fact]
        public void Bars_that_stop_with_a_blank_lap_run_one_default_lap_past_their_zone()
        {
            var input = new Input { Preferences = Input.With(lapLong: Blank, pastChange: BarsPastZoneChange.OneLap) }
                .WithLongitudinal(0, 6000, 14, 16, 6000, 12000, 10, 16);

            PileSchedule schedule = input.Build();

            Expect.Only(schedule, PileRules.BarsOutsideZone);
            Assert.Contains(Expect.Placed(Expect.Type(schedule, "P1"), BarRole.Longitudinal), b => b.To == 6768);
        }

        /// <summary>
        /// A T25 ring with a blank lap: its centre line, 830 - 2 x 20 - 25 mm across inside the T20 bars, plus 48 x 25 mm,
        /// rounded up to 25 mm. One bar diameter, 25 mm, is a whole rounding step, so 47Ø would differ (#1409 gate, SHOULD-4).
        /// </summary>
        [Fact]
        public void A_blank_ring_lap_is_48_bars_long_exactly()
        {
            var input = new Input { Preferences = Input.With(lapRing: Blank) };
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 12000, 25, 2500);

            ScheduleBar ring = Expect.Bars(Expect.Type(input.Build(), "P1"), BarRole.Ring).First();

            Assert.Equal(BarCutting.RoundUp(System.Math.PI * (830 - 2 * 20 - 25) + 48 * 25, 25), ring.Length);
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

        // ---- the rule in one public place (#1450): the schedule cuts with it, and sheet 2's notes print it ----------------

        [Theory]
        [InlineData(BarRole.Longitudinal, 19, 48, 912)]
        [InlineData(BarRole.Longitudinal, 20, 60, 1200)]
        [InlineData(BarRole.Longitudinal, 6, 48, 300)]   // 48 x 6 = 288, raised to K-03's 300 mm
        [InlineData(BarRole.Spiral, 12, 48, 576)]
        [InlineData(BarRole.Spiral, 6, 48, 300)]         // raised, as the longitudinal
        [InlineData(BarRole.Spiral, 19, 48, 912)]
        [InlineData(BarRole.Spiral, 20, 60, 1200)]       // the longitudinal's, a tie's Class B splice (#1800); 48 until #1527
        [InlineData(BarRole.Ring, 6, 48, 288)]           // a ring's has no minimum
        [InlineData(BarRole.Ring, 20, 48, 960)]          // nor a large-bar split
        public void A_blank_lap_is_the_code_s_in_bar_diameters_and_its_length_is_raised_to_300_mm_but_a_ring_s(
            BarRole role, double bar, double inBars, double length)
        {
            PilePreferences blank = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank);

            Assert.Equal(inBars, blank.LapInBars(role, bar));
            Assert.Equal(length, blank.LapLength(role, bar), 9);
        }

        [Theory]
        [InlineData(BarRole.Longitudinal, 40.5, 25, 1012.5)]
        [InlineData(BarRole.Longitudinal, 4, 25, 100)]    // typed: never raised; K-03 refuses it instead
        [InlineData(BarRole.Spiral, 30, 6, 180)]
        [InlineData(BarRole.Ring, 10, 6, 60)]
        public void A_typed_lap_is_its_value_times_the_bar_whatever_its_length(BarRole role, double typed, double bar, double length)
        {
            PilePreferences settings = Input.With(lapLong: role == BarRole.Longitudinal ? typed : 1,
                                                  lapSpiral: role == BarRole.Spiral ? typed : 2,
                                                  lapRing: role == BarRole.Ring ? typed : 3);

            Assert.Equal(typed, settings.LapInBars(role, bar));
            Assert.Equal(length, settings.LapLength(role, bar), 9);
        }

        [Fact]
        public void Each_bar_type_reads_its_own_lap()
        {
            PilePreferences settings = Input.With(lapLong: 41, lapSpiral: 52, lapRing: 63);

            Assert.Equal(41, settings.LapInBars(BarRole.Longitudinal, 20));
            Assert.Equal(52, settings.LapInBars(BarRole.Spiral, 20));
            Assert.Equal(63, settings.LapInBars(BarRole.Ring, 20));
        }

        [Fact]
        public void A_bar_type_RebarX_does_not_have_is_refused()
        {
            PilePreferences settings = Input.With();

            Assert.Equal("role", Assert.Throws<ArgumentOutOfRangeException>(() => settings.LapInBars((BarRole)3, 20)).ParamName);
            Assert.Equal("role", Assert.Throws<ArgumentOutOfRangeException>(() => settings.LapLength((BarRole)3, 20)).ParamName);
            PilePreferences blank = Input.With(lapLong: Blank, lapSpiral: Blank, lapRing: Blank);
            Assert.Equal("role", Assert.Throws<ArgumentOutOfRangeException>(() => blank.LapLength((BarRole)3, 20)).ParamName);
        }

        private static string Longitudinal(Input input) => Bars(input.Build(), BarRole.Longitudinal);

        /// <summary>P1's bars of one role, each as bar, length, per pile, from and to, in mark order.</summary>
        private static string Bars(PileSchedule schedule, BarRole role)
        {
            return string.Join("; ", Expect.Placed(Expect.Type(schedule, "P1"), role).Select(b => string.Format(
                CultureInfo.InvariantCulture, "{0} {1} x{2} {3}-{4}", b.Bar.Bar, b.Bar.Length, b.PerPile, b.From, b.To)));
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
