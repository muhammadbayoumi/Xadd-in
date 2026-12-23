using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using Oxygen.Tokens;
using WorldBounds = mbi.platform.drawing.Bounds;

namespace mbi.platform.drawing
{
    /// <summary>
    /// The canvas a module returns as a pane tab's body (#149, C2; design 3.7): owner-drawn, with no chrome and no
    /// padding. It holds one back buffer, keyed by the scene's version, the view, the palette, the DPI and the size, and
    /// paints the scene into it through <see cref="SceneRenderer"/> only when one of those changes; hover, selection and
    /// the focus ring are drawn over the buffer, so moving the pointer never draws the scene again (#799: a full draw
    /// takes about 85 ms at 2,000 shapes). The buffer is released while the canvas is hidden or has no size (design 3.2.5).
    /// <para>
    /// The owner's answers (#149 -7769594435): the wheel zooms by <see cref="ZoomStep"/> about the pointer, a drag pans,
    /// and a scene opens fitted (Q1); in a pane that scrolls, the wheel scrolls the pane and Ctrl+wheel zooms
    /// (<see cref="PlainWheelZooms"/>), and zooming out stops at the fit (#1288, the owner, 2026-12-21); Home fits, + and − zoom about the centre, Ctrl+arrows pan (Q3); the background is
    /// plain (Q4). The arrows move the selection in <see cref="SceneEntities.Order"/>, Enter asks for the selected
    /// entity's row, Escape clears it (stage 2 row 10). Keyboard focus draws the window's ring over a halo (#149
    /// -7800403240). A draw that throws shows a placeholder with a way to the log, reported once per scene version (row 12).
    /// </para>
    /// <para>The window gives the canvas its DPI (<see cref="ApplyDpi"/>), as it gives every part of it; widths and sizes come from it, never from <c>Graphics.DpiX</c> (design 3.3, rule 8).</para>
    /// </summary>
    public partial class DrawingCanvas : Control
    {
        /// <summary>The margin, in DIP, a fit leaves on every side. This session's own value, kept from the mock-up the owner approved (#149 stage 6).</summary>
        public const double FitMarginDip = 16;

        /// <summary>The zoom of one wheel notch, and of one + or − key (Q1, Supabase Studio's schema graph; design-shell.md 8.3).</summary>
        public const double ZoomStep = 1.2;

        /// <summary>How far, in DIP, Ctrl+arrow pans. #149's own value (stage 3).</summary>
        public const double KeyPanDip = 48;

        /// <summary>How near, in DIP, the pointer must be to pick a shape. This session's own value.</summary>
        public const double PickToleranceDip = 4;

        /// <summary>
        /// The most a view zooms in: 20,000 DIP a metre, so 1 mm is drawn 20 DIP (#149 stage 5 item 12; the session's own
        /// value). Past it nothing new is seen, and the scene's single-precision device coordinates lose their place.
        /// </summary>
        public const double MostScaleDipPerMetre = 20000;

        /// <summary>
        /// The same cap for a scene whose world unit is the paper's millimetre, as a sheet's is: 20 DIP a millimetre (#1288;
        /// #1167's note for T6d, from #1266's gate). Set <see cref="MostScaleDipPerUnit"/> to it for such a scene.
        /// </summary>
        public const double MostScaleDipPerMillimetre = MostScaleDipPerMetre / 1000;

        /// <summary>
        /// The least share of the extents-only fit that the labels may shrink the shapes to: a scene whose labels need more
        /// is fitted at this share and lets its labels run past (#149 stage 5 round 2, must 2; the session's own value).
        /// </summary>
        public const double LeastFitShare = 0.5;

        /// <summary>
        /// The focus ring's width, and its halo's width, in DIP: the window's 2 DIP ring over the #623 knockout, the owner's
        /// answer «حلقة النافذة مع هالة (مُوصى به)» (#149 -7800403240).
        /// </summary>
        public const float FocusRingDip = 2f, FocusHaloDip = 2f;

        /// <summary>The hover's widening and its halo, in DIP (stage 2 row 8; stage 5 item 11, seen at 100 %).</summary>
        public const double HoverWidenDip = 2, HoverHaloDip = 1;

        /// <summary>The selection's widening and its halo, in DIP (#623 Q1: a 1.6 DIP bar is drawn 3.6 over 7.6).</summary>
        public const double SelectionWidenDip = 2, SelectionHaloDip = 2;

