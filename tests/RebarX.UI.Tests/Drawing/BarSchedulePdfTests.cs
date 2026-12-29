using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbi.platform.drawing;
using mbi.rebarx.core;
using mbi.rebarx.ui.drawing;
using mbi.rebarx.ui.results;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Graphics.Operations;
using UglyToad.PdfPig.Graphics.Operations.General;
using UglyToad.PdfPig.Graphics.Operations.PathConstruction;
using Xunit;
using Form = RebarX.UI.Tests.BarScheduleFormTests;

namespace RebarX.UI.Tests.Drawing
{
    /// <summary>
    /// The A4 bar schedule (#2634) read back from its PDF with PdfPig, as ExportTests reads an exported sheet: what a page says,
    /// where each text stands and how large its capitals are. Places are in millimetres from the page's upper left corner, y down.
    /// </summary>
    public class BarSchedulePdfTests
    {
        private const double PointsPerMm = 72 / 25.4, Cap = 1.8, Em = Cap / Label.CapHeightPerEm, Tolerance = 0.02;
        private const char LineFeed = (char)10;

        /// <summary>One text as it was written: its letters' extent, its baseline, and its em by the font's widths.</summary>
        private sealed class Text
        {
            internal string Value;
            internal double Left, Right, Top, Bottom, Baseline, Em;

            // Whether it lies in a rectangle, within the rounding the PDF writes with.
            internal bool Within(double x1, double y1, double x2, double y2)
                => x1 - Tolerance <= Left && Right <= x2 + Tolerance && y1 - Tolerance <= Top && Bottom <= y2 + Tolerance;

            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "\"{0}\" at x {1:0.###} to {2:0.###}, y {3:0.###} to {4:0.###}, baseline {5:0.###}, em {6:0.####}",
                Value, Left, Right, Top, Bottom, Baseline, Em);
        }

        private static byte[] Write(PileTypeSchedule type, PilePreferences preferences, TitleBlock title,
                                    IReadOnlyList<Revision> revisions = null)
            => BarSchedulePdf.Write(type, preferences, title, revisions ?? Array.Empty<Revision>(), SheetFont.Read(out _));

        // A type's pages, each read back.
        private static List<List<Text>> Read(PileTypeSchedule type, PilePreferences preferences, TitleBlock title,
                                             IReadOnlyList<Revision> revisions = null)
        {
            using (PdfDocument pdf = PdfDocument.Open(Write(type, preferences, title, revisions)))
                return Enumerable.Range(1, pdf.NumberOfPages).Select(i => Texts(pdf.GetPage(i))).ToList();
        }

        // Every text of a page as it was written, one ShowText operation each, in their order.
        private static List<Text> Texts(UglyToad.PdfPig.Content.Page page)
        {
            var font = SheetFont.Read(out _);
            Func<string, double> width = SheetFont.Width(font);
            return page.Letters.GroupBy(l => l.TextSequence).Select(g =>
            {
                UglyToad.PdfPig.Content.Letter first = g.First(), last = g.Last();
                UglyToad.PdfPig.Content.Letter[] ink = g.Where(l => l.Value.ToString().Trim().Length > 0).ToArray();
                string value = string.Concat(g.Select(l => l.Value));
                return new Text
                {
                    Value = value,
                    Left = first.StartBaseLine.X / PointsPerMm,
                    Right = last.EndBaseLine.X / PointsPerMm,
                    Top = 297 - ink.Max(l => l.BoundingBox.Top) / PointsPerMm,
                    Bottom = 297 - ink.Min(l => l.BoundingBox.Bottom) / PointsPerMm,
                    Baseline = 297 - first.StartBaseLine.Y / PointsPerMm,
                    Em = (last.EndBaseLine.X - first.StartBaseLine.X) / PointsPerMm / width(value)
                };
            }).ToList();
        }

        // The x of a column's left edge: the frame's 5 for the first.
        private static double Edge(int column) => 5 + BarScheduleForm.Columns.Take(column).Sum(c => c.WidthMm);

        private static int Column(Text t) => Enumerable.Range(0, 17).Single(c => Edge(c) <= t.Left && t.Left < Edge(c + 1));

        // Every line of the 17 headings, as the form writes them.
        private static IEnumerable<string> Headings =>
            BarScheduleForm.Columns.Select(c => c.Header).SelectMany(h => h.Split(LineFeed));

