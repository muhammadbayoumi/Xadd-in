namespace mbi.platform.drawing
{
    /// <summary>
    /// A shape of a scene (design-shell.md 8.1): plain, immutable data that a module builds off the UI thread. The set is
    /// closed, so every renderer (the screen now; print and DXF later) knows every kind it walks.
    /// </summary>
    public abstract class Primitive
    {
        internal Primitive(EntityRef entity, Bounds bounds)
        {
            Entity = entity;
            Bounds = bounds;
        }

        /// <summary>What the shape is: it links rows, findings and the selection. Empty for drawing only, which is never picked.</summary>
        public EntityRef Entity { get; }

        /// <summary>
        /// Where the shape lies in the scene, computed once: its geometry, and the disc of a marker or the box of a label
        /// sized in world units. A stroke's width adds nothing here, in any unit: how far a stroke reaches depends on how it
        /// is drawn (its joins, its caps, and its pen under a vertical exaggeration), so the view grows these bounds by it on
        /// screen, where the zoom, the exaggeration and the pen are known. A size in device or paper units adds nothing here
        /// either.
        /// </summary>
        public Bounds Bounds { get; }

        /// <summary>
        /// How far past <see cref="Bounds"/>, in device pixels and on every side, the shape may draw in a view: half its
        /// stroke's width; half a marker's size and half its outline's; a label's reach; a symbol's size. Strokes are drawn
        /// with round joins and flat caps, so no corner or end reaches further than half the width. A size in world units
        /// counts too: it keeps its shape under a vertical exaggeration, drawn at the scale across, so below an
        /// exaggeration of 1 it reaches further up than its world bounds. Culling grows the bounds by it, so nothing that
        /// shows is skipped.
        /// </summary>
        internal abstract double DeviceReach(ViewTransform view);

        /// <summary>Half a stroke's width, in device pixels; 0 for no stroke.</summary>
        internal static double HalfWidth(StrokeStyle? stroke, ViewTransform view)
            => stroke.HasValue ? view.PixelsOf(stroke.Value.Width, stroke.Value.Unit) / 2 : 0;
    }
}
