using System;
using System.Collections.Generic;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// SceneEntities (design-shell.md 8.3 and 10.2): the entities a scene draws, each once in keyboard order, the
    /// shapes that show each one, and the keyboard's step from one entity to the next.
    /// </summary>
    public class SceneEntitiesTests
    {
        private static readonly EntityRef P1 = new EntityRef("pile", "P1");
        private static readonly EntityRef P2 = new EntityRef("pile", "P2");
        private static readonly EntityRef P3 = new EntityRef("pile", "P3");
        private static readonly EntityRef P4 = new EntityRef("pile", "P4");
        private static readonly EntityRef P5 = new EntityRef("pile", "P5");

        // The scene of Order_visits_layers_by_priority_then_in_the_scene_s_order, which the tests of Next share. In the
        // scene's order: "a" (priority 0) with P1 and P2, "b" (2) with P3, "c" (0) with P4, and "d" (2) with P5.
        private static SceneEntities TwoPriorities()
            => new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("a", "drawing.structure", new Primitive[] { Dot(P1, 0), Dot(P2, 1) }, 0),
                new Layer("b", "drawing.structure", new Primitive[] { Dot(P3, 2) }, 2),
                new Layer("c", "drawing.structure", new Primitive[] { Dot(P4, 3) }, 0),
                new Layer("d", "drawing.structure", new Primitive[] { Dot(P5, 4) }, 2),
            }, 1, "v1"));

        private static Marker Dot(string key, double x) => Dot(new EntityRef("pile", key), x);

        private static Marker Dot(EntityRef entity, double x)
            => new Marker(entity, new Point2(x, 0), MarkerKind.Dot, 8, SizeUnit.Device, "drawing.bar");

        [Fact]
        public void Order_visits_layers_by_priority_then_in_the_scene_s_order()
        {
            // The layers of priority 2 come first, then those of 0, each in the scene's order; in a layer, its shapes.
            Assert.Equal(new[] { "P3", "P5", "P1", "P2", "P4" }, TwoPriorities().Order.Select(e => e.Key));
        }

        [Fact]
        public void Each_entity_is_listed_once_at_its_first_shape()
        {
            // "high" is visited first: Y takes the place of its shape there, and Z is listed once for two shapes.
            var twice = new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("low", "drawing.structure", new Primitive[] { Dot("X", 0), Dot("Y", 1) }, 0),
                new Layer("high", "drawing.structure", new Primitive[] { Dot("Y", 2), Dot("Z", 3), Dot("Z", 4) }, 1),
            }, 1, "v1"));
            Assert.Equal(new[] { "Y", "Z", "X" }, twice.Order.Select(e => e.Key));

            // Keys in another case are one entity, which keeps the spelling of the first key met.
            var cased = new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure",
                          new Primitive[] { Dot("p-01", 0), Dot("P-01", 1), Dot("Q-01", 2) }, 0),
            }, 1, "v1"));
            Assert.Equal(new[] { "p-01", "Q-01" }, cased.Order.Select(e => e.Key));

            // A shape with an empty entity is drawing only.
            var drawingOnly = new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure", new Primitive[] { Dot(default(EntityRef), 0), Dot(P1, 1) }, 0),
            }, 1, "v1"));
            Assert.Equal(new[] { "P1" }, drawingOnly.Order.Select(e => e.Key));
        }

        [Fact]
        public void ShapesOf_lists_an_entity_s_shapes_in_drawing_order()
        {
            // The same layers as the first scene of the test above, each dot kept so that it is known by reference.
            Marker lowX = Dot("X", 0), lowY = Dot("Y", 1);
            Marker highY = Dot("Y", 2), firstZ = Dot("Z", 3), secondZ = Dot("Z", 4);
            var entities = new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("low", "drawing.structure", new Primitive[] { lowX, lowY }, 0),
                new Layer("high", "drawing.structure", new Primitive[] { highY, firstZ, secondZ }, 1),
            }, 1, "v1"));

            IReadOnlyList<Primitive> ofY = entities.ShapesOf(new EntityRef("pile", "Y"));
            Assert.Equal(2, ofY.Count);
            Assert.Same(lowY, ofY[0]);
            Assert.Same(highY, ofY[1]);

            IReadOnlyList<Primitive> ofZ = entities.ShapesOf(new EntityRef("pile", "Z"));
            Assert.Equal(2, ofZ.Count);
            Assert.Same(firstZ, ofZ[0]);
            Assert.Same(secondZ, ofZ[1]);
        }

        [Fact]
        public void ShapesOf_finds_a_key_again_in_another_case_and_in_a_new_scene()
        {
            // v1 spells the key "P-01"; v2, a new version of the same scene, spells it "p-01".
            var v1 = new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure", new Primitive[] { Dot("P-01", 0) }, 0),
            }, 1, "v1");
            Marker inV2 = Dot("p-01", 0);
            var v2 = new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure", new Primitive[] { inV2 }, 0),
            }, 1, "v2");
            EntityRef selected = new SceneEntities(v1).Order.Single();
            var entities = new SceneEntities(v2);

            Assert.Same(inV2, Assert.Single(entities.ShapesOf(selected)));
            Assert.Empty(entities.ShapesOf(new EntityRef("Pile", "P-01")));
        }

        [Fact]
        public void ShapesOf_is_empty_for_an_empty_entity_and_for_one_not_drawn()
        {
            var entities = new SceneEntities(new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure", new Primitive[] { Dot(default(EntityRef), 0), Dot(P1, 1) }, 0),
            }, 1, "v1"));

            Assert.Empty(entities.ShapesOf(default(EntityRef)));
            Assert.Empty(entities.ShapesOf(new EntityRef("pile", "P-99")));
        }

        [Fact]
        public void Next_steps_through_the_order_and_stops_past_either_end()
        {
            var entities = TwoPriorities();

            Assert.Equal(P5, entities.Next(P3, true));
            Assert.Equal(P3, entities.Next(P5, false));
            Assert.Equal(P4, entities.Next(P2, true));
            Assert.True(entities.Next(P4, true).IsEmpty);
            Assert.True(entities.Next(P3, false).IsEmpty);
        }

        [Fact]
        public void Next_from_nothing_starts_at_either_end()
        {
            var entities = TwoPriorities();
            var undrawn = new EntityRef("pile", "P-99");

            Assert.Equal(P3, entities.Next(default(EntityRef), true));
            Assert.Equal(P4, entities.Next(default(EntityRef), false));
            Assert.Equal(P3, entities.Next(undrawn, true));
            Assert.Equal(P4, entities.Next(undrawn, false));
        }

        [Fact]
        public void Next_with_no_entities_is_empty()
        {
            Scene none = new Scene(new Point2(0, 0), new Layer[0], 1, "v1");
            Scene drawingOnly = new Scene(new Point2(0, 0), new[]
            {
                new Layer("piles", "drawing.structure", new Primitive[] { Dot(default(EntityRef), 0) }, 0),
            }, 1, "v1");

            foreach (Scene scene in new[] { none, drawingOnly })
            {
                var entities = new SceneEntities(scene);

                Assert.Empty(entities.Order);
                Assert.True(entities.Next(default(EntityRef), true).IsEmpty);
                Assert.True(entities.Next(default(EntityRef), false).IsEmpty);
                Assert.True(entities.Next(P1, true).IsEmpty);
                Assert.True(entities.Next(P1, false).IsEmpty);
            }
        }

        [Fact]
        public void The_lists_cannot_be_changed()
        {
            var entities = TwoPriorities();

            Assert.Throws<NotSupportedException>(() =>
                ((IList<EntityRef>)entities.Order).Add(new EntityRef("pile", "P9")));
            Assert.Throws<NotSupportedException>(() =>
                ((IList<Primitive>)entities.ShapesOf(P1)).Add(Dot("P9", 9)));
        }

        [Fact]
        public void A_null_scene_is_refused()
        {
            Assert.Equal("scene", Assert.Throws<ArgumentNullException>(() => new SceneEntities(null)).ParamName);
        }
    }
}
