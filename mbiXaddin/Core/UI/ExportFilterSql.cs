/* ========================================================================================================
 * FILE: ExportFilterSql.cs
 * NAMESPACE: mbiXaddin.Core.UI
 * --------------------------------------------------------------------------------------------------------
 * Turns an export-tree node's filter path into a PARAMETERIZED WHERE fragment plus the values to bind.
 *
 * This is the one place where data crosses into SQL, so it is deliberately pure and unit-tested rather
 * than buried in the engine. Values come from scraped sources — one real Sika category is
 * "Epoxy & Cement Flooring" — and none of them is ever placed in the returned SQL text. Only parameter
 * NAMES appear there; the values go back to the caller to bind.
 *
 * Column names are metadata, not data, but they are still bracket-quoted with ']' stripped: that is the
 * only breakout character inside a bracketed SQLite identifier, and the rule already applied by
 * Infrastructure.Database.SqlIdentifier. This file cannot reference that type (it must stay
 * dependency-free for the net8 test link), so the rule is restated, not imported.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace mbiXaddin.Core.UI
{
    /// <summary>A WHERE fragment and the parameter values it references.</summary>
    public sealed class ExportFilterQuery
    {
        /// <summary>Empty when the path is empty — i.e. export everything.</summary>
        public string Where { get; set; } = string.Empty;

        /// <summary>Parameter name (including the leading @) to the raw value to bind.</summary>
        public IReadOnlyDictionary<string, string> Parameters { get; set; }
            = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public static class ExportFilterSql
    {
        /// <summary>
        /// Builds the fragment for a node's path. One step becomes <c>[col] = @g0_0</c>; a step whose
        /// group merged several spellings becomes <c>[col] IN (@g0_0, @g0_1)</c> — every spelling the
        /// node counted, so the export returns exactly the rows the menu promised.
        /// </summary>
        public static ExportFilterQuery Build(IReadOnlyList<ExportFilterStep> path)
        {
            var q = new ExportFilterQuery();
            if (path == null || path.Count == 0) return q;

            var parms = new Dictionary<string, string>(StringComparer.Ordinal);
            var clauses = new List<string>(path.Count);

            for (int i = 0; i < path.Count; i++)
            {
                var step = path[i];
                if (step == null || string.IsNullOrWhiteSpace(step.Column)) continue;

                string col = Bracket(step.Column);
                var values = (step.Values ?? new List<string>()).Where(v => v != null).ToList();

                if (values.Count == 0)
                {
                    // A step with a column but no values cannot describe any row. Matching nothing is the
                    // honest reading; omitting the clause would silently widen the export to everything.
                    clauses.Add("1 = 0");
                    continue;
                }

                var names = new List<string>(values.Count);
                for (int v = 0; v < values.Count; v++)
                {
                    string name = "@g" + i.ToString(CultureInfo.InvariantCulture)
                                       + "_" + v.ToString(CultureInfo.InvariantCulture);
                    parms[name] = values[v];
                    names.Add(name);
                }

                clauses.Add(names.Count == 1
                    ? col + " = " + names[0]
                    : col + " IN (" + string.Join(", ", names) + ")");
            }

            q.Where = string.Join(" AND ", clauses);
            q.Parameters = parms;
            return q;
        }

        /// <summary>
        /// <c>[name]</c> with ']' removed — the single character that could close the bracket early.
        /// Mirrors Infrastructure.Database.SqlIdentifier.BracketQuote, which this file may not reference.
        /// </summary>
        private static string Bracket(string name)
            => "[" + (name ?? string.Empty).Trim().Replace("]", string.Empty) + "]";
    }
}
