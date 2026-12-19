using System;
using System.Linq;
using mbiXaddin.Core.Entities;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The COUNTRY role (#865): the column an export filters by the Region chosen on the RateX tab.
    /// </summary>
    public class CountryRoleTests
    {
        [Fact]
        public void COUNTRY_is_a_role()
        {
            Assert.True(Enum.TryParse<SemanticRole>("COUNTRY", out var role));
            Assert.Equal(SemanticRole.COUNTRY, role);
        }

        [Fact]
        public void COUNTRY_comes_after_every_older_role()
        {
            // Appended, so every value saved before it keeps its number.
            Assert.True((int)SemanticRole.COUNTRY > (int)SemanticRole.MENU_FACET);
            Assert.True((int)SemanticRole.COUNTRY > (int)SemanticRole.MENU_EDITION_YEAR);
            Assert.Equal((int)SemanticRole.COUNTRY,
                Enum.GetValues(typeof(SemanticRole)).Cast<SemanticRole>().Max(r => (int)r));
        }
    }
}
