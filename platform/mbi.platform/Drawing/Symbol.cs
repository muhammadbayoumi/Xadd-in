namespace mbi.platform.drawing
{
    /// <summary>The kind of a drawing symbol.</summary>
    public enum SymbolKind
    {
        /// <summary>An arrow pointing up the y axis, marked N.</summary>
        NorthArrow,

        /// <summary>A bar of round lengths at the drawing's scale.</summary>
        ScaleBar,
    }

    /// <summary>
    /// A north arrow or a scale bar at an anchor, sized in device-independent pixels (design-shell.md 8.1). The renderer
    /// draws it no further than <see cref="Size"/> from the anchor on each axis, so its bounds in the scene are the
    /// anchor alone. Its reach on the device (DeviceReach) is that size in pixels, and the hit test measures from the
    /// same square.
    /// </summary>
    public sealed class Symbol : Primitive
    {
        /// <summary>Creates a symbol.</summary>
        /// <exception cref="System.ArgumentOutOfRangeException">A coordinate of the anchor passes <see cref="Scene.MostCoordinate"/>, the size is not over 0 and at most <see cref="Scene.MostSize"/>, or the kind is undefined.</exception>
        public Symbol(EntityRef entity, SymbolKind kind, Point2 anchor, double size)
            : base(entity, Bounds.Of(Require.Point(anchor, nameof(anchor))))
        {
            Kind = Require.Defined(kind, nameof(kind));
            Anchor = anchor;
            Size = Require.Size(size, nameof(size));
        }

        /// <summary>A north arrow or a scale bar.</summary>
        public SymbolKind Kind { get; }

        /// <summary>The point it is drawn at.</summary>
        public Point2 Anchor { get; }

        /// <summary>Its size, in device-independent pixels.</summary>
        public double Size { get; }

        internal override double DeviceReach(ViewTransform view) => view.PixelsOf(Size, SizeUnit.Device);
    }
}
