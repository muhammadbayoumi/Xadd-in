using System;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Logging;   // LogMode / RuntimeMode (developer-mode gate)
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Network
{
    public enum ConnectivityLevel { Unknown = 0, Offline = 1, AdapterOk = 2, DnsOk = 3, HttpOk = 4 }

    public sealed class NetworkSnapshot
    {
        public ConnectivityLevel Level { get; }
        public DateTime CheckedAtUtc { get; }
        public string Details { get; }
        public bool IsOnline => Level >= ConnectivityLevel.HttpOk;

        public NetworkSnapshot(ConnectivityLevel level, DateTime checkedAt, string details)
        {
            Level = level;
            CheckedAtUtc = checkedAt;
            Details = details ?? "";
        }
        public static NetworkSnapshot Unknown => new NetworkSnapshot(ConnectivityLevel.Unknown, DateTime.MinValue, "Initializing...");
    }

    public interface INetworkMonitor : IDisposable
    {
        NetworkSnapshot Current { get; }
        event Action<NetworkSnapshot> Changed;
        event Action<NetworkSnapshot> Reconnected;
        void Start();
        void Stop();
        Task RequestProbeAsync(bool userInvoked = false);
    }

    /// <summary>
    /// Outcome-Driven Connectivity (ODC). Connectivity state is no longer produced by a synthetic
    /// polling probe with a brittle DNS pre-check; instead it is DERIVED from the outcome of the
    /// real HTTP requests the add-in already makes, via <see cref="ConnectivityLedger"/>. This
    /// monitor only:
    ///   • translates ledger state changes into the existing snapshot / AddinState / event contract,
    ///   • listens to OS network-change events (availability AND address) to drop stale pooled
    ///     connections and revalidate immediately — the fix for "works only after a restart",
    ///   • exposes <see cref="RequestProbeAsync"/> for startup and manual/user-triggered validation.
    /// There is NO background timer: zero work while idle; recovery is event- and request-driven.
    /// </summary>
    public sealed class NetworkMonitor : INetworkMonitor
    {
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly IHttpClientService _http;
        private readonly ConnectivityLedger _ledger;

        private volatile NetworkSnapshot _current = NetworkSnapshot.Unknown;
        private readonly SemaphoreSlim _probeLock = new SemaphoreSlim(1, 1);

        // A connectivity probe must fail FAST — it must never inherit the shared 60s HttpClient timeout,
        // or a single cold-start stall keeps the whole add-in "Offline" for a full minute. The primary
        // (published Google Sheet) legitimately needs a little over 8s under load, so 12s trims false
        // "offline" boots; the fast PARALLEL secondary below is what actually stops a slow primary from
        // gating the whole add-in.
        private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(12);

        // Fast secondary reachability check (GitHub raw), run IN PARALLEL with the primary in
        // RequestProbeAsync. Kept short so it answers well within the boot's NetworkProbeTimeoutMs (10s).
        private static readonly TimeSpan SecondaryProbeTimeout = TimeSpan.FromSeconds(5);

        private readonly NetworkAvailabilityChangedEventHandler _availabilityHandler;
        private readonly NetworkAddressChangedEventHandler _addressHandler;

        // N1-A: cross-thread flags — OS events and probes run concurrently with Start/Stop/Dispose,
        // so these must be volatile to guarantee prompt observation of teardown.
        private volatile bool _isRunning;
        private volatile bool _isDisposed;
        private volatile bool _lastOnline;

        private long _lastNetworkEventTick;

        public event Action<NetworkSnapshot> Changed;
        public event Action<NetworkSnapshot> Reconnected;

        public NetworkSnapshot Current => _current;

        public NetworkMonitor(ILoggerService logger, IAddinState state, IStatusBarService statusBar,
            IHttpClientService http, ConnectivityLedger ledger)
        {
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
            _http = http;
            _ledger = ledger;

            _availabilityHandler = (s, e) => OnOsNetworkChanged("AvailabilityChanged");
            _addressHandler = (s, e) => OnOsNetworkChanged("AddressChanged");

            _ledger.StateChanged += OnLedgerStateChanged;
        }

        public void Start()
        {
            if (_isDisposed || _isRunning) return;
            _isRunning = true;

            // Both events: availability covers adapter up/down; address covers IP/DHCP/VPN changes
            // (the case that silently breaks a long-lived HttpClient and previously needed a restart).
            NetworkChange.NetworkAvailabilityChanged += _availabilityHandler;
            NetworkChange.NetworkAddressChanged += _addressHandler;

            _logger?.LogDebug("Network monitor started (outcome-driven, no polling).");

            // One-shot startup self-test (diagnostic builds only): pinpoints WHERE IPv6 breaks (TCP vs
            // TLS, per host) so we can decide on evidence whether forcing IPv4 is still needed. No polling,
            // no behavior change; fire-and-forget so it never delays startup.
            if (LogMode.Current == RuntimeMode.Developer)
                _ = _http.RunStartupConnectivitySelfTestAsync();
        }

        public void Stop()
        {
            _isRunning = false;
            NetworkChange.NetworkAvailabilityChanged -= _availabilityHandler;
            NetworkChange.NetworkAddressChanged -= _addressHandler;
        }

        // ─────────────────────────────────────────────────────────────
        // OS network change → drop stale connections + revalidate
        // ─────────────────────────────────────────────────────────────
        private void OnOsNetworkChanged(string reason)
        {
            if (!_isRunning || _isDisposed) return;

            // Debounce bursts: NetworkAddressChanged can fire several times for one real change.
            long now = DateTime.UtcNow.Ticks;
            long last = Interlocked.Read(ref _lastNetworkEventTick);
            if (now - last < TimeSpan.FromSeconds(3).Ticks) return;
            Interlocked.Exchange(ref _lastNetworkEventTick, now);

            // No active adapter (cable unplugged / Wi-Fi off) is a DEFINITIVE offline signal from the
            // OS — reflect it INSTANTLY instead of waiting for HTTP requests to fail. This restores
            // the near-instant disconnect detection the synthetic probe used to provide, and it is
            // free (a local OS state read, only on an event that already fires — no polling).
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                _logger?.LogDebug($"Network change ({reason}) — no active adapter; going offline.");
                _ledger.ReportNetworkDown();
                return;
            }

            _logger?.LogDebug($"Network change ({reason}) — adapter up; dropping stale connections and revalidating.");

            // Adapter is up but the network changed (reconnect, IP/VPN change): force fresh DNS + TCP
            // on the next request instead of reusing a now-dead pooled connection, then revalidate.
            try { _http.DropPooledConnections(); }
            catch (Exception ex) { _logger?.LogDebug($"DropPooledConnections failed: {ex.Message}"); }

            _ = RequestProbeAsync();
        }

        // ─────────────────────────────────────────────────────────────
        // Ledger state → snapshot + AddinState + events
        // ─────────────────────────────────────────────────────────────
        private void OnLedgerStateChanged(Reachability reachability)
        {
            NetworkSnapshot next;
            switch (reachability)
            {
                case Reachability.Online:
                    next = new NetworkSnapshot(ConnectivityLevel.HttpOk, DateTime.UtcNow, "Online");
                    break;
                case Reachability.Offline:
                    next = new NetworkSnapshot(ConnectivityLevel.Offline, DateTime.UtcNow, "No connectivity to server.");
                    break;
                default:
                    return; // Unknown is the optimistic initial state — nothing to broadcast.
            }

            var prev = _current;
            _current = next;

            // DEBUG trail: pinpoints exactly WHEN connectivity flips and recovers, to correlate an
            // Offline blip with the HttpClientService transport-failure that triggered it. The extra
            // context answers "how long was it stuck / when did it last work" straight from the line:
            //   • Offline → the last confirmed reach and how long ago (or "never since start");
            //   • Online  → if recovering from Offline, how long the outage lasted.
            string context;
            if (next.Level == ConnectivityLevel.Offline)
            {
                DateTime lastReach = _ledger.LastReachableUtc;
                context = lastReach == DateTime.MinValue
                    ? "last reachable: never since start"
                    : $"last reachable {lastReach.ToLocalTime():HH:mm:ss} ({(DateTime.UtcNow - lastReach).TotalSeconds:F0}s ago)";
            }
            else if (prev.Level == ConnectivityLevel.Offline && prev.CheckedAtUtc != DateTime.MinValue)
            {
                context = $"recovered after {(DateTime.UtcNow - prev.CheckedAtUtc).TotalSeconds:F0}s offline";
            }
            else
            {
                context = "initial online";
            }
            _logger?.LogDebug($"Connectivity state changed: {prev.Level} → {next.Level} ({next.Details}). {context}");

            SyncState(next);

            // Safe event dispatch — shields the monitor from a crashing subscriber (e.g. the Ribbon).
            if (prev.Level != next.Level) SafeInvoke(Changed, next, "Changed");

            bool online = next.IsOnline;
            if (online && !_lastOnline) SafeInvoke(Reconnected, next, "Reconnected");
            _lastOnline = online;
        }

        // ─────────────────────────────────────────────────────────────
        // Validation probe — a real request whose OUTCOME drives the ledger
        // ─────────────────────────────────────────────────────────────
        public async Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return;

            if (userInvoked) await _probeLock.WaitAsync().ConfigureAwait(false);
            else if (!await _probeLock.WaitAsync(0).ConfigureAwait(false)) return;

            IStatusScope scope = null;
            try
            {
                if (userInvoked || (_state.Snapshot != null && _state.Snapshot.Origin == AddinOrigin.UserAction))
                    scope = _statusBar.BeginScope("Connectivity");

                // Fast path: if the OS says there is no adapter, go offline instantly and skip a
                // doomed HTTP attempt (also speeds up an offline startup — no wasted request).
                if (!NetworkInterface.GetIsNetworkAvailable())
                {
                    scope?.Update("Network", "No connection.");
                    _ledger.ReportNetworkDown();
                    return;
                }

                scope?.Update("Network", "Validating connection...");

                // Probe the primary data backend (docs.google.com definitions sheet) AND a fast, reliable
                // secondary (GitHub raw version manifest) IN PARALLEL — "online if EITHER answers".
                // Rationale (from the logs): docs.google.com (the published sheet) is the slowest/flakiest
                // endpoint, yet it ALONE gated the whole add-in's online/offline decision — so one slow
                // Google response flipped everything offline and needlessly blocked the healthy
                // license/update/icon lanes. Both requests feed the ConnectivityLedger (the single source
                // of truth); the FIRST success flips it Online, so GitHub's ~200ms answer keeps us online
                // well within the boot's NetworkProbeTimeoutMs even while the primary is still stalling —
                // the data lane then falls back to cache on its own.
                // PARALLEL, not sequential: a sequential secondary would only start AFTER the primary's
                // timeout (past the boot window), so it could never rescue the boot decision.
                var primaryTask = _http.GetAsync(
                    Endpoints.SysDefinitionsUri.ToString(), scope: null, bypassCache: true, timeout: ProbeTimeout);
                var secondaryTask = _http.GetAsync(
                    Endpoints.VersionCheckUri.ToString(), scope: null, bypassCache: true, timeout: SecondaryProbeTimeout);
                await Task.WhenAll(primaryTask, secondaryTask).ConfigureAwait(false);

                bool online = (primaryTask.Result != null && primaryTask.Result.Success)
                           || (secondaryTask.Result != null && secondaryTask.Result.Success);

                if (scope != null)
                    scope.Update("Network", online ? "Connection established." : "No connection.");
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Connectivity probe error: {ex.Message}");
            }
            finally
            {
                scope?.Dispose();
                _probeLock.Release();
            }
        }

        private void SyncState(NetworkSnapshot snap)
        {
            if (_state == null) return;

            // ODC produces only HttpOk (online) or Offline; the legacy DnsOk middle tier is gone.
            ConnectivityStatus status = snap.Level >= ConnectivityLevel.HttpOk
                ? ConnectivityStatus.Online
                : ConnectivityStatus.Offline;

            _state.SetConnectivity(status, status == ConnectivityStatus.Online ? null : snap.Details);
            _state.SetExtra("Net.Level", snap.Level.ToString());
            _state.SetExtra("Net.LastCheck", snap.CheckedAtUtc.ToLocalTime().ToString("HH:mm:ss"));
        }

        // Helper that shields background tasks from exceptions thrown by event subscribers.
        private void SafeInvoke(Action<NetworkSnapshot> action, NetworkSnapshot snap, string eventName)
        {
            if (action == null) return;
            foreach (var handler in action.GetInvocationList())
            {
                try
                {
                    ((Action<NetworkSnapshot>)handler)(snap);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Error in {eventName} event subscriber: {handler.Method.Name}", ex);
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            try { _ledger.StateChanged -= OnLedgerStateChanged; }
            catch { /* intentional: unsubscribing during teardown is best-effort */ }

            Stop();
            _probeLock?.Dispose();
        }
    }
}
