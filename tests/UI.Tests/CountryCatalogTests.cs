using mbiXaddin.Core.Assets;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace UI.Tests
{
    /// <summary>
    /// <see cref="CountryCatalog"/>: the countries asset read into code, key and names (#854).
    /// </summary>
    public class CountryCatalogTests
    {
        private static CountryCatalog Read(string json) => CountryCatalog.Read(new StringReader(json));

        private const string Uae =
            "{\"cca2\":\"AE\",\"cca3\":\"ARE\",\"name\":{\"common\":\"United Arab Emirates\"}," +
            "\"translations\":[{\"lang\":\"deu\",\"common\":\"Emirate\"}," +
            "{\"lang\":\"ara\",\"common\":\"الإمارات\"}]}";

        [Fact]
        public void A_country_is_found_by_its_two_letter_code()
        {
            var c = Read("[" + Uae + "]").Find("AE");

            Assert.NotNull(c);
            Assert.Equal("AE", c.Code);
            Assert.Equal("ARE", c.Key);
            Assert.Equal("United Arab Emirates", c.Name);
            Assert.Equal("الإمارات", c.ArabicName);
        }

        [Theory]
        [InlineData("ae")]
        [InlineData(" AE ")]
        [InlineData("Ae")]
        public void The_code_ignores_case_and_spaces(string code)
            => Assert.Equal("ARE", Read("[" + Uae + "]").Find(code)?.Key);

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("ARE")]
        [InlineData("SA")]
        public void An_unknown_code_finds_nothing(string code)
            => Assert.Null(Read("[" + Uae + "]").Find(code));

        [Fact]
        public void Codes_are_upper_cased_and_trimmed()
        {
            var c = Read("[{\"cca2\":\" eg \",\"cca3\":\"egy\",\"name\":{\"common\":\" Egypt \"}}]").Find("EG");

            Assert.Equal("EG", c.Code);
            Assert.Equal("EGY", c.Key);
            Assert.Equal("Egypt", c.Name);
        }

        [Fact]
        public void Direction_marks_are_cut_from_the_Arabic_name()
        {
            string json = "[{\"cca2\":\"LY\",\"cca3\":\"LBY\",\"name\":{\"common\":\"Libya\"}," +
                          "\"translations\":[{\"lang\":\"ara\",\"common\":\"\\u200Fليبيا\\u200E\\u061C \"}]}]";

            Assert.Equal("ليبيا", Read(json).Find("LY").ArabicName);
        }

        [Fact]
        public void No_Arabic_translation_leaves_the_Arabic_name_null()
        {
            string json = "[{\"cca2\":\"FR\",\"cca3\":\"FRA\",\"name\":{\"common\":\"France\"}," +
                          "\"translations\":[{\"lang\":\"deu\",\"common\":\"Frankreich\"}]}," +
                          "{\"cca2\":\"DE\",\"cca3\":\"DEU\",\"name\":{\"common\":\"Germany\"}}]";
            var catalog = Read(json);

            Assert.Null(catalog.Find("FR").ArabicName);
            Assert.Null(catalog.Find("DE").ArabicName);
        }

        [Fact]
        public void The_Arabic_language_tag_ignores_case()
        {
            string json = "[{\"cca2\":\"QA\",\"cca3\":\"QAT\",\"translations\":[{\"lang\":\"ARA\",\"common\":\"قطر\"}]}]";

            Assert.Equal("قطر", Read(json).Find("QA").ArabicName);
        }

        [Fact]
        public void Translation_entries_that_are_not_objects_are_skipped()
        {
            string json = "[{\"cca2\":\"QA\",\"cca3\":\"QAT\"," +
                          "\"translations\":[\"ara\", 1, null, {\"lang\":\"ara\",\"common\":\"قطر\"}]}]";

            Assert.Equal("قطر", Read(json).Find("QA").ArabicName);
        }

        [Fact]
        public void Tabs_and_line_breaks_are_trimmed_from_names()
        {
            string json = "[{\"cca2\":\"\\tQA\\r\\n\",\"cca3\":\"QAT\",\"name\":{\"common\":\"\\tQatar\\n\"}," +
                          "\"translations\":[{\"lang\":\"ara\",\"common\":\"\\r\\nقطر\\t\"}]}]";
            var c = Read(json).Find("QA");

            Assert.Equal("QA", c.Code);
            Assert.Equal("Qatar", c.Name);
            Assert.Equal("قطر", c.ArabicName);
        }

        [Fact]
        public void A_country_with_no_name_is_named_by_its_code()
            => Assert.Equal("XK", Read("[{\"cca2\":\"XK\",\"cca3\":\"UNK\"}]").Find("XK").Name);

        [Theory]
        [InlineData("{\"cca3\":\"ARE\"}")]
        [InlineData("{\"cca2\":\"AE\"}")]
        [InlineData("{\"cca2\":\" \",\"cca3\":\"ARE\"}")]
        [InlineData("{\"cca2\":\"AE\",\"cca3\":\"\"}")]
        public void A_country_without_both_codes_is_skipped(string entry)
            => Assert.Equal(0, Read("[" + entry + "]").Count);

        [Fact]
        public void The_first_of_two_countries_with_one_code_is_kept()
        {
            var catalog = Read("[" + Uae + ",{\"cca2\":\"AE\",\"cca3\":\"XXX\"}]");

            Assert.Equal(1, catalog.Count);
            Assert.Equal("ARE", catalog.Find("AE").Key);
        }

        [Fact]
        public void Items_that_are_not_objects_are_skipped()
            => Assert.Equal(1, Read("[1, \"x\", [2], null, " + Uae + "]").Count);

        [Theory]
        [InlineData("{}")]
        [InlineData("\"countries\"")]
        [InlineData("")]
        public void A_file_that_is_not_an_array_is_refused(string json)
            => Assert.Throws<JsonException>(() => Read(json));

        [Fact]
        public void A_null_reader_is_refused()
            => Assert.Throws<ArgumentNullException>(() => CountryCatalog.Read(null));

        [Fact]
        public void The_empty_catalog_knows_no_country()
        {
            Assert.Equal(0, CountryCatalog.Empty.Count);
            Assert.Null(CountryCatalog.Empty.Find("AE"));
        }

        // ── The real asset: every Arab League member the Region list offers resolves (#854) ──

        [Theory]
        [InlineData("EG", "EGY", "Egypt", "مصر")]
        [InlineData("SA", "SAU", "Saudi Arabia", "السعودية")]
        [InlineData("AE", "ARE", "United Arab Emirates", "دولة الإمارات العربية المتحدة")]
        [InlineData("IQ", "IRQ", "Iraq", "العراق")]
        [InlineData("LY", "LBY", "Libya", "ليبيا")]
        [InlineData("JO", "JOR", "Jordan", "الأردن")]
        [InlineData("KW", "KWT", "Kuwait", "الكويت")]
        [InlineData("QA", "QAT", "Qatar", "قطر")]
        [InlineData("BH", "BHR", "Bahrain", "البحرين")]
        [InlineData("OM", "OMN", "Oman", "عمان")]
        [InlineData("YE", "YEM", "Yemen", "اليمن")]
        [InlineData("SD", "SDN", "Sudan", "السودان")]
        [InlineData("TN", "TUN", "Tunisia", "تونس")]
        [InlineData("DZ", "DZA", "Algeria", "الجزائر")]
        [InlineData("MA", "MAR", "Morocco", "المغرب")]
        [InlineData("LB", "LBN", "Lebanon", "لبنان")]
        [InlineData("SY", "SYR", "Syria", "سوريا")]
        [InlineData("PS", "PSE", "Palestine", "فلسطين")]
        [InlineData("MR", "MRT", "Mauritania", "موريتانيا")]
        [InlineData("SO", "SOM", "Somalia", "الصومال")]
        [InlineData("DJ", "DJI", "Djibouti", "جيبوتي")]
        [InlineData("KM", "COM", "Comoros", "جزر القمر")]
        public void The_asset_names_every_Arab_country(string code, string key, string name, string arabic)
        {
            var c = RealAsset.Value.Find(code);

            Assert.NotNull(c);
            Assert.Equal(key, c.Key);
            Assert.Equal(name, c.Name);
            Assert.Equal(arabic, c.ArabicName);
        }

        [Fact]
        public void A_catalog_without_XKX_finds_nothing_for_UNK()
            => Assert.Null(Read("[" + Uae + "]").FindByKey("UNK"));

        [Fact]
        public void A_catalog_whose_Kosovo_entry_uses_UNK_still_finds_it_by_UNK()
        {
            var c = Read("[{\"cca2\":\"XK\",\"cca3\":\"UNK\",\"name\":{\"common\":\"Kosovo\"}}]").FindByKey("UNK");

            Assert.NotNull(c);
            Assert.Equal("XK", c.Code);
            Assert.Equal("UNK", c.Key);
        }

        [Fact]
        public void A_country_with_its_own_UNK_key_keeps_it_alongside_XKX()
        {
            const string xkx = "{\"cca2\":\"XK\",\"cca3\":\"XKX\",\"name\":{\"common\":\"Kosovo\"}}";
            const string unk = "{\"cca2\":\"ZZ\",\"cca3\":\"UNK\",\"name\":{\"common\":\"Other\"}}";

            foreach (string json in new[] { "[" + xkx + "," + unk + "]", "[" + unk + "," + xkx + "]" })
            {
                var catalog = Read(json);

                var byXkx = catalog.FindByKey("XKX");
                Assert.NotNull(byXkx);
                Assert.Equal("XK", byXkx.Code);
                Assert.Equal("XKX", byXkx.Key);

                var byUnk = catalog.FindByKey("UNK");
                Assert.NotNull(byUnk);
                Assert.Equal("ZZ", byUnk.Code);
                Assert.Equal("UNK", byUnk.Key);
            }
        }

        [Fact]
        public void The_asset_names_Kosovo_with_key_XKX()
        {
            var c = RealAsset.Value.Find("XK");

            Assert.NotNull(c);
            Assert.Equal("XK", c.Code);
            Assert.Equal("XKX", c.Key);
            Assert.Equal("Kosovo", c.Name);
        }

        [Theory]
        [InlineData("XKX")]
        [InlineData(" xkx ")]
        [InlineData("UNK")]
        [InlineData(" unk ")]
        public void The_asset_finds_Kosovo_by_XKX_and_by_legacy_UNK(string key)
        {
            var c = RealAsset.Value.FindByKey(key);

            Assert.NotNull(c);
            Assert.Equal("XK", c.Code);
            Assert.Equal("XKX", c.Key);
        }

        [Theory]
        [InlineData("XKX")]
        [InlineData("UNK")]
        public void The_two_letter_lookup_finds_nothing_for_XKX_or_UNK(string code)
            => Assert.Null(RealAsset.Value.Find(code));

        [Fact]
        public void Every_border_code_in_the_asset_is_a_country_cca3_in_the_asset()
        {
            string path = Path.Combine(RepoRoot(), "Assets", ManifestFileName());
            JArray countries = JArray.Parse(File.ReadAllText(path));

            var cca3 = new HashSet<string>(
                countries.OfType<JObject>()
                    .Select(o => (string)o["cca3"])
                    .Where(s => !string.IsNullOrWhiteSpace(s)),
                StringComparer.Ordinal);

            foreach (JObject country in countries.OfType<JObject>())
            {
                if (country["borders"] is JArray borders)
                {
                    foreach (string border in borders.Values<string>())
                        Assert.Contains(border, cca3);
                }
            }
        }

        [Fact]
        public void The_asset_holds_every_country()
            => Assert.Equal(250, RealAsset.Value.Count);

        [Fact]
        public void The_manifest_names_the_asset_by_its_key()
            => Assert.False(string.IsNullOrWhiteSpace(ManifestFileName()));

        // The file the add-in reads is the one assets_map.json names for CountryCatalog.AssetKey, so a move
        // to a new version is tested on the new file, never on an old one left in the repository.
        private static readonly Lazy<CountryCatalog> RealAsset = new Lazy<CountryCatalog>(
            () => CountryCatalog.FromFile(Path.Combine(RepoRoot(), "Assets", ManifestFileName())));

        private static string ManifestFileName()
        {
            var manifest = JsonConvert.DeserializeObject<AssetManifest>(
                File.ReadAllText(Path.Combine(RepoRoot(), "Assets", "assets_map.json")));
            return manifest.Assets.Single(a => a.Key == CountryCatalog.AssetKey).FileName;
        }

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "mbiXaddin.slnx")))
                dir = dir.Parent;
            return dir?.FullName
                ?? throw new InvalidOperationException("Could not locate the repository root (mbiXaddin.slnx).");
        }
    }
}
