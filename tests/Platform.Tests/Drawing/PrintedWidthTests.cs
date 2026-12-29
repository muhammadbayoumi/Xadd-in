using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;
using Arc = mbi.platform.drawing.Arc;
using Layer = mbi.platform.drawing.Layer;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// A spiral's own width on paper (#1518, the owner's choice D, issuecomment-7963469031). This covers
    /// <see cref="PrintPalette.PrintedMm"/>, and the PDF page, the CAD file and the sheet's scene printing at it. A spiral
    /// sized on paper or at scale prints at its own width. One sized in device pixels, and every other role, prints at
    /// <see cref="PrintPalette.WeightMm"/>. A dashed line's dashes end square on the PDF page, so a wide one keeps its
    /// gaps. Nothing opens a window.
    /// </summary>
    public class PrintedWidthTests
    {
        private const string Spiral = "drawing.spiral", Bars = "drawing.bar", Concrete = "drawing.concrete";

        // The model viewport: 100 × 100 mm at (20, 20), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (70, 70).
        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        // A DIP on paper: 25.4 / 96 mm.
        private const double Dip = 25.4 / 96;

        private static readonly TrueTypeFont SegoeUI = new TrueTypeFont(
            File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf")));

        private static PaperTransform Model(double exaggeration = 1) => PaperTransform.AtRatio(ModelPaper, 50, exaggeration, new Point2(0, 0));

        private static StrokeStyle Stroke(double width, SizeUnit unit, LineKind kind = LineKind.Solid, string role = Spiral)
            => new StrokeStyle(role, kind, width, unit);

        private static Polyline Line(double y, StrokeStyle stroke)
            => new Polyline(default(EntityRef), new[] { new Point2(0, y), new Point2(1, y) }, false, stroke);

        // A sheet of one model viewport at 1:50 holding each layer given.
        private static Sheet ModelOnly(params Layer[] layers) => ModelAt(1, layers);

        // The same, y drawn `exaggeration` times x.
        private static Sheet ModelAt(double exaggeration, params Layer[] layers)
            => new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(new Point2(0, 0), layers, exaggeration, "model"), Model(exaggeration)),
            }, Cad.SamplePrint.Palette);

        private static Layer On(string id, params Primitive[] primitives) => new Layer(id, Spiral, primitives, 0);

        private static string ContentOf(Sheet sheet)
            => SheetPdf.Content(sheet, SegoeUI, FontSubset.Of(SegoeUI, SheetPdf.TextOf(sheet))).Text;

        private static int Count(string text, string part)
        {
            int count = 0;
            for (int at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal)) count++;
            return count;
        }

        private static CadDocument RoundTrip(string format, Sheet sheet)
        {
            var stream = new MemoryStream();
            if (format == "dwg") SheetCad.WriteDwg(stream, sheet);
            else SheetCad.WriteDxf(stream, sheet);
            byte[] bytes = stream.ToArray();
            return format == "dwg" ? DwgReader.Read(new MemoryStream(bytes), null) : DxfReader.Read(new MemoryStream(bytes), null);
        }

        public static IEnumerable<object[]> Formats => new[] { new object[] { "dwg" }, new object[] { "dxf" } };

        [Fact]
        public void A_spiral_sized_on_paper_prints_at_its_own_width()
        {
            // The elevation's helix on sheet 2, and a detail's H12 at 1:10, front and back (#1518 D).
            Assert.Equal(0.35, Cad.SamplePrint.Palette.PrintedMm(Stroke(0.35, SizeUnit.Paper), Model()), 12);
            Assert.Equal(1.2, Cad.SamplePrint.Palette.PrintedMm(Stroke(1.2, SizeUnit.Paper), Model()), 12);
            Assert.Equal(0.84, Cad.SamplePrint.Palette.PrintedMm(Stroke(0.84, SizeUnit.Paper, LineKind.Dashed), Model()), 12);
        }

        [Fact]
        public void A_spiral_sized_at_scale_prints_at_its_width_at_the_scale_across()
        {
            // 12 mm at 1:50 is 0.24 mm of paper. An exaggeration stretches the height, not the width across.
            Assert.Equal(0.24, Cad.SamplePrint.Palette.PrintedMm(Stroke(0.012, SizeUnit.World), Model()), 12);
            Assert.Equal(0.24, Cad.SamplePrint.Palette.PrintedMm(Stroke(0.012, SizeUnit.World), Model(3)), 12);
        }

        [Fact]
        public void A_spiral_sized_for_the_screen_prints_at_its_role_s_weight()
        {
            // A section's cut spiral, 1.4 DIP on screen, prints thick, as #1106 Q1 prints the reinforcement.
            Assert.Equal(PrintPalette.ThickMm, Cad.SamplePrint.Palette.WeightMm(Spiral));
            Assert.Equal(PrintPalette.ThickMm, Cad.SamplePrint.Palette.PrintedMm(Stroke(1.4, SizeUnit.Device), Model()));
        }

        [Fact]
        public void Every_other_role_prints_at_its_weight_whatever_its_own_width()
        {
            Assert.Equal(PrintPalette.ThickMm, Cad.SamplePrint.Palette.PrintedMm(Stroke(2, SizeUnit.Paper, role: Bars), Model()));
            Assert.Equal(PrintPalette.ThinMm, Cad.SamplePrint.Palette.PrintedMm(Stroke(0.5, SizeUnit.World, role: Concrete), Model()));
            Assert.Equal(PrintPalette.ThinMm, Cad.SamplePrint.Palette.PrintedMm(default(StrokeStyle), Model()));
        }

        [Fact]
        public void PrintedMm_without_a_viewport_s_transform_throws()
            => Assert.Throws<ArgumentNullException>(() => Cad.SamplePrint.Palette.PrintedMm(Stroke(0.35, SizeUnit.Paper), null));

        [Fact]
        public void The_page_strokes_a_spiral_at_its_own_width()
        {
            // In order: the helix's front, solid at 0.35; a detail's back, dashed at 1.12 (an H16's 1.6 × 0.7), its dashes
            // ending square; a whole turn round (0, -1) at 1.2, back to solid and round caps; a section's cut, 1.4 DIP,
            // at the role's 0.5; a bar's line sized on paper, at the bar's 0.5 too.
            string content = ContentOf(ModelOnly(On("spiral",
                Line(0, Stroke(0.35, SizeUnit.Paper)),
                Line(1, Stroke(1.12, SizeUnit.Paper, LineKind.Dashed)),
                new Arc(default(EntityRef), new Point2(0, -1), 0.5, 0, 2 * Math.PI, Stroke(1.2, SizeUnit.Paper)),
                Line(-2, Stroke(1.4, SizeUnit.Device)),
                Line(2, Stroke(2, SizeUnit.Paper, role: Bars)))));

            string dashes = "[" + PdfContent.Number(6 * Dip) + " " + PdfContent.Number(4 * Dip) + "] 0 d\n";
            Assert.Contains("0.35 w\n[] 0 d\n", content);
            Assert.Contains("70 70 m\n90 70 l\nS\n1.12 w\n" + dashes + "0 J\n70 90 m\n90 90 l\nS\n1.2 w\n[] 0 d\n1 J\n", content);
            Assert.Contains("S\n0.5 w\n70 30 m\n90 30 l\nS\n70 110 m\n90 110 l\nS\n", content);
            Assert.DoesNotContain("\n2 w\n", content);
        }

        [Fact]
        public void Each_viewport_starts_with_round_caps_after_a_dashed_line()
        {
            // The restore at the end of a viewport brings back the page's round caps, so the next viewport's solid line
            // writes none, and its dashed line writes square ones again: the page's own 1 J alone, and two 0 J.
            var scene = new Scene(new Point2(0, 0), new[] { On("spiral", Line(0, Stroke(0.84, SizeUnit.Paper, LineKind.Dashed))) }, 1, "model");
            var next = new Scene(new Point2(0, 0), new[] { On("spiral", Line(0, Stroke(1.2, SizeUnit.Paper)), Line(1, Stroke(0.84, SizeUnit.Paper, LineKind.Dashed))) }, 1, "next");
            var sheet = new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", scene, Model()),
                new Viewport("next", next, PaperTransform.AtRatio(new Bounds(130, 20, 230, 120), 50, 1, new Point2(0, 0))),
            }, Cad.SamplePrint.Palette);
            string content = ContentOf(sheet);

            Assert.Equal(1, Count(content, "1 J 1 j\n"));
            Assert.Equal(0, Count(content, "\n1 J\n"));
            Assert.Equal(2, Count(content, "0 J\n"));
            int restore = content.IndexOf("Q\nq\n", StringComparison.Ordinal);
            Assert.True(restore > 0);
            Assert.Contains("1.2 w\n[] 0 d\n0 G\n", content.Substring(restore));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void The_cad_file_carries_a_spiral_s_own_width(string format)
        {
            // Each line on a layer of its own, the spiral's: the layer keeps the role's 0.50, and a line printed at another
            // width carries the nearest standard lineweight itself, as the PDF prints it.
            Sheet sheet = ModelOnly(
                On("helix", Line(0, Stroke(0.35, SizeUnit.Paper))),
                On("back", Line(0.5, Stroke(0.84, SizeUnit.Paper, LineKind.Dashed))),
                On("turn", new Arc(default(EntityRef), new Point2(0, -1), 0.5, 0, 2 * Math.PI, Stroke(1.2, SizeUnit.Paper))),
                On("part", new Arc(default(EntityRef), new Point2(1, -1), 0.5, 0, Math.PI / 2, Stroke(0.35, SizeUnit.Paper))),
                On("scale", Line(1, Stroke(0.012, SizeUnit.World))),
                On("cut", Line(1.5, Stroke(1.4, SizeUnit.Device))));
            CadDocument read = RoundTrip(format, sheet);

            Entity Only(string layerId) => read.Entities.Single(e => e.Layer.Name == SheetCad.LayerName(Cad.SamplePrint.Palette, Spiral, layerId));
            foreach (string id in new[] { "helix", "back", "turn", "part", "scale", "cut" })
            {
                Assert.True(read.Layers.TryGetValue(SheetCad.LayerName(Cad.SamplePrint.Palette, Spiral, id), out ACadSharp.Tables.Layer layer), id);
                Assert.Equal(LineWeightType.W50, layer.LineWeight);
            }

            Assert.Equal(LineWeightType.W35, Assert.IsType<LwPolyline>(Only("helix")).LineWeight);
            Assert.Equal(LineWeightType.W80, Assert.IsType<LwPolyline>(Only("back")).LineWeight);
            Assert.Equal(LineWeightType.W120, Assert.IsType<Circle>(Only("turn")).LineWeight);
            Assert.Equal(LineWeightType.W35, Assert.IsType<ACadSharp.Entities.Arc>(Only("part")).LineWeight);
            Assert.Equal(LineWeightType.W25, Assert.IsType<LwPolyline>(Only("scale")).LineWeight);
            Assert.Equal(LineWeightType.ByLayer, Assert.IsType<LwPolyline>(Only("cut")).LineWeight);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_fill_s_spiral_outline_prints_at_its_own_width_everywhere(string format)
        {
            // A white fill (the concrete's area prints white, so the page writes no fill) outlined by a spiral at 0.84 mm on
            // paper: the page, the CAD file and the sheet's scene each print the outline at 0.84.
            var area = new Polygon(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 1), new Point2(0, 1) }, null,
                                   DrawingPalettes.ConcreteArea, Stroke(0.84, SizeUnit.Paper), FillPattern.Solid);
            Sheet sheet = ModelOnly(On("area", area));

            Assert.Contains("\n0.84 w\n", ContentOf(sheet));
            Entity outline = RoundTrip(format, sheet).Entities.Single(e => e.Layer.Name == SheetCad.LayerName(Cad.SamplePrint.Palette, Spiral, "area") && e is LwPolyline);
            Assert.Equal(LineWeightType.W80, outline.LineWeight);
            List<StrokeStyle> printed = SheetScene.Of(sheet).Layers.SelectMany(layer => layer.Primitives).OfType<Polyline>()
                .Select(line => line.Stroke).Where(s => s.Role == Spiral).ToList();
            Assert.NotEmpty(printed);
            Assert.All(printed, s => Assert.Equal(0.84, s.Width, 12));
        }

        // Each format, with a turn the viewport draws as its chords: whole under an exaggeration of 3, where an arc is no
        // longer round on paper; or at 1:50 unexaggerated, centred 2.4 m right of the middle, so that the viewport's right
        // edge at 2.5 m cuts it.
        public static IEnumerable<object[]> ChordedTurns => Formats.SelectMany(format => new[]
        {
            new object[] { format[0], 3.0, 0.0 },
            new object[] { format[0], 1.0, 2.4 },
        });

        [Theory]
        [MemberData(nameof(ChordedTurns))]
        public void An_arc_drawn_as_its_chords_prints_at_its_own_width_everywhere(string format, double exaggeration, double centreX)
        {
            // A turn of a spiral 1.2 mm wide on paper. The page, the CAD file and the sheet's scene print its chords at
            // 1.2 mm, as they print the whole arc.
            var turn = new Arc(default(EntityRef), new Point2(centreX, 0), 0.5, 0, 2 * Math.PI, Stroke(1.2, SizeUnit.Paper));
            Sheet sheet = ModelAt(exaggeration, On("turn", turn));

            string content = ContentOf(sheet);
            Assert.DoesNotContain(" c\n", content);
            Assert.Contains("\n1.2 w\n", content);

            List<Entity> chords = RoundTrip(format, sheet).Entities.Where(e => e.Layer.Name == SheetCad.LayerName(Cad.SamplePrint.Palette, Spiral, "turn")).ToList();
            Assert.NotEmpty(chords);
            Assert.All(chords, e => Assert.Equal(LineWeightType.W120, Assert.IsType<LwPolyline>(e).LineWeight));

            List<Primitive> drawn = SheetScene.Of(sheet).Layers.SelectMany(layer => layer.Primitives).ToList();
            Assert.DoesNotContain(drawn, p => p is Arc);
            List<StrokeStyle> printed = drawn.OfType<Polyline>().Select(line => line.Stroke).Where(s => s.Role == Spiral).ToList();
            Assert.NotEmpty(printed);
            Assert.All(printed, s => Assert.Equal(1.2, s.Width, 12));
        }

        [Fact]
        public void The_sheet_s_scene_prints_a_spiral_at_its_own_width()
        {
            // The window's sheet view: each stroke at its printed width in the sheet's millimetres.
            Scene scene = SheetScene.Of(ModelOnly(On("spiral",
                Line(0, Stroke(0.35, SizeUnit.Paper)),
                Line(1, Stroke(1.12, SizeUnit.Paper, LineKind.Dashed)),
                new Arc(default(EntityRef), new Point2(0, -1), 0.5, 0, 2 * Math.PI, Stroke(1.2, SizeUnit.Paper)),
                Line(-2, Stroke(1.4, SizeUnit.Device)))));

            List<StrokeStyle> strokes = scene.Layers.SelectMany(layer => layer.Primitives)
                .Select(p => p is Polyline line ? line.Stroke : p is Arc arc ? arc.Stroke : default(StrokeStyle))
                .Where(s => s.Role == Spiral).ToList();
            Assert.Equal(new[] { 0.35, 1.12, 1.2, PrintPalette.ThickMm }, strokes.Select(s => Math.Round(s.Width, 12)));
            Assert.All(strokes, s => Assert.Equal(SizeUnit.World, s.Unit));
            Assert.Equal(new[] { LineKind.Solid, LineKind.Dashed, LineKind.Solid, LineKind.Solid }, strokes.Select(s => s.Kind));
        }
    }
}
