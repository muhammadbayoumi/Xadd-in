using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;
using Oxygen.Tokens;

#pragma warning disable CS1591 // MOCK (#887): never merges
namespace mbi.platform.window
{
    /// <summary>MOCK (#887, never merges): which design system lays the card out (Q5).</summary>
    public enum AlertLook
    {
        /// <summary>
        /// 5C, Clay's source (Oxygen 0029): Claude desktop's own confirm ("Delete session?"), measured from the owner's
        /// crop, 2026-12-19, light theme only, app version not given. Read at 150 %: a 400-wide card in the card fill,
        /// padding 24, a Semibold title, 8 to a grey body, 24 to the buttons at the end; no rules. Cancel grey-filled with no
        /// edge; the destructive action a pale red fill with red words, no edge at rest (the red outline in the crop is its focus ring). Corner about 12 (Windows 11 gives 8).
        /// </summary>
        Claude,

        /// <summary>
        /// 5A, Mint's source: Supabase's AlertDialog (packages/ui/src/components/shadcn/ui/alert-dialog.tsx@86c813ec:122-252):
        /// bg-dash-sidebar (= background, compat.css@86c813ec:38), border, rounded-lg, max-w-sm; the title text-base with
        /// border-b, px-5 py-3; the description text-sm foreground-light, px-5 pt-3.5 pb-4; the footer border-t, py-3 px-5.
        /// </summary>
        Supabase,

        /// <summary>
        /// 5B, Fluent's ContentDialog (learn.microsoft.com/windows/apps/design/controls/dialogs-and-flyouts/dialogs):
        /// 24 padding, the title 20 Semibold, the body 14, a command band of its own fill, its buttons of equal width.
        /// </summary>
        Fluent,
    }

    /// <summary>MOCK (#887, M4): the button row's sizes.</summary>
    public enum AlertRow
    {
        /// <summary>#778/#822's approved confirm: buttons 28 high, at least 84 wide, Segoe UI 9.5 pt; the card to 550.</summary>
        Approved,

        /// <summary>The look's own row: Supabase's tiny (26, text-xs), Claude's measured (28 at 150 %: Cancel's fill is 42 px in the crop; 14 px type), Fluent's 32.</summary>
        Source,
    }

    /// <summary>MOCK (#887): the card's one action.</summary>
    public enum AlertAction
    {
        /// <summary>Nothing to decide: one button, Close.</summary>
        CloseOnly,

        /// <summary>The pack's brand fill, its words in brand-fill-foreground (M3).</summary>
        Primary,

        /// <summary>The danger variant (Supabase Button.tsx@86c813ec:80-86; Claude's measured Delete).</summary>
        Destructive,
    }

    /// <summary>
    /// MOCK (#887, never merges): one card for the window's confirm (G2) and for the family's messages. Over the window it
    /// is modal: the window is disabled and its whole client dims (Supabase's overlay is fixed inset-0, M6), the dim never
    /// takes activation, a press on it does nothing. Alone it is owned by the window the user acted in (Excel's for a
    /// ribbon click) at that window's DPI. Colours from <see cref="WindowTheme"/> (#812), sizes by <see cref="DpiScale"/>
    /// (#813), type <see cref="SceneRenderer.LabelTypeface"/>, direction by <see cref="Bidi"/> for title and message each
    /// (#802), the edge through <see cref="IWindowFrameApi"/> (S9).
    /// </summary>
    public sealed class AlertCard : Form
    {
        // M5: the card grows from its look's width to #822's widest, so a 32-"W" label fits beside Cancel.
        public const int MaxWidth = 550;
        public const int MaxLabelLength = 32;

        private WindowTheme _theme;
        private readonly AlertLook _look;
        private readonly AlertRow _row;
        private readonly int _dpi;
        private readonly int _maxHeight;
        private readonly string _title;
        private readonly string _message;
        private readonly IWindowFrameApi _frame;
        private readonly Font _titleFont;
        private readonly Font _bodyFont;
        private readonly Font _buttonFont;
        private readonly CardButton _cancel;
        private readonly CardButton _action;
        private readonly BodyView _body;
        private readonly CloseGlyph _x;
        private readonly int _toneMark;
        private Rectangle _titleBox, _band, _markBox;
        private bool _drawnEdge;
        private Bitmap _mark;
        private CardButton _second;