        private static string Squeezed(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

        // Whether two places in millimetres are the same, as far as the PDF's rounding goes.
        private static bool Nearly(double a, double b) => Math.Abs(a - b) < Tolerance;

        // Case 01's type, the settings its schedule was built with, and its form.
        private static (PileTypeSchedule Type, PilePreferences Preferences, BarScheduleForm Form) Case01()
        {
            PileSchedule schedule = PileSchedule.Build(Form.Case("01-simple-pile"));
            PileTypeSchedule type = schedule.Types.Single(t => t.Mark == "P1");
            BarScheduleForm form = BarScheduleForm.Of(type, schedule.Preferences, Form.Title, Array.Empty<Revision>(), 3).Single();
            return (type, schedule.Preferences, form);
        }

        // Case 01's one page as BarSchedulePdf writes it with the tests' title.
        private static List<Text> Case01Page()
        {
            var (type, preferences, _) = Case01();
            return Read(type, preferences, Form.Title).Single();
        }

        // The room a text is drawn in, known from where it stands: BarSchedulePdf's own.
        private static (double From, double To) Room(Text t)
        {
            double y = t.Baseline;
            if (y < 38)
                return t.Left < 81 ? (y < 16 ? (7, 150) : (7, 81)) : t.Left < 150 ? (83, 150) : t.Left < 173 ? (150, 172) : (175, 201);
            if (y < 56) return (Edge(Column(t)), Edge(Column(t) + 1));
            if (y < 266) return Column(t) == 0 ? (6.5, 29.5) : (Edge(Column(t)) + 0.5, Edge(Column(t) + 1) - 0.5);
            if (y < 272) return t.Left < 184 ? (150, 183) : (185.5, 197.5);
            return t.Left < 124 ? (7, 123) : (127, 202);
        }

        private static void InRoomsAndApart(List<Text> texts)
        {
            Assert.NotEmpty(texts);
            foreach (Text t in texts)
            {
                (double from, double to) = Room(t);
                Assert.True(from - Tolerance <= t.Left && t.Right <= to + Tolerance && 5 - Tolerance <= t.Top && t.Bottom <= 292 + Tolerance,
                    t + " is outside its room, x " + from + " to " + to);
            }
            for (int i = 0; i < texts.Count; i++)
                for (int j = i + 1; j < texts.Count; j++)
                    Assert.True(texts[i].Right <= texts[j].Left || texts[j].Right <= texts[i].Left
                                || texts[i].Bottom <= texts[j].Top || texts[j].Bottom <= texts[i].Top, texts[i] + " meets " + texts[j]);
        }

        /// <summary>Case 01 is one page of 210 x 297 mm, and it carries every text of its form.</summary>
        [Fact]
        public void Case01_IsOneA4Page_WithEveryTextOfTheForm()
        {
            var (type, preferences, form) = Case01();
            Assert.Equal(4, form.Rows.Count);
            Assert.Equal(2, form.Notes.Count);
            using (PdfDocument pdf = PdfDocument.Open(Write(type, preferences, Form.Title)))
            {
                Assert.Equal(1, pdf.NumberOfPages);
                Assert.Equal(210 * PointsPerMm, pdf.GetPage(1).Width, 1);
                Assert.Equal(297 * PointsPerMm, pdf.GetPage(1).Height, 1);
                List<string> lines = Texts(pdf.GetPage(1)).Select(t => t.Value).ToList();
                Assert.All(Headings, line => Assert.Contains(line, lines));
                Assert.All(form.Rows.SelectMany(row => row).Where(cell => cell.Length > 0), cell => Assert.Contains(cell, lines));
                Assert.All(new[]
                {
                    "PROJECT: Project", "MEMBER: PILE TYPE P1", "LEVEL:", "POUR NO:", "JOB NO:", "DATE PREPARED:", "DATE REVISED:",
                    "PREPARED BY: AB", "DRAWING NO:", "P1-02 01", "SHEET NO:", "1 OF 1", "REVISION:", "CHECKED BY:", "CD", "STATUS:",
                    "PAGE TOTAL", "2800.0", form.Conformity, "* SPECIFIED IN MULTIPLES OF 5 mm", "P PRELIMINARY", "T TENDER", "C CONSTRUCTION"
                }, text => Assert.Contains(text, lines));
                Assert.Contains(lines, line => line.EndsWith("SPECIFIED IN MULTIPLES OF 25 mm", StringComparison.Ordinal));
                // And as a reader lays the page out, the way ExportTests reads a sheet.
                string text = Squeezed(pdf.GetPage(1).Text);
                Assert.All(new[] { "1849.6", "681.8", "P1-02 01", "PAGE TOTAL", "2800.0", form.Conformity, "P PRELIMINARY", "CHECKED BY:" },
                    said => Assert.Contains(Squeezed(said), text));
            }
        }

        /// <summary>
        /// Case 01: each cell's letters are inside its own column and row, centred as the form says, and the two weights in the
        /// WEIGHT column.
        /// </summary>
        [Fact]
        public void Case01_EachCellStandsInItsOwnColumnAndRow()
        {
            var (type, preferences, form) = Case01();
            List<Text> texts = Read(type, preferences, Form.Title).Single();
            for (int r = 0; r < form.Rows.Count; r++)
            {
                int[] columns = Enumerable.Range(0, 17).Where(c => form.Rows[r][c].Length > 0).ToArray();
                List<Text> cells = texts.Where(t => 55 + 10 * r <= t.Baseline && t.Baseline < 65 + 10 * r).OrderBy(t => t.Left).ToList();
                Assert.Equal(columns.Select(c => form.Rows[r][c]), cells.Select(t => t.Value));
                for (int i = 0; i < cells.Count; i++)
                {
                    Text cell = cells[i];
                    Assert.True(cell.Within(Edge(columns[i]), 55 + 10 * r, Edge(columns[i] + 1), 65 + 10 * r),
                        cell + " is not in column " + columns[i] + " of row " + r);
                    // Centred in its column, or at x 6.5 for the member; its capitals on the middle of the row's height.
                    if (columns[i] == 0) Assert.Equal(6.5, cell.Left, 3);
                    else Assert.Equal(Edge(columns[i]) + BarScheduleForm.Columns[columns[i]].WidthMm / 2.0, (cell.Left + cell.Right) / 2, 2);
                    Assert.Equal(60 + 10 * r + cell.Em * Label.CapHeightPerEm / 2, cell.Baseline, 2);
                }
            }
            Assert.Equal(15, Column(texts.Single(t => t.Value == "1849.6")));
            Assert.Equal(15, Column(texts.Single(t => t.Value == "681.8")));
        }

        /// <summary>The Rev of a changed line stands in its own row, on whichever page the line is, and no other row has one (#1652).</summary>
        [Fact]
        public void TheRevOfAChangedLine_StandsInItsRow_OnEachPage()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            PileTypeSchedule type = Form.Type(preferences, 23);
            ScheduleLine[] now = BarScheduleForm.LinesOf(type).ToArray();
            int[] changed = { 5, now.Length - 1 };
            Assert.True(now.Length > 22);
            var issues = ScheduleIssues.None.With(new ScheduleIssue("0", now.Select((l, i) =>
                changed.Contains(i) ? new ScheduleLine(l.Member, l.BarMark, l.Cells.Select(c => c + "0"), l.Mass) : l)));
            var revisions = new[] { new Revision(0, "0", "2026-01-01", "", "", "", ""), new Revision(1, "B7", "2026-01-02", "", "", "", "") };

            byte[] bytes = BarSchedulePdf.Write(type, preferences, Form.Title, revisions, SheetFont.Read(out _), issues);
            using (PdfDocument pdf = PdfDocument.Open(bytes))
            {
                Assert.Equal(2, pdf.NumberOfPages);
                var revs = from page in Enumerable.Range(0, 2)
                           from t in Texts(pdf.GetPage(page + 1))
                           where t.Baseline >= 55 && t.Baseline < 55 + 10 * 21 && t.Left >= Edge(16)
                           select (page * 21 + (int)((t.Baseline - 55) / 10), t.Value);
                Assert.Equal(changed.Select(i => (i, "B7")), revs);
            }
        }

