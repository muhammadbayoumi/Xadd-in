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
        [InlineData("01-simple-pile", 3, "P1-03", "3 OF 3")]
        [InlineData("11-four-sections", 4, "P1-04", "4 OF 4")]
        public void NumberAndTitle(string name, int number, string drawing, string count)
        {
            var sheets = Case(name);
            var type = sheets.Schedule.Types.Single();
            Assert.Equal(number, RebarXScheduleSheet.NumberOf(type));
            Assert.Equal("Sheet " + number, sheets.ScheduleSheetView("P1"));
            var sheet = sheets.ScheduleSheetOf("P1", out var why);
            Assert.Null(why);
            var title = Title(sheet);
            Assert.Contains("PILE TYPE P1: BAR SCHEDULE", title);
            Assert.Contains(title, line => line.EndsWith("BAR SCHEDULE AND SUMMARY"));
            Assert.Contains(drawing, title);
            Assert.Contains(count, title);
            if (number == 4) Assert.Contains("3 OF 4", Title(sheets.SectionsSheetOf("P1", out _)));
            Assert.Throws<ArgumentOutOfRangeException>(() => RebarXScheduleSheet.Of(type, sheets.Title, sheets.Notes,
                sheets.Parties, sheets.Revisions, sheets.References, null, number - 1, sheets.Version));
        }

        /// <summary>Every schedule fits between the frame marks and the unchanged blocks.</summary>
        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        public void PaperAndRoom(string name)
        {
            var sheets = Case(name);
            Assert.Empty(sheets.NoSheets());
            var room = RebarXSheet3.Room;
            double reach = SheetFrame.CentringMarkReachMm;
            var clear = new Bounds(room.MinX + reach, room.MinY + reach, room.MaxX, room.MaxY - reach);
            foreach (var type in sheets.Schedule.Types)
            {
                var paper = sheets.SheetOf(type.Mark, out _).Viewports[0].Scene.Layers.Where(l => l.Id != RebarXSheet2.SeeSectionsId).ToArray();
                var layers = Assert.Single(sheets.ScheduleSheetOf(type.Mark, out _).Viewports).Scene.Layers;
                Assert.Equal(paper.Select(l => l.Id), layers.Take(paper.Length).Select(l => l.Id));
                foreach (var layer in paper.Where(l => l.Id != "block.title"))
                    Assert.Equal(layer.Primitives.Select(p => (p.Bounds, (p as Label)?.Text)),
                        layers.Single(l => l.Id == layer.Id).Primitives.Select(p => (p.Bounds, (p as Label)?.Text)));
                var schedule = layers.Skip(paper.Length).SelectMany(l => l.Primitives).ToList();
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
