using System;
using System.IO;
using System.Linq;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.projects;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The schedule on its own paper, from the case workbooks.</summary>
    public class RebarXScheduleSheetTests
    {
        private static RebarXSheets Case(string name)
        {
            var host = new NoHost();
            using var projects = new Projects(new[] { new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read) },
                new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../Project.File.Tests/Cases", name + ".xlsx");
            var book = projects.OpenAsync(Path.GetFullPath(file)).Result.Project.Edits.Current;
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        internal static string[] Title(PlatformSheet sheet) => sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.title")
            .Primitives.OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>The drawing number follows the sections where present.</summary>
        [Theory]
        [InlineData("01-simple-pile", 2, "02", "2 OF 2")]
        [InlineData("11-four-sections", 3, "03", "3 OF 3")]
        public void NumberAndTitle(string name, int number, string drawing, string count)
        {
            var sheets = Case(name);
            var type = sheets.Schedule.Types.Single();
            Assert.Equal(number, RebarXScheduleSheet.NumberOf(SheetSize.A1, type));
            Assert.Equal("Sheet " + number, sheets.ScheduleSheetView("P1"));
            var sheet = sheets.ScheduleSheetOf("P1", out var why);
            Assert.Null(why);
            var title = Title(sheet);
            Assert.Contains("PILE TYPE P1", title);
            Assert.Contains(title, line => line.EndsWith("BAR SCHEDULE AND SUMMARY"));
            Assert.Contains(drawing + "-A", title);
            Assert.Contains(count, title);
            string cutting = "FOR CUTTING AND BENDING: THE A4 SCHEDULE, " + drawing + " 01";
            Assert.Equal(cutting + " A.", CuttingLine(sheet).Text);
            var original = RebarXScheduleSheet.Of(SheetSize.A1, type, sheets.Title, sheets.Notes, sheets.Parties,
                Array.Empty<Revision>(), sheets.References, null, number, sheets.Version);
            Assert.Contains(drawing, Title(original));
            Assert.Equal(cutting + ".", CuttingLine(original).Text);
            if (number == 3) Assert.Contains("2 OF 3", Title(sheets.SectionsSheetOf("P1", out _)));
            Assert.Throws<ArgumentOutOfRangeException>(() => RebarXScheduleSheet.Of(SheetSize.A1, type, sheets.Title, sheets.Notes,
                sheets.Parties, sheets.Revisions, sheets.References, null, number - 1, sheets.Version));
        }

        private static Label CuttingLine(PlatformSheet sheet) =>
            Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "schedule.ink")
                .Primitives.OfType<Label>(), l => l.Text.StartsWith("FOR CUTTING", StringComparison.Ordinal));

        /// <summary>Each schedule uses its own revision list, even when the project title is shared.</summary>
        [Fact]
        public void DifferentRevisionsByType()
        {
            var sheets = Case("12-three-types");
            var title = new TitleBlock("", "", "", "", "", "", "", "ABC-ST", null);
            var a = new Revision(0, "A", "", "First", "", "", "");
            var b = new Revision(1, "B", "", "Second", "", "", "");
            PlatformSheet Schedule(int i, params Revision[] revisions) =>
                RebarXScheduleSheet.Of(SheetSize.A1, sheets.Schedule.Types[i], title, sheets.Notes, sheets.Parties,
                    revisions, sheets.References, null, 6, sheets.Version, first: 1 + 2 * i);
            var second = Schedule(1, a, b);
            var first = Schedule(0, a);
            Assert.Contains("ABC-ST-02-A", Title(first));
            Assert.Contains("ABC-ST-04-B", Title(second));
            Assert.EndsWith("ABC-ST-02 01 A.", CuttingLine(first).Text);
            Assert.EndsWith("ABC-ST-04 01 B.", CuttingLine(second).Text);
        }

        /// <summary>The latest revision and the entire drawing number fit on the schedule.</summary>
        [Theory]
        [InlineData(0)]
        [InlineData(84)]
        public void RevisedSchedule(int prefixLength)
        {
            var sheets = Case("01-simple-pile");
            var title = new TitleBlock("", "", "", "", "", "", "", new string('W', prefixLength), null);
            var revisions = new[] { new Revision(0, "A", "2026-02-01", "", "", "", ""), new Revision(1, "B", "2026-03-01", "", "", "", "") };
            var width = SheetFont.Width(new TrueTypeFont(SheetFontFile.Read()));
            var sheet = RebarXScheduleSheet.Of(SheetSize.A1, sheets.Schedule.Types.Single(), title, sheets.Notes,
                sheets.Parties, revisions, sheets.References, null, 3, sheets.Version, width);
            Assert.Contains(new string('W', prefixLength) + (prefixLength == 0 ? "" : "-") + "02-B", Title(sheet));
            var line = CuttingLine(sheet);
            Assert.Equal("FOR CUTTING AND BENDING: THE A4 SCHEDULE, " + title.DrawingNumber("P1", 2) + " 01 B.", line.Text);
            var table = sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "schedule.bars");
            double available = table.Primitives[0].Bounds.Width;
            double normal = table.Primitives.OfType<Label>().First().Size;
            Assert.Equal(Math.Min(normal, available * Label.CapHeightPerEm / width(line.Text)), line.Size, 8);
        }

        // The elevation sheet alone points to the sections. The schedule adds its own layers after the common paper.
        internal static int SamePaper(Viewport two, Viewport other, bool schedule = false)
        {
            var paper = two.Scene.Layers.Where(l => l.Id != RebarXSheet2.SeeSectionsId).ToArray();
            var layers = schedule ? other.Scene.Layers.Take(paper.Length).ToArray() : other.Scene.Layers.ToArray();
            Assert.Equal(paper.Select(l => l.Id), layers.Select(l => l.Id));
            foreach (Layer layer in paper)
            {
                Layer match = layers.Single(l => l.Id == layer.Id);
                if (layer.Id == "block.title" || layer.Id == "block.legend") continue;
                if (layer.Id == "block.keyplan")
                {
                    Assert.Equal(layer.Primitives.OfType<Label>().Select(l => l.Text),
                        match.Primitives.OfType<Label>().Select(l => l.Text));
                    continue;
                }
                Assert.Equal(FixedParts(layer), FixedParts(match));
            }

            var first = Column(two);
            var second = Column(other);
            Assert.Equal((first.Legend.MinX, first.Legend.MaxX, first.Legend.MinY),
                (second.Legend.MinX, second.Legend.MaxX, second.Legend.MinY));
            Assert.Equal((first.Plan.MinX, first.Plan.MaxX, first.Plan.MaxY),
                (second.Plan.MinX, second.Plan.MaxX, second.Plan.MaxY));
            return paper.Length;
        }

        private static (Bounds, string)[] FixedParts(Layer layer)
        {
            // sheet.blocks ends with the legend frame and caption, then the key plan frame and caption.
            // Only the first three of those primitives move. Keep the key plan caption and all earlier blocks.
            int legend = layer.Primitives.Count - 4;
            return layer.Primitives.Where((p, i) => layer.Id != "sheet.blocks" || i < legend || i == legend + 3)
                .Select(p => (p.Bounds, (p as Label)?.Text)).ToArray();
        }

        private static (Bounds Legend, Bounds Plan) Column(Viewport view)
        {
            Scene paper = view.Scene;
            var parts = paper.Layers.Single(l => l.Id == "sheet.blocks").Primitives;
            int start = parts.Count - 4;
            Bounds legend = Bounds.Of(Assert.IsType<Polyline>(parts[start]).Points);
            Label caption = Assert.IsType<Label>(parts[start + 1]);
            Assert.Equal("LEGEND", caption.Text);
            Assert.Equal(new Point2(legend.MinX + SheetBlocks.LabelInsetMm, legend.MaxY - 0.5), caption.Anchor);
            Bounds plan = Bounds.Of(Assert.IsType<Polyline>(parts[start + 2]).Points);
            Assert.Equal("KEY PLAN (NTS)", Assert.IsType<Label>(parts[start + 3]).Text);
            Assert.True(RebarXSheet2.BlocksColumn(SheetSize.A1).Contains(legend), "Legend outside column " + legend);
            Assert.True(RebarXSheet2.BlocksColumn(SheetSize.A1).Contains(plan), "Key plan outside column " + plan);
            Assert.False(legend.Intersects(plan), "Legend " + legend + " overlaps key plan " + plan);
            Assert.Equal(SheetBlocks.GapMm, plan.MinY - legend.MaxY, 9);
            foreach (Polyline frame in parts.Take(start).OfType<Polyline>())
            {
                Bounds box = Bounds.Of(frame.Points);
                Assert.False(legend.Intersects(box), "Legend overlaps " + box);
                Assert.False(plan.Intersects(box), "Key plan overlaps " + box);
            }
            Assert.NotEmpty(paper.Layers.Single(l => l.Id == "block.legend").Primitives.OfType<Label>());
            var font = new TrueTypeFont(SheetFontFile.Read());
            foreach (Layer layer in paper.Layers.Where(l => l.Id == "block.legend" || l.Id == "block.keyplan"))
            {
                Bounds frame = layer.Id == "block.legend" ? legend : plan;
                foreach (Primitive part in layer.Primitives)
                {
                    Bounds ink = part is Label label ? RebarXSheet2Tests.OnPaper(view, label, font)
                        : part is Marker marker ? marker.Bounds.Inflate(marker.Size / 2, marker.Size / 2)
                        : part.Bounds;
                    Assert.True(frame.Contains(ink), layer.Id + " content " + ink + " outside " + frame);
                }
            }
            return (legend, plan);
        }

        /// <summary>Every schedule fits between the frame marks and the side column.</summary>
        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        public void PaperAndRoom(string name)
        {
            var sheets = Case(name);
            Assert.Empty(sheets.NoSheets());
            var room = RebarXSheet3.Room(SheetSize.A1);
            double reach = SheetFrame.CentringMarkReachMm;
            var clear = new Bounds(room.MinX + reach, room.MinY + reach, room.MaxX, room.MaxY - reach);
            foreach (var type in sheets.Schedule.Types)
            {
                Viewport paper = sheets.SheetOf(type.Mark, out _).Viewports[0];
                Viewport drawing = Assert.Single(sheets.ScheduleSheetOf(type.Mark, out _).Viewports);
                int count = SamePaper(paper, drawing, schedule: true);
                var table = drawing.Scene.Layers.Single(l => l.Id == "schedule.bars");
                Assert.Equal(7.468, table.Primitives.OfType<Label>().First().Size, 3);
                var schedule = drawing.Scene.Layers.Skip(count).SelectMany(l => l.Primitives).ToList();
                Assert.NotEmpty(schedule);
                Assert.All(schedule, p => Assert.True(clear.Contains(p.Bounds), p.Bounds.ToString()));
            }
        }

        /// <summary>Both CAD formats preserve every printed line.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void PrintedText(bool dwg)
        {
            var sheet = Case("01-simple-pile").ScheduleSheetOf("P1", out _);
            var pdf = CadSheetText.FromPdf(SheetPdf.Write(sheet, SheetFont.Read(out _)));
            Assert.Contains("P1-04", pdf);
            Assert.Contains("2800.0", pdf);
            using var stream = new MemoryStream();
            if (dwg) SheetCad.WriteDwg(stream, sheet);
            else SheetCad.WriteDxf(stream, sheet);
            using var input = new MemoryStream(stream.ToArray());
            Assert.Equal(pdf, CadSheetText.FromCad(dwg ? DwgReader.Read(input, null) : DxfReader.Read(input, null)));
        }
    }
}
