using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using mbi.platform.drawing;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.projects;
using mbi.platform.validation;
using mbi.project.file;
using mbi.rebarx.core;
using mbi.rebarx.pages;
using mbi.rebarx.project;
using mbi.rebarx.ui;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using mbi.window.core;
using UglyToad.PdfPig;
using Xunit;

namespace RebarX.UI.Tests
{
    public class RebarXExportTests : IDisposable
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
        private readonly Dialogs _dialogs = new Dialogs();
        private readonly ISheetExport _export;

        public RebarXExportTests()
        {
            SheetFont.From(SheetFontFile.Read);
            _dialogs.Answer = name => Path.Combine(_folder, name);
            _export = new RebarXExport(_dialogs, null);
        }

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public async Task FirstExportIncludesOtherTypesSectionsWarnings()
        {
            var sheets = RebarXSheets.Of(await Drawing.ProjectPaperTests.TwoTypes(), size: SheetSize.A3);
            Assert.NotNull(_export.Run(false, sheets, "P1", "Bridge", null));
            using var pdf = PdfDocument.Open(Assert.Single(Directory.GetFiles(_folder, "*Warnings.pdf")));
            var text = string.Concat(pdf.GetPages().Select(p => p.Text)).Replace(" ", "");
            int first = sheets.Numbers["P2"].Sections;
            foreach (int page in new[] { first, first + 1 })
                Assert.Contains(sheets.ColumnWarnings[page].Replace(" ", ""), text);
        }

        /// <summary>Selecting only P2 leaves both its PDFs unchanged.</summary>
        [Fact]
        public void ProjectNumbersExport()
        {
            _dialogs.Replace = () => true;
            var book = Example.Workbook(RebarXSheetsTests.Copies(2));
            var sheets = Sheets(book);
            byte[][] Pages() => new[] { 3, 4 }.Select(n => File.ReadAllBytes(Path.Combine(_folder, "Bridge - P2 - Sheet " + n + ".pdf"))).ToArray();
            Assert.NotNull(_export.Run(false, sheets, "P2", "Bridge", null));
            var alone = Pages();
            foreach (string file in Directory.GetFiles(_folder)) File.Delete(file);
            sheets = Sheets(book);
            foreach (string mark in new[] { "P1", "P2" }) Assert.NotNull(_export.Run(false, sheets, mark, "Bridge", null));
            Assert.Equal(alone, Pages());
        }

        private static RebarXSheets Sheets(WorkbookSnapshot book) => RebarXSheets.Of(RebarXRead.Of(
            RebarXTables.All.ToDictionary(s => s, s => book.Tables.TryGetValue(s.TableId, out var table)
                ? ReadResult.Of(table) : ReadResult.Fail(WriteOutcome.Missing, null)), TextHasher.Instance));

        [Theory]
        [InlineData(1, null)]
        [InlineData(3, null)]
        [InlineData(11, null)]
        [InlineData(12, null)]
        [InlineData(16, null)]
        [InlineData(12, 148d)]
        public async Task EachCaseSavesItsPdfAndCadFiles(int number, double? pitch)
        {
            _dialogs.Replace = () => true;
            var sheets = Sheets(await Case(number, pitch));
            string mark = sheets.FirstDrawn;
            Assert.True(_export.Can(sheets, mark), _export.WhyNot(sheets, mark));
            foreach (bool cad in new[] { false, true })
            {
                string saved = _export.Run(cad, sheets, mark, "Bridge", () => true);
                Assert.Empty(_dialogs.Errors);
                Assert.NotNull(saved);
                if (pitch.HasValue)
                {
                    using var pdf = PdfDocument.Open(Assert.Single(Directory.GetFiles(_folder, "*Warnings.pdf")));
                    Assert.Contains("Z-07 · Cage · Spiral · P1 / 1 · Pitch", pdf.GetPage(1).Text);
                }
            }
            Assert.NotEmpty(Directory.GetFiles(_folder, "*.pdf"));
            Assert.NotEmpty(Directory.GetFiles(_folder, "*.dxf").Concat(Directory.GetFiles(_folder, "*.dwg")));
        }

