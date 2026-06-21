using System.Collections.Generic;
using mbiXaddin.Core.Diagnostics;

namespace Logging.Tests.Fakes
{
    /// <summary>
    /// Test double for <see cref="ILogSink"/> — records everything emitted so tests can assert on it,
    /// and exposes whether it was disposed. Reused by the file-sink / dispatcher tests in later
    /// roadmap pieces (C.3+).
    /// </summary>
    public sealed class FakeLogSink : ILogSink
    {
        public List<LogRecord> Emitted { get; } = new List<LogRecord>();
        public bool Disposed { get; private set; }

        public void Emit(LogRecord record) => Emitted.Add(record);

        public void Dispose() => Disposed = true;
    }
}
