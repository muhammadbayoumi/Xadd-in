using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using mbi.platform;
using mbi.platform.drawing;
using Xunit;

namespace Platform.Tests.Drawing
{
    /// <summary>
    /// Culling (design-shell.md 8.2): a shape is skipped only when nothing it draws can show, for every kind, every unit,
    /// at exaggerations of 0.3, 1 and 2 (#141 part 2's addendum, decisions 1 to 3).
    /// </summary>
    public class CullingTests
    {
        private static readonly Size Screen = new Size(640, 480);

        public static IEnumerable<object[]> Cases()
        {
            foreach (SizeUnit unit in new[] { SizeUnit.Device, SizeUnit.Paper, SizeUnit.World })
            foreach (double ve in new[] { 0.3, 1, 2 })
            foreach (double dpi in new[] { 96.0, 144 })
                yield return new object[] { unit, ve, dpi };
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void A_shape_that_draws_half_a_pixel_into_the_device_from_any_side_is_kept(SizeUnit unit, double ve, double dpi)
        {
            foreach (Primitive shape in KindSamples.All(unit, new Point2(2_700_100.125, 1_234_050.25)))
            {
                var layer = new Layer("one", "drawing.structure", new[] { shape }, 0);
                foreach (Side side in Enum.GetValues(typeof(Side)))
                {
                    ViewTransform view = Beside(shape, side, 0.5, ve, dpi);

                    Assert.True(Culling.Visible(layer, view, 0).Contains(shape),
                        shape.GetType().Name + " in " + unit + " at " + ve + " and " + dpi + " DPI draws 0.5 px into the device from the " + side + " but was skipped.");
                }
            }
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void A_shape_that_draws_far_from_the_device_on_any_side_is_skipped(SizeUnit unit, double ve, double dpi)
        {
            foreach (Primitive shape in KindSamples.All(unit, new Point2(2_700_100.125, 1_234_050.25)))
            {
                var layer = new Layer("one", "drawing.structure", new[] { shape }, 0);
                foreach (Side side in Enum.GetValues(typeof(Side)))
                {
                    ViewTransform view = Beside(shape, side, -400, ve, dpi);

                    Assert.Empty(Culling.Visible(layer, view, 0));
                    Assert.Single(Culling.Visible(layer, view, 400 + 1));
                }
            }
        }

        [Fact]
        public void The_kept_shapes_come_in_the_layers_order()
        {
            IReadOnlyList<Primitive> all = KindSamples.All(SizeUnit.Device, new Point2(0, 0));
            var far = new Marker(default(EntityRef), new Point2(1000, 1000), MarkerKind.Dot, 4, SizeUnit.Device, "drawing.bar");
            var layer = new Layer("all", "drawing.structure", all.Take(3).Concat(new[] { far }).Concat(all.Skip(3)).ToList(), 0);
            var view = new ViewTransform(40, 1, new Point2(1, 1), Screen, 96);

            IReadOnlyList<Primitive> kept = Culling.Visible(layer, view, 8);

            Assert.Equal(all, kept);
        }

        [Fact]
        public void Culling_refuses_a_missing_layer_or_view_and_a_margin_out_of_range()
        {
            var layer = new Layer("none", "drawing.structure", new Primitive[0], 0);
            var view = new ViewTransform(1, 1, new Point2(0, 0), Screen, 96);

            Assert.Equal("layer", Assert.Throws<ArgumentNullException>(() => Culling.Visible(null, view, 0)).ParamName);
            Assert.Equal("view", Assert.Throws<ArgumentNullException>(() => Culling.Visible(layer, null, 0)).ParamName);
            Assert.Equal("marginPixels", Assert.Throws<ArgumentOutOfRangeException>(() => Culling.Visible(layer, view, -1)).ParamName);
            Assert.Equal("marginPixels", Assert.Throws<ArgumentOutOfRangeException>(() => Culling.Visible(layer, view, ViewTransform.MostMargin * 2)).ParamName);
            Assert.Empty(Culling.Visible(layer, view, 0));
        }

        public enum Side
        {
            Left,
            Right,
            Above,
            Below,
        }

        /// <summary>
        /// A view of 50 px a metre that puts the shape just outside one side of the device, so what it draws reaches
        /// <paramref name="into"/> pixels into the device past that side; a negative number keeps it that far away.
        /// </summary>
        internal static ViewTransform Beside(Primitive shape, Side side, double into, double ve, double dpi)
        {
            var view = new ViewTransform(50, ve, KindSamples.Geometry(shape).Centre, Screen, dpi);
            Bounds geometry = KindSamples.Geometry(shape);
            double drawn = KindSamples.Drawn(shape, view);
            double left = (geometry.MinX - view.WorldCentre.X) * view.Scale + Screen.Width / 2.0 - drawn;
            double right = (geometry.MaxX - view.WorldCentre.X) * view.Scale + Screen.Width / 2.0 + drawn;
            double top = Screen.Height / 2.0 - (geometry.MaxY - view.WorldCentre.Y) * view.Scale * ve - drawn;
            double bottom = Screen.Height / 2.0 - (geometry.MinY - view.WorldCentre.Y) * view.Scale * ve + drawn;
            switch (side)
            {
                case Side.Left: return view.PanBy(new SizeF((float)(into - right), 0));
                case Side.Right: return view.PanBy(new SizeF((float)(Screen.Width - into - left), 0));
                case Side.Above: return view.PanBy(new SizeF(0, (float)(into - bottom)));
                case Side.Below: return view.PanBy(new SizeF(0, (float)(Screen.Height - into - top)));
                default: throw new ArgumentOutOfRangeException(nameof(side), side, "No such side.");
            }
        }
    }
}
