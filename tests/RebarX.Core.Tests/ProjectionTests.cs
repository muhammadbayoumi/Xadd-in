using System;
using System.Linq;
using mbi.rebarx.core;
using RebarX.Core.Tests.Support;
using Xunit;

namespace RebarX.Core.Tests
{
    public class ProjectionTests
    {
        private static Input Example(double bar, double value, int count = 20, int bundle = 1,
                                     string steel = null, string concrete = null, double embedment = 75)
        {
            var input = new Input
            {
                Preferences = new PilePreferences(12000, 40, 60, 40, 100, projection: value, embedment: embedment,
                                                  steelGrade: steel, concreteGrade: concrete, projectionUnit: ProjectionUnit.Millimetres)
            };
            input.Types[0] = new PileTypeRow(0, "P1", 1200, 100, 9000, 1);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, 9000, count, bar, bundle);
            input.Spiral[0] = new SpiralZoneRow(0, "P1", 0, 9000, 12, 150);
            input.Rings[0] = new RingZoneRow(0, "P1", 0, 9000, 20, 2000);
            input.Piles.Clear();
            return input;
        }

        [Theory]
        [InlineData(double.NaN, 75, 1128)]
        [InlineData(double.NaN, 150, 1128)]
        [InlineData(0, 75, 0)]
        [InlineData(743, 75, 743)]
        public void Blank_uses_development_length_above_cut_off_and_typed_mm_win(double value, double embedment, int mm)
        {
            var schedule = Example(25, value, embedment: embedment).Build();
            Assert.Equal(double.IsNaN(value), schedule.Issues.Any(i => i.RuleId == PileRules.AutomaticProjection));
            var type = schedule.Types.Single();
            Assert.Equal(-mm, type.Cages.First().From);
            Assert.All(type.Lines, line => Assert.Equal(-mm, line.Bars[0].From));
            Assert.Equal(9000 + Math.Ceiling(mm / 25d) * 25, Expect.Bars(type, BarRole.Longitudinal).Single().Length);
        }

