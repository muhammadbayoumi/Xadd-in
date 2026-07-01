using Xunit;
using Newtonsoft.Json;
using mbiXaddin.Core.Entities;

namespace Core.Tests
{
    /// <summary>
    /// Tests the simplified LinkedEntities syntax: a compact "Entity|View, Entity, ..." string in
    /// addition to the original array-of-objects form, both parsing to the same List&lt;LinkedEntityRef&gt;.
    /// </summary>
    public class LinkedEntitiesTests
    {
        // ── ParseOne ──────────────────────────────────────────────

        [Fact]
        public void ParseOne_entity_only_is_full_table()
        {
            var r = LinkedEntityRef.ParseOne("T_UNITS");
            Assert.Equal("T_UNITS", r.EntityKey);
            Assert.Null(r.ViewKey);
            Assert.False(r.HasView);
        }

        [Fact]
        public void ParseOne_entity_and_view()
        {
            var r = LinkedEntityRef.ParseOne("  T_UNITS | METRIC  ");   // trimmed
            Assert.Equal("T_UNITS", r.EntityKey);
            Assert.Equal("METRIC", r.ViewKey);
            Assert.True(r.HasView);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("|V_ONLY")]   // no entity part
        public void ParseOne_blank_entity_is_null(string entry) =>
            Assert.Null(LinkedEntityRef.ParseOne(entry));

        // ── ParseCompactList ──────────────────────────────────────

        [Fact]
        public void ParseCompactList_multiple_mixed()
        {
            var list = LinkedEntityRef.ParseCompactList("T_A|V1, T_B, T_C|V3");
            Assert.Equal(3, list.Count);
            Assert.Equal("V1", list[0].ViewKey);
            Assert.Null(list[1].ViewKey);
            Assert.Equal("T_C", list[2].EntityKey);
            Assert.Equal("V3", list[2].ViewKey);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ParseCompactList_blank_is_empty(string s) =>
            Assert.Empty(LinkedEntityRef.ParseCompactList(s));

        [Fact]
        public void ParseCompactList_accepts_semicolons()
        {
            var list = LinkedEntityRef.ParseCompactList("T_A; T_B|V");
            Assert.Equal(2, list.Count);
        }

        // ── ExportConfig deserialization (converter) ──────────────

        [Fact]
        public void Deserialize_compact_string_form()
        {
            var cfg = JsonConvert.DeserializeObject<ExportConfig>(
                "{\"LinkedEntities\":\"T_UNITS|METRIC, T_RATES\"}");

            Assert.True(cfg.HasLinkedEntities);
            Assert.Equal(2, cfg.LinkedEntities.Count);
            Assert.Equal("T_UNITS", cfg.LinkedEntities[0].EntityKey);
            Assert.Equal("METRIC", cfg.LinkedEntities[0].ViewKey);
            Assert.Null(cfg.LinkedEntities[1].ViewKey);
        }

        [Fact]
        public void Deserialize_compact_single_full_table()
        {
            var cfg = JsonConvert.DeserializeObject<ExportConfig>("{\"LinkedEntities\":\"T_UNITS\"}");
            var link = Assert.Single(cfg.LinkedEntities);
            Assert.Equal("T_UNITS", link.EntityKey);
            Assert.Null(link.ViewKey);
        }

        [Fact]
        public void Deserialize_array_form_still_works()
        {
            var cfg = JsonConvert.DeserializeObject<ExportConfig>(
                "{\"LinkedEntities\":[{\"EntityKey\":\"T_UNITS\",\"ViewKey\":\"METRIC\"},{\"EntityKey\":\"T_RATES\"}]}");

            Assert.Equal(2, cfg.LinkedEntities.Count);
            Assert.Equal("METRIC", cfg.LinkedEntities[0].ViewKey);
            Assert.Null(cfg.LinkedEntities[1].ViewKey);
        }

        [Fact]
        public void Deserialize_array_of_compact_strings()
        {
            var cfg = JsonConvert.DeserializeObject<ExportConfig>(
                "{\"LinkedEntities\":[\"T_UNITS|METRIC\",\"T_RATES\"]}");

            Assert.Equal(2, cfg.LinkedEntities.Count);
            Assert.Equal("METRIC", cfg.LinkedEntities[0].ViewKey);
        }

        [Fact]
        public void Deserialize_absent_linked_entities_is_null()
        {
            var cfg = JsonConvert.DeserializeObject<ExportConfig>("{\"FooterText\":\"x\"}");
            Assert.False(cfg.HasLinkedEntities);
        }
    }
}
