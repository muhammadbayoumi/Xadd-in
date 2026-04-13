/* ========================================================================================================
 * FILE: ModernDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Modern Fluent-design dialog replacement for MessageBox (Matches Office 365 / Win 11 style).
 * * FEATURES (v4 - Buzz & Refined Buttons):
 * - Seamless white background with dynamic colored text.
 * - Custom Anti-aliased rounded buttons (Windows 11 standard sizes: 28x80).
 * - Proper visual Focus outlines for Secondary buttons (Fix for Warning/Orange mode).
 * - "Buzz" Effect: Shakes, flashes border, and beeps when clicking outside the dialog.
 * - Auto RTL support for Arabic text (manual layout).
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public sealed class ModernDialog : Form
    {
        // ── Layout Constants (Refined to match Microsoft standard) ──
        private const int ContentPad = 24;
        private const int TitleTopPad = 20;
        private const int IconAreaSize = 40;
        private const int BtnHeight = 28; // Reduced for modern compact look
        private const int BtnWidth = 80;  // Reduced for modern compact look
        private const int BtnSpacing = 10;
        private const int BtnPanelHeight = 56;
        private const int MinFormWidth = 350;
        private const int MaxFormWidth = 550;
        private const int GapIconText = 16;
        private const int CloseBtnSize = 28;

        // ── Colors ──
        private static readonly Color BgColor = Color.White;
        private static readonly Color BodyColor = Color.FromArgb(50, 50, 50);
        private static readonly Color BtnSecondaryBorder = Color.FromArgb(204, 204, 204);
        private static readonly Color BtnSecondaryHover = Color.FromArgb(240, 240, 240);
        private static readonly Color CloseHoverBg = Color.FromArgb(232, 60, 60);

        // Microsoft-like Brand Accents
        private static readonly Color AccentInfo = Color.FromArgb(33, 115, 70); // Excel Green
        private static readonly Color AccentWarn = Color.FromArgb(240, 164, 0); // Warning Orange
        private static readonly Color AccentError = Color.FromArgb(218, 50, 50); // Red
        private static readonly Color AccentQuestion = Color.FromArgb(0, 120, 212); // Blue

        // ── State ──
        private readonly string _message;
        private readonly string _title;
        private readonly MessageBoxIcon _icon;
        private readonly MessageBoxButtons _buttons;
        private readonly MessageBoxDefaultButton _defaultButton;
        private readonly bool _isRtl;
        private readonly Color _accent;
        private Color _currentBorderColor; // Used for Buzz flash effect

        private Panel _buttonPanel;
        private DialogResult _result = DialogResult.None;
        private FlatRoundedButton _defaultBtn;
        private ClickOutsideFilter _clickFilter;

        // ── Hover & Drag ──
        private Rectangle _closeBtnRect;
        private bool _closeHover;
        private bool _dragging;
        private Point _dragStart;

        // ── Paint Cache ──
        private int _layoutTitleY, _layoutTitleX, _layoutTitleWidth, _layoutTitleHeight;
        private int _layoutIconX, _layoutTextX, _layoutTopY;
        private int _layoutTextWidth;
        private Font _layoutTitleFont, _layoutBodyFont;

        public ModernDialog(
            string message,
            string title,
            MessageBoxIcon icon,
            MessageBoxButtons buttons,
            MessageBoxDefaultButton defaultButton,
            bool isRtl)
        {
            _message = message ?? "";
            _title = title ?? "";
            _icon = icon;
            _buttons = buttons;
            _defaultButton = defaultButton;
            _isRtl = isRtl;

            _accent = ResolveAccent(icon);
            _currentBorderColor = _accent;

            SetupForm();
            BuildUi();
            WireAnimation();
            WireSound();
        }

        public DialogResult Result => _result;

        // ============================================================
        // FORM INIT & ANIMATION
        // ============================================================

        private void SetupForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = BgColor;
            Opacity = 0;

            Cursor = Cursors.Default;
            RightToLeft = _isRtl ? RightToLeft.Yes : RightToLeft.No;

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { _result = DialogResult.Cancel; Close(); }
            };

            // Register Message Filter to detect clicks outside
            _clickFilter = new ClickOutsideFilter(this);
            Application.AddMessageFilter(_clickFilter);
        }

        private void WireAnimation()
        {
            var fade = new Timer { Interval = 14 };
            fade.Tick += (s, e) =>
            {
                if (Opacity < 1.0) Opacity = Math.Min(1.0, Opacity + 0.14);
                else { fade.Stop(); fade.Dispose(); }
            };
            Shown += (s, e) =>
            {
                fade.Start();
                if (_defaultBtn != null)
                {
                    ActiveControl = _defaultBtn;
                    _defaultBtn.Focus();
                }
            };
        }

        private void WireSound()
        {
            Shown += (s, e) =>
            {
                try
                {
                    switch (_icon)
                    {
                        case MessageBoxIcon.Error: SystemSounds.Hand.Play(); break;
                        case MessageBoxIcon.Warning: SystemSounds.Exclamation.Play(); break;
                        case MessageBoxIcon.Question: SystemSounds.Question.Play(); break;
                        case MessageBoxIcon.Information: SystemSounds.Asterisk.Play(); break;
                    }
                }
                catch { }
            };
        }

        // ============================================================
        // BUZZ EFFECT (SHAKE & FLASH)
        // ============================================================

        private bool _isBuzzing = false;

        public void TriggerBuzzEffect()
        {
            if (_isBuzzing) return;
            _isBuzzing = true;

            // Play system error/attention sound
            SystemSounds.Beep.Play();

            int originalLeft = this.Left;
            int step = 0;
            var timer = new Timer { Interval = 30 }; // Fast timer for animation

            timer.Tick += (s, e) =>
            {
                step++;

                // Shake horizontally (-8px to +8px)
                int offset = (step % 2 == 0) ? 8 : -8;
                if (step > 6) offset = 0; // Stop moving on last ticks

                this.Left = originalLeft + offset;

                // Flash border color (Accent <-> Red)
                _currentBorderColor = (step % 2 == 0) ? Color.FromArgb(230, 40, 40) : _accent;
                Invalidate(); // Repaint form border

                // End animation
                if (step >= 8)
                {
                    timer.Stop();
                    timer.Dispose();
                    this.Left = originalLeft;
                    _currentBorderColor = _accent;
                    _isBuzzing = false;
                    Invalidate();
                }
            };
            timer.Start();
        }

        // Message filter class to catch global mouse clicks
        private class ClickOutsideFilter : IMessageFilter
        {
            private readonly ModernDialog _dialog;
            public ClickOutsideFilter(ModernDialog dialog) => _dialog = dialog;

            public bool PreFilterMessage(ref Message m)
            {
                const int WM_LBUTTONDOWN = 0x0201;
                const int WM_NCLBUTTONDOWN = 0x00A1; // Non-client area click (title bars)

                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN)
                {
                    // If dialog is active but click is outside its bounds
                    if (_dialog.Visible && Form.ActiveForm == _dialog)
                    {
                        if (!_dialog.Bounds.Contains(Cursor.Position))
                        {
                            _dialog.TriggerBuzzEffect();
                        }
                    }
                }
                return false;
            }
        }

        // ============================================================
        // BUILD UI
        // ============================================================

        private void BuildUi()
        {
            int textAreaWidth = MaxFormWidth - ContentPad * 2 - IconAreaSize - GapIconText;

            _layoutTitleFont = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
            _layoutBodyFont = new Font("Segoe UI", 9.5f);

            var titleSize = TextRenderer.MeasureText(_title, _layoutTitleFont, new Size(MaxFormWidth - ContentPad * 2 - CloseBtnSize, 0), TextFormatFlags.WordBreak);
            var bodySize = TextRenderer.MeasureText(_message, _layoutBodyFont, new Size(textAreaWidth, 0), TextFormatFlags.WordBreak);

            int textBlockWidth = Math.Max(titleSize.Width, bodySize.Width + IconAreaSize + GapIconText);

            _layoutTitleY = TitleTopPad;
            _layoutTitleHeight = titleSize.Height;
            _layoutTopY = _layoutTitleY + _layoutTitleHeight + 16;

            int contentHeight = Math.Max(IconAreaSize, bodySize.Height);
            int formWidth = ContentPad + textBlockWidth + ContentPad;
            formWidth = Clamp(formWidth, MinFormWidth, MaxFormWidth);
            int formHeight = _layoutTopY + contentHeight + ContentPad + BtnPanelHeight;

            ClientSize = new Size(formWidth, formHeight);

            int closeX = _isRtl ? 8 : (formWidth - CloseBtnSize - 8);
            _closeBtnRect = new Rectangle(closeX, 8, CloseBtnSize, CloseBtnSize);

            _layoutTitleX = _isRtl ? (formWidth - ContentPad - titleSize.Width) : ContentPad;
            _layoutTitleWidth = titleSize.Width;

            _layoutIconX = _isRtl ? (formWidth - ContentPad - IconAreaSize) : ContentPad;
            _layoutTextX = _isRtl ? (formWidth - ContentPad - IconAreaSize - GapIconText - textAreaWidth) : (ContentPad + IconAreaSize + GapIconText);
            _layoutTextWidth = textAreaWidth;

            _buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = BtnPanelHeight,
                BackColor = BgColor
            };
            BuildButtons();
            Controls.Add(_buttonPanel);

            Paint += OnFormPaint;
            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            MouseUp += OnMouseUpHandler;
        }

        // ============================================================
        // PAINT 
        // ============================================================

        private void OnFormPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Border (Color changes during Buzz)
            using (var path = RoundRect(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), 6))
            using (var pen = new Pen(_currentBorderColor, 1.5f))
            {
                g.DrawPath(pen, path);
            }

            DrawCloseButton(g);

            // Title 
            var titleRect = new Rectangle(_layoutTitleX, _layoutTitleY, _layoutTitleWidth, _layoutTitleHeight);
            var titleFlags = TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextRenderer.DrawText(g, _title, _layoutTitleFont, titleRect, _accent, titleFlags);

            // Icon
            var iconRect = new Rectangle(_layoutIconX, _layoutTopY, IconAreaSize, IconAreaSize);
            DrawIcon(g, _icon, iconRect);

            // Body
            int bodyH = ClientSize.Height - _layoutTopY - BtnPanelHeight;
            var bodyRect = new Rectangle(_layoutTextX, _layoutTopY + 2, _layoutTextWidth, bodyH);
            var bodyFlags = TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextRenderer.DrawText(g, _message, _layoutBodyFont, bodyRect, BodyColor, bodyFlags);
        }

        private void DrawCloseButton(Graphics g)
        {
            var rect = _closeBtnRect;
            if (_closeHover)
            {
                using (var brush = new SolidBrush(CloseHoverBg))
                using (var path = RoundRect(rect, 4))
                    g.FillPath(brush, path);
            }

            Color xColor = _closeHover ? Color.White : Color.FromArgb(130, 130, 130);
            int m = 10;
            using (var pen = new Pen(xColor, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, rect.X + m, rect.Y + m, rect.Right - m, rect.Bottom - m);
                g.DrawLine(pen, rect.Right - m, rect.Y + m, rect.X + m, rect.Bottom - m);
            }
        }

        // ============================================================
        // BUTTONS
        // ============================================================

        private void BuildButtons()
        {
            var defs = GetButtonDefs();

            for (int i = 0; i < defs.Length; i++)
            {
                var currentDef = defs[i]; // FIX: Local copy for closure
                bool primary = (i == 0);

                var btn = new FlatRoundedButton
                {
                    Text = currentDef.Text,
                    IsPrimary = primary,
                    AccentColor = _accent,
                    Cursor = Cursors.Hand
                };

                btn.Click += (s, e) => { _result = currentDef.Result; Close(); };
                _buttonPanel.Controls.Add(btn);

                int defaultIdx = _defaultButton == MessageBoxDefaultButton.Button1 ? 0
                    : _defaultButton == MessageBoxDefaultButton.Button2 ? 1 : 2;
                if (i == defaultIdx)
                {
                    AcceptButton = btn;
                    _defaultBtn = btn;
                }
            }

            _buttonPanel.Resize += (s, e) => LayoutButtons();
            Load += (s, e) => LayoutButtons();
        }

        private void LayoutButtons()
        {
            int n = _buttonPanel.Controls.Count;
            if (n == 0) return;

            int total = n * BtnWidth + (n - 1) * BtnSpacing;
            int x0 = _isRtl ? ContentPad : (_buttonPanel.Width - ContentPad - total);
            int y = (_buttonPanel.Height - BtnHeight) / 2 - 4;

            for (int i = 0; i < n; i++)
            {
                int idx = _isRtl ? (n - 1 - i) : i;
                _buttonPanel.Controls[idx].SetBounds(x0 + i * (BtnWidth + BtnSpacing), y, BtnWidth, BtnHeight);
            }
        }

        private (string Text, DialogResult Result)[] GetButtonDefs()
        {
            switch (_buttons)
            {
                case MessageBoxButtons.OKCancel: return new[] { ("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel) };
                case MessageBoxButtons.YesNo: return new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No) };
                case MessageBoxButtons.YesNoCancel: return new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel) };
                case MessageBoxButtons.RetryCancel: return new[] { ("Retry", DialogResult.Retry), ("Cancel", DialogResult.Cancel) };
                default: return new[] { ("OK", DialogResult.OK) };
            }
        }

        // ============================================================
        // CUSTOM ROUNDED BUTTON CLASS (Fixed Focus & Outlines)
        // ============================================================
        private class FlatRoundedButton : Button
        {
            public bool IsPrimary { get; set; }
            public Color AccentColor { get; set; }
            private bool _isHovered;
            private bool _isPressed;

            public FlatRoundedButton()
            {
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                Font = new Font("Segoe UI", 9.5f);
                BackColor = Color.Transparent;
            }

            protected override void OnMouseEnter(EventArgs e) { _isHovered = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _isHovered = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { _isPressed = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { _isPressed = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                var g = pevent.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

                g.Clear(BgColor);

                var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = RoundRect(rect, 5))
                {
                    if (IsPrimary)
                    {
                        Color bgColor = _isPressed ? Lighten(AccentColor, -0.1f) : _isHovered ? Lighten(AccentColor, 0.1f) : AccentColor;
                        using (var brush = new SolidBrush(bgColor)) g.FillPath(brush, path);

                        // Focus visual for Primary Button
                        if (Focused && !_isPressed)
                            using (var pen = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dot })
                                g.DrawPath(pen, RoundRect(new Rectangle(2, 2, Width - 5, Height - 5), 3));

                        TextRenderer.DrawText(g, Text, Font, rect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                    else
                    {
                        Color bgColor = _isPressed ? Lighten(BtnSecondaryHover, -0.05f) : _isHovered ? BtnSecondaryHover : BgColor;
                        using (var brush = new SolidBrush(bgColor)) g.FillPath(brush, path);

                        // Focus visual for Secondary Button (Changes border to Accent Color)
                        Color penColor = Focused ? AccentColor : BtnSecondaryBorder;
                        float penWidth = Focused ? 2f : 1f; // Bolder border when focused

                        using (var pen = new Pen(penColor, penWidth)) g.DrawPath(pen, path);

                        TextRenderer.DrawText(g, Text, Font, rect, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
            }
        }

        // ============================================================
        // MOUSE & DWM 
        // ============================================================

        private void OnMouseDownHandler(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_closeBtnRect.Contains(e.Location)) { _result = DialogResult.Cancel; Close(); return; }
            if (e.Y < ClientSize.Height - BtnPanelHeight) { _dragging = true; _dragStart = e.Location; }
        }
        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            bool wasHover = _closeHover;
            _closeHover = _closeBtnRect.Contains(e.Location);
            if (wasHover != _closeHover) { Cursor = _closeHover ? Cursors.Hand : Cursors.Default; Invalidate(_closeBtnRect); }
            if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
        }
        private void OnMouseUpHandler(object sender, MouseEventArgs e) => _dragging = false;

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private struct MARGINS { public int leftWidth, rightWidth, topHeight, bottomHeight; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                var margins = new MARGINS { leftWidth = 1, rightWidth = 1, topHeight = 1, bottomHeight = 1 };
                DwmExtendFrameIntoClientArea(this.Handle, ref margins);
                int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
                int DWMWCP_ROUNDSMALL = 2;
                DwmSetWindowAttribute(this.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref DWMWCP_ROUNDSMALL, sizeof(int));
            }
            catch { }
        }

        // ============================================================
        // HELPERS & ICONS 
        // ============================================================

        private static Color ResolveAccent(MessageBoxIcon icon)
        {
            switch (icon)
            {
                case MessageBoxIcon.Error: return AccentError;
                case MessageBoxIcon.Warning: return AccentWarn;
                case MessageBoxIcon.Question: return AccentQuestion;
                case MessageBoxIcon.Information: return AccentInfo;
                default: return AccentInfo;
            }
        }

        private static Color Lighten(Color c, float amount)
        {
            int r = (int)(c.R + (amount > 0 ? (255 - c.R) : c.R) * amount);
            int g = (int)(c.G + (amount > 0 ? (255 - c.G) : c.G) * amount);
            int b = (int)(c.B + (amount > 0 ? (255 - c.B) : c.B) * amount);
            return Color.FromArgb(Clamp(r, 0, 255), Clamp(g, 0, 255), Clamp(b, 0, 255));
        }

        private static int Clamp(int val, int min, int max) => val < min ? min : val > max ? max : val;

        private static GraphicsPath RoundRect(Rectangle rect, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawIcon(Graphics g, MessageBoxIcon icon, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = bounds.X + bounds.Width / 2;
            int cy = bounds.Y + bounds.Height / 2;
            int r = bounds.Width / 2 - 2;

            switch (icon)
            {
                case MessageBoxIcon.Information: DrawCircleIcon(g, cx, cy, r, AccentInfo, "i"); break;
                case MessageBoxIcon.Warning: DrawTriangleIcon(g, cx, cy, r, AccentWarn); break;
                case MessageBoxIcon.Error: DrawCrossIcon(g, cx, cy, r, AccentError); break;
                case MessageBoxIcon.Question: DrawCircleIcon(g, cx, cy, r, AccentQuestion, "?"); break;
            }
        }

        private static void DrawCircleIcon(Graphics g, int cx, int cy, int r, Color color, string symbol)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color))) g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f)) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            using (var font = new Font("Segoe UI", r * 0.85f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(symbol, font, brush, cx, cy + 1, sf);
        }

        private static void DrawTriangleIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            float h = r * 1.7f, w = r * 2f;
            var pts = new[] { new PointF(cx, cy - h / 2 + 1), new PointF(cx - w / 2, cy + h / 2 - 1), new PointF(cx + w / 2, cy + h / 2 - 1) };
            using (var fill = new SolidBrush(Color.FromArgb(28, color))) g.FillPolygon(fill, pts);
            using (var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, pts);
            using (var font = new Font("Segoe UI", r * 0.7f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("!", font, brush, cx, cy + 4, sf);
        }

        private static void DrawCrossIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color))) g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f)) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            int s = (int)(r * 0.42f);
            using (var pen = new Pen(color, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_clickFilter != null) Application.RemoveMessageFilter(_clickFilter);
                _layoutTitleFont?.Dispose();
                _layoutBodyFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}