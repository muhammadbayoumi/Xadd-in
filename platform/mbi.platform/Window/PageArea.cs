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
            Color popover, Color popoverEdge, bool dark)
        {
            Card = card; Foreground = foreground; Skeleton = skeleton; Info = info; InfoEdge = infoEdge;
            WarningFill = warningFill; WarningText = warningText; WarningEdge = warningEdge;
            StopFill = stopFill; StopText = stopText; StopEdge = stopEdge;
            Popover = popover; PopoverEdge = popoverEdge; IsDark = dark;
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
                // The choice's menu: Supabase's DropdownMenu content, bg-overlay with border-overlay; the pack's popover.
                PackColours.Over(bg, t.Popover),
                PackColours.Over(bg, t.Border),
                PackColours.IsDark(pack));
        }

        /// <summary>Windows' own colours, for a contrast theme.</summary>
        public static PageColours Contrast() => new PageColours(
            SystemColors.Window, SystemColors.WindowText, SystemColors.GrayText, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, SystemColors.WindowText,
            SystemColors.Window, SystemColors.WindowText, false);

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
        /// <summary>The choice's menu edge: border.</summary>
        public Color PopoverEdge { get; }
        /// <summary>Whether the pack is dark: the ×'s subtle fills are white, else black (Fluent).</summary>
        public bool IsDark { get; }
    }

    /// <summary>
    /// C, the open page (W-S6 part 3, #903): its body, its empty state or its skeleton (#181 -7741051762, section C). The
    /// page's banners, above them, are the next part's. Each show keeps what has not changed: the empty state the product
    /// shows again keeps its control and its focus, and only the buttons' states are read again from their slots (stage 5
    /// round 1, M2). UI thread only.
    /// </summary>
    internal sealed class PageArea : Panel
    {
        private WindowTheme _theme;
        private PageColours _colours;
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
            Controls.Add(_content);
        }

        internal int Dpi => _dpi;

        /// <summary>The open page's body, its empty state or its skeleton.</summary>
        internal Control Content => _content;

        /// <summary>Windows' calls the view makes, for whether the skeleton pulses; null in a test.</summary>
        internal IWindowFrameApi Api { get; }

        /// <summary>Shows <paramref name="page"/>: its body, empty state or skeleton.</summary>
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

        // Where the focus is in C, by a name that outlives a remake: the empty state's control's name. Null where the focus
        // is not in C's own parts.
        private string[] FocusPlace()
        {
            if (!ContainsFocus) return null;
            Control focused = null;
            foreach (Control c in Descendants(this))
                if (c.Focused) focused = c;
            if (focused == null) return null;
            for (Control c = focused.Parent; c != null && c != this; c = c.Parent)
            {
                if (c is EmptyState) return new[] { focused.Name };
            }
            return null;
        }

        private void FocusAgain(string[] place)
        {
            foreach (Control c in Descendants(this))
            {
                if (c.Name != place[0] || !Ancestors(c).Any(a => a is EmptyState)) continue;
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
        // typeface; the empty state and its buttons take it from here.
        /// <summary>Draws C at the window's DPI, which the view gives, as it gives the other parts theirs.</summary>
        internal void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Font old = _font;
            _font = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, _dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            // C's own parts take the font; the hosted body keeps its own (C1.7, round 2 R2-S6).
            Show(_page, _body, true);
            old?.Dispose();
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
            Show(_page, _body, true);
        }

        // The page's padding: Supabase PageContainer's px-6 (layout.mdx@86c813ec), 24.
        internal const int Gap = 24;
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

    /// <summary>The choice menu's fills: the popover with its edge, the pack's hover and press (Supabase DropdownMenu).</summary>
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
        public override Color MenuBorder => _c.PopoverEdge;
        public override Color MenuItemBorder => _t.Hover;
        public override Color MenuItemSelected => _t.Hover;
        public override Color MenuItemSelectedGradientBegin => _t.Hover;
        public override Color MenuItemSelectedGradientEnd => _t.Hover;
        public override Color MenuItemPressedGradientBegin => _t.Pressed;
        public override Color MenuItemPressedGradientMiddle => _t.Pressed;
        public override Color MenuItemPressedGradientEnd => _t.Pressed;
        public override Color ImageMarginGradientBegin => _c.Popover;
        public override Color ImageMarginGradientMiddle => _c.Popover;
        public override Color ImageMarginGradientEnd => _c.Popover;
        public override Color SeparatorDark => _c.PopoverEdge;
        public override Color SeparatorLight => _c.PopoverEdge;
    }

    /// <summary>
    /// A page that reads its data (C1): Supabase's grey skeleton (Oxygen rule app-window-loading-skeleton, 0032; owner's
    /// «هيكل رمادي (Supabase)», #181 -7741202976): six bars 16 high (h-4) in muted, rounded 6 (rounded-md), 8 apart
    /// (space-y-2), from the page's padding (stage 5 round 1, O1). Its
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
        private readonly int _top;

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
