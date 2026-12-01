// SyncReportSnapshot.cs — the ONE boundary mapper from the Infrastructure SyncReport to the Core-owned
// DataSyncReport surfaced in AddinSnapshot. Kept in a dedicated file (not SyncResults.cs) so the pure,
// unit-tested SyncReport type stays free of any Core-DTO dependency and the Sync.Tests source-link set
// is unaffected.

using System.Collections.Generic;
using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.Services
{
    internal static class SyncReportSnapshot
    {
        /// <summary>
        /// Projects a finished <see cref="SyncReport"/> onto the immutable Core <see cref="DataSyncReport"/>
        /// the UI consumes. The per-entity StatusTag is resolved here (the same OK/TEASER/SKIP/FAIL order the
        /// tooltip used), so the UI never touches the Infrastructure EntitySyncResult type.
        /// </summary>
        public static DataSyncReport ToSnapshot(this SyncReport report)
        {
            if (report == null) return null;

            var entries = new List<DataSyncEntityLine>(report.Results.Count);
            foreach (var r in report.Results)
            {
                string tag =
                    r.Success && !r.Skipped && !r.IsTeaser ? "OK" :
                    r.IsTeaser ? "TEASER" :
                    r.Skipped ? "SKIP" : "FAIL";
                entries.Add(new DataSyncEntityLine(r.EntityKey, tag, r.RowsIngested));
            }

            return new DataSyncReport(
                report.FinishedAt, report.Duration, report.IsAborted,
                report.TotalEntities, report.Passed, report.Failed, report.Skipped, report.Teasers,
                report.TotalSources, report.SourcesSynced, report.SourcesUnchanged, report.SourcesNotDue,
                report.SourcesDeferred, report.SourcesBlocked, report.SourcesFailed,
                report.OrphansRemoved, report.LicensePurged, report.RegionPurged,
                entries,
                report.IsUserAction,
                report.SyncWithheld,
                report.RetryableFailures);
        }
    }
}
