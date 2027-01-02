using System;
using System.IO;
using System.Linq;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class NoteChoicesTests
    {
        private static readonly string AllOff = string.Join(", ", Enumerable.Range(1, 13).Select(i => $"N-{i:00} off"));

        private static RebarXSheets Sheets(string choices = null, string notes = null)
        {
            var cells = Example.ExampleDrawingSettings();
            var columns = RebarXTables.Settings.Columns.ToList();
            Array.Resize(ref cells, columns.Count);
            cells[columns.FindIndex(c => c.Header == "Note choices")] = choices;
            cells[columns.FindIndex(c => c.Header == "Project notes")] = notes;
            var book = Example.Workbook(Sheet.Read(RebarXTables.Settings, cells));
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance));
        }

        private static string[] Box(RebarXSheets sheets) => sheets.SheetOf("P1", out _).Viewports[0].Scene.Layers
            .Where(l => l.Id == "block.notes").SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();

        [Fact]
        public void MiddleOffRenumbersTheBox()
        {
            var all = Box(Sheets());
            var less = Box(Sheets("N-04 off"));
            Assert.Contains("COVER TO THE SPIRAL: 75 mm.", all);
            Assert.DoesNotContain("COVER TO THE SPIRAL: 75 mm.", less);
            Assert.Equal(all.Length - 2, less.Length);
            var numbers = less.Where(s => int.TryParse(s.TrimEnd('.'), out _)).ToArray();
            Assert.Equal(Enumerable.Range(1, numbers.Length).Select(i => i + "."), numbers);
            Assert.Equal("4.", less[Array.FindIndex(less, s => s.StartsWith("LAPS:")) - 1]);
        }

        [Fact]
        public void OnlyTypedNotesRemain()
        {
            var empty = Sheets(AllOff);
            Assert.Empty(Box(empty));
            Assert.DoesNotContain(empty.Numbers.Layout.Notes(), s => s.StartsWith("ALL DIMENSIONS"));
            Assert.Contains(empty.Numbers.Layout.Notes(), s => s.StartsWith("EASTINGS"));
            Assert.DoesNotContain(empty.Columns[empty.Numbers["P1"].First].Placed, p => p.Box.Id == "notes");
            foreach (var size in new[] { SheetSize.A0, SheetSize.A1, SheetSize.A2, SheetSize.A3 })
                Assert.Empty(empty.Read.Numbers(size)["P1"].Notes);
            var typed = Sheets(AllOff, "Check levels.\nCheck marks.");
            Assert.Equal(new[] { " PROJECT NOTES:", " Check levels.", " Check marks." }, typed.Numbers["P1"].Notes);
            Assert.Contains("PROJECT NOTES:", Box(typed));
            Assert.False(typed.NeedsListsSheet("P1"));
            var many = Sheets(AllOff, string.Join("\n", Enumerable.Repeat("Check levels.", 200)));
            Assert.True(many.NeedsListsSheet("P1"));
            Assert.NotNull(many.ListsSheetOf("P1", out _));
        }

        [Fact]
        public void ThreeOffReachPreviewPdfAndCad()
        {
            var sheets = Sheets("N-04 off, N-05 off, N-12 off");
            var box = Box(sheets);
            Assert.DoesNotContain(box, s => s.StartsWith("COVER TO") || s.StartsWith("LAPS:") || s.StartsWith("CUT LENGTHS"));
            Assert.Contains(box, s => s.StartsWith("ALL DIMENSIONS"));
            Assert.Contains("LONGER RUNS ARE LAPPED.", string.Join(" ", box));
            var set = RebarXSheetSet.Of(sheets, out var skipped);
            Assert.Empty(skipped);
            var notes = sheets.Numbers.Layout.Notes();
            Assert.Contains(notes, n => n.StartsWith("ALL DIMENSIONS"));
            Assert.Contains(notes, n => n.StartsWith("EASTINGS"));
            var layout = set.Pages.First().Paper.Layers.Single(l => l.Id == "block.notes").Primitives.OfType<Label>().Select(l => l.Text);
            Assert.All(notes, n => Assert.Contains(n, layout));
            Assert.All(set.Pages.Skip(sheets.LayoutPages.Count()), page => Assert.Equal(box, page.Paper.Layers.Where(l => l.Id == "block.notes")
                .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text)));
            var sheet = sheets.SheetOf("P1", out _);
            var pdf = CadSheetText.FromPdf(SheetPdf.Write(sheet, SheetFont.Read(out _)));
            Assert.All(box, s => Assert.Contains(s, pdf));
            Assert.DoesNotContain(pdf, s => s.StartsWith("COVER TO THE SPIRAL:"));
            foreach (bool dwg in new[] { true, false })
            {
                using var stream = new MemoryStream();
                if (dwg) SheetCad.WriteDwg(stream, sheet);
                else SheetCad.WriteDxf(stream, sheet);
                using var input = new MemoryStream(stream.ToArray());
                var document = dwg ? DwgReader.Read(input, null) : DxfReader.Read(input, null);
                Assert.Equal(pdf, CadSheetText.FromCad(document));
            }
        }

        [Fact]
        public void ScheduleFootAndChecksStayTheSame()
        {
            string[] Schedule(RebarXSheets s) => CadSheetText.FromPdf(BarSchedulePdf.Write(s.Size, s.Schedule.Types.First(),
                s.Schedule.Preferences, s.Title, s.Revisions, SheetFont.Read(out _), number: 2));
            var before = Sheets();
            var after = Sheets(AllOff);
            Assert.Equal(Schedule(before), Schedule(after));
            Assert.Equal(before.Schedule.Issues.Select(i => i.RuleId), after.Schedule.Issues.Select(i => i.RuleId));
        }
    }
}
