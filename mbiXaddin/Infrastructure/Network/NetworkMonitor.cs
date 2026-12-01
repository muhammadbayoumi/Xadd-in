using System;
using System.Collections.Generic;   // List — the probes still pending in FirstSuccessAsync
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

        // The probe in flight, if any. A user-invoked probe JOINS it rather than queueing behind it: the
        // old code took a SemaphoreSlim with an UNBOUNDED WaitAsync(), so clicking a second button while
        // the first was probing ran two full probes back to back - up to ~24s of a button that looks
        // dead - and no CancellationToken could break either one on teardown.
        private readonly object _probeGate = new object();
        private Task _inFlightProbe;

        // The OS-event debounce, as a TRAILING edge. NetworkAddressChanged fires several times for one
        // real change, and the old code handled the FIRST and discarded the rest for 3 seconds. The first
        // fire is the unsettled one - adapter up, DHCP has not assigned an address yet - so the probe ran
        // with no usable route, failed, and the ledger went Offline; the later event that would have
        // corrected it was dropped. That is the "works only after a restart" symptom the header of this
        // file says it fixed. Re-arming a timer on each event acts on the LAST one instead.
        //
        // It also retires the wall-clock arithmetic this debounce used to do: DateTime.UtcNow.Ticks is
        // immune to DST but not to an NTP step or a hand-set clock, and a backwards step made the gap
        // negative so EVERY network event was discarded until wall-clock time caught up. There is no
        // interval to measure now - the timer is the interval.
        private static readonly TimeSpan NetworkSettleDelay = TimeSpan.FromSeconds(3);
        private System.Threading.Timer _settleTimer;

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

            // No active adapter (cable unplugged / Wi-Fi off) is a DEFINITIVE offline signal from the
            // OS — reflect it INSTANTLY instead of waiting for HTTP requests to fail. This restores
            // the near-instant disconnect detection the synthetic probe used to provide, and it is
            // free (a local OS state read, only on an event that already fires — no polling).
            // NOT debounced, deliberately: there is nothing to settle. "No adapter" is already the final
            // answer, and delaying it would only leave the add-in claiming to be online while it is not.
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                _logger?.LogDebug($"Network change ({reason}) — no active adapter; going offline.");
                CancelSettle();
                _ledger.ReportNetworkDown();
                return;
            }

            // Adapter is up, but a burst of these events is one real change in progress — and the EARLY
            // ones are the unsettled ones. Wait for the burst to stop, then act once. See the note on
            // NetworkSettleDelay for what handling the first event instead used to cost.
            _logger?.LogDebug($"Network change ({reason}) — adapter up; waiting for the network to settle.");
            ArmSettle();
        }

        /// <summary>Re-arms the settle timer, so a burst of OS events produces exactly one revalidation.</summary>
        private void ArmSettle()
        {
            if (_isDisposed) return;

            lock (_probeGate)
            {
                if (_isDisposed) return;

                if (_settleTimer == null)
                    _settleTimer = new System.Threading.Timer(
                        _ => OnNetworkSettled(), null, NetworkSettleDelay, Timeout.InfiniteTimeSpan);
                else
                    try { _settleTimer.Change(NetworkSettleDelay, Timeout.InfiniteTimeSpan); }
                    catch (ObjectDisposedException) { /* tearing down */ }
            }
        }

        /// <summary>Stops a pending revalidation — the OS gave a definitive answer that supersedes it.</summary>
        private void CancelSettle()
        {
            lock (_probeGate)
            {
                try { _settleTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { /* tearing down */ }
            }
        }

        /// <summary>The burst has stopped: drop now-dead pooled connections and revalidate, once.</summary>
        private void OnNetworkSettled()
        {
            if (!_isRunning || _isDisposed) return;

            // The adapter may have gone away again while we waited.
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                _logger?.LogDebug("Network settled with no adapter; going offline.");
                _ledger.ReportNetworkDown();
                return;
            }

            _logger?.LogDebug("Network settled — dropping stale connections and revalidating.");

            // Force fresh DNS + TCP on the next request instead of reusing a now-dead pooled connection.
            try { _http.DropPooledConnections(); }
            catch (Exception ex) { _logger?.LogWarning($"DropPooledConnections failed: {ex.Message}"); }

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
        public Task RequestProbeAsync(bool userInvoked = false)
        {
            if (!_isRunning || _isDisposed) return Task.FromResult(0);

            lock (_probeGate)
            {
                bool busy = _inFlightProbe != null && !_inFlightProbe.IsCompleted;

                // A user-invoked probe JOINS the one already running. It used to take the semaphore with
                // an unbounded wait, so a second click queued a SECOND full probe behind the first.
                // A background request still simply steps aside, as before.
                if (busy) return userInvoked ? _inFlightProbe : Task.FromResult(0);

                _inFlightProbe = RunProbeAsync(userInvoked);
                return _inFlightProbe;
            }
        }

        private async Task RunProbeAsync(bool userInvoked)
        {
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
                // FIRST SUCCESS WINS. Task.WhenAll waited for the SLOWEST, which defeated the whole
                // design described above: GitHub answers in ~200ms, yet callers sat here for the
                // primary's full 12s ProbeTimeout — and all five ribbon commands await this with no
                // timeout of their own, so the clicked button did nothing for twelve seconds while
                // connectivity had been confirmed from the first moment.
                //
                // WhenAll also RETHREW if either probe faulted, so the verdict and the status-bar
                // update below were skipped entirely and a successful secondary went unreported.
                bool online = await FirstSuccessAsync(primaryTask, secondaryTask).ConfigureAwait(false);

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
            }
        }

        /// <summary>
        /// True as soon as ANY probe succeeds; false only once every one of them has answered without a
        /// success. The losers keep running — their outcome still reaches the ledger on its own, which is
        /// the point of outcome-driven connectivity — and their faults are observed so a late failure
        /// cannot surface as an UnobservedTaskException.
        /// </summary>
        private static async Task<bool> FirstSuccessAsync(params Task<ApiResponse>[] probes)
        {
            var pending = new List<Task<ApiResponse>>(probes);

            while (pending.Count > 0)
            {
                Task<ApiResponse> finished = await Task.WhenAny(pending).ConfigureAwait(false);
                pending.Remove(finished);

                if (finished.IsFaulted)
                {
                    // Observe it: reading Exception is what stops the finalizer rethrowing later.
                    var ignored = finished.Exception;
                    continue;
                }

                if (finished.Status == TaskStatus.RanToCompletion
                    && finished.Result != null && finished.Result.Success)
                {
                    Observe(pending);   // we are leaving; nothing else will await the stragglers
                    return true;
                }
            }

            return false;
        }

        /// <summary>Attaches a fault observer to tasks nobody will await, so a late throw stays quiet.</summary>
        private static void Observe(List<Task<ApiResponse>> tasks)
        {
            foreach (Task<ApiResponse> t in tasks)
                t.ContinueWith(
                    x => { var ignored = x.Exception; },
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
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

            System.Threading.Timer settle;
            lock (_probeGate)
            {
                settle = _settleTimer;
                _settleTimer = null;
            }
            try { settle?.Dispose(); } catch { /* teardown — unreachable either way */ }
        }
    }
}
