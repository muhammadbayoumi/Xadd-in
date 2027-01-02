using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using mbi.rebarx.core;
using mbi.rebarx.ui.results;

namespace mbi.rebarx.ui.drawing
{
    /// <summary>
    /// The bar schedule of a pile type on upright A4, BS 8666:2020's Figure 1 as the owner approved it (#1649, #2634): one
    /// <see cref="BarScheduleForm"/> a page, 210 x 297 mm. As <see cref="WarningsPdf"/> is, it is written straight to the PDF, so no
    /// size of the sheets' text reaches it: its sizes and places are this class's own. A text wider than its room is drawn smaller,
    /// just enough to fit; it is never cut and never left out.
    /// </summary>
    public static class BarSchedulePdf
    {
        /// <summary>
        /// The PDF of the type's schedule: a page of 210 x 297 mm for each of its forms. The same input gives the same bytes.
        /// </summary>
        /// <param name="type">The pile type's schedule.</param>
        /// <param name="preferences">The settings the schedule was built with (<see cref="PileSchedule.Preferences"/>).</param>
        /// <param name="title">The project's title block.</param>
        /// <param name="revisions">The type's revisions, the newest last.</param>
        /// <param name="font">The font, Segoe UI.</param>
        /// <param name="issues">The issues kept, which give each line its Rev (#1652); null for none.</param>
        /// <returns>The PDF's bytes; null where the type has no bar, as it has no page.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <param name="number">Project sheet of the bar schedule.</param>
        /// <param name="size">The project drawing paper.</param>
        public static byte[] Write(SheetSize size, PileTypeSchedule type, PilePreferences preferences, TitleBlock title,
                                   IReadOnlyList<Revision> revisions, TrueTypeFont font, ScheduleIssues issues = null, int? number = null)
        {
            var pages = PagesOf(size, type, preferences, title, revisions, font, issues,
                number ?? (type == null || type.Bars.Count == 0 ? (int?)null : ProjectSheets.ScheduleOf(size, type)));
            return pages.Count == 0 ? null : PdfPages.Write(pages, font);
        }

        internal static IReadOnlyList<PdfPage> PagesOf(SheetSize size, PileTypeSchedule type, PilePreferences preferences,
            TitleBlock title, IReadOnlyList<Revision> revisions, TrueTypeFont font, ScheduleIssues issues, int? number,
            System.Threading.CancellationToken stop = default)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (preferences == null) throw new ArgumentNullException(nameof(preferences));
            if (title == null) throw new ArgumentNullException(nameof(title));
            if (revisions == null) throw new ArgumentNullException(nameof(revisions));
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (type.Bars.Count == 0) return Array.Empty<PdfPage>();
            IReadOnlyList<BarScheduleForm> forms =
                BarScheduleForm.Of(type, preferences, title, revisions, number, issues);
            return forms.Select(form => new Pages(font).Page(form, stop)).ToArray();
        }

        // Capitals in millimetres: ISO 3098's least size, the one the sheets take (#1469), and the firm's name's own.
        private const double Cap = 1.8, FirmCap = 2.5, Em = Cap / Label.CapHeightPerEm;
        private const double Black = 0, Gray = 0.55;

        // Places in millimetres from the page's upper left corner, y down to the text's baseline.
        private const double Frame = 5, Floor = 292;
        private const double Band = 40, Head = 47.5, HeadPitch = 3.6;
        private const double FirstRow = 55, LastRow = 265, Row = 10;
        private const double FirmY = 12, FirmRoom = 143;
        private const double Left = 7, LeftRoom = 74, Right = 83, RightRoom = 67, FieldY = 20, FieldPitch = 5;
        private const double BoxX = 174, BoxTop = 10.6, BoxWidth = 28, BoxHeight = 4.4, BoxBase = 14;
        private const double BoxPitch = 5, Boxes = 5;
        private const double LabelEnd = 172, LabelRoom = LabelEnd - Right - RightRoom, Value = BoxX + 1, ValueRoom = 26;
        private const double TotalY = 270, TotalEnd = 183;
        private const double NoteY = 273, NotePitch = 5, NoteRoom = 116;
        private const double LegendX = 127, LegendY = 274, LegendPitch = 4.5;
        private const char LineFeed = (char)10;
        // A text starts at its x, is centred on it, or ends at it: the share of its width that stands to the left of x.
        private const double Starts = 0, Centred = 0.5, Ends = 1;

        // The frame's right edge, where the columns end.
        private static readonly double Edge = Frame + BarScheduleForm.Columns.Sum(c => c.WidthMm);

        // Where a column starts, and how wide it is.
        private static double Start(int column) => Frame + BarScheduleForm.Columns.Take(column).Sum(c => c.WidthMm);
        private static double Width(int column) => BarScheduleForm.Columns[column].WidthMm;

