using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;

namespace mbi.platform.drawing
{
    /// <summary>
    /// Paints a scene through a view with GDI+ (#149, C1; design-shell.md 8.4). Each layer is culled, arcs are flattened,
    /// and lines and areas are clipped in the scene, in double, to the view grown by <see cref="Margin"/>; only then are
    /// they turned into device pixels. So no coordinate near 2.7 million metres, and no zoom, reaches GDI+'s single
    /// precision. Labels are drawn with <see cref="Graphics.DrawString(string, Font, Brush, PointF, StringFormat)"/>,
    /// because they turn with the drawing: a recorded exception to design reference decision D9's one TextRenderer path
    /// (design-shell.md 8.4). GDI+ objects stay on the thread that uses the renderer, which is the UI thread (design
    /// 3.11). The caller's <see cref="Graphics"/> is left with the settings it came with. Dispose it with its canvas.
    /// </summary>
    public sealed class SceneRenderer : IDisposable
    {
        /// <summary>
        /// How far past the device's edges, in device pixels, a shape still counts and a line is cut: wider than half of
        /// any stroke the scenes draw, so a cut end never shows; a wider stroke is cut past its own half width (the #789
        /// review). This session's own value.
        /// </summary>
        public const double Margin = 64;

        /// <summary>The typeface drawing labels are set in: Segoe UI, design reference decision D9.</summary>
        public const string LabelTypeface = "Segoe UI";

        /// <summary>
        /// The largest em, in device pixels, a label is drawn at; a label zoomed past it is left out, since GDI+ cannot
        /// make a font that large and no one reads a letter wider than the screen. This session's own value.
        /// </summary>
        public const double LargestEm = LabelSizes.LargestEm;

        /// <summary>The smallest em, in device pixels, a label is drawn at; one zoomed out past it is left out. This session's own value.</summary>
        public const double SmallestEm = LabelSizes.SmallestEm;

        /// <summary>
        /// The least em, in device-independent pixels, a label is drawn at: Fluent's smallest type ramp step, Caption 2, is
        /// 10 (#149 stage 5 item 13). A label zoomed out under it is left out, not drawn too small to read, and is not
        /// picked (<see cref="LabelDrawn"/>).
        /// </summary>
        public const double LeastLabelDip = LabelSizes.LeastLabelDip;

        /// <summary>
        /// The widest stroke, and the largest marker or symbol, in device pixels, that is drawn; one past it is left out,
        /// as a label past <see cref="LargestEm"/> is, since GDI+ overflows on a pen or a figure of 10^9 pixels (the #789
        /// review) and none so large draws more than a screen full of one colour. This session's own value.
        /// </summary>
        public const double LargestPixels = 32768;

        private const double Tolerance = 0.25;                 // device pixels a chord may stray from its arc
        private const float AxisSlack = 0.01f;                 // device pixels a segment may lean and still count as axis-aligned (#677); the session's own

        private readonly DrawingPalette palette;
        private readonly Dictionary<(int, bool), Font> fonts = new Dictionary<(int, bool), Font>();
        private readonly Dictionary<string, Bitmap> pictures = new Dictionary<string, Bitmap>();
        private int cachedPixels;
        private readonly Bitmap measureSurface;
        private readonly Graphics measureGraphics;
        private bool disposed;

        /// <summary>Makes a renderer that paints in <paramref name="palette"/>'s colours.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="palette"/> is null.</exception>
        public SceneRenderer(DrawingPalette palette)
        {
            this.palette = palette ?? throw new ArgumentNullException(nameof(palette));
            measureSurface = new Bitmap(1, 1);
            measureGraphics = Graphics.FromImage(measureSurface);
            Prepare(measureGraphics);
        }

        /// <summary>The colours the renderer paints in.</summary>
        public DrawingPalette Palette => palette;

        /// <summary>Paints the background, then every layer of <paramref name="scene"/> in order, as <paramref name="view"/> shows it.</summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ObjectDisposedException">The renderer is disposed.</exception>
        public void Draw(Graphics graphics, Scene scene, ViewTransform view)
        {
            if (graphics == null) throw new ArgumentNullException(nameof(graphics));
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (view == null) throw new ArgumentNullException(nameof(view));
            Require.SameExaggeration(scene, view, nameof(view));
            Alive();

            GraphicsState caller = graphics.Save();
            try
            {
                Prepare(graphics);
                graphics.Clear(palette.Background);
                using (var pens = new PenCache(view.Dpi / 96))
                {
                    Bounds window = view.VisibleWorld(Margin);
                    foreach (Layer layer in scene.Layers)
                    {
                        foreach (Primitive primitive in Culling.Visible(layer, view, Margin))
                        {
                            Shape(graphics, view, window, primitive, pens, null, 0);
                        }
                    }
                }
            }
            finally
            {
                graphics.Restore(caller);
            }
        }

