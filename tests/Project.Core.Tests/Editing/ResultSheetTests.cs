using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class ResultSheetTests
    {
        private static readonly ResultColumn[] MarkAndMass =
        {
            new ResultColumn("Mark", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number, "0.0"),
        };

        private static string Refused(Func<object> make) => Assert.Throws<ArgumentException>(() => make()).Message;

        private static ResultTable Table(params IReadOnlyList<CellValue>[] rows) => new ResultTable("RebarX_T", MarkAndMass, rows);

        [Fact]
        public void A_text_column_takes_text_or_nothing_and_a_number_column_a_number_or_nothing()
        {
            ResultTable fine = Table(Row(T("P1"), N(1.5)), Row(E, E), Row(T(""), N(0)));
            Assert.Equal(3, fine.Rows.Count);
            Assert.Equal(N(1.5), fine.Rows[0][1]);

            Assert.StartsWith("Row 1, column 'Mark': the column takes text or nothing.", Refused(() => Table(Row(N(1), N(1)))));
            Assert.StartsWith("Row 2, column 'Mass': the column takes a number or nothing.", Refused(() => Table(Row(E, E), Row(T("P1"), T("1.5")))));
            Assert.StartsWith("Row 1, column 'Mark'", Refused(() => Table(Row(CellValue.FromBoolean(true), E))));
            Assert.StartsWith("Row 1, column 'Mass'", Refused(() => Table(Row(E, CellValue.FromError(2042)))));
            Assert.StartsWith("The total row, column 'Mass'",
                Refused(() => new ResultTable("RebarX_T", MarkAndMass, new IReadOnlyList<CellValue>[0], Row(T("Total"), T("12")))));
        }

        [Fact]
        public void Every_row_and_the_total_row_holds_one_value_per_column()
        {
            Assert.StartsWith("Row 2 needs one value for each of the 2 columns.", Refused(() => Table(Row(E, E), Row(E))));
            Assert.StartsWith("Row 1 needs one value", Refused(() => Table(Row(E, E, E))));
            Assert.StartsWith("Row 1 needs one value", Refused(() => Table(new IReadOnlyList<CellValue>[] { null })));
            Assert.StartsWith("The total row needs one value",
                Refused(() => new ResultTable("RebarX_T", MarkAndMass, new IReadOnlyList<CellValue>[0], Row(T("Total")))));
            Assert.Throws<ArgumentNullException>(() => new ResultTable("RebarX_T", MarkAndMass, null));

            var totals = new ResultTable("RebarX_T", MarkAndMass, new IReadOnlyList<CellValue>[0], Row(T("Total written"), N(45714.9)));
            Assert.Empty(totals.Rows);
            Assert.Equal(new[] { T("Total written"), N(45714.9) }, totals.TotalRow);
            Assert.Null(Table().TotalRow);
        }

        [Fact]
        public void A_text_column_is_always_written_as_text()
        {
            Assert.Equal("@", new ResultColumn("Shape code", ResultColumnKind.Text).NumberFormat);
            Assert.Equal("@", ResultColumn.TextFormat);
            Assert.Equal("0.0", new ResultColumn("Mass", ResultColumnKind.Number, "0.0").NumberFormat);
            Assert.Null(new ResultColumn("Mass", ResultColumnKind.Number).NumberFormat);

            Assert.Throws<ArgumentException>(() => new ResultColumn("Shape code", ResultColumnKind.Text, "@"));
            Assert.Throws<ArgumentException>(() => new ResultColumn("Shape code", ResultColumnKind.Text, "00"));
            Assert.Throws<ArgumentException>(() => new ResultColumn("Mass", ResultColumnKind.Number, "@"));
            Assert.Throws<ArgumentException>(() => new ResultColumn("Mass", ResultColumnKind.Number, " @ "));
            Assert.Throws<ArgumentException>(() => new ResultColumn("Mass", ResultColumnKind.Number, " "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultColumn("Mass", (ResultColumnKind)7));
        }

        [Fact]
        public void Headers_are_required_trimmed_and_unique_ignoring_case()
        {
            Assert.Equal("Mass", new ResultColumn("  Mass ", ResultColumnKind.Number).Header);
            Assert.Throws<ArgumentException>(() => new ResultColumn(" ", ResultColumnKind.Number));
            Assert.Throws<ArgumentException>(() => new ResultColumn(null, ResultColumnKind.Number));

            var twice = new[] { new ResultColumn("Mass", ResultColumnKind.Number), new ResultColumn(" mass", ResultColumnKind.Number) };
            Assert.StartsWith("Two columns are named 'mass'.", Refused(() => new ResultTable("RebarX_T", twice, new IReadOnlyList<CellValue>[0])));
        }

        [Fact]
        public void A_table_needs_a_name_without_spaces_and_at_least_one_column()
        {
            IReadOnlyList<CellValue>[] none = new IReadOnlyList<CellValue>[0];
            Assert.Throws<ArgumentException>(() => new ResultTable("RebarX BBS", MarkAndMass, none));
            Assert.Throws<ArgumentException>(() => new ResultTable(" ", MarkAndMass, none));
            Assert.Throws<ArgumentException>(() => new ResultTable("RebarX_T", new ResultColumn[0], none));
            Assert.Throws<ArgumentException>(() => new ResultTable("RebarX_T", null, none));
            Assert.Throws<ArgumentException>(() => new ResultTable("RebarX_T", new ResultColumn[] { null }, none));

            ResultColumn[] Columns(int count) => Enumerable.Range(1, count).Select(i => new ResultColumn("C" + i, ResultColumnKind.Number)).ToArray();
            Assert.Equal(16384, new ResultTable("RebarX_T", Columns(16384), none).Columns.Count);
            Assert.StartsWith("A sheet has 16,384 columns.", Refused(() => new ResultTable("RebarX_T", Columns(16385), none)));
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("RebarX BBS results for piles 123")]
        [InlineData("BBS:1")]
        [InlineData("BBS/1")]
        [InlineData("BBS\\1")]
        [InlineData("BBS?")]
        [InlineData("BBS*")]
        [InlineData("[BBS]")]
        [InlineData("'BBS")]
        [InlineData("BBS'")]
        [InlineData("history")]
        public void A_result_sheet_keeps_the_same_name_rule_as_an_input_sheet(string name)
        {
            Assert.Throws<ArgumentException>(() => new TableSheetLayout(name));
            Assert.Throws<ArgumentException>(() => new ResultSheet(name, new[] { new ResultBlock("Schedule", null, Bbs.Table("RebarX_T", 1)) }));
        }

        [Fact]
        public void A_good_name_of_31_characters_is_kept_by_both()
        {
            const string name = "RebarX BBS results for piles 1";
            Assert.Equal(31, (name + "2").Length);
            Assert.Equal(name + "2", new TableSheetLayout(name + "2").SheetName);
            Assert.Equal(name + "2", BbsSheet(name: name + "2").Name);
        }

        [Fact]
        public void A_sheet_ends_with_a_table_and_names_each_table_once()
        {
            ResultBlock lines = new ResultBlock("Summary", new[] { "Every pile type is complete." });
            ResultBlock schedule = new ResultBlock("Schedule", null, Bbs.Table("RebarX_BBS", 2));
            ResultBlock again = new ResultBlock("Again", null, Bbs.Table("rebarx_bbs", 1));

            Assert.Equal(2, new ResultSheet("RebarX BBS", new[] { lines, schedule }).Blocks.Count);
            Assert.StartsWith("The last block holds a table", Refused(() => new ResultSheet("RebarX BBS", new[] { schedule, lines })));
            Assert.StartsWith("Two tables are named 'rebarx_bbs'.", Refused(() => new ResultSheet("RebarX BBS", new[] { schedule, again })));
            Assert.Throws<ArgumentException>(() => new ResultSheet("RebarX BBS", new ResultBlock[0]));
            Assert.Throws<ArgumentException>(() => new ResultSheet("RebarX BBS", null));
            Assert.Throws<ArgumentException>(() => new ResultSheet("RebarX BBS", new[] { schedule, null }));

            ResultSheet sheet = BbsSheet();
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, sheet.Tables.Select(t => t.Name));
        }

        [Fact]
        public void The_header_to_repeat_names_one_of_the_sheet_s_tables()
        {
            ResultBlock[] blocks = { new ResultBlock("Schedule", null, Bbs.Table("RebarX_BBS", 2)) };
            var landscape = new ResultPageSetup(ResultOrientation.Landscape, false, "rebarx_bbs");
            ResultSheet sheet = new ResultSheet("RebarX BBS", blocks, landscape);
            Assert.Same(landscape, sheet.PageSetup);
            Assert.Equal(ResultOrientation.Landscape, sheet.PageSetup.Orientation);
            Assert.False(sheet.PageSetup.FitToPageWidth);

            Assert.StartsWith("The header to repeat belongs to none of the sheet's tables.",
                Refused(() => new ResultSheet("RebarX BBS", blocks, new ResultPageSetup(repeatHeaderOf: "RebarX_Other"))));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultPageSetup((ResultOrientation)2));

            ResultPageSetup standard = new ResultSheet("RebarX BBS", blocks).PageSetup;
            Assert.Equal(ResultOrientation.Portrait, standard.Orientation);
            Assert.True(standard.FitToPageWidth);
            Assert.Null(standard.RepeatHeaderOf);
        }

        [Fact]
        public void A_set_names_each_sheet_once_and_each_table_once_across_its_sheets()
        {
            ResultSheet bbs = BbsSheet();
            ResultSheet other = new ResultSheet("RebarX Masses", new[] { new ResultBlock("Masses", null, Bbs.Table("RebarX_Masses", 1)) });
            Assert.Equal(new[] { bbs, other }, new ResultSheetSet(Stamp(), new[] { bbs, other }).Sheets);

            Assert.StartsWith("Two sheets are named 'rebarx bbs'.", Refused(() => new ResultSheetSet(Stamp(), new[] { bbs, BbsSheet(name: "rebarx bbs") })));
            ResultSheet clash = new ResultSheet("RebarX Masses", new[] { new ResultBlock("Masses", null, Bbs.Table("REBARX_BBS", 1)) });
            Assert.StartsWith("Two sheets hold a table named 'REBARX_BBS'.", Refused(() => new ResultSheetSet(Stamp(), new[] { bbs, clash })));
            Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new ResultSheet[0]));
            Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), null));
            Assert.Throws<ArgumentException>(() => new ResultSheetSet(Stamp(), new[] { bbs, null }));
        }

        [Fact]
        public void A_set_carries_the_one_stamp_every_sheet_of_the_run_opens_with()
        {
            ResultStamp stamp = Stamp();
            Assert.Same(stamp, new ResultSheetSet(stamp, new[] { BbsSheet() }).Stamp);
            Assert.Equal("stamp", Assert.Throws<ArgumentNullException>(() => new ResultSheetSet(null, new[] { BbsSheet() })).ParamName);
        }

        [Fact]
        public void A_cell_holds_at_most_32767_characters()
        {
            string longest = new string('x', 32767);
            string tooLong = longest + "x";
            const string limit = "A cell holds at most 32,767 characters.";

            Assert.Equal(longest, new ResultBlock(longest).Title);
            Assert.StartsWith(limit, Refused(() => new ResultBlock(tooLong)));
            Assert.StartsWith(limit, Refused(() => new ResultBlock("Summary", new[] { tooLong })));
            Assert.StartsWith(limit, Refused(() => new ResultColumn(tooLong, ResultColumnKind.Text)));
            Assert.StartsWith(limit, Refused(() => Table(Row(T(tooLong), E))));
            Assert.StartsWith(limit, Refused(() => new ResultTable("RebarX_T", MarkAndMass, new IReadOnlyList<CellValue>[0], Row(T(tooLong), E))));
            Assert.Equal(longest, Table(Row(T(longest), E)).Rows[0][0].Text);
        }

        [Fact]
        public void A_block_needs_its_title_and_every_line()
        {
            Assert.Throws<ArgumentException>(() => new ResultBlock(" "));
            Assert.Throws<ArgumentException>(() => new ResultBlock("Summary", new[] { "One", null }));
            ResultBlock block = new ResultBlock("Summary");
            Assert.Empty(block.Lines);
            Assert.Null(block.Table);
            Assert.Equal(new[] { "", "Two" }, new ResultBlock("Summary", new[] { "", "Two" }).Lines);
        }

        [Fact]
        public void The_model_keeps_its_own_copies_of_what_it_is_given()
        {
            var columns = new List<ResultColumn>(MarkAndMass);
            var row = new[] { T("P1"), N(1) };
            var rows = new List<IReadOnlyList<CellValue>> { row };
            var total = new[] { T("Total"), N(1) };
            var table = new ResultTable("RebarX_T", columns, rows, total);
            var lines = new[] { "One" };
            var block = new ResultBlock("Schedule", lines, table);
            var blocks = new List<ResultBlock> { block };
            var sheet = new ResultSheet("RebarX BBS", blocks);
            var sheets = new List<ResultSheet> { sheet };
            var set = new ResultSheetSet(Stamp(), sheets);

            columns.Clear();
            row[0] = T("P9");
            rows.Clear();
            total[1] = N(9);
            lines[0] = "Changed";
            blocks.Clear();
            sheets.Clear();

            Assert.Equal(2, table.Columns.Count);
            Assert.Equal(T("P1"), table.Rows[0][0]);
            Assert.Single(table.Rows);
            Assert.Equal(N(1), table.TotalRow[1]);
            Assert.Equal("One", block.Lines[0]);
            Assert.Single(sheet.Blocks);
            Assert.Single(set.Sheets);
        }
    }
}
