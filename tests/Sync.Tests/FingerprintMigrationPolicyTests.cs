using Xunit;
using mbiXaddin.Infrastructure.Services;

namespace Sync.Tests
{
    /// <summary>
    /// Exhaustive verification of the one-time v1→v2 fingerprint migration (defect #5). A naive algorithm
    /// swap would flip EVERY stored hash to "changed" and force a mass re-download — masking paid rows on
    /// an unverified session and risking the deferred OOM (#13). This policy instead restamps (no re-ingest)
    /// any legacy source whose FROZEN v1 recompute still matches, and only re-ingests genuine changes.
    /// </summary>
    public class FingerprintMigrationPolicyTests
    {
        private const string V1 = "1A2B3C4D";              // legacy 32-bit form (X8 hex, no prefix)
        private const string V2 = "v2:" + "abc123";        // v2 form
        private const string V2Other = "v2:" + "def456";

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void NeverSynced_ReIngests(string stored)
        {
            Assert.Equal(FingerprintMigrationDecision.Reingest,
                FingerprintMigrationPolicy.Decide(stored, V1, V2));
        }

        [Fact]
        public void StoredV2_Matching_SkipsUnchanged()
        {
            Assert.Equal(FingerprintMigrationDecision.SkipUnchanged,
                FingerprintMigrationPolicy.Decide(V2, V1, V2));
        }

        [Fact]
        public void StoredV2_Different_ReIngests()
        {
            Assert.Equal(FingerprintMigrationDecision.Reingest,
                FingerprintMigrationPolicy.Decide(V2Other, V1, V2));
        }

        [Fact]
        public void StoredV1_MatchingV1Recompute_RestampsToV2()
        {
            // Inputs unchanged since the v1 era: upgrade the format in place, no re-download.
            Assert.Equal(FingerprintMigrationDecision.SkipRestampToV2,
                FingerprintMigrationPolicy.Decide(V1, V1, V2));
        }

        [Fact]
        public void StoredV1_DifferentV1Recompute_ReIngests()
        {
            // A real change happened while still on v1 → re-ingest (writes v2).
            Assert.Equal(FingerprintMigrationDecision.Reingest,
                FingerprintMigrationPolicy.Decide(V1, "99999999", V2));
        }

        [Fact]
        public void StoredV1_IsNeverConfusedWithV2()
        {
            // A legacy value must be compared against the v1 recompute, not the v2 one — even if it
            // happens to equal the v2 digest body, the missing "v2:" prefix keeps it in the v1 branch.
            Assert.Equal(FingerprintMigrationDecision.SkipRestampToV2,
                FingerprintMigrationPolicy.Decide("abc123", "abc123", V2));
        }
    }
}