        /// <summary>
        /// Paints <paramref name="shapes"/> again over what is drawn, in <paramref name="colour"/>, their strokes
        /// <paramref name="widenDip"/> device-independent pixels wider: the selection and the hover (design-shell.md 8.4).
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="widenDip"/> is negative or not finite.</exception>
        /// <exception cref="ObjectDisposedException">The renderer is disposed.</exception>
        public void Highlight(Graphics graphics, ViewTransform view, IEnumerable<Primitive> shapes, Color colour, double widenDip)
            => Overpaint(graphics, view, shapes, colour, widenDip, null, 0);

        /// <summary>
        /// Paints <paramref name="shapes"/> again over what is drawn as a selection with a halo (#623 Q1, Fluent's two-tone
        /// focus visual): first every shape in <paramref name="halo"/>, its stroke <paramref name="widenDip"/> +
        /// 2 × <paramref name="haloDip"/> device-independent pixels wider than its own, then every shape in
        /// <paramref name="colour"/>, <paramref name="widenDip"/> wider; so <paramref name="haloDip"/> of the halo shows on
        /// each side of the selection, whatever the hue of the drawing under it. The halo's width follows each shape's own
        /// stroke: a 1.6 DIP bar widened by 2 with a halo of 2 is 3.6 DIP of selection over 7.6 DIP of halo. Every halo is
        /// drawn before any selection, so one selected shape's halo never cuts another's. Labels and symbols get no halo:
        /// they have no stroke to widen, and text knocked out in the paper's colour only blurs it; they are drawn in
        /// <paramref name="colour"/> as <see cref="Highlight(Graphics, ViewTransform, IEnumerable{Primitive}, Color, double)"/>
        /// draws them. A filled dot gets a ring of halo round it; an area its edge only, as without a halo. The halo is
        /// meant to be the palette's <see cref="DrawingPalette.Background"/>.
        /// </summary>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="widenDip"/> or <paramref name="haloDip"/> is negative or not finite.
        /// </exception>
        /// <exception cref="ObjectDisposedException">The renderer is disposed.</exception>
        public void Highlight(Graphics graphics, ViewTransform view, IEnumerable<Primitive> shapes, Color colour, double widenDip, Color halo, double haloDip)
        {
            if (haloDip < 0 || double.IsNaN(haloDip) || double.IsInfinity(haloDip))
                throw new ArgumentOutOfRangeException(nameof(haloDip), haloDip, "A halo shows zero or more on each side of a stroke.");
            Overpaint(graphics, view, shapes, colour, widenDip, halo, haloDip);
        }

        private void Overpaint(Graphics graphics, ViewTransform view, IEnumerable<Primitive> shapes, Color colour, double widenDip, Color? halo, double haloDip)
        {
            if (graphics == null) throw new ArgumentNullException(nameof(graphics));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (shapes == null) throw new ArgumentNullException(nameof(shapes));
            if (widenDip < 0 || double.IsNaN(widenDip) || double.IsInfinity(widenDip))
                throw new ArgumentOutOfRangeException(nameof(widenDip), widenDip, "A highlight widens a stroke by zero or more.");
            Alive();

            GraphicsState caller = graphics.Save();
            try
            {
                Paint(graphics, view, shapes, colour, widenDip, halo, haloDip);
            }
            finally
            {
                graphics.Restore(caller);
            }
        }

        private void Paint(Graphics graphics, ViewTransform view, IEnumerable<Primitive> shapes, Color colour, double widenDip, Color? halo, double haloDip)
        {
            Prepare(graphics);
            double widen = view.DeviceLength(widenDip, SizeUnit.Device);
            double haloWiden = widen + 2 * view.DeviceLength(haloDip, SizeUnit.Device);
            Bounds window = view.VisibleWorld(Margin);
            List<Primitive> visible = shapes
                .Where(primitive => primitive != null
                    && Culling.Grown(primitive, view).Inflate(haloWiden / view.Scale, haloWiden / view.ScaleUp).Intersects(window))
                .ToList();
            using (var pens = new PenCache(view.Dpi / 96))
            {
                if (halo.HasValue)
                {
                    foreach (Primitive primitive in visible.Where(primitive => !(primitive is Label) && !(primitive is Symbol)))
                    {
                        Shape(graphics, view, window, primitive, pens, halo, haloWiden);
                    }
                }

                foreach (Primitive primitive in visible)
                {
                    Shape(graphics, view, window, primitive, pens, colour, widen);
                }
            }
        }

