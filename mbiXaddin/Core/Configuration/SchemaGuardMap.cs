/* ========================================================================================================
 * FILE: SchemaGuardMap.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Single source of truth for the entity-backed system tables: which entity mirrors which physical
 * _SYS_* table, and which entity columns are deliberately never persisted. Consumed by the
 * schema-integrity guard (drift check), the Tier-1 rebuild drop list, and the guide's Schema page —
 * one list, so those three can never disagree.
 *
 * The 3 operational tables (_SYS_PERSISTENT_ALERTS, _SYS_PIPELINE_LOG, _SYS_SYNC_STATE) are
 * deliberately NOT listed: they hold accumulated data, are never dropped on a schema rebuild, and
 * have no single backing entity.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using mbiXaddin.Core.Entities;

namespace mbiXaddin.Core.Configuration
{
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

    /// <summary>The six entity-backed system tables (see file header for what is deliberately absent).</summary>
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
        };
    }
}
