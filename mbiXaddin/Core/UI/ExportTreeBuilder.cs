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
using System.Globalization;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>
    /// One step on the path from the root to a node: a column, and EVERY raw value that belongs to it.
    /// The unit of a parameterized filter.
    /// <para>
    /// It carries a LIST, not a single value, and that is the whole point. Nodes are grouped
    /// case-insensitively and on trimmed text, so one node can legitimately span several spellings —
    /// "Epoxy", "EPOXY", " Epoxy ". Emitting one normalized value for the consumer to bind would make
    /// the node lie: SQLite compares TEXT under BINARY collation (no column in this database declares
    /// NOCASE), so <c>[col] = @p</c> would return a subset of the rows the node counted, and the rest
    /// would be unreachable from the menu — the exact silent gap this feature exists to close.
    /// </para>
    /// <para>
    /// The consumer binds every entry: <c>[col] IN (@p0, @p1, …)</c>. Values are the raw text as stored,
    /// never normalized, so they match.
    /// </para>
    /// </summary>
    public sealed class ExportFilterStep
    {
        public string Column { get; }

        /// <summary>Every raw value in this group, exactly as stored. Bind them all.</summary>
        public IReadOnlyList<string> Values { get; }

        public ExportFilterStep(string column, IReadOnlyList<string> values)
        {
            Column = column;
            Values = values ?? new List<string>();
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

        /// <summary>True when THIS node's own direct children were capped.</summary>
        public bool ChildrenTruncated { get; set; }

        /// <summary>
        /// How many of this node's DIRECT children were dropped by the cap — not what was lost deeper
        /// down. An earlier version derived this by differencing the whole-tree counter around the
        /// recursive call, which returned "hidden anywhere in my subtree" and attributed the same
        /// dropped nodes to every ancestor.
        /// </summary>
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
        public int MaxNodesPerLevel { get; set; } = DefaultMaxNodesPerLevel;

        /// <summary>The default cap, named so a message about it cannot drift from the value.</summary>
        public const int DefaultMaxNodesPerLevel = 50;
    }

    /// <summary>
    /// Wording for export-tree menu items. Pure, so the one thing that is easy to get silently wrong —
    /// writing "1 rows" — is covered by a test rather than by care.
    /// </summary>
    public static class ExportTreeText
    {
        /// <summary>"(1 row)" or "(12 rows)". Always parenthesised, always agreeing in number.</summary>
        public static string RowCount(int count)
            => "(" + count.ToString(CultureInfo.InvariantCulture) + (count == 1 ? " row)" : " rows)");

        /// <summary>
        /// The clickable item that exports a whole scope: "Export Water proofing  (12 rows)".
        /// <para>
        /// It names the scope instead of saying "Export all", because the same two words meant the
        /// whole table at the root and one category inside a folder, and nothing in the text said which.
        /// </para>
        /// </summary>
        public static string ExportItem(string scope, int count)
            => (string.IsNullOrWhiteSpace(scope) ? "Export" : "Export " + scope.Trim())
               + "  " + RowCount(count);

        /// <summary>A value that exports directly: "Concrete repairing  (2 rows)".</summary>
        public static string ValueItem(string label, int count)
            => (label ?? string.Empty) + "  " + RowCount(count);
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
                    Label = PickLabel(g, col),
                    // Every raw spelling in this group, so the consumer's IN(...) matches exactly the
                    // rows RowCount claims. The group key alone would be one normalized spelling.
                    Values = g.Select(r => RawVal(r, col))
                              .Where(v => v != null)
                              .Distinct(StringComparer.Ordinal)
                              .OrderBy(v => v, StringComparer.Ordinal)
                              .ToList(),
                    MinOrder = g.Min(r => GetOrder(r, options.OrderCol)),
                    Rows = g.ToList()
                })
                .OrderBy(g => g.MinOrder)
                .ThenBy(g => g.Label, StringComparer.OrdinalIgnoreCase)
                // Ordinal last resort: two labels equal under OrdinalIgnoreCase must still have a
                // stable relative order, or the menu reshuffles between runs.
                .ThenBy(g => g.Label, StringComparer.Ordinal)
                .ToList();

            int cap = options.MaxNodesPerLevel > 0 ? options.MaxNodesPerLevel : int.MaxValue;
            int hiddenHere = Math.Max(0, grouped.Count - cap);
            if (hiddenHere > 0)
            {
                tree.Truncated = true;
                tree.HiddenNodes += hiddenHere;
                grouped = grouped.Take(cap).ToList();
            }

            var nodes = new List<ExportTreeNode>(grouped.Count);
            foreach (var g in grouped)
            {
                var path = new List<ExportFilterStep>(pathSoFar) { new ExportFilterStep(col, g.Values) };

                var node = new ExportTreeNode
                {
                    Label = g.Label,
                    RowCount = g.Rows.Count,
                    Path = path
                };

                node.Children = BuildLevel(g.Rows, options, cols, depth + 1, path, tree);

                // Read the child level's OWN drop from the child level, not by differencing the
                // whole-tree counter around the recursive call — that returned "hidden anywhere in my
                // subtree" and attributed the same dropped nodes to every ancestor above them.
                node.ChildrenHidden = LastLevelHidden;
                node.ChildrenTruncated = node.ChildrenHidden > 0;

                nodes.Add(node);
            }

            LastLevelHidden = hiddenHere;
            return nodes;
        }

        /// <summary>
        /// How many nodes the most recently completed <see cref="BuildLevel"/> call dropped at ITS OWN
        /// level. Set on the way out of the recursion and read by the immediate caller, so a parent
        /// learns what its direct children level lost without seeing anything deeper.
        /// </summary>
        [ThreadStatic] private static int LastLevelHidden;

        /// <summary>
        /// The spelling shown in the menu when a group spans several. Most frequent wins; ties break
        /// ordinally so the answer never depends on the order the database returned rows in. Taking the
        /// group key instead meant "Epoxy" or "EPOXY" depending on which row came back first.
        /// </summary>
        private static string PickLabel(IEnumerable<IReadOnlyDictionary<string, string>> rows, string col)
            => rows.Select(r => GetVal(r, col))
                   .Where(v => v != null)
                   .GroupBy(v => v, StringComparer.Ordinal)
                   .OrderByDescending(g => g.Count())
                   .ThenBy(g => g.Key, StringComparer.Ordinal)
                   .Select(g => g.Key)
                   .FirstOrDefault();

        /// <summary>Normalized for grouping and display: trimmed, blank treated as absent.</summary>
        private static string GetVal(IReadOnlyDictionary<string, string> row, string col)
        {
            if (row == null || string.IsNullOrEmpty(col)) return null;
            string v;
            if (!row.TryGetValue(col, out v)) return null;
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>
        /// The value EXACTLY as stored — untrimmed. This is what goes into the filter, because the
        /// query has to match the column, and trimming is opt-in per column at ingest (so " Epoxy "
        /// genuinely reaches the table). Grouping uses the trimmed form; matching uses this one.
        /// </summary>
        private static string RawVal(IReadOnlyDictionary<string, string> row, string col)
        {
            if (row == null || string.IsNullOrEmpty(col)) return null;
            string v;
            if (!row.TryGetValue(col, out v)) return null;
            return string.IsNullOrWhiteSpace(v) ? null : v;
        }

        /// <summary>
        /// Parses MENU_ORDER. InvariantCulture is mandatory: this is machine data read from SQLite, and
        /// parsing it against the ambient culture makes the menu order depend on the user's Windows
        /// locale — the same class of defect as the ar-SA parsing bug already on record in this repo.
        /// </summary>
        private static int GetOrder(IReadOnlyDictionary<string, string> row, string orderCol)
        {
            string s = GetVal(row, orderCol);
            int i;
            return (s != null && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out i))
                ? i : int.MaxValue;
        }
    }
}
