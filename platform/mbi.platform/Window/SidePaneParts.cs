using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.hosting;
using mbi.window.core;
using ButtonState = mbi.window.core.ButtonState;

namespace mbi.platform.window
{
    /// <summary>
    /// D's inside (W-S6 part 4, #900; #181's map, rows D2 and D3): D2, the open tab's toolbar, with its title, the ⌄ that
    /// opens the tab's menu and its main button; and D3, the tab's body, which the product makes (IShellContent.CreateTabBody).
    /// A tab with no body leaves D3 empty. D2 is a native <see cref="ToolStrip"/> drawn through <see cref="WindowRenderer"/>.
    /// </summary>
    internal sealed class SidePaneView : Panel
    {
        // D2's height: the top row's 44 less its line, the session's own until Claude's pane header is measured.
        private const int HeaderHeight = 44;

        private readonly ToolStrip _header;
        private readonly ToolStripLabel _title;
        private readonly ToolStripButton _menu;
        private readonly ToolStripButton _main;
        private readonly Panel _body;
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private ButtonSlot _menuSlot;

        public SidePaneView(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            AccessibleName = "Side pane";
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
            _title = new ToolStripLabel { Name = "d2.title-text" };
            _menu = new ToolStripButton { Name = "d2.title", DisplayStyle = ToolStripItemDisplayStyle.Image, AutoSize = false, AutoToolTip = false, ImageScaling = ToolStripItemImageScaling.None };
            _main = new ToolStripButton { Name = "d2.main", DisplayStyle = ToolStripItemDisplayStyle.Text, Alignment = ToolStripItemAlignment.Right, AutoToolTip = false };
            _header.Items.AddRange(new ToolStripItem[] { _title, _menu, _main });
            _body = new Panel { Name = "D3", Dock = DockStyle.Fill, AccessibleName = "Tab body" };
            Controls.Add(_body);
            Controls.Add(_header);
            ApplyTheme(theme);
        }

        /// <summary>D3, which holds the open tab's body.</summary>
        public Panel Body => _body;

        /// <summary>Shows a tab: its title, the ⌄ in <paramref name="menu"/>'s state, its main button, and its body.</summary>
        public void Show(SideTab tab, ButtonSlot menu, Control body)
        {
            _menuSlot = menu;
            _title.Text = tab?.Title ?? "";
            PageAction main = tab?.MainButton;
            _main.Visible = main != null;
            _main.Text = main?.Label ?? "";
            _body.Controls.Clear();
            if (body != null)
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
            _header.BackColor = theme.Background;
            _header.ForeColor = theme.Foreground;
            _header.Renderer = new WindowRenderer(theme, () => _dpi);
            Draw();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            Draw();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) foreach (Image i in _images) i.Dispose();
            base.Dispose(disposing);
        }

