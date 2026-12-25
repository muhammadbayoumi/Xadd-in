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
    /// B1b: the product's groups, each element in them and the element's pages (the owner's «Two levels», #306
    /// -7705789443: RebarX > Piles > its pages), in a native <see cref="TreeView"/>, so folding, the keyboard, focus,
    /// selection and UI Automation are Windows' own (#181's map, row B1b). A page's row opens the page; a row that holds
    /// rows folds and unfolds them. Each row is drawn as B1a's places are (the owner's findings, #1027): 32 tall, a group's
    /// icon in their icon column and every row's words where theirs start, the same type and colours, the hover and the
    /// open page's fill across the row less B1a's inset, and the focus ring B1a draws; never Windows' highlight. A row that
    /// holds rows shows its fold chevron at its end, and a page's count (<see cref="WindowPage.Count"/>) is a sign there,
    /// 24 wide («علامة في نهاية الصف (مُوصى به)», #181 -7741202976). A page may sit under a section of its element
    /// (<see cref="WindowPage.Section"/>): the element lists a heading row before the first page of each section and a
    /// line row before the first page of no section that follows a page of one; both open nothing (#1096).
    /// UI thread only.
    /// </summary>
    internal sealed class PageTree : TreeView
    {
        // Claude's sidebar rows, measured: 32 tall, the highlight starting 8 in from the edge (oxygen#5 -7483940503).
        internal const int RowHeight = 32;
        internal const int Inset = 8;
        // Supabase's menu text is text-sm, 14 (sidebar.tsx@86c813ec:519), B1a's too (Sidebar.ApplyDpi).
        internal const int TextSize = 14;
        // The sign's count is text-xs, 12, in medium, which the profile draws as semibold (sidebar.tsx@86c813ec:652).
        internal const int SignTextSize = 12;
        // The sign: the owner's 24 wide (#181 -7741202976), 4 in from the fill's end, as Supabase's SidebarMenuBadge sits
        // right-1 inside its menu item (sidebar.tsx@86c813ec:652).
        internal const int SignWidth = 24;
        internal const int SignInset = 4;
        // A page's words sit one step in from its element's, as Supabase indents a sub-menu by 14 (SidebarMenuSub, mx-3.5,
        // sidebar.tsx@86c813ec:705); 16 keeps the step on the icon grid at every DPI.
        private const int IndentSize = 16;

        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private Font _text;
        private Font _signText;
        // A font is kept until the tree goes: a font freed at a DPI change could still be drawn by a paint already queued.
        private readonly List<Font> _fonts = new List<Font>();
        // The icons drawn so far at this DPI and in these colours, by name and colour; freed at a theme or DPI change.
        private readonly Dictionary<string, Bitmap> _icons = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        // The open page's id. Windows selects its row again when the tree gets its handle, as the sidebar first shows; a row
        // raises PageChosen only when it is another page's.
        private string _shown;
        // The row under the pointer, which takes the hover fill as B1a's places do.
        private TreeNode _hot;
        // Where B1a's icons and words start, from the sidebar's own edge: set by the sidebar from where its top block draws
        // them, so the tree's line up with the places' at every DPI (#1027). Zero until B1a has drawn.
        private int _iconLeft;
        private int _textLeft;
        // A fold or an unfold is under way with the tree's redraw paused (OnBeforeExpand, OnBeforeCollapse): one at a time.
        private bool _folding;

        /// <param name="theme">The colours.</param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public PageTree(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            // The whole row is the window's to draw: Windows' highlight is never drawn on it (#1027); selection, focus and
            // folding stay the native tree's.
            DrawMode = TreeViewDrawMode.OwnerDrawAll;
            BorderStyle = BorderStyle.None;
            ShowLines = false;
            ShowRootLines = false;
            ShowPlusMinus = false;
            // A click anywhere on the row is the row's, as a click anywhere on one of B1a's places is the place's.
            FullRowSelect = true;
            HideSelection = false;
            AccessibleName = "Pages";
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>Raised with a page's id when the user picks its row: a click, or Enter or Space on the selected row.</summary>
        public event Action<string> PageChosen;

        /// <summary>
        /// Puts the content's groups, elements and pages in the tree, every group open. A page's section
        /// (<see cref="WindowPage.Section"/>) gives an element's rows their headings: a heading row before the first
        /// page of each section, and a line row before the first page of no section that follows a page of one.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        public void Fill(WindowContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            BeginUpdate();
            try
            {
                _hot = null;
                Nodes.Clear();
                foreach (PageGroup group in content.Groups)
                {
                    if (group.Id.StartsWith("host.")) continue; // MOCK
                    TreeNode groupNode = Nodes.Add(group.Id, group.Title);
                    groupNode.Tag = group;
                    foreach (PageElement element in group.Elements)
                    {
                        TreeNode elementNode = groupNode.Nodes.Add(element.Id, element.Title);
                        elementNode.Tag = element;
                        // The section of the page before this one: none before the element's first page, so a page of a
                        // section there differs from it.
                        string before = null;
                        for (int i = 0; i < element.Pages.Count; i++)
                        {
                            WindowPage page = element.Pages[i];
                            // A heading's and a line's names hold the element and this page's index: never a page's id.
                            string place = element.Id + ":" + i;
                            // A heading row opens a section: before a page whose section is not none and is not the one
                            // before it, told apart by letter, case included. It takes its group row's font and colour.
                            if (page.Section != null && !string.Equals(page.Section, before, StringComparison.Ordinal))
                            {
                                TreeNode heading = elementNode.Nodes.Add("section:" + place, page.Section);
                                heading.Tag = new SectionHeading();
                                heading.NodeFont = groupNode.NodeFont;
                                heading.ForeColor = groupNode.ForeColor;
                            }
                            // A line row ends the sections: before a page of no section that follows a page of one.
                            if (page.Section == null && before != null)
                                elementNode.Nodes.Add("line:" + place, string.Empty).Tag = new SectionLine();
                            elementNode.Nodes.Add(page.Id, page.Title).Tag = page;
                            before = page.Section;
                        }
                    }
                }
                ExpandAll();
                foreach (TreeNode n in Nodes) if (n.Name.StartsWith("fold.")) n.Collapse(); // MOCK
            }
            finally
            {
                EndUpdate();
            }
        }

        /// <summary>Shows a page's row as the open page's, without raising <see cref="PageChosen"/>; null selects none.</summary>
        public void ShowOpen(string pageId)
        {
            TreeNode node = pageId == null ? null : Find(pageId);
            _shown = node == null ? null : pageId;
            if (SelectedNode != node) SelectedNode = node;
            Invalidate();
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            FreeIcons();
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _text = new Font(SceneRenderer.LabelTypeface, Scale(TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            _signText = new Font(SceneRenderer.LabelTypeface, Scale(SignTextSize), FontStyle.Bold, GraphicsUnit.Pixel);
            _fonts.Add(_text);
            _fonts.Add(_signText);
            Font = _text;
            ItemHeight = Scale(RowHeight);
            Indent = Scale(IndentSize);
            FreeIcons();
            Invalidate();
        }

        /// <summary>
        /// Where B1a's icons start, in pixels from the tree's left edge, as B1a draws them; the icon column lines up with
        /// them. Until B1a has drawn, the fill's inset in from the fill's start.
        /// </summary>
        internal int IconLeft
        {
            get => _iconLeft > 0 ? _iconLeft : Scale(Inset + Inset);
            set
            {
                if (_iconLeft == value) return;
                _iconLeft = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Where B1a's words' box starts, in pixels from the tree's left edge, as B1a draws it with the strip's text format;
        /// the tree's words start there in the same format. Until B1a has drawn, the icon column's end and Supabase's gap-2
        /// (sidebar.tsx@86c813ec:509).
        /// </summary>
        internal int TextLeft
        {
            get => _textLeft > 0 ? _textLeft : IconLeft + Scale(LucideIcons.Size + 8);
            set
            {
                if (_textLeft == value) return;
                _textLeft = value;
                Invalidate();
            }
        }

        /// <summary>
        /// The row of a page, a group or an element by its id, or null. A section's heading and its line are never the
        /// answer, whatever id is asked for: their names are no page's id, and where a page carries one all the same,
        /// its own row is found.
        /// </summary>
        internal TreeNode Find(string id)
        {
            foreach (TreeNode node in Nodes.Find(id, true))
                if (!IsSectionRow(node)) return node;
            return null;
        }

        // Whether a row is a section's heading or the line that ends the sections: such a row holds no page, no group
        // and no element, so no id finds it and it is never the open page's.
        private static bool IsSectionRow(TreeNode node) => node.Tag is SectionHeading || node.Tag is SectionLine;

        /// <summary>The part of a row its fill covers: the row less B1a's inset on both sides, as B1a's places span theirs.</summary>
        internal Rectangle FillBox(Rectangle row) =>
            Rectangle.FromLTRB(row.Left + Scale(Inset), row.Top, Math.Max(row.Left + Scale(Inset), row.Right - Scale(Inset)), row.Bottom);

        /// <summary>The icon column: a 16 box where B1a's icons sit (<see cref="IconLeft"/>), in the row's middle.</summary>
        internal Rectangle IconBox(Rectangle row)
        {
            int size = Scale(LucideIcons.Size);
            return new Rectangle(row.Left + IconLeft, row.Top + (row.Height - size) / 2, size, size);
        }

        /// <summary>The fold chevron's box: a 16 box as far in from the fill's end as the icon column is from its start.</summary>
        internal Rectangle ChevronBox(Rectangle row)
        {
            int size = Scale(LucideIcons.Size);
            Rectangle fill = FillBox(row);
            int inset = Math.Max(0, IconLeft - (fill.Left - row.Left));
            return new Rectangle(fill.Right - inset - size, row.Top + (row.Height - size) / 2, size, size);
        }

        /// <summary>The box a row's sign is drawn in: <see cref="SignWidth"/> wide, <see cref="SignInset"/> from the fill's end.</summary>
        internal Rectangle SignBox(Rectangle row)
        {
            Rectangle fill = FillBox(row);
            return new Rectangle(fill.Right - Scale(SignInset) - Scale(SignWidth), row.Top, Scale(SignWidth), row.Height);
        }

        /// <summary>
        /// The line a line row draws (<see cref="WindowPage.Section"/>): 1 logical pixel high at the tree's DPI, across
        /// the row, at the row's vertical middle.
        /// </summary>
        internal Rectangle LineBox(Rectangle row) =>
            new Rectangle(row.Left, row.Top + (row.Height - Scale(1)) / 2, row.Width, Scale(1));

        /// <summary>
        /// Where a row's words start: a group's and an element's where B1a's do, a page's, and a section heading's
        /// beside it, one step further in.
        /// </summary>
        internal int WordsLeft(TreeNode node) => TextLeft + (node != null && node.Level >= 2 ? Scale(IndentSize) * (node.Level - 1) : 0);

        /// <summary>
        /// A row's fill: the window's hover fill on the open page's row and on the row under the pointer, as B1a's places
        /// take it; none on any other row. Windows' highlight is never one (#1027).
        /// </summary>
        internal Color? RowFill(bool open, bool hot) => open || hot ? _theme.Hover : (Color?)null;

        /// <summary>
        /// Whether the row is the open page's, which keeps its mark wherever the selection goes. A row that holds no
        /// page is never one, whatever its name.
        /// </summary>
        internal bool IsOpenRow(TreeNode node) =>
            _shown != null && node != null && node.Name == _shown && node.Tag is WindowPage;

        /// <summary>The row under the pointer, or null.</summary>
        internal TreeNode HotRow => _hot;

        /// <summary>The sign a row draws at its end: the page's count, or null where it has none.</summary>
        internal static string SignOf(TreeNode node)
        {
            var page = node?.Tag as WindowPage;
            return page?.Count?.ToString(System.Globalization.CultureInfo.CurrentCulture);
        }

        /// <summary>The icon a row shows in the icon column: its group's, or null.</summary>
        internal static string GlyphOf(TreeNode node)
        {
            string glyph = (node?.Tag as PageGroup)?.Glyph;
            return LucideIcons.Has(glyph) ? glyph : null;
        }

        // Microsoft, "Tree-View Extended Styles" (learn.microsoft.com/windows/win32/controls/tree-view-extended-styles):
        // TVM_SETEXTENDEDSTYLE takes the styles it sets in wParam and their values in lParam; TVS_EX_DOUBLEBUFFER paints the
        // tree through a double buffer, so a repaint no longer erases it on screen first.
        private const int TvmSetExtendedStyle = 0x1100 + 44; // TVM_SETEXTENDEDSTYLE
        internal const int TvsExDoubleBuffer = 0x0004; // TVS_EX_DOUBLEBUFFER

        /// <summary>
        /// Asks the native tree for <see cref="TvsExDoubleBuffer"/> as it gets its handle: the tree had no double buffering,
        /// so every repaint first erased the whole tree (#1126). WinForms' own <c>DoubleBuffered</c> property does not set
        /// this style (#1126's probe E). The message goes by WinForms' own managed <c>DefWndProc</c>, with no native call of
        /// the platform's (guard G13).
        /// </summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Message m = Message.Create(Handle, TvmSetExtendedStyle, (IntPtr)TvsExDoubleBuffer, (IntPtr)TvsExDoubleBuffer);
            DefWndProc(ref m);
        }

        // A pick opens a page; the arrow keys only move to a row, and Enter or Space opens it, as NavigationView's items
        // are invoked [NV]: moving through the tree opens nothing, so it never makes a body on the way or closes the
        // sidebar over the page before the user reaches the row (#872's gate, architecture MUST-1, quality SHOULD-1).
        // A click opens the page it lands on through OnNodeMouseClick, which Windows raises on the row the keyboard left
        // selected too, where it reports no selection change (#872 round 1, quality SHOULD-1). A selection made by code,
        // as UI Automation's Select makes it for a screen reader, is a pick.
        protected override void OnAfterSelect(TreeViewEventArgs e)
        {
            base.OnAfterSelect(e);
            if (e.Action == TreeViewAction.Unknown) Choose(e.Node);
            Invalidate();
        }

        // A click anywhere on a row (FullRowSelect): a page's opens it, a row that holds rows folds or unfolds them, as
        // Supabase's collapsible menu button is the whole row and APG's disclosure button toggles on a press
        // (w3c/aria-practices@f14b2490, disclosure-pattern.html:42-50; oxygen#5 -7483940503).
        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            base.OnNodeMouseClick(e);
            if (e.Button != MouseButtons.Left || e.Node == null) return;
            if (e.Node.Nodes.Count > 0) e.Node.Toggle();
            else Choose(e.Node);
        }

        // A double-click is two presses: the first already folded the row above, so Windows' own toggle on NM_DBLCLK would
        // fold it back and leave the row where it started (#1038's gate, code quality SHOULD-1). A nonzero answer to the
        // reflected NM_DBLCLK tells the tree to skip its default processing; WinForms raises NodeMouseDoubleClick apart, from
        // WM_LBUTTONDBLCLK, so nothing else is lost.
        protected override void WndProc(ref Message m)
        {
            if (IsDoubleClickNotice(m))
            {
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        private const int ReflectedNotify = 0x2000 + 0x004E; // WM_REFLECT + WM_NOTIFY
        private const int DoubleClickCode = -3; // NM_DBLCLK

        // NMHDR is { HWND hwndFrom; UINT_PTR idFrom; UINT code; }: the code sits after two pointer-sized fields.
        internal static bool IsDoubleClickNotice(Message m) =>
            m.Msg == ReflectedNotify && m.LParam != IntPtr.Zero
            && System.Runtime.InteropServices.Marshal.ReadInt32(m.LParam, 2 * IntPtr.Size) == DoubleClickCode;

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Modifiers != Keys.None || (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space)) return;
            TreeNode node = SelectedNode;
            if (node == null) return;
            // Enter or Space on a row that holds rows folds or unfolds it (APG's disclosure, as above); on a page's, opens it.
            if (node.Nodes.Count > 0) node.Toggle();
            else if (node.Tag is WindowPage) Choose(node);
            else return;
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        // Every fold and unfold pauses the tree's redraw until it is done, whoever starts it: a click, Enter or Space
        // (Toggle) or Windows' own keys. Windows' tree animates a fold in many erase steps, which flicker (#1126); with the
        // redraw paused, the fold is drawn once, as the pause ends. The pause is one at a time: a Before raised inside a
        // fold adds none, and the After that comes first ends it. Fill and ExpandAll pause on their own account, and WinForms
        // counts a pause inside a pause.
        protected override void OnBeforeExpand(TreeViewCancelEventArgs e)
        {
            base.OnBeforeExpand(e);
            if (!e.Cancel && !_folding && e.Node != null && e.Node.Nodes.Count > 0)
            {
                _folding = true;
                BeginUpdate();
            }
        }

        protected override void OnBeforeCollapse(TreeViewCancelEventArgs e)
        {
            base.OnBeforeCollapse(e);
            if (!e.Cancel && !_folding && e.Node != null && e.Node.Nodes.Count > 0)
            {
                _folding = true;
                BeginUpdate();
            }
        }

        protected override void OnAfterExpand(TreeViewEventArgs e)
        {
            base.OnAfterExpand(e);
            if (_folding)
            {
                _folding = false;
                EndUpdate();
            }
        }

        protected override void OnAfterCollapse(TreeViewEventArgs e)
        {
            base.OnAfterCollapse(e);
            if (_folding)
            {
                _folding = false;
                EndUpdate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHot(GetNodeAt(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHot(null);
        }

        protected override void OnEnter(EventArgs e)
        {
            base.OnEnter(e);
            Invalidate();
        }

        // The keyboard may leave the selection on a row it only passed; the tree then selects the open page's row again,
        // while it shows: selecting a row inside a folded group would unfold it (#872 round 1, quality SHOULD-2).
        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            TreeNode open = _shown == null ? null : Find(_shown);
            if (open != null && Unfolded(open)) ShowOpen(_shown);
            Invalidate();
        }

        internal void SetHot(TreeNode node)
        {
            if (node == _hot) return;
            TreeNode old = _hot;
            _hot = node;
            InvalidateRow(old);
            InvalidateRow(node);
        }

        private void InvalidateRow(TreeNode node)
        {
            if (node == null || node.TreeView != this) return;
            Invalidate(new Rectangle(0, node.Bounds.Top, ClientSize.Width, ItemHeight));
        }

        private static bool Unfolded(TreeNode node)
        {
            for (TreeNode parent = node.Parent; parent != null; parent = parent.Parent)
                if (!parent.IsExpanded) return false;
            return true;
        }

        private void Choose(TreeNode node)
        {
            var page = node?.Tag as WindowPage;
            if (page != null && page.Id != _shown) PageChosen?.Invoke(page.Id);
        }

        protected override void OnDrawNode(DrawTreeNodeEventArgs e)
        {
            base.OnDrawNode(e);
            if (e.Node == null || e.Bounds.IsEmpty) return;
            bool selected = (e.State & TreeNodeStates.Selected) != 0;
            DrawRow(e.Graphics, e.Node, e.Bounds.Top, ShowsRing(selected, Focused, ShowFocusCues));
        }

        /// <summary>
        /// Whether a row shows B1a's focus ring: the selected row, while the tree has the keyboard focus and Windows shows
        /// focus cues (WindowRenderer.DrawFocus; WCAG 2.2, 2.4.7).
        /// </summary>
        internal static bool ShowsRing(bool selected, bool focused, bool cues) => selected && focused && cues;

        /// <summary>
        /// Draws one row at <paramref name="top"/>: the ground, the fill on the open page's row and the row under the pointer,
        /// a group's icon, the fold chevron or the count sign at the end, the words, and the focus ring when
        /// <paramref name="ring"/> says so. A line row draws the ground and its line (<see cref="LineBox"/>) only.
        /// <see cref="OnDrawNode"/> draws every row through it; the tests draw a row the same way.
        /// </summary>
        internal void DrawRow(Graphics graphics, TreeNode node, int top, bool ring)
        {
            Rectangle row = new Rectangle(0, top, ClientSize.Width, ItemHeight);
            Color? fill = RowFill(IsOpenRow(node), node == _hot);
            Color fore = fill.HasValue ? _theme.HoverForeground : _theme.Foreground;
            Color icon = fill.HasValue ? _theme.IconHover : _theme.IconForeground;
            Rectangle box = FillBox(row);

            using (var ground = new SolidBrush(_theme.Background)) graphics.FillRectangle(ground, row);
            // A line row is the ground and its line, nothing else: no fill, no words, no sign and no focus ring, even
            // where the selection is on it (#1096).
            if (node.Tag is SectionLine)
            {
                using (var border = new SolidBrush(_theme.Border)) graphics.FillRectangle(border, LineBox(row));
                return;
            }
            if (fill.HasValue)
                using (var brush = new SolidBrush(fill.Value)) graphics.FillRectangle(brush, box);

            string glyph = GlyphOf(node);
            if (glyph != null) graphics.DrawImage(Icon(glyph, icon), IconBox(row));

            // The end of the row: the fold chevron where the row holds rows, the sign where a page has a count.
            int end = box.Right;
            if (node.Nodes.Count > 0)
            {
                Rectangle chevron = ChevronBox(row);
                graphics.DrawImage(Icon(node.IsExpanded ? "chevron-down" : "chevron-right", icon), chevron);
                end = chevron.Left;
            }
            string sign = SignOf(node);
            if (sign != null)
            {
                Rectangle signBox = SignBox(row);
                TextRenderer.DrawText(graphics, sign, _signText, signBox, fore,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                end = signBox.Left;
            }

            int left = WordsLeft(node);
            var words = new Rectangle(left, row.Top, Math.Max(0, end - left), row.Height);
            // B1a's words' format (ToolStrip's: left, centred, with TextRenderer's own padding), cut with an ellipsis.
            TextRenderer.DrawText(graphics, node.Text, Font, words, fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.SingleLine);

            // Keyboard focus: B1a's ring, 2 DIP in the pack's ring role round the fill's box (WindowRenderer.DrawFocus).
            if (ring)
            {
                int width = Math.Max(1, Scale(2));
                using (var pen = new Pen(_theme.Focus, width) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                    graphics.DrawRectangle(pen, box);
            }
        }

        private Bitmap Icon(string name, Color colour)
        {
            string key = name + "|" + colour.ToArgb().ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!_icons.TryGetValue(key, out Bitmap image))
            {
                image = LucideIcons.Draw(name, colour, _dpi);
                _icons[key] = image;
            }
            return image;
        }

        private void FreeIcons()
        {
            foreach (Bitmap image in _icons.Values) image.Dispose();
            _icons.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                FreeIcons();
                foreach (Font font in _fonts) font.Dispose();
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);

        // The tag of a section's heading row (<see cref="WindowPage.Section"/>): the row shows the section's words,
        // and opens nothing and has no sign, since Choose and SignOf read a page's tag.
        private sealed class SectionHeading
        {
        }

        // The tag of the line row before the first page of no section that follows a page of one. DrawRow draws the row
        // as that one line, and nothing else.
        private sealed class SectionLine
        {
        }
    }
}
