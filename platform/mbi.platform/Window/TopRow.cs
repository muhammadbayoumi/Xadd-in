using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// A, the top row, which takes the place of Windows' caption: A1 at its start, A3's caption buttons at its end and,
    /// everywhere else, the caption's own behaviour through the drawn frame's hit test (<see cref="ZoneAt"/>). It is
    /// <see cref="WindowSizes.TopRowHeight"/> high, its 1-pixel line under it in the theme's border (Claude's top bar
    /// measured 44 + 1, oxygen#5 -7483940503). A1 holds the menu, the sidebar toggle, back and forward, as the window's
    /// button list holds them (#267), in a native <see cref="ToolStrip"/> coloured through <see cref="WindowRenderer"/>
    /// (profile section 3; #181's map, row A1); each button draws its place's state, so a button whose use is not decided,
    /// or that has no action yet, is drawn inactive with its reason. No product or workbook name is drawn here: they stay
    /// in the Form's text (owner, #306 -7769626550, Q2). A2's buttons come with the parts that give them their jobs.
    /// </summary>
    internal sealed class TopRow : Control
    {
        // Claude's top-bar icon buttons, measured: 28 square, spaced 32 apart (oxygen#5 -7483940503, Claude 18.35363.2,
        // 150 %, 2026-12-07), as the owner's order says the window's structure follows Claude's (oxygen#5 -7483463136).
        private const int ItemSize = 28;
        private const int ItemGap = 4;
        // Supabase's header starts 16 in: pl-4 (apps/studio/components/layouts/Navigation/LayoutHeader/LayoutHeader.tsx@86c813ec:118).
        private const int StartPad = 16;

        private readonly CaptionButtons _caption;
        private readonly ToolStrip _a1;
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private bool _sidebarOpen = true;
        // D1 (W-S6 part 4, #900): the pane's tabs, Open a tab and Move, over the open pane; and at the row's end, just
        // before A3, A2.4's Activity toggle and D1.5's pane toggle, which stay there when the pane is closed (oxygen#7,
        // buttons.md, row D1: "It sits just before A3 and stays there when the pane is closed").
        private readonly ToolStrip _tabs;
        private readonly ToolStrip _end;
        private readonly List<ToolStripButton> _tabButtons = new List<ToolStripButton>();
        private bool _paneOpen;
        private bool _activityOpen;
        private bool _expanded;
        private int _paneLeft;
        private int _paneWidth;

        /// <param name="theme">The colours.</param>
        /// <param name="a1">The window's part A1, whose places the row draws.</param>
        /// <param name="api">Windows' calls for A3.</param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="a1"/> is not the part A1.</exception>
        public TopRow(WindowTheme theme, ButtonPart a1, IWindowFrameApi api)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            if (a1 == null) throw new ArgumentNullException(nameof(a1));
            if (api == null) throw new ArgumentNullException(nameof(api));
            if (a1.Code != "A1") throw new ArgumentException("The row's start holds the part A1, not '" + a1.Code + "'.", nameof(a1));
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "Top row";

            _a1 = new ToolStrip
            {
                Name = "A1",
                Dock = DockStyle.None,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                TabStop = true,
                AccessibleName = "Navigation",
                ShowItemToolTips = true,
            };
            foreach (ButtonSlot slot in a1.Places)
            {
                // A row the list names no glyph for (A1.5, the mode switch) is drawn by the part that decides it.
                if (!LucideIcons.Has(slot.Glyph)) continue;
                var button = new ToolStripButton
                {
                    Name = slot.Id,
                    DisplayStyle = ToolStripItemDisplayStyle.Image,
                    AutoSize = false,
                    ImageScaling = ToolStripItemImageScaling.None,
                    AutoToolTip = false,
                };
                ButtonSlot pressed = slot;
                button.Click += (s, e) => pressed.Press();
                _slots[button] = slot;
                _a1.Items.Add(button);
            }

            _tabs = NewStrip("D1", "Side pane tabs");
            // A pane narrower than its tabs keeps the open tab, + and Move in the row and puts the other tabs under the strip's
            // overflow button, as a native strip does (#900 stage 4: at 320 on the right, A3 and D1.end leave D1 about 110).
            _tabs.CanOverflow = true;
            _end = NewStrip("D1.end", "Panels");
            _caption = new CaptionButtons(theme, api);
            Controls.Add(_tabs);
            Controls.Add(_end);
            Controls.Add(_a1);
            Controls.Add(_caption);
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>D1's strip over the pane: its tabs, Open a tab and Move.</summary>
        public ToolStrip Tabs => _tabs;

        /// <summary>The row's end before A3: A2.4's Activity toggle and D1.5's pane toggle.</summary>
        public ToolStrip End => _end;

        /// <summary>
        /// Puts the pane's buttons in the row: <paramref name="openTab"/> and <paramref name="move"/> after the tabs, and
        /// <paramref name="activity"/> and <paramref name="toggle"/> at the end, each drawn in its place's state.
        /// </summary>
        public void PutPaneButtons(ButtonSlot activity, ButtonSlot openTab, ButtonSlot move, ButtonSlot toggle)
        {
            foreach (ButtonSlot slot in new[] { openTab, move })
            {
                ToolStripItem item = SlotButton(slot);
                item.Alignment = ToolStripItemAlignment.Right;
                item.Overflow = D1Place == "move-overflow" && slot.Id == "d1.move" ? ToolStripItemOverflow.AsNeeded : ToolStripItemOverflow.Never;
                _tabs.Items.Add(item);
            }
            _end.Items.Add(SlotButton(activity));
            _end.Items.Add(SlotButton(toggle));
            DrawButtons();
        }

        /// <summary>The tab buttons over the pane: one for each tab, its title only, the open one raised (checked).</summary>
        public void ShowTabs(IReadOnlyList<SideTab> tabs, string open, Action<string> pick)
        {
            foreach (ToolStripButton old in _tabButtons) { _tabs.Items.Remove(old); old.Dispose(); }
            _tabButtons.Clear();
            int at = 0;
            foreach (SideTab tab in tabs)
            {
                // A tab whose use is not decided is not drawn in the row: it waits in G5 (RebarX's Drawing).
                if (!tab.IsActive) continue;
                string id = tab.Id;
                var button = new ToolStripButton(tab.Title)
                {
                    Name = id,
                    DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Checked = id == open,
                    Overflow = id == open ? ToolStripItemOverflow.Never : ToolStripItemOverflow.AsNeeded,
                    AccessibleRole = AccessibleRole.PageTab,
                    AutoToolTip = false,
                };
                button.Click += (s, e) => pick(id);
                _tabButtons.Add(button);
                _tabs.Items.Insert(at++, button);
            }
            DrawButtons();
        }

        /// <summary>Where the pane is, in the row's pixels, and which panels are open: the tabs follow the pane.</summary>
        public void SetPane(bool open, int left, int width, bool activityOpen, bool expanded)
        {
            _paneOpen = open;
            _paneLeft = left;
            _paneWidth = width;
            _activityOpen = activityOpen;
            _expanded = expanded;
            DrawButtons();
        }

        /// <summary>
        /// Mock only (#900, the owner's question on D1 at the right): where D1 goes. "row" over the pane (stage 4), "pane"
        /// in the pane above D2, "end-left" with D1.end moved left of the pane, "move-overflow" with Move in the overflow.
        /// </summary>
        internal static readonly string D1Place = Environment.GetEnvironmentVariable("MBI_D1_PLACE") ?? "pane";

        /// <summary>A3, the caption buttons.</summary>
        public CaptionButtons Caption => _caption;

        /// <summary>A1: the menu, the sidebar toggle, back and forward.</summary>
        public ToolStrip A1 => _a1;

        /// <summary>Draws A3 active or not.</summary>
        public void SetWindowActive(bool active) => _caption.WindowActive = active;

        /// <summary>Names the sidebar toggle for what its press does: collapse the open sidebar, or expand it.</summary>
        /// <param name="open">Whether the sidebar shows open (<see cref="WidthShare.SidebarOpen"/>).</param>
        public void SetSidebarOpen(bool open)
        {
            if (_sidebarOpen == open) return;
            _sidebarOpen = open;
            DrawButtons();
        }

        /// <summary>Whether a point on the screen lies on the sidebar toggle: a press there is the toggle's, not outside the sidebar.</summary>
        public bool IsOnToggle(Point screen)
        {
            ToolStripItem toggle = _a1.Items[WindowButtons.SidebarToggleId];
            if (toggle == null || !_a1.IsHandleCreated || !toggle.Available) return false;
            return _a1.RectangleToScreen(toggle.Bounds).Contains(screen);
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _a1.BackColor = theme.Background;
            _a1.Renderer = new WindowRenderer(theme, () => _dpi);
            foreach (ToolStrip strip in new[] { _tabs, _end })
            {
                strip.BackColor = theme.Background;
                strip.ForeColor = theme.Foreground;
                strip.Renderer = new WindowRenderer(theme, () => _dpi);
            }
            _caption.ApplyTheme(theme);
            DrawButtons();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _caption.ApplyDpi(_dpi);
            Height = Scale(WindowSizes.TopRowHeight);
            DrawButtons();
        }

        /// <summary>
        /// What lies at a point on the screen, for the drawn frame's hit test: <see cref="DrawnFrame.HTMAXBUTTON"/> over
        /// maximise (Snap layouts), <see cref="DrawnFrame.HTCLIENT"/> over A1's buttons, minimise and close, and outside the
        /// row, and <see cref="DrawnFrame.HTCAPTION"/> over the rest of the row.
        /// </summary>
        public int ZoneAt(Point screen)
        {
            if (!IsHandleCreated) return DrawnFrame.HTCLIENT;
            Point p = PointToClient(screen);
            if (!ClientRectangle.Contains(p)) return DrawnFrame.HTCLIENT;
            if (_caption.Bounds.Contains(p))
            {
                CaptionPart part = _caption.PartAt(new Point(p.X - _caption.Left, p.Y - _caption.Top));
                return part == CaptionPart.Maximize ? DrawnFrame.HTMAXBUTTON : DrawnFrame.HTCLIENT;
            }
            foreach (ToolStrip strip in new[] { _a1, _tabs, _end })
            {
                if (!strip.Visible || !strip.Bounds.Contains(p)) continue;
                ToolStripItem item = strip.GetItemAt(new Point(p.X - strip.Left, p.Y - strip.Top));
                if (item != null && item.Visible) return DrawnFrame.HTCLIENT;
            }
            return DrawnFrame.HTCAPTION;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            // The line under the row is the row's own: A1 and the caption buttons stop above it.
            int height = Math.Max(0, Height - 1);
            int width = _caption.PixelWidth;
            _caption.Bounds = new Rectangle(Math.Max(0, ClientSize.Width - width), 0, width, height);
            int a1 = Math.Min(_a1.PreferredSize.Width, Math.Max(0, ClientSize.Width - width));
            _a1.Bounds = new Rectangle(0, 0, a1, height);
            int endWidth = _end.Items.Count == 0 ? 0 : _end.PreferredSize.Width;
            int endLeft = Math.Max(a1, _caption.Left - endWidth);
            bool paneAtEnd = _paneOpen && _paneLeft + _paneWidth >= _caption.Left;
            if (D1Place == "end-left" && paneAtEnd) endLeft = Math.Max(a1, _paneLeft - endWidth);
            _end.Bounds = new Rectangle(endLeft, 0, endWidth, height);
            if (_tabs.Parent != this)
            {
                _tabs.Height = height;
                return;
            }
            // The tabs lie over the pane, and stop at the row's end where the pane reaches it.
            int tabsLeft = Math.Max(a1, _paneLeft);
            int tabsRight = D1Place == "end-left" && paneAtEnd ? _caption.Left : Math.Min(_paneLeft + _paneWidth, endLeft);
            _tabs.Visible = _paneOpen && tabsRight > tabsLeft;
            _tabs.Bounds = new Rectangle(tabsLeft, 0, Math.Max(0, tabsRight - tabsLeft), height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_theme.Background);
            using (var line = new SolidBrush(_theme.Border)) e.Graphics.FillRectangle(line, 0, Height - 1, Width, 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image image in _images) image.Dispose();
                _images.Clear();
            }
            base.Dispose(disposing);
        }

        // Puts each button's state, words, icon and size at the DPI. The icons are drawn again in their state's colour, and
        // the old ones are freed once the new ones are in place.
        private void DrawButtons()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            int size = Scale(ItemSize);
            int margin = Math.Max(0, (Height - 1 - size) / 2);
            _a1.Padding = new Padding(Scale(StartPad), 0, 0, 0);
            foreach (KeyValuePair<ToolStripItem, ButtonSlot> pair in _slots)
            {
                ToolStripItem item = pair.Key;
                ButtonSlot slot = pair.Value;
                item.Size = new Size(size, size);
                item.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                // A panel's toggle shows that its panel is open, raised as the open tab is (#900 stage 5, should 3).
                if (item is ToolStripButton toggle && (slot.Id == "a2.activity-toggle" || slot.Id == "d1.side-pane-toggle"))
                {
                    toggle.Checked = OpenOf(slot.Id);
                    toggle.AccessibleRole = AccessibleRole.CheckButton;
                }
                _images.Add(SlotLook.Put(item, slot, WindowWords.Of(slot.Id, OpenOf(slot.Id)), _theme, _dpi));
            }
            foreach (ToolStripButton tab in _tabButtons)
            {
                tab.AutoSize = true;
                tab.Padding = new Padding(Scale(6), 0, Scale(6), 0);
                tab.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                tab.Font = Font;
            }
            _tabs.Padding = new Padding(Scale(8), 0, Scale(4), 0);
            _end.Padding = new Padding(0, 0, Scale(4), 0);
            PerformLayout();
            Invalidate(true);
            foreach (Image old in previous) old.Dispose();
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);

        // Whether a toggle's part is open, for its words: each toggle names what its next press does.
        private bool OpenOf(string id)
        {
            switch (id)
            {
                case WindowButtons.SidebarToggleId: return _sidebarOpen;
                case "a2.activity-toggle": return _activityOpen;
                case "d1.side-pane-toggle": return _paneOpen;
                default: return false;
            }
        }

        private ToolStripButton SlotButton(ButtonSlot slot)
        {
            var button = new ToolStripButton
            {
                Name = slot.Id,
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                AutoSize = false,
                ImageScaling = ToolStripItemImageScaling.None,
                AutoToolTip = false,
            };
            ButtonSlot pressed = slot;
            button.Click += (s, e) => pressed.Press();
            _slots[button] = slot;
            return button;
        }

        private static ToolStrip NewStrip(string name, string accessibleName) => new ToolStrip
        {
            Name = name,
            Dock = DockStyle.None,
            GripStyle = ToolStripGripStyle.Hidden,
            CanOverflow = false,
            AutoSize = false,
            LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
            TabStop = true,
            AccessibleName = accessibleName,
            ShowItemToolTips = true,
        };
    }
}
