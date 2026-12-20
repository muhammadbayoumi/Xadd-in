using System.Linq;
using Newtonsoft.Json;
using Xunit;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// Exhaustive tests for the reflection-based TSV parser extracted from MetadataOrchestrator (#10). The
    /// safety-critical property: a bad enum value is RECORDED as an error and the property keeps its declared
    /// default — never coerced to enum value 0 (which for STORAGE_STRATEGY would be ReplaceAll = delete-all).
    /// </summary>
    public class TsvParserTests
    {
        // 0 == ReplaceAll on purpose: the "dangerous default" the parser must NOT fall back to.
        private enum Strat { ReplaceAll, MergeUpsert, Append }

        private sealed class Row
        {
            [JsonProperty("id")] public int Id { get; set; }
            [JsonProperty("name")] public string Name { get; set; }
            [JsonProperty("active")] public bool Active { get; set; } = true;      // default true
            [JsonProperty("price")] public decimal Price { get; set; }
            [JsonProperty("strategy")] public Strat Strategy { get; set; } = Strat.MergeUpsert; // safe default
            [JsonIgnore] public string Ignored { get; set; }
        }

        [Fact]
        public void Parse_MapsHeadersToProperties_AndConvertsTypes()
        {
            var tsv = "id\tname\tactive\tprice\tstrategy\n7\tAlpha\tno\t12.5\tAppend";
            var r = TsvParser.Parse<Row>(tsv);

            var row = Assert.Single(r.Valid);
            Assert.Equal(7, row.Id);
            Assert.Equal("Alpha", row.Name);
            Assert.False(row.Active);                 // "no" → false via SmartConverter
            Assert.Equal(12.5m, row.Price);
            Assert.Equal(Strat.Append, row.Strategy);
            Assert.Empty(r.Errors);
        }

        [Fact]
        public void Parse_EnumAlias_IsNormalized()
        {
            var r = TsvParser.Parse<Row>("strategy\nUPSERT");   // alias → MergeUpsert
            Assert.Equal(Strat.MergeUpsert, r.Valid.Single().Strategy);
        }

        [Fact]
        public void Parse_InvalidEnum_RecordsError_AndKeepsSafeDefault_NotValueZero()
        {
            var r = TsvParser.Parse<Row>("strategy\nBOGUS");

            var row = Assert.Single(r.Valid);
            Assert.Equal(Strat.MergeUpsert, row.Strategy);      // declared default preserved
            Assert.NotEqual(Strat.ReplaceAll, row.Strategy);    // NOT the dangerous enum-0 fallback
            Assert.Contains(r.Errors, e => e.RawValue == "BOGUS");
        }

        [Fact]
        public void Parse_JsonIgnoreProperty_IsNotMapped()
        {
            // Paired with a BINDABLE column on purpose. A sheet whose only column is [JsonIgnore] maps
            // nothing at all, and that is now a hard failure — it is indistinguishable from a
            // captive-portal page or the wrong sheet, both of which used to come back as blank rows with
            // no errors (see TsvParserMarkupTests). This keeps the assertion this test exists for —
            // JsonIgnore does not bind — while testing it on input that is otherwise valid data.
            var r = TsvParser.Parse<Row>("id\tIgnored\n3\tshould-not-bind");

            var row = r.Valid.Single();
            Assert.Null(row.Ignored);
            Assert.Equal(3, row.Id);       // the rest of the row still bound normally
            Assert.False(r.FetchFailed);
        }

        [Fact]
        public void Parse_UnknownHeader_IsIgnored_AndReported()
        {
            var r = TsvParser.Parse<Row>("id\tnope\n3\tjunk");
            var row = r.Valid.Single();
            Assert.Equal(3, row.Id);   // known header bound, unknown "nope" ignored
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgColumnUnknown && e.RawValue == "nope");
            Assert.DoesNotContain(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid);
        }

        [Fact]
        public void Parse_UnrecognizedBool_KeepsDefaultTrue_AndIsRecorded()
        {
            var r = TsvParser.Parse<Row>("active\nmaybe");   // not a bool → default true, and said so (#701)
            Assert.True(r.Valid.Single().Active);
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid && e.RawValue == "maybe");
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("id\tname")]   // header only, no data rows
        public void Parse_EmptyOrHeaderOnly_ReturnsNoRows(string tsv)
        {
            var r = TsvParser.Parse<Row>(tsv);
            Assert.Empty(r.Valid);
        }

        [Fact]
        public void Parse_BlankDataLines_AreSkipped()
        {
            var r = TsvParser.Parse<Row>("id\n1\n\n   \n2");
            Assert.Equal(new[] { 1, 2 }, r.Valid.Select(x => x.Id));
        }

        // ── DRY consolidation (#10): primitive conversion now delegates to SmartConverter.ChangeType, so the
        //    metadata path inherits the data path's LENIENT numeric normalization (thousands separators etc.).
        //    These pin that intentional behaviour change; the enum safety above is unaffected. ──

        [Fact]
        public void Parse_LenientInt_AcceptsThousandsSeparator()
        {
            var r = TsvParser.Parse<Row>("id\n1,000");
            Assert.Equal(1000, r.Valid.Single().Id);   // was null (default 0) before the shared converter
        }

        [Fact]
        public void Parse_LenientDecimal_AcceptsThousandsSeparator()
        {
            var r = TsvParser.Parse<Row>("price\n1,234.50");
            Assert.Equal(1234.50m, r.Valid.Single().Price);
        }

        [Fact]
        public void Parse_PlainNumbers_StillParse()
        {
            var r = TsvParser.Parse<Row>("id\tprice\n42\t9.99");
            var row = r.Valid.Single();
            Assert.Equal(42, row.Id);
            Assert.Equal(9.99m, row.Price);
        }

        // BUSINESS_DOMAIN names the module a table belongs to (owner, 2026-12-17, #679). The sheet may write
        // the module's name in any case; a retired value is recorded as an error and leaves the domain unset.
        [Theory]
        [InlineData("RateX", mbiXaddin.Core.Entities.BusinessDomain.RateX)]
        [InlineData("RATEX", mbiXaddin.Core.Entities.BusinessDomain.RateX)]
        [InlineData("StationX", mbiXaddin.Core.Entities.BusinessDomain.StationX)]
        [InlineData("RebarX", mbiXaddin.Core.Entities.BusinessDomain.RebarX)]
        [InlineData("Repository", mbiXaddin.Core.Entities.BusinessDomain.Repository)]
        [InlineData("xtable", mbiXaddin.Core.Entities.BusinessDomain.XTable)]
        public void Parse_BusinessDomain_ReadsTheModuleName(string raw, mbiXaddin.Core.Entities.BusinessDomain expected)
        {
            var r = TsvParser.Parse<mbiXaddin.Core.Entities.TableDefinitionEntity>(
                "ENTITY_KEY\tBUSINESS_DOMAIN\nT_UNITS\t" + raw);

            Assert.Equal(expected, r.Valid.Single().BUSINESS_DOMAIN);
            // The two-column header misses the tab's other columns (reported); no cell is refused.
            Assert.DoesNotContain(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid);
        }

        [Fact]
        public void Parse_BusinessDomain_RetiredValue_IsRecorded_AndLeftUnset()
        {
            var r = TsvParser.Parse<mbiXaddin.Core.Entities.TableDefinitionEntity>(
                "ENTITY_KEY\tBUSINESS_DOMAIN\nT_UNITS\tMATERIAL");

            Assert.Null(r.Valid.Single().BUSINESS_DOMAIN);
            Assert.Contains(r.Errors, e => e.RawValue == "MATERIAL");
        }

        // ENTITY_TYPE has four kinds; the names written before them are read from the sheet too (#829, #833).
        // The 13 names, each with the kind it reads as, are listed once: EntityTypeNamesTests.Names.
        [Theory]
        [MemberData(nameof(EntityTypeNamesTests.Names), MemberType = typeof(EntityTypeNamesTests))]
        public void EntityType_EachKindAndOldNameFromTheSheet(string name, mbiXaddin.Core.Entities.EntityType expected)
        {
            var r = TsvParser.Parse<mbiXaddin.Core.Entities.TableDefinitionEntity>(
                "ENTITY_KEY\tDISPLAY_NAME\tENTITY_TYPE\nT_A\tA\t" + name);

            Assert.Equal(expected, r.Valid.Single().ENTITY_TYPE);
            // The three-column header misses the tab's other columns (reported); no cell is refused.
            Assert.DoesNotContain(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid);
        }

        [Theory]
        [InlineData("COSTT")]
        [InlineData("0")]
        [InlineData("COST, REF")]
        public void EntityType_UnknownNameFromTheSheetIsRefused(string name)
        {
            var r = TsvParser.Parse<mbiXaddin.Core.Entities.TableDefinitionEntity>(
                "ENTITY_KEY\tDISPLAY_NAME\tENTITY_TYPE\nT_A\tA\t" + name);

            Assert.Null(r.Valid.Single().ENTITY_TYPE);
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid && e.RawValue == name);
        }

        [Fact]
        public void OldTypeNameIsRefusedInAnotherEnumColumn()
        {
            // The old names are read for ENTITY_TYPE only: no other enum column takes them.
            var r = TsvParser.Parse<mbiXaddin.Core.Entities.TableDefinitionEntity>(
                "ENTITY_KEY\tDISPLAY_NAME\tSTORAGE_STRATEGY\nT_A\tA\tCOST");

            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid && e.RawValue == "COST");
            Assert.Equal(new mbiXaddin.Core.Entities.TableDefinitionEntity().STORAGE_STRATEGY,
                r.Valid.Single().STORAGE_STRATEGY);
        }
    }
}
