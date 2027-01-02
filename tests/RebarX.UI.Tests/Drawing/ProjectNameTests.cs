using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using Xunit;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>The same project lines on both sheets and in exported text.</summary>
    public class ProjectNameTests
    {
        internal const string Short = "MIXED-USE DEVELOPMENT, PHASE 2, FOUNDATIONS";
        internal const string Case = "RebarX case studies (#1513): a mixed-use development with a long name, phase 2, foundations package";
        internal const string Long = "Mixed-use development of two residential towers, a hotel, a shopping centre and an underground car park, phase 2, enabling works, shoring and deep foundations package, plots 14 to 22";
        /// <summary>A missing font leaves even an unbreakable name unchecked.</summary>
        [Fact]
        public void MissingFontDoesNotReportOverflow()
        {
            Assert.True(SheetBlockContent.ProjectNameFits(new string('W', 360), null));
        }

        /// <summary>Use four cuts so the pile has its own sections sheet.</summary>
        [Theory]
        [InlineData(Short, 2)]
        [InlineData(Case, 2)]
        [InlineData(Long, 3)]
        [InlineData(Long, 1, false)]
        [InlineData("\u0645\u0634\u0631\u0648\u0639 \u0627\u0644\u0623\u0633\u0627\u0633\u0627\u062a", 1)]
        public void Sheets(string name, int count, bool measure = true)
        {
            var type = RebarXSheet2Tests.Type(1200, 18000, new[] { new LongitudinalZoneRow(0, "P1", 0, 10000, 20, 25),
                new LongitudinalZoneRow(1, "P1", 10000, 18000, 10, 25) }, new[] { new SpiralZoneRow(0, "P1", 0, 3000, 12, 100),
                new SpiralZoneRow(1, "P1", 3000, 15000, 12, 150), new SpiralZoneRow(2, "P1", 15000, 18000, 12, 100) });
            var title = new TitleBlock("[Owner]", name, "[Client]", "AB", "CD", "EF", TitleBlock.DefaultStatus, "PRJ-RX", null);
            var notes = new[] { "DO NOT SCALE." };
            var font = SheetFont.Read(out _);
            Assert.NotNull(font);
            Func<string, double> width = measure ? SheetFont.Width(font) : null;
            var sheets = new[] {
                RebarXSheet2.Of(SheetSize.A1, type, title, notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 4, "v1", new List<string>().AddRange, width),
                RebarXSheet3.Of(SheetSize.A1, type, title, notes, Array.Empty<Party>(), Array.Empty<Revision>(), Array.Empty<Reference>(), null, 4, "v1", new List<string>().AddRange, width) };
            string[] expected = null;
            foreach (var sheet in sheets)
            {
                var lines = sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.project").Primitives.OfType<Label>().Select(l => l.Text).ToArray();
                Assert.Equal(count, lines.Length);
                if (!measure) Assert.Equal(5, sheet.Viewports[0].Scene.Layers.Single(l => l.Id == "block.project")
                    .Primitives.OfType<Label>().Single().Size, 9);
                Assert.Equal(name, string.Join(" ", lines));
                expected ??= lines;
                Assert.Equal(expected, lines);
                byte[] bytes = SheetPdf.Write(sheet, font);
                var pdf = CadSheetText.FromPdf(bytes);
                Assert.All(lines, line => Assert.Contains(string.Concat(VisualText.Of(line).Select(c => VisualText.LettersFor(c))), pdf));
            }
        }
    }
}
