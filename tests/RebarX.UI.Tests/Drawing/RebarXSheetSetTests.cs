using System;
using System.Collections.Generic;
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
    /// <summary>The layouts keep every printed item and every view of the numbered sheets.</summary>
    public class RebarXSheetSetTests
    {
        private static RebarXSheets Sheets(WorkbookSnapshot book, SheetSize size = null) =>
            RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(t => t,
                t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance), size: size);

        private static IEnumerable<string> Words(Scene paper, string id) => paper.Layers.Where(l => l.Id == id)
            .SelectMany(l => l.Primitives).OfType<Label>().Select(l => l.Text);

        private static SheetSet Check(RebarXSheets sheets)
        {
            var set = RebarXSheetSet.Of(sheets, out var skipped);
            Assert.Equal(ModelUnit.Millimetres, set.Unit);
            var frame = Assert.Single(set.Frames).Value;
            Assert.Contains(frame.Layers, l => l.Id == "sheet.frame");
            Assert.Contains(frame.Layers, l => l.Id == "sheet.grid");
            Assert.All(frame.Layers, l => Assert.Contains(l.Id, new[] { "sheet.frame", "sheet.grid", "sheet.blocks",
                "block.project", "block.owner", "block.contractor", "block.contractor-designer", "block.owner-designer",
                "block.owner-consultant", "block.pmo" }));
            int index = 0;
            void Page(PlatformSheet sheet, int number)
            {
                if (sheet == null)
                {
                    Assert.False(string.IsNullOrWhiteSpace(skipped[number]));
                    return;
                }
                var page = set.Pages[index++];
                Assert.Same(sheets.Size, page.Size);
                Assert.StartsWith(number + " - ", page.TabName);
                Assert.Contains(number + " OF " + sheets.Numbers.Total, Words(page.Paper, "block.title"));
                var original = sheet.Find(RebarXSheet2.PaperId).Scene;
                foreach (var (box, bounds) in sheets.Columns[number].Placed)
                {
                    if (!frame.Layers.Any(l => l.Id == "block." + box.Id)) continue;
                    // The sheet border supplies the top edge when a box fills the column.
                    if (bounds.MaxY == RebarXSheet2.BlocksColumn(page.Size).MaxY) continue;
                    var rule = new Bounds(bounds.MinX, bounds.MaxY, bounds.MaxX, bounds.MaxY);
                    Assert.Contains(rule, Rules(frame));
                    Assert.DoesNotContain(rule, Rules(page.Paper));
                }
                var combined = frame.Layers.Concat(page.Paper.Layers).ToArray();
                Assert.Equal(original.Layers.Select(l => l.Id).OrderBy(x => x),
                    combined.Select(l => l.Id).Distinct().OrderBy(x => x));
                foreach (var layer in original.Layers)
                {
                    var actual = combined.Where(l => l.Id == layer.Id).SelectMany(l => l.Primitives).ToArray();
                    Assert.Equal(layer.Primitives.Count, actual.Length);
                    Assert.Equivalent(layer.Primitives, actual, strict: true);
                }
                var views = sheet.Viewports.Where(v => v.Id != RebarXSheet2.PaperId).ToArray();
                Assert.Equal(views.Length, page.Views.Count);
                for (int i = 0; i < views.Length; i++)
                {
                    var view = page.Views[i];
                    // The box may grow (ViewportsKeepRoom), and the drawing stays where the sheet has it.
                    Assert.True(view.Paper.Contains(views[i].Paper), views[i].Id + " " + views[i].Paper + " in " + view.Paper);
                    var middle = views[i].Transform.ToPaper(view.Centre);
                    Assert.Equal(view.Paper.Centre.X, middle.X, 6);
                    Assert.Equal(view.Paper.Centre.Y, middle.Y, 6);
                    Assert.Equal(views[i].Transform.Ratio, view.Drawing.Ratio);
                    Assert.Equal(views[i].Scene.LocalOrigin, view.Drawing.Scene.LocalOrigin);
                    var expected = views[i].Scene.Layers;
                    var actual = view.Drawing.Scene.Layers;
                    Assert.Equal(expected.Select(l => l.Id), actual.Select(l => l.Id));
                    for (int j = 0; j < expected.Count; j++)
                    {
                        Assert.Equal(expected[j].Primitives.Count, actual[j].Primitives.Count);
                        for (int k = 0; k < expected[j].Primitives.Count; k++)
                            Assert.Equivalent(expected[j].Primitives[k], actual[j].Primitives[k], strict: true);
                    }
                    Assert.Equal(views[i].Scene.VerticalExaggeration, view.Drawing.Scene.VerticalExaggeration);
                    Assert.Equal(views[i].Scene.Version, view.Drawing.Scene.Version);
                    Assert.Equal(DrawingPlacement.Placed, view.Drawing.Placement);
                }
            }
            foreach (var type in sheets.Schedule.Types)
            {
                var mark = type.Mark;
                var fit = sheets.Numbers[mark];
                if (fit == null) continue;
                Page(sheets.SheetOf(mark, out _), fit.First);
                for (int i = 0; i < sheets.SectionPages(mark); i++)
                    Page(sheets.SectionsSheetOf(mark, out _, i), fit.Sections + i);
                Page(sheets.ScheduleSheetOf(mark, out _), fit.Schedule);
                if (sheets.NeedsListsSheet(mark)) Page(sheets.ListsSheetOf(mark, out _), fit.Sheets);
            }
            Assert.Equal(index, set.Pages.Count);
            Assert.Equal(sheets.Numbers.Total, index + skipped.Count);
            return set;
        }

        private static IEnumerable<Bounds> Rules(Scene paper) => paper.Layers.Where(l => l.Id == "sheet.blocks")
            .SelectMany(l => l.Primitives).OfType<Polyline>().Select(p => p.Bounds);

        /// <summary>All published case workbooks use their actual paper and numbering.</summary>
        [Theory]
        [MemberData(nameof(Cases))]
        public async Task Sample(int n)
        {
            var sheets = Sheets(await SheetTextFitTests.Book(n));
            var set = Check(sheets);
            Assert.Equal(new[] { "CONTRACTOR", "PROJECT", "OWNER" }, Words(set.Frames["A1"], "sheet.blocks"));
            Assert.All(new[] { "contractor", "project", "owner" }, id => Assert.NotEmpty(Words(set.Frames["A1"], "block." + id)));
            Assert.Equal(sheets.Numbers.Total - (n == 13 || n == 18 ? 1 : 0), set.Pages.Count);
        }

        /// <summary>The numbered examples.</summary>
        public static IEnumerable<object[]> Cases => Enumerable.Range(1, 27).Select(n => new object[] { n });

        /// <summary>The writer can explain the missing elevation without renumbering its schedule.</summary>
        [Fact]
        public async Task RefusedElevation()
        {
            var sheets = Sheets(await SheetTextFitTests.Book(13));
            Assert.Null(sheets.SheetOf(sheets.Schedule.Types.Single().Mark, out string why));
            var set = RebarXSheetSet.Of(sheets, out var skipped);
            Assert.Equal(why, skipped[1]);
            var schedule = Assert.Single(set.Pages);
            Assert.StartsWith("2 - ", schedule.TabName);
            Assert.Contains("2 OF 2", Words(schedule.Paper, "block.title"));
            Assert.Contains("REVISIONS", Words(schedule.Paper, "sheet.blocks"));
            Assert.NotEmpty(Words(schedule.Paper, "block.revisions"));
        }

        /// <summary>Types without a cage consume no numbers.</summary>
        [Fact]
        public void NoCage()
        {
            var sheets = Sheets(Example.Workbook(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P2", 1200, 75, 18000, 1))));
            Assert.Equal(0, sheets.Numbers.Total);
            Assert.Throws<InvalidOperationException>(() => RebarXSheetSet.Of(sheets, out _));
        }

        /// <summary>A refused type between two printable types takes no number.</summary>
        [Fact]
        public void UndrawableType()
        {
            var rows = Example.Rows();
            TableSnapshot Between(TableSchema schema, string key, params object[] middle) =>
                Sheet.Read(schema, rows[key].Concat(new[] { middle }).Concat(rows[key].Select(row =>
                    new object[] { "P3" }.Concat(row.Skip(1)).ToArray())).ToArray());
            var sheets = Sheets(Example.Workbook(
                Between(RebarXTables.PileTypes, PileTables.Types, "P2", 7812.5, 75, 0.03, 1),
                Between(RebarXTables.LongitudinalZones, PileTables.Longitudinal, "P2", 1, 0.03, 16, 20),
                Between(RebarXTables.SpiralZones, PileTables.Spiral, "P2", 1, 0.03, 10, 150)));
            Assert.Null(sheets.Numbers["P2"]);
            var set = Check(sheets);
            Assert.Equal(4, set.Pages.Count);
            Assert.Contains("PILE TYPE P3", Words(set.Pages[2].Paper, "block.title"));
        }

        /// <summary>Use the same paper for the frame, continuation pages and schedule.</summary>
        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        public async Task SmallerPaper(int size)
        {
            var sheets = RebarXSheets.Of(await ProjectPaperTests.TwoTypes(), size: size == 2 ? SheetSize.A2 : SheetSize.A3);
            Assert.Equal(size == 2 ? 1 : 3, sheets.SectionPages("P2"));
            var set = Check(sheets);
            Assert.Equal(sheets.Numbers.Total, set.Pages.Count);
            Assert.Equal(new[] { "CONTRACTOR", "CONTRACTOR'S DESIGNER", "OWNER'S CONSULTANT", "OWNER'S DESIGNER",
                "PROJECT MANAGEMENT (PMO)", "PROJECT", "OWNER" }, Words(set.Frames[sheets.Size.Name], "sheet.blocks"));
        }

        /// <summary>A continuation can carry only the head and toe, at the scales of their own views.</summary>
        [Fact]
        public void DetailsAlone()
        {
            var sheets = Sheets(Example.Workbook());
            var elevation = sheets.SheetOf("P1", out _);
            var head = elevation.Find(RebarXSheet2.HeadDetailSlot);
            var toe = elevation.Find(RebarXSheet2.ToeDetailSlot);
            var details = new PlatformSheet(sheets.Size, new[] { elevation.Find(RebarXSheet2.PaperId), head, toe }, elevation.Print);
            var page = new RebarXSheetSet.Page("P1", 1, details, sheets.Columns[1]);
            var views = Assert.Single(RebarXSheetSet.Build(new[] { page }).Pages).Views;
            Assert.Equal(new[] { head.Scene, toe.Scene }, views.Select(v => v.Drawing.Scene));
            Assert.Equal(new[] { head.Transform.Ratio, toe.Transform.Ratio }, views.Select(v => v.Drawing.Ratio));
        }

        /// <summary>Repeated revisions and missing parties never become shared content.</summary>
        [Fact]
        public void ThreeTypesWithLists()
        {
            var tables = RebarXSheetsTests.Copies(3).Concat(new[] {
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("A", "2026-01-01", "First"), Sheet.Row("B", "2026-01-02", "Second")),
                Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", "Example owner"), Sheet.Row("Contractor", "Example contractor")),
                Sheet.Read(RebarXTables.References, Enumerable.Range(1, 200).Select(i => Sheet.Row("GENERAL ARRANGEMENT", "GA-" + i)).ToArray())
            });
            var set = Check(Sheets(Example.Workbook(tables.ToArray())));
            Assert.Equal(9, set.Pages.Count);
            var frame = set.Frames["A1"];
            Assert.Contains("OWNER", Words(frame, "sheet.blocks"));
            Assert.Contains("CONTRACTOR", Words(frame, "sheet.blocks"));
            Assert.DoesNotContain("OWNER'S DESIGNER", Words(frame, "sheet.blocks"));
            Assert.All(set.Pages, page =>
            {
                Assert.Contains("REVISIONS", Words(page.Paper, "sheet.blocks"));
                Assert.Contains("B", Words(page.Paper, "block.revisions"));
                Assert.Contains("A", Words(page.Paper, "block.revisions"));
            });
        }

        /// <summary>Tab restrictions apply only to the tab, even for collisions after shortening.</summary>
        [Fact]
        public void TabNames()
        {
            string[] marks = { "P1, north", "P1/2", " P1 ", "p1", "P1", new string('A', 300), SheetPage.RefusedInTabNames };
            var tabs = marks.Select((mark, i) => RebarXSheetSet.TabName(mark, i + 1)).ToArray();
            Assert.Equal(tabs.Length, tabs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            foreach (var tab in tabs) new SheetPage(tab, tab, SheetSize.A1, null, []);
        }

        /// <summary>A contractor below the owner moves its box. A changed name alone also keeps the whole box local.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void DifferentOwnerBox(bool moves)
        {
            RebarXSheetSet.Page Schedule(int number, params object[][] parties)
            {
                var sheets = Sheets(Example.Workbook(Sheet.Read(RebarXTables.Parties, parties)));
                var sheet = sheets.ScheduleSheetOf("P1", out _);
                return new RebarXSheetSet.Page("P1", number, sheet, sheets.Columns[sheets.Numbers["P1"].Schedule]);
            }
            var owner = Sheet.Row("Owner", "Example owner");
            var second = moves ? Schedule(2, owner, Sheet.Row("Contractor", "Example contractor"))
                               : Schedule(2, Sheet.Row("Owner", "Second owner"));
            var set = RebarXSheetSet.Build(new[] { Schedule(1, owner), second });
            Assert.Empty(Words(set.Frames["A1"], "sheet.blocks"));
            Assert.All(set.Pages, p =>
            {
                Assert.Contains("OWNER", Words(p.Paper, "sheet.blocks"));
                Assert.NotEmpty(Words(p.Paper, "block.owner"));
            });
        }

        /// <summary>Only the CAD tab substitutes punctuation in a type mark.</summary>
        [Theory]
        [InlineData("P1/2")]
        [InlineData("P1, north")]
        public void PrintedMark(string mark)
        {
            var rows = Example.Rows();
            TableSnapshot Renamed(TableSchema schema, string key) => Sheet.Read(schema, rows[key]
                .Select(row => new object[] { mark }.Concat(row.Skip(1)).ToArray()).ToArray());
            var sheets = Sheets(Example.Workbook(Renamed(RebarXTables.PileTypes, PileTables.Types),
                Renamed(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Renamed(RebarXTables.SpiralZones, PileTables.Spiral), Renamed(RebarXTables.RingZones, PileTables.Rings)));
            Assert.All(Check(sheets).Pages, page =>
                Assert.Contains("PILE TYPE " + mark, Words(page.Paper, "block.title")));
        }
    }
}