        /// <summary>The bar schedule's PDF is given the issues the workbook keeps, whose Revs its lines print (#1652).</summary>
        [Fact]
        public void TheBarSchedulesPdfPrintsTheKeptRevs()
        {
            WorkbookSnapshot book = Example.Workbook(Example.SettingsWithStock(9000),
                Sheet.Read(RebarXTables.Revisions, Sheet.Row("0", "2026-01-01", "Issue"), Sheet.Row("1", "2026-01-02", "Issue")));
            var lines = PileSchedule.Build(PileInput.Read(Example.Workbook()).Project).Types.SelectMany(BarScheduleForm.LinesOf);
            var kept = ScheduleIssues.None.With(new ScheduleIssue("0", lines));
            TableSchema schema = IssuedLinesTable.Schema;
            TableSnapshot table = Sheet.Read(schema, IssuedLinesTable.Rows(kept).Select(row => schema.Columns.Select(c =>
                row[c.Header].Kind == CellKind.Number ? row[c.Header].Number : (object)PileInput.Text(row[c.Header])).ToArray()).ToArray());
            var sheets = RebarXSheets.Of(RebarXRead.Of(RebarXTables.All.ToDictionary(s => s, s => ReadResult.Of(book.Tables[s.TableId]))
                .Concat(new[] { new KeyValuePair<TableSchema, ReadResult>(schema, ReadResult.Of(table)) }).ToDictionary(p => p.Key, p => p.Value), TextHasher.Instance));

            Assert.NotNull(_export.Run(false, sheets, "P1", "Bridge", () => true));
            Assert.Empty(_dialogs.Errors);
            var schedule = sheets.Read.Schedule;
            byte[] Pdf(ScheduleIssues issues) => BarSchedulePdf.Write(SheetSize.A1, schedule.Types.Single(), schedule.Preferences, sheets.Title, sheets.Revisions, SheetFont.Read(out _), issues);
            byte[] saved = File.ReadAllBytes(Assert.Single(Directory.GetFiles(_folder, "*Bar schedule.pdf")));
            Assert.Equal(Pdf(kept), saved);
            Assert.NotEqual(Pdf(null), saved);
        }

        /// <summary>A dot in a project's name ends no file name: "Pier 1.1" and "Pier 1.2" would both write the warnings of "Pier 1".</summary>
        [Theory]
        [InlineData("B.02 Abutment")]
        [InlineData("Pier 1.1")]
        public void ADotInTheProjectsNameStays(string name)
        {
            Assert.NotNull(_export.Run(false, Sheets(Example.Workbook(RoundedPitch())), "P1", name, () => true));
            Assert.StartsWith(name + " - P1 - Sheet 1", Assert.Single(_dialogs.Asked));
            Assert.Contains(name + " - Warnings.pdf", Directory.GetFiles(_folder).Select(Path.GetFileName));
        }

        [Fact]
        public async Task WarmingRunsOnceOffTheCallerAndFailureDoesNotStopExport()
        {
            int calls = 0;
            using var entered = new System.Threading.ManualResetEventSlim();
            int caller = Environment.CurrentManagedThreadId;
            int worker = caller;
            var warm = new RebarXExport.CadWarmup(() =>
            {
                worker = Environment.CurrentManagedThreadId;
                entered.Set();
                System.Threading.Interlocked.Increment(ref calls);
                throw new InvalidOperationException();
            });
            var export = new RebarXExport(_dialogs, null, () => new Pool(), warm);
            var sheets = Sheets(Example.Workbook());
            Assert.True(RebarXExport.CanExport(sheets, "P1"));
            Assert.False(entered.IsSet);

            // Web Drawing asks Can when shown. The native tab starts the same work directly.
            Assert.True(export.Can(sheets, "P1"));
            Assert.True(entered.Wait(TimeSpan.FromSeconds(10)));
            await warm.Start(new Pool());
            Assert.NotEqual(caller, worker);
            Assert.Equal(1, calls);
            Assert.NotNull(export.Run(true, sheets, "P1", "Bridge", null));
            Assert.Empty(_dialogs.Errors);
        }

