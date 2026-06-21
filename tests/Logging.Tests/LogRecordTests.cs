using System;
using mbiXaddin.Core.Diagnostics;
using Xunit;

namespace Logging.Tests
{
    /// <summary>Covers the structured <see cref="LogRecord"/> (roadmap C.1).</summary>
    public class LogRecordTests
    {
        [Fact]
        public void Constructor_StoresAllFields()
        {
            var ts = new DateTime(2026, 6, 21, 8, 30, 0, DateTimeKind.Local);
            var ex = new InvalidOperationException("boom");

            var r = new LogRecord(ts, Severity.Error, "IconService", "render failed", ex, "sess-1");

            Assert.Equal(ts, r.Timestamp);
            Assert.Equal(Severity.Error, r.Severity);
            Assert.Equal("IconService", r.Source);
            Assert.Equal("render failed", r.Message);
            Assert.Same(ex, r.Exception);
            Assert.Equal("sess-1", r.CorrelationId);
        }

        [Fact]
        public void NullSourceAndMessage_BecomeEmpty_OptionalFieldsDefaultNull()
        {
            var r = new LogRecord(DateTime.UtcNow, Severity.Info, source: null, message: null);

            Assert.Equal(string.Empty, r.Source);
            Assert.Equal(string.Empty, r.Message);
            Assert.Null(r.Exception);
            Assert.Null(r.CorrelationId);
        }
    }
}