        public AlertCard(WindowTheme theme, int dpi, AlertLook look, string title, string message, AlertAction action,
            string actionLabel, int toneMark = 0, AlertRow row = AlertRow.Approved, int maxHeight = 0, IWindowFrameApi frame = null)
        {
            if (action != AlertAction.CloseOnly) CheckConfirmLabel(actionLabel, look, row, dpi);
            _toneMark = toneMark;
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _look = look;
            _row = row;
            _dpi = dpi;
            _maxHeight = maxHeight;
            _title = title;
            _message = message;
            _frame = frame;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            Text = title;
            AccessibleName = title;
            AccessibleDescription = message;
            AccessibleRole = AccessibleRole.Dialog;
            DoubleBuffered = true;
            BackColor = Fill;
            _titleFont = TitleFont(look, dpi);
            _bodyFont = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            _buttonFont = ButtonFontFor(look, row, dpi);

            // Round 5, S2: the tab order reads as the card does: the body (a stop only when it scrolls), Cancel, the second, the action.
            _body = new BodyView(this) { Name = "body", TabIndex = 0 };
            Controls.Add(_body);
            if (CloseX)
            {
                _x = new CloseGlyph(this) { Name = "x", TabStop = false };
                _x.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
                Controls.Add(_x);
            }
            _cancel = new CardButton(this, action == AlertAction.CloseOnly ? "Close" : "Cancel", AlertAction.CloseOnly) { Name = "cancel", TabIndex = 1 };
            _cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_cancel);
            CancelButton = _cancel;
            if (action != AlertAction.CloseOnly && SecondLabel != null)
            {
                _second = new CardButton(this, SecondLabel, AlertAction.CloseOnly) { Name = "second", TabIndex = 2 };
                _second.Click += (s, e) => { DialogResult = DialogResult.No; Close(); };
                Controls.Add(_second);
            }
            if (action != AlertAction.CloseOnly)
            {
                _action = new CardButton(this, actionLabel, action) { Name = "action", TabIndex = 3 };
                _action.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(_action);
            }
            // #778: Cancel is the default and first focus, so Enter never runs the action unasked. Claude's own confirm
            // opens with its ring on Delete: a conflict recorded for the owner (Q6), not followed here.
            AcceptButton = _cancel;
            ActiveControl = _cancel;
            Lay();
        }

        internal Color Fill => _theme.IsContrast ? SystemColors.Window
            : _look == AlertLook.Fluent ? _theme.AvatarFill
            : _look == AlertLook.Claude ? Tokens.Card : _theme.Background;

        internal WindowTheme Theme => _theme;
        internal AlertLook Look => _look;
        internal Font ButtonFont => _buttonFont;
        internal WinFormsColors Tokens => new WinFormsColors(PackOf(_theme).Colors);

        /// <summary>
        /// MOCK (round 3, M2; Q10): the X close at the title's end, as #778 row 8b and #822 keep it (10A). False draws 10B,
        /// Claude's and Supabase's alert dialog, which have none. The X answers as Cancel and Esc do.
        /// </summary>
        public static bool CloseX = true;

        /// <summary>
        /// MOCK (round 4, M3; Q11): a second answer that is not Cancel, for the family's one three-way confirm
        /// ("Excel is Running", UpdateService.cs:541: force close / proceed / abort). Fluent's ContentDialog has Primary,
        /// Secondary and Close; in a row whose action is last the order is Cancel, the second, the action. It answers No;
        /// Esc and the X still answer Cancel. Null draws the card's usual two buttons.
        /// </summary>
        public static string SecondLabel;

        /// <summary>MOCK: stands in for a card opened from the keyboard, where Windows shows focus cues (S6).</summary>
        public bool KeyboardCues { get; set; }

        internal int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        // D9: headings in Segoe UI Semibold (GDI names the weight as its own family); Supabase's title is Regular.
        private static Font TitleFont(AlertLook look, int dpi) =>
            new Font(look == AlertLook.Supabase ? SceneRenderer.LabelTypeface : SceneRenderer.LabelTypeface + " Semibold",
                DpiScale.ToPixels(look == AlertLook.Fluent ? 20 : 16, dpi), FontStyle.Regular, GraphicsUnit.Pixel);

