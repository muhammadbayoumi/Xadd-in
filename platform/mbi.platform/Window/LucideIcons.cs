using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// The window's icons by their Lucide names (#596 item 5; WindowButtons' glyphs), drawn from Lucide's own SVG with
    /// GDI+ at the window's DPI, so no bitmap is stretched. Supabase's icon set is Lucide: <c>lucide-react ^0.436.0</c>
    /// (<c>packages/ui/package.json@86c813ec:28</c>), so the shapes are lucide-static 0.436.0's, copied unchanged from its
    /// <c>icons/*.svg</c>: a 24-unit box, round caps and joins, no fill, each checked against Oxygen's copy at the register's
    /// commit (<c>drafts/mbi-window/icons/lucide/</c>, 3c3f548, tag 0.436.0). Lucide is ISC, Oxygen's register row
    /// <c>lucide</c> (<c>sources/register.json</c>); its notice is <c>lucide-LICENSE.txt</c> beside this file, and ships with
    /// the add-in's other notices (#625). Ported from W-S6 part 1's reviewed mock (1bbc653) for part 2a (#807).
    /// </summary>
    public static class LucideIcons
    {
        /// <summary>The size the window draws an icon at, in logical pixels: Lucide's 24 units scaled to 16.</summary>
        public const int Size = 16;

        // Each icon's elements, as lucide-static@0.436.0 writes them: path d, line x1 y1 x2 y2, circle cx cy r,
        // rect x y w h rx, polyline points.
        private static readonly Dictionary<string, string[]> Shapes = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "menu", new[] { "line 4 12 20 12", "line 4 6 20 6", "line 4 18 20 18" } },
            { "panel-left", new[] { "rect 3 3 18 18 2", "path M9 3v18" } },
            { "chevron-left", new[] { "path m15 18-6-6 6-6" } },
            { "chevron-right", new[] { "path m9 18 6-6-6-6" } },
            { "chevron-down", new[] { "path m6 9 6 6 6-6" } },
            { "upload", new[] { "path M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4", "polyline 17 8 12 3 7 8", "line 12 3 12 15" } },
            { "list", new[] { "line 8 6 21 6", "line 8 12 21 12", "line 8 18 21 18", "line 3 6 3.01 6", "line 3 12 3.01 12", "line 3 18 3.01 18" } },
            { "ellipsis", new[] { "circle 12 12 1", "circle 19 12 1", "circle 5 12 1" } },
            { "rotate-cw", new[] { "path M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8", "path M21 3v5h-5" } },
            // B1a's top block (W-S6 part 2b, #807): New, Search, Projects, Artifacts and Plugins.
            { "plus", new[] { "path M5 12h14", "path M12 5v14" } },
            { "search", new[] { "circle 11 11 8", "path m21 21-4.3-4.3" } },
            // MOCK (#961): part 5's glyphs, from Oxygen's copy of lucide-static 0.436.0 (drafts/mbi-window/icons/lucide/).
            { "user", new[] { "path M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2", "circle 12 7 4" } },
            { "credit-card", new[] { "rect 2 5 20 14 2", "line 2 10 22 10" } },
            { "concierge-bell", new[] { "path M3 20a1 1 0 0 1-1-1v-1a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v1a1 1 0 0 1-1 1Z", "path M20 16a8 8 0 1 0-16 0", "path M12 4v4", "path M10 4h4" } },
            { "briefcase", new[] { "path M16 20V4a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v16", "rect 2 6 20 14 2" } },
            { "bell", new[] { "path M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9", "path M10.3 21a1.94 1.94 0 0 0 3.4 0" } },
            { "shield", new[] { "path M20 13c0 5-3.5 7.5-7.66 8.95a1 1 0 0 1-.67-.01C7.5 20.5 4 18 4 13V6a1 1 0 0 1 1-1c2 0 4.5-1.2 6.24-2.72a1.17 1.17 0 0 1 1.52 0C14.51 3.81 17 5 19 5a1 1 0 0 1 1 1z" } },
            { "heart", new[] { "path M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z" } },
            { "code-xml", new[] { "path m18 16 4-4-4-4", "path m6 8-4 4 4 4", "path m14.5 4-5 16" } },
            { "settings", new[] { "path M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z", "circle 12 12 3" } },
            { "gauge", new[] { "path m12 14 4-4", "path M3.34 19a10 10 0 1 1 17.32 0" } },
            { "globe", new[] { "circle 12 12 10", "path M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20", "path M2 12h20" } },
            { "circle-help", new[] { "circle 12 12 10", "path M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3", "path M12 17h.01" } },
            { "message-circle", new[] { "path M7.9 20A9 9 0 1 0 4 16.1L2 22Z" } },
            { "circle-arrow-up", new[] { "circle 12 12 10", "path m16 12-4-4-4 4", "path M12 16V8" } },
            { "monitor-smartphone", new[] { "path M18 8V6a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v7a2 2 0 0 0 2 2h8", "path M10 19v-3.96 3.15", "path M7 19h5", "rect 16 12 6 10 2" } },
            { "log-out", new[] { "path M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4", "polyline 16 17 21 12 16 7", "line 21 12 9 12" } },
            { "arrow-down-to-line", new[] { "path M12 17V3", "path m6 11 6 6 6-6", "path M19 21H5" } },
            { "external-link", new[] { "path M15 3h6v6", "path M10 14 21 3", "path M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6" } },
            { "pin", new[] { "path M12 17v5", "path M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z" } },
            { "laptop", new[] { "path M20 16V7a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v9m16 0H4m16 0 1.28 2.55a1 1 0 0 1-.9 1.45H3.62a1 1 0 0 1-.9-1.45L4 16" } },
            { "pencil", new[] { "path M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z", "path m15 5 4 4" } },
            { "copy", new[] { "rect 8 8 14 14 2", "path M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2" } },
            { "info", new[] { "circle 12 12 10", "path M12 16v-4", "path M12 8h.01" } },
            { "megaphone", new[] { "path m3 11 18-5v12L3 14v-3z", "path M11.6 16.8a3 3 0 1 1-5.8-1.6" } },
            { "trash-2", new[] { "path M3 6h18", "path M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6", "path M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2", "line 10 11 10 17", "line 14 11 14 17" } },
            { "x", new[] { "path M18 6 6 18", "path m6 6 12 12" } },
            { "palette", new[] { "circle 13.5 6.5 .5", "circle 17.5 10.5 .5", "circle 8.5 7.5 .5", "circle 6.5 12.5 .5", "path M12 2C6.5 2 2 6.5 2 12s4.5 10 10 10c.926 0 1.648-.746 1.648-1.688 0-.437-.18-.835-.437-1.125-.29-.289-.438-.652-.438-1.125a1.64 1.64 0 0 1 1.668-1.668h1.996c3.051 0 5.555-2.503 5.555-5.554C21.965 6.012 17.461 2 12 2z" } },
            { "accessibility", new[] { "circle 16 4 1", "path m18 19 1-7-6 1", "path m5 8 3-3 5.5 3-2.36 3.5", "path M4.24 14.5a5 5 0 0 0 6.88 6", "path M13.76 17.5a5 5 0 0 0-6.88-6" } },
            { "app-window", new[] { "rect 2 4 20 16 2", "path M10 4v4", "path M2 8h20", "path M6 4v4" } },
            { "monitor", new[] { "rect 2 3 20 14 2", "line 8 21 16 21", "line 12 17 12 21" } },
            { "sun", new[] { "circle 12 12 4", "path M12 2v2", "path M12 20v2", "path m4.93 4.93 1.41 1.41", "path m17.66 17.66 1.41 1.41", "path M2 12h2", "path M20 12h2", "path m6.34 17.66-1.41 1.41", "path m19.07 4.93-1.41 1.41" } },
            { "moon", new[] { "path M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z" } },
            { "archive", new[] { "rect 2 3 20 5 1", "path M4 8v11a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8", "path M10 12h4" } },
            { "layers-2", new[] { "path m16.02 12 5.48 3.13a1 1 0 0 1 0 1.74L13 21.74a2 2 0 0 1-2 0l-8.5-4.87a1 1 0 0 1 0-1.74L7.98 12", "path M13 13.74a2 2 0 0 1-2 0L2.5 8.87a1 1 0 0 1 0-1.74L11 2.26a2 2 0 0 1 2 0l8.5 4.87a1 1 0 0 1 0 1.74Z" } },
            { "unplug", new[] { "path m19 5 3-3", "path m2 22 3-3", "path M6.3 20.3a2.4 2.4 0 0 0 3.4 0L12 18l-6-6-2.3 2.3a2.4 2.4 0 0 0 0 3.4Z", "path M7.5 13.5 10 11", "path M10.5 16.5 13 14", "path m12 6 6 6 2.3-2.3a2.4 2.4 0 0 0 0-3.4l-2.6-2.6a2.4 2.4 0 0 0-3.4 0Z" } },
        };

        // Supabase draws its top-bar icons at strokeWidth 1.5 in Lucide's 24-unit box (CollapseButton.tsx@86c813ec:37-48).
        private const float StrokeWidth = 1.5f;

        /// <summary>Whether the window can draw an icon by this name.</summary>
        public static bool Has(string name) => name != null && Shapes.ContainsKey(name);

        /// <summary>
        /// Draws an icon into a new bitmap <see cref="Size"/> logical pixels square at <paramref name="dpi"/>, in
        /// <paramref name="colour"/>, on a transparent ground. The caller disposes it.
        /// </summary>
        /// <exception cref="ArgumentException">There is no icon by that name.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="dpi"/> is zero or less.</exception>
        public static Bitmap Draw(string name, Color colour, int dpi)
        {
            string[] elements;
            if (name == null || !Shapes.TryGetValue(name, out elements))
                throw new ArgumentException("The window has no icon '" + name + "'.", nameof(name));
            return DrawElements(elements, colour, dpi);
        }

        /// <summary>The names of every icon the window can draw; for the tests, which go through them all.</summary>
        internal static IEnumerable<string> Names => Shapes.Keys;

        /// <summary>How many elements (lines, paths, circles) an icon has; for the tests, which draw each one alone.</summary>
        internal static int ElementCount(string name) => Shapes[name].Length;

        /// <summary>Draws one element of an icon alone, as <see cref="Draw"/> draws it; for the tests.</summary>
        internal static Bitmap DrawElement(string name, int index, Color colour, int dpi) =>
            DrawElements(new[] { Shapes[name][index] }, colour, dpi);

        private static Bitmap DrawElements(string[] elements, Color colour, int dpi)
        {
            int px = DpiScale.ToPixels(Size, dpi);
            var bitmap = new Bitmap(px, px, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                float scale = px / 24f;
                float width = StrokeWidth * scale;
                using (var pen = new Pen(colour, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    foreach (string element in elements)
                    {
                        using (GraphicsPath path = DevicePath(element, scale, Snap(width)))
                        {
                            PointF centre;
                            if (IsDot(path, out centre))
                            {
                                // A dot is the round caps of a line shorter than a pixel: drawn as the disc they make,
                                // because GDI+ draws the caps of a near-zero line faint (round 4's check: 2.24:1).
                                // At 1 px or less the disc is one pixel: a 1-px circle covers only pi/4 of it, so it is
                                // drawn as that whole pixel (96 DPI: 1.86:1 as a circle).
                                using (var brush = new SolidBrush(colour))
                                {
                                    if (width <= 1f)
                                        g.FillRectangle(brush, centre.X - 0.5f, centre.Y - 0.5f, 1f, 1f);
                                    else
                                        g.FillEllipse(brush, centre.X - width / 2, centre.Y - width / 2, width, width);
                                }
                            }
                            else
                                g.DrawPath(pen, path);
                        }
                    }
                }
            }
            return bitmap;
        }

        /// <summary>
        /// The device-pixel offset from the grid that puts a stroke <paramref name="width"/> pixels wide onto whole
        /// pixels: a straight stroke is centred on a pixel centre (offset half a pixel) when its nearest whole width
        /// (ties down) is odd, and on a pixel edge (offset none) when even. Measured with GDI+'s anti-aliasing at 96 to
        /// 288 DPI (#690).
        /// </summary>
        internal static float Snap(float width) => ((int)Math.Ceiling(width - 0.5f)) % 2 == 1 ? 0.5f : 0f;

        /// <summary>
        /// Where one element of an icon lies in Lucide's 24-unit box, its curves flattened: for the tests, which hold each
        /// element to the bounds its SVG gives.
        /// </summary>
        internal static RectangleF Bounds(string name, int index)
        {
            using (GraphicsPath path = PathOf(Shapes[name][index]))
            {
                path.Flatten(null, 0.001f);
                return path.GetBounds();
            }
        }

        /// <summary>
        /// One element's points at <paramref name="dpi"/> before and after the snap to the pixel grid, with their GDI+ point
        /// types: for the tests, which check that a curve's control point moves with the end it meets.
        /// </summary>
        internal static void DevicePoints(string name, int index, int dpi, out PointF[] scaled, out PointF[] snapped,
            out byte[] types)
        {
            float scale = DpiScale.ToPixels(Size, dpi) / 24f;
            using (GraphicsPath path = PathOf(Shapes[name][index]))
            using (var m = new Matrix())
            {
                m.Scale(scale, scale);
                path.Transform(m);
                scaled = path.PathPoints;
                types = path.PathTypes;
            }
            using (GraphicsPath path = DevicePath(Shapes[name][index], scale, Snap(StrokeWidth * scale)))
                snapped = path.PathPoints;
        }

        /// <summary>
        /// The straight horizontal and vertical segments of an icon as drawn at <paramref name="dpi"/>, in device pixels,
        /// each as its two ends; with the stroke's width in device pixels. For the tests, which measure each stroke.
        /// </summary>
        internal static List<PointF[]> StraightSegments(string name, int dpi, out float width)
        {
            int px = DpiScale.ToPixels(Size, dpi);
            float scale = px / 24f;
            width = StrokeWidth * scale;
            var segments = new List<PointF[]>();
            foreach (string element in Shapes[name])
            {
                using (GraphicsPath path = DevicePath(element, scale, Snap(width)))
                {
                    if (path.PointCount == 0) continue;
                    PointF[] p = path.PathPoints;
                    foreach (int[] s in Lines(path.PathTypes))
                    {
                        PointF a = p[s[0]], b = p[s[1]];
                        if (Upright(a, b) || Flat(a, b)) segments.Add(new[] { a, b });
                    }
                }
            }
            return segments;
        }

        // How far apart two ends of a segment may be, in device pixels, and still count as level or upright.
        private const float Level = 0.01f;

        // A segment is upright when its ends share x and it has length along y, and level the other way round. A segment
        // shorter than Level both ways (list's dots, line 3 6 3.01 6, and the zero-length joins GDI+ adds between an arc
        // and a line) is neither: snapping it on both axes would make a dot zero-length, and GDI+ draws nothing for that.
        private static bool Upright(PointF a, PointF b) => Math.Abs(a.X - b.X) < Level && Math.Abs(a.Y - b.Y) >= Level;

        private static bool IsDot(GraphicsPath path, out PointF centre)
        {
            centre = PointF.Empty;
            if (path.PointCount != 2) return false;
            PointF[] p = path.PathPoints;
            byte[] t = path.PathTypes;
            if (!Dot(t, new[] { 0, 1 }, p[0], p[1])) return false;
            centre = new PointF((p[0].X + p[1].X) / 2, (p[0].Y + p[1].Y) / 2);
            return true;
        }

        // A figure made of this one short segment alone, not a zero-length join GDI+ adds inside a longer figure.
        private static bool Dot(byte[] t, int[] s, PointF a, PointF b) =>
            (t[s[0]] & 0x07) == 0 && (s[1] + 1 == t.Length || (t[s[1] + 1] & 0x07) == 0)
            && Math.Abs(a.X - b.X) < Level && Math.Abs(a.Y - b.Y) < Level;

        /// <summary>
        /// Whether an element is made only of diagonal straight segments (a chevron, upload's arrowhead): GDI+ never
        /// covers a pixel of such a stroke fully, and #695 settled that these are measured on their specified colour.
        /// </summary>
        internal static bool DiagonalOnly(string name, int index)
        {
            using (GraphicsPath path = PathOf(Shapes[name][index]))
            {
                byte[] t = path.PathTypes;
                PointF[] p = path.PathPoints;
                foreach (byte type in t)
                    if ((type & 0x07) == 3) return false;
                foreach (int[] s in Lines(t))
                    if (Upright(p[s[0]], p[s[1]]) || Flat(p[s[0]], p[s[1]]) || Dot(t, s, p[s[0]], p[s[1]])) return false;
                return true;
            }
        }

        private static bool Flat(PointF a, PointF b) => Math.Abs(a.Y - b.Y) < Level && Math.Abs(a.X - b.X) >= Level;

        // One element in device pixels, each straight horizontal or vertical segment snapped on its own (#306 round 4,
        // SHOULD-1). One shift for the whole icon cannot do it: a Lucide coordinate that is an odd multiple of 3 lands on
        // a pixel centre at 125 % (3 x 20/24 = 2.5) while a multiple of 6 lands on an edge, so each straight segment's
        // own across coordinate c goes to round(c - snap) + snap. A curve that meets a moved end moves its control
        // point beside that end with it, so the join stays smooth.
        private static GraphicsPath DevicePath(string element, float scale, float snap)
        {
            GraphicsPath path = PathOf(element);
            using (var m = new Matrix())
            {
                m.Scale(scale, scale);
                path.Transform(m);
            }
            if (path.PointCount == 0) return path;
            PointF[] p = path.PathPoints;
            byte[] t = path.PathTypes;
            var x = new float?[p.Length];
            var y = new float?[p.Length];
            foreach (int[] s in Lines(t))
            {
                PointF a = p[s[0]], b = p[s[1]];
                if (Upright(a, b)) x[s[0]] = x[s[1]] = OnGrid(a.X, snap);
                if (Flat(a, b)) y[s[0]] = y[s[1]] = OnGrid(a.Y, snap);
                if (Dot(t, s, a, b))
                {
                    // A dot (list's bullets) is a figure of one segment shorter than Level both ways: its centre goes on
                    // the grid on both axes and it keeps its length, so its round caps cover whole pixels.
                    float dx = OnGrid(a.X, snap) - a.X, dy = OnGrid(a.Y, snap) - a.Y;
                    x[s[0]] = a.X + dx; x[s[1]] = b.X + dx;
                    y[s[0]] = a.Y + dy; y[s[1]] = b.Y + dy;
                }
            }
            // One place can be written several times in a row: SvgPath starts an arc on a copy of the line's end, and GDI+
            // writes a rounded rectangle's corner of zero sweep as a curve of one point. Those copies are in no straight
            // segment, so each takes the snap of its twin, along the whole run, or the join opens (#823's gate).
            for (bool changed = true; changed;)
            {
                changed = false;
                for (int i = 1; i < p.Length; i++)
                {
                    if ((t[i] & 0x07) == 0 || Math.Abs(p[i].X - p[i - 1].X) > Same || Math.Abs(p[i].Y - p[i - 1].Y) > Same) continue;
                    changed |= Share(x, i - 1, i) | Share(y, i - 1, i);
                }
            }
            var moved = (PointF[])p.Clone();
            for (int i = 0; i < p.Length; i++)
            {
                float dx = x[i].HasValue ? x[i].Value - p[i].X : 0f;
                float dy = y[i].HasValue ? y[i].Value - p[i].Y : 0f;
                if (dx == 0f && dy == 0f) continue;
                moved[i] = new PointF(p[i].X + dx, p[i].Y + dy);
                // A snapped point is always on the curve: the control point before it (a curve ending here) and the one
                // after it (a curve starting here) move with it.
                if ((t[i] & 0x07) == 3) moved[i - 1] = new PointF(p[i - 1].X + dx, p[i - 1].Y + dy);
                if (i + 1 < p.Length && (t[i + 1] & 0x07) == 3) moved[i + 1] = new PointF(p[i + 1].X + dx, p[i + 1].Y + dy);
            }
            var snapped = new GraphicsPath(moved, t);
            path.Dispose();
            return snapped;
        }

        // Gives either of two points the other's snapped coordinate when only one has it; says whether it gave one.
        private static bool Share(float?[] c, int a, int b)
        {
            if (c[a].HasValue == c[b].HasValue) return false;
            if (c[a].HasValue) c[b] = c[a]; else c[a] = c[b];
            return true;
        }

        // Two points nearer than this, in device pixels, are one place written twice: float error, not a stroke.
        private const float Same = 1e-3f;

        private static float OnGrid(float c, float snap) => (float)Math.Floor(c - snap + 0.5f) + snap;

        // The straight segments of a path as pairs of point indices: a line point and the point before it, and the
        // closing segment of a closed figure.
        private static IEnumerable<int[]> Lines(byte[] t)
        {
            int start = 0;
            for (int i = 0; i < t.Length; i++)
            {
                int kind = t[i] & 0x07;
                if (kind == 0) start = i;
                else if (kind == 1) yield return new[] { i - 1, i };
                if ((t[i] & 0x80) != 0 && i != start) yield return new[] { i, start };
            }
        }

        private static GraphicsPath PathOf(string element)
        {
            int space = element.IndexOf(' ');
            string kind = element.Substring(0, space);
            string rest = element.Substring(space + 1);
            var path = new GraphicsPath();
            if (kind == "path")
            {
                SvgPath.Append(path, rest);
                return path;
            }
            float[] n = Numbers(rest);
            switch (kind)
            {
                case "line":
                    path.AddLine(n[0], n[1], n[2], n[3]);
                    break;
                case "circle":
                    path.AddEllipse(n[0] - n[2], n[1] - n[2], n[2] * 2, n[2] * 2);
                    break;
                case "rect":
                    AddRoundRect(path, n[0], n[1], n[2], n[3], n[4]);
                    break;
                case "polyline":
                    var points = new PointF[n.Length / 2];
                    for (int i = 0; i < points.Length; i++) points[i] = new PointF(n[i * 2], n[i * 2 + 1]);
                    path.AddLines(points);
                    break;
                default:
                    path.Dispose();
                    throw new InvalidOperationException("Unknown icon element '" + kind + "'.");
            }
            return path;
        }

        private static void AddRoundRect(GraphicsPath path, float x, float y, float w, float h, float r)
        {
            float d = r * 2;
            path.StartFigure();
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
        }

        private static float[] Numbers(string text)
        {
            string[] parts = text.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            var n = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) n[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            return n;
        }
    }

    /// <summary>
    /// The part of SVG's path grammar Lucide's icons use (M, L, H, V, C, A, Z, absolute and relative), appended to a
    /// GDI+ path. An arc is converted from SVG's endpoint form to its centre (SVG 1.1, appendix F.6.5); Lucide's arcs
    /// are never rotated.
    /// </summary>
    internal static class SvgPath
    {
        internal static void Append(GraphicsPath path, string d)
        {
            var tokens = new Tokens(d);
            PointF current = PointF.Empty;
            PointF start = PointF.Empty;
            char command = 'M';
            bool first = true;
            PointF? lastControl = null;
            while (!tokens.AtEnd)
            {
                if (tokens.NextIsCommand) command = tokens.Command();
                else if (first) throw new FormatException("A path starts with a command.");
                first = false;
                bool rel = char.IsLower(command);
                PointF o = rel ? current : PointF.Empty;
                switch (char.ToUpperInvariant(command))
                {
                    case 'M':
                        current = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        start = current;
                        path.StartFigure();
                        // Further pairs after a move are lines.
                        command = rel ? 'l' : 'L';
                        break;
                    case 'L':
                    {
                        var to = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        path.AddLine(current, to);
                        current = to;
                        break;
                    }
                    case 'H':
                    {
                        var to = new PointF((rel ? current.X : 0) + tokens.Number(), current.Y);
                        path.AddLine(current, to);
                        current = to;
                        break;
                    }
                    case 'V':
                    {
                        var to = new PointF(current.X, (rel ? current.Y : 0) + tokens.Number());
                        path.AddLine(current, to);
                        current = to;
                        break;
                    }
                    case 'C':
                    {
                        var c1 = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        var c2 = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        var to = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        path.AddBezier(current, c1, c2, to);
                        lastControl = c2;
                        current = to;
                        continue;
                    }
                    case 'S':
                    {
                        // MOCK (#961): the smooth cubic palette uses; its first control reflects the last C or S's second.
                        var c1 = lastControl.HasValue ? new PointF(2 * current.X - lastControl.Value.X, 2 * current.Y - lastControl.Value.Y) : current;
                        var c2 = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        var to = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        path.AddBezier(current, c1, c2, to);
                        lastControl = c2;
                        current = to;
                        continue;
                    }
                    case 'A':
                    {
                        float rx = tokens.Number(), ry = tokens.Number();
                        tokens.Number(); // x-axis rotation: 0 in every Lucide icon the window draws.
                        bool large = tokens.Flag(), sweep = tokens.Flag();
                        var to = new PointF(o.X + tokens.Number(), o.Y + tokens.Number());
                        AddArc(path, current, to, rx, ry, large, sweep);
                        current = to;
                        break;
                    }
                    case 'Z':
                        path.CloseFigure();
                        current = start;
                        break;
                    default:
                        throw new FormatException("Path command '" + command + "' is not one the window draws.");
                }
                lastControl = null;
            }
        }

        private static void AddArc(GraphicsPath path, PointF from, PointF to, float rx, float ry, bool large, bool sweep)
        {
            double x1p = (from.X - to.X) / 2.0, y1p = (from.Y - to.Y) / 2.0;
            double lambda = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
            double arx = rx, ary = ry;
            if (lambda > 1) { arx *= Math.Sqrt(lambda); ary *= Math.Sqrt(lambda); }
            double num = arx * arx * ary * ary - arx * arx * y1p * y1p - ary * ary * x1p * x1p;
            double den = arx * arx * y1p * y1p + ary * ary * x1p * x1p;
            double coef = Math.Sqrt(Math.Max(0, num / den)) * (large == sweep ? -1 : 1);
            double cxp = coef * arx * y1p / ary, cyp = -coef * ary * x1p / arx;
            double cx = cxp + (from.X + to.X) / 2.0, cy = cyp + (from.Y + to.Y) / 2.0;
            double a1 = Angle(1, 0, (x1p - cxp) / arx, (y1p - cyp) / ary);
            double da = Angle((x1p - cxp) / arx, (y1p - cyp) / ary, (-x1p - cxp) / arx, (-y1p - cyp) / ary);
            if (!sweep && da > 0) da -= 360;
            else if (sweep && da < 0) da += 360;
            path.AddArc((float)(cx - arx), (float)(cy - ary), (float)(arx * 2), (float)(ary * 2), (float)a1, (float)da);
        }

        private static double Angle(double ux, double uy, double vx, double vy)
        {
            double a = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
            return a * 180.0 / Math.PI;
        }

        private sealed class Tokens
        {
            private readonly string _s;
            private int _i;

            public Tokens(string s)
            {
                _s = s;
                Skip();
            }

            public bool AtEnd => _i >= _s.Length;

            public bool NextIsCommand => !AtEnd && char.IsLetter(_s[_i]);

            public char Command()
            {
                char c = _s[_i++];
                Skip();
                return c;
            }

            public bool Flag()
            {
                char c = _s[_i++];
                Skip();
                return c == '1';
            }

            public float Number()
            {
                int begin = _i;
                if (_i < _s.Length && (_s[_i] == '-' || _s[_i] == '+')) _i++;
                bool dot = false;
                while (_i < _s.Length && (char.IsDigit(_s[_i]) || (_s[_i] == '.' && !dot)))
                {
                    if (_s[_i] == '.') dot = true;
                    _i++;
                }
                float value = float.Parse(_s.Substring(begin, _i - begin), CultureInfo.InvariantCulture);
                Skip();
                return value;
            }

            private void Skip()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == ','))
                    _i++;
            }
        }
    }
}