        // The host's background, as the add-in's scheduler is.
        internal sealed class Pool : IValidationScheduler
        {
            public IDisposable After(TimeSpan delay, Action action) => throw new NotSupportedException();
            public Task<T> Background<T>(Func<Task<T>> work) => Task.Run(work);
        }

        private sealed class Broken : IValidationScheduler
        {
            public IDisposable After(TimeSpan delay, Action action) => throw new NotSupportedException();
            public Task<T> Background<T>(Func<Task<T>> work) => throw new InvalidOperationException();
        }

        // The window's thread never waits for the background (guard G13): a warming that hangs holds nobody.
        [Fact]
        public void AnExportGoesOnBesideAWarmingThatNeverEnds()
        {
            using var never = new System.Threading.ManualResetEventSlim();
            var warm = new RebarXExport.CadWarmup(() => never.Wait());
            var export = new RebarXExport(_dialogs, null, () => new Pool(), warm);
            var sheets = Sheets(Example.Workbook());
            Assert.True(export.Can(sheets, "P1"));
            var press = Task.Run(() => export.Run(true, sheets, "P1", "Bridge", null));
            bool ended = press.Wait(TimeSpan.FromSeconds(30));
            never.Set();
            Assert.True(ended);
            Assert.NotNull(press.Result);
            Assert.Empty(_dialogs.Errors);
        }

        /// <summary>
        /// The library's first use twice at the same moment, where nothing of it is loaded yet: the warming, and a press right after Drawing was shown. Each time
        /// in an application domain of its own, so that its static state is new. The files are those that a press by itself writes.
        /// </summary>
        [Fact]
        public void APressWhileTheLibraryLoadsWritesTheSameFiles()
        {
            foreach (int lead in new[] { -2000000, 0, 2000000 })
            {
                var domain = AppDomain.CreateDomain("cold", null, new AppDomainSetup
                {
                    ApplicationBase = AppDomain.CurrentDomain.BaseDirectory, ConfigurationFile = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile
                });
                try { Assert.Equal("the same", ((Cold)domain.CreateInstanceAndUnwrap(typeof(Cold).Assembly.FullName, typeof(Cold).FullName)).Both(lead)); }
                finally { AppDomain.Unload(domain); }
            }
        }

        public sealed class Cold : MarshalByRefObject
        {
            // lead: how long the one or the other goes first, in turns of the processor.
            public string Both(int lead)
            {
                var sheet = Sheets(Example.Workbook()).SheetOf("P1", out _);
                if (AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "ACadSharp")) return "loaded before";
                byte[][] pressed = null;
                Exception first = null, second = null;
                using var go = new System.Threading.Barrier(2);
                System.Threading.Thread Beside(int wait, Action work, Action<Exception> failed) => new System.Threading.Thread(() =>
                {
                    try { go.SignalAndWait(); System.Threading.Thread.SpinWait(Math.Max(0, wait)); work(); }
                    catch (Exception problem) { failed(problem); }
                });
                var warming = Beside(-lead, () => Files(RebarXPrint.Sheet(mbi.platform.drawing.SheetSize.A4, Array.Empty<mbi.platform.drawing.Viewport>())), e => first = e);
                var press = Beside(lead, () => pressed = Files(sheet), e => second = e);
                warming.Start();
                press.Start();
                warming.Join();
                press.Join();
                if ((first ?? second) != null) return (first ?? second).ToString();
                byte[][] alone = Files(sheet);
                return Text(alone[1]) == Text(pressed[1]) && Read(alone[0]) == Read(pressed[0]) ? "the same" : "different files";
            }

            private static byte[][] Files(mbi.platform.drawing.Sheet sheet)
            {
                using var dwg = new MemoryStream();
                using var dxf = new MemoryStream();
                mbi.cad.SheetCad.WriteDwgWithDxf(dwg, sheet)(dxf);
                return new[] { dwg.ToArray(), dxf.ToArray() };
            }

            // Without the times of its making.
            private static string Text(byte[] dxf) => System.Text.RegularExpressions.Regex.Replace(System.Text.Encoding.UTF8.GetString(dxf),
                @"(?m)^(\$TDU?(?:CREATE|UPDATE)\r?\n *40\r?\n)[0-9.]+", "$1");

