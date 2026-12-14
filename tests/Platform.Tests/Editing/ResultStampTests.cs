using System;
using System.Collections.Generic;
using mbi.platform.editing;
using Xunit;
using static Platform.Tests.Editing.Bbs;

namespace Platform.Tests.Editing
{
    public class ResultStampTests
    {
        private static readonly KeyValuePair<string, string> Project = new KeyValuePair<string, string>("Project", "Bridge 7");
        private static readonly KeyValuePair<string, string> Tolerance = new KeyValuePair<string, string>("Matching tolerance", "5 mm");

        [Fact]
        public void The_stamp_fills_A1_then_a_label_in_A_and_its_value_in_C_then_the_note()
        {
            // Two module rows that differ, as StationX's stamp has them (#185 -7671283994), so their order and rows show.
            ResultStamp stamp = Stamp(Project, Tolerance);
            string[,] cells = stamp.Cells(Input, Output, 39);

            Assert.Equal(10, stamp.RowCount);
            Assert.Equal(10, cells.GetLength(0));
            Assert.Equal(3, cells.GetLength(1));
            string[][] expected =
            {
                new[] { "RebarX results", null, null },
                new[] { "Calculated", null, "2026-12-13T09:30:15+02:00" },
                new[] { "Input fingerprint", null, Input },
                new[] { "Output fingerprint", null, Output },
                new[] { "Versions", null, "module 0.1.0; calculation 1; table layout 1" },
                new[] { "Workbook", null, "Piles.xlsx" },
                new[] { "Results end", null, "39" },
                new[] { "Project", null, "Bridge 7" },
                new[] { "Matching tolerance", null, "5 mm" },
                new[] { Note, null, null },
            };
            for (int r = 0; r < expected.Length; r++)
            {
                for (int c = 0; c < 3; c++)
                    Assert.True(expected[r][c] == cells[r, c], "cell " + r + "," + c + ": " + cells[r, c]);
            }
            // Row 7, "Results end": where the results end. The module's rows start under it, and the note stays last.
            Assert.Equal("Results end", cells[6, 0]);
            Assert.Equal("39", cells[6, 2]);
            Assert.Equal("Project", cells[7, 0]);
            Assert.Equal(Note, cells[stamp.RowCount - 1, 0]);
            Assert.Equal(new[] { "Calculated", "Input fingerprint", "Output fingerprint", "Versions", "Workbook", "Results end" }, ResultStamp.PlatformLabels);
            Assert.Equal(8, Stamp().RowCount);
        }

        [Fact]
        public void The_results_last_row_is_written_as_plain_digits_and_refused_outside_the_sheet()
        {
            ResultStamp stamp = Stamp();
            ResultStamp two = Stamp(Project, Tolerance);
            // Digits alone: no sign, no separator and no leading zero, whatever the culture.
            Assert.Equal("123456", Under.Culture("de-DE", () => stamp.Cells(Input, Output, 123456)[6, 2]));
            Assert.Equal("9", Under.Culture("ar-SA", () => stamp.Cells(Input, Output, 9)[6, 2]));

            // Right under the stamp's rows, and on the sheet: a row inside the stamp, or past the sheet, is refused.
            foreach (int bad in new[] { stamp.RowCount, 0, -1, 1048577 })
                Assert.Equal("resultsLastRow", Assert.Throws<ArgumentOutOfRangeException>(() => stamp.Cells(Input, Output, bad)).ParamName);
            Assert.Equal("resultsLastRow",
                         Assert.Throws<ArgumentOutOfRangeException>(() => two.Cells(Input, Output, 9)).ParamName);
            Assert.Equal("11", two.Cells(Input, Output, two.RowCount + 1)[6, 2]);
            Assert.Equal("9", stamp.Cells(Input, Output, stamp.RowCount + 1)[6, 2]);
            Assert.Equal("1048576", stamp.Cells(Input, Output, 1048576)[6, 2]);
        }

