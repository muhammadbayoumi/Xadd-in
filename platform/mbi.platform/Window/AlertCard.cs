using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.window.core;
using Oxygen.Tokens;

#pragma warning disable CS1591 // MOCK (#887): never merges
namespace mbi.platform.window
{
    /// <summary>MOCK (#887, never merges): which design system lays the card out.</summary>
    public enum AlertLook
    {
        /// <summary>
        /// Supabase's AlertDialog (packages/ui/src/components/shadcn/ui/alert-dialog.tsx@86c813ec:122-252): bg-dash-sidebar
        /// (= background, compat.css@86c813ec:38), border, rounded-lg, max-w-sm; the title text-base with border-b, px-5 py-3;
        /// the description text-sm foreground-light, px-5 pt-3.5 pb-4; the footer border-t, py-3 px-5, space-x-2, at the end;
        /// the buttons size tiny (:338).
        /// </summary>
        Supabase,

        /// <summary>
        /// Fluent's ContentDialog (WinUI 3, learn.microsoft.com/windows/apps/design/controls/dialogs-and-flyouts/dialogs):
        /// 24 padding, the title 20 Semibold, the body 14, then a command band of its own fill under a line, its buttons of
        /// equal width, 32 high, the primary in the accent; 320 to 548 wide.
        /// </summary>
        Fluent,
    }

    /// <summary>MOCK (#887): the card's one action.</summary>
    public enum AlertAction
    {
        /// <summary>Nothing to decide: one button, Close.</summary>
        CloseOnly,

        /// <summary>Supabase's default AlertDialogAction: the brand fill (Button.tsx@86c813ec:30-36).</summary>
        Primary,

        /// <summary>Supabase's danger variant (Button.tsx@86c813ec:80-86), as alert-dialog-destructive.tsx@86c813ec:32.</summary>
        Destructive,

        /// <summary>Supabase's warning variant (Button.tsx@86c813ec:87-93), as alert-dialog-warning.tsx@86c813ec:30.</summary>
        Warning,
    }

    /// <summary>
    /// MOCK (#887, never merges): the dialog family drawn from the window's own pack: one card for the window's confirm (G2)
    /// and for every message the family shows. Over the window it lies on a dim; with no window open it stands alone, owned
    /// by Excel's window. Its colours come from the same <see cref="WindowTheme"/> the window takes (#812), its sizes from
    /// the window's DPI (#813), its owner from the caller (#815, #573), and only an Arabic paragraph reads right to left
    /// (#802). The buttons are drawn, as the dialog family's FluentButton is today (profile §3 lists the family's drawn
    /// buttons among Xadd-in's own parts).
    /// </summary>
    public sealed class AlertCard : Form
    {
        private readonly WindowTheme _theme;
        private readonly AlertLook _look;
        private readonly int _dpi;
        private readonly string _title;
        private readonly string _message;
        private readonly Font _titleFont;
        private readonly Font _bodyFont;
        private readonly Font _buttonFont;
        private readonly CardButton _cancel;
        private readonly CardButton _action;
        private Rectangle _titleBox, _bodyBox, _band;
        // MOCK (#887, question 4): 0 no mark (Supabase's alert dialog, #778 A1); 1 Info, 2 Warning, 3 Error: a mark before the
        // title in the banners' colours (PageColours: info, warning-600, destructive-600), as part 3's banners carry one.
        private readonly int _toneMark;

