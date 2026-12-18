using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using WorldBounds = mbi.platform.drawing.Bounds;

namespace mbi.platform.drawing
{
    /// <summary>
    /// MOCK (#149 stage 4, branch claude/canvas-149-stage4-mock, never merges): the canvas a module returns as a side-pane
    /// tab's body. Owner-drawn (#149 row 1), no chrome and no padding (W-S6, -7769712782). One back buffer keyed by the
    /// scene's version, the view, the palette, the DPI and the size; hover and selection are drawn over it with
    /// <see cref="SceneRenderer"/>'s Highlight (the selection with its halo, #623 Q1). The wheel zooms ×1.2 about the pointer, a drag pans, the drawing opens fitted
    /// (Q1); Home fits, + and − zoom about the centre, Ctrl+arrows pan (Q3); the arrows move the selection, Enter asks for
    /// the row, Escape clears (row 10). A draw that throws paints the placeholder (row 12).
    /// </summary>
    public class DrawingCanvas : Control
    {
        /// <summary>The margin, in DIP, a fit leaves on every side. This session's own value.</summary>
        public const double FitMarginDip = 16;

        /// <summary>The zoom of one wheel notch, and of one + or − key (Q1, Supabase Studio's schema graph).</summary>
        public const double ZoomStep = 1.2;

        /// <summary>How far, in DIP, Ctrl+arrow pans. #149's value.</summary>
        public const double KeyPanDip = 48;

        /// <summary>How near, in DIP, the pointer must be to pick a shape. This session's own value.</summary>
        public const double PickToleranceDip = 4;

        /// <summary>The placeholder's words (#149 row 12).</summary>
        public const string FailureText = "Couldn't show this drawing.";   // stage 5 item 10

        /// <summary>The way to the details under <see cref="FailureText"/> (stage 5 item 10): the Log Viewer.</summary>
        public const string FailureLink = "Open the Log Viewer";

        /// <summary>What an empty scene says (stage 5 item 6).</summary>
        public const string EmptyText = "Nothing to draw yet.";

        /// <summary>The most a view zooms in: 20,000 DIP a metre, 1 mm drawn 20 DIP (stage 5 item 12; the session's own).</summary>
        public const double MostScaleDipPerMetre = 20000;

        private Scene scene;
        private SceneEntities entities;
        private ViewTransform view;
        private bool viewIsFit;
        private DrawingPalette palette = DrawingPalettes.Light();
        private SceneRenderer renderer;
        private int dpi;
        private EntityRef selected;
        private EntityRef hovered;
        private Bitmap buffer;
        private object[] bufferKey;
        private string failedVersion;
        private Point? pressAt;
        private Point lastDrag;
        private bool dragging;
        private Form watchedForm;

        /// <summary>Makes an empty canvas: it draws only its background until it has a scene.</summary>
        public DrawingCanvas()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Padding = Padding.Empty;
            Margin = Padding.Empty;
            renderer = new SceneRenderer(palette);
        }

        /// <summary>The selection changed, by the pointer, the keys or <see cref="Select(EntityRef)"/>.</summary>
        public event EventHandler<EntityRef> SelectionChanged;

        /// <summary>Enter was pressed on a selected entity: the module goes to its row.</summary>
        public event EventHandler<EntityRef> GoToRow;

        /// <summary>A draw failed; raised once per scene version, for the log.</summary>
        public event EventHandler<Exception> DrawFailed;

        /// <summary>The scene drawn, or null for none (the window's C states wrap the canvas then).</summary>
        public Scene Scene
        {
            get => scene;
            set
            {
                scene = value;
                entities = value == null ? null : new SceneEntities(value);
                if (value == null || entities.ShapesOf(selected).Count == 0) SetSelected(default(EntityRef));
                hovered = default(EntityRef);
                if (view == null) viewIsFit = true;      // fit on the first scene
                if (viewIsFit) view = null;
                Invalidate();
            }
        }

        /// <summary>The palette the scene is drawn in.</summary>
        public DrawingPalette Palette
        {
            get => palette;
            set
            {
                palette = value ?? throw new ArgumentNullException(nameof(value));
                renderer.Dispose();
                renderer = new SceneRenderer(palette);
                Invalidate();
            }
        }

        /// <summary>The view now shown; null before the first paint of a scene.</summary>
        public ViewTransform View => view;

        /// <summary>The selected entity; empty for none.</summary>
        public EntityRef Selected => selected;

        /// <summary>The entity under the pointer; empty for none.</summary>
        public EntityRef Hovered => hovered;

