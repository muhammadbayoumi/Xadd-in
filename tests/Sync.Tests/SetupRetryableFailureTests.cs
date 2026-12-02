using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Which data-lane failures hold the first-run setup and which do not (issue #30, the owner's ruling
    /// 3A): a failure a retry can fix (the network) holds setup behind "Retry setup"; a defect on the
    /// server that no retry can fix (a 404, a source with no link in a live sheet) is logged and does not
    /// lock every new install out.
    /// </summary>
    public class SetupRetryableFailureTests
    {
        [Fact]
        public void A_download_cut_by_the_network_is_worth_a_retry()
            => Assert.True(SourceRetryPolicy.IsRetryable(failed: true, permanentFailure: false, deferredNoUrl: false, metadataLive: true));

        [Fact]
        public void A_source_missing_on_the_server_is_not()
            => Assert.False(SourceRetryPolicy.IsRetryable(failed: true, permanentFailure: true, deferredNoUrl: false, metadataLive: true));

        [Fact]
        public void No_link_from_a_cached_registry_heals_on_the_next_live_fetch_so_it_is_worth_a_retry()
        {
            // URLs are never stored in SQLite, so a cache-built registry defers every source. That is the
            // late-licence defect this change also fixes: a retry with live metadata brings the links back.
            Assert.True(SourceRetryPolicy.IsRetryable(failed: false, permanentFailure: false, deferredNoUrl: true, metadataLive: false));
        }

        [Fact]
        public void No_link_in_a_live_sheet_is_a_publishing_defect()
            => Assert.False(SourceRetryPolicy.IsRetryable(failed: false, permanentFailure: false, deferredNoUrl: true, metadataLive: true));

        [Fact]
        public void A_source_that_arrived_or_was_skipped_on_purpose_is_not_a_failure()
            => Assert.False(SourceRetryPolicy.IsRetryable(failed: false, permanentFailure: false, deferredNoUrl: false, metadataLive: true));

        private static EntitySyncResult Ent(bool success = true, bool skipped = false, int retryable = 0, int total = 1)
            => new EntitySyncResult
            {
                EntityKey = "T", Success = success, Skipped = skipped,
                SourcesRetryable = retryable, SourcesTotal = total, SourcesFailed = success ? 0 : 1
            };

        [Fact]
        public void The_report_adds_up_retryable_sources_across_entities()
        {
            var rep = new SyncReport();
            rep.Add(Ent(retryable: 0));
            rep.Add(Ent(success: false, retryable: 2, total: 3));
            rep.Add(Ent(success: false, retryable: 1, total: 1));

            Assert.Equal(3, rep.RetryableFailures);
        }

        [Fact]
        public void An_entity_that_threw_before_reaching_its_sources_is_worth_a_retry()
        {
            // No source results at all means nothing classified the failure; holding is the safe answer.
            var rep = new SyncReport();
            rep.Add(new EntitySyncResult { EntityKey = "T", Success = false, SourcesTotal = 0 });

            Assert.Equal(1, rep.RetryableFailures);
        }

        [Fact]
        public void An_entity_skipped_for_its_own_configuration_does_not_hold_setup()
        {
            // Validation rejected the entity's rows: a sheet defect, which a retry repeats exactly.
            var rep = new SyncReport();
            rep.Add(new EntitySyncResult { EntityKey = "T", Success = false, Skipped = true, SourcesTotal = 0 });

            Assert.Equal(0, rep.RetryableFailures);
        }

        [Fact]
        public void A_permanent_failure_still_counts_as_failed_for_the_data_button()
        {
            // 3A changes what holds SETUP, not what the Data button reports: a missing source still reads
            // as a failed source there, so the defect stays visible to the owner.
            var rep = new SyncReport();
            rep.Add(Ent(success: false, retryable: 0));

            Assert.Equal(1, rep.SourcesFailed);
            Assert.Equal(0, rep.RetryableFailures);
        }

        // ── The count itself, out of SyncManager and into a tested type (merge gate on #78, F12) ──

        [Fact]
        public void The_count_is_the_retryable_sources_and_nothing_else()
        {
            var sources = new[]
            {
                new SourceRetryFacts(failed: true, permanentFailure: false, deferredNoUrl: false),   // network
                new SourceRetryFacts(failed: true, permanentFailure: true, deferredNoUrl: false),    // 404
                new SourceRetryFacts(failed: false, permanentFailure: false, deferredNoUrl: true),   // no link
                new SourceRetryFacts(failed: false, permanentFailure: false, deferredNoUrl: false),  // arrived
            };
            // From a cache-built registry the missing link heals on the next live fetch, so it counts.
            Assert.Equal(2, SourceRetryPolicy.CountRetryable(sources, metadataLive: false));
            // From a live registry it is a publishing defect, so it does not.
            Assert.Equal(1, SourceRetryPolicy.CountRetryable(sources, metadataLive: true));
        }

        [Fact]
        public void No_sources_is_nothing_to_retry()
        {
            Assert.Equal(0, SourceRetryPolicy.CountRetryable(new SourceRetryFacts[0], metadataLive: true));
            Assert.Equal(0, SourceRetryPolicy.CountRetryable(null, metadataLive: true));
        }

        // ── The count reaches the snapshot the coordinator reads (F11) ──

        [Fact]
        public void The_retryable_count_reaches_the_snapshot()
        {
            // ToSnapshot is the only producer of DataSyncReport.RetryableFailures, and it passes the count as
            // a trailing OPTIONAL argument - so leaving it out compiles and silently reports 0, and an ingest
            // the network cut short would then release a new user's ribbon with no data and no Retry.
            var rep = new SyncReport();
            rep.Add(new EntitySyncResult { EntityKey = "A", Success = false, SourcesTotal = 2, SourcesFailed = 2, SourcesRetryable = 2 });
            Assert.Equal(2, rep.RetryableFailures);

            Assert.Equal(2, rep.ToSnapshot().RetryableFailures);
        }

        [Fact]
        public void The_snapshot_carries_the_withheld_flag_and_the_failure_counts_too()
        {
            var rep = new SyncReport();
            rep.Add(new EntitySyncResult { EntityKey = "A", Success = false, SourcesTotal = 3, SourcesFailed = 1, SourcesSynced = 2, SourcesRetryable = 1 });
            var snap = rep.ToSnapshot();
            Assert.Equal(rep.SourcesFailed, snap.SourcesFailed);
            Assert.Equal(rep.SourcesSynced, snap.SourcesSynced);
            Assert.Equal(rep.RetryableFailures, snap.RetryableFailures);
            Assert.Equal(rep.SyncWithheld, snap.SyncWithheld);
        }
    }
}
