using System;
using System.Linq;
using mbiXaddin.Core.Entities;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// The two latest-edition roles (#707, owner 2026-12-19): the name and the year of the newest edition of
    /// a book, which a library menu shows at the foot of the book's sub-menu.
    /// </summary>
    public class LatestEditionRoleTests
    {
        [Fact]
        public void Both_latest_roles_parse()
        {
            Assert.True(Enum.TryParse<SemanticRole>("MENU_LATEST_EDITION", out var edition));
            Assert.Equal(SemanticRole.MENU_LATEST_EDITION, edition);

            Assert.True(Enum.TryParse<SemanticRole>("MENU_LATEST_YEAR", out var year));
            Assert.Equal(SemanticRole.MENU_LATEST_YEAR, year);
        }

        [Fact]
        public void Both_latest_roles_are_appended_after_COUNTRY()
        {
            // Appended, so every value saved before them keeps its number.
            Assert.Equal((int)SemanticRole.COUNTRY + 1, (int)SemanticRole.MENU_LATEST_EDITION);
            Assert.Equal((int)SemanticRole.COUNTRY + 2, (int)SemanticRole.MENU_LATEST_YEAR);
            Assert.Equal((int)SemanticRole.MENU_LATEST_YEAR,
                Enum.GetValues(typeof(SemanticRole)).Cast<SemanticRole>().Max(r => (int)r));
        }
    }
}