        /// <summary>The DPI the canvas draws at: <see cref="Control.DeviceDpi"/>, kept current by <see cref="ChangeDpi"/>.</summary>
        public int Dpi => dpi == 0 ? DeviceDpi : dpi;

        /// <summary>Selects an entity (the table's selection crossing in), or clears with an empty one.</summary>
        public void Select(EntityRef entity)
        {
            SetSelected(entities != null && entities.ShapesOf(entity).Count > 0 ? entity : default(EntityRef));
        }

        /// <summary>Fits the scene's extents into the canvas: the D2 Fit button's command, and Home.</summary>
        public void FitToExtents()
        {
            viewIsFit = true;
            view = null;
            Invalidate();
        }

        /// <summary>The selected entity's bounds on the device, or an empty rectangle.</summary>
        public Rectangle DeviceBoundsOf(EntityRef entity)
        {
            if (entities == null || view == null) return Rectangle.Empty;
            WorldBounds all = WorldBounds.Empty;
            foreach (Primitive shape in entities.ShapesOf(entity)) all = all.Union(Culling.Grown(shape, view));
            if (all.IsEmpty) return Rectangle.Empty;
            PointF a = view.ToDevice(new Point2(all.MinX, all.MaxY)), b = view.ToDevice(new Point2(all.MaxX, all.MinY));
            RectangleF r = RectangleF.FromLTRB(Math.Max(a.X, -1e6f), Math.Max(a.Y, -1e6f), Math.Min(b.X, 1e6f), Math.Min(b.Y, 1e6f));
            return Rectangle.Intersect(Rectangle.Round(r), ClientRectangle);
        }

        /// <summary>
        /// Whether the focus cue is drawn: the canvas has keyboard focus. Not gated by <see cref="Control.ShowFocusCues"/>:
        /// the owner chose the window's ring, shown whenever the canvas has focus (#149 -7800403240).
        /// </summary>
        protected virtual bool ShowsFocusCue => Focused;

        /// <summary>Paints the scene through the renderer into the back buffer. A seam: the gallery makes it fail.</summary>
        protected virtual void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
        {
            renderer.Draw(graphics, drawn, through);
        }

        /// <summary>The window moved to a display at another scale: the same part of the scene stays shown, redrawn.</summary>
        protected void ChangeDpi(int newDpi)
        {
            int old = Dpi;
            dpi = newDpi;
            if (view != null && old != newDpi)
            {
                double k = (double)newDpi / old;
                view = new ViewTransform(view.Scale * k, view.VerticalExaggeration, view.WorldCentre, ClientSize, newDpi);
            }

            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            ChangeDpi(DeviceDpi);
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Size size = ClientSize;
            if (scene == null || size.Width <= 0 || size.Height <= 0)
            {
                g.Clear(palette.Background);
                FocusCue(g);
                return;
            }

            if (scene.Layers.Count == 0)
            {
                Message(g, size, EmptyText, null);   // stage 5 item 6: an empty scene says so
                FocusCue(g);
                return;
            }

            if (view == null)
                view = FitWithLabels(size);

            if (failedVersion != scene.Version)
            {
                try
                {
                    Buffer(size);
                    g.DrawImageUnscaled(buffer, 0, 0);
                    Overlays(g);
                    FocusCue(g);
                    return;
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    failedVersion = scene.Version;
                    ReleaseBuffer();
                    DrawFailed?.Invoke(this, ex);
                }
            }

            Placeholder(g, size);
            FocusCue(g);
        }

