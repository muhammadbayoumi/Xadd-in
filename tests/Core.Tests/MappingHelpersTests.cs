using Xunit;
using mbiXaddin.Core.Entities;
using mbiXaddin.Infrastructure.Services;

namespace Core.Tests
{
    /// <summary>
    /// Exhaustive tests for the pure row-mapping helpers extracted from DataIngestionService (#10 step 3a).
    /// These were previously untested complexity hotspots: the header match-mode switch and the row-filter
    /// operator table. Pinning them protects the ingestion hot path (which the integration harness can't
    /// construct) against regressions during the ongoing decomposition.
    /// </summary>
    public class MappingHelpersTests
    {
        // ── IsEmptyRow ────────────────────────────────────────────────────────────────────────────────
        [Fact] public void IsEmptyRow_NullOrZeroLength_IsEmpty()
        {
            Assert.True(MappingHelpers.IsEmptyRow(null));
            Assert.True(MappingHelpers.IsEmptyRow(new string[0]));
        }

        [Fact] public void IsEmptyRow_AllBlank_IsEmpty()
            => Assert.True(MappingHelpers.IsEmptyRow(new[] { "", "  ", "\t" }));

        [Fact] public void IsEmptyRow_DataInSample_NotEmpty()
            => Assert.False(MappingHelpers.IsEmptyRow(new[] { "", "x", "" }));

        [Fact] public void IsEmptyRow_DataBeyondSample_NotEmpty()
            => Assert.False(MappingHelpers.IsEmptyRow(new[] { "", "", "", "", "late" }));

        // ── FindHeader (match modes) ──────────────────────────────────────────────────────────────────
        private static readonly string[] Headers = { "Item Code", "Unit Price (SAR)", "Region" };

        [Fact] public void FindHeader_Exact_CaseInsensitive_AndTrimmed()
        {
            Assert.Equal(0, MappingHelpers.FindHeader(new[] { "  Item Code  " }, "item code", MapMatchMode.Exact));
            Assert.Equal(-1, MappingHelpers.FindHeader(Headers, "Item", MapMatchMode.Exact)); // exact ≠ partial
        }

        [Fact] public void FindHeader_Contains()
            => Assert.Equal(1, MappingHelpers.FindHeader(Headers, "price", MapMatchMode.Contains));

        [Fact] public void FindHeader_StartsWith()
            => Assert.Equal(1, MappingHelpers.FindHeader(Headers, "Unit", MapMatchMode.StartsWith));

        [Fact] public void FindHeader_Regex()
            => Assert.Equal(1, MappingHelpers.FindHeader(Headers, @"^unit .*\(sar\)$", MapMatchMode.Regex));

        [Fact] public void FindHeader_InvalidRegex_NoThrow_NoMatch()
            => Assert.Equal(-1, MappingHelpers.FindHeader(Headers, "[unclosed", MapMatchMode.Regex, log: null));

        [Fact] public void FindHeader_Fuzzy_WithinTolerance()
            => Assert.Equal(2, MappingHelpers.FindHeader(Headers, "Regon", MapMatchMode.Fuzzy)); // 1 edit

        [Fact] public void FindHeader_NotFound_ReturnsMinusOne()
            => Assert.Equal(-1, MappingHelpers.FindHeader(Headers, "Nope", MapMatchMode.Exact));

        // ── IsFuzzyMatch ──────────────────────────────────────────────────────────────────────────────
        [Fact] public void IsFuzzyMatch_WithinTolerance()
            => Assert.True(MappingHelpers.IsFuzzyMatch("colour", "color")); // 1 edit ≤ 2

        [Fact] public void IsFuzzyMatch_OverTolerance()
            => Assert.False(MappingHelpers.IsFuzzyMatch("apple", "orange"));

        [Fact] public void IsFuzzyMatch_LengthEarlyOut()
            => Assert.False(MappingHelpers.IsFuzzyMatch("ab", "abcdef"));

        [Fact] public void IsFuzzyMatch_NullOrEmpty_False()
        {
            Assert.False(MappingHelpers.IsFuzzyMatch(null, "x"));
            Assert.False(MappingHelpers.IsFuzzyMatch("x", ""));
        }

        // ── ResolveHeaderIndex ────────────────────────────────────────────────────────────────────────
        [Fact] public void ResolveHeaderIndex_NonHeaderSource_ReturnsMinusOne()
        {
            var map = new DataMapEntity { SOURCE_TYPE = MapSourceType.Index, SOURCE_EXPRESSION = "0" };
            Assert.Equal(-1, MappingHelpers.ResolveHeaderIndex(Headers, map));
        }

        [Fact] public void ResolveHeaderIndex_EmptyExpression_ReturnsMinusOne()
        {
            var map = new DataMapEntity { SOURCE_TYPE = MapSourceType.Header, SOURCE_EXPRESSION = "  " };
            Assert.Equal(-1, MappingHelpers.ResolveHeaderIndex(Headers, map));
        }

        [Fact] public void ResolveHeaderIndex_Header_DelegatesToFindHeader()
        {
            var map = new DataMapEntity
            {
                SOURCE_TYPE = MapSourceType.Header,
                SOURCE_EXPRESSION = "Region",
                MATCH_MODE = MapMatchMode.Exact
            };
            Assert.Equal(2, MappingHelpers.ResolveHeaderIndex(Headers, map));
        }

        // ── EvaluateRowFilter (operator table) ────────────────────────────────────────────────────────
        [Theory]
        [InlineData("", "anything", true)]                 // no filter → keep
        [InlineData("EQ:AA", "aa", true)]                  // case-insensitive
        [InlineData("EQ:AA", "bb", false)]
        [InlineData("NEQ:AA", "bb", true)]
        [InlineData("GT:10", "15", true)]
        [InlineData("GT:10", "5", false)]
        [InlineData("LT:10", "5", true)]
        [InlineData("GTE:10", "10", true)]
        [InlineData("LTE:10", "10", true)]
        [InlineData("CONTAINS:pri", "unit price", true)]
        [InlineData("NOT_CONTAINS:pri", "unit price", false)]
        [InlineData("NOT_EMPTY", "x", true)]
        [InlineData("NOT_EMPTY", "  ", false)]
        [InlineData("EMPTY", "", true)]
        [InlineData("IN:a,b,c", "b", true)]
        [InlineData("IN:a,b,c", "z", false)]
        [InlineData("NOT_IN:a,b,c", "z", true)]
        [InlineData("UNKNOWN_OP:x", "y", true)]            // unknown → keep (default)
        public void EvaluateRowFilter_Operators(string filter, string value, bool expected)
            => Assert.Equal(expected, MappingHelpers.EvaluateRowFilter(value, filter));

        [Fact] public void EvaluateRowFilter_NonNumeric_ComparisonFails_DropsRow()
            => Assert.False(MappingHelpers.EvaluateRowFilter("abc", "GT:10"));
    }
}
