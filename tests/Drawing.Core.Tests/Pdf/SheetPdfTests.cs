using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// SheetPdf (#1199, #1106 T3c): a sheet written into a PDF page, its frame, its viewports' scenes taken through their
    /// PaperTransform and cut to their rectangles, hatches from Hatching.Lines, dimensions and text. The content stream is
    /// checked operator by operator, and the file the way PdfFile's own tests read it. Nothing opens a window.
    /// </summary>
    public class SheetPdfTests
    {
        private static readonly Encoding Latin1 = Encoding.GetEncoding(28591);

        // The machine's Segoe UI, read from the fonts folder and nowhere else, as PdfTextTests reads it (#1084).
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // The model viewport: 100 × 100 mm at (20, 20), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (70, 70).
        // It shows the scene from -2.5 m to 2.5 m on both axes.
        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        private const string Bars = "drawing.rail", Concrete = "drawing.concrete", Dimensions = "drawing.dimension";

        // A DIP on paper: 25.4 / 96 mm.
        private const double Dip = 25.4 / 96;

        private static string N(double value) => PdfContent.Number(value);

        private static Point2[] Square(double x0, double y0, double x1, double y1)
            => new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) };

        private static StrokeStyle Stroke(string role, LineKind kind = LineKind.Solid) => new StrokeStyle(role, kind, 1, SizeUnit.Device);

        // The issue's sheet: an A4 with its frame in paper space, and one viewport holding a hatch, a dimension and a label.
        private static readonly Polygon Hatch = new Polygon(default(EntityRef), Square(1, 1, 1.2, 1.2), null, Bars, null, FillPattern.Hatch45);

        private static Sheet TheSheet()
        {
            SheetSize size = SheetSize.A4;
            var paper = new Scene(new Point2(0, 0), new[] { SheetFrame.Build(size, SheetFrame.DefaultMarginMm) }, 1, "paper");
            var model = new Scene(new Point2(0, 0), new[]
            {
                new Layer("bars", Bars, new Primitive[] { Hatch }, 0),
                new Layer("dims", Dimensions, new Primitive[]
                {
                    new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions),
                    new Label(default(EntityRef), new Point2(-2, 2), "P1", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions),
                }, 1),
            }, 1, "model");
            return new Sheet(size, new[]
            {
                Viewport.PaperSpace("paper", paper, size),
                new Viewport("model", model, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0))),
            }, SamplePrint.Palette);
        }

        // A sheet of one model viewport holding the given primitives on one layer of `role`, at an exaggeration.
        private static Sheet ModelOnly(string role, double exaggeration, params Primitive[] primitives)
        {
            var scene = new Scene(new Point2(0, 0), new[] { new Layer("layer", role, primitives, 0) }, exaggeration, "model");
            return new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, PaperTransform.AtRatio(ModelPaper, 50, exaggeration, new Point2(0, 0))) }, SamplePrint.Palette);
        }

        /// <summary>The same model prints with different pens on different sheets.</summary>
        [Fact]
        public void A_sheet_supplies_its_own_thick_role()
        {
            const string role = "sample.edge";
            var line = new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false,
                new StrokeStyle(role, LineKind.Solid, 2, SizeUnit.Device));
            Sheet model = ModelOnly(role, 1, line);
            var other = new Sheet(model.Size, model.Viewports, new PrintPalette("XY-", new[] { role }));
            Assert.Contains("0.5 w\n", ContentOf(other));
            Assert.Contains("0.25 w\n", ContentOf(new Sheet(model.Size, model.Viewports, PrintPalette.Default)));
        }

        private static string ContentOf(Sheet sheet)
            => SheetPdf.Content(sheet, SegoeUI, FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet))).Text;

        // The glyph numbers ShowText writes for a text, and its advance in millimetres at `em`.
        private static string Glyphs(FontSubset subset, string text)
            => string.Concat(text.Select(c => subset.GlyphOf[c].ToString("X4", CultureInfo.InvariantCulture)));

        private static double Advance(FontSubset subset, string text, double em)
            => text.Sum(c => subset.Width(subset.GlyphOf[c])) / 1000.0 * em;

        // The lowest and the highest point of a text's letters at `em`, in millimetres above its baseline, from the header of
        // each glyph's outline: yMin at its byte 4 and yMax at its byte 8, signed and big-endian. A space has none.
        private static (double Lowest, double Highest) InkOf(string text, double em)
        {
            byte[][] glyphs = text.Select(c => SegoeUI.GlyphData(SegoeUI.GlyphOf(c))).Where(glyph => glyph.Length > 0).ToArray();
            double At(byte[] glyph, int field) => (short)((glyph[field] << 8) | glyph[field + 1]) * em / SegoeUI.UnitsPerEm;
            return (glyphs.Min(glyph => At(glyph, 4)), glyphs.Max(glyph => At(glyph, 8)));
        }

        // Where the content writes a part, which has to be there.
        private static int Find(string content, string part)
        {
            int at = content.IndexOf(part, StringComparison.Ordinal);
            Assert.True(at >= 0, "The content does not write " + part.Replace('\n', ' ') + ".");
            return at;
        }

        // The corners of the one halo the content fills: the path in the paper's white.
        private static Point2[] HaloOf(string content)
        {
            Assert.Equal(1, Count(content, "\n1 g\n"));
            string path = content.Substring(Find(content, "\n1 g\n") + "\n1 g\n".Length);
            path = path.Substring(0, path.IndexOf("h\nf\n", StringComparison.Ordinal)).TrimEnd('\n');
            return path.Split('\n').Select(op => op.Split(' '))
                       .Select(op => new Point2(double.Parse(op[0], CultureInfo.InvariantCulture), double.Parse(op[1], CultureInfo.InvariantCulture))).ToArray();
        }

        // The height of the baseline of each line of text, in the order written.
        private static double[] Baselines(string content)
            => content.Split('\n').Where(op => op.EndsWith(" Tm", StringComparison.Ordinal))
                      .Select(op => double.Parse(op.Split(' ')[5], CultureInfo.InvariantCulture)).ToArray();

        // The em of a text whose capitals are `size` high.
        private static double EmOf(double size) => size * 2048 / 1434;

        [Fact]
        public void The_sheet_writes_exactly_its_operators()
        {
            Sheet sheet = TheSheet();
            FontSubset subset = FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet));
            PaperTransform model = sheet.Find("model").Transform;

            // Capitals of 3.5 mm are set at 3.5 x 2048 / 1434 = 4.9986 mm to the em (#1261).
            double em = 3.5 * 2048 / 1434, upm = SegoeUI.UnitsPerEm;
            double down = -SegoeUI.Descent / upm * em, halo = 2 * Dip;

            var expected = new StringBuilder();
            expected.Append("2.834646 0 0 2.834646 0 0 cm\n1 J 1 j\n");

            // Paper space, clipped to the whole A4: the frame, 10 mm inside the A4's edge, thick, solid and black.
            expected.Append("q\n0 0 297 210 re\nW* n\n");
            expected.Append("0.5 w\n[] 0 d\n0 G\n10 10 m\n287 10 l\n287 200 l\n10 200 l\nh\nS\n");
            expected.Append("Q\n");

            // The model viewport, clipped to its rectangle; the restore leaves the state unknown, so it is written again.
            expected.Append("q\n20 20 100 100 re\nW* n\n");

            // The hatch: Hatching.Lines over the viewport's window, each end taken to paper, thin.
            IReadOnlyList<(Point2 From, Point2 To)> lines = Hatching.Lines(Hatch, model.View, model.VisibleWorld(0));
            Assert.True(lines.Count >= 2, "the hatch has lines");
            expected.Append("0.25 w\n[] 0 d\n0 G\n");
            foreach ((Point2 From, Point2 To) segment in lines)
            {
                Point2 a = model.ToPaper(segment.From), b = model.ToPaper(segment.To);
                expected.Append(N(a.X)).Append(' ').Append(N(a.Y)).Append(" m\n").Append(N(b.X)).Append(' ').Append(N(b.Y)).Append(" l\n");
            }
            expected.Append("S\n");

            // The dimension, from (50, 50) to (90, 50) on paper, its line 10 mm below at y = 40. Each extension line starts
            // 2 DIP off its point and runs 6 DIP past the line; each tick reaches 4 DIP along both axes from its end.
            expected.Append("50 ").Append(N(50 - 2 * Dip)).Append(" m\n50 ").Append(N(40 - 6 * Dip)).Append(" l\nS\n");
            expected.Append("90 ").Append(N(50 - 2 * Dip)).Append(" m\n90 ").Append(N(40 - 6 * Dip)).Append(" l\nS\n");
            expected.Append("50 40 m\n90 40 l\nS\n");
            expected.Append(N(50 - 4 * Dip)).Append(' ').Append(N(40 - 4 * Dip)).Append(" m\n")
                    .Append(N(50 + 4 * Dip)).Append(' ').Append(N(40 + 4 * Dip)).Append(" l\nS\n");
            expected.Append(N(90 - 4 * Dip)).Append(' ').Append(N(40 - 4 * Dip)).Append(" m\n")
                    .Append(N(90 + 4 * Dip)).Append(' ').Append(N(40 + 4 * Dip)).Append(" l\nS\n");

            // Its text stands beside the line, 2 DIP above its middle (#1328 part a1): the font's box as wide as its glyphs'
            // advances, its bottom centre 2 DIP over (70, 40), so its baseline the descent above that. It is written last, over
            // a white halo 2 DIP round the digits: from the foot of the 0 to the head of the 2, which ends above the line.
            double width = Advance(subset, "2000", em), baseline = 40 + 2 * Dip + down;
            double left = 70 - width / 2, right = 70 + width / 2;
            double low = baseline + InkOf("2000", em).Lowest - halo, high = baseline + InkOf("2000", em).Highest + halo;
            Assert.True(low > 40 + PrintPalette.ThinMm / 2 + halo, "The halo ends at " + N(low) + ", by the line.");
            expected.Append("1 g\n")
                    .Append(N(left - halo)).Append(' ').Append(N(high)).Append(" m\n")
                    .Append(N(right + halo)).Append(' ').Append(N(high)).Append(" l\n")
                    .Append(N(right + halo)).Append(' ').Append(N(low)).Append(" l\n")
                    .Append(N(left - halo)).Append(' ').Append(N(low)).Append(" l\nh\nf\n");
            expected.Append("0 g\nBT\n/F1 4.9986 Tf\n1 0 0 1 ").Append(N(left)).Append(' ').Append(N(baseline)).Append(" Tm\n<")
                    .Append(Glyphs(subset, "2000")).Append("> Tj\nET\n");

            // The label: its box's bottom left corner on (30, 110), so its baseline the descent above it.
            expected.Append("BT\n/F1 4.9986 Tf\n1 0 0 1 30 ").Append(N(110 + down)).Append(" Tm\n<")
                    .Append(Glyphs(subset, "P1")).Append("> Tj\nET\n");
            expected.Append("Q\n");

            Assert.Equal(expected.ToString(), SheetPdf.Content(sheet, SegoeUI, subset).Text);
        }

        [Fact]
        public void The_file_parses_one_page_of_the_sheet_s_size_with_its_font()
        {
            Sheet sheet = TheSheet();
            byte[] bytes = SheetPdf.Write(sheet, SegoeUI);
            string text = Latin1.GetString(bytes);

            Assert.StartsWith("%PDF-1.7\n", text);
            Assert.EndsWith("%%EOF\n", text);
            Assert.Contains("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n", text);
            Assert.Contains("/Kids [3 0 R] /Count 1", text);
            // A4, 297 × 210 mm, in points.
            Assert.Contains("/MediaBox [0 0 841.8898 595.2756] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R", text);
            Assert.Contains("/Subtype /Type0 /BaseFont /", text);
            Assert.Contains("+" + SheetPdf.FontName + " /Encoding /Identity-H", text);

            // Every object is where the cross-reference table says: the catalog, the tree, the page, its content and the
            // font's five objects.
            int xref = int.Parse(text.Substring(text.LastIndexOf("startxref\n", StringComparison.Ordinal) + 10).Split('\n')[0], CultureInfo.InvariantCulture);
            Assert.Equal("xref\n", text.Substring(xref, 5));
            string[] table = text.Substring(xref + 5).Split('\n');
            Assert.Equal("0 10", table[0]);
            for (int k = 1; k <= 9; k++)
            {
                int offset = int.Parse(table[k + 1].Substring(0, 10), CultureInfo.InvariantCulture);
                Assert.Equal(k + " 0 obj", text.Substring(offset, (k + " 0 obj").Length));
            }
            Assert.Contains("/Size 10 /Root 1 0 R", text);

            // The page's stream inflates to the content SheetPdf writes, with the subset of every text on the sheet.
            Assert.Equal("2000P1", SheetPdf.TextOf(sheet));
            Assert.Equal(ContentOf(sheet), Latin1.GetString(Inflate(StreamOf(bytes, 4))));
        }

        [Fact]
        public void The_same_sheet_makes_the_same_bytes()
            => Assert.Equal(SheetPdf.Write(TheSheet(), SegoeUI), SheetPdf.Write(TheSheet(), SegoeUI));

        [Fact]
        public void A_line_is_cut_at_the_viewport_s_edge_and_dashed_in_millimetres()
        {
            // From (0, 2) to (4, 2) m: the viewport ends at x = 2.5 m, which is 120 mm on paper.
            string content = ContentOf(ModelOnly(Concrete, 1,
                new Polyline(default(EntityRef), new[] { new Point2(0, 2), new Point2(4, 2) }, false, Stroke(Concrete, LineKind.Dashed))));

            // Its dashes end square (0 J), so they print at LinePattern's lengths whatever the width (#1518).
            Assert.Contains("0.25 w\n[" + N(6 * Dip) + " " + N(4 * Dip) + "] 0 d\n0 J\n0 G\n70 110 m\n120 110 l\nS\n", content);
        }

        [Fact]
        public void A_line_wholly_outside_its_viewport_writes_nothing()
        {
            string content = ContentOf(ModelOnly(Concrete, 1,
                new Polyline(default(EntityRef), new[] { new Point2(3, 3), new Point2(4, 4) }, false, Stroke(Concrete))));

            // Only the viewport's clip, saved and restored: no line.
            Assert.Equal("2.834646 0 0 2.834646 0 0 cm\n1 J 1 j\nq\n20 20 100 100 re\nW* n\nQ\n", content);
        }

        [Fact]
        public void Each_line_prints_at_its_role_s_weight()
        {
            string content = ContentOf(ModelOnly(Bars, 1,
                new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Bars)),
                new Polyline(default(EntityRef), new[] { new Point2(0, 1), new Point2(1, 1) }, false, Stroke(Concrete))));

            Assert.Contains("0.5 w\n[] 0 d\n0 G\n70 70 m\n90 70 l\nS\n0.25 w\n70 90 m\n90 90 l\nS\n", content);
        }

        [Fact]
        public void A_whole_arc_at_no_exaggeration_is_written_as_curves()
        {
            // A circle of 1 m round (0, 0): 20 mm round (70, 70), four quarters.
            string content = ContentOf(ModelOnly(Bars, 1,
                new Arc(default(EntityRef), new Point2(0, 0), 1, 0, 2 * Math.PI, Stroke("drawing.hoop"))));

            double k = 4.0 / 3 * Math.Tan(Math.PI / 8) * 20;
            Assert.Contains("0.5 w\n[] 0 d\n0 G\n90 70 m\n90 " + N(70 + k) + " " + N(70 + k) + " 90 70 90 c\n", content);
            Assert.Equal(4, Count(content, " c\n"));
            Assert.Contains(" c\nh\nS\n", content);
        }

        [Fact]
        public void An_arc_cut_by_its_viewport_or_exaggerated_is_written_as_chords()
        {
            string cut = ContentOf(ModelOnly(Bars, 1,
                new Arc(default(EntityRef), new Point2(0, 0), 3, 0, Math.PI, Stroke(Bars))));
            string exaggerated = ContentOf(ModelOnly(Bars, 2,
                new Arc(default(EntityRef), new Point2(0, 0), 0.5, 0, Math.PI, Stroke(Bars))));

            foreach (string content in new[] { cut, exaggerated })
            {
                Assert.DoesNotContain(" c\n", content);
                Assert.True(Count(content, " l\n") > 4, "chords");
            }

            // No chord of the cut arc passes the viewport's rectangle.
            foreach (string line in cut.Split('\n').Where(l => l.EndsWith(" l", StringComparison.Ordinal) || l.EndsWith(" m", StringComparison.Ordinal)))
            {
                string[] xy = line.Split(' ');
                Assert.True(ModelPaper.Inflate(1e-4, 1e-4).Contains(new Point2(double.Parse(xy[0], CultureInfo.InvariantCulture), double.Parse(xy[1], CultureInfo.InvariantCulture))), line);
            }
        }

        [Fact]
        public void A_whole_circle_as_chords_is_closed_once_without_its_first_point_again()
        {
            // Exaggerated, so its chords: each one a line from the last, the path closed by h, not by a line back to the start.
            Sheet sheet = ModelOnly(Bars, 2, new Arc(default(EntityRef), new Point2(0, 0), 0.5, 0, 2 * Math.PI, Stroke(Bars)));
            PaperTransform paper = sheet.Find("model").Transform;
            IReadOnlyList<Point2> chords = Flattening.Arc(new Point2(0, 0), 0.5, 0, 2 * Math.PI, paper.View, paper.VisibleWorld(0), SheetPdf.ChordToleranceMm);

            string content = ContentOf(sheet);
            string path = content.Substring(content.IndexOf(" m\n", StringComparison.Ordinal));

            Assert.Equal(chords[0], chords[chords.Count - 1]);
            Assert.Equal(chords.Count - 2, Count(content, " l\n"));
            Assert.EndsWith(" l\nh\nS\nQ\n", content);
            Assert.Equal(1, Count(content, " m\n"));
            Assert.DoesNotContain(" c\n", path);
        }
        [Fact]
        public void A_solid_fill_is_its_colour_at_the_fill_opacity_and_the_concrete_s_white_is_left_to_the_paper()
        {
            string bar = ContentOf(ModelOnly(Bars, 1,
                new Polygon(default(EntityRef), Square(0, 0, 1, 1), new[] { (IReadOnlyList<Point2>)Square(0.25, 0.25, 0.75, 0.75) }, Bars, null)));
            string concrete = ContentOf(ModelOnly(Concrete, 1,
                new Polygon(default(EntityRef), Square(0, 0, 1, 1), null, DrawingRoles.ConcreteArea, Stroke(Concrete))));

            Assert.Contains("q\n/A0 gs\n0 g\n70 70 m\n90 70 l\n90 90 l\n70 90 l\nh\n75 75 m\n85 75 l\n85 85 l\n75 85 l\nh\nf*\nQ\n", bar);
            Assert.DoesNotContain("gs", concrete);
            Assert.DoesNotContain(" g\n", concrete);
            Assert.Contains("0.25 w\n[] 0 d\n0 G\n70 70 m\n90 70 l\n90 90 l\n70 90 l\nh\nS\n", concrete);
        }

        [Fact]
        public void A_fill_cut_by_its_viewport_is_filled_inside_it()
        {
            string content = ContentOf(ModelOnly(Bars, 1,
                new Polygon(default(EntityRef), Square(2, 2, 4, 4), null, Bars, null)));

            // The square from 110 to 160 mm keeps its corner inside the viewport, from 110 to 120: one closed loop of the
            // four corners, in the order the clip gives them.
            string fill = content.Substring(content.IndexOf("/A0 gs\n0 g\n", StringComparison.Ordinal) + "/A0 gs\n0 g\n".Length);
            string[] path = fill.Substring(0, fill.IndexOf("h\nf*\n", StringComparison.Ordinal)).TrimEnd('\n').Split('\n');
            Assert.Equal(4, path.Length);
            Assert.EndsWith(" m", path[0]);
            Assert.All(path.Skip(1), op => Assert.EndsWith(" l", op));
            Assert.Equal(new[] { "110 110", "110 120", "120 110", "120 120" }, path.Select(op => op.Substring(0, op.Length - 2)).OrderBy(p => p, StringComparer.Ordinal));
            Assert.EndsWith("h\nf*\nQ\nQ\n", content);
        }

        [Fact]
        public void A_solid_fill_lets_what_is_under_it_show_through_its_wash()
        {
            // A line under a filled square: the line is stroked first, then the square washed over it at the fill opacity.
            Sheet sheet = ModelOnly(Bars, 1,
                new Polyline(default(EntityRef), new[] { new Point2(-1, 0.5), new Point2(2, 0.5) }, false, Stroke(Bars)),
                new Polygon(default(EntityRef), Square(0, 0, 1, 1), null, Bars, null));

            string content = ContentOf(sheet);
            byte[] bytes = SheetPdf.Write(sheet, SegoeUI);

            Assert.True(content.IndexOf("50 80 m", StringComparison.Ordinal) < content.IndexOf("q\n/A0 gs\n", StringComparison.Ordinal));
            Assert.Contains("/ExtGState << /A0 << /ca 0.35 >> >>", Latin1.GetString(bytes));
        }

        [Fact]
        public void Each_viewport_is_clipped_to_its_rectangle_so_a_halo_never_covers_the_sheet_round_it()
        {
            // A dimension whose points lie inside the viewport, its line and text 10 mm below its bottom edge at y = 20 mm.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Dimension(default(EntityRef), new Point2(-1, -2.4), new Point2(1, -2.4), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions));

            string content = ContentOf(sheet);

            Assert.StartsWith("2.834646 0 0 2.834646 0 0 cm\n1 J 1 j\nq\n20 20 100 100 re\nW* n\n", content);
            Assert.Contains("1 g\n", content);
            // The text and its halo inside the one clip, before its restore: the text is the last the viewport writes.
            Assert.EndsWith("ET\nQ\n", content);
            Assert.Equal(1, Count(content, "q\n"));
        }

        [Fact]
        public void A_dimensions_text_placed_away_keeps_the_parts_order_so_its_leader_is_under_its_halo()
        {
            // The dimension from (50, 50) to (90, 50) on paper, its line 10 mm below at y = 40, and its text placed at
            // (0, 0.5) m, (70, 80) on paper, over a leader from the middle of the line up to there. The leader is stroked
            // after the dimension's lines and before the text's halo and its glyphs.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), -0.5, "2000", 3.5, SizeUnit.Paper, new Point2(0, 0.5), Dimensions));
            string content = ContentOf(sheet);

            const string line = "50 40 m\n90 40 l\nS\n", leader = "70 40 m\n70 80 l\nS\n";
            int stroked = Find(content, leader);
            Assert.True(Find(content, line) < stroked, "The leader is stroked before the dimension's line.");
            Assert.True(stroked < Find(content, "h\nf\n"), "The text's halo is painted before the leader is stroked.");
            Assert.True(stroked < Find(content, "BT\n"), "The text is written before the leader is stroked.");
        }

        [Theory]
        [InlineData("(100)")]
        [InlineData("2000")]
        public void A_text_placed_on_its_leader_leaves_it_whole(string text)
        {
            // The line at y = 50 from (50, 50) to (90, 50), and the text at (30, 50): its leader runs level along the foot of
            // the font's box, to its middle. A bracket goes low, so the halo gives its margin up there to clear the leader.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), 0, text, 2.5, SizeUnit.Paper, new Point2(-2, -1), Dimensions));
            string content = ContentOf(sheet);

            Assert.True(Find(content, "70 50 m\n30 50 l\nS\n") < Find(content, "\n1 g\n"), "The leader is stroked over the text.");
            double low = HaloOf(content).Min(corner => corner.Y);
            Assert.True(low >= 50 + PrintPalette.ThinMm / 2 - 1e-4, "The halo of " + text + " ends at " + N(low) + ", on its leader.");
            double lowest = Baselines(content).Single() + InkOf(text, EmOf(2.5)).Lowest;
            Assert.True(low < lowest, "The halo cuts a letter.");
            // It gives up no more than that: there is no tick here.
            Assert.Equal(N(Math.Max(lowest - 2 * Dip, 50 + PrintPalette.ThinMm / 2)), N(low));
        }

        [Theory]
        [InlineData("75", DimensionTextSide.Above, 2.5)]
        [InlineData("(g@,)", DimensionTextSide.Above, 1.8)]
        [InlineData("(g@,)", DimensionTextSide.Above, 2.5)]
        [InlineData("(g@,)", DimensionTextSide.Above, 3.5)]
        [InlineData("75", DimensionTextSide.Below, 2.5)]
        [InlineData("\u01FA", DimensionTextSide.Below, 1.8)]      // an A with a ring and an acute, near the font's ascent
        [InlineData("\u067E", DimensionTextSide.Above, 2.5)]      // an Arabic letter whose dots go under the font's descent
        public void A_dimensions_halo_covers_its_letters_whole_and_leaves_its_line_whole(string text, DimensionTextSide side, double size)
        {
            // The line at y = 40, its ink half of 0.25 mm each way. Under a "g" the halo's margin alone would reach it.
            string content = ContentOf(ModelOnly(Dimensions, 1,
                new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), -0.5, text, size, SizeUnit.Paper, null, Dimensions, side)));
            Point2[] halo = HaloOf(content);
            double low = halo.Min(corner => corner.Y), high = halo.Max(corner => corner.Y), baseline = Baselines(content).Single();
            (double lowest, double highest) = InkOf(VisualText.Of(text), EmOf(size));

            Assert.True(Find(content, "50 40 m\n90 40 l\nS\n") < Find(content, "\n1 g\n"), "The line is stroked over the text.");
            if (side == DimensionTextSide.Above) Assert.True(low > 40 + PrintPalette.ThinMm / 2, "The halo reaches the line: it ends at " + N(low) + ".");
            else Assert.True(high < 40 - PrintPalette.ThinMm / 2, "The halo reaches the line: it starts at " + N(high) + ".");
            Assert.True(low <= baseline + lowest + 1e-4 && high >= baseline + highest - 1e-4, "The halo leaves a part of a letter out.");
            // On its other side the halo keeps its whole margin.
            double whole = side == DimensionTextSide.Above ? baseline + highest + 2 * Dip - high : low - (baseline + lowest - 2 * Dip);
            Assert.InRange(whole, -1e-3, 1e-3);
        }

        [Theory]
        [InlineData("75", 3.5, DimensionTextSide.Above)]
        [InlineData("00", 2.5, DimensionTextSide.Above)]
        [InlineData("\u00C5", 2.5, DimensionTextSide.Below)]     // an A with a ring, whose margin would reach a tick over it
        public void A_short_dimensions_lines_are_behind_its_text_and_its_ticks_are_whole(string text, double size, DimensionTextSide side)
        {
            // A cover of 75 at 1:20 is 3.75 mm long, shorter than the white of its figure: from (68.125, 40) to (71.875, 40). So a
            // tick's end comes under the white. All five lines are stroked before it (#1344), and it ends clear of both ticks.
            var dimension = new Dimension(default(EntityRef), new Point2(-0.09375, -1), new Point2(0.09375, -1), -0.5, text, size, SizeUnit.Paper, null, Dimensions, side);
            Sheet sheet = ModelOnly(Dimensions, 1, dimension);
            string content = ContentOf(sheet);
            PaperTransform paper = sheet.Find("model").Transform;
            Point2[] halo = HaloOf(content), ticks = TickEnds(dimension.Parts(paper.View), paper);
            double left = halo.Min(corner => corner.X), right = halo.Max(corner => corner.X), low = halo.Min(corner => corner.Y), high = halo.Max(corner => corner.Y);
            double baseline = Baselines(content).Single(), pen = PrintPalette.ThinMm / 2;
            (double lowest, double highest) = InkOf(text, EmOf(size));

            Find(content, "68.125 40 m\n71.875 40 l\nS\n");
            Assert.Equal(5, Count(content, "S\n"));
            Assert.True(content.LastIndexOf("S\n", StringComparison.Ordinal) < Find(content, "\n1 g\n"), "A line is stroked over the text.");
            bool above = side == DimensionTextSide.Above;
            double tip = above ? ticks.Max(end => end.Y) : ticks.Min(end => end.Y);
            Assert.Contains(ticks, end => end.Y == tip && end.X > left && end.X < right);
            if (above) Assert.True(low >= tip + pen - 1e-4, "The halo starts at " + N(low) + ", and a tick ends at " + N(tip + pen) + ".");
            else Assert.True(high <= tip - pen + 1e-4, "The halo starts at " + N(high) + ", and a tick ends at " + N(tip - pen) + ".");
            Assert.True(low < baseline + lowest && high > baseline + highest, "The halo leaves a part of a letter out.");
        }

        [Fact]
        public void A_short_arc_dimensions_ticks_are_whole()
        {
            // An arc of 4.3 mm, 30 mm round (70, 70), its text standing on its top at (70, 100): the white is wider than the arc is
            // long, and starts clear of the ends of both ticks.
            const double half = 0.0717;
            var dimension = new ArcDimension(new EntityRef("pile", "P1"), new Point2(0, 0), 1, Math.PI / 2 - half, 2 * half, 0.5, "00", 2.5, SizeUnit.Paper, Dimensions);
            Sheet sheet = ModelOnly(Dimensions, 1, dimension);
            string content = ContentOf(sheet);
            PaperTransform paper = sheet.Find("model").Transform;
            Point2[] halo = HaloOf(content), ticks = TickEnds(dimension.Parts(paper.View), paper);

            Assert.Equal(5, Count(content, "S\n"));
            Assert.True(content.LastIndexOf("S\n", StringComparison.Ordinal) < Find(content, "\n1 g\n"), "A line is stroked over the text.");
            Point2 tip = ticks.OrderBy(end => end.Y).Last();
            Assert.InRange(tip.X, halo.Min(corner => corner.X), halo.Max(corner => corner.X));
            double low = halo.Min(corner => corner.Y);
            Assert.True(low >= tip.Y + PrintPalette.ThinMm / 2 - 1e-4, "The halo starts at " + N(low) + ", and a tick ends at " + N(tip.Y + PrintPalette.ThinMm / 2) + ".");
        }

        // The ends of a dimension's two ticks on paper: the two parts before its text.
        private static Point2[] TickEnds(IReadOnlyList<Primitive> parts, PaperTransform paper)
            => parts.Skip(parts.Count - 3).Take(2).SelectMany(tick => Assert.IsType<Polyline>(tick).Points).Select(paper.ToPaper).ToArray();

        [Fact]
        public void A_halo_covers_the_gap_between_two_letters()
        {
            // A line straight down through the gap between the 7 and the 5: under the halo it does not show between them.
            const double size = 3.5;
            FontSubset subset = FontSubset.Of(SegoeUI, "75");
            double em = EmOf(size), gap = 70 - Advance(subset, "75", em) / 2 + Advance(subset, "7", em), x = (gap - 70) / 20;
            string content = ContentOf(ModelOnly(Dimensions, 1,
                new Polyline(default(EntityRef), new[] { new Point2(x, 1), new Point2(x, -1) }, false, Stroke(Dimensions)),
                new Label(default(EntityRef), new Point2(0, 0), "75", size, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions, true)));
            Point2[] halo = HaloOf(content);
            double baseline = Baselines(content).Single();
            (double lowest, double highest) = InkOf("75", em);

            Assert.True(Find(content, N(gap) + " 90 m\n" + N(gap) + " 50 l\nS\n") < Find(content, "\n1 g\n"), "The line is stroked over the text.");
            Assert.Equal(4, halo.Length);
            foreach (double y in new[] { baseline + lowest, baseline + highest })
            {
                Assert.InRange(gap, halo.Min(corner => corner.X) + PrintPalette.ThinMm, halo.Max(corner => corner.X) - PrintPalette.ThinMm);
                Assert.InRange(y, halo.Min(corner => corner.Y), halo.Max(corner => corner.Y));
            }
        }

        [Theory]
        [InlineData("P1\n(g)", 0, 1)]
        [InlineData("\nP1\n \n(g)\n", 1, 3)]     // blank lines, first and last and between
        public void A_halo_goes_from_the_first_lines_letters_to_the_last_ones(string text, int first, int last)
        {
            // The label's box hangs from (70, 70). A plain label has no line of its own beside it, so its halo keeps its whole
            // margin under the "g" too.
            double em = EmOf(3.5), up = SegoeUI.Ascent * em / SegoeUI.UnitsPerEm, pitch = (SegoeUI.Ascent - SegoeUI.Descent) * em / SegoeUI.UnitsPerEm;
            string content = ContentOf(ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), text, 3.5, SizeUnit.Paper, LabelAlignment.TopLeft, 0, Dimensions, true)));
            Point2[] halo = HaloOf(content);

            Assert.Equal(N(70 - up - first * pitch + InkOf("P1", em).Highest + 2 * Dip), N(halo.Max(corner => corner.Y)));
            Assert.Equal(N(70 - up - last * pitch + InkOf("(g)", em).Lowest - 2 * Dip), N(halo.Min(corner => corner.Y)));
        }

        [Theory]
        [InlineData(LabelAlignment.TopLeft, "75\n                    ")]
        [InlineData(LabelAlignment.TopCentre, "                    \n75")]
        [InlineData(LabelAlignment.TopRight, "75\n                    ")]
        public void A_line_of_spaces_does_not_widen_a_halo(LabelAlignment alignment, string text)
        {
            // Twenty spaces are wider than the figure: the halo is as wide as the figure, where the figure stands in the box.
            Sheet sheet = ModelOnly(Dimensions, 1, new Label(default(EntityRef), new Point2(0, 0), text, 3.5, SizeUnit.Paper, alignment, 0, Dimensions, true));
            FontSubset subset = FontSubset.Of(SegoeUI, "75 ");
            string content = SheetPdf.Content(sheet, SegoeUI, subset).Text;
            double em = EmOf(3.5), figure = Advance(subset, "75", em), blank = Advance(subset, new string(' ', 20), em);
            Assert.True(blank > figure + 1);
            double start = 70 - (alignment == LabelAlignment.TopLeft ? 0 : alignment == LabelAlignment.TopCentre ? figure / 2 : figure);

            Find(content, "1 0 0 1 " + N(start) + " ");
            Assert.Equal(N(start - 2 * Dip), N(HaloOf(content).Min(corner => corner.X)));
            Assert.Equal(N(start + figure + 2 * Dip), N(HaloOf(content).Max(corner => corner.X)));
        }

        [Fact]
        public void A_turned_texts_halo_is_turned_with_it()
        {
            // Turned a sixth of a turn about its bottom left corner at (70, 70): the box of the letters, turned the same.
            const double angle = Math.PI / 6;
            double em = EmOf(3.5), down = -SegoeUI.Descent * em / SegoeUI.UnitsPerEm, h = 2 * Dip;
            double width = Advance(FontSubset.Of(SegoeUI, "2000"), "2000", em);
            (double lowest, double highest) = InkOf("2000", em);
            string content = ContentOf(ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "2000", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, angle, Dimensions, true)));

            double low = down + lowest - h, high = down + highest + h;
            string Turned(double x, double y) => N(70 + x * Math.Cos(angle) - y * Math.Sin(angle)) + " " + N(70 + x * Math.Sin(angle) + y * Math.Cos(angle));
            Assert.Contains("1 g\n" + Turned(-h, high) + " m\n" + Turned(width + h, high) + " l\n" + Turned(width + h, low) + " l\n" + Turned(-h, low) + " l\nh\nf\n", content);
        }

        [Fact]
        public void A_text_whose_letters_have_no_outline_has_no_halo()
        {
            // A zero width space is a character, and its glyph draws nothing: it is written, and nothing is filled under it.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "\u200B", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions, true));
            string content = ContentOf(sheet);

            Assert.Equal("\u200B", SheetPdf.TextOf(sheet));
            Assert.Equal(1, Count(content, "> Tj\n"));
            Assert.DoesNotContain("1 g\n", content);
        }

        [Fact]
        public void An_arc_dimension_is_written_as_its_parts()
        {
            // The dimension arc, 30 mm round (70, 70) from -30° to +30°, is one curve of at most a quarter turn, from
            // (95.9808, 55) to (95.9808, 85). The text is written once; two extension lines, the arc and two ticks are
            // stroked, each at the thin width of a dimension's lines, the one width the page writes. The role is a bar's,
            // which prints thick on its own: the arc is not written at its own stroke's weight.
            Sheet sheet = ArcSheet();
            string content = ContentOf(sheet);

            Assert.Equal("1047", SheetPdf.TextOf(sheet));
            Assert.Equal(1, Count(content, "BT\n"));
            Assert.Equal(1, Count(content, " c\n"));
            Assert.Contains(N(70 + 30 * Math.Cos(-Math.PI / 6)) + " 55 m\n", content);
            Assert.Contains(N(70 + 30 * Math.Cos(Math.PI / 6)) + " 85 c\nS\n", content);
            Assert.Equal(5, Count(content, "S\n"));
            Assert.Equal(1, Count(content, " w\n"));
            Assert.Contains("0.25 w\n", content);
            // Drawn with its own stroke instead of the thin one, the arc would be stroked after the lines at its role's
            // thick weight, a second width on the page.
            Assert.Equal(PrintPalette.ThickMm, SamplePrint.Palette.WeightMm(Bars));
            Assert.DoesNotContain(N(PrintPalette.ThickMm) + " w\n", content);
        }

        [Fact]
        public void An_arc_dimensions_text_is_written_after_its_lines_and_its_halo_leaves_the_arc_whole()
        {
            // The text stands outside the arc at its middle, right of (100, 70), reading up. The extension lines, the arc and
            // the ticks are stroked first, so its halo hides what comes behind the figure, and it ends clear of the arc.
            string content = ContentOf(ArcSheet());

            int halo = Find(content, "\n1 g\n"), text = Find(content, "BT\n");
            Assert.Equal(5, Count(content, "S\n"));
            Assert.True(content.LastIndexOf("S\n", StringComparison.Ordinal) < halo, "A line is stroked over the text.");
            Assert.True(halo < text, "The text's halo is painted at " + halo + " and its glyphs at " + text + ".");
            Assert.EndsWith("ET\nQ\n", content);
            double near = HaloOf(content).Min(corner => corner.X);
            Assert.True(near > 100 + PrintPalette.ThinMm / 2, "The halo reaches the arc: it starts at " + N(near) + ".");
        }

        [Fact]
        public void An_arc_dimension_crossing_the_viewport_s_frame_is_written_whole_as_its_lines()
        {
            // The length of an arc of a metre's radius round (2, 0) m, from 0° to 90°, shown on an arc 1.5 m out: it
            // starts at (140, 70) mm, a metre past the viewport's right edge at 2.5 m, 120 mm, and ends at (110, 100),
            // inside. A dimension is written whole when any of it may show, and none of its lines is cut at the frame
            // before the page's own clip: its extension line at 0° runs from (130.5292, 70) to (141.5875, 70), both
            // past the frame. Its arc is written whole as they are, one curve from its start to its end, and not chords
            // cut at the frame.
            Sheet sheet = ModelOnly(Bars, 1, new ArcDimension(new EntityRef("pile", "P1"), new Point2(2, 0), 1, 0, Math.PI / 2, 0.5,
                                                                "1571", 3.5, SizeUnit.Paper, Bars));
            string content = ContentOf(sheet);

            Assert.Equal("1571", SheetPdf.TextOf(sheet));
            Assert.Equal(1, Count(content, " c\n"));
            double k = 4.0 / 3 * Math.Tan(Math.PI / 8) * 30;
            string curve = "140 70 m\n140 " + N(70 + k) + " " + N(110 + k) + " 100 " + N(110 + 30 * Math.Cos(Math.PI / 2)) + " 100 c\nS\n";
            Assert.Contains(curve, content);
            Assert.Contains(N(130 + 2 * Dip) + " 70 m\n" + N(140 + 6 * Dip) + " 70 l\nS\n", content);
        }

        // A sheet of one arc dimension: the length of an arc of a metre's radius turning π/3, to the millimetre, shown on
        // an arc 0.5 m outside it, 30 mm round (70, 70), its text outside that at its middle. Its role is a bar's, which
        // prints thick on its own: a dimension's lines and its arc print thin whatever the role.
        private static Sheet ArcSheet()
            => ModelOnly(Bars, 1, new ArcDimension(new EntityRef("pile", "P1"), new Point2(0, 0), 1, -Math.PI / 6, Math.PI / 3, 0.5,
                                                          "1047", 3.5, SizeUnit.Paper, Bars));

        [Fact]
        public void Text_wholly_outside_its_viewport_is_left_out()
        {
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(5, 0), "OUT", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions),
                new Dimension(default(EntityRef), new Point2(5, 0), new Point2(8, 0), 0.5, "3000", 3.5, SizeUnit.Paper, null, Dimensions));

            Assert.Equal("", SheetPdf.TextOf(sheet));
            Assert.DoesNotContain("BT", ContentOf(sheet));
        }

        [Fact]
        public void What_reaches_into_its_viewport_from_outside_is_written_and_cut_by_the_clip()
        {
            // The viewport ends at 2.5 m (120 mm). A 1.2 m dot centred at 2.6 m spans 110 to 134 mm, and a label anchored at
            // 2.55 m, aligned on its right, runs back over the edge: both show in part on screen, so both are written.
            Sheet sheet = ModelOnly(Bars, 1,
                new Marker(default(EntityRef), new Point2(2.6, 0), MarkerKind.Dot, 1.2, SizeUnit.World, Bars),
                new Label(default(EntityRef), new Point2(2.55, 0), "P1", 3.5, SizeUnit.Paper, LabelAlignment.TopRight, 0, Bars));

            string content = ContentOf(sheet);

            Assert.Equal("P1", SheetPdf.TextOf(sheet));
            Assert.Contains("0 g\n134 70 m\n", content);
            Assert.Contains("BT\n", content);
            Assert.StartsWith("2.834646 0 0 2.834646 0 0 cm\n1 J 1 j\nq\n20 20 100 100 re\nW* n\n", content);
        }

        [Fact]
        public void Each_line_of_a_label_is_written_a_line_below_the_one_before()
        {
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "P1\n\u00D81000", 3.5, SizeUnit.Paper, LabelAlignment.TopLeft, 0, Dimensions));
            const double em = 3.5 * 2048 / 1434;
            double up = SegoeUI.Ascent * em / SegoeUI.UnitsPerEm, line = (SegoeUI.Ascent - SegoeUI.Descent) * em / SegoeUI.UnitsPerEm;

            string content = ContentOf(sheet);

            Assert.Equal("P1\u00D81000", SheetPdf.TextOf(sheet));
            Assert.Equal(2, Count(content, "BT\n"));
            Assert.Contains("1 0 0 1 70 " + N(70 - up) + " Tm\n", content);
            Assert.Contains("1 0 0 1 70 " + N(70 - up - line) + " Tm\n", content);
        }

        [Theory]
        [InlineData(LabelAlignment.TopCentre, 0.5)]
        [InlineData(LabelAlignment.TopRight, 1)]
        public void The_lines_of_a_label_are_aligned_in_its_box_as_the_screen_aligns_them(LabelAlignment alignment, double share)
        {
            // The box is as wide as its longer line, its anchor at (70, 70): the shorter line sits `share` of the gap to the right.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "P1\n\u00D81000", 3.5, SizeUnit.Paper, alignment, 0, Dimensions));
            FontSubset subset = FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet));
            double shortLine = Advance(subset, "P1", 3.5 * 2048 / 1434), longLine = Advance(subset, "\u00D81000", 3.5 * 2048 / 1434), left = 70 - share * longLine;

            string content = SheetPdf.Content(sheet, SegoeUI, subset).Text;

            Assert.Contains("1 0 0 1 " + N(left + share * (longLine - shortLine)) + " ", content);
            Assert.Contains("1 0 0 1 " + N(left) + " ", content);
        }

        [Fact]
        public void A_lone_carriage_return_breaks_a_label_s_line()
        {
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "A\rB", 3.5, SizeUnit.Paper, LabelAlignment.TopLeft, 0, Dimensions));

            Assert.Equal("AB", SheetPdf.TextOf(sheet));
            Assert.Equal(2, Count(ContentOf(sheet), "BT\n"));
            Assert.NotEmpty(SheetPdf.Write(sheet, SegoeUI));
        }
        [Fact]
        public void A_turned_label_writes_its_paper_angle()
        {
            // 45° in the scene, drawn at an exaggeration of 2: atan(2) on paper.
            string content = ContentOf(ModelOnly(Dimensions, 2,
                new Label(default(EntityRef), new Point2(0, 0), "A", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, Math.PI / 4, Dimensions)));
            double angle = Math.Atan(2);

            Assert.Contains("\n" + N(Math.Cos(angle)) + " " + N(Math.Sin(angle)) + " " + N(-Math.Sin(angle)) + " " + N(Math.Cos(angle)) + " ", content);
        }

        [Fact]
        public void Markers_and_symbols_are_drawn_whole_in_black()
        {
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Marker(default(EntityRef), new Point2(0, 0), MarkerKind.Cross, 2, SizeUnit.Paper, Dimensions),
                new Marker(default(EntityRef), new Point2(1, 0), MarkerKind.Dot, 2, SizeUnit.Paper, Dimensions),
                new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(-2, -2), 40),
                new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(-2, 2), 40));
            double s = 40 * Dip;

            string content = ContentOf(sheet);

            Assert.Contains("0.25 w\n[] 0 d\n0 G\n69 70 m\n71 70 l\n70 69 m\n70 71 l\nS\n", content);
            Assert.Contains("0 g\n91 70 m\n", content);
            Assert.Contains(" c\nh\nf\n", content);
            // A ring: a closed circle of four curves, stroked at the role's weight.
            string ring = ContentOf(ModelOnly(Dimensions, 1, new Marker(default(EntityRef), new Point2(0, 0), MarkerKind.Ring, 2, SizeUnit.Paper, Dimensions)));
            Assert.Contains("0.25 w\n[] 0 d\n0 G\n71 70 m\n", ring);
            Assert.Equal(4, Count(ring, " c\n"));
            Assert.Contains(" c\nh\nS\n", ring);
            Assert.DoesNotContain(" f\n", ring);
            // The north arrow's head, its tip half its size above the anchor (30, 30).
            Assert.Contains("30 " + N(30 + s / 2) + " m\n" + N(30 + s / 4) + " " + N(30 - s / 2) + " l\n30 " + N(30 - s / 4) + " l\n"
                            + N(30 - s / 4) + " " + N(30 - s / 2) + " l\nh\nf\n", content);
            // The scale bar says how many metres of the scene its length is: 40 DIP at 20 mm a metre.
            string metres = Math.Round(s / 20, 3, MidpointRounding.AwayFromZero).ToString("0.###", CultureInfo.InvariantCulture) + " m";
            Assert.Equal("N" + metres, SheetPdf.TextOf(sheet));
            Assert.Contains("30 110 m\n" + N(30 + s) + " 110 l\n", content);
            // The screen's proportions (#1257): the N's em 0.4 of the size; the scale bar's ticks s/6 each way, its text's
            // em s/3, and that text's bottom (the baseline less the descent) s/6 above the line.
            Assert.Contains("/F1 " + N(s * 0.4) + " Tf\n", content);
            Assert.Contains("30 " + N(110 - s / 6) + " m\n30 " + N(110 + s / 6) + " l\n", content);
            Assert.Contains("/F1 " + N(s / 3) + " Tf\n", content);
            Assert.Contains(" " + N(110 + s / 6 - (double)SegoeUI.Descent / SegoeUI.UnitsPerEm * (s / 3)) + " Tm\n", content);
        }

        [Fact]
        public void A_sheet_s_viewports_are_drawn_in_order()
        {
            string content = ContentOf(TheSheet());

            Assert.True(content.IndexOf("10 10 m", StringComparison.Ordinal) < content.IndexOf("50 40 m", StringComparison.Ordinal));
        }

        [Fact]
        public void What_is_missing_is_refused()
        {
            Sheet sheet = TheSheet();
            FontSubset subset = FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet));

            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => SheetPdf.TextOf(null)).ParamName);
            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => SheetPdf.Write(null, SegoeUI)).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => SheetPdf.Write(sheet, null)).ParamName);
            Assert.Equal("sheet", Assert.Throws<ArgumentNullException>(() => SheetPdf.Content(null, SegoeUI, subset)).ParamName);
            Assert.Equal("font", Assert.Throws<ArgumentNullException>(() => SheetPdf.Content(sheet, null, subset)).ParamName);
            Assert.Equal("subset", Assert.Throws<ArgumentNullException>(() => SheetPdf.Content(sheet, SegoeUI, null)).ParamName);
            // A subset made without the sheet's text cannot write it.
            Assert.Throws<ArgumentException>(() => SheetPdf.Content(sheet, SegoeUI, FontSubset.Of(SegoeUI, "2")));
        }

        private static int Count(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + 1, StringComparison.Ordinal)) count++;
            return count;
        }

        // Object k's zlib stream: the bytes between its "stream\n" and "\nendstream", read as #1119's tests read it.
        private static byte[] StreamOf(byte[] bytes, int k)
        {
            string text = Latin1.GetString(bytes);
            int at = text.IndexOf("\n" + k + " 0 obj\n", StringComparison.Ordinal);
            int start = text.IndexOf("stream\n", at, StringComparison.Ordinal) + "stream\n".Length;
            int end = text.IndexOf("\nendstream", start, StringComparison.Ordinal);
            return bytes.Skip(start).Take(end - start).ToArray();
        }

        // A zlib stream without its wrapper: 2 bytes of header before and an Adler-32 of 4 bytes after.
        private static byte[] Inflate(byte[] zlib)
        {
            using (var deflate = new DeflateStream(new MemoryStream(zlib, 2, zlib.Length - 6), CompressionMode.Decompress))
            using (var plain = new MemoryStream())
            {
                deflate.CopyTo(plain);
                return plain.ToArray();
            }
        }
    }
}