        /// <inheritdoc />
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (view == null) return;
            view = viewIsFit ? null : view.WithDevice(ClientSize, Dpi);
            if (ClientSize.Width == 0 || ClientSize.Height == 0) ReleaseBuffer();
        }

        /// <inheritdoc />
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) ReleaseBuffer();
        }

        /// <inheritdoc />
        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            if (watchedForm != null) watchedForm.Resize -= FormResized;
            watchedForm = FindForm();
            if (watchedForm != null) watchedForm.Resize += FormResized;
        }

        private void FormResized(object sender, EventArgs e)
        {
            if (watchedForm != null && watchedForm.WindowState == FormWindowState.Minimized) ReleaseBuffer();
        }

        /// <inheritdoc />
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                case Keys.Home: case Keys.Enter: case Keys.Escape:
                case Keys.Oemplus: case Keys.Add: case Keys.OemMinus: case Keys.Subtract:
                    return true;
                default:
                    return base.IsInputKey(keyData);
            }
        }

        /// <inheritdoc />
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (scene == null) return;
            double pan = KeyPanDip * Dpi / 96;
            var centre = new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f);
            switch (e.KeyCode)
            {
                case Keys.Home: FitToExtents(); break;
                case Keys.Oemplus: case Keys.Add: Zoom(centre, ZoomStep); break;
                case Keys.OemMinus: case Keys.Subtract: Zoom(centre, 1 / ZoomStep); break;
                case Keys.Left: case Keys.Right: case Keys.Up: case Keys.Down:
                    if (e.Control)
                    {
                        // Ctrl+Right shows what lies right: the drawing moves left under the view.
                        float dx = e.KeyCode == Keys.Left ? (float)pan : e.KeyCode == Keys.Right ? (float)-pan : 0;
                        float dy = e.KeyCode == Keys.Up ? (float)pan : e.KeyCode == Keys.Down ? (float)-pan : 0;
                        Pan(new SizeF(dx, dy));
                    }
                    else
                    {
                        bool forward = e.KeyCode == Keys.Right || e.KeyCode == Keys.Down;
                        EntityRef next = entities.Next(selected, forward);
                        if (!next.IsEmpty) SetSelected(next);   // past either end the selection stays
                    }

                    break;
                case Keys.Enter:
                    if (!selected.IsEmpty) GoToRow?.Invoke(this, selected);
                    break;
                case Keys.Escape: SetSelected(default(EntityRef)); break;
                default: return;
            }

            e.Handled = true;
        }

        /// <inheritdoc />
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (scene == null || view == null || e.Delta == 0) return;
            Zoom(e.Location, Math.Pow(ZoomStep, e.Delta / (double)SystemInformation.MouseWheelScrollDelta));
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            pressAt = e.Location;
            lastDrag = e.Location;
            dragging = false;
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (scene == null || view == null) return;
            if (pressAt.HasValue && (e.Button & MouseButtons.Left) != 0)
            {
                Size drag = SystemInformation.DragSize;
                if (!dragging && (Math.Abs(e.X - pressAt.Value.X) > drag.Width / 2 || Math.Abs(e.Y - pressAt.Value.Y) > drag.Height / 2))
                    dragging = true;
                if (dragging)
                {
                    Pan(new SizeF(e.X - lastDrag.X, e.Y - lastDrag.Y));
                    lastDrag = e.Location;
                }

                return;
            }

            EntityRef under = PickAt(e.Location);
            Cursor = under.IsEmpty ? Cursors.Default : Cursors.Hand;
            if (under != hovered)
            {
                hovered = under;
                Invalidate();
            }
        }

        /// <inheritdoc />
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !pressAt.HasValue) return;
            if (!dragging) SetSelected(PickAt(e.Location));
            pressAt = null;
            dragging = false;
        }

        /// <inheritdoc />
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hovered.IsEmpty) return;
            hovered = default(EntityRef);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseBuffer();
                renderer.Dispose();
                if (watchedForm != null) watchedForm.Resize -= FormResized;
            }

            base.Dispose(disposing);
        }

        private EntityRef PickAt(Point at)
        {
            if (scene == null || view == null) return default(EntityRef);
            Primitive hit = HitTesting.Pick(scene, view, view.ToWorld(at), PickToleranceDip * Dpi / 96, renderer.Measure);
            return hit == null ? default(EntityRef) : hit.Entity;
        }

        private void Zoom(PointF about, double factor)
        {
            double most = MostScaleDipPerMetre * Dpi / 96.0;
            if (view.Scale * factor > most) factor = most / view.Scale;   // stage 5 item 12: a cap
            if (factor > 1 - 1e-9 && factor < 1 + 1e-9) return;
            view = view.ZoomAt(about, factor);
            viewIsFit = false;
            Invalidate();
        }

        private void Pan(SizeF by)
        {
            view = view.PanBy(by);
            viewIsFit = false;
            Invalidate();
        }

        private void SetSelected(EntityRef entity)
        {
            if (entity == selected) return;
            selected = entity;
            Invalidate();
            SelectionChanged?.Invoke(this, entity);
        }

        // The one back buffer: kept while its key holds, painted again when any part of it changes.
        private void Buffer(Size size)
        {
            object[] key = { scene.Version, view, palette, Dpi, size };
            if (buffer != null && bufferKey != null && key.SequenceEqual(bufferKey)) return;
            ReleaseBuffer();
            var made = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(made)) PaintScene(g, scene, view);
            }
            catch
            {
                made.Dispose();
                throw;
            }

            buffer = made;
            bufferKey = key;
        }

        private void ReleaseBuffer()
        {
            buffer?.Dispose();
            buffer = null;
            bufferKey = null;
        }

        private void Overlays(Graphics g)
        {
            if (!hovered.IsEmpty && hovered != selected)
            {
                // Hover: each shape in its own colour, 1 DIP wider (row 8). Highlight takes one colour, so one call per colour.
                foreach (IGrouping<Color, Primitive> group in entities.ShapesOf(hovered).GroupBy(OwnColour))
                    renderer.Highlight(g, view, group, group.Key, 2, palette.Background, 1);   // stage 5 item 11: seen at 100 %
            }

            if (!selected.IsEmpty)
                renderer.Highlight(g, view, entities.ShapesOf(selected), palette.Selection, 2, palette.Background, 2);   // #623 Q1: a 2 DIP halo
        }

        private Color OwnColour(Primitive shape)
        {
            switch (shape)
            {
                case Polyline line: return palette.Of(line.Stroke.Role);
                case Arc arc: return palette.Of(arc.Stroke.Role);
                case Polygon area: return palette.Of(area.Stroke.HasValue ? area.Stroke.Value.Role : area.FillRole);
                case Marker marker: return palette.Of(marker.Role);
                case Label label: return palette.Of(label.Role);
                default: return palette.Ink;
            }
        }

        /// <summary>The ring's width and its halo's width on each side, in DIP (WindowRenderer.DrawFocus; #623).</summary>
        public const float FocusRingDip = 2f, FocusHaloDip = 2f;

        private void FocusCue(Graphics g)
        {
            if (!ShowsFocusCue) return;
            // The window's ring (#149 -7800403240): 2 DIP in Oxygen's `ring` (the ink at 70 %) over a 2 DIP halo, the #623 knockout.
            Rectangle around = selected.IsEmpty ? Rectangle.Empty : DeviceBoundsOf(selected);
            float k = Dpi / 96f, ring = FocusRingDip * k, halo = FocusHaloDip * k;
            RectangleF r;
            if (around.IsEmpty)
            {
                // the canvas's edge: the ring lies inside the client area, its halo inside it
                r = new RectangleF(ring / 2f, ring / 2f, ClientSize.Width - ring, ClientSize.Height - ring);
            }
            else
            {
                // round the selection: a halo's width of gap, then the ring, kept inside the client area
                float out_ = halo + ring / 2f;
                r = RectangleF.Inflate(around, out_, out_);
                r = RectangleF.FromLTRB(Math.Max(r.Left, ring / 2f), Math.Max(r.Top, ring / 2f),
                                        Math.Min(r.Right, ClientSize.Width - ring / 2f), Math.Min(r.Bottom, ClientSize.Height - ring / 2f));
            }

            SmoothingMode was = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;
            using (var knockout = new Pen(palette.Background, ring + 2f * halo) { Alignment = PenAlignment.Center })
            using (var pen = new Pen(Color.FromArgb(0xB3, palette.Ink), ring) { Alignment = PenAlignment.Center })
            {
                if (around.IsEmpty)
                {
                    // the halo only inside: the stroke's outer half would fall off the canvas
                    RectangleF inner = RectangleF.Inflate(r, -(ring / 2f + halo / 2f), -(ring / 2f + halo / 2f));
                    using (var inside = new Pen(palette.Background, halo)) g.DrawRectangle(inside, inner.X, inner.Y, inner.Width, inner.Height);
                }
                else
                {
                    g.DrawRectangle(knockout, r.X, r.Y, r.Width, r.Height);
                }

                g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            }

            g.SmoothingMode = was;
        }

        private void Placeholder(Graphics g, Size size) => Message(g, size, FailureText, FailureLink);

        /// <summary>
        /// MOCK (stage 5 round 2, must 2): the fitted view takes the labels in, not only the scene's extents. A label is
        /// sized on the device, so the scale is found in a few rounds: fit, measure every label's box, shrink by what
        /// overflows, centre the whole on the canvas.
        /// </summary>
        private ViewTransform FitWithLabels(Size size)
        {
            ViewTransform fit = ViewTransform.Fit(scene.Extents, size, Dpi, FitMarginDip, scene.VerticalExaggeration);
            float margin = (float)(FitMarginDip * Dpi / 96);
            float availW = size.Width - 2 * margin, availH = size.Height - 2 * margin;
            if (availW <= 1 || availH <= 1) return fit;
            double first = fit.Scale;
            for (int round = 0; round < 4; round++)
            {
                RectangleF all = DrawnBounds(fit, true), shapes = DrawnBounds(fit, false);
                if (all.IsEmpty || shapes.Width <= 0 || shapes.Height <= 0) return fit;
                // the labels stand out of the shapes by a device length that does not scale: the shapes get what is left
                double kw = (availW - (all.Width - shapes.Width)) / shapes.Width, kh = (availH - (all.Height - shapes.Height)) / shapes.Height;
                double scale = Math.Max(LeastFitShare * first, Math.Min(first, fit.Scale * Math.Min(kw, kh)));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, fit.WorldCentre, size, Dpi);
                all = DrawnBounds(fit, true);
                Point2 middle = fit.ToWorld(new PointF(all.Left + all.Width / 2, all.Top + all.Height / 2));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, middle, size, Dpi);
            }

            return fit;
        }

        /// <summary>MOCK: the labels never shrink the shapes under half their extents-only fit; a scene whose labels need more lays them out shorter.</summary>
        public const double LeastFitShare = 0.5;

        // The device box of everything drawn at a view: the extents, and each label's measured box (turned labels by their corners).
        private RectangleF DrawnBounds(ViewTransform at, bool labels)
        {
            PointF a = at.ToDevice(new Point2(scene.Extents.MinX, scene.Extents.MaxY)), b = at.ToDevice(new Point2(scene.Extents.MaxX, scene.Extents.MinY));
            float l = Math.Min(a.X, b.X), t = Math.Min(a.Y, b.Y), r = Math.Max(a.X, b.X), btm = Math.Max(a.Y, b.Y);
            foreach (Layer layer in labels ? scene.Layers : Enumerable.Empty<Layer>())
                foreach (Label label in layer.Primitives.OfType<Label>())
                {
                    double em = at.DeviceLength(label.Size, label.Unit);
                    if (em < SceneRenderer.LeastLabelDip * at.Dpi / 96 || em > SceneRenderer.LargestEm) continue;
                    SizeF box = renderer.Measure(label, em);
                    string column = label.Alignment.ToString();
                    float dx = column.EndsWith("Left", StringComparison.Ordinal) ? 0 : column.EndsWith("Right", StringComparison.Ordinal) ? -box.Width : -box.Width / 2;
                    float dy = column.StartsWith("Top", StringComparison.Ordinal) ? 0 : column.StartsWith("Bottom", StringComparison.Ordinal) ? -box.Height : -box.Height / 2;
                    PointF p = at.ToDevice(label.Anchor);
                    double turn = at.ToDeviceAngle(label.Angle);
                    float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                    foreach (PointF c in new[] { new PointF(dx, dy), new PointF(dx + box.Width, dy), new PointF(dx, dy + box.Height), new PointF(dx + box.Width, dy + box.Height) })
                    {
                        float x = p.X + c.X * cos - c.Y * sin, y = p.Y + c.X * sin + c.Y * cos;
                        l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); btm = Math.Max(btm, y);
                    }
                }

            return RectangleF.FromLTRB(l, t, r, btm);
        }

        // MOCK (stage 5 items 6 and 10): a centred line in ink, Segoe UI 14 DIP (Fluent Body 1), and under it, when given,
        // a link in the selection's colour (brandLink in light, brand500 in dark), underlined. C2 makes the link a real
        // LinkLabel-like target with focus and Enter; the mock only draws it.
        private void Message(Graphics g, Size size, string text, string link)
        {
            g.Clear(palette.Background);
            const TextFormatFlags centred = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            using (var font = new Font("Segoe UI", 14f * Dpi / 96f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var under = new Font("Segoe UI", 14f * Dpi / 96f, FontStyle.Underline, GraphicsUnit.Pixel))
            {
                var area = new Rectangle(8 * Dpi / 96, 0, Math.Max(1, size.Width - 16 * Dpi / 96), size.Height);
                Size first = TextRenderer.MeasureText(g, text, font, area.Size, centred);
                Size second = link == null ? Size.Empty : TextRenderer.MeasureText(g, link, under, area.Size, centred);
                int gap = link == null ? 0 : 8 * Dpi / 96;
                int top = (size.Height - first.Height - gap - second.Height) / 2;
                TextRenderer.DrawText(g, text, font, new Rectangle(area.X, top, area.Width, first.Height), palette.Ink, palette.Background, centred);
                if (link != null)
                    TextRenderer.DrawText(g, link, under, new Rectangle(area.X, top + first.Height + gap, area.Width, second.Height), palette.Of("drawing.link"), palette.Background, centred);
            }
        }
    }
}
