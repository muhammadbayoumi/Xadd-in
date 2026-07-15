using System;
using System.Globalization;
using System.Threading;
using mbiXaddin.Infrastructure.Database;
using Xunit;

namespace mbiXaddin.SyncDb.Tests
{
    /// <summary>
    /// Pins the machine-timestamp invariant for _SYS_SYNC_STATE.SYNCED_AT (assessment finding #2/#9):
    /// the persisted timestamp must round-trip to the same instant regardless of the Windows calendar
    /// or locale in effect at write vs. read time. The database file outlives a session, so a user who
    /// switches Windows locale — or whose default calendar is non-Gregorian (ar-SA defaults to the
    /// Umm-al-Qura calendar on .NET Framework) — must still read back the exact UTC instant, because
    /// SyncedAt drives every sync-due decision and the TIER-1 metadata TTL.
    /// </summary>
    public sealed class LocalDbManagerCultureTests
    {
        [Fact]
        public void SyncedAt_WrittenUnderHijriCalendar_ReadBackUnderInvariant_RoundTrips()
        {
            CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                using (var db = new TemporaryLocalDb())
                {
                    var syncedAt = new DateTime(2026, 7, 14, 12, 0, 0, DateTimeKind.Utc);

                    // Write while the thread uses a Hijri (Umm-al-Qura) calendar — the exact situation of
                    // an ar-SA Windows user. A culture-less ToString emits a Hijri-year string here.
                    var hijri = (CultureInfo)CultureInfo.GetCultureInfo("ar-SA").Clone();
                    hijri.DateTimeFormat.Calendar = new UmAlQuraCalendar();
                    Thread.CurrentThread.CurrentCulture = hijri;

                    db.Manager.SetSyncState(new SyncStateRecord
                    {
                        EntityKey = "ITEMS",
                        SourceKey = "SOURCE-1",
                        SourceActive = true,
                        SyncStatus = "SYNCED",
                        RowCount = 1,
                        SyncedAt = syncedAt,
                        SourceVersion = "1",
                        DecisionHash = "h1"
                    });

                    // Read back after the locale changed to an unrelated Gregorian culture (next session).
                    Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
                    SyncStateRecord stamped = db.Manager.GetSyncState("ITEMS", "SOURCE-1");

                    Assert.NotNull(stamped);
                    Assert.True(stamped.SyncedAt.HasValue,
                        "SYNCED_AT parsed to null: the persisted timestamp was written in a non-Gregorian calendar.");
                    // DateTime equality compares ticks only (Kind is ignored), so Utc vs. Unspecified is fine.
                    Assert.Equal(syncedAt, stamped.SyncedAt.Value);
                }
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = originalCulture;
            }
        }
    }
}
