using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>
    /// The BBS sheet's summary lines (plan #310, part R3, task 4), as the page the owner answered draws them. Each test reads
    /// the example workbook with the one table its input changes, given beside it. Wherever the example's main bars are
    /// scheduled, its run of 18,000 mm over 12,000 mm stock bars adds its K-06 (#1447), an Info, and its line.
    /// </summary>
    public class BbsSummaryTests
    {
        [Fact]
        public void A_complete_schedule_reads_the_counts_and_complete()
        {
            // A ring has its shape code, 75 in BS 8666:2005 (#669), so the summary adds no line for rings; and 18,000 mm stock
            // bars hold the example's longest run, so no cutting notice is left (#1447).
            Assert.Equal(new[] { "Errors 0 \u00B7 Warnings 0 \u00B7 Info 0", "Every pile type is complete." },
                         Lines(Example.SettingsWithStock(18000)));
        }

        [Fact]
        public void A_cutting_notice_reads_in_its_words_under_its_zone()
        {
            // The example's run of 18,000 mm takes two 12,000 mm stock bars: #1447's K-06, an Info, in its title and its line,
            // under the To of the zone the run ends in.
            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 0 \u00B7 Info 2",
                "Every pile type is complete.",
                ExampleCage,
                ExampleLap,
            }, Lines());
        }

        [Fact]
        public void A_warning_alone_keeps_the_complete_line()
        {
            // P1 types 3 piles while 24 piles name it (P-06, a Warning).
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 3));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 2",
                "Every pile type is complete.",
                ExampleCage,
                "RebarX_PileTypes row 5, Pile count: P1's Pile count is 3, but Piles has 24 piles of that type. " + CountAdvice,
                ExampleLap,
            }, Lines(types));
        }

        [Fact]
        public void A_type_left_out_is_named_with_its_rule_ids()
        {
            // P1 has no Diameter (V-01), so P1, the only type, is left out.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 0, 75, 18000, 24));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 0",
                "P1 is not written: V-01.",
                "RebarX_PileTypes row 5, Diameter: Diameter is 0 mm; it must be more than 0 and at most 10,000 mm. P1's bars are left out. Correct Diameter in Pile types",
            }, Lines(types));
        }

        [Fact]
        public void A_type_written_without_some_of_its_bars_says_which_with_the_rule_ids()
        {
            // P1's ring zone has no size (V-01): the rest of P1 is written (#1839).
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 2",
                "P1 is written without its rings: V-01.",
                ExampleCage,
                ExampleLap,
                "RebarX_RingZones row 5, Bar: Bar is 0 mm; it must be 4 to 60 mm. P1's rings are left out. Correct Bar in Ring zones",
            }, Lines(rings));
        }

        /// <summary>The rings a finding leaves out of one zone are named by their levels (#2975), beside a bar type left out too.</summary>
        [Fact]
        public void Ring_zones_left_out_are_named_by_their_levels()
        {
            string Line(double pitch, double upper) => Lines(
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 265, 75, 12000, 24)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 12000, 4, 32)),
                Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 12000, 10, pitch)),
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 6000, upper, 2000), Sheet.Row("P1", 2, 6000, 32, 2000)))
                .SingleOrDefault(line => line.StartsWith("P1 is written without"));
            Assert.Equal("P1 is written without its rings from 6,000 to 12,000 mm: F-01.", Line(150, 12));
            Assert.Equal("P1 is written without its rings: F-01.", Line(150, 32));
            Assert.StartsWith("P1 is written without its spiral and rings from 6,000 to 12,000 mm: ", Line(0, 12));
        }

        [Fact]
        public void A_short_spiral_is_reported_but_only_missing_rings_are_left_out()
        {
            // P1's ring zone has no size (V-01), and its spiral zones cover 3000 of its 18000 mm cage (Z-01).
            TableSnapshot rings = Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 0, 2000));
            TableSnapshot spiral = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 3000, 12, 100));

            IReadOnlyList<string> lines = Lines(rings, spiral);
            Assert.Contains("P1 is written without its rings: V-01.", lines);
            Assert.Contains(lines, line => line.StartsWith("RebarX_SpiralZones row 5, Length: Spiral zones cover 3 m of the 18 m cage.")
                                          && line.Contains("15,000 mm short of the cage bottom"));
        }

        [Fact]
        public void A_type_with_no_piles_gives_warnings()
        {
            // No pile names P1, and P1 types a count of 0: P-03, a Warning.
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, 75, 18000, 0));
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles);

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 2 \u00B7 Info 2",
                "Every pile type is complete.",
                // No pile gives a toe, and the example's bottom cover is 0 (#1561).
                "RebarX_Settings row 5, Bottom cover: P1's last ring and spiral turn stand no lower than 17,925 mm, 75 mm above the pile's toe. The cage ends 0 mm above the toe, and its main bars go on to its end,"
                + " at 18,000 mm. To keep this from moving the spiral and the rings, leave 75 mm or more below the cage: correct Bottom cover or Cage length in Pile types",
                ExampleCage,
                "RebarX_PileTypes row 5, Pile count: P1 has no piles. Its bars are listed for one pile, and its totals are zero. Correct Pile count in Pile types, or add its piles to Piles",
                ExampleLap,
            }, Lines(types, piles));
        }

        [Theory]
        [InlineData("A,1", "\"A,1\"")]
        [InlineData("A;1", "\"A;1\"")]
        [InlineData("A(1", "\"A(1\"")]
        [InlineData("A)1", "\"A)1\"")]
        [InlineData("A\"1", "\"A\"\"1\"")]
        [InlineData("A 1", "A 1")]
        public void A_value_holding_a_separator_is_quoted(string mark, string written)
        {
            Assert.Equal("X-01 Warning (pile " + written + ", count 2)", Unworded(1, mark, "2"));
        }

        [Fact]
        public void A_mark_typed_twice_counts_as_one_error_and_is_listed_once()
        {
            // Two piles share the mark A1: the platform finds the key on each row, and the core cites both rows in one P-01, which
            // tells it for both (#1851).
            // Only two piles name P1, which types 24 (P-06).
            TableSnapshot piles = Sheet.Read(RebarXTables.Piles,
                Sheet.Row("A1", "P1", 1000, 2000, -2.5, -20.575),
                Sheet.Row("A1", "P1", 1003.6, 2000, -2.5, -20.575));

            Assert.Equal(new[]
            {
                "Errors 1 \u00B7 Warnings 1 \u00B7 Info 2",
                ExampleCage,
                "RebarX_PileTypes row 5, Pile count: P1's Pile count is 24, but Piles has 2 piles of that type. " + CountAdvice,
                ExampleLap,
                "RebarX_Piles row 5, Pile: Pile A1 is on rows 5, 6 of Piles."
                + " Each row is counted as a pile of its own. Correct Pile in Piles, or delete the extra rows",
            }, Lines(piles));
        }

        [Fact]
        public void Text_in_an_optional_number_column_counts_as_one_error_with_the_cores_on_it()
        {
            // P1's Cover is text: the platform's WrongType is an Error, and the core warns of the blank it reads (V-01) on the
            // same cell, so the two are one finding (#587).
            TableSnapshot types = Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1200, "wide", 18000, 24));

            IReadOnlyList<string> lines = Lines(types);

            Assert.Equal("Errors 1 \u00B7 Warnings 0 \u00B7 Info 2", lines[0]);
        }

        [Fact]
        public void A_missing_optional_column_counts_as_a_warning_on_its_column()
        {
            // The types table has no Pile count column.
            TableSnapshot types = Sheet.ReadUnder(RebarXTables.PileTypes, new object[] { "Type", "Diameter", "Cover", "Cage length", "Bottom cover", "CSL tube count", "Test pile" },
                                                  Sheet.Row("P1", 1200, 75, 18000));

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 2",
                "Every pile type is complete.",
                "RebarX_PileTypes, Pile count: The table has no column 'Pile count', so its cells are read as empty. To add the column, enter a value in it",
                ExampleCage,
                ExampleLap,
            }, Lines(types));
        }

        [Fact]
        public void An_issue_on_three_cells_names_two_more_cells()
        {
            Assert.Equal("X-01 Warning (pile A1, count 3) and 2 more cells", Unworded(3, "A1", "3"));
        }

        [Fact]
        public void A_setting_that_is_replaced_names_both_values_and_leaves_every_type_complete()
        {
            // A stock length of 0 (V-01): 12000 is used (#1839).
            object[] row = Example.SettingsRow();
            row[0] = 0;
            TableSnapshot settings = Example.Settings(row);

            Assert.Equal(new[]
            {
                "Errors 0 \u00B7 Warnings 1 \u00B7 Info 2",
                "Every pile type is complete.",
                "RebarX_Settings row 5, Stock length: Stock length is 0 mm; 12,000 mm is used. It must be 1,000 to 30,000 mm. Correct Stock length in Settings",
                ExampleCage,
                ExampleLap,
            }, Lines(settings));
        }

        [Fact]
        public void A_number_in_the_data_reads_as_typed_and_a_blank_as_empty()
        {
            // The core writes a number so that it reads back the same, and a blank as NaN; and the Settings row has no stock
            // length (V-01, value blank).
            Assert.Equal("X-01 Warning (pile -2.1, count empty)", Unworded(1, "-2.1000000000000001", "NaN"));
            TableSnapshot settings = Example.Settings(Sheet.Row(null, 60, 60, 60, 100, 75, "Larger", "One lap above",
                                                                "Pair as one bar", "From top with bottom ring", "One and a half"));

            IReadOnlyList<string> lines = Lines(settings);

            Assert.Contains(lines, l => l.EndsWith(": Stock length is empty; 12,000 mm is used. Type it in Settings", StringComparison.Ordinal));
        }

        [Fact]
        public void A_repeated_key_of_several_columns_is_listed_under_its_whole_row()
        {
            // Two longitudinal zones of P1 are both zone 1: the key is P1 and 1, so the finding is on the whole row.
            TableSnapshot zones = Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 10000, 20, 25), Sheet.Row("P1", 1, 8000, 10, 25));

            Assert.Equal(new[]
            {
                "Errors 1 \u00B7 Warnings 1 \u00B7 Info 2",
                ExampleCage,
                "RebarX_LongitudinalZones row 5: The key 'P1 / 1' is also on row 6",
                "RebarX_LongitudinalZones row 5, Length: " + ExampleLapWords,
                "RebarX_LongitudinalZones row 5, Count: P1's 10 added bars start at 6,500 mm. You entered 8,000 mm. "
                + "Settings starts added bars one lap above their zone. Choose At zone top to start them where you entered",
                "RebarX_LongitudinalZones row 6: The key 'P1 / 1' is also on row 5",
            }, Lines(zones));
        }

        [Fact]
        public void A_finding_on_a_whole_table_names_the_table_alone()
        {
            // The Settings table holds two rows, and must hold one.
            TableSnapshot settings = Example.Settings(Example.SettingsRow(), Example.SettingsRow());

            Assert.Equal(new[]
            {
                "Errors 1 \u00B7 Warnings 0 \u00B7 Info 2",
                "RebarX_Settings: The table holds 2 rows; it must hold exactly one",
                ExampleCage,
                ExampleLap,
            }, Lines(settings));
        }

        [Theory]
        [InlineData("01")]     // parses as 1
        [InlineData("1e+20")]  // the G17 of its number is 1E+20: equal but for case
        public void A_mark_that_looks_like_a_number_is_written_as_typed(string mark)
        {
            Assert.Equal("X-01 Warning (pile " + mark + ", count 2) and 1 more cell", Unworded(2, mark, "2"));
        }

        [Fact]
        public void A_bbs_of_a_schedule_alone_is_refused_and_a_null_too()
        {
            BbsSchedule alone = BbsSchedule.Of(PileSchedule.Build(PileInput.Read(Example.Workbook()).Project));

            Assert.Equal("bbs", Assert.Throws<ArgumentException>(() => BbsSummary.Lines(alone)).ParamName);
            Assert.Equal("bbs", Assert.Throws<ArgumentNullException>(() => BbsSummary.Lines(null)).ParamName);
        }

        /// <summary>The summary of the example workbook with the tables given in place of its own: one read and one build.</summary>
        /// <summary>The words of the example's one cutting notice, the K-06 of its run over a stock bar (#1447).</summary>
        private const string ExampleLapWords = "Bars P1-01 and P1-02 lap from 10,500 to 12,000 mm. The H25 bars run 18,000 mm with 12,000 mm"
                                               + " stock bars";

        /// <summary>That notice as a summary line, under the To of the zone its run ends in.</summary>
        private const string ExampleLap = "RebarX_LongitudinalZones row 6, Length: " + ExampleLapWords;

        /// <summary>The example's cage split in two (K-11, #1222), under the cage's length.</summary>
        private const string ExampleCage = "RebarX_PileTypes row 5, Cage length: P1 is made in 2 cages, 12,000 and 7,500 mm long."
                                           + " With no usable Maximum lifted cage length in Settings, a cage is taken as no longer than a stock bar, 12,000 mm,"
                                           + " and each has its own spiral. If the crane lifts a longer or a shorter one, type its length there";

        private const string CountAdvice = "The bar schedule counts the ones in Piles. Correct Pile count in Pile types or leave it blank, or correct Type in Piles";

        // An issue with no words, on as many cells: every rule of the core has words (#1851), so one is made with a rule it lacks.
        private static string Unworded(int cells, string pile, string count)
        {
            ConstructorInfo make = typeof(Issue).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single();
            var data = new Dictionary<string, string> { ["pile"] = pile, ["count"] = count };
            SourceRef[] on = Enumerable.Range(0, cells).Select(row => new SourceRef(PileTables.Piles, row, PileTables.Pile)).ToArray();
            return BbsSummary.Item((Issue)make.Invoke(new object[] { "X-01", IssueSeverity.Warning, on, null, data }), BarShapeReference.Bs8666Of2005);
        }

        private static IReadOnlyList<string> Lines(params TableSnapshot[] instead)
        {
            return BbsSummary.Lines(BbsSchedule.Of(PileInput.Read(Example.Workbook(instead))));
        }
    }
}
