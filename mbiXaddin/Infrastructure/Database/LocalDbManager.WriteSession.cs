/* ========================================================================================================
 * FILE: LocalDbManager.WriteSession.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * Partial of LocalDbManager (god-class decomposition #10): the ATOMIC WRITE PATH — the most safety-critical
 * part of the DB layer (defects #6/#7/#13). Split out of the main file so the write path is isolated and
 * readable. This is the SAME class — every field (_writeLock/_connection/_log/…) and helper it uses lives in
 * the main file; a partial split keeps behaviour identical by construction, and SyncDb.Tests exercises this
 * exact code under the production System.Data.SQLite provider.
 *
 * Holds: BulkInsert + BulkInsertCore (shared prepared-statement insert), ApplySourceWrite (single-batch
 * atomic write), BeginSourceWrite, and the SourceWriteSession streaming write session (one transaction
 * across all batches: optional truncate + row batches + sync-state stamp, all-or-nothing, empty-snapshot
 * guard enforced at commit).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.Linq;
using System.Threading;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Database
{
    public partial class LocalDbManager
    {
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
            // Neither count names a key: the ingestion pass names each repeated key (PrimaryKeyRepeatTracker, #951).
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
            /// <summary>
            /// How long a write waits for the lock before refusing. Generous, because a legitimate large
            /// ingest holds it for the whole transaction and must not be cut off — this is a backstop
            /// against a lock nobody will ever release, not a fairness policy.
            /// </summary>
            private const int WriteLockTimeoutMs = 120_000;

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

            /// <summary>True when this session writes "INSERT OR REPLACE"; false for "OR IGNORE".</summary>
            public bool ReplaceOnConflict => _replaceOnConflict;

            /// <summary>True when this session empties the table before its first batch.</summary>
            public bool TruncatesFirst => _truncateRequested;

            internal SourceWriteSession(LocalDbManager mgr, string tableName, bool truncateFirst, bool replaceOnConflict)
            {
                _mgr = mgr;
                _tableName = tableName;
                _truncateRequested = truncateFirst;
                _replaceOnConflict = replaceOnConflict;

                // Monitor.Enter(obj, ref flag) is ATOMIC — the runtime sets the flag only if the lock was
                // actually taken. The two-statement form it replaces could be interrupted between the
                // enter and the assignment, leaving the monitor owned while Dispose believed it was not.
                // TryEnter's timeout is the second half: a lock stranded by some path not foreseen here
                // must surface as a refused write, not as an Excel that never closes.
                Monitor.TryEnter(mgr._writeLock, WriteLockTimeoutMs, ref _lockHeld);

                if (!_lockHeld)
                {
                    // No lock, so no transaction and nothing to unwind — _started stays false and the
                    // caller gets TransactionConflict. Logged without the logger being able to strand
                    // anything, because there is nothing held to strand.
                    SafeLogError(mgr,
                        $"BeginSourceWrite('{tableName}') timed out after {WriteLockTimeoutMs} ms waiting " +
                        "for the write lock. Another write is still running, or a previous one did not " +
                        "release it.");
                    return;
                }

                // EVERYTHING below runs inside try/catch. The refusal branch used to sit outside one and
                // called the logger directly: a logger that throws — full disk, locked log file, faulted
                // sink — escaped the CONSTRUCTOR. Callers use `using (var s = BeginSourceWrite(...))`, so
                // a throwing constructor leaves the variable unassigned, Dispose never runs, and the
                // monitor stays owned by a thread that then exits. Every later write blocks forever, and
                // LocalDbManager.Dispose() takes the same lock on the UI thread at Excel exit — which is
                // how a ghost EXCEL.EXE is born.
                try
                {
                    if (mgr._activeTransaction != null)
                    {
                        SafeLogError(mgr,
                            $"BeginSourceWrite('{tableName}') refused: a transaction is already active.");
                        return;   // _started stays false; Dispose releases the lock
                    }

                    mgr._activeTransaction = mgr.Connection.BeginTransaction();

                    // Empty-snapshot guard can only fire at Commit (the total row count is unknown until
                    // every batch has streamed), so capture the pre-truncate count here. Because the
                    // truncate is INSIDE the transaction, a Commit-time refusal rolls it back and the
                    // original rows survive — identical outcome to the old refuse-before-truncate.
                    if (truncateFirst)
                    {
                        _originalRowCount = mgr.CountRowsInternal(tableName);
                        mgr.ExecuteNonQueryInternal($"DELETE FROM {SqlIdentifier.BracketQuote(tableName)};");
                    }
                    _started = true;
                }
                catch (Exception ex)
                {
                    SafeLogError(mgr, $"BeginSourceWrite failed for '{tableName}'.", ex);
                    try { mgr.RollbackInternal(); } catch { /* best effort */ }
                    _started = false;
                }
            }

            /// <summary>
            /// Logs without ever letting the logger throw out of the constructor. A failure to WRITE a
            /// message must not cost the lock — the two are unrelated, and one of them can strand Excel.
            /// Debug.WriteLine is the last resort because it needs nothing that can be full or locked.
            /// </summary>
            private static void SafeLogError(LocalDbManager mgr, string message, Exception ex = null)
            {
                try { mgr._log?.LogError(message, ex, SourceName); }
                catch (Exception logEx)
                {
                    try { System.Diagnostics.Debug.WriteLine($"[{SourceName}] {message} ({logEx.Message})"); }
                    catch { /* nothing left to try */ }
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
    }
}
