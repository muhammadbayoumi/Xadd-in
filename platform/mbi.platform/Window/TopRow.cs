using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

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
    /// in the Form's text (owner, #306 -7769626550, Q2). After A1, A2.1: the open page's title and its ⌄, which opens the
    /// page's menu G1, as the session title's does in Claude (oxygen#7, buttons.md, row A2); before D1.end, A2.2 the page's
    /// main action, A2.3 the page's export as a split button (<see cref="ExportSplit"/>, the owner's word on #1191: Share's
    /// place is the Export), and A2.5 ⋯ More (W-S6 part 5, #961; A2.4 is part 4's, in D1.end). A title longer than its
    /// room ends in "…", and its tooltip holds it whole: the actions keep their room, and the row keeps some to drag by.
    /// </summary>
    internal sealed class TopRow : Control
    {
        // Claude's top-bar icon buttons, measured: 28 square, spaced 32 apart (oxygen#5 -7483940503, Claude 18.35363.2,
        // 150 %, 2026-12-07), as the owner's order says the window's structure follows Claude's (oxygen#5 -7483463136).
        private const int ItemSize = 28;
        private const int ItemGap = 4;
        // Supabase's header starts 16 in: pl-4 (apps/studio/components/layouts/Navigation/LayoutHeader/LayoutHeader.tsx@86c813ec:118).
        private const int StartPad = 16;
        // The room the row keeps between A2.1's ⌄ and the page's actions, for moving the window by its top row: the
        // session's own value, two of A1's buttons' steps and a half (#961).
        private const int DragRoom = 80;
        // The words of A2.2, the row's text button, 8 in from each side: the session's own value (#961). D2's main button
        // (part 4, #900) sets no padding of its own and keeps WinForms' default, so the two do not share this value.
        private const int TextPad = 8;

        private readonly CaptionButtons _caption;
        private readonly ToolStrip _a1;
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private bool _sidebarOpen = true;
        // D1.end (W-S6 part 4, #900): at the row's end, just before A3, A2.4's Activity toggle and D1.5's pane toggle,
        // which stay there when the pane is closed (oxygen#7, buttons.md, row D1: "It sits just before A3 and stays there
        // when the pane is closed"). D1's tabs are the pane's own, above D2 (the owner's «الخيار 1 (موصى به)», #900).
        private readonly ToolStrip _end;
        private bool _paneOpen;
        private bool _activityOpen;
        // A2 (W-S6 part 5, #961): the title and its ⌄ after A1, and the page's actions before D1.end.
        private readonly ToolStrip _a2;
        private readonly ToolStripLabel _title;
        private readonly ToolStrip _a2End;
        private ToolStripButton _main;
        // MOCK, never merged: the open project before the page's title, and the host's way to Excel.
        public static string MockProject;
        public static string MockExcel;
        private readonly string _mockProject = MockProject;
        private readonly bool _roomForExcel = true;
        private ToolStripButton _mockExcel;
        private ButtonSlot _mainSlot;
        // A2.3 (#1191): the open page's export, its alternatives' places, and the icons of the menu its chevron opens.
        private ExportSplit _export;
        private ButtonSlot _exportSlot;
        private IReadOnlyList<ButtonSlot> _exportOptions = new ButtonSlot[0];
        private readonly List<Image> _exportImages = new List<Image>();
        private string _fullTitle;
        private Font _text;
        private Font _bold;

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
                _a1.Items.Add(SlotButton(slot));
            }

            _end = new ToolStrip
            {
                Name = "D1.end",
                Dock = DockStyle.None,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                TabStop = true,
                AccessibleName = "Panels",
                ShowItemToolTips = true,
            };
            _a2 = Strip("A2", "Page");
            _title = new ToolStripLabel { Name = WindowButtons.TitleTextName, Visible = false };
            _a2.Items.Add(_title);
            _a2End = Strip("A2.end", "Page actions");
            _caption = new CaptionButtons(theme, api);
            Controls.Add(_a2End);
            Controls.Add(_a2);
            Controls.Add(_end);
            Controls.Add(_a1);
            Controls.Add(_caption);
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>The row's end before A3: A2.4's Activity toggle and D1.5's pane toggle.</summary>
        public ToolStrip End => _end;

        /// <summary>A2.1: the open page's title and its ⌄.</summary>
        public ToolStrip A2 => _a2;

        /// <summary>A2.2, A2.3 and A2.5: the open page's main action, its export and ⋯ More.</summary>
        public ToolStrip A2End => _a2End;

        /// <summary>
        /// Puts A2's places: A2.1's ⌄ beside the title, then A2.2, A2.3 and A2.5 before D1.end. A2.4 is not drawn here: it is
        /// in D1.end (<see cref="PutPanelToggles"/>). Each draws its place's state, so a place the open page leaves out or
        /// hides is not drawn (<see cref="PageOpener"/>).
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="a2"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="a2"/> is not the part A2.</exception>
        public void PutPageButtons(ButtonPart a2)
        {
            if (a2 == null) throw new ArgumentNullException(nameof(a2));
            if (a2.Code != "A2") throw new ArgumentException("A2's places come from the part A2, not '" + a2.Code + "'.", nameof(a2));
            foreach (ButtonRow row in a2.Rows)
            {
                ButtonSlot slot = a2.PlaceOf(row);
                switch (row.Code)
                {
                    case "A2.1":
                        _a2.Items.Add(SlotButton(slot));
                        break;
                    case "A2.2":
                        // The page's main action: its words, a text button, until the window has a primary role (D2's, #900).
                        _mainSlot = slot;
                        _main = new ToolStripButton { Name = WindowButtons.MainId, DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false };
                        _main.Click += (s, e) => { SlotPress.Press(_main, _mainSlot); DrawButtons(); };
                        if (_mockProject != null && MockExcel != null) _a2End.Items.Add(_mockExcel = new ToolStripButton(MockExcel) { DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false }); // MOCK
                        _a2End.Items.Add(_main);
                        break;
                    case "A2.3":
                        // The page's export: a split button whose chevron opens its alternatives (#1191).
                        _exportSlot = slot;
                        _export = new ExportSplit
                        {
                            Name = WindowButtons.ShareId,
                            DisplayStyle = ToolStripItemDisplayStyle.Text,
                            AutoToolTip = false,
                        };
                        _export.ButtonClick += (s, e) => { if (_export.MainActive) SlotPress.Press(_export, _exportSlot); DrawButtons(); };
                        // The alternatives' states are read again as the menu opens: the core gives no signal for them.
                        _export.DropDownOpening += (s, e) => FillExportMenu();
                        _a2End.Items.Add(_export);
                        PutExportMenu();
                        break;
                    case "A2.5":
                        _a2End.Items.Add(SlotButton(slot));
                        break;
                }
            }
            DrawButtons();
        }

        /// <summary>
        /// Shows the open page's title beside A2.1's ⌄, or none (null), and draws A2's places again: the page that opened
        /// may have put, left out or hidden some (<see cref="PageOpener.Open"/>).
        /// </summary>
        /// <param name="title">The open page's title, or null for none.</param>
        /// <param name="exportOptions">
        /// The places of the open page's export's alternatives, which the menu A2.3's chevron opens lists
        /// (<see cref="PageOpener.ExportPlaces"/>), or null for none.
        /// </param>
        public void ShowPage(string title, IReadOnlyList<ButtonSlot> exportOptions = null)
        {
            _fullTitle = string.IsNullOrEmpty(title) ? null : _mockProject == null ? title : _mockProject + " / " + title; // MOCK
            _title.Visible = _fullTitle != null;
            _title.AccessibleName = _fullTitle;
            _title.ToolTipText = _fullTitle;
            _exportOptions = exportOptions ?? new ButtonSlot[0];
            FillExportMenu();
            DrawButtons();
        }

        /// <summary>Puts A2.4's <paramref name="activity"/> and D1.5's <paramref name="toggle"/> at the row's end.</summary>
        public void PutPanelToggles(ButtonSlot activity, ButtonSlot toggle)
        {
            if (activity == null) throw new ArgumentNullException(nameof(activity));
            if (toggle == null) throw new ArgumentNullException(nameof(toggle));
            _end.Items.Add(SlotButton(activity));
            _end.Items.Add(SlotButton(toggle));
            DrawButtons();
        }

        /// <summary>Which panels are open: each toggle is checked while its panel shows, and names its next press.</summary>
        public void SetPanels(bool paneOpen, bool activityOpen)
        {
            if (_paneOpen == paneOpen && _activityOpen == activityOpen) return;
            _paneOpen = paneOpen;
            _activityOpen = activityOpen;
            DrawButtons();
        }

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
            foreach (ToolStrip strip in new[] { _end, _a2, _a2End })
            {
                strip.BackColor = theme.Background;
                strip.ForeColor = theme.Foreground;
                strip.Renderer = new WindowRenderer(theme, () => _dpi);
            }
            _caption.ApplyTheme(theme);
            PutExportMenu();
            DrawButtons();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _caption.ApplyDpi(_dpi);
            Height = Scale(WindowSizes.TopRowHeight);
            // A2's words in the window's text, B's 14 (PageTree.TextSize); the title in its bold, as D2's title (#900).
            // A font equal to the held one is dropped instead, as BoldFont.Swap does: WinForms' Control.Font keeps its font
            // when it is given an equal one, so disposing the held one then would leave A2 drawing with a disposed font
            // ("Parameter is not valid"). TopRow's constructor and WindowView's both call this at 96 on a 100 % display.
            var text = new Font(SceneRenderer.LabelTypeface, Scale(PageTree.TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            if (text.Equals(_text))
            {
                text.Dispose();
            }
            else
            {
                _a2.Font = text;
                _a2End.Font = text;
                _text?.Dispose();
                _text = text;
            }
            _bold = BoldFont.Swap(_bold, _text, f => _title.Font = f);
            PutExportMenu();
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
            foreach (ToolStrip strip in new[] { _a1, _a2, _a2End, _end })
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
            // D1.end sits just before A3, and gives way to A1 where the row is too narrow for both.
            int endWidth = _end.Items.Count == 0 ? 0 : _end.PreferredSize.Width;
            int endLeft = Math.Max(a1, _caption.Left - endWidth);
            _end.Bounds = new Rectangle(endLeft, 0, Math.Max(0, Math.Min(endWidth, _caption.Left - endLeft)), height);
            // A2's actions sit just before D1.end, and give way to A1 as D1.end does.
            int actionsWidth = Shows(_a2End) ? _a2End.PreferredSize.Width : 0;
            int actionsLeft = Math.Max(a1, endLeft - actionsWidth);
            _a2End.Bounds = new Rectangle(actionsLeft, 0, Math.Max(0, Math.Min(actionsWidth, endLeft - actionsLeft)), height);
            // The title takes what is left after the room to drag by; a longer one ends in "…".
            int room = Math.Max(0, actionsLeft - a1 - Scale(DragRoom));
            FitTitle(room);
            int a2 = Math.Min(_a2.PreferredSize.Width, room);
            _a2.Bounds = new Rectangle(a1, 0, a2, height);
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
                foreach (Image image in _exportImages) image.Dispose();
                _exportImages.Clear();
                // The split's menu is the row's own (PutExportMenu): WinForms does not free a drop-down assigned to an item.
                _export?.DropDown.Dispose();
                _text?.Dispose();
                _bold?.Dispose();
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
                bool? panelOpen = PanelOpen(slot.Id);
                if (item is ToolStripButton toggle && panelOpen.HasValue)
                {
                    toggle.Checked = panelOpen.Value;
                    toggle.AccessibleRole = AccessibleRole.CheckButton;
                }
                _images.Add(SlotLook.Put(item, slot, WindowWords.Of(slot.Id, OpenOf(slot.Id)), _theme, _dpi));
            }
            _end.Padding = new Padding(0, 0, Scale(4), 0);
            if (_main != null)
            {
                if (_mockExcel != null) { _mockExcel.Margin = new Padding(0, margin, Scale(ItemGap), margin); _mockExcel.Padding = new Padding(Scale(TextPad), 0, Scale(TextPad), 0); _mockExcel.ForeColor = _theme.Foreground; _mockExcel.Visible = _roomForExcel; } // MOCK
                _main.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                _main.Padding = new Padding(Scale(TextPad), 0, Scale(TextPad), 0);
                _main.Text = _mainSlot.Label ?? WindowWords.Of(_mainSlot.Id);
                SlotLook.PutState(_main, _mainSlot, _main.Text);
            }
            if (_export != null) DrawExport(size, margin);
            _title.ForeColor = _theme.Foreground;
            _title.Margin = new Padding(Scale(ItemGap), 0, 0, 0);
            // The ⌄ shows only beside a title: no page, no page menu.
            ToolStripItem titleMenu = _a2.Items[WindowButtons.TitleMenuId];
            if (titleMenu != null && _fullTitle == null) titleMenu.Visible = false;
            PerformLayout();
            Invalidate(true);
            foreach (Image old in previous) old.Dispose();
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);

        // A2.3's state, words and size. Shown while its place holds the page's export. The button is enabled while its main
        // command or one of its alternatives can act, so the chevron still opens the menu when only an alternative can; the
        // main part then draws its words inactive, and says why in its tooltip and accessible description.
        private void DrawExport(int size, int margin)
        {
            string words = _exportSlot.Label ?? WindowWords.Of(_exportSlot.Id);
            _export.Text = words;
            bool optionActive = false;
            foreach (ButtonSlot option in _exportOptions)
                if (option.State == ButtonState.Active) optionActive = true;
            // The item takes presses while the main command or an alternative acts: the chevron also opens while only an
            // alternative acts.
            bool mainActive = SlotLook.PutState(_export, _exportSlot, words, _exportSlot.State == ButtonState.Active || optionActive);
            _export.MainActive = mainActive;
            _export.Margin = new Padding(0, margin, Scale(ItemGap), margin);
            _export.Padding = new Padding(Scale(TextPad), 0, Scale(2), 0);
            _export.Height = size;
            // The chevron's part as wide as an icon button, so its ⌄ has the room A2.1's has (#1194's mock-up, cd6595c9).
            _export.DropDownButtonWidth = size;
            _export.ForeColor = _theme.Foreground;
        }

        // A2.3's menu, made again for the theme and the DPI: the window's menu look, as G1's and ⋯ More's (#964), named as the
        // chevron is. Its items are put by FillExportMenu.
        private void PutExportMenu()
        {
            if (_export == null) return;
            ToolStripDropDown old = _export.DropDown;
            ContextMenuStrip menu = WindowMenus.New(WindowWords.ExportOptions, _theme, _theme.Page, () => _dpi);
            menu.Font = _a2End.Font;
            _export.DropDown = menu;
            if (old != null && !ReferenceEquals(old, menu)) old.Dispose();
            FillExportMenu();
        }

        // The menu's items: one for each of the export's alternatives, in its order, each drawing its place's state and
        // reason, and a press that presses the place (WindowMenus.Item). The icon margin shows only where an item has one.
        private void FillExportMenu()
        {
            if (_export == null) return;
            var previous = new List<Image>(_exportImages);
            _exportImages.Clear();
            ToolStripItem[] old = new ToolStripItem[_export.DropDownItems.Count];
            _export.DropDownItems.CopyTo(old, 0);
            _export.DropDownItems.Clear();
            foreach (ToolStripItem item in old) item.Dispose();
            bool icons = false;
            foreach (ButtonSlot option in _exportOptions)
            {
                ToolStripMenuItem item = WindowMenus.Item(option, option.Label ?? WindowWords.Of(option.Id), _theme, _dpi, _exportImages);
                icons |= item.Image != null;
                _export.DropDownItems.Add(item);
            }
            if (_export.DropDown is ToolStripDropDownMenu menu) menu.ShowImageMargin = icons;
            foreach (Image image in previous) image.Dispose();
        }

        // A strip of the row's, as A1's and D1.end's are.
        private static ToolStrip Strip(string name, string accessibleName) => new ToolStrip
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

        // Whether a strip shows an item.
        private static bool Shows(ToolStrip strip)
        {
            foreach (ToolStripItem item in strip.Items)
                if (item.Available) return true;
            return false;
        }

        // The title's words cut to the room with "…", the ⌄ and the gaps taking the rest; whole in its tooltip.
        private void FitTitle(int room)
        {
            if (_fullTitle == null || _title.Font == null) return;
            ToolStripItem menu = _a2.Items[WindowButtons.TitleMenuId];
            int chrome = _a2.Padding.Horizontal + _title.Margin.Horizontal + _title.Padding.Horizontal
                + (menu != null && menu.Available ? menu.Width + menu.Margin.Horizontal : 0);
            string words = _fullTitle;
            if (TextRenderer.MeasureText(words, _title.Font).Width + chrome > room)
            {
                while (words.Length > 1 && TextRenderer.MeasureText(words + "\u2026", _title.Font).Width + chrome > room)
                    words = words.Substring(0, words.Length - 1);
                words = words.TrimEnd() + "\u2026";
            }
            if (_title.Text != words) _title.Text = words;
        }

        // Whether a toggle's part is open, for its words: each toggle names what its next press does.
        private bool OpenOf(string id)
        {
            switch (id)
            {
                case WindowButtons.SidebarToggleId: return _sidebarOpen;
                default: return PanelOpen(id) ?? false;
            }
        }

        // Whether a panel's toggle's panel is open, or null where the id is not a panel's toggle: the one place that
        // decides which ids are the panels' toggles, for their check and their words (#982's gate, quality SHOULD-3).
        private bool? PanelOpen(string id)
        {
            switch (id)
            {
                case WindowButtons.ActivityToggleId: return _activityOpen;
                case WindowButtons.SidePaneToggleId: return _paneOpen;
                default: return null;
            }
        }

        // A place's button, kept among the places the row draws.
        private ToolStripButton SlotButton(ButtonSlot slot)
        {
            ToolStripButton button = SlotLook.Button(slot);
            _slots[button] = slot;
            return button;
        }
    }
}
