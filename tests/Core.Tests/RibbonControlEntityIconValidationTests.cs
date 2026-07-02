using System.Linq;
using mbiXaddin.Core.Entities;
using Xunit;

namespace Core.Tests
{
    // Decision 8-A — ICON column format validation in RibbonControlEntity.Validate().
    // A Menu container with a LABEL isolates the ICON rule from unrelated findings.
    public class RibbonControlEntityIconValidationTests
    {
        private static RibbonControlEntity Ctl(string icon) =>
            new RibbonControlEntity { ITEM_KEY = "btn_x", ACTION_CLASS = "Menu", LABEL = "X", ICON = icon };

        private static bool HasIconFinding(RibbonControlEntity e)
            => e.Validate().Any(r => r.FieldName == "ICON");

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_icon_is_fine_inherit(string icon)
        {
            Assert.False(HasIconFinding(Ctl(icon)));
        }

        [Theory]
        [InlineData("fuel.svg")]
        [InlineData("toolbar/save.png")]
        [InlineData("Mso:TableInsert")]
        [InlineData("TableInsert")]        // bare Office built-in id — valid, must not warn
        public void Valid_icon_references_produce_no_icon_finding(string icon)
        {
            Assert.False(HasIconFinding(Ctl(icon)));
        }

        [Fact]
        public void Leading_or_trailing_whitespace_is_flagged()
        {
            Assert.True(HasIconFinding(Ctl(" fuel.svg ")));
        }

        [Fact]
        public void File_name_without_extension_after_dot_is_flagged()
        {
            Assert.True(HasIconFinding(Ctl("icon.")));
        }

        [Fact]
        public void Path_traversal_in_icon_is_flagged()
        {
            Assert.True(HasIconFinding(Ctl("../evil.svg")));
        }

        [Fact]
        public void Overly_long_icon_is_flagged()
        {
            Assert.True(HasIconFinding(Ctl(new string('a', 201) + ".svg")));
        }
    }
}
