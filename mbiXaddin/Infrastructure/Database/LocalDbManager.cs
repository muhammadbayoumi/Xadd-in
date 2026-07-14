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
using System.Linq;
using System.Threading;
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
    // WRITE OUTCOME (explicit result of an atomic write)
    // ============================================================

    /// <summary>Why an atomic write did not commit. None == committed.</summary>
    public enum WriteFailureCode
    {
        None,
        WriteFailed,            // an exception during truncate/insert/state — rolled back
        EmptySnapshotRejected,  // an empty snapshot would have wiped a populated table
        TransactionConflict     // a transaction was already active (misuse / leaked ambient tx)
    }

    /// <summary>
    /// Explicit result of an atomic write, replacing the ambiguous int returned by the older
    /// BulkInsert. Distinguishes "committed with 0 affected rows" (e.g. an all-duplicate OR IGNORE)
    /// from an actual failure — the exact trap that let the old code stamp state on unwritten data.
    /// </summary>
    public sealed class WriteOutcome
    {
        public bool Committed { get; }
        public int Attempted { get; }
        public int Affected { get; }
        public int DuplicatesIgnored { get; }
        public WriteFailureCode FailureCode { get; }

        private WriteOutcome(bool committed, int attempted, int affected, int duplicatesIgnored, WriteFailureCode code)
        {
            Committed = committed;
            Attempted = attempted;
            Affected = affected;
            DuplicatesIgnored = duplicatesIgnored;
            FailureCode = code;
        }

        public static WriteOutcome Success(int attempted, int affected, int duplicatesIgnored)
            => new WriteOutcome(true, attempted, affected, duplicatesIgnored, WriteFailureCode.None);

        public static WriteOutcome Failed(WriteFailureCode code)
            => new WriteOutcome(false, 0, 0, 0, code);

        public override string ToString()
            => Committed
                ? $"[WRITE OK] attempted={Attempted} affected={Affected} dupIgnored={DuplicatesIgnored}"
                : $"[WRITE FAIL:{FailureCode}]";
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
        private T ReadOp<T>(Func<T> action, T fallback, string context)
        {
            lock (_readLock)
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
            }
        }

        /// <summary>
        /// Executes a write operation under WriteLock with standardized error handling.
        /// Exclusive access — blocks all readers and writers until complete.
        /// </summary>
        private T WriteOp<T>(Func<T> action, T fallback, string context)
        {
            lock (_writeLock)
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
            }
        }

        /// <summary>
        /// Executes a void write operation under WriteLock with standardized error handling.
        /// </summary>
        private void WriteOp(Action action, string context)
        {
            lock (_writeLock)
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    _log.LogError($"{context} failed.", ex, SourceName);
                }
            }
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
        /// Opens (or reopens) the given connection with the shared connection string + pragmas.
        /// Used for both the write and read connections (5-A). Caller holds the matching lock.
        /// </summary>
        private void EnsureOpen(ref SQLiteConnection conn, string label)
        {
            try
            {
                if (conn == null)
                {
                    var builder = new SQLiteConnectionStringBuilder
                    {
                        DataSource = _dbPath,
                        Version = 3,
                        FailIfMissing = false,
                        Pooling = false
                    };
                    conn = new SQLiteConnection(builder.ToString());
                }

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
                ExecuteNonQueryInternal($"DROP TABLE IF EXISTS [{tableName}];");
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

                // PRAGMA cannot take a parameter for the identifier — bracket-quote it and
                // strip ']' so a hostile/typo name cannot break out of the brackets.
                string safe = tableName.Replace("]", string.Empty);
                using (var cmd = BuildReadCommand($"PRAGMA table_info([{safe}]);"))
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
        // Used by PipelineLogger and future services that build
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
        // SECTION 8: BULK INSERT (Prepared Statement — 10x faster)
        // ============================================================

        // Note: BulkInsert has complex transaction management and multi-step logic
        // that benefits from explicit lock management rather than SafeExecute helpers.
        // Column discovery and SQL construction are pre-computed outside the lock
        // to minimize write-lock hold time.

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

            lock (_writeLock)
            {
                bool ownTransaction = _activeTransaction == null;
                try
                {
                    if (ownTransaction) _activeTransaction = Connection.BeginTransaction();

                    var result = BulkInsertCore(tableName, rows, replaceOnConflict);

                    if (ownTransaction) CommitInternal();

                    _log.LogInfo($"BulkInsert → '{tableName}': {result.Affected}/{rows.Count} rows.", SourceName);
                    return result.Affected;
                }
                catch (Exception ex)
                {
                    // Legacy best-effort callers (logging, metadata) keep the non-throwing int contract,
                    // but on failure we now return 0 — never a misleading partial count (defect #7). A
                    // caller that needs all-or-nothing must use ApplySourceWrite (returns WriteOutcome).
                    _log.LogError($"BulkInsert failed for '{tableName}'.", ex, SourceName);
                    if (ownTransaction) RollbackInternal();
                    return 0;
                }
            }
        }

        /// <summary>
        /// Row-writing engine shared by the public BulkInsert and the atomic ApplySourceWrite.
        /// Runs inside the caller's already-open transaction (the caller owns the lock, the BEGIN,
        /// and the COMMIT/ROLLBACK). Exceptions PROPAGATE — this core never swallows — so an atomic
        /// caller can roll the whole mutation back. Column set is the union of all rows' keys; each
        /// row is executed with a single reused prepared command (avoids the SQLite parameter limit).
        /// </summary>
        private (int Attempted, int Affected, int DuplicatesIgnored) BulkInsertCore(
            string tableName,
            IReadOnlyList<Dictionary<string, object>> rows,
            bool replaceOnConflict)
        {
            if (rows == null || rows.Count == 0) return (0, 0, 0);

            var allColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (row == null) continue;
                foreach (var key in row.Keys)
                    allColumns.Add(key);
            }
            if (allColumns.Count == 0) return (0, 0, 0);

            var columnList = allColumns.ToList();
            string conflictClause = replaceOnConflict ? "OR REPLACE" : "OR IGNORE";
            string colPart = string.Join(",", columnList.Select(c => $"[{c}]"));
            string paramPart = string.Join(",", columnList.Select((_, i) => $"@p{i}"));
            string sql = $"INSERT {conflictClause} INTO [{tableName}] ({colPart}) VALUES ({paramPart});";

            int attempted = 0, affected = 0;
            using (var cmd = Connection.CreateCommand())
            {
                cmd.CommandText = sql;
                if (_activeTransaction != null)
                    cmd.Transaction = _activeTransaction;

                // Prepare the parameter objects once, then rebind per row.
                var paramArray = new SQLiteParameter[columnList.Count];
                for (int i = 0; i < columnList.Count; i++)
                {
                    paramArray[i] = new SQLiteParameter($"@p{i}");
                    cmd.Parameters.Add(paramArray[i]);
                }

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

                    attempted++;
                    if (cmd.ExecuteNonQuery() > 0) affected++;
                }
            }

            // For OR IGNORE, rows skipped on a PK/constraint conflict count as duplicates-ignored;
            // for OR REPLACE, affected == attempted so this is 0.
            return (attempted, affected, attempted - affected);
        }

        /// <summary>
        /// Atomic all-or-nothing write for one source: (optional) truncate + row write + sync-state
        /// stamp, all inside ONE transaction under the write lock. The sync state advances ONLY if the
        /// data commits, closing defects #6/#7 (state stamped on unwritten data). Rows must already be
        /// parsed/mapped by the caller BEFORE this call so the write lock is held only for the fast
        /// local write. Returns an explicit WriteOutcome; on any failure nothing is left half-written.
        /// </summary>
        public WriteOutcome ApplySourceWrite(
            string tableName,
            bool truncateFirst,
            IReadOnlyList<Dictionary<string, object>> rows,
            bool replaceOnConflict,
            SyncStateRecord state,
            bool allowEmptySnapshot)
        {
            // Single-batch use of the streaming session (defect #13): identical all-or-nothing behavior,
            // one transaction, so the #6/#7 guarantee has ONE implementation shared with the streamed path.
            using (var session = BeginSourceWrite(tableName, truncateFirst, replaceOnConflict))
            {
                if (!session.Started)
                    return WriteOutcome.Failed(WriteFailureCode.TransactionConflict);
                if (!session.WriteBatch(rows))
                    return WriteOutcome.Failed(WriteFailureCode.WriteFailed);   // Dispose rolls back
                return session.Commit(state, allowEmptySnapshot);
            }
        }

        /// <summary>
        /// Opens a streaming write session (defect #13): ONE transaction (optional truncate, then any
        /// number of WriteBatch calls, then a single Commit that stamps the sync state) — so a large
        /// source can be mapped and inserted in bounded batches without ever holding the whole dataset in
        /// memory (critical on 32-bit Office). The all-or-nothing #6/#7 guarantee spans EVERY batch: a
        /// failed batch or an un-committed session rolls the entire transaction back. The write lock is
        /// held for the session's lifetime, so callers must Commit/Dispose promptly.
        /// Check <see cref="SourceWriteSession.Started"/> — false means another transaction was already
        /// active (the session then does nothing and just releases the lock on Dispose).
        /// </summary>
        public SourceWriteSession BeginSourceWrite(string tableName, bool truncateFirst, bool replaceOnConflict)
            => new SourceWriteSession(this, tableName, truncateFirst, replaceOnConflict);

        /// <summary>
        /// Stateful, single-use write transaction spanning multiple row batches. Not thread-safe by
        /// design — it owns the manager's write lock for its whole lifetime. Always use with `using`.
        /// </summary>
        public sealed class SourceWriteSession : IDisposable
        {
            private readonly LocalDbManager _mgr;
            private readonly string _tableName;
            private readonly bool _replaceOnConflict;
            private readonly bool _truncateRequested;
            private long _originalRowCount;
            private bool _lockHeld;
            private bool _started;
            private bool _finished;
            private int _totalAttempted, _totalAffected, _totalDuplicates;

            /// <summary>True when the transaction began; false means another transaction was active.</summary>
            public bool Started => _started;

            internal SourceWriteSession(LocalDbManager mgr, string tableName, bool truncateFirst, bool replaceOnConflict)
            {
                _mgr = mgr;
                _tableName = tableName;
                _truncateRequested = truncateFirst;
                _replaceOnConflict = replaceOnConflict;

                Monitor.Enter(mgr._writeLock);
                _lockHeld = true;

                if (mgr._activeTransaction != null)
                {
                    mgr._log.LogError(
                        $"BeginSourceWrite('{tableName}') refused: a transaction is already active.",
                        null, SourceName);
                    return;   // _started stays false; Dispose releases the lock
                }

                try
                {
                    mgr._activeTransaction = mgr.Connection.BeginTransaction();

                    // Empty-snapshot guard can only fire at Commit (the total row count is unknown until
                    // every batch has streamed), so capture the pre-truncate count here. Because the
                    // truncate is INSIDE the transaction, a Commit-time refusal rolls it back and the
                    // original rows survive — identical outcome to the old refuse-before-truncate.
                    if (truncateFirst)
                    {
                        _originalRowCount = mgr.CountRowsInternal(tableName);
                        mgr.ExecuteNonQueryInternal($"DELETE FROM [{tableName}];");
                    }
                    _started = true;
                }
                catch (Exception ex)
                {
                    mgr._log.LogError($"BeginSourceWrite failed for '{tableName}'.", ex, SourceName);
                    try { mgr.RollbackInternal(); } catch { /* best effort */ }
                    _started = false;
                }
            }

            /// <summary>
            /// Writes one batch inside the open transaction. Returns false on a write failure — the
            /// session is then dead and MUST NOT be committed (Dispose rolls the whole thing back). An
            /// empty batch is a no-op success.
            /// </summary>
            public bool WriteBatch(IReadOnlyList<Dictionary<string, object>> rows)
            {
                if (!_started || _finished) return false;
                if (rows == null || rows.Count == 0) return true;

                try
                {
                    var w = _mgr.BulkInsertCore(_tableName, rows, _replaceOnConflict);
                    _totalAttempted += w.Attempted;
                    _totalAffected += w.Affected;
                    _totalDuplicates += w.DuplicatesIgnored;
                    return true;
                }
                catch (Exception ex)
                {
                    _mgr._log.LogError(
                        $"WriteBatch failed for '{_tableName}'; the streamed write will roll back.", ex, SourceName);
                    return false;
                }
            }

            /// <summary>
            /// Finalizes: enforces the empty-snapshot guard, stamps the sync state INSIDE the same
            /// transaction (the "state never advances before data commits" invariant), and commits.
            /// On any failure the whole transaction rolls back. Returns the aggregate outcome.
            /// </summary>
            /// <summary>
            /// Stamps ONE source's sync state inside the open transaction. Call once per source before
            /// Commit — a multi-source entity rebuild (defect #9-full) stamps every participating source's
            /// state in the SAME transaction as the truncate + all their rows, so the whole rebuild is
            /// all-or-nothing. No-op if the session never started or is already finished.
            /// </summary>
            public void StampState(SyncStateRecord state)
            {
                if (!_started || _finished || state == null) return;
                _mgr.SetSyncStateInternal(state);
            }

            /// <summary>Single-source convenience: stamp one state, then commit.</summary>
            public WriteOutcome Commit(SyncStateRecord state, bool allowEmptySnapshot)
            {
                StampState(state);
                return Commit(allowEmptySnapshot);
            }

            /// <summary>
            /// Finalizes the transaction after any number of WriteBatch + StampState calls: enforces the
            /// empty-snapshot guard on the TOTAL rows written, then commits. On any failure the whole
            /// transaction (truncate + every batch + every stamped state) rolls back.
            /// </summary>
            public WriteOutcome Commit(bool allowEmptySnapshot)
            {
                if (!_started || _finished)
                    return WriteOutcome.Failed(WriteFailureCode.WriteFailed);

                try
                {
                    if (_truncateRequested && _totalAttempted == 0 && !allowEmptySnapshot && _originalRowCount > 0)
                    {
                        _mgr.RollbackInternal();
                        _finished = true;
                        _mgr._log.LogWarning(
                            $"Streamed write refused: an empty snapshot would wipe existing rows in '{_tableName}'.",
                            SourceName);
                        return WriteOutcome.Failed(WriteFailureCode.EmptySnapshotRejected);
                    }

                    _mgr.CommitInternal();
                    _finished = true;

                    _mgr._log.LogInfo(
                        $"Streamed write → '{_tableName}': committed {_totalAffected}/{_totalAttempted} rows " +
                        $"(truncate={_truncateRequested}).", SourceName);
                    return WriteOutcome.Success(_totalAttempted, _totalAffected, _totalDuplicates);
                }
                catch (Exception ex)
                {
                    _mgr._log.LogError(
                        $"Streamed write commit failed for '{_tableName}'; rolled back, sync state NOT advanced.",
                        ex, SourceName);
                    try { _mgr.RollbackInternal(); } catch { /* best effort */ }
                    _finished = true;
                    return WriteOutcome.Failed(WriteFailureCode.WriteFailed);
                }
            }

            public void Dispose()
            {
                try
                {
                    // Abandoned without a Commit (a batch failed, or the caller threw) → roll back so a
                    // half-streamed table is never left behind.
                    if (_started && !_finished)
                    {
                        try { _mgr.RollbackInternal(); } catch { /* best effort */ }
                        _finished = true;
                    }
                }
                finally
                {
                    if (_lockHeld)
                    {
                        Monitor.Exit(_mgr._writeLock);
                        _lockHeld = false;
                    }
                }
            }
        }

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
        {
            try
            {
                if (string.IsNullOrWhiteSpace(tableName)) return;
                var cols = GetTableColumnNames(tableName);
                if (cols.Count == 0) return;                    // table absent — a fresh CREATE handles it
                if (cols.Contains(ProvenanceColumn)) return;    // already migrated
                string safe = tableName.Replace("]", string.Empty);
                ExecuteNonQuery($"ALTER TABLE [{safe}] ADD COLUMN [{ProvenanceColumn}] TEXT;");
                _log.LogInfo($"[PROVENANCE] Added '{ProvenanceColumn}' column to '{tableName}'.", SourceName);
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[PROVENANCE] Column migration skipped for '{tableName}': {ex.Message}", SourceName);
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

                string safe = tableName.Replace("]", string.Empty);
                int deleted = ExecuteNonQuery(
                    $"DELETE FROM [{safe}] WHERE [{ProvenanceColumn}] = @src;",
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
            using (var cmd = BuildCommand($"SELECT COUNT(*) FROM [{tableName}];"))
            {
                object result = cmd.ExecuteScalar();
                return result == null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
            }
        }

        /// <summary>
        /// Deletes all rows from a table without dropping it.
        /// </summary>
        public bool TruncateTable(string tableName)
        {
            return WriteOp(() =>
            {
                int result = ExecuteNonQueryInternal($"DELETE FROM [{tableName}];");
                _log.LogInfo($"Truncated '{tableName}'.", SourceName);
                return result >= 0;
            }, false, $"TruncateTable('{tableName}')");
        }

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
                    ? state.SyncedAt.Value.ToString(DateFormat)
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
                    ? DateTime.TryParse(r["SYNCED_AT"]?.ToString(), out var d) ? d : (DateTime?)null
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

            // 5-A: tear down both connections under their respective locks.
            lock (_writeLock)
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

            lock (_readLock)
            {
                if (_readConnection != null)
                {
                    if (_readConnection.State == ConnectionState.Open)
                        _readConnection.Close();
                    _readConnection.Dispose();
                    _readConnection = null;
                }
            }
        }
    }
}