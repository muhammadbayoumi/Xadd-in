/* ========================================================================================================
 * FILE: Tier1RowCarryOver.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Keeps an OPTIONAL TIER-1 table's cached rows across a TIER-1 schema rebuild (#1100, the bug in #1085).
 *
 * RebuildTier1Tables drops the guarded system tables and recreates them empty, and the persist that
 * asked for it refills each one from the sheet fetched in the same run. The three optional tables
 * (_SYS_EXPORT_VIEWS, _SYS_RIBBON_CONTROLS, _SYS_REGIONS) are refilled only when their fetch succeeded.
 * So on the run that rebuilds the schema, a failed optional fetch left its table empty, and the
 * transaction committed it that way: the first start after an update could show no export menus.
 *
 * Depends on LocalDbManager and the BCL only (no entity, no logger), so SyncDb.Tests runs it on the
 * real SQLite provider; MetadataOrchestrator only wires it (Tier1OptionalCarryOverGuardTests).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;

namespace mbiXaddin.Infrastructure.Database
{
    internal static class Tier1RowCarryOver
    {
        /// <summary>
        /// The rows a table holds now, one dictionary per row and in the order SQLite returns them. A
        /// NULL cell leaves its key out. Read BEFORE a rebuild, through the read connection, which sees
        /// the table as last committed. An empty list when the table does not exist.
        /// Throws when the two connections disagree on the table or on its row count, so the caller
        /// rolls the persist back and the next sync tries again. A failed read answers its fallback
        /// (no table, an empty table) and never a throw; read as "nothing to carry", that would commit
        /// the rebuilt table empty (#1085).
        /// </summary>
        public static List<Dictionary<string, object>> Capture(LocalDbManager db, string tableName)
        {
            // Two witnesses. This runs before the persist's first write, so both connections see the
            // same committed table: where their answers differ, one of them failed to read.
            bool exists = db.TableExists(tableName);
            long onWrite = db.CountRowsInTransaction(tableName);

            if (!exists)
            {
                // Read as a table neither connection has: a fresh install, or a table this version adds.
                if (onWrite < 0) return new List<Dictionary<string, object>>();

                // The write connection counts its rows, the read connection does not see it.
                throw Unreadable(tableName);
            }

            DataTable table = db.ExecuteDataTable($"SELECT * FROM [{tableName}];");

            // A failed read comes back as an empty table, the same as an empty one: the row count tells
            // them apart. A write count that failed is -1, which no row count equals.
            if (table == null || table.Rows.Count != onWrite)
                throw Unreadable(tableName);

            var rows = new List<Dictionary<string, object>>();
            foreach (DataRow row in table.Rows)
            {
                var cells = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (DataColumn column in table.Columns)
                {
                    object value = row[column];
                    if (value == null || value == DBNull.Value) continue;
                    cells[column.ColumnName] = value;
                }
                rows.Add(cells);
            }

            return rows;
        }

        /// <summary>
        /// The one refusal of <see cref="Capture"/>. PersistTier1ToSqlite lets it out to its catch,
        /// which logs it with the rollback.
        /// </summary>
        private static InvalidOperationException Unreadable(string tableName)
            => new InvalidOperationException($"Carry-over could not read '{tableName}' before the rebuild.");

        /// <summary>
        /// Puts rows captured by <see cref="Capture"/> back into the same table after a rebuild, inside
        /// the caller's open transaction. Nothing to carry, or a table that was not emptied (no rebuild
        /// happened on this run, so the table is still the last good copy): returns 0 without writing.
        /// A table that cannot be read on the write connection, or that took none of the rows, throws, so
        /// the caller rolls the whole persist back. Returns the number of rows written.
        /// </summary>
        public static int Restore(LocalDbManager db, string tableName, List<Dictionary<string, object>> rows)
        {
            if (rows == null || rows.Count == 0) return 0;

            // Read through the write connection: it is the one that sees the rebuild, which is still
            // uncommitted here. The read connection would answer for the table as it was before.
            long count = db.CountRowsInTransaction(tableName);
            var live = db.GetTableColumnNamesInTransaction(tableName);
            if (count < 0 || live.Count == 0)
                throw new InvalidOperationException($"Carry-over could not read '{tableName}' on the write connection.");

            // Not empty, so this run rebuilt nothing: the table is the last good copy.
            if (count > 0) return 0;

            // A column the rebuild removed is left out of the insert. One it added gets no value here, so
            // SQLite gives it its default, or NULL.
            var kept = new List<Dictionary<string, object>>();
            foreach (var row in rows)
            {
                if (row == null) continue;

                var copy = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in row)
                {
                    if (live.Contains(pair.Key)) copy[pair.Key] = pair.Value;
                }
                if (copy.Count > 0) kept.Add(copy);
            }
            if (kept.Count == 0) return 0;

            // BulkInsert joins the caller's transaction. It swallows its own failure and answers 0, and a
            // table that refuses every row (OR IGNORE) answers 0 as well: either way nothing was carried
            // over, and committing that is the empty table this class exists to prevent.
            int written = db.BulkInsert(tableName, kept);
            if (written == 0)
                throw new InvalidOperationException($"Carry-over wrote 0/{kept.Count} cached rows into '{tableName}'.");

            return written;
        }
    }
}
