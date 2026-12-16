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
        /// <param name="dark">Whether the theme is dark: Windows' own parts of the grid are then asked for their dark look.</param>
        /// <param name="background">The cells' and the empty area's background.</param>
        /// <param name="foreground">The cells' text.</param>
        /// <param name="gridLine">The lines between cells.</param>
        /// <param name="headerBack">The headers' background, or <c>null</c> to let Windows draw the headers (light themes).</param>
        /// <param name="headerFore">The headers' text, or <c>null</c> with <paramref name="headerBack"/>.</param>
        /// <param name="headerEdge">The line under the column headers when the theme draws them, or <c>null</c>.</param>
        /// <param name="pendingCellBack">A cell waiting for Excel: its background.</param>
        /// <param name="pendingCellFore">A cell waiting for Excel: its text.</param>
        /// <param name="added">A row added in the window and waiting for Excel.</param>
        /// <param name="deleted">A row deleted in the window and waiting for Excel; struck through.</param>
        /// <param name="error">A row with an error.</param>
        /// <param name="warning">A row with a warning and no error.</param>
        /// <param name="deleteFore">A flat delete button's ×.</param>
        /// <param name="deleteHover">A flat delete button's background under the pointer.</param>
        /// <param name="deletePressed">A flat delete button's background while pressed.</param>
        /// <param name="deleteOff">A flat delete button's × when a rule turns it off.</param>
        /// <param name="skeleton">The loading skeleton's blocks.</param>
        /// <param name="menuBack">The row menu's background.</param>
        /// <param name="menuFore">The row menu's text.</param>
        /// <param name="menuHover">The row menu's item under the pointer or the keyboard.</param>
        /// <param name="menuBorder">The row menu's edge.</param>
        /// <param name="menuOff">The row menu's text of an item a rule turns off.</param>
        public TableEditorColours(bool dark, Color background, Color foreground, Color gridLine, Color? headerBack, Color? headerFore, Color? headerEdge,
                                  Color pendingCellBack, Color pendingCellFore,
                                  RowRole added, RowRole deleted, RowRole error, RowRole warning,
                                  Color deleteFore, Color deleteHover, Color deletePressed, Color deleteOff, Color skeleton,
                                  Color menuBack, Color menuFore, Color menuHover, Color menuBorder, Color menuOff)
        {
            if (headerBack.HasValue != headerFore.HasValue)
                throw new ArgumentException("The headers' background and text are both given or both left out.", nameof(headerFore));

            Dark = dark;
            Background = Opaque(background, nameof(background));
            Foreground = Opaque(foreground, nameof(foreground));
            GridLine = Opaque(gridLine, nameof(gridLine));
            HeaderBack = headerBack.HasValue ? Opaque(headerBack.Value, nameof(headerBack)) : (Color?)null;
            HeaderFore = headerFore.HasValue ? Opaque(headerFore.Value, nameof(headerFore)) : (Color?)null;
            HeaderEdge = headerEdge.HasValue ? Opaque(headerEdge.Value, nameof(headerEdge)) : (Color?)null;
            PendingCellBack = Opaque(pendingCellBack, nameof(pendingCellBack));
            PendingCellFore = Opaque(pendingCellFore, nameof(pendingCellFore));
            Added = added ?? throw new ArgumentNullException(nameof(added));
            Deleted = deleted ?? throw new ArgumentNullException(nameof(deleted));
            Error = error ?? throw new ArgumentNullException(nameof(error));
            Warning = warning ?? throw new ArgumentNullException(nameof(warning));
            DeleteFore = Opaque(deleteFore, nameof(deleteFore));
            DeleteHover = Opaque(deleteHover, nameof(deleteHover));
            DeletePressed = Opaque(deletePressed, nameof(deletePressed));
            DeleteOff = Opaque(deleteOff, nameof(deleteOff));
            Skeleton = Opaque(skeleton, nameof(skeleton));
            MenuBack = Opaque(menuBack, nameof(menuBack));
            MenuFore = Opaque(menuFore, nameof(menuFore));
            MenuHover = Opaque(menuHover, nameof(menuHover));
            MenuBorder = Opaque(menuBorder, nameof(menuBorder));
            MenuOff = Opaque(menuOff, nameof(menuOff));
        }

        /// <summary>Whether the theme is dark.</summary>
        public bool Dark { get; }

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

        /// <summary>The line under the column headers when the theme draws them, or <c>null</c>.</summary>
        public Color? HeaderEdge { get; }

        /// <summary>A cell waiting for Excel: its background.</summary>
        public Color PendingCellBack { get; }

        /// <summary>A cell waiting for Excel: its text.</summary>
        public Color PendingCellFore { get; }

        /// <summary>A row added in the window and waiting for Excel.</summary>
        public RowRole Added { get; }

        /// <summary>A row deleted in the window and waiting for Excel.</summary>
        public RowRole Deleted { get; }

        /// <summary>A row with an error.</summary>
        public RowRole Error { get; }

        /// <summary>A row with a warning and no error.</summary>
        public RowRole Warning { get; }

        /// <summary>A flat delete button's ×.</summary>
        public Color DeleteFore { get; }

        /// <summary>A flat delete button's background under the pointer.</summary>
        public Color DeleteHover { get; }

        /// <summary>A flat delete button's background while pressed.</summary>
        public Color DeletePressed { get; }

        /// <summary>A flat delete button's × when a rule turns it off.</summary>
        public Color DeleteOff { get; }

        /// <summary>The loading skeleton's blocks.</summary>
        public Color Skeleton { get; }

        /// <summary>The row menu's background.</summary>
        public Color MenuBack { get; }

        /// <summary>The row menu's text.</summary>
        public Color MenuFore { get; }

        /// <summary>The row menu's item under the pointer or the keyboard.</summary>
        public Color MenuHover { get; }

        /// <summary>The row menu's edge.</summary>
        public Color MenuBorder { get; }

        /// <summary>The row menu's text of an item a rule turns off.</summary>
        public Color MenuOff { get; }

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

        /// <summary>WCAG 2.2's contrast ratio of two opaque colours, (L1 + 0.05) / (L2 + 0.05), from 1 to 21.</summary>
        public static double ContrastRatio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(Color c)
        {
            Func<int, double> channel = v =>
            {
                double s = v / 255.0;
                return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * channel(c.R) + 0.7152 * channel(c.G) + 0.0722 * channel(c.B);
        }

        private static Color Opaque(Color colour, string name)
        {
            if (colour.A != 255) throw new ArgumentException("A table editor's colour is opaque; lay a translucent token over its background first.", name);
            return colour;
        }
    }
}
