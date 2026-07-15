/* ========================================================================================================
 * FILE: LocalDbManager.SyncState.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Partial of LocalDbManager (god-class decomposition #10): the _SYS_SYNC_STATE persistence — the decision-
 * snapshot store that decides "is this source up to date?". Split out of the main file for readability. This
 * is the SAME class — every field/helper it uses lives in the main file (incl. MapSyncStateRow), so the
 * partial split keeps behaviour identical by construction; SyncDb.Tests exercises these methods directly.
 *
 * Holds: EnsureSyncStateTable(+Ready), GetDecisionHash, Get/Set/SetInternal SyncState, GetEntitySyncStates,
 * GetAllSyncStates, Clear/ClearAll/Delete SyncState. All writes go through the write lock (same as the data
 * writes) so the state row can never be stamped independently of the data it describes (defects #6/#7).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.Linq;
using System.Threading;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Database
{
    public partial class LocalDbManager
    {
        // ============================================================
        // SECTION 9: SYNC STATE (_SYS_SYNC_STATE)
        // ============================================================

        // Note: All sync state methods use WriteLock because EnsureSyncStateTable()
        // may perform DDL (CREATE TABLE IF NOT EXISTS) on first call.
        // After _syncStateTableReady=true the DDL is a no-op, but the lock type
        // stays consistent to avoid UpgradeableReadLock complexity.

        private const string SyncStateDdl =
            "CREATE TABLE IF NOT EXISTS [_SYS_SYNC_STATE] (" +
            "  ENTITY_KEY      TEXT NOT NULL," +
            "  SOURCE_KEY      TEXT NOT NULL DEFAULT '*'," +
            "  SCHEMA_HASH     TEXT," +
            "  SOURCE_VERSION  TEXT," +
            "  SOURCE_REGION   TEXT," +
            "  SOURCE_ACTIVE   INTEGER NOT NULL DEFAULT 1," +
            "  MIN_LICENSE     TEXT," +
            "  USER_TIER       TEXT," +
            "  USER_REGION     TEXT," +
            "  SYNC_STATUS     TEXT NOT NULL DEFAULT 'PENDING'," +
            "  ROW_COUNT       INTEGER NOT NULL DEFAULT 0," +
            "  SYNCED_AT       TEXT," +
            "  DECISION_HASH   TEXT," +
            "  PRIMARY KEY (ENTITY_KEY, SOURCE_KEY)" +
            ");";

        /// <summary>
        /// Ensures the sync state table exists. Caller already holds the write lock
        /// (called from inside a WriteOp).
        /// </summary>
        private void EnsureSyncStateTable()
        {
            if (_syncStateTableReady) return;
            ExecuteNonQueryInternal(SyncStateDdl);
            _syncStateTableReady = true;
        }

        /// <summary>
        /// P2-A: ensures the sync state table from a READ path. The one-time DDL runs under the
        /// write lock; afterwards this is a cheap volatile check, so the sync-state getters run as
        /// ReadOp (read connection) and no longer block on the write lock.
        /// </summary>
        private void EnsureSyncStateTableReady()
        {
            if (_syncStateTableReady) return;
            lock (_writeLock)
            {
                if (_syncStateTableReady) return;
                try
                {
                    ExecuteNonQueryInternal(SyncStateDdl);
                    _syncStateTableReady = true;
                }
                catch (Exception ex)
                {
                    // Logged, not swallowed: if the table cannot be created the read below just
                    // returns its empty fallback (a fresh DB legitimately has no sync state yet).
                    _log.LogError("Failed to ensure _SYS_SYNC_STATE table.", ex, SourceName);
                }
            }
        }

        /// <summary>
        /// Returns the stored decision hash for quick comparison.
        /// Returns null if no record exists.
        /// </summary>
        public string GetDecisionHash(string entityKey, string sourceKey = "*")
        {
            // P2-A: read path — ensure the table once, then run as a concurrent ReadOp.
            EnsureSyncStateTableReady();
            var result = ExecuteScalar(
                "SELECT DECISION_HASH FROM [_SYS_SYNC_STATE] " +
                "WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                new SQLiteParameter("@e", entityKey),
                new SQLiteParameter("@s", sourceKey ?? "*"));
            return result as string;
        }

        /// <summary>
        /// Returns the full sync state record for an entity+source.
        /// Returns null if no record exists.
        /// </summary>
        public SyncStateRecord GetSyncState(string entityKey, string sourceKey = "*")
        {
            // P2-A: read path — ensure the table once, then run as a concurrent ReadOp.
            EnsureSyncStateTableReady();
            var dt = ExecuteDataTable(
                "SELECT * FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                new SQLiteParameter("@e", entityKey),
                new SQLiteParameter("@s", sourceKey ?? "*"));

            if (dt == null || dt.Rows.Count == 0) return null;

            return MapSyncStateRow(dt.Rows[0]);
        }

        /// <summary>
        /// Saves or updates the sync state after a sync operation.
        /// </summary>
        public void SetSyncState(SyncStateRecord state)
        {
            if (state == null) return;

            WriteOp(() => SetSyncStateInternal(state),
                $"SetSyncState('{state.EntityKey}/{state.SourceKey}')");
        }

        /// <summary>
        /// Writes one _SYS_SYNC_STATE row without the outer WriteOp swallow. The caller holds the write
        /// lock and owns the transaction (used both by SetSyncState above and, crucially, inside
        /// ApplySourceWrite so the state is committed atomically WITH the data). Exceptions propagate.
        /// </summary>
        private void SetSyncStateInternal(SyncStateRecord state)
        {
            EnsureSyncStateTable();

            ExecuteNonQueryInternal(
                "INSERT OR REPLACE INTO [_SYS_SYNC_STATE] " +
                "(ENTITY_KEY, SOURCE_KEY, SCHEMA_HASH, SOURCE_VERSION, SOURCE_REGION, " +
                " SOURCE_ACTIVE, MIN_LICENSE, USER_TIER, USER_REGION, " +
                " SYNC_STATUS, ROW_COUNT, SYNCED_AT, DECISION_HASH) " +
                "VALUES (@e, @s, @sh, @sv, @sr, @sa, @ml, @ut, @ur, @ss, @rc, @at, @dh);",
                new SQLiteParameter("@e", state.EntityKey),
                new SQLiteParameter("@s", state.SourceKey ?? "*"),
                new SQLiteParameter("@sh", (object)state.SchemaHash ?? DBNull.Value),
                new SQLiteParameter("@sv", (object)state.SourceVersion ?? DBNull.Value),
                new SQLiteParameter("@sr", (object)state.SourceRegion ?? DBNull.Value),
                new SQLiteParameter("@sa", state.SourceActive ? 1 : 0),
                new SQLiteParameter("@ml", (object)state.MinLicense ?? DBNull.Value),
                new SQLiteParameter("@ut", (object)state.UserTier ?? DBNull.Value),
                new SQLiteParameter("@ur", (object)state.UserRegion ?? DBNull.Value),
                new SQLiteParameter("@ss", state.SyncStatus ?? "PENDING"),
                new SQLiteParameter("@rc", state.RowCount),
                new SQLiteParameter("@at", state.SyncedAt.HasValue
                    ? state.SyncedAt.Value.ToString(DateFormat, CultureInfo.InvariantCulture)
                    : (object)DBNull.Value),
                new SQLiteParameter("@dh", (object)state.DecisionHash ?? DBNull.Value));
        }

        /// <summary>
        /// Returns all sync states for an entity (all its sources).
        /// </summary>
        public List<SyncStateRecord> GetEntitySyncStates(string entityKey)
        {
            // P2-A: read path — ensure the table once, then run as a concurrent ReadOp.
            EnsureSyncStateTableReady();
            var dt = ExecuteDataTable(
                "SELECT * FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e;",
                new SQLiteParameter("@e", entityKey));

            var results = new List<SyncStateRecord>();
            if (dt == null) return results;

            foreach (DataRow r in dt.Rows)
                results.Add(MapSyncStateRow(r));

            return results;
        }

        /// <summary>
        /// Returns ALL sync state records keyed by "{ENTITY_KEY}|{SOURCE_KEY}".
        /// Use this when you need to query states for many entities/sources at once
        /// (e.g. UI menus, Reconcile loops) — a single SQL round-trip replaces N queries.
        /// Keys are case-insensitive; the returned dictionary uses OrdinalIgnoreCase.
        /// The returned snapshot is a point-in-time read; callers must refresh it if
        /// they need to observe writes that happen after the call.
        /// </summary>
        public Dictionary<string, SyncStateRecord> GetAllSyncStates()
        {
            // P2-A: read path — ensure the table once, then run as a concurrent ReadOp.
            EnsureSyncStateTableReady();
            var dt = ExecuteDataTable("SELECT * FROM [_SYS_SYNC_STATE];");

            var results = new Dictionary<string, SyncStateRecord>(
                StringComparer.OrdinalIgnoreCase);
            if (dt == null) return results;

            foreach (DataRow r in dt.Rows)
            {
                var rec = MapSyncStateRow(r);
                // Mirror SyncManager.FormatPair format: "Entity|Source".
                // "*" sentinel is used for entity-level records (no source).
                string key = $"{rec.EntityKey}|{rec.SourceKey ?? "*"}";
                results[key] = rec;
            }

            return results;
        }

        /// <summary>
        /// Clears all sync state records for an entity.
        /// Call after DropTable or license purge to force full re-sync.
        /// </summary>
        public void ClearSyncState(string entityKey)
        {
            WriteOp(() =>
            {
                EnsureSyncStateTable();
                ExecuteNonQueryInternal(
                    "DELETE FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e;",
                    new SQLiteParameter("@e", entityKey));
            }, $"ClearSyncState('{entityKey}')");
        }

        /// <summary>
        /// Clears all sync state records. Used on full reset.
        /// </summary>
        public void ClearAllSyncStates()
        {
            WriteOp(() =>
            {
                EnsureSyncStateTable();
                ExecuteNonQueryInternal("DELETE FROM [_SYS_SYNC_STATE];");
            }, nameof(ClearAllSyncStates));
        }

        /// <summary>
        /// Deletes a specific sync state record by entity + source key.
        /// Called by SyncManager.CleanOrphanStates() to remove deleted sources.
        /// </summary>
        public void DeleteSyncState(string entityKey, string sourceKey = "*")
        {
            WriteOp(() =>
            {
                EnsureSyncStateTable();
                ExecuteNonQueryInternal(
                    "DELETE FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                    new SQLiteParameter("@e", entityKey),
                    new SQLiteParameter("@s", sourceKey ?? "*"));
            }, $"DeleteSyncState('{entityKey}/{sourceKey}')");
        }

        /// <summary>
        /// Stamps the schema fingerprint row (SchemaHash + status) for an entity — the single home for the
        /// "record the schema snapshot" write shared by the physical-schema drift check and the TIER-1
        /// fingerprint. Identical payload to the previous inline SetSyncState blocks (SourceKey "*", UtcNow).
        /// </summary>
        public void StampSchemaFingerprint(string entityKey, string hash, string status)
        {
            SetSyncState(new SyncStateRecord
            {
                EntityKey = entityKey,
                SourceKey = "*",
                SchemaHash = hash,
                SyncStatus = status,
                SyncedAt = DateTime.UtcNow
            });
        }
    }
}
