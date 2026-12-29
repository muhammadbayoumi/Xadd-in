using System;
using System.Collections.Generic;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// A sheet of drawing: its paper and its viewports, drawn in order, the first at the bottom (#1106). The screen, the
    /// PDF writer and the CAD writer all draw a sheet from this one list.
    /// </summary>
    public sealed class Sheet
    {
        /// <summary>Creates a sheet. The list of viewports is copied.</summary>
        /// <param name="size">The sheet's paper.</param>
        /// <param name="viewports">The viewports, in drawing order, each id once, each inside the paper.</param>
        /// <param name="print">The sheet's CAD prefix and print weights.</param>
        /// <exception cref="ArgumentNullException"><paramref name="size"/>, <paramref name="viewports"/> or <paramref name="print"/> is null.</exception>
        /// <exception cref="ArgumentException">A viewport is null, two viewports share an id, or a viewport passes the edge of the sheet.</exception>
        public Sheet(SheetSize size, IReadOnlyList<Viewport> viewports, PrintPalette print)
        {
            if (size == null) throw new ArgumentNullException(nameof(size));
            Viewports = Require.Items(viewports, nameof(viewports));
            string repeated = Viewports.GroupBy(viewport => viewport.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (repeated != null) throw new ArgumentException("Two viewports have the id \"" + repeated + "\".", nameof(viewports));

            Viewport outside = Viewports.FirstOrDefault(viewport => !size.Paper.Contains(viewport.Paper));
            if (outside != null)
                throw new ArgumentException("The viewport \"" + outside.Id + "\" passes the edge of the sheet.", nameof(viewports));
            Size = size;
            Print = print ?? throw new ArgumentNullException(nameof(print));
        }

        /// <summary>The sheet's paper.</summary>
        public SheetSize Size { get; }

        /// <summary>The viewports, in drawing order, the first at the bottom.</summary>
        public IReadOnlyList<Viewport> Viewports { get; }

        /// <summary>The CAD prefix and print weights shared by every rendering of the sheet.</summary>
        public PrintPalette Print { get; }

        /// <summary>The viewport with the id, compared ordinal, or null when there is none.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="id"/> is null.</exception>
        public Viewport Find(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            return Viewports.FirstOrDefault(viewport => string.Equals(viewport.Id, id, StringComparison.Ordinal));
        }
    }
}
