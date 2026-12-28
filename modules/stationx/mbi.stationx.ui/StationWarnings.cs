using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.stationx.core;

namespace mbi.stationx.ui
{
    /// <summary>A separate A4 warning list for the same read as the exported alignment plan.</summary>
    public static class StationWarnings
    {
        /// <summary>Returns a PDF of every domain warning, or null if there are none.</summary>
        public static byte[] Pdf(ProjectRead read, byte[] font)
        {
            if (read == null) throw new ArgumentNullException(nameof(read));
            var warnings = read.Issues.Where(i => i.Severity == IssueSeverity.Warning).ToArray();
            if (warnings.Length == 0) return null;
            if (font == null) throw new ArgumentNullException(nameof(font));

            var report = new Report(new TrueTypeFont(font), warnings.Length);
            report.Reference("Project", read.ProjectName);
            report.Reference("Alignment", read.AlignmentName);
            report.Reference("Coordinate system", read.CoordinateSystem);
            if (read.Alignment != null)
                report.Reference("Station range", StationDisplay.FormatStation(read.Alignment.StartStation)
                    + "  –  " + StationDisplay.FormatStation(read.Alignment.EndStation));
            for (int i = 0; i < warnings.Length; i++)
            {
                var warning = warnings[i];
                warning.Data.TryGetValue("setting", out string setting);
                string message = StationFindings.Title(warning, warning.Cells.FirstOrDefault(), setting);
                report.Entry((i + 1).ToString(CultureInfo.InvariantCulture) + ".  " + warning.RuleId, message, Where(warning));
            }
            return report.Bytes();
        }

        // A joint can involve two elements, in a different order in the file. Keep both source rows.
        private static string Where(Issue issue) => string.Join("   /   ",
            issue.Cells.Where(c => c.Table != null).GroupBy(c => (c.Table, c.Row)).Select(group =>
            {
                string row = group.Key.Row < 0 ? "" : " · row " + (group.Key.Row + 1).ToString(CultureInfo.InvariantCulture);
                string fields = string.Join(", ", group.Select(c => c.Column).Where(c => c != null).Distinct());
                return group.Key.Table + row + (fields.Length == 0 ? "" : " · " + fields);
            }));

        private sealed class Report
        {
            private const double Left = 18, Right = 192, Top = 246, Bottom = 29;
            private readonly TrueTypeFont _font;
            private readonly List<List<Action<PdfContent>>> _pages = new List<List<Action<PdfContent>>>();
            private readonly StringBuilder _glyphs = new StringBuilder();
            private readonly string _count;
            private double _y;
            private List<Action<PdfContent>> Page => _pages[_pages.Count - 1];

            internal Report(TrueTypeFont font, int count)
            {
                _font = font;
                _count = count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " warning" : " warnings");
                Next();
            }

            private void Next()
            {
                _pages.Add(new List<Action<PdfContent>>());
                Write(Page, Left, 276, 4, "StationX   /   Horizontal alignment", .3);
                Write(Page, Left, 262, 8, "Warnings");
                Write(Page, Right - Width(_count, 4), 262, 4, _count);
                Write(Page, Left, 254, 3.4, "Row numbers start at the first data row of each input table.", .35);
                _y = Top;
            }

            internal void Reference(string heading, string value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                if (_y < Bottom) Next();
                Write(Page, Left, _y, 3.5, heading, .35);
                foreach (string line in Wrap(value, 4, Right - 58)) Line(58, 4, line);
                _y -= 1;
            }

            internal void Entry(string number, string message, string source)
            {
                var text = Wrap(message, 4, Right - 49).ToArray();
                var place = Wrap(source, 3.5, Right - 49).ToArray();
                // Keep the entry together where it fits on a page. Taller entries continue line by line.
                if (_y < Top && _y - 6 * (text.Length + place.Length) < Bottom) Next();
                double rule = _y + 1;
                Page.Add(c => c.StrokeGray(.72).LineWidth(.18).MoveTo(Left, rule).LineTo(Right, rule).Stroke());
                _y -= 5;
                Write(Page, Left, _y, 3.5, number, .3);
                foreach (string line in text) Line(49, 4, line);
                foreach (string line in place) Line(49, 3.5, line, .35);
                _y -= 2;
            }

            private void Line(double x, double size, string text, double grey = 0)
            {
                if (_y < Bottom) Next();
                Write(Page, x, _y, size, text, grey);
                _y -= 6;
            }

            private void Write(List<Action<PdfContent>> page, double x, double y, double size, string text, double grey = 0)
            {
                string shown = VisualText.Of(text);
                _glyphs.Append(shown);
                page.Add(c => c.FillGray(grey).ShowText(x, y, size, 0, shown));
            }

            private double Width(string text, double size)
            {
                string shown = VisualText.Of(text);
                double advance = 0;
                for (int i = 0; i < shown.Length; i++)
                {
                    int point = char.IsSurrogatePair(shown, i) ? char.ConvertToUtf32(shown, i++) : shown[i];
                    advance += Math.Round(1000d * _font.Advance(_font.GlyphOf(point)) / _font.UnitsPerEm, MidpointRounding.AwayFromZero);
                }
                return advance * size / 1000;
            }

            // Wrap long, unbroken workbook values too. Repair an unpaired surrogate before shaping the text.
            private IEnumerable<string> Wrap(string value, double size, double width)
            {
                string text = Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(value));
                string line = "";
                foreach (string word in text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    string next = line.Length == 0 ? word : line + " " + word;
                    if (Width(next, size) <= width) { line = next; continue; }
                    if (line.Length > 0) yield return line;
                    line = "";
                    for (int i = 0; i < word.Length;)
                    {
                        int n = char.IsSurrogatePair(word, i) ? 2 : 1;
                        string letter = word.Substring(i, n);
                        if (line.Length > 0 && Width(line + letter, size) > width)
                        {
                            yield return line;
                            line = "";
                        }
                        line += letter;
                        i += n;
                    }
                }
                if (line.Length > 0) yield return line;
            }

            internal byte[] Bytes()
            {
                for (int i = 0; i < _pages.Count; i++)
                {
                    string page = string.Format(CultureInfo.InvariantCulture, "Page {0} of {1}", i + 1, _pages.Count);
                    Write(_pages[i], Left, 17, 3.5, "StationX   /   Warnings", .35);
                    Write(_pages[i], Right - Width(page, 3.5), 17, 3.5, page, .35);
                }
                var subset = FontSubset.Of(_font, _glyphs.ToString());
                var file = new PdfFile(_font, subset, SheetPdf.FontName);
                foreach (var page in _pages)
                {
                    var content = new PdfContent(subset);
                    foreach (var draw in page) draw(content);
                    file.AddPage(210, 297, content);
                }
                return file.ToBytes();
            }
        }
    }
}
