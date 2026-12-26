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
    /// units it is drawn at the scale across, and keeps its shape under a vertical exaggeration
    /// (<see cref="ViewTransform.DeviceLength"/>). A cross and a ring are drawn with a pen <see cref="OutlineWidth"/>
    /// device-independent pixels wide, centred on their shape.
    /// </summary>
    public sealed class Marker : Primitive
    {
        /// <summary>Creates a marker.</summary>
        /// <param name="entity">What the marker stands for; empty for drawing only.</param>
        /// <param name="point">Where its centre is.</param>
        /// <param name="kind">Its shape.</param>
        /// <param name="size">Its full width, over 0 and at most <see cref="Scene.MostSize"/>, in <paramref name="unit"/>.</param>
        /// <param name="unit">The unit of <paramref name="size"/>.</param>
        /// <param name="role">The colour role.</param>
        /// <exception cref="System.ArgumentException">The role is null, empty or white space.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">A coordinate of the point passes <see cref="Scene.MostCoordinate"/>, the size is out of range, or an enum value is undefined.</exception>
        public Marker(EntityRef entity, Point2 point, MarkerKind kind, double size, SizeUnit unit, string role)
            : base(entity, WorldBounds(Require.Point(point, nameof(point)), Require.Size(size, nameof(size)), Require.Defined(unit, nameof(unit))))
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

        /// <summary>
        /// The width of the pen a cross or a ring is drawn with, in device-independent pixels, so its outline reaches half
        /// of it past <see cref="Size"/>. This session's own choice: one pixel at 100 % display scale.
        /// </summary>
        public const double OutlineWidth = 1;

        /// <summary>
        /// Half its size in pixels on the device: a dot's or a ring's radius, and how far a cross's arms reach from its
        /// centre.
        /// </summary>
        internal double Radius(ViewTransform view) => view.PixelsOf(Size, Unit) / 2;

        /// <summary>Half the width of the pen a cross or a ring is drawn with, in pixels on the device.</summary>
        internal static double HalfPen(ViewTransform view) => view.PixelsOf(OutlineWidth, SizeUnit.Device) / 2;

        internal override double DeviceReach(ViewTransform view) => Radius(view) + HalfPen(view);

        private static Bounds WorldBounds(Point2 point, double size, SizeUnit unit)
            => unit == SizeUnit.World ? Bounds.Of(point).Inflate(size / 2, size / 2) : Bounds.Of(point);
    }
}
