using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;
using Oxygen.Tokens;

namespace mbi.platform.window
{
    /// <summary>
    /// The dialog family's one card (#887, build part 1, #994; the owner approved the study on 2026-12-20, «الموصى به في
    /// الـ 11», #887 -7881861473; the approved text is #887 -7881855932). It asks a confirm (G2, over the mbi window) and,
    /// from part 2 on, carries the family's messages.
    /// <list type="bullet">
    /// <item><description>Its look follows the pack's source (design source per pack, #306 -7800605080): Clay takes
    /// Claude desktop's own confirm as measured (Q5 5C); Mint takes Supabase's AlertDialog
    /// (<c>alert-dialog.tsx@86c813ec:122-252</c>, Q5 5A). A contrast theme takes Windows' system colours.</description></item>
    /// <item><description>Its buttons are #822's row: 28 high, at least 84 wide, Segoe UI 9.5 pt (Q7 7A); the card grows
    /// from its source's width to 550 so the label fits.</description></item>
    /// <item><description>Cancel is the first focus and the default (Q6 6A, #778); Esc and the X answer Cancel (Q10
    /// 10A); a press outside does nothing. No tone mark (Q4 4A).</description></item>
    /// <item><description>A second answer that is not Cancel sits between Cancel and the action (Q11 11A, Fluent's
    /// ContentDialog Secondary); it answers <see cref="DialogResult.No"/>.</description></item>
    /// <item><description>A long message scrolls in the body, which is then a tab stop before the buttons.</description></item>
    /// <item><description>The title and the message each take their direction from <see cref="Bidi"/> (#802); the X
    /// follows the title.</description></item>
    /// <item><description>Colours from <see cref="WindowTheme"/> only (Q2, #812); sizes by <see cref="DpiScale"/> at the
    /// card's DPI (#813); type <see cref="SceneRenderer.LabelTypeface"/>; the corner and the edge through
    /// <see cref="IWindowFrameApi"/>.</description></item>
    /// </list>
    /// </summary>
    public sealed class AlertCard : Form
    {
        /// <summary>The widest card, in logical pixels (#822).</summary>
        public const int MaxWidth = 550;

        // Claude's measured confirm (Clay) and Supabase's AlertDialog (Mint): padding, width.
        private const int ClaudePad = 24, SupabasePad = 20, ClaudeWidth = 400, SupabaseWidth = 384;
        // #822's row.
        private const int ButtonHeight = 28, MinButton = 84, ButtonSide = 10, Gap = 8;
        // The focus ring lies 2 outside the fill (Claude's measured ring offset), so each button's bounds carry 3 round
        // the fill at rest too: the fill keeps its size when the ring comes.
        internal const int RingMargin = 3;
        // Each side keeps 32 off the area the card is shown in (Supabase py-8) before the body scrolls.
        private const int KeepOff = 32;

        private readonly int _dpi;
        private readonly bool _supabase;
        private readonly string _title;
        private readonly string _message;
        private readonly IWindowFrameApi _frame;
        private readonly int _maxHeight;
        private readonly Font _titleFont;
        private readonly Font _bodyFont;
        private readonly Font _buttonFont;
        private readonly BodyView _body;
        private readonly CloseGlyph _x;
        private readonly CardButton _cancel;
        private readonly CardButton _second;
        private readonly CardButton _action;
        private WindowTheme _theme;
        private Rectangle _titleBox;
        private Rectangle _band;
        private bool _drawnEdge;

