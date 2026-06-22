using System;
using mbiXaddin.Infrastructure.Pipeline;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers <see cref="PipelineEventTypes"/> (roadmap P2.1): the enum↔DB-token bridge. The exhaustive
    /// round-trip guarantees every enum value has a token (a missing one would fall back to "INFO" and
    /// fail to round-trip); explicit assertions pin the exact legacy strings for the critical events.
    /// </summary>
    public class PipelineEventTypeTests
    {
        [Fact]
        public void EveryValue_RoundTripsThroughItsToken()
        {
            foreach (PipelineEventType v in Enum.GetValues(typeof(PipelineEventType)))
            {
                if (v == PipelineEventType.Unknown) continue;
                string token = PipelineEventTypes.ToToken(v);
                Assert.False(string.IsNullOrEmpty(token));
                Assert.Equal(v, PipelineEventTypes.FromToken(token));
            }
        }

        [Theory]
        [InlineData(PipelineEventType.SyncStart, "SYNC_START")]
        [InlineData(PipelineEventType.SyncEnd, "SYNC_END")]
        [InlineData(PipelineEventType.RowDrop, "ROW_DROP")]
        [InlineData(PipelineEventType.DefaultUsed, "DEFAULT_USED")]
        [InlineData(PipelineEventType.TypeConvertFail, "TYPE_CONVERT_FAIL")]
        [InlineData(PipelineEventType.TransformFail, "TRANSFORM_FAIL")]
        [InlineData(PipelineEventType.MapResolve, "MAP_RESOLVE")]
        [InlineData(PipelineEventType.PresetMissing, "PRESET_MISSING")]
        [InlineData(PipelineEventType.OrphanColumn, "ORPHAN_COLUMN")]
        [InlineData(PipelineEventType.Info, "INFO")]
        public void ToToken_EmitsExactLegacyString(PipelineEventType type, string expected)
        {
            Assert.Equal(expected, PipelineEventTypes.ToToken(type));
        }

        [Theory]
        [InlineData("sync_start", PipelineEventType.SyncStart)]   // case-insensitive
        [InlineData("  ROW_DROP ", PipelineEventType.RowDrop)]    // trimmed
        [InlineData("TYPE_CONVERT_FAIL", PipelineEventType.TypeConvertFail)]
        public void FromToken_IsCaseAndWhitespaceInsensitive(string token, PipelineEventType expected)
        {
            Assert.Equal(expected, PipelineEventTypes.FromToken(token));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("NOT_A_REAL_EVENT")]
        public void FromToken_UnknownOrEmpty_ReturnsUnknown(string token)
        {
            Assert.Equal(PipelineEventType.Unknown, PipelineEventTypes.FromToken(token));
            Assert.False(PipelineEventTypes.IsKnown(token));
        }

        [Fact]
        public void ToToken_Unknown_FallsBackToInfo()
        {
            Assert.Equal("INFO", PipelineEventTypes.ToToken(PipelineEventType.Unknown));
        }
    }
}