        // On the baseline y, the texts of a page that start at x, and those that end at x.
        private static List<Text> From(List<Text> texts, double x, double y) =>
            texts.Where(t => Nearly(t.Baseline, y) && Nearly(t.Left, x)).ToList();

        private static List<Text> To(List<Text> texts, double x, double y) =>
            texts.Where(t => Nearly(t.Baseline, y) && Nearly(t.Right, x)).ToList();

        /// <summary>Case 01: the two blocks of fields stand at x 7 and x 83, four lines 5 mm apart from y 20.</summary>
        [Fact]
        public void Case01_TheFieldsStandWhereTheFormSays()
        {
            List<Text> texts = Case01Page();
            foreach (double y in new[] { 20.0, 25, 30, 35 })
            {
                Assert.Single(From(texts, 7, y));
                Assert.Single(From(texts, 83, y));
            }
        }

        /// <summary>Case 01: each box's label ends at x 172 and its value starts at x 175, on the box's baseline from y 14.</summary>
        [Fact]
        public void Case01_TheBoxesStandWhereTheFormSays()
        {
            List<Text> texts = Case01Page();
            string[] labels = { "DRAWING NO:", "SHEET NO:", "REVISION:", "CHECKED BY:", "STATUS:" };
            string[] values = { "P1-02 01", "1 OF 1", "", "CD", "" };
            for (int i = 0; i < labels.Length; i++)
            {
                double y = 14 + 5 * i;
                Assert.Equal(labels[i], Assert.Single(To(texts, 172, y)).Value);
                // The revision's and the status's values are empty here, so nothing stands at x 175 for them.
                if (values[i].Length == 0) Assert.Empty(From(texts, 175, y));
                else Assert.Equal(values[i], Assert.Single(From(texts, 175, y)).Value);
            }
        }

