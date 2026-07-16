/* ========================================================================================================
 * FILE: LocalDbTypes.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Database
 * --------------------------------------------------------------------------------------------------------
 * The value types of the local-DB write path, extracted from LocalDbManager.cs (god-class decomposition
 * #10) so the manager file holds behaviour only:
 *
 *   • SyncStateRecord  — one _SYS_SYNC_STATE row: the full decision snapshot at the time of last sync.
 *   • WriteFailureCode — why an atomic write did not commit (None == committed).
 *   • WriteOutcome     — the explicit result of an atomic write (committed? attempted/affected/ignored +
 *                        failure code), replacing the ambiguous int the old BulkInsert returned.
 * ======================================================================================================== */

using System;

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

        // ── What we synced ──
        public string SchemaHash { get; set; }
        public string SourceVersion { get; set; }
        public string SourceRegion { get; set; }
        public bool SourceActive { get; set; } = true;
        public string MinLicense { get; set; }

        // ── With what permission ──
        public string UserTier { get; set; }
        public string UserRegion { get; set; }

        // ── The result ──
        public string SyncStatus { get; set; } = "PENDING";
        public int RowCount { get; set; }
        public DateTime? SyncedAt { get; set; }

        // ── The aggregated fingerprint ──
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
}
