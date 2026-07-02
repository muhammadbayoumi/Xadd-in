/* ========================================================================================================
 * FILE: SchemaIntegrityCheck.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Pure guard against system-table schema drift (model <-> DDL).
 *
 * WHY: the metadata sync persists entities with EntityToRow = JObject.FromObject(entity), so EVERY
 * serialized property becomes an INSERT column. An entity property with no matching table column makes
 * BulkInsert throw ("no column named X" — the HEADER_TEXT incident); a table column with no matching
 * property is dead weight that is never populated. This class detects both directions.
 *
 * DESIGN:
 *   - Entity columns are derived with JObject.FromObject(new T()) — the EXACT mechanism EntityToRow
 *     uses — so [JsonProperty] names and [JsonIgnore] skips can never disagree with what is inserted.
 *   - Pure and I/O-free: callers supply the live table columns (LocalDbManager.GetTableColumnNames)
 *     and receive ValidationResult findings, flowing through the ONE existing validation pipeline
 *     (ValidationResult -> ValidationAlertBridge -> persistent alerts -> ETL console).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json.Linq;

namespace mbiXaddin.Core.Configuration
{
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