        /// <summary>
        /// The size, in device pixels, of a label's text at <paramref name="emPixels"/> pixels to the em, as this renderer
        /// draws it: the hit test's <see cref="TextMeasure"/> (design-shell.md 8.4).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="label"/> is null.</exception>
        /// <exception cref="ObjectDisposedException">The renderer is disposed.</exception>
        public SizeF Measure(Label label, double emPixels)
        {
            if (label == null) throw new ArgumentNullException(nameof(label));
            Alive();
            if (!(emPixels >= SmallestEm) || emPixels > LargestEm) return SizeF.Empty;
            using (StringFormat format = Format(label.Alignment))
            {
                return measureGraphics.MeasureString(label.Text, FontOf(emPixels, label.Bold), PointF.Empty, format);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Font font in fonts.Values) font.Dispose();
            fonts.Clear();
            ClearPictures();
            measureGraphics.Dispose();
            measureSurface.Dispose();
        }

        private void ClearPictures()
        {
            foreach (Bitmap picture in pictures.Values) picture.Dispose();
            pictures.Clear();
            cachedPixels = 0;
        }

        // Keep decoded pixels across repaints, within one maximum-size image's pixel budget.
        private Bitmap Picture(ImageData data)
        {
            if (pictures.TryGetValue(data.Key, out Bitmap picture)) return picture;
            int pixels = data.Width * data.Height;
            if (pictures.Count >= 64 || cachedPixels + pixels > ImageData.MaxPixels) ClearPictures();
            using (var stream = new System.IO.MemoryStream(data.Encoded, false))
            using (var decoded = Image.FromStream(stream))
                picture = new Bitmap(decoded);
            pictures.Add(data.Key, picture);
            cachedPixels += pixels;
            return picture;
        }

        private void Alive()
        {
            if (disposed) throw new ObjectDisposedException(nameof(SceneRenderer));
        }

        private static void Prepare(Graphics graphics)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
        }

        // Draws one shape; with an override colour, as a highlight widened by `widen` device pixels.
        private void Shape(Graphics g, ViewTransform view, Bounds window, Primitive primitive, PenCache pens, Color? over, double widen)
        {
            switch (primitive)
            {
                case SceneImage image:
                    PointF centre = view.ToDevice(image.Box.Centre);
                    double scale = image.PixelScale(view);
                    float w = (float)(scale * image.Data.Width), h = (float)(scale * image.Data.Height);
                    var destination = new RectangleF(centre.X - w / 2, centre.Y - h / 2, w, h);
                    if (image.Bounds == image.FullBounds) g.DrawImage(Picture(image.Data), destination);
                    else
                    {
                        PointF start = view.ToDevice(new Point2(image.Bounds.MinX, image.Bounds.MaxY));
                        PointF end = view.ToDevice(new Point2(image.Bounds.MaxX, image.Bounds.MinY));
                        GraphicsState saved = g.Save();
                        try
                        {
                            g.SetClip(RectangleF.FromLTRB(start.X, start.Y, end.X, end.Y), CombineMode.Intersect);
                            g.DrawImage(Picture(image.Data), destination);
                        }
                        finally { g.Restore(saved); }
                    }
                    return;
                case Polyline line:
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(line.Points, line.Closed, Reach(view, window, line.Stroke, widen)))
                    {
                        Piece(g, view, piece, line.Stroke, pens, over, widen, false);
                    }

                    return;
                case Polygon area:
                    Area(g, view, area.Stroke.HasValue ? Reach(view, window, area.Stroke.Value, widen) : window, area, pens, over, widen);
                    return;
                case Arc arc:
                    Bounds reach = Reach(view, window, arc.Stroke, widen);
                    IReadOnlyList<Point2> chords = Flattening.Arc(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle, view, reach, Tolerance);
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(chords, false, reach))
                    {
                        Piece(g, view, piece, arc.Stroke, pens, over, widen, true);
                    }

