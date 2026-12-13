using System;
using System.Collections.Generic;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>Layer and Scene (design-shell.md 8.1): the drawing as plain data, its layers and its extents.</summary>
    public class SceneTests
    {
        private static readonly StrokeStyle Line = new StrokeStyle("drawing.structure", LineKind.Solid, 1, SizeUnit.Device);

        private static Point2 P(double x, double y) => new Point2(x, y);

        private static Polyline Segment(double x1, double y1, double x2, double y2)
            => new Polyline(default(EntityRef), new[] { P(x1, y1), P(x2, y2) }, false, Line);

        [Fact]
        public void A_layer_keeps_a_copy_of_its_primitives_and_lies_in_their_union()
        {
            var primitives = new List<Primitive> { Segment(0, 0, 1, 1), Segment(-2, 3, 0, 5) };

            var layer = new Layer("bars", "drawing.bar", primitives, 2);
            primitives.Clear();

            Assert.Equal("bars", layer.Id);
            Assert.Equal("drawing.bar", layer.Role);
            Assert.Equal(2, layer.HitPriority);
            Assert.Equal(2, layer.Primitives.Count);
            Assert.Equal(new Bounds(-2, 0, 1, 5), layer.Bounds);
        }

        [Fact]
        public void A_layer_with_no_primitives_is_allowed_and_lies_nowhere()
        {
            var layer = new Layer("empty", "drawing.annotation", new Primitive[0], 0);

            Assert.Empty(layer.Primitives);
            Assert.True(layer.Bounds.IsEmpty);
        }

        [Fact]
        public void A_layer_refuses_a_blank_id_or_role_and_a_null_list_or_primitive()
        {
            Assert.Throws<ArgumentException>(() => new Layer(" ", "r", new Primitive[0], 0));
            Assert.Throws<ArgumentException>(() => new Layer("id", null, new Primitive[0], 0));
            Assert.Throws<ArgumentNullException>(() => new Layer("id", "r", null, 0));
            var item = Assert.Throws<ArgumentException>(() => new Layer("id", "r", new Primitive[] { Segment(0, 0, 1, 1), null }, 0));
            Assert.Contains("Item 1", item.Message);
        }

        [Fact]
        public void A_scene_keeps_its_origin_layers_exaggeration_and_version_and_lies_in_its_layers()
        {
            var origin = new Point2(2_700_000, 1_234_000);
            var layers = new List<Layer>
            {
                new Layer("grid", "drawing.grid-minor", new Primitive[] { Segment(0, 0, 100, 0) }, 0),
                new Layer("structure", "drawing.structure", new Primitive[] { Segment(20, -5, 30, 12) }, 1),
                new Layer("notes", "drawing.annotation", new Primitive[0], 0),
            };

            var scene = new Scene(origin, layers, 2, "sha256:0f3a");
            layers.Clear();

            Assert.Equal(origin, scene.LocalOrigin);
            Assert.Equal(new[] { "grid", "structure", "notes" }, new[] { scene.Layers[0].Id, scene.Layers[1].Id, scene.Layers[2].Id });
            Assert.Equal(2, scene.VerticalExaggeration);
            Assert.Equal("sha256:0f3a", scene.Version);
            Assert.Equal(new Bounds(0, -5, 100, 12), scene.Extents);
        }

        [Fact]
        public void A_scene_of_empty_layers_or_none_lies_nowhere()
        {
            Assert.True(new Scene(P(0, 0), new Layer[0], 1, "v").Extents.IsEmpty);
            Assert.True(new Scene(P(0, 0), new[] { new Layer("a", "r", new Primitive[0], 0) }, 1, "v").Extents.IsEmpty);
        }

        [Fact]
        public void Layer_ids_are_unique_in_a_scene_as_exact_text()
        {
            var a = new Layer("bars", "r", new Primitive[0], 0);
            var b = new Layer("bars", "r", new Primitive[0], 1);
            var c = new Layer("Bars", "r", new Primitive[0], 1);

            var repeated = Assert.Throws<ArgumentException>(() => new Scene(P(0, 0), new[] { a, b }, 1, "v"));
            Assert.Contains("\"bars\"", repeated.Message);
            Assert.Equal(2, new Scene(P(0, 0), new[] { a, c }, 1, "v").Layers.Count);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void A_scene_refuses_an_exaggeration_that_is_not_a_finite_number_over_zero(double exaggeration)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Scene(P(0, 0), new Layer[0], exaggeration, "v"));
        }

        [Fact]
        public void A_scene_refuses_a_blank_version_and_a_null_list_or_layer()
        {
            Assert.Throws<ArgumentException>(() => new Scene(P(0, 0), new Layer[0], 1, ""));
            Assert.Throws<ArgumentNullException>(() => new Scene(P(0, 0), null, 1, "v"));
            Assert.Throws<ArgumentException>(() => new Scene(P(0, 0), new Layer[] { null }, 1, "v"));
        }

        [Fact]
        public void A_scene_built_from_grid_coordinates_keeps_millimetres_relative_to_its_origin()
        {
            // As a module builds it (design-shell.md 8.1): grid coordinates near 2.7 million metres, the origin taken
            // off in double before the primitive exists, so the scene holds small numbers.
            var origin = new Point2(2_700_000, 1_234_000);
            Point2 first = new Point2(2_700_100.001, 1_234_050.002).RelativeTo(origin);
            Point2 second = new Point2(2_700_100.002, 1_234_050.004).RelativeTo(origin);

            var scene = new Scene(origin, new[] { new Layer("axis", "drawing.alignment", new Primitive[]
            {
                new Polyline(new EntityRef("axis", "A"), new[] { first, second }, false, Line),
            }, 0) }, 1, "v");

            Assert.Equal(100.001, scene.Extents.MinX, 1e-9);
            Assert.Equal(0.001, scene.Extents.Width, 1e-9);
            Assert.Equal(0.002, scene.Extents.Height, 1e-9);
        }
    }
}