        /// <summary>The message's size, in DIP: Fluent's Body 1, Segoe UI 14 (stage 5 items 6 and 10).</summary>
        public const float MessageDip = 14f;

        /// <summary>The placeholder's words (#149 stage 2 row 12, as stage 5 item 10 reworded them).</summary>
        public const string FailureText = "Couldn't show this drawing.";

        /// <summary>The way to the details under <see cref="FailureText"/> (stage 5 item 10): the log.</summary>
        public const string FailureLink = "Open the Log Viewer";

        /// <summary>What an empty scene says (stage 5 item 6).</summary>
        public const string EmptyText = "Nothing to draw yet.";

        /// <summary>The default action of an entity's accessible child (design-shell.md 10, "The canvas"): Enter's action.</summary>
        public const string GoToRowAction = "Go to row";

        private Scene scene;
        private SceneEntities entities;
        private ViewTransform view;
        private bool viewIsFit = true;
        private double mostScaleDipPerUnit = MostScaleDipPerMetre;
        // The key state of the wheel message being handled (WM_MOUSEWHEEL's low word), or null outside one.
        private int? wheelKeys;
        private DrawingPalette palette = DrawingPalettes.From(PackRegistry.ClayLight);
        private SceneRenderer renderer;
        private int dpi = 96;
        private EntityRef selected;
        private EntityRef hovered;
        private Bitmap buffer;
        private object[] bufferKey;
        private string failedVersion;
        private string message;
        private string noSceneText;
        private Rectangle linkBounds;
        private Point? pressAt;
        private Point lastDrag;
        private bool dragging;
        private readonly List<Control> watched = new List<Control>();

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

        /// <summary>The selection changed: by the pointer, the keys, a new scene or <see cref="Select(EntityRef)"/>.</summary>
        public event EventHandler<EntityRef> SelectionChanged;

        /// <summary>Enter was pressed on a selected entity: the module goes to its row.</summary>
        public event EventHandler<EntityRef> GoToRow;

        /// <summary>A draw failed. Raised once per scene version, for the log.</summary>
        public event EventHandler<Exception> DrawFailed;

        /// <summary>The placeholder's link was followed, by a click or by Enter: the module opens the log.</summary>
        public event EventHandler OpenLog;

        /// <summary>
        /// The scene drawn, or null for none (the window's loading and empty states wrap the canvas then, or it says
        /// <see cref="NoSceneText"/>). A scene keeps the
        /// selection if it still holds the entity; a fitted view fits the new scene, a zoomed one keeps its place.
        /// </summary>
        public Scene Scene
        {
            get => scene;
            set
            {
                int was = IndexOf(selected);
                scene = value;
                entities = value == null ? null : new SceneEntities(value);
                hovered = default(EntityRef);
                if (viewIsFit || (view != null && value != null && view.VerticalExaggeration != value.VerticalExaggeration))
                {
                    viewIsFit = true;
                    view = null;
                }

                if (!selected.IsEmpty && (entities == null || entities.ShapesOf(selected).Count == 0))
                    SetSelected(default(EntityRef), was);
                NotifyAccessible(AccessibleEvents.Reorder, -1);
                Invalidate();
            }
        }

        /// <summary>
        /// What the canvas says while it has no scene (<see cref="Scene"/> null): why there is no drawing, in the module's words.
        /// Null or blank, the default, leaves it blank, for a window whose own loading or empty state stands over it (#1748).
        /// </summary>
        public string NoSceneText
        {
            get => noSceneText;
            set
            {
                string words = string.IsNullOrWhiteSpace(value) ? null : value;
                if (words == noSceneText) return;
                noSceneText = words;
                if (scene != null) return;
                NotifyAccessible(AccessibleEvents.DescriptionChange, -1);
                Invalidate();
            }
        }

        /// <summary>The palette the scene is drawn in: <see cref="DrawingPalettes.From"/> of the window's pack, or <see cref="DrawingPalettes.Contrast"/>.</summary>
        /// <exception cref="ArgumentNullException">The value is null.</exception>
        public DrawingPalette Palette
        {
            get => palette;
            set
            {
                if (value == null) throw new ArgumentNullException(nameof(value));
                if (value == palette) return;
                palette = value;
                SceneRenderer old = renderer;
                renderer = new SceneRenderer(palette);
                old.Dispose();
                Invalidate();
            }
        }

