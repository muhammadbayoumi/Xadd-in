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
        /// <param name="verticalExaggeration">The factor y is drawn at relative to x, over 0: 2 for the concept's longitudinal section, under 1 for a pile's elevation.</param>
        /// <param name="version">The fingerprint of the inputs the scene was built from.</param>
        /// <exception cref="ArgumentNullException"><paramref name="layers"/> is null.</exception>
        /// <exception cref="ArgumentException">A layer is null, two layers share an id, or the version is null, empty or white space.</exception>
        /// <exception cref="ArgumentOutOfRangeException">The exaggeration is not a finite number over 0.</exception>
        public Scene(Point2 localOrigin, IReadOnlyList<Layer> layers, double verticalExaggeration, string version)
        {
            Layers = Require.Items(layers, nameof(layers));
            string repeated = Layers.GroupBy(layer => layer.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (repeated != null) throw new ArgumentException("Two layers have the id \"" + repeated + "\".", nameof(layers));

            LocalOrigin = localOrigin;
            VerticalExaggeration = Require.Positive(verticalExaggeration, nameof(verticalExaggeration));
            Version = Require.Text(version, nameof(version));
            Extents = Layers.Aggregate(Bounds.Empty, (bounds, layer) => bounds.Union(layer.Bounds));
        }

        /// <summary>The grid coordinates of the scene's (0, 0).</summary>
        public Point2 LocalOrigin { get; }

        /// <summary>The layers, in drawing order.</summary>
        public IReadOnlyList<Layer> Layers { get; }

        /// <summary>The factor y is drawn at relative to x.</summary>
        public double VerticalExaggeration { get; }

        /// <summary>The fingerprint of the inputs the scene was built from.</summary>
        public string Version { get; }

        /// <summary>The union of every primitive's bounds; empty for a scene with none.</summary>
        public Bounds Extents { get; }
    }
}
