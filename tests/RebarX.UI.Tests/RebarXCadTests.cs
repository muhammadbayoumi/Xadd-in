using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ACadSharp;
using ACadSharp.IO;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests
{
    /// <summary>The folder's CAD files: a drawing for each type or for the project, and the frame they share (#2894).</summary>
    public class RebarXCadTests : IDisposable
    {
        private const string Project = "One for the project", Inside = "Inside each drawing";
        private readonly string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        public RebarXCadTests() => SheetFont.From(SheetFontFile.Read);

        /// <inheritdoc/>
        public void Dispose() => Directory.Delete(folder, true);

        internal static async Task<RebarXSheets> Case(int number, string drawings = null, string frame = null)
        {
            var book = await Drawing.SheetTextFitTests.Book(number);
            return Sheets(book.Tables, drawings, frame, RebarXSheets.DefaultSize);
        }

        private static RebarXSheets Copies(int count, string drawings = null, string frame = null, SheetSize size = null) =>
            Sheets(Example.Workbook(RebarXSheetsTests.Copies(count)).Tables, drawings, frame, size);

        private static RebarXSheets Sheets(IReadOnlyDictionary<string, TableSnapshot> tables, string drawings, string frame, SheetSize size)
        {
            var settings = tables[PileTables.Settings];
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).ToArray();
            object[] row = headers.Select((h, i) =>
                h == "CAD drawings" ? drawings : h == "CAD frame" ? frame :
                settings.Rows.Count == 0 || !settings.Headers.Contains(h) ? null : Value(settings.Rows[0][h])).ToArray();
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s, s =>
                s == RebarXTables.Settings ? ReadResult.Of(Sheet.Read(s, row)) :
                tables.TryGetValue(s.TableId, out var table) ? ReadResult.Of(table) : ReadResult.Fail(WriteOutcome.Missing, null)), TextHasher.Instance), size: size);
        }

        private static object Value(CellValue cell) =>
            cell.Kind == CellKind.Number ? cell.Number : cell.Kind == CellKind.Boolean ? cell.Boolean : cell.Kind == CellKind.Text ? cell.Text : (object)null;

        private RebarXFolder Plan(RebarXSheets sheets, string mark = null) => RebarXFolder.Of(sheets, folder, "Bridge", mark, false, default);

        private static string[] Cad(RebarXFolder plan) => plan.Files.Where(f => f.Value.Format == RebarXFolder.Kind.Cad)
            .Select(f => Path.GetFileName(f.Key)).ToArray();

        private Dictionary<string, byte[]> Write(RebarXFolder plan)
        {
            var made = new Dictionary<string, byte[]>();
            foreach (var file in plan.Targets(null, null, default))
            {
                if (!plan.Files.Any(f => f.Key == file.Key && f.Value.Format == RebarXFolder.Kind.Cad)) continue;
                using var bytes = new MemoryStream();
                file.Value(bytes);
                made.Add(Path.GetFileName(file.Key), bytes.ToArray());
            }
            return made;
        }

        // The sample gives its own project name, which the files take.
        private static string Name(RebarXSheets page) => RebarXExport.FileName(page.Name);

        private static CadDocument Dwg(byte[] bytes) => DwgReader.Read(new MemoryStream(bytes), null);
        private static string[] Tabs(CadDocument drawing) => drawing.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder).Select(l => l.Name).ToArray();
        private static string[] Reads(CadDocument drawing) => drawing.BlockRecords.Select(b => b.BlockEntity.XRefPath).Where(p => !string.IsNullOrEmpty(p)).ToArray();

        [Theory]
        [InlineData(null, null, null, "Bridge - P1.dwg, Bridge - P1.dxf, Bridge - P2.dwg, Bridge - P2.dxf, Bridge - P3.dwg, Bridge - P3.dxf, Bridge - Frame A1.dwg")]
        [InlineData(null, Inside, null, "Bridge - P1.dwg, Bridge - P1.dxf, Bridge - P2.dwg, Bridge - P2.dxf, Bridge - P3.dwg, Bridge - P3.dxf")]
        [InlineData(null, null, "P2", "Bridge - P2.dwg, Bridge - P2.dxf, Bridge - Frame A1.dwg")]
        [InlineData(null, Inside, "P2", "Bridge - P2.dwg, Bridge - P2.dxf")]
        [InlineData(Project, null, null, "Bridge.dwg, Bridge.dxf, Bridge - Frame A1.dwg")]
        [InlineData(Project, Inside, null, "Bridge.dwg, Bridge.dxf")]
        [InlineData(Project, null, "P2", "Bridge.dwg, Bridge.dxf, Bridge - Frame A1.dwg")]
        [InlineData(Project, Inside, "P2", "Bridge.dwg, Bridge.dxf")]
        public void Files(string drawings, string frame, string mark, string expected) =>
            Assert.Equal(expected, string.Join(", ", Cad(Plan(Copies(3, drawings, frame), mark))));

        /// <summary>The issue's counts on the sample of three types, with the sheets each drawing holds and the file it reads.</summary>
        [Fact]
        public async Task ThreeTypes()
        {
            string name = Name(await Case(12));
            var each = Write(Plan(await Case(12)));
            Assert.Equal(4, each.Keys.Count(k => k.EndsWith(".dwg")));
            var page = await Case(12);
            var all = page.Schedule.Types.SelectMany(t => RebarXSheetSet.Pages(page, t.Mark).Select(p => (t.Mark, p.Tab))).ToArray();
            foreach (var type in page.Schedule.Types)
            {
                var drawing = Dwg(each[name + " - " + type.Mark + ".dwg"]);
                Assert.Equal(all.Where(p => p.Mark == type.Mark).Select(p => p.Tab), Tabs(drawing));
                Assert.Equal(new[] { @".\" + name + " - Frame A1.dwg" }, Reads(drawing));
                Assert.Empty(Reads(DxfReader.Read(new MemoryStream(each[name + " - " + type.Mark + ".dxf"]), null)));
            }

            // One type's export writes all the project's types, and the same frame.
            var one = Write(Plan(await Case(12, Project), page.Schedule.Types[1].Mark));
            Assert.Equal(new[] { name + ".dwg", name + ".dxf", name + " - Frame A1.dwg" }, one.Keys);
            Assert.Equal(all.Select(p => p.Tab), Tabs(Dwg(one[name + ".dwg"])));
            var frame = CadPlot.Model(Dwg(each[name + " - Frame A1.dwg"]));
            Assert.NotEmpty(frame.Marks);
            Assert.Empty(frame.Missing(CadPlot.Model(Dwg(one[name + " - Frame A1.dwg"])), 0));
        }

        /// <summary>A frame is the project's, so the export of one type leaves it as the other drawings read it.</summary>
        [Fact]
        public async Task OneTypeKeepsTheFrame()
        {
            string name = Name(await Case(12));
            var all = CadPlot.Model(Dwg(Write(Plan(await Case(12)))[name + " - Frame A1.dwg"]));
            foreach (var type in (await Case(12)).Schedule.Types)
            {
                var one = CadPlot.Model(Dwg(Write(Plan(await Case(12), type.Mark))[name + " - Frame A1.dwg"]));
                Assert.Empty(all.Missing(one, 0));
                Assert.Equal(all.Marks.Count, one.Marks.Count);
            }
        }

        /// <summary>Each layout prints each item of the sheet's own DWG, as it was written before, at the same place.</summary>
        [Theory]
        [InlineData(16, null, null)]
        [InlineData(16, null, Inside)]
        [InlineData(12, Project, null)]
        public async Task PlotsAsTheSheet(int number, string drawings, string inside)
        {
            var page = await Case(number, drawings, inside);
            string name = Name(page);
            var files = Write(Plan(page));
            var frame = inside == null ? Dwg(files[name + " - Frame A1.dwg"]) : null;
            foreach (var type in page.Schedule.Types)
            {
                string file = drawings == null ? name + " - " + type.Mark : name;
                foreach (var drawing in new[] { Dwg(files[file + ".dwg"]), DxfReader.Read(new MemoryStream(files[file + ".dxf"]), null) })
                    foreach (var sheet in RebarXSheetSet.Pages(page, type.Mark))
                    {
                        using var before = new MemoryStream();
                        mbi.cad.SheetCad.WriteDwg(before, sheet.Sheet);
                        var old = CadPlot.Model(Dwg(before.ToArray()));
                        var now = CadPlot.Layout(drawing, sheet.Tab, frame);
                        Assert.Empty(old.Missing(now, 0.5));
                        Assert.Empty(now.Missing(old, 0.5));
                    }
            }
        }

        /// <summary>The other setting's files, a removed type's pair and an earlier release's sheets stay in the folder, and the message names them.</summary>
        [Fact]
        public void EarlierFiles()
        {
            string[] own = { "Bridge - Site plan.dwg", "Bridge2.dwg", "Bridge - Frame.dwg", "Bridge - Frame A1.dxf" };
            string[] old = { "Bridge - P1 - Sheet 1.dwg", "Bridge - P9.dwg", "Bridge - P9.dxf", "Bridge - Frame A3.dwg" };
            foreach (string name in own.Concat(old)) File.WriteAllText(Path.Combine(folder, name), "old");
            foreach (string name in Cad(Plan(Copies(2)))) File.WriteAllText(Path.Combine(folder, name), "old");

            var project = Plan(Copies(2, Project));
            Assert.Equal(old.Concat(new[] { "Bridge - P1.dwg", "Bridge - P1.dxf", "Bridge - P2.dwg", "Bridge - P2.dxf" })
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase), project.Left());
            foreach (string name in new[] { "Bridge.dwg", "Bridge.dxf" }) File.WriteAllText(Path.Combine(folder, name), "old");
            Assert.Equal(old.Concat(new[] { "Bridge.dwg", "Bridge.dxf" }).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), Plan(Copies(2)).Left());
            // One type's export is silent about the other types and the frames their drawings can read.
            Assert.Equal(new[] { "Bridge - P1 - Sheet 1.dwg", "Bridge.dwg", "Bridge.dxf" }, Plan(Copies(2), "P1").Left());
            // A complete export has no use for a frame.
            Assert.Contains("Bridge - Frame A1.dwg", Plan(Copies(2, null, Inside)).Left());
        }

        /// <summary>Each paper size has a frame of its own, so an export on another size leaves the earlier drawings' frame.</summary>
        [Fact]
        public void FrameNamesItsSize() =>
            Assert.Equal(new[] { "Bridge - P1.dwg", "Bridge - P1.dxf", "Bridge - Frame A3.dwg" }, Cad(Plan(Copies(1, size: SheetSize.A3))));

        /// <summary>A name the block cannot hold is changed in the frame's file alone, and the drawing reads that file.</summary>
        [Fact]
        public void FrameOfAnAwkwardProjectName()
        {
            var plan = RebarXFolder.Of(Copies(1), folder, "Piers 1, 2; A=B", null, false, default);
            Assert.Equal(new[] { "Piers 1, 2; A=B - P1.dwg", "Piers 1, 2; A=B - P1.dxf", "Piers 1_ 2_ A_B - Frame A1.dwg" }, Cad(plan));
            Assert.Equal(new[] { @".\Piers 1_ 2_ A_B - Frame A1.dwg" }, Reads(Dwg(Write(plan)["Piers 1, 2; A=B - P1.dwg"])));
        }

        /// <summary>A drawing holds 255 layouts, so 256 sheets in one are refused before any file, with the way out.</summary>
        [Fact]
        public void TooManySheets()
        {
            var plan = Plan(Copies(128, Project));
            Assert.Empty(plan.Files);
            Assert.Equal("RebarX cannot put 256 sheets in one drawing. A CAD drawing holds 255 layouts at most. " +
                "In Settings, under Exported files, set CAD drawings to One for each pile type, and export again.", plan.Skipped);
            Assert.NotEmpty(Plan(Copies(127, Project), "P1").Files);
            Assert.Equal(257, Cad(Plan(Copies(128))).Length);
        }

        /// <summary>The frame's name belongs to no type, and two marks that clean to one name keep a pair each.</summary>
        [Fact]
        public void EqualNames()
        {
            var rows = Example.Rows();
            TableSnapshot Types(TableSchema schema, string key) => Sheet.Read(schema, new[] { "A/1", "A:1", "Frame A1" }.SelectMany(mark =>
                rows[key].Select(row => new object[] { mark }.Concat(row.Skip(1)).ToArray())).ToArray());
            var page = Sheets(Example.Workbook(Types(RebarXTables.PileTypes, PileTables.Types), Types(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Types(RebarXTables.SpiralZones, PileTables.Spiral), Types(RebarXTables.RingZones, PileTables.Rings)).Tables, null, null, null);
            var plan = Plan(page);
            Assert.Equal(new[] { "Bridge - A_1.dwg", "Bridge - A_1.dxf", "Bridge - A_1 (2).dwg", "Bridge - A_1 (2).dxf",
                "Bridge - Frame A1 (2).dwg", "Bridge - Frame A1 (2).dxf", "Bridge - Frame A1.dwg" }, Cad(plan));
            Assert.Equal(new[] { "Bridge - A_1 (2).dwg", "Bridge - A_1 (2).dxf", "Bridge - Frame A1.dwg" }, Cad(Plan(page, "A:1")));
            var tabs = Tabs(Dwg(Write(Plan(page))["Bridge - A_1 (2).dwg"]));
            Assert.Equal(tabs.Length, tabs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }
}
