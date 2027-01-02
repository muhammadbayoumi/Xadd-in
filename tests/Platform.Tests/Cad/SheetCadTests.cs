using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using mbi.cad;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;
using Arc = mbi.platform.drawing.Arc;
using Dimension = mbi.platform.drawing.Dimension;
using Label = mbi.platform.drawing.Label;
using Layer = mbi.platform.drawing.Layer;
using Polyline = mbi.platform.drawing.Polyline;
using Viewport = mbi.platform.drawing.Viewport;

namespace Platform.Tests.Cad
{
    internal static class SamplePrint
    {
        internal static readonly PrintPalette Palette = new PrintPalette("T-",
            new[] { "drawing.rail", "drawing.rail.1", "drawing.rail.2", "drawing.hoop", "drawing.coil" }, new[] { "drawing.coil" });
    }

    /// <summary>
    /// SheetCad (#1200, #1106 T4): a sheet written as DWG and as DXF, and read back by ACadSharp's own readers, which
    /// give back its units, layers, lineweights, text style, dimensions, hatches and coordinate-system name. Every file is
    /// written to a <see cref="MemoryStream"/> and read from a new one over its bytes; nothing opens a window.
    /// </summary>
    public class SheetCadTests
    {
        // The model viewport: 200 × 200 mm at (40, 60), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (140, 160).
        private static readonly Bounds ModelPaper = new Bounds(40, 60, 240, 260);
        private const string Bars = "drawing.rail", Concrete = "drawing.concrete", Dimensions = "drawing.dimension";

        public static IEnumerable<object[]> Formats => new[] { new object[] { "dwg" }, new object[] { "dxf" } };

        [Theory]
        [MemberData(nameof(Formats))]
        public void Image_uses_relative_file_and_uniform_pixel_scale(string format)
        {
            using var pixels = new System.Drawing.Bitmap(24, 12);
            using var encoded = new MemoryStream();
            pixels.Save(encoded, System.Drawing.Imaging.ImageFormat.Jpeg);
            var sheet = With(2, new SceneImage(new Bounds(-1, -1, 1, 1), new ImageData(encoded.ToArray())));
            var file = Assert.Single(SheetCad.ImageFiles(sheet));
            var image = Assert.Single(RoundTrip(format, sheet).Entities.OfType<RasterImage>());
            Assert.Equal(@".\" + file.Key, image.Definition.FileName);
            Assert.Equal(encoded.ToArray(), file.Value);
            Assert.Equal(120, image.InsertPoint.X, 6);
            Assert.Equal(150, image.InsertPoint.Y, 6);
            Assert.Equal(40, image.UVector.X * image.Size.X, 6);
            Assert.Equal(20, image.VVector.Y * image.Size.Y, 6);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void Image_boundary_clips_to_viewport_without_changing_pixels(string format)
        {
            var data = new ImageData(Drawing.KindSamples.Png(20, 20));
            var sheet = With(1, new SceneImage(new Bounds(4.5, 4.25, 5.5, 5.25), data));
            var image = Assert.Single(RoundTrip(format, sheet).Entities.OfType<RasterImage>());
            Assert.Equal(data.Bytes, Assert.Single(SheetCad.ImageFiles(sheet)).Value);
            Assert.True(image.ClippingState);
            Assert.True(image.Flags.HasFlag(ImageDisplayFlags.UseClippingBoundary));
            Assert.Equal(ClipMode.Outside, image.ClipMode);
            Assert.Equal(2, image.ClipBoundaryVertices.Count);
            Assert.Equal(-0.5, image.ClipBoundaryVertices[0].X, 6);
            Assert.Equal(4.5, image.ClipBoundaryVertices[0].Y, 6); // the top quarter is cut, and rows count down
            Assert.Equal(9.5, image.ClipBoundaryVertices[1].X, 6);
            Assert.Equal(19.5, image.ClipBoundaryVertices[1].Y, 6);
        }

        [Fact]
        public void Image_files_exclude_hidden_pixels_and_empty_slot_margins()
        {
            var visible = new ImageData(Drawing.KindSamples.Png(4, 4));
            var hidden = new ImageData(Drawing.KindSamples.Png(2, 2));
            var sheet = With(1, new SceneImage(new Bounds(4, 0, 6, 2), visible),
                new SceneImage(new Bounds(6, 0, 7, 1), hidden),
                new SceneImage(new Bounds(4, 0, 9, 1), new ImageData(Drawing.KindSamples.Png(3, 3))));
            Assert.Equal(visible.Bytes, Assert.Single(SheetCad.ImageFiles(sheet)).Value);
            Assert.Single(SheetCad.Build(sheet).Entities.OfType<RasterImage>());
        }

        private static Sheet Sample(double exaggeration = 1)
        {
            SheetSize size = SheetSize.A3;
            var title = SheetTable.Build("sheet.title", new Point2(300, 60), new[]
            {
                new SheetTableRow(8, new[] { new SheetCell(50, "PILE P1", LabelAlignment.MiddleLeft), new SheetCell(50, "1:50", LabelAlignment.Centre) }),
                new SheetTableRow(8, new[] { new SheetCell(100, "{A}\\B", LabelAlignment.MiddleLeft) }),
            }, 3.5);
            var paperScene = new Scene(new Point2(0, 0), new[] { SheetFrame.Build(size, SheetFrame.DefaultMarginMm), title }, 1, "paper");

            var outline = new Layer("outline", Concrete, new Primitive[]
            {
                new Polygon(default(EntityRef), Square(-2, -2, 2, 2), null, DrawingPalettes.ConcreteArea,
                            new StrokeStyle(Concrete, LineKind.Solid, 1, SizeUnit.Device)),
                // A line that runs past the viewport's right edge (x = 5 m) to 8 m: it is cut there.
                new Polyline(default(EntityRef), new[] { new Point2(0, 3), new Point2(8, 3) }, false, new StrokeStyle(Concrete, LineKind.Dashed, 1, SizeUnit.Device)),
            }, 0);
            var bars = new Layer("bars", Bars, new Primitive[]
            {
                new Polyline(default(EntityRef), new[] { new Point2(-1.5, -1.5), new Point2(-1.5, 1.5) }, false, new StrokeStyle(Bars, LineKind.Solid, 2, SizeUnit.Device)),
                new Arc(default(EntityRef), new Point2(0, 0), 1, 0, 2 * Math.PI, new StrokeStyle("drawing.hoop", LineKind.Solid, 2, SizeUnit.Device)),
                new Polygon(default(EntityRef), Square(1, -1, 1.5, 1), null, Bars, null, FillPattern.Hatch45),
            }, 1);
            var notes = new Layer("dims", Dimensions, new Primitive[]
            {
                new Dimension(default(EntityRef), new Point2(-1, -2), new Point2(1, -2), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions),
                new Dimension(default(EntityRef), new Point2(-2, -2), new Point2(-2, 2), 0.5, "4000", 3.5, SizeUnit.Paper, new Point2(-3, 0), Dimensions),
                new Label(default(EntityRef), new Point2(0, 2.5), "P1\nØ1000", 3.5, SizeUnit.Paper, LabelAlignment.BottomCentre, 0, Dimensions, true),
                new Marker(default(EntityRef), new Point2(0, 0), MarkerKind.Cross, 2, SizeUnit.Paper, Dimensions),
                new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(4, 4), 40),
            }, 2);
            var model = new Scene(new Point2(0, 0), new[] { outline, bars, notes }, exaggeration, "model");

            return new Sheet(size, new[]
            {
                Viewport.PaperSpace("paper", paperScene, size),
                new Viewport("pile", model, PaperTransform.AtRatio(ModelPaper, 50, exaggeration, new Point2(0, 0))),
            }, SamplePrint.Palette);
        }

        /// <summary>All names and both weights come from this sheet, including its text, dimensions, hatches and line types.</summary>
        [Theory]
        [MemberData(nameof(Formats))]
        public void Names_and_weights_belong_to_the_sheet(string format)
        {
            Sheet sample = Sample();
            var other = new PrintPalette("XY-", new[] { Concrete });
            CadDocument read = RoundTrip(format, new Sheet(sample.Size, sample.Viewports, other));
            Assert.Equal(LineWeightType.W50, read.Layers["XY-drawing.concrete-outline"].LineWeight);
            Assert.Equal(LineWeightType.W25, read.Layers["XY-drawing.rail-bars"].LineWeight);
            Assert.Contains(read.TextStyles, t => t.Name == "XY-Segoe UI");
            Assert.Contains(read.LineTypes, t => t.Name == "XY-DASHED");
            Assert.Contains(read.DimensionStyles, t => t.Name == "XY-DIM-3.5");
            Assert.Contains(read.Entities.OfType<Hatch>(), h => h.Pattern.Name == "XY-HATCH45");
            var names = read.Layers.Select(l => l.Name).Concat(read.TextStyles.Select(t => t.Name))
                .Concat(read.LineTypes.Select(t => t.Name)).Concat(read.DimensionStyles.Select(t => t.Name))
                .Concat(read.Entities.OfType<Hatch>().Select(h => h.Pattern.Name));
            Assert.DoesNotContain(names, name => name.StartsWith("T-", StringComparison.Ordinal));

            CadDocument plain = RoundTrip(format, new Sheet(sample.Size, sample.Viewports, PrintPalette.Default));
            Assert.Equal(LineWeightType.W25, plain.Layers["drawing.rail-bars"].LineWeight);
            Assert.Equal(LineWeightType.W50, plain.Layers["drawing.sheet.frame-sheet.frame"].LineWeight);
        }

        private static Point2[] Square(double x0, double y0, double x1, double y1)
            => new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) };

