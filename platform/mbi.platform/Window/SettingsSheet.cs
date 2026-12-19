using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using mbi.platform.drawing;
using Label = System.Windows.Forms.Label;
using mbi.platform.hosting;

namespace mbi.platform.window
{
    /// <summary>
    /// MOCK (W-S6 part 5 stage 4, #961; never merges). F, Settings, as Claude draws it (the parts study, oxygen
    /// build_parts_page.py:43-46): a sheet over the window, which dims behind it; F1 a 44-high header with the title and ×;
    /// F2 Search, then the sections in groups split by short lines, the open one a grey pill; F3 rows of a title, a
    /// description and the control at the end. The window's controls stay native (profile §3): a <see cref="TreeView"/>,
    /// <see cref="TextBox"/>, <see cref="RadioButton"/>, <see cref="ComboBox"/> and <see cref="Button"/> FlatStyle.System;
    /// the switch is the approved drawn one (#181 -7741202976).
    /// </summary>
    internal sealed class SettingsSheet : Form
    {
        // Claude's sheet: about 1,026 by 581 in a 1,280 by 672 window (oxygen build_parts_page.py:43): 1,026 wide at most,
        // and 45 above and below (the session's own reading of 581 in 672).
        internal const int MostWidth = 1026;
        internal const int Inset = 45;
        internal const int SideInset = 32;
        internal const int HeaderHeight = 44;
        internal const int NavWidth = 220;
        private const int EM_SETCUEBANNER = 0x1501;

        private readonly WindowTheme _theme;
        private readonly int _dpi;
        private readonly Font _text;
        private readonly Font _small;
        private readonly Font _title;
        private readonly TreeView _nav;
        private readonly TextBox _search;
        private readonly Panel _body;
        private readonly Label _none;
        private readonly Dictionary<string, List<Row>> _sections = new Dictionary<string, List<Row>>(StringComparer.Ordinal);
        private readonly List<Image> _images = new List<Image>();
        private string _open;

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
            _text = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(14, dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            _small = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(13, dpi), FontStyle.Regular, GraphicsUnit.Pixel);
            _title = new Font(SceneRenderer.LabelTypeface, DpiScale.ToPixels(16, dpi), FontStyle.Bold, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            KeyPreview = true;
            Text = "Settings";
            AccessibleName = "Settings";
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            Font = _text;
            Padding = new Padding(1);

            var header = new Panel { Dock = DockStyle.Top, Height = S(HeaderHeight), BackColor = theme.Background, Name = "F1" };
            var title = new Label { Text = "Settings", Font = _title, AutoSize = true, Location = new Point(S(20), S(12)), ForeColor = theme.Foreground };
            var closeStrip = new ToolStrip { Dock = DockStyle.Right, GripStyle = ToolStripGripStyle.Hidden, Renderer = new WindowRenderer(theme, () => _dpi), BackColor = theme.Background, Name = "F1.close" };
            var close = new ToolStripButton { Name = "f1.close", DisplayStyle = ToolStripItemDisplayStyle.Image, ImageScaling = ToolStripItemImageScaling.None, AutoSize = false, Size = new Size(S(28), S(28)), ToolTipText = "Close (Esc)", AccessibleName = "Close" };
            Image x = LucideIcons.Draw("x", theme.IconForeground, dpi);
            _images.Add(x);
            close.Image = x;
            close.Click += (s, e) => Close();
            closeStrip.Items.Add(close);
            closeStrip.Padding = new Padding(0, S(8), S(8), 0);
            header.Controls.Add(title);
            header.Controls.Add(closeStrip);

            var nav = new Panel { Dock = DockStyle.Left, Width = S(NavWidth), BackColor = theme.Background, Padding = new Padding(S(12), S(4), S(8), S(12)), Name = "F2" };
            _search = new TextBox { Dock = DockStyle.Top, Font = _text, Name = "f2.search", AccessibleName = "Search settings", BackColor = theme.Background, ForeColor = theme.Foreground };
            _search.HandleCreated += (s, e) => SendMessage(_search.Handle, EM_SETCUEBANNER, (IntPtr)1, "Search settings");
            _search.TextChanged += (s, e) => Filter(_search.Text);
            _nav = new TreeView
            {
                Dock = DockStyle.Fill, ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, FullRowSelect = true,
                HideSelection = false, BorderStyle = BorderStyle.None, ItemHeight = S(32), Font = _text, Name = "F2.sections",
                BackColor = theme.Background, ForeColor = theme.Foreground, DrawMode = TreeViewDrawMode.OwnerDrawText,
                AccessibleName = "Sections",
            };
            _nav.DrawNode += DrawNode;
            _nav.AfterSelect += (s, e) => { if (e.Node?.Tag is string id) ShowSection(id); };
            var gap = new Panel { Dock = DockStyle.Top, Height = S(8), BackColor = theme.Background };
            nav.Controls.Add(_nav);
            nav.Controls.Add(gap);
            nav.Controls.Add(_search);

            _body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = theme.Background, Padding = new Padding(S(24), S(4), S(24), S(24)), Name = "F3" };
            _none = new Label { AutoSize = true, ForeColor = theme.MutedForeground, Font = _text, Visible = false, Name = "F3.none" };