        /// <summary>A card at <paramref name="dpi"/>.</summary>
        /// <param name="theme">The window's theme.</param>
        /// <param name="dpi">The DPI of the window the card is shown over or owned by.</param>
        /// <param name="title">The title.</param>
        /// <param name="message">The message, or null.</param>
        /// <param name="actionLabel">The action's label, or null for a card with nothing to decide (one button, Close).</param>
        /// <param name="emphasis">How the action reads: primary or destructive.</param>
        /// <param name="secondLabel">A second answer that is not Cancel, or null.</param>
        /// <param name="frame">Windows' frame calls, or null where nothing rounds the corners (the card draws its edge).</param>
        /// <param name="maxHeight">The height of the area the card is shown in, in pixels, or 0 for no limit.</param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// The title is blank; a label breaks <see cref="CheckConfirmLabel"/>; or a second answer is given without an action.
        /// </exception>
        public AlertCard(WindowTheme theme, int dpi, string title, string message, string actionLabel,
            ButtonEmphasis emphasis = ButtonEmphasis.Primary, string secondLabel = null, IWindowFrameApi frame = null, int maxHeight = 0)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A card has a title.", nameof(title));
            if (secondLabel != null && actionLabel == null)
                throw new ArgumentException("A second answer stands beside an action.", nameof(secondLabel));
            _dpi = dpi;
            _supabase = IsSupabase(theme);
            _title = title;
            _message = message ?? string.Empty;
            _frame = frame;
            _maxHeight = maxHeight;
            _buttonFont = ButtonFont(dpi);
            if (actionLabel != null) CheckConfirmLabel(actionLabel, dpi, secondLabel);
            if (secondLabel != null) CheckConfirmLabel(secondLabel, dpi, actionLabel);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            KeyPreview = true;
            Text = title;
            AccessibleName = title;
            AccessibleDescription = message;
            AccessibleRole = AccessibleRole.Dialog;
            DoubleBuffered = true;
            BackColor = Fill;
            // D9: headings in Segoe UI Semibold (GDI names the weight as its own family); Supabase's title is Regular.
            _titleFont = new Font(_supabase ? SceneRenderer.LabelTypeface : SceneRenderer.LabelTypeface + " Semibold",
                DpiScale.ToPixels(16, dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            _bodyFont = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, dpi), FontStyle.Regular, GraphicsUnit.Pixel);

            // The tab order reads as the card does: the body (a stop only when it scrolls), Cancel, the second, the action.
            _body = new BodyView(this) { Name = "body", TabIndex = 0 };
            Controls.Add(_body);
            _x = new CloseGlyph(this) { Name = "x", TabStop = false };
            _x.Click += (s, e) => Answer(DialogResult.Cancel);
            Controls.Add(_x);
            _cancel = new CardButton(this, actionLabel == null ? "Close" : "Cancel", ButtonEmphasis.Secondary) { Name = "cancel", TabIndex = 1 };
            _cancel.Click += (s, e) => Answer(DialogResult.Cancel);
            Controls.Add(_cancel);
            if (secondLabel != null)
            {
                _second = new CardButton(this, secondLabel, ButtonEmphasis.Secondary) { Name = "second", TabIndex = 2 };
                _second.Click += (s, e) => Answer(DialogResult.No);
                Controls.Add(_second);
            }
            if (actionLabel != null)
            {
                _action = new CardButton(this, actionLabel, emphasis == ButtonEmphasis.Destructive ? ButtonEmphasis.Destructive : ButtonEmphasis.Primary)
                    { Name = "action", TabIndex = 3 };
                _action.Click += (s, e) => Answer(DialogResult.OK);
                Controls.Add(_action);
            }
            // #778: Cancel is the default and the first focus, so Enter never runs the action unasked (Q6 6A).
            CancelButton = _cancel;
            AcceptButton = _cancel;
            ActiveControl = _cancel;
            Lay();
        }

        /// <summary>The card's fill.</summary>
        internal Color Fill => _theme.IsContrast ? SystemColors.Window : _supabase ? _theme.Background : Tokens.Card;

        internal WindowTheme Theme => _theme;
        internal bool Supabase => _supabase;
        internal Font ButtonFontNow => _buttonFont;
        internal WinFormsColors Tokens => new WinFormsColors(PackOf(_theme).Colors);
        internal int Px(int logical) => DpiScale.ToPixels(logical, _dpi);
        internal string Message => _message;
        internal IWindowFrameApi Frame => _frame;
        internal Font BodyFont => _bodyFont;

