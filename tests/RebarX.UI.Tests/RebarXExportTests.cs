using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ACadSharp.IO;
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

        private static RebarXSheets Sheets(WorkbookSnapshot book) => RebarXSheets.Of(RebarXRead.Of(
            RebarXTables.All.ToDictionary(s => s, s => book.Tables.TryGetValue(s.TableId, out var table)
                ? ReadResult.Of(table) : ReadResult.Fail(WriteOutcome.Missing, null)), TextHasher.Instance));

        // 723e5d2750: open each workbook, press PDF then CAD on RebarXContent's Piles page,
        // accepting the suggested names in an empty folder. Digest includes the warnings PDF.
        [Theory]
        [InlineData(1, null, "ouwJ7hkq4Nepa25YdxpmKsnMyGbEk8r2VlNO6Yj7XqY=")]
        [InlineData(3, null, "q3K2rEfmZKw+qv0xI+AXyBDNmu1g3dw8RBToUEaoyzY=")]
        [InlineData(11, null, "JU9mEk+J5ZebnLGLHoKVK3qWL1MNIddHMBUch3UCPfI=")]
        [InlineData(12, null, "YZVPlH2MlE18BHxCeVOfbmHX8/8twC+EIcW8kx2RihY=")]
        [InlineData(16, null, "lsG3hCku5GIBPWHtkt+VPvngYyJnCcRlj6PRwnuDymc=")]
        [InlineData(12, 148d, "WJxhOUEITxSt4Y9A+nOy6u9RoL/fNMXJKJEjYJxtFoE=")]
        public async Task FilesMatchMain(int number, double? pitch, string expected)
        {
            var sheets = Sheets(await Case(number, pitch));
            string mark = sheets.FirstDrawn;
            Assert.True(_export.Can(sheets, mark), _export.WhyNot(sheets, mark));
            foreach (bool cad in new[] { false, true })
            {
                string saved = _export.Run(cad, sheets, mark, "Bridge.xlsx", () => true);
                Assert.Empty(_dialogs.Errors);
                Assert.NotNull(saved);
                if (pitch.HasValue)
                {
                    using var pdf = PdfDocument.Open(Assert.Single(Directory.GetFiles(_folder, "*Warnings.pdf")));
                    Assert.Contains("Z-07 · Cage · Spiral · P1 / 1 · Pitch", pdf.GetPage(1).Text);
                }
            }
            Assert.Equal(expected, Digest(_folder));
        }

        [Fact]
        public async Task FourSectionsWithoutWarnings()
        {
            // The original 11 workbook has missing columns and Z-09. Use its four sections
            // with current tables and seven equal ring intervals over 8,925 mm.
            var book = await Drawing.SheetTextFitTests.Book(11);
            var tables = new[] { book.Tables[PileTables.Longitudinal], book.Tables[PileTables.Spiral],
                Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 9000, 20, 1275)) };
            var sheets = Sheets(Example.Workbook(tables.Concat(ExportTests.CaseTables(false, false)).ToArray()));
            _dialogs.Answer = name => Path.Combine(_folder, "chosen - Sheet 2.pdf");
            Assert.Equal("Saved chosen - Sheet 2.pdf.", _export.Run(false, sheets, "P1", null, () => true));
            Assert.Equal(new[] { "chosen - Sheet 2.pdf", "chosen - Sheet 3.pdf", "chosen - Sheet 4.pdf" },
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
            Assert.Null(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge.xlsx", Alive));
            Assert.Single(_dialogs.Asked);
            Assert.Equal(!cancel, asked);
            Assert.Empty(_dialogs.Errors);
            Assert.Empty(Directory.GetFiles(_folder));
        }

        [Fact]
        public void LockedDxfRestoresFolder()
        {
            string dwg = Path.Combine(_folder, "Bridge - P1 - Sheet 2.dwg");
            string dxf = Path.Combine(_folder, "Bridge - P1 - Sheet 3.dxf");
            File.WriteAllText(dwg, "old dwg");
            File.WriteAllText(dxf, "old dxf");
            using (File.Open(dxf, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Null(_export.Run(true, Sheets(Example.Workbook()), "P1", "Bridge.xlsx", () => true));
            Assert.Equal(("Export CAD", "RebarX could not replace Bridge - P1 - Sheet 3.dxf. If it is open in another program, close it there, then export again. Nothing was written."),
                Assert.Single(_dialogs.Errors));
            Assert.Equal(new[] { dwg, dxf }, Directory.GetFiles(_folder).OrderBy(p => p));
            Assert.Equal("old dwg", File.ReadAllText(dwg));
            Assert.Equal("old dxf", File.ReadAllText(dxf));
        }

        [Fact]
        public void SecondExportKeepsEarlierWarnings()
        {
            Assert.NotNull(_export.Run(false, Sheets(Example.Workbook()), "P1", "Bridge.xlsx", () => true));
            string page = Path.Combine(_folder, "Bridge - Warnings.pdf");
            byte[] earlier = File.ReadAllBytes(page);
            var clean = Sheets(Example.Workbook(Sheet.Read(RebarXTables.RingZones, Sheet.Row("P1", 1, 18000, 16, 1195))));
            Assert.Equal("Saved Bridge - P1 - Sheet 2.pdf. No warnings now: Bridge - Warnings.pdf is from an earlier export.",
                _export.Run(false, clean, "P1", "Bridge.xlsx", () => true));
            Assert.Equal(earlier, File.ReadAllBytes(page));
        }

        [Fact]
        public void SlashAndLongPath()
        {
            var sheets = Sheets(Example.Workbook(Example.Settings(Example.SettingsRow().Concat(new object[] { "East/West" }).ToArray())));
            string deep = Directory.CreateDirectory(Path.Combine(_folder, new string('a', 223 - _folder.Length))).FullName;
            _dialogs.Answer = name => Path.Combine(deep, "s.pdf");
            Assert.NotNull(_export.Run(false, sheets, "P1", "Bridge.xlsx", () => true));
            Assert.Equal("East_West - P1 - Sheet 2.pdf", Assert.Single(_dialogs.Asked));
            Assert.Equal(new[] { "s - Sheet 3.pdf", "s.pdf", "Warnings.pdf" },
                Directory.GetFiles(deep).Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
        }

        // Hash names and bytes together, so extra, missing and renamed files also fail.
        private static string Digest(string folder)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            using var data = new MemoryStream();
            using var writer = new BinaryWriter(data);
            foreach (string path in Directory.GetFiles(folder).OrderBy(p => p, StringComparer.Ordinal))
            {
                writer.Write(Path.GetFileName(path));
                writer.Write(sha.ComputeHash(Bytes(path)));
            }
            return Convert.ToBase64String(sha.ComputeHash(data.ToArray()));
        }

        private static byte[] Bytes(string path)
        {
            if (path.EndsWith(".dwg", StringComparison.Ordinal))
            {
                // AC1032 compresses the header and checksums its pages. Re-encode with fixed times and IDs.
                var doc = DwgReader.Read(path, null);
                var header = doc.Header;
                var epoch = new DateTime(2000, 1, 1);
                doc.SummaryInfo.CreatedDate = doc.SummaryInfo.ModifiedDate = epoch;
                header.CreateDateTime = header.UpdateDateTime = epoch;
                header.UniversalCreateDateTime = header.UniversalUpdateDateTime = epoch;
                // ACadSharp 3.8.67 gives these two properties internal setters.
                foreach (string id in new[] { nameof(header.FingerPrintGuid), nameof(header.VersionGuid) })
                    header.GetType().GetProperty(id).SetValue(header, Guid.Empty.ToString());
                using var stream = new MemoryStream();
                DwgWriter.Write(stream, doc, null, null);
                return stream.ToArray();
            }
            byte[] bytes = File.ReadAllBytes(path);
            if (!path.EndsWith(".dxf", StringComparison.Ordinal)) return bytes;
            // Preserve every byte outside the four Julian dates, including non-ASCII text.
            var encoding = Encoding.GetEncoding(28591);
            return encoding.GetBytes(Regex.Replace(encoding.GetString(bytes),
                @"(\$TDU?(?:CREATE|UPDATE)\r?\n 40\r?\n)[0-9.]+", "$1<time>"));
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

        private sealed class Dialogs : IDialogs
        {
            public Func<string, string> Answer;
            public readonly List<string> Asked = new List<string>();
            public readonly List<(string, string)> Errors = new List<(string, string)>();

            public string SaveFile(string title, string fileName, string filter)
            {
                Asked.Add(fileName);
                return Answer(fileName);
            }

            public void Error(string title, string message) => Errors.Add((title, message));
            public void Inform(string title, string message) => throw new InvalidOperationException(message);
            public void Warn(string title, string message) => throw new InvalidOperationException(message);
            public void Success(string title, string message) => throw new InvalidOperationException(message);
            public bool Confirm(string title, string message, string confirmLabel) => throw new InvalidOperationException(message);
            public bool Confirm(string title, string message, string confirmLabel, ButtonEmphasis emphasis) => throw new InvalidOperationException(message);
        }
    }
}
