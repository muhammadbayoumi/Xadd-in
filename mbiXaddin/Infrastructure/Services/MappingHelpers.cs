/* ========================================================================================================
 * FILE: MappingHelpers.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The PURE, dependency-light helpers of the row-mapping hot path, extracted from DataIngestionService
 * (god-class decomposition, #10, step 3a). These are deterministic string/number utilities with no pipeline
 * or DB state, so they are unit-testable in isolation (they were previously untested ND1003 complexity
 * hotspots — FindHeader's match modes and EvaluateRowFilter's operator table):
 *
 *   • IsEmptyRow        — fast sampled empty-row detection.
 *   • ResolveHeaderIndex / FindHeader / IsFuzzyMatch — locate a source column by header (Exact / Contains /
 *                         StartsWith / Regex / Fuzzy), the only "dependency" being an optional logger for an
 *                         invalid user regex.
 *   • EvaluateRowFilter — the config-driven keep/drop decision (EQ/NEQ/GT/…/IN/NOT_IN).
 *
 * The stateful mapping methods (MapRow, ExecuteMapping, BuildExecutionPlan, …) live in MappingEngine.
 * ======================================================================================================== */

using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Services
{
    internal static class MappingHelpers
    {
        private const string SourceName = "Ingestion";

        /// <summary>
        /// Fast empty-row detection: checks first 3 cells as sample.
        /// Avoids O(n) scan on every row.
        /// </summary>
        internal static bool IsEmptyRow(string[] cells)
        {
            if (cells == null || cells.Length == 0) return true;

            int check = Math.Min(cells.Length, 3);
            for (int i = 0; i < check; i++)
            {
                if (!string.IsNullOrWhiteSpace(cells[i]))
                    return false;
            }

            // All sampled cells empty — do a full check only if row is short
            if (cells.Length <= 3) return true;

            for (int i = 3; i < cells.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(cells[i]))
                    return false;
            }

            return true;
        }

        internal static int ResolveHeaderIndex(string[] headers, DataMapEntity map, ILoggerService log = null)
        {
            if (map.SOURCE_TYPE != MapSourceType.Header) return -1;
            if (string.IsNullOrWhiteSpace(map.SOURCE_EXPRESSION)) return -1;
            return FindHeader(headers, map.SOURCE_EXPRESSION, map.MATCH_MODE, log);
        }

        internal static int FindHeader(string[] headers, string expr, MapMatchMode mode, ILoggerService log = null)
        {
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i]?.Trim() ?? string.Empty;
                bool match;

                switch (mode)
                {
                    case MapMatchMode.Contains:
                        match = h.IndexOf(expr, StringComparison.OrdinalIgnoreCase) >= 0;
                        break;
                    case MapMatchMode.StartsWith:
                        match = h.StartsWith(expr, StringComparison.OrdinalIgnoreCase);
                        break;
                    case MapMatchMode.Regex:
                        try { match = Regex.IsMatch(h, expr, RegexOptions.IgnoreCase); }
                        catch (ArgumentException rex)
                        {
                            // Invalid user-supplied regex (e.g. unclosed '['): log it so the mapping error
                            // is diagnosable, instead of silently surfacing later as a "header NOT FOUND".
                            log?.LogWarning($"Invalid regex mapping pattern '{expr}': {rex.Message}. Treating as no-match.", SourceName);
                            match = false;
                        }
                        break;
                    case MapMatchMode.Fuzzy:
                        match = IsFuzzyMatch(h, expr);
                        break;
                    default:
                        match = string.Equals(h, expr, StringComparison.OrdinalIgnoreCase);
                        break;
                }

                if (match) return i;
            }
            return -1;
        }

        internal static bool IsFuzzyMatch(string a, string b, int tolerance = 2)
        {
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
            a = a.ToUpperInvariant();
            b = b.ToUpperInvariant();
            if (Math.Abs(a.Length - b.Length) > tolerance) return false;   // cheap early-out

            return TextDistance.Levenshtein(a, b) <= tolerance;   // shared two-row implementation
        }

        /// <summary>
        /// Evaluates a row filter expression against a mapped value.
        /// Returns true = keep row, false = drop row.
        /// Format: "OPERATOR:value" or "OPERATOR" (for NOT_EMPTY/EMPTY)
        /// Supported: EQ, NEQ, GT, LT, GTE, LTE, CONTAINS, NOT_CONTAINS,
        ///            NOT_EMPTY, EMPTY, IN, NOT_IN
        /// </summary>
        internal static bool EvaluateRowFilter(object value, string filter)
        {
            if (string.IsNullOrWhiteSpace(filter)) return true;

            string op, expected;
            int colonIdx = filter.IndexOf(':');
            if (colonIdx > 0)
            {
                op = filter.Substring(0, colonIdx).Trim().ToUpperInvariant();
                expected = filter.Substring(colonIdx + 1).Trim();
            }
            else
            {
                op = filter.Trim().ToUpperInvariant();
                expected = "";
            }

            string actual = value?.ToString()?.Trim() ?? "";

            // Operator list MUST stay in sync with ConfigVocabulary.RowFilterOperators —
            // DataMapEntity.Validate flags unknown operators at fetch time (default: keep the row).
            switch (op)
            {
                case "EQ":
                    return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

                case "NEQ":
                    return !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);

                case "GT":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gv)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ge)
                        && gv > ge;

                case "LT":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal lv)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal le)
                        && lv < le;

                case "GTE":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gtev)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal gtee)
                        && gtev >= gtee;

                case "LTE":
                    return decimal.TryParse(actual, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ltev)
                        && decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal ltee)
                        && ltev <= ltee;

                case "CONTAINS":
                    return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;

                case "NOT_CONTAINS":
                    return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) < 0;

                case "NOT_EMPTY":
                    return !string.IsNullOrWhiteSpace(actual);

                case "EMPTY":
                    return string.IsNullOrWhiteSpace(actual);

                case "IN":
                    var allowed = expected.Split(',');
                    return allowed.Any(a => string.Equals(a.Trim(), actual, StringComparison.OrdinalIgnoreCase));

                case "NOT_IN":
                    var blocked = expected.Split(',');
                    return !blocked.Any(a => string.Equals(a.Trim(), actual, StringComparison.OrdinalIgnoreCase));

                default:
                    return true;
            }
        }
    }
}
