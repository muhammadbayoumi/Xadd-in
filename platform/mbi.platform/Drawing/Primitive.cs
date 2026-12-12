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

        /// <summary>Where the shape lies in the scene, computed once. A size in device or paper units adds nothing here.</summary>
        public Bounds Bounds { get; }
    }
}
