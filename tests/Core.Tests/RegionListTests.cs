using System.IO;
using System.Linq;
using mbiXaddin.Core.Assets;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.UI;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// <see cref="RegionList"/>: which countries the Region dropdown offers, in which order, under which
    /// names (#854). The ddRegion row decides; without it, the list the add-in has always built.
    /// </summary>
    public class RegionListTests
    {
        private static readonly CountryCatalog Countries = CountryCatalog.Read(new StringReader(
            "[{\"cca2\":\"EG\",\"cca3\":\"EGY\",\"name\":{\"common\":\"Egypt\"}," +
            "\"translations\":[{\"lang\":\"ara\",\"common\":\"مصر\"}]}," +
            "{\"cca2\":\"SA\",\"cca3\":\"SAU\",\"name\":{\"common\":\"Saudi Arabia\"}}," +
            "{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}}," +
            "{\"cca2\":\"IQ\",\"cca3\":\"IRQ\",\"name\":{\"common\":\"Iraq\"}}]"));

        private static RibbonControlEntity Row(string controlKey, string region, string item = "k")
            => new RibbonControlEntity { ITEM_KEY = item, CONTROL_KEY = controlKey, REGION = region };

        private static string Codes(RegionListResult r) => string.Join(",", r.Choices.Select(c => c.Code));

        [Fact]
        public void The_ddRegion_row_decides_the_list_in_its_own_order()
        {
            var r = RegionList.Build(new[] { Row("ddRegion", "EG,SA,AE,IQ") }, null, Countries);

            Assert.Equal("ALL,EG,SA,AE,IQ", Codes(r));
            Assert.True(r.FromRow);
        }

        [Fact]
        public void With_the_row_other_rows_and_sources_add_nothing()
        {
            var rows = new[] { Row("btn", "KW"), Row("ddRegion", "SA,EG"), Row("mnu", "QA,EG") };

            Assert.Equal("ALL,SA,EG", Codes(RegionList.Build(rows, new[] { "AE", "LY" }, Countries)));
        }

        [Fact]
        public void The_first_ddRegion_row_wins()
        {
            var rows = new[] { Row("ddRegion", "IQ", "a"), Row("ddRegion", "EG", "b") };

            Assert.Equal("ALL,IQ", Codes(RegionList.Build(rows, null, Countries)));
        }

        [Fact]
        public void The_row_is_found_whatever_the_case_of_its_control_key()
            => Assert.True(RegionList.Build(new[] { Row(" DDREGION ", "EG") }, null, Countries).FromRow);

        [Fact]
        public void Without_the_row_the_list_is_other_rows_and_sources_A_to_Z()
        {
            var rows = new[] { Row("btn", "SA"), Row("mnu", "EG, sa"), Row("x", "GLOBAL"), Row("y", "") };
            var r = RegionList.Build(rows, new[] { "AE", " eg ", null, "ALL" }, Countries);

            Assert.Equal("ALL,AE,EG,SA", Codes(r));
            Assert.False(r.FromRow);
        }

        [Fact]
        public void Codes_are_trimmed_upper_cased_and_kept_once()
            => Assert.Equal("ALL,EG,SA",
                Codes(RegionList.Build(new[] { Row("ddRegion", " eg , SA,EG,,sa ") }, null, Countries)));

        [Fact]
        public void Global_codes_and_single_letters_in_the_row_are_dropped()
            => Assert.Equal("ALL,EG",
                Codes(RegionList.Build(new[] { Row("ddRegion", "GLOBAL,E,ALL,EG") }, null, Countries)));

        [Fact]
        public void Global_comes_first_named_Global_with_no_key()
        {
            var g = RegionList.Build(new[] { Row("ddRegion", "EG") }, null, Countries).Choices[0];

            Assert.Equal("ALL", g.Code);
            Assert.Equal("Global", g.Label);
            Assert.Null(g.Key);
            Assert.Null(g.ArabicName);
        }

        [Fact]
        public void Names_and_keys_come_from_the_asset()
        {
            var r = RegionList.Build(new[] { Row("ddRegion", "EG,AE") }, null, Countries);

            Assert.Equal("Egypt", r.Choices[1].Label);
            Assert.Equal("مصر", r.Choices[1].ArabicName);
            Assert.Equal("EGY", r.Choices[1].Key);
            Assert.Equal("United Arab Emirates", r.Choices[2].Label);
            Assert.Equal("ARE", r.Choices[2].Key);
            Assert.Empty(r.Unknown);
        }

        [Fact]
        public void A_code_the_asset_does_not_know_shows_as_its_code_and_is_reported()
        {
            var r = RegionList.Build(new[] { Row("ddRegion", "EG,XX,ZZ") }, null, Countries);

            Assert.Equal("XX", r.Choices[2].Label);
            Assert.Null(r.Choices[2].Key);
            Assert.Equal(new[] { "XX", "ZZ" }, r.Unknown);
        }

        [Fact]
        public void Without_the_asset_every_country_shows_its_code()
        {
            var r = RegionList.Build(new[] { Row("ddRegion", "EG,SA") }, null, null);

            Assert.Equal(new[] { "Global", "EG", "SA" }, r.Choices.Select(c => c.Label));
            Assert.Equal(new[] { "EG", "SA" }, r.Unknown);
        }

        [Fact]
        public void Nothing_at_all_gives_Global_alone()
        {
            var r = RegionList.Build(null, null, null);

            Assert.Equal("ALL", Codes(r));
            Assert.False(r.FromRow);
        }

        [Fact]
        public void Null_rows_are_skipped()
            => Assert.Equal("ALL,EG", Codes(RegionList.Build(new[] { null, Row("ddRegion", "EG") }, null, Countries)));

        // ── The row's validation: it is the list, not an action (#854) ──

        [Fact]
        public void The_Region_list_row_needs_no_action()
        {
            var row = new RibbonControlEntity
            {
                ITEM_KEY = "ddRegion", CONTROL_KEY = "ddRegion", REGION = "EG,SA", ACTION_CLASS = "", ACTION_TAG = null
            };

            Assert.DoesNotContain(row.Validate(),
                v => v.FieldName == nameof(RibbonControlEntity.ACTION_CLASS)
                  || v.FieldName == nameof(RibbonControlEntity.ACTION_TAG));
        }

        [Fact]
        public void Any_other_row_still_needs_its_action()
        {
            var row = new RibbonControlEntity
            {
                ITEM_KEY = "x", CONTROL_KEY = "btnX", REGION = "EG", ACTION_CLASS = "", ACTION_TAG = null
            };
            var fields = row.Validate().Select(v => v.FieldName).ToList();

            Assert.Contains(nameof(RibbonControlEntity.ACTION_CLASS), fields);
            Assert.Contains(nameof(RibbonControlEntity.ACTION_TAG), fields);
        }
    }
}
