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

        // ── Confirm mode (SX-367, study #778): the button names the action ──
        private readonly string _confirmLabel;    // null outside confirm mode
        private readonly bool _showIcon = true;   // a confirmation draws no icon (#778, the owner's A1)
        private readonly bool _rtlTitle;          // confirm mode: an Arabic title reads right to left on its own
        private readonly bool _rtlMessage;        // confirm mode: an Arabic message reads right to left on its own

        /// <summary>
        /// The most characters a confirm label may have. 32 of Segoe UI 9.5 pt's widest Latin glyph ("W") measure 384 px
        /// at 96 DPI without GDI's padding, within the 390 px the row leaves the label at 100 % (#778). Wider glyphs exist
        /// («—», «中»), so <see cref="CheckConfirmLabel"/> also measures.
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
        // CONSTRUCTORS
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
        /// A confirmation whose button names the action (SX-367, study #778): Cancel, then the action, at the end of the
        /// row (Supabase's AlertDialogFooter); each button as wide as its label; Cancel the default and first focus (APG);
        /// no icon. The window stays left to right, because its words are the interface's: an Arabic title or message
        /// reads right to left on its own (#802). The label must pass <see cref="CheckConfirmLabel"/>.
        /// </summary>
        public ModernDialog(string message, string title, string confirmLabel)
        {
            CheckConfirmLabel(confirmLabel);
            _message = message ?? "";
            _title = title ?? "";
            _icon = MessageBoxIcon.Question;
            _buttons = MessageBoxButtons.YesNo;
            _defaultButton = MessageBoxDefaultButton.Button1;   // the first button in confirm mode is Cancel
            _isRtl = false;
            _confirmLabel = confirmLabel;
            _showIcon = false;
            _rtlTitle = IsArabic(_title);
            _rtlMessage = IsArabic(_message);
            _accent = DialogTheme.AccentFor(_icon);
            RightToLeft = RightToLeft.No;

            BuildUi();
            WireShown();
        }

        /// <summary>
        /// The contract's check of a confirm label, run before any dialog is built so that a module bug fails loudly
        /// and never reaches a fallback: 1 to <see cref="MaxConfirmLabelLength"/> characters with no white space at either
        /// end, and a row (Cancel, the spacing, the action) that fits the dialog's widest content at the process's DPI.
        /// </summary>
        public static void CheckConfirmLabel(string confirmLabel)
        {
            if (string.IsNullOrWhiteSpace(confirmLabel))
                throw new ArgumentException("A confirmation names its action.", nameof(confirmLabel));
            if (confirmLabel.Trim() != confirmLabel)
                throw new ArgumentException("A confirm label has no white space at either end.", nameof(confirmLabel));
            if (confirmLabel.Length > MaxConfirmLabelLength)
                throw new ArgumentException($"A confirm label has at most {MaxConfirmLabelLength} characters.", nameof(confirmLabel));
            if (ConfirmRowWidth(confirmLabel) > MaxFormWidth - ContentPad * 2)
                throw new ArgumentException("The confirm label is too wide for the dialog beside Cancel.", nameof(confirmLabel));
        }

        /// <summary>
        /// Whether a text carries any Arabic letter: the one source of that rule. DialogHelper turns a whole dialog right
        /// to left by it, a confirmation one block (#802), and the gallery routes its cases by it.
        /// </summary>
        internal static bool IsArabic(string text) => !string.IsNullOrWhiteSpace(text) && ArabicPattern.IsMatch(text);

        private static readonly System.Text.RegularExpressions.Regex ArabicPattern =
            new System.Text.RegularExpressions.Regex(@"\p{IsArabic}", System.Text.RegularExpressions.RegexOptions.Compiled);

        private int IconBlock => _showIcon ? IconAreaSize + GapIconText : 0;

        public DialogResult Result => _result;

        /// <summary>Whether the user chose the action (Yes); Cancel, Escape and the close button never confirm.</summary>
        public bool Confirmed => _result == DialogResult.Yes;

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

            // A title was measured in a box that leaves the close button out, so the dialog it sizes leaves room for it too.
            int textBlockWidth = Math.Max(Math.Max(titleSize.Width + CloseBtnSize, bodySize.Width + IconBlock), ButtonRowWidth());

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

            // An Arabic title in a left-to-right confirmation is set right within the box it was measured in, which ends
            // before the close button (the dialog is sized for both, above); a mirrored dialog moves the close button left.
            _layoutTitleX = _isRtl ? (formWidth - ContentPad - titleSize.Width)
                          : _rtlTitle ? (formWidth - ContentPad - CloseBtnSize - titleSize.Width)
                          : ContentPad;
            _layoutTitleWidth = titleSize.Width;
            _layoutIconX = _isRtl ? (formWidth - ContentPad - IconAreaSize) : ContentPad;
            _layoutTextX = _isRtl
                ? (formWidth - ContentPad - IconBlock - textAreaWidth)
                : (ContentPad + IconBlock);
            // An Arabic message in a left-to-right confirmation is set right within the content, not the widest area.
            _layoutTextWidth = _rtlMessage ? formWidth - ContentPad * 2 - IconBlock : textAreaWidth;

            // Pre-render icon to bitmap once — blitted each frame instead of re-drawing vectors
            _iconBitmap = _showIcon ? RenderIconToBitmap(_icon, IconAreaSize) : null;

            // Button panel
            _buttonPanel = new Panel { Dock = DockStyle.Bottom, Height = BtnPanelHeight, BackColor = DialogTheme.Surface };
            // A docked child paints over the border the form draws: the row draws its own part of it.
            _buttonPanel.Paint += (s, e) => DrawBorderUnder(_buttonPanel, e.Graphics);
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
                TextFormatFlags.WordBreak | Direction(_isRtl, _rtlTitle));

            // Icon — blit pre-rendered bitmap (fast, no vector math per frame)
            if (_iconBitmap != null)
                g.DrawImage(_iconBitmap, _layoutIconX, _layoutTopY, IconAreaSize, IconAreaSize);

            // Body
            TextRenderer.DrawText(g, _message, _layoutBodyFont,
                new Rectangle(_layoutTextX, _layoutTopY + 2, _layoutTextWidth,
                    ClientSize.Height - _layoutTopY - BtnPanelHeight),
                DialogTheme.Body,
                TextFormatFlags.WordBreak | Direction(_isRtl, _rtlMessage));
        }

        /// <summary>A mirrored dialog sets its text right; a confirmation's Arabic block reads right to left and sits right.</summary>
        internal static TextFormatFlags Direction(bool mirrored, bool arabicBlock) =>
            mirrored ? TextFormatFlags.Right
            : arabicBlock ? TextFormatFlags.Right | TextFormatFlags.RightToLeft
            : TextFormatFlags.Left;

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
                // In confirm mode the action is the primary, though Cancel comes first.
                bool primary = _confirmLabel != null ? def.Result == DialogResult.Yes : (i == 0);

                var btn = new FluentButton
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

            int bh = DialogTheme.ButtonHeight, sp = DialogTheme.ButtonSpacing;
            int x = _isRtl ? ContentPad : (_buttonPanel.Width - ContentPad - ButtonRowWidth());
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

        /// <summary>The family's fixed width, or in confirm mode the label's own width (<see cref="LabelButtonWidth"/>).</summary>
        private int ButtonWidthFor(string text) => _confirmLabel == null ? DialogTheme.ButtonWidth : LabelButtonWidth(text);

        private int ButtonRowWidth() => RowWidth(GetButtonDefs(), ButtonWidthFor);

        /// <summary>The row a confirmation draws for this label, the one source for the check and the layout: Cancel, then the action.</summary>
        private static (string Text, DialogResult Result)[] ConfirmButtons(string confirmLabel) =>
            new[] { (CancelText, DialogResult.No), (confirmLabel, DialogResult.Yes) };

        /// <summary>The width of the row a confirmation draws for this label.</summary>
        internal static int ConfirmRowWidth(string confirmLabel) => RowWidth(ConfirmButtons(confirmLabel), LabelButtonWidth);

        private static int RowWidth((string Text, DialogResult Result)[] defs, Func<string, int> widthOf)
        {
            int total = 0;
            foreach (var def in defs) total += widthOf(def.Text);
            return total + (defs.Length - 1) * DialogTheme.ButtonSpacing;
        }

        /// <summary>
        /// A confirm button: its label plus 10 px each side, the alert dialog's size `tiny`
        /// (alert-dialog.tsx@86c813ec:338,377; `px-2.5`, packages/ui/src/lib/constants.ts@86c813ec:54,96), measured without
        /// GDI's own padding; never narrower than the family's button. On .NET Framework, MeasureText honours NoPadding only
        /// with a device context, so the screen's is given, at the process's DPI, the DPI the button draws at.
        /// </summary>
        internal static int LabelButtonWidth(string text)
        {
            using (Font font = DialogTheme.FontBody())
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                return Math.Max(DialogTheme.ButtonWidth,
                    TextRenderer.MeasureText(screen, text, font, Size.Empty, TextFormatFlags.NoPadding).Width + DialogTheme.Scale(20));
        }

        internal const string CancelText = "Cancel";

        private (string Text, DialogResult Result)[] GetButtonDefs()
        {
            if (_confirmLabel != null) return ConfirmButtons(_confirmLabel);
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
