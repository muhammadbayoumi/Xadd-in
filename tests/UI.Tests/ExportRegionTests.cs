using mbiXaddin.Core.UI;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// <see cref="ExportRegion"/>: the Region chosen on the ribbon, shared with the export (#836, #860).
    /// </summary>
    public class ExportRegionTests
    {
        [Fact]
        public void A_new_region_is_Global()
        {
            var r = new ExportRegion();
            Assert.Equal(ExportRegion.GlobalCode, r.Code);
            Assert.Equal("", r.Label);
            Assert.True(r.IsGlobal);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("ALL")]
        [InlineData("all")]
        [InlineData("GLOBAL")]
        [InlineData("Global")]
        [InlineData(" global ")]
        public void Global_codes(string code)
            => Assert.True(ExportRegion.IsGlobalCode(code));

        [Theory]
        [InlineData("SA")]
        [InlineData("AE")]
        [InlineData("ALLX")]
        [InlineData("GLOBALS")]
        public void Country_codes_are_not_Global(string code)
            => Assert.False(ExportRegion.IsGlobalCode(code));

        [Fact]
        public void Set_keeps_a_country()
        {
            var r = new ExportRegion();
            r.Set("SA", "Saudi Arabia");
            Assert.Equal("SA", r.Code);
            Assert.Equal("Saudi Arabia", r.Label);
            Assert.False(r.IsGlobal);
        }

        [Fact]
        public void Set_trims_and_upper_cases()
        {
            var r = new ExportRegion();
            r.Set(" sa ", " Saudi Arabia ");
            Assert.Equal("SA", r.Code);
            Assert.Equal("Saudi Arabia", r.Label);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("GLOBAL")]
        [InlineData("all")]
        public void Set_stores_every_Global_code_as_ALL(string code)
        {
            var r = new ExportRegion();
            r.Set("SA", "Saudi Arabia");
            r.Set(code, "Global");
            Assert.Equal(ExportRegion.GlobalCode, r.Code);
            Assert.True(r.IsGlobal);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_blank_label_falls_back_to_the_code(string label)
        {
            var r = new ExportRegion();
            r.Set("EG", label);
            Assert.Equal("EG", r.Label);
        }

        [Fact]
        public void Set_again_replaces_both()
        {
            var r = new ExportRegion();
            r.Set("SA", "Saudi Arabia");
            r.Set("EG", "Egypt");
            Assert.Equal("EG", r.Code);
            Assert.Equal("Egypt", r.Label);
        }
    }
}
