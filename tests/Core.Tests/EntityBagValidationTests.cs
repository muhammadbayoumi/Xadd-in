using System.Linq;
using Xunit;
using mbiXaddin.Core.Configuration;
using mbiXaddin.Core.Entities;

namespace Core.Tests
{
    /// <summary>
    /// D4b/D2: every entity's Validate() must cover its JSON config bags via ConfigValidator, so the
    /// fetch-time KeepRowsWithoutCriticalFindings surfaces malformed bags, silent key typos and out-of-range
    /// values as persistent alerts. These tests drive Validate() end-to-end per entity.
    /// </summary>
    public class EntityBagValidationTests
    {
        // ── TableDefinitionEntity ────────────────────────────────────

        private static TableDefinitionEntity Definition() =>
            new TableDefinitionEntity { ENTITY_KEY = "T_X", DISPLAY_NAME = "X" };

        [Fact]
        public void Definition_malformed_UX_CONFIG_is_flagged()
        {
            var e = Definition();
            e.UX_CONFIG_RAW = "{\"AutoFitColumns\":TRUE}";   // uppercase boolean — the real incident

            Assert.Contains(e.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson && r.FieldName == "UX_CONFIG");
        }

        [Fact]
        public void Definition_typo_key_in_EXPORT_CONFIG_is_flagged_with_suggestion()
        {
            var e = Definition();
            e.EXPORT_CONFIG_RAW = "{\"FotterText\":\"x\"}";

            var finding = e.Validate().Single(r => r.ErrorCode == ConfigValidator.CodeUnknownKey);
            Assert.Equal("EXPORT_CONFIG.FotterText", finding.FieldName);
            Assert.Contains("FooterText", finding.Message);
        }

        [Fact]
        public void Definition_bad_banner_style_is_flagged()
        {
            var e = Definition();
            e.EXPORT_CONFIG_RAW = "{\"HeaderText\":\"t\",\"HeaderStyle\":\"Marketng\"}";

            var finding = e.Validate().Single(r => r.ErrorCode == ConfigValidator.CodeInvalidValue);
            Assert.Equal("EXPORT_CONFIG.HeaderStyle", finding.FieldName);
            Assert.Contains("Marketing", finding.Message);   // suggestion
        }

        [Fact]
        public void Definition_bad_Direction_is_flagged_even_before_resolution()
        {
            var e = Definition();
            e.UX_CONFIG_RAW = "{\"Direction\":\"RTLL\"}";   // resolver has NOT run — raw fallback must catch it

            Assert.Contains(e.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidValue && r.FieldName == "UX_CONFIG.Direction");
        }

        [Fact]
        public void Definition_valid_bags_produce_no_bag_findings()
        {
            var e = Definition();
            e.UX_CONFIG_RAW = "{\"Direction\":\"RTL\",\"TabColor\":\"#4472C4\"}";
            e.EXPORT_CONFIG_RAW = "{\"FooterText\":\"src\",\"FooterStyle\":\"Note\"}";

            Assert.DoesNotContain(e.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson ||
                r.ErrorCode == ConfigValidator.CodeUnknownKey ||
                r.ErrorCode == ConfigValidator.CodeInvalidValue ||
                r.ErrorCode == ConfigValidator.CodeInvalidColor);
        }

        // ── SchemaRuleEntity ─────────────────────────────────────────

        [Fact]
        public void Column_malformed_LOGIC_CONFIG_is_flagged()
        {
            var c = new SchemaRuleEntity
            {
                ENTITY_KEY = "T_X",
                ATTRIBUTE_KEY = "PRICE",
                DISPLAY_HEADER = "Price",
                LOGIC_CONFIG_RAW = "{\"Formula\":}"
            };

            Assert.Contains(c.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson && r.FieldName == "LOGIC_CONFIG");
        }

        // ── DataSourceEntity ─────────────────────────────────────────

        [Fact]
        public void Source_malformed_CONTEXT_PROPS_is_flagged()
        {
            var s = new DataSourceEntity
            {
                SOURCE_KEY = "S_X",
                TARGET_ENTITY_KEY = "T_X",
                PROFILE_KEY = "P",
                SOURCE_URI = "https://docs.google.com/x?output=tsv&gid=1",
                DISPLAY_LABEL = "L",
                CONTEXT_PROPS_RAW = "{\"SourceType\":GoogleSheetTsv}"   // missing quotes
            };

            Assert.Contains(s.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson && r.FieldName == "CONTEXT_PROPS");
        }

