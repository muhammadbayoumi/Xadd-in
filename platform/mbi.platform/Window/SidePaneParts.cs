using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// D, the side pane (W-S6 part 4, #900; #181's map, rows D1 to D3), top to bottom: D1, the pane's tabs with Open a tab
    /// (+, G5) and Move (⤢, G6), in the pane above D2 on either side of the page (the owner's «الخيار 1 (موصى به)», #900);
    /// D2, the open tab's toolbar, with its title, the ⌄ that opens the tab's menu and its main button; and D3, the tab's
    /// body, which the product makes (IShellContent.CreateTabBody). A tab with no body leaves D3 empty. D1 and D2 are native
    /// <see cref="ToolStrip"/>s drawn through <see cref="WindowRenderer"/>.
    /// </summary>
    internal sealed class SidePaneView : Panel
    {
        // D1's and D2's height: the top row's 44 less its line, the session's own until Claude's pane header is measured
        // (#900 stage 6, open point 4).
        private const int StripHeight = 44;
        private const int ItemSize = 28;
        private const int ItemGap = 4;

        private readonly ToolStrip _tabs;
        private readonly List<TabButton> _tabButtons = new List<TabButton>();
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly ToolStrip _header;
        private readonly ToolStripLabel _title;
        private readonly ToolStripButton _menu;
        private readonly ToolStripButton _main;
        private readonly Panel _body;
        private readonly List<Image> _images = new List<Image>();
        private Font _bold;
        // A tab's count sign, B1b's (PageTree.SignTextSize), made at each DPI. Each is kept until the pane goes: a font freed
        // at a DPI change could still be drawn by a paint already queued, as PageTree keeps its own.
        private Font _sign;
        // What a tab's press opens: the last ShowTabs', which the buttons it keeps call too.
        private Action<string> _pick;
        private readonly List<Font> _signFonts = new List<Font>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private ButtonSlot _menuSlot;
        private ButtonSlot _mainSlot;

        public SidePaneView(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            AccessibleName = "Side pane";
            _tabs = new ToolStrip
            {
                Name = "D1",
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                // A pane narrower than its tabs keeps the open tab, + and Move, and puts the other tabs under the strip's
                // overflow button, as a native strip does (#900 stage 4).
                CanOverflow = true,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                TabStop = true,
                AccessibleName = "Side pane tabs",
                ShowItemToolTips = true,
            };
            _header = new ToolStrip
            {
                Name = "D2",
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                TabStop = true,
                AccessibleName = "Tab toolbar",
                ShowItemToolTips = true,
            };
            _title = new ToolStripLabel { Name = WindowButtons.TabTitleName };
            _menu = new ToolStripButton
            {
                Name = WindowButtons.TabMenuId, DisplayStyle = ToolStripItemDisplayStyle.Image, AutoSize = false,
                AutoToolTip = false, ImageScaling = ToolStripItemImageScaling.None,
            };
            // The tab's main button: a plain toolbar text button until the window has a primary role (stage 6, point 1).
            _main = new ToolStripButton { Name = WindowButtons.TabMainName, DisplayStyle = ToolStripItemDisplayStyle.Text, Alignment = ToolStripItemAlignment.Right, AutoToolTip = false };
            _main.Click += (s, e) =>
            {
                _mainSlot?.Press();
                DrawMain();
            };
            _header.Items.AddRange(new ToolStripItem[] { _title, _menu, _main });
            _body = new Panel { Name = "D3", Dock = DockStyle.Fill, AccessibleName = "Tab body" };
            // Fill first, then the edges: WinForms docks the last added first, so D1 lies above D2.
            Controls.Add(_body);
            Controls.Add(_header);
            Controls.Add(_tabs);
            ApplyTheme(theme);
        }

        /// <summary>D1: the pane's tabs, Open a tab and Move.</summary>
        public ToolStrip Tabs => _tabs;

        /// <summary>The font the tabs' counts are drawn in, for a test.</summary>
        internal Font SignFont => _sign;

        /// <summary>D2: the open tab's toolbar.</summary>
        public ToolStrip Header => _header;

        /// <summary>D3, which holds the open tab's body.</summary>
        public Panel Body => _body;

        /// <summary>Puts D1.3's <paramref name="openTab"/> and D1.4's <paramref name="move"/> at D1's end; neither overflows.</summary>
        public void PutButtons(ButtonSlot openTab, ButtonSlot move)
        {
            foreach (ButtonSlot slot in new[] { openTab, move })
            {
                if (slot == null) throw new ArgumentNullException(slot == openTab ? nameof(openTab) : nameof(move));
                ToolStripButton button = SlotLook.Button(slot);
                button.Alignment = ToolStripItemAlignment.Right;
                button.Overflow = ToolStripItemOverflow.Never;
                _slots[button] = slot;
                _tabs.Items.Add(button);
            }
            Draw();
        }

        /// <summary>
        /// D1's tabs: one for each active tab, its title then its count (<see cref="SideTab.Count"/>) as B1b's sign, the open
        /// one raised (checked) and never under the overflow. A tab whose use is not decided is not drawn here: it waits in
        /// G5 (RebarX's Drawing).
        /// </summary>
        public void ShowTabs(IReadOnlyList<SideTab> tabs, string open, Action<string> pick)
        {
            _pick = pick;
            List<SideTab> active = (tabs ?? new SideTab[0]).Where(t => t.IsActive).ToList();
            // The same tabs as drawn: each keeps its button and takes its count in place, so a count that changes while the
            // window is open does not take a keyboard user's place on the strip (#1438 round 2).
            if (active.Count > 0 && active.Select(t => t.Id).SequenceEqual(_tabButtons.Select(b => b.Name), StringComparer.Ordinal))
            {
                for (int i = 0; i < active.Count; i++)
                {
                    TabButton kept = _tabButtons[i];
                    kept.Recount(active[i].Title, active[i].Count, active[i].CountWords);
                    kept.Checked = active[i].Id == open;
                    kept.Overflow = active[i].Id == open ? ToolStripItemOverflow.Never : ToolStripItemOverflow.AsNeeded;
                }
                Draw();
                return;
            }
            foreach (ToolStripButton old in _tabButtons)
            {
                _tabs.Items.Remove(old);
                old.Dispose();
            }
            _tabButtons.Clear();
            int at = 0;
            foreach (SideTab tab in tabs ?? new SideTab[0])
            {
                if (!tab.IsActive) continue;
                string id = tab.Id;
                var button = new TabButton(tab.Title, tab.Count, tab.CountWords, () => _theme, () => _dpi, () => _sign)
                {
                    Name = id,
                    DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Checked = id == open,
                    Overflow = id == open ? ToolStripItemOverflow.Never : ToolStripItemOverflow.AsNeeded,
                    AccessibleRole = AccessibleRole.PageTab,
                    AutoToolTip = false,
                };
                // MOCK: Q2 D draws its two lines itself.
                if (MockLook.CountWords && tab.Count != null) button.DisplayStyle = ToolStripItemDisplayStyle.None;
                button.Click += (s, e) => _pick?.Invoke(id);
                _tabButtons.Add(button);
                _tabs.Items.Insert(at++, button);
            }
            Draw();
        }

        /// <summary>Shows a tab: its title, the ⌄ in <paramref name="menu"/>'s state, its main button, and its body.</summary>
        public void Show(SideTab tab, ButtonSlot menu, Control body)
        {
            _menuSlot = menu;
            _title.Text = tab?.Title ?? "";
            PageAction main = tab?.MainButton;
            _mainSlot = main == null ? null : ActionButton.SlotOf(main);
            _main.Visible = main != null;
            _main.Text = main?.Label ?? "";
            // The same body stays where it is, as C keeps its page's (PageArea): a redraw must not take the focus from it.
            for (int i = _body.Controls.Count - 1; i >= 0; i--)
                if (!ReferenceEquals(_body.Controls[i], body)) _body.Controls.RemoveAt(i);
            if (body != null && body.Parent != _body)
            {
                body.Dock = DockStyle.Fill;
                _body.Controls.Add(body);
            }
            Draw();
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _body.BackColor = theme.Background;
            foreach (ToolStrip strip in new[] { _tabs, _header })
            {
                strip.BackColor = theme.Background;
                strip.ForeColor = theme.Foreground;
                strip.Renderer = new WindowRenderer(theme, () => _dpi);
            }
            // D1's overflow list is a menu like G5 and G6: C's menu look (#940).
            _tabs.OverflowButton.DropDown.Renderer = new WindowRenderer(theme, () => _dpi, new MenuColours(theme, theme.Page));
            Draw();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Draw();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image i in _images) i.Dispose();
                _images.Clear();
                _bold?.Dispose();
                foreach (Font f in _signFonts) f.Dispose();
                _signFonts.Clear();
            }
            base.Dispose(disposing);
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private void Draw()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            // MOCK: Q2 D's tab has two lines, as Supabase's linter tab (px-6 py-3, flex-col, LintPageTabs.tsx@86c813ec:76-77).
            int strip = Px(StripHeight) + (MockLook.CountWords ? Px(20) : 0);
            int size = Px(ItemSize) + (MockLook.CountWords ? Px(20) : 0);
            int margin = Math.Max(0, (strip - size) / 2);
            _tabs.Height = strip;
            _tabs.Padding = new Padding(Px(8), 0, Px(4), 0);
            // The count in Segoe UI Semibold, the profile's weight for emphasis (D9, GDI naming the weight as its own family, as
            // AlertCard's title does), not Bold (#1599's shell read, -7976526504, part 1).
            var sign = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface + " Semibold", Px(PageTree.SignTextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            if (sign.Equals(_sign)) sign.Dispose();
            else
            {
                _sign = sign;
                _signFonts.Add(sign);
            }
            foreach (TabButton tab in _tabButtons)
            {
                tab.AutoSize = true;
                // The sign sits in the tab's end padding, B1b's width (PageTree.SignWidth) after the title, or the count's own
                // where it is wider: four digits are about 26 px at 12 (#1438 round 2).
                tab.SignBox = tab.Sign == null ? 0
                    : Math.Max(Px(PageTree.SignWidth), TextRenderer.MeasureText(tab.Sign, _sign, Size.Empty, TextFormatFlags.NoPadding).Width);
                tab.Padding = new Padding(Px(6), 0, Px(6) + tab.SignBox, 0);
                tab.Margin = new Padding(0, margin, Px(ItemGap), margin);
                tab.Font = Font;
            }
            foreach (KeyValuePair<ToolStripItem, ButtonSlot> pair in _slots)
            {
                pair.Key.Size = new Size(size, size);
                pair.Key.Margin = new Padding(0, margin, Px(ItemGap), margin);
                _images.Add(SlotLook.Put(pair.Key, pair.Value, WindowWords.Of(pair.Value.Id), _theme, _dpi));
            }
            // The overflow chevron keeps the strip's gap from the tab before it (#900 stage 5, could 9).
            _tabs.OverflowButton.Margin = new Padding(Px(ItemGap), margin, Px(ItemGap), margin);
            _tabs.OverflowButton.AccessibleName = "More tabs";

            _header.Height = strip;
            _header.Padding = new Padding(Px(12), 0, Px(8), 0);
            _bold = BoldFont.Swap(_bold, Font, f => _title.Font = f);
            _title.ForeColor = _theme.Foreground;
            _menu.Size = new Size(size, size);
            if (_menuSlot != null) _images.Add(SlotLook.Put(_menu, _menuSlot, WindowWords.Of(_menuSlot.Id), _theme, _dpi));
            DrawMain();
            foreach (Image old in previous) old.Dispose();
            _tabs.Invalidate();
            _header.Invalidate();
        }

        // The main button draws its place's state: inactive, with its reason, while its action cannot run.
        private void DrawMain()
        {
            if (_mainSlot != null) SlotLook.PutState(_main, _mainSlot, _main.Text);
        }
    }

    /// <summary>
    /// A tab in D1 (#1438): its title as a native strip button draws it, then its count where it has one, as B1b draws a
    /// page's (PageTree's sign): semibold 12, centred in a box <see cref="PageTree.SignWidth"/> wide that the tab's end
    /// padding holds, in the title's colour. The tab's accessible name says the count after its title: in its words where
    /// the tab gives them (<see cref="SideTab.CountWords"/>), else its number.
    /// </summary>
    internal sealed class TabButton : ToolStripButton
    {
        private readonly Func<WindowTheme> _theme;
        private readonly Func<int> _dpi;
        private readonly Func<Font> _font;

        internal TabButton(string title, int? count, string countWords, Func<WindowTheme> theme, Func<int> dpi, Func<Font> font) : base(title)
        {
            _theme = theme;
            _dpi = dpi;
            _font = font;
            Recount(title, count, countWords);
        }

        /// <summary>
        /// Shows the tab's title and count, and says them in its accessible name, on this button: a redraw that changes only a
        /// count keeps the button, and with it a keyboard user's place (#1438 round 2).
        /// </summary>
        internal void Recount(string title, int? count, string countWords)
        {
            // MOCK: Q2 D draws its two lines itself, on a button kept across counts too.
            if (MockLook.CountWords) DisplayStyle = count != null ? ToolStripItemDisplayStyle.None : ToolStripItemDisplayStyle.Text;
            Text = title;
            // Grouped in one culture, as the rows' numbers are (Counts, #1438 round 4); the name says the count's words, which
            // may stand without a count, as "checks failed" does (round 3).
            Sign = count == null || MockLook.NoCount ? null : Counts.Number(count.Value);
            // MOCK: Q2 A, no count on the tab (round 9): the name alone, said alone.
            if (MockLook.NoCount) countWords = null;
            AccessibleName = !string.IsNullOrEmpty(countWords) ? title + ", " + countWords : Sign == null ? title : title + ", " + Sign;
            // A strip button centres its words across its padding too: the title keeps to the start, so the sign's box,
            // in the end padding, follows it, as B1b's words end where its sign's box starts.
            TextAlign = Sign != null ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleCenter;
            Invalidate();
        }

        // MOCK: Q2 D, two lines: the name, then the count's words in text-xs foreground-muted (LintPageTabs.tsx@86c813ec:42-49), in
        // Segoe UI's regular weight: the count's font is Segoe UI Semibold, a family of its own in GDI (round 9).
        public override Size GetPreferredSize(Size constrainingSize)
        {
            Size size = base.GetPreferredSize(constrainingSize);
            Font font = _font();
            if (Sign == null || !MockLook.CountWords || font == null) return size;
            int dpi = _dpi();
            using (var small = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, DpiScale.ToPixels(12, dpi), FontStyle.Regular, GraphicsUnit.Pixel))
            {
                Size name = TextRenderer.MeasureText(Text, Font), words = TextRenderer.MeasureText(MockLook.TabWords ?? string.Empty, small);
                return new Size(Math.Max(name.Width, words.Width) + DpiScale.ToPixels(16, dpi), name.Height + words.Height + DpiScale.ToPixels(8, dpi));
            }
        }

        /// <summary>The count's words, or null where the tab has none.</summary>
        internal string Sign { get; private set; }

        /// <summary>The width of the box the count is centred in, in pixels, set as the strip lays its tabs out.</summary>
        internal int SignBox { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Font font = _font();
            if (Sign == null || font == null) return;
            int dpi = _dpi();
            if (MockLook.CountWords)
            {
                WindowTheme look = _theme();
                using (var small = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, DpiScale.ToPixels(12, dpi), FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    int pad = DpiScale.ToPixels(8, dpi), top = DpiScale.ToPixels(4, dpi);
                    TextRenderer.DrawText(e.Graphics, Text, Font, new Point(pad, top), Selected || Pressed || Checked ? look.HoverForeground : look.Foreground, TextFormatFlags.NoPrefix);
                    // Supabase's count line: foreground-muted, foreground-lighter on the open tab (LintPageTabs.tsx@86c813ec:43),
                    // both tertiary-foreground (compat.css:16-18): InactiveForeground; HighlightText over Highlight in contrast.
                    Color wordsInk = look.IsContrast && (Selected || Pressed || Checked) ? look.HoverForeground : look.InactiveForeground;
                    if (MockLook.TabWords != null)
                        TextRenderer.DrawText(e.Graphics, MockLook.TabWords, small, new Point(pad, top + Font.Height), wordsInk, TextFormatFlags.NoPrefix);
                }
                return;
            }
            if (MockLook.Pill)
            {
                // MOCK: Q2 C, Fluent's filled InfoBadge with its value, Critical (round 9): 16 high (InfoBadgeMaxHeight), the
                // value in 11 px (InfoBadgeValueFontSize), 4 either side with 2 under (ValueInfoBadgeTextMargin 4,0,4,2), rounded
                // to half its height and at least as wide as high (InfoBadge.cpp:32-34, 90); SystemFillColorCritical under
                // TextOnAccentFillColorPrimary (Common_themeresources_any.xaml@1e1fac1a). 4 after the title, as v26's pill. In a
                // contrast theme the Critical fill is WindowText (SystemFillColorCriticalBrush, :511), and the value takes the
                // window's colour, the other half of the pair the theme sets.
                WindowTheme look = _theme();
                Color fill = look.IsContrast ? look.Foreground : look.IsDark ? Color.FromArgb(0xFF, 0x99, 0xA4) : Color.FromArgb(0xC4, 0x2B, 0x1C);
                Color words = look.IsContrast ? look.Background : look.IsDark ? Color.Black : Color.White;
                using (var small = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, DpiScale.ToPixels(11, dpi), FontStyle.Regular, GraphicsUnit.Pixel))
                {
                    Size value = TextRenderer.MeasureText(Sign, small, Size.Empty, TextFormatFlags.NoPadding);
                    int ph = DpiScale.ToPixels(16, dpi);
                    int pw = Math.Max(ph, value.Width + DpiScale.ToPixels(8, dpi));
                    var badge = new Rectangle(Width - DpiScale.ToPixels(6, dpi) - DpiScale.ToPixels(PageTree.SignWidth, dpi) + DpiScale.ToPixels(4, dpi), (Height - ph) / 2, pw, ph);
                    e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using (var brush = new SolidBrush(fill))
                    using (System.Drawing.Drawing2D.GraphicsPath path = SkeletonBlock.Rounded(badge, ph / 2)) e.Graphics.FillPath(brush, path);
                    var text = new Rectangle(badge.X, badge.Y, badge.Width, badge.Height - DpiScale.ToPixels(2, dpi));
                    TextRenderer.DrawText(e.Graphics, Sign, small, text, words,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                }
                return;
            }
            int end = DpiScale.ToPixels(6, dpi);
            int wide = Math.Max(SignBox, DpiScale.ToPixels(PageTree.SignWidth, dpi));
            var box = new Rectangle(Width - end - wide, 0, wide, Height);
            WindowTheme theme = _theme();
            // The hover foreground over a hovered, pressed or checked fill: the open tab is filled with the pressed colour
            // (WindowRenderer's ButtonChecked*), which is Highlight in a contrast theme, where only HighlightText reads on it
            // (#1438 round 2). The strip draws a checked tab's title in the foreground still: #1564.
            Color ink = Selected || Pressed || Checked ? theme.HoverForeground : theme.Foreground;
            TextRenderer.DrawText(e.Graphics, Sign, font, box, ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>The bold font a part draws its heading with (D2's title, D5's heading).</summary>
    internal static class BoldFont
    {
        /// <summary>
        /// Puts a bold copy of <paramref name="from"/> on the heading through <paramref name="put"/>, disposes the copy it
        /// held, and returns the one it holds now. A copy equal to the held one is dropped instead: WinForms'
        /// <c>Control.Font</c> keeps its font when it is given an equal one, so disposing the held copy then would leave
        /// the heading painting with a disposed font ("Parameter is not valid", #900).
        /// </summary>
        internal static Font Swap(Font held, Font from, Action<Font> put)
        {
            var bold = new Font(from, FontStyle.Bold);
            if (bold.Equals(held))
            {
                bold.Dispose();
                return held;
            }
            put(bold);
            held?.Dispose();
            return bold;
        }
    }

    /// <summary>
    /// D5, the Activity panel (#181's map, rows D5): each run the window holds, newest first, with its words, its
    /// progress while it runs (a native <see cref="ProgressBar"/>, continuous where the work reports, marquee where it has
    /// not yet; the owner kept it native, #900 stage 6), Cancel while it runs (D5.2), and Open what it made once it is done
    /// (D5.3). The words are the session's own until #296 gives Claude's.
    /// </summary>
    internal sealed class ActivityView : Panel
    {
        private const int HeaderHeight = 44;
        private const int RowHeight = 64;

        private readonly Label _heading;
        private readonly Panel _rows;
        private readonly ToolTip _tips = new ToolTip();
        private readonly List<Image> _images = new List<Image>();
        private Font _bold;
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private int _drawnWidth = -1;
        private IReadOnlyList<ActivityRun> _runs = new ActivityRun[0];

        public ActivityView(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            AccessibleName = "Activity";
            _heading = new Label { Name = "D5.heading", Text = "Activity", Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false };
            _rows = new Panel { Name = "D5.rows", Dock = DockStyle.Fill, AutoScroll = true };
            // The rows are laid out at the panel's width: drawn while D5 is closed they would be 0 wide, so a new width draws
            // them again (#900 stage 4: the Activity state showed its heading and no run).
            _rows.SizeChanged += (s, e) => { if (_rows.ClientSize.Width != _drawnWidth) Draw(); };
            Controls.Add(_rows);
            Controls.Add(_heading);
            ApplyTheme(theme);
        }

        /// <summary>Draws the runs again, newest first.</summary>
        public void Show(IReadOnlyList<ActivityRun> runs)
        {
            _runs = runs ?? new ActivityRun[0];
            Draw();
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _rows.BackColor = theme.Background;
            _heading.ForeColor = theme.Foreground;
            _heading.BackColor = theme.Background;
            Draw();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Draw();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image i in _images) i.Dispose();
                _images.Clear();
                _tips.Dispose();
                _bold?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private void Draw()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            _heading.Height = Px(HeaderHeight);
            _heading.Padding = new Padding(Px(12), 0, 0, 0);
            _bold = BoldFont.Swap(_bold, Font, f => _heading.Font = f);
            _drawnWidth = _rows.ClientSize.Width;
            _tips.RemoveAll();
            var old = new List<Control>();
            foreach (Control row in _rows.Controls) old.Add(row);
            _rows.Controls.Clear();
            foreach (Control row in old) row.Dispose();
            int y = 0;
            for (int i = _runs.Count - 1; i >= 0; i--)
            {
                ActivityRun run = _runs[i];
                var row = new Panel { Bounds = new Rectangle(0, y, _rows.ClientSize.Width, Px(RowHeight)), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, BackColor = _theme.Background, AccessibleName = run.Label };
                row.Controls.Add(new Label { Text = run.Label, AutoSize = false, Bounds = new Rectangle(Px(12), Px(8), row.Width - Px(12 + 40), Px(20)), ForeColor = _theme.Foreground, BackColor = _theme.Background });
                var state = new Label { Text = Words(run), AutoSize = false, Bounds = new Rectangle(Px(12), Px(30), row.Width - Px(12 + 40), Px(18)), ForeColor = _theme.MutedForeground, BackColor = _theme.Background };
                row.Controls.Add(state);
                if (run.Outcome == RunOutcome.Running)
                {
                    double? progress = run.Run?.Progress;
                    var bar = new ProgressBar
                    {
                        Bounds = new Rectangle(Px(12), Px(52), row.Width - Px(12 + 48), Px(6)),
                        Style = progress.HasValue ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee,
                        Value = progress.HasValue ? Percent(progress.Value) : 0,
                        AccessibleName = run.Label,
                    };
                    row.Controls.Add(bar);
                    ButtonRun work = run.Run;
                    row.Controls.Add(Icon("x", "Cancel", row.Width - Px(40), () => work?.Cancel()));
                }
                else if (run.Outcome == RunOutcome.Done && run.Made != null)
                {
                    ButtonSlot made = ActionButton.SlotOf(run.Made);
                    row.Controls.Add(Icon("external-link", run.Made.Label, row.Width - Px(40), () => made.Press()));
                }
                _rows.Controls.Add(row);
                y += row.Height;
            }
            foreach (Image image in previous) image.Dispose();
        }

        private static int Percent(double progress) => Math.Max(0, Math.Min(100, (int)Math.Round(progress * 100)));

        // A run's words: running, with its share where the work reports one (#900 stage 5, should 7), or how it ended, with
        // the failure's message after "Failed: ".
        internal static string Words(ActivityRun run)
        {
            switch (run.Outcome)
            {
                case RunOutcome.Done: return "Done";
                case RunOutcome.Cancelled: return "Cancelled";
                case RunOutcome.Failed: return "Failed: " + run.Failure;
                default:
                    double? progress = run.Run?.Progress;
                    return progress.HasValue ? "Running · " + Percent(progress.Value) + " %" : "Running";
            }
        }

        private Control Icon(string glyph, string words, int x, Action press)
        {
            Bitmap image = LucideIcons.Draw(glyph, _theme.IconForeground, _dpi);
            _images.Add(image);
            var button = new Button
            {
                Image = image,
                FlatStyle = FlatStyle.Flat,
                Bounds = new Rectangle(x, Px(18), Px(28), Px(28)),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AccessibleName = words,
                BackColor = _theme.Background,
                TabStop = true,
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = _theme.Hover;
            button.FlatAppearance.MouseDownBackColor = _theme.Pressed;
            button.Click += (s, e) => press();
            _tips.SetToolTip(button, words);
            return button;
        }
    }

    /// <summary>
    /// The menus D1 opens (#181's map, rows G5 and G6): G5, the kinds of tab, the product's first and then the window's
    /// own, which wait (the coordinator's ruling, #306 -7862747270); and G6, «Move to», as the owner's screenshot shows it
    /// (#306 -7749688133): the places, the current one marked by a radio bullet, Expand with Ctrl+Shift+\ checked while
    /// expanded, and Move to new window. Each item draws its place's state and reason, in C's menu look (#940).
    /// </summary>
    internal static class PaneMenus
    {
        public static ContextMenuStrip TabKinds(IReadOnlyList<SideTab> tabs, string openTab, ButtonPart g5, Action<string> open, WindowTheme theme, int dpi, List<Image> images)
        {
            ContextMenuStrip menu = New("Open a tab", theme, dpi);
            foreach (SideTab tab in tabs)
            {
                string id = tab.Id;
                // The product's tabs open from here; the open one is checked, as D1 raises it (#900 stage 5, should 2).
                var item = new ToolStripMenuItem(tab.Title) { Name = id, Enabled = tab.IsActive, Checked = id == openTab };
                if (!tab.IsActive) { item.ToolTipText = WindowWords.NotDecided; item.AccessibleDescription = WindowWords.NotDecided; }
                item.Click += (s, e) => open(id);
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            foreach (ButtonSlot slot in g5.Places)
                if (LucideIcons.Has(slot.Glyph)) menu.Items.Add(Slot(slot, false, theme, dpi, images));
            return menu;
        }

        public static ContextMenuStrip MoveTo(ButtonPart g6, bool paneLeft, bool expanded, WindowTheme theme, int dpi, List<Image> images)
        {
            ContextMenuStrip menu = New("Move to", theme, dpi);
            menu.Items.Add(new ToolStripLabel("Move to") { Name = WindowButtons.MoveToHeadingName, ForeColor = theme.MutedForeground });
            foreach (ButtonSlot slot in g6.Places)
            {
                bool open = slot.Id == WindowButtons.ExpandId && expanded;
                ToolStripMenuItem item = Slot(slot, open, theme, dpi, images);
                // The four places are one choice: a radio bullet marks the pane's (#900 stage 5, could 8).
                if (slot.Id == WindowButtons.PaneLeftId || slot.Id == WindowButtons.PaneRightId
                    || slot.Id == WindowButtons.PaneTopId || slot.Id == WindowButtons.PaneBottomId)
                {
                    item.AccessibleRole = AccessibleRole.RadioButton;
                    item.Checked = slot.Id == WindowButtons.PaneLeftId ? paneLeft : slot.Id == WindowButtons.PaneRightId && !paneLeft;
                }
                if (slot.Id == WindowButtons.ExpandId)
                {
                    item.Checked = expanded;
                    // Claude's shortcut for Expand, as the owner's screenshot shows it (#306 -7749688133).
                    item.ShortcutKeyDisplayString = "Ctrl+Shift+\\";
                }
                if (slot.Id == WindowButtons.ExpandId || slot.Id == WindowButtons.NewWindowId) menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(item);
            }
            return menu;
        }

        // The window's menu look (WindowMenus, #964), with a check or a radio bullet in its own column beside the item's icon.
        private static ContextMenuStrip New(string name, WindowTheme theme, int dpi)
        {
            ContextMenuStrip menu = WindowMenus.New(name, theme, theme.Page, () => dpi);
            menu.ShowCheckMargin = true;
            return menu;
        }

        private static ToolStripMenuItem Slot(ButtonSlot slot, bool open, WindowTheme theme, int dpi, List<Image> images) =>
            WindowMenus.Item(slot, WindowWords.Of(slot.Id, open), theme, dpi, images);
    }
}