        private static Font ButtonFontFor(AlertLook look, AlertRow row, int dpi)
        {
            // #822: Segoe UI 9.5 pt, as DialogTheme.FontBody, at this card's DPI.
            if (row == AlertRow.Approved) return new Font(SceneRenderer.LabelTypeface, 9.5f * dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel);
            int px = look == AlertLook.Supabase ? 12 : 14;
            return new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(px, dpi), FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private static int Pad(AlertLook look) => look == AlertLook.Supabase ? 20 : 24;
        private static int BaseWidth(AlertLook look) => look == AlertLook.Supabase ? 384 : look == AlertLook.Claude ? 400 : 448;
        private static int ButtonHeight(AlertLook look, AlertRow row) =>
            row == AlertRow.Approved ? 28 : look == AlertLook.Supabase ? 26 : look == AlertLook.Claude ? 28 : 32;
        // Round 8, S1: Claude's own row sets its buttons by the words: Cancel's fill is 88 px in the crop, 59 at 150 %.
        private static int ButtonSide(AlertLook look, AlertRow row) => look == AlertLook.Supabase ? 10 : look == AlertLook.Claude && row == AlertRow.Source ? 5 : 12;
        private static int MinButton(AlertRow row) => row == AlertRow.Approved ? 84 : 0;

        // S4, O2: the focus ring lies 2 outside the fill (Claude's measured ring-offset), so each button's bounds carry 3
        // round the fill at rest too: the fill keeps its size when the ring comes.
        internal const int RingMargin = 3;

        private static int ButtonWidth(string text, Font font, AlertLook look, AlertRow row, int dpi) =>
            Math.Max(DpiScale.ToPixels(MinButton(row), dpi),
                TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width + 2 * DpiScale.ToPixels(ButtonSide(look, row), dpi) + 2);

        private static int RowWidth(string label, Font font, AlertLook look, AlertRow row, int dpi) =>
            ButtonWidth("Cancel", font, look, row, dpi) + DpiScale.ToPixels(8, dpi) + ButtonWidth(label, font, look, row, dpi);

        /// <summary>
        /// M5: IDialogs.Confirm's label contract re-derived on the card: 1 to 32 characters, no white space at either end,
        /// and Cancel, the gap and the action fit the widest card (550) inside its padding at this DPI. #822's tests hold:
        /// 32 × "W" fits; 33 characters, or 32 of a wider glyph, are refused.
        /// </summary>
        public static void CheckConfirmLabel(string label, AlertLook look, AlertRow row, int dpi)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("A confirmation names its action.", nameof(label));
            if (label.Trim() != label) throw new ArgumentException("A confirm label has no white space at either end.", nameof(label));
            if (label.Length > MaxLabelLength) throw new ArgumentException($"A confirm label has at most {MaxLabelLength} characters.", nameof(label));
            using (Font f = ButtonFontFor(look, row, dpi))
                if (RowWidth(label, f, look, row, dpi) > DpiScale.ToPixels(MaxWidth - 2 * Pad(look), dpi))
                    throw new ArgumentException("The confirm label is too wide for the card beside Cancel.", nameof(label));
        }

        private TextFormatFlags TitleFlags => TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding
            | (Bidi.IsRightToLeft(_title) ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : 0);

        internal TextFormatFlags BodyFlags => TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding
            | (Bidi.IsRightToLeft(_message) ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : 0);

        internal string Message => _message;
        internal IWindowFrameApi Frame => _frame;
        internal Font BodyFont => _bodyFont;
        internal Color BodyColour => _theme.IsContrast ? SystemColors.WindowText
            : _look == AlertLook.Fluent ? _theme.Foreground
            : _look == AlertLook.Claude ? PackColours.Over(Fill, Tokens.TertiaryForeground) : _theme.MutedForeground;

        private void Lay()
        {
            int pad = Px(Pad(_look));
            int bh = Px(ButtonHeight(_look, _row)), gap = Px(8);
            int cw = ButtonWidth(_cancel.Text, _buttonFont, _look, _row, _dpi);
            int aw = _action == null ? 0 : ButtonWidth(_action.Text, _buttonFont, _look, _row, _dpi);
            int sw = _second == null ? 0 : ButtonWidth(_second.Text, _buttonFont, _look, _row, _dpi);
            int row = (_action == null ? cw : cw + gap + aw) + (_second == null ? 0 : sw + gap);
            // Fluent's three buttons are of equal width: the widest sets all three (round 4, M3).
            if (_look == AlertLook.Fluent && _second != null) row = 3 * Math.Max(cw, Math.Max(aw, sw)) + 2 * gap;
            // M5: the card grows to fit its row, never past 550.
            int width = Math.Min(Px(MaxWidth), Math.Max(Px(BaseWidth(_look)), row + 2 * pad));
            int inner = width - 2 * pad;
            int mark = _toneMark == 0 ? 0 : Px(16) + Px(8);
            int xw = _x == null ? 0 : Px(28) + Px(8);
            Size titleSize = TextRenderer.MeasureText(_title, _titleFont, new Size(inner - mark - xw, int.MaxValue), TitleFlags);
            Size bodySize = TextRenderer.MeasureText(_message, _bodyFont, new Size(inner, int.MaxValue), BodyFlags);
            int titleTop = _look == AlertLook.Supabase ? Px(12) : pad;
            bool rtlTitle = Bidi.IsRightToLeft(_title);
            _titleBox = new Rectangle(rtlTitle ? pad + xw : pad + mark, titleTop, inner - mark - xw, titleSize.Height);
            // #822: the X at the top end (start in a right-to-left title), centred on the title's first line.
            if (_x != null)
                _x.Bounds = new Rectangle(rtlTitle ? pad - Px(6) : width - pad - Px(28) + Px(6), titleTop + (_titleFont.Height - Px(28)) / 2, Px(28), Px(28));
            _markBox = mark == 0 ? Rectangle.Empty
                : new Rectangle(rtlTitle ? width - pad - Px(16) : pad, titleTop + (_titleFont.Height - Px(16)) / 2, Px(16), Px(16));
            int bodyTop = _look == AlertLook.Supabase ? _titleBox.Bottom + Px(12) + Px(14)
                : _titleBox.Bottom + Px(_look == AlertLook.Fluent ? 12 : 8);
            int afterBody = _look == AlertLook.Supabase ? Px(16) : pad;
            int bandHeight = _look == AlertLook.Supabase ? Px(12) + bh + Px(12) : _look == AlertLook.Fluent ? pad + bh + pad : bh + pad;
            // S7: a long message scrolls inside the card, which keeps 32 off the owner's top and bottom (Supabase py-8).
            int bodyHeight = bodySize.Height;
            if (_maxHeight > 0)
            {
                int room = _maxHeight - 2 * Px(32) - bodyTop - afterBody - bandHeight;
                if (room > Px(40) && bodyHeight > room) bodyHeight = room;
            }
            _body.Bounds = new Rectangle(pad, bodyTop, inner, bodyHeight);
            _body.ContentHeight = bodySize.Height;
            int y = _body.Bottom + afterBody;
            _band = new Rectangle(0, y, width, bandHeight);
            int top = _look == AlertLook.Supabase ? y + Px(12) : _look == AlertLook.Fluent ? y + pad : y;
            int m = Px(RingMargin);
            if (_look == AlertLook.Fluent)
            {
                int each = _action == null ? (inner - gap) / 2 : (inner - gap) / 2;
                if (_second != null)
                {
                    // Fluent ContentDialog: Primary, Secondary, Close, of equal width.
                    each = (inner - 2 * gap) / 3;
                    _action.Bounds = Rectangle.Inflate(new Rectangle(pad, top, each, bh), m, m);
                    _second.Bounds = Rectangle.Inflate(new Rectangle(pad + each + gap, top, each, bh), m, m);
                    _cancel.Bounds = Rectangle.Inflate(new Rectangle(pad + 2 * (each + gap), top, each, bh), m, m);
                }
                else if (_action != null)
                {
                    // Fluent: the primary first, at the start (O4: its visual order differs from the tab order).
                    _action.Bounds = Rectangle.Inflate(new Rectangle(pad, top, each, bh), m, m);
                    _cancel.Bounds = Rectangle.Inflate(new Rectangle(pad + each + gap, top, each, bh), m, m);
                }
                else _cancel.Bounds = Rectangle.Inflate(new Rectangle(pad + inner - each, top, each, bh), m, m);
            }
            else
            {
                int right = width - pad;
                if (_action != null)
                {
                    _action.Bounds = Rectangle.Inflate(new Rectangle(right - aw, top, aw, bh), m, m);
                    right -= aw + gap;
                }
                if (_second != null)
                {
                    _second.Bounds = Rectangle.Inflate(new Rectangle(right - sw, top, sw, bh), m, m);
                    right -= sw + gap;
                }
                _cancel.Bounds = Rectangle.Inflate(new Rectangle(right - cw, top, cw, bh), m, m);
            }
            ClientSize = new Size(width, _band.Bottom);
        }

