using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.rebarx.core;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using Xunit;
using CadDimension = ACadSharp.Entities.Dimension;

namespace RebarX.UI.Tests
{
    /// <summary>The folder's CAD files: a drawing for each type or for the project, and the frame they share (#2894).</summary>
    public class RebarXCadTests : IDisposable
    {
        private const string Project = "Whole project", Inside = "Inside each drawing";
        private readonly string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        public RebarXCadTests() => SheetFont.From(SheetFontFile.Read);

        /// <inheritdoc/>
        public void Dispose() => Directory.Delete(folder, true);

        internal static async Task<RebarXSheets> Case(int number, string drawings = null, string frame = null, string notes = null)
        {
            var book = await Drawing.SheetTextFitTests.Book(number);
            return Sheets(book.Tables, drawings, frame, RebarXSheets.DefaultSize, notes);
        }

        private static RebarXSheets Copies(int count, string drawings = null, string frame = null, SheetSize size = null) =>
            Sheets(Example.Workbook(RebarXSheetsTests.Copies(count)).Tables, drawings, frame, size);

        // Three types, and the last has no rings, so the notes on its sheets say less. With nine more notes a line of text
        // meets the frame's right mark on the first two types' sheets, where it stops at the border, and not on the last's.
        private static async Task<RebarXSheets> MarksDiffer()
        {
            var tables = (await Drawing.SheetTextFitTests.Book(12)).Tables.ToDictionary(t => t.Key, t => t.Value);
            var rings = tables[PileTables.Rings];
            string type = RebarXTables.HeaderOf(PileTables.Rings, PileTables.Type);
            tables[PileTables.Rings] = Sheet.Read(RebarXTables.RingZones, rings.Rows.Where(r => r[type].Text != "P3")
                .Select(r => rings.Headers.Select(h => Value(r[h])).ToArray()).ToArray());
            return Sheets(tables, null, null, null, string.Join("\n", Enumerable.Repeat("KEEP DRY", 9)));
        }

