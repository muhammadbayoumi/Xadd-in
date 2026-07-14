using Xunit;
using mbiXaddin.Infrastructure.Database;

namespace SyncDb.Tests
{
    /// <summary>
    /// Verifies the shared identifier-quoting guard (#DRY-E). A well-formed name round-trips unchanged
    /// (so every call site's behaviour is preserved), while a name carrying a ']' or surrounding whitespace
    /// is neutralized — the one guard now in a single place instead of hand-reimplemented per site.
    /// </summary>
    public class SqlIdentifierTests
    {
        [Theory]
        [InlineData("T_MATERIAL_PRICES", "[T_MATERIAL_PRICES]")]  // normal name — unchanged inside brackets
        [InlineData("_SYS_SYNC_STATE", "[_SYS_SYNC_STATE]")]
        [InlineData("  T_X  ", "[T_X]")]                          // trimmed
        [InlineData("ev]il", "[evil]")]                          // ']' stripped — cannot break out
        [InlineData("a]b]c", "[abc]")]                           // all ']' stripped
        [InlineData("", "[]")]
        [InlineData(null, "[]")]
        public void BracketQuote(string name, string expected)
            => Assert.Equal(expected, SqlIdentifier.BracketQuote(name));
    }
}
