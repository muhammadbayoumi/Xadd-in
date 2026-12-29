using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// One page of a <see cref="SheetSet"/> (#2889): a layout of a CAD file, as a tab of a PDF. It holds what is the page's
    /// own on paper, and the views of the drawings it shows; the frame round them belongs to the set. <see cref="LayoutPlan"/>
    /// says where each view looks in the model.
    /// </summary>
    public sealed class SheetPage
    {
        /// <summary>The most characters a tab name takes: the limit a CAD program puts on the name of a layout.</summary>
        public const int MostTabNameLength = 255;

        /// <summary>
        /// The characters a tab name cannot hold: AutoCAD 2026's own list, from the message it gives when it refuses a
        /// layout's name.
        /// </summary>
        public const string RefusedInTabNames = "<>/\\\":;?*|,=`";

        /// <summary>The name of the model's own tab in every CAD file, which no page can take, in any case.</summary>
        public const string ModelTabName = "Model";

        private static readonly char[] Refused = RefusedInTabNames.ToCharArray();

        /// <summary>Creates a page.</summary>
        /// <param name="id">The page's lasting id, once in its set.</param>
        /// <param name="tabName">The page's name in the file's tabs: a name a CAD program takes, at most <see cref="MostTabNameLength"/> characters.</param>
        /// <param name="size">The page's paper.</param>
        /// <param name="paper">The page's own scene, in paper millimetres from the paper's lower left corner at an exaggeration of 1: its title block, notes and tables. Null when the page has nothing of its own.</param>
        /// <param name="views">The views, in drawing order. The list is copied, and may be empty.</param>
        /// <exception cref="ArgumentNullException"><paramref name="size"/> or <paramref name="views"/> is null.</exception>
        /// <exception cref="ArgumentException">The id is null, empty or white space; the tab name is too, starts or ends with a space, is <see cref="ModelTabName"/>, holds a character of <see cref="RefusedInTabNames"/>, or is over <see cref="MostTabNameLength"/> characters; the scene's exaggeration is not 1; a view is null; or a view passes the edge of the paper.</exception>
        public SheetPage(string id, string tabName, SheetSize size, Scene paper, IReadOnlyList<SheetView> views)
        {
            Id = Require.Text(id, nameof(id));
            TabName = TabNameOf(tabName);
            if (size == null) throw new ArgumentNullException(nameof(size));
            if (paper != null && paper.VerticalExaggeration != 1)
                throw new ArgumentException("The page's own scene draws y " + paper.VerticalExaggeration
                                            + " times x, and paper is drawn as it is.", nameof(paper));
            Views = Require.Items(views, nameof(views));

            SheetView outside = Views.FirstOrDefault(view => !size.Paper.Contains(view.Paper));
            if (outside != null)
                throw new ArgumentException("The view of the drawing \"" + outside.Drawing.Id + "\" passes the edge of the paper.", nameof(views));

            Size = size;
            Paper = paper;
        }

        /// <summary>The tab name, checked as the constructor's <paramref name="tabName"/> says.</summary>
        private static string TabNameOf(string tabName)
        {
            string name = Require.Text(tabName, nameof(tabName));
            if (name.Trim().Length != name.Length)
                throw new ArgumentException("The tab name \"" + name + "\" starts or ends with a space, which a CAD program removes.", nameof(tabName));
            if (string.Equals(name, ModelTabName, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The tab name \"" + name + "\" is the one a CAD program gives the model.", nameof(tabName));
            int refused = name.IndexOfAny(Refused);
            if (refused >= 0)
                throw new ArgumentException("The tab name \"" + name + "\" holds \"" + name[refused]
                                            + "\", which a CAD program refuses in a layout's name.", nameof(tabName));
            if (name.Length > MostTabNameLength)
                throw new ArgumentException("The tab name is " + name.Length + " characters long, and a CAD program takes at most "
                                            + MostTabNameLength + ".", nameof(tabName));
            return name;
        }

        /// <summary>The page's lasting id, once in its set, compared ordinal.</summary>
        public string Id { get; }

        /// <summary>The page's name in the file's tabs, once in its set whatever its case, as a CAD program compares it.</summary>
        public string TabName { get; }

        /// <summary>The page's paper.</summary>
        public SheetSize Size { get; }

        /// <summary>The page's own scene, in paper millimetres at an exaggeration of 1; null when the page has nothing of its own.</summary>
        public Scene Paper { get; }

        /// <summary>The views, in drawing order.</summary>
        public IReadOnlyList<SheetView> Views { get; }
    }
}
