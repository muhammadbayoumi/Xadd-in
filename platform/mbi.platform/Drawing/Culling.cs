using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Which primitives a view can show, decided in the scene before anything is converted (design-shell.md 8.2): a
    /// primitive is skipped when its bounds, grown by what it draws beyond them on screen, miss the view grown by a margin.
    /// </summary>
    public static class Culling
    {
        /// <summary>The layer's primitives that may show in the view, in drawing order.</summary>
        /// <param name="layer">The layer.</param>
        /// <param name="view">The view.</param>
        /// <param name="marginPixels">How far past the device's edges, in device pixels, a primitive still counts.</param>
        /// <exception cref="ArgumentNullException">The layer or the view is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The margin is negative, not finite, or over <see cref="ViewTransform.MostMargin"/>.</exception>
        public static IReadOnlyList<Primitive> Visible(Layer layer, ViewTransform view, double marginPixels)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            if (view == null) throw new ArgumentNullException(nameof(view));
            Bounds shown = view.VisibleWorld(marginPixels);
            return layer.Primitives.Where(primitive => Grown(primitive, view).Intersects(shown)).ToList();
        }

        /// <summary>The primitive's bounds grown by its reach on screen, turned into metres across and up.</summary>
        internal static Bounds Grown(Primitive primitive, ViewTransform view)
        {
            double reach = primitive.DeviceReach(view);
            return primitive.Bounds.Inflate(reach / view.Scale, reach / (view.Scale * view.VerticalExaggeration));
        }
    }
}
