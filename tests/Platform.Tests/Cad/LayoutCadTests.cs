using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Types.Units;
using mbi.cad;
using mbi.platform.drawing;
using Xunit;
using Arc = mbi.platform.drawing.Arc;
using Dimension = mbi.platform.drawing.Dimension;
using Label = mbi.platform.drawing.Label;
using Polyline = mbi.platform.drawing.Polyline;

namespace Platform.Tests.Cad
{
    public class LayoutCadTests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Image_in_xref_frame_and_complete_layout(bool xref)
        {
            using var pixels = new System.Drawing.Bitmap(20, 10);
            using var encoded = new MemoryStream();
            pixels.SetPixel(1, 1, System.Drawing.Color.Red);
            pixels.Save(encoded, System.Drawing.Imaging.ImageFormat.Png);
            var data = new ImageData(encoded.ToArray());
            var frame = SceneOf("border", 1, new SceneImage(new Bounds(10, 20, 44, 29), data),
                new SceneImage(new Bounds(50, 20, 84, 29), data),
                new SceneImage(new Bounds(-30, 10, -10, 20), new ImageData(Drawing.KindSamples.Png(2, 2))));
            var set = Plan(ModelUnit.Millimetres).Set;
            var plan = LayoutPlan.Of(new SheetSet(set.Pages, new Dictionary<string, Scene> { ["A1"] = frame }, set.Print, set.Unit));
            using var main = new MemoryStream();
            using var border = new MemoryStream();
            var outputs = new Dictionary<string, (string, Stream)> { ["A1"] = ("Frame", border) };
            LayoutCad.WriteDwg(main, plan, xref ? outputs : null, !xref);
            var file = Assert.Single(LayoutCad.ImageFiles(plan));
            Assert.Equal(encoded.ToArray(), file.Value);
            Assert.Equal(Path.GetFileName(file.Key), file.Key);
            var read = DwgReader.Read(new MemoryStream((xref ? border : main).ToArray()), null);
            var images = read.BlockRecords.SelectMany(b => b.Entities).OfType<RasterImage>().ToArray();
            Assert.Equal(xref ? 2 : 4, images.Length);
            Assert.All(images, image =>
            {
                Assert.Equal(@".\" + file.Key, image.Definition.FileName);
                Assert.True(image.ShowImage);
                Assert.Equal(18, image.UVector.X * image.Size.X, 6);
                Assert.Equal(9, image.VVector.Y * image.Size.Y, 6);
            });
        }

        private static Scene SceneOf(string id, double exaggeration, params Primitive[] shapes)
            => new Scene(default, new[] { new Layer(id, "plate", shapes, 0) }, exaggeration, id);

        private static Label Caption(double x, double y, string value)
            => new Label(default, new Point2(x, y), value, 5, SizeUnit.Paper, LabelAlignment.Centre, 0, "plate");

        private static readonly StrokeStyle Edge = new StrokeStyle("plate", LineKind.Solid, 1, SizeUnit.Device);

        private static ModelDrawing Plate(string id, double ratio, double exaggeration)
        {
            var a = new Point2(-1, -1);
            var b = new Point2(1, -1);
            var c = new Point2(1, 1);
            var d = new Point2(-1, 1);
            return new ModelDrawing(id, SceneOf(id, exaggeration,
                new Polygon(default, new[] { a, b, c, d }, null, "plate", Edge, FillPattern.Hatch45),
                new Polyline(default, new[] { new Point2(-1.2, 0), new Point2(1.2, 0) }, false,
                             new StrokeStyle("plate", LineKind.Dashed, 1, SizeUnit.Device)),
                new Dimension(default, a, b, -0.3, "WIDTH", 4, SizeUnit.Paper, null, "plate"),
                new Dimension(default, b, c, -0.3, "HEIGHT", 4, SizeUnit.Paper, null, "plate"),
                new Marker(default, new Point2(-0.7, 0), MarkerKind.Cross, 8, SizeUnit.Paper, "plate"),
                new Marker(default, new Point2(0.7, 0), MarkerKind.Dot, 4, SizeUnit.Paper, "plate"),
                new Marker(default, default, MarkerKind.Ring, 10, SizeUnit.Paper, "plate"),
                Caption(0, 1.5, id), Caption(50, 0, "Beyond both views")),
                ratio, DrawingPlacement.Placed);
        }

