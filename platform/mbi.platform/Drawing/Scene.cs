using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A drawing as plain, immutable data, renderer-neutral (design-shell.md 8.1): built off the UI thread from a
    /// module's results, cached by the fingerprint of the inputs it was built from, and walked by the screen now, and by
    /// printing and DXF later.
    /// </summary>
    public sealed class Scene
    {
        /// <summary>Creates a scene. The list of layers is copied.</summary>
        /// <param name="localOrigin">The grid coordinates of the scene's (0, 0); every point of the scene is relative to it.</param>
        /// <param name="layers">The layers, in drawing order, each id once.</param>
        /// <param name="verticalExaggeration">The factor y is drawn at relative to x, over 0: 2 for the concept's longitudinal section, under 1 for a pile's elevation. Only coordinates are exaggerated: a size in metres keeps its shape, drawn at the scale across (<see cref="ViewTransform.DeviceLength"/>).</param>
        /// <param name="version">The fingerprint of the inputs the scene was built from.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layers"/> is null.</exception>
        /// <exception cref="ArgumentException">A layer is null, two layers share an id, or the version is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A coordinate of the origin passes <see cref="MostCoordinate"/>, or the exaggeration is not within <see cref="MostExaggeration"/> of 1.</exception>
        public Scene(Point2 localOrigin, IReadOnlyList<Layer> layers, double verticalExaggeration, string version)
        {
            Layers = Require.Items(layers, nameof(layers));
            string repeated = Layers.GroupBy(layer => layer.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (repeated != null) throw new ArgumentException("Two layers have the id \"" + repeated + "\".", nameof(layers));

            LocalOrigin = Require.Point(localOrigin, nameof(localOrigin));
            VerticalExaggeration = Require.Exaggeration(verticalExaggeration, nameof(verticalExaggeration));
            Version = Require.Text(version, nameof(version));
            Extents = Layers.Aggregate(Bounds.Empty, (bounds, layer) => bounds.Union(layer.Bounds));
        }

        /// <summary>The grid coordinates of the scene's (0, 0).</summary>
        public Point2 LocalOrigin { get; }

        /// <summary>The layers, in drawing order.</summary>
        public IReadOnlyList<Layer> Layers { get; }

        /// <summary>The factor y is drawn at relative to x. Only coordinates are exaggerated: a size in metres keeps its shape, drawn at the scale across (<see cref="ViewTransform.DeviceLength"/>).</summary>
        public double VerticalExaggeration { get; }

        /// <summary>The fingerprint of the inputs the scene was built from.</summary>
        public string Version { get; }

        /// <summary>The union of every primitive's bounds; empty for a scene with none.</summary>
        public Bounds Extents { get; }

        /// <summary>
        /// Whether a scene takes the point: each coordinate within <see cref="MostCoordinate"/> either way. Every shape's
        /// constructor, and the scene's for its origin, refuses a point this is false for. A module that reports the rows a
        /// scene would refuse, rather than let it throw, checks the origin, and each point after <see cref="Point2.RelativeTo"/>:
        /// two points the scene takes can be too far apart once one is taken from the other.
        /// </summary>
        /// <param name="point">The point.</param>
        public static bool Takes(Point2 point) => Math.Abs(point.X) <= MostCoordinate && Math.Abs(point.Y) <= MostCoordinate;

        /// <summary>
        /// Whether a scene takes the vertical exaggeration: from 1 / <see cref="MostExaggeration"/> to <see cref="MostExaggeration"/>.
        /// A scene's constructor, and a view's, refuses an exaggeration this is false for, NaN included.
        /// </summary>
        /// <param name="verticalExaggeration">The exaggeration.</param>
        public static bool TakesExaggeration(double verticalExaggeration)
            => verticalExaggeration >= 1 / MostExaggeration && verticalExaggeration <= MostExaggeration;

        /// <summary>
        /// The largest coordinate a scene's points take, in metres either way: its origin, and every point, centre and
        /// anchor of its shapes. This session's own limit (#338 item 6): grid coordinates are about 2.7e6 m, and at 1e9 m a
        /// double still places a point within 1.2e-7 m.
        /// </summary>
        public const double MostCoordinate = 1e9;

        /// <summary>
        /// The largest size a scene takes, in its own unit: a stroke's width, a radius, and the size of a marker, a label or
        /// a symbol. This session's own limit, the same number as <see cref="MostCoordinate"/>.
        /// </summary>
        public const double MostSize = 1e9;

        /// <summary>
        /// The largest angle a scene takes, in radians either way: about 160,000 turns. This session's own limit: past about
        /// 1e19, .NET Framework's <c>Math.Cos</c> and <c>Math.Sin</c> return their argument (#331 issuecomment-7667505571).
        /// </summary>
        public const double MostAngle = 1e6;

        /// <summary>
        /// How far from 1 a vertical exaggeration may be, either way: from 1e-6 to 1e6. This session's own limit, far past
        /// the concept's 2 and a pile elevation's 0.3.
        /// </summary>
        public const double MostExaggeration = 1e6;
    }
}