        public AlertCard(WindowTheme theme, int dpi, AlertLook look, string title, string message, AlertAction action,
            string actionLabel, int toneMark = 0)
        {
            _toneMark = toneMark;
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            _look = look;
            _dpi = dpi;
            _title = title;
            _message = message;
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
            bool fluent = look == AlertLook.Fluent;
            _titleFont = fluent
                ? new Font("Segoe UI Semibold", S(20), FontStyle.Regular, GraphicsUnit.Pixel)
                : new Font("Segoe UI", S(16), FontStyle.Regular, GraphicsUnit.Pixel);
            _bodyFont = new Font("Segoe UI", S(14), FontStyle.Regular, GraphicsUnit.Pixel);
            _buttonFont = new Font("Segoe UI", S(fluent ? 14 : 12), FontStyle.Regular, GraphicsUnit.Pixel);

            _cancel = new CardButton(this, action == AlertAction.CloseOnly ? "Close" : "Cancel", AlertAction.CloseOnly) { Name = "cancel" };
            _cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_cancel);
            CancelButton = _cancel;
            if (action != AlertAction.CloseOnly)
            {
                _action = new CardButton(this, actionLabel, action) { Name = "action" };
                _action.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(_action);
            }
            // #778: Cancel is the default, so Enter never runs the action unasked.
            AcceptButton = _cancel;
            Lay();
        }

        /// <summary>The card's fill: Supabase's bg-dash-sidebar is the background; Fluent's top is the card layer.</summary>
        internal Color Fill => _theme.IsContrast ? SystemColors.Window
            : _look == AlertLook.Fluent ? _theme.AvatarFill : _theme.Background;

        internal WindowTheme Theme => _theme;
        internal AlertLook Look => _look;
        internal Font ButtonFont => _buttonFont;

        internal int S(int px) => (int)Math.Round(px * _dpi / 96.0);

        private static bool IsArabic(string s)
        {
            if (s == null) return false;
            foreach (char c in s) if (c >= '\u0600' && c <= '\u06FF') return true;
            return false;
        }

        private TextFormatFlags BodyFlags => TextFormatFlags.WordBreak | TextFormatFlags.NoPadding
            | (IsArabic(_message) ? TextFormatFlags.RightToLeft | TextFormatFlags.Right : TextFormatFlags.Left);

