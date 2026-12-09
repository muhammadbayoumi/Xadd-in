using System;
using System.Threading;

namespace mbiXaddin.Infrastructure.Network
{
    /// <summary>Coarse connectivity verdict derived from real request outcomes.</summary>
    public enum Reachability { Unknown, Online, Offline }

    /// <summary>
    /// Dependency-free source of truth for connectivity, DERIVED from the outcome of real HTTP
    /// requests (Outcome-Driven Connectivity). It replaces the previous synthetic DNS-probe model,
    /// whose brittle <c>Dns.GetHostAddressesAsync</c> gate locked the add-in "offline" on a single
    /// transient "No such host is known" failure (see Logs evidence, 2026-06-20).
    ///
    /// Rules:
    ///   • ANY HTTP response received (even 4xx/5xx) means the server was REACHED → Online, instantly.
    ///   • A TRANSPORT failure (DNS / socket / timeout) increments a streak; only after
    ///     <see cref="OfflineThreshold"/> CONSECUTIVE transport failures do we declare Offline,
    ///     so a single transient blip never flips the whole add-in offline.
    ///   • The initial state is Unknown (optimistic): the first real request decides it.
    ///
    /// Both <c>HttpClientService</c> (writer) and <c>NetworkMonitor</c> (reader/observer) depend ONLY
    /// on this type, so there is no dependency cycle between them. Registered as a singleton.
    /// </summary>
    public sealed class ConnectivityLedger
    {
        /// <summary>Consecutive transport failures required before declaring Offline.</summary>
        public const int OfflineThreshold = 3;

        private readonly object _gate = new object();
        private int _consecutiveFailures;
        private long _lastReachableUtcTicks;
        private long _reachableReports;
        private Reachability _state = Reachability.Unknown;

        /// <summary>
        /// Raised ONLY when the derived state actually changes. Invoked on the calling thread;
        /// observers must never throw back into the ledger (they handle/log their own errors).
        /// </summary>
        public event Action<Reachability> StateChanged;

        public Reachability State
        {
            get { lock (_gate) return _state; }
        }

        /// <summary>UTC time of the last confirmed reach, or <see cref="DateTime.MinValue"/> if never.</summary>
        public DateTime LastReachableUtc
        {
            get
            {
                long ticks = Interlocked.Read(ref _lastReachableUtcTicks);
                return ticks == 0 ? DateTime.MinValue : new DateTime(ticks, DateTimeKind.Utc);
            }
        }

        /// <summary>
        /// How many times a request has reached the server. Read before and after a check, it tells whether anything
        /// answered in between without comparing wall-clock times, which a clock change can reorder (#194 item 2).
        /// </summary>
        public long ReachableReports => Interlocked.Read(ref _reachableReports);

        /// <summary>A real request reached the server (any HTTP status). Becomes Online instantly.</summary>
        public void ReportReachable()
        {
            Interlocked.Exchange(ref _lastReachableUtcTicks, DateTime.UtcNow.Ticks);
            Interlocked.Increment(ref _reachableReports);

            bool changed = false;
            lock (_gate)
            {
                _consecutiveFailures = 0;
                if (_state != Reachability.Online)
                {
                    _state = Reachability.Online;
                    changed = true;
                }
            }
            if (changed) Raise(Reachability.Online);
        }

        /// <summary>
        /// A request failed at the transport layer (DNS / socket / timeout) — the server could not
        /// be reached. Declares Offline only once the consecutive-failure threshold is crossed.
        /// </summary>
        /// <returns>The consecutive-failure streak AFTER counting this failure — surfaced purely for
        /// diagnostic logging; Offline is declared once it reaches <see cref="OfflineThreshold"/>.</returns>
        public int ReportTransportFailure()
        {
            bool changed = false;
            int streak;
            lock (_gate)
            {
                streak = ++_consecutiveFailures;
                if (_consecutiveFailures >= OfflineThreshold && _state != Reachability.Offline)
                {
                    _state = Reachability.Offline;
                    changed = true;
                }
            }
            if (changed) Raise(Reachability.Offline);
            return streak;
        }

        /// <summary>
        /// The OS reports there is NO usable network adapter (cable unplugged, Wi-Fi off, etc.) — a
        /// DEFINITIVE offline signal. Unlike <see cref="ReportTransportFailure"/> this is not
        /// tolerated by the consecutive-failure threshold: it flips to Offline immediately, so a
        /// hard disconnect is reflected near-instantly instead of waiting for requests to fail.
        /// </summary>
        public void ReportNetworkDown()
        {
            bool changed = false;
            lock (_gate)
            {
                _consecutiveFailures = 0;
                if (_state != Reachability.Offline)
                {
                    _state = Reachability.Offline;
                    changed = true;
                }
            }
            if (changed) Raise(Reachability.Offline);
        }

        private void Raise(Reachability state)
        {
            var handler = StateChanged;
            if (handler == null) return;
            foreach (var d in handler.GetInvocationList())
            {
                try { ((Action<Reachability>)d)(state); }
                catch { /* Observers must never break the ledger; they log their own failures. */ }
            }
        }
    }
}
