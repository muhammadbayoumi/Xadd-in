using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The table that keeps the bar schedule's lines of each issue, and the Rev column printed from it (#1652).</summary>
    public class IssuedLinesTests
    {
        private static ScheduleLine[] Lines(PileInput input) =>
            PileSchedule.Build(input.Project).Types.SelectMany(BarScheduleForm.LinesOf).ToArray();

        // The kept table as it is read back from a workbook.
        private static TableSnapshot Kept(ScheduleIssues issues) => Kept(IssuedLinesTable.Rows(issues));

        private static TableSnapshot Kept(IEnumerable<IReadOnlyDictionary<string, CellValue>> rows) =>
            Sheet.Read(IssuedLinesTable.Schema, rows.Select(row => IssuedLinesTable.Schema.Columns.Select(c =>
                row[c.Header].Kind == CellKind.Number ? row[c.Header].Number : row[c.Header].IsBlank ? null : (object)row[c.Header].Text).ToArray()).ToArray());

        private static WorkbookSnapshot With(WorkbookSnapshot book, TableSnapshot kept) => Sheet.Workbook(book.Tables.Values.Concat(new[] { kept }).ToArray());

        private static TableSnapshot Revisions(params string[] revs) =>
            Sheet.Read(RebarXTables.Revisions, revs.Select(rev => Sheet.Row(rev, "2026-01-01", "Issue " + rev)).ToArray());

        private static string Show(ScheduleIssues issues) => string.Join("\n", issues.All.SelectMany(issue => issue.Lines.Select(line =>
            string.Join("|", new[] { issue.Rev, line.Member, line.BarMark, line.Mass }.Concat(line.Cells)))));

        [Fact]
        public void The_issues_kept_are_the_issues_read_in_any_order_of_the_rows()
        {
            ScheduleLine[] lines = Lines(PileInput.Read(Example.Workbook()));
            ScheduleIssues issues = ScheduleIssues.None.With(new ScheduleIssue("B", lines)).With(new ScheduleIssue("007", lines.Skip(1)))
                                                       .With(new ScheduleIssue("A", lines));
            var rows = IssuedLinesTable.Rows(issues);
            Assert.Equal(3 * lines.Length - 1, rows.Count);
            Assert.Equal(Show(issues), Show(IssuedLinesTable.Read(Kept(rows).Rows)));

            ScheduleIssues turned = IssuedLinesTable.Read(Kept(rows.Reverse()).Rows);
            Assert.Equal(new[] { "B", "007", "A" }, turned.All.Select(i => i.Rev));
            Assert.Equal(issues.Marks(lines, "C"), turned.Marks(lines, "C"));
        }

        [Fact]
        public void Rows_that_name_no_line_of_an_issue_are_left_out()
        {
            ScheduleIssues read = IssuedLinesTable.Read(Sheet.Read(IssuedLinesTable.Schema,
                Sheet.Row("0", 1, "P1", "P1-01", "H25"), Sheet.Row(null, 1, "P1", "P1-02"), Sheet.Row("1", "two", "P1", "P1-01"),
                Sheet.Row("1", 2, "P1", null), Sheet.Row(Sheet.Error(2042), 2, "P1", "P1-01")).Rows);
            Assert.Equal("P1-01", Assert.Single(Assert.Single(read.All).Lines).BarMark);
        }

        /// <summary>The kept table is RebarX's own: no input table, so no workbook gets it when its tables are created.</summary>
        [Fact]
        public void The_kept_table_is_no_input_table()
        {
            Assert.DoesNotContain(RebarXTables.All, t => t.TableId == IssuedLinesTable.Schema.TableId);
            Assert.Equal(new[] { "Rev", "Issue" }.Concat(BbsSchedule.Columns.Select(c => c.Header)), IssuedLinesTable.Schema.Columns.Select(c => c.Header));
            Assert.Empty(PileInput.Read(Example.Workbook()).Issues.All);
        }

        /// <summary>A line keeps each cell its form prints, so a cell the form gains without the kept table fails here.</summary>
        [Fact]
        public void A_kept_line_has_every_cell_the_form_prints()
        {
            PileSchedule schedule = PileSchedule.Build(PileInput.Read(Example.Workbook()).Project);
            foreach (PileTypeSchedule type in schedule.Types)
            {
                var rows = BarScheduleForm.Of(type, schedule.Preferences, BarScheduleFormTests.Title, Array.Empty<Revision>(), 3).SelectMany(p => p.Rows).ToArray();
                ScheduleLine[] lines = BarScheduleForm.LinesOf(type).ToArray();
                Assert.Equal(rows.Select(r => string.Join("|", r.Skip(1).Where(c => c.Length > 0))),
                             lines.Select(l => string.Join("|", new[] { l.BarMark }.Concat(l.Cells).Concat(new[] { l.Mass }).Where(c => c.Length > 0))));
                Assert.All(lines, l => Assert.Equal(type.Mark, l.Member));
            }
        }

        /// <summary>
        /// The example issued as Rev 0, then a wider pitch in its second spiral zone with Rev 1 in Revisions: the changed lines, and no other, print 1 in
        /// the form of the workbook's kept table, on each page.
        /// </summary>
        [Fact]
        public void The_form_prints_the_Rev_of_each_changed_line()
        {
            ScheduleLine[] before = Lines(PileInput.Read(Example.Workbook()));
            TableSnapshot kept = Kept(ScheduleIssues.None.With(new ScheduleIssue("0", before)));
            WorkbookSnapshot book = With(Example.Workbook(Revisions("0", "1"), Sheet.Read(RebarXTables.SpiralZones,
                                                          Sheet.Row("P1", 1, 3000, 12, 100), Sheet.Row("P1", 2, 15000, 12, 200))), kept);

            RebarXRead read = RebarXRead.Of(RebarXTables.All.Concat(new[] { IssuedLinesTable.Schema }).ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])),
                                            TextHasher.Instance);
            var was = before.ToDictionary(l => l.BarMark, l => string.Join("|", l.Cells));
            var expected = new List<string>();
            var printed = new List<string>();
            foreach (PileTypeSchedule type in read.Schedule.Types)
            {
                expected.AddRange(BarScheduleForm.LinesOf(type).Select(l => l.BarMark + (was.TryGetValue(l.BarMark, out string cells) && cells == string.Join("|", l.Cells) ? "" : " 1")));
                printed.AddRange(BarScheduleForm.Of(type, read.Schedule.Preferences, BarScheduleFormTests.Title, read.Input.Revisions, 3, read.Input.Issues)
                                                .SelectMany(p => p.Rows).Select(r => (r[1] + " " + r[16]).TrimEnd()));
            }
            Assert.Equal(expected, printed);
            Assert.Contains(printed, p => p.EndsWith(" 1"));
            Assert.Contains(printed, p => !p.EndsWith(" 1"));
        }

        /// <summary>The PDF and the workbook's sheets print the form's Revs: both change once an issue is kept, and not before.</summary>
        [Fact]
        public void The_PDF_and_the_sheets_print_the_kept_Revs()
        {
            ScheduleLine[] before = Lines(PileInput.Read(Example.Workbook()));
            WorkbookSnapshot book = Example.Workbook(Example.SettingsWithStock(9000), Revisions("0", "1"));
            ScheduleIssues issues = ScheduleIssues.None.With(new ScheduleIssue("0", before));

            int Marked(TableSnapshot kept)
            {
                WorkbookSnapshot now = kept == null ? book : With(book, kept);
                var reads = now.Tables.Values.ToDictionary(t => RebarXTables.Find(t.TableId) ?? IssuedLinesTable.Schema, ReadResult.Of);
                var set = RebarXInputs.SheetsOf(RebarXSheets.DefaultSize, book, DateTimeOffset.MinValue, "Book", reads, TextHasher.Instance);
                return set.Printed.SelectMany(s => s.Cells).Count(c => c.Range.FirstColumn == 17 && c.Value.ToString() == "1");
            }

            PileInput input = PileInput.Read(book);
            int changed = PileSchedule.Build(input.Project).Types.Sum(t => issues.Marks(BarScheduleForm.LinesOf(t), "1").Count(r => r == "1"));
            Assert.True(changed > 0);
            Assert.Equal(changed, Marked(Kept(issues)) - Marked(null));

            PileSchedule schedule = PileSchedule.Build(input.Project);
            TrueTypeFont font = SheetFont.Read(out _);
            byte[] Pdf(ScheduleIssues kept) => BarSchedulePdf.Write(SheetSize.A1, schedule.Types[0], schedule.Preferences, BarScheduleFormTests.Title, input.Revisions, font, kept);
            Assert.Equal(Pdf(null), Pdf(ScheduleIssues.None));
            Assert.NotEqual(Pdf(null), Pdf(issues));
        }
    }
}