        private void Lay()
        {
            bool fluent = _look == AlertLook.Fluent;
            int width = fluent ? S(448) : S(384);
            int pad = fluent ? S(24) : S(20);
            int inner = width - 2 * pad;
            Size titleSize = TextRenderer.MeasureText(_title, _titleFont, new Size(inner, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            Size bodySize = TextRenderer.MeasureText(_message, _bodyFont, new Size(inner, int.MaxValue), BodyFlags);
            int y;
            if (fluent)
            {
                _titleBox = new Rectangle(pad, pad, inner, titleSize.Height);
                y = _titleBox.Bottom + S(12);
                _bodyBox = new Rectangle(pad, y, inner, bodySize.Height);
                y = _bodyBox.Bottom + pad;
                int bh = S(32), gap = S(8);
                _band = new Rectangle(0, y, width, pad + bh + pad);
                int count = _action == null ? 1 : 2;
                int bw = (inner - gap * (count - 1)) / count;
                if (_action != null)
                {
                    // Fluent: the primary first, at the start; the close button last.
                    _action.Bounds = new Rectangle(pad, y + pad, bw, bh);
                    _cancel.Bounds = new Rectangle(pad + bw + gap, y + pad, bw, bh);
                }
                else _cancel.Bounds = new Rectangle(pad + inner - bw, y + pad, bw, bh);
                ClientSize = new Size(width, _band.Bottom);
            }
            else
            {
                int mark = _toneMark == 0 ? 0 : S(16) + S(8);
                _titleBox = new Rectangle(pad + mark, S(12), inner - mark, titleSize.Height);
                int rule = _titleBox.Bottom + S(12);
                _bodyBox = new Rectangle(pad, rule + S(14), inner, bodySize.Height);
                y = _bodyBox.Bottom + S(16);
                _band = new Rectangle(0, y, width, S(12) + S(26) + S(12));
                int bh = S(26), gap = S(8);
                int right = width - pad;
                if (_action != null)
                {
                    int aw = ButtonWidth(_action.Text);
                    _action.Bounds = new Rectangle(right - aw, y + S(12), aw, bh);
                    right -= aw + gap;
                }
                int cw = ButtonWidth(_cancel.Text);
                _cancel.Bounds = new Rectangle(right - cw, y + S(12), cw, bh);
                ClientSize = new Size(width, _band.Bottom);
            }
        }

        // Supabase's tiny button: px-2.5 (10 a side) around text-xs.
        private int ButtonWidth(string text) =>
            TextRenderer.MeasureText(text, _buttonFont, Size.Empty, TextFormatFlags.NoPadding).Width + 2 * S(10) + 2;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11 draws the rounded corners, the 1-px edge and the shadow (DWMWA_WINDOW_CORNER_PREFERENCE = round,
            // 8 px, Supabase's rounded-lg; DWMWA_BORDER_COLOR = the pack's border).
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, 4);
            Color edge = _theme.IsContrast ? SystemColors.WindowText : _theme.Border;
            int colorref = edge.R | (edge.G << 8) | (edge.B << 16);
            DwmSetWindowAttribute(Handle, 34, ref colorref, 4);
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
            Color muted = _theme.IsContrast ? SystemColors.WindowText : _theme.MutedForeground;
            Color line = _theme.IsContrast ? SystemColors.WindowText : _theme.Border;
            TextRenderer.DrawText(g, _title, _titleFont, _titleBox, text, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            if (_toneMark != 0)
            {
                Color tone = _theme.IsContrast ? SystemColors.WindowText
                    : _toneMark == 1 ? _theme.Page.Info : _toneMark == 2 ? _theme.Page.WarningText : _theme.Page.StopText;
                int d = S(16);
                var r = new Rectangle(_titleBox.Left - S(8) - d, _titleBox.Top + (_titleFont.Height - d) / 2 + 1, d, d);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(tone, S(2) * 0.75f)) g.DrawEllipse(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                using (var f = new Font("Segoe UI Semibold", S(11), FontStyle.Regular, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, _toneMark == 1 ? "i" : _toneMark == 2 ? "!" : "×", f, r, tone,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                g.SmoothingMode = SmoothingMode.None;
            }
            // Supabase's description is foreground-light (compat.css maps it to muted-foreground); Fluent's body is the text colour.
            TextRenderer.DrawText(g, _message, _bodyFont, _bodyBox, _look == AlertLook.Fluent ? text : muted, BodyFlags);
            using (var pen = new Pen(line))
            {
                if (_look == AlertLook.Supabase)
                {
                    int rule = _titleBox.Bottom + S(12);
                    g.DrawLine(pen, 0, rule, Width, rule);
                    g.DrawLine(pen, 0, _band.Top, Width, _band.Top);
                }
                else
                {
                    using (var band = new SolidBrush(_theme.IsContrast ? SystemColors.Window : _theme.Background))
                        g.FillRectangle(band, _band);
                    g.DrawLine(pen, 0, _band.Top, Width, _band.Top);
                }
            }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            return base.ProcessDialogKey(keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _titleFont.Dispose(); _bodyFont.Dispose(); _buttonFont.Dispose(); }
            base.Dispose(disposing);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>
        /// MOCK: shows the card over <paramref name="window"/>: a dim over the window below its top row (as F, #961, and the
        /// approved concept, "Settings and the confirm dialog open over the window, which dims behind them"), the card centred
        /// on it.
        /// </summary>
        public static AlertCard ShowOver(Form window, WindowTheme theme, AlertLook look, string title, string message,
            AlertAction action, string label)
        {
            int dpi = GetDpiForWindow(window.Handle);
            int top = (int)Math.Round(WindowSizes.TopRowHeight * dpi / 96.0);
            Rectangle client = window.RectangleToScreen(window.ClientRectangle);
            Rectangle below = new Rectangle(client.Left, client.Top + top, client.Width, client.Height - top);
            // The dim: the window as it is now, under black at Supabase's 40 % (alert-dialog.tsx@86c813ec:112) or Fluent's
            // 30 % smoke; in a contrast theme, none: Windows' colours only. Drawn from a copy, as F's scrim (#961), because
            // a layered window does not show in a copy of the screen.
            var shot = new Bitmap(window.ClientSize.Width, window.ClientSize.Height);
            window.DrawToBitmap(shot, new Rectangle(Point.Empty, window.ClientSize));
            int alpha = theme.IsContrast ? 0 : look == AlertLook.Fluent ? 77 : 102;
            AlertCard card = null;
            Form dim = null;
            PerMonitor(() =>
            {
                dim = new Form
                {
                    FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false,
                    Bounds = below, TopMost = true,
                };
                Form d = dim;
                d.Paint += (s, e) =>
                {
                    e.Graphics.DrawImage(shot, new Rectangle(0, 0, below.Width, below.Height), new Rectangle(0, top, below.Width, below.Height), GraphicsUnit.Pixel);
                    using (var b = new SolidBrush(Color.FromArgb(alpha, 0, 0, 0))) e.Graphics.FillRectangle(b, 0, 0, below.Width, below.Height);
                };
                d.Disposed += (s, e) => shot.Dispose();
                d.Show(window);
                card = new AlertCard(theme, dpi, look, title, message, action, label);
                card.Location = new Point(below.Left + (below.Width - card.Width) / 2, below.Top + (below.Height - card.Height) / 2);
                card.TopMost = true;
                card.FormClosed += (s, e) => { d.Close(); d.Dispose(); };
                card.Show(d);
            });
            card.Tag = dim;
            return card;
        }

        /// <summary>MOCK: runs <paramref name="make"/> Per Monitor v2, as the window is made (#813).</summary>
        public static void PerMonitor(Action make)
        {
            IntPtr old = SetThreadDpiAwarenessContext(new IntPtr(-4));
            try { make(); }
            finally { SetThreadDpiAwarenessContext(old); }
        }

        /// <summary>MOCK: a card alone, Per Monitor v2 at its monitor's DPI, centred on the screen.</summary>
        public static AlertCard Alone(WindowTheme theme, AlertLook look, string title, string message, AlertAction action, string label, int toneMark = 0)
        {
            AlertCard card = null;
            PerMonitor(() =>
            {
                int dpi;
                using (var probe = new Form { StartPosition = FormStartPosition.CenterScreen }) { IntPtr h = probe.Handle; dpi = GetDpiForWindow(h); }
                card = new AlertCard(theme, dpi, look, title, message, action, label, toneMark) { StartPosition = FormStartPosition.CenterScreen };
                IntPtr made = card.Handle;
            });
            return card;
        }

        [DllImport("user32.dll")]
        private static extern int GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

        /// <summary>
        /// MOCK: a toast at the page's bottom end, above the status line, as Supabase's Sonner (sonner.mdx@86c813ec:61-72:
        /// short-lived, non-blocking feedback): bg-overlay (the pack's popover), border, rounded, a title and a line.
        /// </summary>
        public static Form ShowToast(Form window, WindowTheme theme, string title, string line)
        {
            int dpi = GetDpiForWindow(window.Handle);
            Func<int, int> s = px => (int)Math.Round(px * dpi / 96.0);
            Color fill = theme.IsContrast ? SystemColors.Window : theme.Page.Popover;
            var toast = new Form
            {
                FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, ShowInTaskbar = false,
                BackColor = fill, Size = new Size(s(356), s(64)), Text = title, AccessibleName = title,
            };
            var strong = new Font("Segoe UI Semibold", s(13), FontStyle.Regular, GraphicsUnit.Pixel);
            var small = new Font("Segoe UI", s(13), FontStyle.Regular, GraphicsUnit.Pixel);
            toast.Paint += (o, e) =>
            {
                Color text = theme.IsContrast ? SystemColors.WindowText : theme.Foreground;
                Color muted = theme.IsContrast ? SystemColors.WindowText : theme.MutedForeground;
                TextRenderer.DrawText(e.Graphics, title, strong, new Point(s(16), s(13)), text, TextFormatFlags.NoPadding);
                TextRenderer.DrawText(e.Graphics, line, small, new Point(s(16), s(35)), muted, TextFormatFlags.NoPadding);
            };
            toast.HandleCreated += (o, e) =>
            {
                int round = 2;
                DwmSetWindowAttribute(toast.Handle, 33, ref round, 4);
                Color edge = theme.IsContrast ? SystemColors.WindowText : theme.Border;
                int colorref = edge.R | (edge.G << 8) | (edge.B << 16);
                DwmSetWindowAttribute(toast.Handle, 34, ref colorref, 4);
            };
            toast.Disposed += (o, e) => { strong.Dispose(); small.Dispose(); };
            Rectangle client = window.RectangleToScreen(window.ClientRectangle);
            int bottom = client.Bottom - s(WindowSizes.StatusLineHeight) - s(16);
            toast.Location = new Point(client.Right - toast.Width - s(16), bottom - toast.Height);
            PerMonitor(() => toast.Show(window));
            return toast;
        }

        /// <summary>A drawn button in the pack's colours, Supabase's variants or Fluent's.</summary>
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
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                WindowTheme t = _card.Theme;
                Graphics g = e.Graphics;
                g.Clear(Parent.BackColor);
                if (_card.Look == AlertLook.Fluent)
                {
                    using (var band = new SolidBrush(t.IsContrast ? SystemColors.Window : t.Background)) g.FillRectangle(band, ClientRectangle);
                }
                Color fill, edge, words;
                Colours(t, out fill, out edge, out words);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int r = _card.S(_card.Look == AlertLook.Fluent ? 4 : 6);
                var box = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (GraphicsPath path = Round(box, r))
                using (var b = new SolidBrush(fill))
                using (var p = new Pen(edge))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, words,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                if (Focused && ShowFocusCues)
                {
                    using (var ring = new Pen(t.Focus, _card.S(2)))
                    using (GraphicsPath path = Round(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), r))
                        g.DrawPath(ring, path);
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
                Pack pack = PackOf(t);
                var c = new WinFormsColors(pack.Colors);
                Color bg = t.Background;
                bool dark = t.IsDark;
                if (_card.Look == AlertLook.Fluent)
                {
                    if (_kind == AlertAction.CloseOnly)
                    {
                        fill = PackColours.Over(bg, c.ControlRaised); edge = PackColours.Over(bg, c.Border); words = t.Foreground;
                    }
                    else
                    {
                        // Fluent's accent button: the accent fill with its own words; Fluent has no red primary.
                        fill = PackColours.Over(bg, c.Primary); edge = fill; words = PackColours.Over(fill, c.PrimaryForeground);
                    }
                    return;
                }
                switch (_kind)
                {
                    case AlertAction.Destructive:
                        fill = PackColours.Over(bg, dark ? c.Destructive400 : c.Destructive300);
                        edge = PackColours.Over(fill, c.BorderDestructive);
                        words = t.Foreground;
                        return;
                    case AlertAction.Warning:
                        fill = PackColours.Over(bg, dark ? c.Warning400 : c.Warning300);
                        edge = PackColours.Over(fill, c.BorderWarning);
                        words = t.Foreground;
                        return;
                    case AlertAction.Primary:
                        fill = PackColours.Over(bg, dark ? c.Brand500 : c.Brand400);
                        edge = PackColours.Over(fill, Color.FromArgb(191, c.Brand500 /* border-brand-500/75 */));
                        words = t.Foreground;
                        return;
                    default:
                        // Supabase's default: bg-background (dark: bg-card), border-strong (the pack's input border).
                        fill = PackColours.Over(bg, dark ? c.Card : c.Background);
                        edge = PackColours.Over(fill, c.Input);
                        words = t.Foreground;
                        return;
                }
            }

            private static Pack PackOf(WindowTheme t)
            {
                foreach (Pack p in new[] { PackRegistry.ClayLight, PackRegistry.ClayDark, PackRegistry.SupabaseLight, PackRegistry.SupabaseDark })
                    if (p.Id == t.Name) return p;
                return t.IsDark ? PackRegistry.ClayDark : PackRegistry.ClayLight;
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