        // A text as it is drawn: one line, each half of a surrogate pair made whole, in display order.
        private static string Clean(string text) => VisualText.Of(WarningsPdf.Whole(WarningsPdf.OneLine(text)));

        // A line from (x1, y1) to (x2, y2), in millimetres from the page's upper left corner, as the PDF writes it: y goes up.
        private static (double X1, double Y1, double X2, double Y2) Line(double x1, double y1, double x2, double y2)
            => (x1, WarningsPdf.Height - y1, x2, WarningsPdf.Height - y2);

        private static PdfContent Trace(PdfContent content, List<(double X1, double Y1, double X2, double Y2)> lines)
        {
            foreach (var line in lines) content.MoveTo(line.X1, line.Y1).LineTo(line.X2, line.Y2);
            return content.Stroke();
        }

        // Record each form's letters before the shared font subset is made.
        private sealed class Pages
        {
            private readonly Func<string, double> _width;
            private readonly StringBuilder _text = new StringBuilder();

            internal Pages(TrueTypeFont font)
            {
                _width = SheetFont.Width(font);
            }

            internal PdfPage Page(BarScheduleForm form, System.Threading.CancellationToken stop)
            {
                stop.ThrowIfCancellationRequested();
                var page = new List<Action<PdfContent>>();
                Rules(page);
                Header(page, form);
                Table(page, form);
                Foot(page, form);
                return new PdfPage(WarningsPdf.Width, WarningsPdf.Height, _text.ToString(), subset =>
                {
                    stop.ThrowIfCancellationRequested();
                    var content = new PdfContent(subset);
                    foreach (Action<PdfContent> draw in page) draw(content);
                    return content;
                });
            }

            // The frame and the three thick lines, 0.5 mm black; the grid, 0.25 mm gray, with all 21 rows ruled where the page has
            // fewer bars; and the five boxes, 0.25 mm black. The frame is four lines, so the only rectangles are the boxes.
            private void Rules(List<Action<PdfContent>> page)
            {
                var thick = new List<(double X1, double Y1, double X2, double Y2)>
                {
                    Line(Frame, Frame, Edge, Frame), Line(Frame, Floor, Edge, Floor), Line(Frame, Frame, Frame, Floor),
                    Line(Edge, Frame, Edge, Floor), Line(Frame, Band, Edge, Band), Line(Frame, FirstRow, Edge, FirstRow),
                    Line(Frame, LastRow, Edge, LastRow)
                };
                page.Add(c => Trace(c.StrokeGray(Black).LineWidth(RebarXPrint.BorderMm), thick));
                var grid = new List<(double X1, double Y1, double X2, double Y2)>();
                for (int i = 1; i < BarScheduleForm.Columns.Count; i++) grid.Add(Line(Start(i), Band, Start(i), LastRow));
                for (double y = FirstRow + Row; y < LastRow; y += Row) grid.Add(Line(Frame, y, Edge, y));
                page.Add(c => Trace(c.StrokeGray(Gray).LineWidth(RebarXPrint.RuleMm), grid));
                // Each box's lower left corner, in the PDF's y: its top is 10.6 mm down the page, the next 5 mm lower.
                page.Add(c =>
                {
                    PdfContent boxes = c.StrokeGray(Black).LineWidth(RebarXPrint.RuleMm);
                    for (int i = 0; i < Boxes; i++)
                        boxes.Rectangle(BoxX, WarningsPdf.Height - BoxTop - BoxHeight - BoxPitch * i, BoxWidth, BoxHeight);
                    boxes.Stroke();
                    boxes.FillGray(Black);
                });
            }

            // The firm's name; the project's name; the fields, four lines of two blocks from y 20, x 7 in 74 mm and x 83 in 67 mm;
            // and at the right the five boxes, each with its label ending at x 172 and its value starting at x 175 in 26 mm.
            private void Header(List<Action<PdfContent>> page, BarScheduleForm form)
            {
                Put(page, Left, FirmY, FirmRoom, form.Detailer, Starts, FirmCap);
                Project(page, form.Project);
                string[] left = { "MEMBER: " + form.Member, "LEVEL: " + form.Level, "POUR NO: " + form.PourNumber };
                string[] right = { "JOB NO: " + form.JobNumber, "DATE PREPARED: " + form.DatePrepared,
                                   "DATE REVISED: " + form.RevisionDate, "PREPARED BY: " + form.DrawnBy };
                string[] labels = { "DRAWING NO:", "SHEET NO:", "REVISION:", "CHECKED BY:", "STATUS:" };
                string[] values = { form.Reference, form.Page, form.RevisionMark, form.CheckedBy, form.Status };
                for (int i = 0; i < left.Length; i++) Put(page, Left, FieldY + FieldPitch * (i + 1), LeftRoom, left[i], Starts);
                for (int i = 0; i < right.Length; i++) Put(page, Right, FieldY + FieldPitch * i, RightRoom, right[i], Starts);
                for (int i = 0; i < labels.Length; i++)
                {
                    double y = BoxBase + BoxPitch * i;
                    Put(page, LabelEnd, y, LabelRoom, labels[i], Ends);
                    Put(page, Value, y, ValueRoom, values[i], Starts);
                }
            }

