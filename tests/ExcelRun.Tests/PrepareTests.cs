using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbi.excelrun;
using mbi.platform;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbiXaddin.PlatformBridge;
using Sync.Tests;
using Xunit;

namespace ExcelRun.Tests
{
    /// <summary>
    /// The program's own way to the sheets and PDFs of one case (#3052). It reaches RebarX's writers by name, so a member that is renamed, or that asks for one thing
    /// more, is seen here and not at a run in Excel.
    /// </summary>
    public sealed class PrepareTests : IDisposable
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "excel-run-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly List<string> _logged = new List<string>();

        [Fact]
        public void The_sheets_and_pdfs_of_one_case_are_made_as_the_run_makes_them()
        {
            // The tests' own copy of the case: CI runs no test for a change of docs/ alone.
            string from = Path.Combine(SourceTextGuard.RepoRoot(), "tests", "Project.File.Tests", "Cases", "12-three-types.xlsx");
            var log = new Log(_logged);
            IProduct product = AddIn.ProductOf(log);
            using (var desk = new Desk(product, new Hasher(), new ValidationScheduler(e => _logged.Add(e.ToString())), log, null, null, null))
                Prepare.OurSheets(desk, product, log, from, _folder);

            Assert.Empty(_logged);
            foreach (string name in new[] { Prepare.OurSheet, Prepare.LongSheet })
            {
                string workbook = Path.Combine(_folder, name);
                Dictionary<string, List<int>> breaks = Prepare.BreaksOf(workbook);
                Assert.Equal(3, breaks.Count);
                // A page more in the PDF for each break in the printed sheet: the two are of the same schedule.
                Assert.All(breaks, form => Assert.Equal(form.Value.Count + 1, Prepare.PagesOf(Prepare.PdfOf(workbook, form.Key))));
            }
            // Step 5 needs one schedule that runs on to a second page.
            Assert.Contains(Prepare.BreaksOf(Path.Combine(_folder, Prepare.LongSheet)), form => form.Value.Any());
        }

        public void Dispose()
        {
            // A save that ran out of its time may still hold its file. What failed is told, not this.
            try { Directory.Delete(_folder, recursive: true); }
            catch (IOException) { }
        }

        // Each by itself, as in the add-in: one object of both kinds would fit a place that the add-in's own does not.
        private sealed class Log : IModuleLog
        {
            private readonly List<string> _lines;
            internal Log(List<string> lines) => _lines = lines;
            public void Info(string message) { }
            public void Warning(string message) => _lines.Add(message);
            public void Error(string message, Exception exception) => _lines.Add(message + " " + exception);
        }

        private sealed class Hasher : IContentHasher
        {
            public string Sha256Hex(string text)
            {
                using (SHA256 hash = SHA256.Create()) return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }
    }
}
