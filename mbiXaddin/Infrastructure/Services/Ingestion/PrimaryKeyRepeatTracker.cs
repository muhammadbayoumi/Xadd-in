/* ========================================================================================================
 * FILE: PrimaryKeyRepeatTracker.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Finds a primary key that repeats inside one sync write (#951). A data table's key (IS_PK; for the Codes
 * Library it is CodeKey, also its MENU_KEY) can repeat in the source sheet. SQLite then keeps one row: the
 * first under "INSERT OR IGNORE", the last under "INSERT OR REPLACE" (MergeUpsert). Before #951 the only
 * trace was a dupIgnored count that named no key, and that count is 0 under OR REPLACE. #947 was this
 * case: CodeLibrary IDs 2 and 3 both had EC0-GEN-2002, and one document left the menu without a word.
 *
 * The tracker sees every mapped row of one write session, in order, and remembers where each key was
 * first seen. It names each repeated key, the sheet rows that carry it, and which row sync keeps. Repeats
 * are counted as skipped (OR IGNORE) or replaced (OR REPLACE).
 *
 * Scope: rows of ONE write. A key that matches a row already in the table from an earlier sync is not a
 * repeat in the source: MergeUpsert overwrites it on purpose.
 *
 * The lines follow [GUIDE] Log.md: Warn (the owner fixes the sheet, sync goes on, §2.4), the table first so the
 * Log Viewer's Table filter finds it, and the code once at the end (§2.6).
 *
 * Pure (its one dependency is FindingCodes), so Sync.Tests and SyncDb.Tests link it, like BatchAccumulator.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>One sheet row that carries a key: the source it came from and its row number in the sheet.</summary>
    public readonly struct PrimaryKeyRowRef
    {
        public string SourceKey { get; }
        public int SheetRow { get; }

        public PrimaryKeyRowRef(string sourceKey, int sheetRow)
        {
            SourceKey = sourceKey;
            SheetRow = sheetRow;
        }
    }

    /// <summary>A key that appears on more than one row of the write, with every row that carries it, in order.</summary>
    public sealed class PrimaryKeyRepeat
    {
        public string Key { get; }
        public IReadOnlyList<PrimaryKeyRowRef> Rows => _rows;
        private readonly List<PrimaryKeyRowRef> _rows;

        internal PrimaryKeyRepeat(string key, PrimaryKeyRowRef first)
        {
            Key = key;
            _rows = new List<PrimaryKeyRowRef> { first };
        }

        internal void Add(PrimaryKeyRowRef row) => _rows.Add(row);
    }

    public sealed class PrimaryKeyRepeatTracker
    {
        /// <summary>
        /// How many repeated keys are named one by one; the rest are counted in the summary line. This
        /// session's own number (#951), not from a reference: it keeps a sheet whose key column is mapped
        /// wrong (every row the same key) from writing thousands of warnings.
        /// </summary>
        public const int MaxKeysNamed = 20;

        // Separates the parts of a composite key. U+001F (unit separator) does not occur in sheet text.
        private const char PartSeparator = '\u001F';

        private readonly string _entityKey;
        private readonly string[] _pkColumns;
        private readonly bool _replaceOnConflict;

        // First row seen for every key, and the repeats in the order their key first repeated.
        private readonly Dictionary<string, PrimaryKeyRowRef> _firstSeen = new Dictionary<string, PrimaryKeyRowRef>(StringComparer.Ordinal);
        private readonly Dictionary<string, PrimaryKeyRepeat> _repeatsByKey = new Dictionary<string, PrimaryKeyRepeat>(StringComparer.Ordinal);
        private readonly List<PrimaryKeyRepeat> _repeats = new List<PrimaryKeyRepeat>();

        /// <param name="entityKey">The local table, for the messages.</param>
        /// <param name="pkColumns">The table's IS_PK columns, in key order. Empty or null: the table has no key and nothing is tracked.</param>
        /// <param name="replaceOnConflict">True when the write is "INSERT OR REPLACE" (MergeUpsert): the last row wins. False: "OR IGNORE", the first row wins.</param>
        public PrimaryKeyRepeatTracker(string entityKey, IEnumerable<string> pkColumns, bool replaceOnConflict)
        {
            _entityKey = entityKey ?? "";
            _pkColumns = (pkColumns ?? Enumerable.Empty<string>())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToArray();
            _replaceOnConflict = replaceOnConflict;
        }

        /// <summary>True when the table has a primary key, so rows are tracked.</summary>
        public bool IsTracking => _pkColumns.Length > 0;

        /// <summary>The keys that repeat, in the order each first repeated.</summary>
        public IReadOnlyList<PrimaryKeyRepeat> Repeats => _repeats;

        /// <summary>Rows that "OR IGNORE" does not load, because an earlier row has their key.</summary>
        public int RowsSkipped { get; private set; }

        /// <summary>Rows that "OR REPLACE" overwrites with a later row of the same key.</summary>
        public int RowsReplaced { get; private set; }

        /// <summary>
        /// Records one mapped row. A row with no value in a key column is not tracked: the column is
        /// NOT NULL, so the insert fails on its own and never meets another row.
        /// </summary>
        public void Observe(IReadOnlyDictionary<string, object> row, string sourceKey, int sheetRow)
        {
            if (!IsTracking || row == null) return;

            string key = BuildKey(row);
            if (key == null) return;

            var here = new PrimaryKeyRowRef(sourceKey, sheetRow);
            if (!_firstSeen.TryGetValue(key, out var first))
            {
                _firstSeen[key] = here;
                return;
            }

            if (!_repeatsByKey.TryGetValue(key, out var repeat))
            {
                repeat = new PrimaryKeyRepeat(DisplayKey(key), first);
                _repeatsByKey[key] = repeat;
                _repeats.Add(repeat);
            }
            repeat.Add(here);

            if (_replaceOnConflict) RowsReplaced++;
            else RowsSkipped++;
        }

        /// <summary>
        /// The warnings to log: one per repeated key, up to <see cref="MaxKeysNamed"/>, then one summary
        /// line with the counts. Empty when no key repeats.
        /// </summary>
        public IReadOnlyList<string> BuildWarnings()
        {
            var lines = new List<string>();
            if (_repeats.Count == 0) return lines;

            string column = string.Join(" + ", _pkColumns);
            foreach (var r in _repeats.Take(MaxKeysNamed))
            {
                var kept = _replaceOnConflict ? r.Rows[r.Rows.Count - 1] : r.Rows[0];
                var lost = r.Rows.Where(x => !x.Equals(kept)).ToList();
                bool oneSource = r.Rows.Select(x => x.SourceKey ?? "").Distinct(StringComparer.Ordinal).Count() == 1;
                string where = oneSource ? $" of source '{r.Rows[0].SourceKey}'" : "";
                string verb = _replaceOnConflict ? "overwritten by a later row" : "not loaded";

                lines.Add(
                    $"[{_entityKey}] Key '{r.Key}' ({column}) is on {r.Rows.Count} rows{where}: " +
                    $"{Rows(r.Rows, oneSource)}. Sync keeps {Rows(new[] { kept }, oneSource)}; " +
                    $"{Rows(lost, oneSource)} {(lost.Count == 1 ? "is" : "are")} {verb}. " +
                    $"Fix: give each row its own {column} in the sheet" +
                    FindingCodes.Suffix(FindingCodes.IngDuplicateKey));
            }

            int notNamed = _repeats.Count - Math.Min(_repeats.Count, MaxKeysNamed);
            var summary = new StringBuilder();
            summary.Append($"[{_entityKey}] {_repeats.Count} key(s) repeat in this sync; ")
                   .Append(_replaceOnConflict
                       ? $"{RowsReplaced} row(s) replaced by a later row of the same key"
                       : $"{RowsSkipped} row(s) skipped because an earlier row has the same key");
            if (notNamed > 0)
                summary.Append($"; {notNamed} more key(s) not named above");
            summary.Append(FindingCodes.Suffix(FindingCodes.IngDuplicateKey));
            lines.Add(summary.ToString());
            return lines;
        }

        // ── helpers ──────────────────────────────────────────────────────────────

        private string BuildKey(IReadOnlyDictionary<string, object> row)
        {
            if (_pkColumns.Length == 1)
                return Part(row, _pkColumns[0]);

            var sb = new StringBuilder();
            for (int i = 0; i < _pkColumns.Length; i++)
            {
                string part = Part(row, _pkColumns[i]);
                if (part == null) return null;
                if (i > 0) sb.Append(PartSeparator);
                sb.Append(part);
            }
            return sb.ToString();
        }

        // The value as SQLite compares it: the PRIMARY KEY has no COLLATE clause (SqlBuilderService), so
        // "A" and "a" are two keys. Numbers are written invariantly so 2 and 2.0 of the same type agree.
        private static string Part(IReadOnlyDictionary<string, object> row, string column)
        {
            if (!row.TryGetValue(column, out var v) || v == null || v is DBNull) return null;
            string s = v is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : v.ToString();
            return s;
        }

        private static string DisplayKey(string key) => key.Replace(PartSeparator, '|');

        // "sheet row 4", "sheet rows 3, 4", or, across sources, "sheet row 3 of 'A', sheet row 5 of 'B'".
        private static string Rows(IReadOnlyList<PrimaryKeyRowRef> rows, bool oneSource)
        {
            if (oneSource)
                return (rows.Count == 1 ? "sheet row " : "sheet rows ") +
                       string.Join(", ", rows.Select(r => r.SheetRow.ToString(CultureInfo.InvariantCulture)));
            return string.Join(", ", rows.Select(r =>
                $"sheet row {r.SheetRow.ToString(CultureInfo.InvariantCulture)} of '{r.SourceKey}'"));
        }
    }
}
