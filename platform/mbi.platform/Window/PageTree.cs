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

        /// <summary>Raised with a page's id when the user picks its row.</summary>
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

        /// <summary>The sign a row draws at its end: the page's count, or null where it has none.</summary>
        internal static string SignOf(TreeNode node)
        {
            var page = node?.Tag as WindowPage;
            return page?.Count?.ToString(System.Globalization.CultureInfo.CurrentCulture);
        }

        protected override void OnAfterSelect(TreeViewEventArgs e)
        {
            base.OnAfterSelect(e);
            var page = e.Node?.Tag as WindowPage;
            if (page != null && page.Id != _shown) PageChosen?.Invoke(page.Id);
        }

        protected override void OnDrawNode(DrawTreeNodeEventArgs e)
        {
            base.OnDrawNode(e);
            if (e.Node == null || e.Bounds.IsEmpty) return;
            Rectangle row = new Rectangle(0, e.Node.Bounds.Top, ClientSize.Width, ItemHeight);
            string sign = SignOf(e.Node);
            int signLeft = row.Right - Scale(SignInset) - Scale(SignWidth);
            bool selected = (e.State & TreeNodeStates.Selected) != 0;
            bool focused = selected && Focused;

            // The label: Windows' own colours while the tree has the focus; the open page's row keeps the hover fill
            // while it does not, so the open page stays marked (HideSelection is off).
            Font font = e.Node.NodeFont ?? Font;
            Color fore = focused ? SystemColors.HighlightText : (e.Node.ForeColor.IsEmpty ? ForeColor : e.Node.ForeColor);
            using (var ground = new SolidBrush(BackColor)) e.Graphics.FillRectangle(ground, e.Bounds);
            var label = new Rectangle(e.Bounds.Left, e.Bounds.Top,
                Math.Max(0, Math.Min(e.Bounds.Width, (sign == null ? row.Right : signLeft) - e.Bounds.Left)), e.Bounds.Height);
            if (selected)
            {
                using (var fill = new SolidBrush(focused ? SystemColors.Highlight : _theme.Hover)) e.Graphics.FillRectangle(fill, label);
                if (focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, label, fore, SystemColors.Highlight);
            }
            TextRenderer.DrawText(e.Graphics, e.Node.Text, font, label, fore,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                | TextFormatFlags.SingleLine);

            if (sign == null) return;
            var box = new Rectangle(signLeft, row.Top, Scale(SignWidth), row.Height);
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
