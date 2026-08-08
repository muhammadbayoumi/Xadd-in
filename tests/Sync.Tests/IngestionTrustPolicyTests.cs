using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// The owner's rule, as a truth table: if the licence check fails, the cached data stays visible but
    /// NOTHING new is ingested until the licence succeeds.
    ///
    /// The whole design turns on one distinction, and these tests exist to hold it: the gate reads the
    /// VERIFICATION axis, never the tier. A verified Free user and an unknown tier both present as
    /// tier=Free with IsActive=false, so any predicate written against the tier or IsActive would block a
    /// legitimately-free customer and a paying-but-expired one forever. Only TierVerification separates
    /// "we know, and the answer is nothing" from "nobody answered".
    ///
    /// Weights are ints ((int)TierVerification: Unverified=0, CachedGrace=1, Verified=2) to keep
    /// SyncPolicies.cs dependency-free. IngestionTrustContractTests in Core.Tests pins that binding to
    /// the real enum — without it, reordering the enum would silently invert every case below.
    /// </summary>
    public class IngestionTrustPolicyTests
    {
        private const int Unverified = 0;
        private const int CachedGrace = 1;
        private const int Verified = 2;

        // ── The rule ──

        [Fact]
        public void UnknownTier_WithholdsIngestion()
            // Nobody answered: no signed verdict this session, no valid signed proof. The kernel is on
            // the Free safe default, which is right for reads and wrong for a write.
            => Assert.True(IngestionTrustPolicy.ShouldWithholdIngestion(Unverified));

        [Fact]
        public void SignedOfflineProof_NeverWithholdsIngestion()
            // The owner's explicit ruling: a valid RSA-signed entitlement IS a successful licence
            // verdict — it names the user's REAL tier, only the network failed. Blocking it would stop a
            // paying subscriber behind a corporate proxy from ever receiving data again.
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion(CachedGrace));

        [Fact]
        public void VerifiedTier_NeverWithholdsIngestion()
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion(Verified));

        // ── The two cases the tier axis cannot express ──

        [Fact]
        public void VerifiedFreeUser_IsNotWithheld_BecauseTheTierIsNotConsulted()
        {
            // A verified Free user carries tier=Free, exactly like the unknown default. The predicate
            // takes ONLY the verification weight, so it cannot confuse them. This is the regression net
            // against a "simplification" to `tier == Free && !verified`, which would block every
            // legitimately-free customer permanently.
            Assert.False(
                IngestionTrustPolicy.ShouldWithholdIngestion(Verified),
                "A verified Free user must sync. The gate reads verification, never the tier value.");
        }

        [Fact]
        public void VerifiedButExpiredUser_IsNotWithheld()
            // A signed "expired/suspended" answer resets access to Free with IsActive=false but stays
            // Verified. It is a known answer, so ingestion proceeds — at Free, which is now the truth.
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion(Verified));

        // ── Totality ──

        [Theory]
        [InlineData(Unverified, true)]
        [InlineData(CachedGrace, false)]
        [InlineData(Verified, false)]
        public void VerificationWeight_TruthTable(int weight, bool withheld)
            => Assert.Equal(withheld, IngestionTrustPolicy.ShouldWithholdIngestion(weight));

        [Theory]
        [InlineData(Unverified)]
        [InlineData(CachedGrace)]
        [InlineData(Verified)]
        public void AllowsIngestion_IsTheExactInverse(int weight)
            => Assert.Equal(
                !IngestionTrustPolicy.ShouldWithholdIngestion(weight),
                IngestionTrustPolicy.AllowsIngestion(weight));

        [Fact]
        public void AHigherTrustLevelThanVerified_DoesNotWithhold()
            // A future state added ABOVE Verified must fail OPEN — it is more trusted, not less.
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion(99));

        [Fact]
        public void ANegativeWeight_Withholds()
            // Defensive: anything below CachedGrace is unknown, whatever produced it.
            => Assert.True(IngestionTrustPolicy.ShouldWithholdIngestion(-1));

        [Fact]
        public void TheThresholdIsCachedGrace_NotVerified()
            // Guards the one-off that would look harmless: raising the bar to Verified silently
            // reintroduces the offline-subscriber outage the owner ruled against.
            => Assert.Equal(CachedGrace, IngestionTrustPolicy.MinTrustedVerificationWeight);
    }
}