        private static RebarXSheets Sheets(IReadOnlyDictionary<string, TableSnapshot> tables, string drawings, string frame, SheetSize size, string notes = null)
        {
            var settings = tables[PileTables.Settings];
            var headers = RebarXTables.Settings.Columns.Select(c => c.Header).ToArray();
            object[] row = headers.Select((h, i) =>
                h == "CAD files" ? drawings : h == "CAD frame" ? frame : h == "Project notes" && notes != null ? notes :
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

        /// <summary>What differs on one type's sheets stays out of the frame, whichever type is exported, and each sheet keeps its own.</summary>
        [Fact]
        public async Task FrameLeavesOutWhatOneTypeChanges()
        {
            var page = await MarksDiffer();
            Assert.Equal(new double[] { 10, 10, 20 }, page.Schedule.Types.Select(t => RebarXSheetSet.Pages(page, t.Mark)[0].Mark.Bounds.Width));
            string name = Name(page);
            var all = Write(Plan(page));
            var frame = Dwg(all[name + " - Frame A1.dwg"]);
            foreach (var type in page.Schedule.Types)
            {
                var one = Write(Plan(await MarksDiffer(), type.Mark));
                Assert.Empty(CadPlot.Model(frame).Missing(CadPlot.Model(Dwg(one[name + " - Frame A1.dwg"])), 0));
                Assert.Empty(CadPlot.Model(Dwg(one[name + " - Frame A1.dwg"])).Missing(CadPlot.Model(frame), 0));
                PlotsAs(page, type.Mark, Dwg(one[name + " - " + type.Mark + ".dwg"]), frame);
            }
        }

        private static void PlotsAs(RebarXSheets page, string mark, CadDocument drawing, CadDocument frame)
        {
            foreach (var sheet in RebarXSheetSet.Pages(page, mark))
            {
                using var before = new MemoryStream();
                mbi.cad.SheetCad.WriteDwg(before, sheet.Sheet);
                var old = CadPlot.Model(Dwg(before.ToArray()));
                var now = CadPlot.Layout(drawing, sheet.Tab, frame);
                Assert.Empty(old.Missing(now, 0.5));
                Assert.Empty(now.Missing(old, 0.5));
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
                    PlotsAs(page, type.Mark, drawing, frame);
            }
        }

        /// <summary>
        /// A CAD program cuts at the viewport. No viewport ends at a letter: each keeps 2 mm round what it shows, or what the next
        /// viewport and the border leave, and no two meet.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(12)]
        [InlineData(16)]
        public async Task ViewportsKeepRoom(int number)
        {
            var page = await Case(number);
            foreach (string mark in page.Schedule.Types.Select(t => t.Mark))
            {
                var pages = RebarXSheetSet.Pages(page, mark);
                var laid = RebarXSheetSet.Build(pages).Pages;
                for (int i = 0; i < pages.Count; i++)
                {
                    var sheet = pages[i].Sheet.Viewports.Where(v => v.Id != RebarXSheet2.PaperId).ToArray();
                    var boxes = laid[i].Views.Select(v => v.Paper).ToArray();
                    Assert.Equal(sheet.Length, boxes.Length);
                    for (int k = 0; k < boxes.Length; k++)
                    {
                        var ink = NarrowSections.Ink(sheet[k], printed: true);
                        Assert.True(boxes[k].Contains(ink.Inflate(0.49, 0.49)), number + " " + sheet[k].Id + " " + ink + " in " + boxes[k]);
                        if (sheet[k].Id.StartsWith("detail")) Assert.True(boxes[k].Contains(ink.Inflate(1, 1)), number + " " + sheet[k].Id + " " + ink + " in " + boxes[k]);
                        Assert.DoesNotContain(boxes.Where((_, other) => other != k), other => Overlap(boxes[k], other));
                    }
                }
            }
        }

        private static bool Overlap(Bounds a, Bounds b) => Math.Min(a.MaxX, b.MaxX) - Math.Max(a.MinX, b.MinX) > 1e-6 &&
            Math.Min(a.MaxY, b.MaxY) - Math.Max(a.MinY, b.MinY) > 1e-6;

        /// <summary>The lap's words stand on white over the spiral, and a dimension's words on a mask, in the order the files keep.</summary>
        [Fact]
        public async Task WordsStandOnWhite()
        {
            var page = await Case(1);
            var files = Write(Plan(page));
            string file = Name(page) + " - P1";
            foreach (var drawing in new[] { Dwg(files[file + ".dwg"]), DxfReader.Read(new MemoryStream(files[file + ".dxf"]), null) })
            {
                var items = drawing.ModelSpace.Entities.ToList();
                int words = items.FindIndex(e => e is CadDimension d && d.Text.StartsWith("LAP 576"));
                int ground = items.FindLastIndex(words, e => e is Hatch h && h.IsSolid && h.Color.IsTrueColor && h.Color.R == 255 && h.Color.G == 255 && h.Color.B == 255);
                int note = items.FindIndex(e => e is MText t && t.Value.StartsWith("ANGLE"));
                var corners = ((Hatch)items[ground]).Paths.SelectMany(p => p.Edges).SelectMany(CadPlot.Ends).ToArray();
                double left = corners.Min(c => c.X), right = corners.Max(c => c.X), foot = corners.Min(c => c.Y), top = corners.Max(c => c.Y);
                // The last thick line that crosses the ground is the spiral's: the lap's own thin lines come after it.
                int spiral = items.FindLastIndex(e => e is LwPolyline l && (l.ConstantWidth > 0 || l.LineWeight > LineWeightType.W25) &&
                    l.Vertices.Zip(l.Vertices.Skip(1), (v, w) => (A: v.Location, B: w.Location)).Any(c =>
                        Math.Max(c.A.X, c.B.X) > left && Math.Min(c.A.X, c.B.X) < right && Math.Max(c.A.Y, c.B.Y) > foot && Math.Min(c.A.Y, c.B.Y) < top));
                Assert.True(spiral >= 0 && spiral < ground && ground < note, spiral + " " + ground + " " + words + " " + note);
                Assert.Contains(items.OfType<CadDimension>().SelectMany(d => d.Block.Entities.OfType<MText>()), t =>
                    t.Value == "1000" && t.BackgroundScale > 1 &&
                    t.BackgroundFillFlags == (BackgroundFillFlags.UseBackgroundFillColor | BackgroundFillFlags.UseDrawingWindowColor));
            }
        }

        /// <summary>Exporting one type writes the project's drawing, so the message names the type that the drawing cannot hold.</summary>
        [Fact]
        public async Task ProjectDrawingNamesLeftOutType()
        {
            var tables = RebarXSheetsTests.Copies(2);
            tables[2] = Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 12), Sheet.Row("P2", 1, 18000, 12, 150));
            var read = Example.Workbook(tables).Tables;
            const string said = "The project's drawing leaves out P1 (bars run into each other).";
            Assert.Equal(said, Plan(Sheets(read, Project, null, null), "P2").Skipped);
            Assert.Equal("", Plan(Sheets(read, null, null, null), "P2").Skipped);
            Assert.EndsWith(" " + said, await RebarXExportTests.Writer(Choose("Bridge.dwg")).Run(true, Sheets(read, Project, null, null), "P2", "Bridge", null, default));
            Assert.DoesNotContain("leaves out", await RebarXExportTests.Writer(Choose("Bridge - P2.dwg")).Run(true, Sheets(read, null, null, null), "P2", "Bridge", null, default));
        }

