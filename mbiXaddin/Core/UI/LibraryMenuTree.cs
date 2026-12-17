/* ========================================================================================================
 * FILE: LibraryMenuTree.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * PURE, dependency-free core for building a document-library ribbon menu from table rows.
 *
 * Given the rows of a LIBRARY entity + a resolved role→column map, produces an N-level nested tree of
 * MenuNode (groups + leaf file rows). Depth is driven ENTIRELY by data: one nested level per grouping
 * column (LibraryRoleMap.GroupCols, already ordered by ORDINAL_POS) — not capped at 1 or 2.
 *
 * This file has NO VSTO / WinForms / Newtonsoft dependency on purpose, so it is unit-tested directly by
 * UI.Tests (net8) via file-linking — same pattern as RibbonButtonView.cs. A thin adapter (Phase 2)
 * renders MenuNode → RibbonMenu/RibbonButton.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// Resolved physical column names for each MENU_* role of a document-library entity.
    /// Resolved ONCE (by SEMANTIC_ROLE) before building, so the tree builder never touches metadata
    /// and stays a pure function.
    /// </summary>
    public sealed class LibraryRoleMap
    {
        /// <summary>Column for the unique row key (MENU_KEY). Passed to the action on click.</summary>
        public string KeyCol { get; set; }

        /// <summary>Column for the button label (MENU_LABEL). Falls back to file name, then key.</summary>
        public string LabelCol { get; set; }

        /// <summary>Column for the ScreenTip (MENU_SCREENTIP).</summary>
        public string ScreenTipCol { get; set; }

        /// <summary>Column for the SuperTip (MENU_SUPERTIP).</summary>
        public string SuperTipCol { get; set; }

        /// <summary>Column for the icon (MENU_ICON).</summary>
        public string IconCol { get; set; }

        /// <summary>
        /// Column for the action name (MENU_ACTION). There is NO fallback: a row with no action leaves
        /// <see cref="MenuNode.Action"/> null, and the renderer surfaces that as a misconfiguration.
        /// </summary>
        public string ActionCol { get; set; }

        /// <summary>Column for the download/open URL (MENU_URL).</summary>
        public string UrlCol { get; set; }

        /// <summary>Column for the sort order (MENU_ORDER). Missing/invalid sorts last.</summary>
        public string OrderCol { get; set; }

        /// <summary>
        /// Facet columns (MENU_FACET), ordered by ORDINAL_POS. These are ATTRIBUTES, not levels: they
        /// never shape the tree, they only decide which rows reach it. Empty is the normal state.
        /// </summary>
        public IReadOnlyList<string> FacetCols { get; set; }

        /// <summary>
        /// Grouping columns already ordered by ORDINAL_POS (one nested sub-menu level each).
        /// Empty = a flat list of leaves.
        /// </summary>
        public IReadOnlyList<string> GroupCols { get; set; } = new List<string>();

    }

    /// <summary>
    /// One node in a library menu tree: either a GROUP (has <see cref="Children"/>) or a LEAF (a file row).
    /// Pure data — no ribbon/COM types. A thin adapter renders it to RibbonMenu/RibbonButton.
    /// </summary>
    public sealed class MenuNode
    {
        public string Label { get; set; }
        public string ScreenTip { get; set; }
        public string SuperTip { get; set; }
        public string Icon { get; set; }

        /// <summary>True = a clickable file row; False = a sub-menu container.</summary>
        public bool IsLeaf { get; set; }

        // ── Leaf-only ──
        public string Key { get; set; }
        public string Action { get; set; }
        public string Url { get; set; }

        // ── Group-only ──
        public IReadOnlyList<MenuNode> Children { get; set; }

        /// <summary>Number of leaf (file) descendants — handy for footers/counts. Recursive.</summary>
        public int LeafCount =>
            IsLeaf ? 1 : (Children?.Sum(c => c.LeafCount) ?? 0);
    }

    /// <summary>
    /// Builds an N-level menu tree from library rows. Pure and deterministic — same input, same output.
    /// </summary>
    public static class LibraryMenuTreeBuilder
    {
        /// <summary>
        /// Rows are represented as column-name → value dictionaries (case-insensitive keys recommended),
        /// keeping the builder free of System.Data / VSTO. Groups come first at each level, then any rows
        /// that lack a value for that grouping column appear as leaves directly under it.
        /// </summary>
        public static IReadOnlyList<MenuNode> BuildTree(
            IEnumerable<IReadOnlyDictionary<string, string>> rows,
            LibraryRoleMap roles)
        {
            if (roles == null) throw new ArgumentNullException(nameof(roles));

            var list = (rows ?? Enumerable.Empty<IReadOnlyDictionary<string, string>>())
                .Where(r => r != null)
                .ToList();

            return Build(list, roles, roles.GroupCols ?? (IReadOnlyList<string>)new List<string>(), 0);
        }

        private static IReadOnlyList<MenuNode> Build(
            List<IReadOnlyDictionary<string, string>> rows,
            LibraryRoleMap roles,
            IReadOnlyList<string> groupCols,
            int depth)
        {
            // No more grouping levels → everything at this level is a leaf.
            if (groupCols == null || depth >= groupCols.Count)
                return OrderLeaves(rows, roles).Select(r => Leaf(r, roles)).ToList();

            string col = groupCols[depth];

            var withGroup = new List<IReadOnlyDictionary<string, string>>();
            var withoutGroup = new List<IReadOnlyDictionary<string, string>>();
            foreach (var r in rows)
            {
                if (GetVal(r, col) != null) withGroup.Add(r);
                else withoutGroup.Add(r);
            }

            var nodes = new List<MenuNode>();

            // Grouped rows → one sub-menu per distinct value, ordered by the smallest MENU_ORDER inside
            // the group, then alphabetically. Recurse for the next grouping level.
            var groups = withGroup
                .GroupBy(r => GetVal(r, col), StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    Label = g.Key,
                    MinOrder = g.Min(r => GetOrder(r, roles.OrderCol)),
                    Rows = g.ToList()
                })
                .OrderBy(g => g.MinOrder)
                .ThenBy(g => g.Label, StringComparer.OrdinalIgnoreCase);

            foreach (var g in groups)
            {
                nodes.Add(new MenuNode
                {
                    Label = g.Label,
                    IsLeaf = false,
                    Children = Build(g.Rows, roles, groupCols, depth + 1)
                });
            }

            // Rows that have no value for THIS grouping column show as leaves directly under this level,
            // after the sub-menus (a partial hierarchy degrades gracefully instead of dropping rows).
            foreach (var r in OrderLeaves(withoutGroup, roles))
                nodes.Add(Leaf(r, roles));

            return nodes;
        }

        private static IEnumerable<IReadOnlyDictionary<string, string>> OrderLeaves(
            List<IReadOnlyDictionary<string, string>> rows, LibraryRoleMap roles)
            => rows
                .OrderBy(r => GetOrder(r, roles.OrderCol))
                .ThenBy(r => LeafLabel(r, roles) ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        private static MenuNode Leaf(IReadOnlyDictionary<string, string> row, LibraryRoleMap roles)
            => new MenuNode
            {
                IsLeaf = true,
                Key = GetVal(row, roles.KeyCol),
                Label = LeafLabel(row, roles),
                ScreenTip = GetVal(row, roles.ScreenTipCol),
                SuperTip = GetVal(row, roles.SuperTipCol),
                Icon = GetVal(row, roles.IconCol),
                Action = GetVal(row, roles.ActionCol),   // null when untagged — never guessed
                Url = GetVal(row, roles.UrlCol)
            };

        // Label fallback chain: MENU_LABEL → MENU_KEY.
        private static string LeafLabel(IReadOnlyDictionary<string, string> row, LibraryRoleMap roles)
            => GetVal(row, roles.LabelCol) ?? GetVal(row, roles.KeyCol);

        private static string GetVal(IReadOnlyDictionary<string, string> row, string col)
        {
            if (row == null || string.IsNullOrEmpty(col)) return null;
            string v;
            if (!row.TryGetValue(col, out v)) return null;
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        private static int GetOrder(IReadOnlyDictionary<string, string> row, string orderCol)
        {
            string s = GetVal(row, orderCol);
            int i;
            return (s != null && int.TryParse(s, out i)) ? i : int.MaxValue;
        }
    }
}

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// The status line at the foot of a library menu. Owner, 2026-12-17: shown on every library menu,
    /// however few documents it holds (the old rule hid it at 5 or fewer), and worded by its numbers:
    /// "1 document", "3 documents", "63 documents in 10 folders". Folders are the top-level sub-menus,
    /// the ones the reader sees beside the line.
    /// </summary>
    public static class LibraryMenuFooter
    {
        /// <summary>The line's text, or null when the menu holds no document (nothing to report).</summary>
        public static string Text(int documents, int folders)
        {
            if (documents <= 0) return null;

            string text = Count(documents, "document", "documents");
            if (folders > 0) text += " in " + Count(folders, "folder", "folders");
            return text;
        }

        /// <summary>The line for a built tree: every leaf, and the top-level groups.</summary>
        public static string Text(System.Collections.Generic.IReadOnlyList<MenuNode> tree)
            => tree == null
                ? null
                : Text(System.Linq.Enumerable.Sum(tree, n => n.LeafCount),
                       System.Linq.Enumerable.Count(tree, n => !n.IsLeaf));

        private static string Count(int n, string one, string many)
            => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
    }
}
