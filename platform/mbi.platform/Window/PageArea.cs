using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.designsystem;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;
using Oxygen.Tokens;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// The colours C draws its banners, empty state and skeleton in (W-S6 part 3, #903): Clay's own roles, which are
    /// Claude's (Oxygen 0034, #306 -7800605080). Warning and StopsWork take the pack's 200 tint and 600 words; Info takes
    /// the card with its icon in info, since the pack has no info tint (#903 -7863016354, point 1). Each kind's edge is the
    /// pack's border of that kind, as Supabase's Admonition draws it (stage 5 round 1, S1).
    /// </summary>
    public sealed class PageColours
    {
        private PageColours(Color card, Color foreground, Color skeleton, Color info, Color infoEdge,
            Color warningFill, Color warningText, Color warningEdge, Color stopFill, Color stopText, Color stopEdge,
            Color popover, bool dark)
        {
            Card = card; Foreground = foreground; Skeleton = skeleton; Info = info; InfoEdge = infoEdge;
            WarningFill = warningFill; WarningText = warningText; WarningEdge = warningEdge;
            StopFill = stopFill; StopText = stopText; StopEdge = stopEdge;
            Popover = popover; IsDark = dark;
        }

        /// <summary>Makes C's colours from one of Oxygen's packs.</summary>
        public static PageColours From(Pack pack)
        {
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            var t = new WinFormsColors(pack.Colors);
            Color bg = t.Background;
            Color card = PackColours.Over(bg, t.Card);
            Color warningFill = PackColours.Over(bg, t.Warning200);
            Color stopFill = PackColours.Over(bg, t.Destructive200);
            return new PageColours(
                card,
                PackColours.Over(bg, t.Foreground),
                // The skeleton is bg-muted (skeleton.tsx@86c813ec:4), as W-S7's (TableEditorColours.Skeleton).
                PackColours.Over(bg, t.Muted),
                PackColours.Over(card, t.Info),
                // Admonition's edges: border-info, border-warning, border-destructive over the banner's own fill.
                PackColours.Over(card, t.BorderInfo),
                warningFill,
                PackColours.Over(bg, t.Warning600),
                PackColours.Over(warningFill, t.BorderWarning),
                stopFill,
                PackColours.Over(bg, t.Destructive600),
                PackColours.Over(stopFill, t.BorderDestructive),
                // The choice's menu: Supabase's DropdownMenu content, bg-overlay; the pack's popover. Its edge is the window's
                // border (MenuColours), as the pack has no border-overlay.
                PackColours.Over(bg, t.Popover),
                PackColours.IsDark(pack));
        }

        /// <summary>Windows' own colours, for a contrast theme.</summary>
        public static PageColours Contrast() => new PageColours(
            SystemColors.Window, SystemColors.WindowText, SystemColors.GrayText, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, false);

        /// <summary>The card: an Info banner's fill.</summary>
        public Color Card { get; }
        /// <summary>An Info banner's words.</summary>
        public Color Foreground { get; }
        /// <summary>The skeleton's bars: muted.</summary>
        public Color Skeleton { get; }
        /// <summary>An Info banner's icon.</summary>
        public Color Info { get; }
        /// <summary>An Info banner's edge: border-info.</summary>
        public Color InfoEdge { get; }
        /// <summary>A Warning banner's fill: warning-200.</summary>
        public Color WarningFill { get; }
        /// <summary>A Warning banner's words and icon: warning-600.</summary>
        public Color WarningText { get; }
        /// <summary>A Warning banner's edge: border-warning.</summary>
        public Color WarningEdge { get; }
        /// <summary>A StopsWork banner's fill: destructive-200.</summary>
        public Color StopFill { get; }
        /// <summary>A StopsWork banner's words and icon: destructive-600.</summary>
        public Color StopText { get; }
        /// <summary>A StopsWork banner's edge: border-destructive.</summary>
        public Color StopEdge { get; }
        /// <summary>The choice's menu: popover.</summary>
        public Color Popover { get; }
        /// <summary>Whether the pack is dark: the ×'s subtle fills are white, else black (Fluent).</summary>
        public bool IsDark { get; }

        internal Color Fill(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningFill : kind == BannerKind.StopsWork ? StopFill : Card;

        internal Color Text(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningText : kind == BannerKind.StopsWork ? StopText : Foreground;

        internal Color Icon(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningText : kind == BannerKind.StopsWork ? StopText : Info;

        internal Color Edge(BannerKind kind) =>
            kind == BannerKind.Warning ? WarningEdge : kind == BannerKind.StopsWork ? StopEdge : InfoEdge;
    }

    /// <summary>
    /// C, the open page (W-S6 part 3, #903): the page's banners at its top, in the order the product showed them, and under
    /// them its body, its empty state or its skeleton (#181 -7741051762, section C). A page shows its banners in every state.
    /// Each show keeps what has not changed: a banner the product shows again unchanged keeps its control and its focus, and
    /// only the buttons' states are read again from their slots (stage 5 round 1, S3 and M2). UI thread only.
    /// </summary>
    internal sealed class PageArea : Panel
    {
        private WindowTheme _theme;
        private PageColours _colours;
        private readonly BannerStack _banners;
        private readonly Panel _content;
        private WindowPage _page;
        private Control _body;
        private Control _state;
        private Font _font;
        private int _dpi = DpiScale.Default;

        internal PageArea(WindowTheme theme, PageColours colours, IWindowFrameApi api)
        {
            Api = api;
            _theme = theme;
            _colours = colours;
            BackColor = theme.Background;
            _content = new Panel { Dock = DockStyle.Fill, BackColor = theme.Background };
            // Tab reaches the banners before the page under them.
            _content.TabIndex = 1;
            _banners = new BannerStack(this, theme) { Dock = DockStyle.Top, BackColor = theme.Background, TabIndex = 0 };
            Controls.Add(_content);
            Controls.Add(_banners);
        }

        internal int Dpi => _dpi;

        /// <summary>The part under the banners: the open page's body, its empty state or its skeleton.</summary>
        internal Control Content => _content;

        /// <summary>Windows' calls the view makes, for the banners' scroll bar look; null in a test.</summary>
        internal IWindowFrameApi Api { get; }

        /// <summary>Shows <paramref name="page"/>: its banners, then its body, empty state or skeleton.</summary>
        internal void Show(WindowPage page, Control body) => Show(page, body, false);

        private void Show(WindowPage page, Control body, bool remake)
        {
            bool samePage = !remake && page != null && _page != null && string.Equals(page.Id, _page.Id, StringComparison.Ordinal);
            // A theme or a DPI makes C's parts anew: the control that held the focus is found again by its place (stage 7).
            string[] focus = remake ? FocusPlace() : null;
            _page = page;
            _body = body;
            SuspendLayout();
            try
            {
                WindowPage shownPage = page;
                _banners.Show(page?.Banners ?? new PageBanner[0], samePage, _theme, _colours, _dpi,
                    (id, focused) => CloseBanner(shownPage, id, focused));
                ShowState(page, body, samePage);
            }
            finally
            {
                // Laid out only once the parts are in place: a layout that threw here would hide the first error (round 4).
                ResumeLayout(false);
            }
            PerformLayout();
            if (focus != null) FocusAgain(focus);
        }

        // Where the focus is in C, by names that outlive a remake: the banner's id and its control's name (an action's id,
        // or the ×'s), or the empty state's control's name. Null where the focus is not in C's own parts.
        private string[] FocusPlace()
        {
            if (!ContainsFocus) return null;
            Control focused = null;
            foreach (Control c in Descendants(this))
                if (c.Focused) focused = c;
            if (focused == null) return null;
            for (Control c = focused.Parent; c != null && c != this; c = c.Parent)
            {
                if (c is BannerBar bar) return new[] { "banner", bar.Id, focused.Name };
                if (c is EmptyState) return new[] { "empty", focused.Name };
            }
            return null;
        }

        private void FocusAgain(string[] place)
        {
            foreach (Control c in Descendants(this))
            {
                bool found = place[0] == "banner"
                    ? c.Parent is BannerBar bar && bar.Id == place[1] && c.Name == place[2]
                    : c.Name == place[1] && Ancestors(c).Any(a => a is EmptyState);
                if (!found) continue;
                if (c.CanFocus) c.Focus();
                return;
            }
        }

        private static IEnumerable<Control> Descendants(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                yield return child;
                foreach (Control grandchild in Descendants(child)) yield return grandchild;
            }
        }

        private static IEnumerable<Control> Ancestors(Control control)
        {
            for (Control c = control.Parent; c != null; c = c.Parent) yield return c;
        }

        private void ShowState(WindowPage page, Control body, bool samePage)
        {
            PageState state = page?.State ?? PageState.Content;
            Control wanted;
            if (page == null) wanted = body;
            else if (state == PageState.Loading)
                wanted = samePage && _state is Skeleton kept && kept.Title == page.Title ? _state : new Skeleton(_colours, _dpi, page.Title, Api?.AnimatesClientArea() ?? false);
            else if (state == PageState.Empty || body == null)
                wanted = samePage && _state is EmptyState held && held.Key == EmptyState.KeyOf(page)
                    ? _state : new EmptyState(_theme, _colours, page, _font, _dpi);
            else wanted = body;

            ((wanted as Skeleton))?.SetTop(_banners.HasBanners);
            for (int i = _content.Controls.Count - 1; i >= 0; i--)
            {
                Control c = _content.Controls[i];
                if (ReferenceEquals(c, wanted)) continue;
                _content.Controls.RemoveAt(i);
                if (c is EmptyState || c is Skeleton) c.Dispose();
            }
            if (wanted != null && wanted.Parent != _content)
            {
                wanted.Dock = DockStyle.Fill;
                _content.Controls.Add(wanted);
            }
            _state = wanted;
            (wanted as EmptyState)?.Refresh(page);
        }

        // C's words are Supabase's text-sm, 14 (admonition.mdx@86c813ec; Fluent InfoBar's message is 14 too), in the profile's
        // typeface; the banners, the empty state and their buttons take it from here.
        /// <summary>Draws C at the window's DPI, which the view gives, as it gives the other parts theirs.</summary>
        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font old = _font;
            _font = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, _dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            // C's own parts take the font; the hosted body keeps its own (C1.7, round 2 R2-S6).
            _banners.Font = _font;
            Show(_page, _body, true);
            old?.Dispose();
        }

        // The banners' cap is half of C's height: a new height lays them out again.
        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            _banners?.PerformLayout();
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
            BackColor = _content.BackColor = theme.Background;
            _banners.ApplyTheme(theme);
            Show(_page, _body, true);
        }

        // The page's padding: Supabase PageContainer's px-6 (layout.mdx@86c813ec), 24.
        internal const int Gap = 24;

        /// <summary>Gives a control the focus: Windows' own, which a test that shows no window stands in for.</summary>
        internal Func<Control, bool> TakeFocus { get; set; } = control => control.Focus();

        // A user's × closes an Info or Warning banner (Fluent InfoBar's IsClosable); the product shows it again by its id. The
        // × calls this after its click has returned (BeginInvoke), so no control is freed inside its own handler; the focus
        // it held goes to the next banner, else the one before, else the page (stage 5 round 1, S3).
        internal void CloseBanner(WindowPage shown, string id, bool hadFocus)
        {
            // A × pressed just before another page opened closes nothing there (round 2, optional 1).
            if (_page == null || !ReferenceEquals(shown, _page)) return;
            int place = _banners.IndexOf(id);
            if (!_page.Close(id)) return;
            Show(_page, _body);
            if (!hadFocus) return;
            Control near = _banners.Near(place)?.FirstStop;
            if (near != null && TakeFocus(near)) return;
            if (_content.SelectNextControl(null, true, true, true, false)) return;
            FindForm()?.SelectNextControl(this, true, true, true, true);
        }
    }

    /// <summary>
    /// A button for a product's action, bound to a place that lives as long as the button (#267): the place asks the action
    /// whether it can run, and the button is pressable only while the place is active. While inactive, its reason is its
    /// accessible description, and its tooltip is its name, a new line, then the reason, as the window's other places put
    /// it (<see cref="SlotLook"/>, #262). Read again at each show of C (stage 5 round 1, M2). Window.Core refuses an action
    /// that asks first in a banner or an empty state (#903, stage 7), so pressing one never needs the window's confirm.
    /// </summary>
    internal sealed class ActionButton : Button
    {
        private readonly ButtonSlot _slot;

        internal ActionButton(PageAction action)
        {
            _slot = SlotOf(action);
            Name = action.Id;
            Text = action.Label;
            AccessibleName = action.Label;
            FlatStyle = FlatStyle.System;
            AutoSize = true;
            UseVisualStyleBackColor = true;
            if (Bidi.IsRightToLeft(action.Label)) RightToLeft = RightToLeft.Yes;
            Click += (s, e) =>
            {
                _slot.Press();
                Read();
            };
            Read();
        }

        /// <summary>
        /// The tooltip while the button is inactive: its name, a new line, then its reason; null while active, where the
        /// button's own words already name it. Windows sends a disabled button no mouse input, so its container shows the
        /// tooltip (<see cref="InactiveTips"/>).
        /// </summary>
        internal string InactiveTip { get; private set; }

        /// <summary>Reads the place's state again: pressable while active, else with its reason.</summary>
        internal void Read()
        {
            bool active = _slot.State == ButtonState.Active;
            Enabled = active;
            AccessibleDescription = active ? null : SlotLook.Reason(_slot);
            InactiveTip = active ? null : SlotLook.Tip(_slot, Text, false);
        }

        /// <summary>Puts a product's new action in the place, for a banner shown again in the same shape (round 2, R2-S2).</summary>
        internal void Take(PageAction action)
        {
            _slot.Put(action);
            Read();
        }

        /// <summary>The place for a product's action in C.</summary>
        internal static ButtonSlot SlotOf(PageAction action) =>
            new ButtonSlot(ButtonScope.PerProduct, action.Id, action.Glyph, action.Action);

        /// <summary>Whether two actions are drawn the same: id, words and glyph.</summary>
        internal static bool SameShape(PageAction a, PageAction b) =>
            string.Equals(a.Id, b.Id, StringComparison.Ordinal) && string.Equals(a.Label, b.Label, StringComparison.Ordinal)
            && string.Equals(a.Glyph, b.Glyph, StringComparison.Ordinal);
    }

    /// <summary>
    /// The tooltip of an inactive <see cref="ActionButton"/>, shown by the control that holds it: Windows sends a disabled
    /// window no mouse input, so the container reads the pointer over it and shows the button's reason under it.
    /// </summary>
    internal sealed class InactiveTips : IDisposable
    {
        private readonly Control _host;
        private readonly ToolTip _tip = new ToolTip();
        private ActionButton _showing;

        internal InactiveTips(Control host)
        {
            _host = host;
            host.MouseMove += OnMove;
            host.MouseLeave += (s, e) => Hide();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            var under = _host.GetChildAtPoint(e.Location, GetChildAtPointSkip.Invisible) as ActionButton;
            string text = under == null || under.Enabled ? null : under.InactiveTip;
            if (text == null)
            {
                Hide();
                return;
            }
            if (ReferenceEquals(under, _showing)) return;
            _showing = under;
            // Under the button, as Windows puts a tooltip below the pointer's control.
            _tip.Show(text, _host, under.Left, under.Bottom + DpiScale.ToPixels(4, PageArea.DpiOf(_host)));
        }

        private void Hide()
        {
            if (_showing == null) return;
            _showing = null;
            _tip.Hide(_host);
        }

        public void Dispose() => _tip.Dispose();
    }

    /// <summary>
    /// The banners, 8 apart, inset by the page's padding (C1.4). Those that stop the work are pinned at the top, in the
    /// order the product showed them, so the banner that blocks is never below the fold (round 3, R3-S2); the others
    /// follow in the product's order, in an area that takes at most half of C's height and scrolls past it, so the body,
    /// the empty state or the skeleton keeps the other half (round 2, R2-M1). The scroll bar is Windows' own, given the
    /// Explorer look, dark in a dark pack, as the sidebar's tree (R3-S1). It keeps the control of every banner shown again
    /// in the same shape (stage 5 round 1, S3).
    /// </summary>
    internal sealed class BannerStack : Panel
    {
        private readonly PageArea _area;
        private readonly Panel _scroll;
        private readonly List<BannerBar> _bars = new List<BannerBar>();
        private WindowTheme _theme;

        // The share of C's height the banners take at most: the session's own value (round 2, R2-M1). At 480 high and 150 %,
        // the area that scrolls can be as narrow as one banner's least height beside the pinned ones (round 4's note).
        private const int MostShare = 50;

        internal BannerStack(PageArea area, WindowTheme theme)
        {
            _area = area;
            _theme = theme;
            _scroll = new Panel { TabIndex = 1 };
            _scroll.HandleCreated += (s, e) => TakeLook();
            Controls.Add(_scroll);
        }

        internal bool HasBanners => _bars.Count > 0;

        internal int IndexOf(string id) => _bars.FindIndex(b => string.Equals(b.Id, id, StringComparison.Ordinal));

        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            BackColor = _scroll.BackColor = theme.Background;
            if (_scroll.IsHandleCreated) TakeLook();
        }

        private void TakeLook() => _area.Api?.SetExplorerLook(_scroll.Handle, !_theme.IsContrast, _theme.IsDark);

        /// <summary>
        /// Shows <paramref name="banners"/>. With <paramref name="keep"/>, a bar that draws a banner's shape is kept with its
        /// focus, and a banner that is new is announced to UI Automation, as Fluent's InfoBar announces itself when it opens
        /// (#903 -7863016354, point 7); without it (a page opened, a theme or a DPI), every bar is made anew and none is
        /// announced, since the page itself is new to the reader.
        /// </summary>
        internal void Show(IReadOnlyList<PageBanner> banners, bool keep, WindowTheme theme, PageColours colours, int dpi,
            Action<string, bool> close)
        {
            // Pinned first, then the rest, each in the product's order.
            IEnumerable<PageBanner> ordered = banners.Where(b => b.Kind == BannerKind.StopsWork)
                .Concat(banners.Where(b => b.Kind != BannerKind.StopsWork));
            var next = new List<BannerBar>();
            var made = new List<BannerBar>();
            foreach (PageBanner banner in ordered)
            {
                BannerBar bar = keep ? _bars.FirstOrDefault(b => !next.Contains(b) && b.Shows(banner)) : null;
                if (bar == null)
                {
                    bar = new BannerBar(theme, colours, banner, close, dpi);
                    made.Add(bar);
                }
                else bar.Take(banner, close);
                next.Add(bar);
            }
            // Nothing is added to the controls until every bar is made. The stack lays out once, on the new list: a layout
            // run while a bar is removed or added would still measure and place the bars that are gone, disposed ones
            // included (#938 gate, the performance note).
            List<BannerBar> gone = _bars.Where(b => !next.Contains(b)).ToList();
            _bars.Clear();
            _bars.AddRange(next);
            SuspendLayout();
            _scroll.SuspendLayout();
            try
            {
                foreach (BannerBar bar in gone)
                {
                    bar.Parent?.Controls.Remove(bar);
                    bar.Dispose();
                }
                // A kept bar is already in its place, since its kind decides it; a new one goes to it.
                foreach (BannerBar bar in made) (bar.Pinned ? (Control)this : _scroll).Controls.Add(bar);
                // Tab follows the order on screen: the pinned banners, then the area that scrolls.
                int pinnedTab = 0, scrollTab = 0;
                foreach (BannerBar bar in _bars) bar.TabIndex = bar.Pinned ? pinnedTab++ : scrollTab++;
                _scroll.TabIndex = pinnedTab;
            }
            finally
            {
                _scroll.ResumeLayout(false);
                ResumeLayout(false);
            }
            PerformLayout();
            if (keep) foreach (BannerBar bar in made) bar.Announce();
        }

        /// <summary>
        /// The banner the focus goes to once the one at <paramref name="place"/> has closed: the one now in its place (the
        /// next), else the last (the one before); null when none is left (stage 5 round 1, S3).
        /// </summary>
        internal BannerBar Near(int place)
        {
            if (_bars.Count == 0) return null;
            int at = Math.Min(Math.Max(0, place), _bars.Count - 1);
            return _bars[at];
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            if (_scroll == null) return;
            int dpi = _area.Dpi;
            int pad = DpiScale.ToPixels(PageArea.Gap, dpi), gap = DpiScale.ToPixels(8, dpi);
            int width = Math.Max(1, Width - 2 * pad);
            List<BannerBar> pinned = _bars.Where(b => b.Pinned).ToList();
            List<BannerBar> rest = _bars.Where(b => !b.Pinned).ToList();
            int most = _area.Height * MostShare / 100;
            int y = pad + (pinned.Count == 0 ? 0 : Total(pinned, width, gap) + gap);
            // The scrolling area shows at least one banner's least height beside the pinned ones.
            int room = Math.Max(DpiScale.ToPixels(BannerBar.LeastHeight, dpi), most - y);
            int total = Total(rest, width, gap);
            bool scrolls = rest.Count > 0 && total > room;
            if (scrolls)
            {
                // Every banner, pinned or not, keeps the scroll bar's gutter, so their edges line up.
                width = Math.Max(1, Width - 2 * pad - SystemInformation.GetVerticalScrollBarWidthForDpi(dpi));
                y = pad + (pinned.Count == 0 ? 0 : Total(pinned, width, gap) + gap);
                room = Math.Max(DpiScale.ToPixels(BannerBar.LeastHeight, dpi), most - y);
                // When scrolled to its end, the last banner keeps 8 above the area's bottom edge (round 3, O2).
                total = Total(rest, width, gap) + gap;
            }
            int py = pad;
            foreach (BannerBar bar in pinned)
            {
                int h = bar.HeightFor(width);
                bar.SetBounds(pad, py, width, h);
                py += h + gap;
            }
            // An area that stops scrolling (a × or a taller C) drops the offset it held first, so its bars start at 0 and a
            // later scroll starts from the top (round 4, S1).
            if (!scrolls && _scroll.AutoScroll)
            {
                _scroll.AutoScrollPosition = Point.Empty;
                _scroll.AutoScroll = false;
            }
            int top = scrolls ? _scroll.AutoScrollPosition.Y : 0;
            foreach (BannerBar bar in rest)
            {
                int h = bar.HeightFor(width);
                bar.SetBounds(pad, top, width, h);
                top += h + gap;
            }
            _scroll.AutoScroll = scrolls;
            _scroll.AutoScrollMinSize = scrolls ? new Size(0, total) : Size.Empty;
            int areaH = rest.Count == 0 ? 0 : scrolls ? room : total;
            _scroll.SetBounds(0, y, Width, areaH);
            int height = _bars.Count == 0 ? 0 : rest.Count == 0 ? y - gap : y + areaH;
            if (Height != height) Height = height;
        }

        private static int Total(List<BannerBar> bars, int width, int gap)
        {
            if (bars.Count == 0) return 0;
            int y = 0;
            foreach (BannerBar bar in bars) y += bar.HeightFor(width) + gap;
            return y - gap;
        }
    }

    /// <summary>
    /// One banner (C1, #181 -7741051762): its kind's icon, the product's words, its one or two buttons and, unless it stops
    /// the work, a ×. The buttons sit beside the words while they fit, else under them (Fluent InfoBar's orientations:
    /// InfoBar_themeresources.xaml@1e1fac1a:62-93). Words whose first strong letter is right to left lay out mirrored
    /// (stage 5 round 1, S6).
    /// </summary>
    internal sealed class BannerBar : Control
    {
        private readonly int _dpi;
        private readonly PageColours _colours;
        private PageBanner _banner;
        private Action<string, bool> _onClose;
        private readonly List<ActionButton> _buttons = new List<ActionButton>();
        private readonly BannerClose _close;
        private readonly InactiveTips _tips;
        private readonly bool _rtl;
        private Bitmap _icon;
        private Rectangle _textBox;
        private Rectangle _iconBox;

        internal BannerBar(WindowTheme theme, PageColours colours, PageBanner banner, Action<string, bool> close, int dpi)
        {
            _dpi = dpi;
            _colours = colours;
            _banner = banner;
            _onClose = close;
            _rtl = Bidi.IsRightToLeft(banner.Text);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            // The bar draws no focus: Tab goes to its actions, then its × (stage 5 round 1, M1; #938 gate, MUST-1).
            TabStop = false;
            BackColor = colours.Fill(banner.Kind);
            AccessibleRole = AccessibleRole.Alert;
            AccessibleName = banner.Text;
            _tips = new InactiveTips(this);
            int tab = 0;
            foreach (PageAction action in banner.Actions)
            {
                var button = new ActionButton(action) { TabIndex = tab++ };
                _buttons.Add(button);
                Controls.Add(button);
            }
            // The × comes after the actions in Tab's order (stage 5 round 1, M1).
            if (banner.Kind != BannerKind.StopsWork)
            {
                string id = banner.Id;
                _close = new BannerClose(theme, colours, banner.Kind, dpi) { TabIndex = tab };
                _close.Click += (s, e) =>
                {
                    bool focused = _close.Focused;
                    Action<string, bool> onClose = _onClose;
                    BeginInvoke((Action)(() => onClose(id, focused)));
                };
                Controls.Add(_close);
            }
        }

        internal string Id => _banner.Id;

        /// <summary>
        /// Whether the bar is pinned above the banners that scroll: every banner that stops the work is (C1.4, the owner's
        /// option 1, #903 -7864192036).
        /// </summary>
        internal bool Pinned => _banner.Kind == BannerKind.StopsWork;

        /// <summary>
        /// Tells UI Automation the banner has appeared, with its words, as Fluent's InfoBar does when it opens (#903
        /// -7863016354, point 7). Focus stays where it is. A bar that has no window yet tells it once it has one.
        /// </summary>
        internal void Announce()
        {
            if (IsHandleCreated)
            {
                Notify();
                return;
            }
            EventHandler once = null;
            once = (s, e) =>
            {
                HandleCreated -= once;
                Notify();
            };
            HandleCreated += once;
        }

        // .NET Framework 4.8's notification; false, and nothing said, where Windows has no UI Automation notifications.
        private void Notify() => AccessibilityObject.RaiseAutomationNotification(
            System.Windows.Forms.Automation.AutomationNotificationKind.Other,
            System.Windows.Forms.Automation.AutomationNotificationProcessing.CurrentThenMostRecent,
            _banner.Text);

        /// <summary>
        /// Whether this bar draws <paramref name="banner"/>'s shape: the same id, words, kind, and actions of the same id,
        /// words and glyph. A product that makes its banners anew at each Redraw keeps its bars (round 2, R2-S2).
        /// </summary>
        internal bool Shows(PageBanner banner)
        {
            if (ReferenceEquals(banner, _banner)) return true;
            return string.Equals(banner.Id, _banner.Id, StringComparison.Ordinal)
                && string.Equals(banner.Text, _banner.Text, StringComparison.Ordinal)
                && banner.Kind == _banner.Kind
                && banner.Actions.Count == _banner.Actions.Count
                && banner.Actions.Zip(_banner.Actions, ActionButton.SameShape).All(same => same);
        }

        /// <summary>Takes the product's banner of the same shape: its actions go into the buttons' places, read again.</summary>
        internal void Take(PageBanner banner, Action<string, bool> close)
        {
            _banner = banner;
            _onClose = close;
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Take(banner.Actions[i]);
        }

        /// <summary>The bar's first control Tab stops at: its first pressable action, else its ×; null with neither.</summary>
        internal Control FirstStop => _buttons.Cast<Control>().Concat(_close != null ? new Control[] { _close } : new Control[0])
            .FirstOrDefault(c => c.Enabled && c.TabStop);

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        internal string IconName => _banner.Kind == BannerKind.Info ? "info"
            : _banner.Kind == BannerKind.Warning ? "triangle-alert" : "circle-x";

        // TextBoxControl breaks a word wider than the box, a path or a long name, so it wraps inside the box as the
        // measure says, not cut off at its edge (#938 gate, SHOULD-1).
        internal const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;

        private TextFormatFlags TextFlags => _rtl ? Wrap | TextFormatFlags.RightToLeft | TextFormatFlags.Right : Wrap;

        // Fluent InfoBar: padding 16, icon 16 then 14 to the words, the close 38 square, minimum height 48
        // (InfoBar_themeresources.xaml@1e1fac1a:62-93).
        internal const int LeastHeight = 48;

        private struct Plan
        {
            public Rectangle Icon, Text, Close;
            public Rectangle[] Buttons;
            public int Height;
        }

        private Plan Lay(int width)
        {
            var plan = new Plan { Buttons = new Rectangle[_buttons.Count] };
            int pad = Px(16), icon = Px(16), closeSize = _close != null ? Px(38) : 0;
            // The words and buttons end 8 before the ×'s box, else at the padding (round 2, R2-S5).
            int left = pad + icon + Px(14), right = closeSize > 0 ? width - Px(8) - closeSize - Px(8) : width - pad;
            int buttonsW = 0, buttonH = 0;
            foreach (Button b in _buttons) { buttonsW += b.PreferredSize.Width + Px(8); buttonH = Math.Max(buttonH, b.PreferredSize.Height); }
            int lineH = TextRenderer.MeasureText("Ag", Font, new Size(int.MaxValue, 0), Wrap).Height;
            Size oneLine = TextRenderer.MeasureText(_banner.Text, Font, new Size(int.MaxValue, 0), Wrap);
            bool beside = _buttons.Count == 0 || left + oneLine.Width + Px(16) + buttonsW <= right;
            int textW = Math.Max(Px(40), right - left - (beside && buttonsW > 0 ? buttonsW + Px(8) : 0));
            Size text = TextRenderer.MeasureText(_banner.Text, Font, new Size(textW, 0), TextFlags);
            int top = Px(14);
            int rowH = Math.Max(Math.Max(text.Height, lineH), beside ? buttonH : 0);
            int textTop = top + (beside ? (rowH - Math.Max(text.Height, lineH)) / 2 : 0);
            plan.Text = new Rectangle(left, textTop, textW, Math.Max(text.Height, lineH));
            // The icon and the × centre on the first line of the words (stage 5 round 1, S5).
            int firstLine = textTop + lineH / 2;
            plan.Icon = new Rectangle(pad, firstLine - icon / 2, icon, icon);
            int bx = beside ? right - buttonsW + Px(8) : left;
            int by = beside ? top + (rowH - buttonH) / 2 : top + plan.Text.Height + Px(12);
            // Under the words, buttons that do not fit on one row go on to the next, 8 below.
            int rowRight = beside ? int.MaxValue : width - pad;
            for (int i = 0; i < _buttons.Count; i++)
            {
                Size s = _buttons[i].PreferredSize;
                if (bx > left && bx + s.Width > rowRight)
                {
                    bx = left;
                    by += buttonH + Px(8);
                }
                plan.Buttons[i] = new Rectangle(bx, by, s.Width, s.Height);
                bx += s.Width + Px(8);
            }
            if (_close != null)
                plan.Close = new Rectangle(width - Px(8) - closeSize, Math.Max(Px(5), firstLine - closeSize / 2), closeSize, closeSize);
            int height = beside ? top + rowH + Px(14) : by + buttonH + Px(14);
            plan.Height = Math.Max(height, Px(LeastHeight));
            if (_rtl)
            {
                plan.Icon = Mirror(plan.Icon, width);
                plan.Text = Mirror(plan.Text, width);
                plan.Close = Mirror(plan.Close, width);
                for (int i = 0; i < plan.Buttons.Length; i++) plan.Buttons[i] = Mirror(plan.Buttons[i], width);
            }
            return plan;
        }

        private static Rectangle Mirror(Rectangle r, int width) => r.IsEmpty ? r : new Rectangle(width - r.Right, r.Top, r.Width, r.Height);

        internal int HeightFor(int width) => Lay(width).Height;

        /// <summary>The box the words are drawn in, as the last layout placed it.</summary>
        internal Rectangle TextBox => _textBox;

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Width <= 0) return;
            Plan plan = Lay(Width);
            _textBox = plan.Text;
            _iconBox = plan.Icon;
            for (int i = 0; i < _buttons.Count; i++) _buttons[i].Bounds = plan.Buttons[i];
            if (_close != null) _close.Bounds = plan.Close;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            using (var pen = new Pen(_colours.Edge(_banner.Kind))) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (_icon == null) _icon = LucideIcons.Draw(IconName, _colours.Icon(_banner.Kind), _dpi);
            g.DrawImageUnscaled(_icon, _iconBox.Left + (_iconBox.Width - _icon.Width) / 2, _iconBox.Top + (_iconBox.Height - _icon.Height) / 2);
            TextRenderer.DrawText(g, _banner.Text, Font, _textBox, _colours.Text(_banner.Kind), TextFlags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _icon?.Dispose();
                _tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A banner's ×: a button Tab reaches after the banner's actions, pressed by Enter or Space (stage 5 round 1, M1). Fluent
    /// InfoBar's close: 38 square, its glyph 16, a subtle fill under the pointer and a stronger one pressed
    /// (SubtleFillColorSecondary and Tertiary, Common_themeresources_any.xaml@1e1fac1a), since Clay has no hover role over a
    /// tint; the window's 2 DIP focus ring (WindowRenderer).
    /// </summary>
    internal sealed class BannerClose : Control
    {
        private readonly WindowTheme _theme;
        private readonly PageColours _colours;
        private readonly BannerKind _kind;
        private readonly int _dpi;
        private Bitmap _glyph;
        private Color _glyphColour;
        private bool _hot;
        private bool _down;

        internal BannerClose(WindowTheme theme, PageColours colours, BannerKind kind, int dpi)
        {
            _theme = theme;
            _colours = colours;
            _kind = kind;
            _dpi = dpi;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.Selectable | ControlStyles.StandardClick | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            Name = "C1.close";
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = WindowWords.CloseBanner;
            BackColor = colours.Fill(kind);
        }

        /// <summary>Draws the × as under the pointer: for the gallery's picture of it, where no pointer moves.</summary>
        internal bool Hot
        {
            get { return _hot; }
            set { _hot = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hot = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _down = false; Hot = false; }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _down = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
            }
        }

        // UI Automation's Invoke and a screen reader's default action press it, as a button's do (round 2, R2-S4).
        protected override AccessibleObject CreateAccessibilityInstance() => new Pressable(this);

        private sealed class Pressable : ControlAccessibleObject
        {
            private readonly BannerClose _owner;

            internal Pressable(BannerClose owner) : base(owner)
            {
                _owner = owner;
            }

            public override string DefaultAction => WindowWords.Press;

            public override AccessibleRole Role => AccessibleRole.PushButton;

            public override void DoDefaultAction()
            {
                if (_owner.Enabled) _owner.OnClick(EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color fill = _colours.Fill(_kind);
            Color glyph = _colours.Text(_kind);
            if (_theme.IsContrast && (_hot || _down))
            {
                fill = SystemColors.Highlight;
                glyph = SystemColors.HighlightText;
            }
            else if (_hot || _down)
            {
                // Fluent's subtle fills: light #09000000 and #06000000, dark #0FFFFFFF and #0AFFFFFF.
                int alpha = _colours.IsDark ? (_down ? 0x0A : 0x0F) : (_down ? 0x06 : 0x09);
                fill = PackColours.Over(fill, Color.FromArgb(alpha, _colours.IsDark ? Color.White : Color.Black));
            }
            g.Clear(fill);
            if (_glyph == null || _glyphColour != glyph)
            {
                _glyph?.Dispose();
                _glyph = LucideIcons.Draw("x", glyph, _dpi);
                _glyphColour = glyph;
            }
            g.DrawImageUnscaled(_glyph, (Width - _glyph.Width) / 2, (Height - _glyph.Height) / 2);
            if (Focused)
            {
                int width = Math.Max(1, DpiScale.ToPixels(2, _dpi));
                using (var pen = new Pen(_theme.Focus, width) { Alignment = PenAlignment.Inset })
                    g.DrawRectangle(pen, 0, 0, Width, Height);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _glyph?.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A page with nothing to show yet (C1, #181 -7741051762): its words, then its choice as a drop-down button and its
    /// action (6e2's shape, #306 -7747888077), centred in the page as Supabase's presentational empty state
    /// (empty-states.mdx@86c813ec:6-58), the owner's answer «في المنتصف (مُوصى به)» (#903 -7863303737).
    /// </summary>
    internal sealed class EmptyState : Panel
    {
        private readonly int _dpi;
        private readonly System.Windows.Forms.Label _words;
        private readonly FlowLayoutPanel _row;
        private readonly List<ActionButton> _actions = new List<ActionButton>();
        private readonly List<KeyValuePair<ToolStripItem, ButtonSlot>> _items = new List<KeyValuePair<ToolStripItem, ButtonSlot>>();
        private readonly Button _choice;
        private readonly InactiveTips _tips;

        internal EmptyState(WindowTheme theme, PageColours colours, WindowPage page, Font font, int dpi)
        {
            _dpi = dpi;
            Key = KeyOf(page);
            BackColor = theme.Background;
            _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = theme.Background };
            _tips = new InactiveTips(_row);
            if (page.EmptyChoice != null)
            {
                // The menu takes the window's renderer and C's words (stage 5 round 1, S2): popover fill, border edge, the
                // pack's hover, no image margin.
                var menu = new ContextMenuStrip
                {
                    Renderer = new WindowRenderer(theme, () => _dpi, new MenuColours(theme, colours)),
                    ShowImageMargin = false,
                    Font = font,
                    ShowItemToolTips = true,
                };
                foreach (PageAction item in page.EmptyChoice.Items)
                {
                    ButtonSlot slot = ActionButton.SlotOf(item);
                    ToolStripItem entry = menu.Items.Add(item.Label, null, (s, e) => slot.Press());
                    entry.Name = item.Id;
                    _items.Add(new KeyValuePair<ToolStripItem, ButtonSlot>(entry, slot));
                }
                // Each item draws its place as the window's other places do: inactive with its reason (SlotLook, #262).
                menu.Opening += (s, e) =>
                {
                    foreach (var pair in _items) SlotLook.PutState(pair.Key, pair.Value, pair.Key.Text);
                };
                // «▾» is drawn, not named: the button's name is the choice's label, its role a drop-down, and Alt+Down or
                // F4 opens it as a combo box does (stage 5 round 1, S7).
                var choice = new Button
                {
                    Text = page.EmptyChoice.Label + "  ▾", FlatStyle = FlatStyle.System, AutoSize = true, Name = "C1.choice",
                    AccessibleName = page.EmptyChoice.Label, AccessibleRole = AccessibleRole.ButtonDropDown,
                };
                if (Bidi.IsRightToLeft(page.EmptyChoice.Label)) choice.RightToLeft = RightToLeft.Yes;
                Action open = () => menu.Show(choice, new Point(0, choice.Height));
                choice.Click += (s, e) => open();
                choice.KeyDown += (s, e) =>
                {
                    if ((e.Alt && e.KeyCode == Keys.Down) || e.KeyCode == Keys.F4) { e.Handled = true; open(); }
                };
                choice.Disposed += (s, e) => menu.Dispose();
                _choice = choice;
                _row.Controls.Add(choice);
            }
            if (page.EmptyAction != null)
            {
                var action = new ActionButton(page.EmptyAction) { Name = "C1.action" };
                _actions.Add(action);
                _row.Controls.Add(action);
            }
            if (page.EmptyText != null)
            {
                bool rtl = Bidi.IsRightToLeft(page.EmptyText);
                // Wrapped words centre each line (stage 5 round 1, O4).
                _words = new System.Windows.Forms.Label
                {
                    Text = page.EmptyText, AutoSize = true, ForeColor = theme.MutedForeground, BackColor = theme.Background,
                    TextAlign = ContentAlignment.TopCenter, RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No,
                };
                Controls.Add(_words);
            }
            Controls.Add(_row);
            // C's font, given to the empty state itself, not through C to the hosted body (round 2, R2-S6); last, since a
            // new font lays the state out.
            if (font != null) Font = font;
        }

        /// <summary>The page's empty shape this draws: its words, and its choice's and action's ids, words and glyphs.</summary>
        internal string Key { get; }

        internal static string KeyOf(WindowPage page)
        {
            Func<PageAction, string> one = a => a == null ? "-" : a.Id + "|" + a.Label + "|" + a.Glyph;
            string choice = page.EmptyChoice == null ? "-"
                : page.EmptyChoice.Id + "|" + page.EmptyChoice.Label + "[" + string.Join(";", page.EmptyChoice.Items.Select(one)) + "]";
            return (page.EmptyText ?? "-") + "\n" + choice + "\n" + one(page.EmptyAction);
        }

        /// <summary>
        /// Takes the page's actions of the same shape into the places and reads them again. The choice is pressable while
        /// any of its items can run (round 2, optional 2).
        /// </summary>
        internal void Refresh(WindowPage page)
        {
            if (page.EmptyAction != null && _actions.Count == 1) _actions[0].Take(page.EmptyAction);
            if (page.EmptyChoice != null)
                for (int i = 0; i < _items.Count && i < page.EmptyChoice.Items.Count; i++) _items[i].Value.Put(page.EmptyChoice.Items[i]);
            if (_choice != null) _choice.Enabled = _items.Any(pair => pair.Value.State == ButtonState.Active);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tips.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// The choice menu's fills: the popover, edged in the window's border, the pack's hover and press (Supabase DropdownMenu).
    /// </summary>
    internal sealed class MenuColours : ProfessionalColorTable
    {
        private readonly WindowTheme _t;
        private readonly PageColours _c;

        internal MenuColours(WindowTheme theme, PageColours colours)
        {
            _t = theme;
            _c = colours;
            UseSystemColors = false;
        }

        public override Color ToolStripDropDownBackground => _c.Popover;
        public override Color MenuBorder => _t.Border;
        public override Color MenuItemBorder => _t.Hover;
        public override Color MenuItemSelected => _t.Hover;
        public override Color MenuItemSelectedGradientBegin => _t.Hover;
        public override Color MenuItemSelectedGradientEnd => _t.Hover;
        public override Color MenuItemPressedGradientBegin => _t.Pressed;
        public override Color MenuItemPressedGradientMiddle => _t.Pressed;
        public override Color MenuItemPressedGradientEnd => _t.Pressed;
        // A checked item (G5's open tab, G6's place and Expand; W-S6 part 4, #900): the pack's hover and press, not Windows' blue.
        public override Color CheckBackground => _t.Hover;
        public override Color CheckSelectedBackground => _t.Pressed;
        public override Color CheckPressedBackground => _t.Pressed;
        public override Color ButtonSelectedBorder => _t.Hover;
        public override Color ImageMarginGradientBegin => _c.Popover;
        public override Color ImageMarginGradientMiddle => _c.Popover;
        public override Color ImageMarginGradientEnd => _c.Popover;
    }

    /// <summary>
    /// A page that reads its data (C1): Supabase's grey skeleton (Oxygen rule app-window-loading-skeleton, 0032; owner's
    /// «هيكل رمادي (Supabase)», #181 -7741202976): six bars 16 high (h-4) in muted, rounded 6 (rounded-md), 8 apart
    /// (space-y-2). Under banners it starts 16 below the last one, else at the page's padding (stage 5 round 1, O1). Its
    /// accessible name is the page's title (O3). It pulses as Supabase's <c>animate-pulse</c> (skeleton.tsx@86c813ec:4):
    /// Tailwind's opacity 1, 0.5 at the half, then 1, over 2 seconds, eased cubic-bezier(0.4, 0, 0.6, 1), drawn by a
    /// WinForms timer (the profile's motion rule); still, at full opacity, while Windows' «Animation effects» is off
    /// (#903 -7863016354, point 6).
    /// </summary>
    internal sealed class Skeleton : Control
    {
        private readonly int _dpi;
        private static readonly int[] Widths = { 100, 92, 96, 70, 88, 60 };
        private readonly PageColours _colours;
        private readonly Timer _timer;
        private readonly System.Diagnostics.Stopwatch _clock = new System.Diagnostics.Stopwatch();
        private int _top;

        // Tailwind's pulse: 2 seconds a round. A frame each 50 ms, 20 a second, is the session's own value: the change
        // between two frames stays under 2 % of the bars' opacity.
        private const int RoundMs = 2000;
        private const int FrameMs = 50;

        internal Skeleton(PageColours colours, int dpi, string title, bool animate)
        {
            _dpi = dpi;
            _colours = colours;
            _top = PageArea.Gap;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            // Nothing in it takes the focus: Tab passes it (#938 gate, MUST-1).
            TabStop = false;
            AccessibleRole = AccessibleRole.ProgressBar;
            AccessibleName = title;
            Title = title;
            if (!animate) return;
            _timer = new Timer { Interval = FrameMs };
            _timer.Tick += (s, e) => Invalidate();
            _clock.Start();
            _timer.Start();
        }

        internal string Title { get; }

        /// <summary>Whether the bars pulse: Windows' «Animation effects» was on when the skeleton was made.</summary>
        internal bool Pulses => _timer != null;

        /// <summary>Where the first bar starts, in logical pixels: 16 under banners, else the page's padding.</summary>
        internal int BarsTop => _top;

        internal void SetTop(bool underBanners)
        {
            _top = underBanners ? 16 : PageArea.Gap;
            Invalidate();
        }

        /// <summary>The bars' opacity at <paramref name="ms"/> into the pulse: 1, 0.5 at the half, then 1 again.</summary>
        internal static double Opacity(long ms)
        {
            double t = (ms % RoundMs) / (double)RoundMs;
            // Each half eases on its own, as a CSS keyframe's timing function does between two keyframes.
            double half = t < 0.5 ? t * 2 : (t - 0.5) * 2;
            double eased = Ease(half);
            return t < 0.5 ? 1 - 0.5 * eased : 0.5 + 0.5 * eased;
        }

        // cubic-bezier(0.4, 0, 0.6, 1): the curve's y where its x is x, found by bisection on x(u).
        private static double Ease(double x)
        {
            double lo = 0, hi = 1, u = x;
            for (int i = 0; i < 24; i++)
            {
                u = (lo + hi) / 2;
                if (Bezier(u, 0.4, 0.6) < x) lo = u; else hi = u;
            }
            return Bezier(u, 0, 1);
        }

        private static double Bezier(double u, double p1, double p2)
        {
            double v = 1 - u;
            return 3 * v * v * u * p1 + 3 * v * u * u * p2 + u * u * u;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Color back = Parent?.BackColor ?? BackColor;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = DpiScale.ToPixels(PageArea.Gap, _dpi), top = DpiScale.ToPixels(_top, _dpi), h = DpiScale.ToPixels(16, _dpi);
            int step = h + DpiScale.ToPixels(8, _dpi), r = DpiScale.ToPixels(6, _dpi), full = Width - 2 * pad;
            Color bars = _colours.Skeleton;
            if (Pulses)
            {
                int alpha = (int)Math.Round(255 * Opacity(_clock.ElapsedMilliseconds));
                bars = PackColours.Over(back, Color.FromArgb(alpha, bars));
            }
            using (var brush = new SolidBrush(bars))
            {
                for (int i = 0; i < Widths.Length; i++)
                {
                    var bar = new Rectangle(pad, top + i * step, full * Widths[i] / 100, h);
                    using (GraphicsPath path = Rounded(bar, r)) g.FillPath(brush, path);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer?.Dispose();
            base.Dispose(disposing);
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

    /// <summary>
    /// The direction of the product's words by their first strong letter (Unicode's rule P2, UAX #9): Hebrew, Arabic, Syriac,
    /// Thaana, N'Ko and their presentation forms read right to left; any other letter, left to right (stage 5 round 1, S6).
    /// </summary>
    internal static class Bidi
    {
        internal static bool IsRightToLeft(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (char c in text)
            {
                if ((c >= 0x0590 && c <= 0x08FF) || (c >= 0xFB1D && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFF)) return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }
    }
}