            // The project's name: on up to two lines where they fit, the last on its line and the other a pitch above it; where they
            // do not fit, on one line like any other text, smaller where it must be.
            private void Project(List<Action<PdfContent>> page, string project)
            {
                string text = Clean("PROJECT: " + project);
                if (text.Length == 0) return;
                var fit = NameFit.Of(text, LeftRoom, 5, Em, 0.1, 2, 1.22, _width);
                if (!fit.Fits)
                {
                    Show(page, Left, FieldY, text, Size(text, LeftRoom, Cap));
                    return;
                }
                for (int i = 0; i < fit.Lines.Length; i++)
                    Show(page, Left, FieldY - (fit.Lines.Length - 1 - i) * 1.22 * fit.Em, fit.Lines[i], fit.Em);
            }

            // The headings, each centred in its column, its lines 3.6 apart and their capitals centred on y 47.5, the middle of the
            // band, so that four lines clear both thick lines alike; then the page's rows.
            private void Table(List<Action<PdfContent>> page, BarScheduleForm form)
            {
                for (int c = 0; c < BarScheduleForm.Columns.Count; c++)
                {
                    string[] lines = BarScheduleForm.Columns[c].Header.Split(LineFeed);
                    for (int i = 0; i < lines.Length; i++)
                        Put(page, Start(c) + Width(c) / 2, Head + Cap / 2 + (i - (lines.Length - 1) / 2.0) * HeadPitch, Width(c), lines[i],
                            Centred);
                }
                for (int r = 0; r < form.Rows.Count; r++)
                    for (int c = 0; c < form.Rows[r].Count; c++) Cell(page, r, c, form.Rows[r][c]);
            }

            // A cell: centred in its column, a millimetre inside its edges, with its capitals on the middle of the row's height. The
            // member alone starts at x 6.5, in 23 mm.
            private void Cell(List<Action<PdfContent>> page, int r, int c, string cell)
            {
                string shown = Clean(cell);
                if (shown.Length == 0) return;
                bool member = c == 0;
                double em = Size(shown, Width(c) - (member ? 2 : 1), Cap);
                double x = member ? Start(c) + 1.5 : Start(c) + (Width(c) - _width(shown) * em) / 2;
                Show(page, x, FirstRow + Row * (r + 0.5) + em * Label.CapHeightPerEm / 2, shown, em);
            }

            // The page's total on y 270, its label ending at x 183 and its value centred in the WEIGHT column; under the thick line,
            // from y 273, the conformity line and each note at x 7 in 116 mm; and at x 127, from y 274, the status and the legend.
            private void Foot(List<Action<PdfContent>> page, BarScheduleForm form)
            {
                int weight = BarScheduleForm.Columns.Count - 2;
                Put(page, TotalEnd, TotalY, TotalEnd - Right - RightRoom, "PAGE TOTAL", Ends);
                Put(page, Start(weight) + Width(weight) / 2, TotalY, Width(weight) - 1, form.Total, Centred);
                string[] notes = new[] { form.Conformity }.Concat(form.Notes).ToArray();
                string[] legend = new[] { "STATUS:" }.Concat(form.StatusLegend).ToArray();
                for (int i = 0; i < notes.Length; i++) Put(page, Left, NoteY + NotePitch * i, NoteRoom, notes[i], Starts);
                // The legend's room reaches to 2 mm inside the frame.
                for (int i = 0; i < legend.Length; i++)
                    Put(page, LegendX, LegendY + LegendPitch * i, Edge - LegendX - 2, legend[i], Starts);
            }

            // A text with its baseline at y: from x, centred on it or ending at it, as `share` says. Its capitals are `cap` high, or
            // lower where the text is wider than its room, which the font's widths measure on the text as it is drawn.
            private void Put(List<Action<PdfContent>> page, double x, double y, double room, string text, double share, double cap = Cap)
            {
                string shown = Clean(text);
                if (shown.Length == 0) return;
                double em = Size(shown, room, cap);
                Show(page, x - share * _width(shown) * em, y, shown, em);
            }

            private void Show(List<Action<PdfContent>> page, double x, double y, string shown, double em)
            {
                _text.Append(shown);
                page.Add(c => c.ShowText(x, WarningsPdf.Height - y, em, 0, shown));
            }

            // The em of a text in a room: its capitals `cap` high, or just small enough for the room. It is cut off at the four places
            // the PDF writes, so the text as it is written is never wider than its room.
            private double Size(string shown, double room, double cap)
                => Math.Floor(Math.Min(cap / Label.CapHeightPerEm, room / _width(shown)) * 10000) / 10000;
        }
    }
}