        /// <summary>The body's words: Claude's measured grey for Clay (tertiary-foreground), Supabase's foreground-light.</summary>
        internal Color BodyColour => _theme.IsContrast ? SystemColors.WindowText
            : _supabase ? _theme.MutedForeground : PackColours.Over(Fill, Tokens.TertiaryForeground);

        internal TextFormatFlags BodyFlags => TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding
            | (Bidi.IsRightToLeft(_message) ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : 0);

        private TextFormatFlags TitleFlags => TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding
            | (Bidi.IsRightToLeft(_title) ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : 0);

        /// <summary>
        /// The confirm label's contract on the card (#822): <see cref="ConfirmRequest"/>'s rules (1 to 32 characters, no
        /// white space at either end), and Cancel, the gap and the label (and a second answer, when there is one) fit the
        /// widest card inside its padding at <paramref name="dpi"/>. 32 × "W" fits beside Cancel; 33 characters, or 32 of a
        /// wider glyph, are refused.
        /// </summary>
        /// <param name="label">The label.</param>
        /// <param name="dpi">The DPI the card is drawn at.</param>
        /// <param name="other">The other answer's label on the same row, or null.</param>
        /// <exception cref="ArgumentException">The label breaks the contract.</exception>
        public static void CheckConfirmLabel(string label, int dpi, string other = null)
        {
            CheckLabelWords(label);
            using (Font f = ButtonFont(dpi))
            {
                int row = ButtonWidth("Cancel", f, dpi) + DpiScale.ToPixels(Gap, dpi) + ButtonWidth(label, f, dpi);
                if (other != null) row += DpiScale.ToPixels(Gap, dpi) + ButtonWidth(other, f, dpi);
                if (row > DpiScale.ToPixels(MaxWidth - 2 * ClaudePad, dpi))
                    throw new ArgumentException("The confirm label is too wide for the card beside Cancel.", nameof(label));
            }
        }

        /// <summary>
        /// The part of <see cref="CheckConfirmLabel"/> that does not depend on the DPI: <see cref="ConfirmRequest"/>'s rules
        /// (1 to 32 characters, no white space at either end). The width is checked by <see cref="CheckConfirmLabel"/> at
        /// the card's real DPI: GDI's widths do not scale linearly, so a label that fits at 96 can be refused at 168
        /// (#1588 gate, SHOULD-1).
        /// </summary>
        /// <param name="label">The label.</param>
        /// <exception cref="ArgumentException">The label breaks the rules.</exception>
        public static void CheckLabelWords(string label) => new ConfirmRequest("?", null, label);

        // #822: Segoe UI 9.5 pt, as DialogTheme.FontBody, at this card's DPI.
        private static Font ButtonFont(int dpi) =>
            new Font(SceneRenderer.LabelTypeface, 9.5f * dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel);

        // #822's confirm button: its label plus 10 each side (Supabase's tiny, px-2.5), never narrower than 84. On .NET
        // Framework, MeasureText honours NoPadding only with a device context, so the screen's is given.
        private static int ButtonWidth(string text, Font font, int dpi)
        {
            using (Graphics screen = Graphics.FromHwnd(IntPtr.Zero))
                return Math.Max(DpiScale.ToPixels(MinButton, dpi),
                    TextRenderer.MeasureText(screen, text, font, Size.Empty, TextFormatFlags.NoPadding).Width + 2 * DpiScale.ToPixels(ButtonSide, dpi));
        }

        internal static bool IsSupabase(WindowTheme theme)
        {
            Pack pack = PackOf(theme);
            return ReferenceEquals(pack, PackRegistry.SupabaseLight) || ReferenceEquals(pack, PackRegistry.SupabaseDark);
        }

