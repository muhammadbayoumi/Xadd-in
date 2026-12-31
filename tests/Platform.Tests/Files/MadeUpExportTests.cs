using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using mbi.cad;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.editing;
using mbi.platform.files;
using mbi.platform.hosting;
using mbi.platform.projects;
using mbi.project.file;
using UglyToad.PdfPig;
using Xunit;
using Target = System.Collections.Generic.KeyValuePair<string, System.Action<System.IO.Stream>>;

namespace Platform.Tests.Files
{
    /// <summary>A product made entirely from platform services.</summary>
    public class MadeUpExportTests
    {
        private sealed class Hash : IContentHasher
        {
            /// <summary>A fixed test fingerprint.</summary>
            public string Sha256Hex(string text) => new string('a', 64);
        }

        /// <summary>One folder holds a joined PDF, drawing and results.</summary>
        [Fact]
        public void Sample()
        {
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            string At(string name) => Path.Combine(folder, name);
            try
            {
                var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
                var size = SheetSize.A3;
                var scene = new Scene(new Point2(0, 0), new[] { SheetFrame.Build(size, SheetFrame.DefaultMarginMm) }, 1, "paper");
                var sheet = new Sheet(size, new[] { Viewport.PaperSpace("paper", scene, size) }, Cad.SamplePrint.Palette);
                var page = SheetPdf.PageOf(sheet, font);
                var stamp = new ResultStamp("Totals", DateTimeOffset.Now, "1.0", 1, "Sample", "Sample output");
                var table = new ResultTable("SampleRows", new[] { new ResultColumn("Count", ResultColumnKind.Number, "0") },
                    new[] { new[] { CellValue.FromNumber(1) } });
                var results = new ResultSheetSet(stamp, new[] { new ResultSheet("Totals", new[] { new ResultBlock("Summary", null, table) }) });
                IResultWorkbook writer = new ResultWorkbook();
                void Copy(Stream stream, byte[] bytes) => stream.Write(bytes, 0, bytes.Length);
                var files = new[]
                {
                    new Target(At("Sample.pdf"), s => Copy(s, PdfPages.Write(new[] { page, page }, font))),
                    new Target(At("Sample.dwg"), s => SheetCad.WriteDwg(s, sheet)),
                    new Target(At("Sample.xlsx"), s => Copy(s, writer.Write(new ProjectFileResults(results, new string('a', 64), new Hash()))))
                };
                FileSet.Write("Sample", files, FileSet.Replaced(files), CancellationToken.None);
                using var pdf = PdfDocument.Open(At("Sample.pdf"));
                Assert.Equal(2, pdf.NumberOfPages);
                Assert.NotEmpty(ACadSharp.IO.DwgReader.Read(At("Sample.dwg"), null).Entities);
                Assert.Equal("PK", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(At("Sample.xlsx")), 0, 2));
                Assert.DoesNotContain(AppDomain.CurrentDomain.GetAssemblies(), a => a.GetName().Name.StartsWith("mbi.rebarx", StringComparison.OrdinalIgnoreCase));
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
