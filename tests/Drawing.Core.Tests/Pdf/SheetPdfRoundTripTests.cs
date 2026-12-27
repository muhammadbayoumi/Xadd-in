using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;
using Xunit;

namespace Platform.Tests.Drawing.Pdf
{
    /// <summary>
    /// The sheet's PDF reopened by a reader that is not ours, PdfPig (#1201, #1106 T7): its page, its size in points, its
    /// embedded Segoe UI subset, and its text read back through the file's ToUnicode map, each letter where the sheet put it.
    /// Nothing opens a window.
    /// </summary>
    public class SheetPdfRoundTripTests
    {
        // The machine's Segoe UI, read from the fonts folder and nowhere else, as SheetPdfTests reads it (#1084).
        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        // U+2212 MINUS SIGN and U+00D8 LATIN CAPITAL LETTER O WITH STROKE, the two letters a hyphen or an "O" must not stand in for.
        private const string Minus = "\x2212", Diameter = "\x00D8";
        private const string DimensionText = Minus + "1.250", LabelText = Diameter + "16";

        private const double PointsPerMm = 72 / 25.4;

        private const string Bars = "drawing.bar", Concrete = "drawing.concrete", Dimensions = "drawing.dimension";

        // The model viewport: 300 × 300 mm at (100, 100) on the A1, 1:50, the scene's (0, 0) at its centre. It shows the
        // scene from -7.5 m to 7.5 m on both axes.
        private static readonly Bounds ModelPaper = new Bounds(100, 100, 400, 400);