        // The contrast theme has no pack: its colours are Windows' own, and the tokens it never reads are Clay's.
        internal static Pack PackOf(WindowTheme t) => t.Pack ?? (t.IsDark ? PackRegistry.ClayDark : PackRegistry.ClayLight);

        private void Lay()
        {
            int pad = Px(_supabase ? SupabasePad : ClaudePad);
            int bh = Px(ButtonHeight), gap = Px(Gap);
            int cw = ButtonWidth(_cancel.Text, _buttonFont, _dpi);
            int sw = _second == null ? 0 : ButtonWidth(_second.Text, _buttonFont, _dpi);
            int aw = _action == null ? 0 : ButtonWidth(_action.Text, _buttonFont, _dpi);
            int row = cw + (_second == null ? 0 : gap + sw) + (_action == null ? 0 : gap + aw);
            // The card grows to fit its row, never past 550.
            int width = Math.Min(Px(MaxWidth), Math.Max(Px(_supabase ? SupabaseWidth : ClaudeWidth), row + 2 * pad));
            int inner = width - 2 * pad;
            int xw = Px(28) + Px(8);
            Size titleSize = TextRenderer.MeasureText(_title, _titleFont, new Size(inner - xw, int.MaxValue), TitleFlags);
            Size bodySize = _message.Length == 0 ? Size.Empty
                : TextRenderer.MeasureText(_message, _bodyFont, new Size(inner, int.MaxValue), BodyFlags);
            int titleTop = _supabase ? Px(12) : pad;
            bool rtlTitle = Bidi.IsRightToLeft(_title);
            _titleBox = new Rectangle(rtlTitle ? pad + xw : pad, titleTop, inner - xw, titleSize.Height);
            // #822: the X at the title's end (its start in a right-to-left title), centred on the title's first line.
            _x.Bounds = new Rectangle(rtlTitle ? pad - Px(6) : width - pad - Px(28) + Px(6),
                titleTop + (_titleFont.Height - Px(28)) / 2, Px(28), Px(28));
            // Supabase: the title's rule, then 14 above the description; Claude: 8 under the title.
            int bodyTop = _supabase ? _titleBox.Bottom + Px(12) + Px(14) : _titleBox.Bottom + Px(8);
            int afterBody = _supabase ? Px(16) : pad;
            int bandHeight = _supabase ? Px(12) + bh + Px(12) : bh + pad;
            int bodyHeight = bodySize.Height;
            if (_maxHeight > 0)
            {
                int room = _maxHeight - 2 * Px(KeepOff) - bodyTop - afterBody - bandHeight;
                if (room > Px(40) && bodyHeight > room) bodyHeight = room;
            }
            _body.Bounds = new Rectangle(pad, bodyTop, inner, bodyHeight);
            _body.ContentHeight = bodySize.Height;
            int y = _body.Bottom + afterBody;
            _band = new Rectangle(0, y, width, bandHeight);
            int top = _supabase ? y + Px(12) : y;
            int m = Px(RingMargin);
            // The row at the end: Cancel, the second answer, the action (Q11 11A).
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
            ClientSize = new Size(width, _band.Bottom);
        }

