using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.platform.validation;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The warnings page an export saves beside its sheets (#1839, the owner: «التحذير صفحة منفصل خارج اللوحة تماما»): the
    /// findings of <see cref="ProjectWarnings"/>, numbered, under their pile types, on as many A4 pages as they take. It is no
    /// sheet: it is written straight to the PDF, so no size of the sheets' text reaches it. Sizes and spaces are this class's own.
    /// </summary>
    internal static class WarningsPdf
    {
        // ISO 216 A4, upright, in millimetres.
        internal const double Width = 210, Height = 297;
        private const double Margin = 18, Right = Width - Margin, Bottom = Margin + 8;
        // Where a finding's level and its words begin.
        private const double LevelAt = Margin + 9, WordsAt = LevelAt + 20;
        private const double TitleSize = 7, HeadSize = 4.4, TextSize = 3.5, SmallSize = 3;
        private const double Black = 0, Gray = 0.35, Band = 0.92, Rule = 0.75;
        private const double Leading = 1.4;

        /// <summary>The page's title, and what ends its file's name.</summary>
        internal const string Title = "Warnings";

        /// <summary>The PDF's bytes; the same warnings give the same bytes.</summary>
        /// <param name="warnings">The warnings, not empty.</param>
        /// <param name="project">The project's name, or the workbook's; null for none.</param>
        /// <param name="placeOf">Where a finding is, as the Issues tab says it; an empty or null answer is left out.</param>
        /// <param name="font">The font, Segoe UI.</param>
        internal static byte[] Write(ProjectWarnings warnings, string project, Func<Finding, string> placeOf, TrueTypeFont font)
        {
            if (warnings == null) throw new ArgumentNullException(nameof(warnings));
            if (placeOf == null) throw new ArgumentNullException(nameof(placeOf));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (warnings.IsEmpty) throw new ArgumentException("There is nothing to warn of, so there is no page.", nameof(warnings));

            var pages = new Pages(font);
            pages.Next();
            pages.Put(Margin, TitleSize, Black, Title);
            if (!string.IsNullOrWhiteSpace(project)) pages.Wrapped(Margin, HeadSize, Black, project);
            pages.Wrapped(Margin, TextSize, Gray, warnings.Count + ". From RebarX's checks of the project's tables; not marked on the sheets or in the CAD files.");

            int number = 0;
            foreach (TypeWarnings type in warnings.Types)
            {
                string head = type.Mark == null ? "Project" : "Pile type " + OneLine(type.Mark);
                Finding first = type.Findings.FirstOrDefault();
                // Why a type has no sheet stands under its head, before its findings.
                List<Line> why = Worded(pages, type.NoSheet);
                pages.Need(HeadHeight + pages.HeightOf(why) + (first == null ? 0 : pages.HeightOf(Lines(pages, first, placeOf))));
                Head(pages, head, type.State);
                foreach (Line line in why) pages.Put(Margin + 2, line.Size, line.Gray, line.Text);
                if (why.Count > 0) pages.Divide();
                foreach (Finding finding in type.Findings)
                {
                    List<Line> lines = Lines(pages, finding, placeOf);
                    if (pages.Need(pages.HeightOf(lines))) Head(pages, head + ", continued", type.State);
                    number++;
                    // On the first line's baseline: its number and its level.
                    pages.Beside(Margin + 2, TextSize, Gray, number.ToString(CultureInfo.InvariantCulture));
                    pages.Beside(LevelAt, TextSize, Black, finding.Severity.ToString());
                    foreach (Line line in lines)
                    {
                        // A finding taller than a page runs on to the next.
                        if (pages.Need(line.Size * Leading)) Head(pages, head + ", continued", type.State);
                        pages.Put(WordsAt, line.Size, line.Gray, line.Text);
                    }
                    pages.Divide();
                }
            }
            return pages.ToBytes(project);
        }

        private const double HeadHeight = 15;

        // A cell's text on one line: a mark may hold a line feed, which the PDF's text refuses.
        internal static string OneLine(string text) => string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        // Half of a surrogate pair, as LEFT can leave in a cell, as the replacement character: the font's subset refuses it.
        internal static string Whole(string text)
        {
            var whole = new StringBuilder(text);
            for (int i = 0; i < whole.Length; i++)
            {
                if (char.IsHighSurrogate(whole[i]) && i + 1 < whole.Length && char.IsLowSurrogate(whole[i + 1])) i++;
                else if (char.IsSurrogate(whole[i])) whole[i] = (char)0xFFFD;
            }
            return whole.ToString();
        }

        private static void Head(Pages pages, string head, string state)
        {
            pages.Space(5);
            double stateWidth = string.IsNullOrEmpty(state) ? 0 : pages.WidthOf(state, TextSize);
            pages.BandBehind(7.5);
            if (stateWidth > 0) pages.Beside(Right - 2 - stateWidth, HeadSize, Black, state, TextSize);
            pages.Put(Margin + 2, HeadSize, Black, pages.Cut(head, HeadSize, Right - Margin - 8 - stateWidth));
            pages.Space(3);
        }

        private static List<Line> Worded(Pages pages, string text) =>
            text == null ? new List<Line>() : pages.Wrap(text, TextSize, Right - Margin - 2).Select(l => new Line(l, TextSize, Black)).ToList();

        // A finding's words as the Issues tab gives them: its title, its detail, then where it is.
        private static List<Line> Lines(Pages pages, Finding finding, Func<Finding, string> placeOf)
        {
            var lines = new List<Line>();
            Action<string, double, double> add = (text, size, gray) =>
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                lines.AddRange(pages.Wrap(text, size, Right - WordsAt).Select(l => new Line(l, size, gray)));
            };
            add(finding.Title, TextSize, Black);
            add(finding.Detail, TextSize, Black);
            add(placeOf(finding), SmallSize, Gray);
            return lines;
        }

        private struct Line
        {
            internal Line(string text, double size, double gray)
            {
                Text = text;
                Size = size;
                Gray = gray;
            }

            internal string Text { get; }
            internal double Size { get; }
            internal double Gray { get; }
        }

        // The pages as they fill, from the top down. What is drawn is kept until ToBytes, as the font's subset is made of
        // every page's text.
        private sealed class Pages
        {
            private readonly TrueTypeFont _font;
            private readonly List<List<Action<PdfContent>>> _pages = new List<List<Action<PdfContent>>>();
            private readonly StringBuilder _text = new StringBuilder();
            // The top of the next line.
            private double _y;

            internal Pages(TrueTypeFont font)
            {
                _font = font;
            }

            internal void Next()
            {
                _pages.Add(new List<Action<PdfContent>>());
                _y = Height - Margin;
            }

            // Starts a page where the height does not fit this one; true where it did. A page just begun takes what it can.
            internal bool Need(double height)
            {
                if (_y - height >= Bottom || _y > Height - Margin - 20) return false;
                Next();
                return true;
            }

            internal double HeightOf(IEnumerable<Line> lines) => lines.Sum(l => l.Size * Leading) + 4;

            internal void Space(double mm) => _y -= mm;

            internal void Put(double x, double size, double gray, string text)
            {
                Beside(x, size, gray, text);
                _y -= size * Leading;
            }

            internal void Wrapped(double x, double size, double gray, string text)
            {
                foreach (string line in Wrap(text, size, Right - x)) Put(x, size, gray, line);
            }

            // Text on the baseline a line of the size has here, without moving down; drawn at its own size where one is given.
            internal void Beside(double x, double size, double gray, string text, double? drawn = null)
                => Show(_pages[_pages.Count - 1], x, _y - size, drawn ?? size, gray, text);

            internal void BandBehind(double height)
            {
                double bottom = _y - height + 0.9;
                _pages[_pages.Count - 1].Add(c => c.FillGray(Band).Rectangle(Margin, bottom, Right - Margin, height).Fill());
            }

            internal void Divide()
            {
                double y = _y - 1;
                _pages[_pages.Count - 1].Add(c => c.StrokeGray(Rule).LineWidth(RebarXPrint.WarningRuleMm).MoveTo(Margin, y).LineTo(Right, y).Stroke());
                _y -= 4;
            }

            private void Show(List<Action<PdfContent>> page, double x, double y, double size, double gray, string text)
            {
                string shown = VisualText.Of(Whole(text));
                _text.Append(shown);
                page.Add(c => c.FillGray(gray).ShowText(x, y, size, 0, shown));
            }

            internal double WidthOf(string text, double size)
            {
                double units = 0;
                string shown = VisualText.Of(text);
                for (int i = 0; i < shown.Length; i++)
                {
                    int point = shown[i];
                    if (char.IsHighSurrogate(shown[i]) && i + 1 < shown.Length && char.IsLowSurrogate(shown[i + 1])) point = char.ConvertToUtf32(shown[i], shown[++i]);
                    units += _font.Advance(_font.GlyphOf(point));
                }
                return units / _font.UnitsPerEm * size;
            }

            internal string Cut(string text, double size, double width)
            {
                if (WidthOf(text, size) <= width) return text;
                while (text.Length > 1 && WidthOf(text + "…", size) > width) text = Shorter(text);
                return text + "…";
            }

            // One character less, never half of a surrogate pair.
            private static string Shorter(string text) =>
                text.Substring(0, text.Length - (text.Length > 2 && char.IsLowSurrogate(text[text.Length - 1]) ? 2 : 1));

            internal IEnumerable<string> Wrap(string text, double size, double width)
            {
                string line = "";
                // Null splits at every white space, a cell's line feeds with it.
                foreach (string typed in text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    string word = typed;
                    string longer = line.Length == 0 ? word : line + " " + word;
                    if (WidthOf(longer, size) <= width)
                    {
                        line = longer;
                        continue;
                    }
                    if (line.Length > 0) yield return line;
                    // A word wider than the line is broken where it fills it.
                    while (WidthOf(word, size) > width)
                    {
                        string part = word;
                        while (part.Length > 1 && WidthOf(part, size) > width) part = Shorter(part);
                        yield return part;
                        word = word.Substring(part.Length);
                    }
                    line = word;
                }
                if (line.Length > 0) yield return line;
            }

            internal byte[] ToBytes(string project)
            {
                for (int i = 0; i < _pages.Count; i++)
                {
                    string of = string.Format(CultureInfo.InvariantCulture, "Page {0} of {1}", i + 1, _pages.Count);
                    double width = WidthOf(of, SmallSize);
                    Show(_pages[i], Right - width, Margin, SmallSize, Gray, of);
                    string name = string.IsNullOrWhiteSpace(project) ? Title : Title + " · " + OneLine(project);
                    Show(_pages[i], Margin, Margin, SmallSize, Gray, Cut(name, SmallSize, Right - Margin - width - 6));
                }
                FontSubset subset = FontSubset.Of(_font, _text.ToString());
                var file = new PdfFile(_font, subset, SheetPdf.FontName);
                foreach (List<Action<PdfContent>> page in _pages)
                {
                    var content = new PdfContent(subset);
                    foreach (Action<PdfContent> draw in page) draw(content);
                    file.AddPage(Width, Height, content);
                }
                return file.ToBytes();
            }
        }
    }
}
