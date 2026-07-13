/* ========================================================================================================
 * FILE: ModernDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Modern Fluent-design dialog replacement for MessageBox (Matches Office 365 / Win 11 style).
 *
 * FEATURES (v5 - Performance & DPI-Aware):
 * - DPI-aware layout: scales correctly on 4K / high-DPI screens.
 * - Cached GDI resources: no allocations inside OnPaint (zero GC pressure).
 * - Cached icon bitmap: drawn once into Bitmap, blitted each frame.
 * - Partial Invalidate during Buzz: redraws border strip only, not full form.
 * - Buzz Effect: shakes, flashes border, beeps on click-outside.
 * - Auto RTL support for Arabic text.
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Media;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public sealed class ModernDialog : Form
    {
        // ════════════════════════════════════════════════════════════
        // DPI HELPER
        // Uses Graphics.FromHwnd(IntPtr.Zero) so it works before the
        // window handle is created (safe to call from constructor).
        // ════════════════════════════════════════════════════════════

        // ════════════════════════════════════════════════════════════
        // DPI HELPER
        // ════════════════════════════════════════════════════════════

        private static float _dpiScale = 0f;

        private static int Scale(int px)
        {
            // حساب معامل التكبير مرة واحدة فقط طوال فترة تشغيل البرنامج
            if (_dpiScale == 0f)
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    _dpiScale = g.DpiX / 96f;
                }
            }

            return (int)Math.Round(px * _dpiScale);
        }

        // ── Layout (الآن أصبحت سريعة كالصاروخ لأنها تضرب في متغير جاهز) ──
        private static int ContentPad => Scale(24);
        private static int TitleTopPad => Scale(20);
        private static int IconAreaSize => Scale(40);
        private static int BtnHeight => Scale(28);
        private static int BtnWidth => Scale(80);
        private static int BtnSpacing => Scale(10);
        private static int BtnPanelHeight => Scale(56);
        private static int MinFormWidth => Scale(350);
        private static int MaxFormWidth => Scale(550);
        private static int GapIconText => Scale(16);
        private static int CloseBtnSize => Scale(28);
        
        
        // ════════════════════════════════════════════════════════════
        // COLORS
        // ════════════════════════════════════════════════════════════

        private static readonly Color BgColor = Color.White;
        private static readonly Color BodyColor = Color.FromArgb(50, 50, 50);
        private static readonly Color BtnSecondaryBorder = Color.FromArgb(204, 204, 204);
        private static readonly Color BtnSecondaryHover = Color.FromArgb(240, 240, 240);
        private static readonly Color CloseHoverBg = Color.FromArgb(232, 60, 60);

        // Microsoft-like brand accents
        private static readonly Color AccentInfo = Color.FromArgb(33, 115, 70);  // Excel Green
        private static readonly Color AccentWarn = Color.FromArgb(240, 164, 0);  // Warning Orange
        private static readonly Color AccentError = Color.FromArgb(218, 50, 50);  // Red
        private static readonly Color AccentQuestion = Color.FromArgb(0, 120, 212);  // Blue

        // ════════════════════════════════════════════════════════════
        // STATE
        // ════════════════════════════════════════════════════════════

        private readonly string _message;
        private readonly string _title;
        private readonly MessageBoxIcon _icon;
        private readonly MessageBoxButtons _buttons;
        private readonly MessageBoxDefaultButton _defaultButton;
        private readonly bool _isRtl;
        private readonly Color _accent;
        private Color _currentBorderColor;

        // ── Controls ──
        private Panel _buttonPanel;
        private DialogResult _result = DialogResult.None;
        private FlatRoundedButton _defaultBtn;
        private ClickOutsideFilter _clickFilter;

        // ── Close button ──
        private Rectangle _closeBtnRect;
        private bool _closeHover;

        // ── Drag ──
        private bool _dragging;
        private Point _dragStart;

        // ── Layout cache (computed once in BuildUi) ──
        private int _layoutTitleY, _layoutTitleX, _layoutTitleWidth, _layoutTitleHeight;
        private int _layoutIconX, _layoutTextX, _layoutTopY;
        private int _layoutTextWidth;
        private Font _layoutTitleFont;
        private Font _layoutBodyFont;

        // ── GDI cache (form-level, avoids allocations in OnPaint) ──
        private GraphicsPath _borderPath;
        private Pen _borderPen;
        private Pen _closePen;
        private SolidBrush _closeHoverBrush;
        private GraphicsPath _closeHoverPath;
        private Bitmap _iconBitmap;   // Rendered once, blitted every frame

        // ── Buzz ──
        private bool _isBuzzing;

        // ════════════════════════════════════════════════════════════
        // CONSTRUCTOR
        // ════════════════════════════════════════════════════════════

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

        // ════════════════════════════════════════════════════════════
        // FORM SETUP
        // ════════════════════════════════════════════════════════════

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
            _clickFilter = new ClickOutsideFilter(this);
            Application.AddMessageFilter(_clickFilter);
        }

        // ════════════════════════════════════════════════════════════
        // ANIMATION & SOUND
        // ════════════════════════════════════════════════════════════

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
                if (_defaultBtn != null) { ActiveControl = _defaultBtn; _defaultBtn.Focus(); }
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
                catch { /* Sound is non-critical — swallow silently */ }
            };
        }

        // ════════════════════════════════════════════════════════════
        // BUZZ EFFECT (SHAKE & FLASH)
        // ════════════════════════════════════════════════════════════

        public void TriggerBuzzEffect()
        {
            if (_isBuzzing) return;
            _isBuzzing = true;

            SystemSounds.Beep.Play();

            int originalLeft = Left;
            int step = 0;
            var timer = new Timer { Interval = 30 };

            timer.Tick += (s, e) =>
            {
                step++;
                Left = originalLeft + (step > 6 ? 0 : step % 2 == 0 ? 8 : -8);

                _currentBorderColor = step % 2 == 0 ? Color.FromArgb(230, 40, 40) : _accent;
                RebuildBorderPen();
                InvalidateBorder();

                if (step >= 8)
                {
                    timer.Stop();
                    timer.Dispose();
                    Left = originalLeft;
                    _currentBorderColor = _accent;
                    _isBuzzing = false;
                    RebuildBorderPen();
                    InvalidateBorder();
                }
            };

            timer.Start();
        }

        // Redraws ONLY the outer border strip — not the full form content
        private void InvalidateBorder()
        {
            const int bw = 3;
            Invalidate(new Rectangle(0, 0, ClientSize.Width, bw));
            Invalidate(new Rectangle(0, ClientSize.Height - bw, ClientSize.Width, bw));
            Invalidate(new Rectangle(0, 0, bw, ClientSize.Height));
            Invalidate(new Rectangle(ClientSize.Width - bw, 0, bw, ClientSize.Height));
        }

        // ════════════════════════════════════════════════════════════
        // CLICK-OUTSIDE FILTER
        // ════════════════════════════════════════════════════════════

        private sealed class ClickOutsideFilter : IMessageFilter
        {
            private readonly ModernDialog _dialog;
            public ClickOutsideFilter(ModernDialog dialog) => _dialog = dialog;

            public bool PreFilterMessage(ref Message m)
            {
                const int WM_LBUTTONDOWN = 0x0201;
                const int WM_NCLBUTTONDOWN = 0x00A1;

                if ((m.Msg == WM_LBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN)
                    && _dialog.Visible
                    && ActiveForm == _dialog
                    && !_dialog.Bounds.Contains(Cursor.Position))
                {
                    _dialog.TriggerBuzzEffect();
                }
                return false; // Never consume the message
            }
        }
        
        // ════════════════════════════════════════════════════════════
        // BUILD UI
        // ════════════════════════════════════════════════════════════

        private void BuildUi()
        {
            int textAreaWidth = MaxFormWidth - ContentPad * 2 - IconAreaSize - GapIconText;

            _layoutTitleFont = new Font("Segoe UI Semibold", 13f, FontStyle.Bold);
            _layoutBodyFont = new Font("Segoe UI", 9.5f);

            // MeasureText is called ONCE here and cached — not repeated in OnPaint
            var titleSize = TextRenderer.MeasureText(
                _title, _layoutTitleFont,
                new Size(MaxFormWidth - ContentPad * 2 - CloseBtnSize, 0),
                TextFormatFlags.WordBreak);

            var bodySize = TextRenderer.MeasureText(
                _message, _layoutBodyFont,
                new Size(textAreaWidth, 0),
                TextFormatFlags.WordBreak);

            int textBlockWidth = Math.Max(titleSize.Width, bodySize.Width + IconAreaSize + GapIconText);

            _layoutTitleY = TitleTopPad;
            _layoutTitleHeight = titleSize.Height;
            _layoutTopY = _layoutTitleY + _layoutTitleHeight + Scale(16);

            int contentHeight = Math.Max(IconAreaSize, bodySize.Height);
            int formWidth = Clamp(ContentPad + textBlockWidth + ContentPad, MinFormWidth, MaxFormWidth);
            int formHeight = _layoutTopY + contentHeight + ContentPad + BtnPanelHeight;

            ClientSize = new Size(formWidth, formHeight);

            int closeX = _isRtl ? 8 : (formWidth - CloseBtnSize - 8);
            _closeBtnRect = new Rectangle(closeX, 8, CloseBtnSize, CloseBtnSize);

            _layoutTitleX = _isRtl ? (formWidth - ContentPad - titleSize.Width) : ContentPad;
            _layoutTitleWidth = titleSize.Width;
            _layoutIconX = _isRtl ? (formWidth - ContentPad - IconAreaSize) : ContentPad;
            _layoutTextX = _isRtl
                ? (formWidth - ContentPad - IconAreaSize - GapIconText - textAreaWidth)
                : (ContentPad + IconAreaSize + GapIconText);
            _layoutTextWidth = textAreaWidth;

            // Pre-build cached GDI objects (no allocations needed in OnPaint)
            BuildGdiCache();

            // Pre-render icon to bitmap once — blitted each frame instead of re-drawing vectors
            _iconBitmap = RenderIconToBitmap(_icon, IconAreaSize);

            // Button panel
            _buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = BtnPanelHeight, BackColor = BgColor };
            BuildButtons();
            Controls.Add(_buttonPanel);

            Paint += OnFormPaint;
            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            MouseUp += OnMouseUpHandler;
        }

        // ════════════════════════════════════════════════════════════
        // GDI CACHE
        // ════════════════════════════════════════════════════════════

        private void BuildGdiCache()
        {
            _borderPath?.Dispose();
            _borderPen?.Dispose();
            _closePen?.Dispose();
            _closeHoverBrush?.Dispose();
            _closeHoverPath?.Dispose();

            _borderPath = RoundRect(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), 6);
            _borderPen = new Pen(_currentBorderColor, 1.5f);
            _closePen = new Pen(Color.FromArgb(130, 130, 130), 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            _closeHoverBrush = new SolidBrush(CloseHoverBg);
            _closeHoverPath = RoundRect(_closeBtnRect, 4);
        }

        // Rebuilds only the border pen (called during Buzz color flash)
        private void RebuildBorderPen()
        {
            _borderPen?.Dispose();
            _borderPen = new Pen(_currentBorderColor, 1.5f);
        }

        // ════════════════════════════════════════════════════════════
        // PAINT
        // ════════════════════════════════════════════════════════════

        private void OnFormPaint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Border — cached path & pen, no allocation
            g.DrawPath(_borderPen, _borderPath);

            DrawCloseButton(g);

            // Title
            TextRenderer.DrawText(g, _title, _layoutTitleFont,
                new Rectangle(_layoutTitleX, _layoutTitleY, _layoutTitleWidth, _layoutTitleHeight),
                _accent,
                TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left));

            // Icon — blit pre-rendered bitmap (fast, no vector math per frame)
            if (_iconBitmap != null)
                g.DrawImage(_iconBitmap, _layoutIconX, _layoutTopY, IconAreaSize, IconAreaSize);

            // Body
            TextRenderer.DrawText(g, _message, _layoutBodyFont,
                new Rectangle(_layoutTextX, _layoutTopY + 2, _layoutTextWidth,
                    ClientSize.Height - _layoutTopY - BtnPanelHeight),
                BodyColor,
                TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left));
        }

        private void DrawCloseButton(Graphics g)
        {
            if (_closeHover)
            {
                g.FillPath(_closeHoverBrush, _closeHoverPath);
                using (var whitePen = new Pen(Color.White, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    DrawCloseX(g, whitePen);
            }
            else
            {
                DrawCloseX(g, _closePen);
            }
        }

        private void DrawCloseX(Graphics g, Pen pen)
        {
            int m = Scale(10);
            var r = _closeBtnRect;
            g.DrawLine(pen, r.X + m, r.Y + m, r.Right - m, r.Bottom - m);
            g.DrawLine(pen, r.Right - m, r.Y + m, r.X + m, r.Bottom - m);
        }

        // ════════════════════════════════════════════════════════════
        // ICON BITMAP (Rendered ONCE, reused every paint call)
        // ════════════════════════════════════════════════════════════

        // ════════════════════════════════════════════════════════════
        // ICON BITMAP (Rendered ONCE, reused every paint call)
        // ════════════════════════════════════════════════════════════

        private static Bitmap RenderIconToBitmap(MessageBoxIcon icon, int size)
        {
            if (icon == MessageBoxIcon.None) return null;

            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;

                // 🌟 الإصلاح هنا: منع الحواف السوداء (Black Fringing) على الخلفية الشفافة
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                g.Clear(Color.Transparent);

                int cx = size / 2, cy = size / 2, r = size / 2 - 2;
                switch (icon)
                {
                    case MessageBoxIcon.Information: DrawCircleIcon(g, cx, cy, r, AccentInfo, "i"); break;
                    case MessageBoxIcon.Warning: DrawTriangleIcon(g, cx, cy, r, AccentWarn); break;
                    case MessageBoxIcon.Error: DrawCrossIcon(g, cx, cy, r, AccentError); break;
                    case MessageBoxIcon.Question: DrawCircleIcon(g, cx, cy, r, AccentQuestion, "?"); break;
                }
            }
            return bmp;
        }
        // ════════════════════════════════════════════════════════════
        // BUTTONS
        // ════════════════════════════════════════════════════════════

        private void BuildButtons()
        {
            var defs = GetButtonDefs();

            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];         // Local copy — important for closure capture
                bool primary = (i == 0);

                var btn = new FlatRoundedButton
                {
                    Text = def.Text,
                    IsPrimary = primary,
                    AccentColor = _accent,
                    Cursor = Cursors.Hand
                };

                btn.Click += (s, e) => { _result = def.Result; Close(); };
                _buttonPanel.Controls.Add(btn);

                int defaultIdx = _defaultButton == MessageBoxDefaultButton.Button1 ? 0
                               : _defaultButton == MessageBoxDefaultButton.Button2 ? 1 : 2;

                if (i == defaultIdx) { AcceptButton = btn; _defaultBtn = btn; }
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

        // ════════════════════════════════════════════════════════════
        // FLAT ROUNDED BUTTON  (Cached GDI — zero allocations per frame)
        // ════════════════════════════════════════════════════════════

        private sealed class FlatRoundedButton : Button
        {
            public bool IsPrimary { get; set; }
            public Color AccentColor { get; set; }

            private bool _isHovered;
            private bool _isPressed;

            // GDI resource cache
            private GraphicsPath _cachedPath;
            private Rectangle _lastRect;
            private SolidBrush _fillBrush;
            private Pen _borderPen;
            private Pen _focusDotPen;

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

            // Updates cached GDI objects only when a value has actually changed
            private void RefreshCache(Rectangle rect, Color bgColor, Color borderColor, float borderWidth)
            {
                if (_cachedPath == null || rect != _lastRect)
                {
                    _cachedPath?.Dispose();
                    _cachedPath = RoundRect(rect, 5);
                    _lastRect = rect;
                }

                if (_fillBrush == null || _fillBrush.Color != bgColor)
                {
                    _fillBrush?.Dispose();
                    _fillBrush = new SolidBrush(bgColor);
                }

                if (_borderPen == null || _borderPen.Color != borderColor || Math.Abs(_borderPen.Width - borderWidth) > 0.01f)
                {
                    _borderPen?.Dispose();
                    _borderPen = new Pen(borderColor, borderWidth);
                }

                if (_focusDotPen == null)
                    _focusDotPen = new Pen(Color.White, 1.5f) { DashStyle = DashStyle.Dot };
            }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                var g = pevent.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                g.Clear(BgColor);

                var rect = new Rectangle(0, 0, Width - 1, Height - 1);

                if (IsPrimary)
                {
                    Color bg = _isPressed ? Lighten(AccentColor, -0.1f)
                             : _isHovered ? Lighten(AccentColor, 0.1f)
                             : AccentColor;

                    RefreshCache(rect, bg, AccentColor, 1f);
                    g.FillPath(_fillBrush, _cachedPath);

                    if (Focused && !_isPressed)
                    {
                        using (var fp = RoundRect(new Rectangle(2, 2, Width - 5, Height - 5), 3))
                            g.DrawPath(_focusDotPen, fp);
                    }

                    TextRenderer.DrawText(g, Text, Font, rect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else
                {
                    Color bg = _isPressed ? Lighten(BtnSecondaryHover, -0.05f)
                                 : _isHovered ? BtnSecondaryHover
                                 : BgColor;
                    Color border = Focused ? AccentColor : BtnSecondaryBorder;
                    float bw = Focused ? 2f : 1f;

                    RefreshCache(rect, bg, border, bw);
                    g.FillPath(_fillBrush, _cachedPath);
                    g.DrawPath(_borderPen, _cachedPath);

                    TextRenderer.DrawText(g, Text, Font, rect, Color.Black,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _cachedPath?.Dispose();
                    _fillBrush?.Dispose();
                    _borderPen?.Dispose();
                    _focusDotPen?.Dispose();
                }
                base.Dispose(disposing);
            }
        }

        // ════════════════════════════════════════════════════════════
        // MOUSE HANDLERS
        // ════════════════════════════════════════════════════════════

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

            if (wasHover != _closeHover)
            {
                Cursor = _closeHover ? Cursors.Hand : Cursors.Default;
                Invalidate(_closeBtnRect);
            }

            if (_dragging)
                Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
        }

        private void OnMouseUpHandler(object sender, MouseEventArgs e) => _dragging = false;

        // ════════════════════════════════════════════════════════════
        // DWM  (Rounded corners & drop shadow)
        // ════════════════════════════════════════════════════════════

        private struct MARGINS { public int leftWidth, rightWidth, topHeight, bottomHeight; }

        // P/Invoke declarations are grouped in a NativeMethods class per CA1060. The plain
        // 'NativeMethods' name (no SuppressUnmanagedCodeSecurity) signals that these unmanaged
        // entry points still require the full runtime security check.
        private static class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
            internal static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

            [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
            internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                var margins = new MARGINS { leftWidth = 1, rightWidth = 1, topHeight = 1, bottomHeight = 1 };
                NativeMethods.DwmExtendFrameIntoClientArea(Handle, ref margins);
                int pref = 2; // DWMWCP_ROUNDSMALL
                NativeMethods.DwmSetWindowAttribute(Handle, 33, ref pref, sizeof(int));
            }
            catch { /* Non-critical — Windows 10 and older may not support all attributes */ }
        }

        // ════════════════════════════════════════════════════════════
        // ICON DRAWING (Static helpers — called once into bitmap only)
        // ════════════════════════════════════════════════════════════

        private static void DrawCircleIcon(Graphics g, int cx, int cy, int r, Color color, string symbol)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f))
                g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            using (var font = new Font("Segoe UI", r * 0.85f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(symbol, font, brush, cx, cy + 1, sf);
        }

        private static void DrawTriangleIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            float h = r * 1.7f;
            float w = r * 2f;
            var pts = new[] { new PointF(cx, cy - h / 2 + 1), new PointF(cx - w / 2, cy + h / 2 - 1), new PointF(cx + w / 2, cy + h / 2 - 1) };

            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillPolygon(fill, pts);
            using (var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round })
                g.DrawPolygon(pen, pts);
            using (var font = new Font("Segoe UI", r * 0.7f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString("!", font, brush, cx, cy + 4, sf);
        }

        private static void DrawCrossIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f))
                g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            int s = (int)(r * 0.42f);
            using (var xPen = new Pen(color, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(xPen, cx - s, cy - s, cx + s, cy + s);
                g.DrawLine(xPen, cx + s, cy - s, cx - s, cy + s);
            }
        }

        // ════════════════════════════════════════════════════════════
        // HELPERS
        // ════════════════════════════════════════════════════════════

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
        // ════════════════════════════════════════════════════════════
        // NATIVE WINDOW MESSAGES (الحل الجذري لمشكلة الإكسيل والـ Buzz)
        // ════════════════════════════════════════════════════════════

        protected override void WndProc(ref Message m)
        {
            const int WM_NCACTIVATE = 0x0086;

            // عندما يضغط المستخدم على الإكسيل بالخلف، الويندوز يحاول إرسال إشارة 
            // للنافذة لإلغاء تنشيطها (WParam == 0). نحن نصطاد هذه الإشارة!
            if (m.Msg == WM_NCACTIVATE && m.WParam == IntPtr.Zero)
            {
                // تشغيل تأثير الاهتزاز والصوت
                TriggerBuzzEffect();
            }

            base.WndProc(ref m);
        }
        // ════════════════════════════════════════════════════════════
        // DISPOSE  — release every GDI object owned by this form
        // ════════════════════════════════════════════════════════════

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_clickFilter != null) Application.RemoveMessageFilter(_clickFilter);
                
                _layoutTitleFont?.Dispose();
                _layoutBodyFont?.Dispose();
                _borderPath?.Dispose();
                _borderPen?.Dispose();
                _closePen?.Dispose();
                _closeHoverBrush?.Dispose();
                _closeHoverPath?.Dispose();
                _iconBitmap?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}