using Xunit;
using mbiXaddin.Infrastructure.Database;

namespace SyncDb.Tests
{
    /// <summary>
    /// Verifies the WriteOutcome value type extracted from LocalDbManager (#10) — the explicit atomic-write
    /// result that replaced the ambiguous int return. A committed write and a failure must be unambiguously
    /// distinguishable (Committed flag + FailureCode), which is what the #6/#7 atomicity fix relies on.
    /// </summary>
    public class WriteOutcomeTests
    {
        [Fact]
        public void Success_IsCommitted_WithNoFailureCode_AndCounts()
        {
            var o = WriteOutcome.Success(attempted: 10, affected: 8, duplicatesIgnored: 2);

            Assert.True(o.Committed);
            Assert.Equal(WriteFailureCode.None, o.FailureCode);
            Assert.Equal(10, o.Attempted);
            Assert.Equal(8, o.Affected);
            Assert.Equal(2, o.DuplicatesIgnored);
            Assert.StartsWith("[WRITE OK]", o.ToString());
        }

        [Fact]
        public void Success_WithZeroAffected_IsStillCommitted()
        {
            // The "0 affected" trap: an all-duplicate OR IGNORE write committed fine — 0 != failure.
            var o = WriteOutcome.Success(attempted: 5, affected: 0, duplicatesIgnored: 5);
            Assert.True(o.Committed);
            Assert.Equal(WriteFailureCode.None, o.FailureCode);
        }

        [Theory]
        [InlineData(WriteFailureCode.WriteFailed)]
        [InlineData(WriteFailureCode.EmptySnapshotRejected)]
        [InlineData(WriteFailureCode.TransactionConflict)]
        public void Failed_IsNotCommitted_AndCarriesCode(WriteFailureCode code)
        {
            var o = WriteOutcome.Failed(code);

            Assert.False(o.Committed);
            Assert.Equal(code, o.FailureCode);
            Assert.StartsWith("[WRITE FAIL:", o.ToString());
        }
    }
}
