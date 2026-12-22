using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using mbi.platform.drawing;
using mbi.platform.hosting;
using mbi.window.core;

namespace mbi.platform.window
{
    /// <summary>
    /// B's content (W-S6 part 2b, #807), in the sidebar's place: B1a, the top block, a vertical native
    /// <see cref="ToolStrip"/> coloured through <see cref="WindowRenderer"/> (#181's map, row B1a), and under it B1b, the
    /// product's pages (<see cref="PageTree"/>). B1a holds the part's places as the button list holds them (#267): New,
    /// Search, Projects, Artifacts and Plugins, whose use is not decided, and More, which shows the items that do not fit
    /// (the window study, oxygen#7 buttons.md) and has none to show yet; each is drawn in its place's state with its
    /// reason (<see cref="SlotLook"/>). At its foot, under a 1-px line, B2, the account button (<see cref="AccountButton"/>,
    /// part 2c). With its icons only (48 wide) B1a shows its icons, B2 its avatar, and B1b is not shown, as NavigationView's
    /// compact pane shows only what has an icon [NV]. UI thread only.
    /// </summary>
    internal sealed class Sidebar : Control
    {
        // Claude's sidebar rows, measured: 32 tall, the highlight starting 8 in from the edge (oxygen#5 -7483940503); B1b's
        // rows take the same.
        private const int Inset = PageTree.Inset;
        // Supabase's sidebar header has p-2, 8, round it (sidebar.tsx@86c813ec:356).
        private const int BlockPad = 8;

        private readonly ToolStrip _b1a;
        private readonly PageTree _b1b;
        private readonly ToolStrip _b2;
        private readonly Control _footLine;
        private readonly AccountButton _account;
        private ShellViewInfo _info;
        private readonly Dictionary<ToolStripItem, ButtonSlot> _slots = new Dictionary<ToolStripItem, ButtonSlot>();
        private readonly List<Image> _images = new List<Image>();
        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private bool _compact;
        // A font is kept until the sidebar goes: the strip's items and More's drop-down measure with the font they took,
        // so one freed at a DPI change would be measured after it is gone. A DPI change makes one more.
        private readonly List<Font> _fonts = new List<Font>();

        /// <param name="theme">The colours.</param>
        /// <param name="b1a">The window's part B1a, whose places the top block draws.</param>
        /// <param name="b2">The window's part B2, whose one place the account button holds.</param>
        /// <exception cref="ArgumentNullException">Any argument is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="b1a"/> is not the part B1a, or <paramref name="b2"/> not B2.</exception>
        public Sidebar(WindowTheme theme, ButtonPart b1a, ButtonPart b2)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            if (b1a == null) throw new ArgumentNullException(nameof(b1a));
            if (b2 == null) throw new ArgumentNullException(nameof(b2));
            if (b1a.Code != "B1a") throw new ArgumentException("The sidebar's top block holds the part B1a, not '" + b1a.Code + "'.", nameof(b1a));
            if (b2.Code != "B2") throw new ArgumentException("The sidebar's foot holds the part B2, not '" + b2.Code + "'.", nameof(b2));
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "Navigation pane";

            _b1a = new ToolStrip
            {
                Name = "B1a",
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow,
                AccessibleName = "Top block",
                ShowItemToolTips = true,
            };
            foreach (ButtonSlot slot in b1a.Places)
            {
                // More is a drop-down: it lists the items that do not fit, once there are any.
                ToolStripItem item = slot.Id == WindowButtons.SidebarMoreId
                    ? new ToolStripDropDownButton { ShowDropDownArrow = false }
                    : (ToolStripItem)new ToolStripButton();
                item.Name = slot.Id;
                item.AutoSize = false;
                item.ImageScaling = ToolStripItemImageScaling.None;
                item.AutoToolTip = false;
                item.TextImageRelation = TextImageRelation.ImageBeforeText;
                item.ImageAlign = ContentAlignment.MiddleLeft;
                item.TextAlign = ContentAlignment.MiddleLeft;
                ButtonSlot pressed = slot;
                item.Click += (s, e) => SlotPress.Press((ToolStripItem)s, pressed);
                _slots[item] = slot;
                _b1a.Items.Add(item);
            }

            _b1b = new PageTree(theme) { Dock = DockStyle.Fill };

            _account = new AccountButton(b2.Places[0]);
            _b2 = new ToolStrip
            {
                Name = "B2",
                Dock = DockStyle.Bottom,
                GripStyle = ToolStripGripStyle.Hidden,
                CanOverflow = false,
                AutoSize = false,
                LayoutStyle = ToolStripLayoutStyle.VerticalStackWithOverflow,
                AccessibleName = "Account",
                ShowItemToolTips = true,
            };
            _b2.Items.Add(_account);
            _footLine = new Control { Name = "B2 line", Dock = DockStyle.Bottom, TabStop = false };

            // Fill first, then the edges: WinForms docks the last added first, so B2 sits at the foot and its line above it.
            Controls.Add(_b1b);
            Controls.Add(_footLine);
            Controls.Add(_b2);
            Controls.Add(_b1a);
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>B1a, the top block.</summary>
        public ToolStrip TopBlock => _b1a;

        /// <summary>B1b, the product's pages.</summary>
        public PageTree Pages => _b1b;