        /// <summary>MOCK (S7): the Office theme changes while the card is open: it takes the new pack at once.</summary>
        public void Retheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _mark?.Dispose();
            _mark = null;
            BackColor = Fill;
            _body.Recolour();
            if (IsHandleCreated) SetEdge();
            Invalidate(true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11 rounds the corners (DWMWA_WINDOW_CORNER_PREFERENCE = round, 8 px). MOCK: the build adds a corner
            // call to IWindowFrameApi (S9); before Windows 11 nothing rounds and the card draws its own 1-px edge.
            int round = 2;
            if (Environment.OSVersion.Version.Build >= 22000) DwmSetWindowAttribute(Handle, 33, ref round, 4);
            SetEdge();
        }

        private void SetEdge()
        {
            Color edge = _theme.IsContrast ? SystemColors.WindowText : PackColours.Over(Fill, Tokens.Border);
            _drawnEdge = _frame == null || !_frame.SetEdgeColour(Handle, edge);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000; // CS_DROPSHADOW
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color text = _theme.IsContrast ? SystemColors.WindowText : _theme.Foreground;
            Color line = _theme.IsContrast ? SystemColors.WindowText : PackColours.Over(Fill, Tokens.Border);
            TextRenderer.DrawText(g, _title, _titleFont, _titleBox, text, TitleFlags);
            if (_toneMark != 0)
            {
                // O3: part 3's banner mark exactly: the same Lucide icon in the same colour (PageColours.Icon).
                if (_mark == null)
                {
                    BannerKind kind = _toneMark == 1 ? BannerKind.Info : _toneMark == 2 ? BannerKind.Warning : BannerKind.StopsWork;
                    string name = kind == BannerKind.Info ? "info" : kind == BannerKind.Warning ? "triangle-alert" : "circle-x";
                    _mark = LucideIcons.Draw(name, _theme.Page.Icon(kind), _dpi);
                }
                g.DrawImageUnscaled(_mark, _markBox.Left + (_markBox.Width - _mark.Width) / 2, _markBox.Top + (_markBox.Height - _mark.Height) / 2);
            }
            using (var pen = new Pen(line))
            {
                if (_look == AlertLook.Supabase)
                {
                    int rule = _titleBox.Bottom + Px(12);
                    g.DrawLine(pen, 0, rule, Width, rule);
                    g.DrawLine(pen, 0, _band.Top, Width, _band.Top);
                }
                else if (_look == AlertLook.Fluent)
                {
                    using (var band = new SolidBrush(_theme.IsContrast ? SystemColors.Window : _theme.Background))
                        g.FillRectangle(band, _band);
                    g.DrawLine(pen, 0, _band.Top, Width, _band.Top);
                }
                if (_drawnEdge) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
                if (_body.Focused)
                    using (var ring = new Pen(_theme.IsContrast ? SystemColors.Highlight : _theme.Focus, Math.Max(1, Px(1))))
                        g.DrawRectangle(ring, Rectangle.Inflate(_body.Bounds, Px(2), Px(2)));
            }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            return base.ProcessDialogKey(keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _titleFont.Dispose(); _bodyFont.Dispose(); _buttonFont.Dispose(); _mark?.Dispose(); }
            base.Dispose(disposing);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>
        /// MOCK (M6, M7): the card, modal over <paramref name="window"/>. The window is disabled as a modal loop disables
        /// its owner; its whole client lies under the dim (Supabase's overlay is fixed inset-0, alert-dialog.tsx@86c813ec:112;
        /// the concept says only "the window dims"); the dim never activates, so a press on it does nothing and the card
        /// keeps the keyboard; nothing is TopMost, so Alt+Tab puts both behind other apps with their window. The build runs
        /// the card in a real modal loop (ShowDialog); the gallery cannot block, so it disables the window itself.
        /// </summary>
        public static AlertCard ShowOver(Form window, WindowTheme theme, AlertLook look, string title, string message,
            AlertAction action, string label, AlertRow row = AlertRow.Approved, IWindowFrameApi frame = null)
        {
            int dpi = GetDpiForWindow(window.Handle);
            Rectangle client = window.RectangleToScreen(window.ClientRectangle);
            // The dim: the window as it is now, under black at 40 % (Supabase bg-black/40; Claude's measured backdrop is
            // the same, 153 over 250) or Fluent's 30 % smoke; in a contrast theme, none. Drawn from a copy, as F's scrim
            // (#961), because a layered window does not show in a copy of the screen.
            // M1 (round 2): the copy is PrintWindow's (PW_RENDERFULLCONTENT), the window as Windows draws it; DrawToBitmap
            // drew the classic frame over the drawn title bar. The build's dim is live (a layered window at 40 %); the copy
            // stands in only because the capture's composed path cannot show a layered window.
            var shot = new Bitmap(client.Width, client.Height);
            using (var whole = new Bitmap(window.Width, window.Height))
            {
                using (Graphics wg = Graphics.FromImage(whole))
                {
                    IntPtr dc = wg.GetHdc();
                    try { PrintWindow(window.Handle, dc, 2); }
                    finally { wg.ReleaseHdc(dc); }
                }
                Point at = window.PointToScreen(Point.Empty);
                using (Graphics sg = Graphics.FromImage(shot))
                    sg.DrawImage(whole, new Rectangle(0, 0, client.Width, client.Height),
                        new Rectangle(at.X - window.Left, at.Y - window.Top, client.Width, client.Height), GraphicsUnit.Pixel);
            }
            int alpha = theme.IsContrast ? 0 : look == AlertLook.Fluent ? 77 : 102;
            AlertCard card = null;
            Form dim = null;
            PerMonitor(() =>
            {
                dim = new DimForm { Bounds = client };
                Form d = dim;
                d.Paint += (s, e) =>
                {
                    e.Graphics.DrawImageUnscaled(shot, 0, 0);
                    using (var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0))) e.Graphics.FillRectangle(b, 0, 0, client.Width, client.Height);
                };
                d.Disposed += (s, e) => shot.Dispose();
                d.Show(window);
                card = new AlertCard(theme, dpi, look, title, message, action, label, 0, row, client.Height, frame);
                card.Location = new Point(client.Left + (client.Width - card.Width) / 2, client.Top + (client.Height - card.Height) / 2);
                card.FormClosed += (s, e) => { window.Enabled = true; d.Close(); d.Dispose(); window.Activate(); };
                card.Show(d);
                window.Enabled = false;
            });
            card.Tag = dim;
            return card;
        }

        /// <summary>The dim: shown without activation and never activated by a press (WS_EX_NOACTIVATE, MA_NOACTIVATE).</summary>
        private sealed class DimForm : Form
        {
            internal DimForm()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
            }

            protected override bool ShowWithoutActivation => true;

            protected override CreateParams CreateParams
            {
                get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000; return cp; }
            }

            protected override void WndProc(ref Message m)
            {
                const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
                if (m.Msg == WM_MOUSEACTIVATE) { m.Result = new IntPtr(MA_NOACTIVATE); return; }
                base.WndProc(ref m);
            }
        }

        /// <summary>MOCK: runs <paramref name="make"/> Per Monitor v2, as the window is made (#813).</summary>
        public static void PerMonitor(Action make)
        {
            IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { make(); }
            finally { SetThreadDpiAwarenessContext(old); }
        }

        /// <summary>
        /// MOCK: a card alone, owned by <paramref name="owner"/> (Excel's workbook window for a ribbon click) at that
        /// window's DPI (S7: not the primary monitor's), centred on it; centred on the screen when there is none.
        /// </summary>
        public static AlertCard Alone(WindowTheme theme, AlertLook look, string title, string message, AlertAction action,
            string label, int toneMark = 0, AlertRow row = AlertRow.Approved, IntPtr owner = default(IntPtr), IWindowFrameApi frame = null,
            int maxLogicalHeight = 0)
        {
            AlertCard card = null;
            PerMonitor(() =>
            {
                int dpi;
                if (owner != IntPtr.Zero) dpi = GetDpiForWindow(owner);
                else using (var probe = new Form { StartPosition = FormStartPosition.CenterScreen }) { IntPtr h = probe.Handle; dpi = GetDpiForWindow(h); }
                Rectangle area = Screen.FromHandle(owner != IntPtr.Zero ? owner : IntPtr.Zero).WorkingArea;
                int room = maxLogicalHeight > 0 ? Math.Min(area.Height, DpiScale.ToPixels(maxLogicalHeight, dpi)) : area.Height;
                card = new AlertCard(theme, dpi, look, title, message, action, label, toneMark, row, room, frame)
                { StartPosition = FormStartPosition.CenterScreen };
                IntPtr made = card.Handle;
            });
            return card;
        }

        [DllImport("user32.dll")]
        private static extern int GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        /// <summary>
        /// MOCK: a toast at the page's bottom end, above the status line, as Supabase's Sonner (defaults: sonner.tsx@86c813ec:9 duration 4000, :67 closeButton).
        /// The build gives it a UIA notification (S11) so a screen reader says it; a picture cannot show that.
        /// </summary>
        public static Form ShowToast(Form window, WindowTheme theme, string title, string line)
        {
            int dpi = GetDpiForWindow(window.Handle);
            Func<int, int> s = px => DpiScale.ToPixels(px, dpi);
            Color fill = theme.IsContrast ? SystemColors.Window : theme.Page.Popover;
            var toast = new ToastForm
            {
                FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false,
                BackColor = fill, Size = new Size(s(356), s(64)), Text = title, AccessibleName = title,
            };
            var strong = new Font(SceneRenderer.LabelTypeface, s(13), FontStyle.Bold, GraphicsUnit.Pixel);
            var small = new Font(SceneRenderer.LabelTypeface, s(13), FontStyle.Regular, GraphicsUnit.Pixel);
            toast.Paint += (o, e) =>
            {
                Color text = theme.IsContrast ? SystemColors.WindowText : theme.Foreground;
                Color muted = theme.IsContrast ? SystemColors.WindowText : theme.MutedForeground;
                TextRenderer.DrawText(e.Graphics, title, strong, new Point(s(16), s(13)), text, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(e.Graphics, line, small, new Point(s(16), s(35)), muted, TextFormatFlags.NoPadding);
                using (Bitmap x = LucideIcons.Draw("x", muted, dpi))
                    e.Graphics.DrawImageUnscaled(x, toast.Width - s(16) - x.Width, s(13));
            };
            toast.HandleCreated += (o, e) =>
            {
                int round = 2;
                DwmSetWindowAttribute(toast.Handle, 33, ref round, 4);
                // S11 (round 2): Sonner's toast has a border; Windows 11 draws it in the pack's border colour.
                Color edge = theme.IsContrast ? SystemColors.WindowText : PackColours.Over(fill, new WinFormsColors(PackOf(theme).Colors).Border);
                int colorref = edge.R | (edge.G << 8) | (edge.B << 16);
                DwmSetWindowAttribute(toast.Handle, 34, ref colorref, 4);
            };
            // Round 4, S4: the drawn x is a hit target, 16 + 8 round it; the build makes it a button with a UIA name.
            toast.MouseClick += (o, e) =>
            {
                var x = new Rectangle(toast.Width - s(16) - s(16) - s(4), s(13) - s(4), s(24), s(24));
                if (x.Contains(e.Location)) toast.Close();
            };
            toast.Disposed += (o, e) => { strong.Dispose(); small.Dispose(); };
            Rectangle client = window.RectangleToScreen(window.ClientRectangle);
            int bottom = client.Bottom - s(WindowSizes.StatusLineHeight) - s(16);
            toast.Location = new Point(client.Right - toast.Width - s(16), bottom - toast.Height);
            PerMonitor(() => toast.Show(window));
            return toast;
        }

        /// <summary>S11 (round 2): a toast never takes activation, so focus stays where the user was.</summary>
        private sealed class ToastForm : Form
        {
            protected override bool ShowWithoutActivation => true;
            // Round 3, S6: Sonner's toast has a shadow (CS_DROPSHADOW) and, at the pin, a close button.
            protected override CreateParams CreateParams
            {
                get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000000; cp.ClassStyle |= 0x00020000; return cp; }
            }
        }

        internal static Pack PackOf(WindowTheme t)
        {
            foreach (Pack p in PackRegistry.All)
                if (p.Id == t.Name) return p;
            return t.IsDark ? PackRegistry.ClayDark : PackRegistry.ClayLight;
        }

        /// <summary>S7: the message, scrolling inside the card when it is taller than the room.</summary>
        private sealed class BodyView : ScrollableControl
        {
            private readonly AlertCard _card;
            private readonly Panel _content = new Panel();
            internal BodyView(AlertCard card)
            {
                _card = card;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                AutoScroll = true;
                _content.Paint += (s, e) =>
                    TextRenderer.DrawText(e.Graphics, _card.Message, _card.BodyFont, new Rectangle(0, 0, _content.Width, _content.Height), _card.BodyColour, _card.BodyFlags);
                Controls.Add(_content);
                AccessibleRole = AccessibleRole.StaticText;
                AccessibleName = card.Message;
            }

            internal void Recolour()
            {
                BackColor = _card.Fill;
                _content.BackColor = _card.Fill;
                _content.Invalidate();
            }

            // S7 (round 2): a body that scrolls takes focus in the tab order and scrolls by the arrows and Page Up/Down
            // (WCAG 2.1.1), as Fluent's ContentDialog body (a ScrollViewer) does.
            protected override bool IsInputKey(Keys keyData) =>
                keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp || keyData == Keys.PageDown
                || keyData == Keys.Home || keyData == Keys.End || base.IsInputKey(keyData);

            protected override void OnKeyDown(KeyEventArgs e)
            {
                int line = _card.BodyFont.Height, step = e.KeyCode == Keys.Up ? -line : e.KeyCode == Keys.Down ? line
                    : e.KeyCode == Keys.PageUp ? -Height : e.KeyCode == Keys.PageDown ? Height
                    : e.KeyCode == Keys.Home ? -100000 : e.KeyCode == Keys.End ? 100000 : 0;
                if (step != 0) { AutoScrollPosition = new Point(0, -AutoScrollPosition.Y + step); e.Handled = true; }
                base.OnKeyDown(e);
            }

            internal int ContentHeight
            {
                set
                {
                    bool scroll = value > Height;
                    TabStop = scroll;
                    SetStyle(ControlStyles.Selectable, scroll);
                    int width = scroll ? Width - SystemInformation.VerticalScrollBarWidth : Width;
                    _content.Bounds = new Rectangle(0, 0, width, value);
                    _content.BackColor = _card.Fill;
                    BackColor = _card.Fill;
                }
            }

            protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(_card.Fill); _content.BackColor = _card.Fill; }

            // Round 3, S2: a focused body shows (round 4, S1: the ring lies 2 outside the body, so the card repaints 3 round it) the pack's focus ring round it, as the buttons do.
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Parent?.Invalidate(Rectangle.Inflate(Bounds, _card.Px(3), _card.Px(3)), false); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Parent?.Invalidate(Rectangle.Inflate(Bounds, _card.Px(3), _card.Px(3)), false); }

            // Round 3, S2: the scroll bar takes Windows' Explorer look, dark in a dark pack (IWindowFrameApi.SetExplorerLook).
            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                _card.Frame?.SetExplorerLook(Handle, !_card.Theme.IsContrast, _card.Theme.IsDark);
            }
        }

        /// <summary>The X close: a 16 Lucide "x" in the muted colour on a 28 square, its hover the pack's muted fill.</summary>
        private sealed class CloseGlyph : Control
        {
            private readonly AlertCard _card;
            private bool _hover;
            internal CloseGlyph(AlertCard card)
            {
                _card = card;
                AccessibleName = "Close";
                AccessibleRole = AccessibleRole.PushButton;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            }
            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme t = _card.Theme;
                e.Graphics.Clear(_card.Fill);
                if (_hover && !t.IsContrast)
                    using (var b = new SolidBrush(PackColours.Over(_card.Fill, _card.Tokens.Muted))) e.Graphics.FillRectangle(b, ClientRectangle);
                Color glyph = t.IsContrast ? SystemColors.WindowText : _card.BodyColour;
                using (Bitmap x = LucideIcons.Draw("x", glyph, _card.DeviceDpiOf()))
                    e.Graphics.DrawImageUnscaled(x, (Width - x.Width) / 2, (Height - x.Height) / 2);
            }
        }

        internal int DeviceDpiOf() => _dpi;

        /// <summary>A drawn button in the pack's colours, per look.</summary>
        internal sealed class CardButton : Button
        {
            private readonly AlertCard _card;
            private readonly AlertAction _kind;

            internal CardButton(AlertCard card, string text, AlertAction kind)
            {
                _card = card;
                _kind = kind;
                Text = text;
                AccessibleName = text;
                Font = card.ButtonFont;
                if (Bidi.IsRightToLeft(text)) RightToLeft = RightToLeft.Yes;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override bool ShowFocusCues => base.ShowFocusCues || _card.KeyboardCues;

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme t = _card.Theme;
                Graphics g = e.Graphics;
                g.Clear(_card.Look == AlertLook.Fluent ? (t.IsContrast ? SystemColors.Window : t.Background) : _card.Fill);
                Colours(t, out Color fill, out Color edge, out Color words);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // Round 4, S3: pixel i spans i..i+1, so a 1-px edge at n + 0.5 lands on one whole pixel row, not two half-tones.
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int r = _card.Px(_card.Look == AlertLook.Fluent ? 4 : 6);
                bool ring = Focused && ShowFocusCues;
                float inset = _card.Px(RingMargin) + 0.5f;
                var box = new RectangleF(inset, inset, Width - 2 * inset - 1, Height - 2 * inset - 1);
                using (GraphicsPath path = Round(box, r))
                using (var b = new SolidBrush(fill))
                using (var p = new Pen(edge))
                {
                    g.FillPath(b, path);
                    if (edge != fill) g.DrawPath(p, path);
                }
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, words,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (ring)
                {
                    // Claude's measured ring: 1 logical (2 px in the crop), 2 outside the fill, in the button's own red on Delete;
                    // the pack's focus colour on the others.
                    Color ringColour = t.IsContrast ? SystemColors.Highlight
                        : _card.Look == AlertLook.Claude && _kind == AlertAction.Destructive ? _card.Tokens.BorderDestructive : t.Focus;
                    float w = Math.Max(1, _card.Px(1));
                    using (var pen = new Pen(ringColour, w))
                    using (GraphicsPath path = Round(new RectangleF(w / 2, w / 2, Width - w - 1, Height - w - 1), r + _card.Px(2)))
                        g.DrawPath(pen, path);
                }
            }

            private void Colours(WindowTheme t, out Color fill, out Color edge, out Color words)
            {
                if (t.IsContrast)
                {
                    bool strong = _kind != AlertAction.CloseOnly;
                    fill = strong ? SystemColors.Highlight : SystemColors.ButtonFace;
                    edge = SystemColors.WindowText;
                    words = strong ? SystemColors.HighlightText : SystemColors.ControlText;
                    return;
                }
                WinFormsColors c = _card.Tokens;
                Color bg = _card.Look == AlertLook.Fluent ? t.Background : _card.Fill;
                bool dark = t.IsDark;
                if (_card.Look == AlertLook.Fluent)
                {
                    if (_kind == AlertAction.CloseOnly) { fill = PackColours.Over(bg, c.ControlRaised); edge = PackColours.Over(bg, c.Border); words = t.Foreground; }
                    else { fill = PackColours.Over(bg, c.Primary); edge = fill; words = PackColours.Over(fill, c.PrimaryForeground); }
                    return;
                }
                if (_card.Look == AlertLook.Claude)
                {
                    switch (_kind)
                    {
                        case AlertAction.Destructive:
                            // Measured: a pale red fill (FAE7E7), red words (A42528), no resting edge; Clay's destructive-300,
                            // destructive-600 and border-destructive.
                            // S4 (round 2): the red outline in the crop is Claude's focus ring, so at rest no edge.
                            fill = PackColours.Over(bg, c.Destructive300);
                            edge = fill;
                            words = PackColours.Over(fill, c.Destructive600); // part 3's StopsWork words: 4.57:1 in Clay dark (pixels), where destructive-default gives 2.83
                            return;
                        case AlertAction.Primary:
                            fill = PackColours.Over(bg, c.Primary); edge = fill; words = PackColours.Over(fill, c.BrandFillForeground);
                            return;
                        default:
                            // Measured: Cancel grey-filled (F2F2F2) with no edge: Clay's muted over the card.
                            fill = PackColours.Over(bg, c.Muted); edge = fill; words = t.Foreground;
                            return;
                    }
                }
                switch (_kind)
                {
                    case AlertAction.Destructive:
                        fill = PackColours.Over(bg, dark ? c.Destructive400 : c.Destructive300);
                        edge = PackColours.Over(fill, c.BorderDestructive);
                        words = t.Foreground;
                        return;
                    case AlertAction.Primary:
                        // M3: the words in brand-fill-foreground (Clay #141413, 5.9:1), a translation of text-foreground.
                        fill = PackColours.Over(bg, dark ? c.Brand500 : c.Brand400);
                        edge = PackColours.Over(fill, Color.FromArgb(191, c.Brand500 /* border-brand-500/75 */));
                        words = PackColours.Over(fill, c.BrandFillForeground);
                        return;
                    default:
                        fill = PackColours.Over(bg, dark ? c.Card : c.Background);
                        edge = PackColours.Over(fill, c.Input);
                        words = t.Foreground;
                        return;
                }
            }

            private static GraphicsPath Round(RectangleF b, float r)
            {
                var path = new GraphicsPath();
                float d = r * 2;
                path.AddArc(b.Left, b.Top, d, d, 180, 90);
                path.AddArc(b.Right - d, b.Top, d, d, 270, 90);
                path.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
                path.AddArc(b.Left, b.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }
    }
}
