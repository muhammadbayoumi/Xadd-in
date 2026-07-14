using System.Linq;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// Verifies the pure facet builders extracted from DataIngestionService (#10). These are the adapters
    /// that feed DecisionFingerprint (defect #5): the risk they guard against is a field being dropped or
    /// wired to the wrong source field, which would silently blind change-detection. Every facet field is
    /// pinned to its source-entity field here. (The canonical hashing itself is covered by
    /// DecisionFingerprintTests; V1/V2 assembly just delegates to it.)
    /// </summary>
    public class IngestionFingerprintTests
    {
        [Fact]
        public void BuildColumnFacets_CopiesEveryFieldFromSchemaRule()
        {
            var rule = new SchemaRuleEntity
            {
                ATTRIBUTE_KEY = "unit_price",
                ORDINAL_POS = 7,
                IS_PK = true,
                IS_MANDATORY = false,
                IS_VISIBLE = true,
                IS_VIRTUAL = false,
                DISPLAY_HEADER = "Unit Price",
                UX_CONFIG_RAW = "{\"w\":80}",
                LOGIC_CONFIG_RAW = "{\"calc\":1}"
            };

            var facet = IngestionFingerprint.BuildColumnFacets(new[] { rule }).Single();

            Assert.Equal("unit_price", facet.AttributeKey);
            Assert.Equal(rule.DATA_TYPE.ToString(), facet.DataType);         // enum → string, value-agnostic
            Assert.Equal(7, facet.OrdinalPos);
            Assert.True(facet.IsPk);
            Assert.False(facet.IsMandatory);
            Assert.True(facet.IsVisible);
            Assert.False(facet.IsVirtual);
            Assert.Equal(rule.LICENSE_TIER.ToString(), facet.LicenseTier);
            Assert.Equal(rule.SEMANTIC_ROLE.ToString(), facet.SemanticRole);
            Assert.Equal("Unit Price", facet.DisplayHeader);
            Assert.Equal("{\"w\":80}", facet.UxConfigRaw);
            Assert.Equal("{\"calc\":1}", facet.LogicConfigRaw);
        }

        [Fact]
        public void BuildColumnFacets_PreservesOrderAndCount()
        {
            var cols = new[]
            {
                new SchemaRuleEntity { ATTRIBUTE_KEY = "a" },
                new SchemaRuleEntity { ATTRIBUTE_KEY = "b" },
                new SchemaRuleEntity { ATTRIBUTE_KEY = "c" }
            };

            var facets = IngestionFingerprint.BuildColumnFacets(cols);

            Assert.Equal(new[] { "a", "b", "c" }, facets.Select(f => f.AttributeKey));
        }

        [Fact]
        public void BuildMapFacets_CopiesEveryFieldFromDataMap()
        {
            var map = new DataMapEntity
            {
                TARGET_ATTRIBUTE_KEY = "unit_price",
                SOURCE_EXPRESSION = "Price (SAR)",
                TRANSFORM_CHAIN = "trim|toNumber"
            };

            var facet = IngestionFingerprint.BuildMapFacets(new[] { map }).Single();

            Assert.Equal("unit_price", facet.TargetAttributeKey);
            Assert.Equal(map.SOURCE_TYPE.ToString(), facet.SourceType);      // enum → string, value-agnostic
            Assert.Equal(map.MATCH_MODE.ToString(), facet.MatchMode);
            Assert.Equal("Price (SAR)", facet.SourceExpression);
            Assert.Equal("trim|toNumber", facet.TransformChain);
        }

        [Fact]
        public void BuildMapFacets_PreservesOrderAndCount()
        {
            var maps = new[]
            {
                new DataMapEntity { TARGET_ATTRIBUTE_KEY = "x" },
                new DataMapEntity { TARGET_ATTRIBUTE_KEY = "y" }
            };

            var facets = IngestionFingerprint.BuildMapFacets(maps);

            Assert.Equal(new[] { "x", "y" }, facets.Select(f => f.TargetAttributeKey));
        }
    }
}