        private static CadDocument RoundTrip(string format, Sheet sheet, string coordinateSystem = null)
        {
            var stream = new MemoryStream();
            if (format == "dwg") SheetCad.WriteDwg(stream, sheet, coordinateSystem);
            else SheetCad.WriteDxf(stream, sheet, coordinateSystem);
            byte[] bytes = stream.ToArray();
            Assert.True(bytes.Length > 0);
            return format == "dwg" ? DwgReader.Read(new MemoryStream(bytes), null) : DxfReader.Read(new MemoryStream(bytes), null);
        }

        private static IEnumerable<Entity> On(CadDocument document, string role, string layerId)
            => document.Entities.Where(e => e.Layer.Name == SheetCad.LayerName(SamplePrint.Palette, role, layerId));

        [Theory]
        [InlineData(LabelAlignment.TopLeft, 1)]
        [InlineData(LabelAlignment.TopCentre, 1)]
        [InlineData(LabelAlignment.TopRight, 1)]
        [InlineData(LabelAlignment.MiddleLeft, 0)]
        [InlineData(LabelAlignment.Centre, 0)]
        [InlineData(LabelAlignment.MiddleRight, 0)]
        [InlineData(LabelAlignment.BottomLeft, -1)]
        [InlineData(LabelAlignment.BottomCentre, -1)]
        [InlineData(LabelAlignment.BottomRight, -1)]
        public void Letters_stand_where_the_pdfs_do(LabelAlignment alignment, int row)
        {
            // The PDF hangs the font's box, 2210 up and 514 down of 2048 to the em; the capitals are 1434 of it (#1261).
            CadDocument read = RoundTrip("dxf", With(1, new Label(default(EntityRef), new Point2(0, 0), "H", 3.5, SizeUnit.Paper, alignment, 0, Bars)));
            MText text = read.Entities.OfType<MText>().Single();
            double em = 3.5 * 2048 / 1434, boxTop = row == 1 ? 0 : row == 0 ? 2724 / 2048.0 * em / 2 : 2724 / 2048.0 * em;
            double baseline = boxTop - 2210 / 2048.0 * em, middle = baseline + 3.5 / 2;
            double cad = text.InsertPoint.Y - 160 + (row == 1 ? -1.75 : row == 0 ? 0 : 1.75);
            Assert.Equal(middle, cad, 6);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void The_file_is_AC1032_in_millimetres(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            Assert.Equal(CadFormat.Version, read.Header.Version);
            Assert.Equal(UnitsType.Millimeters, read.Header.InsUnits);
            Assert.Equal(4, (int)read.Header.InsUnits);
            Assert.Equal(ACadSharp.Header.MeasurementUnits.Metric, read.Header.MeasurementUnits);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void Each_scene_layer_is_a_layer_at_its_roles_weight(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            var expected = new Dictionary<string, LineWeightType>
            {
                { "T-drawing.sheet.frame-sheet.frame", LineWeightType.W50 },
                { "T-drawing.sheet.table-sheet.title", LineWeightType.W50 },
                { "T-drawing.concrete-outline", LineWeightType.W25 },
                { "T-drawing.rail-bars", LineWeightType.W50 },
                { "T-drawing.dimension-dims", LineWeightType.W25 },
            };
            foreach (KeyValuePair<string, LineWeightType> layer in expected)
            {
                Assert.True(read.Layers.TryGetValue(layer.Key, out ACadSharp.Tables.Layer cad), layer.Key);
                Assert.Equal(layer.Value, cad.LineWeight);
            }

            Assert.Equal(expected.Count, read.Layers.Count(l => l.Name.StartsWith("T-", StringComparison.Ordinal)));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_shape_whose_role_prints_at_another_weight_carries_it(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            // The title table: its border (drawing.sheet.table) takes the layer's thick weight; its rules print thin.
            List<LwPolyline> table = On(read, SheetRoles.TableBorder, "sheet.title").OfType<LwPolyline>().ToList();
            Assert.Single(table, p => p.IsClosed && p.LineWeight == LineWeightType.ByLayer);
            Assert.Equal(2, table.Count(p => !p.IsClosed && p.LineWeight == LineWeightType.W25));
            // The ring on the bars' layer prints thick, as the layer; the hatch on it prints thin.
            Assert.Equal(LineWeightType.ByLayer, On(read, Bars, "bars").OfType<Circle>().Single().LineWeight);
            Assert.Equal(LineWeightType.W25, On(read, Bars, "bars").OfType<Hatch>().Single().LineWeight);
        }

        [Theory]
        [InlineData(0, 4, 2)]
        [InlineData(90, -2, 4)]
        public void A_label_that_stands_off_its_point_is_inserted_there(double degrees, double right, double up)
        {
            // 4 mm across and 2 mm up as the text reads (#1969, 2.34a).
            MText Placed(double across, double above)
            {
                var label = new Label(default(EntityRef), new Point2(0, 0), "OFFSET", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, degrees * Math.PI / 180,
                                      Dimensions, false, across, above);
                var scene = new Scene(new Point2(0, 0), new[] { new Layer("layer", Dimensions, new Primitive[] { label }, 0) }, 1, "model");
                var sheet = new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, PaperTransform.AtRatio(new Bounds(20, 20, 120, 120), 50, 1, new Point2(0, 0))) }, SamplePrint.Palette);
                return Assert.Single(SheetCad.Build(sheet).Entities.OfType<MText>(), t => t.Value == "OFFSET");
            }

            MText with = Placed(4, 2), without = Placed(0, 0);
            Assert.Equal(right, with.InsertPoint.X - without.InsertPoint.X, 9);
            Assert.Equal(up, with.InsertPoint.Y - without.InsertPoint.Y, 9);
        }

        [Fact]
        public void The_default_table_style_has_valid_text_and_alignment_for_both_CAD_writers()
        {
            // ACadSharp's DXF reader does not restore the cell formats. Check the source fields of both writers.
            var document = SheetCad.Build(Sample());
            var table = Assert.Single(document.TableStyles);
            foreach (var cell in new[] { table.TitleCellStyle, table.HeaderCellStyle, table.DataCellStyle })
            {
                Assert.Same(document.TextStyles[TextStyle.DefaultName], cell.TextStyle);
                Assert.Equal(0.18, cell.TextHeight, 9);
                Assert.Equal(TableStyle.CellAlignmentType.MiddleCenter, cell.CellAlignment);
                Assert.Equal((int)cell.CellAlignment, cell.Alignment);
            }
        }

