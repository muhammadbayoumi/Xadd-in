using System;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Security;
using mbiXaddin.Infrastructure.Services;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The load-bearing test for the ingestion trust gate.
    ///
    /// IngestionTrustPolicy takes an int, not a TierVerification, so that SyncPolicies.cs stays
    /// dependency-free for the net8 Sync.Tests project (typing the enum would drag SecurityContext.cs
    /// and, through UserProfile, a Newtonsoft reference into it). Nothing in the compiler holds the
    /// int to the enum. This file is that binding: Core.Tests is the one project that links BOTH
    /// SecurityContext.cs and SyncPolicies.cs, so it is the only place the two can be compared.
    ///
    /// Delete these and a reorder of TierVerification silently inverts the rule — every offline
    /// subscriber blocked, or every unknown tier let through to write the wrong table subset.
    /// </summary>
    public class IngestionTrustContractTests
    {
        // ── The binding ──

        [Fact]
        public void TheTrustThreshold_IsExactlyCachedGrace()
            => Assert.Equal(
                (int)TierVerification.CachedGrace,
                IngestionTrustPolicy.MinTrustedVerificationWeight);

        [Fact]
        public void UnverifiedEnum_Withholds()
            => Assert.True(IngestionTrustPolicy.ShouldWithholdIngestion((int)TierVerification.Unverified));

        [Fact]
        public void CachedGraceEnum_Allows()
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion((int)TierVerification.CachedGrace));

        [Fact]
        public void VerifiedEnum_Allows()
            => Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion((int)TierVerification.Verified));

        [Fact]
        public void ExactlyOneVerificationState_Withholds()
        {
            // Fails the day a fourth state is added without deciding which side of the line it sits on.
            int withholding = 0;
            foreach (TierVerification v in Enum.GetValues(typeof(TierVerification)))
                if (IngestionTrustPolicy.ShouldWithholdIngestion((int)v)) withholding++;

            Assert.Equal(1, withholding);
        }

        // ── Driven through the real kernel, so the states are the ones production actually produces ──

        [Fact]
        public void AFreshKernel_HasAnUnknownTier_AndWithholds()
        {
            // Nobody has answered for this device: first-ever boot, or the offline grace window lapsed
            // so the proof restore refused. The kernel sits on the Free safe default.
            var ctx = new SecurityContextService();

            Assert.Equal(TierVerification.Unverified, ctx.Verification);
            Assert.True(IngestionTrustPolicy.ShouldWithholdIngestion((int)ctx.Verification));
        }

        [Fact]
        public void AKernelSeededFromASignedProof_DoesNotWithhold_AndKeepsTheRealTier()
        {
            // The owner's ruling in its end-to-end form: the network failed, but an RSA-signed proof
            // named the user Premium. Ingestion proceeds, AT PREMIUM — not at the Free safe default.
            var ctx = new SecurityContextService();
            ctx.SetOfflineContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = LicenseTier.Premium,
                RegionCode = "EG"
            });

            Assert.Equal(TierVerification.CachedGrace, ctx.Verification);
            Assert.Equal(LicenseTier.Premium, ctx.GetCurrentTier());
            Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion((int)ctx.Verification));
        }

        [Fact]
        public void AVerifiedFreeUser_DoesNotWithhold_ThoughTheyLookLikeTheUnknownDefault()
        {
            // The case the whole design turns on. This user carries tier=Free, exactly like a fresh
            // kernel — so IsUserActive and GetCurrentTier() cannot tell them apart. Only the
            // verification axis can, and it is the axis the gate reads.
            var ctx = new SecurityContextService();
            ctx.SetUserContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = LicenseTier.Free,
                RegionCode = "EG"
            });

            Assert.Equal(LicenseTier.Free, ctx.GetCurrentTier());          // same tier as the unknown default
            Assert.Equal(TierVerification.Verified, ctx.Verification);     // but a real answer
            Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion((int)ctx.Verification));
        }

        [Fact]
        public void AVerifiedExpiredUser_DoesNotWithhold()
        {
            // A signed "expired" answer resets access to Free with IsActive=false — indistinguishable
            // from the unknown default on BOTH the tier and IsActive axes, yet it is a known answer and
            // must sync (at Free, which is now the truth).
            var ctx = new SecurityContextService();
            ctx.SetUserContext(new UserProfile
            {
                Status = LicenseStatus.Expired,
                Tier = LicenseTier.Premium,
                RegionCode = "EG"
            });

            Assert.False(ctx.IsUserActive);                                // looks like the unknown default
            Assert.Equal(TierVerification.Verified, ctx.Verification);     // but it was answered
            Assert.False(IngestionTrustPolicy.ShouldWithholdIngestion((int)ctx.Verification));
        }

        [Fact]
        public void IsTierVerified_IsTheStricterSibling_AndIsNotThisGate()
        {
            // Guards against the most likely wrong "simplification": reusing the destructive-purge gate
            // for ingestion. IsTierVerified is false for CachedGrace, so it would block every offline
            // subscriber — the outcome the owner explicitly ruled against.
            var ctx = new SecurityContextService();
            ctx.SetOfflineContext(new UserProfile
            {
                Status = LicenseStatus.Active,
                Tier = LicenseTier.Premium,
                RegionCode = "EG"
            });

            Assert.False(ctx.IsTierVerified);                                                  // stricter
            Assert.True(IngestionTrustPolicy.AllowsIngestion((int)ctx.Verification));          // this gate
        }
    }
}