        /// <summary>The other setting's files and an earlier release's sheets stay in the folder, and the message names them.</summary>
        [Fact]
        public void EarlierFiles()
        {
            // The last pair can be the drawing of a project named "Bridge - North".
            string[] own = { "Bridge - Site plan.dwg", "Bridge2.dwg", "Bridge - Frame.dwg", "Bridge - Frame A1.dxf", "Bridge - North.dwg", "Bridge - North.dxf" };
            string[] old = { "Bridge - P1 - Sheet 1.dwg", "Bridge - Frame A3.dwg" };
            foreach (string name in own.Concat(old)) File.WriteAllText(Path.Combine(folder, name), "old");
            foreach (string name in Cad(Plan(Copies(2)))) File.WriteAllText(Path.Combine(folder, name), "old");

            var project = Plan(Copies(2, Project));
            Assert.Equal(old.Concat(new[] { "Bridge - P1.dwg", "Bridge - P1.dxf", "Bridge - P2.dwg", "Bridge - P2.dxf" })
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase), project.Left());
            // The project's drawing is named with its DXF. One of them alone is the user's own.
            foreach (string name in new[] { "Bridge.dwg", "Bridge.dxf" })
            {
                File.WriteAllText(Path.Combine(folder, name), "old");
                Assert.DoesNotContain(name, Plan(Copies(2)).Left());
                File.Delete(Path.Combine(folder, name));
            }
            foreach (string name in new[] { "Bridge.dwg", "Bridge.dxf" }) File.WriteAllText(Path.Combine(folder, name), "old");
            Assert.Equal(old.Concat(new[] { "Bridge.dwg", "Bridge.dxf" }).OrderBy(n => n, StringComparer.OrdinalIgnoreCase), Plan(Copies(2)).Left());
            // One type's export does not say to delete what the other types can need: their drawings, the project's and the frames.
            Assert.Equal(new[] { "Bridge - P1 - Sheet 1.dwg" }, Plan(Copies(2), "P1").Left());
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

        /// <summary>More sheets than one drawing can hold are refused before any file, with the way out.</summary>
        [Fact]
        public void TooManySheets()
        {
            Assert.Equal(255, mbi.rebarx.ui.RebarXCad.MostLayouts);
            RebarXFolder Of(string drawings, string mark, int most)
            {
                var page = Copies(3, drawings);
                return RebarXFolder.Of(page.Read, page.Size, folder, "Bridge", mark, false, default, null, most);
            }
            const string six = "RebarX cannot put 6 sheets in one drawing. A CAD drawing holds 5 layouts at most. " +
                "In Settings, under Exported files, set CAD files to Separate pile types, and export again.";
            foreach (string mark in new[] { null, "P1" })
            {
                var plan = Of(Project, mark, 5);
                Assert.Empty(plan.Files);
                Assert.Equal(six, plan.Skipped);
                Assert.Equal(mark == null ? 7 : 3, Cad(Of(null, mark, 5)).Length);
                Assert.Equal(3, Cad(Of(Project, mark, 6)).Length);
            }
        }

        // The dialogs answer with one path, as a user who types a name of their own.
        private RebarXExportTests.Dialogs Choose(string name) => new RebarXExportTests.Dialogs { Answer = _ => Path.Combine(folder, name) };

        [Fact]
        public async Task LayoutLimitIsCheckedAfterChoosingTheName()
        {
            var dialogs = Choose("Mine.dwg");
            var export = RebarXExportTests.Writer(dialogs);
            Assert.Null(await export.Run(true, Copies(128, Project), "P1", "Bridge", null, default));
            Assert.Equal("Bridge.dwg", Assert.Single(dialogs.Asked));
            Assert.Equal(("Export CAD", "RebarX cannot put 256 sheets in one drawing. A CAD drawing holds 255 layouts at most. " +
                "In Settings, under Exported files, set CAD files to Separate pile types, and export again."), Assert.Single(dialogs.Errors));
            Assert.Empty(Directory.GetFiles(folder));
        }

