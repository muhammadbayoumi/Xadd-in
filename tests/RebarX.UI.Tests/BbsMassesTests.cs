using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The BBS sheet's mass tables (plan #310, part R3, task 3): by bar size over the bars written, and by pile type with a
    /// row for each type left out (#310 issuecomment-7651189388, answer 1). Every schedule is built through the core's
    /// public API, and each test's input stands beside it.
    /// </summary>
    public class BbsMassesTests
    {
        [Fact]
        public void The_columns_are_in_order_with_their_kinds_and_formats()
        {
            Assert.Equal(new[] { "Type and size Text @", "Mass Number #,##0.0" },
                         BbsMasses.BySizeColumns.Select(c => c.Header + " " + c.Kind + " " + c.NumberFormat));
            Assert.Equal(new[] { "Member Text @", "No. of members Number #,##0", "Mass per pile Number #,##0.0", "Mass Number #,##0.0", "Not calculated Text @" },
                         BbsMasses.ByTypeColumns.Select(c => c.Header + " " + c.Kind + " " + c.NumberFormat));
        }

        [Fact]
        public void Masses_by_size_sum_the_bars_written_by_diameter()
        {
            // Sixteen longitudinal bars each: P2's are size 20; every other bar of P1 and P2 is size 16, so the 16 sums bars of both types.
            PileSchedule schedule = Schedule(2,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 16, 150), new SpiralZoneRow(1, "P2", 0, 12000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) });
            Assert.Empty(Cutting.ButNotices(schedule.Issues));
            List<ScheduleBar> bars = schedule.Types.SelectMany(t => t.Bars).ToList();
            double kg16 = Printed(bars.Where(b => b.Bar == 16)), kg20 = Printed(bars.Where(b => b.Bar == 20));
            Assert.Equal(2, bars.Where(b => b.Bar == 16).Select(b => b.Type).Distinct().Count());

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).BySize;

            Assert.Equal("RebarX_MassBySize", table.Name);
            Assert.Equal(new[] { "H16", "H20" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(new[] { kg16, kg20 }, table.Rows.Select(r => r[1].Number));
            Assert.Equal("Total", table.TotalRow[0].Text);
            Assert.Equal(BbsSchedule.Kg(kg16 + kg20), table.TotalRow[1].Number);
        }

        [Fact]
        public void A_type_left_out_adds_nothing_to_the_masses_by_size()
        {
            // P2 has no Diameter (V-01), so P2 is left out; P1 is whole. Every bar of both is size 16.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", double.NaN, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 16, 150), new SpiralZoneRow(1, "P2", 0, 12000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) });
            PileTypeSchedule p1 = schedule.Types.Single(t => t.Mark == "P1");

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "H16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(Printed(p1.Bars), table.Rows.Single()[1].Number);
            Assert.Equal("Total written", table.TotalRow[0].Text);
            Assert.Equal(Printed(p1.Bars), table.TotalRow[1].Number);
        }

        [Fact]
        public void Masses_by_type_keep_a_row_for_each_type_with_the_rules_that_left_bars_out()
        {
            // P1 is whole. P2's ring zone has no size (V-01) and its spiral zone stops at 6000 of a 12000 cage (Z-01), so its
            // main bars and the 6000 mm spiral are weighed. P3 has no Diameter (V-01) and no zone (Z-02), so it is left out. Two piles of each.
            PileSchedule schedule = Schedule(2,
                new[]
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null),
                    new PileTypeRow(2, "P3", double.NaN, 75, 12000, null),
                },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 6000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 0, 2500) });
            PileTypeSchedule p1 = schedule.Types.Single(t => t.Mark == "P1"), p2 = schedule.Types.Single(t => t.Mark == "P2");
            Assert.Equal(new[] { BarRole.Longitudinal, BarRole.Spiral }, p2.Bars.Select(b => b.Role).Distinct());
            Assert.Equal(6000, p2.Placements.Where(b => b.Role == BarRole.Spiral).Max(b => b.To));

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType;

            Assert.Equal("RebarX_MassByType", table.Name);
            Assert.Equal(new[]
            {
                new[] { CellValue.FromText("P1"), CellValue.FromNumber(2), CellValue.FromNumber(BbsSchedule.Kg(Printed(p1.Bars) / 2)), CellValue.FromNumber(Printed(p1.Bars)), CellValue.Empty },
                new[] { CellValue.FromText("P2"), CellValue.FromNumber(2), CellValue.FromNumber(BbsSchedule.Kg(Printed(p2.Bars) / 2)), CellValue.FromNumber(Printed(p2.Bars)), CellValue.FromText("V-01") },
                new[] { CellValue.FromText("P3"), CellValue.FromNumber(2), CellValue.Empty, CellValue.Empty, CellValue.FromText("V-01, Z-02") },
            }, table.Rows);
            Assert.Equal(new[] { CellValue.FromText("Total written"), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(BbsSchedule.Kg(Printed(p1.Bars) + Printed(p2.Bars))), CellValue.Empty },
                         table.TotalRow);
        }

        [Theory]
        // One pile: Mass per pile reads the Mass itself.
        [InlineData(1, 16, 16, 12)]
        // Two piles: the Mass over 2 is half a tenth here, and prints half up.
        [InlineData(2, 12, 25, 10)]
        // Three piles: the Mass over 3, as printed, need not multiply back to the Mass; the owner's answer A takes that (#1449).
        [InlineData(3, 12, 25, 10)]
        public void Mass_per_pile_is_the_type_s_mass_over_its_pile_count_as_printed(int piles, int bars, double size, double spiral)
        {
            // P1, piles of 1000 mm: one longitudinal, one spiral and one ring zone. In each case the unrounded mass of one pile
            // prints otherwise than the Mass over the count (the NotEqual below), so the case tells the owner's rule from the one
            // it replaces (#1449: 177.1 kg per pile beside a Mass of 177.0 kg, with one pile).
            PileSchedule schedule = Schedule(piles,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, bars, size) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, spiral, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Empty(Cutting.ButNotices(schedule.Issues));
            PileTypeSchedule type = schedule.Types.Single();
            Assert.NotEqual(BbsSchedule.Kg(type.KgPerPile), BbsSchedule.Kg(Printed(type.Bars) / piles));

            IReadOnlyList<CellValue> row = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType.Rows.Single();

            Assert.Equal(Printed(type.Bars), row[3].Number);
            Assert.Equal(BbsSchedule.Kg(row[3].Number / piles), row[2].Number);
            // The by-type table and every other place that shows the two read them from the same two methods.
            Assert.Equal(new double?[] { row[3].Number, row[2].Number }, new[] { BbsMasses.TypeKg(type), BbsMasses.KgPerPile(type) });
        }

        [Fact]
        public void A_type_of_no_pile_shows_no_mass_per_pile_beside_its_mass_of_zero()
        {
            // P1 types a count of 0, and no pile stands for it: Warnings only, so its bars are written, 0 kg in all, while one
            // pile of it would weigh more. With no pile to share the Mass among, Mass per pile is an empty cell, the owner's (–) (#1449).
            PileSchedule schedule = Schedule(0,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 0) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Equal(new[] { PileRules.TypeWithoutPiles + " Warning", PileRules.TransverseAboveToe + " Warning" }, schedule.Issues.Select(i => i.RuleId + " " + i.Severity));
            PileTypeSchedule type = schedule.Types.Single();
            Assert.True(type.KgPerPile > 0);

            IReadOnlyList<CellValue> row = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType.Rows.Single();

            Assert.Equal(new[] { CellValue.FromText("P1"), CellValue.FromNumber(0), CellValue.Empty, CellValue.FromNumber(0), CellValue.Empty }, row);
            Assert.Null(BbsMasses.KgPerPile(type));
        }

        [Fact]
        public void Two_diameters_that_print_alike_share_one_row_by_size()
        {
            // P2's longitudinal bars are 16.000000000000004, which prints "H16" as P1's 16 does; every other bar is size 10.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 16.000000000000004) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 10, 2500), new RingZoneRow(1, "P2", 0, 12000, 10, 2500) });
            Assert.Empty(Cutting.ButNotices(schedule.Issues));
            double kg16 = Printed(schedule.Types.SelectMany(t => t.Bars).Where(b => b.Bar > 15));

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "H10", "H16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(kg16, table.Rows[1][1].Number);
        }

        [Fact]
        public void A_type_left_out_with_no_piles_has_an_empty_count()
        {
            // P1 has no piles and no Diameter (V-01), so it is left out with a count of 0.
            PileSchedule schedule = Schedule(0,
                new[] { new PileTypeRow(0, "P1", double.NaN, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Equal(0, schedule.Types.Single().Piles);

            IReadOnlyList<CellValue> row = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType.Rows.Single();

            Assert.Equal("P1", row[0].Text);
            Assert.Equal(CellKind.Empty, row[1].Kind);
        }

        [Fact]
        public void A_Warning_alone_leaves_the_totals_reading_total()
        {
            // P1 types 3 piles while its one pile counts it: a Warning, and no Error.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 3) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Equal(new[] { PileRules.TypedCountDiffers }, schedule.Issues.Select(i => i.RuleId));
            Assert.All(schedule.Issues, i => Assert.Equal(IssueSeverity.Warning, i.Severity));

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Equal(new[] { "Total", "Total" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void A_Warning_that_leaves_a_value_out_makes_the_totals_read_total_written()
        {
            // P1 types 2.5 piles while its one pile counts it: the typed count is refused, and blocks nothing.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 2.5) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Equal(IssueSeverity.Warning, schedule.Issues.Single(i => i.RuleId == PileRules.ValueImpossible).Severity);

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Equal("P1", masses.ByType.Rows.Single()[0].Text);
            Assert.Equal(new[] { "Total written", "Total written" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void A_type_written_without_its_rings_names_the_rule_beside_its_mass()
        {
            // P1's ring zone has no size (V-01): its other bars are weighed, and the total says it is partial (#1839).
            PileSchedule schedule = Schedule(2,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500) });

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType;

            IReadOnlyList<CellValue> row = table.Rows.Single();
            Assert.Equal("P1 2 V-01", row[0].Text + " " + row[1].Number + " " + row[4].Text);
            Assert.Equal(Printed(schedule.Types.Single().Bars), row[3].Number);
            Assert.Equal("Total written", table.TotalRow[0].Text);
        }

        [Fact]
        public void A_pile_count_that_cannot_be_used_shows_no_count_and_names_its_rule()
        {
            // No pile names P1, and it types 2.5: 0 piles, which nobody typed.
            PileSchedule schedule = Schedule(0,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 2.5, 75) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new RingZoneRow[0]);

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType;

            IReadOnlyList<CellValue> row = table.Rows.Single();
            Assert.Equal((CellKind.Empty, "V-01"), (row[1].Kind, row[4].Text));
            Assert.Equal("Total written", table.TotalRow[0].Text);
            // One pile's mass is the one a type of one pile reads; the mass for all its piles is empty, never 0.
            PileSchedule one = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new RingZoneRow[0]);
            Assert.True(row[2].Number > 0);
            Assert.Equal(BbsMasses.KgPerPile(one.Types.Single()), row[2].Number);
            Assert.Equal(CellKind.Empty, row[3].Kind);
            BbsSchedule bbs = BbsSchedule.Of(schedule);
            Assert.All(BbsMasses.Of(bbs).BySize.Rows, size => Assert.Equal(CellKind.Empty, size[1].Kind));
            Assert.NotEmpty(bbs.Table.Rows);
            // The schedule's row: No. of members, Total no. and Mass empty, No. in each and Length there.
            Assert.All(bbs.Table.Rows, bar => Assert.Equal(
                new[] { CellKind.Empty, CellKind.Number, CellKind.Empty, CellKind.Number, CellKind.Empty },
                new[] { bar[3].Kind, bar[4].Kind, bar[5].Kind, bar[6].Kind, bar[11].Kind }));
        }

        [Fact]
        public void A_value_that_is_only_replaced_leaves_the_totals_reading_total()
        {
            // A stock length of 0: 12000 is used, and nothing is left out (#1839).
            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(PileInput.Read(Example.Workbook(Example.SettingsWithStock(0)))));

            Assert.Equal(new[] { "Total", "Total" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void A_platform_error_makes_the_totals_read_total_written()
        {
            // Two piles share the mark A1: the platform's repeated key is an Error, though the core's P-01 is a Warning and
            // every type is written.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.575));
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(Example.Workbook(piles)));
            Assert.True(bbs.Schedule.IsComplete);

            BbsMasses masses = BbsMasses.Of(bbs);

            Assert.Equal(new[] { "Total written", "Total written" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void No_type_written_leaves_no_total_by_size_and_a_total_of_zero_by_type()
        {
            // P1 has no Diameter (V-01), so none of its bars can be made.
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "P1", double.NaN, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -14.575) });
            PileSchedule schedule = PileSchedule.Build(project);

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Empty(masses.BySize.Rows);
            Assert.Equal(new[] { "P1 V-01" }, masses.ByType.Rows.Select(r => r[0].Text + " " + r[4].Text));
            Assert.Null(masses.BySize.TotalRow);
            Assert.Equal("Total written 0", masses.ByType.TotalRow[0].Text + " " + masses.ByType.TotalRow[3].Number);
        }

        [Fact]
        public void A_project_of_no_type_leaves_both_tables_without_a_total_row()
        {
            // No row in any table: the schedule holds no type, so neither table has a row.
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100, maxLiftedCageLength: Example.AnyCage), new PileTypeRow[0], new LongitudinalZoneRow[0],
                                          new SpiralZoneRow[0], new RingZoneRow[0], new PileRow[0]);

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(PileSchedule.Build(project)));

            Assert.Equal(new object[] { 0, null, 0, null },
                         new object[] { masses.BySize.Rows.Count, masses.BySize.TotalRow, masses.ByType.Rows.Count, masses.ByType.TotalRow });
        }

        [Fact]
        public void A_null_bbs_is_refused()
        {
            Assert.Equal("bbs", Assert.Throws<ArgumentNullException>(() => BbsMasses.Of(null)).ParamName);
        }

        /// <summary>
        /// A schedule of the types and zones given, with <paramref name="piles"/> piles of each type row, under preferences the
        /// core takes. Linear in the types and piles.
        /// </summary>
        [Fact]
        public void Every_total_is_the_sum_of_its_rows_as_printed()
        {
            // The model's example P1 (tools/rebarx/pile_model.py, example-p1, 24 piles), lengths up to 25 mm (#670), the bars
            // that stop ending at their zone (#1500), and the second zone's spiral running one lap up past the change (#1214):
            // its last bar is 4950 long, not 4225. H12 is 2045.5 + 215.2 + 7415.0 + 105.5.
            PileSchedule schedule = PileSchedule.Build(Example.InCode());
            Assert.Equal(Example.ModelKgTotal, schedule.KgTotal, 6);
            BbsSchedule bbs = BbsSchedule.Of(schedule);
            BbsMasses masses = BbsMasses.Of(bbs);

            decimal column = bbs.Table.Rows.Sum(r => (decimal)r[11].Number);
            Assert.Equal(39563.7m, column);
            Assert.Equal(new[] { "H12 9781.2", "H20 2500.7", "H25 27281.8" },
                         masses.BySize.Rows.Select(r => r[0].Text + " " + ((decimal)r[1].Number).ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(39563.7, masses.BySize.TotalRow[1].Number);
            Assert.Equal(39563.7, masses.ByType.Rows.Single()[3].Number);
            Assert.Equal(39563.7, masses.ByType.TotalRow[3].Number);
        }

        /// <summary>Both tables and the A1 sheet's summary name the smallest bar first, 8 before 10 and 20, not as text sorts them (#1711).</summary>
        [Fact]
        public void The_sizes_run_from_the_smallest_bar_an_8_mm_spiral_first()
        {
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 8, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 10, 2500) });

            var sizes = new[] { "H8", "H10", "H20" };
            Assert.Equal(sizes, BbsMasses.Of(BbsSchedule.Of(schedule)).BySize.Rows.Select(r => r[0].Text));
            Assert.Equal(sizes, BbsMasses.SummaryOf(schedule.Types.Single()).Sizes.Select(s => s.Size));
        }

        /// <summary>Both totals sum the printed rows: on two piles the unrounded masses would print 1288.2 (#1811).</summary>
        [Fact]
        public void A_total_is_the_printed_rows_sum_and_not_the_unrounded_mass()
        {
            PileSchedule schedule = OneType(2, null);
            Assert.Equal(1288.2, BbsSchedule.Kg(schedule.KgTotal));

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Equal(new[] { 1288.1, 1288.1 }, new[] { masses.BySize.TotalRow[1].Number, masses.ByType.TotalRow[3].Number });
        }

        [Fact]
        public void No_row_or_total_keeps_a_sums_float_noise()
        {
            // Twelve types of differing bars, three piles each: the rows and totals each add many tenths, which in binary leave
            // noise (0.1 + 0.2 is 0.30000000000000004); each is put back to the value printed, so a cell read whole matches it.
            int[] sizes = { 16, 20, 25, 32 };
            var marks = Enumerable.Range(1, 12).Select(i => "P" + i).ToArray();
            PileSchedule schedule = Schedule(3,
                marks.Select((m, i) => new PileTypeRow(i, m, 900 + 50 * i, 75, 12000, null)).ToArray(),
                marks.Select((m, i) => new LongitudinalZoneRow(i, m, 0, 12000, 10 + i, sizes[i % 4])).ToArray(),
                marks.Select((m, i) => new SpiralZoneRow(i, m, 0, 12000, 10 + 2 * (i % 2), 100 + 10 * i)).ToArray(),
                marks.Select((m, i) => new RingZoneRow(i, m, 0, 12000, 16, 2000 + 100 * i)).ToArray());
            // Their ring spacings, 2,000 to 3,100, leave some cages less than half a gap over (#298).
            Assert.All(Cutting.ButNotices(schedule.Issues), i => Assert.Equal(PileRules.CageEndRingLeftOut, i.RuleId));

            AssertAllPrinted(BbsMasses.Of(BbsSchedule.Of(schedule)));
            AssertAllPrinted(BbsMasses.Of(BbsSchedule.Of(PileSchedule.Build(Example.InCode()))));
        }

        [Fact]
        public void A_mass_prints_half_up_to_a_tenth_as_Excel_shows_it()
        {
            // 0.15 is stored as 0.1499999…; Excel shows 0.2, and so does the sheet. 0.05 and 2.25 are halves too.
            // 2.2499999999999996 is a half within Excel's 15 significant digits: Excel shows 2.3, where rounding the double gives 2.2.
            Assert.Equal(new[] { 0.2, 0.1, 2.3, 0.0, 1234.6, 2.3 },
                         new[] { 0.15, 0.05, 2.25, 0.04999, 1234.56, 2.2499999999999996 }.Select(BbsSchedule.Kg));
        }

        [Fact]
        public void A_mass_per_pile_is_the_mass_over_the_count_rounded_as_every_mass_is()
        {
            // 501.9 ÷ 6 is stored as 83.6499999…, which is 83.65 within Excel's 15 significant digits: it prints 83.7, where
            // rounding the double or rounding half to even gives 83.6. 1822.1 ÷ 2 is 911.05 and prints 911.1, where half to even
            // gives 911.0. 1000.0 ÷ 3 prints 333.3, which multiplies back to 999.9: the owner's answer A takes that (#1449). One
            // pile reads the Mass itself, and no pile gives no Mass per pile.
            Assert.Equal(new double?[] { 83.7, 911.1, 333.3, 177.0, null, null },
                         new[]
                         {
                             BbsMasses.KgPerPile(501.9, 6), BbsMasses.KgPerPile(1822.1, 2), BbsMasses.KgPerPile(1000.0, 3),
                             BbsMasses.KgPerPile(177.0, 1), BbsMasses.KgPerPile(0.0, 0), BbsMasses.KgPerPile(474.7, 0),
                         });
        }

        [Fact]
        public void A_null_type_is_refused()
        {
            Assert.Equal(new[] { "type", "type" }, new[]
            {
                Assert.Throws<ArgumentNullException>(() => BbsMasses.TypeKg(null)).ParamName,
                Assert.Throws<ArgumentNullException>(() => BbsMasses.KgPerPile(null)).ParamName,
            });
        }

        [Fact]
        public void The_masses_the_A1_sheet_prints_for_CS_09_type_C_are_the_page_s()
        {
            // The figures are those the owner agreed on #788's
            // page, rev 4, which ran before #1500: the bars that stop run one lap past their zone; C-05 and the sums
            // are since #1561, whose first turn sits 75 mm below the head; C-07, the lower spiral's last bar, is 575 mm longer
            // since #1214, for the 576 mm lap it runs up past the change.
            PileTypeSchedule type = Cs09C(BarsPastZoneChange.OneLap);

            Assert.Equal(new[]
            {
                "C-01 46.24 832.3", "C-02 40.46 485.5", "C-03 15.41 92.5", "C-04 10.65 117.2",
                "C-05 6.48 6.5", "C-06 10.65 319.6", "C-07 9.74 9.7", "C-08 9.86 108.5",
            }, type.Bars.Select(b => b.Mark + " " + Text(BbsMasses.BarKg(b)) + " " + Text(BbsMasses.BarsKgPerPile(b))));
            Assert.Equal(new[] { "H12 453 3624.2", "H20 108.5 868.1", "H25 1410.3 11282.6", "Total 1971.8 15774.9" }, Summary(type));
        }

        [Fact]
        public void The_summary_s_mass_per_pile_is_the_printed_rows_sum_and_not_the_unrounded_mass()
        {
            // CS-09's type C with the bars that stop ending at their zone, today's default: C-03 is shorter. The eight printed rows add
            // to 1937.1, while one pile's unrounded mass, and the type's Mass over its 8 piles, print 1937.2.
            PileTypeSchedule type = Cs09C(BarsPastZoneChange.None);
            Assert.Equal(new double?[] { 1937.2, 1937.2 }, new[] { BbsSchedule.Kg(type.KgPerPile), BbsMasses.KgPerPile(type) });

            Assert.Equal(new[] { "H12 453 3624.2", "H20 108.5 868.1", "H25 1375.6 11005.2", "Total 1937.1 15497.5" }, Summary(type));
        }

        [Fact]
        public void A_mark_s_mass_per_pile_is_rounded_once_from_its_unrounded_mass()
        {
            // The 18 full bars share C-01. Dividing the printed two-pile masses by two
            // would round these to 832.4 and 9.8 instead of 832.3 and 9.7.
            Dictionary<string, ScheduleBar> bars = Cs09C(BarsPastZoneChange.None, 2).Bars.ToDictionary(b => b.Mark);

            Assert.Equal(new[] { 1664.7, 19.5 }, new[] { BbsSchedule.Kg(bars["C-01"].KgTotal), BbsSchedule.Kg(bars["C-07"].KgTotal) });
            Assert.Equal(new double?[] { 832.3, 9.7 }, new[] { BbsMasses.BarsKgPerPile(bars["C-01"]), BbsMasses.BarsKgPerPile(bars["C-07"]) });
        }

        /// <summary>#1513's case CS-09, its type C alone, under BS 8666:2020; 8 piles, as the case has, unless given. Its laps
        /// are typed, 60, 48 and 48, as the page took them: blank, they now follow its B500B and C35/45 (#1527, #1800).</summary>
        private static PileTypeSchedule Cs09C(BarsPastZoneChange past, int piles = 8)
        {
            return PileSchedule.Build(new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 75, projection: 40, embedment: 75, bottomCover: double.NaN,
                                    barShapeReference: BarShapeReference.Bs8666Of2020, concreteGrade: "C35/45", steelGrade: "B500B",
                                    barsPastZoneChange: past, maxLiftedCageLength: Example.AnyCage),
                new[] { new PileTypeRow(0, "C", 1200, null, 20000, null) },
                new[] { new LongitudinalZoneRow(0, "C", 0, 12000, 18, 25), new LongitudinalZoneRow(1, "C", 12000, 20000, 12, 25) },
                new[] { new SpiralZoneRow(0, "C", 0, 4000, 12, 100), new SpiralZoneRow(1, "C", 4000, 20000, 12, 150) },
                new[] { new RingZoneRow(0, "C", 0, 20000, 20, 2000) },
                Enumerable.Range(0, piles).Select(i => new PileRow(i, "C-" + (i + 1), "C", 40 + 3.6 * (i % 4), 3.6 * (i / 4), -2.0, -22.075, cap: "PC-C")),
                new[] { new PileCapRow(0, "PC-C", 1500) })).Types.Single();
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(7)]
        public void The_summary_sums_the_rows_as_printed(int piles)
        {
            PileTypeSchedule type = OneType(piles, null).Types.Single();
            Assert.Equal(piles, type.Piles);
            BbsTypeSummary summary = BbsMasses.SummaryOf(type);

            // A checker's sums, in decimal, of the printed cells.
            Assert.Equal(new[] { "H10", "H16", "H20" }, summary.Sizes.Select(s => s.Size));
            foreach (BbsSummaryMass size in summary.Sizes)
                AssertAddsUp(type.Bars.Where(b => "H" + b.Bar == size.Size), size);
            AssertAddsUp(type.Bars, summary.Total);

            // With one pile a pile's masses are the type's.
            if (piles == 1) Assert.Equal(summary.Total.Kg, summary.Total.KgPerPile);
        }

        [Fact]
        public void A_mark_of_no_pile_shows_one_bar_s_mass_and_no_mass_per_pile()
        {
            PileTypeSchedule type = OneType(0, 0).Types.Single();
            Assert.Equal(0, type.Piles);

            Assert.NotEmpty(type.Bars);
            Assert.All(type.Bars, b => Assert.Null(BbsMasses.BarsKgPerPile(b)));
            Assert.All(type.Bars, b => Assert.Equal(BbsMasses.BarKg(b.Length / 1000.0 * b.KgPerMetre), BbsMasses.BarKg(b)));
            Assert.All(type.Bars, b => Assert.True(BbsMasses.BarKg(b) > 0));
            Assert.Equal(new[] { "H10 - 0", "H16 - 0", "H20 - 0", "Total - 0" }, Summary(type));
        }

        [Fact]
        public void A_size_in_two_types_is_summed_in_each_type_alone_over_its_own_piles()
        {
            // P1 and P2 hold the same bars, 3 and 5 piles typed, so each size and each bar's masses stand in both types.
            PileSchedule both = Schedule(0,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 3), new PileTypeRow(1, "P2", 1000, 75, 12000, 5) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 16, 2500) });
            Assert.Equal(new[] { 3, 5 }, both.Types.Select(t => t.Piles));

            Assert.Equal(Summary(OneType(0, 3).Types.Single()), Summary(both.Types[0]));
            Assert.Equal(Summary(OneType(0, 5).Types.Single()), Summary(both.Types[1]));
            Assert.Equal(both.Types[0].Bars.Select(BbsMasses.BarsKgPerPile), both.Types[1].Bars.Select(BbsMasses.BarsKgPerPile));
            Assert.NotEqual(BbsMasses.SummaryOf(both.Types[0]).Total.Kg, BbsMasses.SummaryOf(both.Types[1]).Total.Kg);
        }

        [Fact]
        public void One_bar_s_mass_prints_half_up_to_a_hundredth()
        {
            // 2.675 is stored as 2.67499999…, a half within Excel's 15 significant digits; 0.125 is a half exactly, which half to even
            // takes down. 1.8749999999999998 is 1.875 in those 15 digits, and a rounding that skips decimal takes it down (#1711).
            Assert.Equal(new[] { 2.68, 0.13, 46.24, 0.0, 1.88 }, new[] { 2.675, 0.125, 46.2403, 0.0049, 1.8749999999999998 }.Select(BbsMasses.BarKg));
        }

        [Fact]
        public void A_null_bar_or_type_has_no_masses_to_print()
        {
            Assert.Equal(new[] { "bar", "bar", "type" }, new[]
            {
                Assert.Throws<ArgumentNullException>(() => BbsMasses.BarKg(null)).ParamName,
                Assert.Throws<ArgumentNullException>(() => BbsMasses.BarsKgPerPile(null)).ParamName,
                Assert.Throws<ArgumentNullException>(() => BbsMasses.SummaryOf(null)).ParamName,
            });
        }

        /// <summary>The figure is the sum of the bars' printed cells, exactly as a checker adds them.</summary>
        private static void AssertAddsUp(IEnumerable<ScheduleBar> bars, BbsSummaryMass figure)
        {
            Assert.Equal((double)bars.Sum(b => (decimal)BbsSchedule.Kg(b.KgTotal)), figure.Kg);
            Assert.Equal((double)bars.Sum(b => (decimal)BbsSchedule.Kg(b.KgTotal / b.Piles)), figure.KgPerPile);
        }

        /// <summary>The summary's columns as text: the size or Total, the mass per pile or a dash, and the mass of all the piles.</summary>
        private static IEnumerable<string> Summary(PileTypeSchedule type)
        {
            BbsTypeSummary summary = BbsMasses.SummaryOf(type);
            return summary.Sizes.Concat(new[] { summary.Total }).Select(s => (s.Size ?? "Total") + " " + Text(s.KgPerPile) + " " + Text(s.Kg)).ToList();
        }

        private static string Text(double? kg) => kg.HasValue ? kg.Value.ToString("R", CultureInfo.InvariantCulture) : "-";

        /// <summary>P1 alone: sizes 20, 10 and 16, on <paramref name="rows"/> pile rows or, with none, the count typed.</summary>
        private static PileSchedule OneType(int rows, double? typed) => Schedule(rows,
            new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, typed) },
            new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
            new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
            new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });

        /// <summary>Every mass in both tables, total rows included, is a value as printed, with no sum's float noise left in it.</summary>
        private static void AssertAllPrinted(BbsMasses masses)
        {
            var cells = masses.BySize.Rows.Concat(new[] { masses.BySize.TotalRow }).Where(r => r != null).Select(r => r[1])
                .Concat(masses.ByType.Rows.Concat(new[] { masses.ByType.TotalRow }).Where(r => r != null).SelectMany(r => new[] { r[2], r[3] }))
                .Where(c => c.Kind == CellKind.Number).Select(c => c.Number).ToList();
            Assert.NotEmpty(cells);
            Assert.All(cells, kg => Assert.Equal(BbsSchedule.Kg(kg), kg));
        }

        private static double Printed(IEnumerable<ScheduleBar> bars) => BbsSchedule.Kg(bars.Sum(b => BbsSchedule.Kg(b.KgTotal)));

        private static PileSchedule Schedule(int piles, PileTypeRow[] types, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings)
        {
            var rows = new List<PileRow>();
            foreach (PileTypeRow type in types)
            {
                for (int i = 0; i < piles; i++)
                    rows.Add(new PileRow(rows.Count, "A" + (rows.Count + 1), type.Mark, 1000.0 + 3.6 * rows.Count, 2000.0, -2.5, -14.575));
            }
            // BS 8666:2005, the edition the cases were chosen under (#1449): under 2020 the rings' 25 mm more (#1555) makes the
            // Mass over two and three piles print as one pile's unrounded mass, and the cases no longer tell the rules apart.
            var preferences = new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: BarShapeReference.Bs8666Of2005, maxLiftedCageLength: Example.AnyCage);
            return PileSchedule.Build(new PileProject(preferences, types, longitudinal, spiral, rings, rows));
        }
    }
}
