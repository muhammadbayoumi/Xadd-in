using System;
using System.Collections.Generic;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The BBS sheet's summary lines (plan #310, part R3, task 4), as the page the owner answered draws them. Each test reads
    /// the example workbook with the one table its input changes, given beside it.
    /// </summary>
    public class BbsSummaryTests
    {
        [Fact]
        public void A_complete_schedule_reads_the_counts_complete_and_rings_pending()
        {
            Assert.Equal(new[] { "Errors 0 \u00B7 Warnings 0 \u00B7 Info 0", "Every pile type is complete.", "The shape code of rings is pending." },
                         Lines());
        }

        [Fact]
        public void A_warning_alone_keeps_the_complete_line()
        {
            // P1 types 3 piles while 24 piles name it (P-06, a Warning).
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 0",
                "Every pile type is complete.",
                "RebarX_PileTypes row 5, Pile count: P-06 Warning (type P1, count 3, piles 24)",
                "The shape code of rings is pending.",
            }, Lines(types));
        }

        [Fact]
        public void A_type_left_out_is_named_with_its_rule_ids_and_its_rings_are_not_pending()
        {
            // P1's ring zone has no size (V-01), so P1, the only type, is left out.
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));

            Assert.Equal(new[]
            {
                "Errors 1 \u00B7 Warnings 0 \u00B7 Info 0",
                "P1 is not written: V-01.",
                "RebarX_RingZones row 5, Bar: V-01 Error (type P1, field Bar, value 0, min 4, max 60)",
            }, Lines(rings));
        }

        [Fact]
        public void A_type_stopped_by_two_rules_lists_both()
        {
            // P1's ring zone has no size (V-01), and its spiral zones cover 3000 of its 18000 mm cage (Z-01).
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 3000, 12, 100));

            Assert.Contains("P1 is not written: V-01, Z-01.", Lines(rings, spiral));
        }

        [Fact]
        public void A_type_with_no_piles_counts_as_info()
        {
            // No pile names P1, and P1 types a count of 0: P-03, an Info.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles);

            IReadOnlyList<string> lines = Lines(types, piles);

            Assert.Equal("Errors 0 \u00B7 Warnings 0 \u00B7 Info 1", lines[0]);
            Assert.Equal("Every pile type is complete.", lines[1]);
        }

        [Fact]
        public void A_type_left_out_with_its_rings_whole_leaves_no_ring_line()
        {
            // P1's spiral zones cover 3000 of its 18000 mm cage (Z-01), so P1 is left out, though its rings are whole.
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 3000, 12, 100));

            IReadOnlyList<string> lines = Lines(spiral);

            Assert.Contains("P1 is not written: Z-01.", lines);
            Assert.DoesNotContain("The shape code of rings is pending.", lines);
        }

        [Fact]
        public void A_platform_problem_counts_as_an_error_and_is_listed_by_its_message()
        {
            // Two piles share the mark A1: the platform finds the key on each row, and the core cites both rows in one P-01.
            // Only two piles name P1, which types 24 (P-06).
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.5));

            Assert.Equal(new[]
            {
                "Errors 2 \u00B7 Warnings 2 \u00B7 Info 0",
                "RebarX_PileTypes row 5, Pile count: P-06 Warning (type P1, count 24, piles 2)",
                "RebarX_Piles row 5, Pile: The key 'A1' is also on row 6; P-01 Warning (pile A1, count 2) and 1 more cell",
                "RebarX_Piles row 6, Pile: The key 'A1' is also on row 5",
                "The shape code of rings is pending.",
            }, Lines(piles));
        }

        [Fact]
        public void A_missing_optional_column_counts_as_a_warning_on_its_column()
        {
            // The types table has no Pile count column.
            TableSnapshot types = Sheet.ReadUnder(RebarXTables.PileTypes, new object[] { "Type", "Diameter", "Cover", "Cage length" },
                                                  Sheet.Row("P1", 1200, 75, 18000));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 0",
                "Every pile type is complete.",
                "RebarX_PileTypes, Pile count: The table has no column 'Pile count', so its cells are read as empty",
                "The shape code of rings is pending.",
            }, Lines(types));
        }

        [Fact]
        public void An_issue_on_three_cells_names_two_more_cells()
        {
            // Three piles share the mark A1: one P-01 cites all three rows.
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.5),
                Sheet.Row("A1", "P1", 1007.2, 2000, -2.5, -20.5));

            Assert.Contains(Lines(piles), l => l.EndsWith("P-01 Warning (pile A1, count 3) and 2 more cells", StringComparison.Ordinal));
        }

        [Fact]
        public void An_error_of_the_project_names_its_settings_row_and_leaves_no_ring_line()
        {
            // A stock length of 0 is refused (V-01), and its Error stops every type.
            TableSnapshot settings = Example.Settings(Sheet.Row(0, 60, 60, 60, 100, 75, "Larger", "Upper bars run down", "One lap above",
                                                                "Pair as one bar", "From top with bottom ring", "One and a half"));

            Assert.Equal(new[]
            {
                "Errors 1 \u00B7 Warnings 0 \u00B7 Info 0",
                "P1 is not written: V-01.",
                "RebarX_Settings row 5, Stock length: V-01 Error (field StockLength, value 0, min 1000, max 30000)",
            }, Lines(settings));
        }

        [Fact]
        public void A_null_argument_is_refused()
        {
            PileInput input = PileInput.Read(Example.Workbook());
            BbsSchedule bbs = BbsSchedule.Of(PileSchedule.Build(input.Project));

            Assert.Equal("bbs", Assert.Throws<ArgumentNullException>(() => BbsSummary.Lines(null, input)).ParamName);
            Assert.Equal("input", Assert.Throws<ArgumentNullException>(() => BbsSummary.Lines(bbs, null)).ParamName);
        }

        /// <summary>The summary of the example workbook with the tables given in place of its own: one read and one build.</summary>
        private static IReadOnlyList<string> Lines(params TableSnapshot[] instead)
        {
            PileInput input = PileInput.Read(Example.Workbook(instead));
            return BbsSummary.Lines(BbsSchedule.Of(PileSchedule.Build(input.Project)), input);
        }
    }
}