        private static Point2[] Square(double x0, double y0, double x1, double y1)
            => new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) };

        private static StrokeStyle Stroke(string role) => new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device);

        private static Layer GridOf(SheetSize size) => SheetFrame.BuildGrid(size, SheetFrame.DefaultMarginMm);

        private static Layer Table() => SheetTable.Build("table", new Point2(600, 120), new[]
        {
            new SheetTableRow(8, new[] { new SheetCell(60, "Mark", LabelAlignment.MiddleLeft), new SheetCell(40, "Bars", LabelAlignment.Centre) }),
            new SheetTableRow(8, new[] { new SheetCell(60, "P1", LabelAlignment.MiddleLeft), new SheetCell(40, "12" + Diameter + "16", LabelAlignment.Centre) }),
        }, 3.5);

        private static Layer Note() => new Layer("note", SheetRoles.Text, new Primitive[]
        {
            new Label(default(EntityRef), new Point2(30, 40), "Dimensions in metres", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, SheetRoles.Text),
        }, 0);

        // The paper space of the A1: the frame, the grid, the table and the note, in that order.
        private static Viewport PaperOf(SheetSize size, params Layer[] layers)
            => Viewport.PaperSpace("paper", new Scene(new Point2(0, 0), layers, 1, "paper"), size);

        // The model viewport: its dimension and label first, so they are its first letters, then every other kind of shape.
        private static Viewport Model()
        {
            var scene = new Scene(new Point2(0, 0), new[]
            {
                new Layer("dims", Dimensions, new Primitive[]
                {
                    new Dimension(default(EntityRef), new Point2(-1, -3), new Point2(1, -3), -0.5, DimensionText, 3.5, SizeUnit.Paper, null, Dimensions),
                    new Label(default(EntityRef), new Point2(0, 3), LabelText, 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions),
                }, 0),
                new Layer("bars", Bars, new Primitive[]
                {
                    new Polyline(default(EntityRef), new[] { new Point2(-5, -5), new Point2(5, -5) }, false, Stroke(Concrete)),
                    new Arc(default(EntityRef), new Point2(0, 0), 2, 0, Math.PI, Stroke(Bars)),
                    new Polygon(default(EntityRef), Square(-6, -6, -5, -5), null, Bars, null),
                    new Polygon(default(EntityRef), Square(5, 5, 6, 6), null, Bars, null, FillPattern.Hatch45),
                    new Marker(default(EntityRef), new Point2(3, 0), MarkerKind.Cross, 2, SizeUnit.Paper, Bars),
                    new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(-6, 5), 40),
                    new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(-6, -6.5), 40),
                }, 1),
            }, 1, "model");
            return new Viewport("model", scene, PaperTransform.AtRatio(ModelPaper, 50, 1, new Point2(0, 0)));
        }

        // The issue's A1: paper space with its frame, grid, table and note, and the 1:50 model viewport.
        private static Sheet TheSheet()
        {
            SheetSize size = SheetSize.A1;
            return new Sheet(size, new[] { PaperOf(size, SheetFrame.Build(size, SheetFrame.DefaultMarginMm), GridOf(size), Table(), Note()), Model() });
        }

        // An empty A3: one paper space viewport with nothing in it.
        private static Sheet EmptyA3() => new Sheet(SheetSize.A3, new[] { PaperOf(SheetSize.A3) });

        private static string NoSpace(string text) => new string(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

        private static Page OnlyPage(PdfDocument document)
        {
            Assert.Equal(1, document.NumberOfPages);
            return document.GetPage(1);
        }

        [Fact]
        public void Reopens_OnePage()
        {
            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(TheSheet(), SegoeUI)))
                Assert.Equal(1, document.NumberOfPages);
        }

        [Theory]
        [InlineData("A1", 841, 594)]
        [InlineData("A3", 420, 297)]
        public void PageSize_IsTheSheetsInPoints(string name, double widthMm, double heightMm)
        {
            Sheet sheet = name == "A1" ? TheSheet() : EmptyA3();
            Assert.Equal(name, sheet.Size.Name);

            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(sheet, SegoeUI)))
            {
                PdfRectangle box = OnlyPage(document).MediaBox.Bounds;
                Assert.Equal(0, box.Left, 2);
                Assert.Equal(0, box.Bottom, 2);
                Assert.InRange(box.Width, widthMm * PointsPerMm - 0.01, widthMm * PointsPerMm + 0.01);
                Assert.InRange(box.Height, heightMm * PointsPerMm - 0.01, heightMm * PointsPerMm + 0.01);
            }
        }

        [Fact]
        public void Font_IsTheEmbeddedSegoeSubset()
        {
            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(TheSheet(), SegoeUI)))
            {
                Page page = OnlyPage(document);
                Assert.NotEmpty(page.Letters);

                // Every letter's font: a six-letter subset tag, then "+SegoeUI".
                foreach (Letter letter in page.Letters)
                {
                    string font = letter.FontName;
                    Assert.EndsWith("+" + SheetPdf.FontName, font);
                    string tag = font.Substring(0, font.Length - SheetPdf.FontName.Length - 1);
                    Assert.Equal(6, tag.Length);
                    Assert.All(tag, c => Assert.InRange(c, 'A', 'Z'));
                }

                // The page's one font, /F1, a Type0 whose descendant's descriptor holds the font file: it is embedded.
                DictionaryToken resources = Dictionary(document, page.Dictionary.Data["Resources"]);
                DictionaryToken fonts = Dictionary(document, resources.Data["Font"]);
                Assert.Equal(new[] { "F1" }, fonts.Data.Keys.ToArray());
                DictionaryToken type0 = Dictionary(document, fonts.Data["F1"]);
                Assert.Equal("Type0", ((NameToken)type0.Data["Subtype"]).Data);
                ArrayToken descendants = (ArrayToken)Resolve(document, type0.Data["DescendantFonts"]);
                DictionaryToken cidFont = Dictionary(document, descendants.Data.Single());
                DictionaryToken descriptor = Dictionary(document, cidFont.Data["FontDescriptor"]);
                Assert.True(descriptor.Data.ContainsKey("FontFile2"), "the descriptor holds FontFile2");
                Assert.IsType<StreamToken>(Resolve(document, descriptor.Data["FontFile2"]));
                Assert.Equal(((NameToken)type0.Data["BaseFont"]).Data, ((NameToken)descriptor.Data["FontName"]).Data);
            }
        }

        [Fact]
        public void Text_ReadsBackEveryTextOf()
        {
            Sheet sheet = TheSheet();
            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(sheet, SegoeUI)))
            {
                string read = string.Concat(OnlyPage(document).Letters.Where(l => l.RenderingMode == TextRenderingMode.Fill).Select(letter => letter.Value));

                Assert.Equal(NoSpace(SheetPdf.TextOf(sheet)), NoSpace(read));
            }
        }

        [Fact]
        public void Text_MinusAndDiameter_ReadBack()
        {
            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(TheSheet(), SegoeUI)))
            {
                string read = string.Concat(OnlyPage(document).Letters.Where(l => l.RenderingMode == TextRenderingMode.Fill).Select(letter => letter.Value));

                Assert.Contains(DimensionText, read);
                Assert.Contains(LabelText, read);
                Assert.Equal('\x2212', DimensionText[0]);
                Assert.Equal('\x00D8', LabelText[0]);
                Assert.DoesNotContain("-1.250", read);
                Assert.DoesNotContain("O16", read);
            }
        }

        [Fact]
        public void Text_SitsInsideItsViewport()
        {
            Sheet sheet = TheSheet();
            SheetSize size = sheet.Size;
            // The letters are in content order: paper space's first (its grid's before its table's and note's), then the
            // model viewport's, its dimension's and label's first.
            int gridCount = SheetPdf.TextOf(new Sheet(size, new[] { PaperOf(size, GridOf(size)) })).Length;
            int paperCount = SheetPdf.TextOf(new Sheet(size, new[] { sheet.Viewports[0] })).Length;
            int viewportCount = DimensionText.Length + LabelText.Length;
            Assert.StartsWith(DimensionText + LabelText, SheetPdf.TextOf(sheet).Substring(paperCount));

            using (PdfDocument document = PdfDocument.Open(SheetPdf.Write(sheet, SegoeUI)))
            {
                // PdfPig exposes both passes of the ActualText span. Only the dimension gets one.
                var raw = OnlyPage(document).Letters;
                Assert.Equal(DimensionText, string.Concat(raw.Where(l => l.RenderingMode == TextRenderingMode.Stroke).Select(l => l.Value)));
                IReadOnlyList<Letter> letters = raw.Where(l => l.RenderingMode == TextRenderingMode.Fill).ToList();
                Assert.Equal(SheetPdf.TextOf(sheet).Length, letters.Count);

                // The dimension's and the label's letters lie inside the viewport's rectangle.
                PdfRectangle viewport = InPoints(sheet.Find("model").Paper);
                IEnumerable<Letter> inViewport = letters.Skip(paperCount).Take(viewportCount).ToList();
                Assert.Equal(DimensionText + LabelText, string.Concat(inViewport.Select(l => l.Value)));
                foreach (Letter letter in inViewport)
                    Assert.True(Inside(letter.GlyphRectangle, viewport, 0.5), letter.Value + " at " + Show(letter.GlyphRectangle));

                // The grid's letters lie in the frame's margin: on the page, and clear of the drawing area inside the frame.
                PdfRectangle page = InPoints(size.Paper), frame = InPoints(SheetFrame.Inside(size, SheetFrame.DefaultMarginMm));
                List<Letter> grid = letters.Take(gridCount).ToList();
                Assert.NotEmpty(grid);
                foreach (Letter letter in grid)
                {
                    PdfRectangle box = letter.GlyphRectangle;
                    Assert.True(Inside(box, page, 0.5), letter.Value + " at " + Show(box));
                    bool clear = box.Right <= frame.Left + 0.5 || box.Left >= frame.Right - 0.5
                              || box.Top <= frame.Bottom + 0.5 || box.Bottom >= frame.Top - 0.5;
                    Assert.True(clear, letter.Value + " at " + Show(box));
                }
            }
        }

        [Fact]
        public void SameSheet_SameBytes()
        {
            byte[] first = SheetPdf.Write(TheSheet(), SegoeUI), second = SheetPdf.Write(TheSheet(), SegoeUI);
            Assert.Equal(first, second);

            using (PdfDocument a = PdfDocument.Open(first))
            using (PdfDocument b = PdfDocument.Open(second))
            {
                Page pa = OnlyPage(a), pb = OnlyPage(b);
                Assert.Equal(pa.MediaBox.Bounds, pb.MediaBox.Bounds);
                Assert.Equal(pa.Letters.Select(Read), pb.Letters.Select(Read));
            }
        }

        private static string Read(Letter letter) => letter.Value + " " + letter.FontName + " " + Show(letter.GlyphRectangle);

        private static PdfRectangle InPoints(Bounds mm)
            => new PdfRectangle(mm.MinX * PointsPerMm, mm.MinY * PointsPerMm, mm.MaxX * PointsPerMm, mm.MaxY * PointsPerMm);

        private static bool Inside(PdfRectangle box, PdfRectangle area, double tolerance)
            => box.Left >= area.Left - tolerance && box.Right <= area.Right + tolerance
            && box.Bottom >= area.Bottom - tolerance && box.Top <= area.Top + tolerance;

        private static string Show(PdfRectangle box)
            => FormattableString.Invariant($"[{box.Left:0.###}, {box.Bottom:0.###}, {box.Right:0.###}, {box.Top:0.###}]");

        // A token, followed through its indirect reference when it is one.
        private static IToken Resolve(PdfDocument document, IToken token)
            => token is IndirectReferenceToken reference ? document.Structure.GetObject(reference.Data).Data : token;

        private static DictionaryToken Dictionary(PdfDocument document, IToken token) => Assert.IsType<DictionaryToken>(Resolve(document, token));
    }
}
