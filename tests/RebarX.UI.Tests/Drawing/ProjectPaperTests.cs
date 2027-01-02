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

        internal static PileTypeSchedule ChainType(WorkbookSnapshot sample, string kind, int[] ends, bool alternate)
        {
            var rows = Enumerable.Range(0, ends.Length - 1);
            bool Other(int i) => alternate && i % 2 == 1;
            int Length(int i) => ends[i + 1] - ends[i];
            return Read(Example.Workbook(sample.Tables[PileTables.Settings],
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1000, 100, 12000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, kind == "LONGITUDINAL"
                    ? rows.Select(i => Sheet.Row("P1", i + 1, Length(i), 8, Other(i) ? 20 : 16)).ToArray()
                    : new[] { Sheet.Row("P1", 1, 12000, 8, 16) }),
                Sheet.Read(RebarXTables.SpiralZones, rows.Where(i => kind == "SPIRAL")
                    .Select(i => Sheet.Row("P1", i + 1, Length(i), Other(i) ? 10 : 12, Other(i) ? 150 : 100)).ToArray()),
                Sheet.Read(RebarXTables.RingZones, rows.Where(i => kind == "RING")
                    .Select(i => Sheet.Row("P1", i + 1, Length(i), Other(i) ? 16 : 20, 100)).ToArray()),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2, -14.1, null, "PC1")))).Schedule.Types.Single();
        }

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
            var compact = small.SheetOf("P1", out var why);
            Assert.Null(why);
            Check(compact, SheetSize.A3, small.LayoutPages.Count() + 1, small.Numbers.Total);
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

        private sealed class DetailLog : IModuleLog
        {
            internal int Warnings;
            void IModuleLog.Info(string message) { }
            void IModuleLog.Error(string message, Exception exception) => throw exception;
            void IModuleLog.Warning(string message)
            {
                if (message.EndsWith("omits details.")) Warnings++;
            }
        }

        /// <summary>A warning belongs to the pile type, including when the last page opens first.</summary>
        [Fact]
        public async Task DetailWarningOnce()
        {
            var sample = await SheetTextFitTests.Book(11);
            var read = Read(Example.Workbook(sample.Tables[PileTables.Settings],
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1000, 100, 12000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 12000, 8, 16)),
                Sheet.Read(RebarXTables.SpiralZones, Enumerable.Range(1, 12).Select(i => Sheet.Row("P1", i, 1000, 12, i % 4 < 2 ? 100 : 150)).ToArray()),
                Sheet.Read(RebarXTables.RingZones),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2, -14.1, null, "PC1"))));
            var log = new DetailLog();
            var sheets = RebarXSheets.Of(read, log, SheetSize.A3);
            int last = sheets.SectionPages("P1") - 1;
            Assert.True(last >= 2);
            Assert.NotNull(sheets.SectionsSheetOf("P1", out _, last));
            Assert.Equal(1, log.Warnings);
            Assert.NotNull(sheets.SectionsSheetOf("P1", out _, last - 1));
            Assert.Equal(1, log.Warnings);
        }

        /// <summary>Preview and export receive the same missing intervals.</summary>
        [Fact]
        public async Task CrowdedZonesReachProjectWarnings()
        {
            var sample = await SheetTextFitTests.Book(11);
            var read = Read(Example.Workbook(sample.Tables[PileTables.Settings],
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 1000, 100, 12000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 12000, 8, 16)),
                Sheet.Read(RebarXTables.SpiralZones, Enumerable.Range(1, 60).Select(i => Sheet.Row("P1", i, 200, 12, 100)).ToArray()),
                Sheet.Read(RebarXTables.RingZones),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2, -14.1, null, "PC1"))));
            var sheets = RebarXSheets.Of(read, size: SheetSize.A3);
            Assert.NotNull(sheets.SheetOf("P1", out _));
            var warnings = mbi.rebarx.ui.results.ProjectWarnings.Of(sheets.Size, read, sheets.Drawings.LeftOut,
                zoneWarnings: sheets.ZoneWarnings);
            var finding = Assert.Single(warnings.Types.SelectMany(t => t.Findings), f => f.RuleId.EndsWith(" zones"));
            Assert.Contains("and 27 more", finding.Title);
            Assert.DoesNotContain("SPIRAL 1400-", finding.Title);
            Assert.Contains("SPIRAL 11800-12000 mm", finding.Detail);
            Assert.Contains("Cage", finding.Detail);
            Assert.Contains("SPIRAL 200-400 mm (200 mm)", finding.Title);
        }

        /// <summary>A failed section has its own page and reason, separate from the ends and schedule.</summary>
        [Fact]
        public async Task RefusedCutsLeaveTheEndsAndScheduleNumbered()
        {
            var sample = await SheetTextFitTests.Book(11);
            var read = Read(Example.Workbook(sample.Tables[PileTables.Settings],
                Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P1", 10000, 100, 20000, 1)),
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 20000, 8, 16)),
                Sheet.Read(RebarXTables.SpiralZones), Sheet.Read(RebarXTables.RingZones),
                Sheet.Read(RebarXTables.Piles, Sheet.Row("A1", "P1", 1000, 2000, -2, -22.1, null, "PC1"))));
            var sheets = RebarXSheets.Of(read, size: SheetSize.A3);
            var fit = sheets.Numbers["P1"];
            Assert.NotNull(sheets.SheetOf("P1", out _));
            Assert.NotNull(sheets.SectionsSheetOf("P1", out _, 0));
            Assert.Null(sheets.SectionsSheetOf("P1", out string reason, 1));
            Assert.Contains("mm more drawing room", reason);
            Assert.Equal(reason, sheets.NoSheets()["P1"]);
            Assert.Equal(fit.First + 3, fit.Schedule);
        }

        [Fact]
        public async Task WarningsCoverEverySectionsPage()
        {
            var read = await TwoTypes();
            string[] Warnings(params int[] previews)
            {
                var sheets = RebarXSheets.Of(read, size: SheetSize.A3);
                Assert.Equal(3, sheets.SectionPages("P2"));
                foreach (int page in previews) Assert.NotNull(sheets.SectionsSheetOf("P2", out _, page));
                Assert.Empty(sheets.NoSheets());
                int first = sheets.Numbers["P2"].Sections;
                foreach (int number in Enumerable.Range(first, sheets.SectionPages("P2")))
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
            Assert.Equal(all, Warnings(2, 1, 0));
        }

        [Fact]
        public async Task SectionsArePlannedForEachPaper()
        {
            var read = Read(await SheetTextFitTests.Book(11));
            var type = Assert.Single(read.Schedule.Types);
            var sheets = RebarXSheets.Of(read, size: SheetSize.A0);
            Assert.Equal(1, RebarXSheet3.Count(SheetSize.A2, type));
            Assert.Equal(3, RebarXSheet3.Count(SheetSize.A3, type)); // Both ends, followed by two pages of cuts.
            Assert.Equal(1, sheets.SectionPages(type.Mark));
            Check(sheets.SectionsSheetOf(type.Mark, out _), SheetSize.A0, 3, 4);
            Assert.Contains(Words(sheets.SheetOf(type.Mark, out _)), text => text.Contains("SEE SHEET 3"));
            Assert.Equal(1, RebarXSheet3.Count(SheetSize.A2, type));
        }

        /// <summary>Follow the file names, drawings and references through all three lengths.</summary>
        [Fact]
        public void ContinuationsMoveLaterTypes()
        {
            var lengths = new[] { 9000, 12000, 15000 };
            var read = Read(Example.Workbook(
                Sheet.Read(RebarXTables.PileTypes, lengths.Select((l, i) => Sheet.Row("P" + i, 1200, 75, l)).ToArray()),
                Sheet.Read(RebarXTables.LongitudinalZones, lengths.Select((l, i) => Sheet.Row("P" + i, 1, l, 12, 25)).ToArray()),
                Sheet.Read(RebarXTables.SpiralZones, lengths.Select((l, i) => Sheet.Row("P" + i, 1, l, 12, 150)).ToArray()),
                Sheet.Read(RebarXTables.RingZones, lengths.Select((l, i) => Sheet.Row("P" + i, 1, l, 20, 2000)).ToArray()),
                Sheet.Read(RebarXTables.Piles, lengths.Select((l, i) => Sheet.Row("A" + i, "P" + i, 1000 + 5 * i, 2000, -2, -2 - l / 1000)).ToArray())));
            Assert.Equal(3, read.Schedule.Types.Select(t => t.Row.CageLength).Distinct().Count());
            foreach (var size in new[] { SheetSize.A2, SheetSize.A3 })
            {
                var sheets = RebarXSheets.Of(read, size: size);
                int layout = sheets.LayoutPages.Count();
                Assert.Equal(1, layout);
                Assert.Equal((size == SheetSize.A2 ? 9 : 12) + layout, sheets.Numbers.Total);
                int next = layout + 1;
                foreach (var type in read.Schedule.Types)
                {
                    string mark = type.Mark;
                    var fit = sheets.Numbers[mark];
                    int count = RebarXSheet3.Count(size, type);
                    Assert.Equal(next, fit.First);
                    Assert.Equal("Sheet " + next, sheets.ElevationView(mark));
                    Assert.Equal(next + count + 1, fit.Schedule);
                    Assert.Equal(fit.Schedule, ProjectSheets.ScheduleOf(size, type, next));
                    Assert.Equal("Sheet " + fit.Schedule, sheets.ScheduleSheetView(mark));
                    void Number(PlatformSheet sheet, int n)
                    {
                        Check(sheet, size, n, sheets.Numbers.Total);
                        Assert.Contains(Words(sheet), word => word.StartsWith(sheets.Title.DrawingNumber(mark, n)));
                    }
                    var elevation = sheets.SheetOf(mark, out _);
                    Number(elevation, next);
                    bool moved = elevation.Find(RebarXSheet2.HeadDetailSlot) == null;
                    if (moved)
                    {
                        Assert.Equal(2, Words(elevation).Count(w => w.EndsWith("SEE SHEET " + (next + 1))));
                        Assert.NotNull(sheets.SectionsSheetOf(mark, out _).Find(RebarXSheet2.ToeDetailSlot));
                    }
                    int cuts = next + RebarXSheet3.SectionsSheetOf(size, type) - 1;
                    if (cuts > next) Assert.Contains(Words(elevation), word => word.EndsWith("SEE SHEET " + cuts));
                    for (int p = 0; p < count; p++)
                    {
                        int n = next + p + 1;
                        Assert.Equal("Sheet " + n, sheets.SectionsView(mark, p));
                        Number(sheets.SectionsSheetOf(mark, out _, p), n);
                    }
                    Number(sheets.ScheduleSheetOf(mark, out _), fit.Schedule);
                    next = fit.Sheets + 1;
                }
                Assert.Empty(sheets.ScaleWarnings);
                Assert.Equal(next - 1, sheets.Numbers.Total);
            }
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
                                Assert.True(n == 13 || n == 18, why);
                                Assert.Contains("Cage length", why);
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
