// TelemetryLogSink.cs — ILogSink that forwards significant (Warn+) records to telemetry off-thread.
// The actual send is an injected delegate; wired onto LoggerService by TelemetryService.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core.Diagnostics;

namespace mbiXaddin.Infrastructure.Logging
{
    /// <summary>
    /// <see cref="ILogSink"/> that forwards SIGNIFICANT records (Warn and above by default) to the
    /// telemetry channel (logging roadmap C.4). This replaces LoggerService's
    /// <c>OnSignificantLog</c> event + dedicated notify thread: the forwarding still happens on its
    /// OWN background thread, so a caller that logs an error (even on the UI thread) is never blocked
    /// by telemetry bookkeeping.
    ///
    /// The actual telemetry work (dedup / debounce / send) is injected as a delegate, keeping this
    /// sink dependency-free and unit-testable. The handler decides the final policy (e.g. it forwards
    /// only ERROR/FATAL); this sink just gates out noise (Info/Debug) and pumps the rest off-thread.
    ///
    /// NOTE (C.4): built and tested in isolation; LoggerService is rewired onto it in C.5.
    /// </summary>
    public sealed class TelemetryLogSink : ILogSink
    {
        private const int QueueCapacity = 500;

        private readonly Action<LogRecord> _forward;
        private readonly int _minLevel;
        private readonly BlockingCollection<LogRecord> _queue;
        private readonly CancellationTokenSource _cts;
        private readonly Task _worker;

        /// <param name="forward">Does the actual telemetry work for a significant record. Runs on this
        /// sink's background thread; may throw — failures are swallowed so the pump survives.</param>
        /// <param name="minLevel">Records below this are ignored (default Warn, matching the old
        /// "significant log" gate). The handler may filter further (e.g. to Error/Critical).</param>
        public TelemetryLogSink(Action<LogRecord> forward, Severity minLevel = Severity.Warn)
        {
            _forward = forward;
            _minLevel = (int)minLevel;
            _queue = new BlockingCollection<LogRecord>(QueueCapacity);
            _cts = new CancellationTokenSource();
            _worker = Task.Factory.StartNew(
                ProcessQueue, _cts.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        public void Emit(LogRecord record)
        {
            if (record == null || _forward == null || _queue.IsAddingCompleted) return;
            if ((int)record.Severity < _minLevel) return;   // gate out non-significant noise

            _queue.TryAdd(record);   // bounded; drop silently if full (telemetry must never block logging)
        }

        private void ProcessQueue()
        {
            try
            {
                foreach (var record in _queue.GetConsumingEnumerable(_cts.Token))
                {
                    try { _forward(record); }
                    catch { /* handler is external; its failure must not break the pump */ }
                }
            }
            catch (OperationCanceledException) { /* expected when cancelled on shutdown */ }
        }

        public void Dispose()
        {
            try
            {
                _queue.CompleteAdding();
                _worker.Wait(TimeSpan.FromMilliseconds(250));   // matches the 2-A notify-drain budget
            }
            catch { /* Dispose must never throw */ }
            finally
            {
                _cts.Cancel();
                _cts.Dispose();
                _queue.Dispose();
            }
        }
    }
}
