using Xunit;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// Pins the shared stored-tier parse (#DRY-A): the identical "UserTier string → license-tier weight,
    /// null on unset/unparseable" block that was copied across the ingestion re-sync gate, its pre-scan,
    /// and SyncManager's pending scan. null must map to null (callers treat that as Free/0), and a bad
    /// value must NOT silently become weight 0.
    /// </summary>
    public class SyncStateExtensionsTests
    {
        [Fact]
        public void TierWeight_NullRecord_IsNull()
            => Assert.Null(((SyncStateRecord)null).TierWeight());

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("NotATier")]
        public void TierWeight_UnsetOrUnparseable_IsNull(string userTier)
            => Assert.Null(new SyncStateRecord { UserTier = userTier }.TierWeight());

        [Fact]
        public void TierWeight_ValidTier_IsItsWeight_CaseInsensitive()
        {
            Assert.Equal((int)LicenseTier.Premium, new SyncStateRecord { UserTier = "Premium" }.TierWeight());
            Assert.Equal((int)LicenseTier.Premium, new SyncStateRecord { UserTier = "premium" }.TierWeight());
            Assert.Equal((int)LicenseTier.Free, new SyncStateRecord { UserTier = "Free" }.TierWeight());
        }
    }
}