        /// <summary>
        /// Case 01: each heading is centred in its column, its lines 3.6 apart and their capitals centred on y 47.5, the middle of the
        /// band from y 40 to 55. So every heading, the one of four lines too, is as far from the thick line over it as from the one
        /// under it, and touches neither.
        /// </summary>
        [Fact]
        public void Case01_TheHeadingsStandCentredInTheirColumns()
        {
            List<Text> texts = Case01Page();
            for (int c = 0; c < BarScheduleForm.Columns.Count; c++)
            {
                string[] lines = BarScheduleForm.Columns[c].Header.Split(LineFeed);
                List<Text> drawn = texts.Where(t => 40 <= t.Baseline && t.Baseline < 55 && Edge(c) <= t.Left && t.Right <= Edge(c + 1)).ToList();
                Assert.Equal(lines, drawn.Select(t => t.Value));
                for (int i = 0; i < lines.Length; i++)
                {
                    Assert.Equal(47.5 + Cap / 2 + (i - (lines.Length - 1) / 2.0) * 3.6, drawn[i].Baseline, 3);
                    Assert.Equal(Edge(c) + BarScheduleForm.Columns[c].WidthMm / 2.0, (drawn[i].Left + drawn[i].Right) / 2, 2);
                }
                double over = drawn[0].Baseline - Cap - 40, under = 55 - drawn[drawn.Count - 1].Baseline;
                Assert.Equal(over, under, 2);
                // A thick line is 0.5 mm, so 0.25 of it is on the headings' side.
                Assert.All(drawn, line => Assert.True(line.Top > 40.25 + 0.5 && line.Bottom < 55 - 0.25 - 0.5, line + " is too near a thick line"));
            }
            Assert.Contains(BarScheduleForm.Columns, c => c.Header.Split(LineFeed).Length == 4);
        }

        /// <summary>
        /// Case 01: PAGE TOTAL ends at x 183 and the total is centred in the WEIGHT column, both on y 270; the conformity line and the
        /// notes stand at x 7 from y 273, 5 mm apart, and the status and the legend at x 127 from y 274, 4.5 mm apart.
        /// </summary>
        [Fact]
        public void Case01_TheFootStandsWhereTheFormSays()
        {
            BarScheduleForm form = Case01().Form;
            List<Text> texts = Case01Page();
            Assert.Equal("PAGE TOTAL", Assert.Single(To(texts, 183, 270)).Value);
            Text total = Assert.Single(texts, t => Nearly(t.Baseline, 270) && t.Left > 184);
            Assert.Equal(191.5, (total.Left + total.Right) / 2, 2);
            Assert.Equal(new[] { form.Conformity }.Concat(form.Notes),
                Enumerable.Range(0, 3).SelectMany(i => From(texts, 7, 273 + 5 * i)).Select(t => t.Value));
            Assert.Equal(new[] { "STATUS:" }.Concat(form.StatusLegend),
                Enumerable.Range(0, 4).SelectMany(i => From(texts, 127, 274 + 4.5 * i)).Select(t => t.Value));
        }

