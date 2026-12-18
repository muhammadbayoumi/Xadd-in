/* ========================================================================================================
 * FILE: ModernDialog.cs
 * NAMESPACE: mbiXaddin.Infrastructure.UI
 * --------------------------------------------------------------------------------------------------------
 * Modern Fluent-design MessageBox replacement (Office 365 / Win 11 style).
 *
 * Sits on the shared design system:
 *   - Window chrome (borderless, DWM corners, fade, close button, drag, click-outside buzz) → FluentDialog.
 *   - Colors, DPI scaling, geometry                                                          → DialogTheme.
 *   - Push buttons                                                                           → FluentButton.
 * This file keeps only what is unique to a MessageBox: the accent-colored border, the severity icon,
 * the title/message layout, RTL, and the MessageBox button set.
 * ======================================================================================================== */

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Media;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.UI
{
    public sealed class ModernDialog : FluentDialog
    {
        // ── Layout (DPI-scaled via the shared theme) ──
        private static int ContentPad => DialogTheme.Scale(24);
        private static int TitleTopPad => DialogTheme.Scale(20);
        private static int IconAreaSize => DialogTheme.Scale(40);
        private static int BtnPanelHeight => DialogTheme.Scale(56);
        private static int MinFormWidth => DialogTheme.Scale(350);
        private static int MaxFormWidth => DialogTheme.Scale(550);
        private static int GapIconText => DialogTheme.Scale(16);
        private static int CloseBtnSize => DialogTheme.Scale(28);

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
        private readonly string _confirmLabel;   // SX-367 mock (#778): a confirm dialog whose button names the action
        private readonly bool _showIcon = true;
        private readonly bool _danger;            // SX-367 mock, option C2: the action drawn as Supabase's danger button
        private readonly bool _rtlMessage;        // SX-367 mock r3: an Arabic message right to left, the chrome and row left to right

        /// <summary>
        /// SX-367 mock r3: the most characters a confirm label may have. 32 of Segoe UI 9.5 pt's widest glyph ("W") measure
        /// 384 px at 96 DPI (NoPadding), within the 390 px the row leaves the label at 100 %, and both grow linearly with
        /// the DPI. Wider glyphs exist («—», «‰», «Щ», «中»), so CheckConfirmLabel also measures. In the build it is
        /// IDialogs' contract, checked by the adapter before any fallback.
        /// </summary>
        public const int MaxConfirmLabelLength = 32;

        private Panel _buttonPanel;
        private DialogResult _result = DialogResult.None;
        private FluentButton _defaultBtn;

        // ── Layout cache (computed once in BuildUi) ──
        private int _layoutTitleY, _layoutTitleX, _layoutTitleWidth, _layoutTitleHeight;
        private int _layoutIconX, _layoutTextX, _layoutTopY;
        private int _layoutTextWidth;
        private Font _layoutTitleFont;
        private Font _layoutBodyFont;
        private Bitmap _iconBitmap;   // Rendered once, blitted every frame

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

            _accent = DialogTheme.AccentFor(icon);

            RightToLeft = _isRtl ? RightToLeft.Yes : RightToLeft.No;

            BuildUi();
            WireShown();
        }

        /// <summary>
        /// SX-367 study mock (#778), never merged: Cancel then the action named by <paramref name="confirmLabel"/>, at the
        /// end of the row (Supabase's AlertDialogFooter), each button as wide as its label, Cancel focused (APG).
        /// The label must pass <see cref="CheckConfirmLabel"/>, which the adapter calls first, before any fallback.
        /// </summary>
        public ModernDialog(string message, string title, string confirmLabel, bool isRtl, bool showIcon, bool danger = false,
            bool rtlMessageOnly = false)
            : this(message, title, MessageBoxIcon.Question, MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1, isRtl,
                RequireLabel(confirmLabel), showIcon, danger, rtlMessageOnly)
        {
        }

        private static string RequireLabel(string confirmLabel)
        {
            CheckConfirmLabel(confirmLabel);
            return confirmLabel;
        }

        /// <summary>
        /// SX-367 mock r4: the contract's check, run by the adapter before DialogHelper's fallback chain, so a module bug
        /// fails loudly. A label is 1 to <see cref="MaxConfirmLabelLength"/> characters, and its row (Cancel, the spacing,
        /// the action) fits the dialog's widest content. Both the measure and the room scale linearly with the process's
        /// DPI, so the answer is the same at every scale; the measure catches glyphs wider than "W" («—», «中»).
        /// </summary>
        public static void CheckConfirmLabel(string confirmLabel)
        {
            if (string.IsNullOrWhiteSpace(confirmLabel))
                throw new ArgumentException("A confirmation names its action.", nameof(confirmLabel));
            if (confirmLabel.Length > MaxConfirmLabelLength)
                throw new ArgumentException($"A confirm label has at most {MaxConfirmLabelLength} characters.", nameof(confirmLabel));
            int row = LabelButtonWidth("Cancel") + DialogTheme.ButtonSpacing + LabelButtonWidth(confirmLabel);
            if (row > MaxFormWidth - ContentPad * 2)
                throw new ArgumentException("The confirm label is too wide for the dialog beside Cancel.", nameof(confirmLabel));
        }

        private ModernDialog(string message, string title, MessageBoxIcon icon, MessageBoxButtons buttons,
            MessageBoxDefaultButton defaultButton, bool isRtl, string confirmLabel, bool showIcon, bool danger, bool rtlMessage)
        {
            _danger = danger;
            _rtlMessage = rtlMessage;
            _message = message ?? "";
            _title = title ?? "";
            _icon = icon;
            _buttons = buttons;
            _defaultButton = defaultButton;
            _isRtl = isRtl;
            _confirmLabel = confirmLabel;
            _showIcon = showIcon;
            _accent = DialogTheme.AccentFor(icon);
            RightToLeft = _isRtl ? RightToLeft.Yes : RightToLeft.No;
            BuildUi();
            WireShown();
        }

        private int IconBlock => _showIcon ? IconAreaSize + GapIconText : 0;

        public DialogResult Result => _result;

        // ── Chrome overrides ─────────────────────────────────────────

        protected override Color BorderColor => _accent;
        protected override float BorderWidth => 1.5f;
        protected override int DragRegionBottom => ClientSize.Height - BtnPanelHeight;

        // Escape and the close (X) button cancel the dialog.
        protected override void OnCloseRequested()
        {
            _result = DialogResult.Cancel;
            Close();
        }

        private void WireShown()
        {
            Shown += (s, e) =>
            {
                if (_defaultBtn != null) { ActiveControl = _defaultBtn; _defaultBtn.Focus(); }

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
        // BUILD UI
        // ════════════════════════════════════════════════════════════

        private void BuildUi()
        {
            int textAreaWidth = MaxFormWidth - ContentPad * 2 - IconBlock;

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

            int textBlockWidth = Math.Max(Math.Max(titleSize.Width, bodySize.Width + IconBlock), ButtonRowWidth());

            _layoutTitleY = TitleTopPad;
            _layoutTitleHeight = titleSize.Height;
            _layoutTopY = _layoutTitleY + _layoutTitleHeight + DialogTheme.Scale(16);

            int contentHeight = _showIcon ? Math.Max(IconAreaSize, bodySize.Height) : bodySize.Height;
            int formWidth = DialogTheme.Clamp(ContentPad + textBlockWidth + ContentPad, MinFormWidth, MaxFormWidth);
            // + SignatureHeight: the base class paints the product mark in a band at the very bottom.
            // Without reserving it the band fell inside the button panel — which is a CONTROL, and a
            // control paints over the form's OnPaint, so the signature was drawn and then covered. It
            // was not missing; it was underneath.
            int formHeight = _layoutTopY + contentHeight + ContentPad + BtnPanelHeight + SignatureHeight;

            ClientSize = new Size(formWidth, formHeight);

            _layoutTitleX = _isRtl ? (formWidth - ContentPad - titleSize.Width) : ContentPad;
            _layoutTitleWidth = titleSize.Width;
            _layoutIconX = _isRtl ? (formWidth - ContentPad - IconAreaSize) : ContentPad;
            _layoutTextX = _isRtl
                ? (formWidth - ContentPad - IconBlock - textAreaWidth)
                : (ContentPad + IconBlock);
            _layoutTextWidth = _rtlMessage ? formWidth - ContentPad * 2 - IconBlock : textAreaWidth;

            // Pre-render icon to bitmap once — blitted each frame instead of re-drawing vectors
            _iconBitmap = _showIcon ? RenderIconToBitmap(_icon, IconAreaSize) : null;

            // Button panel
            _buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = BtnPanelHeight, BackColor = DialogTheme.Surface };
            BuildButtons();
            Controls.Add(_buttonPanel);
        }

        // ════════════════════════════════════════════════════════════
        // PAINT  (title + icon + message; border & close button = base)
        // ════════════════════════════════════════════════════════════

        protected override void PaintContent(Graphics g)
        {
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
                DialogTheme.Body,
                TextFormatFlags.WordBreak | (_isRtl || _rtlMessage ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left));
        }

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
                // Prevent black fringing on the transparent background.
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                int cx = size / 2, cy = size / 2, r = size / 2 - 2;
                switch (icon)
                {
                    case MessageBoxIcon.Information: DrawCircleIcon(g, cx, cy, r, DialogTheme.AccentPrimary, "i"); break;
                    case MessageBoxIcon.Warning: DrawTriangleIcon(g, cx, cy, r, DialogTheme.AccentWarn); break;
                    case MessageBoxIcon.Error: DrawCrossIcon(g, cx, cy, r, DialogTheme.AccentError); break;
                    case MessageBoxIcon.Question: DrawCircleIcon(g, cx, cy, r, DialogTheme.AccentQuestion, "?"); break;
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
                bool primary = _confirmLabel != null ? def.Result == DialogResult.Yes : (i == 0);

                var btn = new FluentButton
                {
                    Text = def.Text,
                    IsPrimary = primary,
                    IsDanger = primary && _danger,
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

            int bh = DialogTheme.ButtonHeight, sp = DialogTheme.ButtonSpacing;
            int total = ButtonRowWidth();
            int x = _isRtl ? ContentPad : (_buttonPanel.Width - ContentPad - total);
            int y = (_buttonPanel.Height - bh) / 2 - 4;

            for (int i = 0; i < n; i++)
            {
                int idx = _isRtl ? (n - 1 - i) : i;
                Control button = _buttonPanel.Controls[idx];
                int bw = ButtonWidthFor(button.Text);
                button.SetBounds(x, y, bw, bh);
                x += bw + sp;
            }
        }

        /// <summary>
        /// The fixed width, or for the confirm mock the label's width plus 10 px each side: the alert dialog's buttons are
        /// size `tiny` (alert-dialog.tsx@86c813ec:338,377), `px-2.5` (packages/ui/src/lib/constants.ts@86c813ec:54,96),
        /// measured without GDI's own padding (NoPadding). Never narrower than the family's button (DialogTheme.ButtonWidth).
        /// </summary>
        private int ButtonWidthFor(string text) => _confirmLabel == null ? DialogTheme.ButtonWidth : LabelButtonWidth(text);

        private static int LabelButtonWidth(string text)
        {
            // On .NET Framework, MeasureText honours NoPadding only with a device context: the screen's, at the process's DPI.
            using (Font font = DialogTheme.FontBody())
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                return Math.Max(DialogTheme.ButtonWidth,
                    TextRenderer.MeasureText(screen, text, font, Size.Empty, TextFormatFlags.NoPadding).Width + DialogTheme.Scale(20));
        }

        private int ButtonRowWidth()
        {
            var defs = GetButtonDefs();
            int total = 0;
            foreach (var def in defs) total += ButtonWidthFor(def.Text);
            return total + (defs.Length - 1) * DialogTheme.ButtonSpacing;
        }

        private (string Text, DialogResult Result)[] GetButtonDefs()
        {
            if (_confirmLabel != null) return new[] { ("Cancel", DialogResult.No), (_confirmLabel, DialogResult.Yes) };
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
        // DISPOSE — release every GDI object owned by this dialog
        // ════════════════════════════════════════════════════════════

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _layoutTitleFont?.Dispose();
                _layoutBodyFont?.Dispose();
                _iconBitmap?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
