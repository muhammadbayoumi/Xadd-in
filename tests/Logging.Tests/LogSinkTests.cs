using System;
using Logging.Tests.Fakes;
using mbiXaddin.Core.Diagnostics;
using Xunit;

namespace Logging.Tests
{
    /// <summary>
    /// Covers the <see cref="ILogSink"/> contract (roadmap C.2) via the reusable
    /// <see cref="FakeLogSink"/>: records flow through in order, and disposal is observable.
    /// </summary>
    public class LogSinkTests
    {
        [Fact]
        public void Emit_DeliversRecordsToTheSink_InOrder()
        {
            var fake = new FakeLogSink();
            ILogSink sink = fake;

            var r1 = new LogRecord(DateTime.UtcNow, Severity.Info, "A", "first");
            var r2 = new LogRecord(DateTime.UtcNow, Severity.Error, "B", "second");

            sink.Emit(r1);
            sink.Emit(r2);

            Assert.Equal(new[] { r1, r2 }, fake.Emitted);
        }

        [Fact]
        public void Dispose_IsObservable()
        {
            var fake = new FakeLogSink();
            Assert.False(fake.Disposed);

            ((ILogSink)fake).Dispose();

            Assert.True(fake.Disposed);
        }
    }
}