        [Fact]
        public void The_results_last_row_reads_back()
        {
            Assert.Equal(39, ResultStampRead.TryRead(StampValue2(Stamp(), resultsLastRow: 39), Title, out _).ResultsLastRow);
            // Row 8, the first under the shortest stamp, reads, though no stamp of two module rows can write it.
            Assert.Equal(8, ResultStampRead.TryRead(With(StampValue2(Stamp()), 7, 3, "8"), Title, out _).ResultsLastRow);
            Assert.Equal(1048576, ResultStampRead.TryRead(StampValue2(Stamp(), resultsLastRow: 1048576), Title, out _).ResultsLastRow);
            Assert.Equal(123456, Under.Culture("th-TH",
                () => ResultStampRead.TryRead(StampValue2(Stamp(), resultsLastRow: 123456), Title, out _)).ResultsLastRow);
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        [InlineData("ar-SA")]
        [InlineData("th-TH")]
        [InlineData("fa-IR")]
        public void The_time_is_ISO_8601_to_the_second_with_its_offset_under_any_culture(string culture)
        {
            var precise = new DateTimeOffset(2026, 12, 13, 9, 30, 15, 987, TimeSpan.FromHours(2));
            string text = Under.Culture(culture,
                () => new ResultStamp(Title, precise, "0.1.0", 1, "Piles.xlsx", Note).Cells(Input, Output, 39)[1, 2]);
            Assert.Equal("2026-12-13T09:30:15+02:00", text);
        }

        [Fact]
        public void The_offset_is_written_as_it_is_and_the_time_kept_to_the_second()
        {
            var india = new DateTimeOffset(2026, 1, 2, 3, 4, 5, 600, new TimeSpan(-5, -30, 0));
            ResultStamp stamp = new ResultStamp(Title, india, "0.1.0", 1, "Piles.xlsx", Note);
            Assert.Equal("2026-01-02T03:04:05-05:30", stamp.Cells(Input, Output, 39)[1, 2]);
            Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, new TimeSpan(-5, -30, 0)), stamp.Calculated);
            Assert.Equal(new TimeSpan(-5, -30, 0), stamp.Calculated.Offset);

            // An afternoon time, so the 24-hour clock shows, written and read back.
            var utc = new DateTimeOffset(2026, 12, 13, 19, 30, 15, TimeSpan.Zero);
            var evening = new ResultStamp(Title, utc, "0.1.0", 1, "Piles.xlsx", Note);
            Assert.Equal("2026-12-13T19:30:15+00:00", evening.Cells(Input, Output, 39)[1, 2]);
            Assert.Equal(utc, ResultStampRead.TryRead(StampValue2(evening), Title, out _).Calculated);
        }

        [Fact]
        public void Both_fingerprints_are_SHA_256_as_the_host_s_hasher_gives_them()
        {
            ResultStamp stamp = Stamp();
            // The results row is 0, which Cells refuses: the fingerprints are checked first.
            foreach (string bad in new[] { Output.ToUpperInvariant(), Output.Substring(1), Output + "0", Output.Substring(1) + "g", null })
            {
                Assert.Equal("inputFingerprint", Assert.Throws<ArgumentException>(() => stamp.Cells(bad, Output, 0)).ParamName);
                Assert.Equal("outputFingerprint", Assert.Throws<ArgumentException>(() => stamp.Cells(Input, bad, 0)).ParamName);
            }
            string zeros = new string('0', 64);
            Assert.Equal(zeros, stamp.Cells(zeros, Output, 39)[2, 2]);
            Assert.Equal(zeros, stamp.Cells(Input, zeros, 39)[3, 2]);
        }

