using System.Linq;
using Newtonsoft.Json;
using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// The config sheet mistakes the parser used to let through without a word (#701, part C1 of #706).
    /// Each one is now a FetchRowError with its code, or, for a missing key column, a failed fetch.
    /// </summary>
    public class TsvParserFindingTests
    {
        private enum Strat { ReplaceAll, MergeUpsert, Append }

        private sealed class KeyedRow
        {
            [ConfigKey, JsonProperty("ENTITY_KEY")] public string Key { get; set; }
            [JsonProperty("IS_ACTIVE")] public bool Active { get; set; } = true;
            [JsonProperty("ORDER")] public int Order { get; set; }
            [JsonProperty("STRATEGY")] public Strat Strategy { get; set; } = Strat.MergeUpsert;
        }

        private const string Header = "ENTITY_KEY\tIS_ACTIVE\tORDER\tSTRATEGY";

        private static FetchResult<KeyedRow> Parse(params string[] rows) =>
            TsvParser.Parse<KeyedRow>(Header + "\n" + string.Join("\n", rows));

        // ── 1. A value that does not convert ──

        [Theory]
        [InlineData("0")]
        [InlineData("2")]
        [InlineData("-1")]
        [InlineData("-0")]   // Enum.Parse reads it as 0 = ReplaceAll; only the sign check refuses it
        [InlineData("+1")]   // Enum.Parse reads it as 1 = MergeUpsert, a defined value
        public void An_enum_written_as_a_number_is_refused_and_keeps_its_default(string raw)
        {
            var r = Parse("T_A\tTRUE\t1\t" + raw);

            Assert.Equal(Strat.MergeUpsert, r.Valid.Single().Strategy);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgValueInvalid, e.Code);
            Assert.Equal(raw, e.RawValue);
        }

        [Fact]
        public void Storage_strategy_zero_does_not_become_replace_all()
        {
            var r = TsvParser.Parse<TableDefinitionEntity>("ENTITY_KEY\tSTORAGE_STRATEGY\nT_A\t0");

            Assert.NotEqual(UpdateStrategy.ReplaceAll, r.Valid.Single().STORAGE_STRATEGY);
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgValueInvalid && e.RawValue == "0");
        }

        [Fact]
        public void An_enum_comma_list_is_refused()
        {
            // 0 | 2 = Append, a defined value: only the comma check refuses it.
            var r = Parse("T_A\tTRUE\t1\tReplaceAll, Append");
            Assert.Equal(Strat.MergeUpsert, r.Valid.Single().Strategy);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgValueInvalid, e.Code);
            Assert.Equal("ReplaceAll, Append", e.RawValue);
        }

        [Fact]
        public void A_bool_that_does_not_parse_is_refused_and_named()
        {
            var r = Parse("T_A\tye\t1\tAppend");

            Assert.True(r.Valid.Single().Active);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgValueInvalid, e.Code);
            Assert.Equal(2, e.RowIndex);                              // the sheet row, header = row 1
            Assert.Contains("key 'T_A'", e.Message);
            Assert.Contains("column IS_ACTIVE", e.Message);
            Assert.EndsWith("(CFG_VALUE_INVALID)", e.Message);
        }

        [Theory]
        [InlineData("first")]
        [InlineData("5 rows")]        // SmartConverter would strip the letters: 5
        [InlineData("v2")]
        [InlineData("1.6")]           // SmartConverter would round: 2
        [InlineData("1e5")]
        [InlineData("99999999999")]   // SmartConverter throws on the overflow, which used to drop the row
        public void An_int_that_is_not_a_whole_number_is_refused_and_the_row_still_loads(string raw)
        {
            var r = Parse("T_A\tTRUE\t" + raw + "\tAppend");

            var row = Assert.Single(r.Valid);
            Assert.Equal("T_A", row.Key);
            Assert.Equal(0, row.Order);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgValueInvalid, e.Code);
            Assert.Contains("column ORDER", e.Message);
        }

        [Theory]
        [InlineData("42", 42)]
        [InlineData("1,000", 1000)]
        [InlineData("-3", -3)]
        [InlineData("\u0664\u0662", 42)]   // Arabic-Indic digits
        public void A_whole_number_reads(string raw, int expected)
        {
            var r = Parse("T_A\tTRUE\t" + raw + "\tAppend");
            Assert.Equal(expected, r.Valid.Single().Order);
            Assert.Empty(r.Errors);
        }

        [Theory]
        [InlineData("yes", true)]
        [InlineData("y", true)]
        [InlineData("1", true)]
        [InlineData("نعم", true)]
        [InlineData("TRUE", true)]
        [InlineData("no", false)]
        [InlineData("لا", false)]
        [InlineData("FALSE", false)]
        public void The_accepted_yes_no_words_still_read(string raw, bool expected)
        {
            var r = Parse("T_A\t" + raw + "\t1\tAppend");
            Assert.Equal(expected, r.Valid.Single().Active);
            Assert.Empty(r.Errors);
        }

        // ── 2. A missing or renamed header ──

        [Fact]
        public void A_missing_key_column_fails_the_fetch()
        {
            var r = TsvParser.Parse<KeyedRow>("ENTITYKEY\tIS_ACTIVE\tORDER\tSTRATEGY\nT_A\tTRUE\t1\tAppend");

            Assert.True(r.FetchFailed);
            Assert.Empty(r.Valid);
            Assert.Contains("ENTITY_KEY", r.FailReason);
            Assert.EndsWith("(CFG_KEY_COLUMN_MISSING)", r.FailReason);
        }

        [Fact]
        public void Another_missing_column_is_a_finding_and_the_rows_still_load()
        {
            var r = TsvParser.Parse<KeyedRow>("ENTITY_KEY\tIS_ACTIVE\tSTRATEGY\nT_A\tTRUE\tAppend");

            Assert.False(r.FetchFailed);
            Assert.Single(r.Valid);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgColumnMissing, e.Code);
            Assert.Contains("ORDER", e.Message);
        }

        // ── 3. A duplicate header, or an extra column ──

        [Fact]
        public void A_duplicate_header_is_a_finding_and_the_first_column_is_read()
        {
            var r = TsvParser.Parse<KeyedRow>(Header + "\tORDER\nT_A\tTRUE\t1\tAppend\t9");

            Assert.Equal(1, r.Valid.Single().Order);
            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgColumnDuplicate, e.Code);
            Assert.Equal(1, e.RowIndex);
        }

        [Fact]
        public void An_extra_column_is_a_finding_and_a_blank_header_is_not()
        {
            var r = TsvParser.Parse<KeyedRow>(Header + "\tNote\t\nT_A\tTRUE\t1\tAppend\tx\t");

            var e = Assert.Single(r.Errors);
            Assert.Equal(FindingCodes.CfgColumnUnknown, e.Code);
            Assert.Equal("Note", e.RawValue);
        }

        [Fact]
        public void Header_findings_are_reported_on_every_parse()
        {
            // The header layout is cached; its findings must still reach each fetch's result.
            string tsv = Header + "\tNote\nT_A\tTRUE\t1\tAppend\tx";
            TsvParser.Parse<KeyedRow>(tsv);
            Assert.Single(TsvParser.Parse<KeyedRow>(tsv).Errors);
        }

        // ── 4. A sheet error value ──

        [Theory]
        [InlineData("#REF!")]
        [InlineData("#N/A")]
        [InlineData("#VALUE!")]
        [InlineData("#DIV/0!")]
        [InlineData("#NAME?")]
        public void A_sheet_error_in_a_cell_is_a_finding_and_reads_as_empty(string raw)
        {
            var r = TsvParser.Parse<KeyedRow>(Header + "\nT_A\t" + raw + "\t1\tAppend\n" + raw + "\tTRUE\t1\tAppend");

            Assert.True(r.Valid[0].Active);           // the default, not a refusal of the text
            Assert.Null(r.Valid[1].Key);              // a key cell is never "#REF!"
            Assert.Equal(2, r.Errors.Count);
            Assert.All(r.Errors, e => Assert.Equal(FindingCodes.CfgCellError, e.Code));
        }

        // ── 5. A line break inside a cell ──

        [Fact]
        public void A_row_split_by_a_line_break_is_reported()
        {
            // The published TSV writes a line break inside a cell as a space, so this shape means a
            // damaged response. Today the two halves load silently as two rows with shifted cells.
            var r = Parse("T_A\tTRUE\t1", "\tAppend");

            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgRowShape && e.RowIndex == 2);
            Assert.Contains(r.Errors, e => e.Code == FindingCodes.CfgRowShape && e.RowIndex == 3);
        }

        [Fact]
        public void A_clean_sheet_has_no_findings()
        {
            var r = Parse("T_A\tTRUE\t1\tAppend", "T_B\tfalse\t2\tReplaceAll");
            Assert.Equal(2, r.Valid.Count);
            Assert.Empty(r.Errors);
            Assert.False(r.FetchFailed);
        }
    }
}