        // ── DataMapEntity ────────────────────────────────────────────

        private static DataMapEntity Map(string processConfigRaw = null) =>
            new DataMapEntity
            {
                PROFILE_KEY = "P",
                TARGET_ATTRIBUTE_KEY = "PRICE",
                SOURCE_EXPRESSION = "Price",
                PROCESS_CONFIG_RAW = processConfigRaw
            };

        [Fact]
        public void Map_malformed_PROCESS_CONFIG_is_flagged()
        {
            var m = Map("{\"NullStrategy\":\"Skip\",}extra");

            Assert.Contains(m.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson && r.FieldName == "PROCESS_CONFIG");
        }

        [Fact]
        public void Map_unknown_row_filter_operator_is_flagged_with_suggestion()
        {
            var m = Map("{\"RowFilter\":\"CONTAINZ:active\"}");

            var finding = m.Validate().Single(r => r.ErrorCode == ConfigValidator.CodeInvalidValue);
            Assert.Equal("PROCESS_CONFIG.RowFilter", finding.FieldName);
            Assert.Contains("every row is kept", finding.Message);   // the silent consequence is stated
            Assert.Contains("CONTAINS", finding.Message);            // suggestion
        }

        [Theory]
        [InlineData("{\"RowFilter\":\"GT:0\"}")]
        [InlineData("{\"RowFilter\":\"not_empty\"}")]       // case-insensitive, no value part
        [InlineData("{\"RowFilter\":\"IN:EG,SA,AE\"}")]
        public void Map_valid_row_filter_passes(string raw)
        {
            Assert.DoesNotContain(Map(raw).Validate(), r => r.ErrorCode == ConfigValidator.CodeInvalidValue);
        }

        [Fact]
        public void Map_bad_strategy_is_flagged()
        {
            var m = Map("{\"NullStrategy\":\"Skipp\"}");

            var finding = m.Validate().Single(r => r.ErrorCode == ConfigValidator.CodeInvalidValue);
            Assert.Equal("PROCESS_CONFIG.NullStrategy", finding.FieldName);
            Assert.Contains("Skip", finding.Message);   // suggestion
        }

        [Fact]
        public void Map_UseDefault_without_DefaultValue_warns()
        {
            var m = Map("{\"NullStrategy\":\"UseDefault\"}");

            Assert.Contains(m.Validate(), r => r.FieldName == "PROCESS_CONFIG.DefaultValue");
        }

        [Fact]
        public void Map_UseDefault_with_DefaultValue_is_clean()
        {
            var m = Map("{\"NullStrategy\":\"UseDefault\",\"DefaultValue\":\"0\"}");

            Assert.DoesNotContain(m.Validate(), r => r.FieldName == "PROCESS_CONFIG.DefaultValue");
        }

        // ── ExportViewEntity ─────────────────────────────────────────

        private static ExportViewEntity View() =>
            new ExportViewEntity { VIEW_KEY = "V_X", ENTITY_KEY = "T_X", LABEL = "L" };

        [Fact]
        public void View_malformed_VIEW_CONFIG_is_flagged()
        {
            var v = View();
            v.VIEW_CONFIG_RAW = "{\"HeaderText\":\"missing quote}";

            Assert.Contains(v.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson && r.FieldName == "VIEW_CONFIG");
        }

        [Fact]
        public void View_typo_key_in_VIEW_CONFIG_is_flagged()
        {
            var v = View();
            v.VIEW_CONFIG_RAW = "{\"LinkedEntitis\":\"T_A\"}";

            var finding = v.Validate().Single(r => r.ErrorCode == ConfigValidator.CodeUnknownKey);
            Assert.Contains("LinkedEntities", finding.Message);   // suggestion
        }

        [Fact]
        public void View_valid_config_produces_no_bag_findings()
        {
            var v = View();
            v.VIEW_CONFIG_RAW = "{\"HeaderText\":\"t\",\"HeaderStyle\":\"TableHeader\",\"LinkedEntities\":\"T_A|V_B\"}";

            Assert.DoesNotContain(v.Validate(), r =>
                r.ErrorCode == ConfigValidator.CodeInvalidJson ||
                r.ErrorCode == ConfigValidator.CodeUnknownKey ||
                r.ErrorCode == ConfigValidator.CodeInvalidValue);
        }
    }
}
