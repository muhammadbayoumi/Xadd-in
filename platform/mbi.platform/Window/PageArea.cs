using System;
using System.Collections.Generic;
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
    /// The colours C draws its banners, empty state and skeleton in (W-S6 part 3, #903): Clay's own roles, which are
    /// Claude's (Oxygen 0034, #306 -7800605080). Warning and StopsWork take the pack's 200 tint and 600 words; Info takes
    /// the card with its icon in info, since the pack has no info tint (#903 -7863016354, point 1).
    /// </summary>
    public sealed class PageColours
    {
        private PageColours(Color card, Color foreground, Color border, Color skeleton, Color info,
            Color warningFill, Color warningText, Color stopFill, Color stopText)
        {
            Card = card; Foreground = foreground; Border = border; Skeleton = skeleton; Info = info;
            WarningFill = warningFill; WarningText = warningText; StopFill = stopFill; StopText = stopText;
        }

        /// <summary>Makes C's colours from one of Oxygen's packs.</summary>
        public static PageColours From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color bg = t.Background;
            Color card = PackColours.Over(bg, t.Card);
            return new PageColours(
                card,
                PackColours.Over(bg, t.Foreground),
                PackColours.Over(bg, t.Border),
                // The skeleton is bg-muted (skeleton.tsx@86c813ec:4), as W-S7's (TableEditorColours.Skeleton).
                PackColours.Over(bg, t.Muted),
                PackColours.Over(card, t.Info),
                PackColours.Over(bg, t.Warning200),
                PackColours.Over(bg, t.Warning600),
                PackColours.Over(bg, t.Destructive200),
                PackColours.Over(bg, t.Destructive600));
        }

        /// <summary>Windows' own colours, for a contrast theme.</summary>
        public static PageColours Contrast() => new PageColours(
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText, SystemColors.GrayText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.Window, SystemColors.WindowText);

        /// <summary>The card: an Info banner's fill.</summary>
        public Color Card { get; }
        /// <summary>An Info banner's words.</summary>
        public Color Foreground { get; }
        /// <summary>A banner's edge.</summary>
        public Color Border { get; }
        /// <summary>The skeleton's bars: muted.</summary>
        public Color Skeleton { get; }
        /// <summary>An Info banner's icon.</summary>
        public Color Info { get; }
        /// <summary>A Warning banner's fill: warning-200.</summary>
        public Color WarningFill { get; }
        /// <summary>A Warning banner's words and icon: warning-600.</summary>
        public Color WarningText { get; }
        /// <summary>A StopsWork banner's fill: destructive-200.</summary>
        public Color StopFill { get; }
        /// <summary>A StopsWork banner's words and icon: destructive-600.</summary>
        public Color StopText { get; }

        internal Color Fill(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningFill : kind == BannerKind.StopsWork ? StopFill : Card;

        internal Color Text(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningText : kind == BannerKind.StopsWork ? StopText : Foreground;

        internal Color Icon(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningText : kind == BannerKind.StopsWork ? StopText : Info;
    }

    /// <summary>
    /// C, the open page (W-S6 part 3, #903): the page's banners at its top, in the order the product showed them, and under
    /// them its body, its empty state or its skeleton (#181 -7741051762, section C). A page shows its banners in every state.
    /// UI thread only.
    /// </summary>
    internal sealed class PageArea : Panel
    {
        private WindowTheme _theme;
        private PageColours _colours;
        private readonly TableLayoutPanel _banners;
        private readonly Panel _content;
        private WindowPage _page;
        private Control _body;
        private Font _font;
        private int _dpi = DpiScale.Default;

        internal PageArea(WindowTheme theme, PageColours colours)
        {
            _theme = theme;
            _colours = colours;
            BackColor = theme.Background;
            _content = new Panel { Dock = DockStyle.Fill, BackColor = theme.Background };
            _banners = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                BackColor = theme.Background,
            };
            _banners.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(_content);
            Controls.Add(_banners);
        }

        /// <summary>Shows <paramref name="page"/>: its banners, then its body, empty state or skeleton.</summary>
        internal void Show(WindowPage page, Control body)
        {
            _page = page;
            _body = body;
            SuspendLayout();
            foreach (Control old in _banners.Controls) old.Dispose();
            _banners.Controls.Clear();
            _banners.RowStyles.Clear();
            if (page != null)
            {
                int padding = DpiScale.ToPixels(Gap, _dpi);
                _banners.Padding = page.Banners.Count > 0 ? new Padding(padding, padding, padding, 0) : Padding.Empty;
                foreach (PageBanner banner in page.Banners)
                {
                    var bar = new BannerBar(_theme, _colours, banner, CloseBanner, _dpi) { Dock = DockStyle.Top };
                    bar.Margin = new Padding(0, 0, 0, DpiScale.ToPixels(8, _dpi));
                    _banners.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    _banners.Controls.Add(bar);
                }
            }
            for (int i = _content.Controls.Count - 1; i >= 0; i--)
            {
                Control c = _content.Controls[i];
                _content.Controls.RemoveAt(i);
                if (c is EmptyState || c is Skeleton) c.Dispose();
            }
            PageState state = page?.State ?? PageState.Content;
            if (page != null && state == PageState.Loading) _content.Controls.Add(new Skeleton(_colours, _dpi) { Dock = DockStyle.Fill });
            else if (page != null && (state == PageState.Empty || body == null))
                _content.Controls.Add(new EmptyState(_theme, page, _dpi) { Dock = DockStyle.Fill });
            else if (body != null)
            {
                body.Dock = DockStyle.Fill;
                _content.Controls.Add(body);
            }
            ResumeLayout(true);
        }

        // C's words are Supabase's text-sm, 14 (admonition.mdx@86c813ec; Fluent InfoBar's message is 14 too), in the profile's
        // typeface; the banners, the empty state and their buttons take it from here.
        /// <summary>Draws C at the window's DPI, which the view gives, as it gives the other parts theirs.</summary>
        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font old = _font;
            _font = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, _dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            Font = _font;
            old?.Dispose();
            Show(_page, _body);
        }

        /// <summary>The DPI C draws at: the window's, from the nearest C a control is in.</summary>
        internal static int DpiOf(Control control)
        {
            for (Control c = control; c != null; c = c.Parent)
                if (c is PageArea area) return area._dpi;
            return DpiScale.Default;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _font?.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>Draws C in other colours.</summary>
        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            _colours = theme.Page;
            BackColor = _content.BackColor = _banners.BackColor = theme.Background;
            Show(_page, _body);
        }

        // A press runs the action through a slot, as every place of the window does (#267): a slot asks the action whether
        // it can run and keeps its run.
        internal static void Press(PageAction action)
        {
            if (action?.Action == null) return;
            new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action).Press();
        }

        // The page's padding: Supabase PageContainer's px-6 (layout.mdx@86c813ec), 24.
        internal const int Gap = 24;

        // A user's × closes an Info or Warning banner (Fluent InfoBar's IsClosable); the product shows it again by its id.
        private void CloseBanner(string id)
        {
            if (_page == null || !_page.Close(id)) return;
            Show(_page, _body);
        }
    }

    /// <summary>
    /// One banner (C1, #181 -7741051762): its kind's icon, the product's words, its one or two buttons and, unless it stops
    /// the work, a ×. The buttons sit beside the words while they fit, else under them (Fluent InfoBar's orientations:
    /// InfoBar_themeresources.xaml@1e1fac1a:62-93).
    /// </summary>
    internal sealed class BannerBar : Control
    {
        private readonly int _dpi;
        private readonly PageColours _colours;
        private readonly PageBanner _banner;
        private readonly List<Button> _buttons = new List<Button>();
        private readonly ToolStrip _close;
        private Bitmap _icon;
        private Rectangle _textBox;

        internal BannerBar(WindowTheme theme, PageColours colours, PageBanner banner, Action<string> close, int dpi)
        {
            _dpi = dpi;
            _colours = colours;
            _banner = banner;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            BackColor = colours.Fill(banner.Kind);
            AccessibleRole = AccessibleRole.Alert;
            AccessibleName = banner.Text;
            foreach (PageAction action in banner.Actions)
            {
                var button = new Button { Text = action.Label, FlatStyle = FlatStyle.System, AutoSize = true, UseVisualStyleBackColor = true };
                PageAction pressed = action;
                button.Click += (s, e) => PageArea.Press(pressed);
                _buttons.Add(button);
                Controls.Add(button);
            }
            if (banner.Kind != BannerKind.StopsWork)
            {
                _close = new ToolStrip
                {
                    GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.None, AutoSize = true, BackColor = BackColor,
                    Renderer = new WindowRenderer(theme, () => _dpi), Padding = Padding.Empty,
                };
                var x = new ToolStripButton
                {
                    DisplayStyle = ToolStripItemDisplayStyle.Image, ToolTipText = "Close", AccessibleName = "Close",
                    Image = LucideIcons.Draw("x", colours.Text(banner.Kind), _dpi), ImageScaling = ToolStripItemImageScaling.None,
                };
                string id = banner.Id;
                x.Click += (s, e) => close(id);
                _close.Items.Add(x);
                Controls.Add(_close);
            }
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private string IconName => _banner.Kind == BannerKind.Info ? "info"
            : _banner.Kind == BannerKind.Warning ? "triangle-alert" : "circle-x";

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Width <= 0) return;
            int pad = Px(16), iconRight = Px(16 + 14), closeW = _close != null ? Px(38) : 0;
            int left = pad + iconRight, right = Width - pad - closeW;
            int buttonsW = 0, buttonH = 0;
            foreach (Button b in _buttons) { buttonsW += b.PreferredSize.Width + Px(8); buttonH = Math.Max(buttonH, b.PreferredSize.Height); }
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            int lineH = TextRenderer.MeasureText("Ag", Font, new Size(int.MaxValue, 0), flags).Height;
            Size oneLine = TextRenderer.MeasureText(_banner.Text, Font, new Size(int.MaxValue, 0), flags);
            bool beside = _buttons.Count == 0 || left + oneLine.Width + Px(16) + buttonsW <= right;
            int textW = beside ? Math.Max(Px(40), right - left - (buttonsW > 0 ? buttonsW + Px(16) : 0)) : Math.Max(Px(40), right - left);
            Size text = TextRenderer.MeasureText(_banner.Text, Font, new Size(textW, 0), flags);
            int top = Px(14);
            int rowH = Math.Max(Math.Max(text.Height, lineH), beside ? buttonH : 0);
            _textBox = new Rectangle(left, top + (beside ? (rowH - text.Height) / 2 : 0), textW, text.Height);
            int bx = beside ? right - buttonsW + Px(8) : left;
            int by = beside ? top + (rowH - buttonH) / 2 : top + text.Height + Px(12);
            foreach (Button b in _buttons)
            {
                b.Size = b.PreferredSize;
                b.Location = new Point(bx, by);
                bx += b.Width + Px(8);
            }
            int height = beside ? top + rowH + Px(14) : by + buttonH + Px(16);
            height = Math.Max(height, Px(48));
            if (_close != null) _close.Location = new Point(Width - pad / 2 - _close.Width, Px(5));
            if (Height != height) Height = height;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            using (var pen = new Pen(_colours.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (_icon == null) _icon = LucideIcons.Draw(IconName, _colours.Icon(_banner.Kind), _dpi);
            int iconTop = _textBox.Top + Math.Max(0, (TextRenderer.MeasureText("Ag", Font).Height - _icon.Height) / 2);
            g.DrawImageUnscaled(_icon, Px(16), iconTop);
            TextRenderer.DrawText(g, _banner.Text, Font, _textBox, _colours.Text(_banner.Kind),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _icon?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A page with nothing to show yet (C1, #181 -7741051762): its words, then its choice as a drop-down button and its
    /// action (6e2's shape, #306 -7747888077), centred in the page as Supabase's presentational empty state
    /// (empty-states.mdx@86c813ec:6-58). The layout waits on the owner's answer (#903).
    /// </summary>
    internal sealed class EmptyState : Panel
    {
        private readonly int _dpi;
        private readonly System.Windows.Forms.Label _words;
        private readonly FlowLayoutPanel _row;

        internal EmptyState(WindowTheme theme, WindowPage page, int dpi)
        {
            _dpi = dpi;
            BackColor = theme.Background;
            _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = theme.Background };
            if (page.EmptyChoice != null)
            {
                var menu = new ContextMenuStrip();
                foreach (PageAction item in page.EmptyChoice.Items)
                {
                    PageAction chosen = item;
                    menu.Items.Add(item.Label, null, (s, e) => PageArea.Press(chosen));
                }
                var choice = new Button { Text = page.EmptyChoice.Label + "  ▾", FlatStyle = FlatStyle.System, AutoSize = true, Name = "C1.choice" };
                choice.Click += (s, e) => menu.Show(choice, new Point(0, choice.Height));
                choice.Disposed += (s, e) => menu.Dispose();
                _row.Controls.Add(choice);
            }
            if (page.EmptyAction != null)
            {
                var action = new Button { Text = page.EmptyAction.Label, FlatStyle = FlatStyle.System, AutoSize = true, Name = "C1.action" };
                PageAction pressed = page.EmptyAction;
                action.Click += (s, e) => PageArea.Press(pressed);
                _row.Controls.Add(action);
            }
            if (page.EmptyText != null)
                _words = new System.Windows.Forms.Label { Text = page.EmptyText, AutoSize = true, ForeColor = theme.MutedForeground, BackColor = theme.Background };
            if (_words != null) Controls.Add(_words);
            Controls.Add(_row);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int gap = DpiScale.ToPixels(12, _dpi), pad = DpiScale.ToPixels(PageArea.Gap, _dpi);
            _row.MaximumSize = new Size(Math.Max(1, Width - 2 * pad), 0);
            int wordsH = 0;
            if (_words != null)
            {
                _words.MaximumSize = new Size(Math.Max(1, Width - 2 * pad), 0);
                wordsH = _words.PreferredSize.Height + gap;
            }
            Size row = _row.PreferredSize;
            int top = Math.Max(pad, (Height - wordsH - row.Height) / 2);
            if (_words != null) _words.Location = new Point((Width - _words.PreferredSize.Width) / 2, top);
            _row.Size = row;
            _row.Location = new Point(Math.Max(pad, (Width - row.Width) / 2), top + wordsH);
        }
    }

    /// <summary>
    /// A page that reads its data (C1): Supabase's grey skeleton (Oxygen rule app-window-loading-skeleton, 0032; owner's
    /// «هيكل رمادي (Supabase)», #181 -7741202976): six bars 16 high (h-4) in muted, rounded 6 (rounded-md), drawn still in
    /// the gallery; Windows' animation setting governs the pulse (#903 -7863016354, point 6).
    /// </summary>
    internal sealed class Skeleton : Control
    {
        private readonly int _dpi;
        private static readonly int[] Widths = { 100, 92, 96, 70, 88, 60 };
        private readonly PageColours _colours;

        internal Skeleton(PageColours colours, int dpi)
        {
            _dpi = dpi;
            _colours = colours;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.ProgressBar;
            AccessibleName = "Loading";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = DpiScale.ToPixels(PageArea.Gap, _dpi), h = DpiScale.ToPixels(16, _dpi);
            int step = h + DpiScale.ToPixels(12, _dpi), r = DpiScale.ToPixels(6, _dpi), full = Width - 2 * pad;
            using (var brush = new SolidBrush(_colours.Skeleton))
            {
                for (int i = 0; i < Widths.Length; i++)
                {
                    var bar = new Rectangle(pad, pad + i * step, full * Widths[i] / 100, h);
                    using (GraphicsPath path = Rounded(bar, r)) g.FillPath(brush, path);
                }
            }
        }

        private static GraphicsPath Rounded(Rectangle b, int r)
        {
            var p = new GraphicsPath();
            int d = 2 * r;
            p.AddArc(b.Left, b.Top, d, d, 180, 90);
            p.AddArc(b.Right - d, b.Top, d, d, 270, 90);
            p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
            p.AddArc(b.Left, b.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
