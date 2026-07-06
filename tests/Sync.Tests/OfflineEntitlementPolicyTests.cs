using System;
using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the offline-grace verdict (Signed Entitlement Kernel, D1/D2).
    /// The invariant under test: a session may READ at the last-signed tier ONLY while every
    /// authenticity + freshness condition holds; any single failure degrades to the Free default.
    /// The check ORDER also matters (authenticity before clock before status before grace) so the
    /// logged verdict names the true cause — several cases pin that ordering.
    /// </summary>
    public class OfflineEntitlementPolicyTests
    {
        // A fixed "now" so every case is deterministic (no DateTime.UtcNow in tests).
        private static readonly DateTime Now = new DateTime(2026, 07, 06, 12, 0, 0, DateTimeKind.Utc);

        private static OfflineEntitlementVerdict Evaluate(
            bool signatureValid = true,
            bool statusActive = true,
            bool hasExpiry = true,
            DateTime? expiryUtc = null,
            DateTime? signedAtUtc = null,
            DateTime? watermarkUtc = null,
            int graceDays = OfflineEntitlementPolicy.GraceDays)
        {
            return OfflineEntitlementPolicy.Evaluate(
                signatureValid,
                statusActive,
                hasExpiry,
                expiryUtc ?? Now.AddYears(1),
                signedAtUtc ?? Now.AddDays(-1),
                Now,
                watermarkUtc,
                graceDays);
        }

        // ── The happy path ──────────────────────────────────────────

        [Fact]
        public void ValidProof_InsideGrace_Grants()
            => Assert.Equal(OfflineEntitlementVerdict.Grant, Evaluate());

        [Fact]
        public void LifetimeLicense_NoExpiry_InsideGrace_Grants()
            => Assert.Equal(OfflineEntitlementVerdict.Grant,
                Evaluate(hasExpiry: false, expiryUtc: DateTime.MinValue));

        [Fact]
        public void WatermarkEqualToSignedAt_IsNotAReplay()
        {
            var signedAt = Now.AddDays(-2);
            Assert.Equal(OfflineEntitlementVerdict.Grant,
                Evaluate(signedAtUtc: signedAt, watermarkUtc: signedAt));
        }

        // ── Authenticity ────────────────────────────────────────────

        [Fact]
        public void InvalidSignature_RefusesBeforeAnythingElse()
        {
            // Every other condition is ALSO violated — signature must still name the cause.
            var verdict = Evaluate(
                signatureValid: false,
                statusActive: false,
                expiryUtc: Now.AddYears(-1),
                signedAtUtc: Now.AddYears(-1),
                watermarkUtc: Now);
            Assert.Equal(OfflineEntitlementVerdict.SignatureInvalid, verdict);
        }

        // ── Clock rollback / replay ─────────────────────────────────

        [Fact]
        public void ProofSignedInTheFuture_IsClockRollback()
            => Assert.Equal(OfflineEntitlementVerdict.ClockRollback,
                Evaluate(signedAtUtc: Now.AddMinutes(OfflineEntitlementPolicy.FutureSkewToleranceMinutes + 1)));

        [Fact]
        public void ProofSignedSlightlyAhead_WithinSkewTolerance_Grants()
            => Assert.Equal(OfflineEntitlementVerdict.Grant,
                Evaluate(signedAtUtc: Now.AddMinutes(OfflineEntitlementPolicy.FutureSkewToleranceMinutes - 1)));

        [Fact]
        public void ProofOlderThanWatermark_IsStaleReplay()
        {
            // A verified downgrade advanced the watermark; restoring the old premium proof
            // from a backup must be dead on arrival.
            Assert.Equal(OfflineEntitlementVerdict.StaleReplay,
                Evaluate(signedAtUtc: Now.AddDays(-3), watermarkUtc: Now.AddDays(-1)));
        }

        [Fact]
        public void NoWatermark_FirstEverBoot_IsNotAReject()
            => Assert.Equal(OfflineEntitlementVerdict.Grant, Evaluate(watermarkUtc: null));

        // ── Signed status / expiry ──────────────────────────────────

        [Fact]
        public void SuspendedOrExpiredStatus_NeverRevivesOffline()
            => Assert.Equal(OfflineEntitlementVerdict.LicenseInactive,
                Evaluate(statusActive: false));

        [Fact]
        public void ExpiryPassedWhileOffline_RefusesEvenInsideGrace()
            => Assert.Equal(OfflineEntitlementVerdict.LicenseExpired,
                Evaluate(expiryUtc: Now.AddDays(-1), signedAtUtc: Now.AddDays(-2)));

        [Fact]
        public void ExpiryToday_StillActive_DateOnlySemantics()
            // Mirrors UserProfile.IsActiveAt: comparison is by DATE, expiry day itself is licensed.
            => Assert.Equal(OfflineEntitlementVerdict.Grant, Evaluate(expiryUtc: Now));

        // ── Grace window boundaries ─────────────────────────────────

        [Fact]
        public void ExactlyAtGraceBoundary_Grants()
            => Assert.Equal(OfflineEntitlementVerdict.Grant,
                Evaluate(signedAtUtc: Now.AddDays(-OfflineEntitlementPolicy.GraceDays)));

        [Fact]
        public void OneSecondPastGrace_Refuses()
            => Assert.Equal(OfflineEntitlementVerdict.GraceExpired,
                Evaluate(signedAtUtc: Now.AddDays(-OfflineEntitlementPolicy.GraceDays).AddSeconds(-1)));

        [Fact]
        public void GraceIsAnchoredToSignedTimestamp_NotRenewableByWaiting()
        {
            // Blocking the network cannot extend the window: an old proof stays expired no matter
            // how often it is re-evaluated.
            var verdict = Evaluate(signedAtUtc: Now.AddDays(-30));
            Assert.Equal(OfflineEntitlementVerdict.GraceExpired, verdict);
        }

        // ── Ordering: the named cause is the FIRST broken condition ──

        [Fact]
        public void RollbackNamedBeforeStatus_WhenBothBroken()
            => Assert.Equal(OfflineEntitlementVerdict.ClockRollback,
                Evaluate(statusActive: false, signedAtUtc: Now.AddHours(1)));

        [Fact]
        public void InactiveNamedBeforeGrace_WhenBothBroken()
            => Assert.Equal(OfflineEntitlementVerdict.LicenseInactive,
                Evaluate(statusActive: false, signedAtUtc: Now.AddDays(-30)));
    }
}