            Controls.Add(_body);
            Controls.Add(nav);
            Controls.Add(header);

            Build(version);
            FillNav(null);
            ShowSection(section ?? "f2.appearance");
            // The open section's row takes focus, as Claude opens Settings at its section (Esc closes).
            ActiveControl = _nav;
            DarkLook(this);
        }

        /// <summary>Puts the sheet over the window's client area, as Claude centres it.</summary>
        public void Place(Rectangle window)
        {
            int w = Math.Min(S(MostWidth), window.Width - 2 * S(SideInset));
            int h = window.Height - 2 * S(Inset);
            Bounds = new Rectangle(window.Left + (window.Width - w) / 2, window.Top + (window.Height - h) / 2, w, h);
            // The rows are laid again at the sheet's width, so the words wrap in the room it leaves.
            PerformLayout();
            if (_search.Text.Length == 0) ShowSection(_open); else Filter(_search.Text);
        }

        /// <summary>MOCK: the sheet's parts for the gallery's markers, in reading order.</summary>
        internal IEnumerable<Control> Parts()
        {
            foreach (string name in new[] { "F1", "f1.close", "f2.search", "F2.sections", "F3" })
                foreach (Control c in Controls.Find(name, true)) yield return c;
            foreach (Control c in Controls.Find("F3.rows", true))
                foreach (Control row in c.Controls) if (row.AccessibleName != null || row.Name.Length > 0) yield return row;
        }