        /// <summary>B2, the strip at the foot that holds the account button.</summary>
        public ToolStrip Foot => _b2;

        /// <summary>B2's account button.</summary>
        internal AccountButton Account => _account;

        /// <summary>Shows who is signed in, or the product, from the window's names at the open or the redraw.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="info"/> is null.</exception>
        public void ShowAccount(ShellViewInfo info)
        {
            _info = info ?? throw new ArgumentNullException(nameof(info));
            DrawItems();
        }

        /// <summary>Whether the sidebar shows its icons only (<see cref="WidthShare.SidebarCompact"/>).</summary>
        public bool Compact => _compact;

        /// <summary>Shows the sidebar open, or with its icons only.</summary>
        public void SetCompact(bool compact)
        {
            if (_compact == compact) return;
            _compact = compact;
            _b1b.Visible = !compact;
            DrawItems();
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            _b1a.BackColor = theme.Background;
            var top = new WindowRenderer(theme, () => _dpi);
            // B1b's rows line up with B1a's places where WinForms actually draws their icons and words, which is not where
            // the places' padding asks (#1027): the tree follows the places, whatever lays them out.
            top.IconPlaced += (item, left) => { if (!_compact) _b1b.IconLeft = left; };
            top.WordsPlaced += (item, left) => { if (!_compact) _b1b.TextLeft = left; };
            _b1a.Renderer = top;
            _b2.BackColor = theme.Background;
            _b2.Renderer = new WindowRenderer(theme, () => _dpi);
            _footLine.BackColor = theme.Border;
            _b1b.ApplyTheme(theme);
            DrawItems();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            var text = new Font(SceneRenderer.LabelTypeface, Scale(PageTree.TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            _fonts.Add(text);
            _b1a.Font = text;
            _b2.Font = text;
            _b1b.ApplyDpi(_dpi);
            DrawItems();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            SizeItems();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Image image in _images) image.Dispose();
                _images.Clear();
                foreach (Font font in _fonts) font.Dispose();
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }

        // Puts each place's state, words and icon at the DPI (SlotLook), its words shown beside its icon while the sidebar is
        // open. The old icons are freed once the new ones are in place.
        private void DrawItems()
        {
            var previous = new List<Image>(_images);
            _images.Clear();
            foreach (KeyValuePair<ToolStripItem, ButtonSlot> pair in _slots)
            {
                ToolStripItem item = pair.Key;
                _images.Add(SlotLook.Put(item, pair.Value, WindowWords.Of(pair.Value.Id), _theme, _dpi));
                item.Text = item.AccessibleName;
                item.DisplayStyle = _compact ? ToolStripItemDisplayStyle.Image : ToolStripItemDisplayStyle.ImageAndText;
                item.ImageAlign = _compact ? ContentAlignment.MiddleCenter : ContentAlignment.MiddleLeft;
            }
            _images.Add(_account.Put(_info, _compact, _theme, _dpi));
            // A strip that is a tab stop can be selected, so Tab and F6 would stop on a block where nothing acts: it is one
            // only while an item of it acts (#824's Takes).
            _b1a.TabStop = WindowView.FirstActing(_b1a) != null;
            _b2.TabStop = WindowView.FirstActing(_b2) != null;
            SizeItems();
            Invalidate(true);
            foreach (Image old in previous) old.Dispose();
        }

        // Each row is 32 tall and spans the block less its inset on both sides; the block is as tall as its rows.
        private void SizeItems()
        {
            int row = Scale(PageTree.RowHeight);
            int inset = Scale(Inset);
            int pad = Scale(BlockPad);
            int width = Math.Max(row, ClientSize.Width - Padding.Horizontal - 2 * inset);
            int shown = 0;
            foreach (ToolStripItem item in _b1a.Items)
            {
                item.Size = new Size(_compact ? row : width, row);
                item.Margin = new Padding(inset, 0, inset, 0);
                item.Padding = _compact ? Padding.Empty : new Padding(inset, 0, 0, 0);
                if (item.Available) shown++;
            }
            _b1a.Padding = new Padding(0, pad, 0, pad);
            _b1a.Height = shown * row + 2 * pad;
            _b1a.PerformLayout();

            // B2: one 32 row in the foot, inset as B1a's rows, its ⌄ as far in from the end as its avatar from the start. The
            // foot and its line are as tall as E, the status line under the page, and its line is E's: the two lines meet in one
            // across the window (the owner's finding, #1027). Claude's account row measured 44 (oxygen#5 -7483940503), but
            // its window has no status line beside it.
            int foot = Math.Max(row, Scale(WindowSizes.StatusLineHeight) - 1);
            _account.Size = new Size(_compact ? row : width, row);
            _account.Margin = new Padding(inset, 0, inset, 0);
            _account.Padding = _compact ? Padding.Empty : new Padding(inset, 0, inset, 0);
            int gap = (foot - row) / 2;
            _b2.Padding = new Padding(0, gap, 0, foot - row - gap);
            _b2.Height = foot;
            // One physical pixel at every scale, as the places' edges are (WidthRoot; Claude's line measured 1 at 150 %).
            _footLine.Height = 1;
            _b2.PerformLayout();
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);
    }
}
