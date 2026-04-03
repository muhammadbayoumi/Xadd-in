/* ========================================================================================================
 * FILE: ModernDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Modern flat-design dialog replacement for MessageBox.
 * Called internally by DialogHelper — no external code changes needed.
 *
 * FEATURES:
 *   - Flat modern design (no 3D borders)
 *   - Colored accent strip based on message type
 *   - Icons drawn with GDI+ (no external assets)
 *   - Auto RTL support for Arabic text (manual layout, no RightToLeftLayout)
 *   - Segoe UI typography
 *   - Smooth fade-in animation
 *   - System sounds matching icon type
 *   - Close (X) button in title bar
 *   - Draggable from anywhere in content area
 *   - Proper default button focus
 *   - Drop shadow via CS_DROPSHADOW
 *   - Keyboard: Enter = accept, Escape = cancel/close
 *
 * COMPATIBILITY:
 *   - .NET Framework 4.x
 *   - Windows 7 / 8 / 10 / 11
 *   - Excel 2013 / 2016 / 2019 / 2021 / 365
 *   - High-DPI aware (uses TextRenderer)
 *
 * FIXES (v2):
 *   - FIX-1: Removed RightToLeftLayout to prevent double-flipping with manual RTL
 *   - FIX-2: Added System.Media.SystemSounds for audible feedback
 *   - FIX-3: ActiveControl set on default button for visual focus
 *   - FIX-4: StringFormat wrapped in using blocks (GDI+ leak)
 *   - FIX-5: Cursor set to Default to prevent IBeam on read-only text
 *   - FIX-6: Added close (X) button
 *   - FIX-7: Drag area expanded to entire content region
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
        // ── Layout Constants ──
        private const int AccentStripHeight = 4;
        private const int TitleBarHeight = 36;
        private const int IconAreaSize = 40;
        private const int ContentPad = 24;
        private const int BtnHeight = 36;
        private const int BtnWidth = 100;
        private const int BtnSpacing = 10;
        private const int BtnPanelHeight = 56;
        private const int MinFormWidth = 380;
        private const int MaxFormWidth = 520;
        private const int GapIconText = 16;
        private const int CloseBtnSize = 28;

        // ── Colors ──
        private static readonly Color BgColor = Color.FromArgb(252, 252, 253);
        private static readonly Color TitleColor = Color.FromArgb(25, 25, 25);
        private static readonly Color BodyColor = Color.FromArgb(85, 85, 85);
        private static readonly Color BorderColor = Color.FromArgb(215, 218, 222);
        private static readonly Color BtnPanelBg = Color.FromArgb(244, 244, 246);
        private static readonly Color BtnNormalBg = Color.FromArgb(238, 238, 240);
        private static readonly Color BtnHoverBg = Color.FromArgb(225, 225, 228);
        private static readonly Color BtnNormalFg = Color.FromArgb(45, 45, 45);
        private static readonly Color CloseHoverBg = Color.FromArgb(232, 60, 60);

        private static readonly Color AccentInfo = Color.FromArgb(52, 120, 246);
        private static readonly Color AccentWarn = Color.FromArgb(240, 164, 0);
        private static readonly Color AccentError = Color.FromArgb(218, 50, 50);
        private static readonly Color AccentQuestion = Color.FromArgb(52, 120, 246);

        // ── State ──
        private readonly string _message;
        private readonly string _title;
        private readonly MessageBoxIcon _icon;
        private readonly MessageBoxButtons _buttons;
        private readonly MessageBoxDefaultButton _defaultButton;
        private readonly bool _isRtl;
        private readonly Color _accent;

        private Panel _buttonPanel;
        private DialogResult _result = DialogResult.None;
        private Button _defaultBtn;

        // ── Close button hover tracking ──
        private Rectangle _closeBtnRect;
        private bool _closeHover;

        // ── Drag ──
        private bool _dragging;
        private Point _dragStart;

        // ── Paint-time layout cache ──
        private int _layoutIconX, _layoutTextX, _layoutTopY;
        private int _layoutTitleHeight, _layoutTextWidth;
        private Font _layoutTitleFont, _layoutBodyFont;

        // ============================================================
        // CONSTRUCTOR
        // ============================================================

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

            SetupForm();
            BuildUi();
            WireAnimation();
            WireSound();
        }

        /// <summary>The user's chosen button result.</summary>
        public DialogResult Result => _result;

        // ============================================================
        // FORM INIT
        // ============================================================

        private void SetupForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = BgColor;
            Opacity = 0;
            Font = new Font("Segoe UI", 9.5f);

            // FIX-5: Prevent IBeam cursor on read-only painted text
            Cursor = Cursors.Default;

            // FIX-1: RTL handled manually in layout calculations.
            // Do NOT set RightToLeftLayout = true — it mirrors all coordinates
            // and conflicts with our manual X-position calculations.
            RightToLeft = _isRtl ? RightToLeft.Yes : RightToLeft.No;

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { _result = DialogResult.Cancel; Close(); }
            };
        }

        private void WireAnimation()
        {
            var fade = new Timer { Interval = 14 };
            fade.Tick += (s, e) =>
            {
                if (Opacity < 1.0)
                    Opacity = Math.Min(1.0, Opacity + 0.14);
                else { fade.Stop(); fade.Dispose(); }
            };
            Shown += (s, e) =>
            {
                fade.Start();

                // FIX-3: Set visual focus to the default button after the form is shown
                if (_defaultBtn != null)
                {
                    ActiveControl = _defaultBtn;
                    _defaultBtn.Focus();
                }
            };
        }

        /// <summary>
        /// FIX-2: Play system sound matching the icon type (like standard MessageBox).
        /// </summary>
        private void WireSound()
        {
            Shown += (s, e) =>
            {
                try
                {
                    switch (_icon)
                    {
                        case MessageBoxIcon.Error:
                            SystemSounds.Hand.Play();
                            break;
                        case MessageBoxIcon.Warning:
                            SystemSounds.Exclamation.Play();
                            break;
                        case MessageBoxIcon.Question:
                            SystemSounds.Question.Play();
                            break;
                        case MessageBoxIcon.Information:
                            SystemSounds.Asterisk.Play();
                            break;
                        default:
                            SystemSounds.Beep.Play();
                            break;
                    }
                }
                catch { /* Sound playback is non-critical */ }
            };
        }

        // ============================================================
        // BUILD UI
        // ============================================================

        private void BuildUi()
        {
            // ── Measure text ──
            int textAreaWidth = MaxFormWidth - ContentPad * 2 - IconAreaSize - GapIconText;

            _layoutTitleFont = new Font("Segoe UI Semibold", 12f, FontStyle.Bold);
            _layoutBodyFont = new Font("Segoe UI", 9.5f);

            var titleSize = TextRenderer.MeasureText(_title, _layoutTitleFont,
                new Size(textAreaWidth, 0), TextFormatFlags.WordBreak);
            var bodySize = TextRenderer.MeasureText(_message, _layoutBodyFont,
                new Size(textAreaWidth, 0), TextFormatFlags.WordBreak);

            int textBlockWidth = Math.Max(titleSize.Width, bodySize.Width);
            int textBlockHeight = titleSize.Height + 8 + bodySize.Height;

            // ── Form size ──
            int contentHeight = Math.Max(IconAreaSize, textBlockHeight);
            int formWidth = ContentPad + IconAreaSize + GapIconText + textBlockWidth + ContentPad;
            formWidth = Clamp(formWidth, MinFormWidth, MaxFormWidth);

            int formHeight = AccentStripHeight + TitleBarHeight + ContentPad + contentHeight + ContentPad + BtnPanelHeight;

            ClientSize = new Size(formWidth, formHeight);

            // ── Close button position (FIX-6) ──
            int closeX = _isRtl ? 8 : (formWidth - CloseBtnSize - 8);
            _closeBtnRect = new Rectangle(closeX, AccentStripHeight + 4, CloseBtnSize, CloseBtnSize);

            // ── Button panel ──
            _buttonPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = BtnPanelHeight,
                BackColor = BtnPanelBg
            };
            _buttonPanel.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderColor))
                    e.Graphics.DrawLine(pen, 0, 0, _buttonPanel.Width, 0);
            };
            BuildButtons();
            Controls.Add(_buttonPanel);

            // ── Layout values for OnPaint ──
            int contentTopY = AccentStripHeight + TitleBarHeight + ContentPad;
            _layoutIconX = _isRtl ? (formWidth - ContentPad - IconAreaSize) : ContentPad;
            _layoutTextX = _isRtl ? ContentPad : (ContentPad + IconAreaSize + GapIconText);
            _layoutTopY = contentTopY;
            _layoutTitleHeight = titleSize.Height;
            _layoutTextWidth = textAreaWidth;

            // ── Events ──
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

            // ── Border ──
            using (var pen = new Pen(BorderColor))
            {
                var r = ClientRectangle;
                r.Width -= 1; r.Height -= 1;
                g.DrawRectangle(pen, r);
            }

            // ── Accent strip ──
            using (var brush = new SolidBrush(_accent))
                g.FillRectangle(brush, 0, 0, ClientSize.Width, AccentStripHeight);

            // ── Title bar background ──
            using (var brush = new SolidBrush(Color.FromArgb(248, 248, 250)))
                g.FillRectangle(brush, 1, AccentStripHeight, ClientSize.Width - 2, TitleBarHeight);

            // ── Title bar separator ──
            using (var pen = new Pen(BorderColor))
                g.DrawLine(pen, 0, AccentStripHeight + TitleBarHeight, ClientSize.Width, AccentStripHeight + TitleBarHeight);

            // ── Close button (FIX-6) ──
            DrawCloseButton(g);

            // ── Dialog title in title bar ──
            var titleBarFont = new Font("Segoe UI Semibold", 10f, FontStyle.Bold);
            int titleBarTextX = _isRtl ? (_closeBtnRect.Right + 8) : 12;
            int titleBarTextMaxW = _isRtl
                ? (ClientSize.Width - _closeBtnRect.Right - 16)
                : (_closeBtnRect.Left - 16);
            var titleBarRect = new Rectangle(titleBarTextX, AccentStripHeight + 2, titleBarTextMaxW, TitleBarHeight - 4);
            var titleBarFlags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine
                | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextRenderer.DrawText(g, _title, titleBarFont, titleBarRect, _accent, titleBarFlags);
            titleBarFont.Dispose();

            // ── Icon ──
            var iconRect = new Rectangle(_layoutIconX, _layoutTopY, IconAreaSize, IconAreaSize);
            DrawIcon(g, _icon, iconRect);

            // ── Title ──
            var titleRect = new Rectangle(_layoutTextX, _layoutTopY, _layoutTextWidth, _layoutTitleHeight);
            var titleFlags = TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextRenderer.DrawText(g, _title, _layoutTitleFont, titleRect, TitleColor, titleFlags);

            // ── Body ──
            int bodyY = _layoutTopY + _layoutTitleHeight + 8;
            int bodyH = ClientSize.Height - bodyY - BtnPanelHeight - ContentPad;
            var bodyRect = new Rectangle(_layoutTextX, bodyY, _layoutTextWidth, bodyH);
            var bodyFlags = TextFormatFlags.WordBreak | (_isRtl ? TextFormatFlags.Right : TextFormatFlags.Left);
            TextRenderer.DrawText(g, _message, _layoutBodyFont, bodyRect, BodyColor, bodyFlags);
        }

        private void DrawCloseButton(Graphics g)
        {
            var rect = _closeBtnRect;

            // Hover background
            if (_closeHover)
            {
                using (var brush = new SolidBrush(CloseHoverBg))
                {
                    var path = RoundRect(rect, 4);
                    g.FillPath(brush, path);
                    path.Dispose();
                }
            }

            // X mark
            Color xColor = _closeHover ? Color.White : Color.FromArgb(130, 130, 130);
            int m = 9; // margin inside button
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
                bool primary = (i == 0);
                var btn = MakeButton(defs[i].Text, defs[i].Result, primary);
                _buttonPanel.Controls.Add(btn);

                int defaultIdx = _defaultButton == MessageBoxDefaultButton.Button1 ? 0
                    : _defaultButton == MessageBoxDefaultButton.Button2 ? 1 : 2;
                if (i == defaultIdx)
                {
                    AcceptButton = btn;
                    _defaultBtn = btn; // FIX-3: store reference for focus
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
            int y = (_buttonPanel.Height - BtnHeight) / 2;

            for (int i = 0; i < n; i++)
            {
                int idx = _isRtl ? (n - 1 - i) : i;
                _buttonPanel.Controls[idx].SetBounds(x0 + i * (BtnWidth + BtnSpacing), y, BtnWidth, BtnHeight);
            }
        }

        private Button MakeButton(string text, DialogResult result, bool primary)
        {
            var btn = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 9.5f),
                Cursor = Cursors.Hand,
                BackColor = primary ? _accent : BtnNormalBg,
                ForeColor = primary ? Color.White : BtnNormalFg
            };

            btn.FlatAppearance.BorderSize = primary ? 0 : 1;
            btn.FlatAppearance.BorderColor = BorderColor;
            btn.FlatAppearance.MouseOverBackColor = primary ? Lighten(_accent, 0.15f) : BtnHoverBg;

            btn.Click += (s, e) => { _result = result; Close(); };
            return btn;
        }

        private (string Text, DialogResult Result)[] GetButtonDefs()
        {
            switch (_buttons)
            {
                case MessageBoxButtons.OKCancel:
                    return new[] { ("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel) };
                case MessageBoxButtons.YesNo:
                    return new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No) };
                case MessageBoxButtons.YesNoCancel:
                    return new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel) };
                case MessageBoxButtons.RetryCancel:
                    return new[] { ("Retry", DialogResult.Retry), ("Cancel", DialogResult.Cancel) };
                default:
                    return new[] { ("OK", DialogResult.OK) };
            }
        }

        // ============================================================
        // ICON DRAWING (GDI+)
        // ============================================================

        private static void DrawIcon(Graphics g, MessageBoxIcon icon, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int cx = bounds.X + bounds.Width / 2;
            int cy = bounds.Y + bounds.Height / 2;
            int r = bounds.Width / 2 - 2;

            switch (icon)
            {
                case MessageBoxIcon.Information:
                    DrawCircleIcon(g, cx, cy, r, AccentInfo, "i");
                    break;
                case MessageBoxIcon.Warning:
                    DrawTriangleIcon(g, cx, cy, r, AccentWarn);
                    break;
                case MessageBoxIcon.Error:
                    DrawCrossIcon(g, cx, cy, r, AccentError);
                    break;
                case MessageBoxIcon.Question:
                    DrawCircleIcon(g, cx, cy, r, AccentQuestion, "?");
                    break;
            }
        }

        // FIX-4: All StringFormat instances wrapped in using blocks

        private static void DrawCircleIcon(Graphics g, int cx, int cy, int r, Color color, string symbol)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f))
                g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);

            using (var font = new Font("Segoe UI", r * 0.85f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(symbol, font, brush, cx, cy + 1, sf);
            }
        }

        private static void DrawTriangleIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            float h = r * 1.7f, w = r * 2f;
            var pts = new[]
            {
                new PointF(cx, cy - h / 2 + 1),
                new PointF(cx - w / 2, cy + h / 2 - 1),
                new PointF(cx + w / 2, cy + h / 2 - 1)
            };

            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillPolygon(fill, pts);
            using (var pen = new Pen(color, 2f) { LineJoin = LineJoin.Round })
                g.DrawPolygon(pen, pts);

            using (var font = new Font("Segoe UI", r * 0.7f, FontStyle.Bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString("!", font, brush, cx, cy + 4, sf);
            }
        }

        private static void DrawCrossIcon(Graphics g, int cx, int cy, int r, Color color)
        {
            using (var fill = new SolidBrush(Color.FromArgb(28, color)))
                g.FillEllipse(fill, cx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(color, 2f))
                g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);

            int s = (int)(r * 0.42f);
            using (var pen = new Pen(color, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                g.DrawLine(pen, cx + s, cy - s, cx - s, cy + s);
            }
        }

        // ============================================================
        // MOUSE HANDLING (Drag + Close button)
        // ============================================================

        // FIX-7: Drag works from entire content area (not just top 50px)
        // Click on close button → close. Click elsewhere above button panel → drag.

        private void OnMouseDownHandler(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            // Close button click
            if (_closeBtnRect.Contains(e.Location))
            {
                _result = DialogResult.Cancel;
                Close();
                return;
            }

            // Drag from anywhere above the button panel
            if (e.Y < ClientSize.Height - BtnPanelHeight)
            {
                _dragging = true;
                _dragStart = e.Location;
            }
        }

        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            // Close button hover effect
            bool wasHover = _closeHover;
            _closeHover = _closeBtnRect.Contains(e.Location);
            if (wasHover != _closeHover)
            {
                Cursor = _closeHover ? Cursors.Hand : Cursors.Default;
                Invalidate(_closeBtnRect); // repaint only close button area
            }

            // Drag
            if (_dragging)
                Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y);
        }

        private void OnMouseUpHandler(object sender, MouseEventArgs e) => _dragging = false;

        // ============================================================
        // NATIVE DROP SHADOW (Modern DWM API)
        // ============================================================

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MARGINS
        {
            public int leftWidth;
            public int rightWidth;
            public int topHeight;
            public int bottomHeight;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            try
            {
                // 1. تفعيل الظل الأصلي لنظام الويندوز (لن يختفي عند فقدان التركيز)
                var margins = new MARGINS { leftWidth = 1, rightWidth = 1, topHeight = 1, bottomHeight = 1 };
                DwmExtendFrameIntoClientArea(this.Handle, ref margins);

                // 2. إضافة لمسة جمالية (اختيارية): تدوير زوايا النافذة بشكل خفيف 
                // (هذا السطر سيعمل فقط في ويندوز 11، وسيتم تجاهله بصمت في الأنظمة الأقدم)
                int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
                int DWMWCP_ROUNDSMALL = 2;
                DwmSetWindowAttribute(this.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref DWMWCP_ROUNDSMALL, sizeof(int));
            }
            catch
            {
                // تجاهل الأخطاء بصمت في حال كان نظام التشغيل قديماً جداً ولا يدعم الميزة
            }
        }

        // ============================================================
        // HELPERS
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
            return Color.FromArgb(
                Math.Min(255, (int)(c.R + (255 - c.R) * amount)),
                Math.Min(255, (int)(c.G + (255 - c.G) * amount)),
                Math.Min(255, (int)(c.B + (255 - c.B) * amount)));
        }

        private static int Clamp(int val, int min, int max)
            => val < min ? min : val > max ? max : val;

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

        // ============================================================
        // DISPOSE
        // ============================================================

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _layoutTitleFont?.Dispose();
                _layoutBodyFont?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}