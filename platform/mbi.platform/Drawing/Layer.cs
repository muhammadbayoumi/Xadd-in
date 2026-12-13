using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A named set of primitives drawn together (design-shell.md 8.1). Layers draw in the scene's order; where shapes of
    /// two layers are both under the pointer, the higher <see cref="HitPriority"/> is picked. A layer becomes a DXF layer later.
    /// </summary>
    public sealed class Layer
    {
        /// <summary>Creates a layer. The list of primitives is copied.</summary>
        /// <exception cref="System.ArgumentNullException"><paramref name="primitives"/> is null.</exception>
        /// <exception cref="System.ArgumentException">The id or the role is null, empty or white space, or a primitive is null.</exception>
        public Layer(string id, string role, IReadOnlyList<Primitive> primitives, int hitPriority)
        {
            Id = Require.Text(id, nameof(id));
            Role = Require.Text(role, nameof(role));
            Primitives = Require.Items(primitives, nameof(primitives));
            HitPriority = hitPriority;
            Bounds = Primitives.Aggregate(Bounds.Empty, (bounds, primitive) => bounds.Union(primitive.Bounds));
        }

        /// <summary>The layer's id, unique in its scene.</summary>
        public string Id { get; }

        /// <summary>The layer's role, such as "drawing.structure".</summary>
        public string Role { get; }

        /// <summary>The primitives, in drawing order.</summary>
        public IReadOnlyList<Primitive> Primitives { get; }

        /// <summary>Which layer is picked first where shapes overlap: the higher, the sooner.</summary>
        public int HitPriority { get; }

        /// <summary>The union of the primitives' bounds; empty for a layer with none.</summary>
        public Bounds Bounds { get; }
    }
}
