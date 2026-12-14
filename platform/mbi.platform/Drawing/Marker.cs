namespace mbi.platform.drawing
{
    /// <summary>The shape of a marker.</summary>
    public enum MarkerKind
    {
        /// <summary>A filled disc.</summary>
        Dot,

        /// <summary>Two crossing strokes.</summary>
        Cross,

        /// <summary>A circle's outline.</summary>
        Ring,
    }

    /// <summary>
    /// A mark at a point, sized in any unit: in device or paper units it keeps its size on screen at every zoom; in world
    /// units it is drawn to scale.
    /// </summary>
    public sealed class Marker : Primitive
    {
        /// <summary>Creates a marker.</summary>
        /// <param name="entity">What the marker stands for; empty for drawing only.</param>
        /// <param name="point">Where its centre is.</param>
        /// <param name="kind">Its shape.</param>
        /// <param name="size">Its full width, over 0, in <paramref name="unit"/>.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="role">The colour role.</param>
        /// <exception cref="System.ArgumentException">The role is null, empty or white space.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">The size is not over 0, or an enum value is undefined.</exception>
        public Marker(EntityRef entity, Point2 point, MarkerKind kind, double size, SizeUnit unit, string role)
            : base(entity, WorldBounds(point, Require.Positive(size, nameof(size)), Require.Defined(unit, nameof(unit))))
        {
            Point = point;
            Kind = Require.Defined(kind, nameof(kind));
            Size = size;
            Unit = unit;
            Role = Require.Text(role, nameof(role));
        }

        /// <summary>Where its centre is.</summary>
        public Point2 Point { get; }

        /// <summary>Its shape.</summary>
        public MarkerKind Kind { get; }

        /// <summary>Its full width, in <see cref="Unit"/>.</summary>
        public double Size { get; }

        /// <summary>The unit of <see cref="Size"/>.</summary>
        public SizeUnit Unit { get; }

        /// <summary>The colour role.</summary>
        public string Role { get; }

        private static Bounds WorldBounds(Point2 point, double size, SizeUnit unit)
            => unit == SizeUnit.World ? Bounds.Of(point).Inflate(size / 2, size / 2) : Bounds.Of(point);
    }
}