        [Fact]
        public void The_stamp_refuses_what_it_could_not_write_or_read_back()
        {
            Assert.Throws<ArgumentException>(() => new ResultStamp(Title, Calculated, "0.1;0", 1, "P.xlsx", Note));
            Assert.Throws<ArgumentException>(() => new ResultStamp(Title, Calculated, " ", 1, "P.xlsx", Note));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResultStamp(Title, Calculated, "0.1.0", -1, "P.xlsx", Note));
            Assert.Throws<ArgumentException>(() => new ResultStamp(" ", Calculated, "0.1.0", 1, "P.xlsx", Note));
            Assert.Throws<ArgumentException>(() => new ResultStamp(Title, Calculated, "0.1.0", 1, " ", Note));
            Assert.Throws<ArgumentException>(() => new ResultStamp(Title, Calculated, "0.1.0", 1, "P.xlsx", null));
            Assert.Throws<ArgumentException>(() => Stamp(new KeyValuePair<string, string>(" ", "5 mm")));
            Assert.Throws<ArgumentException>(() => Stamp(new KeyValuePair<string, string>("Tolerance", null)));
            Assert.Throws<ArgumentException>(() => Stamp(new KeyValuePair<string, string>("Tolerance", new string('x', 32768))));
            Assert.Throws<ArgumentException>(() => new ResultStamp(new string('x', 32768), Calculated, "0.1.0", 1, "P.xlsx", Note));
            Assert.Equal("", Stamp(new KeyValuePair<string, string>("Tolerance", "")).ModuleRows[0].Value);
            Assert.Equal(0, new ResultStamp(Title, Calculated, "0.1.0", 0, "P.xlsx", Note).CalculationVersion);
        }

        [Fact]
        public void The_versions_row_carries_the_module_s_further_versions_after_the_two()
        {
            string[] further = { "table layout 1", "template T-01 2" };
            var stamp = new ResultStamp(Title, Calculated, "0.1.0", 1, "Piles.xlsx", Note, further);
            further[0] = "changed after the stamp was made";

            Assert.Equal("module 0.1.0; calculation 1; table layout 1; template T-01 2", stamp.Cells(Input, Output, 39)[4, 2]);
            Assert.Equal(new[] { "table layout 1", "template T-01 2" }, stamp.OtherVersions);

            var plain = new ResultStamp(Title, Calculated, "0.1.0", 1, "Piles.xlsx", Note);
            Assert.Equal("module 0.1.0; calculation 1", plain.Cells(Input, Output, 39)[4, 2]);
            Assert.Empty(plain.OtherVersions);
        }

        [Fact]
        public void A_further_version_is_text_without_a_semicolon_and_the_whole_row_fits_a_cell()
        {
            foreach (string bad in new[] { null, "", " ", "layout;1", ";" })
            {
                ArgumentException refused = Assert.Throws<ArgumentException>(
                    () => new ResultStamp(Title, Calculated, "0.1.0", 1, "P.xlsx", Note, new[] { "table layout 1", bad }));
                Assert.Equal("otherVersions", refused.ParamName);
            }

            // "module " + the version + "; calculation 1" fills a cell's 32,767 characters at a version of 32,745.
            Assert.Equal(32767, new ResultStamp(Title, Calculated, new string('x', 32745), 1, "P.xlsx", Note).Cells(Input, Output, 39)[4, 2].Length);
            Assert.Equal("moduleVersion",
                Assert.Throws<ArgumentException>(() => new ResultStamp(Title, Calculated, new string('x', 32746), 1, "P.xlsx", Note)).ParamName);

            // "module 0.1.0; calculation 1" is 27 characters, so "; " and one further version fill the cell at 32,738.
            Assert.Equal(32767,
                new ResultStamp(Title, Calculated, "0.1.0", 1, "P.xlsx", Note, new[] { new string('x', 32738) }).Cells(Input, Output, 39)[4, 2].Length);
            Assert.Equal("otherVersions", Assert.Throws<ArgumentException>(
                () => new ResultStamp(Title, Calculated, "0.1.0", 1, "P.xlsx", Note, new[] { new string('x', 32739) })).ParamName);
        }

        [Theory]
        [InlineData("en-US")]
        [InlineData("de-DE")]
        [InlineData("ar-SA")]
        [InlineData("th-TH")]
        [InlineData("fa-IR")]
        public void What_the_stamp_writes_reads_back_under_any_culture(string culture)
        {
            var stamp = new ResultStamp(Title, Calculated, "0.1.0 beta", 3, "Piles (copy).xlsx", Note, new[] { "table layout 2", "template T-01 4" },
                                        new[] { Tolerance });
            bool owned = false;
            ResultStampRead read = Under.Culture(culture, () => ResultStampRead.TryRead(StampValue2(stamp), Title, out owned));

            Assert.NotNull(read);
            Assert.True(owned);
            Assert.Equal(Calculated, read.Calculated);
            Assert.Equal(TimeSpan.FromHours(2), read.Calculated.Offset);
            Assert.Equal(Input, read.InputFingerprint);
            Assert.Equal(Output, read.OutputFingerprint);
            Assert.Equal("0.1.0 beta", read.ModuleVersion);
            Assert.Equal(3, read.CalculationVersion);
            Assert.Equal(new[] { "table layout 2", "template T-01 4" }, read.OtherVersions);
            Assert.Equal("Piles (copy).xlsx", read.WorkbookName);

            Assert.Empty(ResultStampRead.TryRead(StampValue2(new ResultStamp(Title, Calculated, "0.1.0", 1, "P.xlsx", Note)), Title, out _).OtherVersions);
        }

        [Theory]
        [InlineData("RebarX results ")]
        [InlineData(" RebarX results")]
        [InlineData("rebarx results")]
        [InlineData("StationX results")]
        [InlineData(1.0)]
        [InlineData(null)]
        public void A_sheet_is_the_module_s_only_when_A1_holds_exactly_its_title(object a1)
        {
            Assert.NotNull(ResultStampRead.TryRead(StampValue2(Stamp()), Title, out bool owned));
            Assert.True(owned);
            Assert.Null(ResultStampRead.TryRead(With(StampValue2(Stamp()), 1, 1, a1), Title, out owned));
            Assert.False(owned);    // another's sheet (R-05)
        }

        public static IEnumerable<object[]> Corruptions => new[]
        {
            new object[] { 2, 46004.39 },                                  // Excel turned the time into a date
            new object[] { 2, "2026-12-13T09:30:15" },                     // no offset
            new object[] { 2, "2026-12-13 09:30:15+02:00" },
            new object[] { 2, "2026-12-13T09:30+02:00" },
            new object[] { 2, " 2026-12-13T09:30:15+02:00" },
            new object[] { 2, "2026-12-13T09:30:15+2:00" },                // not as the stamp writes the offset
            new object[] { 2, "2026-12-13T9:30:15+02:00" },
            new object[] { 2, null },
            new object[] { 3, Input.ToUpperInvariant() },
            new object[] { 3, Input.Substring(1) },
            new object[] { 3, 1.5 },
            new object[] { 4, Output + "0" },
            new object[] { 4, null },
            new object[] { 5, "module 0.1.0" },
            new object[] { 5, "calculation 1; module 0.1.0" },
            new object[] { 5, "module 0.1.0; calculation -1" },
            new object[] { 5, "module 0.1.0; calculation x" },
            new object[] { 5, "module 0.1.0; calculation 1.0" },
            new object[] { 5, "module 0.1.0; calculation 01" },            // the number reads, but not as written
            new object[] { 5, "module  ; calculation 1" },
            new object[] { 5, "module 0.1.0;calculation 1" },
            new object[] { 5, "version 0.1.0; calculation 1" },
            new object[] { 5, "module 0.1.0; layout part 12" },
            new object[] { 5, "module 0.1;0; calculation 1" },             // a semicolon the writer refuses
            new object[] { 5, "module 0.1.0; calculation 1; " },           // a blank further version
            new object[] { 5, "module 0.1.0; calculation 1; layout;1" },
            new object[] { 5, 1.0 },
            new object[] { 6, null },
            new object[] { 6, "  " },
            new object[] { 6, 7.0 },
            new object[] { 7, "038" },                                   // a leading zero
            new object[] { 7, "+39" },
            new object[] { 7, " 39" },
            new object[] { 7, "39 " },
            new object[] { 7, "39.0" },
            new object[] { 7, "" },
            new object[] { 7, "7" },                                     // inside the stamp's rows
            new object[] { 7, "1048577" },                               // past the sheet
            new object[] { 7, 39.0 },                                    // Excel turned the number into a double
            new object[] { 7, null },
        };

        [Theory]
        [MemberData(nameof(Corruptions))]
        public void A_value_that_does_not_read_as_the_stamp_writes_it_leaves_the_module_s_stamp_unreadable(int row, object value)
        {
            Assert.Null(ResultStampRead.TryRead(With(StampValue2(Stamp()), row, 3, value), Title, out bool owned));
            Assert.True(owned);     // still the module's sheet, with a stamp it cannot read (R-04), not another's (R-05)
        }

        [Fact]
        public void The_reader_goes_by_position_and_lets_a_later_stamp_add_version_parts()
        {
            object[,] value2 = StampValue2(Stamp());
            for (int row = 2; row <= 7; row++)
                value2 = With(value2, row, 1, "Label " + row);
            value2 = With(value2, 5, 3, "module 0.2.0; calculation 2; layout 1");
            value2 = With(value2, 3, 2, "a note in B");

            ResultStampRead read = ResultStampRead.TryRead(value2, Title, out _);
            Assert.NotNull(read);
            Assert.Equal("0.2.0", read.ModuleVersion);
            Assert.Equal(2, read.CalculationVersion);
            Assert.Equal(new[] { "layout 1" }, read.OtherVersions);
        }

        [Fact]
        public void The_reader_takes_A1_to_C7_as_Excel_gives_them()
        {
            object[,] oneBased = StampValue2(Stamp());
            var zeroBased = new object[7, 3];
            for (int r = 0; r < 7; r++)
            {
                for (int c = 0; c < 3; c++)
                    zeroBased[r, c] = oneBased[r + 1, c + 1];
            }
            Assert.NotNull(ResultStampRead.TryRead(zeroBased, Title, out _));

            Assert.Throws<ArgumentException>(() => ResultStampRead.TryRead(new object[6, 3], Title, out _));
            Assert.Throws<ArgumentException>(() => ResultStampRead.TryRead(new object[7, 2], Title, out _));
            Assert.Throws<ArgumentException>(() => ResultStampRead.TryRead("RebarX results", Title, out _));
            Assert.Throws<ArgumentException>(() => ResultStampRead.TryRead(oneBased, " ", out _));
            Assert.Throws<ArgumentException>(() => ResultStampRead.TryRead(oneBased, null, out _));
        }
    }
}
