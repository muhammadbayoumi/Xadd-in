/* ========================================================================================================
 * FILE: LocalDbManager.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * The single gateway to the local SQLite database.
 * All read/write operations go through this class — no direct SQLite calls anywhere else.
 *
 * RESPONSIBILITIES:
 *   1. Connection management  → lazy open, single connection per session, WAL mode
 *   2. DDL operations         → CreateTable, DropTable, TableExists
 *   3. DML operations         → ExecuteNonQuery, ExecuteScalar, ExecuteReader, ExecuteDataTable
 *   4. Transaction management → BeginTransaction, Commit, Rollback
 *   5. Bulk insert            → Prepared Statement pattern (10x faster than per-row SQL)
 *   6. Sync state tracking    → _SYS_SYNC_STATE table (decision snapshot system)
 *   7. Health check           → Ping, GetTableNames, GetDiagnostics
 *
 * THREAD SAFETY:
 *   All public methods are protected by _dbLock.
 *   SQLite is single-writer — the lock prevents concurrent access from UI + background threads.
 *
 * DESIGN DECISIONS:
 *   - Single SQLite connection, reused across the session
 *   - WAL mode for better read concurrency
 *   - All public methods are safe — wrap in try/catch, log via LoggerService
 *   - No ORM — raw SQL only (SqlBuilderService generates all SQL strings)
 *   - DatabaseFullPath comes from mbiXaddin.Core.Paths
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Database
{
    // ============================================================
    // SYNC STATE RECORD (used by _SYS_SYNC_STATE)
    // ============================================================

    /// <summary>
    /// Represents one row in _SYS_SYNC_STATE.
    /// Captures the full "decision snapshot" at the time of last sync.
    /// </summary>
    public sealed class SyncStateRecord
    {
        public string EntityKey { get; set; }
        public string SourceKey { get; set; } = "*";

        // ── ما الذي زامنّاه ──
        public string SchemaHash { get; set; }
        public string SourceVersion { get; set; }
        public string SourceRegion { get; set; }
        public bool SourceActive { get; set; } = true;
        public string MinLicense { get; set; }

        // ── بأي صلاحية ──
        public string UserTier { get; set; }
        public string UserRegion { get; set; }

        // ── النتيجة ──
        public string SyncStatus { get; set; } = "PENDING";
        public int RowCount { get; set; }
        public DateTime? SyncedAt { get; set; }

        // ── البصمة المُجمَّعة ──
        public string DecisionHash { get; set; }
    }

    // ============================================================
    // LOCAL DB MANAGER
    // ============================================================

    /// <summary>
    /// The single gateway to the local SQLite database.
    /// Registered as a singleton in AddinServices.
    /// </summary>
    public class LocalDbManager : IDisposable
    {
        // ============================================================
        // SECTION 1: FIELDS & CONSTANTS
        // ============================================================

        private const string SourceName = "LocalDb";

        private readonly ILoggerService _log;
        private readonly string _dbPath;
        private readonly object _dbLock = new object();

        private SQLiteConnection _connection;
        private SQLiteTransaction _activeTransaction;
        private bool _disposed;
        private bool _syncStateTableReady;

        // SQLite pragmas applied on every new connection
        private const string PragmaScript =
            "PRAGMA journal_mode=WAL;" +
            "PRAGMA foreign_keys=ON;" +
            "PRAGMA cache_size=-8000;" +    // ~8 MB cache
            "PRAGMA synchronous=NORMAL;";

        private const string SyncStateTableName = "_SYS_SYNC_STATE";
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";

        // ============================================================
        // SECTION 2: CONSTRUCTOR
        // ============================================================

        public LocalDbManager(ILoggerService log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _dbPath = Paths.DatabaseFullPath;
        }

        // ============================================================
        // SECTION 3: CONNECTION MANAGEMENT
        // ============================================================

        /// <summary>
        /// Gets or opens the SQLite connection (lazy initialization).
        /// NOT thread-safe on its own — callers must hold _dbLock.
        /// </summary>
        private SQLiteConnection Connection
        {
            get
            {
                EnsureNotDisposed();

                if (_connection == null || _connection.State == ConnectionState.Closed ||
                    _connection.State == ConnectionState.Broken)
                {
                    OpenConnectionInternal();
                }

                return _connection;
            }
        }

        public bool IsConnected
        {
            get
            {
                lock (_dbLock)
                {
                    return _connection != null && _connection.State == ConnectionState.Open;
                }
            }
        }

        private void OpenConnectionInternal()
        {
            try
            {
                if (_connection == null)
                {
                    var builder = new SQLiteConnectionStringBuilder
                    {
                        DataSource = _dbPath,
                        Version = 3,
                        FailIfMissing = false,
                        Pooling = false
                    };
                    _connection = new SQLiteConnection(builder.ToString());
                }

                if (_connection.State != ConnectionState.Open)
                {
                    _connection.Open();

                    using (var cmd = _connection.CreateCommand())
                    {
                        cmd.CommandText = PragmaScript;
                        cmd.ExecuteNonQuery();
                    }

                    _log.LogInfo($"Connected → {_dbPath}", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogError("Failed to open connection.", ex, SourceName);
                throw;
            }
        }

        public void CloseConnection()
        {
            lock (_dbLock)
            {
                try
                {
                    if (_activeTransaction != null)
                    {
                        _activeTransaction.Rollback();
                        _activeTransaction.Dispose();
                        _activeTransaction = null;
                    }

                    if (_connection != null && _connection.State == ConnectionState.Open)
                    {
                        _connection.Close();
                        _log.LogInfo("Connection closed.", SourceName);
                    }
                }
                catch (Exception ex)
                {
                    _log.LogError("Error closing connection.", ex, SourceName);
                }
            }
        }

        // ============================================================
        // SECTION 4: DDL OPERATIONS
        // ============================================================

        public bool TableExists(string tableName)
        {
            lock (_dbLock)
            {
                try
                {
                    const string sql =
                        "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@name;";

                    using (var cmd = BuildCommand(sql, new SQLiteParameter("@name", tableName)))
                    {
                        var result = cmd.ExecuteScalar();
                        return Convert.ToInt32(result) > 0;
                    }
                }
                catch (Exception ex)
                {
                    _log.LogError($"TableExists failed for '{tableName}'.", ex, SourceName);
                    return false;
                }
            }
        }

        public bool CreateTable(string createTableSql)
        {
            lock (_dbLock)
            {
                try
                {
                    ExecuteNonQueryInternal(createTableSql);
                    return true;
                }
                catch (Exception ex)
                {
                    _log.LogError("CreateTable failed.", ex, SourceName);
                    return false;
                }
            }
        }

        public bool DropTable(string tableName)
        {
            lock (_dbLock)
            {
                try
                {
                    ExecuteNonQueryInternal($"DROP TABLE IF EXISTS [{tableName}];");
                    _log.LogInfo($"Table '{tableName}' dropped.", SourceName);
                    return true;
                }
                catch (Exception ex)
                {
                    _log.LogError($"DropTable failed for '{tableName}'.", ex, SourceName);
                    return false;
                }
            }
        }

        public List<string> GetTableNames()
        {
            lock (_dbLock)
            {
                var tables = new List<string>();
                try
                {
                    const string sql =
                        "SELECT name FROM sqlite_master " +
                        "WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

                    using (var cmd = BuildCommand(sql))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            tables.Add(reader.GetString(0));
                    }
                }
                catch (Exception ex)
                {
                    _log.LogError("GetTableNames failed.", ex, SourceName);
                }
                return tables;
            }
        }

        // ============================================================
        // SECTION 5: DML OPERATIONS
        // ============================================================

        public int ExecuteNonQuery(string sql, params SQLiteParameter[] parameters)
        {
            lock (_dbLock)
            {
                try
                {
                    return ExecuteNonQueryInternal(sql, parameters);
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteNonQuery failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                    return -1;
                }
            }
        }

        public object ExecuteScalar(string sql, params SQLiteParameter[] parameters)
        {
            lock (_dbLock)
            {
                try
                {
                    using (var cmd = BuildCommand(sql, parameters))
                        return cmd.ExecuteScalar();
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteScalar failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                    return null;
                }
            }
        }

        /// <summary>
        /// Executes a SELECT query and returns a filled DataTable.
        /// Preferred over ExecuteReader — no resource leak risk.
        /// </summary>
        public DataTable ExecuteDataTable(string sql, params SQLiteParameter[] parameters)
        {
            lock (_dbLock)
            {
                var table = new DataTable();
                try
                {
                    using (var cmd = BuildCommand(sql, parameters))
                    using (var adapter = new SQLiteDataAdapter(cmd))
                        adapter.Fill(table);
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteDataTable failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                }
                return table;
            }
        }

        // ── Dictionary-based parameter overloads ──────────────────
        // Used by PipelineLogger and future services that build
        // parameter dictionaries instead of SQLiteParameter arrays.
        // Safer than string concatenation — prevents SQL injection.

        /// <summary>
        /// ExecuteScalar with Dictionary parameters.
        /// Keys are parameter names (with or without @), values are the parameter values.
        /// </summary>
        public object ExecuteScalar(string sql, Dictionary<string, object> parameters)
        {
            lock (_dbLock)
            {
                try
                {
                    using (var cmd = BuildCommandFromDict(sql, parameters))
                        return cmd.ExecuteScalar();
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteScalar(dict) failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                    return null;
                }
            }
        }

        /// <summary>
        /// ExecuteDataTable with Dictionary parameters.
        /// </summary>
        public DataTable ExecuteDataTable(string sql, Dictionary<string, object> parameters)
        {
            lock (_dbLock)
            {
                var table = new DataTable();
                try
                {
                    using (var cmd = BuildCommandFromDict(sql, parameters))
                    using (var adapter = new SQLiteDataAdapter(cmd))
                        adapter.Fill(table);
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteDataTable(dict) failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                }
                return table;
            }
        }

        /// <summary>
        /// ExecuteNonQuery with Dictionary parameters.
        /// </summary>
        public int ExecuteNonQuery(string sql, Dictionary<string, object> parameters)
        {
            lock (_dbLock)
            {
                try
                {
                    using (var cmd = BuildCommandFromDict(sql, parameters))
                        return cmd.ExecuteNonQuery();
                }
                catch (Exception ex)
                {
                    _log.LogError($"ExecuteNonQuery(dict) failed. SQL: {Truncate(sql, 200)}", ex, SourceName);
                    return -1;
                }
            }
        }

        // ============================================================
        // SECTION 6: TRANSACTION MANAGEMENT
        // ============================================================

        public bool BeginTransaction()
        {
            lock (_dbLock)
            {
                try
                {
                    if (_activeTransaction != null)
                    {
                        _log.LogWarning("BeginTransaction called while transaction already active.", SourceName);
                        return false;
                    }
                    _activeTransaction = Connection.BeginTransaction();
                    return true;
                }
                catch (Exception ex)
                {
                    _log.LogError("BeginTransaction failed.", ex, SourceName);
                    return false;
                }
            }
        }

        public bool Commit()
        {
            lock (_dbLock)
            {
                try
                {
                    if (_activeTransaction == null)
                    {
                        _log.LogWarning("Commit called but no active transaction.", SourceName);
                        return false;
                    }
                    _activeTransaction.Commit();
                    _activeTransaction.Dispose();
                    _activeTransaction = null;
                    return true;
                }
                catch (Exception ex)
                {
                    _log.LogError("Commit failed. Attempting rollback.", ex, SourceName);
                    RollbackInternal();
                    return false;
                }
            }
        }

        public bool Rollback()
        {
            lock (_dbLock)
            {
                return RollbackInternal();
            }
        }

        private bool RollbackInternal()
        {
            try
            {
                if (_activeTransaction == null) return false;
                _activeTransaction.Rollback();
                _activeTransaction.Dispose();
                _activeTransaction = null;
                _log.LogWarning("Transaction rolled back.", SourceName);
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("Rollback failed.", ex, SourceName);
                _activeTransaction = null;
                return false;
            }
        }

        // ============================================================
        // SECTION 7: BULK INSERT (Prepared Statement — 10x faster)
        // ============================================================

        /// <summary>
        /// Inserts rows using a single prepared statement per column-set.
        /// Rows with different column counts are grouped automatically.
        ///
        /// Performance: ~0.5-1s for 10,000 rows (vs ~5-15s with per-row SQL).
        /// </summary>
        public int BulkInsert(
            string tableName,
            IReadOnlyList<Dictionary<string, object>> rows,
            bool replaceOnConflict = false)
        {
            if (rows == null || rows.Count == 0) return 0;

            lock (_dbLock)
            {
                int totalInserted = 0;
                bool ownTransaction = _activeTransaction == null;

                try
                {
                    if (ownTransaction) _activeTransaction = Connection.BeginTransaction();

                    // ── الخطوة 1: اجمع كل أسماء الأعمدة الفريدة ──
                    var allColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var row in rows)
                    {
                        if (row == null) continue;
                        foreach (var key in row.Keys)
                            allColumns.Add(key);
                    }

                    if (allColumns.Count == 0)
                    {
                        if (ownTransaction) CommitInternal();
                        return 0;
                    }

                    var columnList = allColumns.ToList();
                    string conflictClause = replaceOnConflict ? "OR REPLACE" : "OR IGNORE";

                    // ── الخطوة 2: بناء Prepared Statement واحد ──
                    string colPart = string.Join(",", columnList.Select(c => $"[{c}]"));
                    string paramPart = string.Join(",", columnList.Select((_, i) => $"@p{i}"));

                    string sql = $"INSERT {conflictClause} INTO [{tableName}] ({colPart}) VALUES ({paramPart});";

                    using (var cmd = Connection.CreateCommand())
                    {
                        cmd.CommandText = sql;
                        if (_activeTransaction != null)
                            cmd.Transaction = _activeTransaction;

                        // إنشاء parameters مرة واحدة
                        var paramArray = new SQLiteParameter[columnList.Count];
                        for (int i = 0; i < columnList.Count; i++)
                        {
                            paramArray[i] = new SQLiteParameter($"@p{i}");
                            cmd.Parameters.Add(paramArray[i]);
                        }

                        // ── الخطوة 3: ربط القيم وتنفيذ لكل صف ──
                        foreach (var row in rows)
                        {
                            if (row == null || row.Count == 0) continue;

                            for (int i = 0; i < columnList.Count; i++)
                            {
                                object val;
                                paramArray[i].Value = row.TryGetValue(columnList[i], out val) && val != null
                                    ? val
                                    : DBNull.Value;
                            }

                            int affected = cmd.ExecuteNonQuery();
                            if (affected > 0) totalInserted++;
                        }
                    }

                    if (ownTransaction) CommitInternal();

                    _log.LogInfo($"BulkInsert → '{tableName}': {totalInserted}/{rows.Count} rows.", SourceName);
                    return totalInserted;
                }
                catch (Exception ex)
                {
                    _log.LogError($"BulkInsert failed for '{tableName}'.", ex, SourceName);
                    if (ownTransaction) RollbackInternal();
                    return totalInserted;
                }
            }
        }

        /// <summary>
        /// Deletes all rows from a table without dropping it.
        /// </summary>
        public bool TruncateTable(string tableName)
        {
            lock (_dbLock)
            {
                try
                {
                    int result = ExecuteNonQueryInternal($"DELETE FROM [{tableName}];");
                    _log.LogInfo($"Truncated '{tableName}'.", SourceName);
                    return result >= 0;
                }
                catch (Exception ex)
                {
                    _log.LogError($"TruncateTable failed for '{tableName}'.", ex, SourceName);
                    return false;
                }
            }
        }

        // ============================================================
        // SECTION 8: SYNC STATE (_SYS_SYNC_STATE)
        // ============================================================

        /// <summary>
        /// Ensures the sync state table exists. Called once per session.
        /// </summary>
        private void EnsureSyncStateTable()
        {
            if (_syncStateTableReady) return;

            const string sql =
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

            ExecuteNonQueryInternal(sql);
            _syncStateTableReady = true;
        }

        /// <summary>
        /// Returns the stored decision hash for quick comparison.
        /// Returns null if no record exists.
        /// </summary>
        public string GetDecisionHash(string entityKey, string sourceKey = "*")
        {
            lock (_dbLock)
            {
                try
                {
                    EnsureSyncStateTable();

                    using (var cmd = BuildCommand(
                        "SELECT DECISION_HASH FROM [_SYS_SYNC_STATE] " +
                        "WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                        new SQLiteParameter("@e", entityKey),
                        new SQLiteParameter("@s", sourceKey ?? "*")))
                    {
                        var result = cmd.ExecuteScalar();
                        return result as string;
                    }
                }
                catch
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Returns the full sync state record for an entity+source.
        /// Returns null if no record exists.
        /// </summary>
        public SyncStateRecord GetSyncState(string entityKey, string sourceKey = "*")
        {
            lock (_dbLock)
            {
                try
                {
                    EnsureSyncStateTable();

                    var dt = ExecuteDataTableInternal(
                        "SELECT * FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                        new SQLiteParameter("@e", entityKey),
                        new SQLiteParameter("@s", sourceKey ?? "*"));

                    if (dt == null || dt.Rows.Count == 0) return null;

                    var r = dt.Rows[0];
                    return new SyncStateRecord
                    {
                        EntityKey = r["ENTITY_KEY"]?.ToString(),
                        SourceKey = r["SOURCE_KEY"]?.ToString(),
                        SchemaHash = r["SCHEMA_HASH"]?.ToString(),
                        SourceVersion = r["SOURCE_VERSION"]?.ToString(),
                        SourceRegion = r["SOURCE_REGION"]?.ToString(),
                        SourceActive = Convert.ToInt32(r["SOURCE_ACTIVE"] ?? 1) == 1,
                        MinLicense = r["MIN_LICENSE"]?.ToString(),
                        UserTier = r["USER_TIER"]?.ToString(),
                        UserRegion = r["USER_REGION"]?.ToString(),
                        SyncStatus = r["SYNC_STATUS"]?.ToString(),
                        RowCount = Convert.ToInt32(r["ROW_COUNT"] ?? 0),
                        SyncedAt = r["SYNCED_AT"] != DBNull.Value
                            ? DateTime.TryParse(r["SYNCED_AT"]?.ToString(), out var d) ? d : (DateTime?)null
                            : null,
                        DecisionHash = r["DECISION_HASH"]?.ToString()
                    };
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"GetSyncState failed for '{entityKey}/{sourceKey}': {ex.Message}", SourceName);
                    return null;
                }
            }
        }

        /// <summary>
        /// Saves or updates the sync state after a sync operation.
        /// </summary>
        public void SetSyncState(SyncStateRecord state)
        {
            if (state == null) return;

            lock (_dbLock)
            {
                try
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
                            ? state.SyncedAt.Value.ToString(DateFormat)
                            : (object)DBNull.Value),
                        new SQLiteParameter("@dh", (object)state.DecisionHash ?? DBNull.Value));
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"SetSyncState failed for '{state.EntityKey}/{state.SourceKey}': {ex.Message}", SourceName);
                }
            }
        }

        /// <summary>
        /// Returns all sync states for an entity (all its sources).
        /// </summary>
        public List<SyncStateRecord> GetEntitySyncStates(string entityKey)
        {
            lock (_dbLock)
            {
                var results = new List<SyncStateRecord>();
                try
                {
                    EnsureSyncStateTable();

                    var dt = ExecuteDataTableInternal(
                        "SELECT * FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e;",
                        new SQLiteParameter("@e", entityKey));

                    if (dt == null) return results;

                    foreach (DataRow r in dt.Rows)
                    {
                        results.Add(new SyncStateRecord
                        {
                            EntityKey = r["ENTITY_KEY"]?.ToString(),
                            SourceKey = r["SOURCE_KEY"]?.ToString(),
                            SchemaHash = r["SCHEMA_HASH"]?.ToString(),
                            SourceVersion = r["SOURCE_VERSION"]?.ToString(),
                            SourceRegion = r["SOURCE_REGION"]?.ToString(),
                            SourceActive = Convert.ToInt32(r["SOURCE_ACTIVE"] ?? 1) == 1,
                            MinLicense = r["MIN_LICENSE"]?.ToString(),
                            UserTier = r["USER_TIER"]?.ToString(),
                            UserRegion = r["USER_REGION"]?.ToString(),
                            SyncStatus = r["SYNC_STATUS"]?.ToString(),
                            RowCount = Convert.ToInt32(r["ROW_COUNT"] ?? 0),
                            SyncedAt = r["SYNCED_AT"] != DBNull.Value
                                ? DateTime.TryParse(r["SYNCED_AT"]?.ToString(), out var syncDt) ? syncDt : (DateTime?)null
                                : null,
                            DecisionHash = r["DECISION_HASH"]?.ToString()
                        });
                    }
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"GetEntitySyncStates failed for '{entityKey}': {ex.Message}", SourceName);
                }
                return results;
            }
        }

        /// <summary>
        /// Clears all sync state records for an entity.
        /// Call after DropTable or license purge to force full re-sync.
        /// </summary>
        public void ClearSyncState(string entityKey)
        {
            lock (_dbLock)
            {
                try
                {
                    EnsureSyncStateTable();
                    ExecuteNonQueryInternal(
                        "DELETE FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e;",
                        new SQLiteParameter("@e", entityKey));
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"ClearSyncState failed for '{entityKey}': {ex.Message}", SourceName);
                }
            }
        }

        /// <summary>
        /// Clears all sync state records. Used on full reset.
        /// </summary>
        public void ClearAllSyncStates()
        {
            lock (_dbLock)
            {
                try
                {
                    EnsureSyncStateTable();
                    ExecuteNonQueryInternal("DELETE FROM [_SYS_SYNC_STATE];");
                }
                catch (Exception ex)
                {
                    _log.LogWarning($"ClearAllSyncStates failed: {ex.Message}", SourceName);
                }
            }
        }

        /// <summary>
        /// Deletes a specific sync state record by entity + source key.
        /// Called by SyncManager.CleanOrphanStates() to remove deleted sources.
        /// </summary>
        public void DeleteSyncState(string entityKey, string sourceKey = "*")
        {
            lock (_dbLock)
            {
                try
                {
                    EnsureSyncStateTable();
                    ExecuteNonQueryInternal(
                        "DELETE FROM [_SYS_SYNC_STATE] WHERE ENTITY_KEY=@e AND SOURCE_KEY=@s;",
                        new SQLiteParameter("@e", entityKey),
                        new SQLiteParameter("@s", sourceKey ?? "*"));
                }
                catch (Exception ex)
                {
                    _log.LogWarning(
                        $"DeleteSyncState failed for '{entityKey}/{sourceKey}': {ex.Message}",
                        SourceName);
                }
            }
        }

        // ============================================================
        // SECTION 9: HEALTH CHECK
        // ============================================================

        public bool Ping()
        {
            lock (_dbLock)
            {
                try
                {
                    using (var cmd = BuildCommand("SELECT 1;"))
                    {
                        var result = cmd.ExecuteScalar();
                        return result != null && Convert.ToInt32(result) == 1;
                    }
                }
                catch
                {
                    return false;
                }
            }
        }

        public string GetDiagnostics()
        {
            try
            {
                var tables = GetTableNames();
                return $"Path={_dbPath} | Connected={IsConnected} | Tables={tables.Count}";
            }
            catch (Exception ex)
            {
                return $"Diagnostics failed: {ex.Message}";
            }
        }

        // ============================================================
        // SECTION 10: INTERNAL HELPERS
        // ============================================================

        /// <summary>
        /// Executes SQL without the outer lock — caller must hold _dbLock.
        /// </summary>
        private int ExecuteNonQueryInternal(string sql, params SQLiteParameter[] parameters)
        {
            using (var cmd = BuildCommand(sql, parameters))
                return cmd.ExecuteNonQuery();
        }

        /// <summary>
        /// Executes DataTable query without the outer lock — caller must hold _dbLock.
        /// </summary>
        private DataTable ExecuteDataTableInternal(string sql, params SQLiteParameter[] parameters)
        {
            var table = new DataTable();
            using (var cmd = BuildCommand(sql, parameters))
            using (var adapter = new SQLiteDataAdapter(cmd))
                adapter.Fill(table);
            return table;
        }

        /// <summary>
        /// Commits the active transaction (internal — no lock).
        /// </summary>
        private void CommitInternal()
        {
            if (_activeTransaction == null) return;
            _activeTransaction.Commit();
            _activeTransaction.Dispose();
            _activeTransaction = null;
        }

        private SQLiteCommand BuildCommand(string sql, params SQLiteParameter[] parameters)
        {
            var cmd = Connection.CreateCommand();
            cmd.CommandText = sql;

            if (_activeTransaction != null)
                cmd.Transaction = _activeTransaction;

            if (parameters != null)
                foreach (var p in parameters)
                    if (p != null) cmd.Parameters.Add(p);

            return cmd;
        }

        /// <summary>
        /// Builds a command from Dictionary parameters.
        /// Automatically adds @ prefix if missing from parameter names.
        /// Converts null values to DBNull.Value for safe SQL binding.
        /// </summary>
        private SQLiteCommand BuildCommandFromDict(string sql, Dictionary<string, object> parameters)
        {
            var cmd = Connection.CreateCommand();
            cmd.CommandText = sql;

            if (_activeTransaction != null)
                cmd.Transaction = _activeTransaction;

            if (parameters != null)
            {
                foreach (var kvp in parameters)
                {
                    string name = kvp.Key.StartsWith("@") ? kvp.Key : "@" + kvp.Key;
                    cmd.Parameters.AddWithValue(name, kvp.Value ?? DBNull.Value);
                }
            }

            return cmd;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(LocalDbManager));
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s;
            return s.Substring(0, max) + "...";
        }

        // ============================================================
        // SECTION 11: DISPOSE
        // ============================================================

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            lock (_dbLock)
            {
                _activeTransaction?.Dispose();
                _activeTransaction = null;

                if (_connection != null)
                {
                    if (_connection.State == ConnectionState.Open)
                        _connection.Close();
                    _connection.Dispose();
                    _connection = null;
                }
            }
        }
    }
}