        internal static LayoutPlan Plan(ModelUnit unit)
        {
            var left = Plate("West", 10, 0.4);
            var right = Plate("East", 20, 2);
            var round = new ModelDrawing("Round", SceneOf("Round", 1,
                new Arc(default, default, 0.5, 0, Math.PI, Edge),
                new ArcDimension(default, default, 0.5, 0, Math.PI, 0.15, "CURVE", 4, SizeUnit.Paper, "plate"),
                new Symbol(default, SymbolKind.NorthArrow, new Point2(-1, 0), 60),
                new Symbol(default, SymbolKind.ScaleBar, new Point2(0.8, 0), 80)), 10, DrawingPlacement.Placed);
            var size = SheetSize.A1;
            var frame = SceneOf("border", 1, new Polyline(default, new[] { new Point2(10, 10), new Point2(831, 10),
                new Point2(831, 584), new Point2(10, 584) }, true, Edge));
            var first = new SheetPage("a", "Details", size, SceneOf("title", 1, Caption(420, 560, "PLATE DETAILS")), new[]
            {
                new SheetView(left, new Bounds(35, 290, 405, 530), default),
                new SheetView(right, new Bounds(435, 185, 805, 530), default),
                new SheetView(left, new Bounds(35, 45, 405, 250), new Point2(0.3, 0)),
                new SheetView(round, new Bounds(435, 45, 805, 165), new Point2(0, 0.25)),
            });
            var second = new SheetPage("b", "Notes", size, SceneOf("title", 1, Caption(420, 560, "NOTES")), Array.Empty<SheetView>());
            return LayoutPlan.Of(new SheetSet(new[] { first, second }, new Dictionary<string, Scene> { [size.Name] = frame },
                                             new PrintPalette("EX-", new[] { "plate" }), unit));
        }

        [Fact]
        public void DefaultTableHasValidTextAndAlignmentBeforeSerialization()
        {
            // The DXF reader does not restore cell formats. Check both writers' inputs.
            var doc = LayoutCad.Build(Plan(ModelUnit.Millimetres));
            var table = Assert.Single(doc.TableStyles);
            foreach (var cell in new[] { table.TitleCellStyle, table.HeaderCellStyle, table.DataCellStyle })
            {
                Assert.NotNull(cell.TextStyle);
                Assert.Equal(0.18, cell.TextHeight, 9);
                Assert.Equal(TableStyle.CellAlignmentType.MiddleCenter, cell.CellAlignment);
                Assert.Equal((int)cell.CellAlignment, cell.Alignment);
            }
        }