        /// <summary>
        /// Cases 01, 11, 12 and 16: on every page of every type each text is inside its room and inside the frame, and no two meet.
        /// </summary>
        [Theory]
        [InlineData("01-simple-pile")]
        [InlineData("11-four-sections")]
        [InlineData("12-three-types")]
        [InlineData("16-bundled-bars")]
        public void EveryText_IsInsideItsRoom_AndMeetsNoOther(string name)
        {
            PileSchedule schedule = PileSchedule.Build(Form.Case(name));
            foreach (PileTypeSchedule type in schedule.Types)
            {
                IReadOnlyList<BarScheduleForm> forms = BarScheduleForm.Of(type, schedule.Preferences, Form.Title, Array.Empty<Revision>(),
                    RebarXScheduleSheet.NumberOf(type));
                List<List<Text>> pages = Read(type, schedule.Preferences, Form.Title);
                Assert.Equal(forms.Count, pages.Count);
                for (int i = 0; i < pages.Count; i++)
                {
                    Assert.Contains(forms[i].Reference, pages[i].Select(t => t.Value));
                    InRoomsAndApart(pages[i]);
                }
            }
        }

        /// <summary>
        /// A page whose firm, project, drawn by, checked by, revision's mark and drawing number are each 90 characters long: each is
        /// whole on the page, inside its room, and meets no other text.
        /// </summary>
        [Fact]
        public void FieldsOfNinetyCharacters_AreEachWholeOnThePage()
        {
            string firm = new string('F', 90), project = new string('J', 90), drawn = new string('D', 90), checkedBy = new string('C', 90),
                mark = new string('R', 90), number = new string('N', 90);
            var title = new TitleBlock(firm, project, "", drawn, checkedBy, "", "", "", new[] { new KeyValuePair<string, string>("P1", number) });
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var revisions = new[] { new Revision(0, mark, "2026-01-01", "", "", "", "") };
            List<Text> texts = Read(Form.Type(preferences), preferences, title, revisions).Single();
            InRoomsAndApart(texts);
            string all = string.Concat(texts.Select(t => t.Value));
            Assert.All(new[] { firm, project, drawn, checkedBy, mark, number }, field => Assert.Contains(field, all));
            Assert.Contains(number + " 01 " + mark, all);
        }

