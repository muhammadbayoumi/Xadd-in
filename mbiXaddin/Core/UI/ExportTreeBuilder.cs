/* ========================================================================================================
 * FILE: ExportTreeBuilder.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * PURE, dependency-free core for building an EXPORT TREE — a ribbon menu whose nodes are the DISTINCT
 * VALUES of one or more grouping columns, where every node exports the rows beneath it.
 *
 * The aggregate twin of LibraryMenuTree. The difference is what a node IS:
 *
 *     LibraryMenuTree   one ROW  = one menu item (a document to download). Groups are folders.
 *     ExportTreeBuilder one VALUE = one menu item (a filter to export). Every node is clickable.
 *
 * WHY IT EXISTS. A category menu used to be authored by hand: one SYS_EXPORT_VIEWS row per value
 * (WHERE category='X') plus one SYS_RIBBON_CONTROLS row per value, whose LABEL was that same X. Thirty
 * rows for a fourteen-category table, none of them carrying information the table did not already hold —
 * and every one of them silently wrong the moment the source published a new category. This derives the
 * same menu from SELECT DISTINCT, so it cannot fall behind the data.
 *
 * Each node carries its FILTER PATH as column/value pairs, never as a SQL string. That is deliberate:
 * the values come from scraped sources (one Sika category is already "Epoxy & Cement Flooring"), so the
 * consumer binds them as parameters. A generated WHERE clause must never be built by concatenation.
 *
 * No VSTO / WinForms / Newtonsoft dependency, so UI.Tests (net8) file-links and tests it directly —
 * the same pattern as LibraryMenuTree.cs and RibbonButtonView.cs.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>One column/value pair on the path from the root to a node. The unit of a parameterized filter.</summary>
    public sealed class ExportFilterStep
    {
        public string Column { get; }
        public string Value { get; }

        public ExportFilterStep(string column, string value)
        {
            Column = column;
            Value = value;
        }
    }

    /// <summary>
    /// One node of an export tree: a distinct value of a grouping column. Unlike a library node there is
    /// no leaf/group distinction — EVERY node exports, and a node with children simply exports more.
    /// </summary>
    public sealed class ExportTreeNode
    {
        /// <summary>The distinct value, shown as the menu label.</summary>
        public string Label { get; set; }

        /// <summary>How many source rows this node covers, including everything nested beneath it.</summary>
        public int RowCount { get; set; }

        /// <summary>
        /// Root-to-here column/value pairs. Bind these as query parameters — never interpolate them.
        /// </summary>
        public IReadOnlyList<ExportFilterStep> Path { get; set; }

        /// <summary>Deeper levels, empty when this is the last grouping column.</summary>
        public IReadOnlyList<ExportTreeNode> Children { get; set; }

        /// <summary>True when nodes were dropped at this level by <see cref="ExportTreeOptions.MaxNodesPerLevel"/>.</summary>
        public bool ChildrenTruncated { get; set; }

        /// <summary>How many children were dropped. Zero unless <see cref="ChildrenTruncated"/>.</summary>
        public int ChildrenHidden { get; set; }
    }

    /// <summary>The whole tree plus what had to be left out of it.</summary>
    public sealed class ExportTree
    {
        public IReadOnlyList<ExportTreeNode> Nodes { get; set; } = new List<ExportTreeNode>();

        /// <summary>Total source rows, i.e. what the root "export everything" item covers.</summary>
        public int TotalRows { get; set; }

        /// <summary>True when any level anywhere hit the cap.</summary>
        public bool Truncated { get; set; }

        /// <summary>Total nodes dropped across every level. Report this — never truncate silently.</summary>
        public int HiddenNodes { get; set; }
    }

    public sealed class ExportTreeOptions
    {
        /// <summary>
        /// Grouping columns, already ordered by ORDINAL_POS — one nesting level each. Empty means the
        /// table has no EXPORT_GROUP column, which is an authoring error the caller must report.
        /// </summary>
        public IReadOnlyList<string> GroupCols { get; set; } = new List<string>();

        /// <summary>Optional MENU_ORDER column. A group sorts by the smallest order among its rows.</summary>
        public string OrderCol { get; set; }

        /// <summary>
        /// Most nodes to keep per level. A tree is generated from data, so a column with hundreds of
        /// distinct values would produce a menu nobody can use. Whatever is dropped is COUNTED and
        /// reported — a silent cap reads as "this is everything", which is the one thing it is not.
        /// </summary>
        public int MaxNodesPerLevel { get; set; } = 50;
    }

    /// <summary>Builds an export tree from rows. Pure and deterministic — same input, same output.</summary>
    public static class ExportTreeBuilder
    {
        public static ExportTree Build(
            IEnumerable<IReadOnlyDictionary<string, string>> rows,
            ExportTreeOptions options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));

            var list = (rows ?? Enumerable.Empty<IReadOnlyDictionary<string, string>>())
                .Where(r => r != null)
                .ToList();

            var tree = new ExportTree { TotalRows = list.Count };

            var cols = options.GroupCols ?? (IReadOnlyList<string>)new List<string>();
            tree.Nodes = BuildLevel(list, options, cols, 0, new List<ExportFilterStep>(), tree);
            return tree;
        }

        private static IReadOnlyList<ExportTreeNode> BuildLevel(
            List<IReadOnlyDictionary<string, string>> rows,
            ExportTreeOptions options,
            IReadOnlyList<string> cols,
            int depth,
            List<ExportFilterStep> pathSoFar,
            ExportTree tree)
        {
            if (depth >= cols.Count) return new List<ExportTreeNode>();

            string col = cols[depth];

            // Rows with no value for this column are NOT dropped — they stay inside the parent's own
            // export, which already covers them. Inventing an "(unspecified)" node would put a value in
            // the menu that does not exist in the data.
            var grouped = rows
                .Where(r => GetVal(r, col) != null)
                .GroupBy(r => GetVal(r, col), StringComparer.OrdinalIgnoreCase)
                .Select(g => new
                {
                    Label = g.Key,
                    MinOrder = g.Min(r => GetOrder(r, options.OrderCol)),
                    Rows = g.ToList()
                })
                .OrderBy(g => g.MinOrder)
                .ThenBy(g => g.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int cap = options.MaxNodesPerLevel > 0 ? options.MaxNodesPerLevel : int.MaxValue;
            int hidden = Math.Max(0, grouped.Count - cap);
            if (hidden > 0)
            {
                tree.Truncated = true;
                tree.HiddenNodes += hidden;
                grouped = grouped.Take(cap).ToList();
            }

            var nodes = new List<ExportTreeNode>(grouped.Count);
            foreach (var g in grouped)
            {
                var path = new List<ExportFilterStep>(pathSoFar) { new ExportFilterStep(col, g.Label) };

                var node = new ExportTreeNode
                {
                    Label = g.Label,
                    RowCount = g.Rows.Count,
                    Path = path,
                    ChildrenHidden = 0
                };

                var childrenBefore = tree.HiddenNodes;
                node.Children = BuildLevel(g.Rows, options, cols, depth + 1, path, tree);
                node.ChildrenHidden = tree.HiddenNodes - childrenBefore;
                node.ChildrenTruncated = node.ChildrenHidden > 0;

                nodes.Add(node);
            }

            return nodes;
        }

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
