using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Verifies the SyncRequest factories (defect #10). The whole point of the typed request is that the
    /// pre-flight (network probe + license re-check) is decided ONCE by intent, so the full-sync and
    /// Update-Table entry points can no longer diverge. These pin that factory→flags mapping.
    /// </summary>
    public class SyncRequestTests
    {
        [Fact]
        public void Startup_IsBackgroundFullSync_LiveMetadata_NoPreflight()
        {
            var r = SyncRequest.Startup();

            Assert.Equal(SyncKind.FullSync, r.Kind);
            Assert.Null(r.EntityKey);
            Assert.False(r.IsUserAction);
            Assert.True(r.ForceMetaRefresh);   // defect #5: startup always fetches metadata live
            Assert.False(r.ProbeNetwork);      // background: caller reacts to connectivity events
            Assert.False(r.RecheckLicense);
        }

        [Fact]
        public void FullSync_UserAction_RunsPreflight()
        {
            var r = SyncRequest.FullSync(isUserAction: true);

            Assert.Equal(SyncKind.FullSync, r.Kind);
            Assert.True(r.IsUserAction);
            Assert.True(r.ForceMetaRefresh);
            Assert.True(r.ProbeNetwork);
            Assert.True(r.RecheckLicense);
        }

        [Fact]
        public void FullSync_Background_SkipsPreflight()
        {
            var r = SyncRequest.FullSync(isUserAction: false);

            Assert.False(r.ProbeNetwork);
            Assert.False(r.RecheckLicense);
        }

        [Fact]
        public void FullSync_IncludePreflightFalse_SuppressesPreflight_EvenForUser()
        {
            // DataCommand path: it runs its own UI-rich pre-flight, so the coordinator must not double it.
            var r = SyncRequest.FullSync(isUserAction: true, includePreflight: false);

            Assert.True(r.IsUserAction);
            Assert.False(r.ProbeNetwork);
            Assert.False(r.RecheckLicense);
        }

        [Fact]
        public void FullSync_HonorsForceMetaRefreshFlag()
        {
            Assert.False(SyncRequest.FullSync(isUserAction: false, forceMetaRefresh: false).ForceMetaRefresh);
            Assert.True(SyncRequest.FullSync(isUserAction: false, forceMetaRefresh: true).ForceMetaRefresh);
        }

        [Fact]
        public void Entity_UserAction_MatchesFullUserPreflight()
        {
            // Defect #10: Update Table gets the SAME pre-flight as a full user sync so it picks up a
            // tier change instead of ingesting at a stale tier.
            var r = SyncRequest.Entity("T_PRICES", isUserAction: true);

            Assert.Equal(SyncKind.Entity, r.Kind);
            Assert.Equal("T_PRICES", r.EntityKey);
            Assert.True(r.IsUserAction);
            Assert.True(r.ForceMetaRefresh);   // defect #2: see the newest published version
            Assert.True(r.ProbeNetwork);
            Assert.True(r.RecheckLicense);
        }

        [Fact]
        public void Entity_DefaultsToUserAction()
        {
            var r = SyncRequest.Entity("T_PRICES");
            Assert.True(r.IsUserAction);
            Assert.True(r.ProbeNetwork);
            Assert.True(r.RecheckLicense);
        }

        [Fact]
        public void Entity_Background_SkipsPreflight()
        {
            var r = SyncRequest.Entity("T_PRICES", isUserAction: false);
            Assert.False(r.ProbeNetwork);
            Assert.False(r.RecheckLicense);
            Assert.True(r.ForceMetaRefresh);
        }
    }
}
