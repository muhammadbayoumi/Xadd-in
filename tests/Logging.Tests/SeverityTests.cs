using System;
using mbiXaddin.Core.Diagnostics;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers the canonical <see cref="Severity"/> enum (roadmap A.1). These guard the two
    /// guarantees later phases rely on: the levels are ORDERED by increasing severity (so a
    /// "emit if severity &gt;= minimum" gate is correct), and the ordinal values are STABLE (they
    /// are compared and will be persisted, so they must never drift).
    /// </summary>
    public class SeverityTests
    {
        [Fact]
        public void Values_AreOrderedByIncreasingSeverity()
        {
            Assert.True(Severity.Trace < Severity.Debug);
            Assert.True(Severity.Debug < Severity.Info);
            Assert.True(Severity.Info < Severity.Warn);
            Assert.True(Severity.Warn < Severity.Error);
            Assert.True(Severity.Error < Severity.Critical);
        }

        [Theory]
        [InlineData(Severity.Trace, 0)]
        [InlineData(Severity.Debug, 1)]
        [InlineData(Severity.Info, 2)]
        [InlineData(Severity.Warn, 3)]
        [InlineData(Severity.Error, 4)]
        [InlineData(Severity.Critical, 5)]
        public void Ordinals_AreStable(Severity severity, int expectedOrdinal)
        {
            Assert.Equal(expectedOrdinal, (int)severity);
        }

        [Fact]
        public void MinimumLevelGate_IncludesEqualAndHigher_ExcludesLower()
        {
            // The canonical consumer pattern: emit a record only when severity >= the minimum level.
            const Severity min = Severity.Warn;

            Assert.False(Severity.Trace >= min);
            Assert.False(Severity.Debug >= min);
            Assert.False(Severity.Info >= min);
            Assert.True(Severity.Warn >= min);
            Assert.True(Severity.Error >= min);
            Assert.True(Severity.Critical >= min);
        }

        [Fact]
        public void Enum_HasExactlySixLevels()
        {
            // If a level is added/removed, this test forces a deliberate review of the mapping work
            // in later phases (E) rather than letting the scale change silently.
            Assert.Equal(6, Enum.GetValues(typeof(Severity)).Length);
        }
    }
}