        private void Draw()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            _header.Height = DpiScale.ToPixels(HeaderHeight, _dpi);
            _header.Padding = new Padding(DpiScale.ToPixels(12, _dpi), 0, DpiScale.ToPixels(8, _dpi), 0);
            _title.Font = new Font(Font, FontStyle.Bold);
            _title.ForeColor = _theme.Foreground;
            int size = DpiScale.ToPixels(28, _dpi);
            _menu.Size = new Size(size, size);
            if (_menuSlot != null) _images.Add(SlotLook.Put(_menu, _menuSlot, WindowWords.Of(_menuSlot.Id), _theme, _dpi));
            foreach (Image old in previous) old.Dispose();
            _header.Invalidate();
        }
    }

    /// <summary>
    /// D5, the Activity panel (#181's map, rows D5): each run the window holds, newest first, with its words, its
    /// progress while it runs (a native <see cref="ProgressBar"/>, continuous where the work reports, marquee where it has
    /// not yet), Cancel while it runs (D5.2), and Open what it made once it is done (D5.3).
    /// </summary>
    internal sealed class ActivityView : Panel
    {
        private const int HeaderHeight = 44;
        private const int RowHeight = 64;

        private readonly Label _heading;
        private readonly Panel _rows;
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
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
            if (disposing) foreach (Image i in _images) i.Dispose();
            base.Dispose(disposing);
        }

        private int _drawnWidth = -1;

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private void Draw()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            _heading.Height = Px(HeaderHeight);
            _heading.Padding = new Padding(Px(12), 0, 0, 0);
            _heading.Font = new Font(Font, FontStyle.Bold);
            _drawnWidth = _rows.ClientSize.Width;
            foreach (Control old in _rows.Controls) old.Dispose();
            _rows.Controls.Clear();
            int y = 0;
            for (int i = _runs.Count - 1; i >= 0; i--)
            {
                ActivityRun run = _runs[i];
                var row = new Panel { Bounds = new Rectangle(0, y, _rows.ClientSize.Width, Px(RowHeight)), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, BackColor = _theme.Background, AccessibleName = run.Label };
                var label = new Label { Text = run.Label, AutoSize = false, Bounds = new Rectangle(Px(12), Px(8), row.Width - Px(12 + 40), Px(20)), ForeColor = _theme.Foreground, BackColor = _theme.Background };
                row.Controls.Add(label);
                var state = new Label { Text = Words(run), AutoSize = false, Bounds = new Rectangle(Px(12), Px(30), row.Width - Px(12 + 40), Px(18)), ForeColor = _theme.MutedForeground, BackColor = _theme.Background };
                if (run.Outcome == RunOutcome.Running)
                {
                    double? progress = run.Run?.Progress;
                    // A running row says so too, with its share when the run reports one (#900 stage 5, should 7).
                    state.Text = progress.HasValue ? Words(run) + " · " + (int)Math.Round(progress.Value * 100) + " %" : Words(run);
                    row.Controls.Add(state);
                    var bar = new ProgressBar
                    {
                        Bounds = new Rectangle(Px(12), Px(52), row.Width - Px(12 + 48), Px(6)),
                        Style = progress.HasValue ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee,
                        Value = progress.HasValue ? (int)Math.Round(progress.Value * 100) : 0,
                        AccessibleName = run.Label,
                    };
                    row.Controls.Add(bar);
                    row.Controls.Add(Icon("x", "Cancel", row.Width - Px(40)));
                }
                else
                {
                    row.Controls.Add(state);
                    if (run.Outcome == RunOutcome.Done && run.Made != null)
                        row.Controls.Add(Icon("external-link", run.Made.Label, row.Width - Px(40)));
                }
                _rows.Controls.Add(row);
                y += row.Height;
            }
            foreach (Image old in previous) old.Dispose();
        }

        // A run's words once it ends: the window's own, the failure's message after "Failed: ".
        private static string Words(ActivityRun run)
        {
            switch (run.Outcome)
            {
                case RunOutcome.Done: return "Done";
                case RunOutcome.Cancelled: return "Cancelled";
                case RunOutcome.Failed: return "Failed: " + run.Failure;
                default: return "Running";
            }
        }

        private Control Icon(string glyph, string words, int x)
        {
            Bitmap image = LucideIcons.Draw(glyph, _theme.IconForeground, _dpi);
            _images.Add(image);
            var button = new Button
            {
                Image = image,
                FlatStyle = FlatStyle.Flat,
                Bounds = new Rectangle(x, Px(18), Px(28), Px(28)),
                AccessibleName = words,
                BackColor = _theme.Background,
                TabStop = true,
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = _theme.Hover;
            new ToolTip().SetToolTip(button, words);
            return button;
        }
    }

    /// <summary>
    /// The menus D1 opens (#181's map, rows G5 and G6): G5, the kinds of tab, the product's first and then the window's
    /// own, which wait; and G6, «Move to», as the owner's screenshot shows it (#306 -7749688133): the positions, the current
    /// one checked, Expand with Ctrl+Shift+\, and Move to new window. Each item draws its place's state and reason.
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
            menu.Items.Add(new ToolStripLabel("Move to") { Name = "g6.heading", ForeColor = theme.MutedForeground, Enabled = true });
            foreach (ButtonSlot slot in g6.Places)
            {
                bool open = slot.Id == "g6.expand" && expanded;
                ToolStripMenuItem item = Slot(slot, open, theme, dpi, images);
                if (slot.Id == "g6.left") item.Checked = paneLeft;
                if (slot.Id == "g6.right") item.Checked = !paneLeft;
                if (slot.Id == "g6.expand") item.Checked = expanded;
                // Claude's shortcut for Expand, as the owner's screenshot shows it (#306 -7749688133).
                if (slot.Id == "g6.expand") item.ShortcutKeyDisplayString = "Ctrl+Shift+\\";
                if (slot.Id == "g6.expand" || slot.Id == "g6.new-window") menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(item);
            }
            return menu;
        }

        private static ContextMenuStrip New(string name, WindowTheme theme, int dpi) => new ContextMenuStrip
        {
            AccessibleName = name,
            ShowItemToolTips = true,
            // C's choice menu's look (W-S6 part 3, #940): the popover fill and the border-role edge (Supabase DropdownMenu).
            BackColor = theme.Page.Popover,
            ForeColor = theme.Foreground,
            Renderer = new WindowRenderer(theme, () => dpi, new MenuColours(theme, theme.Page)),
        };

        private static ToolStripMenuItem Slot(ButtonSlot slot, bool open, WindowTheme theme, int dpi, List<Image> images)
        {
            string words = WindowWords.Of(slot.Id, open);
            var item = new ToolStripMenuItem(words) { Name = slot.Id };
            images.Add(SlotLook.Put(item, slot, words, theme, dpi));
            item.Text = words;
            ButtonSlot pressed = slot;
            item.Click += (s, e) => pressed.Press();
            return item;
        }
    }
}
