using System;
using System.IO;
using System.Linq;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    public class CadTextTests
    {
        [Theory]
        [InlineData("dwg")]
        [InlineData("dxf")]
        public void Spiral_and_ring_text_on_the_detail_edge_matches_the_PDF(string format)
        {
            // Case 01 at 1,350 mm (#1928). Check centred captions and the marks on the cut lines.
            var project = new PileProject(
                new PilePreferences(12000, 60, 48, 48, 100, cover: 100, projection: 40, embedment: 75, bottomCover: 100),
                new[] { new PileTypeRow(0, "P1", 1350, 100, 9000, 1) },
                new[] { new LongitudinalZoneRow(0, "P1", 0, 9000, 12, 25) },
                new[] { new SpiralZoneRow(0, "P1", 0, 9000, 12, 150) },
                new[] { new RingZoneRow(0, "P1", 0, 9000, 20, 2000) },
                new[] { new PileRow(0, "P-01", "P1", 1000, 2000, -2, -11.1, cap: "PC1") },
                new[] { new PileCapRow(0, "PC1", 1500) });
            var sheet = PileBottomTests.Sheet(PileSchedule.Build(project).Types.Single());
            var font = new TrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));
            string[] pdf = CadSheetText.FromPdf(SheetPdf.Write(sheet, font));
            Assert.Contains("A = 1150", pdf);
            Assert.Contains("A = 1075", pdf);
            Assert.Contains("SPIRAL · CAGE 01", pdf);
            Assert.Contains("RING · CAGE 01", pdf);
            foreach (string mark in new[] { "(02)", "(03)", "(04)" })
                Assert.Contains(pdf, text => text.StartsWith(mark, StringComparison.Ordinal) && text.Contains("L = "));

            using (var stream = new MemoryStream())
            {
                if (format == "dwg") SheetCad.WriteDwg(stream, sheet);
                else SheetCad.WriteDxf(stream, sheet);
                using (var input = new MemoryStream(stream.ToArray()))
                {
                    var document = format == "dwg" ? DwgReader.Read(input, null) : DxfReader.Read(input, null);
                    Assert.Equal(pdf, CadSheetText.FromCad(document));
                }
            }
        }
    }
}