        [Theory]
        [InlineData(true, ModelUnit.Millimetres)]
        [InlineData(false, ModelUnit.Millimetres)]
        [InlineData(true, ModelUnit.Metres)]
        [InlineData(false, ModelUnit.Metres)]
        public void CompleteFile(bool dwg, ModelUnit unit)
        {
            var plan = Plan(unit);
            using var stream = new MemoryStream();
            if (dwg) LayoutCad.WriteDwg(stream, plan, complete: true);
            else LayoutCad.WriteDxf(stream, plan, complete: true);
            using var input = new MemoryStream(stream.ToArray());
            var messages = new List<string>();
            NotificationEventHandler note = (_, e) => { if (e.NotificationType != NotificationType.NotImplemented) messages.Add(e.Message); };
            var doc = dwg ? DwgReader.Read(input, note) : DxfReader.Read(input, note);
            Assert.Empty(messages);
            Assert.All(doc.BlockRecords, block => Assert.True(string.IsNullOrEmpty(block.BlockEntity.XRefPath)));
            Assert.Equal(unit == ModelUnit.Millimetres ? UnitsType.Millimeters : UnitsType.Meters, doc.Header.InsUnits);
            Assert.Equal(SpaceLineTypeScaling.Normal, doc.Header.PaperSpaceLineTypeScaling);
            var pages = doc.Layouts.Where(l => l.IsPaperSpace).OrderBy(l => l.TabOrder).ToList();
            Assert.Equal(new[] { "Details", "Notes" }, pages.Select(p => p.Name));
            Assert.Equal(new[] { 1, 2 }, pages.Select(p => p.TabOrder));
            foreach (var page in pages)
            {
                Assert.True(page.LayoutFlags.HasFlag(LayoutFlags.PaperSpaceLinetypeScaling));
                Assert.Equal(841, page.PaperWidth);
                Assert.Equal(594, page.PaperHeight);
                Assert.Equal(PlotPaperUnits.Millimeters, page.PaperUnits);
                Assert.Equal(PlotType.LayoutInformation, page.PlotType);
                Assert.Equal("ISO_full_bleed_A1_(841.00_x_594.00_MM)", page.PaperSize);
                Assert.Equal(1, page.NumeratorScale / page.DenominatorScale, 9);
                var paper = page.AssociatedBlock.Entities;
                Assert.Empty(paper.OfType<Insert>());
                Assert.Equal(831, Assert.Single(paper.OfType<LwPolyline>()).Vertices[1].Location.X, 6);
                Assert.Equal(page == pages[0] ? "PLATE DETAILS" : "NOTES", Assert.Single(paper.OfType<MText>()).Value);
                Assert.NotNull(page.PaperViewport);
                var views = page.Viewports.Skip(1).ToArray();
                var expected = plan.Pages[page.TabOrder - 1].Views;
                Assert.Equal(expected.Count, views.Length);
                for (int i = 0; i < views.Length; i++)
                {
                    var v = views[i];
                    var view = expected[i];
                    Assert.Equal(view.View.Paper.Centre.X, v.Center.X, 6);
                    Assert.Equal(view.View.Paper.Centre.Y, v.Center.Y, 6);
                    Assert.Equal(view.View.Paper.Width, v.Width, 6);
                    Assert.Equal(view.View.Paper.Height, v.Height, 6);
                    Assert.Equal(view.Centre.X, v.ViewCenter.X, 6);
                    Assert.Equal(view.Centre.Y, v.ViewCenter.Y, 6);
                    Assert.Equal(1 / view.Place.TextFactor, v.ScaleFactor, 6);
                    Assert.True(v.Status.HasFlag(ViewportStatusFlags.ViewportZoomLocking));
                    Assert.False(v.Layer.PlotFlag);
                    Assert.Equal("EX-VIEWPORT", v.Layer.Name);
                }
            }

            foreach (var place in plan.Places.Take(2))
            {
                var entities = doc.Entities.Where(e => e.Layer.Name == "EX-plate-" + place.Drawing.Id).ToList();
                double scale = place.TextFactor;
                Assert.Equal(50, (int)entities.First().Layer.LineWeight);
                Assert.Equal(2, entities.OfType<MText>().Count());
                Assert.Contains(entities.OfType<MText>(), t => t.Value == "Beyond both views");
                Assert.Equal(5 * scale, entities.OfType<MText>().Single(t => t.Value == place.Drawing.Id).Height, 6);
                Assert.Equal(5 * scale, Assert.Single(entities.OfType<Circle>()).Radius, 6);
                Assert.Equal(2, entities.OfType<Line>().Count());
                var hatch = Assert.Single(entities.OfType<Hatch>(), h => !h.IsSolid);
                var dot = Assert.Single(entities.OfType<Hatch>(), h => h.IsSolid);
                Assert.Equal(2 * scale, Assert.IsType<Hatch.BoundaryPath.Arc>(dot.Paths.Single().Edges.Single()).Radius, 6);
                Assert.Equal(Polygon.HatchSpacingDip * 25.4 / 96 * scale / Math.Sqrt(2), hatch.Pattern.Lines.Single().Offset.Y, 6);
                var dashed = entities.OfType<LwPolyline>().Single(p => !p.IsClosed);
                Assert.Equal("EX-DASHED", dashed.LineType.Name);
                Assert.Equal(LinePattern.Dip(LineKind.Dashed)[0] * 25.4 / 96, dashed.LineType.Segments.First().Length, 6);
                Assert.Equal(place.ToModel(new Point2(-1.2, 0)).X, dashed.Vertices[0].Location.X, 6);
                Assert.Equal(2, entities.OfType<DimensionAligned>().Count());
                foreach (var dim in entities.OfType<DimensionAligned>())
                {
                    Assert.Contains(dim.Text, new[] { "WIDTH", "HEIGHT" });
                    Assert.Equal(2 * plan.Set.UnitsPerMetre, dim.Measurement * dim.Style.LinearScaleFactor, 6);
                    Assert.Equal(scale, dim.Style.ScaleFactor, 6);
                    Assert.Equal(4 * scale, Assert.Single(dim.Block.Entities.OfType<MText>()).Height, 6);
                }
            }
            Assert.Equal(0.5 * plan.Set.UnitsPerMetre, Assert.Single(doc.Entities.OfType<ACadSharp.Entities.Arc>()).Radius, 6);
            var arc = Assert.Single(doc.Entities.OfType<DimensionArc>());
            Assert.Equal("CURVE", arc.Text);
            Assert.Equal(0.65 * plan.Set.UnitsPerMetre, Assert.Single(arc.Block.Entities.OfType<ACadSharp.Entities.Arc>()).Radius, 6);
            Assert.Equal(7, doc.Entities.OfType<Line>().Count());
            // The scale bar's line, 80 device pixels on paper: 21.17 mm at 1:10.
            double bar = 80 * 25.4 / 96 * plan.Places.Single(p => p.Drawing.Id == "Round").TextFactor;
            Assert.Single(doc.Entities.OfType<Line>(), l => Math.Abs(l.EndPoint.X - l.StartPoint.X - bar) < 1e-6);
            Assert.Single(doc.Entities.OfType<MText>(), t => t.Value == "0.212 m");
            foreach (var text in doc.BlockRecords.SelectMany(b => b.Entities.OfType<MText>()))
            {
                Assert.True(text.Height > 0);
                Assert.Equal(LineSpacingStyleType.AtLeast, text.LineSpacingStyle);
            }
        }
    }
}
