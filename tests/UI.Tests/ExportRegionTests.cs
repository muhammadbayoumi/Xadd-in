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

        // ── The country's key, ISO alpha-3 from the countries asset (#854) ──

        [Fact]
        public void A_new_region_has_no_key()
            => Assert.Null(new ExportRegion().Key);

        [Fact]
        public void Set_keeps_the_key_trimmed_and_upper_cased()
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", " are ");
            Assert.Equal("ARE", r.Key);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void A_blank_key_is_null(string key)
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", key);
            Assert.Null(r.Key);
        }

        [Fact]
        public void Set_without_a_key_clears_the_old_one()
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", "ARE");
            r.Set("EG", "Egypt");
            Assert.Null(r.Key);
        }

        [Fact]
        public void A_country_with_a_key_filters()
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", "ARE");
            Assert.True(r.Filters);
        }

        [Fact]
        public void A_country_without_a_key_does_not_filter()
        {
            var r = new ExportRegion();
            r.Set("XX", "XX");
            Assert.False(r.Filters);
        }

        [Fact]
        public void Global_does_not_filter()
        {
            var r = new ExportRegion();
            r.Set("ALL", "Global", "ARE");
            Assert.False(r.Filters);
            Assert.False(new ExportRegion().Filters);
        }

        [Theory]
        [InlineData("ALL")]
        [InlineData("GLOBAL")]
        [InlineData(null)]
        public void Global_has_no_key_even_when_one_is_given(string code)
        {
            var r = new ExportRegion();
            r.Set(code, "Global", "ARE");
            Assert.Null(r.Key);
        }

        [Fact]
        public void A_country_with_a_key_filters_by_the_tables_country_column()
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", "ARE");
            Assert.Equal("CountryKey", r.FilterColumn("CountryKey"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void A_table_with_no_country_column_is_not_filtered(string column)
        {
            var r = new ExportRegion();
            r.Set("AE", "United Arab Emirates", "ARE");
            Assert.Null(r.FilterColumn(column));
        }

        [Fact]
        public void Global_and_an_unknown_country_are_not_filtered()
        {
            Assert.Null(new ExportRegion().FilterColumn("CountryKey"));
            var g = new ExportRegion();
            g.Set("ALL", "Global", "ARE");
            Assert.Null(g.FilterColumn("CountryKey"));
            var unknown = new ExportRegion();
            unknown.Set("XX", "XX");
            Assert.Null(unknown.FilterColumn("CountryKey"));
        }

        [Fact]
        public void The_no_rows_line_names_the_country()
        {
            var r = new ExportRegion();
            r.Set("KW", "Kuwait");
            Assert.Equal("\u26A0 No rows for Kuwait. Choose Global in Region, then open this table again.", r.NoRowsLine());
        }

        [Fact]
        public void The_no_rows_line_falls_back_to_the_code()
        {
            var r = new ExportRegion();
            r.Set("KW", null);
            Assert.Equal("\u26A0 No rows for KW. Choose Global in Region, then open this table again.", r.NoRowsLine());
        }
    }
}
