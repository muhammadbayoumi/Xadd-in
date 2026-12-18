using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// An area: an outer loop and the holes inside it (the voids of ruling 11), filled by the even-odd rule, and stroked
    /// along every loop. It has a fill, a stroke, or both. A void lies inside the outer loop and apart from the other
    /// voids, and keeping it so is the module's duty: a hole is not checked, and by the even-odd rule a loop outside the
    /// outer one, or the overlap of two holes, is filled.
    /// </summary>
    public sealed class Polygon : Primitive
    {
        /// <summary>
        /// How opaque an area's fill is drawn, from 0 to 1: the drawing under it still shows. Decided here once, for the
        /// screen's renderer and the test pictures (the #789 review).
        /// </summary>
        public const double FillOpacity = 0.35;

        /// <summary>Creates a polygon. The loops are copied; a loop is closed without repeating its first point.</summary>
        /// <param name="entity">What the area is; empty for drawing only.</param>
        /// <param name="outer">The outer loop, of three or more points.</param>
        /// <param name="holes">The holes, each of three or more points; null or empty for none.</param>
        /// <param name="fillRole">The colour role the area is filled with; null for no fill.</param>
        /// <param name="stroke">How the loops are drawn; null for no stroke.</param>
        /// <exception cref="ArgumentNullException"><paramref name="outer"/> or a hole is null.</exception>
        /// <exception cref="ArgumentException">A loop has fewer than three points, the fill role is empty or white space, a stroke is empty, or there is neither fill nor stroke.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate passes <see cref="Scene.MostCoordinate"/>.</exception>
        public Polygon(EntityRef entity, IReadOnlyList<Point2> outer, IReadOnlyList<IReadOnlyList<Point2>> holes,
                       string fillRole, StrokeStyle? stroke)
            : this(entity, Require.Points(outer, 3, nameof(outer)), CopyHoles(holes), fillRole, stroke)
        {
        }

        private Polygon(EntityRef entity, ReadOnlyCollection<Point2> outer, ReadOnlyCollection<IReadOnlyList<Point2>> holes,
                        string fillRole, StrokeStyle? stroke)
            : base(entity, holes.Aggregate(Bounds.Of(outer), (bounds, hole) => bounds.Union(Bounds.Of(hole))))
        {
            if (fillRole != null) Require.Text(fillRole, nameof(fillRole));
            if (stroke.HasValue) Require.Stroke(stroke.Value, nameof(stroke));
            if (fillRole == null && !stroke.HasValue)
                throw new ArgumentException("A polygon has a fill, a stroke or both.", nameof(fillRole));
            Outer = outer;
            Holes = holes;
            FillRole = fillRole;
            Stroke = stroke;
        }

        /// <summary>The outer loop.</summary>
        public IReadOnlyList<Point2> Outer { get; }

        /// <summary>The holes; empty for none.</summary>
        public IReadOnlyList<IReadOnlyList<Point2>> Holes { get; }

        /// <summary>The fill's colour role, or null for no fill.</summary>
        public string FillRole { get; }

        /// <summary>How the loops are drawn, or null for no stroke.</summary>
        public StrokeStyle? Stroke { get; }

        internal override double DeviceReach(ViewTransform view) => HalfWidth(Stroke, view);

        private static ReadOnlyCollection<IReadOnlyList<Point2>> CopyHoles(IReadOnlyList<IReadOnlyList<Point2>> holes)
            => new ReadOnlyCollection<IReadOnlyList<Point2>>(
                (holes ?? new IReadOnlyList<Point2>[0]).Select((hole, i) => (IReadOnlyList<Point2>)Require.Points(hole, 3, "holes[" + i + "]")).ToArray());
    }
}