        /// <summary>The Office theme changed while the card is open: it takes the new pack at once.</summary>
        /// <param name="theme">The new theme.</param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public void Retheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = Fill;
            _body.Recolour();
            if (Dim != null) Dim.Visible = !theme.IsContrast;
            if (IsHandleCreated) SetEdge();
            Invalidate(true);
        }

        private void Answer(DialogResult result)
        {
            DialogResult = result;
            Close();
        }

        /// <inheritdoc/>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11 rounds the corners (8 px); before it the card draws its own 1-px edge.
            if (_frame != null) _frame.SetCorner(Handle);
            SetEdge();
        }

        private void SetEdge() => _drawnEdge = _frame == null || !_frame.SetEdgeColour(Handle, LineColour);

        /// <summary>The title's colour as drawn.</summary>
        internal Color TitleColour => _theme.IsContrast ? SystemColors.WindowText : _theme.Foreground;

        /// <summary>The edge's and Supabase's rules' colour as drawn.</summary>
        internal Color LineColour => _theme.IsContrast ? SystemColors.WindowText : PackColours.Over(Fill, Tokens.Border);

        /// <summary>The scrolling body's focus ring as drawn.</summary>
        internal Color BodyRingColour => _theme.IsContrast ? SystemColors.Highlight : _theme.Focus;

        /// <summary>The dim behind the card while <see cref="AskOver"/> shows it; null otherwise.</summary>
        internal DimForm Dim { get; private set; }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            TextRenderer.DrawText(g, _title, _titleFont, _titleBox, TitleColour, TitleFlags);
            using (var pen = new Pen(LineColour))
            {
                if (_supabase)
                {
                    // Supabase's title and footer rules (border-b, border-t).
                    int rule = _titleBox.Bottom + Px(12);
                    g.DrawLine(pen, 0, rule, Width, rule);
                    g.DrawLine(pen, 0, _band.Top, Width, _band.Top);
                }
                if (_drawnEdge) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
                if (_body.Focused)
                    using (var ring = new Pen(BodyRingColour, Math.Max(1, Px(1))))
                        g.DrawRectangle(ring, Rectangle.Inflate(_body.Bounds, Px(2), Px(2)));
            }
        }

        /// <inheritdoc/>
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                Answer(DialogResult.Cancel);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _bodyFont.Dispose();
                _buttonFont.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Asks <paramref name="request"/> on the card, modal over <paramref name="window"/> (G2): the window is disabled by
        /// the modal loop and its whole client dims, black at 40 % (Supabase's <c>bg-black/40</c>, <c>fixed inset-0</c>,
        /// <c>alert-dialog.tsx@86c813ec:112-113</c>; Claude's measured backdrop); Supabase's blur is left out, since a dim
        /// that blurs would need a copy of the window (a translation, row 2). The dim never takes activation, so a press on
        /// it does nothing. A contrast theme has no dim. Nothing is TopMost.
        /// </summary>
        /// <param name="window">The window the press was made in.</param>
        /// <param name="dpi">The window's DPI from Windows (<see cref="ShellWindow.Dpi"/>), never <c>DeviceDpi</c>, which stays
        /// 96 for a Per-Monitor v2 form in Excel (SP-S2).</param>
        /// <param name="theme">The window's theme.</param>
        /// <param name="frame">Windows' frame calls.</param>
        /// <param name="request">The question.</param>
        /// <param name="emphasis">The action's emphasis: destructive reads red.</param>
        /// <param name="opened">Told the card before it shows, so its window can retheme it while it is open; may be null.</param>
        /// <param name="dpiApi">Windows' thread DPI calls: the dim and the card are made inside a Per-Monitor v2
        /// <see cref="DpiContext"/>, as every handle the window makes (#545), whoever calls; null leaves the thread's context.</param>
        /// <returns>Whether the user answered yes.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool AskOver(Form window, int dpi, WindowTheme theme, IWindowFrameApi frame, ConfirmRequest request,
            ButtonEmphasis emphasis, Action<AlertCard> opened = null, IDpiApi dpiApi = null)
        {
            if (window == null) throw new ArgumentNullException(nameof(window));
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            if (request == null) throw new ArgumentNullException(nameof(request));
            Rectangle client = window.RectangleToScreen(window.ClientRectangle);
            // The mock's native calls each have their seam: the corner and edge through IWindowFrameApi, the DPI through
            // ShellWindow.Dpi (IShellWindowApi.DpiOf) and the thread's context through DpiContext. Its PrintWindow snapshot
            // served only Supabase's blur, which the study leaves out (#887 row 2), and the dim's 40 % is WinForms' own
            // layered alpha (Form.Opacity), so neither needs a native call (G13).
            using (dpiApi != null ? DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi) : null)
            using (var dim = new DimForm { Bounds = client, BackColor = Color.Black, Opacity = 0.4, Owner = window })
            using (var card = new AlertCard(theme, dpi, request.Title, request.Message, request.Label, emphasis, null, frame, client.Height))
            {
                card.Dim = dim;
                opened?.Invoke(card);
                dim.Visible = !theme.IsContrast;
                card.Location = new Point(client.Left + (client.Width - card.Width) / 2, client.Top + (client.Height - card.Height) / 2);
                return card.ShowDialog(window) == DialogResult.OK;
            }
        }

        /// <summary>
        /// Shows the card alone, modal to <paramref name="owner"/> (#995 part 2a; Q1 1A and 1C): a message from a ribbon
        /// command, owned by Excel's window. There is no dim (the dim is only over the mbi window). The card is centred on
        /// its owner by Windows Forms (<see cref="FormStartPosition.CenterParent"/>), or on the screen when there is no
        /// owner. Nothing is TopMost.
        /// </summary>
        /// <param name="owner">The window that owns the card, or null.</param>
        /// <param name="dpi">The owner's DPI from Windows (<see cref="IShellWindowApi.DpiOf"/>); 96 for no owner.</param>
        /// <param name="theme">The mbi window's theme.</param>
        /// <param name="frame">Windows' frame calls, or null where nothing rounds the corners.</param>
        /// <param name="dpiApi">Windows' thread DPI calls: the card is made inside a Per-Monitor v2 <see cref="DpiContext"/>
        /// (#813); null leaves the thread's context.</param>
        /// <param name="title">The title.</param>
        /// <param name="message">The message, or null.</param>
        /// <param name="actionLabel">The action's label, or null for a close-only card.</param>
        /// <param name="emphasis">How the action reads.</param>
        /// <param name="secondLabel">A second answer that is not Cancel, or null.</param>
        /// <param name="opened">Told the card before it shows; may be null.</param>
        /// <returns>The card's answer: OK for the action, No for the second answer, Cancel for Cancel, Esc and the X.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public static DialogResult ShowAlone(IWin32Window owner, int dpi, WindowTheme theme, IWindowFrameApi frame, IDpiApi dpiApi,
            string title, string message, string actionLabel, ButtonEmphasis emphasis, string secondLabel,
            Action<AlertCard> opened = null)
        {
            if (theme == null) throw new ArgumentNullException(nameof(theme));
            // A long message scrolls inside the owner's screen, as it does inside the mbi window.
            Screen screen = owner != null ? Screen.FromHandle(owner.Handle) : Screen.PrimaryScreen;
            using (dpiApi != null ? DpiContext.Enter(DpiAwareness.PerMonitorV2, dpiApi) : null)
            using (var card = new AlertCard(theme, dpi, title, message, actionLabel, emphasis, secondLabel, frame, screen.WorkingArea.Height))
            {
                card.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                opened?.Invoke(card);
                return owner != null ? card.ShowDialog(owner) : card.ShowDialog();
            }
        }

        /// <summary>The dim: shown without activation and never activated by a press (WS_EX_NOACTIVATE, MA_NOACTIVATE).</summary>
        internal sealed class DimForm : Form
        {
            internal DimForm()
            {
                FormBorderStyle = FormBorderStyle.None;
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
            }

            /// <inheritdoc/>
            protected override bool ShowWithoutActivation => true;

            /// <inheritdoc/>
            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                    return cp;
                }
            }

            /// <inheritdoc/>
            protected override void WndProc(ref Message m)
            {
                const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3;
                if (m.Msg == WM_MOUSEACTIVATE)
                {
                    m.Result = new IntPtr(MA_NOACTIVATE);
                    return;
                }
                base.WndProc(ref m);
            }
        }

        /// <summary>The message, scrolling inside the card when it is taller than the room.</summary>
        private sealed class BodyView : ScrollableControl
        {
            private readonly AlertCard _card;
            private readonly Panel _content = new Panel();

            internal BodyView(AlertCard card)
            {
                _card = card;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
                AutoScroll = true;
                _content.Paint += (s, e) => TextRenderer.DrawText(e.Graphics, _card.Message, _card.BodyFont,
                    new Rectangle(0, 0, _content.Width, _content.Height), _card.BodyColour, _card.BodyFlags);
                Controls.Add(_content);
                AccessibleRole = AccessibleRole.StaticText;
                AccessibleName = card.Message;
            }

            internal void Recolour()
            {
                BackColor = _card.Fill;
                _content.BackColor = _card.Fill;
                _content.Invalidate();
                if (IsHandleCreated) TakeLook();
            }

            // The scroll bar takes Windows' Explorer look, dark in a dark pack.
            private void TakeLook() => _card.Frame?.SetExplorerLook(Handle, !_card.Theme.IsContrast, _card.Theme.IsDark);

            // A body that scrolls takes focus in the tab order and scrolls by the arrows, Page Up/Down, Home and End
            // (WCAG 2.1.1), as Fluent's ContentDialog body (a ScrollViewer) does.
            protected override bool IsInputKey(Keys keyData) =>
                keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp || keyData == Keys.PageDown
                || keyData == Keys.Home || keyData == Keys.End || base.IsInputKey(keyData);

            protected override void OnKeyDown(KeyEventArgs e)
            {
                int line = _card.BodyFont.Height;
                int step = e.KeyCode == Keys.Up ? -line : e.KeyCode == Keys.Down ? line
                    : e.KeyCode == Keys.PageUp ? -Height : e.KeyCode == Keys.PageDown ? Height
                    : e.KeyCode == Keys.Home ? -_content.Height : e.KeyCode == Keys.End ? _content.Height : 0;
                if (step != 0)
                {
                    AutoScrollPosition = new Point(0, -AutoScrollPosition.Y + step);
                    e.Handled = true;
                }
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

            internal bool Scrolls => TabStop;

            protected override void OnPaint(PaintEventArgs e) => e.Graphics.Clear(_card.Fill);

            // The ring lies 2 outside the body, so the card repaints 3 round it.
            protected override void OnGotFocus(EventArgs e)
            {
                base.OnGotFocus(e);
                Parent?.Invalidate(Rectangle.Inflate(Bounds, _card.Px(3), _card.Px(3)), false);
            }

            protected override void OnLostFocus(EventArgs e)
            {
                base.OnLostFocus(e);
                Parent?.Invalidate(Rectangle.Inflate(Bounds, _card.Px(3), _card.Px(3)), false);
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                TakeLook();
            }
        }

        /// <summary>The X close: a 16 Lucide "x" in the body's colour on a 28 square, its hover the pack's muted fill.</summary>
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

            protected override void OnMouseEnter(EventArgs e)
            {
                _hover = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                _hover = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme t = _card.Theme;
                e.Graphics.Clear(_card.Fill);
                if (_hover && !t.IsContrast)
                    using (var b = new SolidBrush(PackColours.Over(_card.Fill, _card.Tokens.Muted)))
                        e.Graphics.FillRectangle(b, ClientRectangle);
                Color glyph = t.IsContrast ? SystemColors.WindowText : _card.BodyColour;
                using (Bitmap x = LucideIcons.Draw("x", glyph, _card.DpiNow))
                    e.Graphics.DrawImageUnscaled(x, (Width - x.Width) / 2, (Height - x.Height) / 2);
            }
        }

        internal int DpiNow => _dpi;

        /// <summary>A drawn button in the pack's colours.</summary>
        internal sealed class CardButton : Button
        {
            private readonly AlertCard _card;

            internal CardButton(AlertCard card, string text, ButtonEmphasis kind)
            {
                _card = card;
                Kind = kind;
                Text = text;
                AccessibleName = text;
                Font = card.ButtonFontNow;
                if (Bidi.IsRightToLeft(text)) RightToLeft = RightToLeft.Yes;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            internal ButtonEmphasis Kind { get; }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme t = _card.Theme;
                Graphics g = e.Graphics;
                g.Clear(_card.Fill);
                Colours(t, out Color fill, out Color edge, out Color words);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // Pixel i spans i..i+1, so a 1-px edge at n + 0.5 lands on one whole pixel row.
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int r = _card.Px(6);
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
                if (Focused && ShowFocusCues)
                {
                    // Claude's measured ring: 1 logical, 2 outside the fill, in the button's own red on a destructive action;
                    // the pack's focus colour on the others.
                    Color ring = RingColour(t);
                    float w = Math.Max(1, _card.Px(1));
                    using (var pen = new Pen(ring, w))
                    using (GraphicsPath path = Round(new RectangleF(w / 2, w / 2, Width - w - 1, Height - w - 1), r + _card.Px(2)))
                        g.DrawPath(pen, path);
                }
            }

            /// <summary>The focus ring as drawn: 1 logical, 2 outside the fill, in the button's own red on Clay's destructive
            /// action (Claude's measured ring), the pack's focus colour on the others.</summary>
            internal Color RingColour(WindowTheme t) => t.IsContrast ? SystemColors.Highlight
                : !_card.Supabase && Kind == ButtonEmphasis.Destructive ? _card.Tokens.BorderDestructive : t.Focus;

            /// <summary>The fill, edge and words for this button in <paramref name="t"/>.</summary>
            internal void Colours(WindowTheme t, out Color fill, out Color edge, out Color words)
            {
                if (t.IsContrast)
                {
                    bool strong = Kind != ButtonEmphasis.Secondary;
                    fill = strong ? SystemColors.Highlight : SystemColors.ButtonFace;
                    edge = SystemColors.WindowText;
                    words = strong ? SystemColors.HighlightText : SystemColors.ControlText;
                    return;
                }
                WinFormsColors c = _card.Tokens;
                Color bg = _card.Fill;
                if (!_card.Supabase)
                {
                    switch (Kind)
                    {
                        case ButtonEmphasis.Destructive:
                            // Claude's measured Delete: a pale red fill, red words, no edge at rest (its red outline is the
                            // focus ring): Clay's destructive-300 and destructive-600.
                            fill = PackColours.Over(bg, c.Destructive300);
                            edge = fill;
                            words = PackColours.Over(fill, c.Destructive600);
                            return;
                        case ButtonEmphasis.Primary:
                            fill = PackColours.Over(bg, c.Primary);
                            edge = fill;
                            words = PackColours.Over(fill, c.BrandFillForeground);
                            return;
                        default:
                            // Claude's measured Cancel: grey-filled, no edge: Clay's muted over the card.
                            fill = PackColours.Over(bg, c.Muted);
                            edge = fill;
                            words = t.Foreground;
                            return;
                    }
                }
                switch (Kind)
                {
                    case ButtonEmphasis.Destructive:
                        // Supabase's danger variant (Button.tsx@86c813ec:80-86); its edge keeps Supabase's values (Q8 8A).
                        fill = PackColours.Over(bg, t.IsDark ? c.Destructive400 : c.Destructive300);
                        edge = PackColours.Over(fill, c.BorderDestructive);
                        words = t.Foreground;
                        return;
                    case ButtonEmphasis.Primary:
                        // The words in brand-fill-foreground, a translation of text-foreground.
                        fill = PackColours.Over(bg, t.IsDark ? c.Brand500 : c.Brand400);
                        edge = PackColours.Over(fill, Color.FromArgb(191, c.Brand500 /* border-brand-500/75 */));
                        words = PackColours.Over(fill, c.BrandFillForeground);
                        return;
                    default:
                        fill = PackColours.Over(bg, t.IsDark ? c.Card : c.Background);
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
