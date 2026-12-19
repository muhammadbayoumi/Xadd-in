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
        // MOCK (#961): A2.1, the page's title and ⌄, which opens G1 (stage 3 point 1).
        private readonly ToolStrip _a2;
        private readonly ToolStripDropDownButton _title;
        // MOCK (#961, round 2): A2.2 the page's main action, A2.3 Share (inactive), A2.5 ⋯ More, at the row's end before A3
        // (Claude's top bar); A2.4 is part 4's (the coordinator, #961 -7867515822) and is not drawn here.
        private readonly ToolStrip _a2end;
        private ButtonPart _a2part;
        private string _fullTitle;
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private bool _sidebarOpen = true;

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

            _a2 = new ToolStrip
            {
                Name = "A2", Dock = DockStyle.None, GripStyle = ToolStripGripStyle.Hidden, CanOverflow = false, AutoSize = false,
                TabStop = true, AccessibleName = "Page", ShowItemToolTips = true,
            };
            _title = new ToolStripDropDownButton { Name = "a2.title", ShowDropDownArrow = true, AutoToolTip = false, Visible = false };
            _a2.Items.Add(_title);
            _a2end = new ToolStrip
            {
                Name = "A2.end", Dock = DockStyle.None, GripStyle = ToolStripGripStyle.Hidden, CanOverflow = false, AutoSize = false,
                TabStop = true, AccessibleName = "Page actions", ShowItemToolTips = true,
            };
            _caption = new CaptionButtons(theme, api);
            Controls.Add(_a2end);
            Controls.Add(_a2);
            Controls.Add(_a1);
            Controls.Add(_caption);
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>MOCK (#961): A2.1, the open page's title, whose ⌄ opens G1.</summary>
        public ToolStripDropDownButton Title => _title;

        /// <summary>MOCK (#961): shows the open page's title; null hides it. A title wider than its room ends in an ellipsis,
        /// and its tooltip holds it whole (round 1, SHOULD 12).</summary>
        public void SetTitle(string title)
        {
            _fullTitle = title;
            _title.Text = title ?? "";
            _title.Visible = title != null;
            _title.ToolTipText = title == null ? null : title + "\nPage menu";
            _title.AccessibleName = title;
            PerformLayout();
        }

        /// <summary>MOCK (#961): A1's and A2's buttons rest while F is open; A3 stays live.</summary>
        public void SetPageButtonsEnabled(bool enabled)
        {
            _a1.Enabled = enabled;
            _a2.Enabled = enabled;
            _a2end.Enabled = enabled;
        }

        /// <summary>MOCK (#961): A2.5's ⋯ More, whose press opens the page's other actions.</summary>
        public ToolStripItem More => _a2end.Items["a2.more"];

        /// <summary>MOCK (#961): the window's part A2, which <see cref="PageOpener"/> fills; drawn again after each open.</summary>
        public void SetA2(ButtonPart a2)
        {
            _a2part = a2;
            _a2end.Items.Clear();
            foreach (ButtonSlot slot in a2.Places)
            {
                if (slot.Id == "a2.activity-toggle" || slot.Id == "a2.title") continue; // A2.4 is part 4's; A2.1 is the title's own ⌄
                bool text = slot.Glyph == null || !LucideIcons.Has(slot.Glyph);
                ToolStripItem item = text
                    ? new ToolStripButton { Name = "a2.main", DisplayStyle = ToolStripItemDisplayStyle.Text, AutoToolTip = false }
                    : (ToolStripItem)new ToolStripButton { Name = slot.Id, DisplayStyle = ToolStripItemDisplayStyle.Image, AutoSize = false, ImageScaling = ToolStripItemImageScaling.None, AutoToolTip = false };
                ButtonSlot pressed = slot;
                item.Click += (s, e) => pressed.Press();
                _slots[item] = slot;
                _a2end.Items.Add(item);
            }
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
            _a2.BackColor = theme.Background;
            _a2.ForeColor = theme.Foreground;
            _a2.Renderer = new WindowRenderer(theme, () => _dpi);
            _a2end.BackColor = theme.Background;
            _a2end.ForeColor = theme.Foreground;
            _a2end.Renderer = new WindowRenderer(theme, () => _dpi);
            _caption.ApplyTheme(theme);
            DrawButtons();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _caption.ApplyDpi(_dpi);
            Height = Scale(WindowSizes.TopRowHeight);
            _a2.Font = new Font(mbi.platform.drawing.SceneRenderer.LabelTypeface, Scale(14), FontStyle.Regular, GraphicsUnit.Pixel);
            _a2end.Font = _a2.Font;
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
            if (_a2.Bounds.Contains(p) && _a2.GetItemAt(new Point(p.X - _a2.Left, p.Y - _a2.Top)) is ToolStripItem t && t.Visible)
                return DrawnFrame.HTCLIENT;
            if (_a2end.Bounds.Contains(p) && _a2end.GetItemAt(new Point(p.X - _a2end.Left, p.Y - _a2end.Top)) is ToolStripItem u && u.Visible)
                return DrawnFrame.HTCLIENT;
            if (_a1.Bounds.Contains(p))
            {
                ToolStripItem item = _a1.GetItemAt(new Point(p.X - _a1.Left, p.Y - _a1.Top));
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
            int end = Math.Min(_a2end.PreferredSize.Width, Math.Max(0, ClientSize.Width - width - a1));
            _a2end.Bounds = new Rectangle(Math.Max(a1, ClientSize.Width - width - end), 0, end, height);
            // The title takes the room between A1 and the actions, less a gap the row is dragged by; a longer one ends in "…".
            int room = Math.Max(0, ClientSize.Width - width - a1 - end - Scale(48));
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
                if (item.Name == "a2.main")
                {
                    // A2.2, the page's main action, in its words (PageOpener puts the page's label); its emphasis waits on
                    // the accent role part 4 asks the owner about (#900).
                    item.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                    item.Padding = new Padding(Scale(8), 0, Scale(8), 0);
                    SlotLook.PutState(item, slot, slot.Label ?? WindowWords.Of(slot.Id));
                    item.Text = slot.Label ?? WindowWords.Of(slot.Id);
                    continue;
                }
                item.Size = new Size(size, size);
                item.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                _images.Add(SlotLook.Put(item, slot, WindowWords.Of(slot.Id, _sidebarOpen), _theme, _dpi));
            }
            PerformLayout();
            Invalidate(true);
            foreach (Image old in previous) old.Dispose();
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);

        // The title's words cut to the room with an ellipsis; the chevron and the item's padding take the rest.
        private void FitTitle(int room)
        {
            if (string.IsNullOrEmpty(_fullTitle) || _a2.Font == null) return;
            int chrome = Scale(36);
            string words = _fullTitle;
            if (TextRenderer.MeasureText(words, _a2.Font).Width + chrome > room)
            {
                while (words.Length > 1 && TextRenderer.MeasureText(words + "\u2026", _a2.Font).Width + chrome > room)
                    words = words.Substring(0, words.Length - 1);
                words = words.TrimEnd() + "\u2026";
            }
            if (_title.Text != words) _title.Text = words;
        }
    }
}
