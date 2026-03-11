/* ========================================================================================================
 * FILE: SqlBuilderService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Generates all SQLite DDL and DML SQL strings from TableMetadataContext.
 * No direct DB calls — pure string generation only.
 * LocalDbManager executes everything this service produces.
 *
 * ADAPTED FROM: mbiExcelAddIn.Infrastructure.Services.SqlBuilderService (v1)
 *   + Kept  : Sanitize, MapToSqliteType, index strategy, composite PK, conflict clauses
 *   + Changed: TableSchema → TableMetadataContext, SqlDataType → ColumnDataType,
 *              static class → injectable service (IDatabaseService pattern)
 *              col.AttributeKey → col.ATTRIBUTE_KEY (UPPER_SNAKE_CASE property names)
 *
 * METHODS:
 *   DDL  → BuildCreateTable, BuildIndexScript, BuildDropTable
 *   DML  → BuildInsert, BuildUpsert, BuildTruncate, BuildSelect, BuildSelectWhere
 *   UTIL → Sanitize, MapToSqliteType
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using mbiXaddin.Core.Constants;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;

namespace mbiXaddin.Infrastructure.Database
{
    /// <summary>
    /// Generates SQLite DDL and DML strings from TableMetadataContext.
    /// Registered as a singleton in AddinServices.
    /// All methods are pure — no side effects, no DB calls.
    /// </summary>
    public class SqlBuilderService
    {
        // ============================================================
        // SECTION 1: DDL — CREATE TABLE
        // ============================================================

        /// <summary>
        /// Generates a CREATE TABLE IF NOT EXISTS statement for the given context.
        /// Uses only persisted columns (IS_VIRTUAL = false).
        /// Supports composite primary keys.
        /// </summary>
        public string BuildCreateTable(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var cols = context.PersistedColumns
                              .OrderBy(c => c.ORDINAL_POS)
                              .ToList();

            if (cols.Count == 0)
                throw new InvalidOperationException(
                    $"Table '{context.EntityKey}' has no persisted columns. Cannot build CREATE TABLE.");

            string tableName = Sanitize(context.EntityKey);
            var sb = new StringBuilder(cols.Count * 80);

            sb.AppendLine($"CREATE TABLE IF NOT EXISTS [{tableName}] (");

            var definitions = new List<string>(cols.Count + 1);
            var pkCols = new List<string>();

            foreach (var col in cols)
            {
                string colName = Sanitize(col.ATTRIBUTE_KEY);
                string sqlType = MapToSqliteType(col.DATA_TYPE);
                string nullable = (col.IS_MANDATORY || col.IS_PK) ? "NOT NULL" : "NULL";

                definitions.Add($"    [{colName}] {sqlType} {nullable}");

                if (col.IS_PK)
                    pkCols.Add($"[{colName}]");
            }

            // Composite or single PK constraint
            if (pkCols.Count > 0)
                definitions.Add($"    PRIMARY KEY ({string.Join(", ", pkCols)})");

            sb.Append(string.Join(",\n", definitions));
            sb.AppendLine("\n);");

            return sb.ToString();
        }

        // ============================================================
        // SECTION 2: DDL — INDICES
        // ============================================================

        /// <summary>
        /// Generates CREATE INDEX statements for searchable non-PK columns.
        ///
        /// Indexing strategy (same as v1):
        ///   Skip: PK columns (auto-indexed by SQLite), BLOB and TEXT columns (too large)
        ///   Index: columns ending in _ID, _KEY, _REF, _CODE (FK and lookup patterns)
        ///   Index: SemanticRole PRICE, QTY, CONV_FACTOR (engine access patterns)
        /// </summary>
        public string BuildIndexScript(TableMetadataContext context)
        {
            if (context == null) return string.Empty;

            string tableName = Sanitize(context.EntityKey);
            var sb = new StringBuilder();

            foreach (var col in context.PersistedColumns)
            {
                if (col.IS_PK) continue;
                if (col.DATA_TYPE == ColumnDataType.BLOB) continue;

                string colKey = col.ATTRIBUTE_KEY;
                bool isSearchable =
                    colKey.EndsWith("_ID", StringComparison.OrdinalIgnoreCase) ||
                    colKey.EndsWith("_KEY", StringComparison.OrdinalIgnoreCase) ||
                    colKey.EndsWith("_REF", StringComparison.OrdinalIgnoreCase) ||
                    colKey.EndsWith("_CODE", StringComparison.OrdinalIgnoreCase);

                bool isEngineColumn =
                    col.SEMANTIC_ROLE == SemanticRole.PRICE ||
                    col.SEMANTIC_ROLE == SemanticRole.QTY ||
                    col.SEMANTIC_ROLE == SemanticRole.CONV_FACTOR ||
                    col.SEMANTIC_ROLE == SemanticRole.CONV_SOURCE ||
                    col.SEMANTIC_ROLE == SemanticRole.CONV_TARGET;

                if (!isSearchable && !isEngineColumn) continue;

                string safeCol = Sanitize(colKey);
                string indexName = $"IDX_{tableName}_{safeCol}";
                sb.AppendLine(
                    $"CREATE INDEX IF NOT EXISTS [{indexName}] ON [{tableName}] ([{safeCol}]);");
            }

            return sb.ToString();
        }

        // ============================================================
        // SECTION 3: DDL — DROP TABLE
        // ============================================================

        /// <summary>
        /// Generates a DROP TABLE IF EXISTS statement.
        /// </summary>
        public string BuildDropTable(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            return $"DROP TABLE IF EXISTS [{Sanitize(entityKey)}];";
        }

        // ============================================================
        // SECTION 4: DML — INSERT / UPSERT
        // ============================================================

        /// <summary>
        /// Generates a parameterized INSERT statement based on the table's STORAGE_STRATEGY.
        ///
        ///   ReplaceAll  → INSERT OR REPLACE  (safe: called after TruncateTable)
        ///   MergeUpsert → INSERT OR REPLACE  (upsert by PK)
        ///   Append      → INSERT OR IGNORE   (skip duplicate PKs silently)
        ///
        /// Parameters are named @ATTRIBUTE_KEY (matching the column ATTRIBUTE_KEY).
        /// </summary>
        public string BuildInsert(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            return BuildInsert(
                context.EntityKey,
                context.PersistedColumns,
                context.Definition.STORAGE_STRATEGY);
        }

        /// <summary>
        /// Overload — builds INSERT for an explicit column list and strategy.
        /// Used by DataIngestionService when processing per-profile columns.
        /// </summary>
        public string BuildInsert(
            string entityKey,
            IEnumerable<SchemaRuleEntity> columns,
            UpdateStrategy strategy)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            var colList = columns?
                .Where(c => !c.IS_VIRTUAL)
                .OrderBy(c => c.ORDINAL_POS)
                .ToList();

            if (colList == null || colList.Count == 0)
                throw new InvalidOperationException(
                    $"No persisted columns found for INSERT on '{entityKey}'.");

            string tableName = Sanitize(entityKey);
            string verb = MapStrategyToVerb(strategy);

            var colNames = colList.Select(c => $"[{Sanitize(c.ATTRIBUTE_KEY)}]");
            var paramNames = colList.Select(c => $"@{c.ATTRIBUTE_KEY}");

            return $"{verb} INTO [{tableName}] " +
                   $"({string.Join(", ", colNames)}) " +
                   $"VALUES ({string.Join(", ", paramNames)});";
        }

        // ============================================================
        // SECTION 5: DML — SELECT
        // ============================================================

        /// <summary>
        /// Generates a SELECT for all visible columns, ordered by ORDINAL_POS.
        /// </summary>
        public string BuildSelectAll(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            string tableName = Sanitize(context.EntityKey);
            var cols = context.VisibleColumns
                              .OrderBy(c => c.ORDINAL_POS)
                              .Select(c => $"[{Sanitize(c.ATTRIBUTE_KEY)}]");

            return $"SELECT {string.Join(", ", cols)} FROM [{tableName}];";
        }

        /// <summary>
        /// Generates a SELECT with a single WHERE clause on the PK column.
        /// Parameter: @PK_VALUE
        /// </summary>
        public string BuildSelectByPk(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var pk = context.PrimaryKeyColumn;
            if (pk == null)
                throw new InvalidOperationException(
                    $"Table '{context.EntityKey}' has no PK column. Cannot build SELECT by PK.");

            string tableName = Sanitize(context.EntityKey);
            var cols = context.VisibleColumns
                              .OrderBy(c => c.ORDINAL_POS)
                              .Select(c => $"[{Sanitize(c.ATTRIBUTE_KEY)}]");

            return $"SELECT {string.Join(", ", cols)} " +
                   $"FROM [{tableName}] " +
                   $"WHERE [{Sanitize(pk.ATTRIBUTE_KEY)}] = @PK_VALUE;";
        }

        /// <summary>
        /// Generates a SELECT with a WHERE clause on a specific column.
        /// Parameter: @FILTER_VALUE
        /// </summary>
        public string BuildSelectWhere(TableMetadataContext context, string filterColumn)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (string.IsNullOrWhiteSpace(filterColumn))
                throw new ArgumentNullException(nameof(filterColumn));

            string tableName = Sanitize(context.EntityKey);
            var cols = context.VisibleColumns
                              .OrderBy(c => c.ORDINAL_POS)
                              .Select(c => $"[{Sanitize(c.ATTRIBUTE_KEY)}]");

            return $"SELECT {string.Join(", ", cols)} " +
                   $"FROM [{tableName}] " +
                   $"WHERE [{Sanitize(filterColumn)}] = @FILTER_VALUE;";
        }

        /// <summary>
        /// Generates a SELECT COUNT(*) for a table.
        /// </summary>
        public string BuildCount(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            return $"SELECT COUNT(*) FROM [{Sanitize(entityKey)}];";
        }

        // ============================================================
        // SECTION 6: DML — TRUNCATE
        // ============================================================

        /// <summary>
        /// SQLite has no TRUNCATE — generates DELETE FROM instead.
        /// Used for ReplaceAll strategy before BulkInsert.
        /// </summary>
        public string BuildTruncate(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            return $"DELETE FROM [{Sanitize(entityKey)}];";
        }

        // ============================================================
        // SECTION 7: BATCH — Full setup script for a table
        // ============================================================

        /// <summary>
        /// Generates the full setup script for a table:
        ///   1. CREATE TABLE IF NOT EXISTS
        ///   2. All relevant CREATE INDEX statements
        ///
        /// Pass to LocalDbManager.ExecuteNonQuery() once on first sync.
        /// </summary>
        public string BuildFullSetupScript(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var sb = new StringBuilder();
            sb.AppendLine("-- ========================================");
            sb.AppendLine($"-- Table: {context.EntityKey}");
            sb.AppendLine("-- ========================================");
            sb.AppendLine(BuildCreateTable(context));
            sb.AppendLine(BuildIndexScript(context));
            return sb.ToString();
        }

        // ============================================================
        // SECTION 8: UTILITIES
        // ============================================================

        /// <summary>
        /// Sanitizes a string to a safe SQL identifier.
        /// Replaces any character that is not alphanumeric or underscore with '_'.
        /// Fast path: skips replacement if already clean.
        /// </summary>
        public static string Sanitize(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Invalid_Identifier";

            string trimmed = input.Trim();

            // Fast path — already clean
            bool clean = true;
            foreach (char c in trimmed)
            {
                if (!char.IsLetterOrDigit(c) && c != '_') { clean = false; break; }
            }
            if (clean) return trimmed;

            // Slow path — replace invalid chars
            var arr = trimmed.ToCharArray();
            for (int i = 0; i < arr.Length; i++)
                if (!char.IsLetterOrDigit(arr[i]) && arr[i] != '_')
                    arr[i] = '_';

            return new string(arr);
        }

        /// <summary>
        /// Maps ColumnDataType to the correct SQLite type affinity.
        /// </summary>
        public static string MapToSqliteType(ColumnDataType type)
        {
            switch (type)
            {
                case ColumnDataType.INT:
                case ColumnDataType.BOOL: return "INTEGER";
                case ColumnDataType.DECIMAL:
                case ColumnDataType.PERCENTAGE: return "NUMERIC";
                case ColumnDataType.BLOB: return "BLOB";
                // TEXT affinity covers: TEXT, DATE, DATETIME, GUID, JSON
                default: return "TEXT";
            }
        }

        private static string MapStrategyToVerb(UpdateStrategy strategy)
        {
            switch (strategy)
            {
                case UpdateStrategy.ReplaceAll:
                case UpdateStrategy.MergeUpsert: return "INSERT OR REPLACE";
                case UpdateStrategy.Append: return "INSERT OR IGNORE";
                default: return "INSERT";
            }
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — SqlBuilderService
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION (AddinServices.cs):
 *   services.AddSingleton<SqlBuilderService>();
 *
 * WHO CALLS THIS:
 *   MetadataOrchestrator  → BuildFullSetupScript()  on first sync of a table
 *   DataIngestionService  → BuildInsert()            per row during sync
 *   DynamicQueryService   → BuildSelectAll/ByPk/Where()  for UI data loading
 *   LocalDbManager        → BuildTruncate()          for ReplaceAll strategy
 *
 * TYPICAL FIRST-SYNC FLOW:
 *   var sql = builder.BuildFullSetupScript(context);   // CREATE TABLE + INDEX
 *   db.ExecuteNonQuery(sql);
 *
 * TYPICAL DATA SYNC FLOW:
 *   if (strategy == ReplaceAll) db.TruncateTable(context.EntityKey);
 *   var insertSql = builder.BuildInsert(context);
 *   db.ExecuteBulkInsert(context.EntityKey, rows, replaceOnConflict: true);
 *
 * PARAMETER NAMING CONVENTION:
 *   BuildInsert()       → parameters named @ATTRIBUTE_KEY  (e.g. @UNIT_PRICE)
 *   BuildSelectByPk()   → parameter named  @PK_VALUE
 *   BuildSelectWhere()  → parameter named  @FILTER_VALUE
 *
 * SQLITE TYPE MAPPING:
 *   INT / BOOL          → INTEGER
 *   DECIMAL / PERCENTAGE→ NUMERIC   (high-precision, no floating-point errors)
 *   BLOB                → BLOB
 *   TEXT / DATE / DATETIME
 *   GUID / JSON         → TEXT      (ISO8601 dates stored as TEXT — SQLite convention)
 *
 * INDEX STRATEGY:
 *   Indexed automatically: columns ending in _ID, _KEY, _REF, _CODE
 *   Indexed for engine:    SemanticRole = PRICE, QTY, CONV_FACTOR, CONV_SOURCE, CONV_TARGET
 *   Never indexed:         BLOB columns, PK columns (already indexed by SQLite)
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */