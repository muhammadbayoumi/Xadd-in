using System;
using System.Collections.Concurrent;
using System.Linq;
using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Infrastructure.Logging;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers <see cref="TelemetryLogSink"/> (roadmap C.4): it forwards Warn-and-above records to the
    /// injected handler (off-thread), gates out Info/Debug, preserves order, and survives a throwing
    /// handler. Disposing drains the queue, so the forwarded set can be asserted afterwards.
    /// </summary>
    public class TelemetryLogSinkTests
    {
        [Fact]
        public void ForwardsWarnAndAbove_GatesOutLower_InOrder()
        {
            var got = new ConcurrentQueue<string>();
            using (var sink = new TelemetryLogSink(r => got.Enqueue(r.Message)))   // default min = Warn
            {
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Debug, "S", "dbg"));
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Info, "S", "info"));
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Warn, "S", "warn"));
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Error, "S", "err"));
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Critical, "S", "crit"));
            } // dispose drains

            Assert.Equal(new[] { "warn", "err", "crit" }, got.ToArray());
        }

        [Fact]
        public void ForwarderThatThrows_DoesNotBreakThePump()
        {
            var processed = new ConcurrentQueue<string>();
            Action<LogRecord> forward = r =>
            {
                processed.Enqueue(r.Message);
                if (r.Message == "boom") throw new InvalidOperationException("handler blew up");
            };

            using (var sink = new TelemetryLogSink(forward))
            {
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Error, "S", "boom"));
                sink.Emit(new LogRecord(DateTime.UtcNow, Severity.Error, "S", "after"));
            }

            Assert.Equal(new[] { "boom", "after" }, processed.ToArray());
        }
    }
}
