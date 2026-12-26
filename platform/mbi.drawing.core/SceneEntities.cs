using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The entities a scene draws, for selection (design-shell.md 8.3 and 10.2): each one once, in keyboard order,
    /// and the shapes that show it. Built once for each scene.
    /// A shape with an empty entity is drawing only, and is left out.
    /// </summary>
    public sealed class SceneEntities
    {
        private static readonly ReadOnlyCollection<Primitive> NoShapes =
            new ReadOnlyCollection<Primitive>(new Primitive[0]);

        private readonly Dictionary<EntityRef, ReadOnlyCollection<Primitive>> _shapes;
        private readonly Dictionary<EntityRef, int> _places;

        /// <summary>Lists the entities of a scene, in keyboard order, with the shapes that show each one.</summary>
        /// <param name="scene">The scene.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scene"/> is null.</exception>
        public SceneEntities(Scene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));

            // The shapes of each entity, in drawing order: the layers in the scene's order, and in a layer its shapes.
            var lists = new Dictionary<EntityRef, List<Primitive>>();
            foreach (Layer layer in scene.Layers)
            {
                foreach (Primitive shape in layer.Primitives)
                {
                    if (shape.Entity.IsEmpty) continue;
                    List<Primitive> of;
                    if (!lists.TryGetValue(shape.Entity, out of)) lists.Add(shape.Entity, of = new List<Primitive>());
                    of.Add(shape);
                }
            }

            _shapes = lists.ToDictionary(pair => pair.Key, pair => new ReadOnlyCollection<Primitive>(pair.Value));

            // The order: the layers by hit priority, highest first. LINQ's sort is stable, so layers of equal priority
            // keep the scene's order.
            IOrderedEnumerable<Layer> byPriority = scene.Layers.OrderByDescending(layer => layer.HitPriority);
            var order = new List<EntityRef>();
            _places = new Dictionary<EntityRef, int>();
            foreach (Layer layer in byPriority)
            {
                foreach (Primitive shape in layer.Primitives)
                {
                    if (shape.Entity.IsEmpty || _places.ContainsKey(shape.Entity)) continue;
                    _places.Add(shape.Entity, order.Count);
                    order.Add(shape.Entity);
                }
            }

            Order = new ReadOnlyCollection<EntityRef>(order);
        }

        /// <summary>
        /// The scene's entities, each once, in keyboard order: the layers by hit priority, highest first, and layers of
        /// equal priority in the scene's order; in a layer, its shapes' order. An entity takes the place of its first
        /// shape. The canvas lists its accessible children in the same order. A module builds a layer's shapes in
        /// the order it wants them visited, such as by chainage or by bar mark.
        /// </summary>
        public IReadOnlyList<EntityRef> Order { get; }

        /// <summary>
        /// The shapes that show the entity, in drawing order; empty for an empty entity or one the scene does not
        /// draw. The key compares as row keys do, so a selection is found again in the scene of a new version, and a
        /// key typed in another case finds the same shapes.
        /// </summary>
        /// <param name="entity">The entity.</param>
        /// <returns>The entity's shapes, in drawing order; empty when it has none.</returns>
        public IReadOnlyList<Primitive> ShapesOf(EntityRef entity)
        {
            ReadOnlyCollection<Primitive> of;
            return !entity.IsEmpty && _shapes.TryGetValue(entity, out of) ? of : NoShapes;
        }

        /// <summary>An entity's place in <see cref="Order"/>, or -1 for an empty entity or one the scene does not draw.</summary>
        /// <param name="entity">The entity.</param>
        public int PlaceOf(EntityRef entity)
            => !entity.IsEmpty && _places.TryGetValue(entity, out int place) ? place : -1;

        /// <summary>
        /// The entity after <paramref name="current"/> in <see cref="Order"/>, or before it when
        /// <paramref name="forward"/> is false.
        /// </summary>
        /// <param name="current">The entity to step from.</param>
        /// <param name="forward">Whether to step to the next entity rather than to the previous one.</param>
        /// <returns>The next entity, or an empty one past either end and in a scene with none.</returns>
        /// <remarks>
        /// An empty <paramref name="current"/>, or one the scene does not draw, starts before the first entity going
        /// forward and after the last going back. Whether Tab then leaves the canvas, or the arrows wrap round, is for
        /// the canvas to decide.
        /// </remarks>
        public EntityRef Next(EntityRef current, bool forward)
        {
            if (Order.Count == 0) return default(EntityRef);
            int place = PlaceOf(current);
            if (place < 0)
                return forward ? Order[0] : Order[Order.Count - 1];
            place += forward ? 1 : -1;
            return place < 0 || place >= Order.Count ? default(EntityRef) : Order[place];
        }
    }
}
