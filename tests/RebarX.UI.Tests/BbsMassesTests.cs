using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using mbi.rebarx.core;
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
            double kg16 = bars.Where(b => b.Bar == 16).Sum(b => b.KgTotal), kg20 = bars.Where(b => b.Bar == 20).Sum(b => b.KgTotal);
            Assert.Equal(2, bars.Where(b => b.Bar == 16).Select(b => b.Type).Distinct().Count());

            ResultTable table = BbsMasses.Of(schedule, BbsSchedule.Of(schedule)).BySize;

            Assert.Equal("RebarX_MassBySize", table.Name);
            Assert.Equal(new[] { "T16", "T20" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(new[] { kg16, kg20 }, table.Rows.Select(r => r[1].Number));
            Assert.Equal("Total", table.TotalRow[0].Text);
            Assert.Equal(kg16 + kg20, table.TotalRow[1].Number, 6);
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

            ResultTable table = BbsMasses.Of(schedule, BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "T16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(p1.KgTotal, table.Rows.Single()[1].Number, 6);
            Assert.Equal("Total written", table.TotalRow[0].Text);
            Assert.Equal(p1.KgTotal, table.TotalRow[1].Number, 6);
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

            ResultTable table = BbsMasses.Of(schedule, BbsSchedule.Of(schedule)).ByType;

            Assert.Equal("RebarX_MassByType", table.Name);
            Assert.Equal(new[]
            {
                new[] { CellValue.FromText("P1"), CellValue.FromNumber(2), CellValue.FromNumber(p1.KgPerPile), CellValue.FromNumber(p1.KgTotal), CellValue.Empty },
                new[] { CellValue.FromText("P2"), CellValue.FromNumber(2), CellValue.Empty, CellValue.Empty, CellValue.FromText("V-01, Z-01") },
                new[] { CellValue.FromText("P3"), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.FromText("V-03") },
                new[] { CellValue.FromText("P4"), CellValue.Empty, CellValue.Empty, CellValue.Empty, CellValue.FromText("V-03") },
            }, table.Rows);
            Assert.Equal(new[] { CellValue.FromText("Total written"), CellValue.Empty, CellValue.Empty, CellValue.FromNumber(p1.KgTotal), CellValue.Empty },
                         table.TotalRow);
        }

        [Fact]
        public void Two_diameters_that_print_alike_share_one_row_by_size()
        {
            // P2's longitudinal bars are 16.000000000000004, which prints "T16" as P1's 16 does; every other bar is size 10.
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null), new PileTypeRow(1, "P2", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16), new LongitudinalZoneRow(1, "P2", 0, 12000, 16, 16.000000000000004) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150), new SpiralZoneRow(1, "P2", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 10, 2500), new RingZoneRow(1, "P2", 0, 12000, 10, 2500) });
            Assert.Empty(schedule.Issues);
            double kg16 = schedule.Types.SelectMany(t => t.Bars).Where(b => b.Bar > 15).Sum(b => b.KgTotal);

            ResultTable table = BbsMasses.Of(schedule, BbsSchedule.Of(schedule)).BySize;

            Assert.Equal(new[] { "T10", "T16" }, table.Rows.Select(r => r[0].Text));
            Assert.Equal(kg16, table.Rows[1][1].Number, 6);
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

            IReadOnlyList<CellValue> row = BbsMasses.Of(schedule, BbsSchedule.Of(schedule)).ByType.Rows.Single();

            Assert.Equal("P1", row[0].Text);
            Assert.Equal(CellKind.Empty, row[1].Kind);
        }

        [Fact]
        public void A_bbs_written_from_another_schedule_is_refused()
        {
            // Two schedules built from the same input are two schedules: a BBS of one does not belong to the other.
            PileSchedule first = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });
            PileSchedule second = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 16) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });

            Assert.Equal("bbs", Assert.Throws<ArgumentException>(() => BbsMasses.Of(second, BbsSchedule.Of(first))).ParamName);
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

            BbsMasses masses = BbsMasses.Of(schedule, BbsSchedule.Of(schedule));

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

            BbsMasses masses = BbsMasses.Of(schedule, BbsSchedule.Of(schedule));

            Assert.Equal("P1", masses.ByType.Rows.Single()[0].Text);
            Assert.Equal(new[] { "Total written", "Total written" }, new[] { masses.BySize.TotalRow[0].Text, masses.ByType.TotalRow[0].Text });
        }

        [Fact]
        public void No_type_written_leaves_two_total_rows_of_zero()
        {
            // A stock length of 0 is refused (V-01), and its Error blocks every role of every type.
            var project = new PileProject(new PilePreferences(0, 40, 60, 40, 100),
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) },
                new[] { new PileRow(0, "A1", "P1", 1000, 2000, -2.5, -14.5) });
            PileSchedule schedule = PileSchedule.Build(project);

            BbsMasses masses = BbsMasses.Of(schedule, BbsSchedule.Of(schedule));

            Assert.Empty(masses.BySize.Rows);
            Assert.Equal(new[] { "P1 V-01" }, masses.ByType.Rows.Select(r => r[0].Text + " " + r[4].Text));
            Assert.Equal(new[] { "Total written 0", "Total written 0" },
                         new[] { masses.BySize.TotalRow, masses.ByType.TotalRow }.Select(r => r[0].Text + " " + r[r.Count == 2 ? 1 : 3].Number));
        }

        [Fact]
        public void A_null_argument_is_refused()
        {
            PileSchedule schedule = Schedule(1,
                new[] { new PileTypeRow(0, "P1", 1000, 75, 12000, null) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 12000, 16, 20) },
                new[] { new SpiralZoneRow(0, "P1", 0, 12000, 10, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 12000, 16, 2500) });

            Assert.Equal("schedule", Assert.Throws<ArgumentNullException>(() => BbsMasses.Of(null, BbsSchedule.Of(schedule))).ParamName);
            Assert.Equal("bbs", Assert.Throws<ArgumentNullException>(() => BbsMasses.Of(schedule, null)).ParamName);
        }

        /// <summary>
        /// A schedule of the types and zones given, with <paramref name="piles"/> piles of each type row, under preferences the
        /// core takes. Linear in the types and piles.
        /// </summary>
        private static PileSchedule Schedule(int piles, PileTypeRow[] types, LongitudinalZoneRow[] longitudinal, SpiralZoneRow[] spiral,
                                             RingZoneRow[] rings)
        {
            var rows = new List<PileRow>();
            foreach (PileTypeRow type in types)
            {
                for (int i = 0; i < piles; i++)
                    rows.Add(new PileRow(rows.Count, "A" + (rows.Count + 1), type.Mark, 1000.0 + 3.6 * rows.Count, 2000.0, -2.5, -14.5));
            }
            return PileSchedule.Build(new PileProject(new PilePreferences(12000, 40, 60, 40, 100), types, longitudinal, spiral, rings, rows));
        }
    }
}
