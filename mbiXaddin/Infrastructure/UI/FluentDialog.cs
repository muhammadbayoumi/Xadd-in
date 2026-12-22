/* ========================================================================================================
 * FILE: FluentDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Abstract base for every custom dialog in the add-in. Owns the SHARED window chrome so no dialog
 * re-implements it:
 *   - Borderless, double-buffered, centered, hidden-from-taskbar, fades in on show.
 *   - Rounded window border (color/width via BorderColor/BorderWidth overrides).
 *   - Painted close (X) button (top-right, or top-left in RTL) with hover + hit-testing.
 *   - Drag-to-move by a header region (subclass sets DragRegionBottom).
 *   - Escape / close-button both route through OnCloseRequested (subclass can set a DialogResult).
 *   - A press outside the modal dialog does nothing (#995 part 2b removed the shake, the beep and their
 *     global mouse hook, a defect #814 lists).
 *   - DWM rounded corners + drop shadow (via DialogTheme).
 *
 * Subclasses implement PaintContent(g) for owner-drawn content; the base paints the border underneath and
 * the close button on top. Colors, DPI scaling and geometry all come from DialogTheme.
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public abstract class FluentDialog : Form
    {
        private bool _closeHover;
        private bool _dragging;
        private Point _dragStart;
        private System.Windows.Forms.Timer _fadeTimer;

        protected FluentDialog()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = DialogTheme.Surface;
            Opacity = 0;
            Cursor = Cursors.Default;

            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) OnCloseRequested(); };
            Shown += (s, e) => StartFadeIn();
        }

        // ── Hooks for subclasses ─────────────────────────────────────

        /// <summary>Y below which mouse-down starts a window drag. Default: the whole client area.</summary>
        protected virtual int DragRegionBottom => ClientSize.Height;

        /// <summary>Draw owner-drawn content. The border (below) and close button (above) are the base's job.</summary>
        protected abstract void PaintContent(Graphics g);

        /// <summary>Invoked by Escape and the close (X) button. Override to set a DialogResult before closing.</summary>
        protected virtual void OnCloseRequested() => Close();

        /// <summary>The rounded window border color. Override for an accent border (e.g. severity color).</summary>
        protected virtual Color BorderColor => DialogTheme.WindowBorder;

        /// <summary>The rounded window border width.</summary>
        protected virtual float BorderWidth => 1f;

        /// <summary>The close-button rectangle, kept in sync with the client size (RTL-aware).</summary>
        protected Rectangle CloseButtonRect { get; private set; }

        protected void InvalidateCloseButton() => Invalidate(CloseButtonRect);

        // ── Chrome layout ────────────────────────────────────────────

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            int size = DialogTheme.Scale(28);
            int pad = DialogTheme.Scale(8);
            bool rtl = RightToLeft == RightToLeft.Yes;
            int x = rtl ? pad : (ClientSize.Width - size - pad);
            CloseButtonRect = new Rectangle(x, pad, size, size);
        }

        private void StartFadeIn()
        {
            _fadeTimer = new System.Windows.Forms.Timer { Interval = 14 };
            _fadeTimer.Tick += (s, e) =>
            {
                if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + 0.14);
                else { _fadeTimer.Stop(); _fadeTimer.Dispose(); _fadeTimer = null; }
            };
            _fadeTimer.Start();
        }

        // ── Paint (border → content → close button) ──────────────────

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            DrawBorder(g);
            PaintContent(g);
            DrawSignature(g);
            DrawCloseButton(g);
        }

        /// <summary>
        /// Height every dialog leaves free at the bottom for the signature. Derived classes size
        /// themselves against this so the mark can never sit on top of a control.
        /// </summary>
        protected static int SignatureHeight => DialogTheme.Scale(22);

        /// <summary>
        /// Set false for a dialog where the mark would be noise — a two-line confirmation, say.
        /// </summary>
        protected virtual bool ShowSignature => true;

        /// <summary>
        /// The product signature: the name, small, light, and low-contrast, bottom-right.
        ///
        /// It is deliberately QUIET. The purpose is that a user who meets one of these boxes on top of
        /// a spreadsheet knows instantly which add-in is speaking — Excel hosts many, and an unattributed
        /// dialog reads as the sheet itself misbehaving. Anything louder than that competes with the
        /// message it is supposed to be labelling, so: the muted grey the theme already reserves for
        /// secondary text, and the smallest font in the system.
        ///
        /// BOTTOM-LEFT, opposite the buttons. The action sits bottom-right, which is where the eye goes
        /// to finish with the dialog; putting the mark there makes the two compete for the same corner
        /// and the signature reads as something clickable. On the far left it occupies the one part of
        /// the footer nothing else uses, and the two balance instead of crowding.
        /// </summary>
        private void DrawSignature(Graphics g)
        {
            if (!ShowSignature) return;

            string mark = Core.Identity.Product;
            if (string.IsNullOrWhiteSpace(mark)) return;

            using (var font = DialogTheme.FontLabel())
            using (var brush = new SolidBrush(DialogTheme.TextMuted))
            using (var fmt = new StringFormat
            {
                Alignment = StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap
            })
            {
                int margin = DialogTheme.Scale(16);

                var rect = new RectangleF(
                    margin,
                    ClientSize.Height - SignatureHeight,
                    ClientSize.Width - margin * 2,
                    SignatureHeight);

                g.DrawString(mark, font, brush, rect, fmt);
            }
        }

        /// <summary>
        /// Draws the part of the window's border that a docked child control covers, in that child's own paint: a child
        /// paints over its parent, so a panel docked to an edge hides the border the form draws (#822).
        /// </summary>
        protected void DrawBorderUnder(Control child, Graphics g)
        {
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(-child.Left, -child.Top);
                DrawBorder(g);
            }
            finally
            {
                g.Restore(state);
            }
        }

        private void DrawBorder(Graphics g)
        {
            Color color = BorderColor;
            using (var pen = new Pen(color, BorderWidth))
            using (var path = DialogTheme.RoundRect(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), DialogTheme.Scale(6)))
                g.DrawPath(pen, path);
        }

        private void DrawCloseButton(Graphics g)
        {
            var r = CloseButtonRect;
            if (r.Width <= 0) return;

            if (_closeHover)
            {
                using (var b = new SolidBrush(DialogTheme.CloseHoverBg))
                using (var p = DialogTheme.RoundRect(r, DialogTheme.Scale(4)))
                    g.FillPath(b, p);
            }

            int m = DialogTheme.Scale(10);
            Color line = _closeHover ? Color.White : DialogTheme.CloseGlyph;
            using (var pen = new Pen(line, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, r.X + m, r.Y + m, r.Right - m, r.Bottom - m);
                g.DrawLine(pen, r.Right - m, r.Y + m, r.X + m, r.Bottom - m);
            }
        }

        // ── Mouse (close hover + drag) ───────────────────────────────

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseButtonRect.Contains(e.Location)) { OnCloseRequested(); return; }
            if (e.Y < DragRegionBottom) { _dragging = true; _dragStart = e.Location; }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            bool wasHover = _closeHover;
            _closeHover = CloseButtonRect.Contains(e.Location);
            if (wasHover != _closeHover)
            {
                Cursor = _closeHover ? Cursors.Hand : Cursors.Default;
                InvalidateCloseButton();
            }

            if (_dragging)
                Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        // ── DWM rounded corners ──────────────────────────────────────

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DialogTheme.ApplyRoundedCorners(Handle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _fadeTimer?.Dispose();
            base.Dispose(disposing);
        }
    }
}