        /// <summary>
        /// The font's widths are used: a mark too wide for its column is drawn smaller and stays inside it, and one that fits keeps
        /// the full size.
        /// </summary>
        [Fact]
        public void AWideMark_IsDrawnSmaller_AndAFittingOneAtTheFullSize()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            string wide = new string('W', 14);
            List<Text> page = Read(Form.Type(preferences, mark: wide), preferences, Form.Title).Single();
            Text mark = page.Single(t => t.Value == wide + "-01");
            Assert.True(mark.Em < Em - 0.01, mark + " is not drawn smaller");
            Assert.True(mark.Within(30.5, 55, 38.5, 65), mark + " is not inside the BAR MARK column");
            Assert.Equal(Em, page.Single(t => t.Value == "H20").Em, 2);
            Assert.Equal(Em, Read(Form.Type(preferences), preferences, Form.Title).Single().Single(t => t.Value == "P1-01").Em, 2);
        }

        /// <summary>Case 01 has no capitals under 1.8 mm, and the firm's name alone has 2.5.</summary>
        [Fact]
        public void Case01_HasNoCapitalsUnderTheLeastSize_AndTheFirmAloneIsLarger()
        {
            var (type, preferences, _) = Case01();
            Assert.All(Read(type, preferences, Form.Title).SelectMany(texts => texts),
                t => Assert.True(t.Em * Label.CapHeightPerEm >= Cap - Tolerance, t + " is under " + Cap + " mm"));
            var named = new TitleBlock("Dana Engineering", "Project", "", "AB", "CD", "", "FOR APPROVAL", "", null);
            Text firm = Read(type, preferences, named).Single().Single(t => t.Value == "Dana Engineering");
            Assert.Equal(2.5, firm.Em * Label.CapHeightPerEm, 2);
            Assert.Equal(7, firm.Left, 3);
            Assert.Equal(12, firm.Baseline, 3);
        }

        /// <summary>
        /// A project's name of 60 characters in words takes two lines at the full size: the last on y 20 and the other above it, both
        /// under the firm's name and above MEMBER.
        /// </summary>
        [Fact]
        public void AProjectNameOfSixtyCharactersInWords_TakesTwoLinesAtTheFullSize()
        {
            string name = "RESIDENTIAL TOWER B FOUNDATIONS BASEMENT AND CAR PARKS WORKS";
            Assert.Equal(60, name.Length);
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var title = new TitleBlock("Dana Engineering", name, "", "AB", "CD", "", "FOR APPROVAL", "", null);
            List<Text> texts = Read(Form.Type(preferences), preferences, title).Single();
            List<Text> lines = texts.Where(t => t.Left < 8 && 12 < t.Baseline && t.Baseline < 24.5).ToList();
            Assert.Equal("PROJECT: " + name, string.Join(" ", lines.Select(t => t.Value)));
            Assert.Equal(2, lines.Count);
            Assert.All(lines, line => Assert.Equal(Em, line.Em, 2));
            Assert.Equal(20, lines[1].Baseline, 3);
            Assert.Equal(20 - 1.22 * Em, lines[0].Baseline, 3);
            double under = texts.Single(t => t.Value == "Dana Engineering").Bottom;
            double above = texts.Single(t => t.Value.StartsWith("MEMBER:", StringComparison.Ordinal)).Top;
            Assert.All(lines, line => Assert.True(line.Top > under && line.Bottom < above, line + " is not between the firm and MEMBER"));
        }

        /// <summary>
        /// One word too long for two lines, even at the least size NameFit goes down to, takes one line on y 20, smaller, as every
        /// other text does: it is whole, inside its room, and meets no other text.
        /// </summary>
        [Fact]
        public void AProjectNameOfOneWordTooLongForTwoLines_TakesOneLineSmaller()
        {
            string name = new string('W', 1000);
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var title = new TitleBlock("Dana Engineering", name, "", "AB", "CD", "", "FOR APPROVAL", "", null);
            List<Text> texts = Read(Form.Type(preferences), preferences, title).Single();
            Text line = texts.Single(t => t.Left < 8 && 12 < t.Baseline && t.Baseline < 24.5);
            Assert.Equal("PROJECT: " + name, line.Value);
            Assert.Equal(20, line.Baseline, 3);
            Assert.True(line.Em < 0.1, line + " is not under the least size NameFit goes to");
            InRoomsAndApart(texts);
        }

        /// <summary>
        /// 21 bars take one page and 22 take two; the second has its own page number, reference and total, and the headings again.
        /// The type is a main bar and as many spiral zones of different pitches, which give it a sections sheet: its bar schedule is
        /// the third sheet, so the second page's reference is P1-03 02.
        /// </summary>
        [Theory]
        [InlineData(21)]
        [InlineData(22)]
        public void TwentyOneBars_TakeOnePage_AndTwentyTwo_TakeTwo(int count)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            PileTypeSchedule type = Form.Type(preferences, count - 1);
            Assert.Equal(count, type.Bars.Count);
            IReadOnlyList<BarScheduleForm> forms = BarScheduleForm.Of(type, preferences, Form.Title, Array.Empty<Revision>(),
                RebarXScheduleSheet.NumberOf(type));
            List<List<Text>> pages = Read(type, preferences, Form.Title);
            Assert.Equal(count - 20, pages.Count);
            for (int i = 0; i < pages.Count; i++)
            {
                Assert.Equal(Headings, pages[i].Where(t => 40 <= t.Baseline && t.Baseline < 55).Select(t => t.Value));
                Assert.Equal(forms[i].Total, pages[i].Single(t => 266 < t.Baseline && t.Baseline < 272 && t.Left > 184).Value);
            }
            List<string> last = pages[pages.Count - 1].Select(t => t.Value).ToList();
            if (count == 21)
            {
                Assert.Contains("1 OF 1", last);
                return;
            }
            Assert.Contains("2 OF 2", last);
            Assert.Contains("P1-03 02", last);
            // Its own total: the one row's weight, which is not the first page's total.
            Assert.Contains(forms[1].Total, last);
            Assert.Equal(forms[1].Rows[0][15], forms[1].Total);
            Assert.NotEqual(forms[0].Total, forms[1].Total);
        }

        /// <summary>
        /// The conformity line says the rounding the lengths were made to, and the two marks' notes stand only with the rounding on.
        /// </summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TheConformityLineAndTheMarksNotes_FollowTheRounding(bool round)
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100, roundAsCode: round);
            PileTypeSchedule type = Form.Type(preferences, 2);
            BarScheduleForm form = BarScheduleForm.Of(type, preferences, Form.Title, Array.Empty<Revision>(), 3).Single();
            Assert.Equal(round ? 2 : 0, form.Notes.Count);
            Assert.Equal(new[] { form.Conformity }.Concat(form.Notes),
                Read(type, preferences, Form.Title).Single().Where(t => 272 < t.Baseline && t.Left < 10).Select(t => t.Value));
        }

        /// <summary>A type with a kind of bar left out says so among its notes.</summary>
        [Fact]
        public void ALeftOutBarType_IsSaidOnThePage()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            List<Text> texts = Read(Form.Type(preferences, piles: 0.0), preferences, Form.Title).Single();
            Assert.Equal("NOT IN THIS SCHEDULE: SPIRAL. SEE THE WARNINGS.",
                Assert.Single(texts, t => t.Value.StartsWith("NOT IN THIS SCHEDULE", StringComparison.Ordinal)).Value);
        }

        /// <summary>A type with no bar has no page: no PDF is written.</summary>
        [Fact]
        public void ATypeWithNoBar_HasNoPdf()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            PileTypeSchedule none = PileSchedule.Build(new PileProject(preferences, new[] { new PileTypeRow(0, "P1", 1000, 75, 400, 1) },
                Array.Empty<LongitudinalZoneRow>(), Array.Empty<SpiralZoneRow>(), Array.Empty<RingZoneRow>(), Array.Empty<PileRow>())).Types.Single();
            Assert.Empty(none.Bars);
            Assert.Null(Write(none, preferences, Form.Title));
        }

        /// <summary>Where the number of piles is not known the page is written, and the cells that need the number are empty.</summary>
        [Fact]
        public void PilesNotKnown_ThePageIsWritten_WithThoseCellsEmpty()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            PileTypeSchedule known = Form.Type(preferences), unknown = Form.Type(preferences, piles: null);
            BarScheduleForm full = BarScheduleForm.Of(known, preferences, Form.Title, Array.Empty<Revision>(), 3).Single();
            BarScheduleForm form = BarScheduleForm.Of(unknown, preferences, Form.Title, Array.Empty<Revision>(), 3).Single();
            string[] needing = { full.Rows[0][3], full.Rows[0][5], full.Rows[0][15], full.Total };
            Assert.All(needing, cell => Assert.NotEqual("", cell));
            Assert.All(new[] { 3, 5, 15 }, c => Assert.Equal("", form.Rows[0][c]));
            Assert.Equal("", form.Total);
            // The page is written: its first row has just the cells the number of piles does not need.
            List<Text> texts = Read(unknown, preferences, Form.Title).Single();
            Assert.Equal(form.Rows[0].Where(cell => cell.Length > 0),
                texts.Where(t => 55 <= t.Baseline && t.Baseline < 65).OrderBy(t => t.Left).Select(t => t.Value));
            Assert.Contains("PAGE TOTAL", texts.Select(t => t.Value));
            Assert.DoesNotContain(texts, t => 266 < t.Baseline && t.Baseline < 272 && t.Left > 184);
        }

        /// <summary>
        /// A project's name with a line feed, with half of a surrogate pair, and a page with neither a firm nor a project's name: each
        /// is written. The feed becomes a space, as WarningsPdf's pages make it.
        /// </summary>
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void ALineFeed_HalfASurrogatePair_OrNeitherFirmNorName_AreWritten(int odd)
        {
            string project = odd == 1 ? "TWO" + (char)10 + "LINES" : odd == 2 ? "A" + (char)0xD83D : null;
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            var title = new TitleBlock(odd == 0 ? null : "Dana Engineering", project, "", "AB", "CD", "", "FOR APPROVAL", "", null);
            List<Text> texts = Read(Form.Type(preferences), preferences, title).Single();
            List<string> lines = texts.Select(t => t.Value).ToList();
            Assert.Contains("MEMBER: PILE TYPE P1", lines);
            string said = "PROJECT:" + (odd == 1 ? " TWO LINES" : odd == 2 ? " A" : "");
            Assert.Contains(lines, line => line.StartsWith(said, StringComparison.Ordinal));
            // Without a firm, nothing stands above the fields at the left.
            if (odd == 0) Assert.DoesNotContain(texts, t => t.Baseline < 16 && t.Left < 81);
            else Assert.Contains("Dana Engineering", lines);
        }

        /// <summary>
        /// Five boxes are rectangles, on a page with no revision, checker or status too; and all 21 rows are ruled where the page has
        /// four bars.
        /// </summary>
        [Fact]
        public void FiveBoxesAreRectangles_AndAllTwentyOneRowsAreRuled()
        {
            var (type, preferences, _) = Case01();
            var blank = new TitleBlock("", "Project", "", "AB", "", "", "", "", null);
            using (PdfDocument pdf = PdfDocument.Open(Write(type, preferences, blank)))
            {
                List<Text> texts = Texts(pdf.GetPage(1));
                List<string> lines = texts.Select(t => t.Value).ToList();
                Assert.All(new[] { "DRAWING NO:", "SHEET NO:", "REVISION:", "CHECKED BY:", "STATUS:" }, label => Assert.Contains(label, lines));
                // Nothing in the boxes of the revision, the checker and the status.
                Assert.DoesNotContain(texts, t => t.Left > 174 && (Nearly(t.Baseline, 24) || Nearly(t.Baseline, 29) || Nearly(t.Baseline, 34)));
                var operations = pdf.GetPage(1).Operations;
                // In the PDF's own y, which goes up: each box's lower left corner.
                Assert.Equal(Enumerable.Range(0, 5).Select(i => (174.0, 282.0 - 5 * i, 28.0, 4.4)),
                    operations.OfType<AppendRectangle>().Select(r => (r.LowerLeftX, r.LowerLeftY, r.Width, r.Height)));
                // The frame, x 5 to 204 and y 5 to 292, and the three thick lines at y 40, 55 and 265.
                var segments = operations.Zip(operations.Skip(1), (a, b) => (a, b))
                    .Where(t => t.a is BeginNewSubpath && t.b is AppendStraightLineSegment)
                    .Select(t => (((BeginNewSubpath)t.a).X, ((BeginNewSubpath)t.a).Y,
                        ((AppendStraightLineSegment)t.b).X, ((AppendStraightLineSegment)t.b).Y))
                    .ToList();
                Assert.Equal(new[]
                {
                    (5.0, 292.0, 204.0, 292.0), (5.0, 5.0, 204.0, 5.0), (5.0, 292.0, 5.0, 5.0), (204.0, 292.0, 204.0, 5.0),
                    (5.0, 257.0, 204.0, 257.0), (5.0, 242.0, 204.0, 242.0), (5.0, 32.0, 204.0, 32.0)
                }, segments.Take(7));
                // With the frame's four and the three thick lines, the 16 between the columns and the 20 between the rows.
                Assert.Equal(43, segments.Count);
                // The thick line over the rows (y 55) and the 20 lines between the 21 rows, each from x 5 to 204, from the lowest up.
                Assert.Equal(Enumerable.Range(0, 21).Select(k => 42.0 + 10.0 * k),
                    segments.Where(l => l.Item1 == 5 && l.Item3 == 204).Select(l => l.Item2).Where(y => 32 < y && y < 257).OrderBy(y => y));
                // The 16 lines between the 17 columns, each from y 40 to 265.
                Assert.Equal(Enumerable.Range(1, 16).Select(Edge), segments.Where(l => l.Item2 == 257 && l.Item4 == 32).Select(l => l.Item1));
                // 0.5 mm black for the frame and the thick lines, 0.25 mm gray 0.55 for the grid, 0.25 mm black for the boxes.
                Assert.Equal(new[] { 0.5, 0.25, 0.25 }, operations.OfType<SetLineWidth>().Select(o => o.Width));
                Assert.Equal(new[] { 0.0, 0.55, 0.0 }, operations.OfType<SetStrokeColorDeviceGray>().Select(o => o.Gray));
            }
        }

        /// <summary>The same input gives the same bytes, in the culture de-DE as well.</summary>
        [Fact]
        public void TheSameInput_GivesTheSameBytes_InGermanAsWell()
        {
            var preferences = new PilePreferences(12000, 40, 60, 40, 100);
            PileTypeSchedule type = Form.Type(preferences, 22);
            var revisions = new[] { new Revision(0, "A", "2026-02-01", "", "", "", "") };
            byte[] first = Write(type, preferences, Form.Title, revisions);
            Assert.Equal(first, Write(type, preferences, Form.Title, revisions));
            var before = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.Equal(first, Write(type, preferences, Form.Title, revisions));
            }
            finally { CultureInfo.CurrentCulture = before; }
        }
    }
}
