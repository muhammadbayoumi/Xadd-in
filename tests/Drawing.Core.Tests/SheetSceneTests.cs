using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using mbi.platform.drawing.pdf;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// SheetScene (#1168): a sheet flattened into one scene in paper millimetres, which the canvas draws as SheetPdf prints
    /// it: the same viewports, clipping, culling and print weights. Nothing opens a window.
    /// </summary>
    public class SheetSceneTests
    {
        private const int Digits = 9;

        // The model viewport: 100 × 100 mm at (20, 20), 1:50 (20 mm a metre), the scene's (0, 0) at its centre (70, 70).
        // It shows the scene from -2.5 m to 2.5 m on both axes.
        private static readonly Bounds ModelPaper = new Bounds(20, 20, 120, 120);

        private const string Bars = "drawing.rail", Concrete = "drawing.concrete", Dimensions = "drawing.dimension";

        private static readonly EntityRef Pile = new EntityRef("pile", "P1");

        private static Point2[] Square(double x0, double y0, double x1, double y1)
            => new[] { new Point2(x0, y0), new Point2(x1, y0), new Point2(x1, y1), new Point2(x0, y1) };

        private static StrokeStyle Stroke(string role) => new StrokeStyle(role, LineKind.Solid, 1, SizeUnit.Device);

        private static PaperTransform Model(double exaggeration = 1) => PaperTransform.AtRatio(ModelPaper, 50, exaggeration, new Point2(0, 0));

        // A sheet of one model viewport holding the given primitives on one layer of `role`, at an exaggeration.
        private static Sheet ModelOnly(string role, double exaggeration, params Primitive[] primitives)
        {
            var scene = new Scene(new Point2(0, 0), new[] { new Layer("layer", role, primitives, 3) }, exaggeration, "model");
            return new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, Model(exaggeration)) }, SamplePrint.Palette);
        }

        // Every primitive of the result past the paper's edge, in order.
        private static List<Primitive> Drawn(Scene scene) => scene.Layers.Skip(1).SelectMany(layer => layer.Primitives).ToList();

        private static void AssertPoint(Point2 actual, double x, double y)
        {
            Assert.Equal(x, actual.X, Digits);
            Assert.Equal(y, actual.Y, Digits);
        }

        [Fact]
        public void Of_Null_Throws() => Assert.Throws<ArgumentNullException>(() => SheetScene.Of(null));

        [Fact]
        public void EmptySheet_GivesThePaperEdgeOnly()
        {
            Scene scene = SheetScene.Of(new Sheet(SheetSize.A1, new Viewport[0], PrintPalette.Default));

            Layer paper = Assert.Single(scene.Layers);
            Assert.Equal("sheet.paper", paper.Id);
            Assert.Equal(SheetRoles.Paper, paper.Role);
            Assert.Equal(0, paper.HitPriority);
            Polyline edge = Assert.IsType<Polyline>(Assert.Single(paper.Primitives));
            Assert.True(edge.Closed);
            Assert.Equal(4, edge.Points.Count);
            AssertPoint(edge.Points[0], 0, 0);
            AssertPoint(edge.Points[1], 841, 0);
            AssertPoint(edge.Points[2], 841, 594);
            AssertPoint(edge.Points[3], 0, 594);
            Assert.Equal(SheetRoles.Paper, edge.Stroke.Role);
            Assert.Equal(LineKind.Solid, edge.Stroke.Kind);
            Assert.Equal(0.25, edge.Stroke.Width);
            Assert.Equal(SizeUnit.World, edge.Stroke.Unit);
            Assert.True(edge.Entity.IsEmpty);
        }

        [Fact]
        public void Result_IsPaperMillimetres()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 2, new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 1) }, false, Stroke(Concrete))));

            Assert.Equal(new Point2(0, 0), scene.LocalOrigin);
            Assert.Equal(1, scene.VerticalExaggeration);
        }

        [Fact]
        public void PaperSpace_KeepsItsPoints()
        {
            SheetSize size = SheetSize.A1;
            Layer frame = SheetFrame.Build(size, SheetFrame.DefaultMarginMm);
            var paper = new Scene(new Point2(0, 0), new[] { frame }, 1, "paper");
            Scene scene = SheetScene.Of(new Sheet(size, new[] { Viewport.PaperSpace("paper", paper, size) }, SamplePrint.Palette));

            Assert.Equal(2, scene.Layers.Count);
            Assert.Equal("0:sheet.frame", scene.Layers[1].Id);
            Polyline source = (Polyline)frame.Primitives[0];
            Polyline drawn = Assert.IsType<Polyline>(Assert.Single(scene.Layers[1].Primitives));
            Assert.True(drawn.Closed);
            Assert.Equal(source.Points.Count, drawn.Points.Count);
            for (int i = 0; i < source.Points.Count; i++) AssertPoint(drawn.Points[i], source.Points[i].X, source.Points[i].Y);
            Assert.Equal(0.5, drawn.Stroke.Width);
            Assert.Equal(SizeUnit.World, drawn.Stroke.Unit);
        }

        [Fact]
        public void Viewport_PointsGoThroughToPaper()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Concrete))));

            Polyline line = Assert.IsType<Polyline>(Assert.Single(Drawn(scene)));
            AssertPoint(line.Points[0], 70, 70);
            AssertPoint(line.Points[1], 90, 70);
        }

        [Fact]
        public void Polyline_IsCutAtTheViewportEdge()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(100, 0) }, false, Stroke(Concrete))));

            Polyline line = Assert.IsType<Polyline>(Assert.Single(Drawn(scene)));
            Assert.Equal(2, line.Points.Count);
            AssertPoint(line.Points[0], 70, 70);
            Assert.Equal(120, line.Points[1].X, 9);
            Assert.Equal(70, line.Points[1].Y, 9);
        }

        [Fact]
        public void ClosedPolyline_HeldWhole_StaysClosed()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef), Square(-1, -1, 1, 1), true, Stroke(Concrete))));

            Polyline line = Assert.IsType<Polyline>(Assert.Single(Drawn(scene)));
            Assert.True(line.Closed);
            Assert.Equal(4, line.Points.Count);
            AssertPoint(line.Points[0], 50, 50);
            AssertPoint(line.Points[2], 90, 90);
        }

        [Fact]
        public void StrokeWidth_IsThePrintWeight()
        {
            var scene = new Scene(new Point2(0, 0), new[]
            {
                new Layer("bars", Bars, new Primitive[] { new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, new StrokeStyle(Bars, LineKind.Dashed, 7, SizeUnit.Device)) }, 0),
                new Layer("concrete", Concrete, new Primitive[] { new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(0, 1) }, false, new StrokeStyle(Concrete, LineKind.Solid, 3, SizeUnit.World)) }, 0),
            }, 1, "model");
            Scene result = SheetScene.Of(new Sheet(SheetSize.A4, new[] { new Viewport("model", scene, Model()) }, SamplePrint.Palette));

            Polyline bar = (Polyline)result.Layers[1].Primitives[0], concrete = (Polyline)result.Layers[2].Primitives[0];
            Assert.Equal(0.5, bar.Stroke.Width);
            Assert.Equal(SizeUnit.World, bar.Stroke.Unit);
            Assert.Equal(LineKind.Dashed, bar.Stroke.Kind);
            Assert.Equal(Bars, bar.Stroke.Role);
            Assert.Equal(0.25, concrete.Stroke.Width);
            Assert.Equal(SizeUnit.World, concrete.Stroke.Unit);
        }

        [Fact]
        public void Arc_AtExaggerationOne_StaysAnArc()
        {
            Scene scene = SheetScene.Of(ModelOnly(Bars, 1, new Arc(Pile, new Point2(1, 0), 0.5, 0.25, 1.5, Stroke(Bars))));

            Arc arc = Assert.IsType<Arc>(Assert.Single(Drawn(scene)));
            AssertPoint(arc.Centre, 90, 70);
            Assert.Equal(0.5 * 20, arc.Radius, Digits);
            Assert.Equal(0.25, arc.StartAngle);
            Assert.Equal(1.5, arc.SweepAngle);
            Assert.Equal(0.5, arc.Stroke.Width);
            Assert.Equal(SizeUnit.World, arc.Stroke.Unit);
        }

        [Fact]
        public void Arc_UnderExaggeration_BecomesChords()
        {
            Sheet sheet = ModelOnly(Bars, 2, new Arc(default(EntityRef), new Point2(0, 0), 0.5, 0, 2 * Math.PI, Stroke(Bars)));
            Scene scene = SheetScene.Of(sheet);

            List<Primitive> drawn = Drawn(scene);
            Assert.NotEmpty(drawn);
            Assert.All(drawn, p => Assert.IsType<Polyline>(p));
            Polyline ring = (Polyline)Assert.Single(drawn);
            Assert.True(ring.Closed);
            Assert.True(ring.Points.Count > 8);
            // Under an exaggeration of 2 the circle is an ellipse on paper: 10 mm across and 20 mm up.
            Assert.Equal(10, ring.Points.Max(p => p.X) - 70, 2);
            Assert.Equal(20, ring.Points.Max(p => p.Y) - 70, 2);
            // The chords are the PDF's, at its tolerance, the circle's repeated last point dropped.
            PaperTransform paper = sheet.Viewports[0].Transform;
            int chords = Flattening.Arc(new Point2(0, 0), 0.5, 0, 2 * Math.PI, paper.View, paper.VisibleWorld(0), SheetPdf.ChordToleranceMm).Count;
            Assert.Equal(chords - 1, ring.Points.Count);
        }

        [Fact]
        public void Arc_AtExaggerationOne_CrossingTheEdge_IsCutChords()
        {
            // An upper half circle round (2, 0) m of radius 1 m: from x = 1 to 3 m, past the viewport's edge at 2.5 m.
            Scene scene = SheetScene.Of(ModelOnly(Bars, 1, new Arc(Pile, new Point2(2, 0), 1, 0, Math.PI, Stroke(Bars))));

            List<Primitive> drawn = Drawn(scene);
            Assert.NotEmpty(drawn);
            Assert.All(drawn, p =>
            {
                Polyline line = Assert.IsType<Polyline>(p);
                Assert.False(line.Closed);
                Assert.Equal(Pile, line.Entity);
                Assert.All(line.Points, point => Assert.True(ModelPaper.Inflate(1e-9, 1e-9).Contains(point), point.ToString()));
            });
            Assert.Equal(120, drawn.Cast<Polyline>().SelectMany(line => line.Points).Max(p => p.X), Digits);
        }

        [Fact]
        public void SolidFill_IsCutToTheViewport()
        {
            var area = new Polygon(Pile, Square(-5, -5, 0, 0), null, Concrete, null);
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, area));

            Polygon drawn = Assert.IsType<Polygon>(Assert.Single(Drawn(scene)));
            Assert.Equal(Concrete, drawn.FillRole);
            Assert.Equal(FillPattern.Solid, drawn.Pattern);
            Assert.False(drawn.Stroke.HasValue);
            Assert.Empty(drawn.Holes);
            Assert.Equal(20, drawn.Bounds.MinX, Digits);
            Assert.Equal(20, drawn.Bounds.MinY, Digits);
            Assert.Equal(70, drawn.Bounds.MaxX, Digits);
            Assert.Equal(70, drawn.Bounds.MaxY, Digits);
            Assert.Equal(Pile, drawn.Entity);
        }

        [Fact]
        public void SolidFill_KeepsItsCutHoles_AndDropsAHoleLeftOutside()
        {
            // The outer crosses the viewport's lower left corner; one hole crosses its left edge, one lies wholly outside.
            var area = new Polygon(Pile, Square(-5, -5, 0, 0), new IReadOnlyList<Point2>[]
            {
                Square(-3, -2, -1, -1),
                Square(-4.5, -4.5, -3.5, -3.5),
            }, Concrete, null);
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, area));

            Polygon drawn = Assert.IsType<Polygon>(Assert.Single(Drawn(scene)));
            Assert.False(drawn.Stroke.HasValue);
            IReadOnlyList<Point2> hole = Assert.Single(drawn.Holes);
            // The hole, cut at x = -2.5 m: 20 to 50 mm across, 30 to 50 mm up.
            Assert.Equal(20, hole.Min(p => p.X), Digits);
            Assert.Equal(50, hole.Max(p => p.X), Digits);
            Assert.Equal(30, hole.Min(p => p.Y), Digits);
            Assert.Equal(50, hole.Max(p => p.Y), Digits);
        }

        [Fact]
        public void SolidFill_WhollyOutside_IsLeftOut()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polygon(Pile, Square(10, 10, 20, 20), null, Concrete, null)));

            Assert.Single(scene.Layers);
        }

        [Fact]
        public void StrokedArea_FillHasNoStroke_EachLoopStrokedClosed()
        {
            var area = new Polygon(Pile, Square(-1, -1, 1, 1), new IReadOnlyList<Point2>[] { Square(-0.5, -0.5, 0.5, 0.5) }, Concrete, Stroke(Bars));
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, area));

            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(3, drawn.Count);
            Polygon fill = Assert.IsType<Polygon>(drawn[0]);
            Assert.False(fill.Stroke.HasValue);
            Assert.Single(fill.Holes);
            Polyline outer = Assert.IsType<Polyline>(drawn[1]), inner = Assert.IsType<Polyline>(drawn[2]);
            foreach (Polyline loop in new[] { outer, inner })
            {
                Assert.True(loop.Closed);
                Assert.Equal(4, loop.Points.Count);
                Assert.Equal(Pile, loop.Entity);
                Assert.Equal(Bars, loop.Stroke.Role);
                Assert.Equal(0.5, loop.Stroke.Width);
            }
            AssertPoint(outer.Points[0], 50, 50);
            AssertPoint(inner.Points[0], 60, 60);
        }

        [Fact]
        public void ClosedPolyline_CutByTheViewport_IsOpenPieces()
        {
            // A square from x = 0 to 5 m, its right half past the viewport's edge at 2.5 m.
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef), Square(0, -1, 5, 1), true, Stroke(Concrete))));

            List<Primitive> drawn = Drawn(scene);
            Assert.NotEmpty(drawn);
            Assert.All(drawn, p =>
            {
                Polyline piece = Assert.IsType<Polyline>(p);
                Assert.False(piece.Closed);
                Assert.All(piece.Points, point => Assert.True(point.X <= 120 + 1e-9, point.ToString()));
            });
        }

        [Fact]
        public void Polyline_RepeatedVertex_IsKeptOnce()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef),
                new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 0), new Point2(1, 1) }, false, Stroke(Concrete))));

            Polyline line = Assert.IsType<Polyline>(Assert.Single(Drawn(scene)));
            Assert.Equal(3, line.Points.Count);
            AssertPoint(line.Points[0], 70, 70);
            AssertPoint(line.Points[1], 90, 70);
            AssertPoint(line.Points[2], 90, 90);
        }

        [Fact]
        public void Polyline_OfOnePointTwice_IsLeftOut()
        {
            Scene scene = SheetScene.Of(ModelOnly(Concrete, 1, new Polyline(default(EntityRef), new[] { new Point2(1, 1), new Point2(1, 1) }, false, Stroke(Concrete))));

            Assert.Single(scene.Layers);
        }

        [Fact]
        public void Label_AnchorOutside_TextReachingIn_IsKept()
        {
            // The anchor is 2 mm past the viewport's right edge; the text runs left from it, into the viewport.
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(2.6, 0), "REACHES IN", 3.5, SizeUnit.Paper, LabelAlignment.MiddleRight, 0, Dimensions));
            Scene scene = SheetScene.Of(sheet);

            Label label = Assert.IsType<Label>(Assert.Single(Drawn(scene)));
            AssertPoint(label.Anchor, 122, 70);
            Assert.Contains("REACHES IN", SheetPdf.TextOf(sheet));
        }

        [Fact]
        public void Roles_AreTheNamesTheIssueFixes()
        {
            Assert.Equal("drawing.sheet.paper", SheetRoles.Paper);
            Assert.Equal("drawing.sheet.symbol", SheetRoles.Symbol);
        }

        [Theory]
        [InlineData(FillPattern.Solid)]
        [InlineData(FillPattern.Opaque)]
        public void AFill_KeepsItsPattern(FillPattern pattern)
        {
            var area = new Polygon(Pile, Square(-1, -1, 1, 1), null, Bars, null, pattern);
            Assert.Equal(pattern, Assert.IsType<Polygon>(Assert.Single(Drawn(SheetScene.Of(ModelOnly(Bars, 1, area))))).Pattern);
        }

        [Fact]
        public void Hatch_BecomesThinLines()
        {
            var area = new Polygon(Pile, Square(-1, -1, 1, 1), null, Bars, null, FillPattern.Hatch45);
            Sheet sheet = ModelOnly(Bars, 1, area);
            Scene scene = SheetScene.Of(sheet);

            PaperTransform paper = sheet.Viewports[0].Transform;
            int expected = Hatching.Lines(area, paper.View, paper.VisibleWorld(0)).Count;
            List<Primitive> drawn = Drawn(scene);
            Assert.True(expected > 0);
            Assert.Equal(expected, drawn.Count);
            Assert.All(drawn, p =>
            {
                Polyline line = Assert.IsType<Polyline>(p);
                Assert.Equal(2, line.Points.Count);
                Assert.False(line.Closed);
                Assert.Equal(Bars, line.Stroke.Role);
                Assert.Equal(0.25, line.Stroke.Width);
                Assert.Equal(SizeUnit.World, line.Stroke.Unit);
                Assert.True(line.Entity.IsEmpty);
            });
        }

        [Fact]
        public void Label_SizesInEachUnit()
        {
            Scene scene = SheetScene.Of(ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(0, 0), "a", 10, SizeUnit.Device, LabelAlignment.Centre, 0, Dimensions),
                new Label(default(EntityRef), new Point2(0, 0), "b", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions),
                new Label(default(EntityRef), new Point2(0, 0), "c", 0.1, SizeUnit.World, LabelAlignment.Centre, 0, Dimensions)));

            Label[] labels = Drawn(scene).Cast<Label>().ToArray();
            Assert.Equal(3, labels.Length);
            Assert.Equal(10 * 25.4 / 96, labels[0].Size, Digits);
            Assert.Equal(3.5, labels[1].Size, Digits);
            Assert.Equal(2, labels[2].Size, Digits);
            Assert.All(labels, label => Assert.Equal(SizeUnit.World, label.Unit));
            AssertPoint(labels[0].Anchor, 70, 70);
        }

        [Fact]
        public void Label_AngleIsSteepened()
        {
            Scene scene = SheetScene.Of(ModelOnly(Dimensions, 2,
                new Label(default(EntityRef), new Point2(0, 0), "a", 3.5, SizeUnit.Paper, LabelAlignment.TopRight, Math.PI / 4, Dimensions, true)));

            Label label = Assert.IsType<Label>(Assert.Single(Drawn(scene)));
            Assert.Equal(Math.Atan2(2, 1), label.Angle, Digits);
            Assert.Equal(LabelAlignment.TopRight, label.Alignment);
            Assert.True(label.Halo);
            Assert.Equal(Dimensions, label.Role);
            Assert.Equal("a", label.Text);
        }

        [Fact]
        public void Label_OutsideTheViewport_IsLeftOut()
        {
            Scene scene = SheetScene.Of(ModelOnly(Dimensions, 1,
                new Label(default(EntityRef), new Point2(100, 100), "far", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Dimensions)));

            Assert.Single(scene.Layers);
        }

        [Fact]
        public void Dimension_IsItsParts()
        {
            var dimension = new Dimension(Pile, new Point2(-1, -1), new Point2(1, -1), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions);
            Sheet sheet = ModelOnly(Dimensions, 1, dimension);
            Scene scene = SheetScene.Of(sheet);

            IReadOnlyList<Primitive> parts = dimension.Parts(sheet.Viewports[0].Transform.View);
            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(parts.Count, drawn.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                Assert.Equal(parts[i].GetType(), drawn[i].GetType());
                Assert.Equal(Pile, drawn[i].Entity);
                if (drawn[i] is Polyline line)
                {
                    Assert.Equal(Dimensions, line.Stroke.Role);
                    Assert.Equal(0.25, line.Stroke.Width);
                    Assert.Equal(SizeUnit.World, line.Stroke.Unit);
                    Assert.Equal(((Polyline)parts[i]).Points.Count, line.Points.Count);
                    Assert.Equal(((Polyline)parts[i]).Closed, line.Closed);
                }
                else
                {
                    Label label = Assert.IsType<Label>(drawn[i]);
                    Assert.Equal("2000", label.Text);
                    Assert.Equal(3.5, label.Size, Digits);
                }
            }
            Assert.Contains(drawn, p => p is Label);
        }

        [Fact]
        public void An_arc_dimension_is_laid_on_paper_as_its_parts()
        {
            // The length of an arc of a metre's radius turning π/3, to the millimetre, shown on an arc 0.5 m outside it:
            // 20 mm round (70, 70) measured and 30 mm drawn. The parts the screen draws, on paper: two extension lines,
            // the arc, two ticks and the text. Its role is a bar's, which prints thick on its own: the lines and the arc
            // still take a dimension's thin stroke, whatever the role.
            var arcDimension = new ArcDimension(Pile, new Point2(0, 0), 1, -Math.PI / 6, Math.PI / 3, 0.5, "1047", 3.5, SizeUnit.Paper, Bars);
            Assert.Equal(PrintPalette.ThickMm, SamplePrint.Palette.WeightMm(Bars));
            Sheet sheet = ModelOnly(Bars, 1, arcDimension);
            Scene scene = SheetScene.Of(sheet);

            IReadOnlyList<Primitive> parts = arcDimension.Parts(sheet.Viewports[0].Transform.View);
            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(6, drawn.Count);
            Assert.Equal(new[] { typeof(Polyline), typeof(Polyline), typeof(Arc), typeof(Polyline), typeof(Polyline), typeof(Label) },
                         drawn.Select(p => p.GetType()));
            for (int i = 0; i < parts.Count; i++)
            {
                Assert.Equal(Pile, drawn[i].Entity);
                if (drawn[i] is Polyline line)
                {
                    Assert.Equal(((Polyline)parts[i]).Points.Count, line.Points.Count);
                    Assert.Equal(Bars, line.Stroke.Role);
                    Assert.Equal(PrintPalette.ThinMm, line.Stroke.Width);
                    Assert.Equal(SizeUnit.World, line.Stroke.Unit);
                }
            }

            // The arc stays an arc: whole in the viewport at no exaggeration, 30 mm round (70, 70) over the measured
            // angles, with the thin stroke of a dimension's lines and not the thick one its role prints. The text keeps
            // its em, in millimetres.
            Arc arc = Assert.IsType<Arc>(drawn[2]);
            AssertPoint(arc.Centre, 70, 70);
            Assert.Equal(30, arc.Radius, Digits);
            Assert.Equal(-Math.PI / 6, arc.StartAngle);
            Assert.Equal(Math.PI / 3, arc.SweepAngle);
            Assert.Equal(Bars, arc.Stroke.Role);
            Assert.Equal(PrintPalette.ThinMm, arc.Stroke.Width);
            Assert.Equal(SizeUnit.World, arc.Stroke.Unit);

            Label label = Assert.IsType<Label>(drawn[5]);
            Assert.Equal("1047", label.Text);
            Assert.Equal(3.5, label.Size, Digits);
            Assert.Equal(SizeUnit.World, label.Unit);
        }

        [Fact]
        public void An_arc_dimension_crossing_the_viewport_s_frame_keeps_its_arc_whole_as_its_lines()
        {
            // The length of an arc of a metre's radius round (2, 0) m, from 0° to 90°, shown on an arc 1.5 m out: it
            // starts at (3.5, 0) m, (140, 70) mm, a metre past the viewport's right edge at 2.5 m, 120 mm, and comes
            // back in to end at (2, 1.5) m, (110, 100). A dimension is kept whole when any of it may show, and none of
            // its lines is cut at the frame: its extension line at 0° lies wholly past it. Its arc is whole as they are,
            // one arc of the full sweep, and not chords cut at the frame.
            var arcDimension = new ArcDimension(Pile, new Point2(2, 0), 1, 0, Math.PI / 2, 0.5, "1571", 3.5, SizeUnit.Paper, Bars);
            Scene scene = SheetScene.Of(ModelOnly(Bars, 1, arcDimension));

            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(new[] { typeof(Polyline), typeof(Polyline), typeof(Arc), typeof(Polyline), typeof(Polyline), typeof(Label) },
                         drawn.Select(p => p.GetType()));

            // Still one arc, 30 mm round (110, 70) over the full quarter turn: its start, (140, 70), is past the frame.
            Arc arc = Assert.IsType<Arc>(drawn[2]);
            AssertPoint(arc.Centre, 110, 70);
            Assert.Equal(30, arc.Radius, Digits);
            Assert.Equal(0, arc.StartAngle);
            Assert.Equal(Math.PI / 2, arc.SweepAngle);
            Assert.True(arc.Centre.X + arc.Radius > ModelPaper.MaxX, "The arc starts at " + (arc.Centre.X + arc.Radius) + " mm, not past the viewport's right edge.");
            Assert.Equal(Pile, arc.Entity);
            Assert.Equal(PrintPalette.ThinMm, arc.Stroke.Width);

            // Its two extension lines are whole, 2 DIP off the measured arc and 6 DIP past the dimension arc, a DIP
            // 25.4 / 96 mm: the one at 0° from (130.529, 70) to (141.5875, 70), both past the frame, and the one at 90°
            // from (110, 90.529) to (110, 101.5875).
            Polyline first = (Polyline)drawn[0], second = (Polyline)drawn[1];
            AssertPoint(first.Points[0], 130 + 2 * 25.4 / 96, 70);
            AssertPoint(first.Points[1], 140 + 6 * 25.4 / 96, 70);
            AssertPoint(second.Points[0], 110, 90 + 2 * 25.4 / 96);
            AssertPoint(second.Points[1], 110, 100 + 6 * 25.4 / 96);
        }

        [Fact]
        public void An_arc_dimension_under_an_exaggeration_crossing_the_frame_keeps_its_arc_s_chords_whole()
        {
            // An arc of a metre's radius round (2, -0.5) m, from 0° to 90°, shown on an arc 1.5 m out, under an
            // exaggeration of 2: the arc is no longer round on paper, so it is its chords, as any arc's are. They run
            // from (140, 50) mm, past the viewport's right edge at 120 mm, back in across it to (110, 110). A dimension
            // is kept whole when any of it may show, and none of its parts is cut at the frame: one open line from the
            // arc's start to its end. Cut to the viewport as any other arc is, it would be only the piece inside, from
            // (120, 106.569) on.
            var arcDimension = new ArcDimension(Pile, new Point2(2, -0.5), 1, 0, Math.PI / 2, 0.5, "1571", 3.5, SizeUnit.Paper, Bars);
            Scene scene = SheetScene.Of(ModelOnly(Bars, 2, arcDimension));

            List<Primitive> drawn = Drawn(scene);
            Polyline chords = (Polyline)drawn[2];
            Assert.False(chords.Closed);
            AssertPoint(chords.Points[0], 140, 50);
            AssertPoint(chords.Points[chords.Points.Count - 1], 110, 110);
            // A quarter turn of a 30 mm arc at the chords' tolerance is tens of chords, not three.
            Assert.True(chords.Points.Count > 8, chords.Points.Count + " chord points.");
            Assert.Equal(Pile, chords.Entity);
            Assert.Equal(PrintPalette.ThinMm, chords.Stroke.Width);
        }

        [Fact]
        public void Marker_SizeOnPaper()
        {
            Scene scene = SheetScene.Of(ModelOnly(Bars, 1, new Marker(Pile, new Point2(1, 1), MarkerKind.Ring, 8, SizeUnit.Device, Bars)));

            Marker marker = Assert.IsType<Marker>(Assert.Single(Drawn(scene)));
            AssertPoint(marker.Point, 90, 90);
            Assert.Equal(8 * 25.4 / 96, marker.Size, Digits);
            Assert.Equal(SizeUnit.World, marker.Unit);
            Assert.Equal(MarkerKind.Ring, marker.Kind);
            Assert.Equal(Bars, marker.Role);
            Assert.Equal(Pile, marker.Entity);
        }

        [Fact]
        public void NorthArrow_AndScaleBar_AsThePdfDrawsThem()
        {
            var north = new EntityRef("symbol", "north");
            var bar = new EntityRef("symbol", "bar");
            Sheet sheet = ModelOnly(Dimensions, 1,
                new Symbol(north, SymbolKind.NorthArrow, new Point2(-1, 1), 48),
                new Symbol(bar, SymbolKind.ScaleBar, new Point2(0, -1), 96));
            Scene scene = SheetScene.Of(sheet);
            PaperTransform paper = sheet.Viewports[0].Transform;

            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(6, drawn.Count);

            // The north arrow: its head at (50, 90), s = 48 DIP = 12.7 mm.
            double s = 48 * 25.4 / 96;
            Polygon head = Assert.IsType<Polygon>(drawn[0]);
            Assert.Equal(SheetRoles.Symbol, head.FillRole);
            Assert.Equal(FillPattern.Solid, head.Pattern);
            Assert.Equal(4, head.Outer.Count);
            AssertPoint(head.Outer[0], 50, 90 + s / 2);
            AssertPoint(head.Outer[1], 50 + s / 4, 90 - s / 2);
            AssertPoint(head.Outer[2], 50, 90 - s / 4);
            AssertPoint(head.Outer[3], 50 - s / 4, 90 - s / 2);
            Assert.Equal(north, head.Entity);
            Label n = Assert.IsType<Label>(drawn[1]);
            Assert.Equal("N", n.Text);
            AssertPoint(n.Anchor, 50, 90 + s / 2);
            Assert.Equal(s * 0.4 * Label.CapHeightPerEm, n.Size, Digits);
            Assert.Equal(LabelAlignment.BottomCentre, n.Alignment);
            Assert.Equal(SizeUnit.World, n.Unit);
            Assert.Equal(0, n.Angle);
            Assert.Equal(SheetRoles.Symbol, n.Role);
            Assert.Equal(north, n.Entity);

            // The scale bar: from (70, 50), s = 96 DIP = 25.4 mm.
            double b = 96 * 25.4 / 96, tick = b / 6;
            Polyline line = Assert.IsType<Polyline>(drawn[2]);
            AssertPoint(line.Points[0], 70, 50);
            AssertPoint(line.Points[1], 70 + b, 50);
            Polyline left = Assert.IsType<Polyline>(drawn[3]), right = Assert.IsType<Polyline>(drawn[4]);
            AssertPoint(left.Points[0], 70, 50 - tick);
            AssertPoint(left.Points[1], 70, 50 + tick);
            AssertPoint(right.Points[0], 70 + b, 50 - tick);
            AssertPoint(right.Points[1], 70 + b, 50 + tick);
            foreach (Polyline part in new[] { line, left, right })
            {
                Assert.Equal(SheetRoles.Symbol, part.Stroke.Role);
                Assert.Equal(0.25, part.Stroke.Width);
                Assert.Equal(SizeUnit.World, part.Stroke.Unit);
                Assert.Equal(bar, part.Entity);
            }
            Label metres = Assert.IsType<Label>(drawn[5]);
            Assert.Equal(SymbolLayout.ScaleBarText(paper.View, b), metres.Text);
            AssertPoint(metres.Anchor, 70 + b / 2, 50 + b / 6);
            Assert.Equal(b / 3 * Label.CapHeightPerEm, metres.Size, Digits);
            Assert.Equal(LabelAlignment.BottomCentre, metres.Alignment);
            Assert.Equal(SizeUnit.World, metres.Unit);
            Assert.Equal(0, metres.Angle);
            Assert.Equal(SheetRoles.Symbol, metres.Role);
            Assert.Equal(bar, metres.Entity);
        }

        [Fact]
        public void Layers_KeepOrderRoleAndPriority()
        {
            Primitive Line() => new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Concrete));
            var first = new Scene(new Point2(0, 0), new[]
            {
                new Layer("a", Concrete, new[] { Line() }, 2),
                new Layer("b", Bars, new Primitive[] { new Polyline(default(EntityRef), new[] { new Point2(50, 50), new Point2(60, 50) }, false, Stroke(Bars)) }, 5),
            }, 1, "first");
            var second = new Scene(new Point2(0, 0), new[] { new Layer("a", Dimensions, new[] { Line() }, 7) }, 1, "second");
            Scene scene = SheetScene.Of(new Sheet(SheetSize.A3, new[]
            {
                new Viewport("one", first, Model()),
                new Viewport("two", second, PaperTransform.AtRatio(new Bounds(200, 20, 300, 120), 50, 1, new Point2(0, 0))),
            }, SamplePrint.Palette));

            Assert.Equal(new[] { "sheet.paper", "0:a", "1:a" }, scene.Layers.Select(layer => layer.Id).ToArray());
            Assert.Equal(new[] { SheetRoles.Paper, Concrete, Dimensions }, scene.Layers.Select(layer => layer.Role).ToArray());
            Assert.Equal(new[] { 0, 2, 7 }, scene.Layers.Select(layer => layer.HitPriority).ToArray());
        }

        [Fact]
        public void Entities_AreKept()
        {
            var a = new EntityRef("row", "1");
            var b = new EntityRef("row", "2");
            var c = new EntityRef("row", "3");
            var d = new EntityRef("row", "4");
            Scene scene = SheetScene.Of(ModelOnly(Bars, 1,
                new Polyline(a, new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Bars)),
                new Arc(b, new Point2(0, 0), 0.5, 0, Math.PI, Stroke(Bars)),
                new Polygon(c, Square(-1, -1, 1, 1), null, Concrete, Stroke(Bars)),
                new Label(d, new Point2(0, 0), "x", 3.5, SizeUnit.Paper, LabelAlignment.Centre, 0, Bars)));

            List<Primitive> drawn = Drawn(scene);
            Assert.Equal(5, drawn.Count);
            Assert.Equal(a, drawn[0].Entity);
            Assert.Equal(b, drawn[1].Entity);
            Assert.IsType<Polygon>(drawn[2]);
            Assert.Equal(c, drawn[2].Entity);
            Assert.IsType<Polyline>(drawn[3]);
            Assert.Equal(c, drawn[3].Entity);
            Assert.Equal(d, drawn[4].Entity);
        }

        [Fact]
        public void Version_SameSheetSameVersion_ChangedSceneOrPlaceChanges()
        {
            Primitive line = new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Concrete));
            Sheet Make(string version, Point2 centre) => new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(new Point2(0, 0), new[] { new Layer("a", Concrete, new[] { line }, 0) }, 1, version),
                             PaperTransform.AtRatio(ModelPaper, 50, 1, centre)),
            }, SamplePrint.Palette);

            string v = SheetScene.Of(Make("v1", new Point2(0, 0))).Version;
            Assert.StartsWith("sheet 297x210", v);
            Assert.Equal(v, SheetScene.Of(Make("v1", new Point2(0, 0))).Version);
            Assert.NotEqual(v, SheetScene.Of(Make("v2", new Point2(0, 0))).Version);
            Assert.NotEqual(v, SheetScene.Of(Make("v1", new Point2(0.5, 0))).Version);
            Assert.NotEqual(v, SheetScene.Of(new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(new Point2(0, 0), new[] { new Layer("a", Concrete, new[] { line }, 0) }, 1, "v1"),
                             PaperTransform.AtRatio(ModelPaper, 100, 1, new Point2(0, 0))),
            }, SamplePrint.Palette)).Version);
        }

        [Fact]
        public void Version_ChangesWhenTheViewportMovesOnPaper_OrIsExaggerated()
        {
            Primitive line = new Polyline(default(EntityRef), new[] { new Point2(0, 0), new Point2(1, 0) }, false, Stroke(Concrete));
            string Of(Bounds rectangle, double exaggeration, Point2 centre) => SheetScene.Of(new Sheet(SheetSize.A4, new[]
            {
                new Viewport("model", new Scene(new Point2(0, 0), new[] { new Layer("a", Concrete, new[] { line }, 0) }, exaggeration, "v1"),
                             PaperTransform.AtRatio(rectangle, 50, exaggeration, centre)),
            }, SamplePrint.Palette)).Version;

            string v = Of(ModelPaper, 1, new Point2(0, 0));
            Assert.Equal(v, Of(ModelPaper, 1, new Point2(0, 0)));
            // Only the left edge moves; only the exaggeration changes; only the centre moves, up.
            Assert.NotEqual(v, Of(new Bounds(10, 20, 120, 120), 1, new Point2(0, 0)));
            Assert.NotEqual(v, Of(ModelPaper, 2, new Point2(0, 0)));
            Assert.NotEqual(v, Of(ModelPaper, 1, new Point2(0, 0.5)));
        }

        [Fact]
        public void Texts_MatchThePdf()
        {
            SheetSize size = SheetSize.A3;
            Layer table = SheetTable.Build("sheet.title", new Point2(300, 60), new[]
            {
                new SheetTableRow(8, new[] { new SheetCell(40, "PROJECT", LabelAlignment.MiddleLeft), new SheetCell(60, "Pile P1\r\nsecond line", LabelAlignment.MiddleLeft) }),
                new SheetTableRow(8, new[] { new SheetCell(40, "SCALE", LabelAlignment.MiddleLeft), new SheetCell(60, " ", LabelAlignment.MiddleLeft) }),
            }, 2.5);
            var paper = new Scene(new Point2(0, 0), new[] { SheetFrame.Build(size, SheetFrame.DefaultMarginMm), SheetFrame.BuildGrid(size, SheetFrame.DefaultMarginMm), table }, 1, "paper");
            var model = new Scene(new Point2(0, 0), new[]
            {
                new Layer("dims", Dimensions, new Primitive[]
                {
                    new Dimension(default(EntityRef), new Point2(-1, -1), new Point2(1, -1), -0.5, "2000", 3.5, SizeUnit.Paper, null, Dimensions),
                    new Label(default(EntityRef), new Point2(-2, 2), "P1\n\nTOP", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions),
                    new Label(default(EntityRef), new Point2(40, 40), "OUTSIDE", 3.5, SizeUnit.Paper, LabelAlignment.BottomLeft, 0, Dimensions),
                    new Symbol(default(EntityRef), SymbolKind.NorthArrow, new Point2(2, 2), 48),
                    new Symbol(default(EntityRef), SymbolKind.ScaleBar, new Point2(-2, -2), 96),
                }, 1),
            }, 1, "model");
            var sheet = new Sheet(size, new[]
            {
                Viewport.PaperSpace("paper", paper, size),
                new Viewport("model", model, Model()),
            }, SamplePrint.Palette);

            string texts = string.Concat(SheetScene.Of(sheet).Layers.SelectMany(layer => layer.Primitives).OfType<Label>()
                .SelectMany(label => label.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                .Where(line => !string.IsNullOrWhiteSpace(line)));

            Assert.DoesNotContain("OUTSIDE", texts);
            Assert.Contains("P1TOP", texts);
            Assert.Equal(SheetPdf.TextOf(sheet), texts);
        }

        [Fact]
        public void UnknownPrimitive_Throws()
        {
            Exception error = Assert.Throws<InvalidOperationException>(() => SheetScene.Of(ModelOnly(Bars, 1, new Odd())));
            Assert.Equal("The sheet's scene has no drawing for Odd.", error.Message);
        }

        // A primitive the flatten has no case for.
        private sealed class Odd : Primitive
        {
            public Odd() : base(default(EntityRef), new Bounds(0, 0, 1, 1))
            {
            }

            internal override double DeviceReach(ViewTransform view) => 0;
        }
    }
}
