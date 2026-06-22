using mbiXaddin.Core;
using mbiXaddin.Core.Diagnostics;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Security;
using System;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Infrastructure.Telemetry
{
    public interface ITelemetryService
    {
        /// <summary>Channel 1 — one-shot identity report at startup (privacy-sensitive; see IdentityTelemetry).</summary>
        void TrackIdentity();

        /// <summary>Channel 2 — lightweight usage/feature analytics (no PII).</summary>
        void TrackEvent(string eventName, string category, string detail = null);

        /// <summary>Channel 3 — error/diagnostics report (PII-scrubbed).</summary>
        void TrackException(Exception ex, string context, string severity = "WARNING");
    }

    /// <summary>
    /// Facade over the telemetry channels. Each channel is a small, single-responsibility class so
    /// the privacy-sensitive identity channel is isolated from the (PII-free) usage and
    /// (PII-scrubbed) error channels:
    ///   - IdentityTelemetry — Channel 1, DORMANT email-harvest path (see that class).
    ///   - UsageTelemetry    — Channel 2, feature/usage analytics.
    ///   - ErrorTelemetry    — Channel 3, scrubbed error reporting.
    /// All three share one TelemetryClient (online gate + POST transport).
    /// </summary>
    public sealed class TelemetryService : ITelemetryService, IDisposable
    {
        private readonly IdentityTelemetry _identity;
        private readonly UsageTelemetry _usage;
        private readonly ErrorTelemetry _error;

        // ── Single-funnel bridge ──
        // Every ERROR/FATAL written through ILoggerService is auto-forwarded to the error
        // channel, so developers only ever call _logger.LogError(...) — they never also call
        // TrackException. Wired via a TelemetryLogSink registered on the logger (roadmap C.5b,
        // replaced the OnSignificantLog event). Guarded by dedup + a per-session cap to protect the
        // free Apps Script quota and avoid flooding the backend with repeats.
        private readonly ILoggerService _logger;
        private readonly TelemetryLogSink _telemetrySink;
        private readonly IAddinState _state;
        private readonly TelemetryClient _client;
        private bool _wasOnline;
        private readonly ConcurrentDictionary<string, DateTime> _recentErrors =
            new ConcurrentDictionary<string, DateTime>();
        private readonly ConcurrentDictionary<string, int> _pendingCounts =
            new ConcurrentDictionary<string, int>();
        private readonly ConcurrentDictionary<string, LogRecord> _pendingSample =
            new ConcurrentDictionary<string, LogRecord>();
        private readonly ConcurrentDictionary<string, byte> _scheduled =
            new ConcurrentDictionary<string, byte>();
        private static readonly TimeSpan DedupWindow = TimeSpan.FromMinutes(5);
        private const int DebounceMs = 4000;   // accumulate a burst, then send ONE report with the count
        private const int MaxAutoErrorsPerSession = 50;
        private int _autoErrorsSent;
        private static readonly Regex NormDigits = new Regex(@"\d+", RegexOptions.Compiled);
        private static readonly Regex NormQuoted = new Regex(@"'[^']*'|""[^""]*""", RegexOptions.Compiled);

        public TelemetryService(
            IHttpClientService http,
            IDeviceFingerprintService device,
            IAddinState state,
            ILoggerService logger,
            LocalDbManager db)
        {
            _client = new TelemetryClient(http, device, state, logger, db);
            _identity = new IdentityTelemetry(_client);
            _usage = new UsageTelemetry(_client);
            _error = new ErrorTelemetry(_client);

            _logger = logger;
            _state = state;
            if (_logger != null)
            {
                // Funnel: the logger fans every significant record into this sink, which forwards it
                // (off its own worker thread) to OnSignificantRecord. Replaces the OnSignificantLog
                // event (roadmap C.5b). We own the sink — detached + disposed in Dispose.
                _telemetrySink = new TelemetryLogSink(OnSignificantRecord);
                _logger.AddSink(_telemetrySink);
            }
            if (_state != null)
            {
                _wasOnline = _state.Snapshot?.IsOnline == true;
                _state.Changed += OnStateChanged;
            }
        }

        // Flush the durable outbox when connectivity is (re)gained — sends anything queued offline.
        private void OnStateChanged(AddinSnapshot snap)
        {
            bool online = snap != null && snap.IsOnline;
            if (online && !_wasOnline) _client.FlushOutbox();
            _wasOnline = online;
        }

        public void TrackIdentity() => _identity.Track();

        public void TrackEvent(string eventName, string category, string detail = null)
            => _usage.Track(eventName, category, detail);

        public void TrackException(Exception ex, string context, string severity = "WARNING")
            => _error.Track(ex, context, severity);

        // ── Bridge handler — runs on the telemetry sink's worker thread; must never throw ──
        private void OnSignificantRecord(LogRecord e)
        {
            try
            {
                // Forward real errors only — not WARN (too noisy), and never the telemetry
                // channel's own warnings (prevents a send-failure feedback loop).
                if (e == null) return;
                if (e.Severity != Severity.Error && e.Severity != Severity.Critical) return;
                // Skip the telemetry channel's own warnings (feedback loop) and the global crash
                // handler (it persists its own report synchronously — see ThisAddIn).
                if (string.Equals(e.Source, "Telemetry", StringComparison.OrdinalIgnoreCase)) return;
                if (string.Equals(e.Source, "GlobalHandler", StringComparison.OrdinalIgnoreCase)) return;

                string fingerprint = Fingerprint(e);

                // Already reported within the dedup window → drop (don't re-report or re-count).
                if (_recentErrors.TryGetValue(fingerprint, out var last)
                    && (DateTime.UtcNow - last) < DedupWindow)
                    return;

                // Accumulate the burst; keep the latest sample for the payload.
                _pendingCounts.AddOrUpdate(fingerprint, 1, (k, v) => v + 1);
                _pendingSample[fingerprint] = e;

                // Schedule ONE debounced flush per fingerprint, so a tight burst collapses into a
                // single report carrying the true occurrence count.
                if (_scheduled.TryAdd(fingerprint, 1))
                {
                    Task.Run(async () =>
                    {
                        try { await Task.Delay(DebounceMs).ConfigureAwait(false); }
                        finally { FlushFingerprint(fingerprint); }
                    });
                }
            }
            catch
            {
                // The bridge must never throw back into the log pump.
            }
        }

        // Sends one accumulated report for a fingerprint (the debounced burst). Never throws.
        private void FlushFingerprint(string fingerprint)
        {
            try
            {
                _scheduled.TryRemove(fingerprint, out _);

                int count;
                _pendingCounts.TryRemove(fingerprint, out count);
                _pendingSample.TryRemove(fingerprint, out var e);
                if (count <= 0 || e == null) return;

                // Per-session cap — protects the free Apps Script quota.
                if (Volatile.Read(ref _autoErrorsSent) >= MaxAutoErrorsPerSession) return;

                DateTime now = DateTime.UtcNow;
                _recentErrors[fingerprint] = now;
                PruneDedup(now);

                Interlocked.Increment(ref _autoErrorsSent);
                _error.Track(e.Exception, e.Source, SeverityText(e.Severity), e.Message, count);
            }
            catch { /* telemetry must never throw */ }
        }

        // On shutdown, flush anything still inside its debounce window so it isn't lost on close
        // (it persists synchronously to the outbox and is sent on the next launch).
        private void FlushAllPending()
        {
            foreach (var fp in _scheduled.Keys)
                FlushFingerprint(fp);
        }

        private static string Fingerprint(LogRecord e)
        {
            // Normalize variable parts (quoted names, then digits) so that e.g.
            // "Source 'SRC_A' is missing PROFILE_KEY" and "Source 'SRC_B' ..." collapse to ONE
            // fingerprint and are sent once per window instead of one row per source.
            string type = e.Exception?.GetType().Name ?? "";
            string msg = NormQuoted.Replace(e.Message ?? "", "'*'");
            msg = NormDigits.Replace(msg, "#");
            if (msg.Length > 120) msg = msg.Substring(0, 120);
            return SeverityText(e.Severity) + "|" + e.Source + "|" + type + "|" + msg;
        }

        /// <summary>The severity word the funnel reports (matches the old log levels). Only ERROR/FATAL
        /// reach the funnel, so anything else is reported as ERROR.</summary>
        private static string SeverityText(Severity s) => s == Severity.Critical ? "FATAL" : "ERROR";

        private void PruneDedup(DateTime now)
        {
            if (_recentErrors.Count < 200) return;
            foreach (var kv in _recentErrors)
                if (now - kv.Value > DedupWindow)
                    _recentErrors.TryRemove(kv.Key, out _);
        }

        public void Dispose()
        {
            // Detach + stop the funnel sink first (no more records arrive), draining any queued
            // records through OnSignificantRecord into _scheduled; then force-flush those so nothing
            // still inside its debounce window is lost on close. We own the sink, so we dispose it.
            if (_logger != null && _telemetrySink != null)
            {
                _logger.RemoveSink(_telemetrySink);
                _telemetrySink.Dispose();
            }
            if (_state != null) _state.Changed -= OnStateChanged;
            FlushAllPending();   // persist debounced reports before teardown
        }
    }
}
