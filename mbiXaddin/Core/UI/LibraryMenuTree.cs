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
        /// Column for the row's edition year (MENU_EDITION_YEAR). Never shapes the tree: the footer takes
        /// the newest year from it to say whether the latest edition is in the library (#707).
        /// </summary>
        public string EditionYearCol { get; set; }

        /// <summary>Column for the book's latest edition name (MENU_LATEST_EDITION). Never shapes the tree (#707).</summary>
        public string LatestEditionCol { get; set; }

        /// <summary>Column for the book's latest edition year (MENU_LATEST_YEAR). Never shapes the tree (#707).</summary>
        public string LatestYearCol { get; set; }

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
    /// The three cells a library menu's button row gives its footer (#707): who publishes the documents,
    /// and the name and year of the newest edition published. Any may be null.
    /// </summary>
    public sealed class LibraryFooterCells
    {
        public LibraryFooterCells(string source, string latestEdition, string latestYear)
        {
            Source = source;
            LatestEdition = latestEdition;
            LatestYear = latestYear;
        }

        public string Source { get; }
        public string LatestEdition { get; }
        public string LatestYear { get; }
    }

    /// <summary>
    /// The status lines at the foot of a library menu. Owner, 2026-12-17: the count, shown on every library
    /// menu, however few documents it holds (the old rule hid it at 5 or fewer), and worded by its numbers:
    /// "1 document", "3 documents", "63 documents in 10 folders". Folders are the top-level sub-menus,
    /// the ones the reader sees beside the line.
    /// Owner, 2026-12-19 (#707, «Two lines, auto mark»): under it, "Source: …" and "Latest edition: <name>
    /// (<year>)", with " · not in this library" when that year is newer than every edition in the menu, so
    /// the reader remembers a newer edition exists.
    /// </summary>
    public static class LibraryMenuFooter
    {
        /// <summary>The mark added to the latest-edition line when the library is behind.</summary>
        public const string NotInLibrary = " · not in this library";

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

        /// <summary>
        /// Every footer line, in order: the count, then the source and the latest edition when the button's
        /// row gives them. Empty when the menu holds no document. <paramref name="newestInLibrary"/> is the
        /// newest edition year among the menu's rows (see <see cref="NewestYear"/>); null means unknown, and
        /// an unknown library is never marked as behind.
        /// </summary>
        public static System.Collections.Generic.List<string> Lines(
            System.Collections.Generic.IReadOnlyList<MenuNode> tree, LibraryFooterCells cells, int? newestInLibrary)
        {
            var lines = new System.Collections.Generic.List<string>();
            string count = Text(tree);
            if (count == null) return lines;
            lines.Add(count);

            string source = Clean(cells?.Source);
            if (source != null) lines.Add("Source: " + source);

            string latest = LatestEditionLine(cells?.LatestEdition, cells?.LatestYear, newestInLibrary);
            if (latest != null) lines.Add(latest);

            return lines;
        }

        /// <summary>
        /// "Latest edition: <name> (<year>)", or with only one of them, or null with neither. Adds
        /// <see cref="NotInLibrary"/> when the year reads and is newer than <paramref name="newestInLibrary"/>.
        /// </summary>
        public static string LatestEditionLine(string name, string year, int? newestInLibrary)
        {
            name = Clean(name);
            year = Clean(year);
            if (name == null && year == null) return null;

            string text = "Latest edition: " +
                          (name == null ? year : year == null ? name : name + " (" + year + ")");

            int? latest = Year(year);
            if (latest.HasValue && newestInLibrary.HasValue && latest.Value > newestInLibrary.Value)
                text += NotInLibrary;
            return text;
        }

        /// <summary>
        /// The year a cell holds: its first run of exactly four ASCII digits ("2024", "EN 2023-1"), or null.
        /// [0-9], not \d: .NET's \d also matches other scripts' digits (e.g. Arabic-Indic), which int.Parse
        /// with the invariant culture rejects; a year typed that way reads as no year instead of throwing.
        /// </summary>
        public static int? Year(string cell)
        {
            if (string.IsNullOrWhiteSpace(cell)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(cell, @"(?<![0-9])[0-9]{4}(?![0-9])");
            return m.Success ? int.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture) : (int?)null;
        }

        /// <summary>
        /// The newest edition year among a library's rows: the <paramref name="yearCol"/> cell of each
        /// (MENU_EDITION_YEAR). Null when no column is tagged or no cell reads as a year. Pass every row read
        /// for the menu, not only the rows the facets let through: hiding a facet must not make the library
        /// look behind (#707).
        /// </summary>
        public static int? NewestYear(
            System.Collections.Generic.IEnumerable<System.Collections.Generic.IReadOnlyDictionary<string, string>> rows,
            string yearCol)
        {
            if (rows == null || string.IsNullOrEmpty(yearCol)) return null;
            return NewestYear(System.Linq.Enumerable.Select(rows,
                r => r != null && r.TryGetValue(yearCol, out var v) ? v : null));
        }

        /// <summary>The newest year among the cells, or null when none reads as a year.</summary>
        public static int? NewestYear(System.Collections.Generic.IEnumerable<string> cells)
        {
            int? newest = null;
            if (cells == null) return null;
            foreach (var cell in cells)
            {
                int? y = Year(cell);
                if (y.HasValue && (!newest.HasValue || y.Value > newest.Value)) newest = y;
            }
            return newest;
        }

        /// <summary>
        /// Each book's latest-edition line, by book. A book is one value of the FIRST grouping column
        /// (<see cref="LibraryRoleMap.GroupCols"/>[0]). The dictionary ignores case, and is empty when there
        /// is nothing to read: (1) no rows, no roles, no grouping column, or neither latest column tagged
        /// gives no entry at all; (2) a null row, or a row whose first grouping cell is blank, belongs to no
        /// book; (3) the other rows are grouped by that trimmed cell ignoring case, in input order, and the
        /// key is the spelling of the book's first row; (4) one row speaks for the book: the one whose
        /// latest year (<see cref="Year"/>) is the largest, the first of them on a tie, else the first row
        /// whose latest-edition or latest-year cell is not blank, and a book with no such row gets no entry;
        /// (5) the line is <see cref="LatestEditionLine"/> for that row, judged against <see cref="NewestYear"/>
        /// over every row of the book, and is added only when it is not null. Pass every row read for the
        /// menu, not only the rows the facets let through: hiding a facet must not make a book look behind
        /// (#707).
        /// </summary>
        public static System.Collections.Generic.IReadOnlyDictionary<string, string> BookLines(
            System.Collections.Generic.IEnumerable<System.Collections.Generic.IReadOnlyDictionary<string, string>> rows,
            LibraryRoleMap roles)
        {
            var lines = new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase);

            // (1) Nothing to read.
            if (rows == null || roles == null || roles.GroupCols == null || roles.GroupCols.Count == 0) return lines;
            if (string.IsNullOrEmpty(roles.LatestEditionCol) && string.IsNullOrEmpty(roles.LatestYearCol)) return lines;

            // (2) and (3): the rows of each book, in input order, keyed by the trimmed spelling of the book's
            // first row. A null row, or one whose cell in the first grouping column is blank, has no book.
            string bookCol = roles.GroupCols[0];
            var books = new System.Collections.Generic.Dictionary<string,
                System.Collections.Generic.List<System.Collections.Generic.IReadOnlyDictionary<string, string>>>(
                System.StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                string book = Cell(row, bookCol);
                if (book == null) continue;

                if (!books.TryGetValue(book, out var bookRows))
                {
                    bookRows = new System.Collections.Generic.List<System.Collections.Generic.IReadOnlyDictionary<string, string>>();
                    books.Add(book, bookRows);
                }
                bookRows.Add(row);
            }

            // (4) and (5): one row of a book gives its line, judged against every row of the book.
            foreach (var book in books)
            {
                var latest = LatestRow(book.Value, roles);
                if (latest == null) continue;

                string line = LatestEditionLine(Cell(latest, roles.LatestEditionCol), Cell(latest, roles.LatestYearCol),
                                                NewestYear(book.Value, roles.EditionYearCol));
                if (line != null) lines[book.Key] = line;
            }

            return lines;
        }

        private static string Clean(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static string Count(int n, string one, string many)
            => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);

        /// <summary>
        /// The row a book's line is read from: the one whose latest year (<see cref="Year"/>) is the largest,
        /// the first of them on a tie; when no year reads, the first row whose latest-edition or latest-year
        /// cell is not blank. Null when the book says nothing.
        /// </summary>
        private static System.Collections.Generic.IReadOnlyDictionary<string, string> LatestRow(
            System.Collections.Generic.IEnumerable<System.Collections.Generic.IReadOnlyDictionary<string, string>> bookRows,
            LibraryRoleMap roles)
        {
            System.Collections.Generic.IReadOnlyDictionary<string, string> latest = null;
            int? latestYear = null;
            foreach (var row in bookRows)
            {
                int? year = Year(Cell(row, roles.LatestYearCol));
                if (year.HasValue && (!latestYear.HasValue || year.Value > latestYear.Value))
                {
                    latest = row;
                    latestYear = year;
                }
            }
            if (latest != null) return latest;

            foreach (var row in bookRows)
                if (Cell(row, roles.LatestEditionCol) != null || Cell(row, roles.LatestYearCol) != null)
                    return row;

            return null;
        }

        /// <summary>
        /// A cell as the tree builder reads one (LibraryMenuTreeBuilder.GetVal): null when the row lacks the
        /// column or the cell is blank, else the value trimmed.
        /// </summary>
        private static string Cell(System.Collections.Generic.IReadOnlyDictionary<string, string> row, string col)
        {
            if (row == null || string.IsNullOrEmpty(col)) return null;
            string v;
            return row.TryGetValue(col, out v) ? Clean(v) : null;
        }
    }
}
