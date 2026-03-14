/* ========================================================================================================
 * FILE: LocalDbManager.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * The single gateway to the local SQLite database.
 * All read/write operations go through this class — no direct SQLite calls anywhere else.
 *
 * RESPONSIBILITIES:
 *   1. Open / close the connection (lazy, single connection per session)
 *   2. Execute DDL  → CreateTable, DropTable, TableExists
 *   3. Execute DML  → ExecuteNonQuery, ExecuteScalar, ExecuteReader
 *   4. Transactions → BeginTransaction, Commit, Rollback
 *   5. Bulk insert  → BulkInsert (fastest path for DataIngestionService)
 *   6. Health check → Ping, GetTableNames
 *
 * DESIGN DECISIONS:
 *   - Single SQLite connection, reused across the session (SQLite is not multi-writer anyway)
 *   - WAL mode enabled on open (better read concurrency, faster writes)
 *   - All public methods are safe — wrap in try/catch, log via LoggerService
 *   - No ORM — raw SQL only (SqlBuilderService generates all SQL strings)
 *   - DatabaseFullPath comes from mbiXaddin.Core.Paths
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Database
{
    /// <summary>
    /// The single gateway to the local SQLite database.
    /// Registered as a singleton in AddinServices.
    /// </summary>
    public class LocalDbManager : IDisposable
    {
        // ============================================================
        // SECTION 1: FIELDS
        // ============================================================

        private readonly ILoggerService _log;
        private readonly string _dbPath;

        private SQLiteConnection _connection;
        private SQLiteTransaction _activeTransaction;

        private bool _disposed = false;

        // SQLite pragmas applied on every new connection
        private const string PragmaWal = "PRAGMA journal_mode=WAL;";
        private const string PragmaForeignKeys = "PRAGMA foreign_keys=ON;";
        private const string PragmaCacheSize = "PRAGMA cache_size=-8000;";  // ~8 MB cache
        private const string PragmaSynchronous = "PRAGMA synchronous=NORMAL;";

        // ============================================================
        // SECTION 2: CONSTRUCTOR
        // ============================================================

        /// <summary>
        /// Creates a new LocalDbManager.
        /// Connection is NOT opened here — it opens lazily on first use.
        /// </summary>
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
        /// Applies WAL and performance pragmas on first open.
        /// </summary>
        public SQLiteConnection Connection
        {
            get
            {
                EnsureNotDisposed();

                if (_connection == null || _connection.State == ConnectionState.Closed ||
                    _connection.State == ConnectionState.Broken)
                {
                    OpenConnection();
                }

                return _connection;
            }
        }

        /// <summary>Is the connection currently open?</summary>
        public bool IsConnected =>
            _connection != null && _connection.State == ConnectionState.Open;

        /// <summary>
        /// Opens the connection and applies pragmas.
        /// Called automatically by the Connection property.
        /// </summary>
        public bool OpenConnection()
        {
            try
            {
                EnsureNotDisposed();

                if (_connection == null)
                {
                    var builder = new SQLiteConnectionStringBuilder
                    {
                        DataSource = _dbPath,
                        Version = 3,
                        FailIfMissing = false,    // create DB file if not exists
                        Pooling = false
                    };

                    _connection = new SQLiteConnection(builder.ToString());
                }

                if (_connection.State != ConnectionState.Open)
                {
                    _connection.Open();
                    ApplyPragmas();
                    _log.LogInfo($"[LocalDbManager] Connected → {_dbPath}");
                }

                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] Failed to open connection.", ex);
                return false;
            }
        }

        /// <summary>Closes the connection gracefully.</summary>
        public void CloseConnection()
        {
            try
            {
                _activeTransaction?.Rollback();
                _activeTransaction = null;

                if (_connection != null && _connection.State == ConnectionState.Open)
                {
                    _connection.Close();
                    _log.LogInfo("[LocalDbManager] Connection closed.");
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] Error closing connection.", ex);
            }
        }

        private void ApplyPragmas()
        {
            using (var cmd = _connection.CreateCommand())
            {
                cmd.CommandText = PragmaWal + PragmaForeignKeys +
                                  PragmaCacheSize + PragmaSynchronous;
                cmd.ExecuteNonQuery();
            }
        }

        // ============================================================
        // SECTION 4: DDL OPERATIONS
        // ============================================================

        /// <summary>
        /// Checks if a table exists in the database.
        /// </summary>
        public bool TableExists(string tableName)
        {
            try
            {
                const string sql =
                    "SELECT COUNT(1) FROM sqlite_master " +
                    "WHERE type='table' AND name=@name;";

                var result = ExecuteScalar(sql,
                    new SQLiteParameter("@name", tableName));

                return Convert.ToInt32(result) > 0;
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] TableExists failed for '{tableName}'.", ex);
                return false;
            }
        }

        /// <summary>
        /// Executes a CREATE TABLE statement.
        /// Use SqlBuilderService to generate the SQL string.
        /// </summary>
        public bool CreateTable(string createTableSql)
        {
            try
            {
                ExecuteNonQuery(createTableSql);
                _log.LogInfo($"[LocalDbManager] Table created.");
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] CreateTable failed.", ex);
                return false;
            }
        }

        /// <summary>
        /// Drops a table if it exists.
        /// </summary>
        public bool DropTable(string tableName)
        {
            try
            {
                ExecuteNonQuery($"DROP TABLE IF EXISTS [{tableName}];");
                _log.LogInfo($"[LocalDbManager] Table '{tableName}' dropped.");
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] DropTable failed for '{tableName}'.", ex);
                return false;
            }
        }

        /// <summary>
        /// Returns names of all user tables (excludes sqlite_* system tables).
        /// </summary>
        public List<string> GetTableNames()
        {
            var tables = new List<string>();
            try
            {
                const string sql =
                    "SELECT name FROM sqlite_master " +
                    "WHERE type='table' AND name NOT LIKE 'sqlite_%' " +
                    "ORDER BY name;";

                using (var reader = ExecuteReader(sql))
                {
                    while (reader != null && reader.Read())
                        tables.Add(reader.GetString(0));
                }
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] GetTableNames failed.", ex);
            }
            return tables;
        }

        // ============================================================
        // SECTION 5: DML OPERATIONS
        // ============================================================

        /// <summary>
        /// Executes a non-query SQL statement (INSERT, UPDATE, DELETE, CREATE, DROP).
        /// Returns the number of rows affected, or -1 on error.
        /// </summary>
        public int ExecuteNonQuery(string sql, params SQLiteParameter[] parameters)
        {
            try
            {
                using (var cmd = BuildCommand(sql, parameters))
                    return cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] ExecuteNonQuery failed.\nSQL: {sql}", ex);
                return -1;
            }
        }

        /// <summary>
        /// Executes a scalar query and returns the first column of the first row.
        /// Returns null on error.
        /// </summary>
        public object ExecuteScalar(string sql, params SQLiteParameter[] parameters)
        {
            try
            {
                using (var cmd = BuildCommand(sql, parameters))
                    return cmd.ExecuteScalar();
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] ExecuteScalar failed.\nSQL: {sql}", ex);
                return null;
            }
        }

        /// <summary>
        /// Executes a SELECT query and returns a DataReader.
        /// CALLER IS RESPONSIBLE for disposing the reader.
        /// </summary>
        public SQLiteDataReader ExecuteReader(string sql, params SQLiteParameter[] parameters)
        {
            try
            {
                var cmd = BuildCommand(sql, parameters);
                return cmd.ExecuteReader(CommandBehavior.Default);
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] ExecuteReader failed.\nSQL: {sql}", ex);
                return null;
            }
        }

        /// <summary>
        /// Executes a SELECT query and returns a filled DataTable.
        /// Safer than ExecuteReader — no open reader to manage.
        /// </summary>
        public DataTable ExecuteDataTable(string sql, params SQLiteParameter[] parameters)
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
                _log.LogError($"[LocalDbManager] ExecuteDataTable failed.\nSQL: {sql}", ex);
            }
            return table;
        }

        // ============================================================
        // SECTION 6: TRANSACTION MANAGEMENT
        // ============================================================

        /// <summary>
        /// Begins a new transaction.
        /// All subsequent DML calls participate in this transaction
        /// until Commit() or Rollback() is called.
        /// </summary>
        public bool BeginTransaction()
        {
            try
            {
                if (_activeTransaction != null)
                {
                    _log.LogWarning("[LocalDbManager] BeginTransaction called while a transaction is already active.");
                    return false;
                }

                _activeTransaction = Connection.BeginTransaction();
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] BeginTransaction failed.", ex);
                return false;
            }
        }

        /// <summary>Commits the active transaction.</summary>
        public bool Commit()
        {
            try
            {
                if (_activeTransaction == null)
                {
                    _log.LogWarning("[LocalDbManager] Commit called but no active transaction.");
                    return false;
                }

                _activeTransaction.Commit();
                _activeTransaction.Dispose();
                _activeTransaction = null;
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] Commit failed. Attempting rollback.", ex);
                Rollback();
                return false;
            }
        }

        /// <summary>Rolls back the active transaction.</summary>
        public bool Rollback()
        {
            try
            {
                if (_activeTransaction == null) return false;

                _activeTransaction.Rollback();
                _activeTransaction.Dispose();
                _activeTransaction = null;
                _log.LogWarning("[LocalDbManager] Transaction rolled back.");
                return true;
            }
            catch (Exception ex)
            {
                _log.LogError("[LocalDbManager] Rollback failed.", ex);
                _activeTransaction = null;
                return false;
            }
        }

        // ============================================================
        // SECTION 7: BULK INSERT
        // ============================================================

        /// <summary>
        /// Inserts a list of rows into a table using a single transaction.
        /// Fastest path for DataIngestionService when syncing large datasets.
        /// </summary>
        /// <param name="tableName">Target SQLite table name.</param>
        /// <param name="rows">
        ///   Each row is a dictionary: key=column name, value=cell value.
        /// </param>
        /// <param name="replaceOnConflict">
        ///   true  = INSERT OR REPLACE (for ReplaceAll strategy)
        ///   false = INSERT OR IGNORE  (for Append strategy)
        /// </param>
        /// <returns>Number of rows successfully inserted.</returns>
        public int BulkInsert(
            string tableName,
            IEnumerable<Dictionary<string, object>> rows,
            bool replaceOnConflict = false)
        {
            if (rows == null) return 0;

            int count = 0;
            bool ownTransaction = _activeTransaction == null;

            try
            {
                if (ownTransaction) BeginTransaction();

                string conflictClause = replaceOnConflict ? "OR REPLACE" : "OR IGNORE";

                foreach (var row in rows)
                {
                    if (row == null || row.Count == 0) continue;

                    var colNames = new List<string>(row.Keys);
                    var paramNames = new List<string>();
                    var parameters = new List<SQLiteParameter>();

                    for (int i = 0; i < colNames.Count; i++)
                    {
                        string pName = $"@p{i}";
                        paramNames.Add(pName);
                        parameters.Add(new SQLiteParameter(pName,
                            row[colNames[i]] ?? DBNull.Value));
                    }

                    string sql =
                        $"INSERT {conflictClause} INTO [{tableName}] " +
                        $"([{string.Join("],[", colNames)}]) " +
                        $"VALUES ({string.Join(",", paramNames)});";

                    int result = ExecuteNonQuery(sql, parameters.ToArray());
                    if (result > 0) count++;
                }

                if (ownTransaction) Commit();

                _log.LogInfo($"[LocalDbManager] BulkInsert → '{tableName}': {count} rows.");
                return count;
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] BulkInsert failed for '{tableName}'.", ex);
                if (ownTransaction) Rollback();
                return count;
            }
        }

        /// <summary>
        /// Deletes all rows from a table without dropping it.
        /// Used for ReplaceAll strategy before BulkInsert.
        /// </summary>
        public bool TruncateTable(string tableName)
        {
            try
            {
                int result = ExecuteNonQuery($"DELETE FROM [{tableName}];");
                _log.LogInfo($"[LocalDbManager] Truncated '{tableName}'.");
                return result >= 0;
            }
            catch (Exception ex)
            {
                _log.LogError($"[LocalDbManager] TruncateTable failed for '{tableName}'.", ex);
                return false;
            }
        }


        // ============================================================
        // SECTION 7B: VERSION TRACKING  (_Sys_Versions)
        // ============================================================

        /// <summary>
        /// Ensures the _Sys_Versions table exists.
        /// Called automatically by GetTableState / SetTableState.
        /// </summary>
        private void EnsureSysVersionsTable()
        {
            const string sql =
                "CREATE TABLE IF NOT EXISTS _Sys_Versions (" +
                "  Table_Key    TEXT PRIMARY KEY NOT NULL," +
                "  Version      TEXT NOT NULL DEFAULT '0.0'," +
                "  Last_Updated TEXT," +
                "  Is_Teaser    INTEGER NOT NULL DEFAULT 0" +
                ");";
            ExecuteNonQuery(sql);
        }

        /// <summary>
        /// Returns the stored version tag for a table key.
        /// Returns ("0.0", false) if the key has never been synced.
        /// </summary>
        public (string Version, bool IsTeaser) GetTableState(string tableKey)
        {
            try
            {
                EnsureSysVersionsTable();

                var dt = ExecuteDataTable(
                    "SELECT Version, Is_Teaser FROM _Sys_Versions WHERE Table_Key=@k;",
                    new SQLiteParameter("@k", tableKey));

                if (dt == null || dt.Rows.Count == 0)
                    return ("0.0", false);

                string version = dt.Rows[0]["Version"]?.ToString() ?? "0.0";
                bool isTeaser = Convert.ToInt32(dt.Rows[0]["Is_Teaser"] ?? 0) == 1;
                return (version, isTeaser);
            }
            catch
            {
                return ("0.0", false);
            }
        }

        /// <summary>
        /// Saves or updates the version tag after a successful sync.
        /// </summary>
        public void SetTableState(string tableKey, string version, bool isTeaser = false)
        {
            try
            {
                EnsureSysVersionsTable();

                ExecuteNonQuery(
                    "INSERT OR REPLACE INTO _Sys_Versions " +
                    "(Table_Key, Version, Last_Updated, Is_Teaser) " +
                    "VALUES (@k, @v, @d, @t);",
                    new SQLiteParameter("@k", tableKey?.Trim()),
                    new SQLiteParameter("@v", version?.Trim() ?? "0.0"),
                    new SQLiteParameter("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                    new SQLiteParameter("@t", isTeaser ? 1 : 0));
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[LocalDbManager] SetTableState failed for '{tableKey}': {ex.Message}");
            }
        }

        // ============================================================
        // SECTION 8: HEALTH CHECK
        // ============================================================

        /// <summary>
        /// Quick connectivity check.
        /// Returns true if the connection is open and responsive.
        /// </summary>
        public bool Ping()
        {
            try
            {
                var result = ExecuteScalar("SELECT 1;");
                return result != null && Convert.ToInt32(result) == 1;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns basic database info for diagnostics.
        /// </summary>
        public string GetDiagnostics()
        {
            try
            {
                var tables = GetTableNames();
                return $"Path={_dbPath} | " +
                       $"Connected={IsConnected} | " +
                       $"Tables={tables.Count} | " +
                       $"WAL={GetPragmaValue("journal_mode")}";
            }
            catch (Exception ex)
            {
                return $"Diagnostics failed: {ex.Message}";
            }
        }

        private string GetPragmaValue(string pragma)
        {
            try
            {
                var result = ExecuteScalar($"PRAGMA {pragma};");
                return result?.ToString() ?? "unknown";
            }
            catch { return "unknown"; }
        }

        // ============================================================
        // SECTION 9: HELPERS
        // ============================================================

        private SQLiteCommand BuildCommand(string sql, SQLiteParameter[] parameters)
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

        private void EnsureNotDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(LocalDbManager));
        }

        // ============================================================
        // SECTION 10: DISPOSE
        // ============================================================

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            CloseConnection();

            _activeTransaction?.Dispose();
            _activeTransaction = null;

            _connection?.Dispose();
            _connection = null;
        }
    }
}

/*
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 * USER GUIDE — LocalDbManager
 * How every service uses this class and what to know before extending it.
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 *
 * REGISTRATION (in AddinServices.cs):
 * ────────────────────────────────────
 *   services.AddSingleton<LocalDbManager>();
 *   ← Single instance per session. One connection. Always reuse via DI.
 *
 * CONNECTION LIFECYCLE:
 * ──────────────────────
 *   Opens  → first call to Connection property (lazy)
 *   Stays open for the entire Excel session
 *   Closes → Dispose() called by Bootstrapper on Excel shutdown
 *
 *   WAL mode (Write-Ahead Logging) is enabled automatically:
 *   - Readers don't block writers
 *   - Writers don't block readers
 *   - Best for Excel add-in: one writer (sync), many readers (UI)
 *
 * TRANSACTION PATTERN:
 * ─────────────────────
 *   Always wrap bulk operations in a transaction:
 *
 *   db.BeginTransaction();
 *   try {
 *     foreach (var row in rows) db.ExecuteNonQuery(insertSql, params);
 *     db.Commit();
 *   } catch {
 *     db.Rollback();
 *   }
 *
 *   BulkInsert() manages its own transaction automatically
 *   if no external transaction is active.
 *
 * STORAGE STRATEGY MAPPING:
 * ──────────────────────────
 *   ReplaceAll  → TruncateTable() + BulkInsert(replaceOnConflict: false)
 *   MergeUpsert → BulkInsert(replaceOnConflict: true)   ← INSERT OR REPLACE
 *   Append      → BulkInsert(replaceOnConflict: false)   ← INSERT OR IGNORE
 *
 * PARAMETER SAFETY:
 * ──────────────────
 *   ALL values must be passed as SQLiteParameter — NEVER string interpolation.
 *   SQLiteParameter prevents SQL injection and handles type conversion correctly.
 *
 *   CORRECT:
 *     ExecuteNonQuery("INSERT INTO T (Col) VALUES (@v)",
 *         new SQLiteParameter("@v", value));
 *
 *   NEVER:
 *     ExecuteNonQuery($"INSERT INTO T (Col) VALUES ('{value}')");
 *
 * PRAGMAS APPLIED ON OPEN:
 * ─────────────────────────
 *   journal_mode = WAL       → concurrent reads during write
 *   foreign_keys = ON        → FK constraints enforced
 *   cache_size   = -8000     → ~8 MB in-memory page cache
 *   synchronous  = NORMAL    → balanced safety vs speed
 *
 * ════════════════════════════════════════════════════════════════════════════════════════════════════
 */