        /// <summary>
        /// The most a view zooms in, in DIP per world unit: <see cref="MostScaleDipPerMetre"/> by default, for a scene in
        /// metres; <see cref="MostScaleDipPerMillimetre"/> for a sheet, whose world unit is the millimetre (#1288). A view
        /// zoomed past a new cap is brought back to it, about its centre; a fitted view fits again.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number over 0.</exception>
        public double MostScaleDipPerUnit
        {
            get => mostScaleDipPerUnit;
            set
            {
                if (!(value > 0) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "The cap is a finite number of DIP over 0.");
                mostScaleDipPerUnit = value;
                if (viewIsFit) view = null;
                else if (view != null && view.Scale > MostScale()) view = new ViewTransform(MostScale(), view.VerticalExaggeration, view.WorldCentre, view.Device, view.Dpi);
                Invalidate();
            }
        }

        /// <summary>
        /// Whether the wheel zooms without Ctrl: true, the default, on a page with one drawing (#149 Q1); false in a pane that
        /// scrolls, where the plain wheel is left to the pane and Ctrl+wheel zooms (the owner, 2026-12-21, #1288 Q1).
        /// Ctrl+wheel zooms either way.
        /// </summary>
        public bool PlainWheelZooms { get; set; } = true;

        /// <summary>The view now shown; null until a scene has been painted.</summary>
        public ViewTransform View => view;

        /// <summary>The selected entity; empty for none.</summary>
        public EntityRef Selected => selected;

        /// <summary>The entity under the pointer; empty for none.</summary>
        public EntityRef Hovered => hovered;

        /// <summary>The DPI the canvas draws at, as the window gave it.</summary>
        public int Dpi => dpi;

        /// <summary>The words the canvas shows in place of a drawing (<see cref="NoSceneText"/>, <see cref="EmptyText"/> or <see cref="FailureText"/>), or null.</summary>
        public string Message => message;

        /// <summary>Whether the message carries the link to the log.</summary>
        public bool ShowsLink => !linkBounds.IsEmpty;

        /// <summary>The back buffer itself, for a test that the same bitmap is painted again; null when none is held.</summary>
        protected Bitmap BackBuffer => buffer;

        /// <summary>Whether the back buffer is held: after a drawing is shown, until it is hidden, sized to nothing or fails.</summary>
        public bool HasBuffer => buffer != null;

        /// <summary>Where the link to the log is drawn; empty when none is.</summary>
        public Rectangle LinkBounds => linkBounds;

        /// <summary>
        /// Takes the window's DPI; the same part of the scene stays shown, at the new scale. A DPI of zero or less is taken
        /// as 96, as <c>WidthRoot.ApplyDpi</c> takes it.
        /// </summary>
        public void ApplyDpi(int newDpi)
        {
            newDpi = newDpi <= 0 ? 96 : newDpi;
            if (newDpi == dpi) return;
            if (view != null && !viewIsFit)
            {
                double k = (double)newDpi / dpi;
                view = new ViewTransform(view.Scale * k, view.VerticalExaggeration, view.WorldCentre, ClientSize, newDpi);
            }
            else
            {
                view = null;
            }

            dpi = newDpi;
            Invalidate();
        }

        /// <summary>Selects an entity (the table's selection crossing in), or clears with an empty one or one the scene lacks.</summary>
        public void Select(EntityRef entity)
        {
            SetSelected(entities != null && !entity.IsEmpty && entities.ShapesOf(entity).Count > 0 ? entity : default(EntityRef));
        }

        /// <summary>Fits the scene, its labels included, into the canvas: the pane's Fit button and Home (Q3).</summary>
        public void FitToExtents()
        {
            viewIsFit = true;
            view = null;
            Invalidate();
        }

