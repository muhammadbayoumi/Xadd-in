using System;
using System.IO;
using System.Linq;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.modules;
using mbi.platform.validation;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    public class JoinedColumnTests
    {
        private static readonly TitleBlock Blank = new TitleBlock("", "", "", "", "", "", TitleBlock.DefaultStatus, "", null);

        internal static Bounds[] Frames(Scene scene, SheetSize size)
        {
            var column = RebarXSheet2.BlocksColumn(size);
            var lines = scene.Layers.Single(l => l.Id == "sheet.blocks").Primitives.OfType<Polyline>().ToArray();
            // The sheet frame already supplies three sides of the rectangle.
            var side = Assert.Single(lines, l => l.Bounds.Height > 0);
            Assert.Equal(new Bounds(column.MinX, column.MinY, column.MinX, column.MaxY), side.Bounds);
            var cuts = lines.Where(l => l != side).OrderBy(l => l.Bounds.MinY).ToArray();
            double bottom = column.MinY;
            return cuts.Select(line =>
            {
                var b = line.Bounds;
                Assert.Equal((column.MinX, column.MaxX, 0d), (b.MinX, b.MaxX, b.Height));
                Assert.True(b.MinY > bottom && b.MinY < column.MaxY);
                var frame = new Bounds(column.MinX, bottom, column.MaxX, b.MinY);
                bottom = b.MinY;
                return frame;
            }).ToArray();
        }

        internal static void Check(PlatformSheet sheet)
        {
            var view = sheet.Viewports[0];
            var frames = Frames(view.Scene, sheet.Size);
            var headings = view.Scene.Layers.Single(l => l.Id == "sheet.blocks").Primitives.OfType<Label>().ToArray();
            Assert.Equal(frames.Length - 1, headings.Length);
            var blocks = view.Scene.Layers.Where(l => l.Id.StartsWith("block.")).ToArray();
            Assert.Equal("block.title", blocks.First().Id);
            Assert.Equal(60, frames.First().Height);
            Assert.Equal(frames.Length, blocks.Length);
            var grid = view.Scene.Layers.Single(l => l.Id == "sheet.grid");
            var mark = Assert.Single(grid.Primitives.OfType<Polyline>(), p =>
                p.Bounds.MaxX == sheet.Size.Width && p.Bounds.MinY == sheet.Size.Height / 2);
            var font = SheetFont.Read(out _);
            for (int i = 0; i < blocks.Length; i++)
            {
                Assert.True(RebarXSheet2.BlocksColumn(sheet.Size).Contains(frames[i]));
                var labels = blocks[i].Primitives.OfType<Label>();
                if (i > 0)
                {
                    Assert.Equal(RebarXSheet2.Labels[blocks[i].Id.Substring("block.".Length)], headings[i - 1].Text);
                    labels = labels.Append(headings[i - 1]);
                }
                foreach (var label in labels)
                {
                    var ink = FontMeasure.OnPaper(label, view.Transform, font, fromCapitals: true);
                    Assert.True(frames[i].Contains(ink), label.Text + " outside " + frames[i]);
                    Assert.False(mark.Bounds.Inflate(0.25, 0.25).Intersects(ink), label.Text);
                }
            }
        }

        [Fact]
        public void CentreMarkStopsBeforeRevisionText()
        {
            var sheet = FullProject(SheetSize.A2, 5).ScheduleSheetOf("P1", out _);
            Check(sheet);
            var layer = sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.revisions");
            Assert.Contains(layer.Primitives.OfType<Label>(), l => l.Text == "KL");
            var centre = sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "sheet.grid").Primitives.OfType<Polyline>()
                .Single(l => l.Bounds.MaxX == sheet.Size.Width && l.Bounds.MinY == sheet.Size.Height / 2);
            Assert.Equal(RebarXSheet2.BlocksColumn(sheet.Size).MaxX, centre.Bounds.MinX);
        }

        [Fact]
        public void ReleasedRoomStaysAtTheTopAndNeverGrowsThePlan()
        {
            double Plan(PlatformSheet sheet, out double free, out int boxes)
            {
                Check(sheet);
                var scene = sheet.Viewports[0].Scene;
                var frames = Frames(scene, sheet.Size);
                boxes = frames.Length;
                free = RebarXSheet2.BlocksColumn(sheet.Size).MaxY - frames.Last().MaxY;
                return frames[scene.Layers.Where(l => l.Id.StartsWith("block.")).ToList().FindIndex(l => l.Id == "block.keyplan")].Height;
            }
            double all = Plan(FullProject(SheetSize.A1).ScheduleSheetOf("P1", out _), out double gaps, out int count);
            // The sample project has no name: its 22 mm box is released, with the old gaps between the 13 boxes.
            Assert.Equal(22 + SheetBlocks.GapMm * count, gaps, 6);
            double few = Plan(FullProject(SheetSize.A1, 2).ScheduleSheetOf("P1", out _), out double free, out int less);
            Assert.Equal(count - 4, less);
            Assert.Equal(all, few, 6);
            Assert.True(free > gaps + 50, free.ToString());
        }

        [Fact]
        public void CentreMarkKeepsItsLengthWhereNoTextStands()
        {
            var size = SheetSize.A1;
            var sheet = RebarXSheet2.Of(size, ZoneChainsTests.Types(1).Single(), Blank, new[] { "NOTE" }, 2, "v");
            var mark = sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "sheet.grid").Primitives.OfType<Polyline>()
                .Single(l => l.Bounds.MaxX == size.Width && l.Bounds.MinY == size.Height / 2);
            Assert.True(mark.Bounds.MinX < RebarXSheet2.BlocksColumn(size).MaxX);
        }

        [Fact]
        public void FullColumnSharesTableEdgesAndAvoidsTheMark()
        {
            var sheets = FullProject(SheetSize.A1);
            var page = sheets.ScheduleSheetOf("P1", out _);
            Check(page);
            foreach (var id in new[] { "block.revisions", "block.references" })
            {
                var lines = page.Viewports[0].Scene.Layers.Single(l => l.Id == id).Primitives.OfType<Polyline>();
                Assert.DoesNotContain(lines, p => p.Closed);
            }
        }

        private static RebarXSheets FullProject(SheetSize size, int parties = 6)
        {
            var roles = new[] { "Owner", "PMO", "Contractor", "Owner's designer", "Contractor's designer", "Owner's consultant" };
            var book = Example.Workbook(
                Sheet.Read(RebarXTables.Parties, roles.Take(parties).Select(r => Sheet.Row(r, "Example " + r)).ToArray()),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("A", "2026-01-01", "FOR REVIEW", "AB", "CD", "EF"),
                    Sheet.Row("B", "2026-01-02", "FOR ISSUE", "GH", "IJ", "KL")),
                Sheet.Read(RebarXTables.References, Sheet.Row("GENERAL ARRANGEMENT", "GA-1")));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
            return RebarXSheets.Of(read, size: size);
        }

        [Fact]
        public void WarningsNameEveryMissingBox()
        {
            var sheets = FullProject(SheetSize.A3);
            var page = sheets.ScheduleSheetOf("P1", out _);
            Check(page);
            var project = ProjectWarnings.Of(sheets.Size, sheets.Read, sheets.Drawings.LeftOut, columnWarnings: sheets.ColumnWarnings);
            var warning = Assert.Single(project.Types.SelectMany(t => t.Findings), f => f.RuleId.EndsWith(" column"));
            Assert.Equal(Severity.Warning, warning.Severity);
            Assert.DoesNotMatch("(?i)please|invalid|failed to|!", warning.Title + warning.Detail);
            Assert.Contains("height", warning.Title);
            Assert.Contains("left out", warning.Title);
            Assert.Contains("Shorten", warning.Detail);
            Assert.Contains("References", warning.Detail);
            var pdf = string.Join(" ", CadSheetText.FromPdf(WarningsPdf.Write(project, "", RebarXIssues.Place, SheetFont.Read(out _))));
            foreach (string id in new[] { "notes", "legend", "references", "revisions" })
            {
                bool shown = page.Viewports[0].Scene.Layers.Any(l => l.Id == "block." + id);
                Assert.Equal(!shown, warning.Title.Contains(RebarXSheet2.Labels[id]));
                if (!shown) Assert.Contains(RebarXSheet2.Labels[id], pdf);
            }
        }

        [Fact]
        public void EmptyInputsLeaveOnlyGeneratedBoxes()
        {
            var sheet = RebarXSheet2.Of(SheetSize.A1, ZoneChainsTests.Types(1).Single(), Blank, new[] { "NOTE" }, 2, "v");
            Check(sheet);
            var scene = sheet.Viewports[0].Scene;
            Assert.Equal(new[] { "NOTES", "LEGEND" }, scene.Layers.Single(l => l.Id == "sheet.blocks")
                .Primitives.OfType<Label>().Select(l => l.Text));
        }

        [Fact]
        public void PreviewPdfDwgAndDxfAgree()
        {
            var schedule = RebarXSheet2Tests.Schedule();
            var type = schedule.Types.Single();
            var sheet = RebarXScheduleSheet.Of(SheetSize.A1, type, Blank, new[] { "NOTE" },
                new[] { new Party(0, PartyRole.Owner, "Example", "", "") }, Array.Empty<Revision>(),
                Array.Empty<Reference>(), schedule.KeyPlan(type), 3, "v");
            var parts = SheetScene.Of(sheet).Layers.SelectMany(l => l.Primitives).ToArray();
            var north = Assert.Single(parts.OfType<Label>(), l => l.Text == "N");
            var tip = Assert.Single(parts.OfType<Polygon>(), p => p.FillRole == SheetRoles.Symbol).Outer[0];
            Assert.Equal(tip, north.Anchor);
            Assert.Equal(LabelAlignment.BottomCentre, north.Alignment);
            var preview = parts.OfType<Label>().Select(l => l.Text);
            var bytes = SheetPdf.Write(sheet, SheetFont.Read(out _));
            using (var document = UglyToad.PdfPig.PdfDocument.Open(bytes))
            {
                const double points = 72 / 25.4;
                var letter = Assert.Single(document.GetPage(1).Letters, l => l.Value == "N"
                    && l.GlyphRectangle.Left <= tip.X * points && l.GlyphRectangle.Right >= tip.X * points);
                Assert.True(letter.GlyphRectangle.Bottom > tip.Y * points);
            }
            var pdf = CadSheetText.FromPdf(bytes);
            foreach (var words in new[] { preview, pdf })
            {
                Assert.Contains("OWNER", words);
                Assert.Contains("KEY PLAN (NTS)", words);
                Assert.Contains("N", words);
                Assert.DoesNotContain("REVISIONS", words);
                Assert.DoesNotContain("CONTRACTOR", words);
            }
            foreach (bool dwg in new[] { true, false })
            {
                using var stream = new MemoryStream();
                if (dwg) SheetCad.WriteDwg(stream, sheet);
                else SheetCad.WriteDxf(stream, sheet);
                using var input = new MemoryStream(stream.ToArray());
                var cad = dwg ? DwgReader.Read(input, null) : DxfReader.Read(input, null);
                Assert.Equal(pdf, CadSheetText.FromCad(cad));
                var letter = Assert.Single(cad.Entities.OfType<ACadSharp.Entities.MText>(), t => t.Value == "N");
                Assert.Equal(tip.X, letter.InsertPoint.X, 9);
                Assert.True(letter.InsertPoint.Y > tip.Y);
            }
        }

        [Fact]
        public void LowestPlanUsesOneSymbolClearOfMarks()
        {
            var schedule = RebarXSheet2Tests.Schedule(new[] {
                new PileRow(0, "P1", "P1", 1000, 2000, -2.5, -20.5),
                new PileRow(1, new string('W', 24), "P1", 1004, 2000, -2.5, -20.5) });
            var type = schedule.Types.Single();
            var box = new Bounds(0, 0, 150, 34);
            var parts = RebarXSheet2.KeyPlan(box, type, schedule.KeyPlan(type));
            var arrow = Assert.Single(parts.OfType<Symbol>());
            Assert.Equal(SymbolKind.NorthArrow, arrow.Kind);
            var page = SheetSize.A1.Paper;
            var paper = new PaperTransform(page, 1, 1, page.Centre);
            double size = paper.PaperLength(arrow.Size, SizeUnit.Device);
            var envelope = arrow.Bounds.Inflate(size / 4, size);
            Assert.True(box.Contains(envelope));
            foreach (var label in parts.OfType<Label>())
                Assert.False(envelope.Intersects(FontMeasure.OnPaper(label, paper, SheetFont.Read(out _), fromCapitals: true)));
        }

        [Fact]
        public void SmallPaperKeepsTheTitleAndReportsOmissions()
        {
            var book = Example.Workbook(Sheet.Read(RebarXTables.References,
                Enumerable.Range(1, 200).Select(i => Sheet.Row("GENERAL ARRANGEMENT", "GA-" + i)).ToArray()));
            var read = RebarXRead.Of(RebarXTables.All.ToDictionary(t => t, t => ReadResult.Of(book.Tables[t.TableId])), TextHasher.Instance);
            foreach (var size in new[] { SheetSize.A2, SheetSize.A3 })
            {
                var sheets = RebarXSheets.Of(read, size: size);
                Assert.True(sheets.NeedsListsSheet("P1"));
                var lists = sheets.ListsSheetOf("P1", out _);
                Check(lists);
                var boxes = lists.Viewports[0].Scene.Layers.Single(l => l.Id == "lists.frames")
                    .Primitives.OfType<Polyline>().Select(l => l.Bounds).ToArray();
                Assert.All(boxes, box => Assert.True(RebarXSheet3.Room(size).Contains(box)));
                Assert.False(boxes[0].Intersects(boxes[1]));
                Check(sheets.ScheduleSheetOf("P1", out _));
            }
        }
    }
}
