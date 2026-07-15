using System;
using System.Collections.Generic;
using mbiXaddin.Core.Utils;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Characterizes DataSanitizer.ApplyTransformChain (assessment finding #19): the per-cell
    /// TRANSFORM_CHAIN executor on the ingestion hot path, previously untested. Pins the exact contracts
    /// read from the implementation — including the surprising ones (TO_DATE returns a DbDateOnly string,
    /// ABS of an unparseable value returns the value unchanged, TO_BOOL yields int 1/0 from a string but a
    /// CLR bool from a bool, JSON_EXTRACT maps Integer->long / Float->decimal / Boolean->1|0). This also
    /// guards the #13 memoization refactor. Separator is "|"; commands are case-insensitive.
    /// </summary>
    public class DataSanitizerTests
    {
        // ---- chain plumbing ----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void NullOrWhitespaceChain_ReturnsRawValueUnchanged(string chain)
        {
            Assert.Equal("raw", DataSanitizer.ApplyTransformChain("raw", chain));
            Assert.Null(DataSanitizer.ApplyTransformChain(null, chain));
        }

        [Fact]
        public void Chain_AppliesCommandsInOrder_AndIsCaseInsensitive()
        {
            // TRIM then UPPER, lowercase command names.
            Assert.Equal("ABC", DataSanitizer.ApplyTransformChain("  abc  ", "trim|upper"));
        }

        [Fact]
        public void TrimThenToDecimal_StripsWhitespaceAndCurrency()
        {
            object result = DataSanitizer.ApplyTransformChain("  1,234.56 $ ", "TRIM|TO_DECIMAL");
            Assert.Equal(1234.56m, Assert.IsType<decimal>(result));
        }

        // ---- type conversions ----

        [Fact]
        public void ToDate_ReturnsDbDateOnlyString_NotDateTime()
        {
            object result = DataSanitizer.ApplyTransformChain("2025-01-15", "TO_DATE");
            Assert.Equal("2025-01-15", Assert.IsType<string>(result));
        }

        [Fact]
        public void ToDate_AmbiguousSlashDate_IsDayFirst()
        {
            // Consistent with the ToDateTime dd/MM-first fix (finding #11): 05/06 is 5 June.
            Assert.Equal("2025-06-05", DataSanitizer.ApplyTransformChain("05/06/2025", "TO_DATE"));
        }

        [Fact]
        public void ToDate_Unparseable_ReturnsNull()
        {
            Assert.Null(DataSanitizer.ApplyTransformChain("not a date", "TO_DATE"));
        }

        [Theory]
        [InlineData("42", 42)]
        [InlineData("12.7", 12)]   // truncates toward zero via (int)decimal
        [InlineData("-3.9", -3)]
        public void ToInt_TruncatesTowardZero(string input, int expected)
        {
            Assert.Equal(expected, Assert.IsType<int>(DataSanitizer.ApplyTransformChain(input, "TO_INT")));
        }

        [Fact]
        public void ToInt_Unparseable_ReturnsNull()
        {
            Assert.Null(DataSanitizer.ApplyTransformChain("xyz", "TO_INT"));
        }

        [Theory]
        [InlineData("yes", 1)]
        [InlineData("true", 1)]
        [InlineData("no", 0)]
        [InlineData("false", 0)]
        public void ToBool_FromString_ReturnsIntOneOrZero(string input, int expected)
        {
            Assert.Equal(expected, Assert.IsType<int>(DataSanitizer.ApplyTransformChain(input, "TO_BOOL")));
        }

        [Fact]
        public void ToBool_Unparseable_ReturnsNull()
        {
            Assert.Null(DataSanitizer.ApplyTransformChain("maybe", "TO_BOOL"));
        }

        [Fact]
        public void Abs_ParsesAndAbsolutes_ButKeepsUnparseableValueUnchanged()
        {
            Assert.Equal(5.5m, Assert.IsType<decimal>(DataSanitizer.ApplyTransformChain("-5.5", "ABS")));
            // Subtle contract: ABS returns the ORIGINAL value (not null) when it cannot parse.
            Assert.Equal("n/a", DataSanitizer.ApplyTransformChain("n/a", "ABS"));
        }

        // ---- SUBSTRING ----

        [Theory]
        [InlineData("ABCDEF", "SUBSTRING:0:3", "ABC")]
        [InlineData("ABCDEF", "SUBSTRING:2", "CDEF")]      // no length -> to end
        [InlineData("ABCDEF", "SUBSTRING:2:100", "CDEF")]  // length clamped to remaining
        [InlineData("ABC", "SUBSTRING:10", "")]            // start clamped past end -> empty
        [InlineData("ABC", "SUBSTRING:x", "ABC")]          // malformed -> value unchanged
        public void Substring_ClampsAndHandlesMalformed(string input, string chain, string expected)
        {
            Assert.Equal(expected, DataSanitizer.ApplyTransformChain(input, chain));
        }

        // ---- JSON_EXTRACT ----

        [Fact]
        public void JsonExtract_MapsClrTypes()
        {
            Assert.Equal("USD", DataSanitizer.ApplyTransformChain("{\"Currency\":\"USD\"}", "JSON_EXTRACT:Currency"));
            Assert.Equal(42L, Assert.IsType<long>(DataSanitizer.ApplyTransformChain("{\"n\":42}", "JSON_EXTRACT:n")));
            Assert.Equal(1.5m, Assert.IsType<decimal>(DataSanitizer.ApplyTransformChain("{\"p\":1.5}", "JSON_EXTRACT:p")));
            Assert.Equal(1, Assert.IsType<int>(DataSanitizer.ApplyTransformChain("{\"b\":true}", "JSON_EXTRACT:b")));
        }

        [Fact]
        public void JsonExtract_NestedPath()
        {
            Assert.Equal("Cairo", DataSanitizer.ApplyTransformChain("{\"addr\":{\"city\":\"Cairo\"}}", "JSON_EXTRACT:addr.city"));
        }

        [Theory]
        [InlineData("{\"x\":1}", "JSON_EXTRACT:missing")]  // key not present
        [InlineData("{bad", "JSON_EXTRACT:x")]             // invalid JSON
        [InlineData("{}", "JSON_EXTRACT:x")]               // length < 3 guard
        public void JsonExtract_MissingOrInvalid_ReturnsNull(string input, string chain)
        {
            Assert.Null(DataSanitizer.ApplyTransformChain(input, chain));
        }

        // ---- unknown command ----

        [Fact]
        public void UnknownCommand_PassesValueThrough_AndWarnsWithErrorCode()
        {
            var warnings = new List<string>();
            object result = DataSanitizer.ApplyTransformChain("val", "FROBNICATE", null, warnings.Add);

            Assert.Equal("val", result);
            Assert.Single(warnings);
            Assert.Contains("ERR_TRANSFORM", warnings[0]);
        }

        [Fact]
        public void UnknownCommand_Callback_ReplacesOrKeepsValue_AndReceivesUppercasedName()
        {
            Assert.Equal("replaced", DataSanitizer.ApplyTransformChain("val", "custom", (name, cur) => "replaced"));
            Assert.Equal("val", DataSanitizer.ApplyTransformChain("val", "custom", (name, cur) => null));

            string seenName = null;
            DataSanitizer.ApplyTransformChain("val", "custom", (name, cur) => { seenName = name; return cur; });
            Assert.Equal("CUSTOM", seenName);
        }
    }
}
