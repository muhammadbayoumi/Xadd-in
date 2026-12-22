using System;
using System.Collections.Generic;
using System.Drawing;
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
        private readonly List<ToolStripButton> _tabButtons = new List<ToolStripButton>();
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly ToolStrip _header;
        private readonly ToolStripLabel _title;
        private readonly ToolStripButton _menu;
        private readonly ToolStripButton _main;
        private readonly Panel _body;
        private readonly List<Image> _images = new List<Image>();
        private Font _bold;
        private Font _text;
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
            _header.SizeChanged += (s, e) => FitTitle();
            _body = new Panel { Name = "D3", Dock = DockStyle.Fill, AccessibleName = "Tab body" };
            // Fill first, then the edges: WinForms docks the last added first, so D1 lies above D2.
            Controls.Add(_body);
            Controls.Add(_header);
            Controls.Add(_tabs);
            PutFont();
            ApplyTheme(theme);
        }

        /// <summary>D1: the pane's tabs, Open a tab and Move.</summary>
        public ToolStrip Tabs => _tabs;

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
        /// D1's tabs: one for each active tab, its title only, the open one raised (checked) and never under the overflow.
        /// A tab whose use is not decided is not drawn here: it waits in G5 (RebarX's Drawing).
        /// </summary>
        public void ShowTabs(IReadOnlyList<SideTab> tabs, string open, Action<string> pick)
        {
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
                var button = new ToolStripButton(tab.Title)
                {
                    Name = id,
                    DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Checked = id == open,
                    Overflow = id == open ? ToolStripItemOverflow.Never : ToolStripItemOverflow.AsNeeded,
                    AccessibleRole = AccessibleRole.PageTab,
                    AutoToolTip = false,
                };
                button.Click += (s, e) => pick?.Invoke(id);
                _tabButtons.Add(button);
                _tabs.Items.Insert(at++, button);
            }
            Draw();
        }

        /// <summary>Shows a tab: its title, the ⌄ in <paramref name="menu"/>'s state, its main button, and its body.</summary>
        public void Show(SideTab tab, ButtonSlot menu, Control body)
        {
            _menuSlot = menu;
            // MOCK ONLY (#1379 P1, #1431): D2 names what the body shows, and follows the tab's heading alone (D-S1).
            if (_headed != null) _headed.HeadingChanged -= OnHeadingChanged;
            _headed = tab;
            if (_headed != null) _headed.HeadingChanged += OnHeadingChanged;
            _titleText = tab?.Heading ?? tab?.Title ?? "";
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
            // MOCK (#1379 stage 4; P3, #1503): the body's text colour too, which a module's native text takes by
            // inheritance; without it, a Label under D3 keeps Windows' black on the dark pane (1.39:1).
            _body.ForeColor = theme.Foreground;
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
            PutFont();
            Draw();
        }

        // MOCK (#1379 stage 5, reviewer A's must fix 1; lands in P1's PR, #1431): the pane's text in the window's text,
        // Segoe UI at B's 14 (PageArea.NewFont, as TableView and C take it), so D1's tabs, D2's title and every D3 child
        // inherit it; without it they draw in WinForms' default font (profile D9). A font equal to the held one is dropped
        // instead, as TopRow does: WinForms keeps its font when given an equal one.
        private void PutFont()
        {
            Font text = PageArea.NewFont(_dpi);
            if (text.Equals(_text))
            {
                text.Dispose();
                return;
            }
            Font = text;
            _text?.Dispose();
            _text = text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_headed != null) _headed.HeadingChanged -= OnHeadingChanged;
                foreach (Image i in _images) i.Dispose();
                _images.Clear();
                _bold?.Dispose();
                _text?.Dispose();
            }
            base.Dispose(disposing);
        }

        private int Px(int logical) => DpiScale.ToPixels(logical, _dpi);

        private void Draw()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            int strip = Px(StripHeight);
            int size = Px(ItemSize);
            int margin = Math.Max(0, (strip - size) / 2);
            _tabs.Height = strip;
            _tabs.Padding = new Padding(Px(8), 0, Px(4), 0);
            foreach (ToolStripButton tab in _tabButtons)
            {
                tab.AutoSize = true;
                tab.Padding = new Padding(Px(6), 0, Px(6), 0);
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
            FitTitle();
            foreach (Image old in previous) old.Dispose();
            _tabs.Invalidate();
            _header.Invalidate();
        }

        // MOCK ONLY (#1379 stage 5, B-S2; lands in P1's PR, #1431): the heading in the room D2 leaves it beside the ⌄ and the
        // main button, ended with «…» where it is longer, and whole in its tooltip and its accessible name. A mark is as long
        // as a cell holds, and D2 shows no item it cannot fit (CanOverflow is off): a long one hid the ⌄, then the heading.
        private string _titleText = "";
        private SideTab _headed;

        private void OnHeadingChanged(object sender, EventArgs e)
        {
            if (IsDisposed || !ReferenceEquals(sender, _headed)) return;
            _titleText = _headed.Heading ?? _headed.Title ?? "";
            FitTitle();
        }

        private void FitTitle()
        {
            const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            string full = _titleText ?? "";
            Font font = _title.Font;
            int room = _header.DisplayRectangle.Width - _title.Margin.Horizontal - _title.Padding.Horizontal
                       - (_menu.Available ? _menu.Width + _menu.Margin.Horizontal : 0)
                       - (_main.Available ? _main.GetPreferredSize(Size.Empty).Width + _main.Margin.Horizontal : 0);
            string shown = full;
            if (font != null && room > 0 && TextRenderer.MeasureText(full, font, Size.Empty, flags).Width > room)
            {
                // The longest start of the heading that fits with «…» after it.
                int low = 0, high = full.Length;
                while (low < high)
                {
                    int mid = (low + high + 1) / 2;
                    if (TextRenderer.MeasureText(full.Substring(0, mid) + "\u2026", font, Size.Empty, flags).Width <= room) low = mid;
                    else high = mid - 1;
                }
                shown = full.Substring(0, low).TrimEnd() + "\u2026";
            }
            // A mark is free text: «&» is doubled so the strip draws it, not a mnemonic (stage 5, adversary 1, optional 2).
            string drawn = shown.Replace("&", "&&");
            if (_title.Text != drawn) _title.Text = drawn;
            _title.ToolTipText = shown == full ? null : full;
            _title.AccessibleName = full;
        }

        // The main button draws its place's state: inactive, with its reason, while its action cannot run.
        private void DrawMain()
        {
            if (_mainSlot != null) SlotLook.PutState(_main, _mainSlot, _main.Text);
        }
    }

    /// <summary>
    /// MOCK ONLY (#1379 stage 5, A-S3; lands in P1's PR, #1431): the side pane's spacing for what a tab's body lays out, in
    /// DIP. Supabase Studio's preview pane pads its body p-4 (PreviewPane.tsx@86c813ec:140), its cards stand gap-4 apart
    /// (OverviewLearnMore.tsx@86c813ec:121), and a card's words sit p-4 under its picture (:137).
    /// </summary>
    public static class PaneSpacing
    {
        /// <summary>A tab body's padding, and a picture's distance to the words under it: p-4.</summary>
        public const int PaddingDip = 16;

        /// <summary>The gap between the parts of a tab's body: gap-4.</summary>
        public const int GapDip = 16;

        /// <summary>
        /// The least width of a cell of <see cref="PaneCells"/> before a second one goes beside it. The study's own value
        /// (#1379 stage 5 round 2, S7 and S9: class N, put to the owner on the stage-6 page): Supabase's cards go one to a row
        /// below its lg: breakpoint (OverviewLearnMore.tsx@86c813ec:121), a 1,024-px viewport, which a side pane never is.
        /// </summary>
        public const int WideCellDip = 230;
    }

    /// <summary>
    /// MOCK ONLY (#1379 stage 5 round 2, S9 and A-SHOULD-3; lands in P1's PR, #1431): the cells of a tab's body that shows
    /// pictures with words under each, such as a pile type's sections. As many go to a row as fit at their least width, each
    /// as wide as the row shares out and as high as wide up to a cap, its words under it, measured through TextRenderer (D9).
    /// <see cref="Twice"/> lays them out again where a scroll bar the first pass showed or hid changed the width inside.
    /// </summary>
    public static class PaneCells
    {
        /// <summary>
        /// Lays <paramref name="cells"/> and their <paramref name="words"/> out from the top of their row,
        /// <paramref name="width"/> pixels wide: each cell <paramref name="least"/> pixels wide or more, at least
        /// <paramref name="atLeast"/> to a row, and with <paramref name="fitCount"/> no more to a row than there are cells; the
        /// cells <paramref name="gap"/> apart, at most <paramref name="cap"/> high, their words <paramref name="under"/> pixels
        /// under them. Returns the height of the whole, and of its first row with the gap above it.
        /// </summary>
        public static (int Height, int FirstRow) Lay(IReadOnlyList<Control> cells, IReadOnlyList<Label> words, int width, int least,
                                                     int gap, int under, int cap, int atLeast = 1, bool fitCount = true)
        {
            if (cells.Count == 0) return (0, 0);
            int fit = Math.Max(1, (width + gap) / (least + gap));
            int columns = Math.Max(atLeast, fitCount ? Math.Min(cells.Count, fit) : fit);
            int cell = Math.Max(1, (width - (columns - 1) * gap) / columns);
            int high = Math.Min(cell, cap);
            int y = gap, rowHeight = 0, firstRow = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                int column = i % columns;
                if (column == 0 && i > 0)
                {
                    if (firstRow == 0) firstRow = rowHeight;
                    y += rowHeight + gap;
                    rowHeight = 0;
                }
                Label label = words[i];
                int wordsHeight = TextRenderer.MeasureText(label.Text, label.Font, new Size(cell, int.MaxValue),
                                                           TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
                cells[i].Bounds = new Rectangle(column * (cell + gap), y, cell, high);
                label.Bounds = new Rectangle(column * (cell + gap), y + high + under, cell, wordsHeight);
                rowHeight = Math.Max(rowHeight, high + under + wordsHeight);
            }
            if (firstRow == 0) firstRow = rowHeight;
            return (y + rowHeight, gap + firstRow);
        }

        /// <summary>
        /// Runs <paramref name="layOnce"/>, and once more where the width inside <paramref name="body"/> changed as it ran: a
        /// scroll bar the layout showed or hid (stage 5, A-S2), whose resize the layout itself drops while it runs.
        /// </summary>
        public static void Twice(Control body, Action layOnce)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int laidAt = body.ClientSize.Width;
                layOnce();
                if (body.ClientSize.Width == laidAt) break;
            }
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
