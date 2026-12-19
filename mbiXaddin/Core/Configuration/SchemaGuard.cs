/* ========================================================================================================
 * FILE: SchemaGuard.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * The system-table schema guard: WHICH entity-backed _SYS_* tables exist (SchemaGuardMap) and the pure
 * model<->DDL drift COMPARISON over them (SchemaIntegrityCheck). Kept in one file because the map is the
 * only input to the check and the two are always used together (by MetadataOrchestrator's rebuild + guard).
 *
 * WHY THE GUARD EXISTS: the metadata sync persists entities with EntityToRow = JObject.FromObject(entity),
 * so EVERY serialized property becomes an INSERT column. An entity property with no matching table column
 * makes BulkInsert throw ("no column named X" — the HEADER_TEXT incident); a table column with no matching
 * property is dead weight that is never populated. The guard detects both directions and reports them as
 * ValidationResult findings, flowing through the ONE existing pipeline (ValidationResult ->
 * ValidationAlertBridge -> persistent alerts -> ETL console).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json.Linq;

namespace mbiXaddin.Core.Configuration
{
    // ════════════════════════════════════════════════════════════
    // MAP — which entity mirrors which physical table
    // ════════════════════════════════════════════════════════════

    /// <summary>One guarded system table: entity type, physical table name, deliberate exclusions.</summary>
    public sealed class SchemaGuardEntry
    {
        /// <summary>The entity type whose [JsonProperty] set mirrors the table's columns.</summary>
        public Type EntityType { get; }

        /// <summary>Physical SQLite table name (with the _SYS_ prefix).</summary>
        public string TableName { get; }

        /// <summary>Entity columns deliberately NOT persisted (e.g. SOURCE_URI stays RAM-only).</summary>
        public IReadOnlyCollection<string> ExcludedColumns { get; }

        public SchemaGuardEntry(Type entityType, string tableName, params string[] excludedColumns)
        {
            EntityType = entityType;
            TableName = tableName;
            ExcludedColumns = excludedColumns ?? new string[0];
        }
    }

    /// <summary>
    /// Single source of truth for the entity-backed system tables: which entity mirrors which physical
    /// _SYS_* table, and which entity columns are deliberately never persisted. Consumed by the
    /// schema-integrity guard (drift check), the Tier-1 rebuild drop list, and the guide's Schema page —
    /// one list, so those three can never disagree.
    ///
    /// The operational table _SYS_SYNC_STATE is deliberately NOT listed: it holds accumulated data, is
    /// never dropped on a schema rebuild, and has no single backing entity.
    /// </summary>
    public static class SchemaGuardMap
    {
        public static readonly IReadOnlyList<SchemaGuardEntry> Entries = new[]
        {
            new SchemaGuardEntry(typeof(TableDefinitionEntity), "_SYS_DEFINITIONS"),
            new SchemaGuardEntry(typeof(SchemaRuleEntity),      "_SYS_SCHEMA_RULES"),
            new SchemaGuardEntry(typeof(DataSourceEntity),      "_SYS_DATA_SOURCES", "SOURCE_URI"),
            new SchemaGuardEntry(typeof(DataMapEntity),         "_SYS_DATA_MAP"),
            new SchemaGuardEntry(typeof(ExportViewEntity),      "_SYS_EXPORT_VIEWS"),
            new SchemaGuardEntry(typeof(RibbonControlEntity),   "_SYS_RIBBON_CONTROLS"),
            new SchemaGuardEntry(typeof(RegionEntity),          "_SYS_REGIONS"),
        };
    }

    // ════════════════════════════════════════════════════════════
    // CHECK — pure model<->DDL comparison
    // ════════════════════════════════════════════════════════════

    /// <summary>Compares an entity's serialized columns against a table's live columns (pure).</summary>
    public static class SchemaIntegrityCheck
    {
        /// <summary>Error code: entity property with no table column — the next sync INSERT crashes.</summary>
        public const string CodeMissingColumn = "MISSING_COLUMN";

        /// <summary>Warning code: table column with no entity property — never populated (dead).</summary>
        public const string CodeDeadColumn = "DEAD_COLUMN";

        /// <summary>
        /// The column names an entity serializes to, exactly as EntityToRow produces them:
        /// JObject.FromObject honours [JsonProperty] names and skips [JsonIgnore] members.
        /// <paramref name="excludedColumns"/> removes deliberate persistence exclusions
        /// (e.g. SOURCE_URI stays RAM-only). Case-insensitive, like SQLite column names.
        /// </summary>
        public static HashSet<string> GetEntityColumns(Type entityType, IEnumerable<string> excludedColumns = null)
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (entityType == null) return columns;

            var serialized = JObject.FromObject(Activator.CreateInstance(entityType));
            foreach (var prop in serialized.Properties())
                columns.Add(prop.Name);

            if (excludedColumns != null)
                foreach (var excluded in excludedColumns)
                    columns.Remove(excluded);

            return columns;
        }

        /// <summary>
        /// Compares the two column sets for one table and yields a finding per mismatch:
        /// Error (<see cref="CodeMissingColumn"/>) for entity-property-without-column,
        /// Warning (<see cref="CodeDeadColumn"/>) for column-without-entity-property.
        /// Yields nothing when <paramref name="tableColumns"/> is empty — the table has not been
        /// created yet (fresh DB), so a comparison would only produce false alarms.
        /// </summary>
        public static IEnumerable<ValidationResult> Compare(
            string tableName, ISet<string> entityColumns, ISet<string> tableColumns)
        {
            if (entityColumns == null || tableColumns == null || tableColumns.Count == 0)
                yield break;

            foreach (var column in entityColumns)
                if (!tableColumns.Contains(column))
                    yield return ValidationResult.Fail(
                        $"{tableName}.{column}",
                        $"Entity property '{column}' has no column in {tableName} — the next sync INSERT will crash. " +
                        "Add the column to the DDL, or [JsonIgnore]/remove the property.",
                        CodeMissingColumn);

            foreach (var column in tableColumns)
                if (!entityColumns.Contains(column))
                    yield return ValidationResult.Warn(
                        $"{tableName}.{column}",
                        $"Column '{column}' in {tableName} has no matching entity property — it is never populated. " +
                        "Remove it from the DDL, or add the property.",
                        CodeDeadColumn);
        }
    }
}
