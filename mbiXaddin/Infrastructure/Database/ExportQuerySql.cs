/* ========================================================================================================
 * FILE: ExportQuerySql.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Pure, dependency-free builder for the EXPORT READ query:
 *     SELECT * FROM [Entity] [WHERE <filter>] [ORDER BY <sort>]
 *
 * WHERE_FILTER / SORT_BY are raw SQL fragments authored in trusted metadata (SYS_EXPORT_VIEWS), so they
 * are appended verbatim — but a basic guard drops any statement terminator (';') to keep a filter/sort
 * value from chaining a second statement, and ']' is stripped from the table identifier so it cannot
 * break out of the bracket quoting.
 *
 * RELATION TO SqlBuilderService: that class builds context-driven SELECTs over NAMED visible columns and
 * is tied to TableMetadataContext/HashUtility (so it is not unit-testable in isolation and is not
 * view-aware). This builder covers the distinct "SELECT * + view filter/sort" read used by ExportEngine
 * and is deliberately dependency-free so it can be unit-tested (string shape + a real in-memory SQLite).
 * ======================================================================================================== */

using System;
using System.Text;

namespace mbiXaddin.Infrastructure.Database
{
    public static class ExportQuerySql
    {
        /// <summary>
        /// Builds <c>SELECT * FROM [tableName]</c> with optional raw WHERE and ORDER BY fragments.
        /// </summary>
        public static string BuildSelect(string tableName, string whereFilter = null, string sortBy = null)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("tableName is required.", nameof(tableName));

            // Bracket-quote the identifier; strip ']' so the name cannot break out of the quoting.
            string safeTable = tableName.Trim().Replace("]", "");

            var sql = new StringBuilder();
            sql.Append("SELECT * FROM [").Append(safeTable).Append("]");

            string where = CleanFragment(whereFilter);
            if (where.Length > 0) sql.Append(" WHERE ").Append(where);

            string order = CleanFragment(sortBy);
            if (order.Length > 0) sql.Append(" ORDER BY ").Append(order);

            return sql.ToString();
        }

        /// <summary>
        /// Normalizes a raw SQL fragment from trusted metadata: trims, and drops anything from the first
        /// statement terminator (';') onward so the fragment cannot chain a second statement.
        /// </summary>
        private static string CleanFragment(string fragment)
        {
            if (string.IsNullOrWhiteSpace(fragment)) return "";
            string f = fragment.Trim();
            int semicolon = f.IndexOf(';');
            if (semicolon >= 0) f = f.Substring(0, semicolon).Trim();
            return f;
        }
    }
}