        /// <summary>A bold label takes the bold style, which the drawing holds once and only where a label asks for it (#2912).</summary>
        [Theory]
        [MemberData(nameof(Formats))]
        public void Bold_labels_take_a_style_of_their_own(string format)
        {
            Sheet sample = Sample();
            Label Line(string text) => new Label(default, new Point2(20, 20), text, 5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, SheetRoles.Text);
            Sheet With(params Label[] labels) => new Sheet(sample.Size, new[]
            {
                Viewport.PaperSpace("words", new Scene(default, new[] { new Layer("words", SheetRoles.Text, labels, 0) }, 1, "words"), sample.Size),
            }, sample.Print);

            CadDocument read = RoundTrip(format, With(Line("PLAIN"), Line("FIRST").WithBold(), Line("SECOND").WithBold()));

            Assert.Equal("segoeuib.ttf", Assert.Single(read.TextStyles, s => s.Name == "T-Segoe UI Bold").Filename);
            Assert.Equal(new[] { "FIRST:T-Segoe UI Bold", "PLAIN:T-Segoe UI", "SECOND:T-Segoe UI Bold" },
                         read.Entities.OfType<MText>().Select(t => t.Value + ":" + t.Style.Name).OrderBy(t => t, StringComparer.Ordinal));
            Assert.Equal("T-Segoe UI", read.Header.CurrentTextStyleName);
            Assert.DoesNotContain(RoundTrip(format, With(Line("PLAIN"))).TextStyles, s => s.Name.EndsWith("Bold", StringComparison.Ordinal));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void Text_is_in_the_Segoe_UI_style_at_its_capital_height(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            Assert.True(read.TextStyles.TryGetValue("T-Segoe UI", out TextStyle style));
            Assert.Equal("segoeui.ttf", style.Filename);

            List<MText> texts = read.Entities.OfType<MText>().ToList();
            Assert.NotEmpty(texts);
            Assert.All(texts, t => Assert.Equal("T-Segoe UI", t.Style.Name));
            // AutoCAD AUDIT changes an unset DWG spacing style to AtLeast, the value it reads from a DXF.
            Assert.All(texts, t => Assert.Equal(LineSpacingStyleType.AtLeast, t.LineSpacingStyle));

            MText label = On(read, Dimensions, "dims").OfType<MText>().Single(t => t.Value.StartsWith("P1", StringComparison.Ordinal));
            Assert.Equal("P1\\PØ1000", label.Value);
            // A label's 3.5 mm is its capital-letter height, as ISO 3098-1 measures text (owner, #1200 2026-12-21).
            Assert.Equal(3.5, label.Height, 9);
            Assert.Equal(AttachmentPointType.BottomCenter, label.AttachmentPoint);
            Assert.Equal(140, label.InsertPoint.X, 9);
            // The anchor is the foot of the font's box; an MTEXT stands on its letters' baseline, 514 of the capitals' 1434 units
            // higher (Segoe UI's descent), so that both files print the letters in one place (#1780).
            Assert.Equal(210 + 3.5 * 514 / 1434, label.InsertPoint.Y, 9);
            // Its lines stand the font's own line apart, 2724 units, where an MTEXT's stand 5/3 of its height at a spacing of 1.
            Assert.Equal(2724 / 1434.0 * 3 / 5, label.LineSpacing, 9);

            Assert.Contains(read.Entities.OfType<MText>(), t => t.Value == "\\{A\\}\\\\B");
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimension_is_a_native_DIMENSION_from_its_points_offset_and_text(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            DimensionAligned dimension = On(read, Dimensions, "dims").OfType<DimensionAligned>().Single(d => d.Text == "2000");
            // (-1, -2) and (1, -2) fall at (120, 120) and (160, 120); 0.5 m to the right of them is 10 mm below. The line
            // is on the right, so the two points are written the other way round (ACadSharp's block draws it on the left).
            Assert.Equal(160, dimension.FirstPoint.X, 9);
            Assert.Equal(120, dimension.FirstPoint.Y, 9);
            Assert.Equal(120, dimension.SecondPoint.X, 9);
            Assert.Equal(120, dimension.SecondPoint.Y, 9);
            Assert.Equal(120, dimension.DefinitionPoint.X, 9);
            Assert.Equal(110, dimension.DefinitionPoint.Y, 9);
            Assert.Equal(LineWeightType.ByLayer, dimension.LineWeight);
            // A dimension's 3.5 mm is its text's capital height (owner, #1200 2026-12-21), in the style's name and height.
            Assert.Equal("T-DIM-3.5", dimension.Style.Name);
            Assert.Equal(3.5, dimension.Style.TextHeight, 9);
            Assert.Equal(LineWeightType.W25, dimension.Style.DimensionLineWeight);
            Assert.Equal(LineWeightType.W25, dimension.Style.ExtensionLineWeight);
            Assert.Equal("T-Segoe UI", dimension.Style.Style.Name);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimension_styles_sizes_are_the_drawing_cores(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            // DimensionLayout's own sizes (#1106 -7886163835: the CAD writer uses the shared layout), on paper at 1/96 inch a DIP.
            DimensionStyle style = read.Entities.OfType<DimensionAligned>().Single(d => d.Text == "2000").Style;
            Assert.Equal(DimensionLayout.TickDip * 25.4 / 96, style.TickSize, 9);
            Assert.Equal(DimensionLayout.GapDip * 25.4 / 96, style.ExtensionLineOffset, 9);
            Assert.Equal(DimensionLayout.OvershootDip * 25.4 / 96, style.ExtensionLineExtension, 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimensions_text_side_is_its_styles_vertical_place(string format)
        {
            // Two dimensions of one text height, the text of one above its line and of the other below it (#1328 part a1):
            // two styles, one a height and a side, each saying where its text stands. CAD's above and below are in the
            // text's reading frame, as DimensionTextSide's are.
            Sheet sheet = With(1,
                new Dimension(default(EntityRef), new Point2(-1, -2), new Point2(1, -2), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions,
                              DimensionTextSide.Above),
                new Dimension(default(EntityRef), new Point2(-1, 2), new Point2(1, 2), -0.5, "4000", 3.5, SizeUnit.Paper, null, Dimensions,
                              DimensionTextSide.Below),
                new Dimension(default(EntityRef), new Point2(-1, 0), new Point2(1, 0), 0, "6000", 3.5, SizeUnit.Paper, null, Dimensions,
                              halo: false, lineBreak: 12),
                new Dimension(default(EntityRef), new Point2(0.5, -1), new Point2(0.5, 1), 0, "8000", 3.5, SizeUnit.Paper, null, Dimensions,
                              halo: false, lineBreak: 12));
            CadDocument read = RoundTrip(format, sheet);

            List<DimensionAligned> dimensions = read.Entities.OfType<DimensionAligned>().ToList();
            Assert.Equal(4, dimensions.Count);

            // The text in a break of its line (#2520): a style of its own, the line in two pieces up to the 12 mm break round
            // its middle at (140, 160), and the text's place the letters' middle, 131 of the capitals' 1434 units off the
            // box's, as the font's descent, 514, and what it has over the capitals, 776, differ by twice that.
            DimensionAligned inside = dimensions.Single(d => d.Text == "6000");
            Assert.Equal(("T-DIM-3.5-INSIDE", DimensionTextVerticalAlignment.Centered), (inside.Style.Name, inside.Style.TextVerticalAlignment));
            Assert.Equal(140, inside.TextMiddlePoint.X, 6);
            Assert.Equal(160 - 3.5 * 131 / 1434, inside.TextMiddlePoint.Y, 6);
            var pieces = inside.Block.Entities.OfType<LwPolyline>().Where(l => l.Vertices[0].Location.Y == l.Vertices[1].Location.Y)
                .Select(l => l.Vertices.Select(v => Math.Round(v.Location.X, 6)).OrderBy(x => x).ToArray()).OrderBy(v => v[0]).ToArray();
            Assert.Equal(2, pieces.Length);
            Assert.Equal((134.0, 146.0), (pieces[0][1], pieces[1][0]));
            // Up the sheet the letters read from below, so the same shift is across the line, to its right.
            DimensionAligned upright = dimensions.Single(d => d.Text == "8000");
            Assert.Equal(140 + (140 - pieces[0][0]) / 2 + 3.5 * 131 / 1434, upright.TextMiddlePoint.X, 6);
            Assert.Equal(160, upright.TextMiddlePoint.Y, 6);
            DimensionStyle above = dimensions.Single(d => d.Text == "2000").Style;
            DimensionStyle below = dimensions.Single(d => d.Text == "4000").Style;
            Assert.Equal(DimensionTextVerticalAlignment.Above, above.TextVerticalAlignment);
            Assert.Equal(DimensionTextVerticalAlignment.Below, below.TextVerticalAlignment);
            Assert.Equal("T-DIM-3.5", above.Name);
            Assert.Equal("T-DIM-3.5-BELOW", below.Name);
            Assert.Equal(3.5, above.TextHeight, 9);
            Assert.Equal(3.5, below.TextHeight, 9);
            Assert.Equal(3, read.DimensionStyles.Count(s => s.Name.StartsWith("T-DIM-", StringComparison.Ordinal)));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimensions_block_stands_its_text_where_the_screen_does(string format)
        {
            // Dimensions of one text height, 3.5 mm (#1328 part a1): "2000" as Sample's, its line under its points, so
            // written the other way round; "4000", its line over its points; "6000", its text below its line; and "8000",
            // a line from (70, 140) up to (70, 180) with its text below it, which reads from below and so stands on the
            // line's right. On the screen each text stands Label.HaloDip, 2 DIP, off its line, on the text's side.
            Sheet sheet = With(1,
                new Dimension(default(EntityRef), new Point2(-1, -2), new Point2(1, -2), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions),
                new Dimension(default(EntityRef), new Point2(-1, 2), new Point2(1, 2), 0.5, "4000", 3.5, SizeUnit.Paper, null, Dimensions),
                new Dimension(default(EntityRef), new Point2(-1, 0), new Point2(1, 0), 0.5, "6000", 3.5, SizeUnit.Paper, null, Dimensions,
                              DimensionTextSide.Below),
                new Dimension(default(EntityRef), new Point2(-3, -1), new Point2(-3, 1), 0.5, "8000", 3.5, SizeUnit.Paper, null, Dimensions,
                              DimensionTextSide.Below));
            CadDocument read = RoundTrip(format, sheet);

            // The first three lines lie at y = 110, 210 and 170, their middles at x = 140; the fourth at x = 70, its middle at
            // y = 160. The font's box stands 2 DIP off the line, on its foot over it and from its top under it. The picture's
            // text stands on its letters: their baseline 514 of the capitals' 1434 units over the box's foot, or their capitals
            // 2210 - 1434 = 776 units under its top (#1780). The dimension's own text place, from which a CAD program draws it
            // again, is the letters' middle, half their height, 1.75 mm, further out.
            const double box = 2 * 25.4 / 96, over = box + 3.5 * 514 / 1434, under = box + 3.5 * 776 / 1434, half = 3.5 / 2;
            var expected = new[]
            {
                (Text: "2000", X: 140.0, Y: 110.0, Right: 0, Up: 1, On: AttachmentPointType.BottomCenter),
                (Text: "4000", X: 140.0, Y: 210.0, Right: 0, Up: 1, On: AttachmentPointType.BottomCenter),
                (Text: "6000", X: 140.0, Y: 170.0, Right: 0, Up: -1, On: AttachmentPointType.TopCenter),
                (Text: "8000", X: 70.0, Y: 160.0, Right: 1, Up: 0, On: AttachmentPointType.TopCenter),
            };
            foreach (var (text, x, y, right, up, on) in expected)
            {
                DimensionAligned dimension = read.Entities.OfType<DimensionAligned>().Single(d => d.Text == text);
                MText label = dimension.Block.Entities.OfType<MText>().Single();

                double gap = on == AttachmentPointType.BottomCenter ? over : under;
                Assert.True(dimension.IsTextUserDefinedLocation, text + "'s text is not at the dimension's own place.");
                Assert.Equal(x + right * (gap + half), dimension.TextMiddlePoint.X, 6);
                Assert.Equal(y + up * (gap + half), dimension.TextMiddlePoint.Y, 6);
                Assert.Equal(on, label.AttachmentPoint);
                Assert.Equal(x + right * gap, label.InsertPoint.X, 6);
                Assert.Equal(y + up * gap, label.InsertPoint.Y, 6);
            }
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimension_too_small_for_its_paper_view_is_written_without_a_text_place_of_its_own(string format)
        {
            // At 1:1,000,000,000 a millimetre of paper is a million metres, so an extension line's 6 DIP past the dimension
            // line, 1.6e6 m, would pass the scene's edge for a dimension 5e5 m inside it: the layout lays out nothing, on
            // paper as on the screen (#1208), and there is no text box whose middle could be the text's place. The dimension
            // is still written, a native one, and its text is left where a CAD program puts it when it draws it.
            var dimension = new Dimension(default(EntityRef), new Point2(9.99e8, 0), new Point2(9.995e8, 0), 0.5, "500", 3.5, SizeUnit.Paper, null, Bars);
            var model = new Scene(new Point2(0, 0), new[] { new Layer("only", Bars, new Primitive[] { dimension }, 0) }, 1, "far");
            var viewport = new Viewport("far", model, new PaperTransform(ModelPaper, 1e-6, 1, new Point2(9.9925e8, 0)));
            Assert.Empty(dimension.Parts(viewport.Transform.View));

            var sheet = new Sheet(SheetSize.A3, new[] { viewport }, SamplePrint.Palette);
            DimensionAligned cad = SheetCad.Build(sheet).Entities.OfType<DimensionAligned>().Single();

            Assert.Equal("500", cad.Text);
            Assert.False(cad.IsTextUserDefinedLocation);
            var read = Assert.Single(RoundTrip(format, sheet).Entities.OfType<DimensionAligned>());
            var text = Assert.Single(read.Block.Entities.OfType<MText>());
            Assert.Equal(LineSpacingStyleType.AtLeast, text.LineSpacingStyle);
        }

        [Fact]
        public void A_dimensions_line_under_an_exaggeration_is_where_DimensionLayout_puts_it()
        {
            // At 2 the scene's (x, y) falls at (140 + 20x, 160 + 40y). From (-2, -2) up to (-2, 2) with 0.5 m to the left,
            // DimensionLayout.Ends gives (-2.5, 2), at (90, 240) on paper: 10 mm left of the points' x = 100.
            DimensionAligned dimension = SheetCad.Build(Sample(2)).Entities.OfType<DimensionAligned>().Single(d => d.Text == "4000");
            Point2 end = DimensionLayout.Ends(new Point2(-2, -2), new Point2(-2, 2), 0.5).B;
            Assert.Equal(140 + 20 * end.X, dimension.DefinitionPoint.X, 9);
            Assert.Equal(90, dimension.DefinitionPoint.X, 9);
            Assert.Equal(100, dimension.FirstPoint.X, 9);
        }

        [Fact]
        public void A_dimensions_block_draws_its_line_where_the_scene_puts_it()
        {
            CadDocument document = SheetCad.Build(Sample());

            // The block's longest line is the dimension line: 40 mm along y = 110 from x = 120 to 160.
            DimensionAligned dimension = document.Entities.OfType<DimensionAligned>().Single(d => d.Text == "2000");
            List<CSMath.XY> line = dimension.Block.Entities.OfType<LwPolyline>().Select(l => l.Vertices.Select(v => v.Location).ToList())
                .OrderByDescending(l => Math.Abs(l[1].X - l[0].X)).First();
            Assert.Equal(110, line[0].Y, 9);
            Assert.Equal(110, line[1].Y, 9);
            Assert.Equal(40, Math.Abs(line[1].X - line[0].X), 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_text_placed_away_hides_its_leader(string format)
        {
            // The leader ends at the text's foot, so it runs up through the text: drawn first, as SheetPdf draws it, it lies under
            // the text's background mask. Drawn last, a "75" reads as "7|5" (#1834's review).
            var dimension = new Dimension(default(EntityRef), new Point2(-2, 2), new Point2(-2, 1.8), -0.5, "75", 3.5, SizeUnit.Paper, new Point2(-2.5, 1), Dimensions);
            List<Entity> block = RoundTrip(format, With(1, dimension)).Entities.OfType<DimensionAligned>().Single(d => d.Text == "75").Block.Entities.ToList();
            Assert.Equal(6, block.OfType<LwPolyline>().Count());          // two extension lines, the line, two ticks and the leader
            Assert.IsType<MText>(block.Last());
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_straight_dimensions_block_is_the_drawing_cores_picture(string format)
        {
            // A level one, 40 mm on paper at y = 210, and a vertical one, 80 mm at x = 90, whose text reads from below (#1780).
            var level = new Dimension(default(EntityRef), new Point2(-1, 2), new Point2(1, 2), 0.5, "A = 2,000", 3.5, SizeUnit.Paper, null, Dimensions);
            var upright = new Dimension(default(EntityRef), new Point2(-2, -2), new Point2(-2, 2), 0.5, "B = 4,000", 3.5, SizeUnit.Paper, null, Dimensions);
            CadDocument read = RoundTrip(format, With(1, level, upright));

            foreach (var (text, a, b, turn) in new[]
            {
                ("A = 2,000", new Point2(120, 210), new Point2(160, 210), 0.0),
                ("B = 4,000", new Point2(90, 120), new Point2(90, 200), Math.PI / 2),
            })
            {
                BlockRecord block = read.Entities.OfType<DimensionAligned>().Single(d => d.Text == text).Block;
                List<(Point2 Start, Point2 End)> lines = block.Entities.OfType<LwPolyline>().Select(l => l.Vertices.Select(v => v.Location).ToList())
                    .Select(v => (new Point2(v[0].X, v[0].Y), new Point2(v[1].X, v[1].Y))).ToList();

                // Two extension lines, the dimension line, a tick at each end, the text, and nothing else.
                Assert.Equal(5, lines.Count);
                Assert.Equal(6, block.Entities.Count);
                // Drawn first, so that the background mask of the text lies under the dimension's own line.
                Assert.IsType<MText>(block.Entities.First());
                foreach (Point2 end in new[] { a, b })
                {
                    // A tick: 45° through the line's end, TickDip along and across, on both sides of it.
                    (Point2 Start, Point2 End) tick = Assert.Single(lines, l => Math.Abs((l.Start.X + l.End.X) / 2 - end.X) < 1e-6
                                                                             && Math.Abs((l.Start.Y + l.End.Y) / 2 - end.Y) < 1e-6);
                    Assert.True(Math.Abs(tick.End.X - tick.Start.X) > 0.5, text + ": the tick has no width.");
                    Assert.Equal(Math.Abs(tick.End.X - tick.Start.X), Math.Abs(tick.End.Y - tick.Start.Y), 6);
                }

                // The text lies along the line, its box 2 DIP off it and its letters the font's descent more, over the level one and left of the upright one.
                MText label = Assert.Single(block.Entities.OfType<MText>());
                double off = 2 * 25.4 / 96 + 3.5 * 514 / 1434;
                Assert.Equal(text, label.Value);
                Assert.Equal(AttachmentPointType.BottomCenter, label.AttachmentPoint);
                Assert.Equal((a.X + b.X) / 2 - off * Math.Sin(turn), label.InsertPoint.X, 6);
                Assert.Equal((a.Y + b.Y) / 2 + off * Math.Cos(turn), label.InsertPoint.Y, 6);
                Assert.Equal(Math.Cos(turn), label.AlignmentPoint.X, 6);
                Assert.Equal(Math.Sin(turn), label.AlignmentPoint.Y, 6);
                Assert.All(block.Entities, e => Assert.True(e.Color.IsByBlock, e.GetType().Name + " is not ByBlock."));
            }
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dashed_polyline_carries_its_dashes_round_its_corners(string format)
        {
            var points = new[] { new Point2(-1, 0), new Point2(0, 0.1), new Point2(1, 0) };
            Polyline Line(LineKind kind, bool closed) => new Polyline(default(EntityRef), points, closed, new StrokeStyle(Bars, kind, 1, SizeUnit.Device));
            CadDocument read = RoundTrip(format, With(1, Line(LineKind.Dashed, false), Line(LineKind.Dashed, true), Line(LineKind.Solid, false)));

            List<LwPolyline> lines = On(read, Bars, "only").OfType<LwPolyline>().ToList();
            Assert.Equal(new[] { true, true, false }, lines.Select(l => l.Flags.HasFlag(LwPolylineFlags.Plinegen)));
            Assert.Equal(new[] { false, true, false }, lines.Select(l => l.IsClosed));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_text_or_line_takes_its_roles_colour_in_print(string format)
        {
            var at = new Point2(0, 0);
            CadDocument read = RoundTrip(format, With(1,
                new Label(default(EntityRef), at, "OWNER", 1.7, SizeUnit.Paper, LabelAlignment.TopLeft, 0, SheetRoles.BlockLabel),
                new Label(default(EntityRef), at, "Client", 2.6, SizeUnit.Paper, LabelAlignment.TopLeft, 0, SheetRoles.Text),
                new Polyline(default(EntityRef), new[] { at, new Point2(1, 0) }, false, new StrokeStyle(SheetRoles.BlockLabel, LineKind.Solid, 1, SizeUnit.Device))));

            // The PDF's gray (#1796); black stays the layer's colour 7, which a CAD program draws white on a dark screen.
            ACadSharp.Color gray = read.Entities.OfType<MText>().Single(t => t.Value == "OWNER").Color;
            Assert.Equal((0x77, 0x77, 0x77), ((int)gray.R, (int)gray.G, (int)gray.B));
            Assert.True(read.Entities.OfType<MText>().Single(t => t.Value == "Client").Color.IsByLayer);
            ACadSharp.Color line = read.Entities.OfType<LwPolyline>().Single().Color;
            Assert.Equal((0x77, 0x77, 0x77), ((int)line.R, (int)line.G, (int)line.B));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_dimensions_text_placed_away_is_at_its_place(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            DimensionAligned dimension = read.Entities.OfType<DimensionAligned>().Single(d => d.Text == "4000");
            // (-2, -2) up to (-2, 2) falls at (100, 120) up to (100, 200); 0.5 m to its left is x = 90; the text at (-3, 0) is at (80, 160).
            Assert.Equal(90, dimension.DefinitionPoint.X, 9);
            Assert.Equal(200, dimension.DefinitionPoint.Y, 9);
            Assert.True(dimension.IsTextUserDefinedLocation);
            Assert.Equal(80, dimension.TextMiddlePoint.X, 9);
            Assert.Equal(160, dimension.TextMiddlePoint.Y, 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void An_arc_dimension_is_a_native_arc_dimension(string format)
        {
            ArcDimension lap = Lap();
            Sheet sheet = With(1, lap);
            PaperTransform paper = sheet.Find("pile").Transform;
            DimensionArc dimension = On(RoundTrip(format, sheet), Bars, "only").OfType<DimensionArc>().Single();

            // The measured arc's centre and its two ends on paper: (140, 160), and 10 mm from it at -π/6 and at π/6.
            Point2 centre = paper.ToPaper(lap.Centre);
            double start = lap.StartAngle, end = start + lap.SweepAngle;
            Point2[] points = { centre, paper.ToPaper(Arc.PointAt(lap.Centre, lap.Radius, start)), paper.ToPaper(Arc.PointAt(lap.Centre, lap.Radius, end)) };
            CSMath.XYZ[] held = { dimension.Center, dimension.FirstPoint, dimension.SecondPoint };
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(points[i].X, held[i].X, 6);
                Assert.Equal(points[i].Y, held[i].Y, 6);
            }

            // The two angles turned into [0, 2π), the smaller end first, as a CAD arc takes them.
            Assert.Equal(start + 2 * Math.PI, dimension.StartAngle, 9);
            Assert.Equal(end, dimension.EndAngle, 9);

            // The text stands outside the dimension arc, 11.8 mm on paper from the centre: its box is
            // Label.HaloDip, 2 DIP, off the arc, and its letters' middle 776 of the capitals' 1434 units and half their height
            // further out, where the box hangs outward as the text
            // reads from below.
            double reach = paper.PaperLength(lap.Radius + lap.Offset, SizeUnit.World);
            double distance = Math.Sqrt(Math.Pow(dimension.TextMiddlePoint.X - centre.X, 2) + Math.Pow(dimension.TextMiddlePoint.Y - centre.Y, 2));
            Assert.True(distance > reach, "The text's middle point is " + distance + " mm from the centre, not outside the dimension arc at " + reach + " mm.");
            Assert.Equal(reach + 2 * 25.4 / 96 + 3.5 * 776 / 1434 + 3.5 / 2, distance, 6);
            Assert.True(dimension.IsTextUserDefinedLocation);

            // The dimension arc runs through its definition point, its middle: 0.59 m out at 0 rad, (151.8, 160) on paper.
            Assert.Equal(centre.X + reach, dimension.DefinitionPoint.X, 6);
            Assert.Equal(centre.Y, dimension.DefinitionPoint.Y, 6);

            Assert.Equal(lap.Text, dimension.Text);
            Assert.Equal("T-DIM-3.5", dimension.Style.Name);
        }

        [Fact]
        public void An_arc_dimensions_block_holds_its_parts()
        {
            BlockRecord block = RoundTrip("dxf", With(1, Lap())).Entities.OfType<DimensionArc>().Single().Block;

            // The extension line at each end of the measured arc, the dimension arc, a tick at each of its ends and the
            // text, and nothing else: ACadSharp does not generate an arc dimension's block, so the writer fills it.
            // ACadSharp's own anonymous dimension block, *D and a number, as a straight dimension's.
            Assert.StartsWith("*D", block.Name, StringComparison.Ordinal);
            Assert.True(block.Flags.HasFlag(ACadSharp.Blocks.BlockTypeFlags.Anonymous));
            Assert.Equal(4, block.Entities.OfType<LwPolyline>().Count());
            // The dimension arc's radius: 0.5 m and the 0.09 m offset, at 20 mm a metre.
            Assert.Equal(11.8, Assert.Single(block.Entities.OfType<ACadSharp.Entities.Arc>()).Radius, 9);
            Assert.Equal(Lap().Text, Assert.Single(block.Entities.OfType<MText>()).Value);
            Assert.IsType<MText>(block.Entities.First());
            Assert.Equal(6, block.Entities.Count);
            // The block's entities print as the dimension does, whatever their scene layer's weight and colour: thin, ByBlock.
            Assert.All(block.Entities, e => Assert.Equal(LineWeightType.W25, e.LineWeight));
            Assert.All(block.Entities, e => Assert.True(e.Color.IsByBlock, e.GetType().Name + " is not ByBlock."));
        }

        [Fact]
        public void An_arc_dimension_under_an_exaggeration_is_written_as_its_parts()
        {
            CadDocument read = RoundTrip("dxf", With(2, Lap()));

            // No native arc dimension: the parts the screen draws as plain entities on the scene layer's CAD layer, the two
            // extension lines, the two ticks and the arc's chords as LWPOLYLINEs, and the one text.
            Assert.Empty(read.Entities.OfType<DimensionArc>());
            List<Entity> parts = On(read, Bars, "only").ToList();
            Assert.Equal(Lap().Text, Assert.Single(parts.OfType<MText>()).Value);
            Assert.Equal(5, parts.OfType<LwPolyline>().Count());
            Assert.Equal(6, parts.Count);
            Assert.Equal(parts.Count, read.Entities.Count());
        }

        [Fact]
        public void A_clockwise_arc_dimension_starts_at_its_smaller_end()
        {
            // The same arc swept the other way, from π/6 turning -π/3: the CAD dimension is the counter-clockwise one.
            var clockwise = new ArcDimension(default(EntityRef), new Point2(0, 0), 0.5, Math.PI / 6, -Math.PI / 3, 0.09,
                                             Lap().Text, 3.5, SizeUnit.Paper, Dimensions);
            DimensionArc dimension = SheetCad.Build(With(1, clockwise)).Entities.OfType<DimensionArc>().Single();
            DimensionArc forward = SheetCad.Build(With(1, Lap())).Entities.OfType<DimensionArc>().Single();

            Assert.Equal(forward.StartAngle, dimension.StartAngle, 9);
            Assert.Equal(forward.EndAngle, dimension.EndAngle, 9);
            Assert.Equal(forward.FirstPoint.Y, dimension.FirstPoint.Y, 9);
            Assert.Equal(forward.SecondPoint.Y, dimension.SecondPoint.Y, 9);
            Assert.Equal(forward.DefinitionPoint.X, dimension.DefinitionPoint.X, 9);
            Assert.Equal(forward.DefinitionPoint.Y, dimension.DefinitionPoint.Y, 9);

            // Its block's arc is the same 60° arc, not the 300° one the other way round.
            ACadSharp.Entities.Arc arc = dimension.Block.Entities.OfType<ACadSharp.Entities.Arc>().Single();
            ACadSharp.Entities.Arc forwardArc = forward.Block.Entities.OfType<ACadSharp.Entities.Arc>().Single();
            Assert.Equal(forwardArc.StartAngle, arc.StartAngle, 9);
            Assert.Equal(forwardArc.EndAngle, arc.EndAngle, 9);
        }

        [Fact]
        public void An_arc_dimension_the_viewport_cuts_is_written_as_its_parts_cut()
        {
            // The lap moved to (4.45, 0): its dimension arc's ends stand at x = 4.96 m, inside the viewport's right edge at
            // 5 m (240 mm on paper), and its middle at 5.04 m, past it. So it is no native dimension, and its arc is cut there.
            var cut = new ArcDimension(default(EntityRef), new Point2(4.45, 0), 0.5, -Math.PI / 6, Math.PI / 3, 0.09,
                                       Lap().Text, 3.5, SizeUnit.Paper, Dimensions);
            CadDocument read = RoundTrip("dxf", With(1, cut));

            Assert.Empty(read.Entities.OfType<DimensionArc>());
            List<LwPolyline> lines = On(read, Bars, "only").OfType<LwPolyline>().ToList();
            Assert.NotEmpty(lines);
            Assert.All(lines.SelectMany(l => l.Vertices), v => Assert.True(v.Location.X <= ModelPaper.MaxX + 1e-9, "a vertex at x = " + v.Location.X));
            // Some part reaches the edge itself: the cut, not a part left out.
            Assert.Contains(lines.SelectMany(l => l.Vertices), v => Math.Abs(v.Location.X - ModelPaper.MaxX) < 1e-6);
        }

        // U+00D8 LATIN CAPITAL LETTER O WITH STROKE, made from its code point: an "O" must not stand in for it.
        private static readonly string Diameter = char.ConvertFromUtf32(0x00D8);

        // The arc dimension of #1371's tests (#1328 part a2): centre (0, 0), radius 0.5 m, from -π/6 turning π/3, its arc
        // 0.09 m outside it, and the module's text at 3.5 mm.
        private static ArcDimension Lap()
            => new ArcDimension(default(EntityRef), new Point2(0, 0), 0.5, -Math.PI / 6, Math.PI / 3, 0.09,
                                "LAP 1200 mm (60" + Diameter + ")", 3.5, SizeUnit.Paper, Dimensions);

        [Theory]
        [MemberData(nameof(Formats))]
        public void Each_fill_is_a_HATCH_of_its_pattern(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            Hatch solid = On(read, Concrete, "outline").OfType<Hatch>().Single();
            Assert.True(solid.IsSolid);
            Assert.Single(solid.Paths);

            Hatch lines = On(read, Bars, "bars").OfType<Hatch>().Single();
            Assert.False(lines.IsSolid);
            Assert.Equal("T-HATCH45", lines.Pattern.Name);
            HatchPattern.Line line = lines.Pattern.Lines.Single();
            Assert.Equal(Math.PI / 4, line.Angle, 9);
            // Polygon.HatchSpacingDip, 6 DIP, square to the lines: 1.5875 mm.
            Assert.Equal(6 * 25.4 / 96, Math.Sqrt(line.Offset.X * line.Offset.X + line.Offset.Y * line.Offset.Y), 9);
            // Square to the lines and up to the left: (-1, 1) times the spacing over √2.
            Assert.Equal(-6 * 25.4 / 96 / Math.Sqrt(2), line.Offset.X, 9);
            Assert.Equal(6 * 25.4 / 96 / Math.Sqrt(2), line.Offset.Y, 9);
            // In phase with the scene's origin, (140, 160) on paper.
            Assert.Equal(140, line.BasePoint.X, 9);
            Assert.Equal(160, line.BasePoint.Y, 9);
            // The area (1, -1)-(1.5, 1) on paper: (160, 140)-(170, 180).
            var corners = ((Hatch.BoundaryPath.Polyline)lines.Paths.Single().Edges.Single()).Vertices;
            Assert.Equal(160, corners.Min(v => v.X), 9);
            Assert.Equal(170, corners.Max(v => v.X), 9);
            Assert.Equal(140, corners.Min(v => v.Y), 9);
            Assert.Equal(180, corners.Max(v => v.Y), 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_solid_fill_is_written_at_the_screens_opacity(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            // Polygon.FillOpacity 0.35: 65 % transparent, read back as the hatch's own value, not ByLayer.
            Hatch solid = On(read, Concrete, "outline").OfType<Hatch>().Single();
            Assert.False(solid.Transparency.IsByLayer);
            Assert.Equal(65, solid.Transparency.Value);
            // A Hatch45 fill is drawn in its role's full colour, and the north arrow's head is opaque: both ByLayer.
            Assert.True(On(read, Bars, "bars").OfType<Hatch>().Single().Transparency.IsByLayer);
            Assert.True(On(read, Dimensions, "dims").OfType<Hatch>().Single().Transparency.IsByLayer);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_hatch_is_its_fill_roles_print_colour(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            DrawingPalette print = PrintPalette.Colours();
            foreach (var fill in new[] { (Role: DrawingPalettes.ConcreteArea, Layer: Concrete, Id: "outline"), (Role: Bars, Layer: Bars, Id: "bars") })
            {
                System.Drawing.Color expected = print.Of(fill.Role);
                ACadSharp.Color colour = On(read, fill.Layer, fill.Id).OfType<Hatch>().Single().Color;
                if (expected.R == 0 && expected.G == 0 && expected.B == 0)
                {
                    Assert.True(colour.IsByLayer, fill.Role);
                }
                else
                {
                    Assert.True(colour.IsTrueColor, fill.Role);
                    Assert.Equal(new[] { expected.R, expected.G, expected.B }, new[] { colour.R, colour.G, colour.B });
                }
            }
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_hatchs_outer_loop_is_external_and_its_holes_are_not(string format)
        {
            var area = new Polygon(default(EntityRef), Square(-2, -2, 2, 2), new IReadOnlyList<Point2>[] { Square(-1, -1, 1, 1) },
                                   Bars, null, FillPattern.Solid);
            Hatch hatch = RoundTrip(format, With(1, area)).Entities.OfType<Hatch>().Single();

            Assert.Equal(2, hatch.Paths.Count);
            Assert.Equal(BoundaryPathFlags.External | BoundaryPathFlags.Polyline, hatch.Paths[0].Flags & (BoundaryPathFlags.External | BoundaryPathFlags.Polyline));
            Assert.Equal(BoundaryPathFlags.Polyline, hatch.Paths[1].Flags & (BoundaryPathFlags.External | BoundaryPathFlags.Polyline));
            Assert.Equal(HatchStyleType.Normal, hatch.Style);
            Assert.Equal(65, hatch.Transparency.Value);

            // Cut by the viewport's right edge, at 5 m, it is as see-through (#1799).
            var cut = new Polygon(default(EntityRef), Square(4, -1, 6, 1), null, Bars, null, FillPattern.Solid);
            Assert.Equal(65, RoundTrip(format, With(1, cut)).Entities.OfType<Hatch>().Single().Transparency.Value);

            // An opaque fill is a solid hatch that hides what is under it (#2953).
            Hatch opaque = RoundTrip(format, With(1, new Polygon(default(EntityRef), Square(-1, -1, 1, 1), null, Bars, null, FillPattern.Opaque))).Entities.OfType<Hatch>().Single();
            Assert.Equal((true, true), (opaque.IsSolid, opaque.Transparency.IsByLayer));
        }

        [Fact]
        public void A_fills_transparency_is_100_less_its_opacity_at_most_90()
        {
            Assert.Equal(65, SheetCad.TransparencyPercent(Polygon.FillOpacity));
            Assert.Equal(0, SheetCad.TransparencyPercent(1));
            Assert.Equal(90, SheetCad.TransparencyPercent(0));
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void Roundoff_at_a_viewport_edge_keeps_anchored_annotations_but_not_those_outside(string format)
        {
            // The viewport runs from -5 to 5 m. Converting paper positions back to metres can miss an edge by one ulp (#1928).
            const double edge = 5.000000000000001, outside = 5.0001;
            Label Note(double x, string text) => new Label(default, new Point2(x, 0), text, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions);
            Dimension Span(double x, string text) => new Dimension(default, new Point2(-x, 1), new Point2(x, 1), 0.5, text, 3.5, SizeUnit.Paper, null, Dimensions);
            Marker Ring(double y) => new Marker(default, new Point2(0, y), MarkerKind.Ring, 2, SizeUnit.Paper, Bars);
            Symbol North(double y) => new Symbol(default, SymbolKind.NorthArrow, new Point2(1, y), 40);
            CadDocument read = RoundTrip(format, With(1, Note(-edge, "EDGE"), Note(-outside, "OUTSIDE"), Span(edge, "A"), Span(outside, "B"),
                                                        Ring(edge), Ring(outside), North(-edge), North(-outside)));

            Assert.Equal(new[] { "EDGE", "N" }, read.Entities.OfType<MText>().Select(t => t.Value).OrderBy(t => t, StringComparer.Ordinal));
            Assert.Equal("A", Assert.Single(read.Entities.OfType<DimensionAligned>()).Text);
            Assert.Equal(ModelPaper.MaxY, Assert.Single(read.Entities.OfType<Circle>()).Center.Y, 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void An_anchor_half_a_millimetre_outside_stays_out_at_a_large_world_origin(string format)
        {
            // Here the next representable world Y is 1 mm away on paper. Growing a world bound can round it up by that much.
            var paper = new PaperTransform(new Bounds(40, 0, 240, 201), 128, 65536, new Point2(0, 9e8));
            var outside = new Point2(0, 9e8 + 101 * Math.Pow(2, -23));
            Assert.Equal(201.5, paper.ToPaper(outside).Y);
            Label Note(Point2 point, string text) => new Label(default, point, text, 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions);
            var notes = new Primitive[] { Note(paper.WorldCentre, "IN"), Note(outside, "OUT") };
            var scene = new Scene(default, new[] { new Layer("notes", Dimensions, notes, 0) }, paper.VerticalExaggeration, "far");
            var sheet = new Sheet(SheetSize.A3, new[] { new Viewport("far", scene, paper) }, SamplePrint.Palette);
            Assert.Equal("IN", Assert.Single(RoundTrip(format, sheet).Entities.OfType<MText>()).Value);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void A_line_past_the_viewport_is_cut_at_its_edge(string format)
        {
            CadDocument read = RoundTrip(format, Sample());

            LwPolyline dashed = On(read, Concrete, "outline").OfType<LwPolyline>().Single(p => p.LineType.Name == "T-DASHED");
            Assert.Equal(140, dashed.Vertices.Min(v => v.Location.X), 9);
            Assert.Equal(ModelPaper.MaxX, dashed.Vertices.Max(v => v.Location.X), 9);
            Assert.True(read.LineTypes.TryGetValue("T-DASHED", out LineType type));
            Assert.Equal((6 + 4) * 25.4 / 96, type.PatternLength, 9);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void The_coordinate_system_is_kept_when_one_is_given(string format)
        {
            CadDocument read = RoundTrip(format, Sample(), "UTM84-38N");

            Assert.True(read.RootDictionary.TryGetEntry(SheetCad.CoordinateSystemKey, out XRecord record));
            XRecord.Entry entry = record.Entries.Single();
            Assert.Equal(SheetCad.CoordinateSystemCode, entry.Code);
            Assert.Equal("UTM84-38N", entry.Value);
        }

        [Theory]
        [MemberData(nameof(Formats))]
        public void No_coordinate_system_is_written_when_none_is_given(string format)
        {
            Assert.False(RoundTrip(format, Sample()).RootDictionary.ContainsKey(SheetCad.CoordinateSystemKey));
            Assert.False(RoundTrip(format, Sample(), " ").RootDictionary.ContainsKey(SheetCad.CoordinateSystemKey));
        }

        [Fact]
        public void A_circle_under_an_exaggeration_is_its_chords()
        {
            CadDocument document = SheetCad.Build(Sample(2));

            Assert.Empty(document.Entities.OfType<Circle>());
            LwPolyline ring = document.Entities.OfType<LwPolyline>().Single(p => p.Layer.Name == "T-drawing.rail-bars" && p.IsClosed);
            // 1 m across at 20 mm a metre, and 2 m up at 40 mm: an ellipse 20 mm by 40 mm about (140, 160).
            Assert.Equal(160, ring.Vertices.Max(v => v.Location.X), 6);
            Assert.Equal(200, ring.Vertices.Max(v => v.Location.Y), 6);
        }

        [Fact]
        public void A_whole_circle_drawn_round_is_a_CIRCLE()
        {
            Circle ring = SheetCad.Build(Sample()).Entities.OfType<Circle>().Single();

            Assert.Equal(140, ring.Center.X, 9);
            Assert.Equal(160, ring.Center.Y, 9);
            Assert.Equal(20, ring.Radius, 9);
        }

        // One model viewport, as Sample's, holding the given primitives on one layer.
        private static Sheet With(double exaggeration, params Primitive[] primitives)
        {
            var model = new Scene(new Point2(0, 0), new[] { new Layer("only", Bars, primitives, 0) }, exaggeration, "model");
            return new Sheet(SheetSize.A3, new[] { new Viewport("pile", model, PaperTransform.AtRatio(ModelPaper, 50, exaggeration, new Point2(0, 0))) }, SamplePrint.Palette);
        }

        // No two neighbouring vertices of a polyline coincide, the last and the first included when it is closed.
        private static void NoVertexRepeats(LwPolyline polyline)
        {
            List<CSMath.XY> points = polyline.Vertices.Select(v => v.Location).ToList();
            int pairs = polyline.IsClosed ? points.Count : points.Count - 1;
            for (int i = 0; i < pairs; i++)
            {
                CSMath.XY a = points[i], b = points[(i + 1) % points.Count];
                Assert.True(Math.Abs(a.X - b.X) > 1e-9 || Math.Abs(a.Y - b.Y) > 1e-9, "vertex " + i + " repeats");
            }
        }

        [Fact]
        public void A_whole_circle_as_chords_repeats_no_vertex()
        {
            LwPolyline chords = SheetCad.Build(With(2, new Arc(default(EntityRef), new Point2(0, 0), 1, 0, 2 * Math.PI,
                                                               new StrokeStyle(Bars, LineKind.Solid, 1, SizeUnit.Device))))
                .Entities.OfType<LwPolyline>().Single();
            Assert.True(chords.IsClosed);
            NoVertexRepeats(chords);
        }

        [Fact]
        public void A_whole_circle_cut_by_the_viewport_through_its_start_repeats_no_vertex()
        {
            // About (4.5, 0.3), starting inside at (3.5, 0.3), (210, 166) on paper: its last chord ends on its first point, joined once.
            List<LwPolyline> pieces = SheetCad.Build(With(1, new Arc(default(EntityRef), new Point2(4.5, 0.3), 1, Math.PI, 2 * Math.PI,
                                                                    new StrokeStyle(Bars, LineKind.Solid, 1, SizeUnit.Device))))
                .Entities.OfType<LwPolyline>().ToList();
            LwPolyline piece = Assert.Single(pieces);
            Assert.False(piece.IsClosed);
            NoVertexRepeats(piece);
            Assert.Equal(1, piece.Vertices.Count(v => Math.Abs(v.Location.X - 210) < 1e-9 && Math.Abs(v.Location.Y - 166) < 1e-9));
        }

        [Fact]
        public void A_whole_circle_cut_by_the_viewport_repeats_no_vertex()
        {
            // About (5, 0), on the viewport's right edge, starting inside at (4, 0): the half inside is one open piece.
            List<LwPolyline> pieces = SheetCad.Build(With(1, new Arc(default(EntityRef), new Point2(5, 0), 1, Math.PI, 2 * Math.PI,
                                                                    new StrokeStyle(Bars, LineKind.Solid, 1, SizeUnit.Device))))
                .Entities.OfType<LwPolyline>().ToList();
            Assert.NotEmpty(pieces);
            Assert.All(pieces, p => Assert.False(p.IsClosed));
            Assert.All(pieces, NoVertexRepeats);
            Assert.Equal(ModelPaper.MaxX, pieces.SelectMany(p => p.Vertices).Max(v => v.Location.X), 9);
        }

        [Fact]
        public void A_north_arrow_takes_the_screens_proportions()
        {
            // The anchor (1, 1) falls at (160, 180); 40 DIP is 40 × 25.4 / 96 mm.
            CadDocument document = SheetCad.Build(With(1, new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(1, 1), 40)));
            double s = 40 * 25.4 / 96;

            var head = ((Hatch.BoundaryPath.Polyline)document.Entities.OfType<Hatch>().Single().Paths.Single().Edges.Single()).Vertices;
            Assert.Equal(SymbolLayout.NorthArrowHead.Length, head.Count);
            for (int i = 0; i < head.Count; i++)
            {
                Assert.Equal(160 + SymbolLayout.NorthArrowHead[i].Across * s, head[i].X, 9);
                Assert.Equal(180 + SymbolLayout.NorthArrowHead[i].Up * s, head[i].Y, 9);
            }

            MText n = document.Entities.OfType<MText>().Single();
            Assert.Equal("N", n.Value);
            Assert.Equal(180 + s / 2 + s * SymbolLayout.NorthEm * 514 / 2048, n.InsertPoint.Y, 9);
            Assert.Equal(s * SymbolLayout.NorthEm * Label.CapHeightPerEm, n.Height, 9);
        }

        [Fact]
        public void A_scale_bar_takes_the_screens_proportions_and_text()
        {
            CadDocument document = SheetCad.Build(With(1, new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(1, 1), 40)));
            double s = 40 * 25.4 / 96;

            List<ACadSharp.Entities.Line> lines = document.Entities.OfType<ACadSharp.Entities.Line>().ToList();
            Assert.Equal(3, lines.Count);
            ACadSharp.Entities.Line tick = lines.Single(l => l.StartPoint.X == 160 && l.EndPoint.X == 160);
            Assert.Equal(180 - s * SymbolLayout.ScaleBarTick, tick.StartPoint.Y, 9);
            Assert.Equal(180 + s * SymbolLayout.ScaleBarTick, tick.EndPoint.Y, 9);

            // 10.583 mm at 20 mm a metre: 0.529 m, as the screen says it.
            MText text = document.Entities.OfType<MText>().Single();
            Assert.Equal(SymbolLayout.ScaleBarText(s / 20), text.Value);
            Assert.Equal("0.529 m", text.Value);
            Assert.Equal(160 + s / 2, text.InsertPoint.X, 9);
            Assert.Equal(180 + s * SymbolLayout.ScaleBarTextLift + s * SymbolLayout.ScaleBarEm * 514 / 2048, text.InsertPoint.Y, 9);
            Assert.Equal(s * SymbolLayout.ScaleBarEm * Label.CapHeightPerEm, text.Height, 9);
        }

        [Fact]
        public void The_screens_scale_bar_text_is_SymbolLayouts()
        {
            var view = new ViewTransform(20, 1, new Point2(0, 0), new System.Drawing.Size(400, 400), 96);
            Assert.Equal(SymbolLayout.ScaleBarText(0.5), SceneRenderer.ScaleBarText(view, 10));
            Assert.Equal("1.234 m", SymbolLayout.ScaleBarText(1.2344));
        }

        [Fact]
        public void Layer_names_take_the_prefix_role_and_id_and_drop_what_CAD_refuses()
        {
            Assert.Equal("T-drawing.rail-bars", SheetCad.LayerName(SamplePrint.Palette, "drawing.rail", "bars"));
            Assert.Equal("T-a_b_c-d_e_f", SheetCad.LayerName(SamplePrint.Palette, "a<b>c", "d/e:f"));
            // Every character a CAD layer name refuses, and every control character, each turned to "_".
            foreach (char refused in "<>/\\\":;?*|,=`")
                Assert.Equal("T-a_b-c", SheetCad.LayerName(SamplePrint.Palette, "a" + refused + "b", "c"));
            for (char control = '\0'; control < ' '; control++)
                Assert.Equal("T-a_b-c", SheetCad.LayerName(SamplePrint.Palette, "a" + control + "b", "c"));
            // A space and the characters a name keeps stay as they are.
            Assert.Equal("T-a b.c_d-e$f", SheetCad.LayerName(SamplePrint.Palette, "a b.c_d", "e$f"));
            Assert.Throws<ArgumentNullException>(() => SheetCad.LayerName(SamplePrint.Palette, null, "x"));
            Assert.Throws<ArgumentNullException>(() => SheetCad.LayerName(SamplePrint.Palette, "x", null));
        }

        [Fact]
        public void The_lineweight_is_the_print_palettes()
        {
            Assert.Equal(LineWeightType.W50, SheetCad.LineWeight(SamplePrint.Palette, "drawing.rail"));
            Assert.Equal(LineWeightType.W50, SheetCad.LineWeight(SamplePrint.Palette, SheetRoles.Frame));
            Assert.Equal(LineWeightType.W25, SheetCad.LineWeight(SamplePrint.Palette, SheetRoles.TableRule));
            Assert.Equal(LineWeightType.W25, SheetCad.LineWeight(SamplePrint.Palette, null));
        }

        [Fact]
        public void A_null_sheet_or_stream_is_refused()
        {
            Assert.Throws<ArgumentNullException>(() => SheetCad.Build(null));
            Assert.Throws<ArgumentNullException>(() => SheetCad.WriteDwg(null, Sample()));
            Assert.Throws<ArgumentNullException>(() => SheetCad.WriteDxf(new MemoryStream(), null));
        }

        [Fact]
        public void ACadSharps_notice_sits_beside_the_writer_for_625()
        {
            // #625 ships it with the add-in; the drawing files carry none.
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "mbiXaddin.slnx"))) dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            string notice = File.ReadAllText(Path.Combine(dir, "platform", "mbi.cad", "ACadSharp-LICENSE.txt"));
            Assert.Contains("MIT License", notice);
            Assert.True(File.Exists(Path.Combine(dir, "platform", "mbi.cad", "SheetCad.cs")));
        }
    }
}
