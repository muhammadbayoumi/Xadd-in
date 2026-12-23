using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class ResultSheetWriteTests
    {
        // A sheet added: no sheet exists, so inspect is never asked.
        private static ResultSheetPlan Added(ResultStamp stamp, ResultSheet sheet) =>
            ResultSheetPlanner.Plan(stamp, sheet, Workbook(), name => throw new InvalidOperationException(name));

        // A rewrite in place of the sheets given.
        private static ResultSheetPlan Rewrite(ResultSheet sheet, params ExistingSheet[] existing) =>
            ResultSheetPlanner.Plan(Stamp(), sheet, Workbook(existing), name => existing.Single(e => e.Name == name));

        private static ResultSheetWrite AddedWrite(ResultSheet sheet) => ResultSheetWrite.Of(Stamp(), sheet, Added(Stamp(), sheet));

        private static object[] Column(object[,] value2, int column) =>
            Enumerable.Range(0, value2.GetLength(0)).Select(r => value2[r, column]).ToArray();

        private static SheetValues At(ResultSheetWrite write, int firstRow) => write.Values.Single(v => v.Range.FirstRow == firstRow);

        // Stamp() is 8 rows. BbsSheet(): Summary title 10, lines 11-12; schedule title 14, line 15, header 16, body 17-26;
        // mass by size title 28, header 29, body 30-31, total 32; mass by type title 34, header 35, body 36-38, total 39.

        [Fact]
        public void The_stamp_range_is_its_rows_by_three_columns_and_is_formatted_as_text_first()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet());

            Assert.Equal(new SheetRange(1, 8, 1, 3), write.StampRange);
            Assert.Equal(write.StampRange, write.TextRanges[0]);
        }

        [Fact]
        public void A_block_writes_its_title_and_lines_in_one_column_as_text()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet());

            SheetValues summary = At(write, 10);
            Assert.Equal(new SheetRange(10, 12, 1, 1), summary.Range);
            Assert.Equal(new object[] { "Summary", "Line 1", "Line 2" }, Column(summary.Value2, 0));
            Assert.Contains(new SheetRange(10, 12, 1, 1), write.TextRanges);
            Assert.Equal(new SheetRange(14, 15, 1, 1), At(write, 14).Range);
        }

        [Fact]
        public void A_table_writes_its_headers_then_its_body_with_typed_values()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet());

            SheetValues header = At(write, 16);
            Assert.Equal(new SheetRange(16, 16, 1, 2), header.Range);
            Assert.Equal("Member", header.Value2[0, 0]);
            Assert.Equal("Mass", header.Value2[0, 1]);
            Assert.Contains(new SheetRange(16, 16, 1, 2), write.TextRanges);

            SheetValues body = At(write, 17);
            Assert.Equal(new SheetRange(17, 26, 1, 2), body.Range);
            Assert.Equal(Enumerable.Range(1, 10).Select(i => (object)("P" + i)), Column(body.Value2, 0));
            Assert.Equal(Enumerable.Range(1, 10).Select(i => (object)(i * 10.5)), Column(body.Value2, 1));
            Assert.IsType<double>(body.Value2[0, 1]);
        }

        [Fact]
        public void A_table_with_no_rows_writes_one_empty_row()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet(scheduleRows: 0));

            SheetValues body = At(write, 17);
            Assert.Equal(new SheetRange(17, 17, 1, 2), body.Range);
            Assert.Null(body.Value2[0, 0]);
            Assert.Null(body.Value2[0, 1]);
            Assert.Equal(new SheetRange(16, 17, 1, 2), write.Tables.Single(t => t.Name == "RebarX_BBS").Range);
        }

        [Fact]
        public void An_empty_cell_writes_null()
        {
            var columns = new[] { new ResultColumn("Member", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number) };
            var table = new ResultTable("RebarX_BBS", columns, new[] { Row(E, N(1)), Row(T("P2"), E) });
            var sheet = new ResultSheet("RebarX BBS", new[] { new ResultBlock("Schedule", null, table) });

            object[,] body = AddedWrite(sheet).Values.Single(v => v.Range.FirstRow == 12).Value2;

            Assert.Null(body[0, 0]);
            Assert.Equal(1.0, body[0, 1]);
            Assert.Equal("P2", body[1, 0]);
            Assert.Null(body[1, 1]);
        }

        [Fact]
        public void Text_columns_are_text_and_number_columns_take_their_format_total_row_included()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet());

            Assert.Contains(new SheetRange(30, 32, 1, 1), write.TextRanges);
            SheetFormat mass = write.NumberFormats.Single(f => f.Range.Equals(new SheetRange(30, 32, 2, 2)));
            Assert.Equal("0.0", mass.NumberFormat);
            Assert.Contains(new SheetRange(17, 26, 1, 1), write.TextRanges);
            Assert.DoesNotContain(write.TextRanges, r => r.FirstColumn == 2 && r.FirstRow > 16);
            Assert.Equal(3, write.NumberFormats.Count);
        }

        [Fact]
        public void A_number_column_without_a_format_is_General()
        {
            var columns = new[] { new ResultColumn("Mass", ResultColumnKind.Number) };
            var table = new ResultTable("RebarX_BBS", columns, new[] { Row(N(1)) });
            var sheet = new ResultSheet("RebarX BBS", new[] { new ResultBlock("Schedule", null, table) });

            Assert.Equal(ResultSheetWrite.GeneralFormat, AddedWrite(sheet).NumberFormats.Single().NumberFormat);
            Assert.Equal("General", ResultSheetWrite.GeneralFormat);
        }

        // Excel keeps a number written into a table's total row as text, so a SUM over it is 0; a formula stays a number (#1767).
        [Theory]
        [InlineData(5207.8, "=5207.8")]
        [InlineData(0, "=0")]
        [InlineData(-0.1, "=-0.1")]
        public void A_total_is_written_as_a_formula_in_any_culture(double total, string written)
        {
            var columns = new[] { new ResultColumn("Size", ResultColumnKind.Text), new ResultColumn("Mass", ResultColumnKind.Number), new ResultColumn("Note", ResultColumnKind.Number) };
            var table = new ResultTable("RebarX_MassBySize", columns, new[] { Row(T("H12"), N(1), CellValue.Empty) }, Row(T("Total"), N(total), CellValue.Empty));
            var sheet = new ResultSheet("RebarX BBS", new[] { new ResultBlock("Mass", null, table) });
            CultureInfo before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                object[,] values = AddedWrite(sheet).Tables.Single().TotalValues;
                Assert.Equal(new object[] { "Total", written, null }, new[] { values[0, 0], values[0, 1], values[0, 2] });
            }
            finally { CultureInfo.CurrentCulture = before; }
        }

        [Fact]
        public void A_total_row_is_written_apart_from_the_values()
        {
            ResultSheetWrite write = AddedWrite(BbsSheet());

            ResultTableWrite bySize = write.Tables.Single(t => t.Name == "RebarX_MassBySize");
            Assert.Equal(32, bySize.TotalRow);
            Assert.Equal(new SheetRange(29, 31, 1, 2), bySize.Range);
            Assert.Equal("Total", bySize.TotalValues[0, 0]);
            Assert.Equal("=21", bySize.TotalValues[0, 1]);
            Assert.Equal(1, bySize.TotalValues.GetLength(0));
            Assert.DoesNotContain(write.Values, v => v.Range.FirstRow <= 32 && v.Range.LastRow >= 32);

            ResultTableWrite schedule = write.Tables.Single(t => t.Name == "RebarX_BBS");
            Assert.Equal(0, schedule.TotalRow);
            Assert.Null(schedule.TotalValues);
            Assert.Equal(new[] { "RebarX_BBS", "RebarX_MassBySize", "RebarX_MassByType" }, write.Tables.Select(t => t.Name));
            Assert.Equal(39, write.Tables[2].TotalRow);
        }

        [Fact]
        public void Tables_are_created_on_a_sheet_added_and_kept_on_a_rewrite()
        {
            Assert.All(AddedWrite(BbsSheet()).Tables, t => Assert.False(t.IsKept));

            ResultSheetPlan plan = Rewrite(BbsSheet(), Written(BbsSheet()));
            Assert.Null(plan.Refusal);
            Assert.All(ResultSheetWrite.Of(Stamp(), BbsSheet(), plan).Tables, t => Assert.True(t.IsKept));
        }

        [Fact]
        public void Print_titles_repeat_the_named_tables_header_row()
        {
            ResultSheet sheet = BbsSheet();
            var repeating = new ResultSheet(sheet.Name, sheet.Blocks, new ResultPageSetup(repeatHeaderOf: "RebarX_MassBySize"));
            Assert.Equal("$29:$29", AddedWrite(repeating).PrintTitleRows);

            ResultSheetPlan plan = Added(Stamp(), repeating);
            var otherCase = new ResultSheet(sheet.Name, sheet.Blocks, new ResultPageSetup(repeatHeaderOf: "rebarx_massbysize"));
            Assert.Equal("$29:$29", ResultSheetWrite.Of(Stamp(), otherCase, plan).PrintTitleRows);

            Assert.Equal("", AddedWrite(sheet).PrintTitleRows);
        }

        [Fact]
        public void A_refused_plan_or_one_made_for_another_stamp_is_not_written()
        {
            ExistingSheet written = Written(BbsSheet());
            var edited = new ExistingSheet(written.Name, With((object[,])written.StampValue2, 3, 3, "not a fingerprint"), written.Tables, written.LastUsedRow);
            ResultSheetPlan refused = Rewrite(BbsSheet(), edited);
            Assert.NotNull(refused.Refusal);

            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), BbsSheet(), refused)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.RowsFit(refused, 0)).ParamName);

            ResultSheetPlan plan = Added(Stamp(), BbsSheet());
            ResultStamp longer = Stamp(new KeyValuePair<string, string>("Matching tolerance", "5 mm"));
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(longer, BbsSheet(), plan)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), BbsSheet(scheduleRows: 12), plan)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), BbsSheet(scheduleRows: 8), plan)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), BbsSheet(summaryLines: 3), plan)).ParamName);
            var wider = new ResultSheet("RebarX BBS", BbsSheet().Blocks.Concat(new[] { new ResultBlock("Wide", null, new ResultTable("RebarX_Wide",
                Enumerable.Range(1, 4).Select(i => new ResultColumn("C" + i, ResultColumnKind.Number)).ToList(), new IReadOnlyList<CellValue>[0])) }).ToList());
            ResultSheet narrower = new ResultSheet("RebarX BBS", wider.Blocks.Take(4).Concat(new[] { new ResultBlock("Wide", null, new ResultTable("RebarX_Wide",
                Enumerable.Range(1, 3).Select(i => new ResultColumn("C" + i, ResultColumnKind.Number)).ToList(), new IReadOnlyList<CellValue>[0])) }).ToList());
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), wider, Added(Stamp(), narrower))).ParamName);
            var totalled = new ResultSheet("RebarX BBS", BbsSheet().Blocks.Select(b => b.Table?.Name != "RebarX_BBS" ? b
                : new ResultBlock(b.Title, b.Lines, Table("RebarX_BBS", 10, total: true))).ToList());
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), totalled, plan)).ParamName);
            var fewerBlocks = new ResultSheet("RebarX BBS", BbsSheet().Blocks.Take(3).ToList());
            Assert.Equal("plan", Assert.Throws<ArgumentException>(() => ResultSheetWrite.Of(Stamp(), fewerBlocks, plan)).ParamName);

            Assert.Equal("stamp", Assert.Throws<ArgumentNullException>(() => ResultSheetWrite.Of(null, BbsSheet(), plan)).ParamName);
            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => ResultSheetWrite.Of(Stamp(), null, plan)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentNullException>(() => ResultSheetWrite.Of(Stamp(), BbsSheet(), null)).ParamName);
            Assert.Equal("plan", Assert.Throws<ArgumentNullException>(() => ResultSheetWrite.RowsFit(null, 0)).ParamName);
        }

        [Fact]
        public void Rows_fit_when_the_inserts_leave_the_used_rows_on_the_sheet()
        {
            ResultSheetPlan growing = Rewrite(BbsSheet(scheduleRows: 12), Written(BbsSheet(), below: 5));
            Assert.Null(growing.Refusal);
            long k = growing.RowChanges.Where(c => c.Kind == RowChangeKind.Insert).Sum(c => (long)c.Count);
            Assert.True(k > 0);
            Assert.True(ResultSheetWrite.RowsFit(growing, RawTable.LastSheetRow - (int)k));
            Assert.False(ResultSheetWrite.RowsFit(growing, RawTable.LastSheetRow - (int)k + 1));

            // Deleted rows are not counted: a plan that deletes some rows and inserts others needs room for its inserts alone.
            ResultSheetPlan mixed = Rewrite(BbsSheet(scheduleRows: 12, bySize: 1), Written(BbsSheet()));
            Assert.Null(mixed.Refusal);
            Assert.Contains(mixed.RowChanges, c => c.Kind == RowChangeKind.Delete);
            long inserts = mixed.RowChanges.Where(c => c.Kind == RowChangeKind.Insert).Sum(c => (long)c.Count);
            Assert.True(ResultSheetWrite.RowsFit(mixed, RawTable.LastSheetRow - (int)inserts));
            Assert.False(ResultSheetWrite.RowsFit(mixed, RawTable.LastSheetRow - (int)inserts + 1));

            ResultSheetPlan same = Rewrite(BbsSheet(), Written(BbsSheet()));
            Assert.DoesNotContain(same.RowChanges, c => c.Kind == RowChangeKind.Insert);
            Assert.True(ResultSheetWrite.RowsFit(same, RawTable.LastSheetRow));

            Assert.Throws<ArgumentOutOfRangeException>(() => ResultSheetWrite.RowsFit(same, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ResultSheetWrite.RowsFit(same, RawTable.LastSheetRow + 1));
        }

        [Fact]
        public void A_fingerprint_is_64_lower_case_hex_digits()
        {
            Assert.True(ResultSheetWrite.IsFingerprint(Input));
            Assert.False(ResultSheetWrite.IsFingerprint(null));
            Assert.False(ResultSheetWrite.IsFingerprint(Input.Substring(1)));
            Assert.False(ResultSheetWrite.IsFingerprint(Input.ToUpperInvariant()));
        }

        [Fact]
        public void The_stamps_cells_are_copied_as_objects()
        {
            string[,] cells = Stamp().Cells(Input, Output, 39);

            object[,] value2 = ResultSheetWrite.StampValue2(cells);

            Assert.IsType<object[,]>(value2);
            Assert.Equal(cells.GetLength(0), value2.GetLength(0));
            Assert.Equal(cells.GetLength(1), value2.GetLength(1));
            for (int r = 0; r < cells.GetLength(0); r++)
                for (int c = 0; c < cells.GetLength(1); c++) Assert.Equal(cells[r, c], value2[r, c]);
            Assert.Contains(null, value2.Cast<object>());
            Assert.Equal("cells", Assert.Throws<ArgumentNullException>(() => ResultSheetWrite.StampValue2(null)).ParamName);
        }
    }
}
