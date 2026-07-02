using Xunit;
using mbiXaddin.Core.Utils;

namespace Core.Tests
{
    /// <summary>The shared Levenshtein implementation (used by ConfigValidator suggestions and Fuzzy header matching).</summary>
    public class TextDistanceTests
    {
        [Theory]
        [InlineData("", "", 0)]
        [InlineData(null, "abc", 3)]        // null = empty
        [InlineData("abc", "abc", 0)]
        [InlineData("abc", "abd", 1)]       // substitution
        [InlineData("abc", "abcd", 1)]      // insertion
        [InlineData("abcd", "abc", 1)]      // deletion
        [InlineData("FooterText", "FotterText", 1)]
        [InlineData("kitten", "sitting", 3)]
        [InlineData("ABC", "abc", 3)]       // case-SENSITIVE by contract — callers normalize
        public void Levenshtein_computes_edit_distance(string a, string b, int expected) =>
            Assert.Equal(expected, TextDistance.Levenshtein(a, b));
    }
}
