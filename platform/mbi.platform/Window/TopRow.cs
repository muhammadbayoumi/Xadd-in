using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// A, the top row: A1 over the sidebar (menu, sidebar toggle, back, forward), A2 over the page (the page's title, then
    /// at its end the main action, ⋯ More, Share and the Activity toggle) and A3 at the window's end. A1 and A2 are native
    /// <see cref="ToolStrip"/>s coloured through <see cref="WindowRenderer"/> (profile section 3; #181's map, rows A1-A2),
    /// and the main action is a <see cref="Button"/> drawn from the pack as Supabase's primary Button, a mandate row in
    /// Oxygen that leaves the profile's native rule D16 for this one control (owner, question 15, #306 -7796198447;
    /// #646); in a contrast theme it stays native (<see cref="FlatStyle.System"/>). The row is <see cref="WindowSizes.TopRowHeight"/> high, its 1-pixel line under it in the theme's border.
    /// No product or workbook name is drawn here: they stay in the Form's text (owner, #306 -7769626550, Q2).
    /// </summary>
    internal sealed class TopRow : Control
    {
        // Claude's top-bar icon buttons, measured: 28 square, spaced 32 apart (oxygen#5 -7483940503, Claude 18.35363.2,
        // 150 %, 2026-12-07), as the owner's order says the window's structure follows Claude's (oxygen#5 -7483463136).
        private const int ItemSize = 28;
        private const int ItemGap = 4;
        // Supabase's header: pl-4 at its start, pr-3 at its end, ml-3 before the title
        // (apps/studio/components/layouts/Navigation/LayoutHeader/LayoutHeader.tsx@86c813ec:118,210).
        private const int StartPad = 16;
        private const int EndPad = 12;
        private const int TitleGap = 12;
        // The main action is Supabase's tiny Button: px-2.5 each side, h-[26px] (packages/ui/src/lib/constants.ts@86c813ec:54,61),
        // with gap-x-2 to what follows it (LayoutHeader.tsx@86c813ec:227).
        private const int MainPad = 10;
        private const int MainHeight = 26;
        private const int MainGap = 8;

        private readonly ToolStrip _a1;
        private readonly ToolStrip _a2;
        private readonly CaptionButtons _caption;
        private readonly ToolStripLabel _title;
        private readonly ToolStripDropDownButton _more;
        private readonly ToolStripControlHost _mainHost;
        private readonly MainButton _main;
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly List<IDisposable> _images = new List<IDisposable>();
        private WindowTheme _theme;
        private int _dpi = 96;
        private int _a1Width;
        private bool _sidebarOn = true;
        private bool _activityOn;
        private bool _windowActive = true;
        private bool _togglesShown;
        private Font _font;
        private Font _semibold;
        private int _fontDpi;
        private ButtonSlot _mainSlot;
        private IReadOnlyList<ButtonSlot> _morePlaces = new ButtonSlot[0];

        public TopRow(WindowTheme theme, ButtonPart a1, ButtonPart a2, IWindowFrameApi api)
        {
            _theme = theme;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint
                | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.ToolBar;
            AccessibleName = "Title bar";

            _a1 = Strip("A1");
            foreach (string id in new[] { "a1.menu", "a1.sidebar-toggle", NavigationButtons.BackId, NavigationButtons.ForwardId })
                _a1.Items.Add(IconButton(a1[id]));

            _a2 = Strip("A2");
            _title = new ToolStripLabel { Name = "a2.title", TextImageRelation = TextImageRelation.TextBeforeImage,
                ImageScaling = ToolStripItemImageScaling.None, AutoToolTip = false };
            _a2.Items.Add(_title);

            // Right-aligned items are laid out from the end: the Activity toggle last, then Share, ⋯ More, the main action.
            ToolStripButton activity = IconButton(a2["a2.activity-toggle"]);
            activity.Alignment = ToolStripItemAlignment.Right;
            _a2.Items.Add(activity);
            ToolStripButton share = IconButton(a2["a2.share"]);
            share.Alignment = ToolStripItemAlignment.Right;
            _a2.Items.Add(share);

            _more = new ToolStripDropDownButton { Name = "a2.more", ShowDropDownArrow = false, Alignment = ToolStripItemAlignment.Right,
                DisplayStyle = ToolStripItemDisplayStyle.Image, AutoSize = false, ImageScaling = ToolStripItemImageScaling.None,
                ToolTipText = WindowWords.Of("a2.more"), AccessibleName = WindowWords.Of("a2.more") };
            _more.DropDown.Renderer = _a2.Renderer;
            _more.DropDownOpening += (s, e) => FillMore();
            _a2.Items.Add(_more);
            _slots[_more] = a2["a2.more"];

            _main = new MainButton { Name = "a2.main", AutoSize = false };
            ThemeMain(theme);
            _main.Click += (s, e) => _mainSlot?.Press();
            _mainHost = new ToolStripControlHost(_main) { Alignment = ToolStripItemAlignment.Right, AutoSize = false, Name = "a2.main" };
            _a2.Items.Add(_mainHost);

            _caption = new CaptionButtons(theme, api) { Name = "a3" };
            // A1, then A2: Tab reaches the top row's buttons in reading order.
            _a1.TabIndex = 0;
            _a2.TabIndex = 1;
            Controls.Add(_a1);
            Controls.Add(_a2);
            Controls.Add(_caption);
        }

        public CaptionButtons Caption => _caption;

        public ToolStrip A1 => _a1;

        public ToolStrip A2 => _a2;

        public ToolStripDropDownButton More => _more;

        public ToolStripLabel Title => _title;

        public Button Main => _main;

        /// <summary>Lays A1 out over the sidebar: <paramref name="sidebarPixels"/> wide while it is beside the page, else as narrow as its buttons.</summary>
        public void SetA1Width(int sidebarPixels)
        {
            _a1Width = sidebarPixels;
            PerformLayout();
        }

        /// <summary>Shows the two toggles' states: the sidebar's words and the Activity toggle's pressed fill.</summary>
        public void SetToggles(bool sidebarOn, bool activityOn)
        {
            // Called on every layout: redraw only when a toggle changed, not on each frame of a resize.
            if (_sidebarOn == sidebarOn && _activityOn == activityOn && _togglesShown) return;
            _togglesShown = true;
            _sidebarOn = sidebarOn;
            _activityOn = activityOn;
            Refresh(_dpi);
        }

        /// <summary>Whether the window is active: while it is not, the title and A3's glyphs take tertiary-foreground.</summary>
        public void SetWindowActive(bool active)
        {
            _windowActive = active;
            _caption.WindowActive = active;
            _title.ForeColor = active ? _theme.Foreground : _theme.InactiveForeground;
            Refresh(_dpi);
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme;
            var renderer = new WindowRenderer(theme);
            _a1.Renderer = renderer;
            _a2.Renderer = renderer;
            _more.DropDown.Renderer = renderer;
            _caption.ApplyTheme(theme);
            ThemeMain(theme);
            BackColor = theme.Background;
            _a1.BackColor = _a2.BackColor = theme.Background;
            Refresh(_dpi);
        }

        /// <summary>A2.2's colours: the pack's primary Button, or Windows' own button in a contrast theme.</summary>
        private void ThemeMain(WindowTheme theme)
        {
            _main.Theme = theme;
            if (theme.IsContrast)
            {
                _main.FlatStyle = FlatStyle.System;
                _main.UseVisualStyleBackColor = true;
                return;
            }
            _main.FlatStyle = FlatStyle.Flat;
            _main.UseVisualStyleBackColor = false;
            _main.BackColor = theme.MainFill;
            _main.ForeColor = theme.MainForeground;
            _main.FlatAppearance.BorderSize = 1;
            _main.FlatAppearance.BorderColor = theme.MainBorder;
            _main.FlatAppearance.MouseOverBackColor = theme.MainHover;
            _main.FlatAppearance.MouseDownBackColor = theme.MainPressed;
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi;
            _caption.ApplyDpi(dpi);
            Refresh(dpi);
        }

        /// <summary>Shows the open page: its title, its main action in A2.2, and ⋯ More while it has other actions.</summary>
        public void ShowPage(WindowPage page, ButtonSlot main, IReadOnlyList<ButtonSlot> morePlaces)
        {
            _title.Text = page == null ? "" : page.Title;
            _title.AccessibleName = _title.Text;
            _mainSlot = main;
            _morePlaces = morePlaces ?? new ButtonSlot[0];
            Refresh(_dpi);
        }

        /// <summary>
        /// What lies at a point on the screen, for the drawn frame's hit test: the maximise button, a button, or A's
        /// empty space, which drags the window.
        /// </summary>
        public int ZoneAt(Point screen)
        {
            if (!IsHandleCreated) return DrawnFrame.HTCLIENT;
            Point p = PointToClient(screen);
            if (!ClientRectangle.Contains(p)) return DrawnFrame.HTCLIENT;
            if (_caption.Bounds.Contains(p))
            {
                Point c = new Point(p.X - _caption.Left, p.Y - _caption.Top);
                return _caption.MaximizeBounds.Contains(c) ? DrawnFrame.HTMAXBUTTON : DrawnFrame.HTCLIENT;
            }
            foreach (ToolStrip strip in new[] { _a1, _a2 })
            {
                if (!strip.Bounds.Contains(p)) continue;
                ToolStripItem item = strip.GetItemAt(new Point(p.X - strip.Left, p.Y - strip.Top));
                // The title only names the page (G1, its menu, is part 5), so it drags as the caption's words do.
                if (item != null && item.Visible && item != _title) return DrawnFrame.HTCLIENT;
            }
            return DrawnFrame.HTCAPTION;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            int h = Height - Scale(1);
            int captionWidth = _caption.PixelWidth;
            _caption.SetBounds(Width - captionWidth, 0, captionWidth, h);
            int a1Width = Math.Max(_a1Width, _a1.PreferredSize.Width);
            _a1.SetBounds(0, 0, Math.Min(a1Width, Math.Max(0, Width - captionWidth)), h);
            _a2.SetBounds(_a1.Right, 0, Math.Max(0, Width - captionWidth - _a1.Right), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_theme.Background);
            using (var pen = new Pen(_theme.Border))
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeImages();
                _font?.Dispose();
                _semibold?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Scale(int logical) => Math.Max(1, (int)Math.Round(logical * _dpi / 96.0));

        private ToolStrip Strip(string name)
        {
            var strip = new ToolStrip
            {
                Name = name,
                Dock = DockStyle.None,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow,
                Renderer = new WindowRenderer(_theme),
                TabStop = true,
                AccessibleName = name == "A1" ? "Navigation" : "Page",
                ShowItemToolTips = true,
            };
            strip.ItemClicked += OnItemClicked;
            return strip;
        }

        private ToolStripButton IconButton(ButtonSlot slot)
        {
            var button = new ToolStripButton
            {
                Name = slot.Id,
                DisplayStyle = ToolStripItemDisplayStyle.Image,
                AutoSize = false,
                ImageScaling = ToolStripItemImageScaling.None,
                AutoToolTip = false,
            };
            _slots[button] = slot;
            return button;
        }

        private void OnItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            ButtonSlot slot;
            // ⋯ More opens its menu itself; every other button does what its place holds.
            if (e.ClickedItem == _more || !_slots.TryGetValue(e.ClickedItem, out slot)) return;
            slot.Press();
        }

        private void FillMore()
        {
            _more.DropDownItems.Clear();
            foreach (ButtonSlot place in _morePlaces)
            {
                var item = new ToolStripMenuItem(place.Label) { Name = place.Id, Enabled = place.State == ButtonState.Active,
                    ToolTipText = place.State == ButtonState.Active ? null : place.ReasonText ?? WindowWords.NotDecided };
                ButtonSlot pressed = place;
                item.Click += (s, e) => pressed.Press();
                _more.DropDownItems.Add(item);
            }
        }

        /// <summary>Puts each item's state, words, icon and size at the DPI; the icons are drawn again in their state's colour.</summary>
        private void Refresh(int dpi)
        {
            // What the row drew with until now is disposed only once the new fonts and icons are in place.
            var previous = new List<IDisposable>(_images);
            _images.Clear();
            int size = Scale(ItemSize);
            _a1.Padding = new Padding(Scale(StartPad), 0, 0, 0);
            _a2.Padding = new Padding(Scale(TitleGap), 0, Scale(EndPad), 0);
            // The fonts are made once for each DPI and kept until it changes: a control may still measure with them.
            if (_font == null || _fontDpi != dpi)
            {
                Font oldFont = _font, oldSemibold = _semibold;
                _font = new Font("Segoe UI", 12f * dpi / 96f, GraphicsUnit.Pixel);
                _semibold = new Font("Segoe UI Semibold", 12f * dpi / 96f, GraphicsUnit.Pixel);
                _fontDpi = dpi;
                if (oldFont != null) previous.Add(oldFont);
                if (oldSemibold != null) previous.Add(oldSemibold);
            }
            Font font = _font, semibold = _semibold;
            _a1.Font = font;
            _a2.Font = font;
            _more.DropDown.Font = font;
            int margin = Math.Max(0, (Height - Scale(1) - size) / 2);
            foreach (KeyValuePair<ToolStripItem, ButtonSlot> pair in _slots)
            {
                ToolStripItem item = pair.Key;
                ButtonSlot slot = pair.Value;
                bool active = slot.State == ButtonState.Active;
                if (item == _more && _morePlaces.Count == 0) active = false;
                item.Visible = slot.State != ButtonState.Hidden && slot.State != ButtonState.LeftOut
                    && (item != _more || _morePlaces.Count > 0);
                item.Enabled = active;
                item.Size = new Size(size, size);
                item.Margin = new Padding(0, margin, Scale(ItemGap), margin);
                string words = WindowWords.Of(slot.Id, slot.Id == "a1.sidebar-toggle" ? _sidebarOn : _activityOn);
                var toggle = item as ToolStripButton;
                if (toggle != null && slot.Id == "a2.activity-toggle") toggle.Checked = _activityOn;
                string reason = slot.ReasonText ?? WindowWords.NotDecided;
                item.ToolTipText = active ? words : words + ": " + reason;
                item.AccessibleName = words;
                item.AccessibleDescription = active ? null : reason;
                if (LucideIcons.Has(slot.Glyph))
                {
                    Bitmap image = LucideIcons.Draw(slot.Glyph, active ? _theme.IconForeground : _theme.IconDisabled, dpi);
                    _images.Add(image);
                    item.Image = image;
                }
            }

            // A2.1: the page's title in the heading face.
            _title.Font = semibold;
            _title.ForeColor = _windowActive ? _theme.Foreground : _theme.InactiveForeground;
            // The chevron that opens G1 comes with G1, in part 5: no control is drawn before its capability.
            _title.Image = null;
            _title.Margin = new Padding(0, 0, 0, 0);

            // A2.2: the page's main action, or left out where the page has none (#526).
            bool hasMain = _mainSlot != null && _mainSlot.State != ButtonState.LeftOut && _mainSlot.State != ButtonState.Hidden;
            _mainHost.Visible = hasMain;
            if (hasMain)
            {
                _main.Font = font;
                _main.Text = _mainSlot.Label;
                _main.Enabled = _mainSlot.State == ButtonState.Active;
                int width = TextRenderer.MeasureText(_main.Text, font).Width + 2 * Scale(MainPad);
                int mainHeight = Scale(MainHeight);
                int mainMargin = Math.Max(0, (Height - Scale(1) - mainHeight) / 2);
                _mainHost.Size = new Size(width, mainHeight);
                _mainHost.Margin = new Padding(0, mainMargin, Scale(MainGap), mainMargin);
            }
            PerformLayout();
            Invalidate(true);
            foreach (IDisposable old in previous) old.Dispose();
        }

        private void DisposeImages()
        {
            foreach (IDisposable image in _images) image.Dispose();
            _images.Clear();
        }
    }
    /// <summary>
    /// A2.2's button. Windows draws it (FlatStyle.Flat from the pack, or FlatStyle.System in a contrast theme); the window
    /// adds two things Windows would draw otherwise. Keyboard focus is the shared 2 DIP ring in `ring`, inset at offset 0,
    /// in place of Windows' dotted cue (#149 -7800403240). Inactive, the whole button is drawn at half opacity over the
    /// top row, as Supabase's Button is (disabled:opacity-50, Button.tsx@86c813ec:108), in place of Windows' grey words.
    /// </summary>
    internal sealed class MainButton : Button
    {
        public WindowTheme Theme { get; set; }

        // The window draws the ring itself, so Windows' dotted cue never shows.
        protected override bool ShowFocusCues => false;

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Theme == null || Theme.IsContrast) return;
            var box = new Rectangle(0, 0, Width, Height);
            if (!Enabled)
            {
                Color half(Color c) => WindowTheme.Over(Theme.Background, Color.FromArgb(128, c));
                using (var fill = new SolidBrush(half(Theme.MainFill)))
                    e.Graphics.FillRectangle(fill, box);
                using (var edge = new Pen(half(Theme.MainBorder)))
                    e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(e.Graphics, Text, Font, box, half(Theme.MainForeground),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            if (Focused && base.ShowFocusCues)
            {
                int w = Math.Max(1, (int)Math.Round(2 * DeviceDpi / 96.0));
                using (var pen = new Pen(Theme.Focus, w) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    e.Graphics.DrawRectangle(pen, box);
            }
        }
    }

}
