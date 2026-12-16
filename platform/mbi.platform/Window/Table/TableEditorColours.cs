using System;
using System.Drawing;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours a <see cref="TableEditor"/> takes from the window's theme (W-S7, #147). The editor holds no colour of its
    /// own: the window builds this from its token source, and Windows draws the rest of the grid natively (D16). Every
    /// colour is opaque: GDI+ draws a grid's cells and lines without blending, so a translucent token is laid over what is
    /// behind it first, with <see cref="Over"/>.
    /// </summary>
    public sealed class TableEditorColours
    {
        /// <summary>Creates the colours. Every one must be opaque; the header pair is both given or both left out.</summary>
        /// <param name="background">The cells' and the empty area's background.</param>
        /// <param name="foreground">The cells' text.</param>
        /// <param name="gridLine">The lines between cells.</param>
        /// <param name="headerBack">The headers' background, or <c>null</c> to let Windows draw the headers (light themes).</param>
        /// <param name="headerFore">The headers' text, or <c>null</c> with <paramref name="headerBack"/>.</param>
        /// <param name="pendingCellBack">A cell waiting for Excel, drawn as a fill: its background.</param>
        /// <param name="pendingCellFore">A cell waiting for Excel, drawn as a fill: its text.</param>
        /// <param name="pendingEdge">A cell waiting for Excel, drawn as an edge: the edge on its leading side.</param>
        /// <param name="addedRowBack">A row added in the window and waiting for Excel.</param>
        /// <param name="deletedRowBack">A row deleted in the window and waiting for Excel.</param>
        /// <param name="skeleton">The loading skeleton's blocks.</param>
        public TableEditorColours(Color background, Color foreground, Color gridLine, Color? headerBack, Color? headerFore,
                                  Color pendingCellBack, Color pendingCellFore, Color pendingEdge, Color addedRowBack,
                                  Color deletedRowBack, Color skeleton)
        {
            if (headerBack.HasValue != headerFore.HasValue)
                throw new ArgumentException("The headers' background and text are both given or both left out.", nameof(headerFore));

            Background = Opaque(background, nameof(background));
            Foreground = Opaque(foreground, nameof(foreground));
            GridLine = Opaque(gridLine, nameof(gridLine));
            HeaderBack = headerBack.HasValue ? Opaque(headerBack.Value, nameof(headerBack)) : (Color?)null;
            HeaderFore = headerFore.HasValue ? Opaque(headerFore.Value, nameof(headerFore)) : (Color?)null;
            PendingCellBack = Opaque(pendingCellBack, nameof(pendingCellBack));
            PendingCellFore = Opaque(pendingCellFore, nameof(pendingCellFore));
            PendingEdge = Opaque(pendingEdge, nameof(pendingEdge));
            AddedRowBack = Opaque(addedRowBack, nameof(addedRowBack));
            DeletedRowBack = Opaque(deletedRowBack, nameof(deletedRowBack));
            Skeleton = Opaque(skeleton, nameof(skeleton));
        }

        /// <summary>The cells' and the empty area's background.</summary>
        public Color Background { get; }

        /// <summary>The cells' text.</summary>
        public Color Foreground { get; }

        /// <summary>The lines between cells.</summary>
        public Color GridLine { get; }

        /// <summary>The headers' background, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderBack { get; }

        /// <summary>The headers' text, or <c>null</c> when Windows draws the headers.</summary>
        public Color? HeaderFore { get; }

        /// <summary>A cell waiting for Excel, drawn as a fill: its background.</summary>
        public Color PendingCellBack { get; }

        /// <summary>A cell waiting for Excel, drawn as a fill: its text.</summary>
        public Color PendingCellFore { get; }

        /// <summary>A cell waiting for Excel, drawn as an edge: the edge on its leading side.</summary>
        public Color PendingEdge { get; }

        /// <summary>A row added in the window and waiting for Excel.</summary>
        public Color AddedRowBack { get; }

        /// <summary>A row deleted in the window and waiting for Excel.</summary>
        public Color DeletedRowBack { get; }

        /// <summary>The loading skeleton's blocks.</summary>
        public Color Skeleton { get; }

        /// <summary>
        /// <paramref name="colour"/> laid at <paramref name="opacity"/> over the opaque <paramref name="under"/>, as a browser
        /// composes <c>hsl(... / opacity)</c>: the colour's own alpha multiplies the opacity, and the result is opaque.
        /// </summary>
        public static Color Over(Color under, Color colour, double opacity)
        {
            if (under.A != 255) throw new ArgumentException("What a colour is laid over must be opaque.", nameof(under));
            if (!(opacity >= 0 && opacity <= 1)) throw new ArgumentOutOfRangeException(nameof(opacity), "An opacity is from 0 to 1.");

            double a = opacity * colour.A / 255.0;
            Func<int, int, int> mix = (top, bottom) => (int)Math.Round(top * a + bottom * (1 - a));
            return Color.FromArgb(255, mix(colour.R, under.R), mix(colour.G, under.G), mix(colour.B, under.B));
        }

        private static Color Opaque(Color colour, string name)
        {
            if (colour.A != 255) throw new ArgumentException("A table editor's colour is opaque; lay a translucent token over its background first.", name);
            return colour;
        }
    }
}
