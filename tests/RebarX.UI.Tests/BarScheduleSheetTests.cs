using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The workbook's A4 pages carry the same words and numbers as the drawing.</summary>
    public class BarScheduleSheetTests
    {
        private static string Shown(PrintedCell cell) => cell.Value.Kind == CellKind.Number
            ? cell.Value.Number.ToString(cell.NumberFormat, CultureInfo.InvariantCulture) : cell.Value.Text ?? "";

        /// <summary>Compare every ruled cell and each page's own foot.</summary>
        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        public void Form(string name)
        {
            var schedule = PileSchedule.Build(BarScheduleFormTests.Case(name));
            foreach (var type in schedule.Types)
            {
                var pages = BarScheduleForm.Of(type, schedule.Preferences, BarScheduleFormTests.Title,
                    Array.Empty<Revision>(), RebarXScheduleSheet.NumberOf(SheetSize.A1, type));
                var page = Assert.Single(pages);
                var sheet = BarScheduleSheet.Of(type.Mark + " bar schedule", pages);
                Assert.Equal(("Segoe UI", 5d, 5d, 199d, 287d), (sheet.Font, sheet.LeftMm, sheet.TopMm, sheet.ColumnsMm.Sum(), sheet.RowsMm.Sum()));
                // A printer makes its columns wider than the screen, and all of them have to stand on one page (#2936).
                Assert.Equal(90, sheet.PrintPercent);
                var cells = sheet.Cells.ToDictionary(c => (c.Range.FirstRow, c.Range.FirstColumn));
                Assert.Equal(10, cells[(1, 1)].Points);
                Assert.All(sheet.Cells.Where(c => c.Range.FirstRow > 1), c => Assert.Equal(7.5, c.Points));
                for (int col = 1; col <= 17; col++)
                {
                    Assert.True(cells[(8, col)].Wraps);
                    Assert.Equal(PrintedBorder.Thick, cells[(9, col)].Top);
                    Assert.Equal(PrintedBorder.Thick, cells[(29, col)].Bottom);
                    Assert.Equal(PrintedBorder.Thin, cells[(28, col)].Bottom);
                }
                Assert.All(sheet.Cells.Where(c => c.Value.Kind == CellKind.Number), c =>
                    Assert.Equal(BarScheduleFormTests.Printed(c.Range.FirstColumn == 16 ? 11 : c.Range.FirstColumn - 1), c.NumberFormat));
                for (int i = 0; i < 21; i++)
                    Assert.Equal(i < page.Rows.Count ? page.Rows[i] : Enumerable.Repeat("", 17),
                        Enumerable.Range(1, 17).Select(j => Shown(cells[(9 + i, j)])));
                Assert.Equal(page.Total, Shown(cells[(30, 16)]));
                Assert.Equal(BarScheduleForm.Columns.Select(c => c.Header), Enumerable.Range(1, 17).Select(j => Shown(cells[(8, j)])));
                foreach (string line in page.StatusLegend.Concat(page.Notes).Append(page.Conformity).Append(page.Page).Append(page.Reference))
                    Assert.Contains(line, sheet.Cells.Select(Shown));
                if (name == "11-four-sections") Assert.Equal("03 01", Shown(cells[(2, 15)]));
                if (name == "01-simple-pile")
                    Assert.Equal(("P1-01", "00", 1849.6), (cells[(9, 2)].Value.Text, cells[(9, 8)].Value.Text, cells[(9, 16)].Value.Number));
            }
        }

        /// <summary>The twenty-second bar starts another page.</summary>
        [Fact]
        public void Two_pages()
        {
            var prefs = new PilePreferences(12000, 40, 60, 40, 100);
            var pages = BarScheduleForm.Of(BarScheduleFormTests.Type(prefs, 21), prefs, BarScheduleFormTests.Title, Array.Empty<Revision>(), 3);
            var sheet = BarScheduleSheet.Of("P1 bar schedule", pages);
            Assert.Equal(new[] { 35, 35 }, sheet.PageRows);
            Assert.Equal(pages.Select(p => p.Total), sheet.Cells.Where(c => c.Range.FirstColumn == 16 && c.Range.FirstRow % 35 == 30).Select(Shown));
        }

        /// <summary>Excel names stay distinct after substitution and truncation.</summary>
        [Fact]
        public void Names()
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string Name(string mark) => BarScheduleSheet.NameOf(mark, used);
            Assert.Equal("P-1 bar schedule", Name("P/1"));
            Assert.Equal("-A bar schedule", Name("'A"));
            Assert.Equal(new string('a', 18) + " bar schedule", Name(new string('a', 40)));
            Assert.Equal(new string('A', 16) + " 2 bar schedule", Name(new string('A', 19)));
            Assert.Equal(new string('b', 17) + " bar schedule", Name(new string('b', 17) + "\U0001F600"));
            Assert.Equal("X-- bar schedule", Name("X\uD800\t"));
        }
    }
}
