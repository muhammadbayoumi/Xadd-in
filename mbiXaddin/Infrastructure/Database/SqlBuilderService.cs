/* ========================================================================================================
 * FILE: SqlBuilderService.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Generates all SQLite DDL and DML SQL strings from TableMetadataContext.
 * No direct DB calls — pure string generation only.
 * LocalDbManager executes everything this service produces.
 *
 * RESPONSIBILITIES:
 *   DDL  → BuildCreateTable, BuildIndexScript, BuildDropTable, BuildFullSetupScript
 *   DML  → BuildTruncate, BuildSelectAll, BuildSelectByPk, BuildSelectWhere, BuildCount
 *   META → BuildTier1Setup (fixed DDL for the 6 system tables + _SYS_PIPELINE_LOG)
 *   HASH → BuildSchemaHash (fingerprint for schema drift detection)
 *   UTIL → Sanitize, MapToSqliteType
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using mbiXaddin.Core;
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
        // SECTION 1: DDL — CREATE TABLE (for operational tables)
        // ============================================================

        /// <summary>
        /// Generates a CREATE TABLE IF NOT EXISTS statement.
        /// Uses ALL persisted columns (IS_VIRTUAL = false), regardless of IS_VISIBLE or LICENSE_TIER.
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
                    $"Table '{context.EntityKey}' has no persisted columns.");

            string tableName = Sanitize(context.EntityKey);
            var sb = new StringBuilder(cols.Count * 80);

            sb.Append("CREATE TABLE IF NOT EXISTS [").Append(tableName).AppendLine("] (");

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
        /// Strategy:
        ///   Index: columns ending in _ID, _KEY, _REF, _CODE
        ///   Index: SemanticRole PRICE, QTY, CONV_FACTOR, CONV_SOURCE, CONV_TARGET
        ///   Skip:  PK columns (auto-indexed), BLOB columns
        /// </summary>
        public string BuildIndexScript(TableMetadataContext context)
        {
            if (context == null) return string.Empty;

            string tableName = Sanitize(context.EntityKey);
            var sb = new StringBuilder();

            foreach (var col in context.PersistedColumns)
            {
                if (col.IS_PK || col.DATA_TYPE == ColumnDataType.BLOB) continue;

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
                sb.Append("CREATE INDEX IF NOT EXISTS [IDX_").Append(tableName)
                  .Append('_').Append(safeCol).Append("] ON [")
                  .Append(tableName).Append("] ([").Append(safeCol).AppendLine("]);");
            }

            return sb.ToString();
        }

        // ============================================================
        // SECTION 3: DDL — DROP TABLE
        // ============================================================

        public string BuildDropTable(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            return $"DROP TABLE IF EXISTS [{Sanitize(entityKey)}];";
        }

        // ============================================================
        // SECTION 4: DDL — FULL SETUP SCRIPT
        // ============================================================

        /// <summary>
        /// Generates CREATE TABLE + CREATE INDEX in one script.
        /// </summary>
        public string BuildFullSetupScript(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var sb = new StringBuilder();
            sb.AppendLine(BuildCreateTable(context));
            sb.Append(BuildIndexScript(context));
            return sb.ToString();
        }

        // ============================================================
        // SECTION 5: DML — SELECT
        // ============================================================

        /// <summary>
        /// SELECT all visible columns, ordered by ORDINAL_POS.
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
        /// SELECT by primary key. Parameter: @PK_VALUE
        /// </summary>
        public string BuildSelectByPk(TableMetadataContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            var pk = context.PrimaryKeyColumn;
            if (pk == null)
                throw new InvalidOperationException(
                    $"Table '{context.EntityKey}' has no PK column.");

            string tableName = Sanitize(context.EntityKey);
            var cols = context.VisibleColumns
                              .OrderBy(c => c.ORDINAL_POS)
                              .Select(c => $"[{Sanitize(c.ATTRIBUTE_KEY)}]");

            return $"SELECT {string.Join(", ", cols)} FROM [{tableName}] " +
                   $"WHERE [{Sanitize(pk.ATTRIBUTE_KEY)}] = @PK_VALUE;";
        }

        /// <summary>
        /// SELECT with WHERE on a specific column. Parameter: @FILTER_VALUE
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

            return $"SELECT {string.Join(", ", cols)} FROM [{tableName}] " +
                   $"WHERE [{Sanitize(filterColumn)}] = @FILTER_VALUE;";
        }

        /// <summary>
        /// SELECT COUNT(*) for a table.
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

        public string BuildTruncate(string entityKey)
        {
            if (string.IsNullOrWhiteSpace(entityKey))
                throw new ArgumentNullException(nameof(entityKey));

            return $"DELETE FROM [{Sanitize(entityKey)}];";
        }

        // ============================================================
        // SECTION 7: TIER-1 SYSTEM TABLES (Fixed DDL)
        // ============================================================

        /// <summary>
        /// Returns the full DDL script to create all 5 TIER-1 system tables.
        /// These tables store the metadata fetched from Google Sheets.
        /// Fixed schema — columns never change at runtime.
        ///
        /// NOTE: _SYS_DATA_SOURCES intentionally excludes SOURCE_URI (security).
        /// SOURCE_URI stays in memory only — never persisted to disk.
        /// </summary>
        public static string BuildTier1Setup()
        {
            return @"
-- ═══════════════════════════════════════════════════════════
-- TIER-1: System Metadata Tables (ReplaceAll on every sync)
-- ═══════════════════════════════════════════════════════════

CREATE TABLE IF NOT EXISTS [_SYS_DEFINITIONS] (
    ENTITY_KEY        TEXT PRIMARY KEY NOT NULL,
    DISPLAY_NAME      TEXT NOT NULL,
    ENTITY_TYPE       TEXT,
    LICENSE_TIER      TEXT NOT NULL DEFAULT 'Free',
    IS_ACTIVE         INTEGER NOT NULL DEFAULT 1,
    IS_VISIBLE        INTEGER NOT NULL DEFAULT 1,
    STORAGE_STRATEGY  TEXT NOT NULL DEFAULT 'MergeUpsert',
    PARENT_KEY        TEXT,
    VIEW_MODE         TEXT DEFAULT 'Table',
    BUSINESS_DOMAIN   TEXT,
    UX_CONFIG         TEXT,
    SYS_CONFIG        TEXT,
    RIBBON_CONFIG     TEXT,
    EXPORT_CONFIG     TEXT
);

CREATE TABLE IF NOT EXISTS [_SYS_SCHEMA_RULES] (
    ENTITY_KEY        TEXT NOT NULL,
    ATTRIBUTE_KEY     TEXT NOT NULL,
    DISPLAY_HEADER    TEXT,
    ORDINAL_POS       INTEGER DEFAULT 0,
    LICENSE_TIER      TEXT DEFAULT 'Free',
    SEMANTIC_ROLE     TEXT DEFAULT 'NONE',
    DATA_TYPE         TEXT DEFAULT 'TEXT',
    IS_PK             INTEGER DEFAULT 0,
    IS_MANDATORY      INTEGER DEFAULT 0,
    IS_VIRTUAL        INTEGER DEFAULT 0,
    IS_DERIVED        INTEGER DEFAULT 0,
    IS_VISIBLE        INTEGER DEFAULT 1,
    UX_CONFIG         TEXT,
    LOGIC_CONFIG      TEXT,
    PRIMARY KEY (ENTITY_KEY, ATTRIBUTE_KEY)
);

CREATE TABLE IF NOT EXISTS [_SYS_DATA_SOURCES] (
    SOURCE_KEY        TEXT PRIMARY KEY NOT NULL,
    TARGET_ENTITY_KEY TEXT NOT NULL,
    PROFILE_KEY       TEXT NOT NULL,
    SOURCE_REGION     TEXT DEFAULT '',
    VERSION_TAG       TEXT,
    DISPLAY_LABEL     TEXT,
    MIN_LICENSE_REQ   TEXT DEFAULT 'Free',
    IS_ACTIVE         INTEGER DEFAULT 1,
    CONTEXT_PROPS     TEXT,
    RIBBON_CONFIG     TEXT
);

CREATE TABLE IF NOT EXISTS [_SYS_DATA_MAP] (
    PROFILE_KEY            TEXT NOT NULL,
    TARGET_ATTRIBUTE_KEY   TEXT NOT NULL,
    SOURCE_TYPE            TEXT DEFAULT 'Header',
    MATCH_MODE             TEXT DEFAULT 'Exact',
    SOURCE_EXPRESSION      TEXT,
    TRANSFORM_CHAIN        TEXT,
    PROCESS_CONFIG         TEXT,
    PRIMARY KEY (PROFILE_KEY, TARGET_ATTRIBUTE_KEY)
);

CREATE TABLE IF NOT EXISTS [_SYS_CONFIG_PRESETS] (
    PRESET_KEY    TEXT NOT NULL,
    PROP_KEY      TEXT NOT NULL,
    PROP_VALUE    TEXT,
    VAL_TYPE      TEXT DEFAULT 'TEXT',
    TARGET_BAG    TEXT,
    CATEGORY      TEXT,
    DESCRIPTION   TEXT,
    PRIMARY KEY (PRESET_KEY, PROP_KEY)
);

-- ═══════════════════════════════════════════════════════════
-- TIER-1: Pipeline Execution Log
-- Records every event during data sync: validation, mapping,
-- transforms, ingestion, preset resolution, warnings, errors.
-- Used by: PipelineLogger (write), EtlInspectorView (read),
--          DiagnosticsPanel (read), future PipelineReportPanel.
-- Retention: auto-purged after 30 days by PipelineLogger.
-- ═══════════════════════════════════════════════════════════

CREATE TABLE IF NOT EXISTS [_SYS_PIPELINE_LOG] (
    LOG_ID          INTEGER PRIMARY KEY AUTOINCREMENT,

    -- WHO: which entity and source triggered this event
    SESSION_ID      TEXT    NOT NULL,           -- GUID — links all events from one sync run
    ENTITY_KEY      TEXT    NOT NULL,           -- FK → SYS_DEFINITIONS (which table)
    SOURCE_KEY      TEXT,                       -- FK → SYS_DATA_SOURCES (which source, null for entity-level events)

    -- WHAT: the event itself
    EVENT_TYPE      TEXT    NOT NULL,           -- SYNC_START | SYNC_END | VALIDATE | SCHEMA_DRIFT |
                                                -- MAP_RESOLVE | MAP_FAIL | TRANSFORM | TRANSFORM_FAIL |
                                                -- INGEST | ROW_DROP | DEFAULT_USED | TYPE_CONVERT |
                                                -- PRESET_OK | PRESET_FAIL | PRESET_MISSING |
                                                -- WARNING | ERROR | INFO
    SEVERITY        TEXT    NOT NULL DEFAULT 'INFO',  -- INFO | WARN | ERROR | CRITICAL
    MESSAGE         TEXT    NOT NULL,           -- Human-readable event description (English)

    -- CONTEXT: optional structured data for detailed analysis
    COLUMN_KEY      TEXT,                       -- ATTRIBUTE_KEY if event is column-specific
    RAW_VALUE       TEXT,                       -- Original value before transform (if applicable)
    RESOLVED_VALUE  TEXT,                       -- Value after transform / default applied
    DETAILS_JSON    TEXT,                       -- Extra context as JSON (row index, transform chain, etc.)

    -- METRICS: for summary/aggregation
    ROW_COUNT       INTEGER,                   -- Number of rows affected (for INGEST, ROW_DROP events)
    DURATION_MS     INTEGER,                   -- Duration in milliseconds (for SYNC_START→SYNC_END)

    -- WHEN
    CREATED_AT      TEXT    NOT NULL DEFAULT (datetime('now'))
);

-- ═══════════════════════════════════════════════════════════
-- TIER-1: Export Views (multiple views per entity)
-- Enables one entity to appear as multiple menu items,
-- each showing different columns with custom aliases.
-- Used by: RibbonContentBuilder (menu), ExportService (render)
-- ═══════════════════════════════════════════════════════════

CREATE TABLE IF NOT EXISTS [_SYS_EXPORT_VIEWS] (
    VIEW_KEY          TEXT PRIMARY KEY NOT NULL,
    ENTITY_KEY        TEXT NOT NULL,
    LABEL             TEXT,
    SCREEN_TIP        TEXT,
    SUPER_TIP         TEXT,
    ICON              TEXT,
    COLUMNS           TEXT,
    ALIASES           TEXT,
    WHERE_FILTER      TEXT,
    SORT_BY           TEXT,
    EXPORT_STYLE      TEXT,
    FOOTER_TEXT       TEXT,
    GROUP_NAME        TEXT,
    SORT_ORDER        INTEGER DEFAULT 0,
    IS_ACTIVE         INTEGER DEFAULT 1,
    LINKED_VIEWS      TEXT
);
-- ═══════════════════════════════════════════════════════════
-- TIER-1: Persistent Alerts (survive across sync sessions)
-- Stores warnings and errors that must remain visible until
-- the underlying issue is resolved by the user.
-- Unlike _SYS_PIPELINE_LOG (which records every event per session),
-- this table tracks UNRESOLVED issues across multiple syncs.
-- Used by: DataIngestionService (write), EtlDashboardBuilder (read),
--          EtlLogBuilder (read), DiagnosticsPanel (read).
-- ═══════════════════════════════════════════════════════════

CREATE TABLE IF NOT EXISTS [_SYS_PERSISTENT_ALERTS] (
    ALERT_ID    INTEGER PRIMARY KEY AUTOINCREMENT,
    ENTITY_KEY  TEXT    NOT NULL,
    SOURCE_KEY  TEXT,
    SEVERITY    TEXT    NOT NULL DEFAULT 'WARNING',
    ALERT_TYPE  TEXT    NOT NULL,
    MESSAGE     TEXT    NOT NULL,
    COLUMN_KEY  TEXT,
    CODE        TEXT,
    FIRST_SEEN  TEXT    NOT NULL DEFAULT (datetime('now')),
    LAST_SEEN   TEXT    NOT NULL DEFAULT (datetime('now')),
    OCCURRENCE  INTEGER NOT NULL DEFAULT 1,
    IS_RESOLVED INTEGER NOT NULL DEFAULT 0,
    RESOLVED_AT TEXT
);

-- Indices for fast lookup and filtering
CREATE INDEX IF NOT EXISTS [IDX_SCHEMA_ENTITY]  ON [_SYS_SCHEMA_RULES]  (ENTITY_KEY);
CREATE INDEX IF NOT EXISTS [IDX_SOURCES_TARGET] ON [_SYS_DATA_SOURCES]  (TARGET_ENTITY_KEY);
CREATE INDEX IF NOT EXISTS [IDX_MAP_PROFILE]    ON [_SYS_DATA_MAP]      (PROFILE_KEY);
CREATE INDEX IF NOT EXISTS [IDX_PRESETS_KEY]    ON [_SYS_CONFIG_PRESETS] (PRESET_KEY);
CREATE INDEX IF NOT EXISTS [IDX_VIEWS_ENTITY]  ON [_SYS_EXPORT_VIEWS]  (ENTITY_KEY);


-- Pipeline log indices — optimized for EtlInspectorView queries
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_SESSION]  ON [_SYS_PIPELINE_LOG] (SESSION_ID);
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_ENTITY]   ON [_SYS_PIPELINE_LOG] (ENTITY_KEY);
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_SOURCE]   ON [_SYS_PIPELINE_LOG] (SOURCE_KEY);
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_TYPE]     ON [_SYS_PIPELINE_LOG] (EVENT_TYPE);
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_SEVERITY] ON [_SYS_PIPELINE_LOG] (SEVERITY);
CREATE INDEX IF NOT EXISTS [IDX_PIPELOG_DATE]     ON [_SYS_PIPELINE_LOG] (CREATED_AT);

-- ═══════════════════════════════════════════════════════════
-- TIER-1: Ribbon Menu (dynamic region-aware menu items)
-- Controls what buttons appear in the Ribbon's dynamic menu.
-- Buttons change based on the selected region (country).
-- Supports hierarchy via PARENT_KEY (unlimited nesting).
-- Labels inherit from SYS_EXPORT_VIEWS or SYS_DEFINITIONS
-- when left null — no duplication needed.
-- Used by: RibbonContentBuilder (read), MetadataOrchestrator (write)
-- ═══════════════════════════════════════════════════════════

CREATE TABLE IF NOT EXISTS [_SYS_RIBBON_CONTROLS] (
    ITEM_KEY          TEXT PRIMARY KEY NOT NULL,
    CONTROL_KEY       TEXT    NOT NULL DEFAULT 'mnuDynamic',
    REGION            TEXT    NOT NULL DEFAULT 'GLOBAL',
    PARENT_KEY        TEXT,
    [ORDER]           INTEGER NOT NULL DEFAULT 0,
    ACTION_CLASS      TEXT    NOT NULL DEFAULT 'ExportEntity',
    ACTION_TAG        TEXT,
    LABEL             TEXT,
    SCREEN_TIP        TEXT,
    SUPER_TIP         TEXT,
    ICON              TEXT,
    IS_ACTIVE         INTEGER NOT NULL DEFAULT 1
);



--PERSISTENT_ALERTS
CREATE INDEX IF NOT EXISTS [IDX_ALERTS_ENTITY]   ON [_SYS_PERSISTENT_ALERTS] (ENTITY_KEY);
CREATE INDEX IF NOT EXISTS [IDX_ALERTS_RESOLVED] ON [_SYS_PERSISTENT_ALERTS] (IS_RESOLVED);
-- Composite index optimized for the LogPersistentAlert deduplication query
-- (SELECT ... WHERE ENTITY_KEY=? AND ALERT_TYPE=? AND IS_RESOLVED=0 AND MESSAGE=?).
-- With this index SQLite can index-seek directly to the candidate rows and
-- only string-compare MESSAGE on the 1-3 matching rows instead of scanning.
-- Note: IDX_ALERTS_ENTITY above becomes partially redundant; SQLite's query
-- planner picks the better one — keeping both costs ~minimal storage.
CREATE INDEX IF NOT EXISTS [IDX_ALERTS_DEDUP]    ON [_SYS_PERSISTENT_ALERTS] (ENTITY_KEY, ALERT_TYPE, IS_RESOLVED);

-- RIBBON_CONTROLS
CREATE INDEX IF NOT EXISTS [IDX_RIBBON_CONTROL] ON [_SYS_RIBBON_CONTROLS] (CONTROL_KEY);
CREATE INDEX IF NOT EXISTS [IDX_RIBBON_REGION]  ON [_SYS_RIBBON_CONTROLS] (REGION);
CREATE INDEX IF NOT EXISTS [IDX_RIBBON_PARENT]  ON [_SYS_RIBBON_CONTROLS] (PARENT_KEY);
CREATE INDEX IF NOT EXISTS [IDX_RIBBON_ACTIVE]  ON [_SYS_RIBBON_CONTROLS] (IS_ACTIVE);

";
        }

        // ============================================================
        // SECTION 8: SCHEMA HASH (for drift detection)
        // ============================================================

        /// <summary>
        /// Computes a deterministic hash of the table's schema.
        /// Used by _SYS_SYNC_STATE to detect schema drift or license-driven column changes.
        ///
        /// Includes (affects physical table or access):
        ///   - ATTRIBUTE_KEY (column name)
        ///   - DATA_TYPE     (SQLite column type)
        ///   - IS_PK         (PRIMARY KEY constraint)
        ///   - IS_MANDATORY  (NOT NULL constraint)
        ///   - IS_VISIBLE    (determines if column is shown — license gate uses this)
        ///   - LICENSE_TIER  (column-level access control)
        ///   - IS_VIRTUAL    (virtual columns are excluded from physical table)
        ///
        /// Excludes (no impact on physical schema):
        ///   - ORDINAL_POS      (display order only)
        ///   - SEMANTIC_ROLE    (engine logic only)
        ///   - DISPLAY_HEADER   (UI label only)
        ///   - UX_CONFIG        (formatting only)
        ///   - LOGIC_CONFIG     (validation/calc only)
        /// </summary>
        public static string BuildSchemaHash(IEnumerable<SchemaRuleEntity> columns)
        {
            if (columns == null) return string.Empty;

            // Sort by ATTRIBUTE_KEY for deterministic order
            var sorted = columns
                .OrderBy(c => c.ATTRIBUTE_KEY, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (sorted.Count == 0) return string.Empty;

            var sb = new StringBuilder(sorted.Count * 60);

            foreach (var col in sorted)
            {
                // Format: "COLUMN_NAME|TEXT|PK:0|MAN:1|VIS:1|TIER:Free;"
                sb.Append(col.ATTRIBUTE_KEY).Append('|');
                sb.Append(col.DATA_TYPE).Append('|');
                sb.Append("PK:").Append(col.IS_PK ? '1' : '0').Append('|');
                sb.Append("MAN:").Append(col.IS_MANDATORY ? '1' : '0').Append('|');
                sb.Append("VIS:").Append(col.IS_VISIBLE ? '1' : '0').Append('|');
                sb.Append("VIR:").Append(col.IS_VIRTUAL ? '1' : '0').Append('|');
                sb.Append("TIER:").Append(col.LICENSE_TIER).Append(';');
            }

            // SHA256 via HashUtility (Conventions Rule 2). Keep the first 32 hex chars (16 bytes)
            // — IDENTICAL to the previous output, so existing stored SchemaHash values still match
            // (no false schema-drift rebuild on upgrade).
            return HashUtility.Sha256Hex(sb.ToString()).Substring(0, 32);
        }

        /// <summary>
        /// Convenience overload — computes hash from a TableMetadataContext.
        /// Uses PersistedColumns (all stored columns, including hidden ones).
        /// </summary>
        public static string BuildSchemaHash(TableMetadataContext context)
        {
            if (context == null) return string.Empty;
            // P4-A: memoize on the (immutable) context so a sync that touches many sources
            // computes the schema hash once instead of 2N+ times. The benign race (two threads
            // both computing) yields the same deterministic value, so no lock is needed.
            return context.CachedSchemaHash ?? (context.CachedSchemaHash = BuildSchemaHash(context.Columns));
        }

        // ============================================================
        // SECTION 9: UTILITIES
        // ============================================================

        /// <summary>
        /// Sanitizes a string to a safe SQL identifier.
        /// Replaces any character that is not alphanumeric or underscore with '_'.
        /// </summary>
        public static string Sanitize(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "Invalid_Identifier";

            string trimmed = input.Trim();

            // Fast path — check if already clean
            bool clean = true;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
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
        /// Maps ColumnDataType to SQLite type affinity.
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
                default: return "TEXT";
            }
        }
    }
}