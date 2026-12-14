using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace mbi.platform.drawing
{
    /// <summary>Connected straight segments through two or more points, open or closed, drawn with one stroke.</summary>
    public sealed class Polyline : Primitive
    {
        /// <summary>Creates a polyline. The points are copied.</summary>
        /// <exception cref="System.ArgumentNullException"><paramref name="points"/> is null.</exception>
        /// <exception cref="System.ArgumentException">There are fewer than two points, or the stroke is empty.</exception>
        /// <exception cref="System.ArgumentOutOfRangeException">A coordinate passes <see cref="Scene.MostCoordinate"/>.</exception>
        public Polyline(EntityRef entity, IReadOnlyList<Point2> points, bool closed, StrokeStyle stroke)
            : this(entity, Require.Points(points, 2, nameof(points)), closed, stroke)
        {
        }

        private Polyline(EntityRef entity, ReadOnlyCollection<Point2> points, bool closed, StrokeStyle stroke)
            : base(entity, Bounds.Of(points))
        {
            Points = points;
            Closed = closed;
            Stroke = Require.Stroke(stroke, nameof(stroke));
        }

        /// <summary>The points, in order.</summary>
        public IReadOnlyList<Point2> Points { get; }

        /// <summary>Whether a last segment joins the last point back to the first.</summary>
        public bool Closed { get; }

        /// <summary>How the segments are drawn.</summary>
        public StrokeStyle Stroke { get; }

        internal override double DeviceReach(ViewTransform view) => HalfWidth(Stroke, view);
    }
}