        /// <summary>Export CAD writes the files that the folder's export does, beside the name the user gives the drawing.</summary>
        [Theory]
        [InlineData(null, null, "Bridge - P2.dwg", "Bridge - P2.dwg", "Bridge - Frame A1.dwg, Bridge - P2.dwg, Bridge - P2.dxf")]
        [InlineData(null, Inside, "Bridge - P2.dwg", "Mine.dwg", "Mine.dwg, Mine.dxf")]
        [InlineData(Project, null, "Bridge.dwg", "Bridge - Frame A1.dwg", "Bridge - Frame A1 (2).dwg, Bridge - Frame A1.dwg, Bridge - Frame A1.dxf")]
        public async Task ExportCad(string drawings, string inside, string offered, string chosen, string expected)
        {
            var dialogs = Choose(chosen);
            string saved = await RebarXExportTests.Writer(dialogs).Run(true, Copies(3, drawings, inside), "P2", "Bridge", null, default);
            Assert.Empty(dialogs.Errors);
            Assert.Equal(offered, Assert.Single(dialogs.Asked));
            var names = Directory.GetFiles(folder).Select(Path.GetFileName).Where(n => !n.EndsWith("Warnings.pdf")).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, string.Join(", ", names));
            string frame = names.SingleOrDefault(n => n.Contains("Frame A1") && n.EndsWith(".dwg") && n != chosen);
            Assert.StartsWith("Saved " + chosen, saved);
            if (frame != null) Assert.Contains(frame, saved);
            var drawing = Dwg(File.ReadAllBytes(Path.Combine(folder, chosen)));
            Assert.Equal(frame == null ? new string[0] : new[] { @".\" + frame }, Reads(drawing));
            Assert.Equal(drawings == null ? 2 : 6, Tabs(drawing).Length);
        }

        // P2's drawing is in the folder, and then P1 alone, or every type, is exported with another owner, or the same one.
        private async Task<(string Said, bool Changed)> FrameAfter(bool dialog, string name, bool others = true, string drawings = null, string frame = null, string mark = "P1")
        {
            string file = Path.Combine(folder, "Bridge - Frame A1.dwg");
            RebarXSheets Page(string owner)
            {
                var tables = Example.Workbook(RebarXSheetsTests.Copies(2)).Tables.ToDictionary(t => t.Key, t => t.Value);
                tables[RebarXTables.Parties.TableId] = Sheet.Read(RebarXTables.Parties, Sheet.Row("Owner", owner));
                return Sheets(tables, drawings, frame, null);
            }
            async Task<string> Export(RebarXSheets page, string type)
            {
                if (dialog && type != null) return await RebarXExportTests.Writer(Choose("Bridge - " + type + ".dwg")).Run(true, page, type, "Bridge", null, default);
                var plan = Plan(page, type);
                Assert.True(await RebarXFolder.Write(plan.Targets(null, null, default).Where(t => t.Key.EndsWith(".dwg") || t.Key.EndsWith(".dxf")), () => Task.FromResult(plan.Replaced()), default));
                return plan.Skipped;
            }
            await Export(Page("First"), others ? null : "P1");
            byte[] before = File.Exists(file) ? File.ReadAllBytes(file) : null;
            string said = await Export(Page(name), mark);
            return (said, before != null && !before.SequenceEqual(File.ReadAllBytes(file)));
        }

        /// <summary>
        /// One type's export replaces the frame that the other types' drawings read. Where the frame now holds something else,
        /// the message says so. A frame written anew with the same items is no change, though its bytes differ.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task ChangedFrameIsSaid(bool dialog)
        {
            const string note = "Bridge - Frame A1.dwg has changed, and earlier drawings that read it now show the new one. Export all pile types to update them.";
            Assert.EndsWith(note, (await FrameAfter(dialog, "Second")).Said);
            Assert.DoesNotContain("has changed", (await FrameAfter(dialog, "First")).Said);
            // An export of every type writes their drawings anew.
            Assert.DoesNotContain("has changed", (await FrameAfter(dialog, "Second", mark: null)).Said);
            Assert.DoesNotContain("has changed", (await FrameAfter(dialog, "Second", drawings: Project)).Said);
            foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
            Assert.DoesNotContain("has changed", (await FrameAfter(dialog, "Second", others: false)).Said);
            Assert.DoesNotContain("has changed", (await FrameAfter(dialog, "Second", frame: Inside)).Said);
        }

        /// <summary>A frame that another program holds open stops the whole export: no drawing is left reading an older frame.</summary>
        [Fact]
        public async Task LockedFrame()
        {
            string frame = Path.Combine(folder, "Bridge - Frame A1.dwg");
            File.WriteAllText(frame, "old");
            var dialogs = Choose("Bridge - P1.dwg");
            using (File.Open(frame, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Null(await RebarXExportTests.Writer(dialogs).Run(true, Copies(1), "P1", "Bridge", null, default));
            Assert.StartsWith("RebarX could not replace Bridge - Frame A1.dwg.", Assert.Single(dialogs.Errors).Item2);
            Assert.Equal(new[] { frame }, Directory.GetFiles(folder));
            Assert.Equal("old", File.ReadAllText(frame));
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
