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
    /// -7705789443: RebarX > Piles > its pages), in a native <see cref="TreeView"/>, so folding, the expand glyph, the
    /// keyboard and focus are Windows' own (#181's map, row B1b). A page's row opens the page. The count a page gives
    /// (<see cref="WindowPage.Count"/>) is a sign at the row's end, 24 wide: the one owner-drawn part, through
    /// <see cref="TreeViewDrawMode.OwnerDrawText"/>, which the owner approved («علامة في نهاية الصف (مُوصى به)», #181
    /// -7741202976; profile section 3). Only the label and the sign are drawn here; the row and its glyph stay native.
    /// UI thread only.
    /// </summary>
    internal sealed class PageTree : TreeView
    {
        // Claude's sidebar rows, measured: 32 tall (oxygen#5 -7483940503).
        internal const int RowHeight = 32;
        // Supabase's menu text is text-sm, 14; a group's label text-xs, 12, in medium, which the profile draws as
        // semibold (sidebar.tsx@86c813ec:435 and 509; profile section 3, the type).
        internal const int TextSize = 14;
        internal const int GroupTextSize = 12;
        // The sign: the owner's 24 wide (#181 -7741202976), 4 in from the row's end, as Supabase's SidebarMenuBadge sits
        // right-1, its count text-xs in medium (sidebar.tsx@86c813ec:652).
        internal const int SignWidth = 24;
        internal const int SignInset = 4;
        // Supabase indents a sub-menu by 14 (SidebarMenuSub, mx-3.5); 16 keeps the expand glyph's box whole at every DPI.
        private const int IndentSize = 16;

        private WindowTheme _theme;
        private int _dpi = DpiScale.Default;
        private Font _text;
        private Font _groupText;
        private Font _signText;
        // A font is kept until the tree goes: a node keeps the font it took, so one freed at a DPI change would be drawn after
        // it is gone. A DPI change makes three more.
        private readonly List<Font> _fonts = new List<Font>();
        // The open page's id. Windows selects its row again when the tree gets its handle, as the sidebar first shows; a row
        // raises PageChosen only when it is another page's.
        private string _shown;

        /// <param name="theme">The colours.</param>
        /// <exception cref="ArgumentNullException"><paramref name="theme"/> is null.</exception>
        public PageTree(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            DrawMode = TreeViewDrawMode.OwnerDrawText;
            BorderStyle = BorderStyle.None;
            ShowLines = false;
            ShowRootLines = true;
            ShowPlusMinus = true;
            FullRowSelect = false;
            HideSelection = false;
            AccessibleName = "Pages";
            ApplyTheme(theme);
            ApplyDpi(DpiScale.Default);
        }

        /// <summary>Raised with a page's id when the user picks its row: a click, or Enter or Space on the selected row.</summary>
        public event Action<string> PageChosen;

        /// <summary>Puts the content's groups, elements and pages in the tree, every group open.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="content"/> is null.</exception>
        public void Fill(WindowContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            BeginUpdate();
            try
            {
                Nodes.Clear();
                foreach (PageGroup group in content.Groups)
                {
                    TreeNode groupNode = Nodes.Add(group.Id, group.Title);
                    groupNode.Tag = group;
                    groupNode.NodeFont = _groupText;
                    groupNode.ForeColor = _theme.MutedForeground;
                    foreach (PageElement element in group.Elements)
                    {
                        TreeNode elementNode = groupNode.Nodes.Add(element.Id, element.Title);
                        elementNode.Tag = element;
                        foreach (WindowPage page in element.Pages)
                            elementNode.Nodes.Add(page.Id, page.Title).Tag = page;
                    }
                }
                ExpandAll();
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
        }

        public void ApplyTheme(WindowTheme theme)
        {
            _theme = theme ?? throw new ArgumentNullException(nameof(theme));
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            foreach (TreeNode group in Nodes) group.ForeColor = theme.MutedForeground;
            Invalidate();
        }

        public void ApplyDpi(int dpi)
        {
            _dpi = dpi <= 0 ? DpiScale.Default : dpi;
            _text = new Font(SceneRenderer.LabelTypeface, Scale(TextSize), FontStyle.Regular, GraphicsUnit.Pixel);
            _groupText = new Font(SceneRenderer.LabelTypeface, Scale(GroupTextSize), FontStyle.Bold, GraphicsUnit.Pixel);
            _signText = new Font(SceneRenderer.LabelTypeface, Scale(GroupTextSize), FontStyle.Bold, GraphicsUnit.Pixel);
            _fonts.Add(_text);
            _fonts.Add(_groupText);
            _fonts.Add(_signText);
            Font = _text;
            foreach (TreeNode group in Nodes) group.NodeFont = _groupText;
            ItemHeight = Scale(RowHeight);
            Indent = Scale(IndentSize);
        }

        /// <summary>The row of a page, a group or an element by its id, or null.</summary>
        internal TreeNode Find(string id)
        {
            TreeNode[] found = Nodes.Find(id, true);
            return found.Length == 0 ? null : found[0];
        }

        /// <summary>The box a row's sign is drawn in: <see cref="SignWidth"/> wide, <see cref="SignInset"/> from the row's end.</summary>
        internal Rectangle SignBox(Rectangle row) =>
            new Rectangle(row.Right - Scale(SignInset) - Scale(SignWidth), row.Top, Scale(SignWidth), row.Height);

        /// <summary>
        /// The fill under a row's label: Windows' highlight on the selected row while the tree has the focus, the hover fill
        /// on the open page's row otherwise, and none on any other row.
        /// </summary>
        internal Color? LabelFill(bool selectedWithFocus, bool open)
        {
            if (selectedWithFocus) return SystemColors.Highlight;
            if (open) return _theme.Hover;
            return null;
        }

        /// <summary>Whether the row is the open page's, which keeps its mark wherever the selection goes.</summary>
        internal bool IsOpenRow(TreeNode node) => _shown != null && node != null && node.Name == _shown;

        /// <summary>The sign a row draws at its end: the page's count, or null where it has none.</summary>
        internal static string SignOf(TreeNode node)
        {
            var page = node?.Tag as WindowPage;
            return page?.Count?.ToString(System.Globalization.CultureInfo.CurrentCulture);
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
        }

        protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
        {
            base.OnNodeMouseClick(e);
            // On the row's words only: a click on its fold glyph folds the row and opens nothing.
            if (e.Button == MouseButtons.Left && e.Node != null && e.Node.Bounds.Contains(e.Location)) Choose(e.Node);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled || e.Modifiers != Keys.None || (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space)) return;
            if (!(SelectedNode?.Tag is WindowPage)) return;
            Choose(SelectedNode);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        // The keyboard may leave the selection on a row it only passed; the tree then selects the open page's row again,
        // while it shows: selecting a row inside a folded group would unfold it (#872 round 1, quality SHOULD-2).
        protected override void OnLeave(EventArgs e)
        {
            base.OnLeave(e);
            TreeNode open = _shown == null ? null : Find(_shown);
            if (open != null && Unfolded(open)) ShowOpen(_shown);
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
            Rectangle row = new Rectangle(0, e.Node.Bounds.Top, ClientSize.Width, ItemHeight);
            string sign = SignOf(e.Node);
            Rectangle box = SignBox(row);
            int signLeft = box.Left;
            bool selected = (e.State & TreeNodeStates.Selected) != 0;
            bool focused = selected && Focused;
            bool open = IsOpenRow(e.Node);

            // The label: Windows' own colours on the selected row while the tree has the focus; the open page's row keeps
            // the hover fill otherwise, so the open page stays marked wherever the selection goes (#872's gate, SHOULD-2).
            Font font = e.Node.NodeFont ?? Font;
            Color fore = focused ? SystemColors.HighlightText : (e.Node.ForeColor.IsEmpty ? ForeColor : e.Node.ForeColor);
            using (var ground = new SolidBrush(BackColor)) e.Graphics.FillRectangle(ground, e.Bounds);
            var label = new Rectangle(e.Bounds.Left, e.Bounds.Top,
                Math.Max(0, Math.Min(e.Bounds.Width, (sign == null ? row.Right : signLeft) - e.Bounds.Left)), e.Bounds.Height);
            Color? fill = LabelFill(focused, open);
            if (fill.HasValue)
                using (var brush = new SolidBrush(fill.Value)) e.Graphics.FillRectangle(brush, label);
            if (focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, label, fore, SystemColors.Highlight);
            TextRenderer.DrawText(e.Graphics, e.Node.Text, font, label, fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.SingleLine);

            if (sign == null) return;
            using (var ground = new SolidBrush(BackColor)) e.Graphics.FillRectangle(ground, box);
            TextRenderer.DrawText(e.Graphics, sign, _signText, box, ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Font font in _fonts) font.Dispose();
                _fonts.Clear();
            }
            base.Dispose(disposing);
        }

        private int Scale(int logical) => DpiScale.ToPixels(logical, _dpi);
    }
}
