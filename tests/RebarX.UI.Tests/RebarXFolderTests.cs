using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
    /// <summary>The files of one frozen read, before any destination is changed.</summary>
    public class RebarXFolderTests : IDisposable
    {
        private readonly string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        /// <summary>Use the same font as the preview.</summary>
        public RebarXFolderTests(Xunit.Abstractions.ITestOutputHelper output)
        {
            log = output;
            SheetFont.From(SheetFontFile.Read);
        }

        private readonly Xunit.Abstractions.ITestOutputHelper log;

        /// <summary>Remove only the test's files.</summary>
        public void Dispose() => Directory.Delete(folder, true);

        private static RebarXSheets Sheets(params TableSnapshot[] tables)
        {
            var book = Example.Workbook(tables);
            return RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => ReadResult.Of(book.Tables[s.TableId])), TextHasher.Instance));
        }

        /// <summary>Closing during planning stops the next type.</summary>
        [Fact]
        public void CloseDuringPlanning()
        {
            using var stop = new CancellationTokenSource();
            int calls = 0;
            Assert.Throws<OperationCanceledException>(() => RebarXFolder.Of(Sheets(RebarXSheetsTests.Copies(3)),
                folder, "Bridge", null, false, stop.Token, (done, total) =>
                {
                    Assert.Equal(3, total);
                    calls++;
                    stop.Cancel();
                }));
            Assert.Equal(1, calls);
            Assert.Empty(Directory.GetFiles(folder));
        }

        /// <summary>Only one question covers all existing destinations.</summary>
        [Fact]
        public void AskOnce()
        {
            var sheets = Sheets();
            var plan = RebarXFolder.Of(sheets, folder, "Bridge", null, false, default);
            int calls = 0;
            bool Cancel(string title, string question, string action)
            {
                calls++;
                Assert.Equal("Replace", action);
                Assert.Contains("Bridge.pdf", question);
                Assert.Contains("Bridge - Bar schedule.xlsx", question);
                return false;
            }
            Assert.Empty(plan.Approved(Cancel));
            File.WriteAllText(Path.Combine(folder, "Bridge.pdf"), "first");
            File.WriteAllText(Path.Combine(folder, "Bridge - Bar schedule.xlsx"), "second");
            plan = RebarXFolder.Of(sheets, folder, "Bridge", null, false, default);
            Assert.Null(plan.Approved(Cancel));
            Assert.Equal(1, calls);
            Assert.Equal(2, plan.Approved((_, _, _) => true).Count);
        }

        /// <summary>The page and the plan share the read but compose their own sheets.</summary>
        [Fact]
        public async Task ConcurrentPreview()
        {
            var read = await Drawing.ProjectPaperTests.TwoTypes();
            var font = SheetFont.Read(out _);
            for (int i = 0; i < 10; i++)
            {
                var page = RebarXSheets.Of(read, size: SheetSize.A3);
                using var start = new Barrier(2);
                var worker = Task.Run(() =>
                {
                    start.SignalAndWait();
                    var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
                    Assert.NotSame(page, plan.Sheets);
                    var sheet = plan.Files.Single(f => f.Key.EndsWith("P2 - " + plan.Sheets.SectionsView("P2", 1) + ".pdf"));
                    return SheetPdf.Write(sheet.Value.Draw(), font);
                });
                start.SignalAndWait();
                var expected = SheetPdf.Write(page.SectionsSheetOf("P2", out _, 1), font);
                Assert.Equal(expected, await worker);
            }
        }

        /// <summary>Measure only planning, excluding the page's read and the later writers.</summary>
        [Fact]
        public void ThirtyTypes()
        {
            var page = Sheets(RebarXSheetsTests.Copies(30));
            long before = GC.GetTotalMemory(true), peak = before, gap = 0, last = 0;
            var watch = Stopwatch.StartNew();
            void Sample()
            {
                peak = Math.Max(peak, GC.GetTotalMemory(false));
                long now = watch.ElapsedMilliseconds;
                gap = Math.Max(gap, now - last);
                last = now;
            }
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, false, default, (_, _) => Sample());
            Sample();
            log.WriteLine($"Planning {last} ms, longest interval {gap} ms, sampled managed growth {peak - before} bytes.");
            Assert.Equal(61, plan.Pages.Count(p => p.Format == RebarXFolder.Kind.Drawing));
            Assert.Equal(30, plan.Pages.Count(p => p.Format == RebarXFolder.Kind.Schedule));
        }

        /// <summary>Joined and separate exports use identical page order, with the forms at the end.</summary>
        [Theory]
        [InlineData(1)]
        [InlineData(12)]
        [InlineData(13)]
        public async Task SampleProjects(int number)
        {
            var book = await Drawing.SheetTextFitTests.Book(number);
            var page = RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s,
                s => book.Tables.TryGetValue(s.TableId, out var table) ? ReadResult.Of(table)
                    : ReadResult.Fail(WriteOutcome.Missing, null)), TextHasher.Instance));
            var joined = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            var apart = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            if (number == 13)
            {
                Assert.Single(joined.Pages);
                Assert.Single(apart.Pages);
                Assert.Equal("P1 has no Sheet 2: its Cage length, 9 mm, is too short to draw. Lengths are in mm.", joined.Skipped);
                return;
            }
            Assert.NotEmpty(joined.Pages);
            Assert.Equal(joined.Pages.Select(p => (p.Format, p.Type?.Mark)), apart.Pages.Select(p => (p.Format, p.Type?.Mark)));
            Assert.Equal(apart.Pages, apart.Files.Where(f => f.Key.EndsWith(".pdf") && f.Value.Format != RebarXFolder.Kind.Warnings)
                .Select(f => f.Value));
            var drawings = apart.Pages.TakeWhile(p => p.Draw != null).ToArray();
            Assert.All(apart.Pages.Skip(drawings.Length), p => Assert.Equal(RebarXFolder.Kind.Schedule, p.Format));
            Assert.Equal(Enumerable.Range(1, drawings.Length), drawings.Select(p =>
                int.Parse(Path.GetFileNameWithoutExtension(apart.Files.Single(f => f.Value == p && f.Key.EndsWith(".pdf")).Key).Split(' ').Last())));
        }

        /// <summary>Drawings can exist without a form.</summary>
        [Fact]
        public void NoBars()
        {
            var page = Sheets(Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 12, null)),
                Sheet.Read(RebarXTables.SpiralZones), Sheet.Read(RebarXTables.RingZones));
            var plan = RebarXFolder.Of(page, folder, "Bridge", "P1", true, default);
            Assert.Equal(3, plan.Pages.Count);
            Assert.DoesNotContain(plan.Files, f => f.Key.Contains("Bar schedule"));
        }

        /// <summary>Different marks that clean to one name keep both forms and distinct numbered sheets.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void CollidingTypes(bool refused)
        {
            var rows = Example.Rows();
            TableSnapshot Types(TableSchema schema, string key) => Sheet.Read(schema,
                new[] { "A/1", "A:1", "Warnings" }.SelectMany(mark => rows[key].Select(row =>
                    refused && mark == "A/1" && key == PileTables.Types ? Sheet.Row(mark, 1200, 75, null, 4) :
                    new object[] { mark }.Concat(row.Skip(1)).ToArray())).ToArray());
            var page = Sheets(Types(RebarXTables.PileTypes, PileTables.Types),
                Types(RebarXTables.LongitudinalZones, PileTables.Longitudinal),
                Types(RebarXTables.SpiralZones, PileTables.Spiral), Types(RebarXTables.RingZones, PileTables.Rings));
            var plan = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            var files = plan.Files.Select(f => Path.GetFileName(f.Key)).ToArray();
            Assert.Equal(!refused, files.Contains("Bridge - A_1 - Bar schedule.pdf"));
            Assert.Contains("Bridge - A_1 - Bar schedule (2).pdf", files);
            Assert.Contains("Bridge - A_1 - Sheet " + (refused ? 2 : 4) + ".dwg", files);
            Assert.Contains("Bridge - Warnings - Bar schedule.pdf", files);
            Assert.Equal(files.Length, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            var second = RebarXFolder.Of(page, folder, "Bridge", "A:1", true, default);
            Assert.Equal(plan.Files.Where(f => f.Value.Type?.Mark == "A:1").Select(f => f.Key),
                second.Files.Where(f => f.Value.Type?.Mark == "A:1" && f.Value.Format != RebarXFolder.Kind.Workbook).Select(f => f.Key));
            foreach (bool apart in new[] { true, false })
                foreach (var file in RebarXFolder.Of(page, folder, "Bridge", "A/1", apart, default).Files)
                    if (file.Value.Format != RebarXFolder.Kind.Warnings && !(file.Value.Format == RebarXFolder.Kind.Drawing && file.Value.Type == null)) File.WriteAllText(file.Key, "first");
            var joined = RebarXFolder.Of(page, folder, "Bridge", "A:1", false, default);
            Assert.Contains(joined.Files, f => f.Key.EndsWith("A_1 (2).pdf"));
            Assert.Contains(joined.Files, f => f.Key.EndsWith("A_1 - Bar schedule (2).xlsx"));
            Assert.Empty(joined.Left());
            Assert.Empty(joined.Approved((_, _, _) => throw new InvalidOperationException()));
        }

        /// <summary>Windows treats superscript device numbers as digits.</summary>
        [Fact]
        public void SuperscriptDevices()
        {
            var names = new RebarXFolder.Names(folder);
            foreach (var prefix in new[] { "com", "LPT" })
                foreach (char digit in "\u00b9\u00b2\u00b3")
                    Assert.Equal("_" + prefix + digit + ".pdf", Path.GetFileName(names.Take(prefix + digit, ".pdf")));
        }

        /// <summary>Removing half a pair can expose trailing punctuation.</summary>
        [Fact]
        public void TrimAfterCut()
        {
            var names = new RebarXFolder.Names(Path.GetPathRoot(folder));
            var stem = new string('A', 231);
            Assert.Equal(stem + ".pdf", Path.GetFileName(names.Take(stem + ".\U0001F600", ".pdf")));
            Assert.Equal(stem + ".dwg", Path.GetFileName(names.Take(stem + " \U0001F600", ".dwg")));
        }

        /// <summary>Stop before reserving the next form.</summary>
        [Fact]
        public void StopBetweenSchedules()
        {
            using var stop = new CancellationTokenSource();
            var names = new RebarXFolder.Names(folder);
            using var forms = names.Schedules(Sheets(RebarXSheetsTests.Copies(2)).Schedule.Types, stop.Token).GetEnumerator();
            Assert.True(forms.MoveNext());
            stop.Cancel();
            Assert.Throws<OperationCanceledException>(() => forms.MoveNext());
        }

        /// <summary>Settings and the window can both be blank.</summary>
        [Theory]
        [InlineData(null, null, "RebarX.pdf")]
        [InlineData(null, "P1", "P1.pdf")]
        [InlineData("\u062c\u0633\u0631", "P1", "\u062c\u0633\u0631 - P1.pdf")]
        public void Fallback(string project, string mark, string expected)
        {
            var plan = RebarXFolder.Of(Sheets(), folder, project, mark, false, default);
            Assert.Contains(Path.Combine(folder, expected), plan.Files.Select(f => f.Key));
        }

        /// <summary>Long lists show three names and the remaining count.</summary>
        [Fact]
        public void ThreeEarlierNames()
        {
            var page = Sheets(RebarXSheetsTests.Copies(2));
            var apart = RebarXFolder.Of(page, folder, "Bridge", null, true, default);
            foreach (var file in apart.Files) File.WriteAllText(file.Key, "old");
            var joined = RebarXFolder.Of(page, folder, "Bridge", null, false, default);
            Assert.Equal(7, joined.Left().Length);
            Assert.Equal("RebarX kept Bridge - P1 - Bar schedule.pdf, Bridge - P1 - Sheet 2.pdf, Bridge - P1 - Sheet 3.pdf and 4 more.",
                joined.EarlierFiles());
        }

        /// <summary>One type retains its project numbers.</summary>
        [Theory]
        [InlineData(null, false, 16)]
        [InlineData(null, true, 25)]
        [InlineData("P2", false, 8)]
        [InlineData("P2", true, 11)]
        public void FileList(string mark, bool apart, int count)
        {
            var plan = RebarXFolder.Of(Sheets(RebarXSheetsTests.Copies(3)), folder, "Bridge", mark, apart, default);
            var names = plan.Files.Select(f => Path.GetFileName(f.Key)).Where(n => !n.EndsWith("Warnings.pdf")).ToArray();
            Assert.Equal(count, names.Length);
            var prefix = mark == null ? "Bridge" : "Bridge - P2";
            Assert.Contains(prefix + " - Bar schedule.xlsx", names);
            if (!apart) Assert.Contains(prefix + ".pdf", names);
            foreach (int i in mark == null ? new[] { 1, 2, 3 } : new[] { 2 })
            {
                string type = "Bridge - P" + i + " - ";
                if (apart) Assert.Contains(type + "Bar schedule.pdf", names);
                foreach (int n in new[] { 2 * i, 2 * i + 1 })
                {
                    string sheet = type + "Sheet " + n;
                    Assert.Contains(sheet + ".dwg", names);
                    Assert.Contains(sheet + ".dxf", names);
                    if (apart) Assert.Contains(sheet + ".pdf", names);
                }
            }
        }

        /// <summary>Names collide after cleaning and shortening, across all destinations.</summary>
        [Fact]
        public void EqualNames()
        {
            var names = new RebarXFolder.Names(folder);
            string FileName(string stem, string ending) => Path.GetFileName(names.Take(stem, ending));
            Assert.Equal("A_1.pdf", FileName("A/1", ".pdf"));
            Assert.Equal("a_1 (2).pdf", FileName("a:1", ".pdf"));
            Assert.Equal("A_1.dwg", FileName("A:1", ".dwg"));
            Assert.Equal("Bridge - Warnings.pdf", FileName("Bridge - Warnings", ".pdf"));
            Assert.Equal("Bridge - Warnings (2).pdf", FileName("Bridge", " - Warnings.pdf"));
            Assert.Equal("___.pdf", FileName("/:*", ".pdf"));
            Assert.Equal("Pier.pdf", FileName("Pier. ", ".pdf"));
            foreach (var device in new[] { "con", "PRN", "AUX", "nul", "COM1", "COM9", "LPT1", "LPT9", "CON.txt" })
                Assert.Equal("_" + device + ".pdf", FileName(device, ".pdf"));
            var longName = new string('\u0628', 300);
            var first = names.Take(longName, " - Bar schedule.xlsx");
            var second = names.Take(longName, " - Bar schedule.xlsx");
            Assert.True(first.Length <= 240 && second.Length <= 240);
            Assert.EndsWith(" - Bar schedule (2).xlsx", second);
        }

        /// <summary>Only exact earlier destinations belong to the export.</summary>
        [Fact]
        public void EarlierFiles()
        {
            foreach (string name in new[] { "P1 - Sheet 2", "P10 - Sheet 1", "P1 - Sheet 111", "P1 - Notes", "Warnings", "P1 - Bar schedule" })
                File.WriteAllText(Path.Combine(folder, "Bridge - " + name + ".pdf"), "old");
            File.WriteAllText(Path.Combine(folder, "Old Bridge - Warnings.pdf"), "another project's");
            var plan = RebarXFolder.Of(Sheets(), folder, "Bridge", "P1", false, default);
            Assert.Equal(new[] { "Bridge - P1 - Bar schedule.pdf", "Bridge - P1 - Sheet 2.pdf", "Bridge - Warnings.pdf" }, plan.Left());
        }

        /// <summary>A refused pile is identified even when no files can be made.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData("P4")]
        public void NamesSkippedType(string mark)
        {
            var sheets = Sheets(Sheet.Read(RebarXTables.PileTypes, Sheet.Row("P4", 1200, 75, null, 4), Example.Rows()[PileTables.Types][0]));
            var plan = RebarXFolder.Of(sheets, folder, "Bridge", mark, false, default);
            Assert.Contains("P4", plan.Skipped);
            Assert.Contains(Assert.Single(sheets.Drawings.LeftOut).Why, plan.Skipped);
            Assert.NotEmpty(plan.Files);
            Assert.Equal(mark != null, plan.Pages.Count == 1);
        }
    }
}
