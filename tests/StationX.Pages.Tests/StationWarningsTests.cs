using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using mbi.platform.drawing.pdf;
using mbi.stationx.core;
using mbi.stationx.ui;
using Xunit;

namespace StationX.Pages.Tests
{
    public class StationWarningsTests
    {
        private static readonly byte[] Font = File.ReadAllBytes(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));

        private static ProjectRead Read(object[,] rows, string project = "West link") => ProjectReader.Read(new[] {
            new InputTable(StationXLayout.ProjectTable, new[] { "Setting", "Value" }, new object[,] {
                { "Table layout version", 1d }, { "Alignment start station", 1000d }, { "Alignment start E", 500000d },
                { "Alignment start N", 2500000d }, { "Alignment start azimuth", 0d }, { "Matching tolerance", .03d },
                { "Project name", project }, { "Alignment name", "Ramp B" }, { "Coordinate system", "Local grid" }
            }, false),
            new InputTable(StationXLayout.AlignmentTable,
                new[] { "No.", "Type", "Length", "Start radius", "End radius", "Turn" }, rows, false)
        });

        [Fact]
        public void No_warnings_means_no_extra_pdf()
        {
            var read = Read(new object[,] { { 1d, "Straight", 60d, null, null, null } });
            Assert.Null(StationWarnings.Pdf(read, Font));
        }

        [Fact]
        public void A_joint_warning_identifies_both_original_input_rows_and_matches_the_issues_text()
        {
            var read = Read(new object[,] {
                { 2d, "Clothoid", 50d, 300d, null, "Right" },
                { 1d, "Arc", 60d, 200d, null, "Right" }
            });
            var warning = Assert.Single(read.Issues, i => i.Severity == IssueSeverity.Warning);
            var text = PageText(StationWarnings.Pdf(read, Font));
            Assert.Contains(StationFindings.Title(warning, warning.Cells[0], null), text);
            foreach (string value in new[] { "West link", "Ramp B", "Local grid", "1+110.000", "H-04", "row 1", "row 2", "Page 1 of 1" })
                Assert.Contains(value, text);
        }

        [Fact]
        public void Every_warning_survives_pagination_and_a_long_unbroken_project_name()
        {
            var rows = new object[70, 6];
            for (int i = 0; i < 70; i++)
            {
                rows[i, 0] = i + 1d;
                rows[i, 1] = "Straight";
                rows[i, 2] = 15d;
                rows[i, 3] = 200d;
            }
            var pdf = StationWarnings.Pdf(Read(rows, new string('W', 1700) + " finalword"), Font);
            var text = PageText(pdf);
            Assert.Contains("finalword", text);
            Assert.Contains("Page 2 of", text);
            Assert.Equal(70, Regex.Matches(text, "H-02").Count);
            Assert.Contains("Element 70", text);
            Assert.Contains("row 70", text);
        }

        // Shared PdfFile embeds the original glyph numbers and one deflated operator stream per page.
        private static string PageText(byte[] pdf)
        {
            string file = Encoding.ASCII.GetString(pdf);
            Assert.StartsWith("%PDF-", file);
            var font = new TrueTypeFont(Font);
            var letters = Enumerable.Range(32, 95).Concat(new[] { 0xB7, 0x2013 }).ToDictionary(n => font.GlyphOf(n), n => (char)n);
            var text = new StringBuilder();
            foreach (Match stream in Regex.Matches(file, @"/Length (\d+) /Filter /FlateDecode >>\nstream\n"))
            {
                int length = int.Parse(stream.Groups[1].Value, CultureInfo.InvariantCulture);
                using (var bytes = new MemoryStream(pdf, stream.Index + stream.Length + 2, length - 6))
                using (var data = new DeflateStream(bytes, CompressionMode.Decompress))
                using (var reader = new StreamReader(data, Encoding.ASCII))
                    foreach (Match show in Regex.Matches(reader.ReadToEnd(), @"<([0-9A-F]+)> Tj"))
                    {
                        string hex = show.Groups[1].Value;
                        for (int i = 0; i < hex.Length; i += 4)
                            text.Append(letters[Convert.ToInt32(hex.Substring(i, 4), 16)]);
                        text.Append(' ');
                    }
            }
            return text.ToString();
        }
    }
}
