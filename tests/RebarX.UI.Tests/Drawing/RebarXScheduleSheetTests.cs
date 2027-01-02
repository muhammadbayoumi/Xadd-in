using System;
using System.Collections.Generic;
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
using mbi.rebarx.ui.results;
using Xunit;
using PlatformSheet = mbi.platform.drawing.Sheet;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The schedule on its own paper, from the case workbooks.</summary>
    public class RebarXScheduleSheetTests
    {
        private static RebarXSheets Case(string name, params string[] values)
        {
            var host = new NoHost();
            using var projects = new Projects(new[] { new RebarXProduct(() => DateTimeOffset.Now, SheetFontFile.Read) },
                new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.Now, TimeSpan.Zero);
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "../../../../Project.File.Tests/Cases", name + ".xlsx");
            var project = projects.OpenAsync(Path.GetFullPath(file)).Result.Project;
            if (values.Length > 0)
            {
                var row = project.Edits.Current.Tables[PileTables.Settings].Rows.Single();
                var edit = new EditBatch("Title block");
                string[] headers = { "Drawing number prefix", "Document type", "Drawing title", "Scale" };
                for (int i = 0; i < headers.Length; i++)
                    edit.Set(PileTables.Settings, new RowRef(row.Key, row.SheetRow), headers[i], CellValue.FromText(values[i]));
                Assert.Equal(EditStatus.Written, project.Edits.Submit(edit).Status);
            }
            var book = project.Edits.Current;
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        [Fact]
        public void OldFilePrintsEveryApplicableNote()
        {
            var sheets = Case("01-simple-pile");
            var input = sheets.Read.Input;
            Assert.Empty(input.NoteChoices.Text);
            var fit = sheets.Numbers["P1"];
            var type = sheets.Schedule.Types.First();
            var expected = SheetNotes.Lines(type, sheets.Schedule.Preferences, input.ProjectNotes, fit.Schedule, fit.First);
            Assert.Equal(string.Join(" ", expected.Select(s => s.Trim())), string.Join(" ", fit.Notes.Select(s => s.Trim())));
        }

        internal static string[] Title(PlatformSheet sheet) => sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.title")
            .Primitives.OfType<Label>().Select(l => l.Text).ToArray();

        /// <summary>The drawing number follows the sections where present.</summary>
        [Theory]
        [InlineData("01-simple-pile", 3, "03", "3 OF 3")]
        [InlineData("11-four-sections", 4, "04", "4 OF 4")]
        public void NumberAndTitle(string name, int number, string drawing, string count)
        {
            var sheets = Case(name);
            var type = sheets.Schedule.Types.Single();
            Assert.Equal(number - 1, RebarXScheduleSheet.NumberOf(SheetSize.A1, type));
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
                Array.Empty<Revision>(), sheets.References, null, number, sheets.Version, new List<string>().AddRange, first: 2);
            Assert.Contains(drawing, Title(original));
            Assert.Equal(cutting + ".", CuttingLine(original).Text);
            if (number == 4) Assert.Contains("3 OF 4", Title(sheets.SectionsSheetOf("P1", out _)));
            Assert.Throws<ArgumentOutOfRangeException>(() => RebarXScheduleSheet.Of(SheetSize.A1, type, sheets.Title, sheets.Notes,
                sheets.Parties, sheets.Revisions, sheets.References, null, number - 1, sheets.Version, new List<string>().AddRange, first: 2));
        }

        private static Label CuttingLine(PlatformSheet sheet) =>
            Assert.Single(sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "schedule.ink")
                .Primitives.OfType<Label>(), l => l.Text.StartsWith("FOR CUTTING", StringComparison.Ordinal));

        [Fact]
        public void TitleWarningsBeforeAnyPreview()
        {
            string longText = new string('W', 200);
            var sheets = Case("12-three-types", longText, longText, longText, longText);
            string[] Export() => ProjectWarnings.Of(sheets.Size, sheets.Read, Array.Empty<PileLeftOut>())
                .Types.SelectMany(t => t.Findings).Where(f => f.Title.Contains("too long for its box"))
                .Select(f => f.Title + " " + f.Detail).ToArray();
            var before = Export();
            Assert.Equal(3, before.Length);
            var issue = Assert.Single(RebarXFindings.Of(sheets.Read.Input, sheets.Schedule),
                f => f.Finding.Title.Contains("Drawing title"));
            Assert.Contains(issue.Finding.Title + " " + issue.Finding.Detail, before);
            Assert.Equal(new[] { TableEntities.Cell("Settings", "", "Drawing title") }, issue.Finding.Subjects);
            foreach (string mark in new[] { "P2", "P1", "P3" })
            {
                var printed = Assert.Single(Title(sheets.SheetOf(mark, out _)), t => t.EndsWith("… " + mark));
                Assert.Contains(printed, issue.Finding.Detail);
                Assert.Equal(before, Export());
            }
            Assert.All(before, line => Assert.Contains("Shorten", line));
        }

        [Fact]
        public void SpacesInPrintedReferences()
        {
            var sheets = Case("12-three-types", "ABC  ST", "0012", "0012", new string('W', 50));
            var schedule = sheets.ScheduleSheetOf("P1", out _);
            var font = SheetFont.Read(out _);
            var drawing = CadSheetText.FromPdf(SheetPdf.Write(schedule, font));
            Assert.Contains("0012", drawing);
            Assert.Contains("0012 P1", drawing);
            Assert.Contains("ABC  ST-03-A", drawing);
            const string reference = "ABC  ST-03 01 A";
            Assert.Contains(drawing, line => line.Contains(reference));
            var a4 = BarSchedulePdf.Write(sheets.Size, sheets.Schedule.Types.First(), sheets.Schedule.Preferences,
                sheets.Title, sheets.Revisions, font, number: 3);
            Assert.Contains(reference, CadSheetText.FromPdf(a4));
        }

        [Fact]
        public void SpacesInWarningReference()
        {
            var sheets = Case("12-three-types", "ABC  ST", "0012", "0012", new string('W', 50));
            var font = SheetFont.Read(out _);
            var warnings = ProjectWarnings.Of(sheets.Size, sheets.Read, Array.Empty<PileLeftOut>());
            var pdf = WarningsPdf.Write(warnings, "", _ => "ABC  ST-03-A", font);
            Assert.Contains(CadSheetText.FromPdf(pdf), line => line.Contains("ABC  ST-03-A"));
        }

        [Fact]
        public void ProjectTitleBlock()
        {
            void Picture(string name, PlatformSheet sheet)
            {
                string folder = Environment.GetEnvironmentVariable("MBI_WRITE_PICTURES");
                if (folder == null) return;
                Directory.CreateDirectory(folder);
                var svg = mbi.platform.drawing.svg.SheetSvg.Write(sheet, SheetFont.Read(out _), "case12")
                    .Replace("var(--drawing-ink)", "#000").Replace("var(--drawing-paper)", "#fff");
                File.WriteAllText(Path.Combine(folder, name + ".svg"), svg);
                var box = JoinedColumnTests.Frames(sheet.Viewports[0].Scene, sheet.Size).First();
                string paper = FormattableString.Invariant($"viewBox=\"0 0 {sheet.Size.Width} {sheet.Size.Height}\"");
                string crop = FormattableString.Invariant($"viewBox=\"{box.MinX - 1} {sheet.Size.Height - box.MaxY - 1} {box.Width + 2} {box.Height + 2}\"");
                File.WriteAllText(Path.Combine(folder, name + "-title.svg"), svg.Replace(paper, crop));
            }

            const string file = "12-three-types";
            var before = Case(file).SheetOf("P1", out _);
            Picture("before", before);
            Assert.Contains("PILE TYPE P1", Title(before));
            Assert.Contains("02-A", Title(before));
            var sheets = Case(file, " ABC-ST- ", "SHOP DRAWING", " TENSION PILES ", "1:50");
            int number = 1;
            Picture("after", sheets.SheetOf("P1", out _));
            foreach (var mark in new[] { "P1", "P2" })
            {
                var schedule = sheets.ScheduleSheetOf(mark, out _);
                Assert.Contains("ABC-ST-", CuttingLine(schedule).Text);
                foreach (var sheet in new[] { sheets.SheetOf(mark, out _), schedule })
                {
                    var words = Title(sheet);
                    Assert.Contains("TENSION PILES " + mark, words);
                    Assert.Contains("SHOP DRAWING", words);
                    Assert.Contains("1:50", words);
                    Assert.Contains("ABC-ST-0" + ++number + "-A", words);
                }
            }
            var longTitle = Case(file, new string('W', 60), "SHOP DRAWING", new string('W', 200), "1:50").SheetOf("P1", out _);
            Picture("long", longTitle);
            Assert.Contains(new string('W', 60) + "-02-A", Title(longTitle));
            var label = Assert.Single(longTitle.Viewports[0].Scene.Layers.Single(l => l.Id == "block.title")
                .Primitives.OfType<Label>(), l => l.Text.EndsWith("… P1"));
            Assert.True(label.Size >= SheetBlocks.LabelCapMm);
            Assert.True(label.Size < before.Viewports[0].Scene.Layers.Single(l => l.Id == "block.title")
                .Primitives.OfType<Label>().Single(l => l.Text == "PILE TYPE P1").Size);
            var frame = JoinedColumnTests.Frames(longTitle.Viewports[0].Scene, longTitle.Size).First();
            Assert.True(SheetFont.Width(SheetFont.Read(out _))(label.Text) * label.Em <= frame.Width - 2 * SheetBlocks.LabelInsetMm);
        }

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
                    revisions, sheets.References, null, 6, sheets.Version, new List<string>().AddRange, first: 1 + 2 * i);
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
                sheets.Parties, revisions, sheets.References, null, 3, sheets.Version, new List<string>().AddRange, width);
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
            Assert.Equal(first, second);
            return paper.Length;
        }

        private static (Bounds, string)[] FixedParts(Layer layer)
        {
            // The legend height depends on the sheet. Check moving dividers separately in Column.
            return layer.Primitives.Where(p => layer.Id != "sheet.blocks" ||
                    (p is Label label && label.Text != "LEGEND" && label.Text != "KEY PLAN (NTS)"))
                .Select(p => (p.Bounds, (p as Label)?.Text)).ToArray();
        }

        private static Bounds[] Column(Viewport view)
        {
            Scene paper = view.Scene;
            var parts = paper.Layers.Single(l => l.Id == "sheet.blocks").Primitives;
            var boxes = JoinedColumnTests.Frames(paper, SheetSize.A1);
            Bounds legend = RebarXSheet2Tests.Frame(paper, "LEGEND");
            Label caption = parts.OfType<Label>().Single(l => l.Text == "LEGEND");
            Assert.Equal(new Point2(legend.MinX + SheetBlocks.LabelInsetMm, legend.MaxY - 0.5), caption.Anchor);
            bool hasPlan = paper.Layers.Any(l => l.Id == "block.keyplan");
            Bounds plan = hasPlan ? RebarXSheet2Tests.Frame(paper, "KEY PLAN (NTS)") : Bounds.Empty;
            if (hasPlan) Assert.Equal(legend.MaxY, plan.MinY, 9);
            Assert.Equal(hasPlan ? plan : legend, boxes.Last());
            Assert.All(boxes, box => Assert.True(RebarXSheet2.BlocksColumn(SheetSize.A1).Contains(box)));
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
            return boxes.TakeWhile(b => b.MinY < legend.MinY).ToArray();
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
            var sheet = Case("01-simple-pile", "ABC-ST", "SHOP DRAWING", "TENSION PILES", "1:50").ScheduleSheetOf("P1", out _);
            var pdf = CadSheetText.FromPdf(SheetPdf.Write(sheet, SheetFont.Read(out _)));
            Assert.Contains("ABC-ST-03-A", pdf);
            Assert.Contains("SHOP DRAWING", pdf);
            Assert.Contains("TENSION PILES P1", pdf);
            Assert.Contains("1:50", pdf);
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
