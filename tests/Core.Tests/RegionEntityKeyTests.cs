using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The name a Regions tab row goes by in the validation log (#854, T3b): its CountryKey, so a finding
    /// names the country the owner has to fix in the sheet, not the entity's type.
    /// </summary>
    public class RegionEntityKeyTests
    {
        [Fact]
        public void A_Regions_row_is_named_by_its_CountryKey()
        {
            Assert.Equal("SAU", ValidationOrchestrator.ExtractEntityKey(new RegionEntity { CountryKey = "SAU" }));
        }

        [Fact]
        public void A_Regions_row_with_no_CountryKey_is_named_as_an_unknown_region()
        {
            Assert.Equal("UNKNOWN_REGION", ValidationOrchestrator.ExtractEntityKey(new RegionEntity()));
        }
    }
}
