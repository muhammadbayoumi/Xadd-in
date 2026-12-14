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
    }
}
