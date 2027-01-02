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
    public sealed class PrepareTests : IDisposable, IModuleLog, IContentHasher
    {
        private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "excel-run-" + Guid.NewGuid().ToString("N"))).FullName;
        private readonly List<string> _logged = new List<string>();

        [Fact]
        public void The_sheets_and_pdfs_of_one_case_are_made_as_the_run_makes_them()
        {
            string from = Path.Combine(SourceTextGuard.RepoRoot(), "docs", "rebarx", "cases", "12-three-types", "12-three-types.xlsx");
            IProduct product = AddIn.ProductOf(this);
            using (var desk = new Desk(product, this, new ValidationScheduler(e => _logged.Add(e.ToString())), this, null, null, null))
                Prepare.OurSheets(desk, product, this, from, _folder);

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

        void IModuleLog.Info(string message) { }
        void IModuleLog.Warning(string message) => _logged.Add(message);
        void IModuleLog.Error(string message, Exception exception) => _logged.Add(message + " " + exception);

        string IContentHasher.Sha256Hex(string text)
        {
            using (SHA256 hash = SHA256.Create()) return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        public void Dispose() => Directory.Delete(_folder, recursive: true);
    }
}
