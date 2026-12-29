using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>The unit a CAD model's coordinates are in (#2889). It belongs to the <see cref="SheetSet"/>.</summary>
    public enum ModelUnit
    {
        /// <summary>Millimetres: a metre of a scene is 1000 model units.</summary>
        Millimetres,

        /// <summary>Metres: a metre of a scene is one model unit.</summary>
        Metres,
    }

    /// <summary>
    /// A set of sheets as data (#2889), which <see cref="LayoutPlan"/> works a plan from, so that every CAD writer translates
    /// the same plan and repeats no calculation. It names no product: a product gives the pages, the frames, the layer prefix
    /// and the weights of its roles. The set is built whole, or refused with a reason; nothing in it is checked later.
    /// </summary>
    public sealed class SheetSet
    {
        /// <summary>Creates a set.</summary>
        /// <param name="pages">The pages, in the order of their tabs: at least one, each id and each tab name once.</param>
        /// <param name="frames">The frame of each paper size, by the size's name as <see cref="SheetSize.Name"/> gives it, compared ordinal: a scene in paper millimetres of that size at an exaggeration of 1, drawn on every page of the size. Every size a page is on has one.</param>
        /// <param name="layerPrefix">What every layer the file draws is named from, such as the prefix of a product's layers.</param>
        /// <param name="roleWeights">How wide, in paper millimetres, the lines of each role print. A role with no weight here prints at the width a writer gives a role it is not told of.</param>
        /// <param name="unit">The unit the model's coordinates are in.</param>
        /// <exception cref="ArgumentNullException"><paramref name="pages"/>, <paramref name="frames"/> or <paramref name="roleWeights"/> is null.</exception>
        /// <exception cref="ArgumentException">There is no page; a page is null; two pages have one id, or one tab name whatever its case; two drawings have one id; two paper sizes have one name; a frame's name is null, empty or white space; a frame is null, or its scene's exaggeration is not 1; a page is on a paper size with no frame; the layer prefix is null, empty or white space; or a weight is given for no role.</exception>
        /// <exception cref="ArgumentOutOfRangeException">A weight is not over 0, not finite or too large, or the unit is not one of <see cref="ModelUnit"/>'s.</exception>
        public SheetSet(IReadOnlyList<SheetPage> pages, IReadOnlyDictionary<string, Scene> frames, string layerPrefix,
                        IReadOnlyDictionary<string, double> roleWeights, ModelUnit unit)
        {
            Pages = Require.Items(pages, nameof(pages));
            if (Pages.Count == 0) throw new ArgumentException("A set has at least one page.", nameof(pages));

            string repeatedId = FirstRepeated(Pages.Select(page => page.Id), StringComparer.Ordinal);
            if (repeatedId != null) throw new ArgumentException("Two pages have the id \"" + repeatedId + "\".", nameof(pages));
            string repeatedTab = FirstRepeated(Pages.Select(page => page.TabName), StringComparer.OrdinalIgnoreCase);
            if (repeatedTab != null) throw new ArgumentException("Two pages have the tab name \"" + repeatedTab + "\".", nameof(pages));
            string repeatedDrawing = FirstRepeated(Pages.SelectMany(page => page.Views).Select(view => view.Drawing).Distinct().Select(drawing => drawing.Id),
                                                   StringComparer.Ordinal);
            if (repeatedDrawing != null) throw new ArgumentException("Two drawings have the id \"" + repeatedDrawing + "\".", nameof(pages));

            // A size's name finds its frame, so one name for two papers would draw one paper's frame on the other.
            foreach (IGrouping<string, SheetSize> named in Pages.Select(page => page.Size).GroupBy(size => size.Name, StringComparer.Ordinal))
                if (named.Any(size => size.Width != named.First().Width || size.Height != named.First().Height))
                    throw new ArgumentException("Two paper sizes have the name \"" + named.Key + "\".", nameof(pages));

            if (frames == null) throw new ArgumentNullException(nameof(frames));
            foreach (KeyValuePair<string, Scene> frame in frames)
            {
                if (string.IsNullOrWhiteSpace(frame.Key))
                    throw new ArgumentException("A frame is named by its paper size's name.", nameof(frames));
                if (frame.Value == null)
                    throw new ArgumentException("The frame of the paper size \"" + frame.Key + "\" is null.", nameof(frames));
                if (frame.Value.VerticalExaggeration != 1)
                    throw new ArgumentException("The frame of the paper size \"" + frame.Key + "\" draws y "
                                                + frame.Value.VerticalExaggeration + " times x, and paper is drawn as it is.", nameof(frames));
                frameScenes.Add(frame.Key, frame.Value);
            }

            foreach (SheetPage page in Pages)
                if (!Frames.ContainsKey(page.Size.Name))
                    throw new ArgumentException("There is no frame for the paper size \"" + page.Size.Name
                                                + "\", which the page \"" + page.TabName + "\" is on.", nameof(frames));

            LayerPrefix = Require.Text(layerPrefix, nameof(layerPrefix));

            if (roleWeights == null) throw new ArgumentNullException(nameof(roleWeights));
            foreach (KeyValuePair<string, double> weight in roleWeights)
            {
                if (string.IsNullOrWhiteSpace(weight.Key))
                    throw new ArgumentException("A weight is given for a role, by the role's name.", nameof(roleWeights));
                weights.Add(weight.Key, Require.Size(weight.Value, nameof(roleWeights)));
            }

            Unit = Require.Defined(unit, nameof(unit));
        }

        /// <summary>The first name two of the <paramref name="names"/> share, compared by <paramref name="comparer"/>, or null when each is given once.</summary>
        private static string FirstRepeated(IEnumerable<string> names, StringComparer comparer)
            => names.GroupBy(name => name, comparer).Where(group => group.Count() > 1).Select(group => group.Key).FirstOrDefault();

        /// <summary>The pages, in the order of their tabs.</summary>
        public IReadOnlyList<SheetPage> Pages { get; }

        /// <summary>The frame of each paper size, by the size's name, compared ordinal: a scene in paper millimetres at an exaggeration of 1.</summary>
        public IReadOnlyDictionary<string, Scene> Frames => frameScenes;

        private readonly Dictionary<string, Scene> frameScenes = new Dictionary<string, Scene>(StringComparer.Ordinal);

        /// <summary>What every layer the file draws is named from, such as the prefix of a product's layers.</summary>
        public string LayerPrefix { get; }

        /// <summary>How wide, in paper millimetres, the lines of each role print, by the role's name, compared ordinal.</summary>
        public IReadOnlyDictionary<string, double> RoleWeights => weights;

        private readonly Dictionary<string, double> weights = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>The unit the model's coordinates are in.</summary>
        public ModelUnit Unit { get; }

        /// <summary>How many model units a metre of a scene is: 1000 for <see cref="ModelUnit.Millimetres"/>, one for <see cref="ModelUnit.Metres"/>.</summary>
        public double UnitsPerMetre => Unit == ModelUnit.Millimetres ? 1000 : 1;
    }
}
