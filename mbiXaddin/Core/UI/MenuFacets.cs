/* ========================================================================================================
 * FILE: MenuFacets.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Turns a MENU_FACET-tagged column into switchable tick rows, and answers which rows survive them.
 *
 * WHY THIS IS NOT A MENU_LAYOUT VALUE. The three layouts are three ARRANGEMENTS of one complete row set;
 * a facet is SUPPRESSION, which is a different kind of thing entirely. Spelling it as a fourth layout
 * would have forced a choice nobody should have to make — Faceted-and-nested or Faceted-and-grouped? —
 * and spelling every combination would have meant twelve values in a hand-typed cell.
 *
 * So the switch is the TAG, not the cell: an entity with a MENU_FACET column gets tick rows under every
 * layout and both sizes, and an entity without one renders exactly as it does today. That also matches
 * where the truth lives — "this table has an attribute worth filtering" is a fact about the DATA, not
 * about how one menu happens to be arranged.
 *
 * PURE, so the whole decision surface is testable: rows in, options and survivors out, no VSTO and no
 * session state. Who is currently hiding what lives in MenuFacetState; drawing lives in the builders.
 *
 * A ROW WITH NO VALUE for a facet column is NEVER hidden. You cannot switch off something a row does not
 * claim, and silently dropping the untagged rows would make a facet delete data rather than filter it.
 * Same rule ExportTreeBuilder already applies to a missing group value.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.UI
{
    /// <summary>One switchable value of one facet column, with the number of rows it accounts for.</summary>
    public sealed class FacetOption
    {
        public string Column { get; set; }
        public string Value { get; set; }

        /// <summary>Rows carrying this value — counted BEFORE any hiding, so the number never moves.</summary>
        public int Count { get; set; }

        /// <summary>True when the reader has switched this value off.</summary>
        public bool Hidden { get; set; }

        /// <summary>The stable identity used by the state store and the ribbon control's tag.</summary>
        public string Key => MenuFacets.KeyOf(Column, Value);
    }

    /// <summary>What a facet pass produced: the switches to draw, and the rows left to draw them over.</summary>
    public sealed class FacetView
    {
        public IReadOnlyList<FacetOption> Options { get; set; }
        public IReadOnlyList<IReadOnlyDictionary<string, string>> Rows { get; set; }

        /// <summary>Rows before hiding. Kept so the menu can say "Showing 50 of 63" honestly.</summary>
        public int TotalRows { get; set; }

        public int ShownRows => Rows?.Count ?? 0;

        /// <summary>
        /// Is anything being withheld? The menu MUST say so when this is true. A filtered list that does
        /// not announce itself reads as the whole set, which is the one thing it is not — the same rule
        /// the export tree already applies to its own row cap.
        /// </summary>
        public bool IsFiltered => ShownRows < TotalRows;
    }

    public static class MenuFacets
    {
        /// <summary>
        /// Column and value joined by a character that cannot occur in sheet data, so two facet columns
        /// holding the same value stay distinct and no separator has to be escaped.
        /// </summary>
        private const char Sep = '';

        public static string KeyOf(string column, string value)
            => (column ?? string.Empty) + Sep + (value ?? string.Empty);

        /// <summary>
        /// Builds the switches and applies them.
        /// </summary>
        /// <param name="hidden">
        /// Keys currently switched OFF, from <see cref="MenuFacetState"/>. Null or empty means everything
        /// shows — the state a session starts in and returns to when Excel restarts.
        /// </param>
        public static FacetView Build(
            IReadOnlyList<IReadOnlyDictionary<string, string>> rows,
            IReadOnlyList<string> facetCols,
            IReadOnlyCollection<string> hidden)
        {
            var all = rows ?? new List<IReadOnlyDictionary<string, string>>();

            if (facetCols == null || facetCols.Count == 0)
                return new FacetView { Options = new List<FacetOption>(), Rows = all, TotalRows = all.Count };

            var off = hidden as ISet<string>
                      ?? new HashSet<string>(hidden ?? new string[0], StringComparer.Ordinal);

            var options = new List<FacetOption>();

            foreach (string col in facetCols)
            {
                if (string.IsNullOrWhiteSpace(col)) continue;

                // Ordered by count descending then alphabetically: the switch that hides the most is the
                // one a reader is looking for, and a stable tiebreak keeps the block from reshuffling
                // between opens over equal counts.
                var values = all
                    .Select(r => Value(r, col))
                    .Where(v => v != null)
                    .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new FacetOption
                    {
                        Column = col,
                        Value = g.Key,
                        Count = g.Count(),
                    })
                    .OrderByDescending(o => o.Count)
                    .ThenBy(o => o.Value, StringComparer.OrdinalIgnoreCase);

                foreach (var o in values)
                {
                    o.Hidden = off.Contains(o.Key);
                    options.Add(o);
                }
            }

            // A single-valued facet column is not a switch, it is a label: turning it off empties the
            // menu and turning it on changes nothing. Drawn, it would look like a control that does not
            // work. Dropped here rather than in the renderer so the count and the drawing agree.
            var usable = options
                .GroupBy(o => o.Column, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .SelectMany(g => g)
                .ToList();

            if (usable.Count == 0)
                return new FacetView { Options = new List<FacetOption>(), Rows = all, TotalRows = all.Count };

            var hiddenKeys = new HashSet<string>(
                usable.Where(o => o.Hidden).Select(o => o.Key), StringComparer.Ordinal);

            var survivors = hiddenKeys.Count == 0
                ? all
                : all.Where(r => Survives(r, usable, hiddenKeys)).ToList();

            return new FacetView { Options = usable, Rows = survivors, TotalRows = all.Count };
        }

        /// <summary>
        /// AND across columns: a row must clear EVERY facet to show. Two facet columns are two
        /// independent questions, and a row that fails one is not rescued by passing the other.
        /// </summary>
        private static bool Survives(
            IReadOnlyDictionary<string, string> row,
            IReadOnlyList<FacetOption> options,
            HashSet<string> hiddenKeys)
        {
            foreach (string col in options.Select(o => o.Column).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string v = Value(row, col);
                if (v == null) continue;   // no claim on this facet — nothing to switch off

                if (hiddenKeys.Contains(KeyOf(col, v))) return false;
            }

            return true;
        }

        /// <summary>Case-insensitive column lookup, matching how the menu row readers already index.</summary>
        private static string Value(IReadOnlyDictionary<string, string> row, string col)
        {
            if (row == null || col == null) return null;

            if (row.TryGetValue(col, out var v))
                return string.IsNullOrWhiteSpace(v) ? null : v.Trim();

            foreach (var kv in row)
                if (string.Equals(kv.Key, col, StringComparison.OrdinalIgnoreCase))
                    return string.IsNullOrWhiteSpace(kv.Value) ? null : kv.Value.Trim();

            return null;
        }
    }
}
