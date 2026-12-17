using System;
using System.Collections.Generic;
using System.Drawing;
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
        public const string FailureText = "This drawing couldn't be drawn. The log has the details.";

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

        /// <summary>Whether the focus cue is drawn: the canvas has focus and Windows shows focus cues (native, row 9).</summary>
        protected virtual bool ShowsFocusCue => Focused && ShowFocusCues;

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

            if (view == null)
                view = ViewTransform.Fit(scene.Extents, size, Dpi, FitMarginDip, scene.VerticalExaggeration);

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
                    renderer.Highlight(g, view, group, group.Key, 1);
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

        private void FocusCue(Graphics g)
        {
            if (!ShowsFocusCue) return;
            Rectangle around = selected.IsEmpty ? Rectangle.Empty : DeviceBoundsOf(selected);
            around = around.IsEmpty ? new Rectangle(0, 0, ClientSize.Width, ClientSize.Height) : Rectangle.Inflate(around, 2, 2);
            ControlPaint.DrawFocusRectangle(g, Rectangle.Intersect(around, ClientRectangle), palette.Ink, palette.Background);
        }

        private void Placeholder(Graphics g, Size size)
        {
            g.Clear(palette.Background);
            using (var font = new Font("Segoe UI", 9f * Dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                TextRenderer.DrawText(g, FailureText, font, new Rectangle(Point.Empty, size), palette.Ink, palette.Background,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
        }
    }
}