        [Theory]
        [InlineData(12, 40, 1, 400, 1743)]
        [InlineData(20, 30, 1, 500, 1128)]
        [InlineData(8, 24, 3, 500, 1354)]
        [InlineData(12, 40, 1, 1000, 1743)]
        public void Added_bars_reaching_cut_off_use_one_physical_layout(int initial, int count, int bundle, int change, int length)
        {
            var input = Example(25, double.NaN);
            input.Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove, projection: double.NaN);
            input.Longitudinal[0] = new LongitudinalZoneRow(0, "P1", 0, change, initial, 25);
            input.Longitudinal.Add(new LongitudinalZoneRow(1, "P1", change, 9000, count, 25, bundle));
            var schedule = input.Build();
            var type = schedule.Types.Single();
            Assert.Equal(count, type.Lines.Count);
            Assert.All(type.Lines, l => Assert.Equal(-length, l.Bars.First().From));
            Assert.Single(Expect.Bars(type, BarRole.Longitudinal));
        }

        [Fact]
        public void Bars_added_below_cut_off_do_not_affect_development()
        {
            var input = Example(25, double.NaN).WithLongitudinal(0, 1001, 12, 25, 1001, 9000, 40, 25);
            input.Preferences = Input.With(addedStart: AddedBarsStart.OneLapAbove, projection: double.NaN);
            var lines = input.Build().Types.Single().Lines;
            Assert.Equal(12, lines.Count(l => l.Bars[0].From == -1128));
            Assert.Equal(28, lines.Count(l => l.Bars[0].From == 1));
        }

        [Theory]
        [InlineData(60, 1128, true)]
        [InlineData(40, 1743, false)]
        public void Returning_bars_at_the_head_use_the_actual_shared_length(int lap, int length, bool continuous)
        {
            var input = Example(25, double.NaN).WithLongitudinal(0, 200, 20, 25, 200, 700, 10, 25, 700, 9000, 20, 25);
            input.Preferences = Input.With(lapLong: lap, addedStart: AddedBarsStart.OneLapAbove, projection: double.NaN);
            var schedule = input.Build();
            Assert.Equal(continuous, schedule.Issues.Any(i => i.RuleId == PileRules.BarsContinue));
            var bars = schedule.Types.Single().Lines.SelectMany(l => l.Bars).ToList();
            Assert.Equal(continuous ? 20 : 30, bars.Count);
            Assert.All(bars, bar => Assert.Equal(-length, bar.From));
        }

        [Fact]
        public void Two_sizes_at_cut_off_do_not_take_credit_for_spacing_of_the_first_zone_alone()
        {
            var input = Example(25, double.NaN).WithLongitudinal(0, 500, 20, 25, 500, 9000, 20, 32);
            input.Types[0] = new PileTypeRow(0, "P1", 900, 100, 9000, 1);
            var type = input.Build().Types.Single();
            Assert.Equal(20, type.Lines.Count);
            Assert.All(type.Lines, l => Assert.Equal(new[] { -1743d, -2231d }, l.Bars.Select(b => b.From)));
        }

        [Theory]
        [InlineData(1200, IssueSeverity.Warning)]
        [InlineData(1228, IssueSeverity.Warning)]
        [InlineData(1500, IssueSeverity.Info)]
        public void Check_the_thinnest_cap_above_cut_off_without_shortening_the_bar(int thickness, IssueSeverity severity)
        {
            Input input = Example(25, double.NaN, embedment: 100);
            input.Caps.Add(new PileCapRow(0, "PC1", 1800));
            input.Caps.Add(new PileCapRow(1, "PC2", thickness));
            input.Piles.Add(new PileRow(0, "A1", "P1", 1000, 2000, -2, -11.1, cap: "PC1"));
            input.Piles.Add(new PileRow(1, "A2", "P1", 1003, 2000, -2, -11.1, cap: "PC2"));
            var schedule = input.Build();
            Issue notice = Expect.Single(schedule, PileRules.AutomaticProjection);
            Assert.Equal(severity, notice.Severity);
            if (severity == IssueSeverity.Warning)
                Assert.Equal((thickness - 100).ToString(System.Globalization.CultureInfo.InvariantCulture), notice.Data["available"]);
            Assert.Equal(-1128, schedule.Types.Single().Lines.First().Bars[0].From);
        }

        [Fact]
        public void Unknown_materials_are_reported_even_with_all_splices_typed()
        {
            var schedule = Example(25, double.NaN, steel: "unknown", concrete: "unknown").Build();
            Expect.Single(schedule, PileRules.SteelGradeUnknown);
            Expect.Single(schedule, PileRules.ConcreteGradeUnusable);
            Assert.Equal("1128", Expect.Single(schedule, PileRules.AutomaticProjection).Data["length"]);
        }

        [Theory]
        [InlineData(8, null, "C80/95", 300)]
        [InlineData(16, null, null, 585)]
        [InlineData(20, null, null, 903)]
        [InlineData(25, "420", "C25/30", 1236)]
        [InlineData(25, "B500B", "C40/50", 1337)]
        [InlineData(25, "420", "C80/95", 745)]
        public void Automatic_projection_uses_materials_without_the_class_B_splice_factor(int diameter, string steel,
                                                                                         string concrete, int mm)
        {
            var schedule = Example(diameter, double.NaN, steel: steel, concrete: concrete).Build();
            Assert.Equal(-mm, schedule.Types.Single().Lines.First().Bars[0].From);
        }

        [Theory]
        [InlineData(40, 1, 1743)] // clear spacing below twice the bar diameter
        [InlineData(24, 3, 1354)] // 8 bundles, individual development increased by 20 percent
        [InlineData(60, 3, 2092)] // bundle spacing checked with the equivalent diameter
        public void Development_checks_spacing_and_bundle_size(int count, int bundle, int mm)
        {
            var type = Example(25, double.NaN, count, bundle).Build().Types.Single();
            Assert.All(type.Lines, line => Assert.Equal(-mm, line.Bars[0].From));
        }
    }
}
