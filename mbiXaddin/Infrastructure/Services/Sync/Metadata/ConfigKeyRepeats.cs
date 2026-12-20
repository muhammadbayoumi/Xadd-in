/* ========================================================================================================
 * FILE: ConfigKeyRepeats.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * A key that repeats in a config tab (#702 item 1 for tabs 2, 4, 5 and 6; #967 for tabs 1 and 3). The key
 * is the tab's SQLite primary key (SqlBuilderService.BuildTier1Setup), not its [ConfigKey] columns, which
 * also mark the columns that link a row:
 *   • 1.Definitions    ENTITY_KEY
 *   • 2.SchemaRule     ENTITY_KEY + ATTRIBUTE_KEY
 *   • 3.DataSources    SOURCE_KEY
 *   • 4.DataMap        PROFILE_KEY + TARGET_ATTRIBUTE_KEY
 *   • 5.ExportViews    VIEW_KEY
 *   • 6.RibbonControls ITEM_KEY
 *
 * The first row of each key is kept and the later ones are left out, before anything is saved or built
 * (the owner, 2026-12-19: «First row, everywhere» on #702, and «الصف الأول في كل مكان» for tab 3 on #967).
 * Before, memory and SQLite kept different rows: SQLite's "INSERT OR IGNORE" kept the first, while memory
 * kept the last (tab 2) or both (tabs 3, 4 and 5), so the next offline start could act differently. Tab 1
 * kept the first active row in memory, behind an older "[DUPLICATE]" line, while SQLite kept the first row.
 *
 * Keys are compared ignoring case, as the registry looks them up. Each repeated key gives one line named
 * with ConfigCell.Name and ending (CFG_DUPLICATE_KEY). The caller picks its level: Warn for a config mistake
 * the owner fixes in the sheet ([GUIDE] Log.md §2.4), Error for tab 3, whose SOURCE_KEY keys the sync state
 * and each row's _SRC provenance (the owner, #967). Two exceptions to "first row": tab 1 keeps the first
 * active row (no change in behaviour, #967), and tab 3 hands its left-out rows back, so the rows a left-out
 * source downloaded before stay on the device (#729's rule). A row with an empty key part is not checked: the
 * Critical-row rule that runs just before has already left it out (a blank key is a Critical finding).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Services
{
    public static class ConfigKeyRepeats
    {
        /// <summary>How many repeated keys get a line each; the rest are counted in one more line. #951's cap.</summary>
        public const int MaxKeysNamed = PrimaryKeyRepeatTracker.MaxKeysNamed;

        /// <summary>How many sheet rows one key's line lists before it counts the rest. #951's cap.</summary>
        public const int MaxRowsListed = PrimaryKeyRepeatTracker.MaxRowsListed;

        // What "left out" means for a tab whose rows are only saved and registered, and for tab 3.
        private const string NotSavedNotRegistered = "not saved, not registered";
        private const string NotSavedNotFetched = "not saved, not fetched; rows it downloaded before are kept";

        // The SQLite primary keys, in key order (a guard test holds them to the DDL).
        public static readonly string[] DefinitionsKey = { "ENTITY_KEY" };
        public static readonly string[] DataSourcesKey = { "SOURCE_KEY" };
        public static readonly string[] SchemaRulesKey = { "ENTITY_KEY", "ATTRIBUTE_KEY" };
        public static readonly string[] DataMapKey = { "PROFILE_KEY", "TARGET_ATTRIBUTE_KEY" };
        public static readonly string[] ExportViewsKey = { "VIEW_KEY" };
        public static readonly string[] RibbonControlsKey = { "ITEM_KEY" };

        // Each tab's overload names its own tab, as LogFetchErrors names it, so a test can pin the name.
        // Tab 1 keeps a key's first ACTIVE row, and its first row only when none is active. The registry has always
        // registered the first active row, and the owner asked for no change in behaviour (#967); SQLite now saves
        // that same row, so an offline start registers it too. An inactive first row never unregisters the table.
        public static IReadOnlyList<string> KeepFirst(FetchResult<TableDefinitionEntity> tab) =>
            KeepFirst(tab, "SYS_DEFINITIONS", DefinitionsKey, r => new[] { r.ENTITY_KEY }, NotSavedNotRegistered,
                preferred: r => r.IS_ACTIVE);

        // A source left out is not fetched: the registry, and so the sync, only sees the first row (#967). Its rows
        // already downloaded are kept: the caller passes leftOut into LeftOutConfigKeys, as #729 does for a
        // Critical row («left out is not removed»).
        public static IReadOnlyList<string> KeepFirst(FetchResult<DataSourceEntity> tab,
            ICollection<DataSourceEntity> leftOut = null) =>
            KeepFirst(tab, "SYS_DATA_SOURCES", DataSourcesKey, r => new[] { r.SOURCE_KEY }, NotSavedNotFetched,
                leftOutRows: leftOut);

        public static IReadOnlyList<string> KeepFirst(FetchResult<SchemaRuleEntity> tab) =>
            KeepFirst(tab, "SYS_SCHEMA_RULES", SchemaRulesKey, r => new[] { r.ENTITY_KEY, r.ATTRIBUTE_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<DataMapEntity> tab) =>
            KeepFirst(tab, "SYS_DATA_MAP", DataMapKey, r => new[] { r.PROFILE_KEY, r.TARGET_ATTRIBUTE_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<ExportViewEntity> tab) =>
            KeepFirst(tab, "SYS_EXPORT_VIEWS", ExportViewsKey, r => new[] { r.VIEW_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<RibbonControlEntity> tab) =>
            KeepFirst(tab, "SYS_RIBBON_CONTROLS", RibbonControlsKey, r => new[] { r.ITEM_KEY });

        // One key's rows, in sheet order, and the row it keeps.
        private sealed class Group<T>
        {
            public string Display;   // the kept row's key, as the sheet writes it
            public T Kept;
            public bool KeptIsPreferred;
            public int Count;
            public readonly List<int> Rows = new List<int>();
            public int Last;
        }

        /// <summary>
        /// Leaves out, in place, every row of <paramref name="tab"/>'s Valid list whose key an earlier row has,
        /// and returns the lines that name them. Empty when no key repeats.
        /// </summary>
        public static IReadOnlyList<string> KeepFirst<T>(FetchResult<T> tab, string label, string[] keyColumns,
            Func<T, string[]> keyParts) where T : class =>
            KeepFirst(tab, label, keyColumns, keyParts, NotSavedNotRegistered);

        // preferred: when set, a key keeps its first row that matches it, and its first row only when none does.
        // leftOutRows: when set, receives every row left out.
        private static IReadOnlyList<string> KeepFirst<T>(FetchResult<T> tab, string label, string[] keyColumns,
            Func<T, string[]> keyParts, string leftOutMeans, Func<T, bool> preferred = null,
            ICollection<T> leftOutRows = null) where T : class
        {
            var lines = new List<string>();
            if (tab == null || tab.Valid.Count == 0) return lines;

            // Pass 1: each key's rows and the row it keeps. The lines name keys in the order each first repeats,
            // as PrimaryKeyRepeatTracker (#951) does.
            var groups = new Dictionary<string, Group<T>>(StringComparer.OrdinalIgnoreCase);
            var repeated = new List<Group<T>>();
            foreach (var row in tab.Valid)
            {
                if (row == null || !TryKey(keyParts(row), out var compare, out var display)) continue;

                bool isPreferred = preferred != null && preferred(row);
                if (!groups.TryGetValue(compare, out var g))
                {
                    g = new Group<T> { Display = display, Kept = row, KeptIsPreferred = isPreferred };
                    groups[compare] = g;
                }
                else if (isPreferred && !g.KeptIsPreferred)
                {
                    g.Display = display;
                    g.Kept = row;
                    g.KeptIsPreferred = true;
                }

                int sheetRow = tab.SheetRowOf(row);
                g.Count++;
                if (g.Count == 2) repeated.Add(g);
                g.Last = sheetRow;
                if (g.Rows.Count < MaxRowsListed) g.Rows.Add(sheetRow);
            }

            if (repeated.Count == 0) return lines;

            // Pass 2: a row without a key stays (the Critical-row rule has already judged it), and so does the
            // row each key keeps; every other row is left out.
            var kept = new List<T>(tab.Valid.Count);
            int leftOut = 0;
            foreach (var row in tab.Valid)
            {
                if (row == null || !TryKey(keyParts(row), out var compare, out _) ||
                    ReferenceEquals(groups[compare].Kept, row))
                {
                    kept.Add(row);
                    continue;
                }
                leftOut++;
                leftOutRows?.Add(row);
            }

            tab.Valid.Clear();
            tab.Valid.AddRange(kept);

            string columns = string.Join(" + ", keyColumns);
            foreach (var g in repeated.Take(MaxKeysNamed))
            {
                int keptRow = tab.SheetRowOf(g.Kept);
                string rowsText = "sheet rows " + string.Join(", ", g.Rows.Select(RowText));
                string lostText;
                if (g.Count <= MaxRowsListed)
                {
                    var lost = new List<int>(g.Rows);
                    lost.Remove(keptRow);
                    lostText = (lost.Count == 1 ? "row " : "rows ") + string.Join(", ", lost.Select(RowText)) +
                               (lost.Count == 1 ? " is" : " are");
                }
                else
                {
                    // Tab 1 can keep a row past the rows listed, its first active row: name it too (#983).
                    if (!g.Rows.Contains(keptRow) && keptRow != g.Last) rowsText += $" ... row {RowText(keptRow)}";
                    rowsText += $" ... row {RowText(g.Last)} ({g.Count} in all)";
                    lostText = $"the other {g.Count - 1} rows are";
                }

                lines.Add(
                    ConfigCell.Name(label, g.Display, columns) + ConfigCell.Arrow +
                    $"the key is on {g.Count} rows: {rowsText}. Row {RowText(keptRow)} is kept; " +
                    $"{lostText} left out ({leftOutMeans}). " +
                    $"Fix: give each row its own {columns} in the sheet" +
                    FindingCodes.Suffix(FindingCodes.CfgDuplicateKey));
            }

            if (repeated.Count > MaxKeysNamed)
            {
                int more = repeated.Count - MaxKeysNamed;
                lines.Add(
                    $"{label}: {more} more repeated key(s) not named above; {leftOut} row(s) left out in all" +
                    FindingCodes.Suffix(FindingCodes.CfgDuplicateKey));
            }

            return lines;
        }

        // A sheet row the parser did not record (a cached row) shows as "?".
        private static string RowText(int sheetRow) => sheetRow > 0 ? sheetRow.ToString() : "?";

        private static bool TryKey(string[] parts, out string compare, out string display)
        {
            compare = display = null;
            if (parts == null || parts.Length == 0) return false;

            var trimmed = new string[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i]?.Trim();
                if (string.IsNullOrEmpty(p)) return false;
                trimmed[i] = p;
            }

            // U+001F (unit separator) does not occur in sheet text, so "A/B" + "C" never meets "A" + "B/C".
            compare = string.Join("\u001F", trimmed);
            display = string.Join("/", trimmed);
            return true;
        }
    }
}
