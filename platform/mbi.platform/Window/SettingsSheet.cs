using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using mbi.platform.drawing;
using Label = System.Windows.Forms.Label;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// MOCK (W-S6 part 5 stage 4, #961; never merges). F, Settings, as Claude draws it (the parts study, oxygen
    /// build_parts_page.py:43-46): a sheet over the window, which dims behind it; F1 a 44-high header with the title and ×;
    /// F2 Search, then the sections in groups split by short lines, the open one a grey pill with its name in Semibold;
    /// F3 rows of a title, a description and the control at the end, stacked under the words where the row has no room.
    /// The window's controls stay native (profile §3): a <see cref="TreeView"/>, <see cref="TextBox"/>,
    /// <see cref="RadioButton"/>, <see cref="ComboBox"/> and <see cref="Button"/> FlatStyle.System; the switch is the
    /// approved drawn one (#181 -7741202976).
    /// Round 2 (#961 -7867591297): the floor's stacked rows, Mint and the contrast theme, focus in the theme's ring, Esc in
    /// ProcessDialogKey, a live theme, the switch's dark and contrast colours, words in Supabase's voice.
    /// </summary>
    internal sealed class SettingsSheet : Form
    {
        // Claude's sheet: about 1,026 by 581 in a 1,280 by 672 window (oxygen build_parts_page.py:43): 1,026 wide at most,
        // and 45 above and below (the session's own reading of 581 in 672).
        internal const int MostWidth = 1026;
        internal const int Inset = 45;
        internal const int SideInset = 32;
        internal const int HeaderHeight = 44;
        // F2's width: the session's own (Claude's parts study draws ~220 in 1,026); an open value for stage 6.
        internal const int NavWidth = 220;
        // A row's words need this much beside their control, or the control goes under them (round 1, MUST 2): about 24
        // characters of 14-px Segoe UI, the session's own value.
        internal const int WordsFloor = 200;
        private const int EM_SETCUEBANNER = 0x1501;

        /// <summary>MOCK: draws F2 with Windows' own selection and focus, for the owner's comparison (round 1, MUST 4).</summary>
        internal static bool NativeSections;

        private WindowTheme _theme;
        private readonly int _dpi;
        // Supabase's type on Tailwind's scale, in the profile's faces (§3, D9): text-base 16 for headings in Segoe UI
        // Semibold, text-sm 14 for the rows' titles and descriptions in Segoe UI.
        private readonly Font _text;
        private readonly Font _small;
        private readonly Font _strong;
        private readonly Font _title;
        private readonly Panel _header;
        private readonly Label _heading;
        private readonly ToolStrip _closeStrip;
        private readonly ToolStripButton _close;
        private readonly Panel _navPanel;
        private readonly Panel _gap;
        private readonly TreeView _nav;
        private readonly TextBox _search;
        private readonly Panel _body;
        private readonly Label _none;
        private readonly Dictionary<string, List<Row>> _sections = new Dictionary<string, List<Row>>(StringComparer.Ordinal);
        private readonly HashSet<string> _groupStarts = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Image> _images = new List<Image>();
        private readonly ToolTip _tips = new ToolTip();
        private readonly string _version;
        private string _open;
        private string _theme3 = "System";
        private bool _clearing;
        private bool _placed;

        /// <summary>Raised when Theme's choice changes inside F: System, Light or Dark (round 1, MUST 9).</summary>
        internal event Action<string> ThemeChosen;

        private sealed class Row
        {
            public string Title;
            public string Description;
            public Func<Control> Make;
            public bool Active = true;
            public string Section;
        }

        public SettingsSheet(WindowTheme theme, int dpi, string section, string version)
        {
            _theme = theme;
            _dpi = dpi;
            _version = version;
            _text = new Font(SceneRenderer.LabelTypeface, S(14), FontStyle.Regular, GraphicsUnit.Pixel);
            _small = new Font(SceneRenderer.LabelTypeface, S(14), FontStyle.Regular, GraphicsUnit.Pixel);
            _strong = new Font("Segoe UI Semibold", S(14), FontStyle.Regular, GraphicsUnit.Pixel);
            _title = new Font("Segoe UI Semibold", S(16), FontStyle.Regular, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Text = "Settings";
            AccessibleName = "Settings";
            Font = _text;
            Padding = new Padding(1);

            _header = new Panel { Dock = DockStyle.Top, Height = S(HeaderHeight), Name = "F1", TabIndex = 2 };
            _heading = new Label { Text = "Settings", Font = _title, AutoSize = true, Location = new Point(S(20), S(12)) };
            _closeStrip = new ToolStrip { Dock = DockStyle.Right, GripStyle = ToolStripGripStyle.Hidden, Name = "F1.close", TabStop = true, AccessibleName = "Close" };
            _close = new ToolStripButton { Name = "f1.close", DisplayStyle = ToolStripItemDisplayStyle.Image, ImageScaling = ToolStripItemImageScaling.None, AutoSize = false, Size = new Size(S(28), S(28)), ToolTipText = "Close (Esc)", AccessibleName = "Close" };
            _close.Click += (s, e) => Close();
            _closeStrip.Items.Add(_close);
            _closeStrip.Padding = new Padding(0, S(8), S(8), 0);
            _header.Controls.Add(_heading);
            _header.Controls.Add(_closeStrip);

            // Tab order, round 1 SHOULD 2: Search, the sections, the rows, then ×.
            _navPanel = new Panel { Dock = DockStyle.Left, Width = S(NavWidth), Padding = new Padding(S(12), S(4), S(8), S(12)), Name = "F2", TabIndex = 0 };
            _search = new TextBox { Dock = DockStyle.Top, Font = _text, Name = "f2.search", AccessibleName = "Search settings", TabIndex = 0 };
            _search.HandleCreated += (s, e) => SendMessage(_search.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search settings");
            _search.TextChanged += (s, e) => { if (!_clearing) Filter(_search.Text); };
            _nav = new TreeView
            {
                Dock = DockStyle.Fill, ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, FullRowSelect = true,
                HideSelection = false, BorderStyle = BorderStyle.None, ItemHeight = S(32), Font = _text, Name = "F2.sections",
                DrawMode = NativeSections ? TreeViewDrawMode.Normal : TreeViewDrawMode.OwnerDrawText,
                AccessibleName = "Sections", TabIndex = 1, ShowNodeToolTips = true,
            };
            _nav.DrawNode += DrawNode;
            if (NativeSections)
            {
                // Windows draws the rows; the icons come through its ImageList, so both options show the same parts (round 2, SHOULD 3).
                var icons = new ImageList { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new Size(S(16), S(16)) };
                foreach (string[] group in Groups)
                    foreach (string entry in group)
                    {
                        string[] p = entry.Split('|');
                        if (LucideIcons.Has(p[2])) icons.Images.Add(p[0], LucideIcons.Draw(p[2], p[3] == "1" ? theme.IconForeground : theme.IconDisabled, dpi));
                    }
                _nav.ImageList = icons;
            }
            _nav.BeforeSelect += (s, e) => { if (!(e.Node?.Tag is string)) e.Cancel = true; };
            _nav.AfterSelect += (s, e) => OnSectionChosen(e.Node);
            // The arrow keys pass over an inactive section, as NavigationView skips a disabled item (Fluent), so none blocks
            // the way to Window and About.
            _nav.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down) return;
                int step = e.KeyCode == Keys.Down ? 1 : -1;
                for (int i = (_nav.SelectedNode?.Index ?? -1) + step; i >= 0 && i < _nav.Nodes.Count; i += step)
                    if (_nav.Nodes[i].Tag is string) { _nav.SelectedNode = _nav.Nodes[i]; break; }
                e.Handled = true;
            };
            _gap = new Panel { Dock = DockStyle.Top, Height = S(8) };
            _navPanel.Controls.Add(_nav);
            _navPanel.Controls.Add(_gap);
            _navPanel.Controls.Add(_search);

            _body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(S(24), S(4), S(24), S(24)), Name = "F3", TabIndex = 1 };
            _none = new Label { AutoSize = true, Font = _text, Visible = false, Name = "F3.none" };

            Controls.Add(_body);
            Controls.Add(_navPanel);
            Controls.Add(_header);

            Build();
            _open = section ?? "f2.appearance";
            Paint3(theme);
            FillNav(null);
            ShowSection(_open);
            // The open section takes focus, and is scrolled into view (round 1, MUST 5).
            ActiveControl = _nav;
        }

        /// <summary>Puts the sheet over the window's client area, as Claude centres it.</summary>
        public void Place(Rectangle window)
        {
            int w = Math.Min(S(MostWidth), window.Width - 2 * S(SideInset));
            int h = window.Height - 2 * S(Inset);
            bool resized = Width != w || Height != h || !_placed;
            _placed = true;
            Bounds = new Rectangle(window.Left + (window.Width - w) / 2, window.Top + (window.Height - h) / 2, w, h);
            // The rows are laid again only when the sheet's size changes (round 2, SHOULD 6): a move keeps the controls,
            // their values and focus.
            if (!resized) return;
            PerformLayout();
            if (_search.Text.Length == 0) ShowSection(_open); else Filter(_search.Text);
        }

        /// <summary>Draws the sheet in other colours: Look or Theme chosen in F, or Office's theme changed while F is open.</summary>
        internal void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            Paint3(theme);
            if (_search.Text.Length == 0) ShowSection(_open); else Filter(_search.Text);
            _nav.Invalidate();
            Invalidate(true);
        }

        /// <summary>MOCK: the sheet's parts for the gallery's markers, in reading order.</summary>
        internal IEnumerable<Control> Parts()
        {
            foreach (string name in new[] { "F1", "F1.close", "f2.search", "F2.sections", "F3" })
                foreach (Control c in Controls.Find(name, true)) yield return c;
            foreach (Control c in Controls.Find("F3.rows", true))
                foreach (Control row in c.Controls)
                    if (!string.IsNullOrEmpty(row.AccessibleName) && _body.ClientRectangle.Contains(_body.PointToClient(row.Parent.PointToScreen(new Point(row.Left, row.Bottom - 1)))))
                        yield return row;
        }

        /// <summary>The section F shows.</summary>
        internal string OpenSection => _open;

        /// <summary>Types into Search, as the user does, for the gallery's filtered states.</summary>
        public void SearchFor(string words) => _search.Text = words;

        /// <summary>MOCK: chooses Theme's choice as a press does, for the gallery's live-theme state.</summary>
        internal void ChooseTheme(string choice)
        {
            foreach (Control c in Controls.Find("F3.theme", true))
                foreach (Control radio in c.Controls)
                    if (radio is RadioButton r && r.Text == choice) r.Checked = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11's own rounded corners for a top-level window (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2).
            int round = 2;
            try { DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }

        // Esc, round 1 MUST 8: an open list takes it first (it never reaches here while a combo box is dropped down, as
        // Windows gives the list the key); in Search it clears the words first; otherwise it closes F.
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                if (ActiveControl is ComboBox box && box.DroppedDown) return base.ProcessDialogKey(keyData);
                if (_search.Focused && _search.Text.Length > 0) { _search.Clear(); return true; }
                Close();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(_theme.Border)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image image in _images) image.Dispose();
                _text.Dispose(); _small.Dispose(); _strong.Dispose(); _title.Dispose(); _tips.Dispose();
            }
            base.Dispose(disposing);
        }

        // The colours of the sheet's own parts, from the theme; the rows take theirs when they are laid.
        private void Paint3(WindowTheme theme)
        {
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            foreach (Control c in new Control[] { _header, _navPanel, _gap, _body, _nav, _search, _closeStrip })
            {
                c.BackColor = theme.Background;
                c.ForeColor = theme.Foreground;
            }
            _heading.ForeColor = theme.Foreground;
            _none.ForeColor = theme.MutedForeground;
            _closeStrip.Renderer = new WindowRenderer(theme, () => _dpi);
            Image x = LucideIcons.Draw("x", theme.IconForeground, _dpi);
            _images.Add(x);
            _close.Image = x;
            Look(this);
        }

        // F2's sections in the study's order and groups (oxygen buttons.md F2): Claude's own are drawn inactive.
        private static readonly string[][] Groups =
        {
            new[] { "f2.account|Account|user|0", "f2.billing|Billing|credit-card|0", "f2.usage|Usage|gauge|0" },
            new[] { "f2.appearance|Appearance|palette|1", "f2.accessibility|Accessibility|accessibility|1", "f2.language|Language|globe|1",
                    "f2.your-claude|RebarX|concierge-bell|0", "f2.capabilities|Capabilities|briefcase|0", "f2.notifications|Notifications|bell|0",
                    "f2.privacy|Privacy|shield|0", "f2.wellbeing|Wellbeing|heart|0" },
            new[] { "f2.plugins|Plugins|unplug|0", "f2.code|Code|code-xml|0" },
            new[] { "f2.window|Window|app-window|1", "f2.about|About|info|1" },
        };

        // The groups' short lines are drawn above each group's first row, not made as rows of their own: no empty item
        // takes selection, stops the arrow keys or is read aloud (round 1, SHOULD 3).
        private void FillNav(ICollection<string> only)
        {
            _nav.BeginUpdate();
            _nav.Nodes.Clear();
            _groupStarts.Clear();
            bool first = true;
            foreach (string[] group in Groups)
            {
                bool any = false;
                foreach (string entry in group)
                {
                    string[] p = entry.Split('|');
                    if (only != null && !only.Contains(p[0])) continue;
                    if (!any && !first) _groupStarts.Add(p[0]);
                    any = true;
                    bool active = p[3] == "1";
                    // An inactive section is a row that cannot be chosen; its reason is in its tooltip and in its words for
                    // a screen reader, "Not available yet" after its name (round 1, SHOULD 3).
                    var node = new TreeNode(p[1]) { Tag = active ? p[0] : null, Name = p[0], ImageKey = p[0], SelectedImageKey = p[0] };
                    if (!active)
                    {
                        node.ToolTipText = p[1] + "\n" + WindowWords.NotDecided;
                        node.ForeColor = _theme.InactiveForeground;
                    }
                    _nav.Nodes.Add(node);
                }
                if (any) first = false;
            }
            _nav.EndUpdate();
            foreach (TreeNode node in _nav.Nodes)
                if (node.Name == _open) { _nav.SelectedNode = node; node.EnsureVisible(); }
        }

        private void OnSectionChosen(TreeNode node)
        {
            if (!(node?.Tag is string id)) return;
            // A section chosen during a search leaves the search (round 1, SHOULD 17).
            if (_search.Text.Length > 0)
            {
                _clearing = true;
                _search.Clear();
                _clearing = false;
                _open = id;
                FillNav(null);
            }
            ShowSection(id);
        }

        private void DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            var g = e.Graphics;
            Rectangle row = new Rectangle(0, e.Bounds.Top, _nav.ClientSize.Width, e.Bounds.Height);
            using (var bg = new SolidBrush(_theme.Background)) g.FillRectangle(bg, row);
            bool active = e.Node.Tag is string;
            bool open = e.Node.Name == _open;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_groupStarts.Contains(e.Node.Name))
            {
                // A short line above the group, as Claude splits them.
                using (var pen = new Pen(_theme.Border)) g.DrawLine(pen, row.Left + S(8), row.Top, row.Left + S(40), row.Top);
            }
            if (open)
            {
                // The open section: Claude's grey pill, in the pack's hover fill, rounded 6 (Supabase's rounded-md), and its
                // name in Semibold, so the state does not rest on a fill of 1.1:1 alone (round 1, SHOULD 1).
                using (GraphicsPath pill = Shapes.Round(new RectangleF(row.Left, row.Top + S(2), row.Width - 1, row.Height - S(4)), S(6)))
                using (var fill = new SolidBrush(_theme.Hover))
                    g.FillPath(fill, pill);
            }
            if ((e.State & TreeNodeStates.Focused) != 0 && _nav.Focused)
            {
                // Focus in the theme's ring, 2 wide, inside the row (round 1, MUST 5).
                using (GraphicsPath ring = Shapes.Round(new RectangleF(row.Left + S(1), row.Top + S(2) + 1, row.Width - S(2) - 2, row.Height - S(4) - 2), S(6)))
                using (var pen = new Pen(_theme.Focus, S(2)))
                    g.DrawPath(pen, ring);
            }
            string glyph = GlyphOf(e.Node.Name);
            // In a contrast theme the open row is Highlight, so its words and icon take HighlightText.
            bool lit = open && _theme.IsContrast;
            Color ink = lit ? _theme.HoverForeground : active ? _theme.Foreground : _theme.InactiveForeground;
            int iconSize = S(16);
            if (glyph != null && LucideIcons.Has(glyph))
            {
                using (Bitmap icon = LucideIcons.Draw(glyph, lit ? _theme.HoverForeground : active ? _theme.IconForeground : _theme.IconDisabled, _dpi))
                    g.DrawImage(icon, row.Left + S(8), row.Top + (row.Height - icon.Height) / 2);
            }
            TextRenderer.DrawText(g, e.Node.Text, open ? _strong : _text, new Rectangle(row.Left + S(8) + iconSize + S(10), row.Top, row.Width - S(34), row.Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static string GlyphOf(string id)
        {
            foreach (string[] group in Groups) foreach (string entry in group) { string[] p = entry.Split('|'); if (p[0] == id) return p[2]; }
            return null;
        }

        // The rows. Each description is one sentence in the present tense (Supabase copywriting.mdx, round 1 SHOULD 9).
        private void Build()
        {
            var off = new Func<Control>(() => null);
            Add("f2.appearance", "Look", "Sets the colours the window draws in.", () => Combo(new[] { "Clay", "Mint" }, 0, "Look"));
            Add("f2.appearance", "Theme", "System follows Office's theme.", Theme);
            Add("f2.appearance", "Interface font", "Sets the font of the window's words.", () => Combo(new[] { "Segoe UI" }, 0, "Interface font"), false);
            Add("f2.appearance", "Headings font", "Sets the font of titles and headings.", () => Combo(new[] { "Segoe UI Semibold" }, 0, "Headings font"), false);
            Add("f2.appearance", "Code and log font", "Sets the font of logs and code.", () => Combo(new[] { "Consolas" }, 0, "Code and log font"), false);
            Add("f2.appearance", "Density", "Sets how much room rows and buttons take.", () => Combo(new[] { "Default" }, 0, "Density"), false);
            Add("f2.accessibility", "Motion", "Reduces the window's motion beyond Windows' own setting.", () => Combo(new[] { "Same as Windows", "Reduce" }, 0, "Motion"), false);
            Add("f2.accessibility", "Contrast", "Raises the window's contrast beyond Windows' own setting.", () => Combo(new[] { "Same as Windows", "More" }, 0, "Contrast"), false);
            Add("f2.accessibility", "Banners", "Sets how long a page's banner stays.", () => Combo(new[] { "Stay until closed", "Close after 8 s" }, 0, "Banners"));
            Add("f2.language", "Language", "Sets the language of the window's own words.", Language);
            Add("f2.window", "Sidebar at start", "Shows the sidebar when the window opens.", () => new Switch(true, "Sidebar at start", _dpi, _theme));
            Add("f2.window", "Side pane at start", "Opens the side pane when the window opens.", () => new Switch(false, "Side pane at start", _dpi, _theme));
            Add("f2.window", "Reset", "Puts the window's settings back as they were at install.", () => new Button { Text = "Reset window settings", FlatStyle = FlatStyle.System, AutoSize = true, Font = _text, Name = "f3.reset", AccessibleName = "Reset window settings" });
            Add("f2.about", "Version", "Xadd-in " + _version, off);
            // The licences' words come from the NOTICE the add-in ships (#625); until it lands the mock types them, and
            // "Show" is inactive with its reason (round 1, SHOULD 8, 15).
            Add("f2.about", "Licences", "Lucide icons, ISC. Supabase's design values, Apache 2.0.", () => new LinkLabel { Text = "Show", AutoSize = true, Font = _text, Name = "f3.licences", AccessibleName = "Show licences", Enabled = false });
        }

        private void Add(string section, string title, string description, Func<Control> make, bool active = true)
        {
            if (!_sections.TryGetValue(section, out List<Row> rows)) _sections[section] = rows = new List<Row>();
            rows.Add(new Row { Title = title, Description = description, Make = make, Active = active, Section = section });
        }

        private void ShowSection(string id)
        {
            if (id == null) return;
            _open = id;
            Lay(_sections.TryGetValue(id, out List<Row> rows) ? rows : new List<Row>(), TitleOf(id));
            _nav.Invalidate();
        }

        private void Filter(string words)
        {
            words = (words ?? "").Trim();
            if (words.Length == 0) { FillNav(null); ShowSection(_open ?? "f2.appearance"); return; }
            var found = new List<Row>();
            var sections = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in _sections)
                foreach (Row row in pair.Value)
                    if (row.Title.IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0
                        || row.Description.IndexOf(words, StringComparison.CurrentCultureIgnoreCase) >= 0)
                    { found.Add(row); sections.Add(pair.Key); }
            FillNav(sections);
            // The words the user typed are isolated, so a right-to-left query keeps its order (round 1, SHOULD 13).
            // GDI draws FSI and PDI as boxes (round 2, MUST 3): a left-to-right mark after the query keeps the closing quote
            // after a right-to-left query instead.
            string quoted = "\u201C" + words + "\u200E\u201D";
            string said;
            if (found.Count == 0)
            {
                _body.Controls.Clear();
                // Supabase's copywriting: say what emptied the list, and what to do.
                said = "No settings match " + quoted + ". Try another word.";
                _none.Text = said;
                _none.Location = new Point(S(24), S(12));
                _none.MaximumSize = new Size(Math.Max(S(120), _body.ClientSize.Width - S(48)), 0);
                _none.Visible = true;
                _body.Controls.Add(_none);
            }
            else
            {
                said = (found.Count == 1 ? "1 setting matches " : found.Count + " settings match ") + quoted;
                Lay(found, said, true);
            }
            // Screen readers hear the count (round 1, SHOULD 4).
            if (_search.IsHandleCreated)
                _search.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted,
                    AutomationNotificationProcessing.ImportantMostRecent, said.Replace("\u200E", ""));
        }

        private string TitleOf(string id) { foreach (string[] g in Groups) foreach (string e in g) { string[] p = e.Split('|'); if (p[0] == id) return p[1]; } return id; }

        private void Lay(List<Row> rows, string heading, bool nameSections = false)
        {
            _body.SuspendLayout();
            foreach (Control old in _body.Controls) if (old != _none) old.Dispose();
            _body.Controls.Clear();
            var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, BackColor = _theme.Background, Name = "F3.rows" };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var head = new Label { Text = heading, Font = _title, AutoSize = true, ForeColor = _theme.Foreground, Margin = new Padding(0, S(8), 0, S(12)) };
            table.Controls.Add(head, 0, 0);
            table.SetColumnSpan(head, 2);
            int r = 1;
            int width = _body.ClientSize.Width - _body.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
            foreach (Row row in rows)
            {
                Control control = row.Make();
                // Each row measures its own control (round 1, SHOULD 11); below the words' floor the control goes under them
                // (round 1, MUST 2).
                int controlWidth = control == null ? 0 : control.GetPreferredSize(Size.Empty).Width;
                bool stack = control != null && width - controlWidth - S(16) < S(WordsFloor);
                int room = control == null || stack ? width : width - controlWidth - S(16);
                room = Math.Max(S(120), room);
                string description = nameSections ? TitleOf(row.Section) + " \u00B7 " + row.Description : row.Description;
                if (!row.Active) description += " " + WindowWords.NotDecided + ".";
                var words = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0, S(10), S(16), stack ? S(6) : S(10)) };
                var t = new Label { Text = row.Title, Font = _text, AutoSize = true, MaximumSize = new Size(room, 0), ForeColor = row.Active ? _theme.Foreground : _theme.InactiveForeground, Location = new Point(0, 0) };
                var d = new Label { Text = description, Font = _small, AutoSize = true, MaximumSize = new Size(room, 0), ForeColor = row.Active ? _theme.MutedForeground : _theme.InactiveForeground, Location = new Point(0, t.PreferredHeight + S(2)) };
                words.Controls.Add(t);
                words.Controls.Add(d);
                table.Controls.Add(words, 0, r);
                if (stack) table.SetColumnSpan(words, 2);
                if (control != null)
                {
                    control.Enabled = control.Enabled && row.Active;
                    control.AccessibleDescription = description;
                    if (string.IsNullOrEmpty(control.AccessibleName)) control.AccessibleName = row.Title;
                    if (!row.Active) _tips.SetToolTip(words, row.Title + "\n" + WindowWords.NotDecided);
                    if (stack)
                    {
                        r++;
                        control.Anchor = AnchorStyles.Left;
                        control.Margin = new Padding(0, 0, 0, S(10));
                        table.Controls.Add(control, 0, r);
                        table.SetColumnSpan(control, 2);
                    }
                    else
                    {
                        control.Anchor = AnchorStyles.Right;
                        control.Margin = new Padding(0, S(10), 0, S(10));
                        table.Controls.Add(control, 1, r);
                    }
                }
                // A 1-px line under each row but the last (Claude's rows; Supabase's FormItemLayout separators).
                r++;
                if (row != rows[rows.Count - 1])
                {
                    var line = new Panel { Height = 1, Dock = DockStyle.Top, BackColor = _theme.Border, Margin = Padding.Empty };
                    table.Controls.Add(line, 0, r);
                    table.SetColumnSpan(line, 2);
                    r++;
                }
            }
            _body.Controls.Add(table);
            Look(table);
            _body.ResumeLayout(true);
        }

        private Control Combo(string[] items, int chosen, string name)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = _text, AccessibleName = name, FlatStyle = FlatStyle.System };
            box.Items.AddRange(items);
            box.SelectedIndex = chosen;
            // As wide as its longest choice, with the arrow's room: not a typed width (round 1, SHOULD 10).
            int longest = 0;
            foreach (string item in items) longest = Math.Max(longest, TextRenderer.MeasureText(item, _text).Width);
            box.Width = longest + SystemInformation.VerticalScrollBarWidth + S(16);
            return box;
        }

        private Control Theme()
        {
            FlowLayoutPanel radios = Radios("Theme", new[] { "System", "Light", "Dark" }, Array.IndexOf(new[] { "System", "Light", "Dark" }, _theme3), null);
            radios.Name = "F3.theme";
            foreach (Control c in radios.Controls)
            {
                var radio = (RadioButton)c;
                radio.CheckedChanged += (s, e) =>
                {
                    if (!radio.Checked || radio.Text == _theme3) return;
                    _theme3 = radio.Text;
                    // Laid again by the theme change; the radios are made anew, so it runs after this handler returns.
                    BeginInvoke((Action)(() => ThemeChosen?.Invoke(_theme3)));
                };
            }
            return radios;
        }

        // Language: English, and العربية inactive with its reason until the window's words are translated (point 4).
        private Control Language() => Radios("Language", new[] { "English", "\u0627\u0644\u0639\u0631\u0628\u064A\u0629" }, 0, new[] { 1 });

        private FlowLayoutPanel Radios(string name, string[] items, int chosen, int[] inactive)
        {
            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, AccessibleName = name, AccessibleRole = AccessibleRole.Grouping, BackColor = _theme.Background };
            for (int i = 0; i < items.Length; i++)
            {
                // FlatStyle.Standard: Windows draws the bullet, and the words take the pack's colour (System's ignore it in dark).
                // No RightToLeft on the Arabic choice: its words read right to left by themselves, and its bullet stays where
                // the other choices' are (round 1, SHOULD 13).
                var radio = new RadioButton { Text = items[i], AutoSize = true, Checked = i == chosen, Font = _text, ForeColor = _theme.Foreground, FlatStyle = FlatStyle.Standard, Margin = new Padding(0, 0, S(16), 0) };
                if (inactive != null && Array.IndexOf(inactive, i) >= 0)
                {
                    radio.Enabled = false;
                    radio.AccessibleDescription = WindowWords.NotDecided;
                    _tips.SetToolTip(radio, items[i] + "\n" + WindowWords.NotDecided);
                }
                row.Controls.Add(radio);
            }
            return row;
        }

        private int S(int logical) => DpiScale.ToPixels(logical, _dpi);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        // Windows' own look for its controls in the pack's mode, as B1b takes File Explorer's (TakeExplorerLook): in a dark
        // pack combo boxes DarkMode_CFD and the rest DarkMode_Explorer; in a light pack Explorer; in a contrast theme
        // Windows' own, untouched.
        private void Look(Control root)
        {
            foreach (Control c in Walk(root))
            {
                Control control = c;
                string look = _theme.IsContrast ? null : _theme.IsDark ? (control is ComboBox ? "DarkMode_CFD" : "DarkMode_Explorer") : "Explorer";
                Action apply = () => { try { SetWindowTheme(control.Handle, look, null); control.Invalidate(); } catch (DllNotFoundException) { } };
                if (control.IsHandleCreated) apply(); else control.HandleCreated += (o, e) => apply();
                if (control is ComboBox || control is Button || control is TextBox || control is RadioButton || control is LinkLabel)
                {
                    control.BackColor = _theme.Background;
                    control.ForeColor = _theme.Foreground;
                }
                if (control is LinkLabel link) { link.LinkColor = _theme.Foreground; link.DisabledLinkColor = _theme.InactiveForeground; }
            }
        }

        private static IEnumerable<Control> Walk(Control root)
        {
            foreach (Control child in root.Controls) { yield return child; foreach (Control g in Walk(child)) yield return g; }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>
        /// The approved drawn switch (F3, #181 -7741202976): 36 by 20, Clay's #257DE0 when on. The knob is white on the blue,
        /// white on the light pack's off track, and the pack's background on the dark one's (round 1, MUST 6: 8.31:1, where
        /// white was 1.82:1). In a contrast theme it takes Windows' own: Highlight and HighlightText on, WindowText's outline
        /// and knob off (round 1, MUST 3). Space toggles it, as a check box does; UI Automation reads it as a check button.
        /// </summary>
        internal sealed class Switch : CheckBox
        {
            // MOCK: the owner's blue for Clay's switches (#181 -7741202976); not in Oxygen v0.1's tokens yet, and its dark
            // value is not measured (oxygen buttons.md F3.2): an owner question.
            internal static readonly Color On = Color.FromArgb(0x25, 0x7D, 0xE0);
            private readonly int _dpi;
            private readonly WindowTheme _theme;

            public Switch(bool on, string name, int dpi, WindowTheme theme)
            {
                _dpi = dpi;
                _theme = theme;
                Checked = on;
                AccessibleName = name;
                Appearance = Appearance.Normal;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                int ring = DpiScale.ToPixels(2, dpi);
                Size = new Size(DpiScale.ToPixels(36, dpi) + 2 * ring, DpiScale.ToPixels(20, dpi) + 2 * ring);
                AutoSize = false;
            }

            public override Size GetPreferredSize(Size proposedSize) => Size;

            // Mint takes Supabase's switch, filled in its brand colour when on (round 2, SHOULD 1; Supabase's Switch, bg-brand,
            // to check at the pin); Clay takes the owner's #257DE0.
            internal static Color OnFor(WindowTheme theme)
            {
                if (theme.Name == null || theme.Name.IndexOf("supabase", StringComparison.OrdinalIgnoreCase) < 0) return On;
                var pack = theme.IsDark ? Oxygen.Tokens.PackRegistry.SupabaseDark : Oxygen.Tokens.PackRegistry.SupabaseLight;
                return new Oxygen.Tokens.WinFormsColors(pack.Colors).BrandDefault;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(_theme.Background);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int ring = DpiScale.ToPixels(2, _dpi);
                int w = DpiScale.ToPixels(36, _dpi), h = DpiScale.ToPixels(20, _dpi);
                var track = new RectangleF(ring, ring, w, h);
                float inset = DpiScale.ToPixels(2, _dpi);
                float d = h - 2 * inset;
                float x = Checked ? ring + w - inset - d : ring + inset;
                Color fill, knob;
                if (_theme.IsContrast)
                {
                    fill = Checked ? SystemColors.Highlight : SystemColors.Window;
                    knob = Checked ? SystemColors.HighlightText : SystemColors.WindowText;
                    if (!Enabled) { fill = SystemColors.Window; knob = SystemColors.GrayText; }
                }
                else
                {
                    fill = !Enabled ? _theme.Hover : Checked ? OnFor(_theme) : _theme.MutedForeground;
                    knob = Checked || !_theme.IsDark ? Color.White : _theme.Background;
                }
                using (GraphicsPath path = Shapes.Round(track, h / 2f))
                {
                    using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                    if (_theme.IsContrast && (!Checked || !Enabled))
                        using (var pen = new Pen(Enabled ? SystemColors.WindowText : SystemColors.GrayText, 1)) g.DrawPath(pen, path);
                }
                using (var brush = new SolidBrush(knob)) g.FillEllipse(brush, x, ring + inset, d, d);
                if (Focused && ShowFocusCues)
                    using (GraphicsPath outer = Shapes.Round(new RectangleF(1, 1, Width - 2, Height - 2), Height / 2f))
                    using (var pen = new Pen(_theme.Focus, ring))
                        g.DrawPath(pen, outer);
            }
        }
    }

    internal static class Shapes
    {
        internal static GraphicsPath Round(RectangleF b, float r)
        {
            var path = new GraphicsPath();
            float d = Math.Min(2 * r, Math.Min(b.Width, b.Height));
            path.AddArc(b.Left, b.Top, d, d, 180, 90);
            path.AddArc(b.Right - d, b.Top, d, d, 270, 90);
            path.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
            path.AddArc(b.Left, b.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>
    /// MOCK (#961): the dim over the window while F is open: the window's own picture under black at 40 % (the session's
    /// own value; an open value for stage 6). Drawn, not a layered window, which composes black on a desktop with no DWM
    /// (the capture's hidden desktop, a remote session). It is taken again when the window moves, resizes, changes scale
    /// or changes theme (round 1, MUST 9, SHOULD 5). A press on it does nothing: an owner question.
    /// </summary>
    internal sealed class SettingsScrim : Form
    {
        private Bitmap _shot;

        public SettingsScrim(Control under, int top)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            BackgroundImageLayout = ImageLayout.None;
            AccessibleRole = AccessibleRole.None;
            Shoot(under, top);
        }

        /// <summary>Takes the window's picture below its top row again, and dims it.</summary>
        internal void Shoot(Control under, int top)
        {
            var whole = new Bitmap(Math.Max(1, under.Width), Math.Max(1, under.Height));
            under.DrawToBitmap(whole, new Rectangle(0, 0, whole.Width, whole.Height));
            var shot = whole.Clone(new Rectangle(0, Math.Min(top, whole.Height - 1), whole.Width, Math.Max(1, whole.Height - top)), whole.PixelFormat);
            whole.Dispose();
            using (var g = Graphics.FromImage(shot))
            using (var dim = new SolidBrush(Color.FromArgb(102, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, shot.Width, shot.Height);
            Bitmap old = _shot;
            _shot = shot;
            BackgroundImage = shot;
            old?.Dispose();
            Invalidate();
        }

        protected override bool ShowWithoutActivation => true;

        protected override void Dispose(bool disposing)
        {
            if (disposing) _shot?.Dispose();
            base.Dispose(disposing);
        }
    }
}
