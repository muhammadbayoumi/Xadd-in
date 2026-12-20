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
 * THREAD SAFETY (5-A):
 *   Reads and writes use SEPARATE connections guarded by SEPARATE locks:
 *     - Writes (INSERT/UPDATE/DELETE/DDL/transactions) → _connection, serialized by _writeLock.
 *     - Reads (SELECT/TableExists/Ping)               → _readConnection, serialized by _readLock.
 *   Because the locks are independent, a long write (e.g. a bulk insert) no longer blocks UI
 *   reads — WAL mode lets the read connection observe the last committed snapshot while the
 *   write connection is mid-transaction. Each connection is single-threaded (its own lock); a
 *   single SQLite connection is NOT safe for concurrent command execution, which the old
 *   shared-connection + ReaderWriterLockSlim design risked.
 *
 * DRY PATTERN:
 *   All lock-try-catch boilerplate is unified via ReadOp<T>() and WriteOp<T>()/WriteOp() helpers.
 *   Adding retry logic, connection recovery, or metrics collection requires changes in ONE place.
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
using System.Globalization;
using System.Linq;
using System.Threading;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Database
{

    // ============================================================
    // LOCAL DB MANAGER
    // ============================================================

    /// <summary>
    /// The single gateway to the local SQLite database.
    /// Registered as a singleton in AddinServices.
    /// </summary>
    // Split across files (god-class decomposition #10): the atomic write path (BulkInsert / ApplySourceWrite
    // / SourceWriteSession) lives in LocalDbManager.WriteSession.cs; the _SYS_SYNC_STATE persistence lives in
    // LocalDbManager.SyncState.cs. Same class.
    public partial class LocalDbManager : IDisposable, IReconcileStore
    {
        // ============================================================
        // SECTION 1: FIELDS & CONSTANTS
        // ============================================================

        private const string SourceName = "LocalDb";

        private readonly ILoggerService _log;
        private readonly string _dbPath;

        // 5-A: separate locks so reads and writes can proceed concurrently (see header).
        private readonly object _writeLock = new object();
        private readonly object _readLock = new object();

        private SQLiteConnection _connection;       // write / DDL / transactions
        private SQLiteConnection _readConnection;   // read-only queries (WAL snapshot reads)
        private SQLiteTransaction _activeTransaction;
        private volatile bool _disposed;
        private volatile bool _syncStateTableReady;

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

        // Production ctor: the DB lives at the fixed per-user location (mbiXaddin.Core.Paths).
        public LocalDbManager(ILoggerService log)
            : this(log, Paths.DatabaseFullPath)
        {
        }

        // Testability/DI ctor: point the manager at a specific database file. Tests pass a temp
        // file so integration tests never touch the real user database. Behaviour is identical.
        public LocalDbManager(ILoggerService log, string dbPath)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _dbPath = dbPath ?? throw new ArgumentNullException(nameof(dbPath));
        }

        // ============================================================
        // SECTION 3: SAFE EXECUTION HELPERS (DRY)
        // ============================================================

        /// <summary>
        /// Executes a read operation under ReadLock with standardized error handling.
        /// Concurrent reads are allowed — UI panels won't block each other or during sync reads.
        /// </summary>
        /// <summary>
        /// How long a read waits for the read lock before giving up. Three read paths run on the Excel
        /// UI THREAD — ThisAddIn.CreateRibbonObjects (inside Office's ribbon query), the ribbon Load
        /// handler, and every dynamic menu open — and an untimed `lock` in front of a timed statement
        /// bounds nothing: the thread never reaches the statement. Sized to outlast a legitimate slow
        /// read on a cold file while still being far below what a user would call a freeze.
        /// </summary>
        private const int ReadLockTimeoutMs = 8000;

        private T ReadOp<T>(Func<T> action, T fallback, string context)
        {
            T value;
            bool acquired = BoundedMonitor.TryRun(_readLock, ReadLockTimeoutMs, () =>
            {
                try
                {
                    return action();
                }
                catch (Exception ex)
                {
                    _log.LogError($"{context} failed.", ex, SourceName);
                    return fallback;
                }
            }, out value);

            if (acquired) return value;

            // Refused, not silently empty. The caller gets the same fallback a failed read gives, but the
            // log distinguishes the two: an empty table and a lock we never got are different answers, and
            // only one of them means the machine is in trouble.
            _log.LogError(
                $"{context} gave up after {ReadLockTimeoutMs} ms waiting for the read lock — a write is " +
                "still running, or a previous operation did not release it.", null, SourceName);

            return fallback;
        }

        /// <summary>
        /// Executes a write operation under WriteLock with standardized error handling.
        /// Exclusive access — blocks all readers and writers until complete.
        /// </summary>
        /// <summary>
        /// How long a write waits for the write lock. Longer than the read bound because a legitimate
        /// ingest holds this lock for its whole transaction. The UI thread reaches this path too — the
        /// sync-state table check runs during menu construction — so it cannot be unbounded either.
        /// </summary>
        private const int WriteLockTimeoutMs = 120_000;

        private T WriteOp<T>(Func<T> action, T fallback, string context)
        {
            T value;
            bool acquired = BoundedMonitor.TryRun(_writeLock, WriteLockTimeoutMs, () =>
            {
                try
                {
                    return action();
                }
                catch (Exception ex)
                {
                    _log.LogError($"{context} failed.", ex, SourceName);
                    return fallback;
                }
            }, out value);

            if (acquired) return value;

            _log.LogError(
                $"{context} gave up after {WriteLockTimeoutMs} ms waiting for the write lock.",
                null, SourceName);

            return fallback;
        }

        /// <summary>
        /// Executes a void write operation under WriteLock with standardized error handling.
        /// </summary>
        private void WriteOp(Action action, string context)
        {
            bool acquired = BoundedMonitor.TryRun(_writeLock, WriteLockTimeoutMs, () =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _log.LogError($"{context} failed.", ex, SourceName);
                }
            });

            if (!acquired)
                _log.LogError(
                    $"{context} gave up after {WriteLockTimeoutMs} ms waiting for the write lock.",
                    null, SourceName);
        }

        // ============================================================
        // SECTION 4: CONNECTION MANAGEMENT
        // ============================================================

        /// <summary>
        /// Gets or opens the SQLite connection (lazy initialization).
        /// NOT thread-safe on its own — callers must hold a lock.
        /// </summary>
        private SQLiteConnection Connection
        {
            get
            {
                EnsureNotDisposed();

                if (_connection == null || _connection.State == ConnectionState.Closed ||
                    _connection.State == ConnectionState.Broken)
                {
                    EnsureOpen(ref _connection, "write");
                }

                return _connection;
            }
        }

        /// <summary>
        /// Gets or opens the dedicated read connection (5-A). Used only by read operations so
        /// reads never wait on the write lock. NOT thread-safe on its own — callers hold _readLock.
        /// </summary>
        private SQLiteConnection ReadConnection
        {
            get
            {
                EnsureNotDisposed();

                if (_readConnection == null || _readConnection.State == ConnectionState.Closed ||
                    _readConnection.State == ConnectionState.Broken)
                {
                    EnsureOpen(ref _readConnection, "read");
                }

                return _readConnection;
            }
        }

        public bool IsConnected
        {
            get
            {
                return ReadOp(
                    () => _connection != null && _connection.State == ConnectionState.Open,
                    false, nameof(IsConnected));
            }
        }

        /// <summary>
        /// How long SQLite's own busy handler waits for a locked database before giving up. Small on
        /// purpose: three read paths run on the Excel UI THREAD — ThisAddIn.CreateRibbonObjects (inside
        /// Office's ribbon query), the ribbon Load handler, and every dynamic menu open — so a wait long
        /// enough to notice is a wait the user calls a freeze.
        /// </summary>
        private const int BusyTimeoutMs = 1500;

        /// <summary>
        /// The ceiling on a single statement, in seconds. Without it the provider's managed retry loop
        /// falls back to its 30-second default, which is what a contended file (a second Excel, OneDrive
        /// syncing Roaming AppData where this database lives, an antivirus scanner) actually costs today.
        /// </summary>
        private const int CommandTimeoutSeconds = 10;

        /// <summary>
        /// The single definition of how this add-in connects to its database — extracted so the timeout
        /// contract is stated in one place and can be asserted directly by tests, rather than being four
        /// property assignments buried inside a lazy-open method where a missing one is invisible.
        /// </summary>
        internal static string BuildConnectionString(string dbPath)
            => new SQLiteConnectionStringBuilder
            {
                DataSource = dbPath,
                Version = 3,
                FailIfMissing = false,

                // Pooling off so Dispose really closes the file. With pooling on, a "closed" Excel keeps
                // the handle and the next process finds the database locked.
                Pooling = false,

                BusyTimeout = BusyTimeoutMs,
                DefaultTimeout = CommandTimeoutSeconds,
            }.ToString();

        /// <summary>
        /// Opens (or reopens) the given connection with the shared connection string + pragmas.
        /// Used for both the write and read connections (5-A). Caller holds the matching lock.
        /// </summary>
        private void EnsureOpen(ref SQLiteConnection conn, string label)
        {
            try
            {
                if (conn == null)
                    conn = new SQLiteConnection(BuildConnectionString(_dbPath));

                if (conn.State != ConnectionState.Open)
                {
                    conn.Open();

                    using (var cmd = conn.CreateCommand())
                    {
                        cmd.CommandText = PragmaScript;
                        cmd.ExecuteNonQuery();
                    }

                    _log.LogInfo($"Connected ({label}) → {Paths.SanitizePath(_dbPath)}", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogError($"Failed to open {label} connection.", ex, SourceName);
                throw;
            }
        }

        public void CloseConnection()
        {
            WriteOp(() =>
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
                    _log.LogInfo("Write connection closed.", SourceName);
                }
            }, nameof(CloseConnection));

            // 5-A: the read connection lives under its own lock.
            lock (_readLock)
            {
                if (_readConnection != null && _readConnection.State == ConnectionState.Open)
                {
                    _readConnection.Close();
                    _log.LogInfo("Read connection closed.", SourceName);
                }
            }
        }

        // ============================================================
        // SECTION 5: DDL OPERATIONS
        // ============================================================

        public bool TableExists(string tableName)
        {
            return ReadOp(() =>
            {
                const string sql =
                    "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@name;";

                using (var cmd = BuildReadCommand(sql, new SQLiteParameter("@name", tableName)))
                {
                    var result = cmd.ExecuteScalar();
                    return Convert.ToInt32(result) > 0;
                }
            }, false, $"TableExists('{tableName}')");
        }

        public bool CreateTable(string createTableSql)
        {
            return WriteOp(() =>
            {
                ExecuteNonQueryInternal(createTableSql);
                return true;
            }, false, nameof(CreateTable));
        }

        public bool DropTable(string tableName)
        {
            return WriteOp(() =>
            {
                ExecuteNonQueryInternal($"DROP TABLE IF EXISTS {SqlIdentifier.BracketQuote(tableName)};");
                _log.LogInfo($"Table '{tableName}' dropped.", SourceName);
                return true;
            }, false, $"DropTable('{tableName}')");
        }

        public List<string> GetTableNames()
        {
            return ReadOp(() =>
            {
                var tables = new List<string>();
                const string sql =
                    "SELECT name FROM sqlite_master " +
                    "WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

                using (var cmd = BuildReadCommand(sql))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        tables.Add(reader.GetString(0));
                }
                return tables;
            }, new List<string>(), nameof(GetTableNames));
        }

        /// <summary>
        /// Column names of a table via PRAGMA table_info (case-insensitive set).
        /// Empty set when the table does not exist. The single access point for live DDL
        /// columns — used by the schema-integrity guard and column migrations.
        /// </summary>
        public HashSet<string> GetTableColumnNames(string tableName)
        {
            var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(tableName)) return empty;

            return ReadOp(() =>
            {
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // PRAGMA cannot take a parameter for the identifier — SqlIdentifier bracket-quotes it
                // (trims + strips ']') so a hostile/typo name cannot break out of the brackets.
                using (var cmd = BuildReadCommand($"PRAGMA table_info({SqlIdentifier.BracketQuote(tableName)});"))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        columns.Add(reader.GetString(1));   // PRAGMA column 1 = "name"
                }
                return columns;
            }, empty, $"GetTableColumnNames('{tableName}')");
        }

        // ============================================================
        // SECTION 6: DML OPERATIONS
        // ============================================================

        public int ExecuteNonQuery(string sql, params SQLiteParameter[] parameters)
        {
            return WriteOp(
                () => ExecuteNonQueryInternal(sql, parameters),
                -1, $"ExecuteNonQuery SQL: {Truncate(sql, 200)}");
        }

        public object ExecuteScalar(string sql, params SQLiteParameter[] parameters)
        {
            return ReadOp(() =>
            {
                using (var cmd = BuildReadCommand(sql, parameters))
                    return cmd.ExecuteScalar();
            }, null, $"ExecuteScalar SQL: {Truncate(sql, 200)}");
        }

        /// <summary>
        /// Executes a SELECT query and returns a filled DataTable.
        /// Preferred over ExecuteReader — no resource leak risk.
        /// </summary>
        public DataTable ExecuteDataTable(string sql, params SQLiteParameter[] parameters)
        {
            return ReadOp(() =>
            {
                var table = new DataTable();
                using (var cmd = BuildReadCommand(sql, parameters))
                using (var adapter = new SQLiteDataAdapter(cmd))
                    adapter.Fill(table);
                return table;
            }, new DataTable(), $"ExecuteDataTable SQL: {Truncate(sql, 200)}");
        }

        // ── Dictionary-based parameter overloads ──────────────────
        // For services that build
        // parameter dictionaries instead of SQLiteParameter arrays.
        // Safer than string concatenation — prevents SQL injection.

        /// <summary>
        /// ExecuteScalar with Dictionary parameters.
        /// Keys are parameter names (with or without @), values are the parameter values.
        /// </summary>
        public object ExecuteScalar(string sql, Dictionary<string, object> parameters)
        {
            return ReadOp(() =>
            {
                using (var cmd = BuildReadCommandFromDict(sql, parameters))
                    return cmd.ExecuteScalar();
            }, null, $"ExecuteScalar(dict) SQL: {Truncate(sql, 200)}");
        }

        /// <summary>
        /// ExecuteDataTable with Dictionary parameters.
        /// </summary>
        public DataTable ExecuteDataTable(string sql, Dictionary<string, object> parameters)
        {
            return ReadOp(() =>
            {
                var table = new DataTable();
                using (var cmd = BuildReadCommandFromDict(sql, parameters))
                using (var adapter = new SQLiteDataAdapter(cmd))
                    adapter.Fill(table);
                return table;
            }, new DataTable(), $"ExecuteDataTable(dict) SQL: {Truncate(sql, 200)}");
        }

        /// <summary>
        /// ExecuteNonQuery with Dictionary parameters.
        /// </summary>
        public int ExecuteNonQuery(string sql, Dictionary<string, object> parameters)
        {
            return WriteOp(() =>
            {
                using (var cmd = BuildCommandFromDict(sql, parameters))
                    return cmd.ExecuteNonQuery();
            }, -1, $"ExecuteNonQuery(dict) SQL: {Truncate(sql, 200)}");
        }

        // ============================================================
        // SECTION 7: TRANSACTION MANAGEMENT
        // ============================================================

        // Note: Transaction methods have unique control flow (early returns, rollback-on-failure)
        // that benefits from explicit lock management rather than SafeExecute helpers.

        public bool BeginTransaction()
        {
            lock (_writeLock)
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
            lock (_writeLock)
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
            lock (_writeLock)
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

        // ============================================================
        // ROW PROVENANCE (defect #8) — per-row source attribution + targeted delete
        // ============================================================

        /// <summary>
        /// Hidden physical column stamped with the SOURCE_KEY that wrote each row, so a removed/renamed
        /// source's rows can be deleted with precision (defect #8). Leading underscore marks it a system
        /// column; it is NOT a metadata (SchemaRule) column, so it never affects the SchemaHash and is
        /// stripped from SELECT * reads before display/export.
        /// </summary>
        public const string ProvenanceColumn = "_SRC";

        /// <summary>
        /// Idempotently adds the row-provenance column to an existing operational table. Additive ALTER
        /// only — never drops or rewrites data, so pre-existing rows simply keep a NULL provenance (they
        /// are never eligible for targeted deletion). No-op when the table is absent or the column already
        /// exists. Never throws — a failed migration must not block a sync.
        /// </summary>
        public void EnsureProvenanceColumn(string tableName)
            => EnsureColumn(tableName, ProvenanceColumn, "TEXT");

        /// <summary>
        /// Idempotent additive migration: adds <paramref name="column"/> (<paramref name="sqlType"/>) to an
        /// existing table if missing. The single home for the "add column if absent" recipe shared by the
        /// provenance column and the alert-table columns. No-op when the table is absent or the column
        /// already exists. Never throws — a failed migration must not block a sync.
        /// </summary>
        public void EnsureColumn(string table, string column, string sqlType)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(table) || string.IsNullOrWhiteSpace(column)) return;
                var cols = GetTableColumnNames(table);
                if (cols.Count == 0) return;             // table absent — a fresh CREATE handles it
                if (cols.Contains(column)) return;       // already present
                ExecuteNonQuery($"ALTER TABLE {SqlIdentifier.BracketQuote(table)} ADD COLUMN [{column}] {sqlType};");
                _log.LogInfo($"[SCHEMA] Added column '{column}' to '{table}'.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[SCHEMA] Column migration skipped for '{table}.{column}': {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Deletes exactly the rows a given source wrote (<see cref="ProvenanceColumn"/> = sourceKey) from
        /// one operational table (defect #8). Rows with a NULL provenance (written before the migration,
        /// or never stamped) are NEVER touched — unattributable rows are preserved. Returns the number of
        /// rows deleted (0 when the table/column is absent). Never throws.
        /// </summary>
        public int DeleteRowsForSource(string tableName, string sourceKey)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(tableName) || string.IsNullOrWhiteSpace(sourceKey)) return 0;
                if (!TableExists(tableName)) return 0;
                if (!GetTableColumnNames(tableName).Contains(ProvenanceColumn)) return 0;

                int deleted = ExecuteNonQuery(
                    $"DELETE FROM {SqlIdentifier.BracketQuote(tableName)} WHERE [{ProvenanceColumn}] = @src;",
                    new SQLiteParameter("@src", sourceKey));

                if (deleted > 0)
                    _log.LogInfo(
                        $"[PROVENANCE] Deleted {deleted} row(s) from '{tableName}' for removed source '{sourceKey}'.",
                        SourceName);
                return deleted < 0 ? 0 : deleted;
            }
            catch (Exception ex)
            {
                _log.LogWarning(
                    $"[PROVENANCE] Row cleanup skipped for '{tableName}'/'{sourceKey}': {ex.Message}", SourceName);
                return 0;
            }
        }

        /// <summary>Row count of a table on the write connection, within the active transaction.</summary>
        private long CountRowsInternal(string tableName)
        {
            using (var cmd = BuildCommand($"SELECT COUNT(*) FROM {SqlIdentifier.BracketQuote(tableName)};"))
            {
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
            }
        }

        /// <summary>
        /// Row count of a table, read on the WRITE connection, so it sees the caller's uncommitted
        /// changes — which the read connection's ExecuteScalar does not (#1100). Returns -1 when the
        /// count could not be read, a missing table included.
        /// </summary>
        public long CountRowsInTransaction(string tableName)
            => WriteOp(() => CountRowsInternal(tableName), -1L, $"CountRowsInTransaction('{tableName}')");

        /// <summary>
        /// Column names of a table via PRAGMA table_info (case-insensitive set), read on the WRITE
        /// connection, so it sees the caller's uncommitted changes — which the read connection's
        /// <see cref="GetTableColumnNames"/> does not (#1100). Empty set when the table does not exist.
        /// </summary>
        public HashSet<string> GetTableColumnNamesInTransaction(string tableName)
        {
            var empty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(tableName)) return empty;

            return WriteOp(() =>
            {
                var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // PRAGMA cannot take a parameter for the identifier — SqlIdentifier bracket-quotes it
                // (trims + strips ']') so a hostile/typo name cannot break out of the brackets.
                using (var cmd = BuildCommand($"PRAGMA table_info({SqlIdentifier.BracketQuote(tableName)});"))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                        columns.Add(reader.GetString(1));   // PRAGMA column 1 = "name"
                }
                return columns;
            }, empty, $"GetTableColumnNamesInTransaction('{tableName}')");
        }

        /// <summary>
        /// Deletes all rows from a table without dropping it.
        /// </summary>
        public bool TruncateTable(string tableName)
        {
            return WriteOp(() =>
            {
                int result = ExecuteNonQueryInternal($"DELETE FROM {SqlIdentifier.BracketQuote(tableName)};");
                _log.LogInfo($"Truncated '{tableName}'.", SourceName);
                return result >= 0;
            }, false, $"TruncateTable('{tableName}')");
        }


        // ============================================================
        // SECTION 10: HEALTH CHECK
        // ============================================================

        public bool Ping()
        {
            return ReadOp(() =>
            {
                using (var cmd = BuildReadCommand("SELECT 1;"))
                {
                    var result = cmd.ExecuteScalar();
                    return result != null && Convert.ToInt32(result) == 1;
                }
            }, false, nameof(Ping));
        }

        public string GetDiagnostics()
        {
            try
            {
                var tables = GetTableNames();
                return $"Path={Paths.SanitizePath(_dbPath)} | Connected={IsConnected} | Tables={tables.Count}";
            }
            catch (Exception ex)
            {
                return $"Diagnostics failed: {ex.Message}";
            }
        }

        // ============================================================
        // SECTION 11: INTERNAL HELPERS
        // ============================================================

        /// <summary>
        /// Executes SQL without the outer lock — caller must hold a lock.
        /// </summary>
        private int ExecuteNonQueryInternal(string sql, params SQLiteParameter[] parameters)
        {
            using (var cmd = BuildCommand(sql, parameters))
                return cmd.ExecuteNonQuery();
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

        // ── 5-A: read-connection command builders ─────────────────
        // Build commands on the dedicated READ connection and never attach a transaction
        // (transactions live on the write connection). Callers run inside ReadOp → _readLock.

        private SQLiteCommand BuildReadCommand(string sql, params SQLiteParameter[] parameters)
        {
            var cmd = ReadConnection.CreateCommand();
            cmd.CommandText = sql;

            if (parameters != null)
                foreach (var p in parameters)
                    if (p != null) cmd.Parameters.Add(p);

            return cmd;
        }

        private SQLiteCommand BuildReadCommandFromDict(string sql, Dictionary<string, object> parameters)
        {
            var cmd = ReadConnection.CreateCommand();
            cmd.CommandText = sql;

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

        /// <summary>
        /// Maps a DataRow from _SYS_SYNC_STATE to a SyncStateRecord.
        /// Extracted to avoid duplication between GetSyncState and GetEntitySyncStates.
        /// </summary>
        private static SyncStateRecord MapSyncStateRow(DataRow r)
        {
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
                    ? DateTime.TryParse(r["SYNCED_AT"]?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null
                    : null,
                DecisionHash = r["DECISION_HASH"]?.ToString()
            };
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
        // SECTION 12: DISPOSE
        // ============================================================

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            // 5-A: tear down both connections under their respective locks — BOUNDED, because this runs
            // on the Excel UI thread at shutdown. An untimed wait here is how a ghost EXCEL.EXE is made:
            // Excel's window closes, this blocks behind a write that will never finish (or a lock that
            // was stranded), and the process stays resident holding the database file and 250 MB. The
            // user sees Excel "closed"; the next launch finds its own database locked.
            //
            // On timeout the connections are abandoned rather than closed. That is the correct trade: a
            // leaked handle dies with the process seconds later, whereas a blocked Dispose means the
            // process never dies at all.
            bool writeClosed = BoundedMonitor.TryRun(_writeLock, DisposeLockTimeoutMs, () =>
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
            });

            bool readClosed = BoundedMonitor.TryRun(_readLock, DisposeLockTimeoutMs, () =>
            {
                if (_readConnection != null)
                {
                    if (_readConnection.State == ConnectionState.Open)
                        _readConnection.Close();
                    _readConnection.Dispose();
                    _readConnection = null;
                }
            });

            if (!writeClosed || !readClosed)
                SafeLogShutdown(
                    $"Database shutdown timed out after {DisposeLockTimeoutMs} ms " +
                    $"(write closed: {writeClosed}, read closed: {readClosed}). Connections abandoned so " +
                    "Excel can exit; the operating system reclaims them with the process.");
        }

        /// <summary>
        /// Two seconds. Excel is closing and the user is waiting on it — this is a last chance to close
        /// cleanly, not a wait for work to finish.
        /// </summary>
        private const int DisposeLockTimeoutMs = 2000;

        /// <summary>
        /// Logging during shutdown must never be the thing that prevents shutdown: the log sinks are
        /// being torn down at the same moment, so a throw here is entirely plausible.
        /// </summary>
        private void SafeLogShutdown(string message)
        {
            try { _log?.LogError(message, null, SourceName); }
            catch
            {
                // The logger itself failed — sinks are being torn down at the same moment. Debug.WriteLine
                // needs no file and no queue, so it is the last thing still able to say anything.
                try { System.Diagnostics.Debug.WriteLine($"[{SourceName}] {message}"); }
                catch { /* Nothing is left to try. Throwing from here would block Excel from closing. */ }
            }
        }
    }
}