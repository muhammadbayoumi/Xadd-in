using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's skeleton block, as a table's cell shows it while the table loads (W-S5, #181): Supabase's skeleton
    /// colour (bg-muted), 16 px high (h-4, the skeleton's own example,
    /// apps/design-system/registry/default/example/skeleton-demo.tsx@86c813ec:8), rounded-md (skeleton.tsx@86c813ec:4, 6 px
    /// in Tailwind 4.2), 8 px in from the column's edge (p-2, Grid.tsx@86c813ec:288), three quarters of the column wide. One
    /// copy for the table's record now; the table's grid (TableEditor.PaintSkeleton) moves to it with W-S7 (#1074).
    /// </summary>
    internal static class SkeletonBlock
    {
        /// <summary>Logical px from the column's edge to the block.</summary>
        internal const int Inset = 8;

        /// <summary>The block's height, logical px.</summary>
        internal const int Bar = 16;

        /// <summary>The block's corner radius, logical px: Tailwind 4.2's rounded-md.</summary>
        internal const int Radius = 6;

        /// <summary>
        /// The block in a column of <paramref name="width"/> at <paramref name="x"/>, centred in a row of
        /// <paramref name="height"/> at <paramref name="y"/>, at <paramref name="dpi"/>; null when the column is too narrow
        /// to hold it.
        /// </summary>
        internal static Rectangle? In(int x, int width, int y, int height, int dpi)
        {
            int inset = DpiScale.ToPixels(Inset, dpi), bar = DpiScale.ToPixels(Bar, dpi);
            if (width <= inset * 2) return null;
            return new Rectangle(x + inset, y + (height - bar) / 2, Math.Max(bar, (width - inset * 2) * 3 / 4), bar);
        }

        /// <summary>The narrowest column that shows a block of four bars' length, at <paramref name="dpi"/>.</summary>
        internal static int MinimumWidth(int dpi) => DpiScale.ToPixels(Inset * 2 + Bar * 4, dpi);

        /// <summary>Fills the block in <paramref name="colour"/>, anti-aliased, leaving the graphics' smoothing as it was.</summary>
        internal static void Fill(Graphics graphics, Color colour, Rectangle block, int dpi)
        {
            SmoothingMode before = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(colour))
            using (GraphicsPath path = Rounded(block, DpiScale.ToPixels(Radius, dpi))) graphics.FillPath(fill, path);
            graphics.SmoothingMode = before;
        }

        /// <summary>A rectangle with corners of <paramref name="radius"/>, no rounder than the rectangle allows.</summary>
        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