            // A DWG is packed, so it is compared as the DXF of what it holds.
            private static string Read(byte[] dwg)
            {
                using var dxf = new MemoryStream();
                ACadSharp.IO.DxfWriter.Write(dxf, ACadSharp.IO.DwgReader.Read(new MemoryStream(dwg), null), false, null, null);
                return Text(dxf.ToArray());
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task AHostWithoutABackgroundWarmsNothingAndExports(bool isBroken)
        {
            int calls = 0;
            var warm = new RebarXExport.CadWarmup(() => calls++);
            var export = new RebarXExport(_dialogs, null, isBroken ? () => new Broken() : (Func<IValidationScheduler>)null, warm);
            var sheets = Sheets(Example.Workbook());
            Assert.True(export.Can(sheets, "P1"));
            await warm.Start(null);
            Assert.NotNull(export.Run(true, sheets, "P1", "Bridge", null));
            Assert.Equal(0, calls);
            Assert.Empty(_dialogs.Errors);

            // One that comes later is still used, but not after an attempt that failed to start.
            await warm.Start(new Pool());
            Assert.Equal(isBroken ? 0 : 1, calls);
        }

        [Fact]
        public void PairedWritersKeepTheSameSheetAfterTheDwgStreamCloses()
        {
            var sheet = Sheets(Example.Workbook()).SheetOf("P1", out _);
            using var dwg = new MemoryStream();
            var writeDxf = mbi.cad.SheetCad.WriteDwgWithDxf(dwg, sheet);
            dwg.Close();
            using var dxf = new MemoryStream();
            writeDxf(dxf);
            var first = ACadSharp.IO.DwgReader.Read(new MemoryStream(dwg.ToArray()), null);
            var second = ACadSharp.IO.DxfReader.Read(new MemoryStream(dxf.ToArray()), null);
            Assert.NotEmpty(first.Entities);
            Assert.Equal(first.Entities.Select(e => e.GetType()), second.Entities.Select(e => e.GetType()));
            Assert.Equal(first.Entities.OfType<ACadSharp.Entities.MText>().Select(t => t.Value),
                         second.Entities.OfType<ACadSharp.Entities.MText>().Select(t => t.Value));
        }

        [Fact]
        public async Task FourSectionsWithoutWarnings()
        {
            // The original 11 workbook has missing columns and Z-09. Use its four sections
            // with current tables and seven equal ring intervals over 8,925 mm.
            var book = await Drawing.SheetTextFitTests.Book(11);
            var tables = new[] { Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 4500, 12, 25), Sheet.Row("P1", 2, 4500, 6, 25)), book.Tables[PileTables.Spiral],
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 1275)) };
            var sheets = Sheets(Example.Workbook(tables.Concat(ExportTests.CaseTables(false, false)).ToArray()));
            _dialogs.Answer = name => Path.Combine(_folder, "chosen - Sheet 1.pdf");
            Assert.Equal("Saved chosen - Sheet 1.pdf.", _export.Run(false, sheets, "P1", null, () => true));
            Assert.Equal(new[] { "chosen - Bar schedule.pdf", "chosen - Sheet 1.pdf", "chosen - Sheet 2.pdf", "chosen - Sheet 3.pdf" },
                Directory.GetFiles(_folder).Select(Path.GetFileName).OrderBy(n => n));
        }

        [Fact]
        public void NoRead()
        {
            Assert.False(_export.Can(null, "P1"));
            Assert.Null(_export.WhyNot(null, "P1"));
            Assert.Null(_export.WhyNot(null, null));
        }

        [Fact]
        public void NoTypeDrawn()
        {
            var sheets = Sheets(Example.Workbook(Sheet.Read(RebarXTables.PileTypes)));
            Assert.Null(sheets.FirstDrawn);
            Assert.False(_export.Can(sheets, null));
            Assert.Equal("No pile type is drawn, so there's no sheet to export.", _export.WhyNot(sheets, null));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void CancelOrNoLongerAlive(bool cancel)
        {
            if (cancel) _dialogs.Answer = name => null;
            bool asked = false;
            bool Alive()
            {
                Assert.Single(_dialogs.Asked);
                Assert.Empty(Directory.GetFiles(_folder));
                asked = true;
                return false;
            }
            Assert.Null(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", Alive));
            Assert.Single(_dialogs.Asked);
            Assert.Equal(!cancel, asked);
            Assert.Empty(_dialogs.Errors);
            Assert.Empty(Directory.GetFiles(_folder));
        }

        private string Old(string name)
        {
            string path = Path.Combine(_folder, name);
            File.WriteAllText(path, "mine");
            return path;
        }

        /// <summary>Windows asked about the typed name only, even when CAD changes its extension.</summary>
        [Theory]
        [InlineData(true, null, "Bridge - P1 - Sheet 1.dxf")]
        [InlineData(false, null, "Bridge - P1 - Bar schedule.pdf")]
        [InlineData(true, "Bridge - P1 - Sheet 1.dxf", "Bridge - P1 - Sheet 1.dwg")]
        [InlineData(false, "chosen", "chosen - Sheet 2")]
        public void CancelKeepsTheOnlyExistingFile(bool cad, string typed, string name)
        {
            string old = Old(name);
            _dialogs.Answer = suggested => Path.Combine(_folder, typed ?? suggested);
            _dialogs.Replace = () => false;
            string result = _export.Run(cad, Sheets(Example.Workbook()), "P1", "Bridge", null);
            Assert.Equal((cad ? "Export CAD" : "Export PDF", "Replace " + name + "?", "Replace"), Assert.Single(_dialogs.Questions));
            Assert.Equal("Nothing was exported. The files in " + Path.GetFileName(_folder) + " are unchanged.", result);
            Assert.Empty(_dialogs.Errors);
            Assert.Equal(old, Assert.Single(Directory.GetFiles(_folder)));
            Assert.Equal("mine", File.ReadAllText(old));
        }

        /// <summary>Only the second sheet needs a question. Approval covers the chosen file too.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        [InlineData(true, true)]
        public void PdfWritesAllFilesAfterApproval(bool first, bool second)
        {
            const string one = "Bridge - P1 - Sheet 1.pdf", two = "Bridge - P1 - Sheet 2.pdf";
            if (first) Old(one);
            if (second) { Old(two); _dialogs.Replace = () => true; }
            _dialogs.Answer = name => Path.Combine(_folder, ".", name);
            string result = _export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", null);
            if (second) Assert.Equal(("Export PDF", "Replace " + two + "?", "Replace"), Assert.Single(_dialogs.Questions));
            else Assert.Empty(_dialogs.Questions);
            Assert.Empty(_dialogs.Errors);
            Assert.Equal("Saved " + one + ".", result);
            foreach (string file in new[] { one, two, "Bridge - P1 - Bar schedule.pdf" })
                using (var pdf = PdfDocument.Open(Path.Combine(_folder, file))) Assert.NotEmpty(pdf.GetPages());
        }

        /// <summary>The question lists the warnings first and omits the chosen DXF regardless of case.</summary>
        [Fact]
        public void ReadOnlyFileStopsCadReplacement()
        {
            string dwg = Old("Bridge - P1 - Sheet 1.dwg"), dxf = Old("Bridge - P1 - Sheet 1.dxf"), page = Old("Bridge - Warnings.pdf");
            _dialogs.Answer = name => Path.ChangeExtension(dwg, ".DXF");
            _dialogs.Replace = () => true;
            File.SetAttributes(page, FileAttributes.ReadOnly);
            try
            {
                Assert.Null(_export.Run(true, Sheets(Example.Workbook(RoundedPitch())), "P1", "Bridge", null));
                string question = string.Join(Environment.NewLine, "Replace 2 files?", Path.GetFileName(page), Path.GetFileName(dwg));
                Assert.Equal(("Export CAD", question, "Replace"), Assert.Single(_dialogs.Questions));
                Assert.Equal(("Export CAD", "RebarX cannot write to " + _folder + ". Check your permissions or choose another folder."), Assert.Single(_dialogs.Errors));
                Assert.Equal(new[] { dwg, dxf, page }, Directory.GetFiles(_folder).OrderBy(p => p));
                foreach (string file in new[] { dwg, dxf, page }) Assert.Equal("mine", File.ReadAllText(file));
            }
            finally { File.SetAttributes(page, FileAttributes.Normal); }
        }

        /// <summary>Ask about the actual short schedule name beside two long sheet names.</summary>
        [Fact]
        public void LongSheetNamesAskAboutBbs()
        {
            string stem = new string('P', RebarXExport.MaxPdfPath - Path.Combine(_folder, " - Sheet 1.pdf").Length);
            string old = Old(stem + " - BBS.pdf");
            _dialogs.Answer = name => Path.Combine(_folder, stem + " - Sheet 1.pdf");
            _dialogs.Replace = () => false;
            _export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", null);
            Assert.Equal(("Export PDF", "Replace " + Path.GetFileName(old) + "?", "Replace"), Assert.Single(_dialogs.Questions));
            Assert.Equal("mine", File.ReadAllText(old));
        }

        /// <summary>A closed window takes precedence over either answer to the replacement question.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ClosedDuringReplacementQuestion(bool replace)
        {
            string old = Old("Bridge - P1 - Sheet 2.pdf");
            bool alive = true;
            _dialogs.Replace = () => { alive = false; return replace; };
            Assert.Null(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", () => alive));
            Assert.Single(_dialogs.Questions);
            Assert.Empty(_dialogs.Errors);
            Assert.Equal(old, Assert.Single(Directory.GetFiles(_folder)));
            Assert.Equal("mine", File.ReadAllText(old));
        }

        /// <summary>A file created during confirmation was never approved for replacement.</summary>
        [Fact]
        public void FileAppearingDuringConfirmationStopsTheWholeExport()
        {
            string old = Old("Bridge - P1 - Sheet 2.pdf");
            const string bars = "Bridge - P1 - Bar schedule.pdf";
            _dialogs.Replace = () => { Old(bars); return true; };
            Assert.Null(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", null));
            Assert.Equal(("Export PDF", bars + " appeared during export. Nothing changed. Export again."), Assert.Single(_dialogs.Errors));
            Assert.Equal("mine", File.ReadAllText(old));
            Assert.Equal("mine", File.ReadAllText(Path.Combine(_folder, bars)));
            Assert.False(File.Exists(Path.Combine(_folder, "Bridge - P1 - Sheet 1.pdf")));
        }

        /// <summary>A missing folder is named in the error, without a temporary file name.</summary>
        [Fact]
        public void FolderDisappearsDuringSaveDialog()
        {
            string folder = Directory.CreateDirectory(Path.Combine(_folder, "Drawings")).FullName;
            _dialogs.Answer = name => { Directory.Delete(folder); return Path.Combine(folder, name); };
            Assert.Null(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", null));
            Assert.Equal(("Export PDF", "RebarX cannot find " + folder + ". Choose an existing folder."), Assert.Single(_dialogs.Errors));
        }

        [Fact]
        public void LockedDxfRestoresFolder()
        {
            _dialogs.Replace = () => true;
            string dwg = Path.Combine(_folder, "Bridge - P1 - Sheet 1.dwg");
            string dxf = Path.Combine(_folder, "Bridge - P1 - Sheet 2.dxf");
            File.WriteAllText(dwg, "old dwg");
            File.WriteAllText(dxf, "old dxf");
            using (File.Open(dxf, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Null(_export.Run(true, Sheets(Example.Workbook()), "P1", "Bridge", () => true));
            Assert.Equal(("Export CAD", "RebarX could not replace Bridge - P1 - Sheet 2.dxf. If it is open in another program, close it there, then export again. Nothing was written."),
                Assert.Single(_dialogs.Errors));
            Assert.Equal(new[] { dwg, dxf }, Directory.GetFiles(_folder).OrderBy(p => p));
            Assert.Equal("old dwg", File.ReadAllText(dwg));
            Assert.Equal("old dxf", File.ReadAllText(dxf));
        }

        // A pitch that the schedule rounds to 145 (Z-07): the one warning of the example, which has none of its own.
        private static TableSnapshot RoundedPitch() => Sheet.Read(RebarXTables.SpiralZones, Sheet.Row("P1", 1, 18000, 12, 148));

        [Fact]
        public void SecondExportKeepsEarlierWarnings()
        {
            _dialogs.Replace = () => true;
            Assert.NotNull(_export.Run(false, Sheets(Example.Workbook(RoundedPitch())), "P1", "Bridge", () => true));
            string page = Path.Combine(_folder, "Bridge - Warnings.pdf");
            byte[] earlier = File.ReadAllBytes(page);
            Assert.Equal("Saved Bridge - P1 - Sheet 1.pdf. No warnings now: Bridge - Warnings.pdf is from an earlier export.",
                _export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", () => true));
            Assert.Equal(earlier, File.ReadAllBytes(page));
        }

        [Fact]
        public void AfterRunsOnceOnTheWindowsThreadUnlessStopped() => DrawingTabTests.OnSta(() =>
        {
            int thread = Environment.CurrentManagedThreadId, stopped = 0;
            var ran = new List<int>();
            _export.After(20, () => stopped++).Dispose();
            using (_export.After(20, () => ran.Add(Environment.CurrentManagedThreadId)))
            {
                Assert.Empty(ran);
                var time = System.Diagnostics.Stopwatch.StartNew();
                while (time.ElapsedMilliseconds < 400) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(5); }
            }
            Assert.Equal(new[] { thread }, ran);
            Assert.Equal(0, stopped);
            Assert.Throws<ArgumentNullException>(() => _export.After(1, null));
        });

        /// <summary>A type whose only zone has no bar size has a cage and no bar: its sheets are saved, and no A4 bar schedule (#2635).</summary>
        [Fact]
        public void TypeWithNoBars_SavesItsSheetsAndNoBarSchedule()
        {
            var sheets = Sheets(Example.Workbook(
                Sheet.Read(RebarXTables.LongitudinalZones, Sheet.Row("P1", 1, 18000, 12, null)),
                Sheet.Read(RebarXTables.SpiralZones), Sheet.Read(RebarXTables.RingZones)));
            Assert.Empty(sheets.Schedule.Types.Single(type => type.Mark == "P1").Bars);
            Assert.True(_export.Can(sheets, "P1"), _export.WhyNot(sheets, "P1"));
            _dialogs.Answer = name => Path.Combine(_folder, name);
            Assert.NotNull(_export.Run(false, sheets, "P1", "Bridge", () => true));
            Assert.Empty(_dialogs.Errors);
            string[] files = Directory.GetFiles(_folder).Select(Path.GetFileName).ToArray();
            Assert.Contains("Bridge - P1 - Sheet 1.pdf", files);
            Assert.Contains("Bridge - P1 - Sheet 2.pdf", files);
            Assert.DoesNotContain(files, file => file.Contains("Bar schedule") || file.Contains("BBS"));
        }

        /// <summary>
        /// A long type's name in a long folder: where the sheets' own names fit under Windows' limit so does the A4 bar schedule's,
        /// since " - BBS" is shorter than " - Sheet n" (#2635). One character less in the folder, and the full name fits.
        /// </summary>
        [Theory]
        [InlineData(240, "Bar schedule")]
        [InlineData(241, "BBS")]
        public void LongTypeNameInALongFolder_ShortensOnlyWhereItMust(int length, string view)
        {
            string stem = "Bridge - " + new string('P', 60);
            // The folder that makes the path of "<stem> - Bar schedule.pdf" exactly as long as asked.
            int room = length - 1 - (stem + " - Bar schedule.pdf").Length;
            string deep = _folder;
            while (deep.Length < room)
            {
                int left = room - deep.Length - 1;
                // Never a last part of no letters.
                deep = Path.Combine(deep, new string('d', left > 41 ? 40 : left));
            }
            Assert.Equal(room, deep.Length);
            Directory.CreateDirectory(deep);
            _dialogs.Answer = name => Path.Combine(deep, stem + " - Sheet 1.pdf");
            Assert.NotNull(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge", () => true));
            Assert.Empty(_dialogs.Errors);
            Assert.Equal(new[] { stem + " - " + view + ".pdf", stem + " - Sheet 1.pdf", stem + " - Sheet 2.pdf" },
                Directory.GetFiles(deep, stem + "*").Select(Path.GetFileName).OrderBy(n => n));
        }

        [Fact]
        public void SlashAndLongPath()
        {
            var sheets = Sheets(Example.Workbook(RoundedPitch(), Example.Settings(Example.SettingsRow().Concat(new object[] { "East/West" }).ToArray())));
            string deep = Directory.CreateDirectory(Path.Combine(_folder, new string('a', 223 - _folder.Length))).FullName;
            _dialogs.Answer = name => Path.Combine(deep, "s.pdf");
            Assert.NotNull(_export.Run(false, sheets, "P1", "Bridge", () => true));
            Assert.Equal("East_West - P1 - Sheet 1.pdf", Assert.Single(_dialogs.Asked));
            Assert.Equal(new[] { "s - BBS.pdf", "s - Sheet 2.pdf", "s.pdf", "Warnings.pdf" },
                Directory.GetFiles(deep).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
        }

        // A case's workbook through RebarX's own project file, as a web window opens it; with a pitch, P1's spiral zone's.
        private static async System.Threading.Tasks.Task<WorkbookSnapshot> Case(int number, double? pitch)
        {
            var host = new NoHost();
            string cases = Path.Combine(Root, "docs", "rebarx", "cases");
            string folder = Directory.GetDirectories(cases, number.ToString("00") + "-*").Single();
            using (var projects = new Projects(new IProduct[] { new RebarXProduct(() => DateTimeOffset.UtcNow, SheetFontFile.Read) },
                new ProjectFiles(), TextHasher.Instance, host, host, () => DateTimeOffset.UtcNow, TimeSpan.Zero))
            {
                var opened = await projects.OpenAsync(Directory.GetFiles(folder, "*.xlsx").Single());
                Assert.True(opened.Problem == FileProblem.None, opened.Reason);
                if (pitch == null) return opened.Project.Edits.Current;
                TableSnapshot spirals = opened.Project.Edits.Current.Tables[PileTables.Spiral];
                string type = RebarXTables.HeaderOf(PileTables.Spiral, PileTables.Type);
                RowSnapshot zone = spirals.Rows.Single(r => r[type].Text == "P1");
                var edit = new EditBatch("Pitch");
                edit.Set(PileTables.Spiral, new RowRef(zone.Key, zone.SheetRow), RebarXTables.HeaderOf(PileTables.Spiral, PileTables.Pitch), CellValue.FromNumber(pitch.Value));
                Assert.Equal(EditStatus.Written, opened.Project.Edits.Submit(edit).Status);
                return opened.Project.Edits.Current;
            }
        }

        private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

        internal sealed class Dialogs : IDialogs
        {
            public Func<string, string> Answer;
            public readonly List<string> Asked = new List<string>();
            public readonly List<(string, string)> Errors = new List<(string, string)>();

            internal string Folder;
            internal readonly List<(string Title, string Message, string Label)> Questions = new List<(string, string, string)>();
            internal Func<bool> Replace;
            internal Action Choosing;
            public string ChooseFolder(string title)
            {
                Choosing?.Invoke();
                return Folder;
            }
            public string SaveFile(string title, string fileName, string filter)
            {
                Asked.Add(fileName);
                return Answer(fileName);
            }

            internal Action ErrorShown;
            public void Error(string title, string message)
            {
                ErrorShown?.Invoke();
                Errors.Add((title, message));
            }
            public void Inform(string title, string message) => throw new InvalidOperationException(message);
            public void Warn(string title, string message) => throw new InvalidOperationException(message);
            public void Success(string title, string message) => throw new InvalidOperationException(message);
            /// <summary>Records each question and rejects an unexpected one.</summary>
            public bool Confirm(string title, string message, string confirmLabel)
            {
                Questions.Add((title, message, confirmLabel));
                return Replace?.Invoke() ?? throw new InvalidOperationException(message);
            }
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => throw new InvalidOperationException(message);
        }
    }
}
