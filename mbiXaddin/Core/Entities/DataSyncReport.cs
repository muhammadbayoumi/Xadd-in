// DataSyncReport.cs — Core-owned, immutable snapshot of a completed data-sync run's outcome.
// Replaces the former Infrastructure.Services.SyncReport reference inside the observable AddinSnapshot
// (DataSyncState.LastReport), so Core — and the net8 unit-test seam that links it — no longer depends
// on Infrastructure. Infrastructure builds one of these at the boundary via SyncReport.ToSnapshot().

using System;
using System.Collections.Generic;

namespace mbiXaddin.Core
{
    /// <summary>
    /// One per-entity detail line surfaced in the data-button tooltip (top-N of a run).
    /// StatusTag is pre-resolved at the mapping boundary ("OK" | "TEASER" | "SKIP" | "FAIL")
    /// so the UI never reaches back into per-entity Infrastructure result types.
    /// </summary>
    public sealed class DataSyncEntityLine
    {
        public string EntityKey { get; }
        public string StatusTag { get; }
        public int RowsIngested { get; }

        public DataSyncEntityLine(string entityKey, string statusTag, int rowsIngested)
        {
            EntityKey = entityKey;
            StatusTag = statusTag;
            RowsIngested = rowsIngested;
        }
    }

    /// <summary>
    /// Immutable, Core-owned summary of a finished data-sync run — exactly the values the UI needs to
    /// render the data-button summary + tooltip. Produced by Infrastructure (SyncReport.ToSnapshot())
    /// and surfaced through AddinSnapshot.DataSync.LastReport, so no snapshot subscriber depends on
    /// Infrastructure sync internals.
    /// </summary>
    public sealed class DataSyncReport
    {
        public DateTime? FinishedAt { get; }
        public TimeSpan Duration { get; }
        public bool IsAborted { get; }

        public int TotalEntities { get; }
        public int Passed { get; }
        public int Failed { get; }
        public int Skipped { get; }
        public int Teasers { get; }

        public int TotalSources { get; }
        public int SourcesSynced { get; }
        public int SourcesUnchanged { get; }
        public int SourcesNotDue { get; }
        public int SourcesDeferred { get; }
        public int SourcesBlocked { get; }
        public int SourcesFailed { get; }

        public int OrphansRemoved { get; }
        public int LicensePurged { get; }
        public int RegionPurged { get; }

        public IReadOnlyList<DataSyncEntityLine> Entries { get; }

        /// <summary>
        /// True when the user started this run themselves — the Data button or "Update Table" — rather
        /// than it being the boot sync or a scheduled one.
        ///
        /// Some messages are only worth showing for a run the user did not ask for. Someone who just
        /// clicked "Update Data" already knows the data is changing; telling them so is noise, and noise
        /// is what teaches people to ignore the notification that mattered.
        /// </summary>
        public bool IsUserAction { get; }

        /// <summary>
        /// True when this run deliberately ingested NOTHING because the licence tier was unknown — no
        /// verified verdict this session and no valid signed offline proof. The cached data is untouched
        /// and fully usable; only new ingestion was withheld.
        ///
        /// Carried on the report rather than read from the licence lane's status, because the flag has to
        /// come from the code that MADE the decision. LicenseCheck.Status is written by several UI
        /// commands, so a render landing mid-click could flip the button into this state during a
        /// perfectly healthy sync.
        /// </summary>
        public bool SyncWithheld { get; }

        /// <summary>
        /// Sources and entities a retry could fix (SyncReport.RetryableFailures). The first-run setup waits
        /// on this rather than on <see cref="SourcesFailed"/>: a source missing on the server still reads as
        /// failed on the Data button, but it does not hold a new user's ribbon (issue #30, ruling 3A).
        /// </summary>
        public int RetryableFailures { get; }

        /// <param name="isUserAction">
        /// Trailing and optional so the existing positional call sites keep compiling; there is only one
        /// real producer (SyncReport.ToSnapshot) and it passes this explicitly.
        /// </param>
        /// <param name="syncWithheld">Trailing and optional for the same reason.</param>
        /// <param name="retryableFailures">Trailing and optional for the same reason.</param>
        public DataSyncReport(
            DateTime? finishedAt, TimeSpan duration, bool isAborted,
            int totalEntities, int passed, int failed, int skipped, int teasers,
            int totalSources, int sourcesSynced, int sourcesUnchanged, int sourcesNotDue,
            int sourcesDeferred, int sourcesBlocked, int sourcesFailed,
            int orphansRemoved, int licensePurged, int regionPurged,
            IReadOnlyList<DataSyncEntityLine> entries,
            bool isUserAction = false,
            bool syncWithheld = false,
            int retryableFailures = 0)
        {
            FinishedAt = finishedAt;
            Duration = duration;
            IsAborted = isAborted;
            TotalEntities = totalEntities;
            Passed = passed;
            Failed = failed;
            Skipped = skipped;
            Teasers = teasers;
            TotalSources = totalSources;
            SourcesSynced = sourcesSynced;
            SourcesUnchanged = sourcesUnchanged;
            SourcesNotDue = sourcesNotDue;
            SourcesDeferred = sourcesDeferred;
            SourcesBlocked = sourcesBlocked;
            SourcesFailed = sourcesFailed;
            OrphansRemoved = orphansRemoved;
            LicensePurged = licensePurged;
            RegionPurged = regionPurged;
            Entries = entries ?? new List<DataSyncEntityLine>();
            IsUserAction = isUserAction;
            SyncWithheld = syncWithheld;
            RetryableFailures = retryableFailures;
        }
    }
}