                    return;
                case Marker marker when marker.Unit == SizeUnit.World:
                    WorldMarker(g, view, window, marker, pens, over, widen);
                    return;
                case Marker marker:
                    DeviceMarker(g, view, marker, pens, over, widen);
                    return;
                case Label label:
                    Text(g, view, label, pens, over);
                    return;
                case Symbol symbol:
                    SymbolAt(g, view, symbol, pens, over ?? palette.Ink);
                    return;
                case Dimension dimension:
                    foreach (Primitive part in dimension.Parts(view))
                    {
                        Shape(g, view, window, part, pens, over, widen);
                    }

                    return;
                case ArcDimension arcDimension:
                    foreach (Primitive part in arcDimension.Parts(view))
                    {
                        Shape(g, view, window, part, pens, over, widen);
                    }

                    return;
                default:
                    throw new InvalidOperationException("The renderer has no drawing for " + primitive.GetType().Name + ".");
            }
        }

        private void Piece(Graphics g, ViewTransform view, IReadOnlyList<Point2> piece, StrokeStyle stroke, PenCache pens, Color? over, double widen, bool curved)
        {
            if (piece.Count < 2) return;
            bool closed = piece.Count > 2 && piece[0] == piece[piece.Count - 1];
            PointF[] points = Device(view, closed ? piece.Take(piece.Count - 1).ToList() : piece);
            double own = view.DeviceLength(stroke.Width, stroke.Unit), raw = own + widen;
            if (raw > LargestPixels) return;

            // Snapped as the stroke itself is, so its highlight lies centred on it (the #789 review).
            double whole = Whole(own, view.Dpi, curved);
            double width = Snap(points, closed, whole) ? Widened(whole, raw, view.Dpi, curved) : curved ? Whole(raw, view.Dpi, curved) : Least(raw, view.Dpi);
            Pen pen = pens.Get(over ?? palette.Of(stroke.Role), width, stroke.Kind);
            if (closed)
                g.DrawPolygon(pen, points);
            else
                g.DrawLines(pen, points);
        }

        private void Area(Graphics g, ViewTransform view, Bounds window, Polygon area, PenCache pens, Color? over, double widen)
        {
            List<IReadOnlyList<Point2>> loops = new[] { area.Outer }.Concat(area.Holes)
                .Select(loop => Clipping.Loop(loop, window)).Where(loop => loop.Count >= 3).ToList();
            if (loops.Count == 0) return;

            double own = area.Stroke.HasValue ? view.DeviceLength(area.Stroke.Value.Width, area.Stroke.Value.Unit) : 0;
            bool outline = area.Stroke.HasValue && own + widen <= LargestPixels;
            using (var path = new GraphicsPath(FillMode.Alternate))   // the even-odd rule, as the scene defines holes
            {
                // The fill and its outline share one snapped edge, so no sliver opens between them (#677). A fill alone
                // snaps to pixel edges, so no edge pixel is half inked; a highlight keeps the outline's parity, so it lies
                // centred on the edge as drawn (the #789 review).
                bool curved = loops.Any(Leans);
                bool snapped = false;
                double edge = area.Stroke.HasValue ? Whole(own, view.Dpi, curved) : 0;
                foreach (IReadOnlyList<Point2> loop in loops)
                {
                    PointF[] points = Device(view, loop);
                    snapped |= Snap(points, true, edge);
                    path.AddPolygon(points);
                }

                if (over.HasValue)
                {
                    // A highlight draws the area's edge only, so the drawing under a selected area still shows.
                    if (own + widen > LargestPixels) return;
                    double width = snapped ? Widened(edge, own + widen, view.Dpi, curved) : curved ? Whole(own + widen, view.Dpi, curved) : Least(own + widen, view.Dpi);
                    g.DrawPath(pens.Get(over.Value, width, LineKind.Solid), path);
                    return;
                }

                if (area.FillRole != null)
                {
                    // A hatch is lines in the role's full colour, clipped to the area (#141 phase 2); a solid fill is a translucent wash.
                    if (area.Pattern == FillPattern.Hatch45)
                    {
                        Hatch(g, view, window, area, path, palette.Of(area.FillRole), pens);
                    }
                    else
                    {
                        using (var brush = new SolidBrush(Color.FromArgb((int)Math.Round(255 * area.Opacity), palette.Of(DrawingRoles.ScreenFill(area.FillRole)))))
                        {
                            g.FillPath(brush, path);
                        }
                    }
                }

                if (outline)
                {
                    StrokeStyle stroke = area.Stroke.Value;
                    g.DrawPath(pens.Get(palette.Of(stroke.Role), snapped || curved ? edge : Least(own, view.Dpi), stroke.Kind), path);
                }
            }
        }

        // The hatch's lines come from Hatching.Lines, which the PDF and CAD writers also call (#1161), so the screen and the
        // sheet draw the same lines: 45° on the device, HatchSpacingDip apart, in phase with the scene's origin, already
        // clipped to the area. On screen they are also clipped to the area's snapped path, so a pen's end past the edge, or
        // the half pixel the snap moves it, leaves no ink outside an area drawn without an outline (#1235 gate, SHOULD-1).
        private static void Hatch(Graphics g, ViewTransform view, Bounds window, Polygon area, GraphicsPath path, Color colour, PenCache pens)
        {
            GraphicsState state = g.Save();
            try
            {
                g.SetClip(path, CombineMode.Intersect);
                Pen pen = pens.Get(colour, Least(view.DeviceLength(Polygon.HatchWidthDip, SizeUnit.Device), view.Dpi), LineKind.Solid);
                foreach ((Point2 From, Point2 To) segment in Hatching.Lines(area, view, window))
                {
                    g.DrawLine(pen, view.ToDevice(segment.From), view.ToDevice(segment.To));
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private void DeviceMarker(Graphics g, ViewTransform view, Marker marker, PenCache pens, Color? over, double widen)
        {
            PointF at = view.ToDevice(marker.Point);
            float r = (float)(marker.Radius(view) + widen / 2);
            Color colour = over ?? palette.Of(marker.Role);
            double raw = 2 * Marker.HalfPen(view) + widen;
            if (r > LargestPixels || raw > LargestPixels) return;
            switch (marker.Kind)
            {
                case MarkerKind.Dot:
                    using (var brush = new SolidBrush(colour))
                    {
                        g.FillEllipse(brush, at.X - r, at.Y - r, 2 * r, 2 * r);
                    }

                    return;
                case MarkerKind.Ring:
                    // A curve, in whole pixels and at least 2 under 150 %, as every curve (#677; stage 5 round 3).
                    g.DrawEllipse(pens.Get(colour, Whole(raw, view.Dpi, true), LineKind.Solid), at.X - r, at.Y - r, 2 * r, 2 * r);
                    return;
                case MarkerKind.Cross:
                    // Two snapped arms, as every axis-aligned stroke (#677).
                    double width = Whole(raw, view.Dpi, false);
                    Pen cross = pens.Get(colour, width, LineKind.Solid);
                    Snapped(g, cross, width, at.X - r, at.Y, at.X + r, at.Y);
                    Snapped(g, cross, width, at.X, at.Y - r, at.X, at.Y + r);
                    return;
                default:
                    throw new InvalidOperationException("The renderer has no drawing for the marker " + marker.Kind + ".");
            }
        }

        // A marker sized in metres keeps its shape under the exaggeration and may be far larger than the device: its circle
        // is flattened and its lines clipped in the scene, as any other shape's (#141 part 2, decision 2).
        private void WorldMarker(Graphics g, ViewTransform view, Bounds window, Marker marker, PenCache pens, Color? over, double widen)
        {
            double r = marker.Size / 2, ve = view.VerticalExaggeration;
            var outline = new StrokeStyle(marker.Role, LineKind.Solid, Marker.OutlineWidth, SizeUnit.Device);
            if (marker.Kind == MarkerKind.Cross)
            {
                foreach (Point2[] line in new[]
                {
                    new[] { new Point2(marker.Point.X - r, marker.Point.Y), new Point2(marker.Point.X + r, marker.Point.Y) },
                    new[] { new Point2(marker.Point.X, marker.Point.Y - r / ve), new Point2(marker.Point.X, marker.Point.Y + r / ve) },
                })
                {
                    foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(line, false, window))
                    {
                        Piece(g, view, piece, outline, pens, over, widen, false);
                    }
                }

                return;
            }

            IReadOnlyList<Point2> circle = Flattening.Round(marker.Point, r, view, window, Tolerance);
            if (marker.Kind == MarkerKind.Ring || over.HasValue)
            {
                foreach (IReadOnlyList<Point2> piece in Clipping.Polyline(circle, false, window))
                {
                    Piece(g, view, piece, outline, pens, over, widen, true);
                }

                return;
            }

            IReadOnlyList<Point2> disc = Clipping.Loop(circle.Take(circle.Count - 1).ToList(), window);
            if (disc.Count < 3) return;
            using (var brush = new SolidBrush(palette.Of(marker.Role)))
            {
                g.FillPolygon(brush, Device(view, disc));
            }
        }

        // Draws a label's text: over a halo of the paper when it asks for one. A highlight, drawn in `over`, wears no halo.
        private void Text(Graphics g, ViewTransform view, Label label, PenCache pens, Color? over)
        {
            double em = view.DeviceLength(label.Em, label.Unit);
            if (!LabelDrawn(em, view.Dpi)) return;

            SizeF box = Measure(label, em);
            (double across, double down) = label.BoxCorner(box.Width, box.Height, view.DeviceLength(1, label.Unit));
            float dx = (float)across, dy = (float)down;

            PointF anchor = view.ToDevice(label.Anchor);
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(anchor.X, anchor.Y);
                g.RotateTransform((float)(view.ToDeviceAngle(label.Angle) * 180 / Math.PI));
                using (var brush = new SolidBrush(over ?? palette.Of(label.Role)))
                using (StringFormat format = Format(label.Alignment))
                {
                    // Drawn from a point, its lines aligned within the box's width: into a layout rectangle under a turned
                    // transform, GDI+ drew nothing (net48 on Windows 11; A_turned_label_is_drawn_along_its_direction).
                    float x = format.Alignment == StringAlignment.Near ? dx : format.Alignment == StringAlignment.Far ? dx + box.Width : dx + box.Width / 2;
                    Font font = FontOf(em, label.Bold);
                    if (label.Halo && !over.HasValue)
                    {
                        // The halo (#141 phase 2): the glyphs' outline, stroked in the paper under the text, where it is laid out
                        // and turned the same way, so what is drawn under the letters passes behind them.
                        using (var outline = new GraphicsPath())
                        {
                            outline.AddString(label.Text, font.FontFamily, (int)font.Style, font.Size, new PointF(x, dy), format);
                            g.DrawPath(pens.Get(palette.Background, view.DeviceLength(2 * Label.HaloDip, SizeUnit.Device), LineKind.Solid), outline);
                        }
                    }

                    g.DrawString(label.Text, font, brush, new PointF(x, dy), format);
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        // A north arrow or a scale bar, drawn within its size of the anchor on each axis, as the test pictures draw it.
        private void SymbolAt(Graphics g, ViewTransform view, Symbol symbol, PenCache pens, Color colour)
        {
            PointF at = view.ToDevice(symbol.Anchor);
            float s = (float)view.DeviceLength(symbol.Size, SizeUnit.Device), x = at.X, y = at.Y;
            if (s > LargestPixels) return;
            using (var brush = new SolidBrush(colour))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Far })
            {
                if (symbol.Kind == SymbolKind.NorthArrow)
                {
                    // SymbolLayout's shares, y up; the device's y runs down.
                    g.FillPolygon(brush, Array.ConvertAll(SymbolLayout.NorthArrowHead,
                                                          p => new PointF(x + (float)(p.Across * s), y - (float)(p.Up * s))));
                    double em = s * SymbolLayout.NorthEm;
                    if (em >= SmallestEm)
                        g.DrawString("N", FontOf(em), brush, new PointF(x, y - (float)(SymbolLayout.NorthArrowHead[0].Up * s)), format);
                    return;
                }

                if (symbol.Kind != SymbolKind.ScaleBar)
                    throw new InvalidOperationException("The renderer has no drawing for the symbol " + symbol.Kind + ".");

                // 1 DIP in snapped whole pixels, as every axis-aligned stroke (#677).
                double width = Whole(view.DeviceLength(Marker.OutlineWidth, SizeUnit.Device), view.Dpi, false);
                float pen = (float)width, tick = (float)(s * SymbolLayout.ScaleBarTick);
                Pen line = pens.Get(colour, width, LineKind.Solid);
                Snapped(g, line, width, x + pen / 2, y, x + s - pen / 2, y);
                Snapped(g, line, width, x + pen / 2, y - tick, x + pen / 2, y + tick);
                Snapped(g, line, width, x + s - pen / 2, y - tick, x + s - pen / 2, y + tick);
                double textEm = s * SymbolLayout.ScaleBarEm;
                if (textEm >= SmallestEm)
                    g.DrawString(ScaleBarText(view, s), FontOf(textEm), brush, new PointF(x + s / 2, y - (float)(s * SymbolLayout.ScaleBarTextLift)), format);
            }
        }

        // Draws one axis-aligned line snapped to the device grid for a pen `width` whole pixels wide.
        private static void Snapped(Graphics g, Pen pen, double width, float x1, float y1, float x2, float y2)
        {
            var points = new[] { new PointF(x1, y1), new PointF(x2, y2) };
            Snap(points, false, width);
            g.DrawLine(pen, points[0], points[1]);
        }

        // What a scale bar `pixels` long says: its length in metres, to the millimetre.
        /// <summary>
        /// Whether a label of <paramref name="emPixels"/> device pixels to the em is drawn at <paramref name="dpi"/>: from
        /// <see cref="LeastLabelDip"/> (and never under <see cref="SmallestEm"/>) up to <see cref="LargestEm"/>.
        /// </summary>
        public static bool LabelDrawn(double emPixels, double dpi) => LabelSizes.Drawn(emPixels, dpi);

        internal static string ScaleBarText(ViewTransform view, double pixels) => SymbolLayout.ScaleBarText(view, pixels);

        private static StringFormat Format(LabelAlignment alignment)
        {
            double across = Label.BoxOffset(alignment).Across;
            var format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.NoClip | StringFormatFlags.NoWrap | StringFormatFlags.MeasureTrailingSpaces;
            format.Alignment = across == 0 ? StringAlignment.Near : across == -1 ? StringAlignment.Far : StringAlignment.Center;
            return format;
        }

        /// <summary>Whether a bold label had to use regular Segoe UI.</summary>
        public bool UsedFallback { get; private set; }

        // One font per weight and em, in tenths of a pixel, kept while the renderer lives; a zoom sweep makes at most a few hundred.
        private Font FontOf(double emPixels, bool bold = false)
        {
            int key = (int)Math.Round(emPixels * 10);
            if (!fonts.TryGetValue((key, bold), out Font font))
            {
                if (fonts.Count >= 256)
                {
                    foreach (Font old in fonts.Values) old.Dispose();
                    fonts.Clear();
                }

                var style = FontStyle.Regular;
                if (bold)
                {
                    using (var family = new FontFamily(LabelTypeface))
                    {
                        if (family.IsStyleAvailable(FontStyle.Bold) && System.IO.File.Exists(System.IO.Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeuib.ttf")))
                            style = FontStyle.Bold;
                        else UsedFallback = true;
                    }
                }
                font = new Font(LabelTypeface, key / 10f, style, GraphicsUnit.Pixel);
                fonts.Add((key, bold), font);
            }

            return font;
        }

        /// <summary>
        /// A slanted straight stroke's width: never under 1 DIP, otherwise exact. Whole pixels are for snapped lines and for
        /// curves, whose blended edges need them (round 4: a 1.51 px circle fell to 2.48:1 at 150 %); a slanted line drawn in
        /// whole pixels made a dense spiral heaviest at 150 % (#149 stage 5, round 4).
        /// </summary>
        internal static double Least(double width, double dpi)
        {
            double w = Math.Max(Math.Max(1, dpi / 96), width);

            // GDI+ draws an anti-aliased pen of more than 1 and at most 1.5 device pixels as a 1 px hairline (measured on
            // net48, Windows 11: a 1.5 px line inks 1.00 px across, a 1.51 px line 1.53): such a width is drawn at 1.51.
            return w > 1 && w <= 1.5 ? 1.51 : w;
        }

        /// <summary>
        /// A stroke's width in whole device pixels, so a snapped stroke has no half-inked edge (#677). The least is 1 DIP, so a
        /// stroke weighs the same at every scale; a curve, which anti-aliasing always blends, gets at least 2 device pixels, so
        /// its core keeps its role's full colour under 150 % (#149 stage 5, rounds 3 and 4).
        /// </summary>
        internal static double Whole(double width, double dpi, bool curved)
        {
            double least = Math.Max(1, Math.Round(dpi / 96, MidpointRounding.AwayFromZero));
            if (curved && dpi < 144) least = Math.Max(least, 2);   // from 150 % plain anti-aliasing keeps the core (round 4)
            return Math.Max(least, Math.Round(width, MidpointRounding.AwayFromZero));
        }

        // A highlighted snapped stroke's width: whole pixels, and odd or even as the stroke `own` itself, so a highlight
        // snapped on the same grid lies centred on the stroke it covers.
        private static double Widened(double own, double raw, double dpi, bool curved)
        {
            double width = Whole(raw, dpi, curved);
            return ((int)width - (int)own) % 2 == 0 ? width : width + 1;
        }

        // The view grown by Margin, or past the stroke's own reach where that is wider, so a cut end or a cut edge never shows.
        private static Bounds Reach(ViewTransform view, Bounds window, StrokeStyle stroke, double widen)
        {
            double reach = (view.DeviceLength(stroke.Width, stroke.Unit) + widen) / 2 + 1;
            return reach <= Margin ? window : view.VisibleWorld(Math.Min(reach, LargestPixels));
        }

        /// <summary>
        /// Moves each axis-aligned segment of <paramref name="points"/> onto the device grid, so a stroke
        /// <paramref name="width"/> whole pixels wide covers whole pixels: an odd width is centred on a pixel's middle, an
        /// even one on a pixel's edge. Under <see cref="PixelOffsetMode.Half"/>, pixel n spans [n, n + 1). Slanted and
        /// curved segments keep their place: anti-aliasing draws them (#677).
        /// </summary>
        internal static bool Snap(PointF[] points, bool closed, double width)
        {
            int n = points.Length;
            if (n < 2) return false;
            bool odd = (int)width % 2 == 1;
            var snapX = new bool[n];
            var snapY = new bool[n];
            for (int i = 0, segments = closed ? n : n - 1; i < segments; i++)
            {
                int j = (i + 1) % n;
                if (Math.Abs(points[i].X - points[j].X) < AxisSlack) snapX[i] = snapX[j] = true;
                if (Math.Abs(points[i].Y - points[j].Y) < AxisSlack) snapY[i] = snapY[j] = true;
            }

            bool any = false;
            for (int i = 0; i < n; i++)
            {
                any |= snapX[i] || snapY[i];
                if (snapX[i]) points[i].X = OnGrid(points[i].X, odd);
                if (snapY[i]) points[i].Y = OnGrid(points[i].Y, odd);
            }

            return any;
        }

        private static float OnGrid(float c, bool odd)
            => odd ? (float)Math.Floor(c) + 0.5f : (float)Math.Round(c, MidpointRounding.AwayFromZero);

        // Whether a loop has an edge that is not axis-aligned: its outline is then drawn as a curve.
        private static bool Leans(IReadOnlyList<Point2> loop)
        {
            for (int i = 0; i < loop.Count; i++)
            {
                Point2 a = loop[i], b = loop[(i + 1) % loop.Count];
                if (a.X != b.X && a.Y != b.Y) return true;
            }

            return false;
        }

        private static PointF[] Device(ViewTransform view, IReadOnlyList<Point2> points)
        {
            var device = new PointF[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                device[i] = view.ToDevice(points[i]);
            }

            return device;
        }

        // Pens for one paint, by colour, width and kind; disposed when the paint ends.
        private sealed class PenCache : IDisposable
        {
            private readonly Dictionary<(int, int, LineKind), Pen> pens = new Dictionary<(int, int, LineKind), Pen>();
            private readonly float scale;

            // `scale` is device pixels per DIP: the dash patterns are in DIP, so they keep their length at every scale.
            public PenCache(double scale)
            {
                this.scale = (float)scale;
            }

            public Pen Get(Color colour, double width, LineKind kind)
            {
                float w = (float)Math.Max(width, 1);
                var key = (colour.ToArgb(), (int)Math.Round(w * 100), kind);
                if (pens.TryGetValue(key, out Pen pen)) return pen;

                pen = new Pen(colour, w) { LineJoin = LineJoin.Round, StartCap = LineCap.Flat, EndCap = LineCap.Flat };
                if (kind != LineKind.Solid)
                {
                    // GDI+ counts a dash in pen widths; the dashes are in DIP, so scale them and divide by the width (at least 1).
                    float unit = Math.Max(w, 1f);
                    pen.DashPattern = LinePattern.Dip(kind).Select(d => (float)d * scale / unit).ToArray();
                }

                pens.Add(key, pen);
                return pen;
            }

            public void Dispose()
            {
                foreach (Pen pen in pens.Values) pen.Dispose();
                pens.Clear();
            }
        }
    }
}
