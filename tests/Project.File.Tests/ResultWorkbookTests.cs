using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using Xunit;

namespace Project.File.Tests
{
    public class ResultWorkbookTests
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string Input = "PrivateSourceValue2970";
        private static readonly ProjectFormat Format = new ProjectFormat("Sample", 1, new[]
        {
            new TableSchema("source", "SourceRows", new string[0], new[] { new ColumnSpec("SourceCode", ColumnType.Text, required: true) },
                new TableSheetLayout("SourceSheet", "Source title"))
        });

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text) => new string('b', 64);
        }

        private static ResultSheet Schedule(string name)
        {
            var table = new ResultTable(name + "_Rows", new[] { new ResultColumn("Mass", ResultColumnKind.Number, "0.00") },
                new[] { new[] { CellValue.FromNumber(4.25) } });
            return new ResultSheet(name, new[] { new ResultBlock(name, null, table) });
        }

        private static PrintedSheet Form(string name) => new PrintedSheet(name, "Arial", new[] { 20.0 }, new[] { 8.0 },
            new[] { new PrintedCell(new SheetRange(1, 1, 1, 1), CellValue.FromText(name), 10) }, new[] { 1 }, 5);

        private static ProjectFileResults Results(bool schedules = true, params string[] forms)
        {
            var stamp = new ResultStamp("Sample results", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), "1.0", 1, "Sample.xlsx", "Sample output");
            var sheets = schedules ? new[] { Schedule("Totals"), Schedule("Details") } : Array.Empty<ResultSheet>();
            return new ProjectFileResults(new ResultSheetSet(stamp, sheets, forms.Select(Form).ToArray()), new string('a', 64), new Hasher());
        }

        private static byte[] Project(ProjectFileResults results)
        {
            var table = new TableContent("source", "SourceRows", 4, new[] { "SourceCode" }, new[] { new[] { CellValue.FromText(Input) } });
            return ProjectFileWriter.Write(Format, new ProjectFileContent(new[] { table }, results, "PrivateQuestion2970"));
        }

        private static byte[] Export(ProjectFileResults results)
        {
            IResultWorkbook writer = new ResultWorkbook();
            return writer.Write(results);
        }

        private static XElement Part(ZipArchive zip, string name)
        {
            using var stream = zip.GetEntry(name).Open();
            return XElement.Load(stream);
        }

        private static string[] Names(byte[] file)
        {
            using var zip = new ZipArchive(new MemoryStream(file));
            return Part(zip, Book.Workbook).Descendants(Main + "sheet").Select(s => (string)s.Attribute("name")).ToArray();
        }

        [Fact]
        public void ResultsThenFormsInRequestOrder() =>
            Assert.Equal(new[] { "Totals", "Details", "PageB", "PageA" }, Names(Export(Results(true, "PageB", "PageA"))));

        [Fact]
        public void FormsAlone() => Assert.Equal(new[] { "PageA" }, Names(Export(Results(false, "PageA"))));

        [Fact]
        public void ResultsAlone() => Assert.Equal(new[] { "Totals", "Details" }, Names(Export(Results())));

        [Fact]
        public void NeitherIsRefused() => Assert.Throws<ArgumentException>(() => Export(Results(false)));

        [Fact]
        public void DuplicateFormsAreRefused() => Assert.Throws<ArgumentException>(() => Export(Results(true, "PageA", "pagea")));

        [Fact]
        public void NoInputsOrProjectMarksInAnyPart()
        {
            var results = Results(true, "PageA");
            using var zip = new ZipArchive(new MemoryStream(Export(results)));
            foreach (var entry in zip.Entries)
            {
                using var reader = new StreamReader(entry.Open());
                string part = entry.FullName + "\n" + reader.ReadToEnd();
                foreach (var token in new[] { Input, "SourceRows", "SourceSheet", "SourceCode", "PrivateQuestion2970",
                    ProjectFileMarks.Version(Format), ProjectFileMarks.Questions(Format) })
                    Assert.DoesNotContain(token, part, StringComparison.OrdinalIgnoreCase);
            }
            Assert.Empty(Part(zip, Book.Custom).Elements());
            var workbook = Part(zip, Book.Workbook);
            Assert.All(workbook.Descendants(Main + "sheet"), sheet => Assert.Null(sheet.Attribute("state")));
            Assert.Equal(new[] { "mbi.PrintedSheet", "_xlnm.Print_Area" },
                workbook.Descendants(Main + "definedName").Select(name => (string)name.Attribute("name")));
            Assert.Equal(new[] { "Totals_Rows", "Details_Rows" }, zip.Entries.Where(e => e.FullName.StartsWith("xl/tables/"))
                .Select(e => (string)Part(zip, e.FullName).Attribute("name")));
        }

        [Fact]
        public void SameCellsAsInTheProject()
        {
            var results = Results(true, "PageB", "PageA");
            using var project = new ZipArchive(new MemoryStream(Project(results)));
            using var export = new ZipArchive(new MemoryStream(Export(results)));
            for (int n = 1; n <= 4; n++)
                Assert.Equal(Cells(project, n + 1), Cells(export, n));
        }

        private static string[] Cells(ZipArchive zip, int index)
        {
            var sheet = Part(zip, $"xl/worksheets/sheet{index}.xml");
            // Style indices are local to each workbook.
            sheet.Descendants(Main + "c").Attributes("s").Remove();
            return sheet.Descendants(Main + "c").Select(c => c.ToString()).ToArray();
        }

        [Fact]
        public void OpenAsProjectFindsNoTables()
        {
            var read = ProjectFileReader.Read(new MemoryStream(Export(Results(true, "PageA"))), Format);
            Assert.Equal((FileOutcome.NoTables, "This workbook holds no Sample project."), (read.Outcome, read.Reason));
        }
    }
}
