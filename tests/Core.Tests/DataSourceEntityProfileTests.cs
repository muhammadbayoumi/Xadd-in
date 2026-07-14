using Xunit;
using mbiXaddin.Core.Entities;

namespace Core.Tests
{
    /// <summary>
    /// Pins the single source of truth for the profile-resolution convention (previously duplicated in
    /// MetadataOrchestrator, TableMetadataContext and DataIngestionService): a blank or "DEFAULT"
    /// PROFILE_KEY resolves to the source's target entity; anything else is a custom profile. Also covers
    /// the shared display label used by the ribbon tooltip and the ETL info panel.
    /// </summary>
    public class DataSourceEntityProfileTests
    {
        private static DataSourceEntity Src(string profile)
            => new DataSourceEntity { TARGET_ENTITY_KEY = "T_PRICES", PROFILE_KEY = profile };

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("DEFAULT")]
        [InlineData("default")]
        [InlineData("Default")]
        public void ResolveProfileKey_BlankOrDefault_ResolvesToTargetEntity(string profile)
        {
            Assert.Equal("T_PRICES", Src(profile).ResolveProfileKey());
        }

        [Theory]
        [InlineData("KSA_2025")]
        [InlineData("UAE_2024")]
        public void ResolveProfileKey_Custom_UsedVerbatim(string profile)
        {
            Assert.Equal(profile, Src(profile).ResolveProfileKey());
        }

        [Fact]
        public void ResolveProfileLabel_DistinguishesAutoDefaultCustom()
        {
            Assert.Equal("T_PRICES (auto)", Src(null).ResolveProfileLabel("T_PRICES"));
            Assert.Equal("T_PRICES (auto)", Src("").ResolveProfileLabel("T_PRICES"));
            Assert.Equal("T_PRICES (default)", Src("DEFAULT").ResolveProfileLabel("T_PRICES"));
            Assert.Equal("T_PRICES (default)", Src("default").ResolveProfileLabel("T_PRICES"));
            Assert.Equal("KSA_2025", Src("KSA_2025").ResolveProfileLabel("T_PRICES"));
        }
    }
}
