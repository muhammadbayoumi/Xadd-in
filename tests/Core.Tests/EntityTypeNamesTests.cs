using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Validation;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// #829: ENTITY_TYPE has four kinds (PRICE_LIST, CONVERSION, DOCUMENT_LIBRARY, REFERENCE). The local
    /// cache, as JSON, and the config sheet (TsvParserTests) both read through EntityTypeNames.TryRead, and
    /// both refuse the nine names that came before the four kinds.
    /// </summary>
    public class EntityTypeNamesTests
    {
        /// <summary>The four kinds, each with the kind it reads as.</summary>
        public static TheoryData<string, EntityType> Names => new TheoryData<string, EntityType>
        {
            { "PRICE_LIST", EntityType.PRICE_LIST },
            { "CONVERSION", EntityType.CONVERSION },
            { "DOCUMENT_LIBRARY", EntityType.DOCUMENT_LIBRARY },
            { "REFERENCE", EntityType.REFERENCE }
        };

        /// <summary>The nine names that came before the four kinds (#829). None is read any more.</summary>
        public static TheoryData<string> OldNames => new TheoryData<string>
        {
            "COST", "COST_ENG", "LIBRARY", "REF", "SYSTEM", "ASSEMBLY", "PERF", "COMP", "AUDIT"
        };

        // A cached row as MetadataOrchestrator.ReadEntities hands it to the entity: one JObject of the row's columns.
        private static JObject CachedRow(JToken entityType) =>
            new JObject { ["ENTITY_KEY"] = "T_A", ["ENTITY_TYPE"] = entityType };

        private static TableDefinitionEntity ReadBack(JObject row) => row.ToObject<TableDefinitionEntity>();

        [Fact]
        public void EntityType_HasExactlyTheFourKinds()
        {
            Assert.Equal(
                new[] { "PRICE_LIST", "CONVERSION", "DOCUMENT_LIBRARY", "REFERENCE" },
                Enum.GetNames(typeof(EntityType)));
        }

        [Theory]
        [InlineData("price_list", EntityType.PRICE_LIST)]
        [InlineData("Reference", EntityType.REFERENCE)]
        [InlineData("  document_library  ", EntityType.DOCUMENT_LIBRARY)]
        [InlineData("conversion", EntityType.CONVERSION)]
        public void TryRead_IgnoresLetterCaseAndOuterSpaces(string raw, EntityType expected)
        {
            Assert.True(EntityTypeNames.TryRead(raw, out var kind));
            Assert.Equal(expected, kind);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("COSTT")]
        [InlineData("PRICELIST")]
        [InlineData("0")]
        [InlineData("3")]
        [InlineData("-1")]
        [InlineData("+1")]
        [InlineData("COST, REF")]
        public void TryRead_RefusesBlankNumbersListsAndUnknownNames(string raw)
        {
            Assert.False(EntityTypeNames.TryRead(raw, out _));
        }

        [Theory]
        [MemberData(nameof(OldNames))]
        public void TryRead_RefusesEachOldName(string name)
        {
            Assert.False(EntityTypeNames.TryRead(name, out _));
            Assert.False(EntityTypeNames.TryRead(name.ToLowerInvariant(), out _));
        }

        [Theory]
        [MemberData(nameof(Names))]
        public void Json_ReadsEachKind(string name, EntityType expected)
        {
            var def = ReadBack(CachedRow(name));

            Assert.Equal(expected, def.ENTITY_TYPE);
        }

        [Fact]
        public void Json_ReadsBlankAsNoType()
        {
            Assert.Null(ReadBack(CachedRow("")).ENTITY_TYPE);
            Assert.Null(ReadBack(CachedRow("   ")).ENTITY_TYPE);
            Assert.Null(ReadBack(CachedRow(JValue.CreateNull())).ENTITY_TYPE);
            Assert.Null(ReadBack(new JObject { ["ENTITY_KEY"] = "T_A" }).ENTITY_TYPE);
        }

        [Fact]
        public void Json_RefusesUnknownNameAndNumber()
        {
            Assert.Throws<JsonSerializationException>(() => ReadBack(CachedRow("COSTT")));
            Assert.Throws<JsonSerializationException>(() => ReadBack(CachedRow(new JValue(0))));
            Assert.Throws<JsonSerializationException>(() => ReadBack(CachedRow("COST, REF")));
        }

        [Theory]
        [MemberData(nameof(OldNames))]
        public void Json_RefusesEachOldName(string name)
        {
            Assert.Throws<JsonSerializationException>(() => ReadBack(CachedRow(name)));
        }

        [Fact]
        public void Json_WritesTheKindsName()
        {
            string json = JsonConvert.SerializeObject(
                new TableDefinitionEntity { ENTITY_KEY = "T_A", ENTITY_TYPE = EntityType.DOCUMENT_LIBRARY });

            Assert.Contains("\"ENTITY_TYPE\":\"DOCUMENT_LIBRARY\"", json);
            Assert.Equal(EntityType.DOCUMENT_LIBRARY,
                JsonConvert.DeserializeObject<TableDefinitionEntity>(json).ENTITY_TYPE);
        }

        // No check changes what it does (#829): the kind only says which of the three runs.
        [Theory]
        [InlineData(EntityType.PRICE_LIST)]
        [InlineData(EntityType.CONVERSION)]
        [InlineData(EntityType.DOCUMENT_LIBRARY)]
        [InlineData(EntityType.REFERENCE)]
        [InlineData(null)]
        public void Kind_DecidesWhichTableChecksRun(EntityType? kind)
        {
            // One column with no role and no primary key: each check that runs has something to report.
            var def = new TableDefinitionEntity
            {
                ENTITY_KEY = "T_A", DISPLAY_NAME = "A", ENTITY_TYPE = kind, IS_ACTIVE = true
            };
            var cols = new List<SchemaRuleEntity>
            {
                new SchemaRuleEntity { ATTRIBUTE_KEY = "NAME", ORDINAL_POS = 1 }
            };
            var ctx = new TableMetadataContext(def, cols, new List<DataSourceEntity>(), maps: null, views: null);

            var messages = ctx.ValidateCompleteness().Results.Select(r => r.Message).ToList();

            Assert.Equal(kind == EntityType.PRICE_LIST, messages.Any(m => m.Contains("SEMANTIC_ROLE=PRICE")));
            Assert.Equal(kind == EntityType.CONVERSION, messages.Any(m => m.Contains("SEMANTIC_ROLE='CONV_SOURCE'")));
            Assert.Equal(kind == EntityType.DOCUMENT_LIBRARY, messages.Any(m => m.Contains("no MENU_KEY column")));
            Assert.Equal(kind == EntityType.PRICE_LIST, def.IsCostRelated);
            Assert.Equal(kind == EntityType.CONVERSION, def.IsConversionTable);
        }

        // A row with no ENTITY_TYPE is read as a reference table, and its warning names each kind (#1071).
        [Fact]
        public void NoType_WarnsAndNamesEachKind()
        {
            var entity = new TableDefinitionEntity { ENTITY_KEY = "T_A", DISPLAY_NAME = "A", ENTITY_TYPE = null };

            var finding = Assert.Single(
                entity.Validate(), r => r.FieldName == nameof(TableDefinitionEntity.ENTITY_TYPE));

            Assert.Equal(ValidationSeverity.Warning, finding.Severity);
            Assert.Contains("has no ENTITY_TYPE", finding.Message);
            // Each name is read from the enum, so a new kind is named without this test changing.
            foreach (var name in Enum.GetNames(typeof(EntityType)))
                Assert.Contains(name, finding.Message);
        }

        [Theory]
        [InlineData(EntityType.PRICE_LIST)]
        [InlineData(EntityType.CONVERSION)]
        [InlineData(EntityType.DOCUMENT_LIBRARY)]
        [InlineData(EntityType.REFERENCE)]
        public void AnyType_GivesNoTypeWarning(EntityType kind)
        {
            var entity = new TableDefinitionEntity { ENTITY_KEY = "T_A", DISPLAY_NAME = "A", ENTITY_TYPE = kind };

            Assert.DoesNotContain(
                entity.Validate(), r => r.FieldName == nameof(TableDefinitionEntity.ENTITY_TYPE));
        }
    }
}
