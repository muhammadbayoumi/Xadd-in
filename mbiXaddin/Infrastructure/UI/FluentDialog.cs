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
 *   - "Buzz" alert (shake + beep + red border flash) when the user clicks OUTSIDE the modal dialog —
 *     detected with a low-level mouse hook (fires even when the click lands on the disabled owner window
 *     behind the modal, which WM_NCACTIVATE alone does not catch) PLUS WM_NCACTIVATE for Alt-Tab.
 *   - DWM rounded corners + drop shadow (via DialogTheme).
 *
 * Subclasses implement PaintContent(g) for owner-drawn content; the base paints the border underneath and
 * the close button on top. Colors, DPI scaling and geometry all come from DialogTheme.
 * ======================================================================================================== */

using mbiXaddin.Core.UI;   // BuzzPolicy — the buzz decision, kept where a test can reach it
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public abstract class FluentDialog : Form
    {
        private bool _closeHover;
        private bool _dragging;
        private bool _isBuzzing;
        private Point _dragStart;
        private System.Windows.Forms.Timer _fadeTimer;
        private Color? _borderOverride; // set during the buzz flash

        // The buzz animation, held so every teardown path can stop it — see StopBuzz.
        private System.Windows.Forms.Timer _buzzTimer;

        // Set the moment the dialog starts closing. This is the signal the buzz was missing: a closing
        // window loses activation exactly as it does when Excel takes focus, and only the form itself
        // knows which of the two is happening. FormClosing always precedes the deactivation.
        private bool _isClosing;

        // Low-level mouse hook — catches clicks outside the modal dialog (incl. the disabled owner).
        private IntPtr _mouseHook = IntPtr.Zero;
        private NativeMethods.LowLevelMouseProc _mouseProc;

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

        /// <summary>Whether clicking outside the modal dialog shakes/beeps it. Default: on.</summary>
        protected virtual bool EnableBuzz => true;

        /// <summary>
        /// Temporarily suppress the buzz — set while the dialog opens its OWN popup (e.g. a dropdown) that
        /// lives outside the dialog bounds, so clicking that popup isn't mistaken for an outside click.
        /// </summary>
        protected bool SuppressBuzz { get; set; }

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
            Color color = _borderOverride ?? BorderColor;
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

        // ── Buzz (clicked outside the modal dialog) ──────────────────

        /// <summary>Shake + beep + flash the border red — signals the dialog is modal and must be answered.</summary>
        public void TriggerBuzz()
        {
            // The condition lives in Core.UI.BuzzPolicy, where a test can reach it. It used to be inline
            // here and missed the `closing` case: WM_NCACTIVATE(FALSE) fires on EVERY loss of activation,
            // and closing the dialog is one — so every dialog beeped on the way out, after the user had
            // already answered it.
            if (!BuzzPolicy.ShouldBuzz(
                    enabled: EnableBuzz,
                    suppressed: SuppressBuzz,
                    alreadyBuzzing: _isBuzzing,
                    closing: _isClosing,
                    disposed: IsDisposed || Disposing,
                    visible: Visible))
                return;

            // StopBuzz FIRST, and only then raise the flag. StopBuzz clears _isBuzzing — that is the whole
            // point of it, since an interrupted buzz used to leave the flag set and silence the dialog for
            // good. So calling it AFTER setting the flag cleared the very guard just raised: a second
            // TriggerBuzz arriving mid-animation would read alreadyBuzzing as false, beep again, and
            // replace the running timer. Caught in review before merge; the ordering is the fix.
            StopBuzz();
            _isBuzzing = true;

            try { SystemSounds.Beep.Play(); } catch { /* non-critical */ }

            int originalLeft = Left;
            int step = 0;

            // A FIELD, not a local. As a local nothing outside this method could reach it, so the only way
            // it ever stopped was by completing all eight ticks — 240 ms. A dialog that closed inside that
            // window left the timer ticking against a form its caller had just disposed, throwing
            // ObjectDisposedException inside a timer tick on the UI thread, forever, with no cleanup path.
            _buzzTimer = new System.Windows.Forms.Timer { Interval = 30 };
            _buzzTimer.Tick += (s, e) =>
            {
                // The form can go away under a running tick: Stop/Dispose from the owner is asynchronous
                // with respect to ticks already queued on the message pump.
                if (IsDisposed || Disposing || _isClosing || !Visible) { StopBuzz(); return; }

                step++;
                Left = originalLeft + (step > 6 ? 0 : step % 2 == 0 ? 8 : -8);
                _borderOverride = step % 2 == 0 ? Color.FromArgb(230, 40, 40) : (Color?)null;
                InvalidateBorderStrips();

                if (step >= 8)
                {
                    StopBuzz();
                    Left = originalLeft;
                    _borderOverride = null;
                    InvalidateBorderStrips();
                }
            };
            _buzzTimer.Start();
        }

        /// <summary>
        /// Stops and releases the buzz timer, and clears the in-progress flag. Safe to call when no buzz is
        /// running, from inside a tick, and during teardown — every path that can end a buzz goes through
        /// here, which is the whole point. Clearing <c>_isBuzzing</c> matters on its own: an interrupted
        /// buzz used to leave it set, and no later buzz could ever fire on that dialog again.
        /// </summary>
        private void StopBuzz()
        {
            var timer = _buzzTimer;
            _buzzTimer = null;
            _isBuzzing = false;

            if (timer == null) return;
            try { timer.Stop(); timer.Dispose(); }
            catch { /* teardown race — the timer is unreachable now either way */ }
        }

        // Redraws ONLY the outer border strips — not the full form content. The children under a strip are
        // invalidated too: a docked child that draws its part of the border (DrawBorderUnder) must recolour with it.
        internal void InvalidateBorderStrips()
        {
            const int bw = 3;
            Invalidate(new Rectangle(0, 0, ClientSize.Width, bw), true);
            Invalidate(new Rectangle(0, ClientSize.Height - bw, ClientSize.Width, bw), true);
            Invalidate(new Rectangle(0, 0, bw, ClientSize.Height), true);
            Invalidate(new Rectangle(ClientSize.Width - bw, 0, bw, ClientSize.Height), true);
        }

        // ── Outside-click detection ──────────────────────────────────

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            InstallMouseHook();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // BEFORE base: a handler could show another dialog, and the buzz must already be off by then.
            _isClosing = true;
            StopBuzz();

            base.OnFormClosing(e);

            // AND A CLOSE CAN BE REFUSED. e.Cancel is set by a FormClosing handler that wants the dialog
            // to stay — and the first draft of this latched _isClosing and never looked again, so a
            // dialog whose close was refused could never buzz for the rest of its life: it would sit
            // there, still modal, silently ignoring every click outside it. Raised in review.
            if (e.Cancel) _isClosing = false;
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            RemoveMouseHook();
            StopBuzz();
            base.OnFormClosed(e);
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero || !EnableBuzz) return;
            try
            {
                _mouseProc = MouseHookCallback; // keep the delegate alive (prevents GC of the thunk)
                using (var proc = Process.GetCurrentProcess())
                using (var mod = proc.MainModule)
                    _mouseHook = NativeMethods.SetWindowsHookEx(
                        NativeMethods.WH_MOUSE_LL, _mouseProc, NativeMethods.GetModuleHandle(mod.ModuleName), 0);
            }
            catch { _mouseHook = IntPtr.Zero; /* non-critical — WM_NCACTIVATE still covers Alt-Tab */ }
        }

        private void RemoveMouseHook()
        {
            if (_mouseHook == IntPtr.Zero) return;
            // Releasing a Win32 hook while the dialog closes. The handle is cleared either way on the
            // next line, so a failure here changes nothing that can still be acted on — and Windows
            // reclaims the hook with the process. A logger call inside a teardown path is a risk this
            // does not need to take.
            try { NativeMethods.UnhookWindowsHookEx(_mouseHook); } catch { /* see above */ }
            _mouseHook = IntPtr.Zero;
            _mouseProc = null;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = (int)wParam;
                    if (msg == NativeMethods.WM_LBUTTONDOWN || msg == NativeMethods.WM_RBUTTONDOWN || msg == NativeMethods.WM_NCLBUTTONDOWN)
                    {
                        var data = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                        var pt = new Point(data.pt.x, data.pt.y);
                        if (Visible && !IsDisposed && !Bounds.Contains(pt))
                            TriggerBuzz();
                    }
                }
            }
            catch { /* never let a hook callback throw */ }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        // Excel steals focus when Alt-Tabbed away → Windows sends WM_NCACTIVATE(WParam==0).
        protected override void WndProc(ref Message m)
        {
            const int WM_NCACTIVATE = 0x0086;
            if (m.Msg == WM_NCACTIVATE && m.WParam == IntPtr.Zero)
                TriggerBuzz();

            base.WndProc(ref m);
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
            {
                _isClosing = true;
                RemoveMouseHook();
                _fadeTimer?.Dispose();
                StopBuzz();          // was unreachable: the buzz timer used to be a local
            }
            base.Dispose(disposing);
        }

        // ── Native ───────────────────────────────────────────────────

        private static class NativeMethods
        {
            internal const int WH_MOUSE_LL = 14;
            internal const int WM_LBUTTONDOWN = 0x0201;
            internal const int WM_RBUTTONDOWN = 0x0204;
            internal const int WM_NCLBUTTONDOWN = 0x00A1;

            internal delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

            [StructLayout(LayoutKind.Sequential)]
            internal struct POINT { public int x; public int y; }

            [StructLayout(LayoutKind.Sequential)]
            internal struct MSLLHOOKSTRUCT
            {
                public POINT pt;
                public uint mouseData;
                public uint flags;
                public uint time;
                public IntPtr dwExtraInfo;
            }

            [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
            internal static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            internal static extern bool UnhookWindowsHookEx(IntPtr hhk);

            [DllImport("user32.dll")]
            internal static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

            [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
            internal static extern IntPtr GetModuleHandle(string lpModuleName);
        }
    }
}