        /// <summary>Types into Search, as the user does, for the gallery's filtered states.</summary>
        public void SearchFor(string words) => _search.Text = words;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Windows 11's own rounded corners for a top-level window (DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2).
            int round = 2;
            try { DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); return; }
            base.OnKeyDown(e);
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
                _text.Dispose(); _small.Dispose(); _title.Dispose();
            }
            base.Dispose(disposing);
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

        private void FillNav(ICollection<string> only)
        {
            _nav.BeginUpdate();
            _nav.Nodes.Clear();
            bool first = true;
            foreach (string[] group in Groups)
            {
                bool any = false;
                foreach (string entry in group)
                {
                    string[] p = entry.Split('|');
                    if (only != null && !only.Contains(p[0])) continue;
                    if (!any && !first) _nav.Nodes.Add(new TreeNode("") { Tag = "|line", Name = "line" });
                    any = true;
                    var node = new TreeNode(p[1]) { Tag = p[3] == "1" ? p[0] : "|" + p[0], Name = p[0] };
                    if (p[3] != "1") node.ToolTipText = p[1] + "\n" + WindowWords.NotDecided;
                    _nav.Nodes.Add(node);
                }
                if (any) first = false;
            }
            _nav.ShowNodeToolTips = true;
            _nav.EndUpdate();
            foreach (TreeNode node in _nav.Nodes) if (node.Name == _open) _nav.SelectedNode = node;
        }

        private void DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            var g = e.Graphics;
            Rectangle row = new Rectangle(0, e.Bounds.Top, _nav.ClientSize.Width, e.Bounds.Height);
            using (var bg = new SolidBrush(_theme.Background)) g.FillRectangle(bg, row);
            string tag = e.Node.Tag as string ?? "";
            if (tag == "|line")
            {
                // A short line between groups, as Claude splits them.
                int y = row.Top + row.Height / 2;
                using (var pen = new Pen(_theme.Border)) g.DrawLine(pen, row.Left + S(8), y, row.Left + S(40), y);
                return;
            }
            bool active = !tag.StartsWith("|", StringComparison.Ordinal);
            bool open = e.Node.Name == _open;
            if (open)
            {
                // The open section's grey pill (Claude), in the pack's hover fill, rounded 6 (Supabase's rounded-md).
                using (var pill = Shapes.Round(new RectangleF(row.Left, row.Top + S(2), row.Width - 1, row.Height - S(4)), S(6)))
                using (var fill = new SolidBrush(_theme.Hover))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillPath(fill, pill);
                }
            }
            if ((e.State & TreeNodeStates.Focused) != 0 && _nav.Focused) ControlPaint.DrawFocusRectangle(g, row);
            string glyph = GlyphOf(e.Node.Name);
            Color ink = active ? _theme.Foreground : _theme.InactiveForeground;
            int iconSize = S(16);
            if (glyph != null && LucideIcons.Has(glyph))
            {
                using (Bitmap icon = LucideIcons.Draw(glyph, active ? _theme.IconForeground : _theme.IconDisabled, _dpi))
                    g.DrawImage(icon, row.Left + S(8), row.Top + (row.Height - icon.Height) / 2);
            }
            TextRenderer.DrawText(g, e.Node.Text, _text, new Rectangle(row.Left + S(8) + iconSize + S(10), row.Top, row.Width, row.Height), ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static string GlyphOf(string id)
        {
            foreach (string[] group in Groups) foreach (string entry in group) { string[] p = entry.Split('|'); if (p[0] == id) return p[2]; }
            return null;
        }

        private void Build(string version)
        {
            var off = new Func<Control>(() => null);
            Add("f2.appearance", "Look", "The colours the window draws in.", () => Combo(new[] { "Clay", "Mint" }, 0, "Look"));
            Add("f2.appearance", "Theme", "System follows Office's theme.", Theme);
            Add("f2.appearance", "Interface font", "The font of the window's words.", () => Combo(new[] { "Segoe UI" }, 0, "Interface font"), false);
            Add("f2.appearance", "Headings font", "The font of titles and headings.", () => Combo(new[] { "Segoe UI Semibold" }, 0, "Headings font"), false);
            Add("f2.appearance", "Code and log font", "The font of logs and code.", () => Combo(new[] { "Consolas" }, 0, "Code and log font"), false);
            Add("f2.appearance", "Density", "How much space rows and buttons take.", () => Combo(new[] { "Default" }, 0, "Density"), false);
            Add("f2.accessibility", "Motion", "Windows' animation setting always wins.", () => Combo(new[] { "System", "Reduce" }, 0, "Motion"), false);
            Add("f2.accessibility", "Contrast", "Windows' contrast themes always win.", () => Combo(new[] { "System", "More" }, 0, "Contrast"), false);
            Add("f2.accessibility", "Banners", "How long a page's banner stays.", () => Combo(new[] { "Stay until closed", "Close after 8 s" }, 0, "Banners"));
            Add("f2.language", "Language", "The window's own words. Each product translates its own.", Language);
            Add("f2.window", "Sidebar at start", "Show the sidebar when the window opens.", () => new Switch(true, "Sidebar at start", _dpi, _theme));
            Add("f2.window", "Side pane at start", "Open the side pane when the window opens. Each page still names the tab it shows.", () => new Switch(false, "Side pane at start", _dpi, _theme));
            Add("f2.window", "Reset", "Put the window's settings back as they were at install.", () => new Button { Text = "Reset", FlatStyle = FlatStyle.System, AutoSize = true, Font = _text, Name = "f3.reset" });
            Add("f2.about", "Version", "Xadd-in " + version, off);
            Add("f2.about", "Licences", "Lucide icons, ISC. Supabase's design values, Apache 2.0.", () => new LinkLabel { Text = "Show", AutoSize = true, Font = _text, LinkColor = _theme.Foreground, Name = "f3.licences" });
        }

        private void Add(string section, string title, string description, Func<Control> make, bool active = true)
        {
            if (!_sections.TryGetValue(section, out List<Row> rows)) _sections[section] = rows = new List<Row>();
            rows.Add(new Row { Title = title, Description = description, Make = make, Active = active, Section = section });
        }

        private void ShowSection(string id)
        {
            if (id == null || id.StartsWith("|", StringComparison.Ordinal)) return;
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
            if (found.Count == 0)
            {
                _body.Controls.Clear();
                // Supabase's copywriting: say what emptied the list, and what to do.
                _none.Text = "No settings match \u201C" + words + "\u201D. Try another word.";
                _none.Location = new Point(S(24), S(12));
                _none.Visible = true;
                _body.Controls.Add(_none);
                return;
            }
            Lay(found, found.Count == 1 ? "1 setting" : found.Count + " settings");
        }

        private string TitleOf(string id) { foreach (string[] g in Groups) foreach (string e in g) { string[] p = e.Split('|'); if (p[0] == id) return p[1]; } return id; }

        private void Lay(List<Row> rows, string heading)
        {
            _body.SuspendLayout();
            _body.Controls.Clear();
            var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, BackColor = _theme.Background, Name = "F3.rows" };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var head = new Label { Text = heading, Font = _title, AutoSize = true, ForeColor = _theme.Foreground, Margin = new Padding(0, S(8), 0, S(12)) };
            table.Controls.Add(head, 0, 0);
            table.SetColumnSpan(head, 2);
            int r = 1;
            // The words wrap in the room the widest control leaves, so nothing is cut at the window's 600 (#961 stage 4).
            int room = _body.ClientSize.Width - _body.Padding.Horizontal - S(16) - S(220) - SystemInformation.VerticalScrollBarWidth;
            room = Math.Max(S(140), room);
            foreach (Row row in rows)
            {
                var words = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(0, S(10), S(16), S(10)) };
                var t = new Label { Text = row.Title, Font = _text, AutoSize = true, MaximumSize = new Size(room, 0), ForeColor = row.Active ? _theme.Foreground : _theme.InactiveForeground, Location = new Point(0, 0) };
                var d = new Label { Text = row.Description, Font = _small, AutoSize = true, MaximumSize = new Size(Math.Min(S(460), room), 0), ForeColor = row.Active ? _theme.MutedForeground : _theme.InactiveForeground, Location = new Point(0, t.PreferredHeight + S(2)) };
                words.Controls.Add(t);
                words.Controls.Add(d);
                table.Controls.Add(words, 0, r);
                Control control = row.Make();
                if (control != null)
                {
                    control.Enabled = row.Active;
                    control.Anchor = AnchorStyles.Right;
                    control.Margin = new Padding(0, S(10), 0, S(10));
                    if (!row.Active) _tips.SetToolTip(words, row.Title + "\n" + WindowWords.NotDecided);
                    table.Controls.Add(control, 1, r);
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
            DarkLook(table);
            DarkLook(_body);
            _body.ResumeLayout(true);
        }

        private readonly ToolTip _tips = new ToolTip();

        private Control Combo(string[] items, int chosen, string name)
        {
            var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = _text, Width = S(180), AccessibleName = name, FlatStyle = FlatStyle.System };
            box.Items.AddRange(items);
            box.SelectedIndex = chosen;
            return box;
        }

        private Control Theme() => Radios("Theme", new[] { "System", "Light", "Dark" }, 0, null);

        // Language: English, and العربية inactive with its reason until the window's words are translated (point 4).
        private Control Language() => Radios("Language", new[] { "English", "\u0627\u0644\u0639\u0631\u0628\u064A\u0629" }, 0, new[] { 1 });

        private Control Radios(string name, string[] items, int chosen, int[] inactive)
        {
            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, AccessibleName = name, AccessibleRole = AccessibleRole.Grouping, BackColor = _theme.Background };
            for (int i = 0; i < items.Length; i++)
            {
                // FlatStyle.Standard: Windows draws the bullet, and the words take the pack's colour (System's ignore it in dark).
                var radio = new RadioButton { Text = items[i], AutoSize = true, Checked = i == chosen, Font = _text, ForeColor = _theme.Foreground, FlatStyle = FlatStyle.Standard, Margin = new Padding(0, 0, S(16), 0) };
                if (inactive != null && Array.IndexOf(inactive, i) >= 0)
                {
                    radio.Enabled = false;
                    radio.RightToLeft = RightToLeft.Yes;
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

        // Windows' own dark look for its controls in a dark pack, as B1b takes File Explorer's (TakeExplorerLook): combo
        // boxes DarkMode_CFD, the rest DarkMode_Explorer.
        private void DarkLook(Control root)
        {
            if (!_theme.IsDark) return;
            foreach (Control c in Walk(root))
            {
                Control control = c;
                Action apply = () => { try { SetWindowTheme(control.Handle, control is ComboBox ? "DarkMode_CFD" : "DarkMode_Explorer", null); } catch (DllNotFoundException) { } };
                if (control.IsHandleCreated) apply(); else control.HandleCreated += (o, e) => apply();
                if (control is ComboBox || control is Button || control is TextBox) { control.BackColor = _theme.Background; control.ForeColor = _theme.Foreground; }
            }
        }

        private static IEnumerable<Control> Walk(Control root)
        {
            foreach (Control child in root.Controls) { yield return child; foreach (Control g in Walk(child)) yield return g; }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        /// <summary>
        /// The approved drawn switch (F3, #181 -7741202976): 36 by 20, Clay's #257DE0 when on, a white knob; off, the pack's
        /// border as its track. Space toggles it, as a check box does; UI Automation reads it as a check button.
        /// </summary>
        internal sealed class Switch : CheckBox
        {
            // MOCK: the owner's blue for Clay's switches (#181 -7741202976); not in Oxygen v0.1's tokens yet, and its dark
            // value is not measured (oxygen buttons.md F3.2).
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
                Size = new Size(DpiScale.ToPixels(36, dpi) + 4, DpiScale.ToPixels(20, dpi) + 4);
                AutoSize = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(_theme.Background);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int w = DpiScale.ToPixels(36, _dpi), h = DpiScale.ToPixels(20, _dpi);
                var track = new RectangleF(2, 2, w, h);
                // Off: the pack's border as the track (3:1 against the page is checked at stage 5); inactive: the pack's hover.
                Color off = _theme.MutedForeground;
                using (var path = Shapes.Round(track, h / 2f))
                using (var fill = new SolidBrush(Enabled ? (Checked ? On : off) : _theme.Hover))
                    g.FillPath(fill, path);
                float d = h - 4;
                float x = Checked ? 2 + w - 2 - d : 4;
                using (var knob = new SolidBrush(Color.White)) g.FillEllipse(knob, x, 4, d, d);
                if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, new Rectangle(0, 0, Width, Height));
            }
        }
    }

    internal static class Shapes
    {
        internal static System.Drawing.Drawing2D.GraphicsPath Round(RectangleF b, float r)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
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
    /// own value; point for review). Drawn, not a layered window, which composes black on a desktop with no DWM (the
    /// capture's hidden desktop, a remote session).
    /// </summary>
    internal sealed class SettingsScrim : Form
    {
        public SettingsScrim(Control under)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            var shot = new Bitmap(Math.Max(1, under.Width), Math.Max(1, under.Height));
            under.DrawToBitmap(shot, new Rectangle(0, 0, shot.Width, shot.Height));
            using (var g = Graphics.FromImage(shot))
            using (var dim = new SolidBrush(Color.FromArgb(102, 0, 0, 0)))
                g.FillRectangle(dim, 0, 0, shot.Width, shot.Height);
            BackgroundImage = shot;
            BackgroundImageLayout = ImageLayout.None;
            Disposed += (s, e) => shot.Dispose();
        }

        protected override bool ShowWithoutActivation => true;
    }
}
