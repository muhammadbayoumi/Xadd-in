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
 * kept the first active row in memory, behind an older "[DUPLICATE]" line.
 *
 * Keys are compared ignoring case, as the registry looks them up. Each repeated key gives one line named
 * with ConfigCell.Name and ending (CFG_DUPLICATE_KEY). The caller picks its level: Warn for a config mistake
 * the owner fixes in the sheet ([GUIDE] Log.md §2.4), Error for tab 3, whose SOURCE_KEY keys the sync state
 * and each row's _SRC provenance (the owner, #967). A row with an empty key part is not checked: the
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
        private const string NotSavedNotFetched = "not saved, not fetched";

        // The SQLite primary keys, in key order (a guard test holds them to the DDL).
        public static readonly string[] DefinitionsKey = { "ENTITY_KEY" };
        public static readonly string[] DataSourcesKey = { "SOURCE_KEY" };
        public static readonly string[] SchemaRulesKey = { "ENTITY_KEY", "ATTRIBUTE_KEY" };
        public static readonly string[] DataMapKey = { "PROFILE_KEY", "TARGET_ATTRIBUTE_KEY" };
        public static readonly string[] ExportViewsKey = { "VIEW_KEY" };
        public static readonly string[] RibbonControlsKey = { "ITEM_KEY" };

        // Each tab's overload names its own tab, as LogFetchErrors names it, so a test can pin the name.
        public static IReadOnlyList<string> KeepFirst(FetchResult<TableDefinitionEntity> tab) =>
            KeepFirst(tab, "SYS_DEFINITIONS", DefinitionsKey, r => new[] { r.ENTITY_KEY });

        // A source left out is not fetched: the registry, and so the sync, only sees the first row (#967).
        public static IReadOnlyList<string> KeepFirst(FetchResult<DataSourceEntity> tab) =>
            KeepFirst(tab, "SYS_DATA_SOURCES", DataSourcesKey, r => new[] { r.SOURCE_KEY }, NotSavedNotFetched);

        public static IReadOnlyList<string> KeepFirst(FetchResult<SchemaRuleEntity> tab) =>
            KeepFirst(tab, "SYS_SCHEMA_RULES", SchemaRulesKey, r => new[] { r.ENTITY_KEY, r.ATTRIBUTE_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<DataMapEntity> tab) =>
            KeepFirst(tab, "SYS_DATA_MAP", DataMapKey, r => new[] { r.PROFILE_KEY, r.TARGET_ATTRIBUTE_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<ExportViewEntity> tab) =>
            KeepFirst(tab, "SYS_EXPORT_VIEWS", ExportViewsKey, r => new[] { r.VIEW_KEY });

        public static IReadOnlyList<string> KeepFirst(FetchResult<RibbonControlEntity> tab) =>
            KeepFirst(tab, "SYS_RIBBON_CONTROLS", RibbonControlsKey, r => new[] { r.ITEM_KEY });

        private sealed class Repeat
        {
            public string Display;
            public int Count;
            public readonly List<int> Rows = new List<int>();
            public int Last;
        }

        /// <summary>
        /// Leaves out, in place, every row of <paramref name="tab"/>'s Valid list whose key an earlier row has,
        /// and returns the Warn lines that name them. Empty when no key repeats.
        /// </summary>
        public static IReadOnlyList<string> KeepFirst<T>(FetchResult<T> tab, string label, string[] keyColumns,
            Func<T, string[]> keyParts) where T : class =>
            KeepFirst(tab, label, keyColumns, keyParts, NotSavedNotRegistered);

        private static IReadOnlyList<string> KeepFirst<T>(FetchResult<T> tab, string label, string[] keyColumns,
            Func<T, string[]> keyParts, string leftOutMeans) where T : class
        {
            var lines = new List<string>();
            if (tab == null || tab.Valid.Count == 0) return lines;

            var firstRow = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            var repeats = new Dictionary<string, Repeat>(StringComparer.OrdinalIgnoreCase);
            var order = new List<Repeat>();
            var kept = new List<T>(tab.Valid.Count);
            int leftOut = 0;

            foreach (var row in tab.Valid)
            {
                string compare, display;
                if (row == null || !TryKey(keyParts(row), out compare, out display))
                {
                    kept.Add(row);
                    continue;
                }

                if (!firstRow.TryGetValue(compare, out var first))
                {
                    firstRow[compare] = row;
                    kept.Add(row);
                    continue;
                }

                if (!repeats.TryGetValue(compare, out var r))
                {
                    var keyOfFirst = keyParts(first);
                    TryKey(keyOfFirst, out _, out var firstDisplay);
                    r = new Repeat { Display = firstDisplay, Count = 1 };
                    r.Rows.Add(tab.SheetRowOf(first));
                    r.Last = r.Rows[0];
                    repeats[compare] = r;
                    order.Add(r);
                }
                int sheetRow = tab.SheetRowOf(row);
                r.Count++;
                r.Last = sheetRow;
                if (r.Rows.Count < MaxRowsListed) r.Rows.Add(sheetRow);
                leftOut++;
            }

            if (order.Count == 0) return lines;

            tab.Valid.Clear();
            tab.Valid.AddRange(kept);

            string columns = string.Join(" + ", keyColumns);
            foreach (var r in order.Take(MaxKeysNamed))
            {
                string rowsText;
                string lostText;
                if (r.Count <= MaxRowsListed)
                {
                    rowsText = "sheet rows " + string.Join(", ", r.Rows.Select(RowText));
                    var lost = r.Rows.Skip(1).Select(RowText).ToList();
                    lostText = (lost.Count == 1 ? "row " : "rows ") + string.Join(", ", lost) +
                               (lost.Count == 1 ? " is" : " are");
                }
                else
                {
                    rowsText = "sheet rows " + string.Join(", ", r.Rows.Select(RowText)) +
                               $" ... row {RowText(r.Last)} ({r.Count} in all)";
                    lostText = $"the other {r.Count - 1} rows are";
                }

                lines.Add(
                    ConfigCell.Name(label, r.Display, columns) + ConfigCell.Arrow +
                    $"the key is on {r.Count} rows: {rowsText}. Row {RowText(r.Rows[0])} is kept; " +
                    $"{lostText} left out ({leftOutMeans}). " +
                    $"Fix: give each row its own {columns} in the sheet" +
                    FindingCodes.Suffix(FindingCodes.CfgDuplicateKey));
            }

            if (order.Count > MaxKeysNamed)
            {
                int more = order.Count - MaxKeysNamed;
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