        /// <summary>An entity's bounds on the device, its strokes included, within the canvas; empty when it is not shown.</summary>
        public Rectangle DeviceBoundsOf(EntityRef entity)
        {
            ViewTransform at = CurrentView();
            if (entities == null || at == null || entity.IsEmpty) return Rectangle.Empty;
            WorldBounds all = WorldBounds.Empty;
            foreach (Primitive shape in entities.ShapesOf(entity)) all = all.Union(Culling.Grown(shape, at));
            if (all.IsEmpty) return Rectangle.Empty;
            PointF a = at.ToDevice(new Point2(all.MinX, all.MaxY)), b = at.ToDevice(new Point2(all.MaxX, all.MinY));
            RectangleF r = RectangleF.FromLTRB(Clamp(Math.Min(a.X, b.X)), Clamp(Math.Min(a.Y, b.Y)), Clamp(Math.Max(a.X, b.X)), Clamp(Math.Max(a.Y, b.Y)));
            return Rectangle.Intersect(Rectangle.Round(r), ClientRectangle);
        }

        /// <summary>
        /// Whether the focus ring is drawn: whenever the canvas has keyboard focus. It is not gated by
        /// <see cref="Control.ShowFocusCues"/>: the owner chose the window's ring, shown on focus (#149 -7800403240).
        /// </summary>
        protected virtual bool ShowsFocusCue => HasKeyboardFocus;

        /// <summary>Whether the canvas has keyboard focus: the focus ring, and the accessible child that reports focus.</summary>
        protected virtual bool HasKeyboardFocus => Focused;

        /// <summary>
        /// Names an entity for assistive technology, as the module words it ("Pile P-01, 900 mm"); null, or a name that is
        /// null or blank, falls back to the entity's kind and key.
        /// </summary>
        public Func<EntityRef, string> EntityNames { get; set; }

        /// <summary>Paints the scene through the renderer into the back buffer. A seam: a test makes it fail or counts it.</summary>
        protected virtual void PaintScene(Graphics graphics, Scene drawn, ViewTransform through)
        {
            renderer.Draw(graphics, drawn, through);
        }

        /// <summary>
        /// The device box of everything a view draws: the scene's extents, and each label's measured box, a turned label by
        /// its corners. A label too small or too large to be drawn (<see cref="SceneRenderer.LabelDrawn"/>) is left out.
        /// </summary>
        protected RectangleF DrawnBounds(ViewTransform at) => DrawnExtent(at, true);

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Size size = ClientSize;
            message = null;
            linkBounds = Rectangle.Empty;
            Shown shown = What();
            if ((shown == Shown.Nothing && noSceneText == null) || size.Width <= 0 || size.Height <= 0)
            {
                g.Clear(palette.Background);
                FocusRing(g, size);
                return;
            }

            if (shown == Shown.Nothing || shown == Shown.Empty)
            {
                Say(g, size, shown == Shown.Nothing ? noSceneText : EmptyText, null);
                FocusRing(g, size);
                return;
            }

            ViewTransform at = CurrentView();
            if (shown == Shown.Drawing)
            {
                try
                {
                    Buffer(size, at);
                    g.DrawImageUnscaled(buffer, 0, 0);
                    Overlays(g, at);
                    FocusRing(g, size);
                    return;
                }
                catch (Exception ex) when (!(ex is OutOfMemoryException))
                {
                    failedVersion = scene.Version;
                    ReleaseBuffer();
                    NotifyAccessible(AccessibleEvents.Reorder, -1);   // the entities give way to the link to the log
                    NotifyAccessible(AccessibleEvents.DescriptionChange, -1);
                    DrawFailed?.Invoke(this, ex);
                }
            }

            Say(g, size, FailureText, FailureLink);
            FocusRing(g, size);
        }

