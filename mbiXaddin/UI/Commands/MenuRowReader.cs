/* ========================================================================================================
 * FILE: MenuRowReader.cs
 * NAMESPACE: mbiXaddin.UI.Commands
 * --------------------------------------------------------------------------------------------------------
 * The ONE way a data-driven ribbon menu reads its rows out of SQLite.
 *
 * LibraryMenuBuilder (enumerates rows) and ExportTreeMenuBuilder (aggregates them) each resolve a
 * DIFFERENT set of columns from the entity's SEMANTIC_ROLE tags — that part is genuinely per-builder and
 * stays with the builder. Everything after it was byte-identical in both: sanitize the column list, build
 * the SELECT, run it, and materialise each DataRow into a case-insensitive dictionary. That duplicate is
 * what lives here.
 *
 * WHY IT IS ITS OWN SEAM. This read runs on the UI thread inside a menu's ItemsLoading callback, once per
 * open, per menu. Concentrating it in one place means any future caching, row cap, or instrumentation is
 * added ONCE and every builder — including ones not written yet — inherits it. Adding it per-builder is
 * how the two copies came to exist in the first place.
 * ======================================================================================================== */

using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace mbiXaddin.UI.Commands
{
    internal static class MenuRowReader
    {
        /// <summary>
        /// Reads <paramref name="columns"/> from <paramref name="entityKey"/> and returns one
        /// case-insensitive dictionary per row.
        ///
        /// The column list is de-duplicated, stripped of blanks and identifier-sanitized. Only the columns
        /// the menu actually needs are selected — never SELECT *.
        /// </summary>
        /// <param name="whereFilter">
        /// Optional raw WHERE body from SYS_EXPORT_VIEWS. Trusted metadata, interpolated as-is — the same
        /// contract ExportEngine uses. Never pass user input here.
        /// </param>
        public static List<IReadOnlyDictionary<string, string>> Read(
            LocalDbManager db, string entityKey, IEnumerable<string> columns, string whereFilter = null)
        {
            var cols = (columns ?? Enumerable.Empty<string>())
                .Where(c => !string.IsNullOrEmpty(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            // Unreachable via either builder (both bail earlier when their required role column is
            // missing), but an empty list would otherwise emit "SELECT  FROM [x]" — fail as no rows.
            if (cols.Count == 0 || db == null || string.IsNullOrWhiteSpace(entityKey))
                return new List<IReadOnlyDictionary<string, string>>();

            string select = string.Join(", ", cols.Select(c => $"[{SqlBuilderService.Sanitize(c)}]"));
            string sql = $"SELECT {select} FROM [{SqlBuilderService.Sanitize(entityKey)}]";
            if (!string.IsNullOrWhiteSpace(whereFilter))
                sql += $" WHERE {whereFilter}";
            sql += ";";

            var dt = db.ExecuteDataTable(sql);
            var result = new List<IReadOnlyDictionary<string, string>>(dt?.Rows.Count ?? 0);
            if (dt == null) return result;

            foreach (DataRow row in dt.Rows)
            {
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataColumn c in dt.Columns)
                {
                    var v = row[c];
                    d[c.ColumnName] = (v == null || v == DBNull.Value) ? null : v.ToString();
                }
                result.Add(d);
            }
            return result;
        }
    }
}
