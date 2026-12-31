using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    public class ProjectPaperTests
    {
        [Fact]
        public void DrawingHasNoFixedPaper()
        {
            var folder = Path.Combine(AppContext.BaseDirectory, "../../../../../modules/rebarx/mbi.rebarx.project/Drawing");
            var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
            Assert.NotEmpty(files);
            foreach (var file in files)
                Assert.DoesNotMatch(@"\bSheetSize\s*\.\s*A[0-3]\b", File.ReadAllText(file));
        }

        [Fact]
        public void MarkMovesWithPaper()
        {
            var words = new[] { new Bounds(296, 11, 298, 15) };
            Assert.Equal(2, Math.Abs(CentringMarks.Move(SheetSize.A2, words, 10, 10)));
            Assert.Equal(0, CentringMarks.Move(SheetSize.A3, words, 10, 10));

            // The top mark stands at the paper's own height.
            var high = new[] { new Bounds(296, 405, 298, 409) };
            Assert.Equal(2, Math.Abs(CentringMarks.Move(SheetSize.A2, high, 10, 10)));
            Assert.Equal(0, CentringMarks.Move(SheetSize.A1, high, 10, 10));
        }

        private static RebarXRead Read(WorkbookSnapshot book) =>
            RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);

        private static void Check(PlatformSheet sheet, SheetSize size, int number, int total)
        {
            Assert.NotNull(sheet);
            Assert.Same(size, sheet.Size);
            var layers = sheet.Viewports[0].Scene.Layers;
            var frame = Assert.Single(layers.Single(l => l.Id == "sheet.frame").Primitives.OfType<Polyline>());
            Assert.Equal(SheetFrame.Inside(size, SheetFrame.DefaultMarginMm), Bounds.Of(frame.Points));
            var title = layers.Single(l => l.Id == "block.title").Primitives.OfType<Label>().Select(l => l.Text);
            Assert.Contains("SHEET SIZE", title);
            Assert.Contains(size.Name, title);
            Assert.Contains(number + " OF " + total, title);
        }

        [Fact]
        public void SameReadAlternatesSizes()
        {
            var read = Read(Example.Workbook(Sheet.Read(RebarXTables.References,
                Enumerable.Range(1, 200).Select(i => Sheet.Row("GENERAL ARRANGEMENT", "GA-" + i)).ToArray())));
            var large = RebarXSheets.Of(read, size: SheetSize.A0);
            var small = RebarXSheets.Of(read, size: SheetSize.A3);
            var elevation = large.SheetOf("P1", out _);
            Assert.Equal(4, large.Numbers.Total);
            Check(elevation, SheetSize.A0, 2, 4);
            Assert.Contains("SEE SHEET 4", Words(elevation));
            Assert.Null(small.SheetOf("P1", out var why));
            Assert.False(string.IsNullOrWhiteSpace(why));
            Check(large.ScheduleSheetOf("P1", out _), SheetSize.A0, 3, large.Numbers.Total);
            var fit = small.Numbers["P1"];
            Check(small.ScheduleSheetOf("P1", out _), SheetSize.A3, fit.Schedule, fit.Sheets);
            Check(small.ListsSheetOf("P1", out _), SheetSize.A3, fit.Sheets, fit.Sheets);
            Check(large.ListsSheetOf("P1", out _), SheetSize.A0, 4, 4);
            Assert.Same(elevation, large.SheetOf("P1", out _));
        }

        private static string[] Words(PlatformSheet sheet) =>
            sheet.Viewports.SelectMany(v => v.Scene.Layers).SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text).ToArray();

        internal static async Task<RebarXRead> TwoTypes()
        {
            var sample = await SheetTextFitTests.Book(11);
            var types = new[] { "P1", "P2" };
            var roles = new[] { "Owner", "PMO", "Contractor", "Owner's designer", "Contractor's designer", "Owner's consultant" };
            return Read(Example.Workbook(sample.Tables[PileTables.Settings], sample.Tables[PileTables.Revisions],
                sample.Tables[PileTables.References], Sheet.Read(RebarXTables.Parties, roles.Select(r => Sheet.Row(r, r)).ToArray()),
                Sheet.Read(RebarXTables.PileTypes, types.Select(m => Sheet.Row(m, 1200, 100, 9000, 4)).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, types.SelectMany(m => new[] {
                    Sheet.Row(m, 1, 4500, 12, 25), Sheet.Row(m, 2, 4500, 6, 25) }).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, types.SelectMany(m => new[] {
                    Sheet.Row(m, 1, 3000, 12, 100), Sheet.Row(m, 2, 3000, 12, 150), Sheet.Row(m, 3, 3000, 12, 100) }).ToArray()),
                Sheet.Read(RebarXTables.RingZones, types.Select(m => Sheet.Row(m, 1, 9000, 20, 2000)).ToArray()),
                Sheet.Read(RebarXTables.Piles, types.Select((m, i) => Sheet.Row("A" + i, m, 1000 + 4 * i, 2000, -2, -11.1, null, "PC1")).ToArray())));
        }

        [Fact]
        public async Task WarningsCoverEverySectionsPage()
        {
            var read = await TwoTypes();
            string[] Warnings(params int[] previews)
            {
                var sheets = RebarXSheets.Of(read, size: SheetSize.A3);
                Assert.Equal(2, sheets.SectionPages("P2"));
                foreach (int page in previews) Assert.NotNull(sheets.SectionsSheetOf("P2", out _, page));
                Assert.Empty(sheets.NoSheets());
                int first = sheets.Numbers["P2"].Sections;
                foreach (int number in new[] { first, first + 1 })
                    Assert.Equal("The boxes need more height than the A3 column has. RebarX left out KEY PLAN (NTS), LEGEND, NOTES, REVISIONS on Sheet "
                        + number + ".", sheets.ColumnWarnings[number]);
                Assert.Equal(sheets.Numbers.Total - sheets.LayoutPages.Count(), sheets.Made);
                return sheets.ColumnWarnings.Values.OrderBy(w => w).ToArray();
            }
            var all = Warnings();
            Assert.Equal(all, Warnings(0));
            Assert.Equal(all, Warnings(1));
            Assert.Equal(all, Warnings(0, 1));
            Assert.Equal(all, Warnings(1, 0));
        }

        [Fact]
        public async Task SectionsArePlannedForEachPaper()
        {
            var read = Read(await SheetTextFitTests.Book(11));
            var type = Assert.Single(read.Schedule.Types);
            var sheets = RebarXSheets.Of(read, size: SheetSize.A0);
            Assert.Equal(1, RebarXSheet3.Count(SheetSize.A2, type));
            Assert.Equal(2, RebarXSheet3.Count(SheetSize.A3, type));
            Assert.Equal(1, sheets.SectionPages(type.Mark));
            Check(sheets.SectionsSheetOf(type.Mark, out _), SheetSize.A0, 3, 4);
            Assert.Contains(Words(sheets.SheetOf(type.Mark, out _)), text => text.Contains("SEE SHEET 3"));
            Assert.Equal(1, RebarXSheet3.Count(SheetSize.A2, type));
        }

        [Fact]
        public async Task CasesUseRequestedPaper()
        {
            for (int n = 1; n <= 27; n++)
            {
                var read = Read(await SheetTextFitTests.Book(n));
                foreach (var size in new[] { SheetSize.A2, SheetSize.A3 })
                {
                    var sheets = RebarXSheets.Of(read, size: size);
                    Assert.NotEmpty(read.Schedule.Types);
                    Assert.True(sheets.Numbers.Total > 0);
                    foreach (var type in read.Schedule.Types)
                    {
                        var mark = type.Mark;
                        var fit = sheets.Numbers[mark];
                        Assert.NotNull(fit);
                        void Verify(PlatformSheet sheet, string why)
                        {
                            if (sheet == null)
                            {
                                Assert.True(why.Contains("drawings") || why.Contains("details") || why.Contains("Cage length"), why);
                                return;
                            }
                            Assert.Null(why);
                            Assert.Same(size, sheet.Size);
                            JoinedColumnTests.Check(sheet);
                        }
                        Verify(sheets.SheetOf(mark, out var reason), reason);
                        var schedule = sheets.ScheduleSheetOf(mark, out reason);
                        Assert.NotNull(schedule);
                        Verify(schedule, reason);
                        Assert.Equal(RebarXSheet3.Count(size, type), sheets.SectionPages(mark));
                        for (int i = 0; i < sheets.SectionPages(mark); i++)
                            Verify(sheets.SectionsSheetOf(mark, out reason, i), reason);
                        if (sheets.NeedsListsSheet(mark)) Verify(sheets.ListsSheetOf(mark, out reason), reason);
                    }
                }
            }
        }
    }
}