        /// <inheritdoc />
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (view != null) view = viewIsFit ? null : view.WithDevice(ClientSize, dpi);
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) ReleaseBuffer();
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
            WatchAncestors();
        }

        /// <inheritdoc />
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                case Keys.Home:
                case Keys.Enter:
                case Keys.Escape:
                case Keys.Oemplus:
                case Keys.Add:
                case Keys.OemMinus:
                case Keys.Subtract:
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
            if (What() == Shown.Failed)
            {
                // the placeholder: Enter follows its link; nothing is drawn to move about in
                if (e.KeyCode != Keys.Enter) return;
                OpenLog?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }

            ViewTransform at = Showing();
            if (at == null) return;
            float pan = (float)(KeyPanDip * dpi / 96);
            var centre = new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f);
            switch (e.KeyCode)
            {
                case Keys.Home: FitToExtents(); break;
                case Keys.Oemplus:
                case Keys.Add: Zoom(at, centre, ZoomStep); break;
                case Keys.OemMinus:
                case Keys.Subtract: Zoom(at, centre, 1 / ZoomStep); break;
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                    if (e.Control)
                    {
                        // Ctrl+Right shows what lies right: the drawing moves left under the view.
                        float dx = e.KeyCode == Keys.Left ? pan : e.KeyCode == Keys.Right ? -pan : 0;
                        float dy = e.KeyCode == Keys.Up ? pan : e.KeyCode == Keys.Down ? -pan : 0;
                        Pan(at, new SizeF(dx, dy));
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

        /// <summary>
        /// The wheel zooms a drawing about the pointer (with Ctrl held, or always where <see cref="PlainWheelZooms"/>), and
        /// is marked handled even at the cap or the fit, so Windows does not hand it on to a parent that scrolls as well
        /// (#1288: one notch zoomed the canvas and scrolled RebarX's Drawing tab 120 px). Over a message, with nothing to
        /// draw, or a plain wheel that does not zoom, it is left to the parent.
        /// </summary>
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ViewTransform at = Showing();
            if (at == null || !(PlainWheelZooms || WheelWithCtrl())) return;
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
            if (e.Delta == 0) return;
            Zoom(at, e.Location, Math.Pow(ZoomStep, e.Delta / (double)SystemInformation.MouseWheelScrollDelta));
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            if (m.Msg != WmMouseWheel)
            {
                base.WndProc(ref m);
                return;
            }

            // Ctrl as the message carries it, held when the wheel turned; MouseEventArgs does not carry the keys.
            wheelKeys = (int)((long)m.WParam & 0xFFFF);
            try
            {
                base.WndProc(ref m);
            }
            finally
            {
                wheelKeys = null;
            }
        }

        /// <inheritdoc />
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CanFocus) Focus();
            pressAt = e.Location;
            lastDrag = e.Location;
            dragging = false;
        }

        /// <inheritdoc />
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!linkBounds.IsEmpty)
            {
                Cursor = linkBounds.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
                return;
            }

            ViewTransform at = Showing();
            if (at == null) return;
            if (pressAt.HasValue && (e.Button & MouseButtons.Left) != 0)
            {
                Size drag = SystemInformation.DragSize;
                if (!dragging && (Math.Abs(e.X - pressAt.Value.X) > drag.Width / 2 || Math.Abs(e.Y - pressAt.Value.Y) > drag.Height / 2))
                    dragging = true;
                if (dragging)
                {
                    Pan(at, new SizeF(e.X - lastDrag.X, e.Y - lastDrag.Y));
                    lastDrag = e.Location;
                }

                return;
            }

            EntityRef under = PickAt(at, e.Location);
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
            bool clicked = !dragging;
            pressAt = null;
            dragging = false;
            if (!clicked) return;
            if (!linkBounds.IsEmpty)
            {
                if (linkBounds.Contains(e.Location)) OpenLog?.Invoke(this, EventArgs.Empty);
                return;
            }

            ViewTransform at = Showing();
            if (at != null) SetSelected(PickAt(at, e.Location));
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
                Unwatch();
                ReleaseBuffer();
                renderer.Dispose();
            }

            base.Dispose(disposing);
        }

        private const int WmMouseWheel = 0x020A, MkControl = 0x0008;

        // Whether Ctrl is held with the wheel: the message's key state, or the keyboard's when OnMouseWheel is called outside one.
        private bool WheelWithCtrl() => wheelKeys.HasValue ? (wheelKeys.Value & MkControl) != 0 : (ModifierKeys & Keys.Control) != 0;

        // Keeps a device coordinate within a million pixels, far past any screen and well inside GDI+'s range (the
        // session's own value), before it is rounded into a Rectangle.
        private static float Clamp(float v) => Math.Max(-1e6f, Math.Min(1e6f, v));

        // The view a scene is shown through, fitted when there is none yet; null with no scene, no size, or nothing drawn.
        private ViewTransform CurrentView()
        {
            if (scene == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return null;
            if (view == null) view = FitWithLabels(ClientSize);
            return view;
        }

        // What the canvas shows: the one place that decides it, for the paint, the keys, the pointer and the accessible object.
        private enum Shown { Nothing, Empty, Failed, Drawing }

        private Shown What()
        {
            if (scene == null) return Shown.Nothing;
            if (scene.Layers.All(l => l.Primitives.Count == 0)) return Shown.Empty;
            return failedVersion == scene.Version ? Shown.Failed : Shown.Drawing;
        }

        // The view, when a drawing (not a message) is shown.
        private ViewTransform Showing() => What() == Shown.Drawing ? CurrentView() : null;

        private EntityRef PickAt(ViewTransform at, Point point)
        {
            Primitive hit = HitTesting.Pick(scene, at, at.ToWorld(point), PickToleranceDip * dpi / 96, renderer.Measure);
            return hit == null ? default(EntityRef) : hit.Entity;
        }

        private void Zoom(ViewTransform at, PointF about, double factor)
        {
            double most = MostScale();
            // Zooming in stops at the cap and never turns into zooming out.
            if (factor > 1 && at.Scale * factor > most) factor = Math.Max(1, most / at.Scale);
            if (factor < 1)
            {
                // Zooming out stops at the fit, and shows the fit itself, centred (the owner, 2026-12-21, #1288 Q2).
                if (viewIsFit) return;
                ViewTransform fit = FitWithLabels(ClientSize);
                // within a billionth of it: parts of a notch (a smooth wheel, a touchpad's pinch) come back with rounding
                if (at.Scale * factor <= fit.Scale * (1 + 1e-9))
                {
                    FitToExtents();
                    return;
                }
            }

            if (factor == 1) return;
            view = at.ZoomAt(about, factor);
            viewIsFit = false;
            Invalidate();
        }

        // The cap in device pixels per world unit, at the canvas's DPI.
        private double MostScale() => mostScaleDipPerUnit * dpi / 96.0;

        private void Pan(ViewTransform at, SizeF by)
        {
            view = at.PanBy(by);
            viewIsFit = false;
            Invalidate();
        }

        private void SetSelected(EntityRef entity) => SetSelected(entity, IndexOf(selected));

        // was: the old selection's place in the scene it was chosen in, for the announcement.
        private void SetSelected(EntityRef entity, int was)
        {
            if (entity == selected) return;
            selected = entity;
            Invalidate();
            AnnounceSelection(was);
            SelectionChanged?.Invoke(this, entity);
        }

        // The one back buffer: kept while its key holds, painted again when any part of it changes.
        private void Buffer(Size size, ViewTransform at)
        {
            object[] key = { scene, scene.Version, at, palette, dpi, size };
            if (buffer != null && bufferKey != null && key.SequenceEqual(bufferKey)) return;
            // A buffer of the same size is painted again in place: a drag or a wheel notch never frees and allocates a
            // window-sized bitmap per frame (the #819 gate, performance SHOULD-1). The renderer clears it first.
            if (buffer == null || buffer.Size != size)
            {
                ReleaseBuffer();
                buffer = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            }

            bufferKey = null;
            using (Graphics g = Graphics.FromImage(buffer)) PaintScene(g, scene, at);
            bufferKey = key;
        }

        // A parent hidden (the window, the pane's TabPage) tells only the children whose own Visible is still true, and the
        // canvas's is already false then: so it watches every ancestor itself, and follows them when one moves (#850).
        private void WatchAncestors()
        {
            Unwatch();
            for (Control above = Parent; above != null; above = above.Parent)
            {
                above.VisibleChanged += AncestorVisibleChanged;
                above.ParentChanged += AncestorParentChanged;
                watched.Add(above);
            }
        }

        private void Unwatch()
        {
            foreach (Control above in watched)
            {
                above.VisibleChanged -= AncestorVisibleChanged;
                above.ParentChanged -= AncestorParentChanged;
            }

            watched.Clear();
        }

        private void AncestorVisibleChanged(object sender, EventArgs e)
        {
            if (!Visible) ReleaseBuffer();
        }

        private void AncestorParentChanged(object sender, EventArgs e) => WatchAncestors();

        /// <summary>How many ancestors the canvas watches, each once: its parent and every control above it (#850).</summary>
        internal int WatchedAncestors => watched.Count;

        private void ReleaseBuffer()
        {
            buffer?.Dispose();
            buffer = null;
            bufferKey = null;
        }

        // Hover, then the selection over it, through SceneRenderer.Highlight(Graphics, ViewTransform, IEnumerable{Primitive}, Color, double, Color, double).
        private void Overlays(Graphics g, ViewTransform at)
        {
            if (!hovered.IsEmpty && hovered != selected)
            {
                // Each shape in its own colour, wider, over a 1 DIP halo (row 8). Highlight takes one colour, so one call per colour.
                foreach (IGrouping<Color, Primitive> group in entities.ShapesOf(hovered).GroupBy(OwnColour))
                    renderer.Highlight(g, at, group, group.Key, HoverWidenDip, palette.Background, HoverHaloDip);
            }

            if (!selected.IsEmpty)
                renderer.Highlight(g, at, entities.ShapesOf(selected), palette.Selection, SelectionWidenDip, palette.Background, SelectionHaloDip);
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

        // The window's ring (#149 -7800403240): FocusRingDip in the palette's ring, with a FocusHaloDip halo in the paper's
        // colour between it and what it surrounds; round the selection when it is shown, else inside the canvas's edge.
        // Filled as whole device pixels, so it keeps its full contrast.
        private void FocusRing(Graphics g, Size size)
        {
            if (!ShowsFocusCue || size.Width <= 0 || size.Height <= 0) return;
            int ring = Math.Max(1, (int)Math.Round(FocusRingDip * dpi / 96f));
            int halo = Math.Max(1, (int)Math.Round(FocusHaloDip * dpi / 96f));
            Rectangle around = message == null && !selected.IsEmpty ? DeviceBoundsOf(selected) : Rectangle.Empty;
            Rectangle outer, inner;
            if (around.IsEmpty)
            {
                outer = new Rectangle(Point.Empty, size);
                inner = Rectangle.Inflate(outer, -ring, -ring);
                using (var paper = new SolidBrush(palette.Background))
                    Frame(g, paper, inner, Rectangle.Inflate(inner, -halo, -halo));
            }
            else
            {
                Rectangle haloOuter = Rectangle.Inflate(around, halo, halo);
                using (var paper = new SolidBrush(palette.Background))
                    Frame(g, paper, haloOuter, around);
                outer = Rectangle.Inflate(haloOuter, ring, ring);
                inner = haloOuter;
            }

            using (var brush = new SolidBrush(palette.Ring))
                Frame(g, brush, outer, inner);
        }

        // Fills the band between two rectangles, clipped to the canvas.
        private void Frame(Graphics g, Brush brush, Rectangle outer, Rectangle inner)
        {
            Rectangle client = new Rectangle(Point.Empty, ClientSize);
            foreach (Rectangle band in new[]
            {
                Rectangle.FromLTRB(outer.Left, outer.Top, outer.Right, inner.Top),
                Rectangle.FromLTRB(outer.Left, inner.Bottom, outer.Right, outer.Bottom),
                Rectangle.FromLTRB(outer.Left, inner.Top, inner.Left, inner.Bottom),
                Rectangle.FromLTRB(inner.Right, inner.Top, outer.Right, inner.Bottom),
            })
            {
                Rectangle shown = Rectangle.Intersect(band, client);
                if (shown.Width > 0 && shown.Height > 0) g.FillRectangle(brush, shown);
            }
        }

        // The fitted view takes the labels in, not only the extents (stage 5 round 2, must 2). A label is sized on the
        // device, so the scale is found in a few rounds: fit, measure every label's box, shrink by what overflows, never
        // under LeastFitShare of the first fit, and centre the whole on the canvas.
        private ViewTransform FitWithLabels(Size size)
        {
            ViewTransform fit = ViewTransform.Fit(scene.Extents, size, dpi, FitMarginDip, scene.VerticalExaggeration);
            double most = MostScale();
            if (fit.Scale > most)   // a scene smaller than the cap shows is fitted at the cap, centred
                fit = new ViewTransform(most, fit.VerticalExaggeration, fit.WorldCentre, size, dpi);
            float margin = (float)(FitMarginDip * dpi / 96);
            float availW = size.Width - 2 * margin, availH = size.Height - 2 * margin;
            if (availW <= 1 || availH <= 1 || scene.Extents.IsEmpty) return fit;
            double first = fit.Scale;
            // Four rounds: the session's own value, kept from the mock-up the owner approved at stage 6.
            for (int round = 0; round < 4; round++)
            {
                RectangleF all = DrawnExtent(fit, true), shapes = DrawnExtent(fit, false);
                if (all.IsEmpty) return fit;
                // the labels stand out of the shapes by a device length that does not scale: the shapes get what is left
                double kw = shapes.Width > 0 ? (availW - (all.Width - shapes.Width)) / shapes.Width : double.PositiveInfinity;
                double kh = shapes.Height > 0 ? (availH - (all.Height - shapes.Height)) / shapes.Height : double.PositiveInfinity;
                double k = Math.Min(kw, kh);
                double scale = double.IsInfinity(k) ? fit.Scale : Math.Max(LeastFitShare * first, Math.Min(first, fit.Scale * k));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, fit.WorldCentre, size, dpi);
                all = DrawnExtent(fit, true);
                Point2 middle = fit.ToWorld(new PointF(all.Left + all.Width / 2, all.Top + all.Height / 2));
                fit = new ViewTransform(scale, fit.VerticalExaggeration, middle, size, dpi);
            }

            return fit;
        }

        private RectangleF DrawnExtent(ViewTransform at, bool labels)
        {
            if (scene.Extents.IsEmpty) return RectangleF.Empty;
            PointF a = at.ToDevice(new Point2(scene.Extents.MinX, scene.Extents.MaxY)), b = at.ToDevice(new Point2(scene.Extents.MaxX, scene.Extents.MinY));
            float l = Math.Min(a.X, b.X), t = Math.Min(a.Y, b.Y), r = Math.Max(a.X, b.X), btm = Math.Max(a.Y, b.Y);
            if (labels)
            {
                foreach (Label label in scene.Layers.SelectMany(layer => layer.Primitives).OfType<Label>())
                {
                    double em = at.DeviceLength(label.Size, label.Unit);
                    if (!SceneRenderer.LabelDrawn(em, at.Dpi)) continue;
                    SizeF box = renderer.Measure(label, em);
                    (double across, double down) = Label.BoxOffset(label.Alignment);
                    float dx = (float)(across * box.Width), dy = (float)(down * box.Height);
                    PointF p = at.ToDevice(label.Anchor);
                    double turn = at.ToDeviceAngle(label.Angle);
                    float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                    foreach (PointF c in new[] { new PointF(dx, dy), new PointF(dx + box.Width, dy), new PointF(dx, dy + box.Height), new PointF(dx + box.Width, dy + box.Height) })
                    {
                        float x = p.X + c.X * cos - c.Y * sin, y = p.Y + c.X * sin + c.Y * cos;
                        l = Math.Min(l, x);
                        r = Math.Max(r, x);
                        t = Math.Min(t, y);
                        btm = Math.Max(btm, y);
                    }
                }
            }

            return RectangleF.FromLTRB(l, t, r, btm);
        }

        // A centred line in ink and, under it when given, a link in the brand's link colour, underlined (stage 5 items 6
        // and 10). Set in Segoe UI at MessageDip with grayscale anti-aliasing, never ClearType, whose coloured fringes
        // tint the paper (critique C4).
        private void Say(Graphics g, Size size, string text, string link)
        {
            message = text;
            g.Clear(palette.Background);
            TextRenderingHint was = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            try
            {
                float px = MessageDip * dpi / 96f;
                // 8 DIP at the sides and between the lines: the session's own value, kept from the mock-up the owner approved.
                int side = 8 * dpi / 96, gap = link == null ? 0 : 8 * dpi / 96;
                float width = Math.Max(1, size.Width - 2 * side);
                using (var font = new Font(SceneRenderer.LabelTypeface, px, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var under = new Font(SceneRenderer.LabelTypeface, px, FontStyle.Underline, GraphicsUnit.Pixel))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near })
                using (var ink = new SolidBrush(palette.Ink))
                using (var linkInk = new SolidBrush(palette.Of(DrawingPalettes.Link)))
                {
                    SizeF first = g.MeasureString(text, font, (int)width, format);
                    SizeF second = link == null ? SizeF.Empty : g.MeasureString(link, under, (int)width, format);
                    float top = (size.Height - first.Height - gap - second.Height) / 2;
                    g.DrawString(text, font, ink, new RectangleF(side, top, width, first.Height), format);
                    if (link == null) return;
                    float linkTop = top + first.Height + gap;
                    g.DrawString(link, under, linkInk, new RectangleF(side, linkTop, width, second.Height), format);
                    linkBounds = Rectangle.Round(new RectangleF(side + (width - second.Width) / 2, linkTop, second.Width, second.Height));
                }
            }
            finally
            {
                g.TextRenderingHint = was;
            }
        }
    }
}
