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
 *
 * WithRegion adds the region clause, and the region's code is bound, never written into the text (#859).
 * ======================================================================================================== */

using System;
using System.Text;

namespace mbiXaddin.Infrastructure.Database
{
    public static class ExportQuerySql
    {
        /// <summary>The bound parameter that carries the chosen region's code, for example "SA".</summary>
        public const string RegionParameter = "@region";

        /// <summary>
        /// The WHERE fragment that keeps only the rows whose country is an active key of the chosen region.
        /// The region's code is never written into the text: the caller binds it as RegionParameter.
        /// </summary>
        public static string WithRegion(string whereFilter, string countryColumn, string regionTable,
            string codeColumn, string keyColumn, string activeColumn)
        {
            if (string.IsNullOrWhiteSpace(regionTable))
                throw new ArgumentException("regionTable is required.", nameof(regionTable));
            if (string.IsNullOrWhiteSpace(codeColumn))
                throw new ArgumentException("codeColumn is required.", nameof(codeColumn));
            if (string.IsNullOrWhiteSpace(keyColumn))
                throw new ArgumentException("keyColumn is required.", nameof(keyColumn));
            if (string.IsNullOrWhiteSpace(activeColumn))
                throw new ArgumentException("activeColumn is required.", nameof(activeColumn));

            string filter = CleanFragment(whereFilter);
            if (string.IsNullOrWhiteSpace(countryColumn)) return filter;

            string clause = SqlIdentifier.BracketQuote(countryColumn)
                + " IN (SELECT " + SqlIdentifier.BracketQuote(keyColumn)
                + " FROM " + SqlIdentifier.BracketQuote(regionTable)
                + " WHERE " + SqlIdentifier.BracketQuote(codeColumn) + " = " + RegionParameter
                + " AND " + SqlIdentifier.BracketQuote(activeColumn) + " = 1)";

            return filter.Length == 0 ? clause : "(" + filter + ") AND " + clause;
        }

        /// <summary>
        /// Builds <c>SELECT * FROM [tableName]</c> with optional raw WHERE and ORDER BY fragments, and an
        /// optional row cap. A positive <paramref name="maxRows"/> appends <c>LIMIT n</c> (after ORDER BY),
        /// bounding how many rows the export ever materializes — the primary guard against an unbounded
        /// SELECT * exhausting memory on 32-bit Office. Zero or negative means no limit.
        /// </summary>
        public static string BuildSelect(string tableName, string whereFilter = null, string sortBy = null, int maxRows = 0)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("tableName is required.", nameof(tableName));

            var sql = new StringBuilder();
            sql.Append("SELECT * FROM ").Append(SqlIdentifier.BracketQuote(tableName));

            string where = CleanFragment(whereFilter);
            if (where.Length > 0) sql.Append(" WHERE ").Append(where);

            string order = CleanFragment(sortBy);
            if (order.Length > 0) sql.Append(" ORDER BY ").Append(order);

            // LIMIT must come last (after ORDER BY) so the cap applies to the sorted result.
            if (maxRows > 0)
                sql.Append(" LIMIT ").Append(maxRows.ToString(System.Globalization.CultureInfo.InvariantCulture));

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
