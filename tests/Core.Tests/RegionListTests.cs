using System.IO;
using System.Linq;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.UI;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// <see cref="RegionList"/> and <see cref="RegionEntity"/>: which countries the Region dropdown offers,
    /// in which order, under which names (#854). The Regions tab decides; without rows, the old list.
    /// </summary>
    public class RegionListTests
    {
        private static readonly CountryCatalog Countries = CountryCatalog.Read(new StringReader(
            "[{\"cca2\":\"EG\",\"cca3\":\"EGY\",\"name\":{\"common\":\"Egypt\"}," +
            "\"translations\":[{\"lang\":\"ara\",\"common\":\"مصر\"}]}," +
            "{\"cca2\":\"SA\",\"cca3\":\"SAU\",\"name\":{\"common\":\"Saudi Arabia\"}}," +
            "{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}}," +
            "{\"cca2\":\"IQ\",\"cca3\":\"IRQ\",\"name\":{\"common\":\"Iraq\"}}]"));

        private static RegionEntity R(string key, int order, bool active = true)
            => new RegionEntity { CountryKey = key, ORDER = order, IS_ACTIVE = active };

        private static RibbonControlEntity Row(string region)
            => new RibbonControlEntity { ITEM_KEY = "k", CONTROL_KEY = "c", REGION = region };

        private static string Codes(RegionListResult r) => string.Join(",", r.Choices.Select(c => c.Code));

        // ── The Regions tab ──

        [Fact]
        public void The_tab_decides_the_list_by_ORDER()
        {
            var r = RegionList.Build(new[] { R("IRQ", 4), R("EGY", 1), R("ARE", 3), R("SAU", 2) }, null, null, Countries);

            Assert.Equal("ALL,EG,SA,AE,IQ", Codes(r));
            Assert.True(r.FromTab);
        }

        [Fact]
        public void Rows_with_one_ORDER_keep_their_place_in_the_tab()
            => Assert.Equal("ALL,SA,EG", Codes(RegionList.Build(new[] { R("SAU", 1), R("EGY", 1) }, null, null, Countries)));

        [Fact]
        public void With_tab_rows_the_ribbon_rows_and_sources_add_nothing()
            => Assert.Equal("ALL,EG", Codes(RegionList.Build(new[] { R("EGY", 1) }, new[] { Row("SA") }, new[] { "AE" }, Countries)));

        [Fact]
        public void An_inactive_row_is_left_out()
            => Assert.Equal("ALL,EG", Codes(RegionList.Build(new[] { R("EGY", 1), R("SAU", 2, active: false) }, null, null, Countries)));

        [Fact]
        public void A_tab_whose_rows_are_all_inactive_offers_Global_alone()
        {
            var r = RegionList.Build(new[] { R("EGY", 1, active: false) }, new[] { Row("SA") }, null, Countries);

            Assert.Equal("ALL", Codes(r));
            Assert.True(r.FromTab);
        }

        [Fact]
        public void Keys_are_trimmed_upper_cased_and_kept_once()
        {
            var r = RegionList.Build(new[] { R(" are ", 1), R("ARE", 2), R("", 3), R(null, 4) }, null, null, Countries);

            Assert.Equal("ALL,AE", Codes(r));
            // A blank key is skipped, not reported as a country the asset does not know.
            Assert.Empty(r.Unknown);
        }

        [Fact]
        public void A_row_whose_IS_ACTIVE_cell_is_left_blank_is_shown()
        {
            // A row the parser gives no IS_ACTIVE keeps the entity's default, so a country added to the tab
            // without that cell appears rather than silently missing.
            var r = RegionList.Build(new[] { new RegionEntity { CountryKey = "EGY", ORDER = 1 } }, null, null, Countries);

            Assert.Equal("ALL,EG", Codes(r));
        }

        [Fact]
        public void A_key_the_asset_does_not_know_is_left_out_and_reported()
        {
            var r = RegionList.Build(new[] { R("EGY", 1), R("UAE", 2) }, null, null, Countries);

            Assert.Equal("ALL,EG", Codes(r));
            Assert.Equal(new[] { "UAE" }, r.Unknown);
        }

        [Theory]
        [InlineData("XKX")]
        [InlineData("UNK")]
        public void Kosovo_tab_row_offers_Kosovo_with_key_XKX(string key)
        {
            var catalog = CountryCatalog.Read(new StringReader(
                "[{\"cca2\":\"XK\",\"cca3\":\"XKX\",\"name\":{\"common\":\"Kosovo\"}}," +
                "{\"cca2\":\"EG\",\"cca3\":\"EGY\",\"name\":{\"common\":\"Egypt\"}}]"));

            var r = RegionList.Build(new[] { R(key, 1) }, null, null, catalog);

            Assert.Equal("ALL,XK", Codes(r));
            Assert.Equal("XKX", r.Choices[1].Key);
            Assert.Empty(r.Unknown);
        }

        [Theory]
        [InlineData("XKX", "UNK")]
        [InlineData("UNK", "XKX")]
        public void Kosovo_listed_by_both_keys_appears_once_at_its_first_ORDER(string first, string second)
        {
            var catalog = CountryCatalog.Read(new StringReader(
                "[{\"cca2\":\"XK\",\"cca3\":\"XKX\",\"name\":{\"common\":\"Kosovo\"}}," +
                "{\"cca2\":\"EG\",\"cca3\":\"EGY\",\"name\":{\"common\":\"Egypt\"}}]"));

            var r = RegionList.Build(new[] { R(first, 1), R("EGY", 2), R(second, 3) }, null, null, catalog);

            Assert.Equal("ALL,XK,EG", Codes(r));
            Assert.Equal("XKX", r.Choices[1].Key);
            Assert.Empty(r.Unknown);
        }

        [Fact]
        public void Names_codes_and_keys_come_from_the_asset()
        {
            var e = RegionList.Build(new[] { R("EGY", 1) }, null, null, Countries).Choices[1];

            Assert.Equal("EG", e.Code);
            Assert.Equal("Egypt", e.Label);
            Assert.Equal("مصر", e.ArabicName);
            Assert.Equal("EGY", e.Key);
        }

        [Fact]
        public void Global_comes_first_named_Global_with_no_key()
        {
            var g = RegionList.Build(new[] { R("EGY", 1) }, null, null, Countries).Choices[0];

            Assert.Equal("ALL", g.Code);
            Assert.Equal("Global", g.Label);
            Assert.Null(g.Key);
            Assert.Null(g.ArabicName);
        }

        // ── Without tab rows: the list the add-in has always built ──

        [Fact]
        public void Without_tab_rows_the_list_is_ribbon_rows_and_sources_A_to_Z()
        {
            var rows = new[] { Row("SA"), Row("EG, sa"), Row("GLOBAL"), Row(""), Row("E"), null };
            var r = RegionList.Build(new RegionEntity[0], rows, new[] { "AE", " eg ", null, "ALL" }, Countries);

            Assert.Equal("ALL,AE,EG,SA", Codes(r));
            Assert.False(r.FromTab);
            Assert.Equal("ARE", r.Choices[1].Key);
        }

        [Fact]
        public void Without_tab_rows_an_unknown_code_shows_as_itself_and_is_reported()
        {
            var r = RegionList.Build(null, new[] { Row("XX") }, null, Countries);

            Assert.Equal("XX", r.Choices[1].Label);
            Assert.Null(r.Choices[1].Key);
            Assert.Equal(new[] { "XX" }, r.Unknown);
        }

        [Fact]
        public void Without_the_asset_the_tab_offers_Global_alone_and_reports_every_key()
        {
            var r = RegionList.Build(new[] { R("EGY", 1), R("SAU", 2) }, null, null, null);

            Assert.Equal("ALL", Codes(r));
            Assert.Equal(new[] { "EGY", "SAU" }, r.Unknown);
        }

        [Fact]
        public void Nothing_at_all_gives_Global_alone()
            => Assert.Equal("ALL", Codes(RegionList.Build(null, null, null, null)));

        // ── CountryCatalog.FindByKey ──

        [Theory]
        [InlineData("ARE")]
        [InlineData(" are ")]
        public void A_country_is_found_by_its_three_letter_key(string key)
            => Assert.Equal("AE", Countries.FindByKey(key)?.Code);

        [Theory]
        [InlineData(null)]
        [InlineData(" ")]
        [InlineData("AE")]
        [InlineData("UAE")]
        public void An_unknown_key_finds_nothing(string key)
            => Assert.Null(Countries.FindByKey(key));

        // ── RegionEntity.Validate ──

        [Theory]
        [InlineData("SAU", 0)]
        [InlineData(" are ", 5)]
        public void A_good_row_has_no_finding(string key, int order)
            => Assert.Empty(R(key, order).Validate());

        [Theory]
        [InlineData("SA")]
        [InlineData("SAUD")]
        [InlineData("S1U")]
        public void A_key_that_is_not_three_letters_is_a_warning(string key)
            => Assert.Contains(R(key, 1).Validate(),
                v => v.Severity == ValidationSeverity.Warning && v.FieldName == nameof(RegionEntity.CountryKey));

        [Fact]
        public void A_negative_ORDER_is_a_warning()
            => Assert.Contains(R("SAU", -1).Validate(),
                v => v.Severity == ValidationSeverity.Warning && v.FieldName == nameof(RegionEntity.ORDER));

        // ── RegionList.Row: a _SYS_REGIONS row as the local database returns it ──

        [Fact]
        public void A_saved_row_reads_back_its_key_ORDER_and_IS_ACTIVE()
        {
            var r = RegionList.Row("SAU", 2L, 0L);

            Assert.Equal("SAU", r.CountryKey);
            Assert.Equal(2, r.ORDER);
            Assert.False(r.IS_ACTIVE);
            Assert.True(RegionList.Row("SAU", 2L, 1L).IS_ACTIVE);
        }

        [Fact]
        public void Blank_cells_read_as_no_key_ORDER_0_and_active()
        {
            var r = RegionList.Row(System.DBNull.Value, System.DBNull.Value, System.DBNull.Value);

            Assert.Null(r.CountryKey);
            Assert.Equal(0, r.ORDER);
            Assert.True(r.IS_ACTIVE);
            Assert.True(RegionList.Row(null, null, null).IS_ACTIVE);
        }

        [Theory]
        [InlineData("FALSE", false)]
        [InlineData(" false ", false)]
        [InlineData("TRUE", true)]
        [InlineData("0", false)]
        [InlineData("1", true)]
        [InlineData("yes", true)]
        public void IS_ACTIVE_saved_as_text_is_read(string cell, bool active)
            => Assert.Equal(active, RegionList.Row("SAU", "1", cell).IS_ACTIVE);

        [Fact]
        public void IS_ACTIVE_saved_as_a_bool_is_read()
        {
            Assert.False(RegionList.Row("SAU", 1, false).IS_ACTIVE);
            Assert.True(RegionList.Row("SAU", 1, true).IS_ACTIVE);
        }

        [Theory]
        [InlineData("7", 7)]
        [InlineData("x", 0)]
        [InlineData("99999999999", 0)]
        [InlineData("-3", -3)]
        public void ORDER_saved_as_text_is_read_and_a_bad_one_is_0(string cell, int order)
            => Assert.Equal(order, RegionList.Row("SAU", cell, 1L).ORDER);

        [Fact]
        public void Rows_read_back_from_the_database_decide_the_list_like_the_tab()
        {
            var rows = new[] { RegionList.Row("IRQ", 2L, 1L), RegionList.Row("EGY", 1L, 1L), RegionList.Row("SAU", 3L, 0L) };

            Assert.Equal("ALL,EG,IQ", Codes(RegionList.Build(rows, null, null, Countries)));
        }
    }
}
