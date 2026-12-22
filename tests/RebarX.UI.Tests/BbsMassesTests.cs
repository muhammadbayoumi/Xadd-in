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
            Assert.Equal(new[] { "Type and size Text @", "Mass Number 0.0" },
                         BbsMasses.BySizeColumns.Select(c => c.Header + " " + c.Kind + " " + c.NumberFormat));
            Assert.Equal(new[] { "Member Text @", "No. of members Number 0", "Mass per pile Number 0.0", "Mass Number 0.0", "Not calculated Text @" },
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
            Assert.Empty(schedule.Issues);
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
            // P2's ring zone has no size (V-01), so P2 is left out; P1 is whole. Every bar of both is size 16.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 16, 150), new SpiralZoneRow(1, "P2", 0, 12000, 16, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 0, 2500) });
            PileTypeSchedule p1 = schedule.Types.Single(t => t.Mark == "P1");

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "H16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(Printed(p1.Bars), table.Rows.Single()[1].Number);
            Assert.Equal("Total written", table.TotalRow[0].Text);
            Assert.Equal(Printed(p1.Bars), table.TotalRow[1].Number);
        }

        [Fact]
        public void Masses_by_type_keep_a_row_for_each_type_left_out()
        {
            // P1 is whole. P2's ring zone has no size (V-01) and its spiral zone stops at 6000 of a 12000 cage (Z-01). P3 is
            // and P4 are each typed twice (V-03), so the core builds neither. Two piles of each type row.
            PileSchedule schedule = Schedule(2,
                new[]
                {
                    new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null),
                    new PileTypeRow(2, "P3", 1000, 75, 12000, null), new PileTypeRow(3, "P3", 1000, 75, 12000, null),
                    new PileTypeRow(4, "P4", 1000, 75, 12000, null), new PileTypeRow(5, "P4", 1000, 75, 12000, null),
                },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 6000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500), new RingZoneRow(1, "P2", 0, 12000, 0, 2500) });
            PileTypeSchedule p1 = schedule.Types.Single(t => t.Mark == "P1");

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).ByType;

            Assert.Equal("RebarX_MassByType", table.Name);
            Assert.Equal(new[]
            {
                new[] { CellValue.FromText("P1"), CellValue.FromNumber(2), CellValue.FromNumber(BbsSchedule.Kg(Printed(p1.Bars) / 2)), CellValue.FromNumber(Printed(p1.Bars)), CellValue.Empty },
                new[] { CellValue.FromText("P2"), CellValue.FromNumber(2), CellValue.Empty, CellValue.Empty, CellValue.FromText("V-01, Z-01") },
                new[] { CellValue.FromText("P3"), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.FromText("V-03") },
                new[] { CellValue.FromText("P4"), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.FromText("V-03") },
            }, table.Rows);
            Assert.Equal(new[] { CellValue.FromText("Total written"), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(Printed(p1.Bars)), CellValue.Empty },
                         table.TotalRow);
        }

        [Theory]
        // One pile: Mass per pile reads the Mass itself.
        [InlineData(1, 16, 16, 12)]
        // Two piles: the Mass over 2 is half a tenth here, and prints half up.
        [InlineData(2, 16, 25, 10)]
        // Three piles: the Mass over 3, as printed, need not multiply back to the Mass; the owner's answer A takes that (#1449).
        [InlineData(3, 12, 20, 10)]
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
            Assert.Empty(schedule.Issues);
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
            // P1 types a count of 0, and no pile stands for it: an Info alone, so its bars are written, 0 kg in all, while one
            // pile of it would weigh more. With no pile to share the Mass among, Mass per pile is an empty cell, the owner's (–) (#1449).
            PileSchedule schedule = Schedule(0,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 0) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Equal(new[] { PileRules.TypeWithoutPiles + " Info" }, schedule.Issues.Select(i => i.RuleId + " " + i.Severity));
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
            Assert.Empty(schedule.Issues);
            double kg16 = Printed(schedule.Types.SelectMany(t => t.Bars).Where(b => b.Bar > 15));

            ResultTable table = BbsMasses.Of(BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "H10", "H16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(kg16, table.Rows[1][1].Number);
        }

        [Fact]
        public void A_type_left_out_with_no_piles_has_an_empty_count()
        {
            // P1 has no piles, and its ring zone has no size (V-01), so it is left out with a count of 0.
            PileSchedule schedule = Schedule(0,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 0, 2500) });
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
            Assert.Equal(IssueSeverity.Warning, schedule.Issues.Single().Severity);

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Equal(new[] { "Total", "Total" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void An_Error_that_blocks_nothing_makes_the_totals_read_total_written()
        {
            // P1 types 2.5 piles while its one pile counts it: the typed count is refused, and blocks nothing.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, 2.5) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            Assert.Empty(schedule.Issues.Single(i => i.Severity == IssueSeverity.Error).Blocks);

            BbsMasses masses = BbsMasses.Of(BbsSchedule.Of(schedule));

            Assert.Equal("P1", masses.ByType.Rows.Single()[0].Text);
            Assert.Equal(new[] { "Total written", "Total written" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void A_platform_error_makes_the_totals_read_total_written()
        {
            // Two piles share the mark A1: the platform's repeated key is an Error, though the core's P-01 is a Warning and
            // every type is written.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.5));
            BbsSchedule bbs = BbsSchedule.Of(PileInput.Read(Example.Workbook(piles)));
            Assert.True(bbs.Schedule.IsComplete);

            BbsMasses masses = BbsMasses.Of(bbs);

            Assert.Equal(new[] { "Total written", "Total written" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void No_type_written_leaves_no_total_by_size_and_a_total_of_zero_by_type()
        {
            // A stock length of 0 is refused (V-01), and its Error blocks every role of every type.
            var project = new PileProject(new PilePreferences(0, 40, 60, 40, 100),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -14.5) });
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
            var project = new PileProject(new PilePreferences(12000, 40, 60, 40, 100), new PileTypeRow[0], new LongitudinalZoneRow[0],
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
            // that stop ending at their zone (#1500). Summed unrounded, H12 reads 9832.9 and the total 39615.4, while the
            // schedule's printed Mass column adds to 39615.3, as #670 found (issuecomment-7800459860).
            PileSchedule schedule = PileSchedule.Build(Example.InCode());
            Assert.Equal(Example.ModelKgTotal, schedule.KgTotal, 6);
            BbsSchedule bbs = BbsSchedule.Of(schedule);
            BbsMasses masses = BbsMasses.Of(bbs);

            decimal column = bbs.Table.Rows.Sum(r => (decimal)r[11].Number);
            Assert.Equal(39615.3m, column);
            Assert.Equal(new[] { "H12 9832.8", "H20 2500.7", "H25 27281.8" },
                         masses.BySize.Rows.Select(r => r[0].Text + " " + ((decimal)r[1].Number).ToString(CultureInfo.InvariantCulture)));
            Assert.Equal(39615.3, masses.BySize.TotalRow[1].Number);
            Assert.Equal(39615.3, masses.ByType.Rows.Single()[3].Number);
            Assert.Equal(39615.3, masses.ByType.TotalRow[3].Number);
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
            Assert.Empty(schedule.Issues);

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
                    rows.Add(new PileRow(rows.Count, "A" + (rows.Count + 1), type.Mark, 1000.0 + 3.6 * rows.Count, 2000.0, -2.5, -14.5));
            }
            // BS 8666:2005, the edition the cases were chosen under (#1449): under 2020 the rings' 25 mm more (#1555) makes the
            // Mass over two and three piles print as one pile's unrounded mass, and the cases no longer tell the rules apart.
            var preferences = new PilePreferences(12000, 40, 60, 40, 100, barShapeReference: BarShapeReference.Bs8666Of2005);
            return PileSchedule.Build(new PileProject(preferences, types, longitudinal, spiral, rings, rows));
        }
    }
}
